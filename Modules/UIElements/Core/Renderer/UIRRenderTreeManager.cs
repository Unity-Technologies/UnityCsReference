// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using static UnityEngine.UIElements.UIR.RenderTree;

namespace UnityEngine.UIElements.UIR
{
    internal struct ChainBuilderStats
    {
        public uint elementsAdded, elementsRemoved;
        public uint recursiveClipUpdates, recursiveClipUpdatesExpanded, nonRecursiveClipUpdates;
        public uint recursiveTransformUpdates, recursiveTransformUpdatesExpanded;
        public uint recursiveOpacityUpdates, recursiveOpacityUpdatesExpanded;
        public uint opacityIdUpdates;
        public uint elementInfoUpdates;
        public uint colorUpdates, colorUpdatesExpanded;
        public uint recursiveVisualUpdates, recursiveVisualUpdatesExpanded, nonRecursiveVisualUpdates;
        public uint dirtyProcessed;
        public uint nudgeTransformed, boneTransformed, skipTransformed, visualUpdateTransformed;
        public uint updatedMeshAllocations, newMeshAllocations;
        public uint groupTransformElementsChanged;
    }

    // Coherent copy of the last fully rendered frame's renderer stats, for the UI Toolkit Debugger.
    // The live stats cannot be read asynchronously: m_Stats is reset at the start of every
    // ProcessChanges and the device draw stats are only filled during rendering. Capturing both at
    // the end of the frame guarantees they describe the same completed frame.
    class RenderStatsSnapshot
    {
        public ChainBuilderStats lastChainBuilderStats;
        public UIRenderDevice.DrawStatistics lastDrawStats;

        public void Capture(in ChainBuilderStats stats, UIRenderDevice device)
        {
            lastChainBuilderStats = stats;
            lastDrawStats = device.GatherDrawStatistics();
        }
    }

    // We want to pool MeshWriteData instances, but unlike usual pooling, we don't explicitly return them to a pool. So instead,
    // here we'll simply keep track of them so they can be reused, but we can only reuse them when a Reset has been performed.
    class MeshWriteDataPool : ImplicitPool<MeshWriteData>
    {
        [NoAutoStaticsCleanup] // stateless factory lambda; no captured state
        static readonly Func<MeshWriteData> k_CreateAction = () => new MeshWriteData();

        public MeshWriteDataPool()
            : base(k_CreateAction, null, 100, 1000) { }
    }

    enum PanelColorSpace
    {
        TrueLinear,   // project is linear, panel is linear
        TrueGamma,    // project is gamma, panel is gamma
        ForcedGamma,  // project is linear, but the panel is forced to gamma
    }

    partial class RenderTreeManager : IDisposable, IPooledNativeStore
    {
        readonly ElementIdPool m_ElementIdPool = new();
        internal ElementIdPool elementIdPool => m_ElementIdPool;

        // The shader-info atlas: the allocators' entries, plus one element-info texel per live element id
        string IPooledNativeStore.storeName => "ShaderInfo";

        long IPooledNativeStore.GetBytesReserved() => shaderInfoAllocator?.GetReservedBytes() ?? 0;

        long IPooledNativeStore.GetBytesUsed()
        {
            if (shaderInfoAllocator == null)
                return 0;
            return shaderInfoAllocator.GetUsedBytes() + (long)m_ElementIdPool.liveCount * ShaderInfoAllocator.kTexelBytes;
        }

        void IPooledNativeStore.ReleasePendingSlots()
        {
            // Entries are freed with their render data
        }

        // Lazily acquire the id + queue the record write. Returns false (caller discards the mesh) when exhausted.
        public bool EnsureElementId(RenderData renderData)
        {
            if (renderData.elementId == 0)
            {
                if (!m_ElementIdPool.Acquire(out ushort id))
                {
                    Debug.LogError($"UIE element-id pool exhausted at {ElementIdPool.kMaxElementIds} ids. Excess elements will not render until ids are freed.");
                    return false;
                }

                renderData.elementId = id;
            }

            MarkElementInfoDirty(renderData);
            return true;
        }

        readonly List<RenderData> m_ElementInfoUpdates = new();

        public void MarkElementInfoDirty(RenderData renderData)
        {
            if (renderData.isElementInfoDirty)
                return; // Already queued

            renderData.flags |= RenderDataFlags.IsElementInfoDirty;
            m_ElementInfoUpdates.Add(renderData);
        }

        public void UpdateElementInfoRecords()
        {
            for (int i = 0; i < m_ElementInfoUpdates.Count; i++)
            {
                var renderData = m_ElementInfoUpdates[i];
                renderData.flags &= ~RenderDataFlags.IsElementInfoDirty;
                if (renderData.elementId != 0)
                {
                    UIRUtility.GetVerticesTransformInfo(renderData, out Matrix4x4 localToBone);
                    shaderInfoAllocator.SetElementInfoValue(
                        renderData.elementId,
                        ShaderInfoAllocator.BMPAllocToId(renderData.transformID),
                        ShaderInfoAllocator.BMPAllocToId(renderData.opacityID),
                        localToBone.m03, localToBone.m13);
                    m_Stats.elementInfoUpdates++;
                }
            }
            m_ElementInfoUpdates.Clear();
        }

        public void ReleaseElementId(RenderData renderData)
        {
            if (renderData.elementId == 0)
                return;

            m_ElementIdPool.Release(renderData.elementId);
            renderData.elementId = 0;
        }

        RenderTreeCompositor m_Compositor;
        VisualChangesProcessor m_VisualChangesProcessor;
        LinkedPool<RenderChainCommand> m_CommandPool = new(() => new RenderChainCommand(), cmd => cmd.Reset());
        LinkedPool<ExtraRenderData> m_ExtraDataPool = new(() => new ExtraRenderData(), null);
        BasicNodePool<MeshHandle> m_MeshHandleNodePool = new();
        BasicNodePool<GraphicEntry> m_GraphicEntryPool = new();
        Dictionary<RenderData, ExtraRenderData> m_ExtraData = new();
        PerGlyphTextCoreSettings m_PerGlyphTcs;
        internal List<ElementInsertionData> m_InsertionList = new(1024); // Internal for testing purposes

        MeshGenerationDeferrer m_MeshGenerationDeferrer = new();
        Material m_DefaultMat;
        bool m_BlockDirtyRegistration;

        // Count of elements with explicit z-index; lets clipping/transform passes skip the visual-children walk when zero.
        internal int zIndexElementCount;
        internal bool hasZIndex => zIndexElementCount > 0;
        ChainBuilderStats m_Stats;
        uint m_StatsElementsRemoved;
        int m_TotalVisualElements;

        // Running count of visual elements in this panel, maintained from per-frame
        // ChainBuilderStats elementsAdded/elementsRemoved deltas in ProcessChanges.
        internal int totalVisualElements => m_TotalVisualElements;

        TextureRegistry m_TextureRegistry = TextureRegistry.instance;

        internal TextureRegistry textureRegistry => m_TextureRegistry;
        internal VisualChangesProcessor visualChangesProcessor => m_VisualChangesProcessor;

        internal PerGlyphTextCoreSettings perGlyphTcs => m_PerGlyphTcs;

        // TODO: Consider exposing these pools globally, not per panel
        UnityEngine.Pool.ObjectPool<RenderData> m_RenderDataPool = new(() => new RenderData(), null, null, null, false, 256, 1024);
        UnityEngine.Pool.ObjectPool<RenderTree> m_RenderTreePool = new(() => new RenderTree(), null, null, null, false, 8, 128);

        bool blockDirtyRegistration { get; set; }
        public TextureSlotCount textureSlotCount { get; set;} = TextureSlotCount.Eight;
        public FilterTextureBudget filterTextureBudget { get; set; }

        // Per-frame filter/backdrop callback targets; one entry covers both chains.
        readonly List<RenderData> m_ElementsWithFilterCallbacks = new();

        FilterParameterStorage m_FilterParameterStorage;
        public FilterParameterStorage filterParameterStorage => m_FilterParameterStorage ??= new FilterParameterStorage();

        // Blocks are cleared on release so a pooled block never retains textures/uniforms. collectionCheck
        // stays off on purpose (O(n) per Release); double-release is prevented by every release path clearing the owning list.
        const int k_FilterBlockPoolMaxSize = 8192;
        readonly UnityEngine.Pool.ObjectPool<MaterialPropertyBlock> m_FilterBlockPool =
            new(() => new MaterialPropertyBlock(), null, b => b.Clear(), null, false, 32, k_FilterBlockPoolMaxSize);

        public void SizeFilterCallbackBlocks(List<MaterialPropertyBlock> blocks, int passCount)
        {
            while (blocks.Count < passCount)
                blocks.Add(m_FilterBlockPool.Get());
            for (int i = blocks.Count - 1; i >= passCount; i--)
            {
                m_FilterBlockPool.Release(blocks[i]);
                blocks.RemoveAt(i);
            }
        }

        public void ReleaseFilterCallbackBlocks(List<MaterialPropertyBlock> blocks)
        {
            if (blocks == null)
                return;
            for (int i = 0; i < blocks.Count; i++)
                m_FilterBlockPool.Release(blocks[i]);
            blocks.Clear();
        }

        // Owns both the registration flag and the list membership; the entry exists while either chain's flag is set.
        public void RegisterFilterCallbackElement(RenderData renderData, RenderDataFlags flag)
        {
            bool wasInList = renderData.isRegisteredForFilterCallbacks || renderData.isRegisteredForBackdropFilterCallbacks;
            renderData.flags |= flag;
            if (!wasInList)
                m_ElementsWithFilterCallbacks.Add(renderData);
        }

        public void UnregisterFilterCallbackElement(RenderData renderData, RenderDataFlags flag)
        {
            renderData.flags &= ~flag;
            // Keep the entry while the other chain still needs it.
            if (!renderData.isRegisteredForFilterCallbacks && !renderData.isRegisteredForBackdropFilterCallbacks)
                m_ElementsWithFilterCallbacks.Remove(renderData);
        }

        // Snapshot for InvokeAllFilterCallbacks: user callbacks can synchronously unregister entries mid-walk.
        readonly List<RenderData> m_FilterCallbackScratch = new();

        // The only place user filter code runs: after DepthFirstProcessChanges and before rendering,
        // so no render target is bound while callbacks execute.
        void InvokeAllFilterCallbacks()
        {
            // Before the early return: the defaults of chains that the walk missed are written there too
            m_FilterParameterStorage?.Reset();

            if (m_ElementsWithFilterCallbacks.Count == 0)
                return;

            using var _ = k_MarkerFilterCallbacks.Auto();
            m_FilterCallbackScratch.Clear();
            m_FilterCallbackScratch.AddRange(m_ElementsWithFilterCallbacks);

            for (int i = 0; i < m_FilterCallbackScratch.Count; i++)
            {
                var renderData = m_FilterCallbackScratch[i];

                // Cleared registration flags also invalidate stale snapshot entries; undisplayed
                // elements are skipped (the pending repaint reprocesses them on re-display).
                if (renderData.owner == null || !renderData.owner.areAncestorsAndSelfDisplayed)
                    continue;

                if (renderData.isRegisteredForFilterCallbacks)
                    FilterHelper.InvokeFilterCallbacksForElement(this, renderData);

                if (renderData.isRegisteredForBackdropFilterCallbacks)
                    BackdropFilterHelper.InvokeBackdropFilterCallbacks(this, renderData);
            }

            m_FilterCallbackScratch.Clear();
        }

        public static class Testing
        {
            public static int GetFilterCallbackElementCount(RenderTreeManager rtm) => rtm.m_ElementsWithFilterCallbacks.Count;
            public static int GetPooledFilterBlockCount(RenderTreeManager rtm) => rtm.m_FilterBlockPool.CountInactive;
            public static RenderTreeCompositor GetCompositor(RenderTreeManager rtm) => rtm.m_Compositor;
        }

        internal RenderData GetPooledRenderData()
        {
            var data = m_RenderDataPool.Get();
            data.Init();
            return data;
        }

        internal void ReturnPoolRenderData(RenderData data)
        {
            if (data != null)
            {
                data.Reset();
                m_RenderDataPool.Release(data);
            }
        }

        internal RenderTree GetPooledRenderTree(RenderTreeManager renderTreeManager, RenderData rootRenderData)
        {
            var tree = m_RenderTreePool.Get();
            tree.Init(renderTreeManager, rootRenderData);
            return tree;
        }

        internal void ReturnPoolRenderTree(RenderTree tree)
        {
            if (tree != null)
            {
                tree.Reset();
                m_RenderTreePool.Release(tree);
            }
        }

        [NoAutoStaticsCleanup] // shared object pool; infrastructure singleton
        static EntryPool s_SharedEntryPool = new(10000);

        // Profiling
        static readonly ProfilerMarker k_MarkerProcess = new(ProfilerCategory.UIToolkit, "RenderTreeManager.Process");
        static readonly ProfilerMarker k_MarkerSerialize = new(ProfilerCategory.UIToolkit, "RenderChain.Serialize");
        static readonly ProfilerMarker k_MarkerFilterCallbacks = new(ProfilerCategory.UIToolkit, "RenderTreeManager.FilterCallbacks");
        static readonly ProfilerMarker k_MarkerProcessTrees = new(ProfilerCategory.UIToolkit, "RenderTreeManager.ProcessTrees");


        public RenderTreeManager(BaseVisualElementPanel panel)
        {
            this.panel = panel;
            atlas = panel.atlas;
            vectorImageManager = new VectorImageManager(atlas);
            backgroundGradientBaker = new BackgroundGradientBaker();
            boxShadowProfile = new BoxShadowProfile();

            // TODO: Share across all panels
            m_Compositor = new RenderTreeCompositor(this);
            tempMeshAllocator = new TempMeshAllocatorImpl();
            jobManager = new JobManager();
            entryRecorder = new EntryRecorder(s_SharedEntryPool, panel.panelRenderer.extraVertexChannels);
            meshGenerationNodeManager = new MeshGenerationNodeManager(entryRecorder);
            m_VisualChangesProcessor = new VisualChangesProcessor(this);

            ColorSpace activeColorSpace = QualitySettings.activeColorSpace;
            m_DefaultMat = Shaders.defaultMaterial;
            bool forceGamma = false;
            if (panel.contextType == ContextType.Player)
            {
                var runtimePanel = (BaseRuntimePanel)panel;
                drawInCameras = runtimePanel.drawsInCameras;

                if (!drawInCameras && activeColorSpace == ColorSpace.Linear)
                    forceGamma = panel.panelRenderer.forceGammaRendering;
            }
            else // Editor
            {
                if (activeColorSpace == ColorSpace.Linear)
                    forceGamma = true;
            }

            if (activeColorSpace == ColorSpace.Gamma)
                panelColorSpace = PanelColorSpace.TrueGamma;
            else
                panelColorSpace = forceGamma ? PanelColorSpace.ForcedGamma : PanelColorSpace.TrueLinear;

            isFlat = panel.isFlat;
#pragma warning disable UAL0015 // the UIRenderDevice constructor's event subscriptions are reload-safe; see UIRenderDevice.OnCodeReloadCleanup
            device = new UIRenderDevice(panel.panelRenderer.vertexBudget, 0, isFlat, forceGammaRendering, panel.panelRenderer.extraVertexChannels);
#pragma warning restore UAL0015

            Shaders.Acquire();

            shaderInfoAllocator = new ShaderInfoAllocator(forceGammaRendering ? ColorSpace.Gamma : activeColorSpace);
            m_PerGlyphTcs = new PerGlyphTextCoreSettings(this);
            PooledNativeStores.Register(this);
        }

        #region Dispose Pattern

        protected bool disposed { get; private set; }


        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected void Dispose(bool disposing)
        {
            if (disposed)
                return;

            if (disposing)
            {
                Shaders.Release();

                ReverseDepthFirstDisposeRenderTrees(m_RootRenderTree);
                m_RootRenderTree = null;

                tempMeshAllocator.Dispose();
                tempMeshAllocator = null;

                jobManager.Dispose();
                jobManager = null;

                vectorImageManager?.Dispose();
                vectorImageManager = null;

                backgroundGradientBaker?.Dispose();
                backgroundGradientBaker = null;

                boxShadowProfile?.Dispose();
                boxShadowProfile = null;

                PooledNativeStores.Unregister(this);
                shaderInfoAllocator.Dispose();
                shaderInfoAllocator = null;

                device?.Dispose();
                device = null;

                m_VisualChangesProcessor?.Dispose();
                m_VisualChangesProcessor = null;

                m_MeshGenerationDeferrer?.Dispose();
                m_MeshGenerationDeferrer = null;

                meshGenerationNodeManager.Dispose();
                meshGenerationNodeManager = null;

                m_Compositor.Dispose();
                m_Compositor = null;

                m_FilterParameterStorage?.Dispose();
                m_FilterParameterStorage = null;

                m_RenderDataPool.Clear();
                m_RenderDataPool = null;

                m_ElementIdPool.Clear();

                m_ElementsWithFilterCallbacks.Clear();
                m_FilterCallbackScratch.Clear();
                m_FilterBlockPool.Clear();

                foreach (var data in m_InsertionList)
                    data.element.insertionIndex = -1;
                m_InsertionList.Clear();

                atlas = null;
            }
            else DisposeHelper.NotifyMissingDispose(this);

            disposed = true;
        }

        static void ReverseDepthFirstDisposeRenderTrees(RenderTree renderTree)
        {
            var nextSibling = renderTree?.firstChild;
            while (nextSibling != null)
            {
                ReverseDepthFirstDisposeRenderTrees(nextSibling);
                nextSibling = nextSibling.nextSibling;
            }

            renderTree?.Dispose();
        }

        #endregion // Dispose Pattern

        // Note that this returns a copy of the stats, not a reference. This is typically used in tests to get a
        // snapshot of the stats at a given time.
        internal ChainBuilderStats stats => m_Stats;

        internal ref ChainBuilderStats statsByRef => ref m_Stats;

        RenderStatsSnapshot m_StatsSnapshot;
        internal RenderStatsSnapshot statsSnapshot => m_StatsSnapshot;

        // Latched from panel.skipRendering at the start of each update so that the update and the render of a frame agree.
        internal bool isRenderingSkipped { get; private set; }

        RenderTree m_RootRenderTree;
        internal RenderTree rootRenderTree
        {
            get => m_RootRenderTree;
            set
            {
                Debug.Assert(m_RootRenderTree == null);
                m_RootRenderTree = value;
            }
        }

        void DepthFirstProcessChanges(RenderTree renderTree)
        {
            renderTree.ProcessChanges(ref m_Stats);

            var nextTree = renderTree.firstChild;
            while (nextTree != null)
            {
                DepthFirstProcessChanges(nextTree);
                nextTree = nextTree.nextSibling;
            }
        }

        public void ProcessChanges()
        {
            using (k_MarkerProcess.Auto())
            {
                isRenderingSkipped = panel.skipRendering;

                m_Stats = new ChainBuilderStats();

                // Process pending additions before updating totals. Removes were already counted
                // synchronously into m_StatsElementsRemoved by UIEOnChildRemoving; adds are deferred
                // and only happen in this loop. Folding both into m_TotalVisualElements after the
                // loop keeps adds and removes from the same frame in lockstep.
                uint addedThisFrame = 0;
                int insertionCount = m_InsertionList.Count;
                for (int i = 0; i < insertionCount; ++i)
                {
                    var data = m_InsertionList[i];
                    if (!data.canceled)
                    {
                        data.element.insertionIndex = -1;
                        addedThisFrame += ProcessChildAdded(data.element);
                    }
                }
                if (insertionCount > 0)
                    m_InsertionList.Clear();

                uint removedThisFrame = m_StatsElementsRemoved;
                m_StatsElementsRemoved = 0;
                m_Stats.elementsAdded = addedThisFrame;
                m_Stats.elementsRemoved = removedThisFrame;
                m_TotalVisualElements += (int)addedThisFrame - (int)removedThisFrame;

                m_BlockDirtyRegistration = true; // The repaint updater is not supposed to register new changes while processing sub-trees
                m_Compositor.Update(m_RootRenderTree);
                device.AdvanceFrame(); // Before making any changes to the buffers
                using (k_MarkerProcessTrees.Auto())
                    DepthFirstProcessChanges(m_RootRenderTree);
                m_BlockDirtyRegistration = false;

                m_VisualChangesProcessor.PruneChainCache();

                meshGenerationNodeManager.ResetAll();
                tempMeshAllocator.Clear();
                meshWriteDataPool.ReturnAll();
                entryPool.ReturnAll();

                // Commit new requests for atlases if any
                atlas?.InvokeUpdateDynamicTextures(panel); // TODO: For a shared atlas + drawInCameras, postpone after all updates have occurred.
                vectorImageManager?.Commit();
                // Frame boundary — all Reset+Insert cycles are done.
                backgroundGradientBaker?.PurgePending();
                bool uploadedShaderInfo = shaderInfoAllocator.IssuePendingStorageChanges();
                m_ShaderInfoUpdateGuard.IssuedPendingStorageChanges(uploadedShaderInfo);

                device.OnFrameRenderingBegin();

                InvokeAllFilterCallbacks();

                // Nested render trees must be rendered before we draw the root tree, in order to avoid render texture
                // flushes to memory, and for compatibility with render passes. For now, we render them as part of the
                // update. In the future though, we should render them just before any rendering to the target of the root
                // render tree starts. This would allow to keep GPU memory usage to a minimum.
                if (!isRenderingSkipped)
                    RenderNestedTrees();
                else
                    m_Compositor.CallNestedImmediateModeElements();

                if (drawInCameras)
                    SerializeRootTreeCommands();

                // drawInCameras panels never go through RenderRootTree, so this is their last stop.
                // panelDebug itself exists on every editor panel; only attached debuggers matter.
                if (drawInCameras && panel.panelDebug?.hasAttachedDebuggers == true)
                    (m_StatsSnapshot ??= new RenderStatsSnapshot()).Capture(in m_Stats, device);
            }
        }

        void SerializeRootTreeCommands()
        {
            Debug.Assert(drawInCameras);

            // The camera draws these commands, so the device does reach frame boundaries: this is the
            // drawInCameras counterpart of RenderRootTree and must notify the guard just the same.
            m_ShaderInfoUpdateGuard.OnRender();

            if (m_RootRenderTree?.firstCommand == null)
                return;

            var runtimePanel = (BaseRuntimePanel)panel;
            float ppu = runtimePanel.pixelsPerUnit;
            if (!float.IsFinite(ppu) || ppu < Mathf.Epsilon)
                return;

            using (k_MarkerSerialize.Auto())
            {

                Exception immediateException = null;

                m_BlockDirtyRegistration = true;
                device.EvaluateChain(
                    m_RootRenderTree.firstCommand,
                    m_DefaultMat,
                    vectorImageManager?.atlas,
                    shaderInfoAllocator,
                    null,
                    Rect.zero,
                    panel.scaledPixelsPerPoint,
                    true,
                    textureSlotCount,
                    false,
                    ref immediateException,
                    panel);
                m_BlockDirtyRegistration = false;

                Debug.Assert(immediateException == null); // Not supported for cameras
            }
        }

        readonly ShaderInfoUpdateGuard m_ShaderInfoUpdateGuard = new();

        public void RenderRootTree()
        {
            Debug.Assert(!drawInCameras);

            if (isRenderingSkipped)
            {
                CallImmediateModeElements();
            }
            else
            {
                m_ShaderInfoUpdateGuard.OnRender();

                PanelClearSettings clearSettings = panel.clearSettings;
                if (clearSettings.clearColor || clearSettings.clearDepthStencil)
                {
                    // Case 1277149: Clear color must be pre-multiplied like when we render.
                    Color clearColor = clearSettings.color;
                    clearColor = clearColor.RGBMultiplied(clearColor.a);

                    GL.Clear(clearSettings.clearDepthStencil, // Clearing may impact MVP
                        clearSettings.clearColor, clearColor, UIRUtility.k_ClearZ);
                }

                DrawRootTree();
            }

            // m_Stats is still intact here (it is only reset by the next ProcessChanges), and the
            // draw stats were just filled: the captured pair describes this exact frame.
            // panelDebug itself exists on every editor panel; only attached debuggers matter.
            if (panel.panelDebug?.hasAttachedDebuggers == true)
                (m_StatsSnapshot ??= new RenderStatsSnapshot()).Capture(in m_Stats, device);
        }

        // Calls the root tree's immediate callbacks without rendering; nested trees are handled by the update, as when rendering.
        void CallImmediateModeElements()
        {
            if (m_RootRenderTree == null)
                return;

            UIRenderDevice.CallImmediateCommands(m_RootRenderTree.firstCommand, panel.visualTree.layout);
        }

        void RenderNestedTrees()
        {
            m_Compositor.RenderNestedPasses();
        }

        // The nested trees render in groups, with RenderNestedTreeGroup
        void DrawRootTree()
        {
            var renderTree = m_RootRenderTree;
            if (renderTree.firstCommand == null)
                return;

            Exception immediateException = null;

            bool prevInvertCulling = GL.invertCulling;
            if (prevInvertCulling)
                GL.invertCulling = false;

            var bounds = panel.visualTree.layout;
            var scissor = new Rect(0, 0, bounds.width, bounds.height);

            var projection = ProjectionUtils.Ortho(bounds.xMin, bounds.xMax, bounds.yMax, bounds.yMin, -0.001f, 1.001f);
            GL.LoadProjectionMatrix(projection);
            GL.modelview = Matrix4x4.identity;

            //TODO: Reactivate this guard check once InspectorWindow is fixed to stop adding VEs during OnGUI
            m_BlockDirtyRegistration = drawInCameras; // For now, we only enable it for drawInCameras
            device.EvaluateChain(
                renderTree.firstCommand,
                m_DefaultMat,
                vectorImageManager?.atlas,
                shaderInfoAllocator,
                scissor,
                bounds,
                panel.scaledPixelsPerPoint,
                false,
                textureSlotCount,
                false,
                ref immediateException,
                panel);
            m_BlockDirtyRegistration = false;

            Utility.DisableScissor();

            if (prevInvertCulling)
                GL.invertCulling = true;

            ThrowImmediateException(immediateException);
        }

        // The trees draw into the same texture, so the render state is set up once for all of them
        public void RenderNestedTreeGroup(List<UIRenderDevice.NestedChain> chains, RenderTexture target)
        {
            Exception immediateException = null;

            bool prevInvertCulling = GL.invertCulling;
            if (prevInvertCulling)
                GL.invertCulling = false;

            var oldRT = RenderTexture.active;
            var oldCam = Camera.current;
            Camera.SetupCurrent(null);
            RenderTexture.active = target;

            m_BlockDirtyRegistration = drawInCameras;
            device.EvaluateNestedChains(chains, m_DefaultMat, vectorImageManager?.atlas, shaderInfoAllocator, textureSlotCount, ref immediateException, panel);
            m_BlockDirtyRegistration = false;

            Utility.DisableScissor();

            if (prevInvertCulling)
                GL.invertCulling = true;

            RenderTexture.active = oldRT;
            Camera.SetupCurrent(oldCam);

            ThrowImmediateException(immediateException);
        }

        void ThrowImmediateException(Exception immediateException)
        {
            if (immediateException == null)
                return;

            Debug.Assert(!drawInCameras);

            if (GUIUtility.IsExitGUIException(immediateException))
                throw immediateException;

            // Wrap the exception, this plays more nicely with the callstack logging.
            throw new ImmediateModeException(immediateException);
        }

        internal struct ElementInsertionData // Internal for testing purposes
        {
            public VisualElement element;
            public bool canceled;
        }

        public void CancelInsertion(VisualElement ve)
        {
            int index = ve.insertionIndex;
            Debug.Assert(index >= 0 && index < m_InsertionList.Count);

            ElementInsertionData data = m_InsertionList[index];
            data.canceled = true;
            m_InsertionList[index] = data;
            ve.insertionIndex = -1;
        }

        #region UIElements event handling callbacks
        public void UIEOnChildAdded(VisualElement ve)
        {
            // Delay the actual element addition to make sure the styles are processed so we
            // can create the required RenderTrees.

            ve.insertionIndex = m_InsertionList.Count;
            m_InsertionList.Add(new ElementInsertionData() { element = ve, canceled = false });
        }

        uint ProcessChildAdded(VisualElement ve)
        {
            if (m_BlockDirtyRegistration)
                throw new InvalidOperationException("VisualElements cannot be added to an active visual tree during generateVisualContent callback execution nor during visual tree rendering");

            VisualElement parent = ve.hierarchy.parent;
            if (parent != null && parent.renderData == null)
                return 0; // Ignore it until its parent gets ultimately added

            int index = parent != null ? parent.hierarchy.IndexOf(ve) : 0;

            uint addedCount = RenderEvents.DepthFirstOnChildAdded(this, parent, ve, index);
            Debug.Assert(ve.renderData != null);
            Debug.Assert(ve.panel == this.panel);
            UIEOnClippingChanged(ve, true);
            UIEOnOpacityChanged(ve);
            UIEOnTransformOrSizeChanged(ve, true, true); // Make sure that transform-related flags are set
            UIEOnVisualsChanged(ve, true);
            ve.MarkRenderHintsClean();

            return addedCount;
        }

        public void UIEOnChildrenReordered(VisualElement ve)
        {
            if (m_BlockDirtyRegistration)
                throw new InvalidOperationException("VisualElements cannot be moved under an active visual tree during generateVisualContent callback execution nor during visual tree rendering");

            int childrenCount = ve.hierarchy.childCount;
            for (int i = 0; i < childrenCount; i++)
                RenderEvents.DepthFirstOnElementRemoving(this, ve.hierarchy[i]);
            for (int i = 0; i < childrenCount; i++)
                // Add children using the "delayed" addition method, to make sure the render data is created in order
                UIEOnChildAdded(ve.hierarchy[i]);

            UIEOnClippingChanged(ve, true);
            UIEOnOpacityChanged(ve, true);
            UIEOnVisualsChanged(ve, true);
        }

        public void UIEOnChildRemoving(VisualElement ve)
        {
            if (m_BlockDirtyRegistration)
                throw new InvalidOperationException("VisualElements cannot be removed from an active visual tree during generateVisualContent callback execution nor during visual tree rendering");

            MarkRenderedBoundsDirty(ve);
            m_StatsElementsRemoved += RenderEvents.DepthFirstOnElementRemoving(this, ve);


            Debug.Assert(ve.renderData == null);
        }

        public void UIEOnRenderHintsChanged(VisualElement ve)
        {
            if (ve.renderData != null)
            {
                if (m_BlockDirtyRegistration)
                    throw new InvalidOperationException("Render Hints cannot change under an active visual tree during generateVisualContent callback execution nor during visual tree rendering");

                bool onlyDynamicColorIsDirty = (ve.renderHints & RenderHints.DirtyAll) == RenderHints.DirtyDynamicColor;
                if (onlyDynamicColorIsDirty)
                {
                    UIEOnVisualsChanged(ve, false);
                    ve.MarkRenderHintsClean();
                }
                else
                {
                    UIEOnRenderTreeStructureChanged(ve);
                }
            }
        }

        // Forces the remove/re-add rebuild; UIEOnRenderHintsChanged's DynamicColor fast path must not swallow structural changes.
        public void UIEOnRenderTreeStructureChanged(VisualElement ve)
        {
            if (ve.renderData == null)
                return;

            UIEOnChildRemoving(ve);
            UIEOnChildAdded(ve);
            ve.MarkRenderHintsClean();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void RegisterDirty(VisualElement ve, RenderDataDirtyTypes dirtyTypes, RenderDataDirtyTypeClasses dirtyClasses)
        {
            var renderData = ve.renderData;
            if (renderData != null)
            {
                if (m_BlockDirtyRegistration)
                    throw new InvalidOperationException("VisualElements cannot change their render data under an active visual tree during generateVisualContent callback execution nor during visual tree rendering");

                renderData.renderTree.dirtyTracker.RegisterDirty(renderData, dirtyTypes, dirtyClasses);
                if (ve.nestedRenderData != null)
                    ve.nestedRenderData.renderTree.dirtyTracker.RegisterDirty(ve.nestedRenderData, dirtyTypes, dirtyClasses);
            }
        }

        // See RenderTree.m_RenderedBounds
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void MarkRenderedBoundsDirty(VisualElement ve)
        {
            ve.renderData?.renderTree.MarkRenderedBoundsDirty();
            ve.nestedRenderData?.renderTree.MarkRenderedBoundsDirty();
        }

        public void UIEOnClippingChanged(VisualElement ve, bool hierarchical)
        {
            MarkRenderedBoundsDirty(ve);
            RegisterDirty(ve, RenderDataDirtyTypes.Clipping | (hierarchical ? RenderDataDirtyTypes.ClippingHierarchy : 0), RenderDataDirtyTypeClasses.Clipping);
        }

        public void UIEOnOpacityChanged(VisualElement ve, bool hierarchical = false)
        {
            RegisterDirty(ve, RenderDataDirtyTypes.Opacity | (hierarchical ? RenderDataDirtyTypes.OpacityHierarchy : 0), RenderDataDirtyTypeClasses.Opacity);
        }

        public void UIEOnColorChanged(VisualElement ve)
        {
            RegisterDirty(ve, RenderDataDirtyTypes.Color, RenderDataDirtyTypeClasses.Color);
        }

        public void UIEOnTransformOrSizeChanged(VisualElement ve, bool transformChanged, bool clipRectSizeChanged)
        {
            RenderDataDirtyTypes flags =
                (transformChanged ? RenderDataDirtyTypes.Transform : RenderDataDirtyTypes.None) |
                (clipRectSizeChanged ? RenderDataDirtyTypes.ClipRectSize : RenderDataDirtyTypes.None);
            MarkRenderedBoundsDirty(ve);
            RegisterDirty(ve, flags, RenderDataDirtyTypeClasses.TransformSize);
        }

        public void UIEOnVisualsChanged(VisualElement ve, bool hierarchical)
        {
            MarkRenderedBoundsDirty(ve);
            RegisterDirty(ve, RenderDataDirtyTypes.Visuals | (hierarchical ? RenderDataDirtyTypes.VisualsHierarchy : 0), RenderDataDirtyTypeClasses.Visuals);
        }

        public void UIEOnOpacityIdChanged(VisualElement ve)
        {
            RegisterDirty(ve, RenderDataDirtyTypes.VisualsOpacityId, RenderDataDirtyTypeClasses.Visuals);
        }

        public void UIEOnZIndexChanged(VisualElement ve)
        {
            var renderData = ve.renderData;
            if (renderData == null || renderData.parent == null)
                return;

            if (m_BlockDirtyRegistration)
                throw new InvalidOperationException("VisualElements cannot change z-index during generateVisualContent callback execution nor during visual tree rendering");

            var newZIndex = ve.computedStyle.zIndex;
            var hadZIndex = renderData.hasZIndex;
            var hasZIndexNow = RenderData.HasZIndex(newZIndex);

            // The in-place reorder below only moves this element's own commands, so descendants would be stranded at the old draw slot unless we rebuild the whole subtree via remove/add.
            if (hadZIndex != hasZIndexNow || renderData.firstChild != null)
            {
                UIEOnChildRemoving(ve);
                UIEOnChildAdded(ve);
                return;
            }

            CommandManipulator.ResetCommands(this, renderData);
            RenderEvents.DisconnectSubTree(renderData);
            renderData.prevSibling = null;
            renderData.nextSibling = null;

            RenderEvents.InsertAtZIndexPosition(renderData, renderData.parent, newZIndex);
            renderData.zIndex = newZIndex;

            UIEOnVisualsChanged(ve, false);
        }

        public void UIEOnDisableRenderingChanged(VisualElement ve)
        {
            if (ve.renderData != null)
            {
                if (m_BlockDirtyRegistration)
                    throw new InvalidOperationException("VisualElements cannot change their display style during generateVisualContent callback execution nor during visual tree rendering");

                MarkRenderedBoundsDirty(ve);
                CommandManipulator.DisableElementRendering(this , ve, ve.disableRendering);
            }
        }

        // Promoted z-index descendants draw outside the element's command range, so its Begin/EndDisable does not cover them.
        public void UIEOnPromotedDescendantsDisableRenderingChanged(VisualElement ve)
        {
            if (!hasZIndex || !MayHavePromotedDescendants(ve))
                return;

            if (m_BlockDirtyRegistration)
                throw new InvalidOperationException("VisualElements cannot change their display style during generateVisualContent callback execution nor during visual tree rendering");

            SyncPromotedDescendantsDisableRendering(ve, IsDisplayedFromStyles(ve));
        }

        // Called while display state propagates, so areAncestorsAndSelfDisplayed may still be stale.
        static bool IsDisplayedFromStyles(VisualElement ve)
        {
            for (var current = ve; current != null; current = current.hierarchy.parent)
            {
                if (current.computedStyle.display == DisplayStyle.None)
                    return false;
            }

            return true;
        }

        // A z-index or nested render tree element is a stacking context root, so its descendants stay in its command range.
        static bool MayHavePromotedDescendants(VisualElement ve)
        {
            return ve.renderData != null && ve.renderData.zIndex == int.MinValue && ve.nestedRenderData == null;
        }

        void SyncPromotedDescendantsDisableRendering(VisualElement ve, bool isDisplayed)
        {
            int childCount = ve.hierarchy.childCount;
            for (int i = 0; i < childCount; i++)
            {
                var child = ve.hierarchy[i];
                if (child.renderData == null)
                    continue;

                bool isChildDisplayed = isDisplayed && child.computedStyle.display != DisplayStyle.None;

                if ((child.transformFlags & VisualElementTransformFlags.ZIndexPromotedOutOfParent) != 0)
                    CommandManipulator.DisableElementRendering(this, child, child.disableRendering || !isChildDisplayed);

                if (MayHavePromotedDescendants(child))
                    SyncPromotedDescendantsDisableRendering(child, isChildDisplayed);
            }
        }

        #endregion

        internal BaseVisualElementPanel panel { get; private set; }
        internal UIRenderDevice device { get; private set; }
        public BaseElementBuilder elementBuilder => m_VisualChangesProcessor.elementBuilder;
        internal AtlasBase atlas { get; private set; }
        internal VectorImageManager vectorImageManager { get; private set; }
        internal BackgroundGradientBaker backgroundGradientBaker { get; private set; }
        internal BoxShadowProfile boxShadowProfile { get; private set; }
        internal TempMeshAllocatorImpl tempMeshAllocator { get; private set; }
        internal MeshWriteDataPool meshWriteDataPool { get; } = new();
        public EntryRecorder entryRecorder;
        internal EntryPool entryPool => s_SharedEntryPool;
        public MeshGenerationDeferrer meshGenerationDeferrer => m_MeshGenerationDeferrer;
        public MeshGenerationNodeManager meshGenerationNodeManager { get; private set; }
        internal JobManager jobManager { get; private set; }
        internal ShaderInfoAllocator shaderInfoAllocator; // Not a property because this is a struct we want to mutate
        internal bool drawStats { get; set; }
        internal bool drawInCameras { get; }
        internal bool isFlat { get; }
        public PanelColorSpace panelColorSpace { get; }
        public bool forceGammaRendering => panelColorSpace == PanelColorSpace.ForcedGamma; // This indicates the effective state, unlike Panel.forceGammaRendering.
        public bool filtersReadGamma => panelColorSpace != PanelColorSpace.TrueLinear; // For `filter` and `backdrop-filter` alike.

        internal RenderChainCommand AllocCommand() => m_CommandPool.Get();

        internal void FreeCommand(RenderChainCommand cmd)
        {
            cmd.Reset();
            m_CommandPool.Return(cmd);
        }

        internal void RepaintTexturedElements()
        {
            if (m_RootRenderTree != null)
                DepthFirstRepaintTextured(m_RootRenderTree);
        }

        // Iterates on render trees (caller performs null check)
        void DepthFirstRepaintTextured(RenderTree renderTree)
        {
            // Work
            RenderData renderData = renderTree.rootRenderData;
            if (renderData != null)
                DepthFirstRepaintTextured(renderData);

            // Recurse
            RenderTree child = renderTree.firstChild;
            while (child != null)
            {
                DepthFirstRepaintTextured(child);
                child = child.nextSibling;
            }
        }

        // Iterates on render data (caller performs null check)
        void DepthFirstRepaintTextured(RenderData renderData)
        {
            // Work
            if (renderData.graphicEntries != null)
                UIEOnVisualsChanged(renderData.owner, false);

            // Recurse
            RenderData child = renderData.firstChild;
            while (child != null)
            {
                DepthFirstRepaintTextured(child);
                child = child.nextSibling;
            }
        }

        public ExtraRenderData GetOrAddExtraData(RenderData renderData)
        {
            if (!m_ExtraData.TryGetValue(renderData, out ExtraRenderData extraData))
            {
                extraData = m_ExtraDataPool.Get();
                m_ExtraData.Add(renderData, extraData);
                renderData.flags |= RenderDataFlags.HasExtraData;
            }

            return extraData;
        }

        public ExtraRenderData GetExtraData(RenderData renderData)
        {
            return m_ExtraData[renderData];
        }

        public void FreeExtraData(RenderData renderData)
        {
            Debug.Assert(renderData.hasExtraData);
            Debug.Assert(!renderData.hasExtraMeshes); // Meshes should have been freed before calling this method
            m_ExtraData.Remove(renderData, out ExtraRenderData extraData);

            m_PerGlyphTcs.FreeAllocs(extraData);

            // The emptied lists stay on the pooled ExtraRenderData for reuse.
            extraData.filterParameters.Release(this);
            extraData.backdropFilterParameters.Release(this);

            m_ExtraDataPool.Return(extraData);

            renderData.flags &= ~RenderDataFlags.HasExtraData;
        }

        public void InsertExtraMesh(RenderData renderData, MeshHandle mesh)
        {
            ExtraRenderData extraData = GetOrAddExtraData(renderData);
            var newNode = m_MeshHandleNodePool.Get();
            newNode.data = mesh;
            newNode.InsertFirst(ref extraData.extraMesh);
            renderData.flags |= RenderDataFlags.HasExtraMeshes;
        }

        public void FreeExtraMeshes(RenderData renderData)
        {
            if (!renderData.hasExtraMeshes)
                return;

            ExtraRenderData extraData = m_ExtraData[renderData];
            BasicNode<MeshHandle> mesh = extraData.extraMesh;
            extraData.extraMesh = null;
            while (mesh != null)
            {
                device.Free(mesh.data);
                BasicNode<MeshHandle> next = mesh.next;

                mesh.data = null;
                mesh.next = null;
                m_MeshHandleNodePool.Return(mesh);

                mesh = next;
            }

            renderData.flags &= ~RenderDataFlags.HasExtraMeshes;
        }

        public void InsertTexture(RenderData renderData, Texture src, TextureId id, bool isAtlas)
        {
            BasicNode<GraphicEntry> node = m_GraphicEntryPool.Get();
            node.data.source = src;
            node.data.actual = id;
            node.data.replaced = isAtlas;
            node.InsertFirst(ref renderData.graphicEntries);
        }

        public void InsertVectorImage(RenderData renderData, VectorImage vi)
        {
            Debug.Assert(vi != null, "InsertVectorImage requires a non-null VectorImage; ResetGraphicEntries uses the reference's identity to discriminate entry types.");
            BasicNode<GraphicEntry> node = m_GraphicEntryPool.Get();
            node.data.vectorImage = vi;
            node.InsertFirst(ref renderData.graphicEntries);
        }

        public void ResetGraphicEntries(RenderData renderData)
        {
            AtlasBase atlas = this.atlas;
            TextureRegistry registry = m_TextureRegistry;
            BasicNodePool<GraphicEntry> pool = m_GraphicEntryPool;

            BasicNode<GraphicEntry> current = renderData.graphicEntries;
            renderData.graphicEntries = null;
            while (current != null)
            {
                var next = current.next;
                // UUM-140738: ReferenceEquals so a destroyed VectorImage (fake-null) is
                // still dispatched to the vector-image branch.
                if (!ReferenceEquals(current.data.vectorImage, null))
                {
                    vectorImageManager.RemoveUser(current.data.vectorImage);
                    backgroundGradientBaker.RemoveUser(current.data.vectorImage); // no-op for non-baker VIs
                    current.data.vectorImage = null;
                }
                else
                {
                    if (current.data.replaced)
                        atlas.ReturnAtlas(renderData.owner, current.data.source as Texture2D, current.data.actual);
                    else
                        registry.Release(current.data.actual);
                    current.data.source = null;
                }
                pool.Return(current);
                current = next;
            }
        }


    }
}
