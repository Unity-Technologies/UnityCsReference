// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using System;
using Unity.Collections;
using UnityEngine.Rendering;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Profiling;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements.UIR
{
    [StructLayout(LayoutKind.Sequential)]
    struct Transform3x4
    {
        public Vector4 v0, v1, v2;
    }

    // The values stored here could be updated behind the back of the holder of this
    // object. Hence, never turn this into a struct or else we can't do automatic
    // defragmentation and address ordering optimizations
    internal class MeshHandle : LinkedPoolItem<MeshHandle>
    {
        internal Alloc allocVerts, allocIndices;
        internal Page allocPage;
        internal uint allocTime; // Frame this mesh was allocated/updated
        internal uint updateAllocID; // If not 0, the alloc here points to a temporary location managed by an update record with the said ID
    }

    // Keep in sync with native UIToolkit::KickRangesReason (UIRendererCommon.h).
    internal enum KickRangesReason : byte
    {
        None = 0,
        MaterialChange,
        PageChange,
        TextureSlotsExhausted,
        StencilRefChange,
        BreakBatches,
        RangesBufferFull,
        ImmediateCommand,
        RenderChainCut,
        DefaultMaterialChange,
        ScissorChange,
        ViewChange,
    }

    [VisibleToOtherModules("UnityEditor.VectorGraphicsModule")]
    partial class UIRenderDevice : IDisposable, IPooledNativeStore
    {
        public static class Testing
        {
            public static CommandListManager GetCommandListManager(UIRenderDevice device) => device.m_CommandListManager;
            public static MeshManager GetMeshManager(UIRenderDevice device) => device.m_MeshManager;

            internal static KickRangesReason GetKickReasonForNonDrawCommand(CommandType type)
                => KickReasonForNonDrawCommand(type);

            public static int GetDefaultMaterialStackDepth(UIRenderDevice device) => device.m_DrawParams.defaultMaterialStack.Count;

            public static int GetDeviceFreeQueueCount() => m_DeviceFreeQueue.Count;
        }

        struct DeviceToFree
        {
            public UInt32 handle;
            public CommandListManager commandListManager;
            public MeshManager meshManager;

            public void Dispose()
            {
                meshManager.Dispose();
                commandListManager.Dispose();
            }
        }

        internal const uint k_MaxQueuedFrameCount = 4; // Support drivers queuing up to 4 frames
        internal const int k_PruneEmptyPageFrameCount = 60; // Empty pages will be pruned if they are empty for x consecutive frames.
        internal static uint maxVerticesPerPage => 0xFFFF; // On DX11, 0xFFFF is an invalid index (associated to primitive restart). With size = 0xFFFF last index is 0xFFFE    cases:1259449

        IntPtr m_DefaultStencilState;
        IntPtr m_VertexDecl;
        readonly ExtraVertexChannels m_ExtraVertexChannels;
        readonly uint m_ExtrasStride;

        // Shared zero-fill template for draws that don't provide user extras. Pointer is shared across jobs.
        unsafe ConvertMeshExtrasData* m_NoUserExtrasTemplate;
        static readonly MemoryLabel k_NoUserExtrasLabel = new(nameof(UIElements), "Renderer.NoUserExtrasTemplate");

        public ExtraVertexChannels extraVertexChannels => m_ExtraVertexChannels;
        public uint extrasStride => m_ExtrasStride;
        public uint vertexStride => (uint)Unsafe.SizeOf<Vertex>() + m_ExtrasStride;

        internal unsafe IntPtr noUserExtrasTemplatePtr => (IntPtr)m_NoUserExtrasTemplate;

        List<MeshHandle> m_MeshesPendingFree;
        CommandListManager m_CommandListManager;
        UInt32[] m_Fences;
        MaterialPropertyBlock m_ConstantProps; // Properties that are constant throughout the evaluation of the commands
        MaterialPropertyBlock m_BatchProps;
        uint m_FrameIndex;
        MeshManager m_MeshManager;
        DrawStatistics m_DrawStats;
        bool m_RenderingInProgress;

        readonly DrawParams m_DrawParams = new DrawParams();
        readonly TextureSlotManager m_TextureSlotManager = new TextureSlotManager();
        HashSet<Material> m_ScreenSpaceAlteredMaterials = new();

        readonly UIRRenderDeviceProfiler m_Profiler = new();

        // Reset on code reload by s_CodeReloadCleanup, not field-level [AutoStaticsCleanupOnCodeReload]:
        // zeroing the fields would leak the queued devices' GPU resources and the native UIR callback.
        [NoAutoStaticsCleanup] // reset by s_CodeReloadCleanup
        static LinkedList<DeviceToFree> m_DeviceFreeQueue = new LinkedList<DeviceToFree>();   // Not thread safe for now
        [NoAutoStaticsCleanup] // reset by s_CodeReloadCleanup
        static int m_ActiveDeviceCount = 0; // Not thread safe for now
        [NoAutoStaticsCleanup] // reset by s_CodeReloadCleanup
        static bool m_SubscribedToNotifications; // Not thread safe for now
        [NoAutoStaticsCleanup] // reset by s_CodeReloadCleanup
        static bool m_SynchronousFree; // Set during domain unload/app quit; reset for new domain

        // Registered lazily (only if UIRenderDevice is used) via this initializer. An
        // [OnCodeLoaded]/[OnCodeUnloading] method would instead be registered eagerly by module
        // initialization, which roots this type for the linker even in UGUI-only player builds
        // (code reload only happens in the editor, but that registration ships in players too).
        [NoAutoStaticsCleanup] // persists; LifecycleController owns the per-reload invocation
        static readonly DelegateAutoCleanup s_CodeReloadCleanup = new DelegateAutoCleanup(
            OnCodeReloadCleanup, typeof(CodeLoadedScope), ScopeTransitionType.Exiting, nameof(UIRenderDevice));

        static readonly int s_GradientSettingsTexID = Shader.PropertyToID("_GradientSettingsTex");
        static readonly int s_ShaderInfoTexID = Shader.PropertyToID("_ShaderInfoTex");
        static readonly int s_XformPagePosID    = Shader.PropertyToID("_XformPagePos");
        static readonly int s_ClipPagePosID     = Shader.PropertyToID("_ClipPagePos");
        static readonly int s_OpacityPagePosID  = Shader.PropertyToID("_OpacityPagePos");
        static readonly int s_ColorPagePosID    = Shader.PropertyToID("_ColorPagePos");
        static readonly int s_TextCorePagePosID = Shader.PropertyToID("_TextCorePagePos");
        static readonly int s_ElementInfoPagePosID = Shader.PropertyToID("_ElementInfoPagePos");
        static readonly int s_SkipGammaConversionID = Shader.PropertyToID("_SkipGammaConversion");
        static readonly int s_FlattenDepthID = Shader.PropertyToID("_UIEFlattenDepth");
        static readonly int s_PageTablesID = Shader.PropertyToID("UIE_PageTables");

        static readonly ProfilerMarker s_MarkerFree = new ProfilerMarker(ProfilerCategory.UIToolkit, "UIR.Free");
        static readonly ProfilerMarker s_MarkerAdvanceFrame = new ProfilerMarker(ProfilerCategory.UIToolkit, "UIR.AdvanceFrame");
        static readonly ProfilerMarker s_MarkerFence = new ProfilerMarker(ProfilerCategory.UIToolkit, "UIR.WaitOnFence");
        static readonly ProfilerMarker s_MarkerBeforeDraw = new ProfilerMarker(ProfilerCategory.UIToolkit, "UIR.BeforeDraw");

        public bool breakBatches { get; set; }
        public bool isFlat { get; }
        public bool forceGammaRendering { get; }

        // TODO: It is now an insufficient condition to determine if we use command lists or not
        // (nested render trees do not use command lists)
        internal uint frameIndex => m_FrameIndex;

        public UIRenderDevice(uint initialVertexCapacity = 0, uint initialIndexCapacity = 0, bool isFlat = true, bool forceGammaRendering = false, ExtraVertexChannels extraVertexChannels = ExtraVertexChannels.None)
        {
            Debug.Assert(!m_SynchronousFree); // Shouldn't create render devices when the app is quitting or domain-unloading
            Debug.Assert(k_PruneEmptyPageFrameCount > k_MaxQueuedFrameCount); // To prevent pending updates from attempting to access a pruned page.
            if (m_ActiveDeviceCount++ == 0)
            {
                if (!m_SubscribedToNotifications)
                {
                    // Subscribe lazily (not via eager [OnCodeLoaded]) so these handlers stay unreachable
                    // in UGUI-only builds, letting the linker strip the UIElements module.
#pragma warning disable UAL0015 // self-healing: the reload clear of these events is the unsubscription; OnCodeReloadCleanup resets m_SubscribedToNotifications and the next construction re-subscribes
                    UIR.Utility.EngineUpdate += OnEngineUpdateGlobal;
                    UIR.Utility.FlushPendingResources += OnFlushPendingResources;
#pragma warning restore UAL0015
                    Utility.NotifyOfUIREvents(true);
                    m_SubscribedToNotifications = true;
                }
            }

            this.isFlat = isFlat;
            this.forceGammaRendering = forceGammaRendering;
            m_ExtraVertexChannels = extraVertexChannels;
            m_ExtrasStride = (uint)UIRUtility.ExtrasStride(extraVertexChannels);

            unsafe
            {
                if (m_ExtraVertexChannels != ExtraVertexChannels.None)
                {
                    m_NoUserExtrasTemplate = (ConvertMeshExtrasData*)UnsafeUtility.MallocTracked(
                        sizeof(ConvertMeshExtrasData), 16, k_NoUserExtrasLabel, 0);
                    BuildNoUserExtrasTemplate(m_ExtraVertexChannels, m_NoUserExtrasTemplate);
                }
            }

            if (!Utility.HasMappedBufferRange())
            {
                // Not optimal for WebGPU (double staging since the GfxDevice already has a staging CPU buffer).
                // Typically only for WebGL
                m_MeshManager = new MeshManagerBasic(initialVertexCapacity, initialIndexCapacity, m_ExtrasStride, GpuUpdaterType.StagedCpuGpu);
            }
            else if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.WebGPU)
            {
                // Not supported on WebGL because it doesn't support partial buffer updates (it re-creates the buffer).
                m_MeshManager = new MeshManagerBasic(initialVertexCapacity, initialIndexCapacity, m_ExtrasStride, GpuUpdaterType.StagedGpuOnly);
            }
            else
            {
                // Not supported on WebGL because it doesn't support partial buffer updates (it re-creates the buffer).
                // Not optimal on WebGPU because tracking is not required (buffer access is exclusive).
                m_MeshManager = new MeshManagerTracked(initialVertexCapacity, initialIndexCapacity, m_ExtrasStride);
            }

            m_MeshesPendingFree = new();

            InitVertexDeclaration();

            m_Fences = new uint[(int)k_MaxQueuedFrameCount];
            m_ConstantProps = new MaterialPropertyBlock();
            m_BatchProps = new MaterialPropertyBlock();
            m_DefaultStencilState = Utility.CreateStencilState(new StencilState
            {
                enabled = isFlat,
                readMask = 255,
                writeMask = 255,

                compareFunctionFront = CompareFunction.Equal,
                passOperationFront = StencilOp.Keep,
                failOperationFront = StencilOp.Keep,
                zFailOperationFront = StencilOp.IncrementSaturate, // Push

                compareFunctionBack = CompareFunction.Less,
                passOperationBack = StencilOp.Keep,
                failOperationBack = StencilOp.Keep,
                zFailOperationBack = StencilOp.DecrementSaturate, // Pop
            });

            m_CommandListManager = new(m_VertexDecl, m_DefaultStencilState);
            PooledNativeStores.Register(this);
        }

        static int ReserveExtrasOffset(ExtraVertexChannels channel, ExtraVertexChannels mask, ref int cursor)
        {
            if ((mask & channel) == 0)
                return -1;
            int o = cursor;
            cursor += UIRUtility.k_ExtrasChannelBytes;
            return o;
        }

        // Channel order must match UIRUtility.k_ExtrasChannelOrder — modifying it is a breaking change.
        static unsafe void BuildNoUserExtrasTemplate(ExtraVertexChannels mask, ConvertMeshExtrasData* extras)
        {
            int cursor = 0;
            extras->texCoord1DstOffset = ReserveExtrasOffset(ExtraVertexChannels.TexCoord1, mask, ref cursor);
            extras->texCoord2DstOffset = ReserveExtrasOffset(ExtraVertexChannels.TexCoord2, mask, ref cursor);
            extras->texCoord3DstOffset = ReserveExtrasOffset(ExtraVertexChannels.TexCoord3, mask, ref cursor);
            extras->normalDstOffset    = ReserveExtrasOffset(ExtraVertexChannels.Normal,    mask, ref cursor);
            extras->tangentDstOffset   = ReserveExtrasOffset(ExtraVertexChannels.Tangent,   mask, ref cursor);

            extras->texCoord1Src = IntPtr.Zero; extras->texCoord1SrcStride = 0;
            extras->texCoord2Src = IntPtr.Zero; extras->texCoord2SrcStride = 0;
            extras->texCoord3Src = IntPtr.Zero; extras->texCoord3SrcStride = 0;
            extras->normalSrc    = IntPtr.Zero; extras->normalSrcStride    = 0;
            extras->tangentSrc   = IntPtr.Zero; extras->tangentSrcStride   = 0;
        }

        void InitVertexDeclaration()
        {
            var stream0 = new VertexAttributeDescriptor[]
            {
                // POSITION
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),

                // COLOR (UNorm8 tint)
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),

                // TEXCOORD0: UV (.xy) + LayoutUV (.zw)
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),

                // TEXCOORD4: Flags and Ids
                new VertexAttributeDescriptor(VertexAttribute.TexCoord4, VertexAttributeFormat.UInt32, 4),

                // TEXCOORD5: circle arc data OR text extra-dilate in .x
                new VertexAttributeDescriptor(VertexAttribute.TexCoord5, VertexAttributeFormat.Float32, 4),
            };

            // Append Extras immediately after the fixed Vertex bytes
            var combined = new List<VertexAttributeDescriptor>(stream0.Length + UIRUtility.k_ExtrasChannelOrder.Length);
            combined.AddRange(stream0);
            foreach (var channel in UIRUtility.k_ExtrasChannelOrder) // Modifying the order is a breaking change
            {
                if ((m_ExtraVertexChannels & channel) == 0)
                    continue;
                var attr = channel switch
                {
                    ExtraVertexChannels.TexCoord1 => VertexAttribute.TexCoord1,
                    ExtraVertexChannels.TexCoord2 => VertexAttribute.TexCoord2,
                    ExtraVertexChannels.TexCoord3 => VertexAttribute.TexCoord3,
                    ExtraVertexChannels.Normal    => VertexAttribute.Normal,
                    ExtraVertexChannels.Tangent   => VertexAttribute.Tangent,
                    _ => throw new InvalidOperationException()
                };
                combined.Add(new VertexAttributeDescriptor(attr, VertexAttributeFormat.Float32, 4));
            }
            m_VertexDecl = Utility.GetVertexDeclaration(combined.ToArray());
        }

        #region Dispose Pattern

        protected bool disposed { get; private set; }


        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        // For tests tear down
        internal void DisposeImmediate()
        {
            Debug.Assert(!m_SynchronousFree);
            m_SynchronousFree = true;
            Dispose();
            m_SynchronousFree = false;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposed)
                return;

            m_ActiveDeviceCount--;

            if (disposing)
            {
                PooledNativeStores.Unregister(this);
                m_Profiler.Dispose();

                unsafe
                {
                    if (m_NoUserExtrasTemplate != null)
                    {
                        UnsafeUtility.FreeTracked(m_NoUserExtrasTemplate, k_NoUserExtrasLabel);
                        m_NoUserExtrasTemplate = null;
                    }
                }

                m_CommandListManager.ResetUIRendererDrawCallData();

                DeviceToFree free = new DeviceToFree
                {
                    handle = Utility.InsertCPUFence(),
                    meshManager = m_MeshManager,
                    commandListManager = m_CommandListManager
                };

                m_MeshManager = null;
                m_CommandListManager = null;

                if (free.handle == 0)
                    free.Dispose();
                else
                {
                    m_DeviceFreeQueue.AddLast(free);
                    if (m_SynchronousFree)
                        ProcessDeviceFreeQueue();
                }
            }
            else
                UnityEngine.UIElements.DisposeHelper.NotifyMissingDispose(this);

            disposed = true;
        }

        #endregion // Dispose Pattern

        public MeshHandle Allocate(uint vertexCount, uint indexCount, out RawSlice vertexData, out NativeSlice<UInt16> indexData, out UInt16 indexOffset)
        {
            Debug.Assert(!m_RenderingInProgress);
            return m_MeshManager.Allocate(vertexCount, indexCount, out vertexData, out indexData, out indexOffset);
        }

        public void Update(MeshHandle mesh, uint vertexCount, out RawSlice vertexData)
        {
            Debug.Assert(!m_RenderingInProgress);
            m_MeshManager.Update(mesh, vertexCount, out vertexData);
        }

        public void Update(MeshHandle mesh, uint vertexCount, uint indexCount, out RawSlice vertexData, out NativeSlice<UInt16> indexData, out UInt16 indexOffset)
        {
            Debug.Assert(!m_RenderingInProgress);
            m_MeshManager.Update(mesh, vertexCount, indexCount, out vertexData, out indexData, out indexOffset);
        }

        public void Free(MeshHandle mesh)
        {
            if (m_RenderingInProgress)
            {
                // Defer mesh free until frame rendering completes
                m_MeshesPendingFree.Add(mesh);
                return;
            }

            m_MeshManager.Free(mesh);
        }

        public void OnFrameRenderingBegin()
        {
            m_RenderingInProgress = true;

            m_DrawStats = new DrawStatistics();
            m_DrawStats.currentFrameIndex = (int)m_FrameIndex;

            using (s_MarkerBeforeDraw.Auto())
            {

                m_MeshManager.OnFrameRenderingBegin();

            }

            // UUM-101410: We must update the fence now in case that multiple calls to Update() are performed without
            // Render() being called. Otherwise, the previous fence (which has already passed) won't be updated and we
            // might be modifying the update ranges buffer, or the vertex/index buffers while they're already being
            // copied by the render thread.
            UpdateFenceValue();
        }

        internal unsafe static NativeSlice<T> PtrToSlice<T>(void* p, int count) where T : struct
        {
            var slice = NativeSliceUnsafeUtility.ConvertExistingDataToNativeSlice<T>(p, UnsafeUtility.SizeOf<T>(), count);
            NativeSliceUnsafeUtility.SetAtomicSafetyHandle(ref slice, AtomicSafetyHandle.GetTempUnsafePtrSliceHandle());
            return slice;
        }

        [Flags]
        enum EvaluationFlags
        {
            None = 0,
            MustApplyMaterial = 1 << 0,
            MustApplyBatchProps = 1 << 1, // Indicates that the "stateMatProps" must be applied.
            MustApplyStencil = 1 << 2,

            // 3 bits
            ForceRenderTypeBitOffset = 3,
            ForceRenderTypeSolid = 1 << ForceRenderTypeBitOffset,
            ForceRenderTypeTextured = 2 << ForceRenderTypeBitOffset,
            ForceRenderTypeText = 3 << ForceRenderTypeBitOffset,
            ForceRenderTypeSvgGradient = 4 << ForceRenderTypeBitOffset,
            ForceRenderTypeBits = 7 << ForceRenderTypeBitOffset,

            // 3 bits
            TextureSlotCountBitOffset = 6,
            TextureSlotCount1 = 1 << TextureSlotCountBitOffset,
            TextureSlotCount2 = 2 << TextureSlotCountBitOffset,
            TextureSlotCount4 = 3 << TextureSlotCountBitOffset,
            TextureSlotCount8 = 4 << TextureSlotCountBitOffset,
            TextureSlotCountBits = 7 << TextureSlotCountBitOffset,

            IsSerializing = 1 << 9,
            IsRenderingNestedTreeRT = 1 << 10,
            SkipForceGamma = 1 << 11
        }

        // Lookup table for texture slot counts after shift by TextureSlotCountBitOffset (index 0-7)
        static readonly int[] s_EvaluationFlagsToTextureSlotCount = { -1, 1, 2, 4, 8, -1, -1, -1 };

        // Lookup table mapping TextureSlotCount values (1,2,4,8) to their flag values (1,2,3,4)
        static readonly int[] s_TextureSlotCountToEvaluationFlags = { -1, 1, 2, -1, 3, -1, -1, -1, 4 };

        [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
        static int FlagsToTextureSlotCount(EvaluationFlags flags)
        {
            int index = (int)(flags & EvaluationFlags.TextureSlotCountBits) >> (int)EvaluationFlags.TextureSlotCountBitOffset;
            return s_EvaluationFlagsToTextureSlotCount[index];
        }

        [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
        static EvaluationFlags TextureSlotCountToFlags(TextureSlotCount count)
        {
            return (EvaluationFlags)(s_TextureSlotCountToEvaluationFlags[(int)count] << (int)EvaluationFlags.TextureSlotCountBitOffset);
        }

        struct EvaluationState
        {
            public CommandList activeCommandList;
            public MaterialPropertyBlock constantProps; // Must be applied on material change only
            public MaterialPropertyBlock batchProps;
            public MaterialPropertyBlock userProps;
            public Material material;
            public int stencilRef;
            public Page curPage;
            public EvaluationFlags flags;
            public VisualElement commandListOwner;
        }

        // Before leaving an iteration over a command, the state that is altered by a draw command must be applied.
        // This must ONLY be called after stash/kick of the previous ranges has been performed.
        [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
        void ApplyDrawCommandState(RenderChainCommand cmd, int textureSlot, Material newMat, bool newMatDiffers, MaterialPropertyBlock userProps, EvaluationFlags defaultTextureSlotCountFlags, bool kickRanges, Texture gradientSettings, ShaderInfoAllocator shaderInfoAllocator, ref EvaluationState st)
        {
            if (newMatDiffers)
            {
                st.material = newMat;
                st.userProps = userProps;
                st.flags |= EvaluationFlags.MustApplyMaterial;

                st.flags &= ~EvaluationFlags.TextureSlotCountBits;
                if ((cmd.flags & CommandFlags.ForceSingleTextureSlot) != 0)
                    st.flags |= EvaluationFlags.TextureSlotCount1;
                else
                    st.flags |= defaultTextureSlotCountFlags;

                st.flags &= ~EvaluationFlags.ForceRenderTypeBits;
                if ((cmd.flags & CommandFlags.ForceRenderTypeBits) != 0)
                {
                    uint noShiftFlags = (uint)(cmd.flags & CommandFlags.ForceRenderTypeBits) >> (int)CommandFlags.ForceRenderTypeBitOffset;
                    st.flags |= (EvaluationFlags)(noShiftFlags << (int)EvaluationFlags.ForceRenderTypeBitOffset);
                }

                st.flags &= ~EvaluationFlags.SkipForceGamma;
                if ((cmd.flags & CommandFlags.SkipForceGamma) != 0)
                    st.flags |= EvaluationFlags.SkipForceGamma;

                // Add another material to the current owner
                if ((st.flags & EvaluationFlags.IsSerializing) != 0)
                    SetupCommandList(ref st, gradientSettings, shaderInfoAllocator, cmd.flags);
            }

            if (kickRanges)
                // For some reason, we're starting a new batch. It could be because of a material change or other reason.
                m_TextureSlotManager.StartNewBatch(FlagsToTextureSlotCount(st.flags));

            st.curPage = cmd.mesh.allocPage;

            if (cmd.texture != TextureId.invalid)
            {
                if (textureSlot < 0)
                {
                    textureSlot = m_TextureSlotManager.FindOldestSlot();
                    m_TextureSlotManager.Bind(cmd.texture, cmd.sdfScale, cmd.sharpness, (cmd.flags & CommandFlags.IsPremultiplied) != 0, textureSlot, st.batchProps, st.activeCommandList);
                    st.flags |= EvaluationFlags.MustApplyBatchProps;
                }
                else
                    m_TextureSlotManager.MarkUsed(textureSlot);
            }

            if (cmd.stencilRef != st.stencilRef)
            {
                st.stencilRef = cmd.stencilRef;
                st.flags |= EvaluationFlags.MustApplyStencil;
            }
        }

        // Before calling KickRanges, this method MUST be called to ensure that any information previously stored
        // in the property blocks is applied.
        void ApplyBatchState(ref EvaluationState st)
        {
            if ((st.flags & EvaluationFlags.MustApplyMaterial) != 0)
            {
                m_DrawStats.materialSetCount++;

                if (st.activeCommandList == null)
                {
                    // World-space rendering should not go through this code path, unless it is rendering
                    // a nested render tree in a RenderTexture.
                    Debug.Assert(isFlat || (st.flags & EvaluationFlags.IsRenderingNestedTreeRT) == EvaluationFlags.IsRenderingNestedTreeRT);

                    bool setsKeyword = false;

                    // Skip only the texture's linear->gamma conversion, not the whole _UIE_FORCE_GAMMA keyword.
                    bool skipGammaConversion = (st.flags & EvaluationFlags.SkipForceGamma) != 0;
                    st.material.SetFloat(s_SkipGammaConversionID, skipGammaConversion ? 1f : 0f);

                    // TODO: Avoid the use of strings
                    // TODO: Use the native material manager instead of setting keywords like this. Otherwise it invalidates the cached SMDs.
                    if (forceGammaRendering)
                    {
                        st.material.EnableKeyword(Shaders.k_ForceGammaKeyword);
                        setsKeyword = true;
                    }
                    else
                        st.material.DisableKeyword(Shaders.k_ForceGammaKeyword);

                    switch (st.flags & EvaluationFlags.TextureSlotCountBits)
                    {
                        case EvaluationFlags.TextureSlotCount8:
                            st.material.DisableKeyword(Shaders.k_TextureSlotCount1);
                            st.material.DisableKeyword(Shaders.k_TextureSlotCount2);
                            st.material.DisableKeyword(Shaders.k_TextureSlotCount4);
                            break;
                        case EvaluationFlags.TextureSlotCount4:
                            st.material.DisableKeyword(Shaders.k_TextureSlotCount1);
                            st.material.DisableKeyword(Shaders.k_TextureSlotCount2);
                            st.material.EnableKeyword(Shaders.k_TextureSlotCount4);
                            setsKeyword = true;
                            break;
                        case EvaluationFlags.TextureSlotCount2:
                            st.material.DisableKeyword(Shaders.k_TextureSlotCount1);
                            st.material.EnableKeyword(Shaders.k_TextureSlotCount2);
                            st.material.DisableKeyword(Shaders.k_TextureSlotCount4);
                            setsKeyword = true;
                            break;
                        case EvaluationFlags.TextureSlotCount1:
                            st.material.EnableKeyword(Shaders.k_TextureSlotCount1);
                            st.material.DisableKeyword(Shaders.k_TextureSlotCount2);
                            st.material.DisableKeyword(Shaders.k_TextureSlotCount4);
                            setsKeyword = true;
                            break;
                        default:
                            throw new ArgumentException($"Unsupported texture slot count.");
                    }

                    switch (st.flags & EvaluationFlags.ForceRenderTypeBits)
                    {
                        case EvaluationFlags.ForceRenderTypeSolid:
                            st.material.EnableKeyword(Shaders.k_ForceRenderTypeSolid);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeTextured);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeText);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeSvgGradient);
                            setsKeyword = true;
                            break;
                        case EvaluationFlags.ForceRenderTypeTextured:
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeSolid);
                            st.material.EnableKeyword(Shaders.k_ForceRenderTypeTextured);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeText);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeSvgGradient);
                            setsKeyword = true;
                            break;
                        case EvaluationFlags.ForceRenderTypeText:
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeSolid);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeTextured);
                            st.material.EnableKeyword(Shaders.k_ForceRenderTypeText);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeSvgGradient);
                            setsKeyword = true;
                            break;
                        case EvaluationFlags.ForceRenderTypeSvgGradient:
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeSolid);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeTextured);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeText);
                            st.material.EnableKeyword(Shaders.k_ForceRenderTypeSvgGradient);
                            setsKeyword = true;
                            break;
                        default:
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeSolid);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeTextured);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeText);
                            st.material.DisableKeyword(Shaders.k_ForceRenderTypeSvgGradient);
                            break;
                    }

                    if (setsKeyword)
                        m_ScreenSpaceAlteredMaterials.Add(st.material);

                    st.material.SetPass(0); // No multipass support, should it be even considered?
                    Utility.SetPropertyBlock(st.constantProps);

                    if (st.userProps != null)
                        Utility.SetPropertyBlock(st.userProps);

                    st.flags |= EvaluationFlags.MustApplyBatchProps | EvaluationFlags.MustApplyStencil;
                }
                else
                {
                    if (st.userProps != null)
                        st.activeCommandList.ApplyUserProps(st.userProps);
                }
            }

            if ((st.flags & EvaluationFlags.MustApplyBatchProps) != 0)
            {
                if (st.activeCommandList == null)
                    Utility.SetPropertyBlock(st.batchProps);
                else
                    st.activeCommandList.ApplyBatchProps();
            }

            if ((st.flags & EvaluationFlags.MustApplyStencil) != 0)
            {
                ++m_DrawStats.stencilRefChanges;
                if (st.activeCommandList == null)
                    Utility.SetStencilState(m_DefaultStencilState, st.stencilRef);
                // else Not supported yet in world-space
            }

            st.flags &= ~(EvaluationFlags.MustApplyMaterial | EvaluationFlags.MustApplyBatchProps | EvaluationFlags.MustApplyStencil);
        }

        public unsafe void EvaluateChain(
            RenderChainCommand head,
            Material defaultMat,
            Texture gradientSettings,
            ShaderInfoAllocator shaderInfoAllocator,
            Rect? scissor,
            Rect drawBounds,
            float pixelsPerPoint,
            bool isSerializing,
            TextureSlotCount defaultTextureSlotCount,
            bool isRenderingNestedTreeRT,
            ref Exception immediateException,
            BaseVisualElementPanel panel,
            List<NestedChain> nestedChains = null)
        {
            EntityId owner = panel?.ownerObject != null ? panel.ownerObject.GetEntityId() : EntityId.None;
            bool isEditorPanel = panel != null && panel.contextType == ContextType.Editor;

            Utility.ProfileDrawChainBegin(owner);

            bool doBreakBatches = this.breakBatches; // Keeping this on the stack for better performance

            int rangesCount = 1024; // Must be powers of two. TODO: Can be estimated better from the render chain command count
            DrawBufferRange* ranges = stackalloc DrawBufferRange[rangesCount];
            int rangesCountMinus1 = rangesCount - 1;
            int rangesStart = 0;
            int rangesReady = 0;
            DrawBufferRange curDrawRange = new DrawBufferRange();
            int curDrawIndex = -1;
            int disableCounter = 0;

            EvaluationFlags defaultTextureSlotCountFlags = TextureSlotCountToFlags(defaultTextureSlotCount);
            EvaluationFlags isRenderingNestedRTFlags = isRenderingNestedTreeRT ? EvaluationFlags.IsRenderingNestedTreeRT : EvaluationFlags.None;

            var st = new EvaluationState
            {
                flags = EvaluationFlags.MustApplyBatchProps | EvaluationFlags.MustApplyStencil | defaultTextureSlotCountFlags | isRenderingNestedRTFlags
            };

            if (isSerializing)
            {
                m_CommandListManager.BeginSerialize(defaultTextureSlotCount);
                st.activeCommandList = m_CommandListManager.defaultCommandList;
                st.flags |= EvaluationFlags.IsSerializing;
            }
            else
            {
                st.constantProps = m_ConstantProps;
                InitializeConstantProperties(st.constantProps, gradientSettings, shaderInfoAllocator, FlattensDepth(st.flags));
                st.batchProps = m_BatchProps;
                st.batchProps.Clear();
            }

            var drawParams = m_DrawParams;
            drawParams.Reset();
            drawParams.SetProjection(drawBounds, pixelsPerPoint);

            RenderChainCommand.PushScissor(drawParams, scissor ?? DrawParams.k_UnlimitedRect);

            m_TextureSlotManager.Reset();
            m_TextureSlotManager.StartNewBatch((int)defaultTextureSlotCount);

            MaterialPropertyBlock userProps = null;

            bool batchProfilerEnabled = UIRUtility.k_ProfilerSupported && panel != null && ProfilerUIToolkit.ShouldCapturePanel(isEditorPanel);
            if (batchProfilerEnabled)
                m_Profiler.BeginPanel(in m_DrawStats);

            int nextNestedChain = 1;
            while (true)
            {
                if (head == null)
                {
                    if (nestedChains == null || nextNestedChain == nestedChains.Count)
                        break;

                    // The next chain draws elsewhere in the same texture: only the view changes, the render state is kept
                    if (curDrawRange.indexCount > 0)
                    {
                        ranges[(rangesStart + rangesReady++) & rangesCountMinus1] = curDrawRange;
                        curDrawRange = new DrawBufferRange();
                        m_DrawStats.drawRangeCount++;
                    }

                    if (rangesReady > 0)
                    {
                        ApplyBatchState(ref st);
                        KickRanges(ranges, ref rangesReady, ref rangesStart, rangesCount, st.curPage, st.activeCommandList, KickRangesReason.ViewChange);
                        m_TextureSlotManager.StartNewBatch(FlagsToTextureSlotCount(st.flags));

                        if (batchProfilerEnabled)
                            m_Profiler.AppendBatch(owner, isRenderingNestedTreeRT, KickRangesReason.ViewChange, in m_DrawStats);
                    }

                    var chain = nestedChains[nextNestedChain++];
                    head = chain.head;
                    SetNestedChainView(chain);
                    drawParams.Reset();
                    drawParams.SetProjection(chain.bounds, chain.pixelsPerPoint);
                    RenderChainCommand.PushScissor(drawParams, chain.bounds);
                    continue;
                }

                if ((head.type & CommandType.AnyDisable) != 0)
                {
                    m_DrawStats.commandCount++;
                    disableCounter += (head.type & CommandType.EndDisable) != 0 ? -1 : 1;
                    head = head.next;
                    continue;
                }

                if (disableCounter > 0)
                {
                    m_DrawStats.skippedCommandCount++;
                    head = head.next;
                    continue;
                }

                // Profiler-only marker — not renderable.
                if (UIRUtility.k_ProfilerSupported && (head.type & CommandType.AnyPanelComponent) != 0)
                {
                    if (batchProfilerEnabled)
                    {
                        if (head.type == CommandType.BeginPanelComponent)
                            m_Profiler.BeginComponent(head.panelComponentId);
                        else
                            m_Profiler.EndComponent();
                    }
                    head = head.next;
                    continue;
                }

                uint isDrawCmd = (head.type == CommandType.Draw ? 1u : 0u);
                m_DrawStats.drawCommandCount += isDrawCmd;

                bool isLastRange = curDrawRange.indexCount > 0 && rangesReady == rangesCount - 1;
                bool stashRange = false; // Should we close the contiguous draw range that we had before this command (if any)?
                KickRangesReason kickReason = KickRangesReason.None; // Should we draw all the ranges that we had accumulated so far?

                // The following data is fetched during the preprocessing phase below.
                // They are cached so we can skip many checks afterwards.
                bool mustApplyCmdState = false; // Whenever a state change is detected, this must be true.
                int textureSlot = -1; // This avoids looping to find the index again in ApplyDrawCommandState
                Material newMat = null; // This avoids repeating the null check in ApplyDrawCommandState
                bool newMatDiffers = false; // This avoids repeating the material comparison in ApplyDrawCommandState

                // Preprocessing here. We determine whether the command requires to break the batch, and how it should
                // be processed afterwards to avoid redundant computations. ** The state must NOT be altered in any way **
                if (head.type == CommandType.Draw)
                {
                    if (batchProfilerEnabled)
                        m_Profiler.OnDraw();

                    // Do we change the state by forcing a different render type?
                    uint forcedRenderTypeFromState = ((uint)(st.flags & EvaluationFlags.ForceRenderTypeBits)) >> (int)EvaluationFlags.ForceRenderTypeBitOffset;
                    uint forcedRenderTypeFromCommand = ((uint)(head.flags & CommandFlags.ForceRenderTypeBits)) >> (int)CommandFlags.ForceRenderTypeBitOffset;

                    // Do we change the state by modifying the texture slot count?
                    bool commandForcesSingleTextureSlot = (head.flags & CommandFlags.ForceSingleTextureSlot) != 0;
                    EvaluationFlags prevTextureSlotCount = st.flags & EvaluationFlags.TextureSlotCountBits;
                    EvaluationFlags nextTextureSlotCount = commandForcesSingleTextureSlot ? EvaluationFlags.TextureSlotCount1 : defaultTextureSlotCountFlags;

                    // Does this draw toggle _UIE_FORCE_GAMMA suppression (gamma-quad)?
                    bool skipForceGammaFromState = (st.flags & EvaluationFlags.SkipForceGamma) != 0;
                    bool skipForceGammaFromCommand = (head.flags & CommandFlags.SkipForceGamma) != 0;

                    // Do we change the material?
                    newMat = head.material != null ? head.material : defaultMat;

                    if (forcedRenderTypeFromState != forcedRenderTypeFromCommand || prevTextureSlotCount != nextTextureSlotCount || skipForceGammaFromState != skipForceGammaFromCommand || newMat != st.material)
                    {
                        mustApplyCmdState = true;
                        newMatDiffers = true;
                        stashRange = true;
                        kickReason = KickRangesReason.MaterialChange;
                    }
                    else
                    {
                        // Listed in priority order: last assignment wins when multiple conditions fire.
                        if (head.mesh.allocPage != st.curPage)
                        {
                            mustApplyCmdState = true;
                            stashRange = true;
                            kickReason = KickRangesReason.PageChange;
                        }
                        else if (curDrawIndex != head.mesh.allocIndices.start + head.indexOffset)
                            stashRange = true; // Same page but discontinuous range.

                        if (head.texture != TextureId.invalid)
                        {
                            mustApplyCmdState = true;
                            textureSlot = m_TextureSlotManager.IndexOf(head.texture); // Assuming this command doesn't change the texture slot count
                            if (textureSlot < 0 && m_TextureSlotManager.FreeSlots < 1)
                            { // No more slots available.
                                stashRange = true;
                                kickReason = KickRangesReason.TextureSlotsExhausted;
                            }
                        }

                        if (head.stencilRef != st.stencilRef)
                        {
                            mustApplyCmdState = true;
                            stashRange = true;
                            kickReason = KickRangesReason.StencilRefChange;
                        }

                        // TODO: This only works since ranges are serialized and will break once they are
                        //       truly processed in a multi-threaded fashion without copies. A new mechanism
                        //       will be needed to handle the "ranges-buffer-full" condition then.
                        if (stashRange && isLastRange && kickReason == KickRangesReason.None)
                            kickReason = KickRangesReason.RangesBufferFull;
                    }
                }
                else
                {
                    // Skip matching Pop/Push default material commands. Profiler-only markers
                    // between them don't affect rendering, but still feed them to the tracker.
                    if (head.type == CommandType.PopDefaultMaterial)
                    {
                        var lookahead = head.next;
                        if (UIRUtility.k_ProfilerSupported)
                        {
                            while (lookahead != null && (lookahead.type & CommandType.AnyPanelComponent) != 0)
                                lookahead = lookahead.next;
                        }

                        if (lookahead != null
                            && lookahead.type == CommandType.PushDefaultMaterial
                            && defaultMat == lookahead.material
                            && userProps == lookahead.userProps)
                        {
                            if (batchProfilerEnabled)
                            {
                                for (var marker = head.next; marker != lookahead; marker = marker.next)
                                {
                                    if (marker.type == CommandType.BeginPanelComponent)
                                        m_Profiler.BeginComponent(marker.panelComponentId);
                                    else
                                        m_Profiler.EndComponent();
                                }
                            }
                            head = lookahead.next;
                            continue;
                        }
                    }

                    stashRange = true;
                    kickReason = KickReasonForNonDrawCommand(head.type);
                }

                if (doBreakBatches)
                {
                    stashRange = true;
                    // Only flag BreakBatches when no real cause fires — real causes are more informative.
                    if (kickReason == KickRangesReason.None)
                        kickReason = KickRangesReason.BreakBatches;
                }

                bool kickRanges = kickReason != KickRangesReason.None;

                if (stashRange)
                {
                    // Stash the current draw range (from previous commands)
                    if (curDrawRange.indexCount > 0)
                    {
                        int wrapAroundIndex = (rangesStart + rangesReady++) & rangesCountMinus1;
                        ranges[wrapAroundIndex] = curDrawRange; // Close the active range (BEFORE the current command).
                        Debug.Assert(rangesReady < rangesCount || kickRanges);
                        curDrawRange = new DrawBufferRange();
                        m_DrawStats.drawRangeCount++;
                    }

                    if (head.type == CommandType.Draw)
                    {
                        curDrawRange.firstIndex = (int)head.mesh.allocIndices.start + head.indexOffset;
                        curDrawRange.indexCount = head.indexCount;
                        curDrawRange.vertsReferenced = (int)(head.mesh.allocVerts.size);
                        curDrawRange.minIndexVal = (int)head.mesh.allocVerts.start;
                        curDrawIndex = curDrawRange.firstIndex + head.indexCount;
                        m_DrawStats.totalIndices += (uint)head.indexCount;
                        m_DrawStats.totalVertices += head.mesh.allocVerts.size;
                    }
                }
                else // Only continuous draw commands can get here because other commands force stash+kick
                {
                    // We can chain
                    if (curDrawRange.indexCount == 0)
                        curDrawIndex = curDrawRange.firstIndex = (int)head.mesh.allocIndices.start + head.indexOffset; // A first draw after a stash
                    curDrawRange.indexCount += head.indexCount;
                    int prevFirstVertex = curDrawRange.minIndexVal;
                    int curFirstVertex = (int)head.mesh.allocVerts.start;
                    int prevLastVertex = curDrawRange.minIndexVal + curDrawRange.vertsReferenced;
                    int curLastVertex = (int)(head.mesh.allocVerts.start + head.mesh.allocVerts.size);
                    curDrawRange.minIndexVal = Mathf.Min(prevFirstVertex, curFirstVertex);
                    curDrawRange.vertsReferenced = Mathf.Max(prevLastVertex, curLastVertex) - curDrawRange.minIndexVal;
                    curDrawIndex += head.indexCount;
                    m_DrawStats.totalIndices += (uint)head.indexCount;
                    m_DrawStats.totalVertices += head.mesh.allocVerts.size;

                    if (mustApplyCmdState)
                        ApplyDrawCommandState(head, textureSlot, newMat, newMatDiffers, userProps, defaultTextureSlotCountFlags, kickRanges, gradientSettings, shaderInfoAllocator, ref st);

                    head = head.next;
                    continue;
                }

                // Only the stashed ranges are kicked: curDrawRange will NOT be kicked.
                if (kickRanges)
                {
                    if (rangesReady > 0)
                    {
                        ApplyBatchState(ref st);
                        KickRanges(ranges, ref rangesReady, ref rangesStart, rangesCount, st.curPage, st.activeCommandList, kickReason);

                        if (batchProfilerEnabled)
                            m_Profiler.AppendBatch(owner, isRenderingNestedTreeRT, kickReason, in m_DrawStats);
                    }

                    if (head.type != CommandType.Draw)
                    {
                        if (head.type == CommandType.CutRenderChain)
                        {
                            var visualElementOwner = head.owner.owner;

                            if (IsComponentDisabledForCommandListOwner(visualElementOwner))
                            {
                                // The component is disabled, no need to evaluate its chain.
                                // We can skip to the next CutRenderChain.
                                head = head.next;
                                while (head != null && head.type != CommandType.CutRenderChain)
                                    head = head.next;
                                continue;
                            }

                            st.material = null; // Force command list to be created on next draw command
                            st.commandListOwner = visualElementOwner;
                        }

                        if ((head.type & CommandType.AnyImmediate) != 0)
                        {
                            ResetScreenSpaceMaterials();
                            m_DrawStats.immediateDraws++;
                        }

                        head.ExecuteNonDrawMesh(drawParams, ref immediateException);
                        if ((head.type & (CommandType.AnyImmediate | CommandType.AnyDefaultMaterial)) != 0)
                        {
                            st.material = null; // A value that is unique to force material reset on next draw command
                            st.flags &= ~EvaluationFlags.MustApplyMaterial;

                            if (head.type == CommandType.PopDefaultMaterial)
                                drawParams.PopDefaultMaterial(ref defaultMat, ref userProps);
                            else if (head.type == CommandType.PushDefaultMaterial)
                                drawParams.PushDefaultMaterial(ref defaultMat, ref userProps, head.material, head.userProps);
                        }
                    }
                } // If kick ranges

                if (head.type == CommandType.Draw && mustApplyCmdState)
                    ApplyDrawCommandState(head, textureSlot, newMat, newMatDiffers, userProps, defaultTextureSlotCountFlags, kickRanges, gradientSettings, shaderInfoAllocator, ref st);

                head = head.next;
            } // While there are commands to execute

            // Kick any pending ranges, this usually occurs when the draw chain ends with a draw command.
            if (curDrawRange.indexCount > 0)
            {
                int wrapAroundIndex = (rangesStart + rangesReady++) & rangesCountMinus1;
                ranges[wrapAroundIndex] = curDrawRange;
            }

            if (rangesReady > 0)
            {
                ApplyBatchState(ref st);
                KickRanges(ranges, ref rangesReady, ref rangesStart, rangesCount, st.curPage, st.activeCommandList, KickRangesReason.None);

                // Final batch of the pass — KickRangesReason.None since it's the natural end.
                if (batchProfilerEnabled)
                    m_Profiler.AppendBatch(owner, isRenderingNestedTreeRT, kickRangesReason: KickRangesReason.None, in m_DrawStats);
            }

            if (batchProfilerEnabled)
                m_Profiler.EmitPanel(in m_DrawStats);

            Debug.Assert(disableCounter == 0, "Rendering disabled counter is not 0, indicating a mismatch of commands");
            Debug.Assert(drawParams.defaultMaterialStack.Count == 0, "Default material stack is not empty, indicating a mismatch of push/pop commands");

            RenderChainCommand.PopScissor(drawParams);

            UpdateFenceValue(); // TODO: Replace by GPU fence.

            Utility.ProfileDrawChainEnd();

            if ((st.flags & EvaluationFlags.IsSerializing) != 0)
                m_CommandListManager.EndSerialize();

            ResetScreenSpaceMaterials();
        }

        // A nested render tree: its bounds, in points, map onto the viewport of the active render texture
        public struct NestedChain
        {
            public RenderChainCommand head;
            public RectInt viewport;
            public Rect bounds;
            public float pixelsPerPoint;
        }

        // The chains draw into the active render texture with one setup of the render state
        public void EvaluateNestedChains(
            List<NestedChain> chains,
            Material defaultMat,
            Texture gradientSettings,
            ShaderInfoAllocator shaderInfoAllocator,
            TextureSlotCount defaultTextureSlotCount,
            ref Exception immediateException,
            BaseVisualElementPanel panel)
        {
            var first = chains[0];
            SetNestedChainView(first);
            EvaluateChain(first.head, defaultMat, gradientSettings, shaderInfoAllocator, first.bounds, first.bounds, first.pixelsPerPoint,
                false, defaultTextureSlotCount, true, ref immediateException, panel, chains);
        }

        static void SetNestedChainView(in NestedChain chain)
        {
            var bounds = chain.bounds;
            GL.Viewport(UIRUtility.CastToRect(chain.viewport));
            GL.LoadProjectionMatrix(ProjectionUtils.Ortho(bounds.xMin, bounds.xMax, bounds.yMax, bounds.yMin, -0.001f, 1.001f));
            GL.modelview = Matrix4x4.identity;
        }

        // Counterpart of EvaluateChain for panels that skip rendering: calls the immediate commands it would execute, without rendering.
        // viewport is in the space of the bounds the chain would be rendered with, as used for culling.
        public static void CallImmediateCommands(RenderChainCommand head, Rect viewport)
        {
            int disableCounter = 0;
            for (; head != null; head = head.next)
            {
                if ((head.type & CommandType.AnyDisable) != 0)
                {
                    disableCounter += (head.type & CommandType.EndDisable) != 0 ? -1 : 1;
                    continue;
                }

                if (disableCounter == 0 && (head.type == CommandType.Immediate || head.type == CommandType.ImmediateCull))
                    head.CallImmediateWithoutRendering(viewport);
            }
        }

        bool IsComponentDisabledForCommandListOwner(VisualElement owner)
        {
            var uiRenderer = (owner as UIDocumentRootElement)?.uiRenderer;
            if (uiRenderer != null)
                return !uiRenderer.enabled || !uiRenderer.gameObject.activeInHierarchy;

            var panelRenderer = (owner as PanelRendererRootElement)?.panelRenderer;
            if (panelRenderer != null)
                return !panelRenderer.enabled || !panelRenderer.gameObject.activeInHierarchy;

            return false;
        }

        void ResetScreenSpaceMaterials()
        {
            foreach (Material material in m_ScreenSpaceAlteredMaterials)
            {
                if (material == null)
                    continue;

                material.DisableKeyword(Shaders.k_ForceGammaKeyword);
                material.SetFloat(s_SkipGammaConversionID, 0f);
                material.DisableKeyword(Shaders.k_TextureSlotCount1);
                material.DisableKeyword(Shaders.k_TextureSlotCount2);
                material.DisableKeyword(Shaders.k_TextureSlotCount4);
                material.DisableKeyword(Shaders.k_ForceRenderTypeSolid);
                material.DisableKeyword(Shaders.k_ForceRenderTypeTextured);
                material.DisableKeyword(Shaders.k_ForceRenderTypeText);
                material.DisableKeyword(Shaders.k_ForceRenderTypeSvgGradient);
            }

            m_ScreenSpaceAlteredMaterials.Clear();
        }

        // True when the target is projected into the 2D slice of RenderSingleTree rather than the camera's depth range.
        // A nested tree is always drawn into that slice, even on a world-space panel: its texture is composited flat,
        // so a Z kept as geometry would only fall outside the slice and be clipped.
        bool FlattensDepth(EvaluationFlags flags)
        {
            return isFlat || (flags & EvaluationFlags.IsRenderingNestedTreeRT) != 0;
        }

        private void InitializeConstantProperties(MaterialPropertyBlock constantProps, Texture gradientSettings, ShaderInfoAllocator shaderInfoAllocator, bool flattenDepth)
        {
            constantProps.SetFloat(s_FlattenDepthID, flattenDepth ? 1.0f : 0.0f);
            if (gradientSettings != null)
                constantProps.SetTexture(s_GradientSettingsTexID, gradientSettings);
            if (shaderInfoAllocator != null)
            {
                Texture shaderInfo = shaderInfoAllocator.atlas;
                if (shaderInfo != null)
                    constantProps.SetTexture(s_ShaderInfoTexID, shaderInfo);

                if (shaderInfoAllocator.usePageTableConstantBuffer)
                {
                    GraphicsBuffer pageTables = shaderInfoAllocator.GetPageTableConstantBuffer();
                    constantProps.SetConstantBuffer(s_PageTablesID, pageTables, 0, ShaderInfoAllocator.kPageTableSizeBytes);
                }
                else
                {
                    // Less efficient: the tables must be copied out of their native storage, and the arrays stored
                    // in the property block can be uploaded many times (e.g. once per root PanelRenderer in world-space)
                    constantProps.SetVectorArray(s_XformPagePosID,    shaderInfoAllocator.CopyTransformPagePositions());
                    constantProps.SetVectorArray(s_ClipPagePosID,     shaderInfoAllocator.CopyClipRectPagePositions());
                    constantProps.SetVectorArray(s_OpacityPagePosID,  shaderInfoAllocator.CopyOpacityPagePositions());
                    constantProps.SetVectorArray(s_ColorPagePosID,    shaderInfoAllocator.CopyColorPagePositions());
                    constantProps.SetVectorArray(s_TextCorePagePosID, shaderInfoAllocator.CopyTextCorePagePositions());
                    constantProps.SetVectorArray(s_ElementInfoPagePosID, shaderInfoAllocator.CopyElementInfoPagePositions());
                }
            }
        }

        private void SetupCommandList(ref EvaluationState st, Texture gradientSettings, ShaderInfoAllocator shaderInfoAllocator, CommandFlags commandFlags)
        {
            if (st.commandListOwner == null)
                // This is the default command list. Ignore material changes.
                return;

            CommandList cmdList = m_CommandListManager.GetOrCreateCommandList(st.commandListOwner, st.material, commandFlags);
            InitializeConstantProperties(cmdList.constantProps, gradientSettings, shaderInfoAllocator, FlattensDepth(st.flags));

            st.activeCommandList = cmdList;

            // When a CommandList is used, we should not be modifying the batchprops,
            // only those owned by the CommandList will be filled at execution time.
            st.constantProps = null;
            st.batchProps = null;

            st.flags |= EvaluationFlags.MustApplyBatchProps | EvaluationFlags.MustApplyStencil;

            m_TextureSlotManager.Reset();
        }

        unsafe void UpdateFenceValue()
        {
            uint newFenceVal = Utility.InsertCPUFence();
            fixed(uint* fence = &m_Fences[(int)(m_FrameIndex % m_Fences.Length)])
            {
                for (;;)
                {
                    uint curFenceVal = *fence;
                    if (((int)(newFenceVal - curFenceVal)) <= 0) // This is the same test as in GfxDeviceWorker::WaitOnCPUFence(). Handles wrap around.
                        break; // Our newFenceVal is already older than the current one, so keep the current
                    int cmpOldVal = System.Threading.Interlocked.CompareExchange(ref *((int*)fence), (int)newFenceVal, (int)curFenceVal);
                    if (cmpOldVal == curFenceVal)
                        break; // The exchange succeeded, now newFenceVal is stored atomically in (*fence)
                }
            }
        }

        unsafe void KickRanges(DrawBufferRange* ranges, ref int rangesReady, ref int rangesStart, int rangesCount, Page curPage, CommandList commandList, KickRangesReason kickReason)
        {
            Debug.Assert(rangesReady > 0);

            if (rangesStart + rangesReady <= rangesCount)
            {
                DrawRanges(curPage.indices.gpuData, curPage.vertices.gpuData, PtrToSlice<DrawBufferRange>(ranges + rangesStart, rangesReady), commandList, kickReason);
                m_DrawStats.drawRangeCallCount++;
            }
            else
            {
                // Less common: the range buffer wraps. The reason applies to the first half (the
                // boundary with the previous batch); the second half is a continuation.
                int firstRangeCount = rangesCount - rangesStart;
                int secondRangeCount = rangesReady - firstRangeCount;
                DrawRanges(curPage.indices.gpuData, curPage.vertices.gpuData, PtrToSlice<DrawBufferRange>(ranges + rangesStart, firstRangeCount), commandList, kickReason);
                DrawRanges(curPage.indices.gpuData, curPage.vertices.gpuData, PtrToSlice<DrawBufferRange>(ranges, secondRangeCount), commandList, KickRangesReason.None);

                m_DrawStats.drawRangeCallCount += 2;
            }

            rangesStart = (rangesStart + rangesReady) & (rangesCount - 1);
            rangesReady = 0;
        }

        unsafe void DrawRanges(Utility.GPUBuffer ib, Utility.GPUBuffer vb, NativeSlice<DrawBufferRange> ranges, CommandList commandList, KickRangesReason kickReason)
        {
            if (commandList != null)
                commandList.DrawRanges(ib, vb, ranges, kickReason);
            else
            {
                IntPtr vStream = vb.BufferPointer;
                Utility.DrawRanges(ib.BufferPointer, &vStream, 1, new IntPtr(ranges.GetUnsafePtr()), ranges.Length, m_VertexDecl, kickReason);
            }
        }

        // Used for testing purposes only (e.g. performance test warmup)
        internal void WaitOnAllCpuFences()
        {
            for (int i = 0; i < m_Fences.Length; ++i)
                WaitOnCpuFence(m_Fences[i]);
        }

        void WaitOnCpuFence(uint fence)
        {
            if (fence != 0 && !Utility.CPUFencePassed(fence))
            {
                using (s_MarkerFence.Auto())
                {
                    Utility.WaitForCPUFencePassed(fence);
                }
            }
        }

        public void AdvanceFrame()
        {
            m_RenderingInProgress = false;

            using (s_MarkerAdvanceFrame.Auto())
            {

                m_FrameIndex++;

                m_DrawStats.currentFrameIndex = (int)m_FrameIndex;

                {
                    int fenceIndex = (int)(m_FrameIndex % m_Fences.Length);
                    uint fence = m_Fences[fenceIndex];
                    WaitOnCpuFence(fence);
                    m_Fences[fenceIndex] = 0;
                }

                m_CommandListManager.AdvanceFrame();
                m_MeshManager.AdvanceFrame();

                foreach (var mesh in m_MeshesPendingFree)
                    Free(mesh);

                m_MeshesPendingFree.Clear();

            }
        }

        internal static void PrepareForGfxDeviceRecreate()
        {
            m_ActiveDeviceCount += 1; // Don't let the count reach 0 and unsubscribe from GfxDeviceRecreate
        }

        internal static void WrapUpGfxDeviceRecreate() { m_ActiveDeviceCount -= 1; }
        [VisibleToOtherModules("UnityEditor.VectorGraphicsModule")]
        internal static void FlushAllPendingDeviceDisposes()
        {
            Utility.SyncRenderThread();
            ProcessDeviceFreeQueue();
        }

        internal struct AllocationStatistics
        {
            public struct PageStatistics { internal HeapStatistics vertices, indices; }
            public PageStatistics[] pages;
            public int[] freesDeferred;
        }

        internal AllocationStatistics GatherAllocationStatistics()
        {
            return m_MeshManager.GatherAllocationStatistics();
        }

        string IPooledNativeStore.storeName => "RendererPages";

        long IPooledNativeStore.GetBytesReserved() => GetPageBytes(false);

        long IPooledNativeStore.GetBytesUsed() => GetPageBytes(true);

        void IPooledNativeStore.ReleasePendingSlots()
        {
            // A freed mesh gives its range back once its GPU fence has passed
        }

        long GetPageBytes(bool allocatedOnly)
        {
            if (m_MeshManager == null)
                return 0;

            var bytes = 0L;
            foreach (var page in m_MeshManager.GatherAllocationStatistics().pages)
            {
                var vertices = allocatedOnly ? page.vertices.allocatedSize : page.vertices.totalSize;
                var indices = allocatedOnly ? page.indices.allocatedSize : page.indices.totalSize;
                bytes += vertices * (long)vertexStride + indices * (long)sizeof(ushort);
            }
            return bytes;
        }

        [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
        static KickRangesReason KickReasonForNonDrawCommand(CommandType type)
        {
            switch (type)
            {
                case CommandType.Immediate:
                case CommandType.ImmediateCull:
                case CommandType.GenerateBackdropFilterTexture:
                    return KickRangesReason.ImmediateCommand;
                case CommandType.CutRenderChain:
                    return KickRangesReason.RenderChainCut;
                case CommandType.PushDefaultMaterial:
                case CommandType.PopDefaultMaterial:
                    return KickRangesReason.DefaultMaterialChange;
                case CommandType.PushScissor:
                case CommandType.PopScissor:
                    return KickRangesReason.ScissorChange;
                case CommandType.PushView:
                case CommandType.PopView:
                    return KickRangesReason.ViewChange;
                default:
                    return KickRangesReason.None;
            }
        }

        internal struct DrawStatistics
        {
            public int currentFrameIndex;
            public uint totalIndices;
            public uint totalVertices;
            public uint commandCount;
            public uint skippedCommandCount;
            public uint drawCommandCount;
            public uint disableCommandCount;
            public uint materialSetCount;
            public uint drawRangeCount;
            public uint drawRangeCallCount;
            public uint immediateDraws;
            public uint stencilRefChanges;
        }
        internal DrawStatistics GatherDrawStatistics() { return m_DrawStats; }


        #region Internals

        public static void ProcessDeviceFreeQueue()
        {
            using (s_MarkerFree.Auto())
            {

                if (m_SynchronousFree)
                    Utility.SyncRenderThread();

                var freeNode = m_DeviceFreeQueue.First;
                while (freeNode != null)
                {
                    if (!Utility.CPUFencePassed(freeNode.Value.handle))
                        break;
                    freeNode.Value.Dispose();
                    m_DeviceFreeQueue.RemoveFirst();
                    freeNode = m_DeviceFreeQueue.First;
                }

                // After synchronizing with the render thread, all cpu fences should pass.
                Debug.Assert(!m_SynchronousFree || m_DeviceFreeQueue.Count == 0);

                if (m_ActiveDeviceCount == 0 && m_SubscribedToNotifications)
                {
                    Utility.NotifyOfUIREvents(false);
                    m_SubscribedToNotifications = false;
                }

            }
        }

        private static void OnEngineUpdateGlobal()
        {
            ProcessDeviceFreeQueue();
        }

        private static void OnFlushPendingResources()
        {
            m_SynchronousFree = true;
            ProcessDeviceFreeQueue();
        }

        // Real teardown on code reload (not just zeroing the statics): synchronously free the queued
        // devices to release their GPU resources, and unregister the native UIR callback.
        static void OnCodeReloadCleanup()
        {
            m_SynchronousFree = true;
            ProcessDeviceFreeQueue();
            m_SynchronousFree = false;

            if (m_SubscribedToNotifications)
            {
                Utility.NotifyOfUIREvents(false);
                m_SubscribedToNotifications = false;
            }
            m_ActiveDeviceCount = 0;
        }

        #endregion // Internals
    }
}
