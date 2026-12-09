// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.UIElements;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor
{
    internal enum AssetPipelineAutoRefreshMode
    {
        Disabled = 0,
        Enabled = 1,
        EnabledOutsidePlaymode = 2
    }

    // The Accelerator version, Hosting, endpoint and TLS rows shared by Project Settings and Preferences.
    internal static class AcceleratorGUI
    {
        static readonly GUIContent s_HostingLabel = L10n.TextContent("Hosting", "Where the V2 Accelerator runs.", null, null);
        static readonly GUIContent s_UnityCloudNote = L10n.TextContent("The endpoint comes from the Unity Cloud region service. Switch Hosting to Self-hosted to use your own Accelerator.", null, null, null);
        internal static readonly GUIContent s_UrlLabel = L10n.TextContent("URL", "Endpoint of your Accelerator as host:port, used exactly as shown; ssl:// in front turns on SSL/TLS. A missing port is filled in when you finish editing: 18087, or 18088 with ssl://.", null, null);
        internal static readonly GUIContent s_SslTlsLabel = L10n.TextContent("SSL/TLS", "Encrypts the connection to your Accelerator.", null, null);
        static readonly GUIContent[] s_VersionOptions = { L10n.TextContent("V1 (legacy)", null, null, null), L10n.TextContent("V2", null, null, null) };

        const string kSslPrefix = "ssl://";

        // Stores the edited choice in useV2Client (never the forced one) and returns the version in effect.
        // selectsRunningClient: whether this value is the one UseV2CacheClient() read at startup.
        internal static bool VersionPopup(GUIContent label, ref bool useV2Client, bool selectsRunningClient)
        {
            bool forced = AssetDatabase.IsV2CacheClientForced();
            using (new EditorGUI.DisabledScope(forced))
            {
                int edited = EditorGUILayout.Popup(label, forced || useV2Client ? 1 : 0, s_VersionOptions);
                if (!forced)
                    useV2Client = edited == 1;
            }
            if (forced)
                EditorGUILayout.HelpBox(L10n.Tr("V2 is forced by the '-cacheServerUseV2Client' command-line argument or the UNITY_CACHE_SERVER_USE_V2_CLIENT environment variable. The setting is ignored for this session.", null), MessageType.Info, true);
            else if (selectsRunningClient && useV2Client != AssetDatabase.IsV2CacheClientEnabled())
                EditorGUILayout.HelpBox(useV2Client
                    ? L10n.Tr("This Editor session uses V1. V2 takes effect after an Editor restart.", null)
                    : L10n.Tr("This Editor session uses V2. V1 takes effect after an Editor restart.", null), MessageType.Info, true);
            return VersionInEffect(useV2Client);
        }

        internal static bool VersionInEffect(bool useV2Client) => AssetDatabase.IsV2CacheClientForced() || useV2Client;

        // A check blocks the main thread, so clicks made during it are only delivered after it ends; those are dropped.
        const double kClicksDroppedAfterCheckSeconds = 0.5;
        [NoAutoStaticsCleanup] // a timestamp, safe to persist across reload
        static double s_CheckConnectionEndTime = double.NegativeInfinity;

        internal static bool CheckConnectionClicked(bool clicked) => clicked && EditorApplication.timeSinceStartup - s_CheckConnectionEndTime > kClicksDroppedAfterCheckSeconds;

        internal static void CheckConnectionFinished() => s_CheckConnectionEndTime = EditorApplication.timeSinceStartup;

        // Under Unity Cloud: the region request, then a V2 probe of the endpoint it returns; the text names that endpoint or the failure.
        internal static bool CheckCloudConnection(out string message)
        {
            bool ok = AssetDatabase.CheckV2CloudConnection(out var endpoint, out var failure);
            message = ok ? $"Connection successful: {endpoint} (Unity Cloud)."
                : string.IsNullOrEmpty(endpoint) ? $"Connection failed: {failure}." : $"Connection failed: {endpoint} (Unity Cloud).";
            return ok;
        }

        internal static string ConnectionMessage(bool ok, string endpoint)
            => $"Connection {(ok ? "successful" : "failed")}{(string.IsNullOrEmpty(endpoint) ? "" : ": " + endpoint)}.";

        // Probes the endpoint as stored: V2's TLS is its "ssl://" prefix, V1's the TLS setting.
        internal static bool CanConnectToSelfHosted(string endpoint, bool v1Tls, bool v2)
        {
            string hostPort = v2 ? WithoutSslPrefix(endpoint) : endpoint;
            return !string.IsNullOrEmpty(hostPort) && AssetPipelinePreferences.ParseCacheServerAddress(hostPort, out var ip, out var port)
                && AssetDatabase.CanConnectToCacheServerUsingTls(ip, port, v2 ? HasSslPrefix(endpoint) : v1Tls, v2);
        }

        internal static bool IsUnityCloud(bool useV2Client, AcceleratorV2Hosting hosting) => VersionInEffect(useV2Client) && hosting == AcceleratorV2Hosting.UnityCloud;

        // Unity Cloud shows a note instead of the URL and SSL/TLS rows, which only apply to Self-hosted.
        internal static AcceleratorV2Hosting HostingPopup(AcceleratorV2Hosting hosting)
        {
            hosting = (AcceleratorV2Hosting)EditorGUILayout.EnumPopup(s_HostingLabel, hosting);
            if (hosting == AcceleratorV2Hosting.UnityCloud)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(EditorGUIUtility.labelWidth);
                GUILayout.Label(s_UnityCloudNote, EditorStyles.wordWrappedMiniLabel);
                GUILayout.EndHorizontal();
            }
            return hosting;
        }

        internal static void SelfHostedUrlGUI(ref string endpoint)
        {
            EditorGUI.indentLevel++;
            endpoint = V2EndpointField(endpoint);
            EditorGUI.indentLevel--;
            bool tls = HasSslPrefix(endpoint);
            if (TlsToggle(tls) != tls)
                endpoint = V2EndpointForTls(endpoint, !tls);
        }

        internal static void V1EndpointGUI(GUIContent label, ref string endpoint, ref bool tls)
        {
            endpoint = V1EndpointField(label, endpoint, tls);
            if (TlsToggle(tls) != tls)
            {
                tls = !tls;
                endpoint = EndpointForTls(endpoint, tls, v2: false);
            }
        }

        // Applied when the edit is committed, not per keystroke.
        internal static string V2EndpointField(string endpoint)
            => V2EndpointAfterEdit(EditorGUILayout.DelayedTextField(s_UrlLabel, endpoint).Trim(), endpoint);

        internal static string V1EndpointField(GUIContent label, string endpoint, bool tls)
            => V1EndpointAfterEdit(EditorGUILayout.DelayedTextField(label, endpoint).Trim(), endpoint, tls);

        // An unchanged field returns the endpoint as is, so an older one without a port is not rewritten.
        internal static string V1EndpointAfterEdit(string edited, string previous, bool tls)
            => edited == previous ? previous : WithPortOrDefault(edited, tls, v2: false);

        // Stored as typed with a missing port filled in; adding or deleting "ssl://" moves a default port like the checkbox, unless the edit also changed the port.
        internal static string V2EndpointAfterEdit(string edited, string previous)
        {
            if (edited == previous)
                return previous;
            bool tls = HasSslPrefix(edited);
            string hostPort = WithoutSslPrefix(edited);
            bool movePort = tls != HasSslPrefix(previous) && PortOf(hostPort) == PortOf(WithoutSslPrefix(previous));
            return WithSslPrefix(movePort ? EndpointForTls(hostPort, tls, v2: true) : WithPortOrDefault(hostPort, tls, v2: true), tls);
        }

        internal static string V2EndpointForTls(string endpoint, bool tls) => WithSslPrefix(EndpointForTls(endpoint, tls, v2: true), tls);

        internal static bool HasSslPrefix(string endpoint) => endpoint != null && endpoint.StartsWith(kSslPrefix, StringComparison.OrdinalIgnoreCase);

        static string WithoutSslPrefix(string endpoint) => HasSslPrefix(endpoint) ? endpoint.Substring(kSslPrefix.Length) : endpoint;

        static string WithSslPrefix(string hostPort, bool tls) => tls ? kSslPrefix + hostPort : hostPort;

        static string PortOf(string hostPort)
        {
            int colon = hostPort?.LastIndexOf(':') ?? -1;
            return colon < 0 ? "" : hostPort.Substring(colon + 1);
        }

        static bool TlsToggle(bool tls)
        {
            Rect toggleRect = EditorGUILayout.GetControlRect();
            toggleRect.xMin += EditorGUIUtility.labelWidth + EditorGUI.kPrefixPaddingRight;
            return EditorGUI.ToggleLeft(toggleRect, s_SslTlsLabel, tls);
        }

        // Only the default ports (V2 18087/18088, V1 10080/10443) follow TLS, and a missing port becomes the new default; any other port is the user's choice. Returns host:port.
        internal static string EndpointForTls(string endpoint, bool tls, bool v2)
        {
            endpoint = WithoutSslPrefix(endpoint);
            string from = DefaultPort(!tls, v2);
            if (endpoint != null && endpoint.Length > from.Length && endpoint.EndsWith(from, StringComparison.Ordinal))
                endpoint = endpoint.Substring(0, endpoint.Length - from.Length);
            return WithPortOrDefault(endpoint, tls, v2);
        }

        // Leaves an entry without a host (empty, ":port") alone.
        internal static string WithPortOrDefault(string hostPort, bool tls, bool v2)
        {
            if (string.IsNullOrEmpty(hostPort))
                return hostPort;
            int colon = hostPort.LastIndexOf(':');
            if (colon == 0)
                return hostPort;
            if (colon < 0)
                return hostPort + DefaultPort(tls, v2);
            return colon == hostPort.Length - 1 ? hostPort + DefaultPort(tls, v2).Substring(1) : hostPort;
        }

        static string DefaultPort(bool tls, bool v2) => v2 ? (tls ? ":18088" : ":18087") : (tls ? ":10443" : ":10080");
    }

    internal class AssetPipelinePreferences : PreferencesProvider
    {
        class Properties
        {
            public static readonly GUIContent autoRefresh = L10n.TextContent("Auto Refresh", "Automatically import changed assets.", null, null);
            public static readonly GUIContent desiredImportWorkerCountPctOfLogicalCPUs = L10n.TextContent("Import Worker Count %", "Desired asset import worker count for new projects in percentage of available logical CPU cores.", null, null);
            public static readonly GUIContent desiredImportWorkerCountPctOfLogicalCPUsLearnMore = new GUIContent("Learn more...", "Go to import worker documentation.");
            public static readonly GUIContent directoryMonitoring = L10n.TextContent("Directory Monitoring", "Monitor directories instead of scanning all project files to detect asset changes.", null, null);
            public static readonly GUIContent compressAssetsOnImport = L10n.TextContent("Compress Textures on Import", "Disable to skip texture compression during import process (textures will be imported into uncompressed formats, and compressed when making a build). This preference is per project and local to a single user, to prevent cross project pollution.", null, null);
            public static readonly GUIContent verifySavingAssets = L10n.TextContent("Verify Saving Assets", "Show confirmation dialog whenever Unity saves any assets.", null, null);
            public static readonly GUIContent enterSafeModeDialog = L10n.TextContent("Show Enter Safe Mode Dialog", "Show confirmation dialog when Unity would enter Safe Mode due to script compilation errors.", null, null);

            public static readonly GUIContent cacheServer = new GUIContent("Unity Accelerator (Cache Server)");
            public static readonly GUIContent cacheServerDefaultMode = new GUIContent("Default Mode", "Specifies if Accelerator should be enabled or disabled by default. This can be overridden per project in editor settings.");
            public static readonly GUIContent cacheServerIPLabel = new GUIContent("Default IP address", "This IP address (host:port) is used for the Accelerator if not overridden in the editor settings per project. A missing port is filled in when you finish editing: 10080, or 10443 with SSL/TLS.");
            public static readonly GUIContent cacheServerLearnMore = new GUIContent("Learn more...", "Open Unity Accelerator documentation.");
            public static readonly GUIContent cacheServerVersion = L10n.TextContent("Accelerator version", "Which Accelerator client to use. Used by projects whose cache server mode is 'Use global settings'.", null, null);
            public static readonly GUIContent cacheServerSslTls = AcceleratorGUI.s_SslTlsLabel;
        }

        AssetPipelineAutoRefreshMode m_AutoRefresh;
        bool m_DirectoryMonitoring;
        bool m_CompressAssetsOnImport;
        bool m_VerifySavingAssets;
        bool m_EnterSafeModeDialog;
        float m_DesiredImportWorkerCountPctOfLogicalCPUs;

        const string kDesiredImportWorkerCountPctOfLogicalCPUsKey = "DesiredImportWorkerCountPctOfLogicalCPUs";
        const float kDefaultDesiredImportWorkerCountPctOfLogicalCPUs = 0.25f;

        const string kCacheServerIPAddressKey = "CacheServer2IPAddress";
        const string kCacheServerV2EndpointKey = "CacheServer2V2Endpoint";
        const string kCacheServerModeKey = "CacheServer2Mode";
        const string kCacheServerUseV2ClientKey = "CacheServer2UseV2Client";
        const string kCacheServerV2HostingKey = "CacheServer2V2Hosting";
        const string kCacheServerEnableTlsKey = "CacheServer2EnableTls";

        const string kModeKey = "CacheServerMode";
        const string kDeprecatedEnabledKey = "CacheServerEnabled";

        [NoAutoStaticsCleanup] // preference-loaded gate; re-read from EditorPrefs on demand, safe to persist across reload
        static bool s_CacheServerPrefsLoaded;
        [NoAutoStaticsCleanup] // transient within-frame GUI change flag, safe to persist
        static bool s_HasPendingChanges;
        enum ConnectionState { Unknown, Success, Failure }

        [NoAutoStaticsCleanup] // plain enum connection-status cache, safe to persist across reload
        static ConnectionState s_ConnectionState;
        [NoAutoStaticsCleanup] // the last check's result text, safe to persist across reload
        static string s_ConnectionMessage;
        [NoAutoStaticsCleanup] // string cache-server IP loaded from EditorPrefs, safe to persist across reload
        static string s_CacheServer2IPAddress;
        [NoAutoStaticsCleanup] // string V2 endpoint loaded from EditorPrefs, safe to persist across reload
        static string s_CacheServer2V2Endpoint;

        enum CacheServer2Mode { Enabled, Disabled }
        [NoAutoStaticsCleanup] // plain enum preference cache, safe to persist across reload
        static CacheServer2Mode s_CacheServer2Mode;
        [NoAutoStaticsCleanup] // bool preference cache loaded from EditorPrefs, safe to persist across reload
        static bool s_CacheServer2UseV2Client;
        [NoAutoStaticsCleanup] // plain enum preference cache, safe to persist across reload
        static AcceleratorV2Hosting s_CacheServer2V2Hosting;
        [NoAutoStaticsCleanup] // bool preference cache loaded from EditorPrefs, safe to persist across reload
        static bool s_CacheServer2EnableTls;

        public enum CacheServerMode { Local, Remote, Disabled }
        [NoAutoStaticsCleanup] // plain enum preference cache, safe to persist across reload
        static CacheServerMode s_CacheServerMode;
        [NoAutoStaticsCleanup] // bool preference cache loaded from EditorPrefs, safe to persist across reload
        static bool s_EnableCustomPath;
        [NoAutoStaticsCleanup] // string cache path loaded from EditorPrefs, safe to persist across reload
        static string s_CachePath;

        public static bool IsCacheServerEnabled
        {
            get
            {
                ReadCacheServerPreferences();
                return s_CacheServer2Mode == CacheServer2Mode.Enabled;
            }
        }

        // The address of the version the preferences select.
        public static string CacheServerAddress
        {
            get
            {
                ReadCacheServerPreferences();
                return AcceleratorGUI.VersionInEffect(s_CacheServer2UseV2Client) ? s_CacheServer2V2Endpoint : s_CacheServer2IPAddress;
            }
        }

        private static float GetDesiredImportWorkerCountPctOfLogicalCPUs()
        {
            return EditorPrefs.GetFloat(kDesiredImportWorkerCountPctOfLogicalCPUsKey, kDefaultDesiredImportWorkerCountPctOfLogicalCPUs);
        }

        public AssetPipelineAutoRefreshMode AutoRefreshModeEditorPref
        {
            get
            {
                var legacyAutoRefreshMode = EditorPrefs.GetBool("kAutoRefresh") ? AssetPipelineAutoRefreshMode.Enabled : AssetPipelineAutoRefreshMode.Disabled;
                return (AssetPipelineAutoRefreshMode)EditorPrefs.GetInt("kAutoRefreshMode", (int)legacyAutoRefreshMode);
            }
            set
            {
                EditorPrefs.SetInt("kAutoRefreshMode", (int)value);
            }
        }

        void ReadAssetImportPreferences()
        {
            m_AutoRefresh = AutoRefreshModeEditorPref;
            m_DirectoryMonitoring = EditorPrefs.GetBool("DirectoryMonitoring", true);
            m_VerifySavingAssets = EditorPrefs.GetBool("VerifySavingAssets", false);

            // This used to be a preference, but we now get it from the Editor User Settings
            // because having a cross project preference that affects imports causes a lot of
            // problems which we would like to avoid
            m_CompressAssetsOnImport = EditorUserSettings.compressAssetsOnImport;
            m_EnterSafeModeDialog = EditorPrefs.GetBool("EnterSafeModeDialog", true);
            m_DesiredImportWorkerCountPctOfLogicalCPUs = GetDesiredImportWorkerCountPctOfLogicalCPUs();
        }

        void WriteAssetImportPreferences()
        {
            AutoRefreshModeEditorPref = m_AutoRefresh;
            bool doRefreshSettings = false;

            bool oldDirectoryMonitoring = EditorPrefs.GetBool("DirectoryMonitoring", true);
            if (oldDirectoryMonitoring != m_DirectoryMonitoring)
            {
                EditorPrefs.SetBool("DirectoryMonitoring", m_DirectoryMonitoring);
                doRefreshSettings = true;
            }

            float oldDesiredImportWorkerCountPctOfLogicalCPUs = EditorPrefs.GetFloat(kDesiredImportWorkerCountPctOfLogicalCPUsKey, kDefaultDesiredImportWorkerCountPctOfLogicalCPUs);
            if (oldDesiredImportWorkerCountPctOfLogicalCPUs != m_DesiredImportWorkerCountPctOfLogicalCPUs)
            {
                EditorPrefs.SetFloat(kDesiredImportWorkerCountPctOfLogicalCPUsKey, m_DesiredImportWorkerCountPctOfLogicalCPUs);
                doRefreshSettings = true;
            }

            EditorPrefs.SetBool("VerifySavingAssets", m_VerifySavingAssets);
            EditorPrefs.SetBool("EnterSafeModeDialog", m_EnterSafeModeDialog);

            if (doRefreshSettings)
                AssetDatabase.RefreshSettings();
        }

        static void ReadCacheServerPreferences()
        {
            if (s_CacheServerPrefsLoaded)
                return;
            s_CacheServer2IPAddress = EditorPrefs.GetString(kCacheServerIPAddressKey, s_CacheServer2IPAddress);
            s_CacheServer2V2Endpoint = EditorPrefs.GetString(kCacheServerV2EndpointKey, s_CacheServer2V2Endpoint);
            s_CacheServer2Mode = (CacheServer2Mode)EditorPrefs.GetInt(kCacheServerModeKey, (int)CacheServer2Mode.Disabled);
            s_CacheServer2UseV2Client = EditorPrefs.GetBool(kCacheServerUseV2ClientKey, false);
            s_CacheServer2V2Hosting = (AcceleratorV2Hosting)EditorPrefs.GetInt(kCacheServerV2HostingKey, (int)AcceleratorV2Hosting.UnityCloud);
            // Until the TLS preference exists, projects that use global settings keep their own TLS value, as native resolution does.
            s_CacheServer2EnableTls = EditorPrefs.GetBool(kCacheServerEnableTlsKey, EditorSettings.cacheServerV1EnableTls);
            s_CacheServerMode = (CacheServerMode)EditorPrefs.GetInt(kModeKey, (int)(EditorPrefs.GetBool(kDeprecatedEnabledKey) ? CacheServerMode.Remote : CacheServerMode.Disabled));
            s_CachePath = EditorPrefs.GetString(LocalCacheServer.PathKey);
            s_EnableCustomPath = EditorPrefs.GetBool(LocalCacheServer.CustomPathKey);
            s_CacheServerPrefsLoaded = true;
        }

        static void WriteCacheServerPreferences()
        {
            CacheServerMode oldMode = (CacheServerMode)EditorPrefs.GetInt(kModeKey);
            var oldPath = EditorPrefs.GetString(LocalCacheServer.PathKey);
            var oldCustomPath = EditorPrefs.GetBool(LocalCacheServer.CustomPathKey);
            bool changedDir = false;
            if (oldMode != s_CacheServerMode && oldMode == CacheServerMode.Local)
                changedDir = true;
            if (s_EnableCustomPath && oldPath != s_CachePath)
                changedDir = true;
            if (s_EnableCustomPath != oldCustomPath && s_CachePath != LocalCacheServer.GetCacheLocation() && s_CachePath != "")
                changedDir = true;
            if (changedDir)
            {
                var message = s_CacheServerMode == CacheServerMode.Local ?
                    "You have changed the location of the local cache storage." :
                    "You have disabled the local cache.";
                message += " Do you want to delete the old locally cached data at " + LocalCacheServer.GetCacheLocation() + "?";
                if (EditorUtility.DisplayDialog("Delete old Cache", message, "Delete", "Don't Delete"))
                {
                    LocalCacheServer.Clear();
                }
            }

            EditorPrefs.SetString(kCacheServerIPAddressKey, s_CacheServer2IPAddress);
            EditorPrefs.SetString(kCacheServerV2EndpointKey, s_CacheServer2V2Endpoint);
            EditorPrefs.SetInt(kCacheServerModeKey, (int)s_CacheServer2Mode);
            EditorPrefs.SetBool(kCacheServerUseV2ClientKey, s_CacheServer2UseV2Client);
            EditorPrefs.SetInt(kCacheServerV2HostingKey, (int)s_CacheServer2V2Hosting);
            EditorPrefs.SetBool(kCacheServerEnableTlsKey, s_CacheServer2EnableTls);
            EditorPrefs.SetInt(kModeKey, (int)s_CacheServerMode);
            EditorPrefs.SetString(LocalCacheServer.PathKey, s_CachePath);
            EditorPrefs.SetBool(LocalCacheServer.CustomPathKey, s_EnableCustomPath);
            LocalCacheServer.Setup();

            AssetDatabase.RefreshSettings();

            if (changedDir)
            {
                //Call ExitGUI after bringing up a dialog to avoid an exception
                EditorGUIUtility.ExitGUI();
            }
        }

        public override void OnActivate(string searchContext, VisualElement rootElement)
        {
            base.OnActivate(searchContext, rootElement);
            ReadAssetImportPreferences();
        }

        [SettingsProvider]
        internal static SettingsProvider CreateSettingsProvider()
        {
            var p = new AssetPipelinePreferences("Preferences/Asset Pipeline", GetSearchKeywordsFromGUIContentProperties<Properties>());
            p.guiHandler = searchContext =>
            {
                using (new SettingsWindow.GUIScope())
                    p.ShowGUI();
            };
            return p;
        }

        void ShowGUI()
        {
            EditorGUIUtility.labelWidth = 200f;
            AssetImportGUI();

            if (!s_CacheServerPrefsLoaded)
            {
                ReadCacheServerPreferences();
                bool shouldTryConnect = s_ConnectionState == ConnectionState.Unknown &&
                    s_CacheServer2Mode != CacheServer2Mode.Disabled;
                if (shouldTryConnect)
                {
                    var isConnected = AssetDatabase.IsConnectedToCacheServer();
                    s_ConnectionState = isConnected ? ConnectionState.Success : ConnectionState.Failure;
                    s_ConnectionMessage = null;
                }
            }
            {
                EditorGUILayout.Space();
                GUILayout.BeginHorizontal();
                GUILayout.Label(Properties.cacheServer, EditorStyles.boldLabel);
                if (GUILayout.Button(Properties.cacheServerLearnMore, EditorStyles.linkLabel))
                {
                    // Known issue with Docs redirect - versioned pages might not open offline docs
                    var help = Help.FindHelpNamed("UnityAccelerator");
                    Help.BrowseURL(help);
                }
                GUILayout.EndHorizontal();
                EditorGUI.BeginChangeCheck();

                EditorGUILayout.Space();
                CacheServerGUI();

                if (EditorGUI.EndChangeCheck())
                    s_HasPendingChanges = true;

                // Only commit changes when we don't have an active hot control, to avoid restarting the cache server all the time while the slider is dragged, slowing down the UI.
                if (s_HasPendingChanges && GUIUtility.hotControl == 0)
                {
                    s_HasPendingChanges = false;
                    WriteCacheServerPreferences();
                    ReadCacheServerPreferences();
                }
            }

        }

        void AssetImportGUI()
        {
            EditorGUI.BeginChangeCheck();

            DoAutoRefreshMode();
            DoImportWorkerCount();
            DoDirectoryMonitoring();

            bool oldCompressOnImport = m_CompressAssetsOnImport;
            m_CompressAssetsOnImport = EditorGUILayout.Toggle(Properties.compressAssetsOnImport, oldCompressOnImport);
            m_VerifySavingAssets = EditorGUILayout.Toggle(Properties.verifySavingAssets, m_VerifySavingAssets);
            m_EnterSafeModeDialog = EditorGUILayout.Toggle(Properties.enterSafeModeDialog, m_EnterSafeModeDialog);

            if (EditorGUI.EndChangeCheck())
            {
                if (GUI.changed && m_CompressAssetsOnImport != oldCompressOnImport)
                    EditorUserSettings.compressAssetsOnImport = m_CompressAssetsOnImport;
                WriteAssetImportPreferences();
                ReadAssetImportPreferences();
            }
        }

        void DoAutoRefreshMode()
        {
            m_AutoRefresh = (AssetPipelineAutoRefreshMode)EditorGUILayout.EnumPopup(Properties.autoRefresh, m_AutoRefresh);
        }

        void DoImportWorkerCount()
        {
            GUILayout.BeginHorizontal();

            var val = EditorGUILayout.FloatField(Properties.desiredImportWorkerCountPctOfLogicalCPUs, m_DesiredImportWorkerCountPctOfLogicalCPUs * 100.0f);
            m_DesiredImportWorkerCountPctOfLogicalCPUs = Mathf.Clamp(val / 100f, 0f, 1f);

            if (GUILayout.Button(Properties.desiredImportWorkerCountPctOfLogicalCPUsLearnMore, EditorStyles.linkLabel))
            {
                // Known issue with Docs redirect - versioned pages might not open offline docs
                var help = Help.FindHelpNamed("ParallelImport");
                Help.BrowseURL(help);
            }

            GUILayout.EndHorizontal();
        }

        void DoDirectoryMonitoring()
        {
            bool isWindows = Application.platform == RuntimePlatform.WindowsEditor;
            using (new EditorGUI.DisabledScope(!isWindows))
            {
                m_DirectoryMonitoring = EditorGUILayout.Toggle(Properties.directoryMonitoring, m_DirectoryMonitoring);
                if (!isWindows)
                    EditorGUILayout.HelpBox("Directory monitoring currently only available on windows", MessageType.Info, true);
            }
        }

        internal static bool ParseCacheServerAddress(string input, out string ip, out UInt16 port)
        {
            var address = (input ?? string.Empty).Split(':');
            ip = address[0];
            port = 0;
            if (ip.Length == 0)
            {
                Debug.LogError($"Failure attempting to parse the address '{input}' as it has no host. Please double check the address and try again.");
                return false;
            }
            if (address.Length == 2 && address[1].Length != 0)
            {
                try
                {
                    port = UInt16.Parse(address[1]);
                }
                catch (Exception e)
                {
                    Debug.LogError($"{e.Message} Exception thrown attempting to parse the port '{address[1]}' of the address '{input}'. Please double check the address and try again.");
                    return false;
                }
            }
            else if (address.Length > 2)
            {
                Debug.LogError($"Failure attempting to parse the address '{input}' as multiple ports were detected. Please double check the address and try again.");
                return false;
            }
            return true;
        }

        static void CacheServerGUI()
        {
            bool changeStateBeforeControls = GUI.changed;

            s_CacheServer2Mode = (CacheServer2Mode)EditorGUILayout.EnumPopup(Properties.cacheServerDefaultMode, s_CacheServer2Mode);
            if (s_CacheServer2Mode == CacheServer2Mode.Enabled)
            {
                bool showV2 = AcceleratorGUI.VersionPopup(Properties.cacheServerVersion, ref s_CacheServer2UseV2Client, EditorSettings.cacheServerMode == UnityEditor.CacheServerMode.AsPreferences);
                if (showV2)
                {
                    s_CacheServer2V2Hosting = AcceleratorGUI.HostingPopup(s_CacheServer2V2Hosting);
                    if (!AcceleratorGUI.IsUnityCloud(s_CacheServer2UseV2Client, s_CacheServer2V2Hosting))
                        AcceleratorGUI.SelfHostedUrlGUI(ref s_CacheServer2V2Endpoint);
                }
                else
                {
                    AcceleratorGUI.V1EndpointGUI(Properties.cacheServerIPLabel, ref s_CacheServer2IPAddress, ref s_CacheServer2EnableTls);
                }
            }
            else if (!AcceleratorGUI.IsUnityCloud(s_CacheServer2UseV2Client, s_CacheServer2V2Hosting))
            {
                if (AcceleratorGUI.VersionInEffect(s_CacheServer2UseV2Client))
                    s_CacheServer2V2Endpoint = AcceleratorGUI.V2EndpointField(s_CacheServer2V2Endpoint);
                else
                    s_CacheServer2IPAddress = AcceleratorGUI.V1EndpointField(Properties.cacheServerIPLabel, s_CacheServer2IPAddress, s_CacheServer2EnableTls);
            }
            bool cloud = AcceleratorGUI.IsUnityCloud(s_CacheServer2UseV2Client, s_CacheServer2V2Hosting);

            if (GUI.changed != changeStateBeforeControls)
            {
                s_ConnectionState = ConnectionState.Unknown;
                s_ConnectionMessage = null;
            }

            EditorGUILayout.Space();

            if (AcceleratorGUI.CheckConnectionClicked(GUILayout.Button("Check Connection", GUILayout.Width(150))))
            {
                EditorGUI.CommitActiveDelayedTextField();
                bool v2 = AcceleratorGUI.VersionInEffect(s_CacheServer2UseV2Client);
                s_ConnectionMessage = null;
                if (cloud)
                    s_ConnectionState = AcceleratorGUI.CheckCloudConnection(out s_ConnectionMessage) ? ConnectionState.Success : ConnectionState.Failure;
                else
                {
                    string endpoint = v2 ? s_CacheServer2V2Endpoint : s_CacheServer2IPAddress;
                    bool ok = AcceleratorGUI.CanConnectToSelfHosted(endpoint, s_CacheServer2EnableTls, v2);
                    s_ConnectionState = ok ? ConnectionState.Success : ConnectionState.Failure;
                    s_ConnectionMessage = AcceleratorGUI.ConnectionMessage(ok, endpoint);
                }
                AcceleratorGUI.CheckConnectionFinished();

            }

            GUILayout.Space(-25);

            switch (s_ConnectionState)
            {
                case ConnectionState.Success:
                    EditorGUILayout.HelpBox(s_ConnectionMessage ?? "Connection successful.", MessageType.Info, false);
                    break;

                case ConnectionState.Failure:
                    EditorGUILayout.HelpBox(s_ConnectionMessage ?? "Connection failed.", MessageType.Warning, false);
                    break;

                case ConnectionState.Unknown:
                    GUILayout.Space(44);
                    break;
            }
        }

        public AssetPipelinePreferences(string path, IEnumerable<string> keywords = null) : base(path, keywords)
        {
        }
    }
}
