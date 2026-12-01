// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Compilation;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Analytics;
using UnityEngine.Rendering;

namespace UnityEditor
{
    // Sends which Project Settings field the user changed in the Settings window, never its value
    static partial class ProjectSettingsAnalytics
    {
        // Changes of one field closer together than this are one edit, such as typing a name or dragging a slider
        static readonly TimeSpan k_QuietPeriod = TimeSpan.FromSeconds(5);

        // TODO: enable QualitySettings and GraphicsSettings once the Player pane has validated the schema.
        internal static readonly string[] k_EnabledSettingsObjects = { "PlayerSettings" };

        static readonly string[] k_UnityAssemblyPrefixes = { "UnityEngine.", "UnityEditor.", "Unity.RenderPipelines." };

        [AnalyticInfo(
            eventName: "projectSettingChanged",
            vendorKey: "unity.editor",
            version: 1,
            maxEventsPerHour: 1000,
            maxNumberOfElements: 1)]
        internal class SettingChangedAnalytic : IAnalytic
        {
            [Serializable]
            internal class Data : IAnalytic.IData
            {
                public string settings_object;
                // The serialized field, empty for a command that changes the whole object, such as Reset or a preset
                public string setting;
                // A BuildTarget, or the target group of a setting the group shares. Empty for a field that exists once
                public string build_target;
                public bool uses_default;
                // False for fields without a computable default, such as per-platform fields and collections
                public bool default_known;
                public string change_source;
                public string change_scope;
                public int changed_field_count;
            }

            readonly SettingsChangeKey m_Key;
            readonly SettingsChangeSource m_Source;
            readonly int m_ChangedFieldCount;
            readonly UnityEngine.Object m_Target;

            public SettingChangedAnalytic(SettingsChangeKey key, SettingsChangeSource source, int changedFieldCount, UnityEngine.Object target)
            {
                m_Key = key;
                m_Source = source;
                m_ChangedFieldCount = changedFieldCount;
                m_Target = target;
            }

            // EditorAnalytics calls this only when analytics is enabled, and logs what it throws
            public bool TryGatherData(out IAnalytic.IData data, out Exception error)
            {
                data = CreateData(m_Key, m_Source, m_ChangedFieldCount, DivergesFromDefault(m_Key, m_Target));
                error = null;
                return true;
            }
        }

        // Whether analytics is on, and where events go. Tests use their own, because turning EditorAnalytics off
        // opts the user out on the server, and the Editor reads that setting only at startup.
        internal interface IAnalyticsSink
        {
            bool isEnabled { get; }
            void Send(SettingChangedAnalytic analytic);
        }

        sealed class EditorAnalyticsSink : IAnalyticsSink
        {
            public bool isEnabled => EditorAnalytics.enabled;

            public void Send(SettingChangedAnalytic analytic)
            {
                EditorAnalytics.SendAnalytic(analytic);
            }
        }

        internal readonly struct SinkScope : IDisposable
        {
            public void Dispose()
            {
                ResetState();
                s_Sink = null;
                s_Normalizer = null;
            }
        }

        [NoAutoStaticsCleanup] // created on first use, released on code unload
        static SettingsPropertyPathNormalizer s_Normalizer;
        [NoAutoStaticsCleanup] // created on first use, sent and released on code unload
        static PendingChanges s_PendingChanges;
        [NoAutoStaticsCleanup] // created on first use, destroyed on code unload
        static BuildProfilePlayerSettings s_DefaultPlayerSettings;
        [NoAutoStaticsCleanup] // created on first use, disposed on code unload
        static SerializedObject s_DefaultPlayerSettingsObject;
        [NoAutoStaticsCleanup] // built on first use, released on code unload
        static Dictionary<string, BuildTarget> s_PlatformDirectoryTargets;
        [NoAutoStaticsCleanup] // built on first use, released on code unload
        static HashSet<string> s_EditorAssemblyNames;
        [NoAutoStaticsCleanup] // created on first use, released on code unload
        static Dictionary<UnityEngine.Object, ChangeTracker> s_Trackers;
        [NoAutoStaticsCleanup] // set when a page handles an event, released on code unload
        static UnityEngine.Object[] s_ShownObjects;
        [NoAutoStaticsCleanup] // set with s_ShownObjects, released on code unload
        static List<ChangeTracker> s_ShownTrackers;
        [NoAutoStaticsCleanup] // set when a tracked page handles an event, released on code unload
        static List<ChangeTracker> s_PageTrackers;
        [NoAutoStaticsCleanup] // created on first use, released on code unload
        static SettingsChangeAttribution s_Attribution;
        [NoAutoStaticsCleanup] // set while an interaction lasts, released on code unload
        static EditorWindow s_InteractionWindow;
        [NoAutoStaticsCleanup] // set while an interaction lasts, released on code unload
        static GUIView s_InteractionView;
        [NoAutoStaticsCleanup] // set while a title bar command has a window open, released on code unload
        static EditorWindow s_OpenedWindow;
        [NoAutoStaticsCleanup] // set while a title bar command lasts, released on code unload
        static Dictionary<ChangeTracker, Dictionary<string, string>> s_ValuesBeforeCommand;
        [NoAutoStaticsCleanup] // set when tracking fails, reset on code unload
        static bool s_IsStopped;
        [NoAutoStaticsCleanup] // created on first use or set by tests, released on code unload
        static IAnalyticsSink s_Sink;

        [OnCodeLoaded]
        static void Initialize()
        {
            EditorApplication.wantsToQuit -= OnWantsToQuit;
            EditorApplication.wantsToQuit += OnWantsToQuit;
            // EditorApplication.Exit quits without asking wantsToQuit
            EditorApplication.quitting -= SendPendingChanges;
            EditorApplication.quitting += SendPendingChanges;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
        }

        [OnCodeUnloading]
        static void Shutdown()
        {
            SendPendingChanges();
            EditorApplication.wantsToQuit -= OnWantsToQuit;
            EditorApplication.quitting -= SendPendingChanges;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            ResetState();
            s_DefaultPlayerSettingsObject?.Dispose();
            s_DefaultPlayerSettingsObject = null;
            if (s_DefaultPlayerSettings != null)
                UnityEngine.Object.DestroyImmediate(s_DefaultPlayerSettings);
            s_DefaultPlayerSettings = null;
            s_PlatformDirectoryTargets = null;
            s_EditorAssemblyNames = null;
            s_Normalizer = null;
            s_Sink = null;
        }

        // Drops what is tracked and not sent yet
        static void ResetState()
        {
            EditorApplication.update -= UpdateInteraction;
            s_PendingChanges?.Clear();
            s_PendingChanges = null;
            ReleaseTrackers();
            s_Attribution = null;
            ClearInteraction();
            s_IsStopped = false;
        }

        static void ReleaseTrackers()
        {
            s_Trackers = null;
            s_ShownObjects = null;
            s_ShownTrackers = null;
            s_PageTrackers = null;
        }

        // Starts over with nothing tracked, and sends to the given sink until the scope ends
        internal static SinkScope UseSinkForTests(IAnalyticsSink sink)
        {
            return UseSinkForTests(sink, k_EnabledSettingsObjects);
        }

        // Tracks the given settings objects instead of the enabled ones until the scope ends
        internal static SinkScope UseSinkForTests(IAnalyticsSink sink, string[] enabledSettingsObjects)
        {
            ResetState();
            s_Sink = sink;
            s_Normalizer = CreateNormalizer(enabledSettingsObjects);
            return new SinkScope();
        }

        static IAnalyticsSink GetSink()
        {
            s_Sink ??= new EditorAnalyticsSink();
            return s_Sink;
        }

        static void EnsureCreated()
        {
            s_Normalizer ??= CreateNormalizer(k_EnabledSettingsObjects);
            s_PendingChanges ??= new PendingChanges(k_QuietPeriod, Send);
            s_Attribution ??= new SettingsChangeAttribution();
            s_Trackers ??= new Dictionary<UnityEngine.Object, ChangeTracker>();
        }

        static SettingsPropertyPathNormalizer CreateNormalizer(string[] enabledSettingsObjects)
        {
            return new SettingsPropertyPathNormalizer(enabledSettingsObjects, ResolvePlatformName, IsUnityAssembly);
        }

        // Quitting is late for analytics, so a user quit sends from wantsToQuit already
        static bool OnWantsToQuit()
        {
            SendPendingChanges();
            return true;
        }

        internal static void SendPendingChanges()
        {
            try
            {
                if (s_Attribution != null && s_Attribution.hasInteraction)
                    EndInteraction();
                else
                    ObserveChanges(GetAutomatedSource());
            }
            catch (Exception e)
            {
                StopTracking(e);
            }
            s_PendingChanges?.SendAll();
        }

        // Wraps one event of a part of the settings panel, so that changes it makes are attributed to it
        internal static PanelEventScope TrackPanelEvent(EditorWindow window, SettingsProvider page, SettingsPanelPart part)
        {
            return TrackPanelEvent(window, GetShownObjects(page), part, Event.current?.type ?? EventType.Ignore);
        }

        // Event.current is null outside OnGUI, so tests pass the type of the event
        internal static PanelEventScope TrackPanelEvent(EditorWindow window, UnityEngine.Object[] shownObjects, SettingsPanelPart part, EventType eventType)
        {
            return new PanelEventScope(BeginPanelEvent(window, shownObjects, part, eventType));
        }

        // TODO: pages that build their own UI, such as UI Toolkit pages, are not tracked yet.
        static UnityEngine.Object[] GetShownObjects(SettingsProvider page)
        {
            return (page as AssetSettingsProvider)?.settingsEditor?.targets;
        }

        internal readonly struct PanelEventScope : IDisposable
        {
            readonly bool m_IsTracked;

            public PanelEventScope(bool isTracked)
            {
                m_IsTracked = isTracked;
            }

            public void Dispose()
            {
                if (m_IsTracked)
                    EndPanelEvent();
            }
        }

        static bool BeginPanelEvent(EditorWindow window, UnityEngine.Object[] shownObjects, SettingsPanelPart part, EventType eventType)
        {
            // A dialog shown during an event can repaint the window inside that event
            if (window == null || (s_Attribution != null && s_Attribution.isInPanelEvent))
                return false;

            try
            {
                var pageTrackers = GetPageTrackers(shownObjects);
                if (pageTrackers == null)
                {
                    // Another page or window ends an interaction only with input
                    if (s_Attribution != null &&
                        s_Attribution.hasInteraction &&
                        SettingsChangeAttribution.IsUserInput(eventType))
                        EndInteraction();
                    return false;
                }

                // What changed since the last event of the window was not made by this one
                ObserveChanges(GetAutomatedSource());
                if (!ReferenceEquals(pageTrackers, s_PageTrackers))
                {
                    // An interaction ends when the window shows another page
                    if (s_Attribution.hasInteraction)
                        EndInteraction();
                    s_PageTrackers = pageTrackers;
                }
                if (s_Attribution.EndsInteraction(eventType))
                    EndInteraction();
                if (s_Attribution.BeginPanelEvent(part, eventType))
                    StartInteraction(window, part);
                return true;
            }
            catch (Exception e)
            {
                s_Attribution?.EndPanelEvent();
                StopTracking(e);
                return false;
            }
        }

        static void EndPanelEvent()
        {
            try
            {
                ObserveChanges(GetAutomatedSource());
                if (s_Attribution.hasInteraction && s_Attribution.interactionPart == SettingsPanelPart.TitleBar)
                    AdoptOpenedWindow();
            }
            catch (Exception e)
            {
                StopTracking(e);
            }
            finally
            {
                s_Attribution.EndPanelEvent();
            }
        }

        static void StartInteraction(EditorWindow window, SettingsPanelPart part)
        {
            s_InteractionWindow = window;
            s_InteractionView = window.m_Parent;
            s_OpenedWindow = null;
            // The trackers replace their values instead of changing them, so these stay the values before the command
            s_ValuesBeforeCommand = part == SettingsPanelPart.TitleBar ? GetPageValues() : null;
            EditorApplication.update -= UpdateInteraction;
            EditorApplication.update += UpdateInteraction;
        }

        static Dictionary<ChangeTracker, Dictionary<string, string>> GetPageValues()
        {
            var values = new Dictionary<ChangeTracker, Dictionary<string, string>>();
            foreach (var tracker in s_PageTrackers)
            {
                values[tracker] = tracker.values;
            }
            return values;
        }

        static void UpdateInteraction()
        {
            try
            {
                if (s_Attribution == null || !s_Attribution.hasInteraction)
                {
                    EditorApplication.update -= UpdateInteraction;
                    return;
                }

                // While the window shows a menu or a dialog, the editor updates inside the event of the window
                bool isWindowHandlingEvent = s_InteractionView != null && GUIView.current == s_InteractionView;
                if (!isWindowHandlingEvent)
                    ObserveChanges(GetAutomatedSource());
                if (s_Attribution.interactionPart == SettingsPanelPart.TitleBar)
                    AdoptOpenedWindow();
                bool isOpenedWindowFocused = s_OpenedWindow != null && EditorWindow.focusedWindow == s_OpenedWindow;
                if (s_Attribution.IsOverAfterUpdate(isWindowHandlingEvent, isOpenedWindowFocused))
                    EndInteraction();
            }
            catch (Exception e)
            {
                StopTracking(e);
            }
        }

        // The preset selector that the title bar opens takes focus, and the command lasts until it closes
        static void AdoptOpenedWindow()
        {
            if (s_OpenedWindow != null)
                return;
            var focusedWindow = EditorWindow.focusedWindow;
            if (focusedWindow != null && focusedWindow != s_InteractionWindow)
                s_OpenedWindow = focusedWindow;
        }

        static void EndInteraction()
        {
            EditorApplication.update -= UpdateInteraction;
            if (!s_Attribution.hasInteraction)
                return;

            ObserveChanges(GetAutomatedSource());
            var valuesBeforeCommand = s_ValuesBeforeCommand;
            s_Attribution.EndInteraction();
            ClearInteraction();
            if (valuesBeforeCommand == null)
                return;
            foreach (var trackerValues in valuesBeforeCommand)
            {
                RecordCommand(trackerValues.Key, trackerValues.Value);
            }
        }

        static void ClearInteraction()
        {
            s_InteractionWindow = null;
            s_InteractionView = null;
            s_OpenedWindow = null;
            s_ValuesBeforeCommand = null;
        }

        // Tracking runs in every event of the Settings window, so it must not fail in every event
        static void StopTracking(Exception e)
        {
            s_IsStopped = true;
            EditorApplication.update -= UpdateInteraction;
            s_Attribution?.EndInteraction();
            ClearInteraction();
            ReleaseTrackers();
            Debug.LogWarning(e);
        }

        // Null when the page shows no enabled settings object
        static List<ChangeTracker> GetPageTrackers(UnityEngine.Object[] shownObjects)
        {
            if (s_IsStopped)
                return null;
            // A page keeps its array of objects while it is shown
            if (!ReferenceEquals(shownObjects, s_ShownObjects) || !AreTargetsAlive(s_ShownTrackers))
            {
                s_ShownObjects = shownObjects;
                s_ShownTrackers = FindTrackers(shownObjects);
            }
            return s_ShownTrackers;
        }

        static bool AreTargetsAlive(List<ChangeTracker> trackers)
        {
            if (trackers == null)
                return true;
            foreach (var tracker in trackers)
            {
                if (tracker.target == null)
                    return false;
            }
            return true;
        }

        static List<ChangeTracker> FindTrackers(UnityEngine.Object[] shownObjects)
        {
            // With analytics off nothing is tracked, so there is nothing to send
            if (shownObjects == null || !GetSink().isEnabled || AssetDatabase.IsAssetImportWorkerProcess())
                return null;

            EnsureCreated();
            List<ChangeTracker> trackers = null;
            foreach (var shownObject in shownObjects)
            {
                if (shownObject == null || !TryGetEnabledSettingsObject(shownObject, out _))
                    continue;

                if (!s_Trackers.TryGetValue(shownObject, out var tracker))
                {
                    tracker = new ChangeTracker(shownObject);
                    s_Trackers.Add(shownObject, tracker);
                }
                trackers ??= new List<ChangeTracker>();
                trackers.Add(tracker);
            }
            return trackers;
        }

        static SettingsChangeSource GetAutomatedSource()
        {
            return Application.isBatchMode ? SettingsChangeSource.BatchMode : SettingsChangeSource.ScriptInEditor;
        }

        // Undo and redo put back values, which is not a new edit
        static void OnUndoRedoPerformed()
        {
            try
            {
                if (s_Trackers == null)
                    return;
                foreach (var tracker in s_Trackers.Values)
                {
                    if (tracker.target != null && tracker.HasNewDirtyCount())
                        tracker.SkipChanges();
                }
            }
            catch (Exception e)
            {
                StopTracking(e);
            }
        }

        static void ObserveChanges(SettingsChangeSource sourceOutsideWindow)
        {
            if (s_Trackers == null)
                return;
            foreach (var tracker in s_Trackers.Values)
            {
                ObserveChanges(tracker, sourceOutsideWindow);
            }
        }

        // isFileRead: the object was read from its file again, which does not raise the dirty count
        static void ObserveChanges(ChangeTracker tracker, SettingsChangeSource sourceOutsideWindow, bool isFileRead = false)
        {
            if (tracker.target == null)
                return;
            if (!isFileRead && !tracker.HasNewDirtyCount())
                return;

            var previousValues = tracker.TakeChanges();
            if (previousValues == null)
                return;

            // A page only edits the objects it shows
            bool isOnPage = s_PageTrackers != null && s_PageTrackers.Contains(tracker);
            var source = isOnPage ? s_Attribution.GetSource(sourceOutsideWindow) : sourceOutsideWindow;
            // A title bar command is sent once, with what it changed in total, when it ends
            if (source == SettingsChangeSource.SettingsUI &&
                s_Attribution.hasInteraction &&
                s_Attribution.interactionPart == SettingsPanelPart.TitleBar)
                return;
            RecordFieldChanges(tracker, previousValues, source);
        }

        // Other sources are told apart so that they never count as edits, and are not sent
        internal static bool IsSent(SettingsChangeSource source)
        {
            return source == SettingsChangeSource.SettingsUI;
        }

        static void RecordFieldChanges(ChangeTracker tracker, Dictionary<string, string> previousValues, SettingsChangeSource source)
        {
            var target = tracker.target;
            if (!IsSent(source) || !TryGetEnabledSettingsObject(target, out var settingsObject))
                return;

            var changedFields = GetChangedFields(s_Normalizer, target, settingsObject, previousValues, tracker.values);
            foreach (var key in changedFields)
            {
                s_PendingChanges.Record(key, source, target, 1);
            }
        }

        // Reset, Paste and presets change the whole object, so they are one change that counts the fields
        static void RecordCommand(ChangeTracker tracker, Dictionary<string, string> valuesBefore)
        {
            if (ReferenceEquals(valuesBefore, tracker.values))
                return;
            var target = tracker.target;
            if (target == null || !TryGetEnabledSettingsObject(target, out var settingsObject))
                return;

            int changedFieldCount = GetChangedFields(s_Normalizer, target, settingsObject, valuesBefore, tracker.values).Count;
            if (changedFieldCount == 0)
                return;
            var key = GetSettingsObjectKey(settingsObject);
            s_PendingChanges.Record(key, SettingsChangeSource.SettingsUI, target, changedFieldCount);
        }

        internal static SettingsChangeKey GetSettingsObjectKey(string settingsObject)
        {
            return new SettingsChangeKey(settingsObject, string.Empty, SettingsQualifierKind.None, null);
        }

        internal static HashSet<SettingsChangeKey> GetChangedFields(SettingsPropertyPathNormalizer normalizer, UnityEngine.Object target, string settingsObject, Dictionary<string, string> previousValues, Dictionary<string, string> currentValues)
        {
            var keys = new HashSet<SettingsChangeKey>();
            using (var currentSource = new SerializedPropertySource(target))
            {
                var previousSource = new CapturedValuesSource(previousValues, currentSource);
                AddChangedFields(previousValues, currentValues, currentSource, previousSource);
                // A comparison only names entries that its later values have, so the reverse one names the entries
                // that are gone, such as the per-platform values that Reset clears
                AddChangedFields(currentValues, previousValues, previousSource, currentSource);
            }
            return keys;

            void AddChangedFields(Dictionary<string, string> earlierValues, Dictionary<string, string> laterValues, ISettingsPropertySource laterSource, ISettingsPropertySource earlierSource)
            {
                var modifications = new List<UndoPropertyModification>();
                SerializedPropertySource.CollectModifications(target, earlierValues, laterValues, modifications);
                var logicalChangePaths = new List<string>();
                SettingsPropertyPathNormalizer.CollectLogicalChanges(modifications, laterSource, logicalChangePaths, earlierSource);
                foreach (var propertyPath in logicalChangePaths)
                {
                    if (normalizer.TryNormalize(settingsObject, propertyPath, laterSource, out var key))
                        keys.Add(key);
                }
            }
        }

        static void Send(SettingsChangeKey key, SettingsChangeSource source, int changedFieldCount, UnityEngine.Object target)
        {
            var sink = GetSink();
            if (sink.isEnabled)
                sink.Send(new SettingChangedAnalytic(key, source, changedFieldCount, target));
        }

        // The only place that maps a change to event fields
        internal static SettingChangedAnalytic.Data CreateData(SettingsChangeKey key, SettingsChangeSource source, int changedFieldCount, bool? divergesFromDefault)
        {
            bool isSettingsObject = string.IsNullOrEmpty(key.propertyPath);
            return new SettingChangedAnalytic.Data
            {
                settings_object = key.settingsObject,
                setting = key.propertyPath ?? string.Empty,
                build_target = GetBuildTargetName(key),
                uses_default = divergesFromDefault == false,
                default_known = divergesFromDefault.HasValue,
                change_source = GetChangeSourceName(source),
                change_scope = isSettingsObject ? "settings_object" : "field",
                changed_field_count = changedFieldCount,
            };
        }

        static string GetChangeSourceName(SettingsChangeSource source)
        {
            switch (source)
            {
                case SettingsChangeSource.SettingsUI:
                    return "settings_ui";
                case SettingsChangeSource.SettingsPageCorrection:
                    return "settings_page_correction";
                case SettingsChangeSource.ScriptInEditor:
                    return "script_in_editor";
                case SettingsChangeSource.BatchMode:
                    return "batch_mode";
                case SettingsChangeSource.FileEdit:
                    return "file_edit";
                default:
                    return string.Empty;
            }
        }

        // TODO: quality levels and tiers need fields of their own before QualitySettings and GraphicsSettings are enabled.
        static string GetBuildTargetName(SettingsChangeKey key)
        {
            switch (key.qualifierKind)
            {
                case SettingsQualifierKind.BuildTarget:
                    return GetBuildTargetName(key.qualifier);
                case SettingsQualifierKind.Tier:
                    return GetBuildTargetName(key.qualifier.Substring(0, Math.Max(0, key.qualifier.IndexOf(','))));
                default:
                    return string.Empty;
            }
        }

        // A per-platform entry names its BuildTarget, like build_setting_changed. A setting shared by a target group names
        // the group, because the default target of a group such as Standalone depends on the Editor's platform.
        internal static string GetBuildTargetName(string platformName)
        {
            if (string.IsNullOrEmpty(platformName))
                return string.Empty;
            if (GetPlatformDirectoryTargets().TryGetValue(platformName, out var target))
                return target.ToString();
            return ResolvePlatformName(platformName) ?? string.Empty;
        }

        // Compares with the reset state of the object, which is what a project has before a template changes it
        static bool? DivergesFromDefault(SettingsChangeKey key, UnityEngine.Object target)
        {
            // TODO: per-platform fields and collections have no default that can be compared generically yet.
            if (string.IsNullOrEmpty(key.propertyPath) ||
                key.qualifierKind != SettingsQualifierKind.None ||
                key.propertyPath.Contains("[]"))
                return null;

            var defaultObject = GetDefaultSettingsObject(target);
            if (defaultObject == null)
                return null;

            using (var current = new SerializedObject(target))
            {
                var currentProperty = current.FindProperty(key.propertyPath);
                var defaultProperty = defaultObject.FindProperty(key.propertyPath);
                if (currentProperty == null || defaultProperty == null)
                    return null;
                return !SerializedProperty.DataEquals(currentProperty, defaultProperty);
            }
        }

        // TODO: other settings objects need default values to compare with.
        static SerializedObject GetDefaultSettingsObject(UnityEngine.Object target)
        {
            if (!(target is PlayerSettings))
                return null;

            if (s_DefaultPlayerSettings == null)
            {
                s_DefaultPlayerSettings = new BuildProfilePlayerSettings { hideFlags = HideFlags.HideAndDontSave };
                s_DefaultPlayerSettingsObject = new SerializedObject(s_DefaultPlayerSettings);
            }
            return s_DefaultPlayerSettingsObject;
        }

        static bool TryGetEnabledSettingsObject(UnityEngine.Object target, out string settingsObject)
        {
            settingsObject = GetSettingsObjectName(target);
            return s_Normalizer != null && s_Normalizer.IsEnabled(settingsObject);
        }

        // Matches types, not names, because projects can declare their own types with the same names
        static string GetSettingsObjectName(UnityEngine.Object target)
        {
            switch (target)
            {
                case PlayerSettings _:
                    // Build profiles hold their own PlayerSettings instances
                    return target == PlayerSettings.GetProjectSettingsPlayerSettings() ? "PlayerSettings" : null;
                case QualitySettings _:
                    return "QualitySettings";
                case GraphicsSettings _:
                    return "GraphicsSettings";
                case RenderPipelineGlobalSettings _:
                {
                    var type = target.GetType();
                    return IsUnityAssembly(type.Assembly.GetName().Name) ? type.Name : null;
                }
                default:
                    return null;
            }
        }

        // A project can give its assembly a Unity name, so the assembly must ship with the editor or a Unity package
        internal static bool IsUnityAssembly(string assemblyName)
        {
            if (!HasUnityAssemblyName(assemblyName))
                return false;

            if (GetEditorAssemblyNames().Contains(assemblyName))
                return true;

            var assemblyDefinitionPath = CompilationPipeline.FindAssemblyDefinitionFilePathFromAssemblyName(assemblyName);
            if (string.IsNullOrEmpty(assemblyDefinitionPath))
                return false;
            var packageInfo = PackageManager.PackageInfo.FindForAssetPath(assemblyDefinitionPath);
            return packageInfo != null && BuildTargetDiscovery.IsFromUnityPackageSource(packageInfo);
        }

        static bool HasUnityAssemblyName(string assemblyName)
        {
            if (string.IsNullOrEmpty(assemblyName))
                return false;
            if (assemblyName == "UnityEngine" || assemblyName == "UnityEditor")
                return true;
            foreach (var prefix in k_UnityAssemblyPrefixes)
            {
                if (assemblyName.StartsWith(prefix, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        static HashSet<string> GetEditorAssemblyNames()
        {
            if (s_EditorAssemblyNames != null)
                return s_EditorAssemblyNames;

            s_EditorAssemblyNames = new HashSet<string>();
            var assemblies = InternalEditorUtility.GetUnityAssemblies(true, EditorUserBuildSettings.activeBuildTarget);
            foreach (var assembly in assemblies)
            {
                s_EditorAssemblyNames.Add(Path.GetFileNameWithoutExtension(assembly.Path));
            }
            return s_EditorAssemblyNames;
        }

        // The raw value is a NamedBuildTarget name, a platform directory name or a BuildTargetGroup number
        internal static string ResolvePlatformName(string rawPlatform)
        {
            if (string.IsNullOrEmpty(rawPlatform))
                return null;

            // Server has no BuildTargetGroup of its own
            if (rawPlatform == NamedBuildTarget.Server.TargetName || GetPlatformDirectoryTargets().ContainsKey(rawPlatform))
                return rawPlatform;

            var group = int.TryParse(rawPlatform, NumberStyles.None, CultureInfo.InvariantCulture, out var groupValue)
                ? (BuildTargetGroup)groupValue
                : BuildPipeline.GetBuildTargetGroupByName(rawPlatform);
            if (group == BuildTargetGroup.Unknown || !Enum.IsDefined(typeof(BuildTargetGroup), group))
                return null;
            try
            {
                return NamedBuildTarget.FromBuildTargetGroup(group).TargetName;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        // The Standalone tab edits Mac and Linux entries even when their build support is not installed
        static Dictionary<string, BuildTarget> GetPlatformDirectoryTargets()
        {
            if (s_PlatformDirectoryTargets != null)
                return s_PlatformDirectoryTargets;

            s_PlatformDirectoryTargets = new Dictionary<string, BuildTarget>();
            foreach (var info in BuildTargetDiscovery.GetBuildTargetInfoList())
            {
                if (!string.IsNullOrEmpty(info.dirName))
                    s_PlatformDirectoryTargets.TryAdd(info.dirName, info.buildTargetPlatformVal);
            }
            foreach (var target in (BuildTarget[])Enum.GetValues(typeof(BuildTarget)))
            {
                if ((int)target < 0)
                    continue;
                var directory = BuildPipeline.GetPlaybackEngineDirectory(target, BuildOptions.None, false);
                if (!string.IsNullOrEmpty(directory))
                    s_PlatformDirectoryTargets.TryAdd(Path.GetFileName(directory.TrimEnd('/', '\\')), target);
            }
            return s_PlatformDirectoryTargets;
        }

        // Keeps the latest change per field and source until nothing changed that field for the quiet period
        internal class PendingChanges
        {
            readonly TimeSpan m_QuietPeriod;
            readonly Action<SettingsChangeKey, SettingsChangeSource, int, UnityEngine.Object> m_Send;
            readonly Dictionary<(SettingsChangeKey, SettingsChangeSource), (Delayer, int, UnityEngine.Object)> m_Pending = new Dictionary<(SettingsChangeKey, SettingsChangeSource), (Delayer, int, UnityEngine.Object)>();

            public int count => m_Pending.Count;

            public PendingChanges(TimeSpan quietPeriod, Action<SettingsChangeKey, SettingsChangeSource, int, UnityEngine.Object> send)
            {
                m_QuietPeriod = quietPeriod;
                m_Send = send;
            }

            public void Record(SettingsChangeKey key, SettingsChangeSource source, UnityEngine.Object target, int changedFieldCount)
            {
                var change = (key, source);
                var delayer = m_Pending.TryGetValue(change, out var pending)
                    ? pending.Item1
                    : Delayer.Debounce(_ => Send(change), m_QuietPeriod);
                m_Pending[change] = (delayer, changedFieldCount, target);
                delayer.Execute();
            }

            public void Clear()
            {
                foreach (var pending in m_Pending.Values)
                {
                    pending.Item1.Dispose();
                }
                m_Pending.Clear();
            }

            public void SendAll()
            {
                foreach (var change in new List<(SettingsChangeKey, SettingsChangeSource)>(m_Pending.Keys))
                {
                    Send(change);
                }
            }

            void Send((SettingsChangeKey key, SettingsChangeSource source) change)
            {
                if (!m_Pending.TryGetValue(change, out var pending))
                    return;
                m_Pending.Remove(change);
                var (delayer, changedFieldCount, target) = pending;
                delayer.Dispose();
                m_Send(change.key, change.source, changedFieldCount, target);
            }
        }

        // The values of the settings object when changes were last taken. Values change only with the dirty count,
        // except when the object is read from its file again.
        internal class ChangeTracker
        {
            readonly UnityEngine.Object m_Target;
            readonly string m_AssetPath;
            Dictionary<string, string> m_Values;
            int m_DirtyCount;

            public UnityEngine.Object target => m_Target;
            public string assetPath => m_AssetPath;
            public Dictionary<string, string> values => m_Values;

            public ChangeTracker(UnityEngine.Object target)
            {
                m_Target = target;
                m_AssetPath = AssetDatabase.GetAssetPath(target);
                SkipChanges();
            }

            public bool HasNewDirtyCount()
            {
                return EditorUtility.GetDirtyCount(m_Target) != m_DirtyCount;
            }

            // Returns the values of the last call, or null when no value changed since
            public Dictionary<string, string> TakeChanges()
            {
                var previousValues = m_Values;
                SkipChanges();
                return HaveSameValues(previousValues, m_Values) ? null : previousValues;
            }

            static bool HaveSameValues(Dictionary<string, string> values, Dictionary<string, string> otherValues)
            {
                if (values.Count != otherValues.Count)
                    return false;
                foreach (var value in values)
                {
                    if (!otherValues.TryGetValue(value.Key, out var otherValue) || otherValue != value.Value)
                        return false;
                }
                return true;
            }

            public void SkipChanges()
            {
                m_DirtyCount = EditorUtility.GetDirtyCount(m_Target);
                using (var source = new SerializedPropertySource(m_Target))
                {
                    m_Values = source.CaptureAllValues();
                }
            }
        }

        class SaveProcessor : AssetModificationProcessor
        {
            // Saving resets the dirty count, which would hide a change made in the same call
            static string[] OnWillSaveAssets(string[] paths)
            {
                try
                {
                    if (s_Trackers == null)
                        return paths;
                    foreach (var tracker in s_Trackers.Values)
                    {
                        if (Array.IndexOf(paths, tracker.assetPath) >= 0)
                            ObserveChanges(tracker, GetAutomatedSource());
                    }
                }
                catch (Exception e)
                {
                    StopTracking(e);
                }
                return paths;
            }
        }

        class ImportProcessor : AssetPostprocessor
        {
            // The Editor imports the settings file after it wrote it, and after something else changed it
            static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
            {
                try
                {
                    if (s_Trackers == null)
                        return;
                    foreach (var tracker in s_Trackers.Values)
                    {
                        if (Array.IndexOf(importedAssets, tracker.assetPath) >= 0)
                            ObserveChanges(tracker, SettingsChangeSource.FileEdit, true);
                    }
                }
                catch (Exception e)
                {
                    StopTracking(e);
                }
            }
        }

        // Values captured earlier, which have entries that the object may no longer have. The object still tells the
        // structure, such as which collections are maps.
        internal sealed class CapturedValuesSource : ISettingsPropertySource
        {
            readonly Dictionary<string, string> m_Values;
            readonly ISettingsPropertySource m_Structure;

            public CapturedValuesSource(Dictionary<string, string> values, ISettingsPropertySource structure)
            {
                m_Values = values;
                m_Structure = structure;
            }

            public bool TryGetValueString(string propertyPath, out string value)
            {
                return m_Values.TryGetValue(propertyPath, out value);
            }

            public bool IsMap(string propertyPath)
            {
                return m_Structure.IsMap(propertyPath);
            }

            public bool IsCompoundValue(string propertyPath)
            {
                return m_Structure.IsCompoundValue(propertyPath);
            }

            public bool TryGetManagedReferenceType(string propertyPath, out string assemblyName, out string className)
            {
                return m_Structure.TryGetManagedReferenceType(propertyPath, out assemblyName, out className);
            }

            public void GetFieldNames(string propertyPath, List<string> fieldNames)
            {
                fieldNames.Clear();
                var prefix = propertyPath + ".";
                foreach (var path in m_Values.Keys)
                {
                    if (!path.StartsWith(prefix, StringComparison.Ordinal))
                        continue;
                    int end = path.IndexOf('.', prefix.Length);
                    var fieldName = end < 0
                        ? path.Substring(prefix.Length)
                        : path.Substring(prefix.Length, end - prefix.Length);
                    if (!fieldNames.Contains(fieldName))
                        fieldNames.Add(fieldName);
                }
            }
        }

        internal sealed class SerializedPropertySource : ISettingsPropertySource, IDisposable
        {
            const string k_ManagedReferencesPrefix = "managedReferences[";

            readonly UnityEngine.Object m_Target;
            SerializedObject m_SerializedObject;

            public SerializedPropertySource(UnityEngine.Object target)
            {
                m_Target = target;
            }

            public void Dispose()
            {
                m_SerializedObject?.Dispose();
                m_SerializedObject = null;
            }

            public bool TryGetValueString(string propertyPath, out string value)
            {
                value = null;
                var property = FindProperty(propertyPath);
                return property != null && TryGetValueString(property, out value);
            }

            public bool IsMap(string propertyPath)
            {
                var property = FindProperty(propertyPath);
                return property != null && property.type == "map";
            }

            public bool IsCompoundValue(string propertyPath)
            {
                var property = FindProperty(propertyPath);
                if (property == null)
                    return false;

                switch (property.propertyType)
                {
                    case SerializedPropertyType.Vector2:
                    case SerializedPropertyType.Vector3:
                    case SerializedPropertyType.Vector4:
                    case SerializedPropertyType.Vector2Int:
                    case SerializedPropertyType.Vector3Int:
                    case SerializedPropertyType.Rect:
                    case SerializedPropertyType.RectInt:
                    case SerializedPropertyType.Bounds:
                    case SerializedPropertyType.BoundsInt:
                    case SerializedPropertyType.Quaternion:
                    case SerializedPropertyType.Color:
                        return true;
                    default:
                        return false;
                }
            }

            public bool TryGetManagedReferenceType(string propertyPath, out string assemblyName, out string className)
            {
                assemblyName = null;
                className = null;
                var property = FindProperty(propertyPath);
                if (property == null || property.propertyType != SerializedPropertyType.ManagedReference)
                    return false;

                // "<assembly> <namespace>.<type>", empty for a null reference
                var typeName = property.managedReferenceFullTypename;
                int separator = typeName.IndexOf(' ');
                if (separator <= 0)
                    return false;

                assemblyName = typeName.Substring(0, separator);
                var fullName = typeName.Substring(separator + 1);
                className = fullName.Substring(Math.Max(fullName.LastIndexOf('.'), fullName.LastIndexOf('/')) + 1);
                return true;
            }

            public void GetFieldNames(string propertyPath, List<string> fieldNames)
            {
                fieldNames.Clear();
                var property = FindProperty(propertyPath);
                if (property == null || !property.hasChildren)
                    return;

                var end = property.GetEndProperty();
                if (!property.Next(true))
                    return;
                do
                {
                    if (SerializedProperty.EqualContents(property, end))
                        break;
                    fieldNames.Add(property.name);
                }
                while (property.Next(false));
            }

            public Dictionary<string, string> CaptureAllValues()
            {
                var values = new Dictionary<string, string>();
                GetSerializedObject().Update();
                var property = GetSerializedObject().GetIterator();
                bool enterChildren = true;
                while (property.Next(enterChildren))
                {
                    // A text has its length and characters as children, which are not values of their own
                    enterChildren = property.propertyType != SerializedPropertyType.String;
                    if (TryGetValueString(property, out var value))
                        values[property.propertyPath] = value;
                }
                return values;
            }

            // Lists the values that differ; a value that is gone is not listed, its array size is
            public static void CollectModifications(UnityEngine.Object target, Dictionary<string, string> previousValues, Dictionary<string, string> currentValues, List<UndoPropertyModification> modifications)
            {
                foreach (var current in currentValues)
                {
                    previousValues.TryGetValue(current.Key, out var previousValue);
                    if (previousValue == current.Value)
                        continue;

                    modifications.Add(new UndoPropertyModification
                    {
                        previousValue = CreateModification(target, current.Key, previousValue),
                        currentValue = CreateModification(target, current.Key, current.Value),
                    });
                }
            }

            static PropertyModification CreateModification(UnityEngine.Object target, string propertyPath, string value)
            {
                return new PropertyModification { target = target, propertyPath = propertyPath, value = value };
            }

            SerializedObject GetSerializedObject()
            {
                m_SerializedObject ??= new SerializedObject(m_Target);
                return m_SerializedObject;
            }

            SerializedProperty FindProperty(string propertyPath)
            {
                return propertyPath.StartsWith(k_ManagedReferencesPrefix, StringComparison.Ordinal)
                    ? GetSerializedObject().FindFirstPropertyFromManagedReferencePath(propertyPath)
                    : GetSerializedObject().FindProperty(propertyPath);
            }

            static bool TryGetValueString(SerializedProperty property, out string value)
            {
                switch (property.propertyType)
                {
                    case SerializedPropertyType.Integer:
                    case SerializedPropertyType.LayerMask:
                        value = property.longValue.ToString(CultureInfo.InvariantCulture);
                        return true;
                    case SerializedPropertyType.Enum:
                    case SerializedPropertyType.Character:
                    case SerializedPropertyType.ArraySize:
                        value = property.intValue.ToString(CultureInfo.InvariantCulture);
                        return true;
                    case SerializedPropertyType.Boolean:
                        value = property.boolValue ? "1" : "0";
                        return true;
                    case SerializedPropertyType.Float:
                        value = property.doubleValue.ToString("R", CultureInfo.InvariantCulture);
                        return true;
                    case SerializedPropertyType.String:
                        value = property.stringValue;
                        return true;
                    case SerializedPropertyType.ObjectReference:
                        value = property.objectReferenceEntityIdValue.ToString();
                        return true;
                    default:
                        value = null;
                        return false;
                }
            }
        }
    }
}
