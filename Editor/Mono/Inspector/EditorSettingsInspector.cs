// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using UnityEditorInternal;
using UnityEngine;
using UnityEditor.Hardware;
using UnityEngine.Rendering;
using UnityEngine.Assertions;
using UnityEditor.UIElements;
using UnityEditor.Build.Profile;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor
{
    [CustomEditor(typeof(EditorSettings))]
    internal partial class EditorSettingsInspector : ProjectSettingsBaseEditor
    {
        class Content
        {
            public static readonly GUIContent unityRemote = L10n.TextContent("Unity Remote", null, null, null);
            public static readonly GUIContent device = L10n.TextContent("Device", null, null, null);
            public static readonly GUIContent compression = L10n.TextContent("Compression", null, null, null);
            public static readonly GUIContent resolution = L10n.TextContent("Resolution", null, null, null);
            public static readonly GUIContent joystickSource = L10n.TextContent("Joystick Source", null, null, null);

            public static readonly GUIContent mode = L10n.TextContent("Mode", null, null, null);
            public static readonly GUIContent parallelImport = L10n.TextContent("Parallel Import", "During an asset database refresh some asset imports can be performed in parallel in sub processes.", null, null);
            public static readonly GUIContent parallelImportLearnMore = L10n.TextContent("Learn more...", "During an asset database refresh some asset imports can be performed in parallel in sub processes.", null, null);
            public static readonly GUIContent desiredImportWorkerCountOverride = L10n.TextContent("Override Desired Worker Count", "Override the desired worker count specified in the preferences.", null, null);
            public static readonly GUIContent desiredImportWorkerCount = L10n.TextContent("Desired Import Worker Count", $"The desired number of import worker processes to use for importing. The actual number of worker processes on the system can be either lower or higher than this, but the system will seek towards this number when importing. Accepted values range from {kMinWorkerCount} to {kMaxWorkerCount}.", null, null);
            public static readonly GUIContent standbyImportWorkerCount = L10n.TextContent("Standby Import Worker Count", $"The number of import worker processes to keep around in standby and ready for importing. The actual number of worker processes on the system can be either lower or higher than this, but the system will seek towards this number when worker processes are idle. Accepted values range from {kMinWorkerCount} to the Desired Import Worker Count.", null, null);
            public static readonly GUIContent idleWorkerShutdownDelay = L10n.TextContent("Idle Import Worker Shutdown Delay", "When an import worker has been idle for this amount of seconds it will be shut down, unless that would take the worker count below the standby worker count setting.", null, null);

            public static readonly GUIContent cacheServer = L10n.TextContent("Accelerator Cache Server (project specific)", null, null, null);
            public static readonly GUIContent checkConnection = L10n.TextContent("Check Connection", null, null, null);
            public static readonly GUIContent assetPipeline = L10n.TextContent("Asset Pipeline", null, null, null);
            public static readonly GUIContent artifactGarbageCollection = L10n.TextContent("Remove unused Artifacts on Restart", "By default, when you start the Editor, Unity removes unused artifact files in the Library folder, and removes their entries in the asset database. This is a form of \"garbage collection\". This setting allows you to turn off the asset database garbage collection, so that previous artifact revisions which are no longer used are still preserved after restarting the Editor. This is useful if you need to debug unexpected import results.", null, null);
            public static readonly GUIContent cacheServerIPLabel = L10n.TextContent("IP address", "host:port of the Accelerator. A missing port is filled in when you finish editing: 10080, or 10443 with SSL/TLS.", null, null);
            public static readonly GUIContent cacheServerNamespacePrefixLabel = L10n.TextContent("Namespace prefix", "The namespace used for looking up and storing values on the cache server", null, null);
            public static readonly GUIContent cacheServerEnableImportResultCachingLabel = L10n.TextContent("Cache Import Results", "Also cache import results on the Accelerator, in addition to compressed textures and compiled shaders.", null, null);
            public static readonly string cacheServerImportResultCachingWarning = L10n.Tr("Cached import results can differ from a local import if an importer or AssetPostprocessor isn't deterministic.", null);
            public static readonly GUIContent cacheServerImportResultCachingLearnMore = L10n.TextContent("Learn more…", "Go to the import result caching documentation.", null, null);
            public static readonly GUIContent cacheServerEnableDownloadLabel = L10n.TextContent("Download", "Enables downloads from the cache server.", null, null);
            public static readonly GUIContent cacheServerEnableUploadLabel = L10n.TextContent("Upload", "Enables uploads to the cache server.", null, null);
            public static readonly GUIContent cacheServerVersionLabel = L10n.TextContent("Accelerator version", "Which Accelerator client to use.", null, null);
            public static readonly GUIContent cacheServerSslTlsLabel = AcceleratorGUI.s_SslTlsLabel;
            public static readonly GUIContent cacheServerValidationLabel = L10n.TextContent("Content Validation", null, null, null);
            public static readonly GUIContent cacheServerDownloadBatchSizeLabel = L10n.TextContent("Download Batch Size", null, null, null);
            public static readonly GUIContent cacheServerLearnMore = new GUIContent("Learn more...", "Go to Unity Accelerator documentation.");

            public static readonly GUIContent assetSerialization = L10n.TextContent("Asset Serialization", null, null, null);
            public static readonly GUIContent defaultBehaviorMode = L10n.TextContent("Default Behaviour Mode", null, null, null);

            public static readonly GUIContent buildPipelineHeader = L10n.TextContent("Build Pipeline", null, null, null);

            public static readonly GUIContent sceneHandlingHeader = L10n.TextContent("Scene Handling", null, null, null);
            public static readonly GUIContent unloadUnusedAssetsOnSceneLoad = L10n.TextContent("Unload Unused Assets on Scene Load", "Unload unused assets after loading scenes in single mode in the Editor or exiting Prefab Mode. In complex projects, this can slow down performance. Disable this if you do not require unused assets to be unloaded at the end of scene loading. Note that unloading unused assets will still occur when memory usage is high.", null, null);

            public static readonly GUIContent graphics = L10n.TextContent("Graphics", null, null, null);
            public static readonly GUIContent showLightmapResolutionOverlay = L10n.TextContent("Show Lightmap Resolution Overlay", null, null, null);
            public static readonly GUIContent useLegacyProbeSampleCount = L10n.TextContent("Use legacy Light Probe sample counts", "Uses fixed Light Probe sample counts for baking with the Progressive Lightmapper. The sample counts are: 64 direct samples, 2048 indirect samples and 2048 environment samples.", null, null);

            public static readonly GUIContent spritePacker = L10n.TextContent("Sprite Atlas", null, null, null);
            public static readonly GUIContent spriteMaxCacheSize = L10n.TextContent("Max SpriteAtlas Cache Size (GB)", "The size of the Sprite Atlas Cache folder will be kept below this maximum value when possible. Change requires Editor restart.", null, null);

            public static readonly GUIContent cSharpProjectGeneration = L10n.TextContent("C# Project Generation", null, null, null);
            public static readonly GUIContent additionalExtensionsToInclude = L10n.TextContent("Additional extensions to include", null, null, null);
            public static readonly GUIContent rootNamespace = L10n.TextContent("Root namespace", null, null, null);

            public static readonly GUIContent scriptCompilation = L10n.TextContent("Script Compilation", null, null, null);
            public static readonly GUIContent disableMsBuildCompilationPipeline = L10n.TextContent("Disable MSBuild Compilation", "Disable MSBuild compilation for script assemblies. Modification requires a restart of the Editor.", null, null);

            public static readonly GUIContent textureCompressors = L10n.TextContent("Texture Compressors", null, null, null);
            public static readonly GUIContent bc7Compressor = L10n.TextContent("BC7 Compressor", "Compressor to use for BC7 format texture compression", null, null);
            public static readonly GUIContent etcCompressor = L10n.TextContent("ETC Compressor", "Compressors to use for ETC/ETC2/EAC format texture compression", null, null);
            public static readonly GUIContent fast = L10n.TextContent("Fast", null, null, null);
            public static readonly GUIContent normal = L10n.TextContent("Normal", null, null, null);
            public static readonly GUIContent best = L10n.TextContent("Best", null, null, null);

            public static readonly GUIContent lineEndingForNewScripts = L10n.TextContent("Line Endings For New Scripts", null, null, null);

            public static readonly GUIContent streamingSettings = L10n.TextContent("Texture Streaming Settings", null, null, null);
            public static readonly GUIContent enablePlayModeTextureStreaming = L10n.TextContent("Enable Mipmap Streaming In Play Mode", "Texture Mipmap Streaming must be enabled in Quality Settings for mipmap streaming to function in Play Mode. This reduces GPU memory by streaming mips in and out as needed.", null, null);
            public static readonly GUIContent enableEditModeTextureStreaming = L10n.TextContent("Enable Mipmap Streaming In Edit Mode", "Texture Mipmap Streaming must be enabled in Quality Settings for mipmap streaming to function in Edit Mode. This reduces GPU memory by streaming mips in and out as needed.", null, null);
            public static readonly GUIContent enableEditorAsyncCPUTextureLoading = L10n.TextContent("Load texture data on demand", "While in Editor, load CPU side texture data for streaming textures from disk asynchronously on demand (will avoid some stalls and reduce CPU memory usage). Change requires Editor restart.", null, null);

            public static readonly GUIContent shaders = L10n.TextContent("Shaders", null, null, null);
            public static readonly GUIContent asyncShaderCompilation = L10n.TextContent("Asynchronous Shader Compilation", "Enables async shader compilation in Game and Scene view. Async compilation for custom editor tools can be achieved via script API and is not affected by this option.", null, null);

            public static readonly GUIContent prefabMode = L10n.TextContent("Prefab Mode", null, null, null);
            public static readonly GUIContent prefabModeAllowAutoSave = L10n.TextContent("Allow Auto Save", "When enabled, an Auto Save toggle is displayed in Prefab Mode which you can turn on or off. This is the default. When disabled, there is no Auto Save in Prefab Mode in this project and the toggle is not displayed.", null, null);
            public static readonly GUIContent prefabModeEditingEnvironments = L10n.TextContent("Editing Environments", null, null, null);
            public static readonly GUIContent prefabModeRegularEnvironment = L10n.TextContent("Regular Environment", null, null, null);
            public static readonly GUIContent prefabModeUIEnvironment = L10n.TextContent("UI Environment", null, null, null);

            public static readonly GUIContent enterPlayModeSettings = L10n.TextContent("Enter Play Mode Settings", null, null, null);
            public static readonly GUIContent enterPlayModeOptions = L10n.TextContent("When entering Play Mode", "Reload options when entering Play Mode.", null, null);
            public static readonly GUIContent[] enterPlayModeOptionNames =
            {
                L10n.TextContent("Reload Code and Scene", null, null, null),
                L10n.TextContent("Reload Scene only", null, null, null), // Default
                L10n.TextContent("Reload Code only", null, null, null),
                L10n.TextContent("Do not reload Code or Scene", null, null, null)
            };
            public static readonly int[] enterPlayModeOptionValues =
            {
                (int)EnterPlayModeOptions.None,
                (int)EnterPlayModeOptions.DisableDomainReload, // Default
                (int)EnterPlayModeOptions.DisableSceneReload,
                (int)(EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload)
            };

            public static readonly GUIContent numberingScheme = L10n.TextContent("Numbering Scheme", null, null, null);

            public static readonly GUIContent inspectorSettings = L10n.TextContent("Inspector", null, null, null);
            public static readonly GUIContent inspectorUseIMGUIDefaultInspector = L10n.TextContent("Use IMGUI Default Inspector", "Revert to using IMGUI to generate Default Inspectors where no custom Inspector/Editor was defined.", null, null);

            public static readonly GUIContent[] numberingSchemeNames =
            {
                L10n.TextContent("Prefab (1)", "Number in parentheses", null, null),
                L10n.TextContent("Prefab.1", "Number after dot", null, null),
                L10n.TextContent("Prefab_1", "Number after underscore", null, null)
            };
            public static readonly int[] numberingSchemeValues =
            {
                (int)EditorSettings.NamingScheme.SpaceParenthesis,
                (int)EditorSettings.NamingScheme.Dot,
                (int)EditorSettings.NamingScheme.Underscore
            };
            public static readonly GUIContent numberingHierarchyScheme = L10n.TextContent("Game Object Naming", null, null, null);
            public static readonly GUIContent numberingHierarchyDigits = L10n.TextContent("Game Object Digits", null, null, null);

            public static readonly GUIContent hierarchy = L10n.TextContent("Hierarchy", null, null, null);
            public static readonly GUIContent useLegacyHierarchy = L10n.TextContent("Use Legacy Hierarchy", "Use the legacy Hierarchy window.", null, null);
            public static readonly GUIContent numberingProjectSpace = L10n.TextContent("Space Before Number in Asset Names", null, null, null);

            public static readonly GUIContent referencedClipsExactNaming = L10n.TextContent("Exactly Match Referenced Clip Names", "Controls how referenced clips are matched with models that are animated in Legacy mode. If turned on, the model name and the referenced clip names must exactly match. If turned off, only the start of the model name needs to match the referenced clip name. Also controls the behavior of the \"Update referenced clips\" button for models that are animated in Humanoid mode. See the documentation for EditorSettings.referencedClipsExactNaming for more details.", null, null);

            public static readonly GUIContent buildProfileSettings = L10n.TextContent("Build Profiles", null, null, null);
            public static readonly GUIContent buildProfileClassicPlatforms = L10n.TextContent("Hide Classic Platforms", null, null, null);
        }

        internal struct PopupElement
        {
            public readonly string id;
            public readonly GUIContent content;

            public PopupElement(string content)
            {
                this.id = content;
                this.content = new GUIContent(content);
            }

            public PopupElement(string id, string content)
            {
                this.id = id;
                this.content = new GUIContent(content);
            }
        }

        private PopupElement[] serializationPopupList =
        {
            new PopupElement("Mixed"),
            new PopupElement("Force Binary"),
            new PopupElement("Force Text"),
        };

        private PopupElement[] behaviorPopupList =
        {
            new PopupElement("3D"),
            new PopupElement("2D"),
        };

        private PopupElement[] spritePackerPopupList =
        {
            new PopupElement("Disabled"),
            new PopupElement("Sprite Atlas V1 - Enabled For Builds"),
            new PopupElement("Sprite Atlas V2 - Enabled"),
            new PopupElement("Sprite Atlas V2 - Enabled for Builds"),
        };

        // Indexed by spritePackerPopupList entry
        static readonly SpritePackerMode[] k_SpritePackerPopupModes =
        {
            SpritePackerMode.Disabled,
            SpritePackerMode.BuildTimeOnlyAtlas,
            SpritePackerMode.SpriteAtlasV2,
            SpritePackerMode.SpriteAtlasV2Build,
        };
        const int k_SpritePackerDisabledIndex = 0;
        const int k_SpritePackerV1BuildIndex = 1;
        const int k_SpritePackerV1AlwaysOnMode = 4;

        private PopupElement[] lineEndingsPopupList =
        {
            new PopupElement("OS Native"),
            new PopupElement("Unix"),
            new PopupElement("Windows"),
        };

        private PopupElement[] remoteDevicePopupList;
        private DevDevice[]    remoteDeviceList;
        private PopupElement[] remoteCompressionList =
        {
            new PopupElement("JPEG"),
            new PopupElement("PNG"),
        };
        private PopupElement[] remoteResolutionList =
        {
            new PopupElement("Downsize"),
            new PopupElement("Normal"),
        };
        private PopupElement[] remoteJoystickSourceList =
        {
            new PopupElement("Remote"),
            new PopupElement("Local"),
        };

        private PopupElement[] cacheServerModePopupList =
        {
            new PopupElement("Use global settings (stored in preferences)"),
            new PopupElement("Enabled"),
            new PopupElement("Disabled"),
        };

        private PopupElement[] refreshImportModePopupList =
        {
            new PopupElement("In process"),
            new PopupElement("Out of process by queue"),
        };

        private PopupElement[] cacheServerAuthMode =
        {
            new PopupElement("Basic")
        };

        private GUIContent[] cacheServerValidationPopupList =
        {
            L10n.TextContent("Disabled", "Content hashes are not calculated for uploaded artifacts and are not validated for downloaded artifacts.", null, null),
            L10n.TextContent("Upload Only", "Content hashes are calculated for uploaded artifacts and sent to the Accelerator. Content hashes are not validated for downloaded artifacts." , null, null),
            L10n.TextContent("Enabled", "Content hashes are calculated for uploaded artifacts and sent to the Accelerator. Content hashes, if provided by the Accelerator, are validated for downloaded artifacts.", null, null),
            L10n.TextContent("Required", "Content hashes are calculated for uploaded artifacts and sent to the Accelerator. Content hashes are required and validated for downloaded artifacts.", null, null),
        };

        private GUIContent[] bc7TextureCompressorOptions =
        {
            L10n.TextContent("Default", "Use default BC7 compressor (currently bc7e)", null, null),
            L10n.TextContent("ISPC (legacy)", "Use Intel ISPCTextureCompressor (legacy pre-2021.2 behavior)", null, null),
            L10n.TextContent("bc7e", "Use Binomial bc7e compressor", null, null),
        };

        private PopupElement[] etcTextureCompressorPopupList =
        {
            new PopupElement("Default"),
            new PopupElement("Custom"),
        };

        private PopupElement[] etcTextureFastCompressorPopupList =
        {
            new PopupElement("etcpak"),
            new PopupElement("ETCPACK Fast"),
        };

        private PopupElement[] etcTextureNormalCompressorPopupList =
        {
            new PopupElement("etcpak"),
            new PopupElement("ETCPACK Fast"),
            new PopupElement("Etc2Comp Fast"),
            new PopupElement("Etc2Comp Best"),
        };

        private PopupElement[] etcTextureBestCompressorPopupList =
        {
            new PopupElement("Etc2Comp Fast"),
            new PopupElement("Etc2Comp Best"),
            new PopupElement("ETCPACK Best"),
        };

        SerializedProperty m_EnableTextureStreamingInPlayMode;
        SerializedProperty m_EnableTextureStreamingInEditMode;
        SerializedProperty m_EnableEditorAsyncCPUTextureLoading;

        SerializedProperty m_GameObjectNamingDigits;
        SerializedProperty m_GameObjectNamingScheme;
        SerializedProperty m_AssetNamingUsesSpace;

        SerializedProperty m_AsyncShaderCompilation;
        SerializedProperty m_DefaultBehaviorMode;
        SerializedProperty m_SerializationMode;
        SerializedProperty m_PrefabRegularEnvironment;
        SerializedProperty m_PrefabUIEnvironment;
        SerializedProperty m_PrefabModeAllowAutoSave;
        SerializedProperty m_UseLegacyProbeSampleCount;
        SerializedProperty m_DisableCookiesInLightmapper;
        SerializedProperty m_SpritePackerMode;
        SerializedProperty m_SpritePackerCacheSize;
        SerializedProperty m_Bc7TextureCompressor;
        SerializedProperty m_EtcTextureCompressorBehavior;
        SerializedProperty m_EtcTextureFastCompressor;
        SerializedProperty m_EtcTextureNormalCompressor;
        SerializedProperty m_EtcTextureBestCompressor;
        SerializedProperty m_LineEndingsForNewScripts;
        SerializedProperty m_DisableMsBuildCompilationPipeline;
        SerializedProperty m_EnterPlayModeOptions;
        SerializedProperty m_ProjectGenerationIncludedExtensions;
        SerializedProperty m_ProjectGenerationRootNamespace;
        SerializedProperty m_CacheServerValidationMode;
        SerializedProperty m_InspectorUseIMGUIDefaultInspector;
        SerializedProperty m_HideBuildProfileClassicPlatforms;

        bool m_IsGlobalSettings;

        const string kRefreshImportModeKeyArgs = "-refreshImportMode";
        const string kStandbyWorkerCountKeyArgs = "-standbyWorkerCount";
        const string kIdleWorkerShutdownDelayKeyArgs = "-idleWorkerShutdownDelay";
        const string kDesiredImportWorkerCountKeyArgs = "-desiredWorkerCount";

        // This min/max worker count is enforced here, in EditorUserSettings.cpp and in AssetDatabaseConfig.cpp.
        // Please keep them in sync.
        const int kMinWorkerCount = 1;
        const int kMaxWorkerCount = 128;

        private const string kCacheServerDownloadBatchSizeCmdArg = "-cacheServerDownloadBatchSize";

        enum CacheServerConnectionState { Unknown, Success, Failure }
        private CacheServerConnectionState m_CacheServerConnectionState;
        private string m_CacheServerConnectionMessage;

        [AutoStaticsCleanupOnCodeReload] // session flag
        static bool m_ScriptCompilationPipelineChangeDialogDisplayed;

        public void OnEnable()
        {
            DevDeviceList.Changed += OnDeviceListChanged;
            BuildRemoteDeviceList();

            m_EnableTextureStreamingInPlayMode = serializedObject.FindProperty("m_EnableTextureStreamingInPlayMode");
            m_EnableTextureStreamingInEditMode = serializedObject.FindProperty("m_EnableTextureStreamingInEditMode");
            m_EnableEditorAsyncCPUTextureLoading = serializedObject.FindProperty("m_EnableEditorAsyncCPUTextureLoading");

            m_GameObjectNamingDigits = serializedObject.FindProperty("m_GameObjectNamingDigits");
            m_GameObjectNamingScheme = serializedObject.FindProperty("m_GameObjectNamingScheme");
            m_AssetNamingUsesSpace = serializedObject.FindProperty("m_AssetNamingUsesSpace");

            m_AsyncShaderCompilation = serializedObject.FindProperty("m_AsyncShaderCompilation");

            m_DefaultBehaviorMode = serializedObject.FindProperty("m_DefaultBehaviorMode");
            Assert.IsNotNull(m_DefaultBehaviorMode);

            m_SerializationMode = serializedObject.FindProperty("m_SerializationMode");
            Assert.IsNotNull(m_SerializationMode);

            m_PrefabRegularEnvironment = serializedObject.FindProperty("m_PrefabRegularEnvironment");
            Assert.IsNotNull(m_PrefabRegularEnvironment);

            m_PrefabUIEnvironment = serializedObject.FindProperty("m_PrefabUIEnvironment");
            Assert.IsNotNull(m_PrefabUIEnvironment);

            m_PrefabModeAllowAutoSave = serializedObject.FindProperty("m_PrefabModeAllowAutoSave");
            Assert.IsNotNull(m_PrefabModeAllowAutoSave);

            m_UseLegacyProbeSampleCount = serializedObject.FindProperty("m_UseLegacyProbeSampleCount");
            Assert.IsNotNull(m_UseLegacyProbeSampleCount);

            m_DisableCookiesInLightmapper = serializedObject.FindProperty("m_DisableCookiesInLightmapper");
            Assert.IsNotNull(m_DisableCookiesInLightmapper);

            m_SpritePackerMode = serializedObject.FindProperty("m_SpritePackerMode");
            Assert.IsNotNull(m_SpritePackerMode);

            m_SpritePackerCacheSize = serializedObject.FindProperty("m_SpritePackerCacheSize");
            Assert.IsNotNull(m_SpritePackerCacheSize);

            m_Bc7TextureCompressor = serializedObject.FindProperty("m_Bc7TextureCompressor");
            Assert.IsNotNull(m_Bc7TextureCompressor);

            m_EtcTextureCompressorBehavior = serializedObject.FindProperty("m_EtcTextureCompressorBehavior");
            Assert.IsNotNull(m_EtcTextureCompressorBehavior);

            m_EtcTextureFastCompressor = serializedObject.FindProperty("m_EtcTextureFastCompressor");
            Assert.IsNotNull(m_EtcTextureFastCompressor);

            m_EtcTextureNormalCompressor = serializedObject.FindProperty("m_EtcTextureNormalCompressor");
            Assert.IsNotNull(m_EtcTextureNormalCompressor);

            m_EtcTextureBestCompressor = serializedObject.FindProperty("m_EtcTextureBestCompressor");
            Assert.IsNotNull(m_EtcTextureBestCompressor);

            m_LineEndingsForNewScripts = serializedObject.FindProperty("m_LineEndingsForNewScripts");
            Assert.IsNotNull(m_LineEndingsForNewScripts);

            m_DisableMsBuildCompilationPipeline = serializedObject.FindProperty("m_DisableMsBuildCompilationPipeline");
            Assert.IsNotNull(m_DisableMsBuildCompilationPipeline);

            m_EnterPlayModeOptions = serializedObject.FindProperty("m_EnterPlayModeOptions");
            Assert.IsNotNull(m_EnterPlayModeOptions);

            m_ProjectGenerationIncludedExtensions = serializedObject.FindProperty("m_ProjectGenerationIncludedExtensions");
            Assert.IsNotNull(m_ProjectGenerationIncludedExtensions);

            m_ProjectGenerationRootNamespace = serializedObject.FindProperty("m_ProjectGenerationRootNamespace");
            Assert.IsNotNull(m_ProjectGenerationRootNamespace);

            m_CacheServerValidationMode = serializedObject.FindProperty("m_CacheServerValidationMode");
            Assert.IsNotNull(m_ProjectGenerationRootNamespace);

            m_CacheServerConnectionState = CacheServerConnectionState.Unknown;

            m_InspectorUseIMGUIDefaultInspector = serializedObject.FindProperty("m_InspectorUseIMGUIDefaultInspector");
            Assert.IsNotNull(m_InspectorUseIMGUIDefaultInspector);

            m_HideBuildProfileClassicPlatforms = serializedObject.FindProperty("m_HideBuildProfileClassicPlatforms");

            m_IsGlobalSettings = EditorSettings.GetEditorSettings() == target;
        }

        public void OnDisable()
        {
            DevDeviceList.Changed -= OnDeviceListChanged;
            AssetDatabase.RefreshSettings();
        }

        void OnDeviceListChanged()
        {
            BuildRemoteDeviceList();
        }

        void BuildRemoteDeviceList()
        {
            var devices = new List<DevDevice>();
            var popupList = new List<PopupElement>();

            devices.Add(DevDevice.none);
            popupList.Add(new PopupElement("None"));

            // TODO: move Android stuff to editor extension
            devices.Add(new DevDevice("Any Android Device", "Any Android Device",
                "virtual", "Android", DevDeviceState.Connected,
                DevDeviceFeatures.RemoteConnection));
            popupList.Add(new PopupElement("Any Android Device"));

            foreach (var device in DevDeviceList.GetDevices())
            {
                bool supportsRemote = (device.features & DevDeviceFeatures.RemoteConnection) != 0;
                if (!device.isConnected || !supportsRemote)
                    continue;

                devices.Add(device);
                popupList.Add(new PopupElement(device.name));
            }

            remoteDeviceList = devices.ToArray();
            remoteDevicePopupList = popupList.ToArray();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // GUI.enabled hack because we don't want some controls to be disabled if the EditorSettings.asset is locked
            // since some of the controls are not dependent on the Editor Settings asset. Unfortunately, this assumes
            // that the editor will only be disabled because of version control locking which may change in the future.
            var editorEnabled = GUI.enabled;

            // Remove Settings are taken from preferences and NOT from the EditorSettings Asset.
            // Only show them when editing the "global" settings
            if (m_IsGlobalSettings)
                ShowUnityRemoteGUI(editorEnabled);

            GUILayout.Space(10);

            GUI.enabled = true;
            GUILayout.Label(Content.assetSerialization, EditorStyles.boldLabel);
            GUI.enabled = editorEnabled;

            int index = m_SerializationMode.intValue;
            CreatePopupMenu("Mode", serializationPopupList, index, SetAssetSerializationMode);

            GUILayout.Space(10);

            GUILayout.Label(Content.sceneHandlingHeader, EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            bool unloadUnusedAssetsOnSceneLoad = EditorSettings.unloadUnusedAssetsOnSceneLoad;
            unloadUnusedAssetsOnSceneLoad = EditorGUILayout.Toggle(Content.unloadUnusedAssetsOnSceneLoad, unloadUnusedAssetsOnSceneLoad);
            if (EditorGUI.EndChangeCheck())
                EditorSettings.unloadUnusedAssetsOnSceneLoad = unloadUnusedAssetsOnSceneLoad;

            GUILayout.Space(10);

            GUI.enabled = true;
            GUILayout.Label(Content.defaultBehaviorMode, EditorStyles.boldLabel);
            GUI.enabled = editorEnabled;

            index = Mathf.Clamp(m_DefaultBehaviorMode.intValue, 0, behaviorPopupList.Length - 1);
            CreatePopupMenu(Content.mode.text, behaviorPopupList, index, SetDefaultBehaviorMode);

            DoAssetPipelineSettings();

            // CacheServer is part asset and preferences. Only show UI in case of Global Settings editing.
            if (m_IsGlobalSettings)
            {
                var wasEnabled = GUI.enabled;
                GUI.enabled = true;

                DoCacheServerSettings();

                GUI.enabled = wasEnabled;
            }

            GUILayout.Space(10);

            GUI.enabled = true;
            GUILayout.Label(Content.prefabMode, EditorStyles.boldLabel);
            GUI.enabled = editorEnabled;

            {
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(m_PrefabModeAllowAutoSave, Content.prefabModeAllowAutoSave);
                if (EditorGUI.EndChangeCheck() && m_IsGlobalSettings)
                {
                    EditorSettings.prefabModeAllowAutoSave = m_PrefabModeAllowAutoSave.boolValue;
                }
            }

            GUILayout.Label(Content.prefabModeEditingEnvironments, EditorStyles.label);

            EditorGUI.indentLevel++;
            {
                EditorGUI.BeginChangeCheck();
                var scene = m_PrefabRegularEnvironment.objectReferenceValue as SceneAsset;
                scene = (SceneAsset)EditorGUILayout.ObjectField(Content.prefabModeRegularEnvironment, scene, typeof(SceneAsset), false);
                if (EditorGUI.EndChangeCheck())
                {
                    m_PrefabRegularEnvironment.objectReferenceValue = scene;
                    if (m_IsGlobalSettings)
                    {
                        EditorSettings.prefabRegularEnvironment = scene;
                    }
                }
            }
            {
                EditorGUI.BeginChangeCheck();
                var scene = m_PrefabUIEnvironment.objectReferenceValue as SceneAsset;
                scene = (SceneAsset)EditorGUILayout.ObjectField(Content.prefabModeUIEnvironment, scene, typeof(SceneAsset), false);
                if (EditorGUI.EndChangeCheck())
                {
                    m_PrefabUIEnvironment.objectReferenceValue = scene;
                    if (m_IsGlobalSettings)
                    {
                        EditorSettings.prefabUIEnvironment = scene;
                    }
                }
            }
            EditorGUI.indentLevel--;

            GUILayout.Space(10);

            GUI.enabled = true;
            GUILayout.Label(Content.graphics, EditorStyles.boldLabel);
            GUI.enabled = editorEnabled;

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(m_UseLegacyProbeSampleCount, Content.useLegacyProbeSampleCount);
            if (EditorGUI.EndChangeCheck())
            {
                if (m_IsGlobalSettings)
                    EditorSettings.useLegacyProbeSampleCount = m_UseLegacyProbeSampleCount.boolValue;

                EditorApplication.RequestRepaintAllViews();
            }

            GUILayout.Space(10);

            GUI.enabled = true;
            GUILayout.Label(Content.spritePacker, EditorStyles.boldLabel);
            GUI.enabled = editorEnabled;

            index = GetSpritePackerPopupIndex(m_SpritePackerMode.intValue);

            // Obsolete modes (Legacy Packer, V1 Always On) are still honored natively, so migrate to the mode the popup shows.
            if (editorEnabled && (int)k_SpritePackerPopupModes[index] != m_SpritePackerMode.intValue)
                SetSpritePackerMode(index);
            CreatePopupMenu(Content.mode.text, spritePackerPopupList, index, SetSpritePackerMode);
            if (EditorSettings.spritePackerMode != SpritePackerMode.SpriteAtlasV2 && EditorSettings.spritePackerMode != SpritePackerMode.SpriteAtlasV2Build && EditorSettings.spritePackerMode != SpritePackerMode.Disabled)
                EditorGUILayout.IntSlider(m_SpritePackerCacheSize, 1, 200, Content.spriteMaxCacheSize);

            DoScriptCompilationSettings();
            DoProjectGenerationSettings();
            var compressorsChanged = DoTextureCompressorSettings();
            DoLineEndingsSettings();
            DoStreamingSettings();
            DoShadersSettings();
            DoEnterPlayModeSettings();
            DoNumberingSchemeSettings();
            DoHierarchySettings();
            DoEnterInspectorSettings();
            DoBuildProfileSettings();

            serializedObject.ApplyModifiedProperties();
            if (compressorsChanged)
                AssetDatabase.Refresh(); // note: needs to be done after ApplyModifiedProperties call
        }

        private void DoProjectGenerationSettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.cSharpProjectGeneration, EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(m_ProjectGenerationIncludedExtensions, Content.additionalExtensionsToInclude);
            if (EditorGUI.EndChangeCheck() && m_IsGlobalSettings)
            {
                EditorSettings.Internal_ProjectGenerationUserExtensions = m_ProjectGenerationIncludedExtensions.stringValue;
            }

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(m_ProjectGenerationRootNamespace, Content.rootNamespace);
            if (EditorGUI.EndChangeCheck() && m_IsGlobalSettings)
            {
                EditorSettings.projectGenerationRootNamespace = m_ProjectGenerationRootNamespace.stringValue;
            }
        }

        private bool DoTextureCompressorSettings()
        {
            GUILayout.Space(10);

            GUILayout.Label(Content.textureCompressors, EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            // BC7
            EditorGUILayout.Popup(m_Bc7TextureCompressor, bc7TextureCompressorOptions, Content.bc7Compressor);

            // ETC
            int index = Mathf.Clamp(m_IsGlobalSettings ? EditorSettings.etcTextureCompressorBehaviorInternal : m_EtcTextureCompressorBehavior.intValue, 0, etcTextureCompressorPopupList.Length - 1);
            CreatePopupMenu(Content.etcCompressor.text, etcTextureCompressorPopupList, index, SetEtcTextureCompressorBehavior);

            EditorGUI.indentLevel++;
            EditorGUI.BeginDisabledGroup(index == 0);

            index = Mathf.Clamp(m_IsGlobalSettings ? EditorSettings.etcTextureFastCompressor : m_EtcTextureFastCompressor.intValue, 0, etcTextureFastCompressorPopupList.Length - 1);
            CreatePopupMenu(Content.fast.text, etcTextureFastCompressorPopupList, index, SetEtcTextureFastCompressor);

            index = Mathf.Clamp(m_IsGlobalSettings ? EditorSettings.etcTextureNormalCompressor : m_EtcTextureNormalCompressor.intValue, 0, etcTextureNormalCompressorPopupList.Length - 1);
            CreatePopupMenu(Content.normal.text, etcTextureNormalCompressorPopupList, index, SetEtcTextureNormalCompressor);

            index = Mathf.Clamp(m_IsGlobalSettings ? EditorSettings.etcTextureBestCompressor : m_EtcTextureBestCompressor.intValue, 0, etcTextureBestCompressorPopupList.Length - 1);
            CreatePopupMenu(Content.best.text, etcTextureBestCompressorPopupList, index, SetEtcTextureBestCompressor);

            EditorGUI.EndDisabledGroup();
            EditorGUI.indentLevel--;

            return EditorGUI.EndChangeCheck();
        }

        private void DoAssetPipelineSettings()
        {
            GUILayout.Space(10);

            GUILayout.Label(Content.assetPipeline, EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            bool enableArtifactGarbageCollection = EditorUserSettings.artifactGarbageCollection;
            enableArtifactGarbageCollection = EditorGUILayout.Toggle(Content.artifactGarbageCollection, enableArtifactGarbageCollection);
            if (EditorGUI.EndChangeCheck())
                EditorUserSettings.artifactGarbageCollection = enableArtifactGarbageCollection;

            var overrideMode = GetCommandLineOverride(kRefreshImportModeKeyArgs);
            if (overrideMode != null)
            {
                EditorGUILayout.HelpBox($"Refresh Import mode forced to {overrideMode} via command line argument. To use the mode specified here please restart Unity without the -refreshImportMode command line argument.", MessageType.Info, true);
            }

            using (new EditorGUI.DisabledScope(overrideMode != null))
            {
                GUILayout.BeginHorizontal();
                var refreshMode = EditorSettings.refreshImportMode;
                var parallelImportEnabledOld = refreshMode != AssetDatabase.RefreshImportMode.InProcess;
                var parallelImportEnabledNew = EditorGUILayout.Toggle(Content.parallelImport, parallelImportEnabledOld);

                if (parallelImportEnabledOld != parallelImportEnabledNew)
                {
                    EditorSettings.refreshImportMode = parallelImportEnabledNew ? AssetDatabase.RefreshImportMode.OutOfProcess : AssetDatabase.RefreshImportMode.InProcess;
                    AssetDatabase.RefreshSettings();
                }
                if (GUILayout.Button(Content.parallelImportLearnMore, EditorStyles.linkLabel))
                {
                    // Known issue with Docs redirect - versioned pages might not open offline docs
                    var help = Help.FindHelpNamed("ParallelImport");
                    Help.BrowseURL(help);
                }
                GUILayout.EndHorizontal();
            }

            var overrideDesiredCount = GetCommandLineOverride(kDesiredImportWorkerCountKeyArgs);
            if (overrideDesiredCount != null)
            {
                EditorGUILayout.HelpBox($"Desired import worker count forced to {DescribeWorkerCountOverride(overrideDesiredCount)} via command line argument. To use the worker count specified here please restart Unity without the -desiredWorkerCount command line argument.", MessageType.Info, true);
            }

            using (new EditorGUI.DisabledScope(overrideDesiredCount != null))
            {
                var oldCount = EditorUserSettings.desiredImportWorkerCount;
                int newCount = EditorGUILayout.IntField(Content.desiredImportWorkerCount, oldCount);
                newCount = Mathf.Clamp(newCount, kMinWorkerCount, kMaxWorkerCount);

                if (oldCount != newCount)
                {
                    EditorUserSettings.desiredImportWorkerCount = newCount;
                    AssetDatabase.RefreshSettings();
                }
            }

            var overrideStandbyCount = GetCommandLineOverride(kStandbyWorkerCountKeyArgs);
            if (overrideStandbyCount != null)
            {
                EditorGUILayout.HelpBox($"Standby import worker count forced to {DescribeWorkerCountOverride(overrideStandbyCount)} via command line argument. To use the standby worker count specified here please restart Unity without the -standbyWorkerCount command line argument.", MessageType.Info, true);
            }

            using (new EditorGUI.DisabledScope(overrideStandbyCount != null))
            {
                var oldCount = EditorUserSettings.standbyImportWorkerCount;
                var newCount = EditorGUILayout.IntField(Content.standbyImportWorkerCount, oldCount);
                int desiredWorkerCount = EditorUserSettings.desiredImportWorkerCount;
                newCount = Mathf.Clamp(newCount, kMinWorkerCount, desiredWorkerCount);

                if (oldCount != newCount)
                {
                    EditorUserSettings.standbyImportWorkerCount = newCount;
                    AssetDatabase.RefreshSettings();
                }
            }

            var overridekIdleWorkerShutdownDelay = GetCommandLineOverride(kIdleWorkerShutdownDelayKeyArgs);
            if (overridekIdleWorkerShutdownDelay != null)
            {
                EditorGUILayout.HelpBox($"Idle import worker shutdown delay forced to {overridekIdleWorkerShutdownDelay} ms. via command line argument. To use the settings specified here please restart Unity without the -idleWorkerShutdownDelay command line argument.", MessageType.Info, true);
            }

            using (new EditorGUI.DisabledScope(overridekIdleWorkerShutdownDelay != null))
            {
                var oldSeconds = EditorUserSettings.idleImportWorkerShutdownDelayMilliseconds / 1000.0f;
                var newSeconds = EditorGUILayout.FloatField(Content.idleWorkerShutdownDelay, oldSeconds);
                newSeconds = Mathf.Max(0, newSeconds);

                if (oldSeconds != newSeconds)
                {
                    EditorUserSettings.idleImportWorkerShutdownDelayMilliseconds = (int)(newSeconds * 1000.0f);
                    AssetDatabase.RefreshSettings();
                }
            }

            EditorGUI.BeginChangeCheck();
            bool referencedClipsExactNaming = EditorSettings.referencedClipsExactNaming;
            referencedClipsExactNaming = EditorGUILayout.Toggle(Content.referencedClipsExactNaming, referencedClipsExactNaming);
            if (EditorGUI.EndChangeCheck())
            {
                if (EditorUtility.DisplayDialog(
                        "Warning: Long Import Times",
                        "Changing this setting might result in several models being re-imported",
                        $"Proceed",
                        "Cancel"))
                {
                    EditorSettings.referencedClipsExactNaming = referencedClipsExactNaming;
                    AssetDatabase.Refresh();
                }
            }
        }

        private void DoBuildProfileSettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.buildProfileSettings, EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            bool isActiveProfileClassic = BuildProfile.GetActiveBuildProfile() == null;
            if (isActiveProfileClassic && !m_HideBuildProfileClassicPlatforms.boolValue)
                EditorGUILayout.HelpBox("This setting cannot be enabled while a Classic Build Profile is Active.", MessageType.Warning);

            // Don't allow 'Hide Classic Platforms' to be enabled while a classic platform is active.
            //  Disabling is still allowed to cover an edge case where a hidden classic platform would activate.
            using (new EditorGUI.DisabledScope(isActiveProfileClassic && !m_HideBuildProfileClassicPlatforms.boolValue))
            {
                EditorGUILayout.PropertyField(m_HideBuildProfileClassicPlatforms, Content.buildProfileClassicPlatforms);
            }

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                BuildProfileModuleUtil.OnEditorSettingsChanged?.Invoke();
            }
        }

        static void WriteCacheServerEndpointIfChanged(string endpoint, bool tls)
        {
            if (endpoint != EditorSettings.cacheServerEndpoint)
                EditorSettings.cacheServerEndpoint = endpoint;
            if (tls != EditorSettings.cacheServerEnableTls)
                EditorSettings.cacheServerEnableTls = tls;
        }

        private void DoCacheServerSettings()
        {
            Assert.IsTrue(m_IsGlobalSettings);
            GUILayout.Space(10);

            GUILayout.BeginHorizontal();
            GUILayout.Label(Content.cacheServer, EditorStyles.boldLabel);

            if (GUILayout.Button(Content.cacheServerLearnMore, EditorStyles.linkLabel))
            {
                // Known issue with Docs redirect - versioned pages might not open offline docs
                var help = Help.FindHelpNamed("UnityAccelerator");
                Help.BrowseURL(help);
            }
            GUILayout.EndHorizontal();

            int index = Mathf.Clamp((int)EditorSettings.cacheServerMode, 0, cacheServerModePopupList.Length - 1);
            CreatePopupMenu(Content.mode.text, cacheServerModePopupList, index, SetCacheServerMode);

            bool showV2 = false;
            bool cloud = false;
            EditorGUI.BeginChangeCheck();
            if (index == (int)CacheServerMode.Enabled)
            {
                bool useV2Client = EditorSettings.cacheServerUseV2Client;
                showV2 = AcceleratorGUI.VersionPopup(Content.cacheServerVersionLabel, ref useV2Client, selectsRunningClient: true);
                if (useV2Client != EditorSettings.cacheServerUseV2Client)
                    WriteCacheServerEndpointIfChanged(AcceleratorGUI.EndpointForVersion(EditorSettings.cacheServerEndpoint, useV2Client), EditorSettings.cacheServerEnableTls);
                EditorSettings.cacheServerUseV2Client = useV2Client;

                if (showV2)
                {
                    var hosting = AcceleratorGUI.HostingPopup((AcceleratorV2Hosting)EditorSettings.cacheServerV2Hosting);
                    EditorSettings.cacheServerV2Hosting = (int)hosting;
                    cloud = hosting == AcceleratorV2Hosting.UnityCloud;
                    if (!cloud)
                    {
                        string endpoint = EditorSettings.cacheServerEndpoint;
                        bool tls = EditorSettings.cacheServerEnableTls;
                        AcceleratorGUI.SelfHostedUrlGUI(ref endpoint, ref tls);
                        WriteCacheServerEndpointIfChanged(endpoint, tls);
                    }
                }
            }
            if (EditorGUI.EndChangeCheck())
                m_CacheServerConnectionState = CacheServerConnectionState.Unknown;

            if (index != (int)CacheServerMode.Disabled)
            {
                bool isCacheServerEnabled = true;

                if (index == (int)CacheServerMode.AsPreferences)
                {
                    isCacheServerEnabled = false;
                    if (AssetPipelinePreferences.IsCacheServerEnabled)
                    {

                        var cacheServerIP = AssetPipelinePreferences.CacheServerAddress;
                        cacheServerIP = string.IsNullOrEmpty(cacheServerIP) ? "Not set in preferences" : cacheServerIP;
                        EditorGUILayout.HelpBox(cacheServerIP, MessageType.None, false);
                    }
                    else
                    {
                        EditorGUILayout.HelpBox("Disabled", MessageType.None, false);
                    }
                }

                if (isCacheServerEnabled)
                {
                    if (!showV2)
                    {
                        string endpoint = EditorSettings.cacheServerEndpoint;
                        bool tls = EditorSettings.cacheServerEnableTls;
                        EditorGUI.BeginChangeCheck();
                        AcceleratorGUI.V1EndpointGUI(Content.cacheServerIPLabel, ref endpoint, ref tls);
                        if (EditorGUI.EndChangeCheck())
                            m_CacheServerConnectionState = CacheServerConnectionState.Unknown;
                        WriteCacheServerEndpointIfChanged(endpoint, tls);
                    }

                    EditorGUILayout.BeginHorizontal();
                    GUILayout.FlexibleSpace();

                    if (AcceleratorGUI.CheckConnectionClicked(GUILayout.Button(Content.checkConnection, GUILayout.Width(150))))
                    {
                        EditorGUI.CommitActiveDelayedTextField();
                        string endpoint = EditorSettings.cacheServerEndpoint;
                        m_CacheServerConnectionMessage = null;
                        if (cloud)
                        {
                            m_CacheServerConnectionState = AcceleratorGUI.CheckCloudConnection(out m_CacheServerConnectionMessage)
                                ? CacheServerConnectionState.Success : CacheServerConnectionState.Failure;
                        }
                        else if (!string.IsNullOrEmpty(endpoint) && AssetPipelinePreferences.ParseCacheServerAddress(endpoint, out var ip, out var port))
                        {
                            bool canConnect = AssetDatabase.CanConnectToCacheServerUsingTls(ip, port, EditorSettings.cacheServerEnableTls, showV2);
                            bool isConnected = AssetDatabase.IsConnectedToCacheServer();
                            if (canConnect)
                                m_CacheServerConnectionState = CacheServerConnectionState.Success;
                            else
                                m_CacheServerConnectionState = CacheServerConnectionState.Failure;

                            //We have to check if we're out of sync. here.
                            //If we can connect, but we're not connected, we need to update some UI
                            //If we CANNOT connect, but we are connected, we are out of sync. too and
                            //need to update some UI.
                            //Calling RefreshSettings here fixes that, and this check encapsulates the
                            //above 2 conditions.
                            if (canConnect != isConnected)
                                AssetDatabase.RefreshSettings();
                        }
                        else
                        {
                            m_CacheServerConnectionState = CacheServerConnectionState.Failure;
                            if (AssetDatabase.IsConnectedToCacheServer())
                                AssetDatabase.RefreshSettings();
                        }
                        AcceleratorGUI.CheckConnectionFinished();
                    }

                    EditorGUILayout.EndHorizontal();

                    switch (m_CacheServerConnectionState)
                    {
                        case CacheServerConnectionState.Success:
                            EditorGUILayout.HelpBox(m_CacheServerConnectionMessage ?? "Connection successful.", MessageType.Info, true);
                            break;

                        case CacheServerConnectionState.Failure:
                            EditorGUILayout.HelpBox(m_CacheServerConnectionMessage ?? "Connection failed.", MessageType.Warning, true);
                            break;

                        case CacheServerConnectionState.Unknown:
                            GUILayout.Space(10);
                            break;
                    }

                    var oldPrefix = EditorSettings.cacheServerNamespacePrefix;
                    var newPrefix = EditorGUILayout.TextField(Content.cacheServerNamespacePrefixLabel, oldPrefix);
                    if (newPrefix != oldPrefix)
                    {
                        EditorSettings.cacheServerNamespacePrefix = newPrefix;
                    }

                    GUILayout.BeginHorizontal();
                    EditorGUI.BeginChangeCheck();
                    bool enableImportResultCaching = EditorSettings.cacheServerImportResultCachingEnabled;
                    enableImportResultCaching = EditorGUILayout.Toggle(Content.cacheServerEnableImportResultCachingLabel, enableImportResultCaching);
                    if (EditorGUI.EndChangeCheck())
                    {
                        EditorSettings.cacheServerImportResultCachingEnabled = enableImportResultCaching;
                    }
                    if (GUILayout.Button(Content.cacheServerImportResultCachingLearnMore, EditorStyles.linkLabel))
                    {
                        var help = Help.FindHelpNamed("accelerator-caching");
                        if (!string.IsNullOrEmpty(help))
                            Help.BrowseURL(help + "#import-result-caching");
                    }
                    GUILayout.EndHorizontal();
                    if (enableImportResultCaching)
                        EditorGUILayout.HelpBox(Content.cacheServerImportResultCachingWarning, MessageType.Warning, true);

                    EditorGUI.BeginChangeCheck();
                    bool enableDownload = EditorSettings.cacheServerEnableDownload;
                    enableDownload = EditorGUILayout.Toggle(Content.cacheServerEnableDownloadLabel, enableDownload);
                    if (EditorGUI.EndChangeCheck())
                        EditorSettings.cacheServerEnableDownload = enableDownload;

                    EditorGUI.BeginChangeCheck();
                    bool enableUpload = EditorSettings.cacheServerEnableUpload;
                    enableUpload = EditorGUILayout.Toggle(Content.cacheServerEnableUploadLabel, enableUpload);
                    if (EditorGUI.EndChangeCheck())
                        EditorSettings.cacheServerEnableUpload = enableUpload;

                    int validationIndex = Mathf.Clamp((int)EditorSettings.cacheServerValidationMode, 0, cacheServerValidationPopupList.Length - 1);
                    EditorGUILayout.Popup(m_CacheServerValidationMode, cacheServerValidationPopupList, Content.cacheServerValidationLabel);

                    var cacheServerDownloadBatchSizeOverride = GetCommandLineOverride(kCacheServerDownloadBatchSizeCmdArg);
                    if (cacheServerDownloadBatchSizeOverride != null)
                        EditorGUILayout.HelpBox($"Forced via command line argument. To use the setting, please restart Unity without the {kCacheServerDownloadBatchSizeCmdArg} command line argument.", MessageType.Info, true);

                    using (new EditorGUI.DisabledScope(cacheServerDownloadBatchSizeOverride != null))
                    {
                        var oldDownloadBatchSize = cacheServerDownloadBatchSizeOverride != null ? Int32.Parse(cacheServerDownloadBatchSizeOverride) : EditorSettings.cacheServerDownloadBatchSize;
                        var newDownloadBatchSize = EditorGUILayout.IntField(Content.cacheServerDownloadBatchSizeLabel, oldDownloadBatchSize);
                        newDownloadBatchSize = Mathf.Max(0, newDownloadBatchSize);
                        if (newDownloadBatchSize != oldDownloadBatchSize)
                            EditorSettings.cacheServerDownloadBatchSize = newDownloadBatchSize;
                    }
                }
            }
            else
            {
                if (AssetDatabase.IsConnectedToCacheServer())
                    AssetDatabase.CloseCacheServerConnection();

                m_CacheServerConnectionState = CacheServerConnectionState.Unknown;
            }
        }

        private static string GetCommandLineOverride(string key)
        {
            string address = null;
            var argv = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(argv, key);
            if (index >= 0 && argv.Length > index + 1)
                address = argv[index + 1];

            return address;
        }

        // The command line value is clamped natively in AssetDatabaseConfig.cpp, so report the
        // effective count rather than the raw argument.
        private static string DescribeWorkerCountOverride(string rawValue)
        {
            if (!long.TryParse(rawValue, out var parsedValue))
                return rawValue;

            var clampedValue = (int)Math.Min(Math.Max(parsedValue, kMinWorkerCount), kMaxWorkerCount);
            if (clampedValue == parsedValue)
                return clampedValue.ToString();

            return $"{clampedValue} (clamped from {rawValue}; the supported range is {kMinWorkerCount} to {kMaxWorkerCount})";
        }

        private void DoLineEndingsSettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.lineEndingForNewScripts, EditorStyles.boldLabel);

            int index = m_LineEndingsForNewScripts.intValue;
            CreatePopupMenu(Content.mode.text, lineEndingsPopupList, index, SetLineEndingsForNewScripts);
        }

        private void DoScriptCompilationSettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.scriptCompilation, EditorStyles.boldLabel);

            bool forcedByCommandLine = Array.Exists(Environment.GetCommandLineArgs(),
                a => string.Equals(a, "-disable-msbuild", StringComparison.OrdinalIgnoreCase));

            using (new EditorGUI.DisabledScope(forcedByCommandLine))
            {
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(m_DisableMsBuildCompilationPipeline, Content.disableMsBuildCompilationPipeline);
                if (EditorGUI.EndChangeCheck())
                {
                    if (!m_ScriptCompilationPipelineChangeDialogDisplayed)
                    {
                        m_ScriptCompilationPipelineChangeDialogDisplayed = true;
                        bool doRestart = EditorUtility.DisplayDialog(
                            L10n.Tr("Modifying scripting compilation pipeline", null),
                            L10n.Tr("Script compilation pipeline changed. This requires a restart of the Editor.", null),
                            L10n.Tr("Restart Now", null),
                            L10n.Tr("Restart Later", null));
                        if (doRestart)
                            EditorApplication.delayCall += EditorApplication.RestartEditorAndRecompileScripts;
                    }
                }
            }

            if (forcedByCommandLine)
            {
                EditorGUILayout.HelpBox(
                    L10n.Tr("MSBuild compilation is forced off by the '-disable-msbuild' command-line argument. The project setting is ignored for this session.", null),
                    MessageType.Info);
            }
        }

        private void DoStreamingSettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.streamingSettings, EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(m_EnableTextureStreamingInPlayMode, Content.enablePlayModeTextureStreaming);
            EditorGUILayout.PropertyField(m_EnableTextureStreamingInEditMode, Content.enableEditModeTextureStreaming);
            EditorGUILayout.PropertyField(m_EnableEditorAsyncCPUTextureLoading, Content.enableEditorAsyncCPUTextureLoading);
        }

        EditorSettings.NamingScheme m_PrevGoNamingScheme;
        private void DoHierarchySettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.hierarchy, EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            bool useLegacyHierarchy = EditorSettings.useLegacyHierarchy;
            useLegacyHierarchy = EditorGUILayout.Toggle(Content.useLegacyHierarchy, useLegacyHierarchy);
            if (EditorGUI.EndChangeCheck())
                EditorSettings.useLegacyHierarchy = useLegacyHierarchy;
        }

        int m_PrevGoNamingDigits = -1;
        string m_GoNamingHelpText;
        static string GetNewName(string name, List<string> names)
        {
            var newName = ObjectNames.GetUniqueName(names.ToArray(), name);
            names.Add(newName);
            return newName;
        }

        void DoNumberingSchemeSettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.numberingScheme, EditorStyles.boldLabel);
            EditorGUILayout.IntPopup(m_GameObjectNamingScheme, Content.numberingSchemeNames, Content.numberingSchemeValues, Content.numberingHierarchyScheme);
            EditorGUILayout.IntSlider(m_GameObjectNamingDigits, 1, 5, Content.numberingHierarchyDigits);
            if (m_PrevGoNamingDigits != EditorSettings.gameObjectNamingDigits ||
                m_PrevGoNamingScheme != EditorSettings.gameObjectNamingScheme ||
                m_GoNamingHelpText == null)
            {
                var names = new List<string>();
                var n1 = "Clap";
                var n2 = "High5";
                m_GoNamingHelpText = $"Instances of prefab '{n1}' will become '{GetNewName(n1, names)}', '{GetNewName(n1, names)}', '{GetNewName(n1, names)}'\nInstances of prefab '{n2}' will become '{GetNewName(n2, names)}', '{GetNewName(n2, names)}', '{GetNewName(n2, names)}'";
                m_PrevGoNamingDigits = EditorSettings.gameObjectNamingDigits;
                m_PrevGoNamingScheme = EditorSettings.gameObjectNamingScheme;
            }
            EditorGUILayout.HelpBox(m_GoNamingHelpText, MessageType.Info, true);

            EditorGUILayout.PropertyField(m_AssetNamingUsesSpace, Content.numberingProjectSpace);
        }

        private void DoShadersSettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.shaders, EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(m_AsyncShaderCompilation, Content.asyncShaderCompilation);
        }

        private void DoEnterPlayModeSettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.enterPlayModeSettings, EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            EditorGUILayout.IntPopup(m_EnterPlayModeOptions, Content.enterPlayModeOptionNames, Content.enterPlayModeOptionValues, Content.enterPlayModeOptions);

            if (EditorGUI.EndChangeCheck() && m_IsGlobalSettings)
            {
                bool domainReloadOldState = EditorSettings.IsDomainReloadDisabled;

                EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)m_EnterPlayModeOptions.intValue;

                if (domainReloadOldState != EditorSettings.IsDomainReloadDisabled)
                    Compilation.CompilationPipeline.RequestScriptCompilation();
            }
        }

        private void DoEnterInspectorSettings()
        {
            GUILayout.Space(10);
            GUILayout.Label(Content.inspectorSettings, EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(m_InspectorUseIMGUIDefaultInspector, Content.inspectorUseIMGUIDefaultInspector);
            if (EditorGUI.EndChangeCheck() && m_IsGlobalSettings)
            {
                EditorSettings.inspectorUseIMGUIDefaultInspector = m_InspectorUseIMGUIDefaultInspector.boolValue;
                PropertyEditor.ClearAndRebuildAll();
            }
        }

        static int GetIndexById(DevDevice[] elements, string id, int defaultIndex)
        {
            for (int i = 0; i < elements.Length; i++)
                if (elements[i].id == id)
                    return i;

            return defaultIndex;
        }

        static int GetIndexById(PopupElement[] elements, string id, int defaultIndex)
        {
            for (int i = 0; i < elements.Length; i++)
                if (elements[i].id == id)
                    return i;

            return defaultIndex;
        }

        private void ShowUnityRemoteGUI(bool editorEnabled)
        {
            // This is a global Settings persisted in preferences
            Assert.IsTrue(m_IsGlobalSettings);
            GUI.enabled = true;
            GUILayout.Label(Content.unityRemote, EditorStyles.boldLabel);
            GUI.enabled = editorEnabled;

            // Find selected device index
            string id = EditorSettings.unityRemoteDevice;
            // We assume first device to be "None", and default to it, hence 0
            int index = GetIndexById(remoteDeviceList, id, 0);

            var content = new GUIContent(remoteDevicePopupList[index].content);
            var popupRect = GUILayoutUtility.GetRect(content, EditorStyles.popup);
            popupRect = EditorGUI.PrefixLabel(popupRect, 0, Content.device);
            if (EditorGUI.DropdownButton(popupRect, content, FocusType.Passive, EditorStyles.popup))
                DoPopup(popupRect, remoteDevicePopupList, index, SetUnityRemoteDevice);

            int compression = GetIndexById(remoteCompressionList, EditorSettings.unityRemoteCompression, 0);
            content = new GUIContent(remoteCompressionList[compression].content);
            popupRect = GUILayoutUtility.GetRect(content, EditorStyles.popup);
            popupRect = EditorGUI.PrefixLabel(popupRect, 0, Content.compression);
            if (EditorGUI.DropdownButton(popupRect, content, FocusType.Passive, EditorStyles.popup))
                DoPopup(popupRect, remoteCompressionList, compression, SetUnityRemoteCompression);

            int resolution = GetIndexById(remoteResolutionList, EditorSettings.unityRemoteResolution, 0);
            content = new GUIContent(remoteResolutionList[resolution].content);
            popupRect = GUILayoutUtility.GetRect(content, EditorStyles.popup);
            popupRect = EditorGUI.PrefixLabel(popupRect, 0, Content.resolution);
            if (EditorGUI.DropdownButton(popupRect, content, FocusType.Passive, EditorStyles.popup))
                DoPopup(popupRect, remoteResolutionList, resolution, SetUnityRemoteResolution);

            int joystickSource = GetIndexById(remoteJoystickSourceList, EditorSettings.unityRemoteJoystickSource, 0);
            content = new GUIContent(remoteJoystickSourceList[joystickSource].content);
            popupRect = GUILayoutUtility.GetRect(content, EditorStyles.popup);
            popupRect = EditorGUI.PrefixLabel(popupRect, 0, Content.joystickSource);
            if (EditorGUI.DropdownButton(popupRect, content, FocusType.Passive, EditorStyles.popup))
                DoPopup(popupRect, remoteJoystickSourceList, joystickSource, SetUnityRemoteJoystickSource);
        }

        private void CreatePopupMenu(string title, PopupElement[] elements, int selectedIndex, GenericMenu.MenuFunction2 func)
        {
            CreatePopupMenu(serializedObject, new GUIContent(title), elements[selectedIndex].content, elements, selectedIndex, func);
        }

        internal static void CreatePopupMenu(SerializedObject obj, GUIContent titleContent, GUIContent content, PopupElement[] elements, int selectedIndex, GenericMenu.MenuFunction2 func)
        {
            var popupRect = GUILayoutUtility.GetRect(content, EditorStyles.popup);
            popupRect = EditorGUI.PrefixLabel(popupRect, 0, titleContent);
            if (EditorGUI.DropdownButton(popupRect, content, FocusType.Passive, EditorStyles.popup))
            {
                DoPopup(popupRect, elements, selectedIndex, data =>
                {
                    func(data);
                    obj?.ApplyModifiedProperties();
                });
            }
        }

        internal static void DoPopup(Rect popupRect, PopupElement[] elements, int selectedIndex, GenericMenu.MenuFunction2 func)
        {
            GenericMenu menu = new GenericMenu();
            for (int i = 0; i < elements.Length; i++)
            {
                var element = elements[i];
                menu.AddItem(element.content, i == selectedIndex, func, i);
            }
            menu.DropDown(popupRect);
        }

        private void SetAssetSerializationMode(object data)
        {
            int popupIndex = (int)data;

            if (m_SerializationMode.intValue == popupIndex) return;

            if (!EditorUtility.DisplayDialog("Change Asset Serialization Mode?",
                    "Changing the serialization method for assets may force a reimport of some or all assets immediately in the project.\n\nAre you sure you wish to change the asset serialization mode?",
                    "Yes", "No")) return;

            m_SerializationMode.intValue = popupIndex;
            if (m_IsGlobalSettings)
                EditorSettings.serializationMode = (SerializationMode)popupIndex;
        }

        private void SetUnityRemoteDevice(object data)
        {
            EditorSettings.unityRemoteDevice = remoteDeviceList[(int)data].id;
        }

        private void SetUnityRemoteCompression(object data)
        {
            EditorSettings.unityRemoteCompression = remoteCompressionList[(int)data].id;
        }

        private void SetUnityRemoteResolution(object data)
        {
            EditorSettings.unityRemoteResolution = remoteResolutionList[(int)data].id;
        }

        private void SetUnityRemoteJoystickSource(object data)
        {
            EditorSettings.unityRemoteJoystickSource = remoteJoystickSourceList[(int)data].id;
        }

        private void SetDefaultBehaviorMode(object data)
        {
            int popupIndex = (int)data;
            m_DefaultBehaviorMode.intValue = popupIndex;
            if (m_IsGlobalSettings)
            {
                EditorSettings.defaultBehaviorMode = (EditorBehaviorMode)popupIndex;
            }
        }

        static int GetSpritePackerPopupIndex(int mode)
        {
            int index = Array.IndexOf(k_SpritePackerPopupModes, (SpritePackerMode)mode);
            if (index >= 0)
                return index;

            // Legacy Packer modes map to Disabled, V1 Always On maps to V1 Build.
            return mode == k_SpritePackerV1AlwaysOnMode ? k_SpritePackerV1BuildIndex : k_SpritePackerDisabledIndex;
        }

        private void SetSpritePackerMode(object data)
        {
            int setValue = (int)k_SpritePackerPopupModes[(int)data];
            bool refreshSprite = m_SpritePackerMode.intValue != setValue;
            m_SpritePackerMode.intValue = setValue;
            if (m_IsGlobalSettings)
            {
                EditorSettings.spritePackerMode = (SpritePackerMode)setValue;

                if (setValue >= (int)SpritePackerMode.SpriteAtlasV2)
                {
                    UnityEditor.U2D.SpriteAtlasImporter.MigrateAllSpriteAtlases();
                }
            }

            if (refreshSprite)
            {
                UnityEditor.U2D.SpriteAtlasUtility.OnSpriteAtlasSettingsChanged();
            }
        }

        private void SetRefreshImportMode(object data)
        {
            EditorSettings.refreshImportMode = (AssetDatabase.RefreshImportMode)data;
        }

        private void SetCacheServerMode(object data)
        {
            var oldMode = EditorSettings.cacheServerMode;
            var newMode = (CacheServerMode)data;

            if (oldMode != newMode)
            {
                EditorSettings.cacheServerMode = newMode;
                // Trigger refresh to connect/disconnect based on new mode
                if (!string.IsNullOrEmpty(EditorSettings.cacheServerEndpoint))
                    AssetDatabase.RefreshSettings();
            }
        }

        private void SetCacheServerAuthMode(object data)
        {
            EditorUserSettings.SetConfigValue("cacheServerAuthMode", $"{(int)data}");
        }

        private void SetCacheServerValidationMode(object data)
        {
            EditorSettings.cacheServerValidationMode = (CacheServerValidationMode)data;
        }

        private void SetEtcTextureCompressorBehavior(object data)
        {
            int newValue = (int)data;
            if (m_IsGlobalSettings)
            {
                if (EditorSettings.etcTextureCompressorBehaviorInternal == newValue)
                    return;

                EditorSettings.etcTextureCompressorBehaviorInternal = newValue;

                if (newValue == 0)
                    EditorSettings.SetEtcTextureCompressorDefaultBehavior();
            }
            else
            {
                m_EtcTextureCompressorBehavior.intValue = newValue;
            }
        }

        private void SetEtcTextureFastCompressor(object data)
        {
            if (m_IsGlobalSettings)
                EditorSettings.etcTextureFastCompressor = (int)data;
            else
                m_EtcTextureFastCompressor.intValue = (int)data;
        }

        private void SetEtcTextureNormalCompressor(object data)
        {
            if (m_IsGlobalSettings)
                EditorSettings.etcTextureNormalCompressor = (int)data;
            else
                m_EtcTextureNormalCompressor.intValue = (int)data;
        }

        private void SetEtcTextureBestCompressor(object data)
        {
            if (m_IsGlobalSettings)
                EditorSettings.etcTextureBestCompressor = (int)data;
            else
                m_EtcTextureBestCompressor.intValue = (int)data;
        }

        private void SetLineEndingsForNewScripts(object data)
        {
            int popupIndex = (int)data;
            m_LineEndingsForNewScripts.intValue = popupIndex;
            if (m_IsGlobalSettings)
                EditorSettings.lineEndingsForNewScripts = (LineEndingsMode)popupIndex;
        }

        [SettingsProvider]
        internal static SettingsProvider CreateProjectSettingsProvider()
        {
            var provider = AssetSettingsProvider.CreateProviderFromAssetPath(
                "Project/Editor", "ProjectSettings/EditorSettings.asset",
                SettingsProvider.GetSearchKeywordsFromGUIContentProperties<Content>());
            return provider;
        }
    }
}
