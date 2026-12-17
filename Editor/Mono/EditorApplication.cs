// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Scripting;
using UnityEditorInternal;
using UnityEditor.Scripting;
using UnityEngine.TestTools;
using Unity.Profiling;
using UnityEditor.Profiling;
using UnityEditor.SceneManagement;
using UnityEditor.VersionControl;
using UnityEngine.Bindings;
using UnityEngine.Profiling;
using UnityEngine.UIElements;

namespace UnityEditor
{
    public enum PlayModeStateChange
    {
        EnteredEditMode,
        ExitingEditMode,
        EnteredPlayMode,
        ExitingPlayMode,
    }

    // Must be kept in sync with enum in ScriptCompilationPipeline.h
    internal enum ScriptChangesDuringPlayOptions
    {
        RecompileAndContinuePlaying = 0,
        RecompileAfterFinishedPlaying = 1,
        StopPlayingAndRecompile = 2
    }

    public enum PauseState
    {
        Paused,
        Unpaused,
    }

    public class ApplicationTitleDescriptor
    {
        [Obsolete("Do not create your own instance of ApplicationTitleDescriptor. Use the one provided by EditorApplication.updateMainWindowTitle instead.")]
        public ApplicationTitleDescriptor(string projectName, string unityVersion, string activeSceneName, string targetName, bool codeCoverageEnabled)
            : this(projectName, "Unity", unityVersion, activeSceneName, targetName, codeCoverageEnabled) {}

        internal ApplicationTitleDescriptor(string projectName, string unityProductName, string unityVersion, string activeSceneName, string targetName, bool codeCoverageEnabled)
        {
            title = "";
            this.projectName = projectName;
            this.unityProductName = unityProductName;
            this.unityVersion = unityVersion;
            this.activeSceneName = activeSceneName;
            this.targetName = targetName;
            this.codeCoverageEnabled = codeCoverageEnabled;
        }

        public string title;
        public string projectName { get; private set; }
        public string unityProductName { get; private set; }
        public string unityVersion { get; private set; }
        public string activeSceneName { get; private set; }
        public string targetName { get; private set; }
        public bool codeCoverageEnabled { get; private set; }
    }

    public sealed partial class EditorApplication
    {
        [AutoStaticsCleanupOnCodeReload]
        internal static UnityAction projectWasLoaded;
        [AutoStaticsCleanupOnCodeReload]
        internal static UnityAction editorApplicationQuit;

        [RequiredByNativeCode]
        static void Internal_ProjectWasLoaded()
        {
            projectWasLoaded?.Invoke();
        }

        [RequiredByNativeCode]
        static bool Internal_EditorApplicationWantsToQuit()
        {
            if (!m_WantsToQuitEvent.hasSubscribers)
                return true;

            foreach (Func<bool> continueQuit in m_WantsToQuitEvent)
            {
                try
                {
                    if (!continueQuit())
                        return false;
                }
                catch (Exception exception)
                {
                    Debug.LogWarningFormat("EditorApplication.wantsToQuit: Exception raised during quit event."
                        + Environment.NewLine +
                        "Check the exception error's callstack to find out which event handler threw the exception.");
                    Debug.LogException(exception);

                    if (InternalEditorUtility.isHumanControllingUs)
                    {
                        string st = exception.StackTrace;
                        StringBuilder dialogText = new StringBuilder("An exception was thrown here:");
                        dialogText.AppendLine(Environment.NewLine);
                        dialogText.AppendLine(st.Substring(0, st.IndexOf(Environment.NewLine)));

                        bool abortQuit = !EditorUtility.DisplayDialog("Error while quitting",
                            dialogText.ToString(),
                            "Ignore", "Cancel Quit");

                        if (abortQuit)
                            return false;
                    }
                }
            }

            return true;
        }

        [RequiredByNativeCode]
        static void Internal_EditorApplicationQuit()
        {
            // VersionControlObject might depend on packages that cleanup themselves using quitting event.
            // Therefore it's important to deactivate it beforehand.
            VersionControlManager.Deactivate();

            foreach (var evt in m_QuittingEvent)
                evt();
            editorApplicationQuit?.Invoke();
        }

        // Delegate to be called for every visible list item in the ProjectWindow on every OnGUI event.
        public delegate void ProjectWindowItemCallback(string guid, Rect selectionRect);
        [Obsolete("ProjectWindowItemInstanceCallback is obsolete. Use ProjectWindowItemByEntityIdCallback instead.", true)]
        public delegate void ProjectWindowItemInstanceCallback(int instanceID, Rect selectionRect);
        public delegate void ProjectWindowItemByEntityIdCallback(EntityId entityId, Rect selectionRect);

        // Delegate for OnGUI events for every visible list item in the ProjectWindow.
        [AutoStaticsCleanupOnCodeReload]
        public static ProjectWindowItemCallback projectWindowItemOnGUI;
        [Obsolete("projectWindowItemInstanceOnGUI is obsolete. Use projectWindowItemByEntityIdOnGUI instead.", true)]
        [NoAutoStaticsCleanup] // obsolete (error): never assignable in source, always null, nothing to clean
        public static ProjectWindowItemInstanceCallback projectWindowItemInstanceOnGUI;
        [AutoStaticsCleanupOnCodeReload]
        public static ProjectWindowItemByEntityIdCallback projectWindowItemByEntityIdOnGUI;

        // Can be used to ensure repaint of the ProjectWindow.
        public static void RepaintProjectWindow()
        {
            foreach (ProjectBrowser pb in ProjectBrowser.GetAllProjectBrowsers())
                pb.Repaint();
        }

        // Can be used to ensure repaint of AnimationWindow
        public static void RepaintAnimationWindow()
        {
            var allAnimationWindows = AnimationWindowCallbacks.GetAllAnimationWindows();
            foreach (var window in allAnimationWindows)
                window.Repaint();
        }

        // Delegate to be called for every visible list item in the HierarchyWindow on every OnGUI event.
        [Obsolete("HierarchyWindowItemCallback is obsolete. Use HierarchyWindowItemByEntityIdCallback instead.", true)]
        public delegate void HierarchyWindowItemCallback(int instanceID, Rect selectionRect);
        public delegate void HierarchyWindowItemByEntityIdCallback(EntityId entityId, Rect selectionRect);

        // Delegate for OnGUI events for every visible list item in the HierarchyWindow.
        [Obsolete("hierarchyWindowItemOnGUI is obsolete. Use hierarchyWindowItemByEntityIdOnGUI instead.", true)]
        [NoAutoStaticsCleanup] // obsolete (error): never assignable in source, always null, nothing to clean
        public static HierarchyWindowItemCallback hierarchyWindowItemOnGUI;
        [AutoStaticsCleanupOnCodeReload]
        public static HierarchyWindowItemByEntityIdCallback hierarchyWindowItemByEntityIdOnGUI;

        // Delegate for refreshing hierarchies.
        [AutoStaticsCleanupOnCodeReload]
        internal static CallbackFunction refreshHierarchy;

        // Can be used to ensure repaint of the HierarchyWindow.
        public static void RepaintHierarchyWindow()
        {
            refreshHierarchy?.Invoke();
        }

        // Delegate for dirtying hierarchy sorting.
        [AutoStaticsCleanupOnCodeReload]
        internal static CallbackFunction dirtyHierarchySorting;

        public static void DirtyHierarchyWindowSorting()
        {
            dirtyHierarchySorting?.Invoke();
        }

        // Delegate to be called from [[EditorApplication]] callbacks.
        public delegate void CallbackFunction();

        // Delegate to be called from [[EditorApplication]] contextual inspector callbacks.
        public delegate void SerializedPropertyCallbackFunction(GenericMenu menu, SerializedProperty property);

        // Delegate for generic updates.
        [AutoStaticsCleanupOnCodeReload]
        // Subscribers attach through their own lifecycle and re-subscribe after a code reload, so the
        // cleared invocation list refills itself.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
        public static CallbackFunction update;

        [AutoStaticsCleanupOnCodeReload]
        private static DelegateWithPerformanceTracker<CallbackFunction> m_UpdateEvent = new DelegateWithPerformanceTracker<CallbackFunction>($"{nameof(EditorApplication)}.{nameof(update)}");

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        [AutoStaticsCleanupOnCodeReload]
        // Subscribers attach through their own lifecycle and re-subscribe after a code reload, so the
        // cleared invocation list refills itself.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
        internal static event CallbackFunction tick;

        public static event Func<bool> wantsToQuit
        {
            add => m_WantsToQuitEvent.Add(value);
            remove => m_WantsToQuitEvent.Remove(value);
        }
        [AutoStaticsCleanupOnCodeReload]
        // Backing store for the wantsToQuit event: subscribers attach through their own lifecycle - main view
        // and window OnEnable, search and scenario initialization - so the cleared store refills itself.
        [IgnoreForUAL0015("Event backing store whose subscribers re-register through their own lifecycle")]
        private static EventWithPerformanceTracker<Func<bool>> m_WantsToQuitEvent = new EventWithPerformanceTracker<Func<bool>>($"{nameof(EditorApplication)}.{nameof(wantsToQuit)}");

        public static event Action quitting
        {
            add => m_QuittingEvent.Add(value);
            remove => m_QuittingEvent.Remove(value);
        }
        [AutoStaticsCleanupOnCodeReload]
        // Backing store for the quitting event: subscribers attach through their own lifecycle and
        // re-subscribe after a code reload, so the cleared store refills itself.
        [IgnoreForUAL0015("Event backing store whose subscribers re-register through their own lifecycle")]
        private static EventWithPerformanceTracker<Action> m_QuittingEvent = new EventWithPerformanceTracker<Action>($"{nameof(EditorApplication)}.{nameof(quitting)}");

        [AutoStaticsCleanupOnCodeReload]
        // One-shot delegate slot: it is read and set back to null on every tick, and callers re-add
        // themselves whenever they need another delayed call, so nothing persists here by design.
        [IgnoreForUAL0015("One-shot delayed-call slot, nulled on every tick and re-added by callers")]
        public static CallbackFunction delayCall;
        [AutoStaticsCleanupOnCodeReload]
        private static DelegateWithPerformanceTracker<CallbackFunction> m_DelayCallEvent = new DelegateWithPerformanceTracker<CallbackFunction>($"{nameof(EditorApplication)}.{nameof(delayCall)}");

        [VisibleToOtherModules("UnityEditor.BurstModule", "UnityEditor.ProjectAuditorModule")]
        internal static Action CallDelayed(CallbackFunction action, double delaySeconds = 0.0f)
        {
            var startTime = DateTime.UtcNow;
            CallbackFunction delayedHandler = null;
            delayedHandler = new CallbackFunction(() =>
            {
                if ((DateTime.UtcNow - startTime).TotalSeconds < delaySeconds)
                    return;
                tick -= delayedHandler;
                action();
            });
            tick += delayedHandler;
            if (delaySeconds == 0f)
                SignalTick();

            return () => tick -= delayedHandler;
        }

        // Each time an object is (or a group of objects are) created, renamed, parented, unparented or destroyed this callback is raised.
        public static event Action hierarchyChanged
        {
            add => m_HierarchyChangedEvent.Add(value);
            remove => m_HierarchyChangedEvent.Remove(value);
        }
        [AutoStaticsCleanupOnCodeReload]
        // Backing list for the hierarchyChanged event: subscribers attach through their own lifecycle and
        // re-subscribe after a code reload, so the cleared list refills itself.
        [IgnoreForUAL0015("Event backing store whose subscribers re-register through their own lifecycle")]
        private static EventWithPerformanceTracker<Action> m_HierarchyChangedEvent = new EventWithPerformanceTracker<Action>($"{nameof(EditorApplication)}.{nameof(hierarchyChanged)}");

        [Obsolete("Use EditorApplication.hierarchyChanged")]
        [AutoStaticsCleanupOnCodeReload]
        public static CallbackFunction hierarchyWindowChanged;

        public static event Action projectChanged
        {
            add => m_ProjectChangedEvent.Add(value);
            remove => m_ProjectChangedEvent.Remove(value);
        }
        [AutoStaticsCleanupOnCodeReload]
        // Backing list for the projectChanged event: subscribers attach through their own lifecycle and
        // re-subscribe after a code reload, so the cleared list refills itself.
        [IgnoreForUAL0015("Event backing store whose subscribers re-register through their own lifecycle")]
        private static EventWithPerformanceTracker<Action> m_ProjectChangedEvent = new EventWithPerformanceTracker<Action>($"{nameof(EditorApplication)}.{nameof(projectChanged)}");

        [Obsolete("Use EditorApplication.projectChanged")]
        [AutoStaticsCleanupOnCodeReload]
        public static CallbackFunction projectWindowChanged;

        [AutoStaticsCleanupOnCodeReload]
        public static CallbackFunction searchChanged;

        [AutoStaticsCleanupOnCodeReload]
        internal static CallbackFunction assetLabelsChanged;

        [AutoStaticsCleanupOnCodeReload]
        internal static CallbackFunction assetBundleNameChanged;

        [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.GraphToolkitModule", "UnityEditor.UIToolkitAuthoringModule")]
        [AutoStaticsCleanupOnCodeReload]
        // Subscribers attach through their own lifecycle - an [OnCodeLoaded] initializer in the UI asset
        // registry, the UI Builder scoped class constructor and clients calling RegisterFileSavedCallback -
        // so the cleared invocation list refills itself.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
        internal static CallbackFunction fileMenuSaved;

        [AutoStaticsCleanupOnCodeReload]
        internal static event Action frameAndRenameNewGameObject;

        [RequiredByNativeCode]
        internal static void Internal_FrameAndRenameNewGameObject()
        {
            frameAndRenameNewGameObject?.Invoke();
        }

        // Delegate for changed keyboard modifier keys.
        [AutoStaticsCleanupOnCodeReload]
        // Subscribers attach through their own lifecycle and re-subscribe after a code reload, so the
        // cleared invocation list refills itself.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
        public static CallbackFunction modifierKeysChanged;

        public static event Action<PauseState> pauseStateChanged
        {
            add => m_PauseStateChangedEvent.Add(value);
            remove => m_PauseStateChangedEvent.Remove(value);
        }
        [AutoStaticsCleanupOnCodeReload]
        // Backing store for the pauseStateChanged event: subscribers attach through their own lifecycle and
        // re-subscribe after a code reload, so the cleared store refills itself.
        [IgnoreForUAL0015("Event backing store whose subscribers re-register through their own lifecycle")]
        private static EventWithPerformanceTracker<Action<PauseState>> m_PauseStateChangedEvent = new EventWithPerformanceTracker<Action<PauseState>>($"{nameof(EditorApplication)}.{nameof(pauseStateChanged)}");

        public static event Action<PlayModeStateChange> playModeStateChanged
        {
            add => m_PlayModeStateChangedEvent.Add(value);
            remove => m_PlayModeStateChangedEvent.Remove(value);
        }
        [AutoStaticsCleanupOnCodeReload]
        // Backing list for the playModeStateChanged event: subscribers attach through their own lifecycle
        // and re-subscribe after a code reload, so the cleared list refills itself.
        [IgnoreForUAL0015("Event backing store whose subscribers re-register through their own lifecycle")]
        private static EventWithPerformanceTracker<Action<PlayModeStateChange>> m_PlayModeStateChangedEvent = new EventWithPerformanceTracker<Action<PlayModeStateChange>>($"{nameof(EditorApplication)}.{nameof(playModeStateChanged)}");

        [VisibleToOtherModules]
        internal static event Action enterPlayModePreStart
        {
            add => m_EnterPlayModePreStartEvent.Add(value);
            remove => m_EnterPlayModePreStartEvent.Remove(value);
        }
        [AutoStaticsCleanupOnCodeReload]
        private static EventWithPerformanceTracker<Action> m_EnterPlayModePreStartEvent = new EventWithPerformanceTracker<Action>($"{nameof(EditorApplication)}.{nameof(enterPlayModePreStart)}");

        [Obsolete("Use EditorApplication.playModeStateChanged and/or EditorApplication.pauseStateChanged")]
        [AutoStaticsCleanupOnCodeReload]
        public static CallbackFunction playmodeStateChanged;

        // Global key up/down or mouse up/down/drag events that were not handled by anyone
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        [AutoStaticsCleanupOnCodeReload]
        // Subscribers attach through their own lifecycle: ShortcutIntegration re-adds its handler when the
        // enabled flag is set again while lazily recreating its controller.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
        internal static Action<Event> globalEventHandler;
        [AutoStaticsCleanupOnCodeReload]
        internal static Action<Event> shortcutHelperBarEventHandler;

        // Returns true when the pressed keys are defined in the Trigger
        [AutoStaticsCleanupOnCodeReload]
        // ShortcutIntegration re-adds its handler from InitializeController, which runs again the first
        // time the shortcut controller is accessed after a code reload.
        [IgnoreForUAL0015("Handler re-added by ShortcutIntegration when its controller is lazily recreated")]
        internal static Func<bool> doPressedKeysTriggerAnyShortcut;

        [AutoStaticsCleanupOnCodeReload]
        // Subscribers attach through their own lifecycle - ShortcutIntegration re-subscribes when its
        // controller is lazily recreated - so the cleared invocation list refills itself.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
        public static event Action<bool> focusChanged;

        // Windows were reordered
        [AutoStaticsCleanupOnCodeReload]
        internal static CallbackFunction windowsReordered;

        // Global contextual menus for inspector values
        [AutoStaticsCleanupOnCodeReload]
        // Subscribers re-register through their own lifecycle after a code load: the animation menu goes
        // through AnimationPropertyContextualMenu.Instance, which recreates itself on next use, and the
        // inspector-side subscribers re-attach from OnEnable.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code load")]
        public static SerializedPropertyCallbackFunction contextualPropertyMenu;

        [AutoStaticsCleanupOnCodeReload]
        public static event Action<ApplicationTitleDescriptor> updateMainWindowTitle;

        static readonly bool k_ShowScriptingBackendInTitle = Application.HasARGV("displayScriptingBackend");

        const string k_ScriptingBackendName = "CoreCLR";

        static readonly string k_ProcessArchitectureName = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

        internal static string GetDefaultMainWindowTitle(ApplicationTitleDescriptor desc)
        {
            // de facto dev tool window title conventions:
            // https://unity.slack.com/archives/C06TQ0QMQ/p1550046908037800
            //
            // _windows_ & _linux_
            //
            //   <Project> - <ThingImEditing> [- <MaybeSomeBuildConfigStuff>] - <AppName> [<ProbablyVersionToo>]
            //
            //   this is done to keep the most important data at the front to deal with truncation that happens
            //   in various interfaces like alt-tab and hover taskbar icon.
            //
            // _mac_
            //
            //   <ThingImEditing> - <Project> [- <MaybeSomeBuildConfigStuff>] - <AppName> [<ProbablyVersionToo>]
            //
            //   most macOS apps show the icon of "ThingImEditing" in front of the title, so it makes sense
            //   for the icon to be next to what it represents. (Unity does not currently show the icon though.)
            //

            var title = Application.platform == RuntimePlatform.OSXEditor
                ? $"{desc.activeSceneName} - {desc.projectName}"
                : $"{desc.projectName} - {desc.activeSceneName}";

            // FUTURE: [CODE COVERAGE] and the build target info do not belong in the title bar. they
            // are there now because we want them to be always-visible to user, which normally would be a) buildconfig
            // bar or b) status bar, but we don't have a) and our b) needs work to support such a thing.

            if (!string.IsNullOrEmpty(desc.targetName))
            {
                title += $" - {desc.targetName}";
            }

            title += $" - {desc.unityProductName} ({desc.unityVersion})";

            if (desc.codeCoverageEnabled)
            {
                title += " " + L10n.Tr("[CODE COVERAGE]", null);
            }

            title += $" ({k_ProcessArchitectureName})";

            if (k_ShowScriptingBackendInTitle)
            {
                title += $" ({k_ScriptingBackendName})";
            }

            return title;
        }

        [RequiredByNativeCode]
        internal static string BuildMainWindowTitle()
        {
            var desc = GetApplicationTitleDescriptor();
            updateMainWindowTitle?.Invoke(desc);

            return desc.title;
        }

        internal static ApplicationTitleDescriptor GetApplicationTitleDescriptor()
        {
            var activeSceneName = string.IsNullOrEmpty(SceneManager.GetActiveScene().path)
                ? L10n.Tr("Untitled", null)
                : Path.GetFileNameWithoutExtension(SceneManager.GetActiveScene().path);

            string unityVersion;
            if (Unsupported.IsSourceBuild())
                unityVersion = GetSourceBuildDisplayVersion();
            else if (Unsupported.IsDeveloperMode())
                unityVersion = InternalEditorUtility.GetUnityDisplayVersion();
            else
                unityVersion = Application.unityVersion;

            var projectString = PreferencesProvider.useProjectPathInTitle
                ? Path.GetFullPath(Path.Combine(Application.dataPath, ".."))
                : GetDefaultProjectName();

            var desc = new ApplicationTitleDescriptor(
                projectString,
                InternalEditorUtility.GetUnityProductName(),
                unityVersion,
                activeSceneName,
                BuildPipeline.GetBuildTargetGroupDisplayName(BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget)),
                Coverage.enabled
            );

            desc.title = GetDefaultMainWindowTitle(desc);

            return desc;
        }

        // Official branches omit the hash and branch from the display version; local builds always show both
        static string GetSourceBuildDisplayVersion()
        {
            var version = InternalEditorUtility.GetUnityDisplayVersionVerbose();
            var branch = InternalEditorUtility.GetUnityBuildBranch();
            if (!string.IsNullOrEmpty(branch) && !version.EndsWith(branch, StringComparison.Ordinal))
                version += "_" + branch;
            return version;
        }

        internal static string GetDefaultProjectName()
        {
            return isTemporaryProject ? PlayerSettings.productName : Path.GetFileName(Path.GetDirectoryName(Application.dataPath));
        }

        [RequiredByNativeCode]
        internal static void Internal_CallUpdateFunctions()
        {
            if (update == null)
                return;

            foreach (var evt in m_UpdateEvent.UpdateAndInvoke(update))
                evt();
        }

        [RequiredByNativeCode]
        internal static void Internal_InvokeTickEvents()
        {
            tick?.Invoke();
        }

        [RequiredByNativeCode]
        internal static void Internal_CallDelayFunctions()
        {
            CallbackFunction delay = delayCall;
            delayCall = null;
            foreach (var evt in m_DelayCallEvent.UpdateAndInvoke(delay))
                evt();
        }

        [RequiredByNativeCode]
        internal static void Internal_SwitchSkin()
        {
            EditorGUIUtility.Internal_SwitchSkin();
        }

        internal static void RequestRepaintAllViews()
        {
            foreach (GUIView view in Resources.FindObjectsOfTypeAll(typeof(GUIView)))
                view.Repaint();
        }

        internal static bool DisplayRestartRequiredDialog(string settingName, string details = null, Action beforeRestart = null, string cancelLabel = null)
        {
            var message = string.Format(L10n.Tr("The Unity Editor must be restarted for the change to \"{0}\" to take full effect.", null), settingName);
            if (!string.IsNullOrEmpty(details))
                message += "\n\n" + details;

            var restartNow = EditorUtility.DisplayDialog(
                L10n.Tr("Unity editor restart required", null),
                message,
                L10n.Tr("Restart Editor", null),
                cancelLabel ?? L10n.Tr("Restart Later", null));

            if (restartNow)
            {
                beforeRestart?.Invoke();
                RequestCloseAndRelaunchWithCurrentArguments();
            }

            return restartNow;
        }

        internal static void RequestRepaintAllTexts(VersionChangeType incrementVersion)
        {
            foreach (GUIView view in Resources.FindObjectsOfTypeAll(typeof(GUIView)))
            {
                view.Repaint();
                view.IncrementVersionForUITKText(incrementVersion);
            }
        }

        [RequiredByNativeCode]
        static void Internal_CallHierarchyHasChanged()
        {
            #pragma warning disable 618
            hierarchyWindowChanged?.Invoke();
            #pragma warning restore 618

            foreach (var evt in m_HierarchyChangedEvent)
                evt();
        }

        [RequiredByNativeCode]
        static void Internal_CallProjectHasChanged()
        {
            #pragma warning disable 618
            projectWindowChanged?.Invoke();
            #pragma warning restore 618

            foreach (var evt in m_ProjectChangedEvent)
                evt();
        }

        internal static void Internal_CallSearchHasChanged()
        {
            searchChanged?.Invoke();
        }

        internal static void Internal_CallAssetLabelsHaveChanged()
        {
            assetLabelsChanged?.Invoke();
        }

        internal static void Internal_CallAssetBundleNameChanged()
        {
            assetBundleNameChanged?.Invoke();
        }

        [RequiredByNativeCode]
        static void Internal_PauseStateChanged(PauseState state)
        {
            #pragma warning disable 618
            playmodeStateChanged?.Invoke();
            #pragma warning restore 618
            using var scope = new ProgressScope("Running managed callbacks..." , "Executing PauseStateChanged Callbacks", forceUpdate: true);
            foreach (var evt in m_PauseStateChangedEvent)
            {
                evt(state);
            }
        }

        [RequiredByNativeCode]
        static void Internal_EnterEditModeLifecycleScope()
        {
            // EditModeScope can already be active when this is called (UUM-148454):
            // with "Script Changes While Playing" set to "Recompile After Finished Playing",
            // a script edited during play mode is compiled while the assembly reload is locked.
            // On stop, ExitPlayMode() unlocks the reload and runs AutoRefresh(), which performs
            // the pending code reload synchronously before the EnteredEditMode notification
            // fires. After that reload EditModeScopePostprocessor.OnPostprocessAllAssets has
            // already re-entered EditModeScope, so entering it here again must be skipped.
            if (Unity.Scripting.LifecycleManagement.LifecycleController.Instance.IsScopePresent<UnityEditor.Scripting.LifecycleManagement.EditModeScope>())
                return;

            Unity.Scripting.LifecycleManagement.LifecycleController.Instance.EnterScope<UnityEditor.Scripting.LifecycleManagement.EditModeScope>();
        }

        [RequiredByNativeCode]
        static void Internal_ExitEditModeLifecycleScope()
        {
            // This method can be called while not in EditModeScope if we exit the editor while in PlayModeScope
            if (!Unity.Scripting.LifecycleManagement.LifecycleController.Instance.IsScopePresent<UnityEditor.Scripting.LifecycleManagement.EditModeScope>())
                return;

            Unity.Scripting.LifecycleManagement.LifecycleController.Instance.ExitScope<UnityEditor.Scripting.LifecycleManagement.EditModeScope>();
        }

        [RequiredByNativeCode]
        static void Internal_PlayModeStateChanged(PlayModeStateChange state)
        {
            #pragma warning disable 618
            var legacy = playmodeStateChanged;
            #pragma warning restore 618
            if (legacy != null)
            {
                foreach (CallbackFunction callback in legacy.GetInvocationList())
                {
                    try
                    {
                        callback();
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception);
                    }
                }
            }
            if (!m_PlayModeStateChangedEvent.hasSubscribers) return;
            var stateName = state.ToString();

            // Workaround for focus behavior with PlayUnfocused mode (UUM-74498).
            // After dismissing a progress dialog, the last view is refocused, but GameView
            // should not regain focus per PlayUnfocused design (UUM-86918 closed as by-design).
            if (PlayModeView.GetMainPlayModeView() is GameView { enterPlayModeBehavior: PlayModeView.EnterPlayModeBehavior.PlayUnfocused }
                && state == PlayModeStateChange.EnteredPlayMode)
            {
                InvokePlayModeStateChangedSubscribers(state);
                return;
            }
            using var scope = new ProgressScope("Running managed callbacks", $"Executing PlayModeStateChanged Callback ({stateName})", forceUpdate: true);
            InvokePlayModeStateChangedSubscribers(state);
        }

        static void InvokePlayModeStateChangedSubscribers(PlayModeStateChange state)
        {
            foreach (var evt in m_PlayModeStateChangedEvent)
            {
                foreach (Action<PlayModeStateChange> subscriber in evt.GetInvocationList())
                {
                    try
                    {
                        subscriber(state);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception);
                    }
                }
            }
        }

        [RequiredByNativeCode]
        static void Internal_EnterPlayModePreStart()
        {
            if (!m_EnterPlayModePreStartEvent.hasSubscribers)
                return;

            foreach (var evt in m_EnterPlayModePreStartEvent)
                evt();
        }

        [RequiredByNativeCode]
        internal static void Internal_FileMenuSaved()
        {
            fileMenuSaved?.Invoke();
        }

        [RequiredByNativeCode]
        static void Internal_CallKeyboardModifiersChanged()
        {
            modifierKeysChanged?.Invoke();
        }

        [RequiredByNativeCode]
        static void Internal_CallWindowsReordered()
        {
            windowsReordered?.Invoke();
        }

        [RequiredByNativeCode]
        static bool DoPressedKeysTriggerAnyShortcutHandler()
        {
            if (doPressedKeysTriggerAnyShortcut != null)
                return doPressedKeysTriggerAnyShortcut();
            return false;
        }

        [AutoStaticsCleanupOnCodeReload]
        static Event s_GlobalHandlerEvent;
        [AutoStaticsCleanupOnCodeReload]
        static bool s_GlobalHandlerEventInUse;

        [RequiredByNativeCode]
        static bool Internal_CallGlobalEventHandler(IntPtr nativeEventPtr)
        {
            bool reentrant = s_GlobalHandlerEventInUse;
            Event evt = reentrant ? new Event() : (s_GlobalHandlerEvent ??= new Event());
            s_GlobalHandlerEventInUse = true;

            try
            {
                evt.CopyFromPtr(nativeEventPtr);

                globalEventHandler?.Invoke(evt);
                shortcutHelperBarEventHandler?.Invoke(evt);
                WindowLayout.MaximizeGestureHandler(evt);

                return evt.type == EventType.Used;
            }
            finally
            {
                s_GlobalHandlerEventInUse = reentrant;
            }
        }

        [RequiredByNativeCode]
        static void Internal_FocusChanged(bool hasFocus)
        {
            isFocused = hasFocus;
            focusChanged?.Invoke(hasFocus);
        }

        [MenuItem("File/New Scene %n", priority = 150)]
        static void FireFileMenuNewScene()
        {
            if (CommandService.Exists("Menu/File/NewSceneTemplate"))
            {
                CommandService.Execute("Menu/File/NewSceneTemplate");
            }
            else
            {
                EditorApplication.FileMenuNewScene();
            }
        }

        [VisibleToOtherModules("UnityEditor.PlayModeModule")]
        internal static void TogglePlaying()
        {
            isPlaying = !isPlaying;
            InternalEditorUtility.RepaintAllViews();
        }

        [RequiredByNativeCode]
        static void Internal_RestoreLastOpenedScenes()
        {
            using (new EditorPerformanceTracker("Application.RestoreLastOpenedScenes"))
            {
                // Unfortunately kLastOpenedScene would more appropriately be named kLastSpecifiedScene as it refers
                // to the last scene file as specified by the user/as chosen using Double-Click on the scene file in
                // the file browser.  However this editor preference has been around for a while, the name stays.
                //
                // Try to open the last specified scene first
                var lastOpenedScene = EditorPrefs.GetString(kLastOpenedScene);

                // Open requested scene if any
                if (!string.IsNullOrEmpty(lastOpenedScene))
                {
                    try
                    {
                        if (EditorSceneManager.CanOpenScene())
                            EditorSceneManager.OpenScene(lastOpenedScene, OpenSceneMode.Single);
                        else
                            InstantiateDefaultScene();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"Error while opening specified scene \"{lastOpenedScene}\":\n {e.Message}");
                    }

                    // Regardless of the operation outcome, reset last opened scene so that we don't
                    // force it next time around
                    EditorPrefs.SetString(kLastOpenedScene, "");
                }
                else
                {
                    // Open last opened scenes
                    if (!EditorSceneManager.LoadLastSceneManagerSetup())
                        InstantiateDefaultScene();
                }
            }
        }

        static void InstantiateDefaultScene()
        {
            if (CommandService.Exists("Menu/File/InstantiateDefaultScene"))
            {
                CommandService.Execute("Menu/File/InstantiateDefaultScene");
            }
            else
            {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }
        }
    }
}
