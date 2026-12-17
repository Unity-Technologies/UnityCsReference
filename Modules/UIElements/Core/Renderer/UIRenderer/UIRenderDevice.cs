// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

//#define RD_DIAGNOSTICS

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
        internal uint triangleCount; // Can be less than the actual indices if only a portion of the allocation is used
        internal Page allocPage;
        internal uint allocTime; // Frame this mesh was allocated/updated
        internal uint updateAllocID; // If not 0, the alloc here points to a temporary location managed by an update record with the said ID
    }

    [VisibleToOtherModules("UnityEditor.VectorGraphicsModule")]
    class UIRenderDevice : IDisposable
    {
        public static class Testing
        {
            public static CommandListManager GetCommandListManager(UIRenderDevice device) => device.m_CommandListManager;

            public static int GetDeviceFreeQueueCount() => m_DeviceFreeQueue.Count;
        }

        internal struct AllocToUpdate
        {
            public uint id; // Never 0
            public uint allocTime; // Frame this update was registered
            public MeshHandle meshHandle;
            public Alloc permAllocVerts, permAllocIndices;
            public Page permPage;
            public bool copyBackIndices;
        }

        struct AllocToFree
        {
            public Alloc alloc;
            public Page page;
            public bool vertices;
        }

        struct DeviceToFree
        {
            public UInt32 handle;
            public Page page;
            public CommandListManager commandListManager;

            public void Dispose()
            {
                while (page != null)
                {
                    Page pageToDispose = page;
                    page = page.next;
                    pageToDispose.Dispose();
                }

                commandListManager.Dispose();
            }
        }

        internal const uint k_MaxQueuedFrameCount = 4; // Support drivers queuing up to 4 frames
        internal const int k_PruneEmptyPageFrameCount = 60; // Empty pages will be pruned if they are empty for x consecutive frames.

        IntPtr m_DefaultStencilState;
        IntPtr m_VertexDecl;
        Page m_FirstPage;
        uint m_NextPageVertexCount;
        uint m_LargeMeshVertexCount;
        float m_IndexToVertexCountRatio;
        List<List<AllocToFree>> m_DeferredFrees;
        List<List<AllocToUpdate>> m_Updates;
        List<MeshHandle> m_MeshesPendingFree;
        CommandListManager m_CommandListManager;
        UInt32[] m_Fences;
        MaterialPropertyBlock m_ConstantProps; // Properties that are constant throughout the evaluation of the commands
        MaterialPropertyBlock m_BatchProps;
        uint m_FrameIndex;
        uint m_NextUpdateID = 1; // For the current frame only, 0 is not an accepted value here
        DrawStatistics m_DrawStats;
        bool m_RenderingInProgress;

        readonly LinkedPool<MeshHandle> m_MeshHandles = new LinkedPool<MeshHandle>(() => new MeshHandle(), mh => {});
        readonly DrawParams m_DrawParams = new DrawParams();
        readonly TextureSlotManager m_TextureSlotManager = new TextureSlotManager();
        HashSet<Material> m_ScreenSpaceAlteredMaterials = new();
        static LinkedList<DeviceToFree> m_DeviceFreeQueue = new LinkedList<DeviceToFree>();   // Not thread safe for now
        static int m_ActiveDeviceCount = 0; // Not thread safe for now
        static bool m_SubscribedToNotifications; // Not thread safe for now
        static bool m_SynchronousFree; // This is set on domain unload or app quit, so it is irreversible

        static readonly int s_GradientSettingsTexID = Shader.PropertyToID("_GradientSettingsTex");
        static readonly int s_ShaderInfoTexID = Shader.PropertyToID("_ShaderInfoTex");
        static ProfilerMarker s_MarkerAllocate = new ProfilerMarker("UIR.Allocate");
        static ProfilerMarker s_MarkerFree = new ProfilerMarker("UIR.Free");
        static ProfilerMarker s_MarkerAdvanceFrame = new ProfilerMarker("UIR.AdvanceFrame");
        static ProfilerMarker s_MarkerFence = new ProfilerMarker("UIR.WaitOnFence");
        static ProfilerMarker s_MarkerBeforeDraw = new ProfilerMarker("UIR.BeforeDraw");

        internal static uint maxVerticesPerPage => 0xFFFF; // On DX11, 0xFFFF is an invalid index (associated to primitive restart). With size = 0xFFFF last index is 0xFFFE    cases:1259449
        internal bool breakBatches { get; set; }
        internal bool isFlat { get; }
        internal bool forceGammaRendering { get; }

        // TODO: It is now an insufficient condition to determine if we use command lists or not
        // (nested render trees do not use command lists)
        internal uint frameIndex => m_FrameIndex;


        static UIRenderDevice()
        {
            UIR.Utility.EngineUpdate += OnEngineUpdateGlobal;
            UIR.Utility.FlushPendingResources += OnFlushPendingResources;
        }

        public UIRenderDevice(uint initialVertexCapacity = 0, uint initialIndexCapacity = 0, bool isFlat = true, bool forceGammaRendering = false)
        {
            Debug.Assert(!m_SynchronousFree); // Shouldn't create render devices when the app is quitting or domain-unloading
            Debug.Assert(k_PruneEmptyPageFrameCount > k_MaxQueuedFrameCount); // To prevent pending updates from attempting to access a pruned page.
            if (m_ActiveDeviceCount++ == 0)
            {
                if (!m_SubscribedToNotifications)
                {
                    Utility.NotifyOfUIREvents(true);
                    m_SubscribedToNotifications = true;
                }
            }

            this.isFlat = isFlat;
            this.forceGammaRendering = forceGammaRendering;

            m_NextPageVertexCount = Math.Max(initialVertexCapacity/2, 2048); // No less than 4k vertices (doubled from 2k effectively when the first page is allocated)
            m_LargeMeshVertexCount = m_NextPageVertexCount;
            m_IndexToVertexCountRatio = (float)initialIndexCapacity / (float)initialVertexCapacity;
            m_IndexToVertexCountRatio = Mathf.Max(m_IndexToVertexCountRatio, 2);

            m_DeferredFrees = new List<List<AllocToFree>>((int)k_MaxQueuedFrameCount);
            m_Updates = new List<List<AllocToUpdate>>((int)k_MaxQueuedFrameCount);
            m_MeshesPendingFree = new();
            for (int i = 0; i < k_MaxQueuedFrameCount; i++)
            {
                m_DeferredFrees.Add(new List<AllocToFree>());
                m_Updates.Add(new List<AllocToUpdate>());
            }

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
        }

        void InitVertexDeclaration()
        {
            var vertexDecl = new VertexAttributeDescriptor[]
            {
                // Vertex position first
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),

                // The UINT32 color
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),

                // The UV and LayoutUV
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),

                // TransformID page coordinate (XY), ClipRectID page coordinate (ZW), packed into a Color32
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4),

                // In-page index for (TransformID, ClipRectID, OpacityID, TextCoreID)
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.UNorm8, 4),

                // Flags (vertex type), all packed into a Color32
                new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.UNorm8, 4),

                // OpacityID page coordinate (XY), Color-page/TextCore-setting (16-bit encoded in ZW), packed into a Color32
                new VertexAttributeDescriptor(VertexAttribute.TexCoord4, VertexAttributeFormat.UNorm8, 4),

                // SVG (16-bit encoded in XY), packed into a Color32
                new VertexAttributeDescriptor(VertexAttribute.TexCoord5, VertexAttributeFormat.UNorm8, 4),

                // Circle arcs
                new VertexAttributeDescriptor(VertexAttribute.TexCoord6, VertexAttributeFormat.Float32, 4),

                // TextureID, to represent integers from 0 to 2048
                // Float32 is overkill for the time being but it avoids conversion issues on GLES2 and metal. We should
                // use a Float16 instead but this isn't a trivial because C# doesn't have a native "half" datatype.
                new VertexAttributeDescriptor(VertexAttribute.TexCoord7, VertexAttributeFormat.Float32, 1)
            };
            m_VertexDecl = Utility.GetVertexDeclaration(vertexDecl);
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
                m_CommandListManager.ResetUIRendererDrawCallData();

                DeviceToFree free = new DeviceToFree
                {
                    handle = Utility.InsertCPUFence(),
                    page = m_FirstPage,
                    commandListManager = m_CommandListManager
                };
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

        public MeshHandle Allocate(uint vertexCount, uint indexCount, out NativeSlice<Vertex> vertexData, out NativeSlice<UInt16> indexData, out UInt16 indexOffset)
        {
            Debug.Assert(!m_RenderingInProgress);
            MeshHandle meshHandle = m_MeshHandles.Get();
            meshHandle.triangleCount = indexCount / 3;
            Allocate(meshHandle, vertexCount, indexCount, out vertexData, out indexData, false);
            indexOffset = (UInt16)meshHandle.allocVerts.start;
            return meshHandle;
        }

        public void Update(MeshHandle mesh, uint vertexCount, out NativeSlice<Vertex> vertexData)
        {
            Debug.Assert(!m_RenderingInProgress);
            Debug.Assert(mesh.allocVerts.size >= (uint)vertexCount);
            if (mesh.allocTime == m_FrameIndex)
            {
                // Update right after allocation and the GPU hasn't used the data yet.. update same allocation
                vertexData = mesh.allocPage.vertices.cpuData.Slice((int)mesh.allocVerts.start, (int)vertexCount);
                return;
            }

            uint oldIndexOffset = mesh.allocVerts.start; // Cache this before it gets modified in the call to Update below
            NativeSlice<UInt16> oldIndexData = new NativeSlice<UInt16>(mesh.allocPage.indices.cpuData, (int)mesh.allocIndices.start, (int)mesh.allocIndices.size);
            UInt16 indexOffset;
            NativeSlice<UInt16> indexData;
            AllocToUpdate allocToUpdate;
            UpdateAfterGPUUsedData(mesh, vertexCount, mesh.allocIndices.size, out vertexData, out indexData, out indexOffset, out allocToUpdate, false);

            // Carry original indices, but repoint them at the new vertices
            int indexCount = (int)mesh.allocIndices.size;
            int indexDifference = (int)indexOffset - (int)oldIndexOffset;
            for (int i = 0; i < indexCount; i++)
                indexData[i] = (UInt16)(oldIndexData[i] + indexDifference);
        }

        public void Update(MeshHandle mesh, uint vertexCount, uint indexCount, out NativeSlice<Vertex> vertexData, out NativeSlice<UInt16> indexData, out UInt16 indexOffset)
        {
            Debug.Assert(!m_RenderingInProgress);
            Debug.Assert(mesh.allocVerts.size >= (uint)vertexCount);
            Debug.Assert(mesh.allocIndices.size >= (uint)indexCount);
            if (mesh.allocTime == m_FrameIndex)
            {
                // Update right after allocation and the GPU hasn't used the data yet.. update same allocation
                vertexData = mesh.allocPage.vertices.cpuData.Slice((int)mesh.allocVerts.start, (int)vertexCount);
                indexData = mesh.allocPage.indices.cpuData.Slice((int)mesh.allocIndices.start, (int)indexCount);
                indexOffset = (UInt16)mesh.allocVerts.start;

                // Case 1419340, having a nudge update, followed by a visuals update which causes a winding order change
                // was not working because the copyBackIndices flag was left to "false".
                UpdateCopyBackIndices(mesh, true);

                return;
            }

            AllocToUpdate allocToUpdate;
            UpdateAfterGPUUsedData(mesh, vertexCount, indexCount, out vertexData, out indexData, out indexOffset, out allocToUpdate, true);
        }

        void UpdateCopyBackIndices(MeshHandle mesh, bool copyBackIndices)
        {
            if (mesh.updateAllocID == 0)
                return; // Not a alloc update

            int activeUpdateIndex = (int)(mesh.updateAllocID - 1); // -1 since 1 is the first update id in a frame
            var updates = ActiveUpdatesForMeshHandle(mesh);
            var update = updates[activeUpdateIndex];
            update.copyBackIndices = true;
            updates[activeUpdateIndex] = update;
        }

        internal List<AllocToUpdate> ActiveUpdatesForMeshHandle(MeshHandle mesh) // Internal for tests
        {
            return m_Updates[(int)mesh.allocTime % m_Updates.Count];
        }

        bool TryAllocFromPage(Page page, uint vertexCount, uint indexCount, ref Alloc va, ref Alloc ia, bool shortLived)
        {
            va = page.vertices.allocator.Allocate((uint)vertexCount, shortLived);
            if (va.size != 0)
            {
                ia = page.indices.allocator.Allocate((uint)indexCount, shortLived);
                if (ia.size != 0)
                    return true;

                page.vertices.allocator.Free(va); // There is space for the vertices, but not for the indices
                va.size = 0;
            }
            return false;
        }

        void Allocate(MeshHandle meshHandle, uint vertexCount, uint indexCount, out NativeSlice<Vertex> vertexData, out NativeSlice<UInt16> indexData, bool shortLived)
        {
            Debug.Assert(!m_RenderingInProgress);

            s_MarkerAllocate.Begin();

            Page page = null;
            Alloc va = new Alloc(), ia = new Alloc();


            if (vertexCount <= m_LargeMeshVertexCount)
            {
                // Search for a page that will accept this allocation
                if (m_FirstPage != null)
                {
                    page = m_FirstPage;
                    for (;;)
                    {
                        if (TryAllocFromPage(page, (uint)vertexCount, (uint)indexCount, ref va, ref ia, shortLived) || (page.next == null))
                            break;
                        else page = page.next;
                    }
                }

                if (ia.size == 0)
                {
                    m_NextPageVertexCount <<= 1; // Double the vertex count
                    m_NextPageVertexCount = Math.Max(m_NextPageVertexCount, vertexCount * 2);
                    m_NextPageVertexCount = Math.Min(m_NextPageVertexCount, maxVerticesPerPage);  // Stay below 64k for 16-bit indices
                    uint newPageIndexCount = (uint)(m_NextPageVertexCount * m_IndexToVertexCountRatio + 0.5f);
                    newPageIndexCount = Math.Max(newPageIndexCount, (uint)(indexCount * 2));
                    Debug.Assert(page?.next == null); // page MUST be the last page in the list, but can be null
                    page = new Page(m_NextPageVertexCount, newPageIndexCount, k_MaxQueuedFrameCount);
                    // Link this new page to the head of the list so next allocations have more chance of succeeding rather than scanning through all pages to land in this page
                    page.next = m_FirstPage;
                    m_FirstPage = page;
                    va = page.vertices.allocator.Allocate((uint)vertexCount, shortLived);
                    ia = page.indices.allocator.Allocate((uint)indexCount, shortLived);
                    Debug.Assert(va.size != 0);
                    Debug.Assert(ia.size != 0);

                }
            }
            else
            {
                // Search for an empty page that offers the best fit.
                Page current = m_FirstPage;
                Page lastPage = m_FirstPage;
                int bestFitExtraVertices = int.MaxValue;
                while (current != null)
                {
                    int extraVertices = current.vertices.cpuData.Length - (int)vertexCount;
                    int extraIndices = current.indices.cpuData.Length - (int)indexCount;
                    if (current.isEmpty && extraVertices >= 0 && extraIndices >= 0 && extraVertices < bestFitExtraVertices)
                    {
                        // The page is empty and large enough and wastes less vertices.
                        page = current;
                        bestFitExtraVertices = extraVertices;
                    }

                    lastPage = current;
                    current = current.next;
                }

                if (page == null)
                {
                    // If we want to do an allocation larger than the maximum the render device support,
                    // we allocate a small page and let the alloc fails.
                    // The page itself is not going to be usable and will be feed after 60 frames.
                    // This is done because because the page is required when creating the native slice
                    var pageVertexCount = (vertexCount > maxVerticesPerPage) ? 2 : vertexCount;
                    Debug.Assert(vertexCount <= maxVerticesPerPage, "Requested Vertex count is above the limit. Alloc will fail.");

                    // A huge mesh, push it to a page of its own. Put this page at the end so it won't be queried often
                    page = new Page((uint)pageVertexCount, (uint)indexCount, k_MaxQueuedFrameCount);
                    if (lastPage != null)
                        lastPage.next = page;
                    else m_FirstPage = page;
                }

                va = page.vertices.allocator.Allocate((uint)vertexCount, shortLived);
                ia = page.indices.allocator.Allocate((uint)indexCount, shortLived);

            }


            Debug.Assert(va.size == vertexCount, "Vertices allocated != Vertices requested");
            Debug.Assert(ia.size == indexCount, "Indices allocated != Indices requested");

            // If the allocated VB or IB has a different size than expected, both are invalidated.
            // The user may check one buffer size but not the other.
            if (va.size != vertexCount || ia.size != indexCount)
            {
                if (va.handle != null)
                    page.vertices.allocator.Free(va);
                if (ia.handle != null)
                    page.vertices.allocator.Free(ia);

                ia = new Alloc();
                va = new Alloc();
            }

            page.vertices.RegisterUpdate(va.start, va.size);
            page.indices.RegisterUpdate(ia.start, ia.size);

            vertexData = new NativeSlice<Vertex>(page.vertices.cpuData, (int)va.start, (int)va.size);
            indexData = new NativeSlice<UInt16>(page.indices.cpuData, (int)ia.start, (int)ia.size);

            meshHandle.allocPage = page;
            meshHandle.allocVerts = va;
            meshHandle.allocIndices = ia;
            meshHandle.allocTime = m_FrameIndex;

            s_MarkerAllocate.End();
        }

        void UpdateAfterGPUUsedData(MeshHandle mesh, uint vertexCount, uint indexCount, out NativeSlice<Vertex> vertexData, out NativeSlice<UInt16> indexData, out UInt16 indexOffset, out AllocToUpdate allocToUpdate, bool copyBackIndices)
        {
            allocToUpdate = new AllocToUpdate()
            { id = m_NextUpdateID++, allocTime = m_FrameIndex, meshHandle = mesh, copyBackIndices = copyBackIndices };
            Debug.Assert(m_NextUpdateID > 0); // Wrapped-around 4 billion in one frame?!

            // Replace the update record that is currently active on the mesh (if present)
            if (mesh.updateAllocID == 0)
            {
                allocToUpdate.permAllocVerts = mesh.allocVerts;
                allocToUpdate.permAllocIndices = mesh.allocIndices;
                allocToUpdate.permPage = mesh.allocPage;
            }
            else
            {
                int activeUpdateIndex = (int)(mesh.updateAllocID - 1); // -1 since 1 is the first update id in a frame
                var updates = m_Updates[(int)mesh.allocTime % m_Updates.Count];
                var oldUpdate = updates[activeUpdateIndex];
                Debug.Assert(oldUpdate.id == mesh.updateAllocID);

                allocToUpdate.copyBackIndices |= oldUpdate.copyBackIndices;
                allocToUpdate.permAllocVerts = oldUpdate.permAllocVerts;
                allocToUpdate.permAllocIndices = oldUpdate.permAllocIndices;
                allocToUpdate.permPage = oldUpdate.permPage;
                oldUpdate.allocTime = 0xFFFFFFFF; // Effectively disable the old update
                updates[activeUpdateIndex] = oldUpdate;

                var queueToFree = m_DeferredFrees[(int)(m_FrameIndex % (uint)m_DeferredFrees.Count)];
                queueToFree.Add(new AllocToFree() { alloc = mesh.allocVerts, page = mesh.allocPage, vertices = true });
                queueToFree.Add(new AllocToFree() { alloc = mesh.allocIndices, page = mesh.allocPage, vertices = false });
            }

            // Try to allocate from the same page, if we fail, we revert to the general case
            if (TryAllocFromPage(mesh.allocPage, (uint)vertexCount, (uint)indexCount, ref mesh.allocVerts, ref mesh.allocIndices, true))
            {
                mesh.allocPage.vertices.RegisterUpdate(mesh.allocVerts.start, mesh.allocVerts.size);
                mesh.allocPage.indices.RegisterUpdate(mesh.allocIndices.start, mesh.allocIndices.size);
            }
            else Allocate(mesh, vertexCount, indexCount, out vertexData, out indexData, true);

            mesh.triangleCount = indexCount / 3;
            mesh.updateAllocID = allocToUpdate.id; // Own the update for the mesh
            mesh.allocTime = allocToUpdate.allocTime;

            m_Updates[(int)(m_FrameIndex % m_Updates.Count)].Add(allocToUpdate);

            vertexData = new NativeSlice<Vertex>(mesh.allocPage.vertices.cpuData, (int)mesh.allocVerts.start, (int)vertexCount);
            indexData = new NativeSlice<UInt16>(mesh.allocPage.indices.cpuData, (int)mesh.allocIndices.start, (int)indexCount);
            indexOffset = (UInt16)mesh.allocVerts.start;
        }

        public void Free(MeshHandle mesh)
        {
            if (m_RenderingInProgress)
            {
                // Defer mesh free until frame rendering completes
                m_MeshesPendingFree.Add(mesh);
                return;
            }

            if (mesh.updateAllocID != 0) // Is there an update over this mesh
            {
                int activeUpdateIndex = (int)(mesh.updateAllocID - 1); // -1 since 1 is the first update id in a frame
                var updates = m_Updates[(int)mesh.allocTime % m_Updates.Count];
                var oldUpdate = updates[activeUpdateIndex];
                Debug.Assert(oldUpdate.id == mesh.updateAllocID);

                var queueToFree = m_DeferredFrees[(int)(m_FrameIndex % (uint)m_DeferredFrees.Count)];
                queueToFree.Add(new AllocToFree() { alloc = oldUpdate.permAllocVerts, page = oldUpdate.permPage, vertices = true });
                queueToFree.Add(new AllocToFree() { alloc = oldUpdate.permAllocIndices, page = oldUpdate.permPage, vertices = false });
                queueToFree.Add(new AllocToFree() { alloc = mesh.allocVerts, page = mesh.allocPage, vertices = true });
                queueToFree.Add(new AllocToFree() { alloc = mesh.allocIndices, page = mesh.allocPage, vertices = false });

                oldUpdate.allocTime = 0xFFFFFFFF; // Effectively disable the old update
                updates[activeUpdateIndex] = oldUpdate;
            }
            else if (mesh.allocTime != m_FrameIndex) // Was it potentially used by the GPU?
            {
                int queueIndex = (int)(m_FrameIndex % (uint)m_DeferredFrees.Count);
                m_DeferredFrees[queueIndex].Add(new AllocToFree() { alloc = mesh.allocVerts, page = mesh.allocPage, vertices = true });
                m_DeferredFrees[queueIndex].Add(new AllocToFree() { alloc = mesh.allocIndices, page = mesh.allocPage, vertices = false });
            }
            else
            {
                // Freeing in the same frame the allocation happened, totally redundant. As the GPU didn't use this data, we don't need to defer the free
                mesh.allocPage.vertices.allocator.Free(mesh.allocVerts);
                mesh.allocPage.indices.allocator.Free(mesh.allocIndices);
            }

            mesh.allocVerts = new Alloc();
            mesh.allocIndices = new Alloc();
            mesh.allocPage = null;
            mesh.updateAllocID = 0;
            m_MeshHandles.Return(mesh);

        }

        public void OnFrameRenderingBegin()
        {
            m_RenderingInProgress = true;

            m_DrawStats = new DrawStatistics();
            m_DrawStats.currentFrameIndex = (int)m_FrameIndex;

            s_MarkerBeforeDraw.Begin();

            // Send changes
            Page page = m_FirstPage;
            while (page != null)
            {
                page.vertices.SendUpdates();
                page.indices.SendUpdates();
                page = page.next;
            }
            s_MarkerBeforeDraw.End();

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
            IsRenderingNestedTreeRT = 1 << 10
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
        void ApplyDrawCommandState(RenderChainCommand cmd, int textureSlot, Material newMat, bool newMatDiffers, MaterialPropertyBlock userProps, EvaluationFlags defaultTextureSlotCountFlags, bool kickRanges, Texture gradientSettings, Texture shaderInfo, ref EvaluationState st)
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

                // Add another material to the current owner
                if ((st.flags & EvaluationFlags.IsSerializing) != 0)
                    SetupCommandList(ref st, gradientSettings, shaderInfo, cmd.flags);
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
            Texture shaderInfo,
            Rect? scissor,
            Vector2 boundsMin,
            float pixelsPerPoint,
            bool isSerializing,
            TextureSlotCount defaultTextureSlotCount,
            bool isRenderingNestedTreeRT,
            ref Exception immediateException)
        {
            Utility.ProfileDrawChainBegin();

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
                InitializeConstantProperties(st.constantProps, gradientSettings, shaderInfo);
                st.batchProps = m_BatchProps;
                st.batchProps.Clear();
            }

            var drawParams = m_DrawParams;
            drawParams.Reset();
            drawParams.boundsMin = boundsMin;

            RenderChainCommand.PushScissor(drawParams, scissor ?? DrawParams.k_UnlimitedRect, pixelsPerPoint);

            m_TextureSlotManager.Reset();
            m_TextureSlotManager.StartNewBatch((int)defaultTextureSlotCount);

            MaterialPropertyBlock userProps = null;

            while (head != null)
            {
                if (head.type == CommandType.BeginDisable)
                {
                    m_DrawStats.commandCount++;
                    disableCounter++;
                    head = head.next;
                    continue;
                }

                if (head.type == CommandType.EndDisable)
                {
                    m_DrawStats.commandCount++;
                    disableCounter--;
                    head = head.next;
                    continue;
                }

                if (disableCounter > 0)
                {
                    m_DrawStats.skippedCommandCount++;
                    head = head.next;
                    continue;
                }

                m_DrawStats.drawCommandCount += (head.type == CommandType.Draw ? 1u : 0u);

                bool isLastRange = curDrawRange.indexCount > 0 && rangesReady == rangesCount - 1;
                bool stashRange = false; // Should we close the contiguous draw range that we had before this command (if any)?
                bool kickRanges = false; // Should we draw all the ranges that we had accumulated so far?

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
                    // Do we change the state by forcing a different render type?
                    uint forcedRenderTypeFromState = ((uint)(st.flags & EvaluationFlags.ForceRenderTypeBits)) >> (int)EvaluationFlags.ForceRenderTypeBitOffset;
                    uint forcedRenderTypeFromCommand = ((uint)(head.flags & CommandFlags.ForceRenderTypeBits)) >> (int)CommandFlags.ForceRenderTypeBitOffset;

                    // Do we change the state by modifying the texture slot count?
                    bool commandForcesSingleTextureSlot = (head.flags & CommandFlags.ForceSingleTextureSlot) != 0;
                    EvaluationFlags prevTextureSlotCount = st.flags & EvaluationFlags.TextureSlotCountBits;
                    EvaluationFlags nextTextureSlotCount = commandForcesSingleTextureSlot ? EvaluationFlags.TextureSlotCount1 : defaultTextureSlotCountFlags;

                    // Do we change the material?
                    newMat = head.material != null ? head.material : defaultMat;

                    if (forcedRenderTypeFromState != forcedRenderTypeFromCommand || prevTextureSlotCount != nextTextureSlotCount || newMat != st.material)
                    {
                        mustApplyCmdState = true;
                        newMatDiffers = true;
                        stashRange = true;
                        kickRanges = true;
                    }
                    else
                    {
                        if (head.mesh.allocPage != st.curPage)
                        {
                            mustApplyCmdState = true;
                            stashRange = true;
                            kickRanges = true;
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
                                kickRanges = true;
                            }
                        }

                        if (head.stencilRef != st.stencilRef)
                        {
                            mustApplyCmdState = true;
                            stashRange = true;
                            kickRanges = true;
                        }

                        if (stashRange && isLastRange)
                        {
                            // The range we'll close is the last that we can store.
                            // TODO: This only works since ranges are serialized and will break once the ranges are
                            //       truly processed in a multi-threaded fashion without copies. When this happens, a new
                            //       mechanism will need to be implemented to handle the "ranges-buffer-full" condition. For
                            //       the time being, calling KickRanges will make the whole buffer available.
                            kickRanges = true;
                        }
                    }
                }
                else
                {
                    // Skip matching Pop/Push default material commands
                    if (head.type == CommandType.PopDefaultMaterial
                        && head.next?.type == CommandType.PushDefaultMaterial
                        && defaultMat == head.next?.material
                        && userProps == head.next?.userProps)
                    {
                        head = head.next.next;
                        continue;
                    }

                    stashRange = true;
                    kickRanges = true;
                }

                if (doBreakBatches)
                {
                    stashRange = true;
                    kickRanges = true;
                }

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

                    if (mustApplyCmdState)
                        ApplyDrawCommandState(head, textureSlot, newMat, newMatDiffers, userProps, defaultTextureSlotCountFlags, kickRanges, gradientSettings, shaderInfo, ref st);
                    head = head.next;
                    continue;
                }

                // Only the stashed ranges are kicked: curDrawRange will NOT be kicked.
                if (kickRanges)
                {
                    if (rangesReady > 0)
                    {
                        ApplyBatchState(ref st);
                        KickRanges(ranges, ref rangesReady, ref rangesStart, rangesCount, st.curPage, st.activeCommandList);
                    }

                    if (head.type != CommandType.Draw)
                    {
                        if (head.type == CommandType.CutRenderChain)
                        {
                            st.material = null; // Force command list to be created on next draw command
                            st.commandListOwner = head.owner.owner;
                        }

                        if (head.type == CommandType.Immediate || head.type == CommandType.ImmediateCull)
                            ResetScreenSpaceMaterials();

                        head.ExecuteNonDrawMesh(drawParams, pixelsPerPoint, ref immediateException);
                        if (head.type == CommandType.Immediate || head.type == CommandType.ImmediateCull || head.type == CommandType.PopDefaultMaterial || head.type == CommandType.PushDefaultMaterial)
                        {
                            st.material = null; // A value that is unique to force material reset on next draw command
                            st.flags &= ~EvaluationFlags.MustApplyMaterial;
                            m_DrawStats.immediateDraws++;

                            if (head.type == CommandType.PopDefaultMaterial)
                            {
                                int index = drawParams.defaultMaterial.Count - 1;
                                defaultMat = drawParams.defaultMaterial[index];
                                userProps = drawParams.props[index];
                                drawParams.defaultMaterial.RemoveAt(index);
                            }
                            if (head.type == CommandType.PushDefaultMaterial)
                            {
                                drawParams.defaultMaterial.Add(defaultMat);
                                drawParams.props.Add(head.userProps);
                                defaultMat = head.material;
                                userProps = head.userProps;
                            }
                        }
                    }
                } // If kick ranges

                if (head.type == CommandType.Draw && mustApplyCmdState)
                    ApplyDrawCommandState(head, textureSlot, newMat, newMatDiffers, userProps, defaultTextureSlotCountFlags, kickRanges, gradientSettings, shaderInfo, ref st);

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
                KickRanges(ranges, ref rangesReady, ref rangesStart, rangesCount, st.curPage, st.activeCommandList);
            }

            Debug.Assert(disableCounter == 0, "Rendering disabled counter is not 0, indicating a mismatch of commands");

            RenderChainCommand.PopScissor(drawParams, pixelsPerPoint);

            UpdateFenceValue(); // TODO: Replace by GPU fence.

            Utility.ProfileDrawChainEnd();


            if ((st.flags & EvaluationFlags.IsSerializing) != 0)
                m_CommandListManager.EndSerialize();

            ResetScreenSpaceMaterials();
        }

        void ResetScreenSpaceMaterials()
        {
            foreach (Material material in m_ScreenSpaceAlteredMaterials)
            {
                if (material == null)
                    continue;

                material.DisableKeyword(Shaders.k_ForceGammaKeyword);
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

        private void InitializeConstantProperties(MaterialPropertyBlock constantProps, Texture gradientSettings, Texture shaderInfo)
        {
            if (gradientSettings != null)
                constantProps.SetTexture(s_GradientSettingsTexID, gradientSettings);
            if (shaderInfo != null)
                constantProps.SetTexture(s_ShaderInfoTexID, shaderInfo);
        }

        private void SetupCommandList(ref EvaluationState st, Texture gradientSettings, Texture shaderInfo, CommandFlags commandFlags)
        {
            if (st.commandListOwner == null)
                // This is the default command list. Ignore material changes.
                return;

            CommandList cmdList = m_CommandListManager.GetOrCreateCommandList(st.commandListOwner, st.material, commandFlags);
            InitializeConstantProperties(cmdList.constantProps, gradientSettings, shaderInfo);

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

        unsafe void KickRanges(DrawBufferRange* ranges, ref int rangesReady, ref int rangesStart, int rangesCount, Page curPage, CommandList commandList)
        {
            Debug.Assert(rangesReady > 0);

            if (rangesStart + rangesReady <= rangesCount)
            {
                DrawRanges(curPage.indices.gpuData, curPage.vertices.gpuData, PtrToSlice<DrawBufferRange>(ranges + rangesStart, rangesReady), commandList);
                m_DrawStats.drawRangeCallCount++;
            }
            else
            {
                // Less common situation, the numbers straddles the end of the ranges buffer
                int firstRangeCount = rangesCount - rangesStart;
                int secondRangeCount = rangesReady - firstRangeCount;
                DrawRanges(curPage.indices.gpuData, curPage.vertices.gpuData, PtrToSlice<DrawBufferRange>(ranges + rangesStart, firstRangeCount), commandList);
                DrawRanges(curPage.indices.gpuData, curPage.vertices.gpuData, PtrToSlice<DrawBufferRange>(ranges, secondRangeCount), commandList);

                m_DrawStats.drawRangeCallCount += 2;
            }

            rangesStart = (rangesStart + rangesReady) & (rangesCount - 1);
            rangesReady = 0;
        }

        unsafe void DrawRanges(Utility.GPUBuffer<ushort> ib, Utility.GPUBuffer<Vertex> vb, NativeSlice<DrawBufferRange> ranges, CommandList commandList)
        {
            if (commandList != null)
            {
                commandList.DrawRanges(ib, vb, ranges);
            }
            else
            {
                IntPtr* vStream = stackalloc IntPtr[1];
                vStream[0] = vb.BufferPointer;
                Utility.DrawRanges(ib.BufferPointer, vStream, 1, new IntPtr(ranges.GetUnsafePtr()), ranges.Length, m_VertexDecl);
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
                s_MarkerFence.Begin();
                Utility.WaitForCPUFencePassed(fence);
                s_MarkerFence.End();
            }
        }

        public void AdvanceFrame()
        {
            m_RenderingInProgress = false;

            s_MarkerAdvanceFrame.Begin();

            m_FrameIndex++;

            m_DrawStats.currentFrameIndex = (int)m_FrameIndex;

            {
                int fenceIndex = (int)(m_FrameIndex % m_Fences.Length);
                uint fence = m_Fences[fenceIndex];
                WaitOnCpuFence(fence);
                m_Fences[fenceIndex] = 0;
            }

            m_CommandListManager.AdvanceFrame();

            m_NextUpdateID = 1; // Reset
            var queueToFree = m_DeferredFrees[(int)(m_FrameIndex % (uint)m_DeferredFrees.Count)];
            foreach (var alloc in queueToFree)
            {
                if (alloc.vertices)
                    alloc.page.vertices.allocator.Free(alloc.alloc);
                else alloc.page.indices.allocator.Free(alloc.alloc);
                // Don't dispose the page for now
            }
            queueToFree.Clear(); // Doesn't trim excess, which is exactly what we want

            var queueToUpdate = m_Updates[(int)(m_FrameIndex % (uint)m_DeferredFrees.Count)];
            foreach (var update in queueToUpdate)
            {
                if (update.meshHandle.updateAllocID == update.id && update.meshHandle.allocTime == update.allocTime)
                {
                    NativeSlice<Vertex> srcVerts = new NativeSlice<Vertex>(update.meshHandle.allocPage.vertices.cpuData, (int)update.meshHandle.allocVerts.start, (int)update.meshHandle.allocVerts.size);
                    NativeSlice<Vertex> destVerts = new NativeSlice<Vertex>(update.permPage.vertices.cpuData, (int)update.permAllocVerts.start, (int)update.meshHandle.allocVerts.size);
                    destVerts.CopyFrom(srcVerts);
                    update.permPage.vertices.RegisterUpdate(update.permAllocVerts.start, update.meshHandle.allocVerts.size);

                    if (update.copyBackIndices)
                    {
                        NativeSlice<UInt16> srcIndices = new NativeSlice<UInt16>(update.meshHandle.allocPage.indices.cpuData, (int)update.meshHandle.allocIndices.start, (int)update.meshHandle.allocIndices.size);
                        NativeSlice<UInt16> destIndices = new NativeSlice<UInt16>(update.permPage.indices.cpuData, (int)update.permAllocIndices.start, (int)update.meshHandle.allocIndices.size);

                        // Carry original indices, but repoint them at the new vertices
                        int indexCount = destIndices.Length;
                        int indexDifference = (int)update.permAllocVerts.start - (int)update.meshHandle.allocVerts.start;
                        for (int i = 0; i < indexCount; i++)
                            destIndices[i] = (UInt16)(srcIndices[i] + indexDifference);

                        update.permPage.indices.RegisterUpdate(update.permAllocIndices.start, update.meshHandle.allocIndices.size);
                    }
                    queueToFree.Add(new AllocToFree() { alloc = update.meshHandle.allocVerts, page = update.meshHandle.allocPage, vertices = true });
                    queueToFree.Add(new AllocToFree() { alloc = update.meshHandle.allocIndices, page = update.meshHandle.allocPage, vertices = false });

                    update.meshHandle.allocVerts = update.permAllocVerts;
                    update.meshHandle.allocIndices = update.permAllocIndices;
                    update.meshHandle.allocPage = update.permPage;
                    update.meshHandle.updateAllocID = 0;
                }
            }
            queueToUpdate.Clear();

            foreach (var mesh in m_MeshesPendingFree)
            {
                Free(mesh);
            }

            m_MeshesPendingFree.Clear();

            PruneUnusedPages();

            s_MarkerAdvanceFrame.End();
        }

        void PruneUnusedPages()
        {
            Page current, firstToKeep, lastToKeep, firstToPrune, lastToPrune;
            firstToKeep = lastToKeep = firstToPrune = lastToPrune = null;

            // Find pages to keep/prune and update their consecutive-empty-frames counters.
            current = m_FirstPage;
            while (current != null)
            {
                if (!current.isEmpty)
                    current.framesEmpty = 0;
                else
                    ++current.framesEmpty;

                if (current.framesEmpty < k_PruneEmptyPageFrameCount)
                {
                    if (firstToKeep != null)
                        lastToKeep.next = current;
                    else
                        firstToKeep = current;
                    lastToKeep = current;
                }
                else
                {
                    if (firstToPrune != null)
                        lastToPrune.next = current;
                    else
                        firstToPrune = current;
                    lastToPrune = current;
                }

                Page next = current.next;
                current.next = null;
                current = next;
            }

            m_FirstPage = firstToKeep;

            // Prune pages.
            current = firstToPrune;
            while (current != null)
            {
                Page next = current.next;
                current.next = null;
                current.Dispose();
                current = next;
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
            AllocationStatistics stats = new AllocationStatistics();
            stats.freesDeferred = new int[m_DeferredFrees.Count];
            for (int i = 0; i < m_DeferredFrees.Count; i++)
                stats.freesDeferred[i] = m_DeferredFrees[i].Count;
            int pageCount = 0;
            Page page = m_FirstPage;
            while (page != null)
            {
                pageCount++;
                page = page.next;
            }
            stats.pages = new AllocationStatistics.PageStatistics[pageCount];
            pageCount = 0;
            page = m_FirstPage;
            while (page != null)
            {
                stats.pages[pageCount].vertices = page.vertices.allocator.GatherStatistics();
                stats.pages[pageCount].indices = page.indices.allocator.GatherStatistics();
                pageCount++;
                page = page.next;
            }
            return stats;
        }

        internal struct DrawStatistics
        {
            public int currentFrameIndex;
            public uint totalIndices;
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
            s_MarkerFree.Begin();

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

            s_MarkerFree.End();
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

        #endregion // Internals
    }
}
