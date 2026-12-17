// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Scripting.LifecycleManagement;
using System.Linq;
using UnityEngine.Bindings;
using Object = UnityEngine.Object;

namespace UnityEditor
{
    public enum SerializationMode
    {
        Mixed = 0,
        ForceBinary = 1,
        ForceText = 2
    }

    public enum EditorBehaviorMode
    {
        Mode3D = 0,
        Mode2D = 1
    }

    public enum SpritePackerMode
    {
        Disabled = 0,
        // Values 1 and 2 selected the SpritePacker packing-tag atlasing mode, which has been removed;
        // the native EditorSettings::SpritePackerMode enumerators are gone. They stay declared so that
        // 3-6 keep their serialized on-disk numbering and so the API updater can report them.
        [Obsolete("Sprite Packing Tags and the SpritePacker mode they enabled have been removed. Use a Sprite Atlas asset instead.", true)]
        BuildTimeOnly = 1,
        [Obsolete("Sprite Packing Tags and the SpritePacker mode they enabled have been removed. Use a Sprite Atlas asset instead.", true)]
        AlwaysOn = 2,
        BuildTimeOnlyAtlas = 3,
        [Obsolete("SpriteAtlas V1 is Obsolete and will be removed in an upcoming version. Please use V2.", false)]
        AlwaysOnAtlas = 4,
        SpriteAtlasV2 = 5,
        SpriteAtlasV2Build = 6,
    }

    public enum LineEndingsMode
    {
        OSNative = 0,
        Unix = 1,
        Windows = 2
    }

    public enum AssetPipelineMode
    {
        Version1 = 0,
        Version2 = 1
    }

    // Values of EditorSettings.cacheServerV2Hosting and the CacheServer2V2Hosting preference; 0 is the default.
    internal enum AcceleratorV2Hosting
    {
        [UnityEngine.InspectorName("Unity Cloud")] UnityCloud = 0,
        [UnityEngine.InspectorName("Self-hosted")] SelfHosted = 1
    }

    public enum CacheServerMode
    {
        AsPreferences = 0,
        Enabled = 1,
        Disabled = 2
    }

    public enum CacheServerValidationMode
    {
        Disabled = 0,
        UploadOnly = 1,
        Enabled = 2,
        Required = 3
    }

    [Flags]
    public enum EnterPlayModeOptions
    {
        None = 0,
        DisableDomainReload = 1 << 0,
        DisableSceneReload = 1 << 1,
        [Obsolete("Option has no effect and is deprecated.")]
        DisableSceneBackupUnlessDirty = 1 << 2
    }

    [NativeHeader("Editor/Src/EditorSettings.h")]
    [NativeHeader("Editor/Src/VersionControlSettings.h")]
    [global::UnityEngine.NativeClass("EditorSettings", PersistentTypeId = 159)]
    [NativeHeader("Editor/Src/EditorUserSettings.h")]
    public sealed partial class EditorSettings : Object
    {
        internal EditorSettings(global::UnityEngine.EntityId id) : base(id) {}
        internal enum Bc7TextureCompressor
        {
            Default = 0,
            Ispc = 1,
            Bc7e = 2,
        }

        private EditorSettings()
        {
        }

        // Device that editor should use for Unity Remote
        public static string unityRemoteDevice
        {
            get { return GetConfigValue("UnityRemoteDevice"); }
            set { SetConfigValue("UnityRemoteDevice", value); }
        }

        // Compression method for Unity Remote to use
        public static string unityRemoteCompression
        {
            get { return GetConfigValue("UnityRemoteCompression"); }
            set { SetConfigValue("UnityRemoteCompression", value); }
        }

        // Screen size for Unity Remote to use
        public static string unityRemoteResolution
        {
            get { return GetConfigValue("UnityRemoteResolution"); }
            set { SetConfigValue("UnityRemoteResolution", value); }
        }

        // Remote joystick input behavior for Unity Remote (use local / override with remote)
        public static string unityRemoteJoystickSource
        {
            get { return GetConfigValue("UnityRemoteJoystickSource"); }
            set { SetConfigValue("UnityRemoteJoystickSource", value); }
        }

        [System.Obsolete(@"Use VersionControlSettings.mode instead.")]
        [StaticAccessor("GetVersionControlSettings()", StaticAccessorType.Dot)]
        public static extern string externalVersionControl
        {
            [NativeMethod("GetMode")]
            get;
            [NativeMethod("SetMode")]
            set;
        }

        [FreeFunction("GetEditorSettings")]
        internal static extern EditorSettings GetEditorSettings();

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern SerializationMode serializationMode { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern LineEndingsMode lineEndingsForNewScripts { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern bool DisableMsBuildCompilationPipeline { get; set; }

        [Obsolete("EditorSettings.webSecurityEmulationEnabled is no longer supported, " +
            "since the Unity Web Player is no longer supported by Unity.")]
        public static bool webSecurityEmulationEnabled
        {
            get { return false; }
            set {}
        }

        [Obsolete("EditorSettings.webSecurityEmulationHostUrl is no longer supported, " +
            "since the Unity Web Player is no longer supported by Unity.")]
        public static string webSecurityEmulationHostUrl
        {
            get { return ""; }
            set {}
        }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern EditorBehaviorMode defaultBehaviorMode { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern SceneAsset prefabRegularEnvironment { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern SceneAsset prefabUIEnvironment { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool prefabModeAllowAutoSave { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern SpritePackerMode spritePackerMode { get; set; }

        // The SpritePacker padding power has no effect: nothing in native code reads
        // EditorSettings::m_SpritePackerPaddingPower any more. The field stays serialized so existing
        // EditorSettings assets keep their TypeTree. SpriteAtlas padding is set per asset instead.
        [Obsolete("EditorSettings.spritePackerPaddingPower has no effect. The SpritePacker was removed; set padding on the Sprite Atlas asset instead.", true)]
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern int spritePackerPaddingPower { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern Bc7TextureCompressor bc7TextureCompressor { get; set; }

        [Obsolete("EditorSettings.etcTextureCompressorBehavior has been made obsolete with the removal of support for ETC Legacy compression behavior.", true)]
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern int etcTextureCompressorBehavior { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern int etcTextureCompressorBehaviorInternal { [NativeMethod("GetEtcTextureCompressorBehaviorNoOffset")] get; [NativeMethod("SetEtcTextureCompressorBehavior")] set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern int etcTextureFastCompressor {[NativeMethod("GetEtcTextureFastCompressorNoOffset")] get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern int etcTextureNormalCompressor {[NativeMethod("GetEtcTextureNormalCompressorNoOffset")] get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern int etcTextureBestCompressor {[NativeMethod("GetEtcTextureBestCompressorNoOffset")] get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool enableTextureStreamingInEditMode { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool enableTextureStreamingInPlayMode { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool asyncShaderCompilation { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static bool cachingShaderPreprocessor { get { return true; } set {} }

        public static string[] projectGenerationUserExtensions
        {
            get
            {
#pragma warning disable UAC2001 // Avoid Linq
                return Internal_ProjectGenerationUserExtensions
#pragma warning restore UAC2001
                    .Split(new[] {';'}, StringSplitOptions.RemoveEmptyEntries).Select(s => s.TrimStart('.', '*'))
                    .ToArray();
            }
            set { Internal_ProjectGenerationUserExtensions = string.Join(";", value); }
        }

        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static string[] projectGenerationBuiltinExtensions
        {
            get { return new[] { "cs", "uxml", "uss", "shader", "compute", "cginc", "hlsl", "glslinc", "template", "raytrace", "urtshader" }; }
        }

        internal static extern string Internal_ProjectGenerationUserExtensions
        {
            [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
            [NativeMethod("GetProjectGenerationIncludedExtensions")]
            get;
            [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
            [NativeMethod("SetProjectGenerationIncludedExtensions")]
            set;
        }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern string projectGenerationRootNamespace { get; set; }

        [StaticAccessor("GetEditorUserSettings()", StaticAccessorType.Dot)]
        private static extern string GetConfigValue(string name);

        [StaticAccessor("GetEditorUserSettings()", StaticAccessorType.Dot)]
        private static extern void SetConfigValue(string name, string value);

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern void SetEtcTextureCompressorDefaultBehavior();

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool useLegacyProbeSampleCount { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool shadowmaskStitching { get; set; }

        [Obsolete("The disableCookiesInLightmapper setting is no longer supported. Cookies are always enabled in the Progressive Lightmapper.", true)]
        public static bool disableCookiesInLightmapper
        {
            get { return false; }
            set {}
        }

        [Obsolete("The enableCookiesInLightmapper setting is no longer supported. Cookies are always enabled in the Progressive Lightmapper.")]
        public static bool enableCookiesInLightmapper
        {
            get { return true; }
            set {}
        }

        [Obsolete("Bake with the Progressive Lightmapper.The backend that uses Enlighten to bake is obsolete.", true)]
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool enableEnlightenBakedGI { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool enterPlayModeOptionsEnabled { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern EnterPlayModeOptions enterPlayModeOptions { get; set; }

        internal static bool IsDomainReloadDisabled =>
            enterPlayModeOptionsEnabled &&
            enterPlayModeOptions.HasFlag(EnterPlayModeOptions.DisableDomainReload);

        [Obsolete("serializeInlineMappingsOnOneLine is deprecated. Unity now always serializes inline mappings on one line. This property always returns true.")]
        public static bool serializeInlineMappingsOnOneLine
        {
            get { return true; }
            set { /* No-op: Unity always serializes inline mappings on one line */ }
        }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern AssetPipelineMode assetPipelineMode { get; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern CacheServerMode cacheServerMode { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern AssetDatabase.RefreshImportMode refreshImportMode { get; set; }

        // The selected Accelerator version's own endpoint: V1's host[:port], or V2's [ssl://]host[:port] as dialled.
        public static string cacheServerEndpoint
        {
            get => usesV2Endpoint ? cacheServerV2Endpoint : cacheServerV1Endpoint;
            set
            {
                if (usesV2Endpoint)
                    cacheServerV2Endpoint = value;
                else
                    cacheServerV1Endpoint = value;
            }
        }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern string cacheServerNamespacePrefix { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool cacheServerImportResultCachingEnabled { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool cacheServerEnableDownload { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool cacheServerEnableUpload { get; set; }

        [Obsolete("Using Unity ID to authenticate the Editor connection to Unity Accelerator is no longer supported.", false)]
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static bool cacheServerEnableAuth
        {
            get { return false; }
            set {}
        }

        // V1's TLS setting, or whether V2's endpoint has "ssl://"; setting it for V2 adds or removes the prefix as the SSL/TLS checkbox does.
        public static bool cacheServerEnableTls
        {
            get => usesV2Endpoint ? AcceleratorGUI.HasSslPrefix(cacheServerV2Endpoint) : cacheServerV1EnableTls;
            set
            {
                if (!usesV2Endpoint)
                    cacheServerV1EnableTls = value;
                else if (value != cacheServerEnableTls)
                    cacheServerV2Endpoint = AcceleratorGUI.V2EndpointForTls(cacheServerV2Endpoint, value);
            }
        }

        static bool usesV2Endpoint => AcceleratorGUI.VersionInEffect(cacheServerUseV2Client);

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern bool cacheServerUseV2Client { get; set; }

        // An AcceleratorV2Hosting value; read by AssetDatabase::IsV2CloudHostingSelected for region resolution.
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern int cacheServerV2Hosting { get; set; }

        // V2's own endpoint as dialled, [ssl://]host[:port]; the "ssl://" prefix is its TLS setting.
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern string cacheServerV2Endpoint { get; set; }

        [NativeProperty("CacheServerEndpoint")]
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern string cacheServerV1Endpoint { get; set; }

        [NativeProperty("CacheServerEnableTls")]
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern bool cacheServerV1EnableTls { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern CacheServerValidationMode cacheServerValidationMode { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern Int32 cacheServerDownloadBatchSize { get; set; }

        public enum NamingScheme
        {
            SpaceParenthesis = 0,
            Dot,
            Underscore
            // note: C++ code has more, but we don't want to expose them for Hierarchy naming
        }
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern int gameObjectNamingDigits { get; set; }
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern NamingScheme gameObjectNamingScheme { get; set; }
        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool assetNamingUsesSpace { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern bool inspectorUseIMGUIDefaultInspector { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        [NativeName("UseLegacyHierarchy")]
        private static extern bool useLegacyHierarchyImpl { get; set; }

        [VisibleToOtherModules]
        internal static bool useLegacyHierarchy
        {
            get => useLegacyHierarchyImpl;
            set
            {
                if (useLegacyHierarchyImpl == value)
                    return;

                useLegacyHierarchyImpl = value;
                useLegacyHierarchyChanged?.Invoke();
            }
        }

        [VisibleToOtherModules]
        [AutoStaticsCleanupOnCodeReload]
        // The hierarchy windows subscribe in OnEnable and unsubscribe in OnDisable, and the
        // HierarchyPreferences relay re-subscribes from its [OnCodeLoaded] Initialize() on every code
        // load, so all handlers are restored after a reload.
        [IgnoreForUAL0015("Subscribers re-register via OnEnable or [OnCodeLoaded] after a code reload")]
        internal static Action useLegacyHierarchyChanged;

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool referencedClipsExactNaming { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool unloadUnusedAssetsOnSceneLoad { get; set; }

        [Obsolete("Use EditorSettings.unloadUnusedAssetsOnSceneLoad instead. (UnityUpgradable) -> unloadUnusedAssetsOnSceneLoad")]
        public static bool forceAssetUnloadAndGCOnSceneLoad
        {
            get { return unloadUnusedAssetsOnSceneLoad; }
            set { unloadUnusedAssetsOnSceneLoad = value; }
        }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        public static extern bool hideBuildProfileClassicPlatforms { get; set; }

        [StaticAccessor("GetEditorSettings()", StaticAccessorType.Dot)]
        internal static extern bool enableLegacyUmbraCulling { get; }
    }
}
