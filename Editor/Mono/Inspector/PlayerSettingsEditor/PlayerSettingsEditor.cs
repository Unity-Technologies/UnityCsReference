// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEditor.AnimatedValues;
using UnityEngine;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.PlatformSupport;
using UnityEditor.Presets;
using UnityEditorInternal;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Reflection;
using UnityEditor.Modules;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using GraphicsDeviceType = UnityEngine.Rendering.GraphicsDeviceType;
using TargetAttributes = UnityEditor.BuildTargetDiscovery.TargetAttributes;
using UnityEngine.Rendering;
using UnityEngine.Scripting;
using UnityEngine.Bindings;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Profile.Analytics;
using Unity.Collections;
using System.Collections.Immutable;
using Unity.Scripting.LifecycleManagement;

// ************************************* READ BEFORE EDITING **************************************
//
// DO NOT COPY/PASTE! Please do not have the same setting more than once in the code.
// If a setting for one platform needs to be exposed to more platforms,
// change the if statements so the same lines of code are executed for both platforms,
// instead of copying the lines into multiple code blocks.
// This ensures that if we change labels, or headers, or the order of settings, it will remain
// consistent without having to remember to make the same change multiple places. THANK YOU!
//
// ADD_NEW_PLATFORM_HERE: review this file

namespace UnityEditor
{
    [CustomEditor(typeof(PlayerSettings))]
    [VisibleToOtherModules("UnityEditor.BuildProfileModule")]
    internal partial class PlayerSettingsEditor : Editor
    {
        class SettingsContentNonSearchable
        {
            public static readonly GUIContent[] memorylessModeNames = { L10n.TextContent("Unused", null, null, null), L10n.TextContent("Forced", null, null, null), L10n.TextContent("Automatic", null, null, null) };
            public static readonly GUIContent[] insecureHttpOptions =
            {
                L10n.TextContent("Not allowed", null, null, null),
                L10n.TextContent("Allowed in development builds", null, null, null),
                L10n.TextContent("Always allowed", null, null, null),
            };
            public static readonly GUIContent[] meshDeformations = { L10n.TextContent("CPU", null, null, null), L10n.TextContent("GPU", null, null, null), L10n.TextContent("GPU (Batched)", null, null, null) };
            public static readonly GUIContent scriptingDefineSymbolsApply = L10n.TextContent("Apply", null, null, null);
            public static readonly GUIContent scriptingDefineSymbolsApplyRevert = L10n.TextContent("Revert", null, null, null);
            public static readonly GUIContent[] il2CppLTOModeOptions = new GUIContent[] { L10n.TextContent("Full", null, null, null), L10n.TextContent("Thin", null, null, null) };
            public static readonly GUIContent[] il2CppLTOModeNoneOption = new GUIContent[] { L10n.TextContent("None", null, null, null) };
            public static readonly GUIContent scriptingDefault = L10n.TextContent("Default", null, null, null);
            public static readonly GUIContent strippingDisabled = L10n.TextContent("Disabled", null, null, null);
            public static readonly GUIContent strippingMinimal = L10n.TextContent("Minimal", null, null, null);
            public static readonly GUIContent strippingMedium = L10n.TextContent("Medium", null, null, null);
            public static readonly GUIContent strippingHigh = L10n.TextContent("High", null, null, null);
            public static readonly GUIContent activeInputHandlingBoth = L10n.TextContent("Both", null, null, null);
            public static readonly GUIContent normalMapEncodingXYZ = L10n.TextContent("XYZ", null, null, null);
            public static readonly GUIContent[] lightmapEncodingNames = { L10n.TextContent("Low Quality", null, null, null), L10n.TextContent("Normal Quality", null, null, null), L10n.TextContent("High Quality", null, null, null) };
            public static readonly GUIContent[] hdrCubemapEncodingNames = { L10n.TextContent("Low Quality", null, null, null), L10n.TextContent("Normal Quality", null, null, null), L10n.TextContent("High Quality", null, null, null) };
            public static readonly GUIContent[] shaderPrecisionModelOptions = { L10n.TextContent("Platform Default", null, null, null), L10n.TextContent("Unified", null, null, null) };
            public static readonly GUIContent loadStoreDebugModeEditorOnlyCheckbox = L10n.TextContent("Editor Only", "Load/Store Action Debug Mode will only affect the Editor", null, null);
            public static readonly GUIContent applicationBuildNumber = L10n.TextContent("Build", null, null, null);
            public static readonly GUIContent windowed = L10n.TextContent("Windowed", null, null, null);
            public static readonly GUIContent overrideDefaultChunkSettings = L10n.TextContent("Override", "Override the default settings for this build target.", null, null);
            public static readonly GUIContent recordingInfo = L10n.TextContent("Changes to this list will switch editor to the first available platform.", null, null, null);
            public static readonly GUIContent playerOnlyGraphicsAPIInfo = L10n.TextContent("Changes to this list will take effect in builds. The editor API remains unchanged.", null, null, null);
            public static readonly GUIContent appleSiliconOpenGLWarning = L10n.TextContent("OpenGL is not supported on Apple Silicon chips. Metal will be used on devices with Apple Silicon chips instead.", null, null, null);
            public static readonly GUIContent sharedBetweenPlatformsInfo = L10n.TextContent("* Shared setting between multiple platforms.", null, null, null);
            public static readonly GUIContent notApplicableInfo = L10n.TextContent("Not applicable for this platform.", null, null, null);
            public static readonly GUIContent openGLFrameTimingStatsOnGPURecordersOnWarning = L10n.TextContent("On OpenGL, Frame Timing Stats may disable Profiler GPU Recorders and the GPU Profiler.", null, null, null);
            public static readonly GUIContent openGLFrameTimingStatsOnGPURecordersOffInfo = L10n.TextContent("On OpenGL, Frame Timing Stats may disable the GPU Profiler.", null, null, null);
            public static readonly GUIContent openGLFrameTimingStatsOffGPURecordersOnInfo = L10n.TextContent("On OpenGL, Profiler GPU Recorders may disable the GPU Profiler.", null, null, null);
            public static readonly GUIContent displayResolutionDialogDeprecationWarning = L10n.TextContent("The Display Resolution Dialog has been deprecated and will be removed in a future version.", null, null, null);
            public static readonly GUIContent flipModelSwapChainWarning = L10n.TextContent("Disabling DXGI flip model swapchain will result in Unity falling back to the slower and less efficient BitBlt model. See documentation for more information.", null, null, null);
            public static readonly GUIContent unsetApplicationIdentifierWarning = L10n.TextContent("Don't forget to set the Application Identifier.", null, null, null);
            public static readonly GUIContent applicationIdentifierWarning = L10n.TextContent("Invalid characters have been removed from the Application Identifier.", null, null, null);
            public static readonly GUIContent applicationIdentifierError = L10n.TextContent("The Application Identifier must follow the convention 'com.YourCompanyName.YourProductName' and must contain only alphanumeric and hyphen characters.", null, null, null);
            public static readonly GUIContent packageNameError = L10n.TextContent("The Package Name must follow the convention 'com.YourCompanyName.YourProductName' and must contain only alphanumeric and underscore characters. Each segment must start with an alphabetical character.", null, null, null);
            public static readonly GUIContent insecureHttpWarning = L10n.TextContent("Plain text HTTP connections are not secure and can make your application vulnerable to attacks.", null, null, null);
            public static readonly GUIContent iOSExternalAudioInputNotSupported = L10n.TextContent("Audio input from Bluetooth microphones is not supported when Mute Other Audio Sources is off.", null, null, null);
            public static readonly GUIContent activeInputHandlingDeprecationError = L10n.TextContent("The Input Manager is a legacy feature and not recommended for new projects. For new projects you should use the Input System Package.", null, null, null);
            public static readonly GUIContent activeInputHandlingError = L10n.TextContent("The Active Input Handling is invalid. To use Input System Package (New) or Both, install the Input System package. Otherwise set the Active Input Handling to Input Manager (Old).", null, null, null);
            public static readonly GUIContent virtualTexturingUnsupportedPlatformWarning = L10n.TextContent("The current target platform does not support Virtual Texturing. To build for this platform, uncheck Enable Virtual Texturing.", null, null, null);
            public static readonly GUIContent hdrOutputRequireHDRRenderingWarning = L10n.TextContent("The active Render Pipeline does not have HDR enabled. Enable HDR in the Render Pipeline Asset to see the changes.", null, null, null);
            public static readonly GUIContent graphicsAPIDeprecationMessage = L10n.TextContent("There are select Graphics API included that are deprecated and will be removed in a future version. For more information, refer to the Graphics API documentation.", null, null, null);
            public static readonly GUIContent graphicsKernelExperimentalMessage = L10n.TextContent("Graphics Kernel APIs are experimental.", null, null, null);
            public static readonly GUIContent graphicsKernelExperimentalEditorMessage = L10n.TextContent("Graphics Kernel APIs are experimental and will only take effect in builds. The editor API remains unchanged.", null, null, null);
            public static readonly GUIContent glesWithEntitiesGraphicsDeprecationMessage = L10n.TextContent("Support for OpenGL ES for Entities Graphics is deprecated, and will be removed in a future version of Entities Graphics.", null, null, null);
            public static readonly string changeColorSpaceString = L10n.Tr("Changing the color space may take a significant amount of time.", null);
            public static readonly string globalPlayerSettingsInfo =
                L10n.Tr("Editing these global player settings will not affect the current state of the project, because the active build profile is using its own customized player settings. Edit the build profile to change them.", null);
            public static readonly string globalPlayerSettingsInfoButton = L10n.Tr("Edit Build Profile", null);
        }

        class SettingsContent
        {
            public static readonly GUIContent cursorHotspot = L10n.TextContent("Cursor Hotspot", null, null, null);
            public static readonly GUIContent defaultCursor = L10n.TextContent("Default Cursor", null, null, null);
            public static readonly GUIContent vertexChannelCompressionMask = L10n.TextContent("Vertex Compression*", "Select which vertex channels should be compressed. Compression can save memory and bandwidth, but precision will be lower.", null, null);

            public static readonly GUIContent resolutionPresentationTitle = L10n.TextContent("Resolution and Presentation", null, null, null);
            public static readonly GUIContent resolutionTitle = L10n.TextContent("Resolution", null, null, null);
            public static readonly GUIContent orientationTitle = L10n.TextContent("Orientation", null, null, null);
            public static readonly GUIContent allowedOrientationTitle = L10n.TextContent("Allowed Orientations for Auto Rotation", null, null, null);
            public static readonly GUIContent multitaskingSupportTitle = L10n.TextContent("Multitasking Support", null, null, null);
            public static readonly GUIContent statusBarTitle = L10n.TextContent("Status Bar", null, null, null);
            public static readonly GUIContent standalonePlayerOptionsTitle = L10n.TextContent("Standalone Player Options", null, null, null);
            public static readonly GUIContent debuggingCrashReportingTitle = L10n.TextContent("Debugging and crash reporting", null, null, null);
            public static readonly GUIContent crashReportingTitle = L10n.TextContent("Crash Reporting", null, null, null);
            public static readonly GUIContent otherSettingsTitle = L10n.TextContent("Other Settings", null, null, null);
            public static readonly GUIContent renderingTitle = L10n.TextContent("Rendering", null, null, null);
            public static readonly GUIContent vulkanSettingsTitle = L10n.TextContent("Vulkan Settings", null, null, null);
            public static readonly GUIContent d3d12SettingsTitle = L10n.TextContent("D3D12 Settings", null, null, null);

            public static readonly GUIContent webGPUSettingsTitle = L10n.TextContent("WebGPU Settings", null, null, null);
            public static readonly GUIContent identificationTitle = L10n.TextContent("Identification", null, null, null);
            public static readonly GUIContent configurationTitle = L10n.TextContent("Configuration", null, null, null);
            public static readonly GUIContent optimizationTitle = L10n.TextContent("Optimization", null, null, null);
            public static readonly GUIContent loggingTitle = L10n.TextContent("Stack Trace*", null, null, null);
            public static readonly GUIContent legacyTitle = L10n.TextContent("Legacy", null, null, null);
            public static readonly GUIContent publishingSettingsTitle = L10n.TextContent("Publishing Settings", null, null, null);
            public static readonly GUIContent captureLogsTitle = L10n.TextContent("Capture Logs", null, null, null);

            public static readonly GUIContent usePlayerLog = L10n.TextContent("Use Player Log", null, null, null);
            public static readonly GUIContent resizableWindow = L10n.TextContent("Resizable Window", null, null, null);
            public static readonly GUIContent forceSingleInstance = L10n.TextContent("Force Single Instance", null, null, null);

            public static readonly GUIContent shaderSectionTitle = L10n.TextContent("Shader Settings", null, null, null);
            public static readonly GUIContent shaderVariantLoadingTitle = L10n.TextContent("Shader Variant Loading Settings", null, null, null);
            public static readonly GUIContent defaultShaderChunkSize = L10n.TextContent("Default chunk size (MB)*", "Use this setting to control how much memory is used when loading shader variants.", null, null);
            public static readonly GUIContent defaultShaderChunkCount = L10n.TextContent("Default chunk count*", "Use this setting to control how much memory is used when loading shader variants.", null, null);
            public static readonly GUIContent platformShaderChunkSize = L10n.TextContent("Chunk size (MB)", "Use this setting to control how much memory is used when loading shader variants.", null, null);
            public static readonly GUIContent platformShaderChunkCount = L10n.TextContent("Chunk count", "Use this setting to control how much memory is used when loading shader variants.", null, null);

            public static readonly GUIContent bakeCollisionMeshes = L10n.TextContent("Prebake Collision Meshes*", "Bake collision data into the meshes on build time", null, null);
            public static readonly GUIContent dedicatedServerOptimizations = L10n.TextContent("Enable Dedicated Server optimizations", "Performs additional optimizations on Dedicated Server builds.", null, null);
            public static readonly GUIContent keepLoadedShadersAlive = L10n.TextContent("Keep Loaded Shaders Alive*", "Prevents shaders from being unloaded", null, null);
            public static readonly GUIContent preloadedAssets = L10n.TextContent("Preloaded Assets*", "Assets to load at start up in the player and kept alive until the player terminates", null, null);
            public static readonly GUIContent stripEngineCode = L10n.TextContent("Strip Engine Code*", "Strip Unused Engine Code - Note that byte code stripping of managed assemblies is always enabled for the IL2CPP scripting backend.", null, null);
            public static readonly GUIContent iPhoneScriptCallOptimization = L10n.TextContent("Script Call Optimization*", null, null, null);
            public static readonly GUIContent enableInternalProfiler = L10n.TextContent("Enable Internal Profiler* (Deprecated)", "Internal profiler counters should be accessed by scripts using UnityEngine.Profiling::Profiler API.", null, null);
            public static readonly GUIContent stripUnusedMeshComponents = L10n.TextContent("Optimize Mesh Data*", "Remove unused mesh components", null, null);
            public static readonly GUIContent strictShaderVariantMatching = L10n.TextContent("Strict shader variant matching*", "When enabled, if a shader variant is missing, Unity uses the error shader and displays an error in the Console.", null, null);
            public static readonly GUIContent warnAboutOutOfDateShaders = L10n.TextContent("Warn about out-of-date shaders*", "Display a warning in the Console when Unity loads a shader built with a different major or minor Unity version.", null, null);
            public static readonly GUIContent mipStripping = L10n.TextContent("Texture Mipmap Stripping*", "Remove unused texture mipmap levels from package builds, reducing package size on disk. Limits the texture quality settings to the highest mipmap level that was included during the build.", null, null);
            public static readonly GUIContent enableFrameTimingStats = L10n.TextContent("Frame Timing Stats", "Enable gathering of CPU/GPU frame timing statistics.", null, null);
            public static readonly GUIContent enableOpenGLProfilerGPURecorders = L10n.TextContent("OpenGL: Profiler GPU Recorders", "Enable Profiler Recorders when rendering with OpenGL. Always enabled with other rendering APIs. Optional on OpenGL due to potential incompatibility with Frame Timing Stats and the GPU Profiler.", null, null);
            public static readonly GUIContent defaultScreenWidth = L10n.TextContent("Default Screen Width", null, null, null);
            public static readonly GUIContent defaultScreenHeight = L10n.TextContent("Default Screen Height", null, null, null);
            public static readonly GUIContent macRetinaSupport = L10n.TextContent("Mac Retina Support", null, null, null);
            public static readonly GUIContent runInBackground = L10n.TextContent("Run In Background*", null, null, null);
            public static readonly GUIContent callOnDisableOnAssetBundleUnload = L10n.TextContent("Call OnDisable On AssetBundle Unload", "Call OnDisable on MonoBehaviours and ScriptableObjects when unloading AssetBundles", null, null);
            public static readonly GUIContent defaultIsNativeResolution = L10n.TextContent("Default Is Native Resolution", null, null, null);
            public static readonly GUIContent defaultScreenOrientation = L10n.TextContent("Default Orientation*", "The orientation the application starts in.\n\nAndroid: On devices with large screens, such as tablets and unfolded foldables, Android can ignore a fixed orientation and letterbox the application instead of rotating the screen. Use Auto Rotation to support these devices.", null, null);
            public static readonly GUIContent allowedAutoRotateToPortrait = L10n.TextContent("Portrait", null, null, null);
            public static readonly GUIContent allowedAutoRotateToPortraitUpsideDown = L10n.TextContent("Portrait Upside Down", null, null, null);
            public static readonly GUIContent allowedAutoRotateToLandscapeRight = L10n.TextContent("Landscape Right", null, null, null);
            public static readonly GUIContent allowedAutoRotateToLandscapeLeft = L10n.TextContent("Landscape Left", null, null, null);
            public static readonly GUIContent UIRequiresFullScreen = L10n.TextContent("Requires Fullscreen", null, null, null);
            public static readonly GUIContent iOSMinimumWindowWidth = L10n.TextContent("Minimum Window Width", "The minimum width in points to which the window can be resized on iPad. Set to 0 for no restriction.", null, null);
            public static readonly GUIContent iOSMinimumWindowHeight = L10n.TextContent("Minimum Window Height", "The minimum height in points to which the window can be resized on iPad. Set to 0 for no restriction.", null, null);
            public static readonly GUIContent UIStatusBarHidden = L10n.TextContent("Status Bar Hidden", null, null, null);
            public static readonly GUIContent UIStatusBarStyle = L10n.TextContent("Status Bar Style", null, null, null);
            public static readonly GUIContent fullscreenMode = L10n.TextContent("Fullscreen Mode ", " Not all platforms support all modes", null, null);
            public static readonly GUIContent exclusiveFullscreen = L10n.TextContent("Exclusive Fullscreen", null, null, null);
            public static readonly GUIContent fullscreenWindow = L10n.TextContent("Fullscreen Window", null, null, null);
            public static readonly GUIContent maximizedWindow = L10n.TextContent("Maximized Window", null, null, null);
            public static readonly GUIContent displayResolutionDialogEnabledLabel = L10n.TextContent("Enabled (Deprecated)", null, null, null);
            public static readonly GUIContent displayResolutionDialogHiddenLabel = L10n.TextContent("Hidden by Default (Deprecated)", null, null, null);
            public static readonly GUIContent visibleInBackground = L10n.TextContent("Visible In Background", null, null, null);
            public static readonly GUIContent allowFullscreenSwitch = L10n.TextContent("Allow Fullscreen Switch*", null, null, null);
            public static readonly GUIContent useFlipModelSwapChain = L10n.TextContent("Use DXGI flip model swapchain for D3D11", "Disable this option to fallback to Windows 7-style BitBlt model. Using flip model (leaving this option enabled) ensures the best performance. This setting affects only D3D11 graphics API.", null, null);
            public static readonly GUIContent use32BitDisplayBuffer = L10n.TextContent("Use 32-bit Display Buffer*", "If set Display Buffer will be created to hold 32-bit color values. Use it only if you see banding, as it has performance implications.", null, null);
            public static readonly GUIContent disableDepthAndStencilBuffers = L10n.TextContent("Disable Depth and Stencil*", null, null, null);
            public static readonly GUIContent preserveFramebufferAlpha = L10n.TextContent("Render Over Native UI*", "Enable this option ONLY if you want Unity to render on top of the native Android or iOS UI.", null, null);
            public static readonly GUIContent logObjCUncaughtExceptions = L10n.TextContent("Log Obj-C Uncaught Exceptions*", null, null, null);
            public static readonly GUIContent enableCrashReportAPI = L10n.TextContent("Enable CrashReport API*", null, null, null);
            public static readonly GUIContent activeColorSpace = L10n.TextContent("Color Space*", null, null, null);
            public static readonly GUIContent unsupportedMSAAFallback = L10n.TextContent("MSAA Fallback", null, null, null);
            public static readonly GUIContent colorGamut = L10n.TextContent("Color Gamut*", null, null, null);
            public static readonly GUIContent colorGamutForMac = L10n.TextContent("Color Gamut For Mac*", null, null, null);
            public static readonly GUIContent metalForceHardShadows = L10n.TextContent("Force hard shadows on Metal*", null, null, null);
            public static readonly GUIContent metalAPIValidation = L10n.TextContent("Metal API Validation*", "When enabled, additional binding state validation is applied.", null, null);
            public static readonly GUIContent metalFramebufferOnly = L10n.TextContent("Metal Write-Only Backbuffer*", "Set framebufferOnly flag on backbuffer. This prevents readback from backbuffer but enables some driver optimizations.", null, null);
            public static readonly GUIContent metalUseMetalDisplayLink = L10n.TextContent("Use MetalDisplayLink*", "CAMetalDisplayLink provides smoother frame pacing and decreases stuttering. It also makes Time.deltaTime more stable and deterministic.", null, null);
            public static readonly GUIContent framebufferDepthMemorylessMode = L10n.TextContent("Memoryless Depth*", "Memoryless mode of framebuffer depth", null, null);
            public static readonly GUIContent vulkanEnableSetSRGBWrite = L10n.TextContent("SRGB Write Mode*", "If set, enables Graphics.SetSRGBWrite() for toggling sRGB write mode during the frame but may decrease performance especially on tiled GPUs.", null, null);
            public static readonly GUIContent vulkanNumSwapchainBuffers = L10n.TextContent("Number of swapchain buffers*", null, null, null);
            public static readonly GUIContent vulkanEnableLateAcquireNextImage = L10n.TextContent("Get swapchain image late as possible*", "If set, renders to a staging image to delay acquiring the swapchain buffer.", null, null);
            public static readonly GUIContent vulkanEnableCommandBufferRecycling = L10n.TextContent("Recycle command buffers*", "When enabled, command buffers are recycled after they have been executed as opposed to being freed.", null, null);
            public static readonly GUIContent d3d12CollectStateObjectDatabase = L10n.TextContent("Collect State Object Database (SODB)", "Collects an SODB during Graphics State Collection tracing, for ahead-of-time PSO precompilation on supported storefronts. Collected in the Editor and in Development Builds.", null, null);
            public static readonly GUIContent d3d12FilterLists = L10n.TextContent("Device Filtering Asset", "This asset defines one or more device filter lists that may allow or disallow the use of the D3D12 API on a given device or a set a preferred graphics mode for devices that match a given filter.", null, null);
            public static readonly GUIContent webGPUFilterLists = L10n.TextContent("Device Filtering Asset", "This asset defines one or more device filter lists that may allow or disallow the use of the WebGPU API on a given device or a set a preferred graphics mode for devices that match a given filter.", null, null);
            public static readonly GUIContent mTRendering = L10n.TextContent("Multithreaded Rendering*", null, null, null);
            public static readonly GUIContent staticBatching = L10n.TextContent("Static Batching", null, null, null);
            public static readonly GUIContent dynamicBatching = L10n.TextContent("Dynamic Batching", "Toggle Dynamic Batching. Note: Sprites are always dynamically batched.", null, null);
            public static readonly GUIContent warningDynamicBatching = L10n.TextContent("Dynamic Batching has been removed due to limited performance benefits on modern hardware. This option no longer has any effect. Use GPU Instancing instead.", null, null, null);
            public static readonly GUIContent spriteBatchingVertexThreshold = L10n.TextContent("Sprite Batching Threshold", "Maximum vertex threshold of a sprite to be batched. Any sprite with vertex count above this value is not batched.", null, null);
            public static readonly GUIContent spriteBatchingMaxVertexCount = L10n.TextContent("Sprite Batching Max Vertex Count", "Maximum vertex count per batch.", null, null);
            public static readonly GUIContent graphicsJobsNonExperimental = L10n.TextContent("Graphics Jobs", null, null, null);
            public static readonly GUIContent graphicsJobsExperimental = L10n.TextContent("Graphics Jobs (Experimental)", null, null, null);
            public static readonly GUIContent graphicsJobsMode = L10n.TextContent("Graphics Jobs Mode", null, null, null);
            public static readonly GUIContent graphicsJobsSyncAfterKick = L10n.TextContent("Sync after kick (fallback)", "This prevents graphics jobs from running in parallel to the render thread. Enable this if you see artifacts with graphics jobs.", null, null);
            public static readonly GUIContent appleDeveloperTeamID = L10n.TextContent("iOS Developer Team ID", "Developers can retrieve their Team ID by visiting the Apple Developer site under Account > Membership.", null, null);
            public static readonly GUIContent gcIncremental = L10n.TextContent("Use incremental GC*", "With incremental Garbage Collection, the Garbage Collector will try to time-slice the collection task into multiple steps, to avoid long GC times preventing content from running smoothly.", null, null);
            public static readonly GUIContent accelerometerFrequency = L10n.TextContent("Accelerometer Frequency*", null, null, null);
            public static readonly GUIContent cameraUsageDescription = L10n.TextContent("Camera Usage Description*", "String shown to the user when requesting permission to use the device camera. Written to the NSCameraUsageDescription field in Xcode project's info.plist file", null, null);
            public static readonly GUIContent locationUsageDescription = L10n.TextContent("Location Usage Description*", "String shown to the user when requesting permission to access the device location. Written to the NSLocationWhenInUseUsageDescription field in Xcode project's info.plist file.", null, null);
            public static readonly GUIContent microphoneUsageDescription = L10n.TextContent("Microphone Usage Description*", "String shown to the user when requesting to use the device microphone. Written to the NSMicrophoneUsageDescription field in Xcode project's info.plist file", null, null);
            public static readonly GUIContent muteOtherAudioSources = L10n.TextContent("Mute Other Audio Sources*", null, null, null);
            public static readonly GUIContent prepareIOSForRecording = L10n.TextContent("Prepare iOS for Recording", null, null, null);
            public static readonly GUIContent forceIOSSpeakersWhenRecording = L10n.TextContent("Force iOS Speakers when Recording", null, null, null);
            public static readonly GUIContent adjustIOSFPSUsingThermalState = L10n.TextContent("Adjust iOS FPS based on thermal state", "When the device overheats, iOS enters Serious and then Critical thermal states. In Critical state, iOS reduces system-wide performance to lower device temperature. If this setting is enabled Unity proactively lowers the frame rate in Serious and Critical thermal states, helping prevent the device from becoming too hot, improving responsiveness under overheating conditions, and reducing the likelihood of GPU timeouts or rendering freezes.", null, null);
            public static readonly GUIContent thermalStateSeriousIOSFPS = L10n.TextContent("Serious Thermal State FPS", "When the device enters Serious Thermal State Unity will lower the frame rate to this value.", null, null);
            public static readonly GUIContent thermalStateCriticalIOSFPS = L10n.TextContent("Critical Thermal State FPS", "When the device enters Critical Thermal State Unity will lower the frame rate to this value.", null, null);
            public static readonly GUIContent UIRequiresPersistentWiFi = L10n.TextContent("Requires Persistent WiFi*", null, null, null);
            public static readonly GUIContent insecureHttpOption = L10n.TextContent("Allow downloads over HTTP*", "", null, null);
            public static readonly GUIContent autoGraphicsAPI = L10n.TextContent("Auto Graphics API", null, null, null);
            public static readonly GUIContent autoGraphicsAPIForWindows = L10n.TextContent("Auto Graphics API for Windows", null, null, null);
            public static readonly GUIContent autoGraphicsAPIForMac = L10n.TextContent("Auto Graphics API for Mac", null, null, null);
            public static readonly GUIContent autoGraphicsAPIForLinux = L10n.TextContent("Auto Graphics API for Linux", null, null, null);

            public static readonly GUIContent iOSURLSchemes = L10n.TextContent("Supported URL schemes*", null, null, null);
            public static readonly GUIContent useGLES30Shaders = L10n.TextContent("Use OpenGL ES 3.0 shaders", null, null, null);
            public static readonly GUIContent requireAEP = L10n.TextContent("Require ES3.1+AEP", null, null, null);
            public static readonly GUIContent require32 = L10n.TextContent("Require ES3.2", null, null, null);
            public static readonly GUIContent skinOnGPU = L10n.TextContent("GPU Skinning*", "Calculate mesh skinning and blend shapes on the GPU via shaders", null, null);
            public static readonly GUIContent scriptingDefineSymbols = L10n.TextContent("Scripting Define Symbols", "Preprocessor defines passed to the C# script compiler.", null, null);
            public static readonly GUIContent additionalCompilerArguments = L10n.TextContent("Additional Compiler Arguments", "Additional arguments passed to the C# script compiler.", null, null);
            public static readonly GUIContent scriptingDefineSymbolsCopyDefines = L10n.TextContent("Copy Defines", "Copy applied defines", null, null);
            public static readonly GUIContent suppressCommonWarnings = L10n.TextContent("Suppress Common Warnings", "Suppresses C# warnings CS0169, CS0649, and CS0282.", null, null);
            public static readonly GUIContent scriptingBackend = L10n.TextContent("Scripting Backend", null, null, null);
            public static readonly GUIContent managedStrippingLevel = L10n.TextContent("Managed Stripping Level", "If scripting backend is IL2CPP, managed stripping can't be disabled.", null, null);
            public static readonly GUIContent managedCodeVariant = L10n.TextContent("Managed Code Variant", "Defines how C# code in the project is compiled when exporting a build. Each variant level is inclusive of the next level: for instance, the Debug variant has Unity checks enabled, whereas the Checked variant has Instrumented code paths enabled.", null, null);
            public static readonly GUIContent il2cppCompilerConfiguration = L10n.TextContent("C++ Compiler Configuration", "The C++ compiler configuration used when compiling IL2CPP generated code.", null, null);
            public static readonly GUIContent il2cppCodeGeneration = L10n.TextContent("IL2CPP Code Generation", "Determines whether IL2CPP should generate code optimized for runtime performance or build size/iteration.", null, null);
            public static readonly GUIContent[] il2cppCodeGenerationNames =  new GUIContent[] { L10n.TextContent("Optimize for runtime speed", null, null, null), L10n.TextContent("Optimize for code size and build time", null, null, null) };
            public static readonly GUIContent invariantGlobalization = L10n.TextContent("Invariant Globalization", "Reduces build size by removing culture data. Culture-sensitive formatting, comparison and casing behave like the invariant culture.", null, null);
            public static readonly GUIContent managedStackTraceInformation = L10n.TextContent("Managed Stack Trace Information", "Which information to include in managed stack traces. Including file names and line numbers adds debug information to the build, which increases its size.", null, null);
            public static readonly GUIContent il2CppLTOMode = L10n.TextContent("IL2CPP LTO Mode", "Link Time Optimization mode. Full LTO produces smaller and faster code but takes longer to link. Thin LTO is faster to link with nearly equivalent optimization.", null, null);
            public static readonly GUIContent il2CppLTOModeDisabled = L10n.TextContent("IL2CPP LTO Mode", "LTO is only applied in Master builds. Switch the C++ Compiler Configuration to Master to enable LTO.", null, null);
            public static readonly GUIContent[] il2CppLTOModeOptions = SettingsContentNonSearchable.il2CppLTOModeOptions;
            public static readonly GUIContent[] il2CppLTOModeNoneOption = SettingsContentNonSearchable.il2CppLTOModeNoneOption;
            public static readonly GUIContent scriptingIL2CPP = L10n.TextContent("IL2CPP", null, null, null);
            public static readonly GUIContent scriptingCoreCLR = L10n.TextContent("CoreCLR", null, null, null);
            public static readonly GUIContent apiCompatibilityLevel = L10n.TextContent("Api Compatibility Level*", null, null, null);
            public static readonly GUIContent apiCompatibilityLevel_NET_4_6 = L10n.TextContent(".NET 4.x", null, null, null);
            public static readonly GUIContent apiCompatibilityLevel_NET_Standard_2_0 = L10n.TextContent(".NET Standard 2.0", null, null, null);
            public static readonly GUIContent apiCompatibilityLevel_NET_FW_Unity = L10n.TextContent(".NET Framework", null, null, null);
            public static readonly GUIContent apiCompatibilityLevel_NET_Standard = L10n.TextContent(".NET Standard 2.1", null, null, null);
            public static readonly GUIContent apiCompatibilityLevel_NET = L10n.TextContent(".NET", null, null, null);
            public static readonly GUIContent editorAssembliesCompatibilityLevel = L10n.TextContent("Editor Assemblies Compatibility Level*", null, null, null);
            public static readonly GUIContent editorAssembliesCompatibilityLevel_Default = L10n.TextContent("Default (.NET Framework)", null, null, null);
            public static readonly GUIContent editorAssembliesCompatibilityLevel_NET_Framework = L10n.TextContent(".NET Framework", null, null, null);
            public static readonly GUIContent editorAssembliesCompatibilityLevel_NET_Standard = L10n.TextContent(".NET Standard", null, null, null);
            public static readonly GUIContent editorAssembliesCompatibilityLevel_NET = L10n.TextContent(".NET", null, null, null);
            public static readonly GUIContent scriptCompilationTitle = L10n.TextContent("Script Compilation", null, null, null);
            public static readonly GUIContent useDeterministicCompilation = L10n.TextContent("Use Deterministic Compilation", "Compile with -deterministic compilation flag", null, null);
            public static readonly GUIContent activeInputHandling = L10n.TextContent("Active Input Handling*", null, null, null);
            public static readonly GUIContent[] activeInputHandlingOptions = new GUIContent[] { L10n.TextContent("Input Manager (Old)", null, null, null), L10n.TextContent("Input System Package (New)", null, null, null), SettingsContentNonSearchable.activeInputHandlingBoth };
            public static readonly GUIContent normalMapEncodingLabel = L10n.TextContent("Normal Map Encoding", null, null, null);
            public static readonly GUIContent[] normalMapEncodingNames = { SettingsContentNonSearchable.normalMapEncodingXYZ, L10n.TextContent("DXT5nm-style", null, null, null) };
            public static readonly GUIContent lightmapEncodingLabel = L10n.TextContent("Lightmap Encoding", "Affects the encoding scheme and compression format of the lightmaps.", null, null);
            public static readonly GUIContent[] lightmapEncodingNames = SettingsContentNonSearchable.lightmapEncodingNames;
            public static readonly GUIContent hdrCubemapEncodingLabel = L10n.TextContent("HDR Cubemap Encoding", "Determines which encoding scheme Unity uses to encode HDR cubemaps.", null, null);
            public static readonly GUIContent[] hdrCubemapEncodingNames = SettingsContentNonSearchable.hdrCubemapEncodingNames;
            public static readonly GUIContent lightmapStreamingEnabled = L10n.TextContent("Lightmap Streaming", "Only load larger lightmap mipmap levels as needed to render the current game cameras. Requires texture mipmap streaming to be enabled in quality settings. This value is applied to the light map textures as they are generated.", null, null);
            public static readonly GUIContent lightmapStreamingPriority = L10n.TextContent("Streaming Priority", "Lightmap mipmap streaming priority when there's contention for resources. Positive numbers represent higher priority. Valid range is -128 to 127. This value is applied to the light map textures as they are generated.", null, null);
            public static readonly GUIContent legacyClampBlendShapeWeights = L10n.TextContent("Clamp BlendShapes (Deprecated)*", "If set, the range of BlendShape weights in SkinnedMeshRenderers will be clamped.", null, null);
            public static readonly GUIContent virtualTexturingSupportEnabled = L10n.TextContent("Virtual Texturing (Experimental)*", "Enable Virtual Texturing. This feature is experimental and not ready for production use. Changing this value requires an Editor restart.", null, null);
            public static readonly GUIContent shaderPrecisionModel = L10n.TextContent("Shader Precision Model*", "Controls the default sampler precision and the definition of HLSL half.", null, null);
            public static readonly GUIContent[] shaderPrecisionModelOptions = SettingsContentNonSearchable.shaderPrecisionModelOptions;
            public static readonly GUIContent stereo360CaptureCheckbox = L10n.TextContent("360 Stereo Capture*", null, null, null);
            public static readonly GUIContent forceSRGBBlit = L10n.TextContent("Force SRGB blit", "Force SRGB blit for Linear color space.", null, null);
            public static readonly GUIContent loadStoreDebugModeCheckbox = L10n.TextContent("Load/Store Action Debug Mode", "Initializes Framebuffer such that errors in the load/store actions will be visually apparent. (Removed in Release Builds)", null, null);
            public static readonly GUIContent allowHDRDisplay = L10n.TextContent("Allow HDR Display Output*", "Enable the use of HDR displays and include all the resources required for them to function correctly.", null, null);
            public static readonly GUIContent useHDRDisplay = L10n.TextContent("Use HDR Display Output*", "Checks if the main display supports HDR and if it does, switches to HDR output at the start of the application.", null, null);
            public static readonly GUIContent captureStartupLogs = L10n.TextContent("Capture Startup Logs", "Capture startup logs for later processing.", null, null);
            public static readonly string undoChangedBatchingString                 = L10n.Tr("Changed Batching Settings", null);
            public static readonly string undoChangedGraphicsAPIString              = L10n.Tr("Changed Graphics API Settings", null);
            public static readonly string undoChangedScriptingDefineString          = L10n.Tr("Changed Scripting Define Settings", null);
            public static readonly string undoChangedGraphicsJobsString             = L10n.Tr("Changed Graphics Jobs Setting", null);
            public static readonly string undoChangedGraphicsJobModeString          = L10n.Tr("Changed Graphics Job Mode Setting", null);
            public static readonly string undoChangedPlatformShaderChunkSizeString  = L10n.Tr("Changed Shader Chunk Size Platform Setting", null);
            public static readonly string undoChangedPlatformShaderChunkCountString = L10n.Tr("Changed Shader Chunk Count Platform Setting", null);
            public static readonly string undoChangedDefaultShaderChunkSizeString   = L10n.Tr("Changed Shader Chunk Size Default Setting", null);
            public static readonly string undoChangedDefaultShaderChunkCountString  = L10n.Tr("Changed Shader Chunk Count Default Setting", null);
            public static readonly string undoChangedShaderChunkOverrideString      = L10n.Tr("Changed Shader Chunk Override Setting", null);

        }

        internal class RecompileReason
        {
            public static readonly string scriptingDefineSymbolsModified             = L10n.Tr("Scripting define symbols setting modified", null);
            public static readonly string suppressCommonWarningsModified             = L10n.Tr("Suppress common warnings setting modified", null);
            public static readonly string apiCompatibilityLevelModified              = L10n.Tr("API Compatibility level modified", null);
            public static readonly string editorAssembliesCompatibilityLevelModified = L10n.Tr("Editor Assemblies Compatibility level modified", null);
            public static readonly string useDeterministicCompilationModified        = L10n.Tr("Use deterministic compilation modified", null);
            public static readonly string additionalCompilerArgumentsModified        = L10n.Tr("Additional compiler arguments modified", null);
            public static readonly string activeBuildTargetGroupModified             = L10n.Tr("Active build target group modified", null);

            public static readonly string presetChanged = L10n.Tr("Preset changed", null);
        }

        PlayerSettingsSplashScreenEditor m_SplashScreenEditor;
        PlayerSettingsSplashScreenEditor splashScreenEditor
        {
            get
            {
                if (m_SplashScreenEditor == null)
                    m_SplashScreenEditor = new PlayerSettingsSplashScreenEditor(this);
                return m_SplashScreenEditor;
            }
        }

        PlayerSettingsIconsEditor m_IconsEditor;
        internal PlayerSettingsIconsEditor iconsEditor
        {
            get
            {
                if (m_IconsEditor == null)
                    m_IconsEditor = new PlayerSettingsIconsEditor(this);
                return m_IconsEditor;
            }
        }

        private static readonly MeshDeformation[] m_MeshDeformations = { MeshDeformation.CPU, MeshDeformation.GPU, MeshDeformation.GPUBatched };

        internal static void SyncEditors(BuildTarget target)
        {
            foreach(var editor in s_activeEditors)
                editor.OnSyncEditor(target);
        }

        // Section and tab selection state

        // Keep in sync with Tests/EditModeAndPlayModeTests/PlayerSettings/Assets/Editor/PlayerSettingsApplicationIdentifierTests.cs.
        SavedInt m_SelectedSection = new SavedInt("PlayerSettings.ShownSection", -1);

        BuildPlatform[] validPlatforms;
        NamedBuildTarget lastNamedBuildTarget;

        // il2cpp
        SerializedProperty m_StripEngineCode;

        // macOS
        SerializedProperty m_ApplicationBundleVersion;

        // vulkan
        SerializedProperty m_VulkanNumSwapchainBuffers;
        SerializedProperty m_VulkanEnableLateAcquireNextImage;
        SerializedProperty m_VulkanEnableCommandBufferRecycling;
        SerializedProperty m_VulkanEnableSetSRGBWrite;

        // D3D12
        SerializedProperty m_D3D12CollectStateObjectDatabase;
        SerializedProperty m_D3D12FilterListsAsset;

        // WebGPU
        SerializedProperty m_WebGPUFilterListAsset;

        // iOS, tvOS
#pragma warning disable 169
        SerializedProperty m_IPhoneApplicationDisplayName;

        SerializedProperty m_CameraUsageDescription;
        SerializedProperty m_LocationUsageDescription;
        SerializedProperty m_MicrophoneUsageDescription;

        SerializedProperty m_IPhoneScriptCallOptimization;

        SerializedProperty m_DefaultScreenOrientation;
        SerializedProperty m_AllowedAutoRotateToPortrait;
        SerializedProperty m_AllowedAutoRotateToPortraitUpsideDown;
        SerializedProperty m_AllowedAutoRotateToLandscapeRight;
        SerializedProperty m_AllowedAutoRotateToLandscapeLeft;
        SerializedProperty m_Use32BitDisplayBuffer;
        SerializedProperty m_PreserveFramebufferAlpha;
        SerializedProperty m_DisableDepthAndStencilBuffers;

        SerializedProperty m_AndroidProfiler;

        SerializedProperty m_UIRequiresPersistentWiFi;
        SerializedProperty m_UIStatusBarHidden;
        SerializedProperty m_UIRequiresFullScreen;
        SerializedProperty m_IOSMinimumWindowWidth;
        SerializedProperty m_IOSMinimumWindowHeight;
        SerializedProperty m_UIStatusBarStyle;

        SerializedProperty m_InsecureHttpOption;
        SerializedProperty m_SubmitAnalytics;

        SerializedProperty m_IOSURLSchemes;

        SerializedProperty m_AccelerometerFrequency;
        SerializedProperty m_MuteOtherAudioSources;
        SerializedProperty m_PrepareIOSForRecording;
        SerializedProperty m_ForceIOSSpeakersWhenRecording;
        SerializedProperty m_AdjustIOSFPSUsingThermalState;
        SerializedProperty m_SeriousThermalStateIOSFPS;
        SerializedProperty m_CriticalThermalStateIOSFPS;

        SerializedProperty m_LogObjCUncaughtExceptions;
        SerializedProperty m_EnableCrashReportAPI;

        SerializedProperty m_SuppressCommonWarnings;
        SerializedProperty m_GCIncremental;

        SerializedProperty m_OverrideDefaultApplicationIdentifier;
        SerializedProperty m_ApplicationIdentifier;

        // General
        SerializedProperty m_CompanyName;
        SerializedProperty m_ProductName;

        // Cursor
        SerializedProperty m_DefaultCursor;
        SerializedProperty m_CursorHotspot;

        // Screen
        SerializedProperty m_DefaultScreenWidth;
        SerializedProperty m_DefaultScreenHeight;

        SerializedProperty m_ActiveColorSpace;
        SerializedProperty m_UnsupportedMSAAFallback;
        SerializedProperty m_StripUnusedMeshComponents;
        SerializedProperty m_StrictShaderVariantMatching;
        SerializedProperty m_WarnAboutOutOfDateShaders;
        SerializedProperty m_MipStripping;
        SerializedProperty m_VertexChannelCompressionMask;
        SerializedProperty m_MetalAPIValidation;
        SerializedProperty m_MetalFramebufferOnly;
        SerializedProperty m_MetalUseMetalDisplayLink;
        SerializedProperty m_MetalForceHardShadows;
        SerializedProperty m_FramebufferDepthMemorylessMode;

        SerializedProperty m_DefaultIsNativeResolution;
        SerializedProperty m_MacRetinaSupport;

        SerializedProperty m_UsePlayerLog;
        SerializedProperty m_CaptureStartupLogs;
        SerializedProperty m_KeepLoadedShadersAlive;
        SerializedProperty m_PreloadedAssets;
        SerializedProperty m_BakeCollisionMeshes;
        SerializedProperty m_DedicatedServerOptimizations;
        SerializedProperty m_ResizableWindow;
        SerializedProperty m_FullscreenMode;
        SerializedProperty m_VisibleInBackground;
        SerializedProperty m_AllowFullscreenSwitch;
        SerializedProperty m_ForceSingleInstance;
        SerializedProperty m_UseFlipModelSwapchain;

        SerializedProperty m_RunInBackground;
        SerializedProperty m_CallOnDisableOnAssetBundleUnload;

        SerializedProperty m_SkinOnGPU;
        SerializedProperty m_MeshDeformation;

        SerializedProperty m_EnableLoadStoreDebugMode;

        // DO NOT REMOVE: required by useGLES30Shaders during GLES30 deprecation
        SerializedProperty m_RequireES31;
        // OpenGL ES 3.1+ - m_RequireES31 removed. Android minspec raised to 3.1 (GDRIV-4724)
        SerializedProperty m_RequireES31AEP;
        SerializedProperty m_RequireES32;

        SerializedProperty m_LightmapEncodingQuality;
        SerializedProperty m_HDRCubemapEncodingQuality;
        SerializedProperty m_LightmapStreamingEnabled;
        SerializedProperty m_LightmapStreamingPriority;

        SerializedProperty m_EnableOpenGLProfilerGPURecorders;

        SerializedProperty m_EnableFrameTimingStats;

        SerializedProperty m_AllowHDRDisplaySupport;
        SerializedProperty m_UseHDRDisplay;
        SerializedProperty m_HDRBitDepth;

        // WebGPU
        SerializedProperty m_WebGPUSupportEnabled;

        // Legacy
        SerializedProperty m_LegacyClampBlendShapeWeights;
        SerializedProperty m_Enable360StereoCapture;

        SerializedProperty m_VirtualTexturingSupportEnabled;
        SerializedProperty m_ShaderPrecisionModel;

        // Scripting
        SerializedProperty m_UseDeterministicCompilation;
        SerializedProperty m_ScriptingBackend;
        SerializedProperty m_APICompatibilityLevel;
        SerializedProperty m_DefaultAPICompatibilityLevel;
        SerializedProperty m_EditorAssembliesCompatibilityLevel;
        SerializedProperty m_Il2CppCompilerConfiguration;
        SerializedProperty m_Il2CppCodeGeneration;
        SerializedProperty m_InvariantGlobalization;
        SerializedProperty m_ManagedStackTraceInformation;
        SerializedProperty m_Il2CppLTOMode;
        SerializedProperty m_ScriptingDefines;
        SerializedProperty m_AdditionalCompilerArguments;
        SerializedProperty m_StackTraceTypes;
        SerializedProperty m_ManagedStrippingLevel;
        SerializedProperty m_ManagedCodeVariant;
        SerializedProperty m_ActiveInputHandler;

        SerializedProperty m_SpriteBatchVertexThreshold;
        SerializedProperty m_SpriteBatchMaxVertexCount;


        // Embedded Linux specific
        SerializedProperty m_ForceSRGBBlit;

        // Localization Cache
        string m_LocalizedTargetName;

        // reorderable lists of graphics devices, per platform
        Dictionary<BuildTarget, ReorderableList> m_GraphicsDeviceLists = new Dictionary<BuildTarget, ReorderableList>();
        ReorderableList m_ColorGamutList;

        int scriptingDefinesControlID = 0;

        int serializedActiveInputHandler = 0;
        string[] serializedAdditionalCompilerArguments;
        bool serializedSuppressCommonWarnings = true;
        string[] m_SerializedScriptingDefinesArray;
        bool serializedUseDeterministicCompilation;

        List<string> scriptingDefinesList;
        bool hasScriptingDefinesBeenModified;
        ReorderableList scriptingDefineSymbolsList;

        List<string> additionalCompilerArgumentsList;
        bool hasAdditionalCompilerArgumentsBeenModified;
        ReorderableList additionalCompilerArgumentsReorderableList;

        ISettingEditorExtension[] m_SettingsExtensions;
        private HashSet<string> m_Reasons = new HashSet<string>();

        // Section animation state
        const int kNumberGUISections = 7;
        List<AnimBool> m_SectionAnimators = new List<AnimBool>(kNumberGUISections);
        readonly AnimBool m_ShowDefaultIsNativeResolution = new AnimBool();
        readonly AnimBool m_ShowResolution = new AnimBool();
        [NoAutoStaticsCleanup]
        private static Texture2D s_WarningIcon;

        // Preset check
        bool isPresetWindowOpen = false;
        bool hasPresetWindowClosed = false;
        // Values that change while the Preset window is open, or on the frame it closes, come from previews; the snapshot comparison on close decides the recompile
        bool isPresetSelectorActive => isPresetWindowOpen || hasPresetWindowClosed;
        ScriptCompilationSettings m_ScriptCompilationSettingsBeforePreset;

        // The settings the Player Settings editor recompiles scripts for, see RecompileReason
        struct ScriptCompilationSettings
        {
            public string scriptingDefines;
            public string[] additionalCompilerArguments;
            public ApiCompatibilityLevel apiCompatibilityLevel;
            public EditorAssembliesCompatibilityLevel editorAssembliesCompatibilityLevel;
            public bool suppressCommonWarnings;
            public bool useDeterministicCompilation;

            public bool Equals(ScriptCompilationSettings other)
            {
                return scriptingDefines == other.scriptingDefines
                    && ArrayUtility.ArrayEquals(additionalCompilerArguments, other.additionalCompilerArguments)
                    && apiCompatibilityLevel == other.apiCompatibilityLevel
                    && editorAssembliesCompatibilityLevel == other.editorAssembliesCompatibilityLevel
                    && suppressCommonWarnings == other.suppressCommonWarnings
                    && useDeterministicCompilation == other.useDeterministicCompilation;
            }
        }

        // True when user has modified auto graphics API setting in the current session
        [AutoStaticsCleanupOnCodeReload] // session flag: persisting true would incorrectly trigger the restart prompt after reload
        private static bool isAutoGraphicsAPITouched = false;

        /// <summary>
        /// Internal callback set by the build profile window when tracking
        /// changes to settings not represented by a serialized property.
        /// </summary>
        Action<SerializedObject> m_OnTrackSerializedObjectValueChanged;

        internal bool IsPreset() => playerSettingsType == PlayerSettingsType.Preset;

        internal enum PlayerSettingsType
        {
            Global,
            Preset,
            ActiveBuildProfile,
            NonActiveBuildProfile
        }
        internal PlayerSettingsType playerSettingsType = PlayerSettingsType.Global;
        internal bool IsBuildProfileEditor() => playerSettingsType == PlayerSettingsType.ActiveBuildProfile || playerSettingsType == PlayerSettingsType.NonActiveBuildProfile;
        internal bool IsActivePlayerSettingsEditor() => (playerSettingsType == PlayerSettingsType.Global && !BuildProfileContext.ProjectHasActiveProfileWithPlayerSettings()) || playerSettingsType == PlayerSettingsType.ActiveBuildProfile;

        internal void OnTargetObjectChangedDirectly() => m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);

        internal void OnSyncEditor(BuildTarget target)
        {
            SyncColorGamuts();

            if (target == BuildTarget.NoTarget)
                return;

            SyncPlatformAPIsList(target);
        }

        const string kSelectedPlatform = "PlayerSettings.SelectedPlatform";

        internal interface IPlayerSettingsAccessor
        {
            GraphicsDeviceType[] GetGraphicsAPIsWithUGKVariants_Internal(BuildTarget platform);
            int[] GetGraphicsAPIUGKFlags_Internal(BuildTarget platform);
            void SetGraphicsAPIs_Internal(BuildTarget platform, GraphicsDeviceType[] apis, int[] ugkFlags, bool shouldSync);
            GraphicsDeviceType[] GetGraphicsAPIs_Internal(BuildTarget platform);
            void SetGraphicsAPIs_Internal(BuildTarget platform, GraphicsDeviceType[] apis, bool shouldSync);
            bool GetUseDefaultGraphicsAPIs_Internal(BuildTarget platform);
            void SetUseDefaultGraphicsAPIs_Internal(BuildTarget platform, bool automatic);
            ColorGamut[] GetColorGamuts_Internal();
            void SetColorGamuts_Internal(ColorGamut[] colorSpaces);
            int GetDefaultShaderChunkSizeInMB_Internal();
            void SetDefaultShaderChunkSizeInMB_Internal(int sizeInMegabytes);
            int GetDefaultShaderChunkCount_Internal();
            void SetDefaultShaderChunkCount_Internal(int chunkCount);
            bool GetOverrideShaderChunkSettingsForPlatform_Internal(BuildTarget buildTarget);
            void SetOverrideShaderChunkSettingsForPlatform_Internal(BuildTarget buildTarget, bool value);
            int GetShaderChunkSizeInMBForPlatform_Internal(BuildTarget buildTarget);
            void SetShaderChunkSizeInMBForPlatform_Internal(BuildTarget buildTarget, int sizeInMegabytes);
            int GetShaderChunkCountForPlatform_Internal(BuildTarget buildTarget);
            void SetShaderChunkCountForPlatform_Internal(BuildTarget buildTarget, int chunkCount);
            void GetBatchingForPlatform_Internal(BuildTarget platform, out int staticBatching, out int dynamicBatching);
            void SetBatchingForPlatform_Internal(BuildTarget platform, int staticBatching, int dynamicBatching);
            bool GetGraphicsJobsForPlatform_Internal(BuildTarget platform);
            void SetGraphicsJobsForPlatform_Internal(BuildTarget platform, bool graphicsJobs);
            GraphicsJobMode GetGraphicsJobModeForPlatform_Internal(BuildTarget platform);
            void SetGraphicsJobModeForPlatform_Internal(BuildTarget platform, GraphicsJobMode gfxJobMode);
            void SetGraphicsThreadingModeForPlatform_Internal(BuildTarget platform, GfxThreadingMode gfxJobMode);
            NormalMapEncoding GetNormalMapEncoding_Internal(string platform);
            void SetNormalMapEncoding_Internal(string platform, NormalMapEncoding encoding);
            bool GetLightmapStreamingEnabledForPlatformGroup_Internal(BuildTargetGroup platformGroup);
            void SetLightmapStreamingEnabledForPlatformGroup_Internal(BuildTargetGroup platformGroup, bool lightmapStreamingEnabled);
            int GetLightmapStreamingPriorityForPlatformGroup_Internal(BuildTargetGroup platformGroup);
            void SetLightmapStreamingPriorityForPlatformGroup_Internal(BuildTargetGroup platformGroup, int lightmapStreamingPriority);
            LightmapEncodingQuality GetLightmapEncodingQualityForPlatform_Internal(BuildTarget platform);
            void SetLightmapEncodingQualityForPlatform_Internal(BuildTarget platform, LightmapEncodingQuality encodingQuality);
            HDRCubemapEncodingQuality GetHDRCubemapEncodingQualityForPlatform_Internal(BuildTarget platform);
            void SetHDRCubemapEncodingQualityForPlatform_Internal(BuildTarget platform, HDRCubemapEncodingQuality encodingQuality);
            bool GetLoadStoreDebugModeEnabledForPlatformGroup_Internal(BuildTargetGroup platformGroup);
            void SetLoadStoreDebugModeEnabledForPlatformGroup_Internal(BuildTargetGroup platformGroup, bool loadStoreDebugModeEnabled);
            bool GetLoadStoreDebugModeEditorOnlyForPlatformGroup_Internal(BuildTargetGroup platformGroup);
            void SetLoadStoreDebugModeEditorOnlyForPlatformGroup_Internal(BuildTargetGroup platformGroup, bool loadStoreDebugModeEnabled);
            bool HasAnyNetFXCompatibilityLevel();
            ScriptingImplementation GetScriptingBackend_Internal(string buildTargetGroupName);
            string GetTemplateCustomValue_Internal(string name);
            void SetTemplateCustomValue_Internal(string name, string value);
            void SetTemplateCustomKeys_Internal(string[] templateCustomKeys);

            bool GetMobileMTRenderingInternal_Instance(string buildTargetName);
            void SetMobileMTRenderingInternal_Instance(string buildTargetName, bool enable);

            GraphicsDeviceType[] GetPlatformAutomaticGraphicsAPIsList(BuildTarget platform);

            // iOS-specific settings, grouped to mirror the PlayerSettings.iOS.* API shape.
            IPlayerSettingsiOSAccessor iOS { get; }
        }

        // iOS facet of IPlayerSettingsAccessor. Same methods as PlayerSettings.iOS.*_Internal,
        // but with the settings instance implied by the accessor: instance.iOS.Foo_Internal(args)
        // instead of PlayerSettings.iOS.Foo_Internal(instance, args).
        internal interface IPlayerSettingsiOSAccessor
        {
            string[] GetAssetBundleVariantsWithDeviceRequirements_Internal();
            iOSDeviceRequirementGroup GetDeviceRequirementsForAssetBundleVariant_Internal(string name);
            iOSDeviceRequirementGroup AddDeviceRequirementsForAssetBundleVariant_Internal(string name);
        }

        private class PlayerSettingsAccessor : IPlayerSettingsAccessor, IPlayerSettingsiOSAccessor
        {
            PlayerSettings m_PlayerSettings;

            public PlayerSettingsAccessor(PlayerSettings playerSettings)
            {
                m_PlayerSettings = playerSettings;
            }

            public GraphicsDeviceType[] GetGraphicsAPIsWithUGKVariants_Internal(BuildTarget platform)
            {
                return m_PlayerSettings.GetGraphicsAPIsWithUGKVariants_Internal(platform);
            }
            public int[] GetGraphicsAPIUGKFlags_Internal(BuildTarget platform)
            {
                return m_PlayerSettings.GetGraphicsAPIUGKFlags_Internal(platform);
            }
            public void SetGraphicsAPIs_Internal(BuildTarget platform, GraphicsDeviceType[] apis, int[] ugkFlags, bool shouldSync)
            {
                m_PlayerSettings.SetGraphicsAPIs_Internal(platform, apis, ugkFlags, shouldSync);
            }

            public GraphicsDeviceType[] GetGraphicsAPIs_Internal(BuildTarget platform)
            {
                return m_PlayerSettings.GetGraphicsAPIs_Internal(platform);
            }
            public void SetGraphicsAPIs_Internal(BuildTarget platform, GraphicsDeviceType[] apis, bool shouldSync)
            {
                m_PlayerSettings.SetGraphicsAPIs_Internal(platform, apis, shouldSync);
            }

            public bool GetUseDefaultGraphicsAPIs_Internal(BuildTarget platform)
            {
                return m_PlayerSettings.GetUseDefaultGraphicsAPIs_Internal(platform);
            }

            public void SetUseDefaultGraphicsAPIs_Internal(BuildTarget platform, bool automatic)
            {
                m_PlayerSettings.SetUseDefaultGraphicsAPIs_Internal(platform, automatic);
            }

            public ColorGamut[] GetColorGamuts_Internal()
            {
                return m_PlayerSettings.GetColorGamuts_Internal();
            }

            public void SetColorGamuts_Internal(ColorGamut[] colorSpaces)
            {
                m_PlayerSettings.SetColorGamuts_Internal(colorSpaces);
            }

            public int GetDefaultShaderChunkSizeInMB_Internal()
            {
                return m_PlayerSettings.GetDefaultShaderChunkSizeInMB_Internal();
            }

            public void SetDefaultShaderChunkSizeInMB_Internal(int sizeInMegabytes)
            {
                m_PlayerSettings.SetDefaultShaderChunkSizeInMB_Internal(sizeInMegabytes);
            }

            public int GetDefaultShaderChunkCount_Internal()
            {
                return m_PlayerSettings.GetDefaultShaderChunkCount_Internal();
            }

            public void SetDefaultShaderChunkCount_Internal(int chunkCount)
            {
                m_PlayerSettings.SetDefaultShaderChunkCount_Internal(chunkCount);
            }

            public bool GetOverrideShaderChunkSettingsForPlatform_Internal(BuildTarget buildTarget)
            {
                return m_PlayerSettings.GetOverrideShaderChunkSettingsForPlatform_Internal(buildTarget);
            }

            public void SetOverrideShaderChunkSettingsForPlatform_Internal(BuildTarget buildTarget, bool value)
            {
                m_PlayerSettings.SetOverrideShaderChunkSettingsForPlatform_Internal(buildTarget, value);
            }

            public int GetShaderChunkSizeInMBForPlatform_Internal(BuildTarget buildTarget)
            {
                return m_PlayerSettings.GetShaderChunkSizeInMBForPlatform_Internal(buildTarget);
            }

            public void SetShaderChunkSizeInMBForPlatform_Internal(BuildTarget buildTarget, int sizeInMegabytes)
            {
                m_PlayerSettings.SetShaderChunkSizeInMBForPlatform_Internal(buildTarget, sizeInMegabytes);
            }

            public int GetShaderChunkCountForPlatform_Internal(BuildTarget buildTarget)
            {
                return m_PlayerSettings.GetShaderChunkCountForPlatform_Internal(buildTarget);
            }

            public void SetShaderChunkCountForPlatform_Internal(BuildTarget buildTarget, int chunkCount)
            {
                m_PlayerSettings.SetShaderChunkCountForPlatform_Internal(buildTarget, chunkCount);
            }

            public void GetBatchingForPlatform_Internal(BuildTarget platform, out int staticBatching, out int dynamicBatching)
            {
                m_PlayerSettings.GetBatchingForPlatform_Internal(platform, out staticBatching, out dynamicBatching);
            }

            public void SetBatchingForPlatform_Internal(BuildTarget platform, int staticBatching, int dynamicBatching)
            {
                m_PlayerSettings.SetBatchingForPlatform_Internal(platform, staticBatching, dynamicBatching);
            }

            public bool GetGraphicsJobsForPlatform_Internal(BuildTarget platform)
            {
                return m_PlayerSettings.GetGraphicsJobsForPlatform_Internal(platform);
            }

            public void SetGraphicsJobsForPlatform_Internal(BuildTarget platform, bool graphicsJobs)
            {
                m_PlayerSettings.SetGraphicsJobsForPlatform_Internal(platform, graphicsJobs);
            }

            public GraphicsJobMode GetGraphicsJobModeForPlatform_Internal(BuildTarget platform)
            {
                return m_PlayerSettings.GetGraphicsJobModeForPlatform_Internal(platform);
            }

            public void SetGraphicsJobModeForPlatform_Internal(BuildTarget platform, GraphicsJobMode gfxJobMode)
            {
                m_PlayerSettings.SetGraphicsJobModeForPlatform_Internal(platform, gfxJobMode);
            }

            public void SetGraphicsThreadingModeForPlatform_Internal(BuildTarget platform, GfxThreadingMode gfxJobMode)
            {
                m_PlayerSettings.SetGraphicsThreadingModeForPlatform_Internal(platform, gfxJobMode);
            }

            public NormalMapEncoding GetNormalMapEncoding_Internal(string platform)
            {
                return m_PlayerSettings.GetNormalMapEncoding_Internal(platform);
            }

            public void SetNormalMapEncoding_Internal(string platform, NormalMapEncoding encoding)
            {
                m_PlayerSettings.SetNormalMapEncoding_Internal(platform, encoding);
            }

            public bool GetLightmapStreamingEnabledForPlatformGroup_Internal(BuildTargetGroup platformGroup)
            {
                return m_PlayerSettings.GetLightmapStreamingEnabledForPlatformGroup_Internal(platformGroup);
            }

            public void SetLightmapStreamingEnabledForPlatformGroup_Internal(BuildTargetGroup platformGroup, bool lightmapStreamingEnabled)
            {
                m_PlayerSettings.SetLightmapStreamingEnabledForPlatformGroup_Internal(platformGroup, lightmapStreamingEnabled);
            }

            public int GetLightmapStreamingPriorityForPlatformGroup_Internal(BuildTargetGroup platformGroup)
            {
                return m_PlayerSettings.GetLightmapStreamingPriorityForPlatformGroup_Internal(platformGroup);
            }

            public void SetLightmapStreamingPriorityForPlatformGroup_Internal(BuildTargetGroup platformGroup, int lightmapStreamingPriority)
            {
                m_PlayerSettings.SetLightmapStreamingPriorityForPlatformGroup_Internal(platformGroup, lightmapStreamingPriority);
            }

            public LightmapEncodingQuality GetLightmapEncodingQualityForPlatform_Internal(BuildTarget platform)
            {
                return m_PlayerSettings.GetLightmapEncodingQualityForPlatform_Internal(platform);
            }

            public void SetLightmapEncodingQualityForPlatform_Internal(BuildTarget platform, LightmapEncodingQuality encodingQuality)
            {
                m_PlayerSettings.SetLightmapEncodingQualityForPlatform_Internal(platform, encodingQuality);
            }

            public HDRCubemapEncodingQuality GetHDRCubemapEncodingQualityForPlatform_Internal(BuildTarget platform)
            {
                return m_PlayerSettings.GetHDRCubemapEncodingQualityForPlatform_Internal(platform);
            }

            public void SetHDRCubemapEncodingQualityForPlatform_Internal(BuildTarget platform, HDRCubemapEncodingQuality encodingQuality)
            {
                m_PlayerSettings.SetHDRCubemapEncodingQualityForPlatform_Internal(platform, encodingQuality);
            }

            public bool GetLoadStoreDebugModeEnabledForPlatformGroup_Internal(BuildTargetGroup platformGroup)
            {
                return m_PlayerSettings.GetLoadStoreDebugModeEnabledForPlatformGroup_Internal(platformGroup);
            }

            public void SetLoadStoreDebugModeEnabledForPlatformGroup_Internal(BuildTargetGroup platformGroup, bool loadStoreDebugModeEnabled)
            {
                m_PlayerSettings.SetLoadStoreDebugModeEnabledForPlatformGroup_Internal(platformGroup, loadStoreDebugModeEnabled);
            }

            public bool GetLoadStoreDebugModeEditorOnlyForPlatformGroup_Internal(BuildTargetGroup platformGroup)
            {
                return m_PlayerSettings.GetLoadStoreDebugModeEditorOnlyForPlatformGroup_Internal(platformGroup);
            }

            public void SetLoadStoreDebugModeEditorOnlyForPlatformGroup_Internal(BuildTargetGroup platformGroup, bool loadStoreDebugModeEnabled)
            {
                m_PlayerSettings.SetLoadStoreDebugModeEditorOnlyForPlatformGroup_Internal(platformGroup, loadStoreDebugModeEnabled);
            }

            public bool HasAnyNetFXCompatibilityLevel()
            {
                return m_PlayerSettings.HasAnyNetFXCompatibilityLevel();
            }

            public ScriptingImplementation GetScriptingBackend_Internal(string buildTargetGroupName)
            {
                return m_PlayerSettings.GetScriptingBackend_Internal(buildTargetGroupName);
            }

            public string GetTemplateCustomValue_Internal(string name)
            {
                return m_PlayerSettings.GetTemplateCustomValue_Internal(name);
            }

            public void SetTemplateCustomValue_Internal(string name, string value)
            {
                m_PlayerSettings.SetTemplateCustomValue_Internal(name, value);
            }

            public void SetTemplateCustomKeys_Internal(string[] templateCustomKeys)
            {
                m_PlayerSettings.SetTemplateCustomKeys_Internal(templateCustomKeys);
            }

            public bool GetMobileMTRenderingInternal_Instance(string buildTargetName)
            {
                return m_PlayerSettings.GetMobileMTRenderingInternal_Instance(buildTargetName);
            }

            public void SetMobileMTRenderingInternal_Instance(string buildTargetName, bool enable)
            {
                m_PlayerSettings.SetMobileMTRenderingInternal_Instance(buildTargetName, enable);
            }

            public GraphicsDeviceType[] GetPlatformAutomaticGraphicsAPIsList(BuildTarget platform)
            {
                return m_PlayerSettings.GetPlatformAutomaticGraphicsAPIsList(platform);
            }

            public IPlayerSettingsiOSAccessor iOS => this;

            string[] IPlayerSettingsiOSAccessor.GetAssetBundleVariantsWithDeviceRequirements_Internal()
            {
                return PlayerSettings.iOS.GetAssetBundleVariantsWithDeviceRequirements_Internal(m_PlayerSettings);
            }

            iOSDeviceRequirementGroup IPlayerSettingsiOSAccessor.GetDeviceRequirementsForAssetBundleVariant_Internal(string name)
            {
                return PlayerSettings.iOS.GetDeviceRequirementsForAssetBundleVariant_Internal(m_PlayerSettings, name);
            }

            iOSDeviceRequirementGroup IPlayerSettingsiOSAccessor.AddDeviceRequirementsForAssetBundleVariant_Internal(string name)
            {
                return PlayerSettings.iOS.AddDeviceRequirementsForAssetBundleVariant_Internal(m_PlayerSettings, name);
            }
        }

        protected virtual IPlayerSettingsAccessor CreateAccessor(UnityEngine.Object target)
        {
            return new PlayerSettingsAccessor(target as PlayerSettings);
        }

        /// <summary>
        /// Current serialized object target as <see cref="PlayerSettings"/>.
        /// </summary>
        IPlayerSettingsAccessor m_CurrentTarget;

        internal IPlayerSettingsAccessor settingsAccessor => m_CurrentTarget;

        public SerializedProperty FindPropertyAssert(string name)
        {
            SerializedProperty property = serializedObject.FindProperty(name);
            if (property == null)
                Debug.LogError("Failed to find:" + name);
            return property;
        }

        [AutoStaticsCleanupOnCodeReload] // list of active Editor instances; must clear on code reload
        private static readonly List<PlayerSettingsEditor> s_activeEditors = new();
        void OnEnable()
        {
            s_activeEditors.Add(this);
            if (Preset.IsEditorTargetAPreset(target))
                playerSettingsType = PlayerSettingsType.Preset;
            validPlatforms = BuildPlatforms.instance.GetValidPlatforms(true).ToArray();
            m_CurrentTarget = CreateAccessor(target);

            m_StripEngineCode               = FindPropertyAssert("stripEngineCode");

            m_IPhoneScriptCallOptimization  = FindPropertyAssert("iPhoneScriptCallOptimization");
            m_AndroidProfiler               = FindPropertyAssert("AndroidProfiler");
            m_CompanyName                   = FindPropertyAssert("companyName");
            m_ProductName                   = FindPropertyAssert("productName");

            m_DefaultCursor                 = FindPropertyAssert("defaultCursor");
            m_CursorHotspot                 = FindPropertyAssert("cursorHotspot");


            m_UIRequiresFullScreen          = FindPropertyAssert("uIRequiresFullScreen");
            m_IOSMinimumWindowWidth         = FindPropertyAssert("iosMinimumWindowWidth");
            m_IOSMinimumWindowHeight        = FindPropertyAssert("iosMinimumWindowHeight");

            m_UIStatusBarHidden             = FindPropertyAssert("uIStatusBarHidden");
            m_UIStatusBarStyle              = FindPropertyAssert("uIStatusBarStyle");
            m_ActiveColorSpace              = FindPropertyAssert("m_ActiveColorSpace");
            m_UnsupportedMSAAFallback       = FindPropertyAssert("unsupportedMSAAFallback");
            m_StripUnusedMeshComponents     = FindPropertyAssert("StripUnusedMeshComponents");
            m_StrictShaderVariantMatching   = FindPropertyAssert("strictShaderVariantMatching");
            m_WarnAboutOutOfDateShaders     = FindPropertyAssert("warnAboutOutOfDateShaders");
            m_MipStripping                  = FindPropertyAssert("mipStripping");
            m_VertexChannelCompressionMask  = FindPropertyAssert("VertexChannelCompressionMask");
            m_MetalAPIValidation            = FindPropertyAssert("metalAPIValidation");
            m_MetalFramebufferOnly          = FindPropertyAssert("metalFramebufferOnly");
            m_MetalUseMetalDisplayLink      = FindPropertyAssert("metalUseMetalDisplayLink");
            m_MetalForceHardShadows         = FindPropertyAssert("iOSMetalForceHardShadows");
            m_FramebufferDepthMemorylessMode = FindPropertyAssert("framebufferDepthMemorylessMode");

            m_D3D12CollectStateObjectDatabase = FindPropertyAssert("d3d12CollectStateObjectDatabase");
            m_D3D12FilterListsAsset         = FindPropertyAssert("d3d12DeviceFilterListAsset");

            m_WebGPUFilterListAsset         = FindPropertyAssert("webGPUDeviceFilterListAsset");

            m_OverrideDefaultApplicationIdentifier = FindPropertyAssert("overrideDefaultApplicationIdentifier");
            m_ApplicationIdentifier         = FindPropertyAssert("applicationIdentifier");

            m_ApplicationBundleVersion      = serializedObject.FindProperty("bundleVersion");
            if (m_ApplicationBundleVersion == null)
                m_ApplicationBundleVersion  = FindPropertyAssert("iPhoneBundleVersion");

            m_AccelerometerFrequency        = FindPropertyAssert("accelerometerFrequency");

            m_MuteOtherAudioSources         = FindPropertyAssert("muteOtherAudioSources");
            m_PrepareIOSForRecording        = FindPropertyAssert("Prepare IOS For Recording");
            m_ForceIOSSpeakersWhenRecording = FindPropertyAssert("Force IOS Speakers When Recording");
            m_AdjustIOSFPSUsingThermalState = FindPropertyAssert("adjustIOSFPSUsingThermalState");
            m_SeriousThermalStateIOSFPS     = FindPropertyAssert("thermalStateSeriousIOSFPS");
            m_CriticalThermalStateIOSFPS    = FindPropertyAssert("thermalStateCriticalIOSFPS");
            m_UIRequiresPersistentWiFi      = FindPropertyAssert("uIRequiresPersistentWiFi");
            m_InsecureHttpOption            = FindPropertyAssert("insecureHttpOption");
            m_SubmitAnalytics               = FindPropertyAssert("submitAnalytics");

            m_IOSURLSchemes                 = FindPropertyAssert("iOSURLSchemes");

            m_CameraUsageDescription        = FindPropertyAssert("cameraUsageDescription");
            m_LocationUsageDescription      = FindPropertyAssert("locationUsageDescription");
            m_MicrophoneUsageDescription    = FindPropertyAssert("microphoneUsageDescription");

            m_LogObjCUncaughtExceptions     = FindPropertyAssert("logObjCUncaughtExceptions");
            m_EnableCrashReportAPI          = FindPropertyAssert("enableCrashReportAPI");

            m_SuppressCommonWarnings        = FindPropertyAssert("suppressCommonWarnings");
            m_GCIncremental                 = FindPropertyAssert("gcIncremental");
            m_UseDeterministicCompilation   = FindPropertyAssert("useDeterministicCompilation");
            m_ScriptingBackend              = FindPropertyAssert("scriptingBackend");
            m_APICompatibilityLevel         = FindPropertyAssert("apiCompatibilityLevelPerPlatform");
            m_DefaultAPICompatibilityLevel  = FindPropertyAssert("apiCompatibilityLevel");
            m_EditorAssembliesCompatibilityLevel = FindPropertyAssert("editorAssembliesCompatibilityLevel");
            m_Il2CppCompilerConfiguration   = FindPropertyAssert("il2cppCompilerConfiguration");
            m_Il2CppCodeGeneration          = FindPropertyAssert("il2cppCodeGeneration");
            m_InvariantGlobalization        = FindPropertyAssert("invariantGlobalization");
            m_ManagedStackTraceInformation  = FindPropertyAssert("il2cppStacktraceInformation");
            m_Il2CppLTOMode                 = FindPropertyAssert("il2cppLTOMode");
            m_ScriptingDefines              = FindPropertyAssert("scriptingDefineSymbols");
            m_StackTraceTypes               = FindPropertyAssert("m_StackTraceTypes");
            m_ManagedStrippingLevel         = FindPropertyAssert("managedStrippingLevel");
            m_ManagedCodeVariant            = FindPropertyAssert("managedCodeVariant");
            m_ActiveInputHandler            = FindPropertyAssert("activeInputHandler");
            m_AdditionalCompilerArguments   = FindPropertyAssert("additionalCompilerArguments");

            m_DefaultScreenWidth            = FindPropertyAssert("defaultScreenWidth");
            m_DefaultScreenHeight           = FindPropertyAssert("defaultScreenHeight");
            m_RunInBackground               = FindPropertyAssert("runInBackground");
            m_CallOnDisableOnAssetBundleUnload = FindPropertyAssert("callOnDisableOnAssetBundleUnload");

            m_DefaultScreenOrientation              = FindPropertyAssert("defaultScreenOrientation");
            m_AllowedAutoRotateToPortrait           = FindPropertyAssert("allowedAutorotateToPortrait");
            m_AllowedAutoRotateToPortraitUpsideDown = FindPropertyAssert("allowedAutorotateToPortraitUpsideDown");
            m_AllowedAutoRotateToLandscapeRight     = FindPropertyAssert("allowedAutorotateToLandscapeRight");
            m_AllowedAutoRotateToLandscapeLeft      = FindPropertyAssert("allowedAutorotateToLandscapeLeft");
            m_Use32BitDisplayBuffer                 = FindPropertyAssert("use32BitDisplayBuffer");
            m_PreserveFramebufferAlpha              = FindPropertyAssert("preserveFramebufferAlpha");
            m_DisableDepthAndStencilBuffers         = FindPropertyAssert("disableDepthAndStencilBuffers");

            m_DefaultIsNativeResolution     = FindPropertyAssert("defaultIsNativeResolution");
            m_MacRetinaSupport              = FindPropertyAssert("macRetinaSupport");
            m_UsePlayerLog                  = FindPropertyAssert("usePlayerLog");
            m_CaptureStartupLogs            = FindPropertyAssert("captureStartupLogs");

            m_KeepLoadedShadersAlive           = FindPropertyAssert("keepLoadedShadersAlive");
            m_PreloadedAssets                  = FindPropertyAssert("preloadedAssets");
            m_BakeCollisionMeshes              = FindPropertyAssert("bakeCollisionMeshes");
            m_DedicatedServerOptimizations     = FindPropertyAssert("dedicatedServerOptimizations");
            m_ResizableWindow                  = FindPropertyAssert("resizableWindow");
            m_VulkanNumSwapchainBuffers        = FindPropertyAssert("vulkanNumSwapchainBuffers");
            m_VulkanEnableLateAcquireNextImage = FindPropertyAssert("vulkanEnableLateAcquireNextImage");
            m_VulkanEnableCommandBufferRecycling = FindPropertyAssert("vulkanEnableCommandBufferRecycling");
            m_VulkanEnableSetSRGBWrite         = FindPropertyAssert("vulkanEnableSetSRGBWrite");
            m_FullscreenMode                   = FindPropertyAssert("fullscreenMode");
            m_VisibleInBackground              = FindPropertyAssert("visibleInBackground");
            m_AllowFullscreenSwitch            = FindPropertyAssert("allowFullscreenSwitch");
            m_SkinOnGPU                        = FindPropertyAssert("gpuSkinning");
            m_MeshDeformation                  = FindPropertyAssert("meshDeformation");
            m_ForceSingleInstance              = FindPropertyAssert("forceSingleInstance");
            m_UseFlipModelSwapchain            = FindPropertyAssert("useFlipModelSwapchain");

            m_AllowHDRDisplaySupport = FindPropertyAssert("allowHDRDisplaySupport");
            m_UseHDRDisplay = FindPropertyAssert("useHDRDisplay");
            m_HDRBitDepth = FindPropertyAssert("hdrBitDepth");
            m_EnableFrameTimingStats = FindPropertyAssert("enableFrameTimingStats");
            m_EnableOpenGLProfilerGPURecorders = FindPropertyAssert("enableOpenGLProfilerGPURecorders");

            // DO NOT REMOVE: required by useGLES30Shaders during GLES30 deprecation
            m_RequireES31                   = FindPropertyAssert("openGLRequireES31");

            m_RequireES31AEP                = FindPropertyAssert("openGLRequireES31AEP");
            m_RequireES32                   = FindPropertyAssert("openGLRequireES32");

            m_LegacyClampBlendShapeWeights = FindPropertyAssert("legacyClampBlendShapeWeights");

            m_SpriteBatchVertexThreshold = FindPropertyAssert("m_SpriteBatchVertexThreshold");
            m_SpriteBatchMaxVertexCount = FindPropertyAssert("m_SpriteBatchMaxVertexCount");

            SerializedProperty property = FindPropertyAssert("vrSettings");
            if (property != null)
                m_Enable360StereoCapture = property.FindPropertyRelative("enable360StereoCapture");

            m_VirtualTexturingSupportEnabled = FindPropertyAssert("virtualTexturingSupportEnabled");
            m_ShaderPrecisionModel = FindPropertyAssert("shaderPrecisionModel");

            m_ForceSRGBBlit                 = FindPropertyAssert("hmiForceSRGBBlit");

            var validPlatformsLength = validPlatforms.Length;
            m_SettingsExtensions = new ISettingEditorExtension[validPlatformsLength];
            var currentPlatform = 0;
            var isStandaloneGroup = EditorUserBuildSettings.activeBuildTargetGroup == BuildTargetGroup.Standalone;
            for (int i = 0; i < validPlatformsLength; i++)
            {
                // Show the settings of the active standalone platform for the standalone tab in global player settings
                var buildTargetGroup = validPlatforms[i].namedBuildTarget.ToBuildTargetGroup();
                var module = (isStandaloneGroup && buildTargetGroup == BuildTargetGroup.Standalone) ?
                    ModuleManager.GetTargetStringFromBuildTarget(EditorUserBuildSettings.activeBuildTarget) :
                    ModuleManager.GetTargetStringFromBuildTargetGroup(buildTargetGroup);

                m_SettingsExtensions[i] = ModuleManager.GetEditorSettingsExtension(module);
                if (m_SettingsExtensions[i] != null)
                    m_SettingsExtensions[i].OnEnable(this);
                if (validPlatforms[i].IsActive())
                    currentPlatform = i;
            }

            for (int i = 0; i < kNumberGUISections; i++)
                m_SectionAnimators.Add(new AnimBool(m_SelectedSection.value == i));
            SetValueChangeListeners(Repaint);

            splashScreenEditor.OnEnable();
            iconsEditor.OnEnable();

            // we clear it just to be on the safe side:
            // we access this cache both from player settings editor and script side when changing api
            m_GraphicsDeviceLists.Clear();

            var selectedPlatform = SessionState.GetInt(kSelectedPlatform, currentPlatform);
            if (selectedPlatform < 0)
                selectedPlatform = 0;

            if (selectedPlatform >= validPlatformsLength)
                selectedPlatform = validPlatformsLength - 1;

            // Setup initial values to prevent immediate script recompile (or editor restart)
            NamedBuildTarget namedBuildTarget = validPlatforms[selectedPlatform].namedBuildTarget;
            serializedActiveInputHandler = m_ActiveInputHandler.intValue;
            serializedSuppressCommonWarnings = m_SuppressCommonWarnings.boolValue;
            serializedAdditionalCompilerArguments = GetAdditionalCompilerArgumentsForGroup(namedBuildTarget);
            var serializedScriptingDefines = GetScriptingDefineSymbolsForGroup(namedBuildTarget);
            m_SerializedScriptingDefinesArray = ScriptingDefinesHelper.ConvertScriptingDefineStringToArray(serializedScriptingDefines);
            serializedUseDeterministicCompilation = m_UseDeterministicCompilation.boolValue;

            InitReorderableScriptingDefineSymbolsList(namedBuildTarget);
            InitReorderableAdditionalCompilerArgumentsList(namedBuildTarget);

            FindPlayerSettingsAttributeSections();
        }

        public static void DiscardPendingChangesForAllEditors(PlayerSettings target)
        {
            foreach (var editor in Resources.FindObjectsOfTypeAll<PlayerSettingsEditor>())
            {
                if (editor.target == target)
                {
                    editor.hasScriptingDefinesBeenModified = false;
                    editor.hasAdditionalCompilerArgumentsBeenModified = false;
                }
            }
        }

        void OnDisable()
        {
            s_activeEditors.Remove(this);
            HandlePendingChangesRequiringRecompilation();

            // Ensure script compilation handling is returned to to EditorOnlyPlayerSettings
            if (!IsPreset())
                PlayerSettings.isHandlingScriptRecompile = true;
        }

        /// <summary>
        /// Configures the player settings editor for a build profile, ensuring only one platform
        /// tab is displayed in the platform grouping.
        /// </summary>
        [VisibleToOtherModules("UnityEditor.BuildProfileModule")]
        internal void ConfigurePlayerSettingsForBuildProfile(
            SerializedObject serializedProfile,
            GUID buildProfilePlatformGuid,
            bool isActiveBuildProfile,
            Action<SerializedObject> onTrackSerializedObjectChanged)
        {
            m_OnTrackSerializedObjectValueChanged = onTrackSerializedObjectChanged;
            playerSettingsType = isActiveBuildProfile ? PlayerSettingsType.ActiveBuildProfile : PlayerSettingsType.NonActiveBuildProfile;

            var profile = serializedProfile.targetObject as BuildProfile;
            if (profile != null && profile.isMultiTarget)
                buildProfilePlatformGuid = profile.selectedPlatformGuid;

            // We don't want to show other platform tabs that it's not the build profile one
            var matchedPlatform = FindMatchingValidPlatform(buildProfilePlatformGuid);
            if (matchedPlatform == null)
                return;

            validPlatforms[0] = matchedPlatform;
            Array.Resize(ref validPlatforms, 1);
            m_SettingsExtensions = new ISettingEditorExtension[1];
            m_SettingsExtensions[0] = ModuleManager.GetEditorSettingsExtension(buildProfilePlatformGuid);
            m_SettingsExtensions[0]?.OnEnable(this);
            m_SettingsExtensions[0]?.ConfigurePlatformProfile(serializedProfile);
        }

        /// <summary>
        /// Finds the valid platform entry matching the given platform GUID, cloning it with the tooltip cleared.
        /// </summary>
        BuildPlatform FindMatchingValidPlatform(GUID platformGuid)
        {
            var basePlatformGuid = BuildTargetDiscovery.GetBasePlatformGUID(platformGuid);
            var (_, subtarget) = BuildTargetDiscovery.GetBuildTargetAndSubtargetFromGUID(basePlatformGuid);
            var isPlatformStandalone = subtarget == StandaloneBuildSubtarget.Player;
            var isPlatformServer = subtarget == StandaloneBuildSubtarget.Server;

            foreach (var platform in validPlatforms)
            {
                // Player settings tabs are shown by BuildPlatform/NamedBuildTarget, so we need to compare the
                // NamedBuildTarget in addition to the base platform GUID for standalone and server platforms.
                var platformBasePlatformGuid = BuildTargetDiscovery.GetBasePlatformGUIDFromBuildTarget(platform.namedBuildTarget, platform.defaultTarget);
                var isStandalone = platform.namedBuildTarget == NamedBuildTarget.Standalone && isPlatformStandalone;
                var isServer = platform.namedBuildTarget == NamedBuildTarget.Server && isPlatformServer;
                if (platformBasePlatformGuid != basePlatformGuid && !(isStandalone || isServer))
                    continue;

                var copy = (BuildPlatform)platform.Clone();
                copy.tooltip = string.Empty;
                return copy;
            }
            return null;
        }

        /// <summary>
        /// Handles editor update when player setting changes outside the UI. If required,
        /// schedules background work during the next editor update. After the global player settings
        /// has changes.
        /// </summary>
        internal static void HandlePlayerSettingsChanged(
            PlayerSettings current, PlayerSettings next,
            BuildTarget currentBuildTarget, BuildTarget nextBuildTarget)
        {
            BuildTargetGroup currentBuildTargetGroup = BuildPipeline.GetBuildTargetGroup(currentBuildTarget);
            BuildTargetGroup nextBuildTargetGroup = BuildPipeline.GetBuildTargetGroup(nextBuildTarget);
            bool isLightmapEncodingChanged =
                current.GetLightmapEncodingQualityForPlatform_Internal(currentBuildTarget)
                != next.GetLightmapEncodingQualityForPlatform_Internal(nextBuildTarget);
            bool isHDRCubemapEncodingChanged =
                current.GetHDRCubemapEncodingQualityForPlatform_Internal(currentBuildTarget)
                != next.GetHDRCubemapEncodingQualityForPlatform_Internal(nextBuildTarget);
            bool isLightmapStreamingChanged =
                (current.GetLightmapStreamingEnabledForPlatformGroup_Internal(currentBuildTargetGroup)
                    != next.GetLightmapStreamingEnabledForPlatformGroup_Internal(nextBuildTargetGroup))
                || (current.GetLightmapStreamingPriorityForPlatformGroup_Internal(currentBuildTargetGroup)
                    != next.GetLightmapStreamingPriorityForPlatformGroup_Internal(nextBuildTargetGroup));
            bool isShaderPrecisionChanged = PlayerSettings.ShouldSyncShaderPrecisionModel(current, next);

            EditorApplication.delayCall += () =>
            {
                if (isHDRCubemapEncodingChanged)
                {
                    Lightmapping.OnUpdateHDRCubemapEncoding(nextBuildTargetGroup);
                }

                if (isLightmapEncodingChanged)
                {
                    Lightmapping.OnUpdateLightmapEncoding(nextBuildTargetGroup);
                }

                if (isLightmapStreamingChanged)
                {
                    Lightmapping.OnUpdateLightmapStreaming(nextBuildTargetGroup);
                }

                if (isShaderPrecisionChanged)
                {
                    PlayerSettings.SyncShaderPrecisionModel();
                }
            };
        }

        /// <summary>
        /// Check if the platform-specific player settings in ISettingsExtensionData on the managed side
        /// are equal to the corresponding data in the project settings
        /// </summary>
        [VisibleToOtherModules("UnityEditor.BuildProfileModule")]
        internal bool IsPlayerSettingsExtensionDataEqualToProjectSettings()
        {
            if (m_SettingsExtensions == null || m_SettingsExtensions.Length == 0 || m_SettingsExtensions[0] == null)
                return false;

            return m_SettingsExtensions[0].IsPlayerSettingsDataEqualToProjectSettings();
        }

        [VisibleToOtherModules("UnityEditor.BuildProfileModule")]
        internal bool CopyProjectSettingsToPlayerSettingsExtension()
        {
            if (m_SettingsExtensions == null || m_SettingsExtensions.Length == 0 || m_SettingsExtensions[0] == null)
                return false;

            return m_SettingsExtensions[0].CopyProjectSettingsPlayerSettingsToBuildProfile();
        }

        [RequiredByNativeCode]
        private static void HandlePendingChangesBeforeEnterPlaymode()
        {
            foreach (var editor in s_activeEditors)
            {
                editor.HandlePendingChangesRequiringRecompilation();
            }

            // Handle build profile pending recompilation.
            BuildProfileContext.HandlePendingChangesBeforeEnterPlaymode();
        }

        private void HandlePendingChangesRequiringRecompilation()
        {
            if (hasScriptingDefinesBeenModified)
            {
                if (EditorUtility.DisplayDialog("Scripting Define Symbols Have Been Modified", "Do you want to apply changes?", "Apply", "Revert"))
                {
                    SetScriptingDefineSymbolsForGroup(lastNamedBuildTarget, scriptingDefinesList.ToArray());
                    SetReason(RecompileReason.scriptingDefineSymbolsModified);
                }
                else
                {
                    InitReorderableScriptingDefineSymbolsList(lastNamedBuildTarget);
                }

                hasScriptingDefinesBeenModified = false;
            }

            if (hasAdditionalCompilerArgumentsBeenModified)
            {
                if (EditorUtility.DisplayDialog("Additional Compiler Arguments Have Been Modified", "Do you want to apply changes?", "Apply", "Revert"))
                {
                    SetAdditionalCompilerArgumentsForGroup(lastNamedBuildTarget, additionalCompilerArgumentsList.ToArray());
                    SetReason(RecompileReason.additionalCompilerArgumentsModified);
                }
                else
                {
                    InitReorderableAdditionalCompilerArgumentsList(lastNamedBuildTarget);
                }

                hasAdditionalCompilerArgumentsBeenModified = false;
            }

            if (HasReasonToCompile())
            {
                serializedObject.ApplyModifiedProperties();
                RecompileScripts();
            }
        }

        public void SetValueChangeListeners(UnityAction action)
        {
            for (int i = 0; i < m_SectionAnimators.Count; i++)
            {
                m_SectionAnimators[i].valueChanged.RemoveAllListeners();
                m_SectionAnimators[i].valueChanged.AddListener(action);
            }

            m_ShowDefaultIsNativeResolution.valueChanged.RemoveAllListeners();
            m_ShowDefaultIsNativeResolution.valueChanged.AddListener(action);

            m_ShowResolution.valueChanged.RemoveAllListeners();
            m_ShowResolution.valueChanged.AddListener(action);
        }

        public override bool UseDefaultMargins()
        {
            return false;
        }

        internal override string targetTitle
        {
            get
            {
                if (m_LocalizedTargetName == null)
                    m_LocalizedTargetName = L10n.Tr(target.name, null);
                return m_LocalizedTargetName;
            }
        }

        private void CheckUpdatePresetSelectorStatus()
        {
            if (playerSettingsType != PlayerSettingsType.Global)
                return;

            bool isOpen = PresetEditorHelper.presetEditorOpen;
            if (isOpen && !isPresetWindowOpen)
                m_ScriptCompilationSettingsBeforePreset = GetScriptCompilationSettings();

            hasPresetWindowClosed = (isPresetWindowOpen && !isOpen);
            isPresetWindowOpen = isOpen;

            if (isPresetWindowOpen)
                PlayerSettings.isHandlingScriptRecompile = false;
        }

        ScriptCompilationSettings GetScriptCompilationSettings()
        {
            var activeBuildTarget = NamedBuildTarget.FromActiveSettings(EditorUserBuildSettings.activeBuildTarget);
            return new ScriptCompilationSettings
            {
                scriptingDefines = GetScriptingDefineSymbolsForGroup(activeBuildTarget),
                additionalCompilerArguments = GetAdditionalCompilerArgumentsForGroup(activeBuildTarget),
                apiCompatibilityLevel = GetApiCompatibilityLevelForTarget(activeBuildTarget),
                // The level the editor assemblies compile with, which other platforms' API levels can override
                editorAssembliesCompatibilityLevel = PlayerSettings.GetEditorAssembliesCompatibilityLevel(),
                suppressCommonWarnings = m_SuppressCommonWarnings.boolValue,
                useDeterministicCompilation = m_UseDeterministicCompilation.boolValue,
            };
        }

        private void SetReason(string reason)
        {
            if (!IsActivePlayerSettingsEditor())
            {
                return;
            }

            m_Reasons.Add(reason);
        }

        private string ConvertReasonsToString()
        {
            var sb = new StringBuilder();
            foreach (var reason in m_Reasons)
            {
                sb.AppendLine(reason);
            }

            return sb.ToString();
        }

        private void RecompileScripts()
        {
            if (!IsActivePlayerSettingsEditor() || isPresetWindowOpen)
            {
                return;
            }

            if (BuildProfileContext.activeProfile != null)
            {
                BuildProfileContext.HandleScriptingDefinesChanged();
            }

            var reasons = ConvertReasonsToString();
            PlayerSettings.RecompileScripts(reasons);
            m_Reasons.Clear();
        }

        private bool HasReasonToCompile()
        {
            return m_Reasons.Count > 0;
        }

        private bool SupportsRunInBackground(NamedBuildTarget buildTarget)
        {
            return buildTarget == NamedBuildTarget.Standalone || buildTarget == NamedBuildTarget.VisionOS;
        }

        private void OnPresetSelectorClosed()
        {
            hasPresetWindowClosed = false;

            if (playerSettingsType != PlayerSettingsType.Global)
                return;

            if (HasReasonToCompile())
            {
                RecompileScripts();
            }

            PlayerSettings.isHandlingScriptRecompile = true;
        }

        public override void OnInspectorGUI()
        {
            DisplayBuildProfileHelpBoxIfNeeded();

            var serializedObjectUpdated = serializedObject.UpdateIfRequiredOrScript();
            EditorGUILayout.BeginVertical();
            {
                CommonSettings();
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space();

            EditorGUI.BeginChangeCheck();
            int oldPlatform = SessionState.GetInt(kSelectedPlatform, 0);
            int selectedPlatformValue = EditorGUILayout.BeginPlatformGrouping(validPlatforms, null);
            if (selectedPlatformValue != oldPlatform)
            {
                SessionState.SetInt(kSelectedPlatform, selectedPlatformValue);
            }

            if (EditorGUI.EndChangeCheck())
            {
                // Awesome hackery to get string from delayed textfield when switching platforms
                if (EditorGUI.s_DelayedTextEditor.IsEditingControl(scriptingDefinesControlID))
                {
                    EditorGUI.EndEditingActiveTextField();
                    GUIUtility.keyboardControl = 0;
                    string[] defines = ScriptingDefinesHelper.ConvertScriptingDefineStringToArray(EditorGUI.s_DelayedTextEditor.text);
                    SetScriptingDefineSymbolsForGroup(validPlatforms[oldPlatform].namedBuildTarget, defines);
                }
                // Reset focus when changing between platforms.
                // If we don't do this, the resolution width/height value will not update correctly when they have the focus
                GUI.FocusControl("");

                m_SerializedObject.ApplyModifiedPropertiesWithoutUndo();
            }

            BuildPlatform platform = validPlatforms[selectedPlatformValue];

            if (playerSettingsType == PlayerSettingsType.Global)
                CheckUpdatePresetSelectorStatus();

            if (!IsBuildProfileEditor())
                GUILayout.Label(string.Format(L10n.Tr("Settings for {0}", null), validPlatforms[selectedPlatformValue].title.text));

            // Increase the offset to accomodate large labels, though keep a minimum of 150.
            EditorGUIUtility.labelWidth = Mathf.Max(150, EditorGUIUtility.labelWidth + 4);

            // Add ellipsis truncation for labels. We have to restore the original clipping in a
            // finally block because sub-methods may throw an exception, which would otherwise leak
            // the mutated shared style to the rest of the editor.
            var previousTextClipping = EditorStyles.label.clipping;
            EditorStyles.label.clipping = TextClipping.Ellipsis;
            try
            {
                int sectionIndex = 0;

                if (serializedObjectUpdated)
                {
                    m_IconsEditor.SerializedObjectUpdated();
                    foreach (var settingsExtension in m_SettingsExtensions)
                    {
                        settingsExtension?.SerializedObjectUpdated();
                    }
                }

                m_IconsEditor.IconSectionGUI(platform, m_SettingsExtensions[selectedPlatformValue], selectedPlatformValue, sectionIndex++);

                ResolutionSectionGUI(platform, m_SettingsExtensions[selectedPlatformValue], sectionIndex++);
                m_SplashScreenEditor.SplashSectionGUI(platform, m_SettingsExtensions[selectedPlatformValue], sectionIndex++);
                DebugAndCrashReportingGUI(platform, m_SettingsExtensions[selectedPlatformValue], sectionIndex++);
                OtherSectionGUI(platform, m_SettingsExtensions[selectedPlatformValue], sectionIndex++);
                PublishSectionGUI(platform, m_SettingsExtensions[selectedPlatformValue], sectionIndex++);

                PlayerSettingsAttributeSectionsGUI(platform.namedBuildTarget, m_SettingsExtensions[selectedPlatformValue], ref sectionIndex);

                EditorGUILayout.EndPlatformGrouping();

                serializedObject.ApplyModifiedProperties();

                if (hasPresetWindowClosed)
                {
                    if (!GetScriptCompilationSettings().Equals(m_ScriptCompilationSettingsBeforePreset))
                        SetReason(RecompileReason.presetChanged);

                    // The lists belong to the platform they were last drawn for, which can differ from the selected tab
                    if (!string.IsNullOrEmpty(lastNamedBuildTarget.TargetName))
                        ReloadScriptCompilationLists(lastNamedBuildTarget);
                    ReloadCachedStateAfterPreset();
                    OnPresetSelectorClosed();
                }
                else if (HasReasonToCompile())
                {
                    RecompileScripts();
                }
            }
            finally
            {
                EditorStyles.label.clipping = previousTextClipping;
            }
        }

        void DisplayBuildProfileHelpBoxIfNeeded()
        {
            if (playerSettingsType == PlayerSettingsType.Global && BuildProfileContext.activeProfile?.playerSettings != null)
            {
                GUILayout.BeginHorizontal(EditorStyles.helpBox);
                GUILayout.BeginVertical();
                GUILayout.Space(5);
                GUILayout.Label(EditorGUIUtility.GetHelpIcon(MessageType.Warning), GUILayout.ExpandWidth(false));
                GUILayout.EndVertical();
                GUILayout.Label(SettingsContentNonSearchable.globalPlayerSettingsInfo, EditorStyles.wordWrappedMiniLabel);
                GUILayout.BeginVertical();
                GUILayout.Space(5);
                if (GUILayout.Button(SettingsContentNonSearchable.globalPlayerSettingsInfoButton))
                    BuildPipeline.ShowBuildProfileWindow();
                GUILayout.Space(5);
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
            }
        }

        private void CommonSettings()
        {
            EditorGUILayout.PropertyField(m_CompanyName);
            EditorGUILayout.PropertyField(m_ProductName);
            EditorGUILayout.PropertyField(m_ApplicationBundleVersion, L10n.TextContent("Version", null, null, null));
            EditorGUILayout.Space();

            m_IconsEditor.LegacyIconSectionGUI();

            GUILayout.Space(3);

            Rect cursorPropertyRect = EditorGUILayout.GetControlRect(true, EditorGUI.kObjectFieldThumbnailHeight);
            EditorGUI.BeginProperty(cursorPropertyRect, SettingsContent.defaultCursor, m_DefaultCursor);
            m_DefaultCursor.objectReferenceValue = EditorGUI.ObjectField(cursorPropertyRect, SettingsContent.defaultCursor, m_DefaultCursor.objectReferenceValue, typeof(Texture2D), false);
            EditorGUI.EndProperty();

            Rect rect = EditorGUILayout.GetControlRect();
            rect = EditorGUI.PrefixLabel(rect, 0, SettingsContent.cursorHotspot);
            EditorGUI.PropertyField(rect, m_CursorHotspot, GUIContent.none);
        }

        public bool BeginSettingsBox(int nr, GUIContent header)
        {
            if (nr >= m_SectionAnimators.Count)
                m_SectionAnimators.Add(new AnimBool());
            bool enabled = GUI.enabled;
            GUI.enabled = true; // we don't want to disable the expand behavior
            EditorGUILayout.BeginVertical();
            Rect r = GUILayoutUtility.GetRect(20, 21);
            EditorGUI.BeginChangeCheck();
            bool expanded = EditorGUI.FoldoutTitlebar(r, header, m_SelectedSection.value == nr, true, EditorStyles.inspectorTitlebarFlat, EditorStyles.inspectorTitlebarText);
            if (EditorGUI.EndChangeCheck())
            {
                m_SelectedSection.value = (expanded ? nr : -1);
                GUIUtility.keyboardControl = 0;
            }
            m_SectionAnimators[nr].target = expanded;
            GUI.enabled = enabled;
            EditorGUI.indentLevel++;
            return EditorGUILayout.BeginFadeGroup(m_SectionAnimators[nr].faded);
        }

        public void EndSettingsBox()
        {
            EditorGUILayout.EndFadeGroup();
            EditorGUI.indentLevel--;
            EditorGUILayout.EndVertical();
        }

        internal void ShowSection(int sectionIndex)
        {
            m_SelectedSection.value = sectionIndex;
            for (int i = 0; i < m_SectionAnimators.Count; i++)
                m_SectionAnimators[i].value = i == sectionIndex;
        }

        public void ShowSharedNote()
        {
            GUILayout.Label(SettingsContentNonSearchable.sharedBetweenPlatformsInfo, EditorStyles.miniLabel);
        }

        internal static void ShowNoSettings()
        {
            GUILayout.Label(SettingsContentNonSearchable.notApplicableInfo, EditorStyles.miniLabel);
        }

        private static bool TargetSupportsOptionalBuiltinSplashScreen(BuildTargetGroup targetGroup, ISettingEditorExtension settingsExtension)
        {
            if (settingsExtension != null)
                return settingsExtension.CanShowUnitySplashScreen();

            return targetGroup == BuildTargetGroup.Standalone;
        }

        public void ResolutionSectionGUI(BuildPlatform platform, ISettingEditorExtension settingsExtension, int sectionIndex = 0)
        {
            NamedBuildTarget namedBuildTarget = platform.namedBuildTarget;
            if (BeginSettingsBox(sectionIndex, SettingsContent.resolutionPresentationTitle))
            {
                // PLEASE DO NOT COPY SETTINGS TO APPEAR MULTIPLE PLACES IN THE CODE! See top of file for more info.
                if (namedBuildTarget == NamedBuildTarget.Server)
                {
                    ShowNoSettings();
                    EditorGUILayout.Space();
                }
                else
                {
                    EditorGUILayout.LabelField(SettingsContent.resolutionTitle, EditorStyles.boldLabel);
                    if (SupportsRunInBackground(namedBuildTarget))
                        EditorGUILayout.PropertyField(m_RunInBackground, SettingsContent.runInBackground);

                    // Resolution itself
                    if (settingsExtension != null)
                    {
                        float h = EditorGUI.kSingleLineHeight;
                        float kLabelFloatMinW = EditorGUI.kLabelW + EditorGUIUtility.fieldWidth + EditorGUI.kSpacing;
                        float kLabelFloatMaxW = EditorGUI.kLabelW + EditorGUIUtility.fieldWidth + EditorGUI.kSpacing;
                        settingsExtension.ResolutionSectionGUI(h, kLabelFloatMinW, kLabelFloatMaxW);
                    }

                    if (namedBuildTarget == NamedBuildTarget.Standalone)
                    {

                        var fullscreenModes = new[] { FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen, FullScreenMode.MaximizedWindow, FullScreenMode.Windowed };
                        var fullscreenModeNames = new[] { SettingsContent.fullscreenWindow, SettingsContent.exclusiveFullscreen, SettingsContent.maximizedWindow, SettingsContentNonSearchable.windowed };
                        var fullscreenModeNew = FullScreenMode.FullScreenWindow;
                        using (var horizontal = new EditorGUILayout.HorizontalScope())
                        {
                            using (new EditorGUI.PropertyScope(horizontal.rect, GUIContent.none, m_FullscreenMode))
                            {
                                fullscreenModeNew = BuildEnumPopup(m_FullscreenMode, SettingsContent.fullscreenMode, fullscreenModes, fullscreenModeNames);
                            }
                        }

                        bool defaultIsFullScreen = fullscreenModeNew != FullScreenMode.Windowed;
                        m_ShowDefaultIsNativeResolution.target = defaultIsFullScreen;
                        if (EditorGUILayout.BeginFadeGroup(m_ShowDefaultIsNativeResolution.faded))
                            EditorGUILayout.PropertyField(m_DefaultIsNativeResolution, SettingsContent.defaultIsNativeResolution);
                        EditorGUILayout.EndFadeGroup();

                        m_ShowResolution.target = !(defaultIsFullScreen && m_DefaultIsNativeResolution.boolValue);
                        if (EditorGUILayout.BeginFadeGroup(m_ShowResolution.faded))
                        {
                            EditorGUI.BeginChangeCheck();
                            EditorGUILayout.PropertyField(m_DefaultScreenWidth, SettingsContent.defaultScreenWidth);
                            if (EditorGUI.EndChangeCheck() && m_DefaultScreenWidth.intValue < 1)
                                m_DefaultScreenWidth.intValue = 1;

                            EditorGUI.BeginChangeCheck();
                            EditorGUILayout.PropertyField(m_DefaultScreenHeight, SettingsContent.defaultScreenHeight);
                            if (EditorGUI.EndChangeCheck() && m_DefaultScreenHeight.intValue < 1)
                                m_DefaultScreenHeight.intValue = 1;
                        }
                        EditorGUILayout.EndFadeGroup();
                    }

                    if (namedBuildTarget == NamedBuildTarget.Standalone &&
                        BuildTargetDiscovery.TryGetProperties(platform.defaultTarget, out IGraphicsPlatformProperties properties) &&
                        (properties?.RetinaSupport ?? false))
                        EditorGUILayout.PropertyField(m_MacRetinaSupport, SettingsContent.macRetinaSupport);

                    if (settingsExtension != null && settingsExtension.SupportsOrientation())
                    {
                        EditorGUILayout.LabelField(SettingsContent.orientationTitle, EditorStyles.boldLabel);

                        EditorGUILayout.PropertyField(m_DefaultScreenOrientation, SettingsContent.defaultScreenOrientation);

                        if (m_DefaultScreenOrientation.enumValueIndex == (int)UIOrientation.AutoRotation)
                        {
                            if (settingsExtension != null)
                                settingsExtension.AutoRotationSectionGUI();

                            EditorGUI.indentLevel++;

                            EditorGUILayout.LabelField(SettingsContent.allowedOrientationTitle, EditorStyles.boldLabel);

                            bool somethingAllowed = m_AllowedAutoRotateToPortrait.boolValue
                                || m_AllowedAutoRotateToPortraitUpsideDown.boolValue
                                || m_AllowedAutoRotateToLandscapeRight.boolValue
                                || m_AllowedAutoRotateToLandscapeLeft.boolValue;

                            if (!somethingAllowed)
                            {
                                m_AllowedAutoRotateToPortrait.boolValue = true;
                                Debug.LogError("All orientations are disabled. Allowing portrait");
                            }

                            EditorGUILayout.PropertyField(m_AllowedAutoRotateToPortrait, SettingsContent.allowedAutoRotateToPortrait);
                            EditorGUILayout.PropertyField(m_AllowedAutoRotateToPortraitUpsideDown, SettingsContent.allowedAutoRotateToPortraitUpsideDown);
                            EditorGUILayout.PropertyField(m_AllowedAutoRotateToLandscapeRight, SettingsContent.allowedAutoRotateToLandscapeRight);
                            EditorGUILayout.PropertyField(m_AllowedAutoRotateToLandscapeLeft, SettingsContent.allowedAutoRotateToLandscapeLeft);

                            EditorGUI.indentLevel--;
                        }
                    }

                    if (namedBuildTarget == NamedBuildTarget.iOS)
                    {
                        EditorGUILayout.LabelField(SettingsContent.multitaskingSupportTitle, EditorStyles.boldLabel);
                        EditorGUILayout.PropertyField(m_UIRequiresFullScreen, SettingsContent.UIRequiresFullScreen);
                        EditorGUILayout.PropertyField(m_IOSMinimumWindowWidth, SettingsContent.iOSMinimumWindowWidth);
                        EditorGUILayout.PropertyField(m_IOSMinimumWindowHeight, SettingsContent.iOSMinimumWindowHeight);
                        EditorGUILayout.Space();

                        EditorGUILayout.LabelField(SettingsContent.statusBarTitle, EditorStyles.boldLabel);
                        EditorGUILayout.PropertyField(m_UIStatusBarHidden, SettingsContent.UIStatusBarHidden);
                        EditorGUILayout.PropertyField(m_UIStatusBarStyle, SettingsContent.UIStatusBarStyle);
                        EditorGUILayout.Space();
                    }

                    EditorGUILayout.Space();

                    // Standalone Player
                    if (namedBuildTarget == NamedBuildTarget.Standalone)
                    {
                        EditorGUILayout.LabelField(SettingsContent.standalonePlayerOptionsTitle, EditorStyles.boldLabel);

                        EditorGUILayout.PropertyField(m_UsePlayerLog, SettingsContent.usePlayerLog);

                        EditorGUILayout.PropertyField(m_ResizableWindow, SettingsContent.resizableWindow);

                        EditorGUILayout.PropertyField(m_VisibleInBackground, SettingsContent.visibleInBackground);

                        EditorGUILayout.PropertyField(m_AllowFullscreenSwitch, SettingsContent.allowFullscreenSwitch);

                        EditorGUILayout.PropertyField(m_ForceSingleInstance, SettingsContent.forceSingleInstance);
                        EditorGUILayout.PropertyField(m_UseFlipModelSwapchain, SettingsContent.useFlipModelSwapChain);

                        if (!PlayerSettings.useFlipModelSwapchain)
                        {
                            EditorGUILayout.HelpBox(SettingsContentNonSearchable.flipModelSwapChainWarning.text, MessageType.Warning, true);
                        }

                        EditorGUILayout.Space();
                    }

                    // integrated gpu color/depth bits setup
                    if (BuildTargetDiscovery.PlatformGroupHasFlag(namedBuildTarget.ToBuildTargetGroup(), TargetAttributes.HasIntegratedGPU))
                    {
                        // iOS, while supports 16bit FB through GL interface, use 32bit in hardware, so there is no need in 16bit
                        if (namedBuildTarget != NamedBuildTarget.iOS &&
                            namedBuildTarget != NamedBuildTarget.tvOS)
                        {
                            EditorGUILayout.PropertyField(m_Use32BitDisplayBuffer, SettingsContent.use32BitDisplayBuffer);
                        }

                        EditorGUILayout.PropertyField(m_DisableDepthAndStencilBuffers, SettingsContent.disableDepthAndStencilBuffers);
                        EditorGUILayout.PropertyField(m_PreserveFramebufferAlpha, SettingsContent.preserveFramebufferAlpha);
                    }

                    ShowSharedNote();
                }
            }
            EndSettingsBox();
        }

        // Checks if the GraphicsDeviceType is deprecated
        static private bool IsGraphicsDeviceTypeDeprecated(BuildTarget target, GraphicsDeviceType graphicsDeviceType)
        {
            switch (graphicsDeviceType)
            {
                case GraphicsDeviceType.PlayStation5: return true;
                case GraphicsDeviceType.OpenGLCore: return target == BuildTarget.StandaloneWindows || target == BuildTarget.StandaloneWindows64;
                default: return false;
            }
        }

        static private GraphicsDeviceType RecommendedGraphicsDeviceTypeFromDeprecated(BuildTarget target, GraphicsDeviceType graphicsDeviceType)
        {
            switch (graphicsDeviceType)
            {
                case GraphicsDeviceType.PlayStation5: return GraphicsDeviceType.PlayStation5NGGC;
                case GraphicsDeviceType.OpenGLCore: return target == BuildTarget.StandaloneWindows || target == BuildTarget.StandaloneWindows64 ?
                        GraphicsDeviceType.Vulkan : graphicsDeviceType;
                default: return graphicsDeviceType;
            }
        }

        // Checks if the GraphicsDeviceType is experimental
        static private bool IsGraphicsDeviceTypeExperimental(BuildTarget target, GraphicsDeviceType graphicsDeviceType)
        {
            return false;
        }

        // Combined device type and UGK flag for representing UGK / non-UGK variants of the same API
        private struct GraphicsAPIEntry
        {
            public GraphicsDeviceType api;
            public bool ugkEnabled;

            public GraphicsAPIEntry(GraphicsDeviceType api, bool ugkEnabled) { this.api = api; this.ugkEnabled = ugkEnabled; }
        }

        private List<GraphicsAPIEntry> BuildGraphicsAPIEntryList(BuildTarget target)
        {
            var apis = m_CurrentTarget.GetGraphicsAPIsWithUGKVariants_Internal(target);
            var ugkFlags = m_CurrentTarget.GetGraphicsAPIUGKFlags_Internal(target);
            var list = new List<GraphicsAPIEntry>();
            if (apis != null)
            {
                for (int i = 0; i < apis.Length; ++i)
                    list.Add(new GraphicsAPIEntry(apis[i], ugkFlags != null && i < ugkFlags.Length && ugkFlags[i] != 0));
            }
            return list;
        }

        private void SetGraphicsAPIEntries(BuildTarget target, List<GraphicsAPIEntry> entries, bool shouldSync)
        {
            var apis = new GraphicsDeviceType[entries.Count];
            var ugkFlags = new int[entries.Count];
            for (int i = 0; i < entries.Count; ++i)
            {
                apis[i] = entries[i].api;
                ugkFlags[i] = entries[i].ugkEnabled ? 1 : 0;
            }
            m_CurrentTarget.SetGraphicsAPIs_Internal(target, apis, ugkFlags, shouldSync);
        }

        private GraphicsDeviceType? ResolveEditorGraphicsAPI(BuildTarget target, List<GraphicsAPIEntry> entries)
        {
            if (entries != null)
            {
                // Return the first non-UGK entry in the graphics API list
                foreach (var entry in entries)
                {
                    if (!entry.ugkEnabled)
                        return entry.api;
                }
            }

            // Fallback to the default graphics API if there are no entries in the list
            var platformAutomaticAPIs = m_CurrentTarget.GetPlatformAutomaticGraphicsAPIsList(target);
            if (platformAutomaticAPIs != null && platformAutomaticAPIs.Length > 0)
                return platformAutomaticAPIs[0];
            return null;
        }

        private static bool GraphicsAPIListContainsAPI(ReorderableList list, GraphicsDeviceType api)
        {
            return list.list is List<GraphicsAPIEntry> entries && entries.Exists(e => e.api == api);
        }

        // UGK variants are represented by a "(Graphics Kernel)" suffix in the string.
        // We also advertise UGK as experimental. Note that this is different than an experimental graphics API.
        static private string GraphicsAPIEntryToString(BuildTarget target, GraphicsAPIEntry entry)
        {
            var name = GraphicsDeviceTypeToString(target, entry.api);
            return entry.ugkEnabled ? name + " - Graphics Kernel (Experimental)" : name;
        }

        // userData for the add API dropdown.
        private sealed class AddGraphicsAPIMenuData
        {
            public BuildTarget target;
            public GraphicsAPIEntry[] candidates; // There can be multiple candidates that differ based on UGK flag.
        }

        // Converts a GraphicsDeviceType to a string, along with visual modifiers for given target platform
        static private string GraphicsDeviceTypeToString(BuildTarget target, GraphicsDeviceType graphicsDeviceType)
        {
            if (graphicsDeviceType != GraphicsDeviceType.WebGPU && target == BuildTarget.WebGL)
            {
                return "WebGL 2";
            }

            if (IsGraphicsDeviceTypeDeprecated(target, graphicsDeviceType))
                return graphicsDeviceType.ToString() + " (Deprecated)";
            else if (IsGraphicsDeviceTypeExperimental(target, graphicsDeviceType))
            {
                return graphicsDeviceType.ToString() + " (Experimental)";
            }

            return graphicsDeviceType.ToString();
        }

        private void AddGraphicsDeviceMenuSelected(object userData, string[] options, int selected)
        {
            var data = (AddGraphicsAPIMenuData)userData;
            var entries = BuildGraphicsAPIEntryList(data.target);
            entries.Add(data.candidates[selected]);
            SetGraphicsAPIEntries(data.target, entries, true);
            OnTargetObjectChangedDirectly();
        }

        private void AddGraphicsDeviceElement(BuildTarget target, Rect rect, ReorderableList list)
        {
            GraphicsDeviceType[] availableDevices = PlayerSettings.GetSupportedGraphicsAPIs(target);

            if (availableDevices == null || availableDevices.Length == 0)
                return;

            //As part of OpenGL deprection from MacOS, hide the option of adding OpenGL
            if (target == BuildTarget.StandaloneOSX)
            {
#pragma warning disable UAC2001 // Avoid Linq
                var availableDeviceList = availableDevices.ToList();
#pragma warning restore UAC2001
                availableDeviceList.Remove(GraphicsDeviceType.OpenGLCore);
                availableDevices = availableDeviceList.ToArray();
            }

            var currentEntries = list.list as List<GraphicsAPIEntry>;

            // Query the list of UGK capable graphics APIs and add an element for both the UGK and non-UGK API variants.
            GraphicsDeviceType[] ugkCapable = PlayerSettings.GetUGKCapableGraphicsAPIs(target) ?? Array.Empty<GraphicsDeviceType>();
            var candidates = new List<GraphicsAPIEntry>();
            foreach (var device in availableDevices)
            {
                candidates.Add(new GraphicsAPIEntry(device, false));
                // Check if there is also a UGK variant and add it to the list of candidates
                if (Array.IndexOf(ugkCapable, device) >= 0)
                    candidates.Add(new GraphicsAPIEntry(device, true));
            }

            var names = new string[candidates.Count];
            var enabled = new bool[candidates.Count];
            for (int i = 0; i < candidates.Count; ++i)
            {
                var candidate = candidates[i];
                names[i] = L10n.Tr(GraphicsAPIEntryToString(target, candidate), null);
                // Check UGK flag when determining if the API is already enabled
                enabled[i] = currentEntries == null || !currentEntries.Exists(e => e.api == candidate.api && e.ugkEnabled == candidate.ugkEnabled);
            }

            var data = new AddGraphicsAPIMenuData { target = target, candidates = candidates.ToArray() };
            EditorUtility.DisplayCustomMenu(rect, names, enabled, null, AddGraphicsDeviceMenuSelected, data);
        }

        private bool CanRemoveGraphicsDeviceElement(BuildTarget target, ReorderableList list)
        {
            // don't allow removing the last API
            if (list.list.Count < 2)
                return false;

            // Only the platform the editor runs on needs a non-UGK entry
            if (!WillEditorUseFirstGraphicsAPI(target))
                return true;

            // We can't inspect the entries in these cases so don't try to check for UGK flags
            if (!(list.list is List<GraphicsAPIEntry> entries) || list.index < 0 || list.index >= entries.Count)
                return true;

            // We can always remove a UGK entry
            if (entries[list.index].ugkEnabled)
                return true;

            // There needs to be atleast one non-UGK entry in the graphics API list for Editor platforms
            int nonUGKCount = 0;
            foreach (var entry in entries)
            {
                if (!entry.ugkEnabled)
                    ++nonUGKCount;
            }
            return nonUGKCount >= 2;
        }

        private bool CheckRemoveFallbackGraphicsDeviceElement(GraphicsDeviceType removed, BuildTarget target, ReorderableList list)
        {
            bool isWindows = ((target == BuildTarget.StandaloneWindows) || (target == BuildTarget.StandaloneWindows64));
            bool isUWP = (target == BuildTarget.WSAPlayer);

            bool fallbackWindows = ((isUWP || isWindows) && (removed == GraphicsDeviceType.Direct3D11));
            bool fallbackAndroid = ((target == BuildTarget.Android) && (removed == GraphicsDeviceType.OpenGLES3));

            if (fallbackWindows || fallbackAndroid)
            {
                string text = $"It is recommended to keep {GraphicsDeviceTypeToString(target, removed)} as a fallback graphics API. Removing this from the list may prevent the application from running on older and lower-end devices.";
                var result = EditorUtility.DisplayDialog("Removing fallback graphics API", text, "Proceed", "Cancel");
                return result;
            }
            return true;
        }

        private void RemoveGraphicsDeviceElement(BuildTarget target, ReorderableList list)
        {
            // Edit displayed entries in-place to preserve the UGK flag.
            var entries = list.list as List<GraphicsAPIEntry>;
            if (entries == null)
                return;
            // don't allow removing the last API
            if (entries.Count < 2)
            {
                EditorApplication.Beep();
                return;
            }

            var removedElement = entries[list.index];
            if (CheckRemoveFallbackGraphicsDeviceElement(removedElement.api, target, list))
            {
                var newEntries = new List<GraphicsAPIEntry>(entries);
                newEntries.RemoveAt(list.index);

                bool firstAPIDifferent = ResolveEditorGraphicsAPI(target, newEntries) != ResolveEditorGraphicsAPI(target, entries);
                ApplyChangedGraphicsAPIList(target, newEntries, firstAPIDifferent);
            }
        }

        private void ReorderGraphicsDeviceElement(BuildTarget target, ReorderableList list)
        {
            var previousEntries = BuildGraphicsAPIEntryList(target);
            var entries = new List<GraphicsAPIEntry>((List<GraphicsAPIEntry>)list.list);
            var currentDevice = SystemInfo.graphicsDeviceType;

            // Check if the API has changed in case we need to prompt a restart.
            var editorAPI = ResolveEditorGraphicsAPI(target, entries);
            var firstAPIDifferent = ResolveEditorGraphicsAPI(target, previousEntries) != editorAPI;
            var requiresRestart = editorAPI != currentDevice;

            ApplyChangedGraphicsAPIList(target, entries, firstAPIDifferent && requiresRestart);
        }

        // these two methods are needed for cases when you want to take some action depending on user choice
        // as changing graphics api will call GUIUtility.ExitGUI

        private struct ChangeGraphicsApiAction
        {
            public readonly bool changeList, reloadGfx;
            public ChangeGraphicsApiAction(bool doChange, bool doReload) { changeList = doChange; reloadGfx = doReload; }
        }
        private ChangeGraphicsApiAction CheckApplyGraphicsAPIList(BuildTarget target, bool firstEntryChanged, bool cancelAPIChange)
        {
            // If we're changing the first API for relevant editor, this will cause editor to switch: ask for scene save & confirmation
            // Also check if the current Player Settings are of the active build platform. If not, we simply dirty the value (which is handled elsewhere) and request a restart when changing the active build profile.
            if (firstEntryChanged && WillEditorUseFirstGraphicsAPI(target) && IsActivePlayerSettingsEditor())
            {
                // If we have dirty scenes we need to save or discard changes before we restart editor.
                // Otherwise user will get a dialog later on where they can click cancel and put editor in a bad device state.
                var dirtyScenes = new List<Scene>();
                for (int i = 0; i < EditorSceneManager.sceneCount; ++i)
                {
                    var scene = EditorSceneManager.GetSceneAt(i);
                    if (scene.isDirty)
                        dirtyScenes.Add(scene);
                }
                if (dirtyScenes.Count != 0)
                {
                    var result = EditorUtility.DisplayDialogComplex("Changing editor graphics API",
                        "You've changed the active graphics API. This requires a restart of the Editor. Do you want to save the Scene when restarting?",
                        "Save and Restart", cancelAPIChange ? "Cancel Changing API" : "Restart Later", "Discard Changes and Restart");

                    switch (result)
                    {
                    case 0: // Save scene changes and restart
                        bool restart = true;
                        for (int i = 0; i < dirtyScenes.Count; ++i)
                        {
                            var saved = EditorSceneManager.SaveScene(dirtyScenes[i]);
                            if (!saved)
                            {
                                restart = false;
                            }
                        }
                        return new ChangeGraphicsApiAction(restart, restart);

                    case 2: // Discard scene changes and restart
                        for (int i = 0; i < dirtyScenes.Count; ++i)
                            EditorSceneManager.ClearSceneDirtiness(dirtyScenes[i]);

                        return new ChangeGraphicsApiAction(true, true);

                    case 1: // Cancel Changing API or Restart Later
                    default:
                        if (cancelAPIChange)
                            return new ChangeGraphicsApiAction(false, false);
                        else
                            return new ChangeGraphicsApiAction(true, false);
                    }
                }
                else
                {
                    var result = EditorUtility.DisplayDialogComplex("Changing editor graphics API",
                        "You've changed the active graphics API. This requires a restart of the Editor.",
                        "Restart Editor", "Cancel API Change", "Restart Later");

                    return result switch
                    {
                        // EditorUtility.DisplayDialogComplex() is Ok->Cancel->Alt:
                        // Keep changes and restart now
                        0 => new ChangeGraphicsApiAction(true, true),
                        // Keep changes but restart later
                        2 => new ChangeGraphicsApiAction(true, false),
                        // Cancel and revert changes
                        _ => new ChangeGraphicsApiAction(false, false),
                    };
                }
            }
            else
            {
                return new ChangeGraphicsApiAction(true, false);
            }
        }

        private void ApplyChangeGraphicsApiAction(BuildTarget target, List<GraphicsAPIEntry> entries, ChangeGraphicsApiAction action, bool skipRemoveCached)
        {
            isAutoGraphicsAPITouched = true;
            if (action.changeList)
            {
                SetGraphicsAPIEntries(target, entries, true);
                OnTargetObjectChangedDirectly();
            }
            else if (!skipRemoveCached)
            {
                m_GraphicsDeviceLists.Remove(target); // we cancelled the list change, so remove the cached one
            }

            if (action.reloadGfx)
            {
                EditorApplication.RequestCloseAndRelaunchWithCurrentArguments();
                GUIUtility.ExitGUI();
            }
        }

        private void ApplyChangedGraphicsAPIList(BuildTarget target, List<GraphicsAPIEntry> entries, bool firstEntryChanged)
        {
            ChangeGraphicsApiAction action = CheckApplyGraphicsAPIList(target, firstEntryChanged, true);
            ApplyChangeGraphicsApiAction(target, entries, action, false);
        }

        private void DrawGraphicsDeviceElement(BuildTarget target, Rect rect, int index, bool selected, bool focused)
        {
            var entry = (GraphicsAPIEntry)m_GraphicsDeviceLists[target].list[index];

            GUI.Label(rect, GraphicsAPIEntryToString(target, entry), EditorStyles.label);
        }

        private static bool WillEditorUseFirstGraphicsAPI(BuildTarget targetPlatform)
        {
            return
                Application.platform == RuntimePlatform.WindowsEditor && targetPlatform == BuildTarget.StandaloneWindows ||
                Application.platform == RuntimePlatform.LinuxEditor && targetPlatform == BuildTarget.StandaloneLinux64 ||
                Application.platform == RuntimePlatform.OSXEditor && targetPlatform == BuildTarget.StandaloneOSX;
        }

        private bool CheckApplyGraphicsJobsModeChange(BuildTarget target)
        {
            bool doRestart = false;

            if (WillEditorUseFirstGraphicsAPI(target))
            {
                // If we have dirty scenes we need to save or discard changes before we restart editor.
                // Otherwise user will get a dialog later on where they can click cancel and put editor in a bad device state.
                var dirtyScenes = new List<Scene>();
                for (int i = 0; i < EditorSceneManager.sceneCount; ++i)
                {
                    var scene = EditorSceneManager.GetSceneAt(i);
                    if (scene.isDirty)
                        dirtyScenes.Add(scene);
                }
                if (dirtyScenes.Count != 0)
                {
                    var result = EditorUtility.DisplayDialogComplex("Changing editor graphics jobs mode",
                        "You've changed the active graphics jobs mode. This requires a restart of the Editor. Do you want to save the Scene when restarting?",
                        "Save and Restart", "Cancel Changing API", "Discard Changes and Restart");
                    if (result == 1)
                    {
                        doRestart = false; // Cancel was selected
                    }
                    else
                    {
                        doRestart = true;
                        if (result == 0) // Save and Restart was selected
                        {
                            for (int i = 0; i < dirtyScenes.Count; ++i)
                            {
                                var saved = EditorSceneManager.SaveScene(dirtyScenes[i]);
                                if (saved == false)
                                {
                                    doRestart = false;
                                }
                            }
                        }
                        else // Discard Changes and Restart was selected
                        {
                            for (int i = 0; i < dirtyScenes.Count; ++i)
                                EditorSceneManager.ClearSceneDirtiness(dirtyScenes[i]);
                        }
                    }
                }
                else
                {
                    doRestart = EditorUtility.DisplayDialog("Changing editor graphics jobs mode",
                        "You've changed the active graphics jobs mode. This requires a restart of the Editor.",
                        "Restart Editor", "Restart Later");
                }

            }
            return doRestart;
        }

        void OpenGLES31OptionsGUI(BuildTargetGroup targetGroup, BuildTarget targetPlatform)
        {
            // ES3.1 options only applicable on some platforms now
            var hasES31Options = (targetGroup == BuildTargetGroup.Android);
            if (!hasES31Options)
                return;

            var apis = m_CurrentTarget.GetGraphicsAPIs_Internal(targetPlatform);
            // only available if we include ES3
            var hasMinES3 = apis.Contains(GraphicsDeviceType.OpenGLES3);
            if (!hasMinES3)
                return;

            var rect = EditorGUILayout.GetControlRect();
            var label = EditorGUI.BeginProperty(rect, SettingsContent.useGLES30Shaders, m_RequireES31);
            EditorGUI.BeginChangeCheck();
            bool useES30 = EditorGUI.Toggle(rect, label, !m_RequireES31.boolValue);
            if (EditorGUI.EndChangeCheck())
                m_RequireES31.boolValue = !useES30;
            EditorGUI.EndProperty();

            EditorGUILayout.PropertyField(m_RequireES31AEP, SettingsContent.requireAEP);
            EditorGUILayout.PropertyField(m_RequireES32, SettingsContent.require32);
        }

        void ExclusiveGraphicsAPIsGUI(BuildTarget targetPlatform, string displayTitle)
        {
            EditorGUI.BeginChangeCheck();
            GraphicsDeviceType[] currentDevices = m_CurrentTarget.GetGraphicsAPIs_Internal(targetPlatform);
            GraphicsDeviceType[] availableDevices = PlayerSettings.GetSupportedGraphicsAPIs(targetPlatform);

            GUIContent[] names = new GUIContent[availableDevices.Length];
            for (int i = 0; i < availableDevices.Length; ++i)
            {
                names[i] = L10n.TextContent(GraphicsDeviceTypeToString(targetPlatform, availableDevices[i]), null, null, null);
            }

            GraphicsDeviceType selected = BuildEnumPopup(L10n.TextContent(displayTitle, null, null, null), currentDevices[0], availableDevices, names);
            if (EditorGUI.EndChangeCheck() && selected != currentDevices[0])
            {
                Undo.RecordObject(target, SettingsContent.undoChangedGraphicsAPIString);
                m_CurrentTarget.SetGraphicsAPIs_Internal(targetPlatform, new GraphicsDeviceType[] { selected }, true);
                OnTargetObjectChangedDirectly();
            }

            if (IsGraphicsDeviceTypeDeprecated(targetPlatform, selected))
            {
                GraphicsDeviceType recommendedAPI = RecommendedGraphicsDeviceTypeFromDeprecated(targetPlatform, selected);
                string text = $"The Graphics API has been deprecated and will be removed in a future version. Use {GraphicsDeviceTypeToString(targetPlatform, recommendedAPI)} instead.";
                EditorGUILayout.HelpBox(L10n.Tr(text, null), MessageType.Info, true);
            }
        }

        void SetUseDefaultGraphicsAPIsWithTelemetry(BuildTarget targetPlatform, bool useDefault)
        {
            var previous = m_CurrentTarget.GetUseDefaultGraphicsAPIs_Internal(targetPlatform);
            m_CurrentTarget.SetUseDefaultGraphicsAPIs_Internal(targetPlatform, useDefault);
            if (useDefault != previous)
                BuildSettingsAnalytics.SendSettingChanged("auto_graphics_api", useDefault, targetPlatform);
        }

        void GraphicsAPIsGUIOnePlatform(BuildTargetGroup targetGroup, BuildTarget targetPlatform, GUIContent platformTitleContent)
        {
            if (IsPreset())
                return;

            GraphicsDeviceType[] availableDevices = PlayerSettings.GetSupportedGraphicsAPIs(targetPlatform);
            // If there is a single API that is UGK capable, we will still show a list as we can select API + API (UGK).
            GraphicsDeviceType[] ugkCapableDevices = PlayerSettings.GetUGKCapableGraphicsAPIs(targetPlatform) ?? Array.Empty<GraphicsDeviceType>();
            if (availableDevices == null || availableDevices.Length + ugkCapableDevices.Length < 2)
                return;



            string displayTitle = String.Empty;
            if (platformTitleContent != null)
            {
                displayTitle = platformTitleContent.text;
                if (displayTitle.StartsWith("Auto "))
                    displayTitle = displayTitle.Substring(5);
            }

            if (targetPlatform == BuildTarget.PS5)
            {
                ExclusiveGraphicsAPIsGUI(targetPlatform, displayTitle);
                return;
            }

            var devicesList = BuildGraphicsAPIEntryList(targetPlatform);
            // create reorderable list for this target if needed
            if (!m_GraphicsDeviceLists.ContainsKey(targetPlatform))
            {
                var rlist = new ReorderableList(devicesList, typeof(GraphicsAPIEntry), true, true, true, true);
                rlist.onAddDropdownCallback = (rect, list) => AddGraphicsDeviceElement(targetPlatform, rect, list);
                rlist.onCanRemoveCallback = (list) => CanRemoveGraphicsDeviceElement(targetPlatform, list);
                rlist.onRemoveCallback = (list) => RemoveGraphicsDeviceElement(targetPlatform, list);
                rlist.onReorderCallback = (list) => ReorderGraphicsDeviceElement(targetPlatform, list);
                rlist.drawElementCallback = (rect, index, isActive, isFocused) => DrawGraphicsDeviceElement(targetPlatform, rect, index, isActive, isFocused);
                rlist.drawHeaderCallback = (rect) => GUI.Label(rect, displayTitle, EditorStyles.label);
                rlist.elementHeight = 16;

                m_GraphicsDeviceLists.Add(targetPlatform, rlist);
            }

            var deviceList = m_GraphicsDeviceLists[targetPlatform];
            GraphicsDeviceType? selectedDevice = ResolveEditorGraphicsAPI(targetPlatform, deviceList.list as List<GraphicsAPIEntry>);
            var currentDevice = SystemInfo.graphicsDeviceType;
            bool firstAPIDifferent = currentDevice != selectedDevice;

            // toggle for automatic API selection
            EditorGUI.BeginChangeCheck();
            var storedAutomatic = m_CurrentTarget.GetUseDefaultGraphicsAPIs_Internal(targetPlatform);
            var toggledAutomatic = EditorGUILayout.Toggle(platformTitleContent ?? GUIContent.none, storedAutomatic);

            if (EditorGUI.EndChangeCheck())
            {
                if (IsActivePlayerSettingsEditor() && WillEditorUseFirstGraphicsAPI(targetPlatform))
                {
                    if (toggledAutomatic)
                    {
                        // if automatic graphics API is checked
                        // then the selected device is the first in the list automatic Graphics API devices for this platform
                        var platformAutomaticAPIs = m_CurrentTarget.GetPlatformAutomaticGraphicsAPIsList(targetPlatform);
                        if (platformAutomaticAPIs.Length > 0)
                        {
                            selectedDevice = platformAutomaticAPIs[0];
                        }
                    }

                    if (currentDevice != selectedDevice)
                    {
                        // Initialize the restart action as "Cancel" (has the value of "1" in the dialog)
                        var doRestart = 1;

                        // if the first API listed after unchecking the automatic API checkbox is different from the stored value of the flag,
                        // trigger a restart prompt
                        // If we have dirty scenes we need to save or discard changes *before* we restart editor.
                        // Otherwise user will get a dialog later on where they can click cancel and put editor in a bad device state.
                        var dirtyScenes = new List<Scene>();
                        for (int i = 0; i < EditorSceneManager.sceneCount; ++i)
                        {
                            var scene = EditorSceneManager.GetSceneAt(i);
                            if (scene.isDirty)
                                dirtyScenes.Add(scene);
                        }
                        if (dirtyScenes.Count != 0)
                        {
                            var doSaveScene = EditorUtility.DisplayDialogComplex(
                                "Changing editor graphics API",
                                "You've changed the active graphics API. This requires a restart of the Editor.  Do you want to save the Scene when restarting?",
                                "Save and Restart", "Cancel Changing API", "Discard Changes and Restart");

                            if (doSaveScene != 1) // The selected option is "Save and Restart" (0) or "Discard Changes and Restart" (2)
                            {
                                // both cases require a restart
                                doRestart = 0;

                                if (doSaveScene == 0) // Save and Restart was selected
                                {
                                    for (int i = 0; i < dirtyScenes.Count; ++i)
                                    {
                                        EditorSceneManager.SaveScene(dirtyScenes[i]);
                                    }
                                }
                                else // Discard Changes and Restart was selected
                                {
                                    for (int i = 0; i < dirtyScenes.Count; ++i)
                                        EditorSceneManager.ClearSceneDirtiness(dirtyScenes[i]);
                                }
                            }
                        }
                        else // no dirty scenes to handle
                        {
                            doRestart = EditorUtility.DisplayDialogComplex(
                                "Changing editor graphics API",
                                "You've changed the active graphics API. This requires a restart of the Editor.",
                                "Restart Editor", "Cancel API Change", "Restart Later");
                        }

                        if (doRestart != 1) // The option selected is "Restart Editor" (0) or "Restart Later" (2)
                        {
                            isAutoGraphicsAPITouched = true;
                            // if restart = 0 (restart now), or 2 (restart later), we update the setting value.
                            Undo.RecordObject(target, SettingsContent.undoChangedGraphicsAPIString);
                            SetUseDefaultGraphicsAPIsWithTelemetry(targetPlatform, toggledAutomatic);

                            // we need to update the APIs list when we toggle automatic graphics API
                            SetGraphicsAPIEntries(targetPlatform, (List<GraphicsAPIEntry>)deviceList.list, firstAPIDifferent);

                            OnTargetObjectChangedDirectly();

                            if (doRestart == 0)  // restart now
                            {

                                EditorApplication.RequestCloseAndRelaunchWithCurrentArguments();
                                GUIUtility.ExitGUI();
                            }
                        }
                    }
                    else // if the first API listed after unchecking the automatic API checkbox is not different from the API
                         // set the value of Default Graphics API (users could still choose DX12 without checking Automatic Graphics API)
                    {
                        Undo.RecordObject(target, SettingsContent.undoChangedGraphicsAPIString);
                        SetUseDefaultGraphicsAPIsWithTelemetry(targetPlatform, toggledAutomatic);
                        OnTargetObjectChangedDirectly();
                    }
                }
                else // if not active build profile and not an editor platform, we don't check for restarts, just store the value
                {
                    Undo.RecordObject(target, SettingsContent.undoChangedGraphicsAPIString);
                    SetUseDefaultGraphicsAPIsWithTelemetry(targetPlatform, toggledAutomatic);
                    OnTargetObjectChangedDirectly();
                }
            }

            if (isAutoGraphicsAPITouched && selectedDevice != null && firstAPIDifferent && WillEditorUseFirstGraphicsAPI(targetPlatform) && IsActivePlayerSettingsEditor())
            {
                string text = $"Auto Graphics API was changed, but requires an Editor restart to take Effect. The Editor will restart using {GraphicsDeviceTypeToString(targetPlatform, (GraphicsDeviceType)selectedDevice)}";
                EditorGUILayout.HelpBox(text, MessageType.Warning, true);
            }

            EditorGUI.BeginDisabledGroup(toggledAutomatic);

            // graphics API list if not automatic
            // note that editor will use first item, when we're in standalone settings
            if (WillEditorUseFirstGraphicsAPI(targetPlatform))
            {
                EditorGUILayout.HelpBox(SettingsContentNonSearchable.recordingInfo.text, MessageType.Info, true);
            }
            else
            {
                EditorGUILayout.HelpBox(SettingsContentNonSearchable.playerOnlyGraphicsAPIInfo.text, MessageType.Info, true);
            }

            // If there is a UGK entry in the device list, display a helpbox message.
            if (devicesList.Exists(entry => entry.ugkEnabled))
            {
                // Different message based on if it is a editor platform or player-only build
                var graphicsKernelMessage = WillEditorUseFirstGraphicsAPI(targetPlatform) ? SettingsContentNonSearchable.graphicsKernelExperimentalEditorMessage : SettingsContentNonSearchable.graphicsKernelExperimentalMessage;
                EditorGUILayout.HelpBox(graphicsKernelMessage.text, MessageType.Info, true);
            }

            if (targetPlatform == BuildTarget.StandaloneOSX && GraphicsAPIListContainsAPI(m_GraphicsDeviceLists[BuildTarget.StandaloneOSX], GraphicsDeviceType.OpenGLCore))
            {
                EditorGUILayout.HelpBox(SettingsContentNonSearchable.appleSiliconOpenGLWarning.text, MessageType.Warning, true);
            }

            DoLayoutListIndented(deviceList);

            // Entities Graphics does not support Web platforms, so no need to check
            if (targetPlatform != BuildTarget.WebGL)
            {
                // When EG/GRD unification is done, EG will no longer support GLES
                bool isEntitiesGraphicsPackageInstalled = UnityEditor.PackageManager.PackageInfo.IsPackageRegistered("com.unity.entities.graphics");
                bool deviceListContainsGLES = GraphicsAPIListContainsAPI(deviceList, GraphicsDeviceType.OpenGLES3);
                if (isEntitiesGraphicsPackageInstalled && deviceListContainsGLES)
                {
                    EditorGUILayout.HelpBox(SettingsContentNonSearchable.glesWithEntitiesGraphicsDeprecationMessage.text,
                        MessageType.Warning, true);
                }
            }

            bool containsDeprecatedAPIs = devicesList.Exists(entry => IsGraphicsDeviceTypeDeprecated(targetPlatform, entry.api));
            if (containsDeprecatedAPIs)
                EditorGUILayout.HelpBox(SettingsContentNonSearchable.graphicsAPIDeprecationMessage.text, MessageType.Warning, true);

            //@TODO: undo

            EditorGUI.EndDisabledGroup();

            // ES3.1 options
            OpenGLES31OptionsGUI(targetGroup, targetPlatform);
        }

        void GraphicsAPIsGUI(BuildTargetGroup targetGroup, BuildTarget target)
        {
            // "standalone" is a generic group;
            // split it into win/mac/linux manually
            if (targetGroup == BuildTargetGroup.Standalone)
            {
                GraphicsAPIsGUIOnePlatform(targetGroup, BuildTarget.StandaloneWindows, SettingsContent.autoGraphicsAPIForWindows);
                GraphicsAPIsGUIOnePlatform(targetGroup, BuildTarget.StandaloneOSX, SettingsContent.autoGraphicsAPIForMac);
                GraphicsAPIsGUIOnePlatform(targetGroup, BuildTarget.StandaloneLinux64, SettingsContent.autoGraphicsAPIForLinux);
            }
            else
            {
                GraphicsAPIsGUIOnePlatform(targetGroup, target, SettingsContent.autoGraphicsAPI);
            }
        }

        // Contains information about color gamuts supported by each platform.
        // If platform group is not in the dictionary, then it's assumed it supports only sRGB.
        // Color gamut player setting is not displayed for such platforms.
        //
        // This information might be useful for users that use the color gamut APIs,
        // we could expose it somehow
        [NoAutoStaticsCleanup] // static platform capability table — content never changes
        private static readonly ImmutableDictionary<BuildTargetGroup, List<ColorGamut>> s_SupportedColorGamuts =
            new Dictionary<BuildTargetGroup, List<ColorGamut>>
        {
            { BuildTargetGroup.Standalone, new List<ColorGamut> { ColorGamut.sRGB, ColorGamut.DisplayP3 } },
            { BuildTargetGroup.iOS, new List<ColorGamut> { ColorGamut.sRGB, ColorGamut.DisplayP3 } },
            { BuildTargetGroup.tvOS, new List<ColorGamut> { ColorGamut.sRGB, ColorGamut.DisplayP3 } },
            { BuildTargetGroup.VisionOS, new List<ColorGamut> { ColorGamut.sRGB, ColorGamut.DisplayP3 } },
            { BuildTargetGroup.Android, new List<ColorGamut> {ColorGamut.sRGB, ColorGamut.DisplayP3 } }
        }.ToImmutableDictionary();

        private static bool IsColorGamutSupportedOnTargetGroup(BuildTargetGroup targetGroup, ColorGamut gamut)
        {
            if (gamut == ColorGamut.sRGB)
                return true;
            if (s_SupportedColorGamuts.ContainsKey(targetGroup) && s_SupportedColorGamuts[targetGroup].Contains(gamut))
                return true;
            return false;
        }

        private static string GetColorGamutDisplayString(BuildTargetGroup targetGroup, ColorGamut gamut)
        {
            string name = gamut.ToString();
            if (!IsColorGamutSupportedOnTargetGroup(targetGroup, gamut))
                name += L10n.Tr(" (not supported on this platform)", null);
            return name;
        }

        private void AddColorGamutElement(BuildTargetGroup targetGroup, Rect rect, ReorderableList list)
        {
            var availableColorGamuts = new ColorGamut[]
            {
                // Enable the gamuts when at least one platform supports them
                ColorGamut.sRGB,
                //ColorGamut.Rec709,
                //ColorGamut.Rec2020,
                ColorGamut.DisplayP3,
                //ColorGamut.HDR10,
                //ColorGamut.DolbyHDR
            };

            var names = new string[availableColorGamuts.Length];
            var enabled = new bool[availableColorGamuts.Length];
            for (int i = 0; i < availableColorGamuts.Length; ++i)
            {
                names[i] = GetColorGamutDisplayString(targetGroup, availableColorGamuts[i]);
                enabled[i] = !list.list.Contains(availableColorGamuts[i]);
            }

            EditorUtility.DisplayCustomMenu(rect, names, enabled, null, AddColorGamutMenuSelected, availableColorGamuts);
        }

        private void AddColorGamutMenuSelected(object userData, string[] options, int selected)
        {
            var colorGamuts = (ColorGamut[])userData;
#pragma warning disable UAC2001 // Avoid Linq
            var colorGamutList = m_CurrentTarget.GetColorGamuts_Internal().ToList();
#pragma warning restore UAC2001
            colorGamutList.Add(colorGamuts[selected]);
            m_CurrentTarget.SetColorGamuts_Internal(colorGamutList.ToArray());
            OnTargetObjectChangedDirectly();
            SyncColorGamuts();
        }

        private bool CanRemoveColorGamutElement(ReorderableList list)
        {
            // don't allow removing the sRGB
            var colorGamutList = (List<ColorGamut>)list.list;
            return colorGamutList[list.index] != ColorGamut.sRGB;
        }

        private void RemoveColorGamutElement(ReorderableList list)
        {
#pragma warning disable UAC2001 // Avoid Linq
            var colorGamutList = m_CurrentTarget.GetColorGamuts_Internal().ToList();
#pragma warning restore UAC2001
            // don't allow removing the last ColorGamut
            if (colorGamutList.Count < 2)
            {
                EditorApplication.Beep();
                return;
            }
            colorGamutList.RemoveAt(list.index);
            m_CurrentTarget.SetColorGamuts_Internal(colorGamutList.ToArray());
            OnTargetObjectChangedDirectly();
            SyncColorGamuts();
        }

        private void ReorderColorGamutElement(ReorderableList list)
        {
            var colorGamutList = (List<ColorGamut>)list.list;
            m_CurrentTarget.SetColorGamuts_Internal(colorGamutList.ToArray());
            OnTargetObjectChangedDirectly();
            SyncColorGamuts();
        }

        private void DrawColorGamutElement(BuildTargetGroup targetGroup, Rect rect, int index, bool selected, bool focused)
        {
            var colorGamut = m_ColorGamutList.list[index];
            GUI.Label(rect, GetColorGamutDisplayString(targetGroup, (ColorGamut)colorGamut), EditorStyles.label);
        }

        void ColorGamutGUI(BuildPlatform platform)
        {
            BuildTargetGroup targetGroup = platform.namedBuildTarget.ToBuildTargetGroup();

            if (IsPreset())
                return;
            if (!s_SupportedColorGamuts.ContainsKey(targetGroup))
                return;

            // Color gamut is not supported for other standalones besides Mac
            if (!(BuildTargetDiscovery.TryGetProperties(platform.defaultTarget, out IGraphicsPlatformProperties properties) &&
               (properties?.SupportsColorGamut ?? false)))
                return;

            if (m_ColorGamutList == null)
            {
                ColorGamut[] colorGamuts = m_CurrentTarget.GetColorGamuts_Internal();
#pragma warning disable UAC2001 // Avoid Linq
                var colorGamutsList = (colorGamuts != null) ? colorGamuts.ToList() : new List<ColorGamut>();
#pragma warning restore UAC2001
                var rlist = new ReorderableList(colorGamutsList, typeof(ColorGamut), true, true, true, true);
                rlist.onCanRemoveCallback = CanRemoveColorGamutElement;
                rlist.onRemoveCallback = RemoveColorGamutElement;
                rlist.onReorderCallback = ReorderColorGamutElement;
                rlist.elementHeight = 16;

                m_ColorGamutList = rlist;
            }

            // On standalone inspector mention that the setting applies only to Mac
            // (Temporarily until other standalones support this setting)
            GUIContent header = targetGroup == BuildTargetGroup.Standalone ? SettingsContent.colorGamutForMac : SettingsContent.colorGamut;
            m_ColorGamutList.drawHeaderCallback = (rect) =>
                GUI.Label(rect, header, EditorStyles.label);

            // we want to change the displayed text per platform, to indicate unsupported gamuts
            m_ColorGamutList.onAddDropdownCallback = (rect, list) =>
                AddColorGamutElement(targetGroup, rect, list);

            m_ColorGamutList.drawElementCallback = (rect, index, selected, focused) =>
                DrawColorGamutElement(targetGroup, rect, index, selected, focused);

            EditorGUILayout.Space();
            DoLayoutListIndented(m_ColorGamutList);
        }

        public void DebugAndCrashReportingGUI(BuildPlatform platform,
            ISettingEditorExtension settingsExtension, int sectionIndex = 3)
        {
            if (platform.namedBuildTarget != NamedBuildTarget.iOS
                && platform.namedBuildTarget != NamedBuildTarget.tvOS
                && platform.namedBuildTarget != NamedBuildTarget.VisionOS)
                return;

            if (BeginSettingsBox(sectionIndex, SettingsContent.debuggingCrashReportingTitle))
            {
                {
                    // Crash reporting
                    EditorGUILayout.LabelField(SettingsContent.crashReportingTitle, EditorStyles.boldLabel);
                    EditorGUILayout.PropertyField(m_LogObjCUncaughtExceptions, SettingsContent.logObjCUncaughtExceptions);

                    GUIContent crashReportApiContent = SettingsContent.enableCrashReportAPI;

                    bool apiFieldDisabled = false;

                    if (UnityEditor.CrashReporting.CrashReportingSettings.canUploadReports)
                    {
                        // CrashReport API must be enabled if cloud crash reporting is enabled,
                        // so don't let them change the value of the checkbox
                        crashReportApiContent = new GUIContent(crashReportApiContent);  // Create a copy so we don't alter the style definition
                        apiFieldDisabled = true;
                        crashReportApiContent.tooltip = "CrashReport API must be enabled for Performance Reporting service.";
                        m_EnableCrashReportAPI.boolValue = true;
                    }

                    EditorGUI.BeginDisabledGroup(apiFieldDisabled);
                    EditorGUILayout.PropertyField(m_EnableCrashReportAPI, crashReportApiContent);
                    EditorGUI.EndDisabledGroup();

                    EditorGUILayout.Space();
                }
            }
            EndSettingsBox();
        }

        public static void BuildDisabledEnumPopup(GUIContent selected, GUIContent uiString)
        {
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUI.Popup(EditorGUILayout.GetControlRect(true), uiString, 0, new GUIContent[] { selected });
            }
        }

        public static T BuildEnumPopup<T>(SerializedProperty prop, GUIContent uiString, T[] options, GUIContent[] optionNames)
        {
            T val = (T)(object)prop.intValue;
            T newVal = BuildEnumPopup(uiString, val, options, optionNames);

            // Update property if the popup value has changed
            if (!newVal.Equals(val))
            {
                prop.intValue = (int)(object)newVal;
                prop.serializedObject.ApplyModifiedProperties();
            }

            return newVal;
        }

        public static T BuildEnumPopup<T>(GUIContent uiString, T selected, T[] options, GUIContent[] optionNames)
        {
            // Display dropdown
            int idx = 0; // pick the first property when not found
            for (int i = 1; i < options.Length; ++i)
            {
                if (selected.Equals(options[i]))
                {
                    idx = i;
                    break;
                }
            }

            int newIdx = EditorGUILayout.Popup(uiString, idx, optionNames);
            return options[newIdx];
        }

        public static void EnumPropertyField<T>(SerializedProperty property, GUIContent name) where T : Enum
        {
            using (var horizontal = new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.PropertyScope(horizontal.rect, GUIContent.none, property))
                {
                    var values = (T[])Enum.GetValues(typeof(T));
                    var valueNames = Array.ConvertAll(Enum.GetNames(typeof(T)), e => new GUIContent(e));
                    BuildEnumPopup(property, name, values, valueNames);
                }
            }
        }

        public void OtherSectionGUI(BuildPlatform platform, ISettingEditorExtension settingsExtension, int sectionIndex = 4)
        {
            if (BeginSettingsBox(sectionIndex, SettingsContent.otherSettingsTitle))
            {
                // PLEASE DO NOT COPY SETTINGS TO APPEAR MULTIPLE PLACES IN THE CODE! See top of file for more info.
                if (platform.namedBuildTarget != NamedBuildTarget.Server)
                {
                    OtherSectionRenderingGUI(platform, settingsExtension);
                    OtherSectionVulkanSettingsGUI(platform, settingsExtension);
                    OtherSectionD3D12SettingsGUI(platform, settingsExtension);
                    OtherSectionWebGPUSettingsGUI(platform, settingsExtension);
                    OtherSectionIdentificationGUI(platform, settingsExtension);
                }
                OtherSectionConfigurationGUI(platform, settingsExtension);
                OtherSectionShaderSettingsGUI(platform);
                OtherSectionScriptCompilationGUI(platform);
                OtherSectionOptimizationGUI(platform);
                OtherSectionLoggingGUI();
                OtherSectionLegacyGUI(platform);
                if (platform.namedBuildTarget == NamedBuildTarget.Standalone || platform.namedBuildTarget == NamedBuildTarget.Server)
                {
                    OtherSectionCaptureLogsGUI(platform.namedBuildTarget);
                }
                ShowSharedNote();
            }
            EndSettingsBox();
        }

        public void PlayerSettingsAttributeSectionsGUI(NamedBuildTarget namedBuildTarget, ISettingEditorExtension settingsExtension, ref int sectionIndex)
        {
            foreach (var box in m_boxes)
            {
                if (box.TargetName == namedBuildTarget.TargetName)
                {
                    if (BeginSettingsBox(sectionIndex, box.title))
                    {
                        box.mi.Invoke(null, null);
                    }
                    EndSettingsBox();
                    sectionIndex++;
                }
            }
        }

        private void OtherSectionShaderSettingsGUI(BuildPlatform platform)
        {
            EditorGUILayout.LabelField(SettingsContent.shaderSectionTitle, EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || EditorApplication.isCompiling))
            {
                EditorGUI.BeginChangeCheck();
                ShaderPrecisionModel currShaderPrecisionModel = (ShaderPrecisionModel) m_ShaderPrecisionModel.intValue;
                ShaderPrecisionModel[] shaderPrecisionModelValues = { ShaderPrecisionModel.PlatformDefault, ShaderPrecisionModel.Unified };
                ShaderPrecisionModel newShaderPrecisionModel = BuildEnumPopup(
                    SettingsContent.shaderPrecisionModel, currShaderPrecisionModel, shaderPrecisionModelValues,
                    SettingsContentNonSearchable.shaderPrecisionModelOptions);
                if (EditorGUI.EndChangeCheck() && currShaderPrecisionModel != newShaderPrecisionModel)
                {
                    m_ShaderPrecisionModel.intValue = (int)newShaderPrecisionModel;
                    serializedObject.ApplyModifiedProperties();
                    if (IsActivePlayerSettingsEditor())
                    {
                        EditorApplication.delayCall += () => PlayerSettings.SyncShaderPrecisionModel();
                    }
                }
            }

            EditorGUILayout.PropertyField(m_StrictShaderVariantMatching, SettingsContent.strictShaderVariantMatching);

            EditorGUILayout.PropertyField(m_WarnAboutOutOfDateShaders, SettingsContent.warnAboutOutOfDateShaders);

            EditorGUILayout.PropertyField(m_KeepLoadedShadersAlive, SettingsContent.keepLoadedShadersAlive);

            EditorGUILayout.LabelField(SettingsContent.shaderVariantLoadingTitle, EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            int defaultChunkSize = m_CurrentTarget.GetDefaultShaderChunkSizeInMB_Internal();
            int newDefaultChunkSize = EditorGUILayout.IntField(SettingsContent.defaultShaderChunkSize, defaultChunkSize);
            if (EditorGUI.EndChangeCheck() && newDefaultChunkSize > 0 && newDefaultChunkSize != defaultChunkSize)
            {
                Undo.RecordObject(target, SettingsContent.undoChangedDefaultShaderChunkSizeString);
                m_CurrentTarget.SetDefaultShaderChunkSizeInMB_Internal(newDefaultChunkSize);
                m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);
            }

            EditorGUI.BeginChangeCheck();
            int defaultChunkCount = m_CurrentTarget.GetDefaultShaderChunkCount_Internal();
            int newDefaultChunkCount = EditorGUILayout.IntField(SettingsContent.defaultShaderChunkCount, defaultChunkCount);
            if (EditorGUI.EndChangeCheck() && newDefaultChunkCount >= 0 && newDefaultChunkCount != defaultChunkCount)
            {
                Undo.RecordObject(target, SettingsContent.undoChangedDefaultShaderChunkCountString);
                m_CurrentTarget.SetDefaultShaderChunkCount_Internal(newDefaultChunkCount);
                m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);
            }

            bool oldOverride = m_CurrentTarget.GetOverrideShaderChunkSettingsForPlatform_Internal(platform.defaultTarget);
            bool newOverride = EditorGUILayout.Toggle(SettingsContentNonSearchable.overrideDefaultChunkSettings, oldOverride);
            if (oldOverride != newOverride)
            {
                Undo.RecordObject(target, SettingsContent.undoChangedShaderChunkOverrideString);
                m_CurrentTarget.SetOverrideShaderChunkSettingsForPlatform_Internal(platform.defaultTarget, newOverride);
                m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);
            }

            if (newOverride)
            {
                int currentChunkSize = m_CurrentTarget.GetShaderChunkSizeInMBForPlatform_Internal(platform.defaultTarget);
                int newChunkSize = EditorGUILayout.IntField(SettingsContent.platformShaderChunkSize, currentChunkSize);
                if (EditorGUI.EndChangeCheck() && newChunkSize > 0 && newChunkSize != currentChunkSize)
                {
                    Undo.RecordObject(target, SettingsContent.undoChangedPlatformShaderChunkSizeString);
                    m_CurrentTarget.SetShaderChunkSizeInMBForPlatform_Internal(platform.defaultTarget, newChunkSize);
                    m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);
                }

                EditorGUI.BeginChangeCheck();
                int currentChunkCount = m_CurrentTarget.GetShaderChunkCountForPlatform_Internal(platform.defaultTarget);
                int newChunkCount = EditorGUILayout.IntField(SettingsContent.platformShaderChunkCount, currentChunkCount);
                if (EditorGUI.EndChangeCheck() && newChunkCount >= 0 && newChunkCount != currentChunkCount)
                {
                    Undo.RecordObject(target, SettingsContent.undoChangedPlatformShaderChunkCountString);
                    m_CurrentTarget.SetShaderChunkCountForPlatform_Internal(platform.defaultTarget, newChunkCount);
                    m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);
                }
            }
        }

        private void OtherSectionRenderingGUI(BuildPlatform platform, ISettingEditorExtension settingsExtension)
        {
            // Rendering related settings
            EditorGUILayout.LabelField(SettingsContent.renderingTitle, EditorStyles.boldLabel);

            // Color space (supported by all non deprecated platforms)
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying)) // switching color spaces in play mode is not supported
            {
                EditorGUI.BeginChangeCheck();
                int selectedValue = m_ActiveColorSpace.enumValueIndex;
                EditorGUILayout.PropertyField(m_ActiveColorSpace, SettingsContent.activeColorSpace);

                if (EditorGUI.EndChangeCheck() && IsActivePlayerSettingsEditor())
                {
                    if (m_ActiveColorSpace.enumValueIndex != selectedValue && EditorUtility.DisplayDialog("Changing Color Space", SettingsContentNonSearchable.changeColorSpaceString, $"Change to {(ColorSpace)m_ActiveColorSpace.enumValueIndex}", "Cancel"))
                    {
                        serializedObject.ApplyModifiedProperties();
                        // Drive the color space switch synchronously on the global manager, mirroring how
                        // virtual texturing applies its change on GetPlayerSettings(). For the global player
                        // settings the edit target IS the global manager, so ApplyModifiedProperties already
                        // switched it and this is a no-op. For an active build profile override the edit target
                        // is the BuildProfilePlayerSettings subasset, so without this the switch would be deferred
                        // to the AssetDatabase postprocess on the profile reimport, leaving the editor rendering
                        // in the wrong color space until it repaints (a transient flicker, or a stuck dark editor
                        // depending on platform).
                        PlayerSettings.colorSpace = (ColorSpace)m_ActiveColorSpace.enumValueIndex;
                    }
                    else m_ActiveColorSpace.enumValueIndex = selectedValue;
                    GUIUtility.ExitGUI(); // Fixes case 690421
                }
            }

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                if (BuildTargetDiscovery.TryGetBuildTarget(platform.defaultTarget, out IBuildTarget iBuildTarget) && (iBuildTarget.GraphicsPlatformProperties?.HasUnsupportedMSAAFallback ?? false))
                    EditorGUILayout.PropertyField(m_UnsupportedMSAAFallback, SettingsContent.unsupportedMSAAFallback);
            }

            // Special cases for some platform with limitations regarding linear colorspace
            if ((PlayerSettings.colorSpace == ColorSpace.Linear) &&
                (null != settingsExtension) && settingsExtension.SupportsForcedSrgbBlit())
            {
                EditorGUILayout.PropertyField(m_ForceSRGBBlit, SettingsContent.forceSRGBBlit);
            }

            // Graphics APIs
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                GraphicsAPIsGUI(platform.namedBuildTarget.ToBuildTargetGroup(), platform.defaultTarget);
            }

            // Output color spaces
            ColorGamutGUI(platform);

            // What we call "Metal Validation" is a random bunch of extra checks we do in editor in metal code
            if (Application.platform == RuntimePlatform.OSXEditor && BuildTargetDiscovery.BuildTargetSupportsRenderer(platform, GraphicsDeviceType.Metal))
                m_MetalAPIValidation.boolValue = EditorGUILayout.Toggle(SettingsContent.metalAPIValidation, m_MetalAPIValidation.boolValue);

            // Metal
            if (BuildTargetDiscovery.BuildTargetSupportsRenderer(platform, GraphicsDeviceType.Metal))
            {
                EditorGUILayout.PropertyField(m_MetalFramebufferOnly, SettingsContent.metalFramebufferOnly);
                if (platform.namedBuildTarget == NamedBuildTarget.iOS || platform.namedBuildTarget == NamedBuildTarget.tvOS)
                    EditorGUILayout.PropertyField(m_MetalForceHardShadows, SettingsContent.metalForceHardShadows);

                int[] memorylessModeValues = { 0, 1, 2 };
                BuildEnumPopup(m_FramebufferDepthMemorylessMode, SettingsContent.framebufferDepthMemorylessMode, memorylessModeValues, SettingsContentNonSearchable.memorylessModeNames);

                // VisionOS uses completely separate mechanism
                if (platform.namedBuildTarget != NamedBuildTarget.VisionOS)
                    EditorGUILayout.PropertyField(m_MetalUseMetalDisplayLink, SettingsContent.metalUseMetalDisplayLink);
            }

            if (!IsPreset())
            {
                // Multithreaded rendering
                if (settingsExtension != null && settingsExtension.SupportsMultithreadedRendering())
                    settingsExtension.MultithreadedRenderingGUI(platform.namedBuildTarget);

                // Batching section
                {
                    int staticBatching, dynamicBatching;
                    bool staticBatchingSupported = true;
                    if (settingsExtension != null)
                    {
                        staticBatchingSupported = settingsExtension.SupportsStaticBatching();
                    }
                    m_CurrentTarget.GetBatchingForPlatform_Internal(platform.defaultTarget, out staticBatching, out dynamicBatching);

                    if (staticBatchingSupported == false && staticBatching == 1)
                    {
                        staticBatching = 0;
                        m_CurrentTarget.SetBatchingForPlatform_Internal(platform.defaultTarget, staticBatching, dynamicBatching);
                        m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);
                    }

                    EditorGUI.BeginChangeCheck();
                    using (new EditorGUI.DisabledScope(!staticBatchingSupported))
                    {
                        if (GUI.enabled)
                            staticBatching = EditorGUILayout.Toggle(SettingsContent.staticBatching, staticBatching != 0) ? 1 : 0;
                        else
                            EditorGUILayout.Toggle(SettingsContent.staticBatching, false);
                    }

                    if (GraphicsSettings.currentRenderPipeline == null)
                    {
                        if (dynamicBatching == 1)
                        {
                            dynamicBatching = EditorGUILayout.Toggle(SettingsContent.dynamicBatching, dynamicBatching != 0) ? 1 : 0;
                            EditorGUILayout.HelpBox(SettingsContent.warningDynamicBatching.text, MessageType.Warning);
                        }
                    }

                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(target, SettingsContent.undoChangedBatchingString);
                        m_CurrentTarget.SetBatchingForPlatform_Internal(platform.defaultTarget, staticBatching, dynamicBatching);
                        m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);
                    }
                }

                EditorGUILayout.IntSlider(m_SpriteBatchVertexThreshold, 300, 8000, SettingsContent.spriteBatchingVertexThreshold);
                EditorGUILayout.IntSlider(m_SpriteBatchMaxVertexCount, 1024, 65535, SettingsContent.spriteBatchingMaxVertexCount);
            }

            bool hdrDisplaySupported = false;
            bool gfxJobModesSupported = false;
            bool hdrEncodingSupportedByPlatform = (platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.Standalone || platform.namedBuildTarget == NamedBuildTarget.WebGL);
            if (settingsExtension != null)
            {
                hdrDisplaySupported = settingsExtension.SupportsHighDynamicRangeDisplays();
                gfxJobModesSupported = settingsExtension.SupportsGfxJobModes();
                hdrEncodingSupportedByPlatform = hdrEncodingSupportedByPlatform || settingsExtension.SupportsCustomLightmapEncoding();
            }
            else
            {
                if (platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.Standalone)
                {
                    GraphicsDeviceType[] gfxAPIs = m_CurrentTarget.GetGraphicsAPIs_Internal(platform.defaultTarget);

                    hdrDisplaySupported = gfxAPIs[0] == GraphicsDeviceType.Direct3D11 || gfxAPIs[0] == GraphicsDeviceType.Direct3D12 || gfxAPIs[0] == GraphicsDeviceType.Vulkan || gfxAPIs[0] == GraphicsDeviceType.Metal;
                }
            }

            if (platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.Standalone)
            {
                GraphicsDeviceType[] gfxAPIs = m_CurrentTarget.GetGraphicsAPIs_Internal(platform.defaultTarget);
                gfxJobModesSupported = (gfxAPIs[0] == GraphicsDeviceType.Direct3D12) || (gfxAPIs[0] == GraphicsDeviceType.Metal) || (gfxAPIs[0] == GraphicsDeviceType.Vulkan);
            }
            else if (platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.Android)
            {
                GraphicsDeviceType[] gfxAPIs = m_CurrentTarget.GetGraphicsAPIs_Internal(platform.defaultTarget);
                gfxJobModesSupported = (gfxAPIs[0] == GraphicsDeviceType.Vulkan);
            }
            else if (platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.iOS)
            {
                gfxJobModesSupported = true;
            }

            // GPU Skinning toggle (only show on relevant platforms)
            if (!BuildTargetDiscovery.PlatformHasFlag(platform.defaultTarget, TargetAttributes.GPUSkinningNotSupported))
            {
                bool platformSupportsBatching = false;

                GraphicsDeviceType[] gfxAPIs = m_CurrentTarget.GetGraphicsAPIs_Internal(platform.defaultTarget);
                foreach (GraphicsDeviceType api in gfxAPIs)
                {
                    if (api == GraphicsDeviceType.Switch ||
                        api == GraphicsDeviceType.Switch2 ||
                        api == GraphicsDeviceType.PlayStation5 ||
                        api == GraphicsDeviceType.PlayStation5NGGC ||
                        api == GraphicsDeviceType.Direct3D11 ||
                        api == GraphicsDeviceType.Metal ||
                        api == GraphicsDeviceType.Vulkan ||
                        api == GraphicsDeviceType.OpenGLES3 ||
                        api == GraphicsDeviceType.Direct3D12 ||
                        api == GraphicsDeviceType.GameCoreXboxOne ||
                        api == GraphicsDeviceType.GameCoreXboxSeries )
                    {
                        platformSupportsBatching = true;
                        break;
                    }
                    // TODO: GraphicsDeviceType.OpenGLCore does not have GPU skinning enabled yet
                }


                if (platformSupportsBatching)
                {
                    MeshDeformation currentDeformation = (MeshDeformation)m_MeshDeformation.intValue;

                    EditorGUI.BeginChangeCheck();
                    MeshDeformation newDeformation = BuildEnumPopup(SettingsContent.skinOnGPU, currentDeformation, m_MeshDeformations, SettingsContentNonSearchable.meshDeformations);
                    if (EditorGUI.EndChangeCheck())
                    {
                        m_SkinOnGPU.boolValue = newDeformation != MeshDeformation.CPU;
                        m_MeshDeformation.intValue = (int)newDeformation;
                        serializedObject.ApplyModifiedProperties();
                        ShaderUtil.RecreateSkinnedMeshResources();
                    }
                }
                else
                {
                    // Use the original checkbox UI but preserve underlying batching mode whenever possible.
                    // We need to do this because gpuSkinning/meshDeformation are properties which are shared between all platforms
                    // and if the user sets gpuSkinning mode to "enabled", we actually want to preserve "batchEnabled" if it was set for other platforms.
                    // Platforms that do not support batching but have meshDeformation == GPUBatched just silently use original non-batched code.

                    {
                        EditorGUI.BeginChangeCheck();
                        EditorGUILayout.PropertyField(m_SkinOnGPU, SettingsContent.skinOnGPU);
                        if (EditorGUI.EndChangeCheck())
                        {
                            // Preserve the value of m_MeshDeformation when possible.
                            if (!m_SkinOnGPU.boolValue)
                                m_MeshDeformation.intValue = (int)MeshDeformation.CPU;
                            else
                                m_MeshDeformation.intValue = m_MeshDeformation.intValue != (int)MeshDeformation.CPU ? m_MeshDeformation.intValue : (int)MeshDeformation.GPUBatched;
                            serializedObject.ApplyModifiedProperties();
                            ShaderUtil.RecreateSkinnedMeshResources();
                        }
                    }
                }
            }

            bool graphicsJobsOptionEnabled = true;
            bool graphicsJobs = m_CurrentTarget.GetGraphicsJobsForPlatform_Internal(
                platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.Standalone ? EditorUserBuildSettings.selectedStandaloneTarget : platform.defaultTarget);
            bool newGraphicsJobs = graphicsJobs;

            bool graphicsJobsSyncAfterKick = PlayerSettings.GetSwitchGraphicsJobsSyncAfterKick();
            bool newGraphicsJobsSyncAfterKick = graphicsJobsSyncAfterKick;

            if (platform.namedBuildTarget == NamedBuildTarget.XboxOne)
            {
                // on XBoxOne, we only have kGfxJobModeNative active for DX12 API and kGfxJobModeLegacy for the DX11 API
                // no need for a drop down popup for XBoxOne
                // also if XboxOneD3D12 is selected as GraphicsAPI, then we want to set graphics jobs and disable the user option
                GraphicsDeviceType[] gfxAPIs = m_CurrentTarget.GetGraphicsAPIs_Internal(platform.defaultTarget);
                GraphicsJobMode newGfxJobMode = GraphicsJobMode.Legacy;
                if (gfxAPIs[0] == GraphicsDeviceType.XboxOneD3D12)
                {
                    newGfxJobMode = GraphicsJobMode.Split;
                    if (graphicsJobs == false)
                    {
                        m_CurrentTarget.SetGraphicsJobsForPlatform_Internal(platform.defaultTarget, true);
                        graphicsJobs = true;
                        newGraphicsJobs = true;
                    }
                }
                m_CurrentTarget.SetGraphicsJobModeForPlatform_Internal(platform.defaultTarget, newGfxJobMode);
                m_CurrentTarget.SetGraphicsThreadingModeForPlatform_Internal(platform.defaultTarget, GfxThreadingMode.SplitJobs);
                OnTargetObjectChangedDirectly();
            }
            else if (platform.namedBuildTarget == NamedBuildTarget.PS5)
            {
                // On PS5NGGC, we always have graphics jobs enabled so we disable the option in that case
                GraphicsDeviceType[] gfxAPIs = m_CurrentTarget.GetGraphicsAPIs_Internal(platform.defaultTarget);
                if (gfxAPIs[0] == GraphicsDeviceType.PlayStation5NGGC)
                {
                    graphicsJobsOptionEnabled = false;
                    if (graphicsJobs == false)
                    {
                        m_CurrentTarget.SetGraphicsJobsForPlatform_Internal(platform.defaultTarget, true);
                        OnTargetObjectChangedDirectly();
                        graphicsJobs = true;
                        newGraphicsJobs = true;
                    }
                }
            }

            if (!IsPreset())
            {
                EditorGUI.BeginChangeCheck();
                GUIContent graphicsJobsGUI = SettingsContent.graphicsJobsNonExperimental;

                if (BuildTargetDiscovery.TryGetBuildTarget(platform.defaultTarget, out IBuildTarget iBuildTarget) && (iBuildTarget.GraphicsPlatformProperties?.AreGraphicsJobsExperimental ?? false))
                    graphicsJobsGUI = SettingsContent.graphicsJobsExperimental;

                using (new EditorGUI.DisabledScope(!graphicsJobsOptionEnabled))
                {
                    if (GUI.enabled)
                    {
                        newGraphicsJobs = EditorGUILayout.Toggle(graphicsJobsGUI, graphicsJobs);
                    }
                    else
                    {
                        EditorGUILayout.Toggle(graphicsJobsGUI, graphicsJobs);
                    }
                    // Optional fallback to previous graphics jobs implementation on Switch.
                    if (platform.namedBuildTarget == NamedBuildTarget.NintendoSwitch && newGraphicsJobs)
                    {
                        using (new EditorGUI.IndentLevelScope())
                        {
                            /* (kaychang) Currently disabled.
                            if (GUI.enabled)
                            {
                                newGraphicsJobsSyncAfterKick = EditorGUILayout.Toggle(SettingsContent.graphicsJobsSyncAfterKick, graphicsJobsSyncAfterKick);
                            }
                            else
                            {
                                EditorGUILayout.Toggle(SettingsContent.graphicsJobsSyncAfterKick, graphicsJobsSyncAfterKick);
                            }
                            */
                        }
                    }
                }
                if (EditorGUI.EndChangeCheck())
                {
                    if (newGraphicsJobs != graphicsJobs)
                    {
                        Undo.RecordObject(target, SettingsContent.undoChangedGraphicsJobsString);
                        m_CurrentTarget.SetGraphicsJobsForPlatform_Internal(
                            platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.Standalone ? EditorUserBuildSettings.selectedStandaloneTarget : platform.defaultTarget, newGraphicsJobs);

                        OnTargetObjectChangedDirectly();

                        if (IsActivePlayerSettingsEditor() && CheckApplyGraphicsJobsModeChange(platform.defaultTarget))
                        {
                            EditorApplication.RequestCloseAndRelaunchWithCurrentArguments();
                            GUIUtility.ExitGUI();
                        }
                    }

                    if (newGraphicsJobsSyncAfterKick != graphicsJobsSyncAfterKick)
                    {
                        Undo.RecordObject(target, SettingsContent.undoChangedGraphicsJobsString);
                        PlayerSettings.SetSwitchGraphicsJobsSyncAfterKick(newGraphicsJobsSyncAfterKick);
                    }
                }
            }
            if (gfxJobModesSupported && newGraphicsJobs)
            {
                // For a platform extension to support a gfx job mode, it means it wouldn't modify it. So we check if it's the same after adjustments.
                var checkGfxJobModeSupport = (Enum value) => { return settingsExtension != null ? settingsExtension.AdjustGfxJobMode((GraphicsJobMode)value) == (GraphicsJobMode)value : true; };

                EditorGUI.BeginChangeCheck();
                GraphicsJobMode currGfxJobMode = m_CurrentTarget.GetGraphicsJobModeForPlatform_Internal(platform.defaultTarget);
                GraphicsJobMode newGfxJobMode = (GraphicsJobMode)EditorGUILayout.EnumPopup(SettingsContent.graphicsJobsMode, currGfxJobMode, checkGfxJobModeSupport, false);

                if (EditorGUI.EndChangeCheck() && (newGfxJobMode != currGfxJobMode))
                {
                    Undo.RecordObject(target, SettingsContent.undoChangedGraphicsJobModeString);
                }

                GraphicsJobMode fallbackGfxJobMode = settingsExtension != null ? settingsExtension.AdjustGfxJobMode(currGfxJobMode) : currGfxJobMode;
                // If we changed other settings and the selected gfx job mode is suddently not supported, we fallback to what the platform settings extension wants
                if (fallbackGfxJobMode != currGfxJobMode)
                {
                    newGfxJobMode = fallbackGfxJobMode;
                }

                // Finally we apply the change of gfx job mode
                if (newGfxJobMode != currGfxJobMode)
                {
                    m_CurrentTarget.SetGraphicsJobModeForPlatform_Internal(platform.defaultTarget, newGfxJobMode);

                    if(newGfxJobMode == GraphicsJobMode.Native)
                        m_CurrentTarget.SetGraphicsThreadingModeForPlatform_Internal(platform.defaultTarget, GfxThreadingMode.ClientWorkerNativeJobs);
                    else if (newGfxJobMode == GraphicsJobMode.Legacy)
                        m_CurrentTarget.SetGraphicsThreadingModeForPlatform_Internal(platform.defaultTarget, GfxThreadingMode.ClientWorkerJobs);
                    else if (newGfxJobMode == GraphicsJobMode.Split)
                        m_CurrentTarget.SetGraphicsThreadingModeForPlatform_Internal(platform.defaultTarget, GfxThreadingMode.SplitJobs);

                    OnTargetObjectChangedDirectly();
                    if (IsActivePlayerSettingsEditor() && CheckApplyGraphicsJobsModeChange(platform.defaultTarget))
                    {
                        EditorApplication.RequestCloseAndRelaunchWithCurrentArguments();
                        GUIUtility.ExitGUI();
                    }
                }
            }

            if (settingsExtension != null)
            {
                using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                {
                    settingsExtension.RenderingSectionGUI();
                }
            }

            if ((settingsExtension != null && settingsExtension.SupportsCustomNormalMapEncoding()) && !IsPreset())
            {
                using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || Lightmapping.isRunning))
                {
                    EditorGUI.BeginChangeCheck();
                    var oldEncoding = m_CurrentTarget.GetNormalMapEncoding_Internal(platform.name);
                    NormalMapEncoding[] encodingValues = { NormalMapEncoding.XYZ, NormalMapEncoding.DXT5nm };
                    var newEncoding = BuildEnumPopup(SettingsContent.normalMapEncodingLabel, oldEncoding, encodingValues, SettingsContent.normalMapEncodingNames);
                    if (EditorGUI.EndChangeCheck() && newEncoding != oldEncoding)
                    {
                        m_CurrentTarget.SetNormalMapEncoding_Internal(platform.name, newEncoding);
                        m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);
                        GUIUtility.ExitGUI();
                    }
                }
            }

            // Show Lightmap Encoding and HDR Cubemap Encoding quality options
            if (hdrEncodingSupportedByPlatform && !IsPreset())
            {
                using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || Lightmapping.isRunning))
                {
                    {
                        EditorGUI.BeginChangeCheck();
                        LightmapEncodingQuality encodingQuality = m_CurrentTarget.GetLightmapEncodingQualityForPlatform_Internal(platform.defaultTarget);
                        LightmapEncodingQuality[] lightmapEncodingValues = { LightmapEncodingQuality.Low, LightmapEncodingQuality.Normal, LightmapEncodingQuality.High };
                        LightmapEncodingQuality newEncodingQuality = BuildEnumPopup(SettingsContent.lightmapEncodingLabel, encodingQuality, lightmapEncodingValues, SettingsContentNonSearchable.lightmapEncodingNames);
                        if (EditorGUI.EndChangeCheck() && encodingQuality != newEncodingQuality)
                        {
                            m_CurrentTarget.SetLightmapEncodingQualityForPlatform_Internal(platform.defaultTarget, newEncodingQuality);
                            m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);

                            if(IsActivePlayerSettingsEditor())
                                Lightmapping.OnUpdateLightmapEncoding(platform.namedBuildTarget.ToBuildTargetGroup());

                            GUIUtility.ExitGUI();
                        }
                    }

                    {
                        EditorGUI.BeginChangeCheck();
                        HDRCubemapEncodingQuality encodingQuality = m_CurrentTarget.GetHDRCubemapEncodingQualityForPlatform_Internal(platform.defaultTarget);
                        HDRCubemapEncodingQuality[] hdrCubemapProbeEncodingValues = { HDRCubemapEncodingQuality.Low, HDRCubemapEncodingQuality.Normal, HDRCubemapEncodingQuality.High };
                        HDRCubemapEncodingQuality newEncodingQuality = BuildEnumPopup(SettingsContent.hdrCubemapEncodingLabel, encodingQuality, hdrCubemapProbeEncodingValues, SettingsContentNonSearchable.hdrCubemapEncodingNames);
                        if (EditorGUI.EndChangeCheck() && encodingQuality != newEncodingQuality)
                        {
                            m_CurrentTarget.SetHDRCubemapEncodingQualityForPlatform_Internal(platform.defaultTarget, newEncodingQuality);
                            m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);

                            if (IsActivePlayerSettingsEditor())
                                Lightmapping.OnUpdateHDRCubemapEncoding(platform.namedBuildTarget.ToBuildTargetGroup());

                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }

            if (!IsPreset())
            {
                // Light map settings
                using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || Lightmapping.isRunning))
                {
                    bool streamingEnabled = m_CurrentTarget.GetLightmapStreamingEnabledForPlatformGroup_Internal(platform.namedBuildTarget.ToBuildTargetGroup());
                    int streamingPriority = m_CurrentTarget.GetLightmapStreamingPriorityForPlatformGroup_Internal(platform.namedBuildTarget.ToBuildTargetGroup());

                    EditorGUI.BeginChangeCheck();
                    streamingEnabled = EditorGUILayout.Toggle(SettingsContent.lightmapStreamingEnabled, streamingEnabled);
                    if (streamingEnabled)
                    {
                        EditorGUI.indentLevel++;
                        streamingPriority = EditorGUILayout.DelayedIntField(SettingsContent.lightmapStreamingPriority, streamingPriority);
                        streamingPriority = Math.Clamp(streamingPriority, Texture2D.streamingMipmapsPriorityMin, Texture2D.streamingMipmapsPriorityMax);
                        EditorGUI.indentLevel--;
                    }
                    if (EditorGUI.EndChangeCheck())
                    {
                        m_CurrentTarget.SetLightmapStreamingEnabledForPlatformGroup_Internal(platform.namedBuildTarget.ToBuildTargetGroup(), streamingEnabled);
                        m_CurrentTarget.SetLightmapStreamingPriorityForPlatformGroup_Internal(platform.namedBuildTarget.ToBuildTargetGroup(), streamingPriority);
                        m_OnTrackSerializedObjectValueChanged?.Invoke(serializedObject);

                        if (IsActivePlayerSettingsEditor())
                            Lightmapping.OnUpdateLightmapStreaming(platform.namedBuildTarget.ToBuildTargetGroup());

                        serializedObject.ApplyModifiedProperties();

                        GUIUtility.ExitGUI();
                    }
                }

                // Tickbox for Frame Timing Stats.
                if (platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.Standalone || platform.namedBuildTarget == NamedBuildTarget.WindowsStoreApps || platform.namedBuildTarget == NamedBuildTarget.WebGL || (settingsExtension != null && settingsExtension.SupportsFrameTimingStatistics()))
                {
                    EditorGUILayout.PropertyField(m_EnableFrameTimingStats, SettingsContent.enableFrameTimingStats);
                    if (m_EnableFrameTimingStats.boolValue)
                    {
                        EditorGUILayout.HelpBox(SettingsContentNonSearchable.openGLFrameTimingStatsOnGPURecordersOffInfo.text, MessageType.Info);
                    }
                }

                // Tickbox for OpenGL-only option to toggle Profiler GPU Recorders.
                if (platform.namedBuildTarget == NamedBuildTarget.Standalone || platform.namedBuildTarget == NamedBuildTarget.Android || platform.namedBuildTarget == NamedBuildTarget.EmbeddedLinux  || platform.namedBuildTarget == NamedBuildTarget.QNX)
                {
                    EditorGUILayout.PropertyField(m_EnableOpenGLProfilerGPURecorders, SettingsContent.enableOpenGLProfilerGPURecorders);

                    // Add different notes/warnings depending on the tickbox combinations.
                    // These concern Frame Timing Stats as well as Profiler GPU Recorders,
                    // so are listed below both to (hopefully) highlight that they're linked.
                    if (m_EnableOpenGLProfilerGPURecorders.boolValue)
                    {
                        EditorGUILayout.HelpBox(SettingsContentNonSearchable.openGLFrameTimingStatsOffGPURecordersOnInfo.text, MessageType.Info);
                    }
                }

                if (hdrDisplaySupported)
                {
                    bool requestRepaint = false;
                    bool oldAllowHDRDisplaySupport = m_AllowHDRDisplaySupport.boolValue;
                    EditorGUILayout.PropertyField(m_AllowHDRDisplaySupport, SettingsContent.allowHDRDisplay);
                    if (oldAllowHDRDisplaySupport != m_AllowHDRDisplaySupport.boolValue)
                        requestRepaint = true;

                    using (new EditorGUI.DisabledScope(!m_AllowHDRDisplaySupport.boolValue))
                    {
                        using (new EditorGUI.IndentLevelScope())
                        {
                            bool oldUseHDRDisplay = m_UseHDRDisplay.boolValue;
                            EditorGUILayout.PropertyField(m_UseHDRDisplay, SettingsContent.useHDRDisplay);

                            if (oldUseHDRDisplay != m_UseHDRDisplay.boolValue)
                                requestRepaint = true;

                            if (platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.Standalone || platform.namedBuildTarget == NamedBuildTarget.WindowsStoreApps || platform.namedBuildTarget == NamedBuildTarget.iOS || platform.namedBuildTarget == NamedBuildTarget.NintendoSwitch2)
                            {
                                using (new EditorGUI.DisabledScope(!m_UseHDRDisplay.boolValue))
                                {
                                    using (new EditorGUI.IndentLevelScope())
                                    {
                                        EditorGUI.BeginChangeCheck();
                                        HDRDisplayBitDepth oldBitDepth = (HDRDisplayBitDepth)m_HDRBitDepth.intValue;
                                        HDRDisplayBitDepth[] bitDepthValues = { HDRDisplayBitDepth.BitDepth10, HDRDisplayBitDepth.BitDepth16 };
                                        GUIContent hdrBitDepthLabel = L10n.TextContent("Swap Chain Bit Depth", "Affects the bit depth of the final swap chain format and color space.", null, null);
                                        GUIContent[] hdrBitDepthNames = { L10n.TextContent("Bit Depth 10", null, null, null), L10n.TextContent("Bit Depth 16", null, null, null) };

                                        HDRDisplayBitDepth bitDepth = BuildEnumPopup(hdrBitDepthLabel, oldBitDepth, bitDepthValues, hdrBitDepthNames);
                                        if (EditorGUI.EndChangeCheck())
                                        {
                                            m_HDRBitDepth.intValue = (int)bitDepth;
                                            if (oldBitDepth != bitDepth)
                                                requestRepaint = true;
                                        }
                                    }
                                }
                            }
                        }
                    }

                    if (m_AllowHDRDisplaySupport.boolValue && GraphicsSettings.currentRenderPipeline != null && !SupportedRenderingFeatures.active.supportsHDR)
                    {
                        EditorGUILayout.HelpBox(SettingsContentNonSearchable.hdrOutputRequireHDRRenderingWarning.text, MessageType.Info);
                    }

                    if (requestRepaint)
                        EditorApplication.RequestRepaintAllViews();
                }

                // Virtual Texturing settings
                using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || EditorApplication.isCompiling))
                {
                    EditorGUI.BeginChangeCheck();
                    bool toggledValue =  EditorGUILayout.Toggle(SettingsContent.virtualTexturingSupportEnabled, m_VirtualTexturingSupportEnabled.boolValue);
                    if (EditorGUI.EndChangeCheck())
                    {
                        if (IsActivePlayerSettingsEditor())
                        {
                            if (PlayerSettings.OnVirtualTexturingChanged())
                            {
                                // updating the property only after the user agrees to restart the editor for an active build profile
                                // because on Windows, the dialog gives control back to the editor *before* the user interacts with it
                                // so if the property is updated at that point, the editor will call ApplyModifiedProperties
                                // which will call PlayerSettings::AwakeFromLoad and then PlayerSettings::SyncCurrentVirtualTexturingState
                                // and incorrectly check against a value in its intermediate state
                                m_VirtualTexturingSupportEnabled.boolValue = toggledValue;
                                PlayerSettings.SetVirtualTexturingSupportEnabled(toggledValue);
                                m_VirtualTexturingSupportEnabled.serializedObject.ApplyModifiedProperties();
                                EditorApplication.delayCall += EditorApplication.RestartEditorAndRecompileScripts;
                            }
                        }
                        else
                        {
                            // updating the serialized property for an inactive build profile is fine because it won't show a restart prompt
                            // and SyncCurrentVirtualTexturingState will only work for active build profiles
                            m_VirtualTexturingSupportEnabled.boolValue = toggledValue;
                        }
                        GUIUtility.ExitGUI();
                    }
                }

                if (PlayerSettings.GetVirtualTexturingSupportEnabled())
                {
                    // Test Platform compatibility
                    bool platformSupportsVT = UnityEngine.Rendering.VirtualTexturingEditor.Building.IsPlatformSupportedForPlayer(platform.defaultTarget);
                    if (!platformSupportsVT)
                    {
                        EditorGUILayout.HelpBox(SettingsContentNonSearchable.virtualTexturingUnsupportedPlatformWarning.text, MessageType.Warning);
                    }

                    // Test for all three 'Automatic Graphics API for X' checkboxes and report API/Platform-specific error
                    if (platform.namedBuildTarget.ToBuildTargetGroup() == BuildTargetGroup.Standalone)
                    {
                        var duplicatedBuildTargetCheck = new List<String>();
                        foreach (var buildTarget in BuildTargetDiscovery.StandaloneBuildTargets)
                        {
                            if (BuildTargetDiscovery.TryGetBuildTarget(buildTarget, out IBuildTarget iBuildTarget))
                            {
                                if (duplicatedBuildTargetCheck.Contains(iBuildTarget.TargetName)) // Win64 and Win have the same target name and would duplicate the hint box
                                    continue;

                                duplicatedBuildTargetCheck.Add(iBuildTarget.TargetName);

                                ShowWarningIfVirtualTexturingUnsupportedByAPI(iBuildTarget, true);
                            }
                        }
                    }
                    else
                    {
                        if (platformSupportsVT && BuildTargetDiscovery.TryGetBuildTarget(platform.defaultTarget, out IBuildTarget iBuildTarget))
                            ShowWarningIfVirtualTexturingUnsupportedByAPI(iBuildTarget, false);
                    }
                }
            }
            if (!IsPreset())
                EditorGUILayout.Space();

            Stereo360CaptureGUI(platform.namedBuildTarget.ToBuildTargetGroup());

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || EditorApplication.isCompiling))
            {
                var target = platform.namedBuildTarget.ToBuildTargetGroup();
                bool debugModeEnabled = m_CurrentTarget.GetLoadStoreDebugModeEnabledForPlatformGroup_Internal(target);
                bool debugModeEditorOnly = m_CurrentTarget.GetLoadStoreDebugModeEditorOnlyForPlatformGroup_Internal(target);

                EditorGUI.BeginChangeCheck();
                debugModeEnabled = EditorGUILayout.Toggle(SettingsContent.loadStoreDebugModeCheckbox, debugModeEnabled);
                if (debugModeEnabled)
                {
                    EditorGUI.indentLevel++;
                    debugModeEditorOnly = EditorGUILayout.Toggle(SettingsContentNonSearchable.loadStoreDebugModeEditorOnlyCheckbox, debugModeEditorOnly);
                    EditorGUI.indentLevel--;
                }
                if (EditorGUI.EndChangeCheck())
                {
                    m_CurrentTarget.SetLoadStoreDebugModeEnabledForPlatformGroup_Internal(target, debugModeEnabled);
                    m_CurrentTarget.SetLoadStoreDebugModeEditorOnlyForPlatformGroup_Internal(target, debugModeEditorOnly);
                    OnTargetObjectChangedDirectly();

                    GUIUtility.ExitGUI();
                }
            }

            EditorGUILayout.Space();
        }

        private bool VirtualTexturingInvalidGfxAPI(BuildTarget target, bool checkEditor)
        {
            GraphicsDeviceType[] gfxTypes = m_CurrentTarget.GetGraphicsAPIs_Internal(target);

            bool supportedAPI = true;
            foreach (GraphicsDeviceType api in gfxTypes)
            {
                supportedAPI &= UnityEngine.Rendering.VirtualTexturingEditor.Building.IsRenderAPISupported(api, target, checkEditor);
            }

            return !supportedAPI;
        }

        [AutoStaticsCleanupOnCodeReload] // lazy cache keyed on IBuildTarget; interface may be implemented by user code
        private static readonly Dictionary<IBuildTarget, GUIContent> virtualTexturingUnsupportedAPIContents = new();

        void ShowWarningIfVirtualTexturingUnsupportedByAPI(IBuildTarget buildTarget, bool checkEditor)
        {
            GUIContent warningText = null;
            if(!VirtualTexturingInvalidGfxAPI((BuildTarget)buildTarget.GetLegacyId, checkEditor))
                return;

            if (virtualTexturingUnsupportedAPIContents.TryGetValue(buildTarget, out var guiContent))
                warningText = guiContent;
            else
                warningText = virtualTexturingUnsupportedAPIContents[buildTarget] = L10n.TextContent($"The target {buildTarget.DisplayName} graphics API does not support Virtual Texturing. To target compatible graphics APIs, uncheck 'Auto Graphics API', and remove OpenGL ES 2/3 and OpenGLCoreOpenGLCore.", null, null, null);

            if (warningText != null)
                EditorGUILayout.HelpBox(warningText.text, MessageType.Warning);
        }

        // WebGPU
        private static IReadOnlyList<BuildTarget> k_WebGPUSupportedBuildTargets => new List<BuildTarget> {
            BuildTarget.WebGL,
            // The following is Google's Dawn native implementatation for WebGPU.
            BuildTarget.StandaloneWindows,
            BuildTarget.StandaloneWindows64,
            // Dawn currently isn't supported on OSX or Linux.
        };

        private bool CheckIfWebGPUInGfxAPIList()
        {
            foreach (var target in k_WebGPUSupportedBuildTargets)
            {
                if (m_CurrentTarget.GetGraphicsAPIs_Internal(target).Contains(GraphicsDeviceType.WebGPU))
                {
                    return true;
                }
            }

            return false;
        }

        private void OtherSectionIdentificationGUI(BuildPlatform platform, ISettingEditorExtension settingsExtension)
        {
            // Identification
            if (settingsExtension != null && settingsExtension.HasIdentificationGUI())
            {
                EditorGUILayout.LabelField(SettingsContent.identificationTitle, EditorStyles.boldLabel);
                settingsExtension.IdentificationSectionGUI();

                EditorGUILayout.Space();
            }
        }

        private void OtherSectionVulkanSettingsGUI(BuildPlatform platform, ISettingEditorExtension settingsExtension)
        {
            // Standalone targets don't have a settingsExtension but support vulkan
            if (settingsExtension != null && !settingsExtension.ShouldShowVulkanSettings())
                return;

            EditorGUILayout.LabelField(SettingsContent.vulkanSettingsTitle, EditorStyles.boldLabel);
            if (!IsPreset())
            {
                EditorGUILayout.PropertyField(m_VulkanEnableSetSRGBWrite, SettingsContent.vulkanEnableSetSRGBWrite);
                EditorGUILayout.PropertyField(m_VulkanNumSwapchainBuffers, SettingsContent.vulkanNumSwapchainBuffers);

                // Not a No-OP, VulkanNumSwapchainBuffers has native work that should run when active setting changes.
                if (IsActivePlayerSettingsEditor())
                {
                    PlayerSettings.vulkanNumSwapchainBuffers = m_VulkanNumSwapchainBuffers.uintValue;
                }
            }
            EditorGUILayout.PropertyField(m_VulkanEnableLateAcquireNextImage, SettingsContent.vulkanEnableLateAcquireNextImage);
            EditorGUILayout.PropertyField(m_VulkanEnableCommandBufferRecycling, SettingsContent.vulkanEnableCommandBufferRecycling);

            if (settingsExtension != null && settingsExtension.ShouldShowVulkanSettings())
                settingsExtension.VulkanSectionGUI();

            EditorGUILayout.Space();
        }

        private void OtherSectionD3D12SettingsGUI(BuildPlatform buildPlatform, ISettingEditorExtension settingsExtension)
        {
            if (buildPlatform.namedBuildTarget == NamedBuildTarget.WebGL) return;

            // Device filtering is meaningless on fixed-hardware consoles, even Xbox which uses D3D12.
            if (BuildTargetDiscovery.PlatformHasFlag(buildPlatform.defaultTarget, BuildTargetDiscovery.TargetAttributes.IsConsole)) return;

            // Standalone is a composite; check Windows (its only D3D12 target) so it shows on any Editor host.
            bool supportsD3D12 = buildPlatform.namedBuildTarget == NamedBuildTarget.Standalone
                ? BuildTargetDiscovery.BuildTargetSupportsRenderer(BuildTarget.StandaloneWindows64, GraphicsDeviceType.Direct3D12)
                : BuildTargetDiscovery.BuildTargetSupportsRenderer(buildPlatform, GraphicsDeviceType.Direct3D12);
            if (!supportsD3D12) return;

            EditorGUILayout.LabelField(SettingsContent.d3d12SettingsTitle, EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(m_D3D12FilterListsAsset, SettingsContent.d3d12FilterLists);

            if (BuildTargetDiscovery.BuildTargetSupportsRenderer(buildPlatform, GraphicsDeviceType.Direct3D12) &&
                buildPlatform.namedBuildTarget != NamedBuildTarget.WindowsStoreApps)
            {
                EditorGUILayout.PropertyField(m_D3D12CollectStateObjectDatabase, SettingsContent.d3d12CollectStateObjectDatabase);
            }

            EditorGUILayout.Space();
        }

        private void OtherSectionWebGPUSettingsGUI(BuildPlatform buildPlatform, ISettingEditorExtension settingsExtension)
        {
            if (buildPlatform.namedBuildTarget != NamedBuildTarget.WebGL) return;
            EditorGUILayout.LabelField(SettingsContent.webGPUSettingsTitle, EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(m_WebGPUFilterListAsset, SettingsContent.webGPUFilterLists);

            EditorGUILayout.Space();
        }

        internal void ShowPlatformIconsByKind(PlatformIconFieldGroup iconFieldGroup, bool foldByKind = true, bool foldBySubkind = true)
        {
            m_IconsEditor.ShowPlatformIconsByKind(iconFieldGroup, foldByKind, foldBySubkind);
        }

        internal static GUIContent GetApplicationIdentifierError(BuildTargetGroup targetGroup)
        {
            if (targetGroup == BuildTargetGroup.Android)
                return SettingsContentNonSearchable.packageNameError;

            return SettingsContentNonSearchable.applicationIdentifierError;
        }

        internal void ShowApplicationIdentifierUI(BuildTargetGroup targetGroup, string label, string tooltip)
        {
            if (!m_ApplicationIdentifier.serializedObject.isEditingMultipleObjects)
            {
                var overrideDefaultID = m_OverrideDefaultApplicationIdentifier.boolValue;
                var defaultIdentifier = String.Format("com.{0}.{1}", m_CompanyName.stringValue, m_ProductName.stringValue);
                var sanitizedDefault = PlayerSettings.SanitizeApplicationIdentifier(defaultIdentifier, targetGroup);
                var oldIdentifier = "";
                var buildTargetGroup = BuildPipeline.GetBuildTargetGroupName(targetGroup);
                string currentIdentifier;

                m_ApplicationIdentifier.TryGetMapEntry(buildTargetGroup, out var entry);

                if (entry != null)
                    oldIdentifier = entry.FindPropertyRelative("second").stringValue;

                if (overrideDefaultID)
                    currentIdentifier = oldIdentifier;
                else
                {
                    currentIdentifier = defaultIdentifier;
                    if (sanitizedDefault != oldIdentifier)
                        m_ApplicationIdentifier.SetMapValue(buildTargetGroup, sanitizedDefault);
                }

                EditorGUILayout.BeginVertical();
                EditorGUI.BeginChangeCheck();

                ApplicationIdentifierValidationResult validatedIdentifier;
                using (new EditorGUI.DisabledScope(!overrideDefaultID))
                {
                    validatedIdentifier = ValidateApplicationIdentifier(currentIdentifier, targetGroup);
                    currentIdentifier = EditorGUILayout.TextField(L10n.TextContent(label, tooltip, null, null), validatedIdentifier.sanitizedIdentifier);
                }

                if (EditorGUI.EndChangeCheck())
                {
                    validatedIdentifier = ValidateApplicationIdentifier(currentIdentifier, targetGroup);
                    m_ApplicationIdentifier.SetMapValue(buildTargetGroup, validatedIdentifier.sanitizedIdentifier);
                    validatedIdentifier.LogMessage();
                }

                validatedIdentifier.ShowHelpBox();

                EditorGUILayout.EndVertical();
            }
        }

        internal struct ApplicationIdentifierValidationResult
        {
            public string sanitizedIdentifier { get; private set; }
            public LogType? logMessageType { get; private set; }
            public string logMessage { get; private set; }
            public MessageType? helpBoxMessageType { get; private set; }
            public string helpBoxMessage { get; private set; }

            public ApplicationIdentifierValidationResult(string sanitizedIdentifier, LogType? logMessageType = null, string logMessage = null,
                MessageType? helpBoxMessageType = null, string helpBoxMessage = null)
            {
                this.sanitizedIdentifier = sanitizedIdentifier;
                this.logMessageType = logMessageType;
                this.logMessage = logMessage;
                this.helpBoxMessageType = helpBoxMessageType;
                this.helpBoxMessage = helpBoxMessage;
            }

            public void LogMessage()
            {
                if (!logMessageType.HasValue)
                    return;
                switch (logMessageType.Value)
                {
                    case LogType.Warning:
                        Debug.LogWarning(logMessage);
                        break;
                    case LogType.Error:
                        Debug.LogError(logMessage);
                        break;
                }
            }

            public void ShowHelpBox()
            {
                if (helpBoxMessageType.HasValue)
                    EditorGUILayout.HelpBox(helpBoxMessage, helpBoxMessageType.Value);
            }
        }
        internal static ApplicationIdentifierValidationResult ValidateApplicationIdentifier(string id, BuildTargetGroup buildTarget)
        {
            switch (id)
            {
                case "com.unity3d.player":
                case "com.Company.ProductName":
                    var warning = SettingsContentNonSearchable.unsetApplicationIdentifierWarning.text;
                    return new ApplicationIdentifierValidationResult(
                        id,
                        LogType.Warning, warning,
                        MessageType.Warning, warning
                    );
            }

            string sanitizedId = PlayerSettings.SanitizeApplicationIdentifier(id, buildTarget);
            if (!PlayerSettings.IsApplicationIdentifierValid(sanitizedId, buildTarget))
            {
                var errorMessage = GetApplicationIdentifierError(buildTarget).text;
                return new ApplicationIdentifierValidationResult(
                    sanitizedId,
                    LogType.Error, errorMessage,
                    MessageType.Error, errorMessage
                );
            }
            if (sanitizedId != id)
            {
                var warningMessage = SettingsContentNonSearchable.applicationIdentifierWarning.text;
                return new ApplicationIdentifierValidationResult(
                    sanitizedId,
                    LogType.Warning, warningMessage,
                    MessageType.Warning, warningMessage
                );
            }

            return new ApplicationIdentifierValidationResult(id);
        }

        internal static void ShowBuildNumberUI(SerializedProperty prop, NamedBuildTarget buildTarget, string label, string tooltip)
        {
            if (!prop.serializedObject.isEditingMultipleObjects)
            {
                prop.TryGetMapEntry(buildTarget.TargetName, out var entry);

                if (entry != null)
                {
                    var buildNumber = entry.FindPropertyRelative("second");
                    EditorGUILayout.PropertyField(buildNumber, L10n.TextContent(label, tooltip, null, null));
                }
            }
        }

        private bool ShouldRestartEditorToApplySetting()
        {
            return EditorUtility.DisplayDialog("Unity editor restart required", "The Unity editor must be restarted for this change to take effect.  Cancel to revert changes.", "Apply", "Cancel");
        }

        private ScriptingImplementation GetCurrentBackendForTarget(NamedBuildTarget namedBuildTarget)
        {
            if (m_ScriptingBackend.TryGetMapEntry(namedBuildTarget.TargetName, out var entry))
                return (ScriptingImplementation)entry.FindPropertyRelative("second").intValue;
            else
                return PlayerSettings.GetDefaultScriptingBackend(namedBuildTarget);
        }

        private Il2CppCompilerConfiguration GetCurrentIl2CppCompilerConfigurationForTarget(NamedBuildTarget namedBuildTarget)
        {
            if (m_Il2CppCompilerConfiguration.TryGetMapEntry(namedBuildTarget.TargetName, out var entry))
                return (Il2CppCompilerConfiguration)entry.FindPropertyRelative("second").intValue;
            else
                return Il2CppCompilerConfiguration.Release;
        }
        private Il2CppCodeGeneration GetCurrentIl2CppCodeGenerationForTarget(NamedBuildTarget namedBuildTarget)
        {
            if (m_Il2CppCodeGeneration.TryGetMapEntry(namedBuildTarget.TargetName, out var entry))
                return (Il2CppCodeGeneration)entry.FindPropertyRelative("second").intValue;
            else
                return Il2CppCodeGeneration.OptimizeSpeed;
        }

        private bool GetCurrentInvariantGlobalizationForTarget(NamedBuildTarget namedBuildTarget)
        {
            if (m_InvariantGlobalization.TryGetMapEntry(namedBuildTarget.TargetName, out var entry))
                return entry.FindPropertyRelative("second").boolValue;
            else
                return BuildTargetDiscovery.PlatformGroupHasFlag(namedBuildTarget.ToBuildTargetGroup(), TargetAttributes.DefaultsToInvariantGlobalization);
        }

        private ManagedStackTraceInformation GetCurrentManagedStackTraceInformationOptionForTarget(NamedBuildTarget namedBuildTarget)
        {
            if (m_ManagedStackTraceInformation.TryGetMapEntry(namedBuildTarget.TargetName, out var entry))
                return (ManagedStackTraceInformation)entry.FindPropertyRelative("second").intValue;
            else
                return ManagedStackTraceInformation.MethodOnly;
        }

        private Il2CppLTOMode GetCurrentIl2CppLTOModeForTarget(NamedBuildTarget namedBuildTarget, ISettingEditorExtension settingsExtension)
        {
            if (m_Il2CppLTOMode.TryGetMapEntry(namedBuildTarget.TargetName, out var entry))
                return (Il2CppLTOMode)entry.FindPropertyRelative("second").intValue;

            return PlayerSettings.GetIl2CppLTOMode(namedBuildTarget);
        }

        private ManagedStrippingLevel GetCurrentManagedStrippingLevelForTarget(NamedBuildTarget namedBuildTarget, ScriptingImplementation backend)
        {
            if (m_ManagedStrippingLevel.TryGetMapEntry(namedBuildTarget.TargetName, out var entry))
                return (ManagedStrippingLevel)entry.FindPropertyRelative("second").intValue;
            else
            {
                if (backend == ScriptingImplementation.IL2CPP)
                    return ManagedStrippingLevel.Minimal;
                else
                    return ManagedStrippingLevel.Disabled;
            }
        }

        static readonly ManagedCodeVariant[] k_ManagedCodeVariants = { ManagedCodeVariant.Debug, ManagedCodeVariant.Checked, ManagedCodeVariant.Instrumented, ManagedCodeVariant.Release };
        static readonly GUIContent[] k_ManagedCodeVariantNames =
        {
            L10n.TextContent("Debug", "Compiles C# code without optimizations. Defines DEBUG and all the same defines as the Checked variant. Used for debugging the code with a debugger.", null, null),
            L10n.TextContent("Checked", "Compiles C# code with optimizations. Defines UNITY_ENABLE_CHECKS, UNITY_ASSERTIONS and all the same defines as the Instrumented variant. Used for running the game with extra checks enabled.", null, null),
            L10n.TextContent("Instrumented", "Compiles C# code with optimizations. Defines UNITY_INCLUDE_INSTRUMENTATION and ENABLE_PROFILER. Used for profiling.", null, null),
            L10n.TextContent("Release", "Compiles C# code with optimizations. Used for running with all unnecessary code paths disabled and for shipping releases to users.", null, null),
        };

        private ManagedCodeVariant GetCurrentManagedCodeVariantForTarget(NamedBuildTarget namedBuildTarget)
        {
            if (m_ManagedCodeVariant.TryGetMapEntry(namedBuildTarget.TargetName, out var entry))
                return (ManagedCodeVariant)entry.FindPropertyRelative("second").intValue;
            return ManagedCodeVariant.Release;
        }

        private ApiCompatibilityLevel GetApiCompatibilityLevelForTarget(NamedBuildTarget namedBuildTarget)
        {
            // .NET is applied automatically, so it wins over the stored level, which may differ
            if (PlayerSettings.IsApiCompatibilityLevelForcedToNET(namedBuildTarget))
                return ApiCompatibilityLevel.NET;
            else if (m_APICompatibilityLevel.TryGetMapEntry(namedBuildTarget.TargetName, out var entry))
                return (ApiCompatibilityLevel)entry.FindPropertyRelative("second").intValue;
            else
                // See comment in EditorOnlyPlayerSettings regarding defaultApiCompatibilityLevel
                return (ApiCompatibilityLevel)m_DefaultAPICompatibilityLevel.intValue;
        }

        private void SetApiCompatibilityLevelForTarget(string targetGroup, ApiCompatibilityLevel apiCompatibilityLevel)
        {
            if (m_APICompatibilityLevel.TryGetMapEntry(targetGroup, out _))
                m_APICompatibilityLevel.SetMapValue(targetGroup, (int)apiCompatibilityLevel);
#pragma warning disable CS0618
            else if (apiCompatibilityLevel == ApiCompatibilityLevel.NET)
                m_APICompatibilityLevel.SetMapValue(targetGroup, (int)apiCompatibilityLevel);
#pragma warning restore CS0618
            else
                // See comment in EditorOnlyPlayerSettings regarding defaultApiCompatibilityLevel
                m_DefaultAPICompatibilityLevel.intValue = (int)apiCompatibilityLevel;
        }

        // Editor assemblies use .NET when the build target they compile for does: a build profile's own platform, or the active build target
        bool AreEditorAssembliesForcedToNET(BuildPlatform platform)
        {
            var editorBuildTarget = IsBuildProfileEditor() ? platform.namedBuildTarget : NamedBuildTarget.FromActiveSettings(EditorUserBuildSettings.activeBuildTarget);
            return GetApiCompatibilityLevelForTarget(editorBuildTarget) == ApiCompatibilityLevel.NET;
        }

        private EditorAssembliesCompatibilityLevel GetEditorAssembliesCompatibilityLevel(BuildPlatform platform)
        {
            if (AreEditorAssembliesForcedToNET(platform))
                return EditorAssembliesCompatibilityLevel.NET;
            return (EditorAssembliesCompatibilityLevel)m_EditorAssembliesCompatibilityLevel.intValue;
        }

        bool HasAnyNetFXCompatibilityLevel()
        {
            return m_CurrentTarget?.HasAnyNetFXCompatibilityLevel() ?? false;
        }

        private void SetEditorAssembliesCompatibilityLevel(EditorAssembliesCompatibilityLevel editorAssembliesCompatibilityLevel)
        {
            // We won't allow switching back to the "Default" value.
            if (editorAssembliesCompatibilityLevel != EditorAssembliesCompatibilityLevel.Default)
                m_EditorAssembliesCompatibilityLevel.intValue = (int)editorAssembliesCompatibilityLevel;
        }

        private const string kInputSystemPackageName = "com.unity.inputsystem";

        private static readonly Il2CppLTOMode[] m_Il2CppLTOModes = { Il2CppLTOMode.Full, Il2CppLTOMode.Thin };

        private void OtherSectionConfigurationGUI(BuildPlatform platform, ISettingEditorExtension settingsExtension)
        {
            // Configuration
            EditorGUILayout.LabelField(SettingsContent.configurationTitle, EditorStyles.boldLabel);

            // scripting runtime settings in play mode are not supported
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                // Scripting back-end
                bool allowCompilerConfigurationSelection = false;
                ScriptingImplementation currentBackend = GetCurrentBackendForTarget(platform.namedBuildTarget);
                using (new EditorGUI.DisabledScope(m_SerializedObject.isEditingMultipleObjects))
                {
                    using (var horizontal = new EditorGUILayout.HorizontalScope())
                    {
                        using (var propertyScope = new EditorGUI.PropertyScope(horizontal.rect, GUIContent.none, m_ScriptingBackend))
                        {
                            IScriptingImplementations scripting = ModuleManager.GetScriptingImplementations(platform.namedBuildTarget);

                            if (scripting == null)
                            {
                                allowCompilerConfigurationSelection = true; // All platforms that support only one scripting backend are IL2CPP platforms
                                BuildDisabledEnumPopup(SettingsContentNonSearchable.scriptingDefault, SettingsContent.scriptingBackend);
                            }
                            else
                            {
                                var backends = scripting.Enabled();

                                allowCompilerConfigurationSelection = currentBackend == ScriptingImplementation.IL2CPP && scripting.AllowIL2CPPCompilerConfigurationSelection();
                                ScriptingImplementation newBackend;

                                if (backends.Length == 1)
                                {
                                    newBackend = backends[0];
                                    BuildDisabledEnumPopup(GetNiceScriptingBackendName(backends[0]), SettingsContent.scriptingBackend);
                                }
                                else
                                {
                                    newBackend = BuildEnumPopup(SettingsContent.scriptingBackend, currentBackend, backends, GetNiceScriptingBackendNames(backends));
                                }

                                if (newBackend != currentBackend)
                                {
                                    m_ScriptingBackend.SetMapValue(platform.namedBuildTarget.TargetName, (int)newBackend);
                                    currentBackend = newBackend;
                                }
                            }
                        }
                    }
                }

                // Api Compatibility Level
                ApiCompatibilityLevel[] availableCompatibilityLevels;
                if (PlayerSettings.IsApiCompatibilityLevelForcedToNET(platform.namedBuildTarget))
                    availableCompatibilityLevels = [ApiCompatibilityLevel.NET];
                else if (Unsupported.IsSourceBuild())
                    availableCompatibilityLevels = [ApiCompatibilityLevel.NET_Unity_4_8, ApiCompatibilityLevel.NET_Standard, ApiCompatibilityLevel.NET];
                else
                    availableCompatibilityLevels = [ApiCompatibilityLevel.NET_Unity_4_8, ApiCompatibilityLevel.NET_Standard];

                using (new EditorGUI.DisabledScope(m_SerializedObject.isEditingMultipleObjects || availableCompatibilityLevels.Length == 1))
                {
                    using (var horizontal = new EditorGUILayout.HorizontalScope())
                    {
                        using (var propertyScope = new EditorGUI.PropertyScope(horizontal.rect, GUIContent.none, m_APICompatibilityLevel))
                        {
                            ApiCompatibilityLevel currentAPICompatibilityLevel = GetApiCompatibilityLevelForTarget(platform.namedBuildTarget);
                            ApiCompatibilityLevel newAPICompatibilityLevel = BuildEnumPopup(
                                SettingsContent.apiCompatibilityLevel,
                                currentAPICompatibilityLevel,
                                availableCompatibilityLevels,
                                GetNiceApiCompatibilityLevelNames(availableCompatibilityLevels)
                            );

                            if (newAPICompatibilityLevel != currentAPICompatibilityLevel)
                            {
                                SetApiCompatibilityLevelForTarget(platform.namedBuildTarget.TargetName, newAPICompatibilityLevel);

                                if (platform.IsActive())
                                {
                                    SetReason(RecompileReason.apiCompatibilityLevelModified);
                                }
                            }
                        }
                    }
                }

                // Editor Assemblies Compatibility level
                bool isEditorNetForced = AreEditorAssembliesForcedToNET(platform);
                using (new EditorGUI.DisabledScope(m_SerializedObject.isEditingMultipleObjects || isEditorNetForced || HasAnyNetFXCompatibilityLevel()))
                {
                    using (var horizontal = new EditorGUILayout.HorizontalScope())
                    {
                        using (var propertyScope = new EditorGUI.PropertyScope(horizontal.rect, GUIContent.none, m_EditorAssembliesCompatibilityLevel))
                        {
                            EditorAssembliesCompatibilityLevel currentEditorAssembliesCompatibilityLevel = GetEditorAssembliesCompatibilityLevel(platform);

                            List<EditorAssembliesCompatibilityLevel> availableEditorAssemblyCompatibilityLevels = new List<EditorAssembliesCompatibilityLevel>(3);
                            if (isEditorNetForced)
                            {
                                availableEditorAssemblyCompatibilityLevels.Add(EditorAssembliesCompatibilityLevel.NET);
                            }
                            else
                            {
                                if (currentEditorAssembliesCompatibilityLevel == EditorAssembliesCompatibilityLevel.Default)
                                {
                                    availableEditorAssemblyCompatibilityLevels.Add(EditorAssembliesCompatibilityLevel.Default);
                                }

                                availableEditorAssemblyCompatibilityLevels.Add(EditorAssembliesCompatibilityLevel.NET_Unity_4_8);
                                availableEditorAssemblyCompatibilityLevels.Add(EditorAssembliesCompatibilityLevel.NET_Standard);
                            }

                            var newEditorAssembliesCompatibilityLevel = BuildEnumPopup(
                               SettingsContent.editorAssembliesCompatibilityLevel,
                               currentEditorAssembliesCompatibilityLevel,
                               availableEditorAssemblyCompatibilityLevels.ToArray(),
                               GetNiceEditorAssembliesCompatibilityLevelNames(availableEditorAssemblyCompatibilityLevels.ToArray())
                           );
                            if (newEditorAssembliesCompatibilityLevel != currentEditorAssembliesCompatibilityLevel)
                            {
                                SetEditorAssembliesCompatibilityLevel(newEditorAssembliesCompatibilityLevel);

                                if (platform.IsActive())
                                {
                                    SetReason(RecompileReason.editorAssembliesCompatibilityLevelModified);
                                }
                            }
                        }
                    }
                }

                // Il2cpp Code Generation
                using (new EditorGUI.DisabledScope(m_SerializedObject.isEditingMultipleObjects))
                {
                    using (var horizontal = new EditorGUILayout.HorizontalScope())
                    {
                        using (var propertyScope = new EditorGUI.PropertyScope(horizontal.rect, GUIContent.none, m_Il2CppCodeGeneration))
                        {
                            using (new EditorGUI.DisabledScope(currentBackend != ScriptingImplementation.IL2CPP))
                            {
                                var currentCodeGeneration = GetCurrentIl2CppCodeGenerationForTarget(platform.namedBuildTarget);

                                var codeGenerationValues = new[] { Il2CppCodeGeneration.OptimizeSpeed, Il2CppCodeGeneration.OptimizeSize };
                                var newCodeGeneration = BuildEnumPopup(SettingsContent.il2cppCodeGeneration, currentCodeGeneration, codeGenerationValues, SettingsContent.il2cppCodeGenerationNames);

                                if (currentCodeGeneration != newCodeGeneration)
                                    m_Il2CppCodeGeneration.SetMapValue(platform.namedBuildTarget.TargetName, (int)newCodeGeneration);
                            }
                        }
                    }
                }

                // Invariant Globalization
                using (new EditorGUI.DisabledScope(m_SerializedObject.isEditingMultipleObjects))
                {
                    using (var horizontal = new EditorGUILayout.HorizontalScope())
                    {
                        using (var propertyScope = new EditorGUI.PropertyScope(horizontal.rect, GUIContent.none, m_InvariantGlobalization))
                        {
                            var currentInvariantGlobalization = GetCurrentInvariantGlobalizationForTarget(platform.namedBuildTarget);
                            var newInvariantGlobalization = EditorGUILayout.Toggle(SettingsContent.invariantGlobalization, currentInvariantGlobalization);

                            if (currentInvariantGlobalization != newInvariantGlobalization)
                                m_InvariantGlobalization.SetMapValue(platform.namedBuildTarget.TargetName, newInvariantGlobalization);
                        }
                    }
                }

                // Il2cpp Compiler Configuration
                using (new EditorGUI.DisabledScope(m_SerializedObject.isEditingMultipleObjects))
                {
                    using (var horizontal = new EditorGUILayout.HorizontalScope())
                    {
                        using (var propertyScope = new EditorGUI.PropertyScope(horizontal.rect, GUIContent.none, m_Il2CppCompilerConfiguration))
                        {
                            using (new EditorGUI.DisabledScope(!allowCompilerConfigurationSelection))
                            {
                                Il2CppCompilerConfiguration currentConfiguration = GetCurrentIl2CppCompilerConfigurationForTarget(platform.namedBuildTarget);

                                var configurations = GetIl2CppCompilerConfigurations();
                                var configurationNames = GetIl2CppCompilerConfigurationNames();

                                var newConfiguration = BuildEnumPopup(SettingsContent.il2cppCompilerConfiguration, currentConfiguration, configurations, configurationNames);

                                if (currentConfiguration != newConfiguration)
                                    m_Il2CppCompilerConfiguration.SetMapValue(platform.namedBuildTarget.TargetName, (int)newConfiguration);
                            }
                        }
                    }
                }

                // Il2Cpp LTO settings (e.g. thin LTO)
                using (new EditorGUI.DisabledScope(m_SerializedObject.isEditingMultipleObjects))
                {
                    using (var horizontal = new EditorGUILayout.HorizontalScope())
                    {
                        using (var propertyScope = new EditorGUI.PropertyScope(horizontal.rect, GUIContent.none, m_Il2CppLTOMode))
                        {
                            bool showLtoSettings = settingsExtension != null && settingsExtension.ShouldShowIl2CppLTOSettings();
                            bool isMaster = GetCurrentIl2CppCompilerConfigurationForTarget(platform.namedBuildTarget) == Il2CppCompilerConfiguration.Master;

                            if (showLtoSettings && isMaster)
                            {
                                // Only enable LTO selection if compiler selection is allowed
                                using (new EditorGUI.DisabledScope(!allowCompilerConfigurationSelection))
                                {
                                    Il2CppLTOMode currentMode = GetCurrentIl2CppLTOModeForTarget(platform.namedBuildTarget, settingsExtension);
                                    var newMode = BuildEnumPopup(SettingsContent.il2CppLTOMode, currentMode, m_Il2CppLTOModes, SettingsContentNonSearchable.il2CppLTOModeOptions);

                                    if (currentMode != newMode)
                                        m_Il2CppLTOMode.SetMapValue(platform.namedBuildTarget.TargetName, (int)newMode);
                                }
                            }
                            else if (showLtoSettings)
                            {
                                // On Debug/Release, LTO is not applied, show a disabled "None" label
                                using (new EditorGUI.DisabledScope(true))
                                {
                                    EditorGUILayout.Popup(SettingsContent.il2CppLTOModeDisabled, 0, SettingsContentNonSearchable.il2CppLTOModeNoneOption);
                                }
                            }
                        }
                    }
                }


                // Managed Stack Trace Configuration
                using (new EditorGUI.DisabledScope(platform.namedBuildTarget == NamedBuildTarget.WebGL))
                {
                    ManagedStackTraceInformation config = GetCurrentManagedStackTraceInformationOptionForTarget(platform.namedBuildTarget);

                    var newConfiguration = BuildEnumPopup(SettingsContent.managedStackTraceInformation, config,
                        GetManagedStackTraceOptions(), GetManagedStackTraceOptionNames());

                    if (config != newConfiguration)
                        m_ManagedStackTraceInformation.SetMapValue(platform.namedBuildTarget.TargetName, (int)newConfiguration);
                }

                if (currentBackend == ScriptingImplementation.CoreCLR)
                {
                    // Incremental GC is a Mono/Boehm GC feature and does not apply to the CoreCLR runtime,
                    // so show the toggle unchecked and disabled without modifying the stored value.
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUILayout.Toggle(SettingsContent.gcIncremental, false);
                }
                else
                {
                    bool gcIncrementalEnabled = BuildPipeline.IsFeatureSupported("ENABLE_SCRIPTING_GC_WBARRIERS", platform.defaultTarget);

                    using (new EditorGUI.DisabledScope(!gcIncrementalEnabled))
                    {
                        var oldValue = m_GCIncremental.boolValue;
                        EditorGUILayout.PropertyField(m_GCIncremental, SettingsContent.gcIncremental);
                        if (m_GCIncremental.boolValue != oldValue)
                        {
                            if (!IsActivePlayerSettingsEditor())
                            {
                                return;
                            }
                            // Give the user a chance to change mind and revert changes.
                            if (ShouldRestartEditorToApplySetting())
                            {
                                m_GCIncremental.serializedObject.ApplyModifiedProperties();
                                EditorApplication.delayCall += EditorApplication.RestartEditorAndRecompileScripts;
                            }
                            else
                                m_GCIncremental.boolValue = oldValue;
                        }
                    }
                }
            }

            var insecureHttp = BuildEnumPopup(m_InsecureHttpOption, SettingsContent.insecureHttpOption, new[] { InsecureHttpOption.NotAllowed, InsecureHttpOption.DevelopmentOnly, InsecureHttpOption.AlwaysAllowed }, SettingsContentNonSearchable.insecureHttpOptions);
            if (insecureHttp == InsecureHttpOption.AlwaysAllowed)
                EditorGUILayout.HelpBox(SettingsContentNonSearchable.insecureHttpWarning.text, MessageType.Warning);

            // Privacy permissions
            bool showPrivacyPermissions =
                platform.namedBuildTarget == NamedBuildTarget.iOS || platform.namedBuildTarget == NamedBuildTarget.tvOS || platform.namedBuildTarget == NamedBuildTarget.VisionOS;

            if (showPrivacyPermissions)
            {
                EditorGUILayout.PropertyField(m_CameraUsageDescription, SettingsContent.cameraUsageDescription);
                EditorGUILayout.PropertyField(m_MicrophoneUsageDescription, SettingsContent.microphoneUsageDescription);

                if (platform.namedBuildTarget == NamedBuildTarget.iOS || platform.namedBuildTarget == NamedBuildTarget.tvOS || platform.namedBuildTarget == NamedBuildTarget.VisionOS)
                    EditorGUILayout.PropertyField(m_LocationUsageDescription, SettingsContent.locationUsageDescription);
            }

            bool showMobileSection =
                platform.namedBuildTarget == NamedBuildTarget.iOS ||
                platform.namedBuildTarget == NamedBuildTarget.tvOS ||
                platform.namedBuildTarget == NamedBuildTarget.Android ||
                platform.namedBuildTarget == NamedBuildTarget.WindowsStoreApps;

            // mobile-only settings
            if (showMobileSection)
            {
                bool supportsAccelerometerFrequency =
                    platform.namedBuildTarget == NamedBuildTarget.iOS ||
                    platform.namedBuildTarget == NamedBuildTarget.tvOS ||
                    platform.namedBuildTarget == NamedBuildTarget.WindowsStoreApps;
                if (supportsAccelerometerFrequency)
                    EditorGUILayout.PropertyField(m_AccelerometerFrequency, SettingsContent.accelerometerFrequency);

                if (platform.namedBuildTarget == NamedBuildTarget.iOS || platform.namedBuildTarget == NamedBuildTarget.tvOS || platform.namedBuildTarget == NamedBuildTarget.Android)
                {
                    EditorGUILayout.PropertyField(m_MuteOtherAudioSources, SettingsContent.muteOtherAudioSources);

                    if (m_MuteOtherAudioSources.boolValue == false && platform.namedBuildTarget == NamedBuildTarget.iOS)
                        EditorGUILayout.HelpBox(SettingsContentNonSearchable.iOSExternalAudioInputNotSupported.text, MessageType.Warning);
                }

                // TVOS TODO: check what should stay or go
                if (platform.namedBuildTarget == NamedBuildTarget.iOS || platform.namedBuildTarget == NamedBuildTarget.tvOS)
                {
                    if (platform.namedBuildTarget == NamedBuildTarget.iOS)
                    {
                        EditorGUILayout.PropertyField(m_PrepareIOSForRecording, SettingsContent.prepareIOSForRecording);
                        EditorGUILayout.PropertyField(m_ForceIOSSpeakersWhenRecording, SettingsContent.forceIOSSpeakersWhenRecording);


                        EditorGUILayout.PropertyField(m_AdjustIOSFPSUsingThermalState, SettingsContent.adjustIOSFPSUsingThermalState);

                        using (new EditorGUI.DisabledScope(!m_AdjustIOSFPSUsingThermalState.boolValue))
                        {
                            using (new EditorGUI.IndentLevelScope())
                            {
                                EditorGUILayout.PropertyField(m_SeriousThermalStateIOSFPS, SettingsContent.thermalStateSeriousIOSFPS);
                                EditorGUILayout.PropertyField(m_CriticalThermalStateIOSFPS, SettingsContent.thermalStateCriticalIOSFPS);
                            }
                        }
                    }
                    EditorGUILayout.PropertyField(m_UIRequiresPersistentWiFi, SettingsContent.UIRequiresPersistentWiFi);
                }
            }

            if (platform.namedBuildTarget == NamedBuildTarget.iOS || platform.namedBuildTarget == NamedBuildTarget.tvOS || platform.namedBuildTarget == NamedBuildTarget.VisionOS)
                EditorGUILayout.PropertyField(m_IOSURLSchemes, SettingsContent.iOSURLSchemes, true);

            // Active input handling
            if (platform.namedBuildTarget != NamedBuildTarget.Server)
            {
                using (var vertical = new EditorGUILayout.VerticalScope())
                {
                    var currValue = m_ActiveInputHandler.intValue;

                    using (var propertyScope = new EditorGUI.PropertyScope(vertical.rect, GUIContent.none, m_ActiveInputHandler))
                    {
                        m_ActiveInputHandler.intValue = EditorGUILayout.Popup(SettingsContent.activeInputHandling, m_ActiveInputHandler.intValue, SettingsContent.activeInputHandlingOptions);
                    }

                    if (m_ActiveInputHandler.intValue != currValue)
                    {
                        if (!IsActivePlayerSettingsEditor())
                        {
                            return;
                        }
                        // Give the user a chance to change mind and revert changes.
                        if (ShouldRestartEditorToApplySetting())
                        {
                            m_ActiveInputHandler.serializedObject.ApplyModifiedProperties();
                            EditorApplication.delayCall += EditorApplication.RestartEditorAndRecompileScripts;
                        }
                        else
                            m_ActiveInputHandler.intValue = currValue;
                    }
                    var isInputSystemPackageInstalled = UnityEditor.PackageManager.PackageInfo.IsPackageRegistered(kInputSystemPackageName);
                    if(m_ActiveInputHandler.intValue != 0 && !isInputSystemPackageInstalled)
                    {
                        EditorGUILayout.HelpBox(SettingsContentNonSearchable.activeInputHandlingError.text, MessageType.Error, true);
                    }
                    if(m_ActiveInputHandler.intValue != 1)
                    {
                        EditorGUILayout.HelpBox(SettingsContentNonSearchable.activeInputHandlingDeprecationError.text, MessageType.Warning, true);
                    }
                }
            }

            EditorGUILayout.PropertyField(m_CallOnDisableOnAssetBundleUnload, SettingsContent.callOnDisableOnAssetBundleUnload);

            if (settingsExtension != null)
                settingsExtension.ConfigurationSectionGUI();

            EditorGUILayout.Space();
        }

        private string GetScriptingDefineSymbolsForGroup(NamedBuildTarget buildTarget)
        {
            string defines = string.Empty;
            if (m_ScriptingDefines.TryGetMapEntry(buildTarget.TargetName, out var entry))
            {
                defines = entry.FindPropertyRelative("second").stringValue;
            }
            return defines;
        }

        private void SetScriptingDefineSymbolsForGroup(NamedBuildTarget buildTarget, string[] defines)
        {
            m_ScriptingDefines.SetMapValue(buildTarget.TargetName, ScriptingDefinesHelper.ConvertScriptingDefineArrayToString(defines));
        }

        string[] GetAdditionalCompilerArgumentsForGroup(NamedBuildTarget buildTarget)
        {
            if (m_AdditionalCompilerArguments.TryGetMapEntry(buildTarget.TargetName, out var entry))
            {
                var serializedArguments = entry.FindPropertyRelative("second");
                var arguments = new string[serializedArguments.arraySize];

                for (int i = 0; i < serializedArguments.arraySize; ++i)
                {
                    arguments[i] = serializedArguments.GetArrayElementAtIndex(i).stringValue;
                }

                return arguments;
            }

            return Array.Empty<string>();
        }

        void SetAdditionalCompilerArgumentsForGroup(NamedBuildTarget buildTarget, string[] arguments)
        {
            m_AdditionalCompilerArguments.SetMapValue(buildTarget.TargetName, arguments);
        }

        bool GetCaptureStartupLogsForTarget(NamedBuildTarget buildTarget)
        {
            if (m_CaptureStartupLogs.TryGetMapEntry(buildTarget.TargetName, out var entry))
            {
                if (entry != null)
                    return entry.FindPropertyRelative("second").boolValue;
            }
            return buildTarget == NamedBuildTarget.Server ? true : false;
        }

        private void OtherSectionScriptCompilationGUI(BuildPlatform platform)
        {
            // Configuration
            EditorGUILayout.LabelField(SettingsContent.scriptCompilationTitle, EditorStyles.boldLabel);

            // User script defines
            using (new EditorGUI.DisabledScope(m_SerializedObject.isEditingMultipleObjects))
            {
                using (var vertical = new EditorGUILayout.VerticalScope())
                {
                    if (m_SerializedScriptingDefinesArray == null || scriptingDefineSymbolsList == null)
                    {
                        InitReorderableScriptingDefineSymbolsList(platform.namedBuildTarget);
                    }

                    if (lastNamedBuildTarget.TargetName == platform.namedBuildTarget.TargetName)
                    {
                        DoLayoutListIndented(scriptingDefineSymbolsList);
                    }
                    else
                    {
                        // If platform changes, update define symbols
                        var serializedScriptingDefines = GetScriptingDefineSymbolsForGroup(platform.namedBuildTarget);
                        m_SerializedScriptingDefinesArray = ScriptingDefinesHelper.ConvertScriptingDefineStringToArray(serializedScriptingDefines);
                        UpdateScriptingDefineSymbolsLists();
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();

                        var GUIState = GUI.enabled;

                        GUI.enabled = m_SerializedScriptingDefinesArray.Length > 0;

                        if (GUILayout.Button(SettingsContent.scriptingDefineSymbolsCopyDefines, EditorStyles.miniButton))
                        {
                            EditorGUIUtility.systemCopyBuffer = GetScriptingDefineSymbolsForGroup(platform.namedBuildTarget);
                        }

                        GUI.enabled = hasScriptingDefinesBeenModified;

                        if (GUILayout.Button(SettingsContentNonSearchable.scriptingDefineSymbolsApplyRevert, EditorStyles.miniButton))
                        {
                            // Make sure to remove focus from reorderable list text field on revert
                            GUI.FocusControl(null);

                            UpdateScriptingDefineSymbolsLists();
                        }

                        if (GUILayout.Button(SettingsContentNonSearchable.scriptingDefineSymbolsApply, EditorStyles.miniButton))
                        {
                            // Make sure to remove focus from reorderable list text field on apply
                            GUI.FocusControl(null);
                            scriptingDefinesList.RemoveAll(string.IsNullOrWhiteSpace);
                            SetScriptingDefineSymbolsForGroup(platform.namedBuildTarget, scriptingDefinesList.ToArray());

                            // Get Scripting Define Symbols without duplicates
                            var serializedScriptingDefines = GetScriptingDefineSymbolsForGroup(platform.namedBuildTarget);
                            m_SerializedScriptingDefinesArray = ScriptingDefinesHelper.ConvertScriptingDefineStringToArray(serializedScriptingDefines);
                            UpdateScriptingDefineSymbolsLists();

                            if (platform.IsActive())
                                SetReason(RecompileReason.scriptingDefineSymbolsModified);
                        }

                        // Set previous GUIState
                        GUI.enabled = GUIState;
                    }

                    scriptingDefinesControlID = EditorGUIUtility.s_LastControlID;
                }

                EditorGUILayout.Space();

                using (var vertical = new EditorGUILayout.VerticalScope())
                {
                    if (serializedAdditionalCompilerArguments == null || additionalCompilerArgumentsReorderableList == null)
                    {
                        InitReorderableAdditionalCompilerArgumentsList(platform.namedBuildTarget);
                    }

                    using (new EditorGUI.PropertyScope(vertical.rect, GUIContent.none, m_AdditionalCompilerArguments))
                    {
                        if (lastNamedBuildTarget.TargetName == platform.namedBuildTarget.TargetName)
                        {
                            DoLayoutListIndented(additionalCompilerArgumentsReorderableList);
                        }
                        else
                        {
                            // If platform changes, update define symbols
                            serializedAdditionalCompilerArguments = GetAdditionalCompilerArgumentsForGroup(platform.namedBuildTarget);
                            UpdateAdditionalCompilerArgumentsLists();
                        }

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.FlexibleSpace();

                            using (new EditorGUI.DisabledScope(!hasAdditionalCompilerArgumentsBeenModified))
                            {
                                if (GUILayout.Button(SettingsContentNonSearchable.scriptingDefineSymbolsApplyRevert, EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                                {
                                    UpdateAdditionalCompilerArgumentsLists();
                                }

                                if (GUILayout.Button(SettingsContentNonSearchable.scriptingDefineSymbolsApply, EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                                {
                                    additionalCompilerArgumentsList.RemoveAll(string.IsNullOrWhiteSpace);
                                    SetAdditionalCompilerArgumentsForGroup(platform.namedBuildTarget, additionalCompilerArgumentsList.ToArray());

                                    // Get Additional Compiler Arguments without duplicates
                                    serializedAdditionalCompilerArguments = GetAdditionalCompilerArgumentsForGroup(platform.namedBuildTarget);
                                    UpdateAdditionalCompilerArgumentsLists();

                                    if (platform.IsActive())
                                    {
                                        SetReason(RecompileReason.additionalCompilerArgumentsModified);
                                    }
                                }
                            }
                        }
                    }
                    //We want to cache latest build target only after rendering both Scripting Defines and Additional Args
                    //Because both elements share the same logic
                    lastNamedBuildTarget = platform.namedBuildTarget;
                }
            }

            // Suppress common warnings
            EditorGUILayout.PropertyField(m_SuppressCommonWarnings, SettingsContent.suppressCommonWarnings);
            if (serializedSuppressCommonWarnings != m_SuppressCommonWarnings.boolValue)
            {
                serializedSuppressCommonWarnings = m_SuppressCommonWarnings.boolValue;
                if (!isPresetSelectorActive)
                    SetReason(RecompileReason.suppressCommonWarningsModified);
            }

            // Use deterministic compliation
            EditorGUILayout.PropertyField(m_UseDeterministicCompilation, SettingsContent.useDeterministicCompilation);
            if (serializedUseDeterministicCompilation != m_UseDeterministicCompilation.boolValue)
            {
                serializedUseDeterministicCompilation = m_UseDeterministicCompilation.boolValue;
                if (!isPresetSelectorActive)
                    SetReason(RecompileReason.useDeterministicCompilationModified);
            }
        }

        void DrawTextField(Rect rect, int index)
        {
            // Handle list selection before the TextField grabs input
            Event evt = Event.current;
            if (evt.type == EventType.MouseDown && rect.Contains(evt.mousePosition))
            {
                if (scriptingDefineSymbolsList.index != index)
                {
                    scriptingDefineSymbolsList.index = index;
                    scriptingDefineSymbolsList.onSelectCallback?.Invoke(scriptingDefineSymbolsList);
                }
            }

            string define = scriptingDefinesList[index];
            scriptingDefinesList[index] = EditorGUI.TextField(rect, scriptingDefinesList[index]);

            if (!scriptingDefinesList[index].Equals(define))
                SetScriptingDefinesListDirty();
        }

        void DrawTextFieldAdditionalCompilerArguments(Rect rect, int index)
        {
            // Handle list selection before the TextField grabs input
            Event evt = Event.current;
            if (evt.type == EventType.MouseDown && rect.Contains(evt.mousePosition))
            {
                if (additionalCompilerArgumentsReorderableList.index != index)
                {
                    additionalCompilerArgumentsReorderableList.index = index;
                    additionalCompilerArgumentsReorderableList.onSelectCallback?.Invoke(additionalCompilerArgumentsReorderableList);
                }
            }

            string additionalCompilerArgument = additionalCompilerArgumentsList[index];
            additionalCompilerArgumentsList[index] = GUI.TextField(rect, additionalCompilerArgumentsList[index]);
            if (!additionalCompilerArgumentsList[index].Equals(additionalCompilerArgument))
                SetAdditionalCompilerArgumentListDirty();
        }

        void AddScriptingDefineCallback(ReorderableList list)
        {
            scriptingDefinesList.Add("");
            SetScriptingDefinesListDirty();
        }

        void RemoveScriptingDefineCallback(ReorderableList list)
        {
            scriptingDefinesList.RemoveAt(list.index);
            SetScriptingDefinesListDirty();
        }

        void DrawScriptingDefinesHeaderCallback(Rect rect)
        {
            using (new EditorGUI.PropertyScope(rect, GUIContent.none, m_ScriptingDefines))
            {
                GUI.Label(rect, SettingsContent.scriptingDefineSymbols, EditorStyles.label);
            }
        }

        void SetScriptingDefinesListDirty(ReorderableList list = null)
        {
            // m_SerializedScriptingDefinesArray contains the serialized scripting define values
            // scriptingDefinesList is the list of all scripting define entries in memory, and is initialized with the list of serialized values
            if (m_SerializedScriptingDefinesArray == null || scriptingDefinesList.Count < m_SerializedScriptingDefinesArray.Length)
            {
                hasScriptingDefinesBeenModified = true;
                return;
            }

            // This loop updates hasScriptingDefinesBeenModified if there's a difference between the in-memory values and the serialized values
            // For indices present in the serialized array, compare corresponding entries
            // For extra in-memory entries (beyond the serialized array), any non-empty entry is considered a modification.
            for (int i = 0; i < scriptingDefinesList.Count; i++)
            {
                if (i < m_SerializedScriptingDefinesArray.Length)
                {
                    if (!string.Equals(scriptingDefinesList[i], m_SerializedScriptingDefinesArray[i]))
                    {
                        hasScriptingDefinesBeenModified = true;
                        return;
                    }
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(scriptingDefinesList[i]))
                    {
                        hasScriptingDefinesBeenModified = true;
                        return;
                    }
                }
            }
            hasScriptingDefinesBeenModified = false;
        }

        void AddAdditionalCompilerArgumentCallback(ReorderableList list)
        {
            additionalCompilerArgumentsList.Add("");
            SetAdditionalCompilerArgumentListDirty();
        }

        void RemoveAdditionalCompilerArgumentCallback(ReorderableList list)
        {
            additionalCompilerArgumentsList.RemoveAt(list.index);
            SetAdditionalCompilerArgumentListDirty();
        }

        void SetAdditionalCompilerArgumentListDirty(ReorderableList list = null)
        {
            // serializedAdditionalCompilerArguments contains the serialized compiler arguments
            // additionalCompilerArgumentsList is the list of all compiler arguments in memory, and is initialized with the list of serialized values
            if (serializedAdditionalCompilerArguments == null || additionalCompilerArgumentsList.Count < serializedAdditionalCompilerArguments.Length)
            {
                hasAdditionalCompilerArgumentsBeenModified = true;
                return;
            }

            // This loop updates hasAdditionalCompilerArgumentsBeenModified if there's a difference between the in-memory values and the serialized values
            // For indices present in the serialized array, compare corresponding entries.
            // For extra in-memory entries (beyond the serialized array), any non-empty entry is considered a modification.
            for (int i = 0; i < additionalCompilerArgumentsList.Count; i++)
            {
                if (i < serializedAdditionalCompilerArguments.Length)
                {
                    if (!string.Equals(additionalCompilerArgumentsList[i], serializedAdditionalCompilerArguments[i]))
                    {
                        hasAdditionalCompilerArgumentsBeenModified = true;
                        return;
                    }
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(additionalCompilerArgumentsList[i]))
                    {
                        hasAdditionalCompilerArgumentsBeenModified = true;
                        return;
                    }
                }
            }
            hasAdditionalCompilerArgumentsBeenModified = false;
        }

        private void OtherSectionOptimizationGUI(BuildPlatform platform)
        {
            // Optimization
            EditorGUILayout.LabelField(SettingsContent.optimizationTitle, EditorStyles.boldLabel);

            if (platform.namedBuildTarget == NamedBuildTarget.Server)
                EditorGUILayout.PropertyField(m_DedicatedServerOptimizations, SettingsContent.dedicatedServerOptimizations);

            EditorGUILayout.PropertyField(m_BakeCollisionMeshes, SettingsContent.bakeCollisionMeshes);

            if (IsPreset())
                EditorGUI.indentLevel++;

            EditorGUILayout.PropertyField(m_PreloadedAssets, SettingsContent.preloadedAssets, true);

            if (IsPreset())
                EditorGUI.indentLevel--;

            bool platformSupportsStripping = !BuildTargetDiscovery.PlatformGroupHasFlag(platform.namedBuildTarget.ToBuildTargetGroup(), TargetAttributes.StrippingNotSupported);

            if (platformSupportsStripping)
            {
                ScriptingImplementation backend = GetCurrentBackendForTarget(platform.namedBuildTarget);
                if (BuildPipeline.IsFeatureSupported("ENABLE_ENGINE_CODE_STRIPPING", platform.defaultTarget) && backend == ScriptingImplementation.IL2CPP)
                    EditorGUILayout.PropertyField(m_StripEngineCode, SettingsContent.stripEngineCode);

                using (var vertical = new EditorGUILayout.VerticalScope())
                {
                    using (var propertyScope = new EditorGUI.PropertyScope(vertical.rect, GUIContent.none, m_ManagedStrippingLevel))
                    {
                        var availableStrippingLevels = GetAvailableManagedStrippingLevels(backend);
                        ManagedStrippingLevel currentManagedStrippingLevel = GetCurrentManagedStrippingLevelForTarget(platform.namedBuildTarget, backend);
                        ManagedStrippingLevel newManagedStrippingLevel;

                        newManagedStrippingLevel = BuildEnumPopup(SettingsContent.managedStrippingLevel, currentManagedStrippingLevel, availableStrippingLevels, GetNiceManagedStrippingLevelNames(availableStrippingLevels));
                        if (newManagedStrippingLevel != currentManagedStrippingLevel)
                            m_ManagedStrippingLevel.SetMapValue(platform.namedBuildTarget.TargetName, (int)newManagedStrippingLevel);
                    }
                }
            }

            using (var vertical = new EditorGUILayout.VerticalScope())
            {
                using (var propertyScope = new EditorGUI.PropertyScope(vertical.rect, GUIContent.none, m_ManagedCodeVariant))
                {
                    ManagedCodeVariant currentVariant = GetCurrentManagedCodeVariantForTarget(platform.namedBuildTarget);
                    ManagedCodeVariant newVariant = BuildEnumPopup(SettingsContent.managedCodeVariant, currentVariant, k_ManagedCodeVariants, k_ManagedCodeVariantNames);
                    if (newVariant != currentVariant)
                        m_ManagedCodeVariant.SetMapValue(platform.namedBuildTarget.TargetName, (int)newVariant);
                }
            }

            if (platform.namedBuildTarget == NamedBuildTarget.iOS || platform.namedBuildTarget == NamedBuildTarget.tvOS)
            {
                EditorGUILayout.PropertyField(m_IPhoneScriptCallOptimization, SettingsContent.iPhoneScriptCallOptimization);
            }
            if (platform.namedBuildTarget == NamedBuildTarget.Android)
            {
                EditorGUILayout.PropertyField(m_AndroidProfiler, SettingsContent.enableInternalProfiler);
            }

            EditorGUILayout.Space();

            // Vertex compression flags dropdown
            VertexChannelCompressionFlags vertexFlags = (VertexChannelCompressionFlags)m_VertexChannelCompressionMask.intValue;
            vertexFlags = (VertexChannelCompressionFlags)EditorGUILayout.EnumFlagsField(SettingsContent.vertexChannelCompressionMask, vertexFlags);
            m_VertexChannelCompressionMask.intValue = (int)vertexFlags;

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(m_StripUnusedMeshComponents, SettingsContent.stripUnusedMeshComponents);
            if (EditorGUI.EndChangeCheck())
                BuildSettingsAnalytics.SendSettingChanged("optimize_mesh_data", m_StripUnusedMeshComponents.boolValue, platform.defaultTarget);

            EditorGUILayout.PropertyField(m_MipStripping, SettingsContent.mipStripping);

            EditorGUILayout.Space();
        }

        static readonly ManagedStrippingLevel[] mono_levels = new ManagedStrippingLevel[] { ManagedStrippingLevel.Disabled, ManagedStrippingLevel.Minimal, ManagedStrippingLevel.Medium, ManagedStrippingLevel.High };
        static readonly ManagedStrippingLevel[] il2cpp_levels = new ManagedStrippingLevel[] { ManagedStrippingLevel.Minimal, ManagedStrippingLevel.Medium, ManagedStrippingLevel.High };
        // stripping levels vary based on scripting backend
        private ManagedStrippingLevel[] GetAvailableManagedStrippingLevels(ScriptingImplementation backend)
        {
            if (backend == ScriptingImplementation.IL2CPP)
            {
                return il2cpp_levels;
            }
            else
            {
                return mono_levels;
            }
        }

        static readonly Il2CppCompilerConfiguration[] m_Il2cppCompilerConfigurations = new Il2CppCompilerConfiguration[]
        {
            Il2CppCompilerConfiguration.Debug,
            Il2CppCompilerConfiguration.Release,
            Il2CppCompilerConfiguration.Master,
        };
        [NoAutoStaticsCleanup] // lazy-built GUIContent names; rebuilt on next GUI call if null
        static GUIContent[] m_Il2cppCompilerConfigurationNames;

        private Il2CppCompilerConfiguration[] GetIl2CppCompilerConfigurations()
        {
            return m_Il2cppCompilerConfigurations;
        }

        private GUIContent[] GetIl2CppCompilerConfigurationNames()
        {
            if (m_Il2cppCompilerConfigurationNames == null)
            {
                var configurations = GetIl2CppCompilerConfigurations();
                m_Il2cppCompilerConfigurationNames = new GUIContent[configurations.Length];

                for (int i = 0; i < configurations.Length; i++)
                    m_Il2cppCompilerConfigurationNames[i] = EditorGUIUtility.TextContent(configurations[i].ToString());
            }

            return m_Il2cppCompilerConfigurationNames;
        }

        static readonly ManagedStackTraceInformation[] m_ManagedStackTraceOptions = (ManagedStackTraceInformation[])Enum.GetValues(typeof(ManagedStackTraceInformation));
        [NoAutoStaticsCleanup] // lazy-built GUIContent names; rebuilt on next GUI call if null
        static GUIContent[] m_ManagedStackTraceOptionNames;

        private ManagedStackTraceInformation[] GetManagedStackTraceOptions()
        {
            return m_ManagedStackTraceOptions;
        }

        private GUIContent[] GetManagedStackTraceOptionNames()
        {
            if (m_ManagedStackTraceOptionNames == null)
            {
                m_ManagedStackTraceOptionNames = new GUIContent[]
                {
                    EditorGUIUtility.TextContent("Method Name"),
                    EditorGUIUtility.TextContent("Method Name, File Name, and Line Number"),
                };
            }

            return m_ManagedStackTraceOptionNames;
        }

        private void OtherSectionLoggingGUI()
        {
            EditorGUILayout.LabelField(SettingsContent.loggingTitle, EditorStyles.boldLabel);

            using (var vertical = new EditorGUILayout.VerticalScope())
            {
                using (var propertyScope = new EditorGUI.PropertyScope(vertical.rect, GUIContent.none, m_StackTraceTypes))
                {
                    var logTypeLabelWidth = 80;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUIStyle centeredStyle = new GUIStyle(GUI.skin.label);
                        centeredStyle.alignment = TextAnchor.MiddleCenter;
                        EditorGUILayout.LabelField("Log Type", GUILayout.Width(EditorGUIUtility.labelWidth - logTypeLabelWidth / 2));
                        foreach (StackTraceLogType stackTraceLogType in Enum.GetValues(typeof(StackTraceLogType)))
                            EditorGUILayout.LabelField(stackTraceLogType.ToString(), centeredStyle, GUILayout.Width(logTypeLabelWidth));
                    }

                    foreach (LogType logType in Enum.GetValues(typeof(LogType)))
                    {
                        var logProperty = m_StackTraceTypes.GetArrayElementAtIndex((int)logType);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField(logType.ToString(), GUILayout.Width(EditorGUIUtility.labelWidth - EditorGUI.kIndentPerLevel));
                            foreach (StackTraceLogType stackTraceLogType in Enum.GetValues(typeof(StackTraceLogType)))
                            {
                                StackTraceLogType inStackTraceLogType = (StackTraceLogType)logProperty.intValue;
                                EditorGUI.BeginChangeCheck();
                                bool val = EditorGUILayout.ToggleLeft(" ", inStackTraceLogType == stackTraceLogType, GUILayout.Width(logTypeLabelWidth));
                                if (EditorGUI.EndChangeCheck() && val)
                                {
                                    logProperty.intValue = (int)stackTraceLogType;

                                    if (IsActivePlayerSettingsEditor())
                                        PlayerSettings.SetGlobalStackTraceLogType(logType, stackTraceLogType);
                                }
                            }
                        }
                    }
                }
            }

            EditorGUILayout.Space();
        }

        private void Stereo360CaptureGUI(BuildTargetGroup targetGroup)
        {
            EditorGUILayout.PropertyField(m_Enable360StereoCapture, SettingsContent.stereo360CaptureCheckbox);
        }

        private void OtherSectionLegacyGUI(BuildPlatform platform)
        {
            EditorGUILayout.LabelField(SettingsContent.legacyTitle, EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(m_LegacyClampBlendShapeWeights, SettingsContent.legacyClampBlendShapeWeights);

            EditorGUILayout.Space();
        }

        private void OtherSectionCaptureLogsGUI(NamedBuildTarget namedBuildTarget)
        {
            EditorGUILayout.LabelField(SettingsContent.captureLogsTitle, EditorStyles.boldLabel);

            bool val = GetCaptureStartupLogsForTarget(namedBuildTarget);
            bool newVal = EditorGUILayout.Toggle(SettingsContent.captureStartupLogs, val);
            if (val != newVal)
                m_CaptureStartupLogs.SetMapValue(namedBuildTarget.TargetName, newVal);

            EditorGUILayout.Space();
        }

        [NoAutoStaticsCleanup] // lazy-built GUIContent cache; rebuilt on next GUI call if null
        private static Dictionary<ApiCompatibilityLevel, GUIContent> m_NiceApiCompatibilityLevelNames;
        [NoAutoStaticsCleanup] // lazy-built GUIContent cache; rebuilt on next GUI call if null
        private static Dictionary<EditorAssembliesCompatibilityLevel, GUIContent> m_NiceEditorAssembliesCompatibilityLevelNames;
        [NoAutoStaticsCleanup] // lazy-built GUIContent cache; rebuilt on next GUI call if null
        private static Dictionary<ManagedStrippingLevel, GUIContent> m_NiceManagedStrippingLevelNames;

        private static GUIContent[] GetGUIContentsForValues<T>(Dictionary<T, GUIContent> contents, T[] values)
        {
            var names = new GUIContent[values.Length];

            for (int i = 0; i < values.Length; i++)
            {
                if (contents.ContainsKey(values[i]))
                    names[i] = contents[values[i]];
                else
                    throw new NotImplementedException(string.Format("Missing name for {0}", values[i]));
            }
            return names;
        }

        static GUIContent[] GetNiceScriptingBackendNames(ScriptingImplementation[] scriptingBackends)
        {
            return Array.ConvertAll(scriptingBackends, s => GetNiceScriptingBackendName(s));
        }

        static GUIContent GetNiceScriptingBackendName(ScriptingImplementation scriptingBackend)
        {
            switch (scriptingBackend)
            {
                case ScriptingImplementation.IL2CPP:
                    return SettingsContent.scriptingIL2CPP;
                case ScriptingImplementation.CoreCLR:
                    return SettingsContent.scriptingCoreCLR;
                default:
                    throw new ArgumentException($"Scripting backend value {scriptingBackend} is not supported.", nameof(scriptingBackend));
            }
        }

        private static GUIContent[] GetNiceApiCompatibilityLevelNames(ApiCompatibilityLevel[] apiCompatibilityLevels)
        {
            if (m_NiceApiCompatibilityLevelNames == null)
            {
                m_NiceApiCompatibilityLevelNames = new Dictionary<ApiCompatibilityLevel, GUIContent>
                {
                    { ApiCompatibilityLevel.NET_Unity_4_8, SettingsContent.apiCompatibilityLevel_NET_FW_Unity },
                    { ApiCompatibilityLevel.NET_Standard, SettingsContent.apiCompatibilityLevel_NET_Standard },
                    { ApiCompatibilityLevel.NET, SettingsContent.apiCompatibilityLevel_NET },
                };
            }

            return GetGUIContentsForValues(m_NiceApiCompatibilityLevelNames, apiCompatibilityLevels);
        }

        private static GUIContent[] GetNiceEditorAssembliesCompatibilityLevelNames(EditorAssembliesCompatibilityLevel[] editorAssembliesCompatibilityLevels)
        {
            if (m_NiceEditorAssembliesCompatibilityLevelNames == null)
            {
                m_NiceEditorAssembliesCompatibilityLevelNames = new Dictionary<EditorAssembliesCompatibilityLevel, GUIContent>
                {
                    { EditorAssembliesCompatibilityLevel.Default, SettingsContent.editorAssembliesCompatibilityLevel_Default },
                    { EditorAssembliesCompatibilityLevel.NET_Unity_4_8, SettingsContent.editorAssembliesCompatibilityLevel_NET_Framework },
                    { EditorAssembliesCompatibilityLevel.NET_Standard, SettingsContent.editorAssembliesCompatibilityLevel_NET_Standard },
                    { EditorAssembliesCompatibilityLevel.NET, SettingsContent.editorAssembliesCompatibilityLevel_NET },
                };
            }

            return GetGUIContentsForValues(m_NiceEditorAssembliesCompatibilityLevelNames, editorAssembliesCompatibilityLevels);
        }

        private static GUIContent[] GetNiceManagedStrippingLevelNames(ManagedStrippingLevel[] managedStrippingLevels)
        {
            if (m_NiceManagedStrippingLevelNames == null)
            {
                m_NiceManagedStrippingLevelNames = new Dictionary<ManagedStrippingLevel, GUIContent>
                {
                    { ManagedStrippingLevel.Disabled, SettingsContentNonSearchable.strippingDisabled },
                    { ManagedStrippingLevel.Minimal, SettingsContentNonSearchable.strippingMinimal },
                    { ManagedStrippingLevel.Medium, SettingsContentNonSearchable.strippingMedium },
                    { ManagedStrippingLevel.High, SettingsContentNonSearchable.strippingHigh },
                };
            }
            return GetGUIContentsForValues(m_NiceManagedStrippingLevelNames, managedStrippingLevels);
        }

        static bool DrawPathBox(Rect rect, GUIContent label, string pathText)
        {
            float labelWidth = EditorGUIUtility.labelWidth;
            var buttonRect = new Rect(rect.x + EditorGUI.indent, rect.y, labelWidth - EditorGUI.indent, rect.height);
            var fieldRect = new Rect(rect.x + labelWidth, rect.y, rect.width - labelWidth, rect.height);

            EditorGUI.LabelField(fieldRect, pathText, EditorStyles.label);
            return GUI.Button(buttonRect, label);
        }

        internal static bool FolderBoxButton(Rect rect, GUIContent label, string pathText, string directory,
            out string selectedFolderPath)
        {
            bool clicked = DrawPathBox(rect, label, pathText);
            selectedFolderPath = clicked ? EditorUtility.OpenFolderPanel(label.text, directory, "") : string.Empty;
            return clicked;
        }

        internal static bool FileBoxButton(Rect rect, GUIContent label, string pathText, string directory, string fileExtension,
            out string selectedFilePath)
        {
            bool clicked = DrawPathBox(rect, label, pathText);
            selectedFilePath = clicked ? EditorUtility.OpenFilePanel(label.text, directory, fileExtension) : string.Empty;
            return clicked;
        }

        internal delegate bool ValidateSelectedPath(string path);
        internal delegate void CommitSelectedPath(SerializedProperty property, string path);
        delegate bool PathBoxButton(Rect rect, string pathText, out string selectedPath);

        internal static void FileBoxFieldForProperty(SerializedProperty property, GUIContent label, string directory, string fileExtension)
        {
            FileBoxFieldForProperty(property, label, directory, fileExtension, null, null);
        }

        internal static void FileBoxFieldForProperty(SerializedProperty property, GUIContent label, string directory, string fileExtension,
            ValidateSelectedPath validateFilePath, CommitSelectedPath commitFilePath)
        {
            PathBoxFieldForProperty(property,
                (Rect rect, string pathText, out string selectedPath) => FileBoxButton(rect, label, pathText, directory, fileExtension, out selectedPath),
                validateFilePath, commitFilePath);
        }

        internal static void FolderBoxFieldForProperty(SerializedProperty property, GUIContent label, string directory)
        {
            FolderBoxFieldForProperty(property, label, directory, null, null);
        }

        internal static void FolderBoxFieldForProperty(SerializedProperty property, GUIContent label, string directory,
            ValidateSelectedPath validateFolderPath, CommitSelectedPath commitFolderPath)
        {
            PathBoxFieldForProperty(property,
                (Rect rect, string pathText, out string selectedPath) => FolderBoxButton(rect, label, pathText, directory, out selectedPath),
                validateFolderPath, commitFolderPath);
        }

        static void PathBoxFieldForProperty(SerializedProperty property, PathBoxButton pathBoxButton,
            ValidateSelectedPath validateSelectedPath, CommitSelectedPath commitPathOverride)
        {
            const string pathIsEmptyPlaceholder = "Not Selected";
            string path = string.IsNullOrEmpty(property.stringValue) ? pathIsEmptyPlaceholder : property.stringValue;
            Rect rect = EditorGUILayout.GetControlRect();
            using (new EditorGUI.PropertyScope(rect, GUIContent.none, property))
            {
                if (!pathBoxButton(rect, path, out var selectedPath))
                    return;

                if (string.IsNullOrEmpty(selectedPath))
                {
                    selectedPath = null;
                }
                else
                {
                    string relativePath = FileUtil.GetProjectRelativePath(selectedPath);
                    if (relativePath != string.Empty)
                        selectedPath = relativePath;
                }

                if (validateSelectedPath == null || validateSelectedPath(selectedPath))
                {
                    if (commitPathOverride != null)
                    {
                        commitPathOverride(property, selectedPath);
                    }
                    else
                    {
                        property.stringValue = selectedPath ?? string.Empty;
                        property.serializedObject.ApplyModifiedProperties();
                    }
                }

                GUIUtility.ExitGUI();
            }
        }

        public void PublishSectionGUI(BuildPlatform platform, ISettingEditorExtension settingsExtension, int sectionIndex = 5)
        {
            if (platform.namedBuildTarget != NamedBuildTarget.WindowsStoreApps &&
                !(settingsExtension != null && settingsExtension.HasPublishSection()))
                return;

            if (BeginSettingsBox(sectionIndex, SettingsContent.publishingSettingsTitle))
            {
                float h = EditorGUI.kSingleLineHeight;
                float kLabelFloatMinW = EditorGUI.kLabelW + EditorGUIUtility.fieldWidth + EditorGUI.kSpacing;
                float kLabelFloatMaxW = EditorGUI.kLabelW + EditorGUIUtility.fieldWidth + EditorGUI.kSpacing;

                if (settingsExtension != null)
                {
                    settingsExtension.PublishSectionGUI(h, kLabelFloatMinW, kLabelFloatMaxW);
                }
            }
            EndSettingsBox();
        }

        protected override bool ShouldHideOpenButton()
        {
            return true;
        }

        [SettingsProvider]
        internal static SettingsProvider CreateProjectSettingsProvider()
        {
            var keywordsList = new List<string>();

            keywordsList.AddRange(SettingsProvider.GetSearchKeywordsFromGUIContentProperties<SettingsContent>());
            keywordsList.AddRange(SettingsProvider.GetSearchKeywordsFromGUIContentProperties<PlayerSettingsSplashScreenEditor.Texts>());
            keywordsList.AddRange(SettingsProvider.GetSearchKeywordsFromGUIContentProperties<PlayerSettingsIconsEditor.SettingsContent>());

            var provider = AssetSettingsProvider.CreateProviderFromAssetPath(
                "Project/Player", "ProjectSettings/ProjectSettings.asset",
                keywordsList);
            provider.activateHandler = (searchContext, rootElement) =>
            {
                var playerSettingsProvider = provider.settingsEditor as PlayerSettingsEditor;
                if (playerSettingsProvider != null)
                {
                    playerSettingsProvider.SetValueChangeListeners(provider.Repaint);
                    playerSettingsProvider.splashScreenEditor.SetValueChangeListeners(provider.Repaint);
                }
            };
            return provider;
        }

        void InitReorderableScriptingDefineSymbolsList(NamedBuildTarget namedBuildTarget)
        {
            if (m_SerializedScriptingDefinesArray == null)
            {
                // Get Scripting Define Symbols data
                string defines = GetScriptingDefineSymbolsForGroup(namedBuildTarget);
                m_SerializedScriptingDefinesArray = ScriptingDefinesHelper.ConvertScriptingDefineStringToArray(defines);
            }
            scriptingDefinesList = new List<string>(m_SerializedScriptingDefinesArray);

            // Initialize Reorderable List
            scriptingDefineSymbolsList = new ReorderableList(scriptingDefinesList, typeof(string), true, true, true, true);
            scriptingDefineSymbolsList.drawElementCallback = (rect, index, isActive, isFocused) => DrawTextField(rect, index);
            scriptingDefineSymbolsList.drawHeaderCallback = (rect) => DrawScriptingDefinesHeaderCallback(rect);
            scriptingDefineSymbolsList.onAddCallback = AddScriptingDefineCallback;
            scriptingDefineSymbolsList.onRemoveCallback = RemoveScriptingDefineCallback;
            scriptingDefineSymbolsList.onChangedCallback = SetScriptingDefinesListDirty;
        }

        void UpdateScriptingDefineSymbolsLists()
        {
            scriptingDefinesList = new List<string>(m_SerializedScriptingDefinesArray);
            scriptingDefineSymbolsList.list = scriptingDefinesList;
            DoLayoutListIndented(scriptingDefineSymbolsList);
            hasScriptingDefinesBeenModified = false;
        }

        void InitReorderableAdditionalCompilerArgumentsList(NamedBuildTarget namedBuildTarget)
        {
            var additionalCompilerArgumentsArray = GetAdditionalCompilerArgumentsForGroup(namedBuildTarget);
            additionalCompilerArgumentsList = new List<string>(additionalCompilerArgumentsArray);

            additionalCompilerArgumentsReorderableList = new ReorderableList(additionalCompilerArgumentsList, typeof(string), true, true, true, true);
            additionalCompilerArgumentsReorderableList.drawElementCallback = (rect, index, isActive, isFocused) => DrawTextFieldAdditionalCompilerArguments(rect, index);
            additionalCompilerArgumentsReorderableList.drawHeaderCallback = (rect) => GUI.Label(rect, SettingsContent.additionalCompilerArguments, EditorStyles.label);
            additionalCompilerArgumentsReorderableList.onAddCallback = AddAdditionalCompilerArgumentCallback;
            additionalCompilerArgumentsReorderableList.onRemoveCallback = RemoveAdditionalCompilerArgumentCallback;
            additionalCompilerArgumentsReorderableList.onChangedCallback = SetAdditionalCompilerArgumentListDirty;
        }

        // Presets write the serialized settings directly. Reload the edited copies whose settings changed, so a later Apply doesn't write stale entries,
        // and keep unapplied edits when their settings are unchanged.
        void ReloadScriptCompilationLists(NamedBuildTarget namedBuildTarget)
        {
            var scriptingDefines = ScriptingDefinesHelper.ConvertScriptingDefineStringToArray(GetScriptingDefineSymbolsForGroup(namedBuildTarget));
            if (!ArrayUtility.ArrayEquals(scriptingDefines, m_SerializedScriptingDefinesArray))
            {
                // Dialogs can't be shown while the inspector draws, macOS cancels them
                if (hasScriptingDefinesBeenModified)
                    EditorApplication.delayCall += () => ResolvePendingScriptingDefines(namedBuildTarget);
                else
                    ResetScriptingDefinesList(scriptingDefines);
            }

            var additionalCompilerArguments = GetAdditionalCompilerArgumentsForGroup(namedBuildTarget);
            if (!ArrayUtility.ArrayEquals(additionalCompilerArguments, serializedAdditionalCompilerArguments))
            {
                if (hasAdditionalCompilerArgumentsBeenModified)
                    EditorApplication.delayCall += () => ResolvePendingAdditionalCompilerArguments(namedBuildTarget);
                else
                    ResetAdditionalCompilerArgumentsList(additionalCompilerArguments);
            }
        }

        void ResolvePendingScriptingDefines(NamedBuildTarget namedBuildTarget)
        {
            if (this == null || !hasScriptingDefinesBeenModified)
                return;

            serializedObject.UpdateIfRequiredOrScript();
            if (EditorUtility.DisplayDialog("Scripting Define Symbols Have Been Modified", "Do you want to apply changes?", "Apply", "Revert"))
            {
                SetScriptingDefineSymbolsForGroup(namedBuildTarget, scriptingDefinesList.ToArray());
                serializedObject.ApplyModifiedProperties();
                if (IsActiveBuildTarget(namedBuildTarget))
                {
                    SetReason(RecompileReason.scriptingDefineSymbolsModified);
                    RecompileScripts();
                }
            }

            ResetScriptingDefinesList(ScriptingDefinesHelper.ConvertScriptingDefineStringToArray(GetScriptingDefineSymbolsForGroup(namedBuildTarget)));
            Repaint();
            SettingsService.RepaintAllSettingsWindow();
        }

        void ResolvePendingAdditionalCompilerArguments(NamedBuildTarget namedBuildTarget)
        {
            if (this == null || !hasAdditionalCompilerArgumentsBeenModified)
                return;

            serializedObject.UpdateIfRequiredOrScript();
            if (EditorUtility.DisplayDialog("Additional Compiler Arguments Have Been Modified", "Do you want to apply changes?", "Apply", "Revert"))
            {
                SetAdditionalCompilerArgumentsForGroup(namedBuildTarget, additionalCompilerArgumentsList.ToArray());
                serializedObject.ApplyModifiedProperties();
                if (IsActiveBuildTarget(namedBuildTarget))
                {
                    SetReason(RecompileReason.additionalCompilerArgumentsModified);
                    RecompileScripts();
                }
            }

            ResetAdditionalCompilerArgumentsList(GetAdditionalCompilerArgumentsForGroup(namedBuildTarget));
            Repaint();
            SettingsService.RepaintAllSettingsWindow();
        }

        static bool IsActiveBuildTarget(NamedBuildTarget namedBuildTarget) =>
            namedBuildTarget.TargetName == NamedBuildTarget.FromActiveSettings(EditorUserBuildSettings.activeBuildTarget).TargetName;

        void ResetScriptingDefinesList(string[] scriptingDefines)
        {
            m_SerializedScriptingDefinesArray = scriptingDefines;
            scriptingDefinesList = new List<string>(scriptingDefines);
            if (scriptingDefineSymbolsList != null)
                scriptingDefineSymbolsList.list = scriptingDefinesList;
            hasScriptingDefinesBeenModified = false;
        }

        void ResetAdditionalCompilerArgumentsList(string[] additionalCompilerArguments)
        {
            serializedAdditionalCompilerArguments = additionalCompilerArguments;
            additionalCompilerArgumentsList = new List<string>(additionalCompilerArguments);
            if (additionalCompilerArgumentsReorderableList != null)
                additionalCompilerArgumentsReorderableList.list = additionalCompilerArgumentsList;
            hasAdditionalCompilerArgumentsBeenModified = false;
        }

        void UpdateAdditionalCompilerArgumentsLists()
        {
            additionalCompilerArgumentsList = new List<string>(serializedAdditionalCompilerArguments);
            additionalCompilerArgumentsReorderableList.list = additionalCompilerArgumentsList;
            DoLayoutListIndented(additionalCompilerArgumentsReorderableList);
            hasAdditionalCompilerArgumentsBeenModified = false;
        }

        internal static void DoLayoutListIndented(ReorderableList list)
        {
            var rect = GUILayoutUtility.GetRect(0, list.GetHeight());
            rect.xMin += EditorGUI.indent + 4;
            list.DoList(rect);
        }

        private struct PlayerSettingsBox
        {
            public MethodInfo mi;
            public GUIContent title;
            public int order;
            public string TargetName;

            public PlayerSettingsBox(MethodInfo mi, string targetName, string title, int order)
            {
                this.mi = mi;
                this.title = L10n.TextContent(title, null, null, null);
                this.order = order;
                this.TargetName = targetName;
            }
        };

        private List<PlayerSettingsBox> m_boxes;

        private PlayerSettingsSectionAttribute GetSectionAttribute(MethodInfo mi)
        {
            foreach (var attr in mi.GetCustomAttributes())
            {
                if (attr is PlayerSettingsSectionAttribute)
                    return (PlayerSettingsSectionAttribute)attr;
            }
            return null;
        }

        private bool IsValidSectionSetting(MethodInfo mi)
        {
            if (!mi.IsStatic)
            {
                Debug.LogError($"Method {mi.Name} with attribute PlayerSettingsSection must be static.");
                return false;
            }
            if (mi.IsGenericMethod || mi.IsGenericMethodDefinition)
            {
                Debug.LogError($"Method {mi.Name} with attribute PlayerSettingsSection cannot be generic.");
                return false;
            }
            if (mi.GetParameters().Length != 0)
            {
                Debug.LogError($"Method {mi.Name} with attribute PlayerSettingsSection does not have the correct signature, expected: static void {mi.Name}()");
                return false;
            }
            return true;
        }

        private void FindPlayerSettingsAttributeSections()
        {
            m_boxes = new List<PlayerSettingsBox>();

            foreach (var method in TypeCache.GetMethodsWithAttribute<PlayerSettingsSectionAttribute>())
            {
                if (IsValidSectionSetting(method))
                {
                    PlayerSettingsSectionAttribute attr = GetSectionAttribute(method);
                    m_boxes.Add(new PlayerSettingsBox(method, attr.TargetName, attr.Title, attr.Order));
                }
            }

            m_boxes.Sort((a, b) => a.order.CompareTo(b.order));
        }

        // Presets change the settings without the domain reload that used to recreate this editor, so rebuild the lists cached from them that SerializedObjectUpdated doesn't refresh
        void ReloadCachedStateAfterPreset()
        {
            // Rebuilt from the current settings when next drawn, as after OnEnable
            m_GraphicsDeviceLists.Clear();
            SyncColorGamuts();
        }

        void SyncColorGamuts()
        {
            if (m_ColorGamutList == null)
                return;

#pragma warning disable UAC2001 // Avoid Linq
            m_ColorGamutList.list = m_CurrentTarget.GetColorGamuts_Internal().ToList();
#pragma warning restore UAC2001
        }

        void SyncPlatformAPIsList(BuildTarget target)
        {
            if (!m_GraphicsDeviceLists.ContainsKey(target))
                return;
            m_GraphicsDeviceLists[target].list = BuildGraphicsAPIEntryList(target);
        }
    }
}
