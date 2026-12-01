// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;
using UnityEngine.TextCore.Text;
using UnityEngine.Bindings;
using UnityEngine.UIElements.Layout;
using UnityEngine.UIElements.UIR;
using Unity.Profiling;

namespace UnityEngine.UIElements
{
    [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
    static partial class UIElementsRuntimeUtility
    {
        [AutoStaticsCleanupOnCodeReload]
        public static event Action<IRuntimePanel> onCreatePanel;
        [AutoStaticsCleanupOnCodeReload]
        public static event Action<IRuntimePanel> onWillDestroyPanel;

        [NoAutoStaticsCleanup]
        public static event Action<Panel> onCreateAuthoringPanel;
        [NoAutoStaticsCleanup]
        public static event Action<Panel> onWillDestroyAuthoringPanel;

        public static readonly ProfilerMarker s_PreUpdatePanelRenderersMarker = new ProfilerMarker(ProfilerCategory.UIToolkit, "UIElements.PreUpdatePanelRenderers");
        public static readonly ProfilerMarker s_UpdatePanelRenderersMarker = new ProfilerMarker(ProfilerCategory.UIToolkit, "UIElements.UpdatePanelRenderers");

        // Must stay a lazily-triggered static ctor, and this class must carry no lifecycle hook at all:
        // any [OnCodeLoaded]/[OnCodeUnloading] method here is a first access to the type, which forces
        // this initializer to run inside the code-load window, where the editor-resources bake has
        // nothing loadable yet and EditorResources::Load asserts.
        // The target fields are [NoAutoStaticsCleanup]: this ctor runs once per ALC and the callbacks only
        // point into this module, so they must survive a reload that leaves this module loaded.
#pragma warning disable UAL0015 // installs native render/update callbacks once per ALC into fields that survive reload
        static UIElementsRuntimeUtility()
        {
            UIElementsRuntimeUtilityNative.SetUpdateCallbacks(PreparePanelRenderers, UpdatePanels);
            UnloadingUtility.InitializeOnEveryCodeLoad(UnloadingSubscriber.PanelRenderers, SubscribePanelRenderersCleanup);
        }
#pragma warning restore UAL0015

        static void SubscribePanelRenderersCleanup()
        {
            UnloadingUtility.SubscribeToUnloading(UnloadingSubscriber.PanelRenderers, ClearPanelRenderers);
        }

        static void ClearPanelRenderers()
        {
            s_AllPanelRenderers.Clear();
            s_DirtyPanelRenderers.Clear();
        }

        /// <summary>
        /// Returns true if any screen-space overlay panel has elements with backdrop-filter enabled.
        /// Render pipelines query this to decide whether the overlay-UI pass needs the unsafe variant
        /// (so UIToolkit can sample the bound color target for backdrop-filter capture).
        /// </summary>
        public static bool AnyOverlayPanelHasBackdropFilter()
        {
            foreach (var panel in GetSortedScreenOverlayPlayerPanels())
            {
                if (panel.hasBackdropFilterElements)
                    return true;
            }

            return false;
        }

        public delegate BaseRuntimePanel CreateRuntimePanelDelegate(ScriptableObject ownerObject);
        public delegate Panel CreateAuthoringPanelDelegate(ScriptableObject ownerObject);

        public static BaseRuntimePanel FindOrCreateRuntimePanel(ScriptableObject ownerObject,
            CreateRuntimePanelDelegate createDelegate)
        {
            if (UIElementsUtility.TryGetPanel(ownerObject.GetEntityId(), out Panel cachedPanel))
            {
                if (cachedPanel is BaseRuntimePanel runtimePanel)
                    return runtimePanel;
                RemoveCachedPanelInternal(ownerObject.GetEntityId()); // Maybe throw exception instead?
            }

            var panel = createDelegate(ownerObject);
            panel.IMGUIEventInterests = new EventInterests {wantsMouseMove = true, wantsMouseEnterLeaveWindow = true};
            RegisterCachedPanelInternal(ownerObject.GetEntityId(), panel);
            onCreatePanel?.Invoke((IRuntimePanel)panel);
            return panel;
        }

        public static void DisposeRuntimePanel(ScriptableObject ownerObject)
        {
            if (UIElementsUtility.TryGetPanel(ownerObject.GetEntityId(), out var panel))
            {
                onWillDestroyPanel?.Invoke((IRuntimePanel)panel);
                panel.Dispose();
                RemoveCachedPanelInternal(ownerObject.GetEntityId());
            }
        }

        public static Panel FindOrCreateAuthoringPanel(ScriptableObject ownerObject, CreateAuthoringPanelDelegate createDelegate)
        {
            if (UIElementsUtility.TryGetPanel(ownerObject.GetEntityId(), out var cachedPanel))
            {
                return cachedPanel;
            }

            var panel = createDelegate(ownerObject);
            panel.IMGUIEventInterests = new EventInterests {wantsMouseMove = true, wantsMouseEnterLeaveWindow = true};
            RegisterCachedPanelInternal(ownerObject.GetEntityId(), panel);
            onCreateAuthoringPanel?.Invoke(panel);
            return panel;
        }

        public static void DisposeAuthoringPanel(ScriptableObject ownerObject)
        {
            if (UIElementsUtility.TryGetPanel(ownerObject.GetEntityId(), out var panel))
            {
                onWillDestroyAuthoringPanel?.Invoke(panel);
                panel.Dispose();
                RemoveCachedPanelInternal(ownerObject.GetEntityId());
            }
        }

        private static void GetPlayerPanelsByRenderMode(List<BaseRuntimePanel> outScreenSpaceOverlayPanels, List<BaseRuntimePanel> outWorldSpacePanels)
        {
            using (Pool.ListPool<Panel>.Get(out var panels))
            {
                UIElementsUtility.GetAllPanels(panels, ContextType.Player);
                foreach (var panel in panels)
                {
                    if (!(panel is BaseRuntimePanel runtimePanel) || panel is IAuthoringPanel)
                        continue;

                    if (runtimePanel.drawsInCameras)
                        outWorldSpacePanels.Add(runtimePanel);
                    else
                        outScreenSpaceOverlayPanels.Add(runtimePanel);
                }
            }
        }

        [AutoStaticsCleanupOnCodeReload]
        private static bool s_RegisteredPlayerloopCallback = false;

        private static void RegisterCachedPanelInternal(EntityId entityId, IPanel panel)
        {
            UIElementsUtility.RegisterCachedPanel(entityId, panel as Panel);
            s_PanelOrderingOrDrawInCameraDirty = true;
            if (!s_RegisteredPlayerloopCallback)
            {
                s_RegisteredPlayerloopCallback = true;
                EnableRenderingAndInputCallbacks();
            }
        }

        private static void RemoveCachedPanelInternal(EntityId entityId)
        {
            UIElementsUtility.RemoveCachedPanel(entityId);

            s_PanelOrderingOrDrawInCameraDirty = true;

            // We don't call GetSortedPanels() here to avoid always sorting when we remove multiple panels in a row
            // the ordering is dirty anyways, it will eventually get recreated
            using (Pool.ListPool<Panel>.Get(out var panels))
            {
                UIElementsUtility.GetAllPanels(panels, ContextType.Player);

                // un-register the playerloop callback as the last panel gets un-registered
                if (panels.Count == 0)
                {
                    SortPanels(); // Clear the cached lists
                    s_RegisteredPlayerloopCallback = false;
                    DisableRenderingAndInputCallbacks();
                }
            }
        }

        [AutoStaticsCleanupOnCodeReload]
        private static List<BaseRuntimePanel> s_SortedScreenOverlayPanels = new();
        [AutoStaticsCleanupOnCodeReload]
        private static List<BaseRuntimePanel> s_CachedWorldSpacePanels = new();
        [AutoStaticsCleanupOnCodeReload]
        private static List<BaseRuntimePanel> s_SortedPlayerPanels = new();
        [AutoStaticsCleanupOnCodeReload]
        private static bool s_PanelOrderingOrDrawInCameraDirty = true;
        [AutoStaticsCleanupOnCodeReload]
        internal static int s_ResolvedSortingIndexMax = 0;

        [NoAutoStaticsCleanup] // cleared by UnloadingUtility; auto cleanup would root PanelRenderer
        private static readonly HashSet<PanelRenderer> s_AllPanelRenderers = new();
        [NoAutoStaticsCleanup]
        private static readonly HashSet<PanelRenderer> s_DirtyPanelRenderers = new();

        public static void RenderOffscreenPanels()
        {
            var oldCam = Camera.current;
            var oldRT = RenderTexture.active;

            foreach (var panel in GetSortedScreenOverlayPlayerPanels())
            {
                if (panel.disposed)
                    continue;

                if (panel.targetTexture != null)
                {
                    // We don't want the state to be restored immediately because the next panel might be rendering
                    // to the same render texture
                    RenderPanel(panel, false);
                }
            }

            Camera.SetupCurrent(oldCam);
            RenderTexture.active = oldRT;
        }

        public static void RepaintPanel(BaseRuntimePanel panel)
        {
            var oldCam = Camera.current;
            var oldRT = RenderTexture.active;

            panel.Repaint();

            Camera.SetupCurrent(oldCam);
            RenderTexture.active = oldRT;
        }

        public static void RenderPanel(BaseRuntimePanel panel, bool restoreState = true)
        {
            // Panel must NOT have drawsInCameras set. Such panels are drawn by the render nodes.
            Debug.Assert(!panel.drawsInCameras);

            var oldCam = Camera.current;
            var oldRT = RenderTexture.active;

            panel.Render();

            if (!panel.drawsInCameras && restoreState)
            {
                Camera.SetupCurrent(oldCam);
                RenderTexture.active = oldRT;
            }
        }

        [AutoStaticsCleanupOnCodeReload]
        private static List<BaseRuntimePanel> s_OverlayPanelsToRender = new();
        [AutoStaticsCleanupOnCodeReload]
        private static List<int> s_OverlaySortKeys = new();
        [AutoStaticsCleanupOnCodeReload]
        private static int[] s_OverlaySortKeyBuffer = new int[16];

        // Canvas sorting orders are integers, so a panel draws after every canvas whose order is at most floor(sortingPriority).
        internal static int ToOverlaySortKey(float sortingPriority)
        {
            if (float.IsNaN(sortingPriority))
                return int.MinValue;

            double key = Math.Floor(sortingPriority);
            if (key <= int.MinValue)
                return int.MinValue;
            if (key >= int.MaxValue)
                return int.MaxValue;
            return (int)key;
        }

        static bool IsTransient(BaseRuntimePanel panel)
        {
            // Filter out transient panels (Shader graph preview Manager for example)
            return panel is IRuntimePanel runtimePanel && runtimePanel.panelSettings != null && runtimePanel.panelSettings.isTransient;
        }

        // Fills the overlay panels drawn on displayIndex and their sort keys, in draw order.
        internal static void GetOverlayLayers(int displayIndex, List<BaseRuntimePanel> outPanels, List<int> outSortKeys)
        {
            var sortKey = int.MinValue;
            foreach (var panel in GetSortedScreenOverlayPlayerPanels())
            {
                if (panel.disposed)
                    continue;

                // Keys never decrease, so a panel never draws before one sorted ahead of it, even on another display.
                sortKey = Math.Max(sortKey, ToOverlaySortKey(panel.sortingPriority));

                if (IsTransient(panel) || panel.targetDisplay != displayIndex || panel.targetTexture != null)
                    continue;

                outPanels.Add(panel);
                outSortKeys.Add(sortKey);
            }
        }

        internal static void CollectOverlayLayers(int displayIndex)
        {
            s_OverlayPanelsToRender.Clear();
            s_OverlaySortKeys.Clear();
            GetOverlayLayers(displayIndex, s_OverlayPanelsToRender, s_OverlaySortKeys);

            var count = s_OverlaySortKeys.Count;
            if (count == 0)
                return;

            if (s_OverlaySortKeyBuffer.Length < count)
                s_OverlaySortKeyBuffer = new int[Math.Max(count, s_OverlaySortKeyBuffer.Length * 2)];
            s_OverlaySortKeys.CopyTo(s_OverlaySortKeyBuffer);
            UIElementsOverlaySource.AppendOverlayLayers(new ReadOnlySpan<int>(s_OverlaySortKeyBuffer, 0, count));
        }

        internal static void RenderOverlayLayers(int displayIndex, int first, int last)
        {
            last = Math.Min(last, s_OverlayPanelsToRender.Count);
            for (var i = first; i < last; ++i)
            {
                var panel = s_OverlayPanelsToRender[i];
                if (!panel.disposed)
                    RenderPanel(panel);
            }
        }

        internal static bool IsDisplayUsedByOverlays(int displayIndex)
        {
            foreach (var panel in GetSortedScreenOverlayPlayerPanels())
            {
                if (!panel.disposed && !IsTransient(panel) && panel.targetDisplay == displayIndex && panel.targetTexture == null)
                    return true;
            }
            return false;
        }

        internal static void EndRenderOverlays(int displayIndex)
        {
            s_OverlayPanelsToRender.Clear();
            RenderWorldSpaceDebuggerOverlayPanels(displayIndex);
        }

        // World-space panels are drawn by the render nodes and never go through Panel.Render(),
        // so the debugger overlay panel piggyback in Panel.Render() never runs for them. Composite
        // their debugger overlays over the display, after all screen overlay panels.
        private static void RenderWorldSpaceDebuggerOverlayPanels(int displayIndex)
        {
            foreach (var panel in GetWorldSpacePlayerPanels())
            {
                if (panel.targetDisplay != displayIndex)
                    continue;

                if (panel.panelDebug?.debuggerOverlayPanel is not Panel overlayPanel)
                    continue;

                // This is called after the camera(s) are done rendering, so the last camera
                // viewport will leak here. The debugger overlay must composite over the whole
                // target, so force a fullscreen viewport (same as BaseRuntimePanel.Render()).
                var rt = RenderTexture.active;
                int width = rt != null ? rt.width : BaseRuntimePanel.getScreenRenderingWidth(displayIndex);
                int height = rt != null ? rt.height : BaseRuntimePanel.getScreenRenderingHeight(displayIndex);
                GL.Viewport(new Rect(0, 0, width, height));

                overlayPanel.Render();
            }
        }

        public static void RepaintPanels(bool onlyOffscreen)
        {
            foreach (BaseRuntimePanel panel in GetSortedPlayerPanels())
            {
                if (panel.disposed)
                    continue;

                if (!onlyOffscreen || panel.targetTexture != null)
                    RepaintPanel(panel);
            }

            TextGenerationInfo.OnRepaintEnd();
        }

        [AutoStaticsCleanupOnCodeReload]
        internal static Object activeEventSystem { get; private set; }
        internal static bool useDefaultEventSystem => overrideUseDefaultEventSystem ?? activeEventSystem == null;
        [AutoStaticsCleanupOnCodeReload]
        internal static bool? overrideUseDefaultEventSystem { get; set; }
        [NoAutoStaticsCleanup]
        internal static bool autoUpdateEventSystem { get; set; } = true;

        [NoAutoStaticsCleanup]
        private static bool s_IsPlayMode = false;

        internal static bool isPlayMode => s_IsPlayMode;

        public static void RegisterEventSystem(Object eventSystem)
        {
            if (activeEventSystem != null && activeEventSystem != eventSystem && eventSystem.GetType().Name == "EventSystem")
                Debug.LogWarning("There can be only one active Event System.");
            activeEventSystem = eventSystem;
        }

        public static void UnregisterEventSystem(Object eventSystem)
        {
            if (activeEventSystem == eventSystem)
                activeEventSystem = null;
        }

        [AutoStaticsCleanupOnCodeReload]
        [IgnoreForUAL0015("Lazily re-created by the defaultEventSystem getter on next access after reload")]
        private static DefaultEventSystem s_DefaultEventSystem;
        internal static DefaultEventSystem defaultEventSystem =>
            s_DefaultEventSystem ?? (s_DefaultEventSystem = new DefaultEventSystem());

        // Runs at the end of PreUpdate so PanelRenderers awoken earlier in the frame invoke their UI reload callbacks before Update (UUM-154853).
        // Polling enabled state and sorting order is left to UpdatePanels, so this only processes renderers that were marked dirty.
        public static void PreparePanelRenderers()
        {
            if (s_DirtyPanelRenderers.Count == 0 && !PanelRenderer.shouldCheckForRequiredReinsertions)
                return;

            using (s_PreUpdatePanelRenderersMarker.Auto())
            {
                ProcessDirtyPanelRenderers();
            }
        }

        public static void UpdatePanels()
        {
            RemoveUnusedPanels();
            UIRenderDevice.ProcessDeviceFreeQueue();

            if (LayoutManager.IsSharedManagerCreated)
            {
                // This is already called in the Editor loop (UIElementsUtility) but we also need this in the Player
                // When profiling in Editor this may not show accurate results however
                LayoutManager.SharedManager.Collect();
            }

            if (ComponentManager.IsSharedManagerCreated)
            {
                ComponentManager.SharedManager.Collect();
            }

            // Not inside ComponentManager.Collect: that manager exists only once an unmanaged component
            // does, while a managed-only composition still queues finalizer releases.
            ComponentTypeSet.DrainPendingReleases();

            if (TextBufferStore.IsSharedManagerCreated)
            {
                TextBufferStore.SharedManager.Collect();
            }

            using (s_PreUpdatePanelRenderersMarker.Auto())
            {
                // Pre-update the PanelRenderers to warm-up the visual tree and panels
                PreUpdatePanelRenderers();
            }

            List<BaseRuntimePanel> sortedPlayerPanels = GetSortedPlayerPanels();

            // Early out to skip the loop below, and to avoid an Input Update when there are no panels
            if (sortedPlayerPanels.Count == 0)
                return;

            // Update panels from back to front. World space first, then screen overlay.
            foreach (BaseRuntimePanel panel in sortedPlayerPanels)
            {
                if (panel.disposed)
                    continue;

                panel.Update();
            }

            using (s_UpdatePanelRenderersMarker.Auto())
            {
                // Update the PanelRenderers after the panel update so that the layout is ready
                UpdatePanelRenderers();
            }

            _UpdateEventSystem();
        }

        // Used by XRI package
        internal static void UpdateEventSystem()
        {
            // UUM-139866: calling defaultEventSystem.Update throws if there are no panels
            if (GetSortedPlayerPanels().Count == 0)
                return;
            _UpdateEventSystem();
        }

        private static void _UpdateEventSystem()
        {
            if (s_IsPlayMode)
            {
                if (useDefaultEventSystem)
                {
                    defaultEventSystem.isInputReady = true;

                    if (autoUpdateEventSystem)
                    {
                        defaultEventSystem.Update();
                    }
                }
                else if (s_DefaultEventSystem != null)
                {
                    s_DefaultEventSystem.isInputReady = false;
                }
            }
        }

        internal static void MarkPotentiallyEmpty(PanelSettings settings)
        {
            if (!s_PotentiallyEmptyPanelSettings.Contains(settings))
                s_PotentiallyEmptyPanelSettings.Add(settings);
        }

        internal static void MarkPanelRendererDirty(PanelRenderer panelRenderer)
        {
            s_DirtyPanelRenderers.Add(panelRenderer);
            s_AllPanelRenderers.Add(panelRenderer);
        }

        internal static void RemovePanelRenderer(PanelRenderer panelRenderer)
        {
            // The inherited panelSettings resolves parentUI, and while a prefab unloads that reloads a parent that is
            // already gone
            if (panelRenderer.rootVisualElement != null)
                panelRenderer.ownPanelSettings?.DetachPanelComponent(panelRenderer);

            s_AllPanelRenderers.Remove(panelRenderer);
            s_DirtyPanelRenderers.Remove(panelRenderer);
        }

        private static void PreUpdatePanelRenderers()
        {
            // Refresh enabled state and sorting order
            foreach (var panelRenderer in s_AllPanelRenderers)
            {
                UpdateEnabledState(panelRenderer);
                UpdateSortingOrder(panelRenderer);
            }

            ProcessDirtyPanelRenderers();
        }

        private static void ProcessDirtyPanelRenderers()
        {
            // Process dirty assets
            PanelRenderer.shouldCheckForRequiredReinsertions |= s_DirtyPanelRenderers.Count > 0;

            foreach (var panelRenderer in s_DirtyPanelRenderers)
            {
                if (!panelRenderer.enabled)
                    continue;

                panelRenderer.RefreshAssets();
            }
            s_DirtyPanelRenderers.Clear();

            // Process hierarchy changes and sorting orders
            if (PanelRenderer.shouldCheckForRequiredReinsertions)
            {
                PanelRenderer.shouldCheckForRequiredReinsertions = false;

                // We need to re-sort the panel renderers
                foreach (var panelRenderer in s_AllPanelRenderers)
                {
                    panelRenderer.ReactToHierarchyChanges();
                }
            }
        }

        private static void UpdatePanelRenderers()
        {
            // Update all PanelRenderers now
            foreach (var panelRenderer in s_AllPanelRenderers)
            {
                if (panelRenderer.enabled)
                    ((IPanelComponent)panelRenderer).PerformUpdate();
            }
        }

        private static void UpdateEnabledState(PanelRenderer panelRenderer)
        {
            if (panelRenderer.enabled == panelRenderer.previousEnabled)
                return;

            var ps = panelRenderer.panelSettings as PanelSettings;
            if (panelRenderer.enabled)
            {
                panelRenderer.requiresReinsertion = true;

                // UUM-147875: requiresReinsertion may be already true, which will skip shouldCheckForRequiredReinsertions
                PanelRenderer.shouldCheckForRequiredReinsertions = true;
            }
            else
            {
                panelRenderer.RemoveFromHierarchy();
            }

            panelRenderer.previousEnabled = panelRenderer.enabled;
        }

        private static void UpdateSortingOrder(PanelRenderer panelRenderer)
        {
            Renderer r = (Renderer)panelRenderer;
            if (r.sortingOrder == panelRenderer.previousSortingOrder)
                return;

            panelRenderer.previousSortingOrder = r.sortingOrder;
            panelRenderer.requiresReinsertion = true;
        }

        [AutoStaticsCleanupOnCodeReload]
        private static List<PanelSettings> s_PotentiallyEmptyPanelSettings = new List<PanelSettings>();
        internal static void RemoveUnusedPanels()
        {
            foreach (PanelSettings psetting in s_PotentiallyEmptyPanelSettings)
            {
                var attachedPanelComponents = psetting.m_AttachedPanelComponentsList;
                if ((attachedPanelComponents == null || attachedPanelComponents.m_AttachedPanelComponents.Count == 0))
                {
                    // The runtime panel is unused, dispose it immediately as we dont want any side effect of keeping the panel alive.
                    // It'll be recreated if it's used again.
                    psetting.DisposePanel();
                }
            }
            s_PotentiallyEmptyPanelSettings.Clear();

            // This check is necessary because neither OnDisable or OnDestroy are called when deleting an asset
            // from the project browser.
            List<PanelSettings> toDispose = null;
            foreach (var panel in GetSortedPlayerPanels())
            {
                if (!panel.ownerObject && panel.ownerObject is PanelSettings psettings)
                    (toDispose ??= new()).Add(psettings);
            }
            if (toDispose != null)
            {
                foreach (var psettings in toDispose)
                    psettings.DisposePanel();
            }
        }

        public static void EnableRenderingAndInputCallbacks()
        {
            UIElementsRuntimeUtilityNative.SetRenderingCallbacks(RepaintPanels, RenderOffscreenPanels);
            UIElementsOverlaySource.Register();
        }

        public static void DisableRenderingAndInputCallbacks()
        {
            UIElementsOverlaySource.Unregister();
            UIElementsRuntimeUtilityNative.UnsetRenderingCallbacks();

            if (s_DefaultEventSystem != null)
                s_DefaultEventSystem.isInputReady = false;
        }

        internal static void SetPanelOrderingDirty()
        {
            s_PanelOrderingOrDrawInCameraDirty = true;
        }

        internal static void SetPanelsDrawInCameraDirty()
        {
            s_PanelOrderingOrDrawInCameraDirty = true;
        }

        internal static List<BaseRuntimePanel> GetWorldSpacePlayerPanels()
        {
            if (s_PanelOrderingOrDrawInCameraDirty)
                SortPanels();
            return s_CachedWorldSpacePanels;
        }

        public static List<BaseRuntimePanel> GetSortedScreenOverlayPlayerPanels()
        {
            if (s_PanelOrderingOrDrawInCameraDirty)
                SortPanels();
            return s_SortedScreenOverlayPanels;
        }

        public static List<BaseRuntimePanel> GetSortedPlayerPanels()
        {
            if (s_PanelOrderingOrDrawInCameraDirty)
                SortPanels();
            return s_SortedPlayerPanels;
        }

        // For unit tests and ugui interop
        internal static List<IRuntimePanel> GetSortedPlayerPanelsInternal()
        {
            List<IRuntimePanel> outPanels = new ();
            foreach (var panel in GetSortedPlayerPanels())
                if(panel is IRuntimePanel p)
                    outPanels.Add(p);
            return outPanels;
        }

        private static void SortPanels()
        {
            s_SortedScreenOverlayPanels.Clear();
            s_CachedWorldSpacePanels.Clear();
            GetPlayerPanelsByRenderMode(s_SortedScreenOverlayPanels, s_CachedWorldSpacePanels);

            s_SortedScreenOverlayPanels.Sort((runtimePanelA, runtimePanelB) =>
            {
                if (runtimePanelA == null || runtimePanelB == null)
                {
                    // Should never happen, so just being safe (after all there's a cast happening).
                    return 0;
                }

                var diff = runtimePanelA.sortingPriority - runtimePanelB.sortingPriority;

                if (Mathf.Approximately(0, diff))
                {
                    // They're the same value, compare their count (panels created first show up first).
                    return runtimePanelA.m_RuntimePanelCreationIndex.CompareTo(runtimePanelB.m_RuntimePanelCreationIndex);
                }

                return (diff < 0) ? -1 : 1;
            });

            for (var i = 0; i < s_SortedScreenOverlayPanels.Count; i++)
            {
                var runtimePanel = s_SortedScreenOverlayPanels[i];
                runtimePanel.resolvedSortingIndex = i;
            }
            s_ResolvedSortingIndexMax = s_SortedScreenOverlayPanels.Count - 1;

            // Update panels from back to front. World space first, then screen overlay.
            s_SortedPlayerPanels.Clear();
            foreach (var panel in s_CachedWorldSpacePanels)
                s_SortedPlayerPanels.Add(panel);
            foreach (var panel in s_SortedScreenOverlayPanels)
                s_SortedPlayerPanels.Add(panel);

            s_PanelOrderingOrDrawInCameraDirty = false;
        }

        internal static Vector2 MultiDisplayBottomLeftToPanelPosition(Vector2 position, out int? targetDisplay)
        {
            var screenPosition = MultiDisplayToLocalScreenPosition(position, out targetDisplay);
            return ScreenBottomLeftToPanelPosition(screenPosition, targetDisplay ?? 0);
        }

        internal static Vector2 MultiDisplayToLocalScreenPosition(Vector2 position, out int? targetDisplay)
        {
            var relativePosition = Display.RelativeMouseAt(position);
            if (relativePosition != Vector3.zero)
            {
                targetDisplay = (int)relativePosition.z;
                return relativePosition;
            }
            targetDisplay = Display.activeEditorGameViewTarget;
            return position;
        }

        internal static Vector2 ScreenBottomLeftToPanelPosition(Vector2 position, int targetDisplay)
        {
            // Flip positions Y axis between input and UITK
            return FlipY(position, GetScreenHeightForDisplay(targetDisplay));
        }

        internal static Vector2 ScreenBottomLeftToPanelDelta(Vector2 delta)
        {
            // Flip deltas Y axis between input and UITK
            return FlipDeltaY(delta);
        }

        internal static Vector2 PanelToScreenBottomLeftPosition(Vector2 panelPosition, int targetDisplay)
        {
            // Flip positions Y axis between input and UITK
            return FlipY(panelPosition, GetScreenHeightForDisplay(targetDisplay));
        }

        internal static Vector2 FlipY(Vector2 p, float displayHeight)
        {
            p.y = displayHeight - p.y;
            return p;
        }

        private static Vector2 FlipDeltaY(Vector2 delta)
        {
            delta.y = -delta.y;
            return delta;
        }

        /// <summary>
        /// Screen-space height for <paramref name="targetDisplay"/> used when mapping between screen and panel coordinates.
        /// In the editor, prefers the game view surface from <c>PanelSettings.GetGameViewRenderInfo</c> when available.
        /// </summary>
        /// <remarks>
        /// Using game-view height for display 0 can be sensitive in some editor unit tests; see EventSystemTests.ClickEventIsSent history.
        /// </remarks>
        internal static float GetScreenHeightForDisplay(int targetDisplay)
        {
            var gameView = PanelSettings.GetGameViewRenderInfo?.Invoke(targetDisplay);
            if (gameView != null)
                return gameView.targetSize.y;
            if (targetDisplay > 0 && targetDisplay < Display.displays.Length)
                return Display.displays[targetDisplay].systemHeight;

            // Legacy behavior as fallback if no game view info is available
            return Screen.height;
        }

        // Don't rely on Application.isPlaying because its value is true for a few extra frames
        // where some objects are not created yet or already destroyed.
        internal static void OnEnteredPlayMode()
        {
            s_IsPlayMode = true;
        }

        internal static void OnExitingPlayMode()
        {
            s_IsPlayMode = false;

            if (s_DefaultEventSystem != null)
                s_DefaultEventSystem.isInputReady = false;
        }
    }
}
