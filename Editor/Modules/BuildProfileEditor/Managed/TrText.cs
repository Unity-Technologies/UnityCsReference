// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;

namespace UnityEditor.Build.Profile
{
    /// <summary>
    /// Helper class for build profile window localization.
    /// </summary>
    internal class TrText
    {
        public static readonly string forceSkipDataBuild = L10n.Tr("Force skip data build", null);
        public static readonly string cleanBuild = L10n.Tr("Clean Build...", null);
        public static readonly string assetImportOverrides = L10n.Tr("Asset Import Overrides", null);
        public static readonly string playerSettings = L10n.Tr("Player Settings", null);
        public static readonly string noBuildProfilesFound = L10n.Tr("No build profiles in your project.", null);
        public static readonly string welcomeToBuildProfiles = L10n.Tr("Welcome to Build Profiles.", null);
        public static readonly string welcomeToBuildProfilesMessage = L10n.Tr("Add a Build Profile to configure as many builds as you need for any supported platform."
            + " Build profiles are stored as assets you can share with your team.", null);
        public static readonly string buildProfileWelcome = L10n.Tr("Welcome to Build Profiles."
            + "\n\nAdd a Build Profile to configure as many builds as you need for any supported platform. "
            + "Build profiles are stored as assets you can share with your team", null);
        public static readonly string all = L10n.Tr("All", null);
        public static readonly string addBuildProfile = L10n.Tr("Add Build Profile", null);
        public static readonly string addBuildProfiles = L10n.Tr("Add {0} Build Profiles", null);
        public static readonly string buildProfilesName = L10n.Tr("Build Profiles", null);
        public static readonly string platforms = L10n.Tr("Platforms", null);
        public static readonly string build = L10n.Tr("Build", null);
        public static readonly string deploy = L10n.Tr("Deploy", null);
        public static readonly string cloudBuild = L10n.Tr("Cloud Build", null);
        public static readonly string cloudBuildRequiresProfileTooltip = L10n.Tr("Add a Build Profile to use Build Automation", null);
        public static readonly string cloudBuildUnsupportedTooltip = L10n.Tr("This platform is not supported by Build Automation", null);
        public static readonly string buildAndRun = L10n.Tr("Build And Run", null);
        public static readonly string lastBuild = L10n.Tr("Last build", null);
        public static readonly string lastBuildTooltip = L10n.Tr("Open the last build for this profile in the Build Analysis window.", null);
        public static readonly string lastBuildUnknownDate = L10n.Tr("Unknown", null);
        public static readonly string sharedSettingsInfo =
            L10n.Tr("Platform builds use the shared scene list. To change the scene list or other settings independently, create a Build Profile for this platform.", null);
        public static readonly string sharedSettingsSectionInfo =
            L10n.Tr("Platforms use this shared scene list. To change the scene list or other settings independently, create a Build Profile.", null);
        public static readonly string activate = L10n.Tr("Switch Profile", null);
        public static readonly string activatePlatform = L10n.Tr("Switch Platform", null);
        public static readonly string sceneList = L10n.Tr("Scene List", null);
        public static readonly string addOpenScenes = L10n.Tr("Add Open Scenes", null);
        public static readonly string addScenes = L10n.Tr("Add Scenes...", null);
        public static readonly string scenes = L10n.Tr("Scenes", null);
        public static readonly string noScenesToAdd = L10n.Tr("Every scene in this project is already in the scene list.", null);
        public static readonly string noScenesMatchSearch = L10n.Tr("No scenes match your search.", null);
        public static readonly string sceneListOverride = L10n.Tr("Override Global Scene List", null);
        public static readonly string openSceneList = L10n.Tr("Open Scene List", null);
        public static readonly string compilingMessage = L10n.Tr("Cannot build player while editor is importing assets or compiling scripts.", null);
        public static readonly string invalidVirtualTexturingSettingMessage = L10n.Tr("Cannot build player because Virtual Texturing is enabled, but the target platform or graphics API does not support Virtual Texturing. Go to Player Settings to resolve the incompatibility.", null);
        public static readonly string scriptingDefines = L10n.Tr("Scripting Defines", null);
        public static readonly string scriptingDefinesTooltip = L10n.Tr("Preprocessor defines passed to the C# script compiler", null);
        public static readonly string scriptingDefinesModified = L10n.Tr("Build Profile Scripting Defines Have Been Modified", null);
        public static readonly string scriptingDefinesModifiedBody = L10n.Tr("Do you want to apply changes now?", null);
        public static readonly string scriptingDefinesWarningHelpbox = L10n.Tr("Additional scripting defines are specified in Player Settings.", null);
        public static readonly string apply = L10n.Tr("Apply", null);
        public static readonly string revert = L10n.Tr("Revert", null);
        public static readonly string cancelButtonText = L10n.Tr("Cancel", null);
        public static readonly string close = L10n.Tr("Close", null);
        public static readonly string continueButtonText = L10n.Tr("Continue", null);
        public static readonly string addSettings = L10n.Tr("Add Settings", null);
        public static readonly string add = L10n.Tr("Add", null);
        public static readonly string reset = L10n.Tr("Reset", null);
        public static readonly string remove = L10n.Tr("Remove", null);
        public static readonly string resetSettings = L10n.Tr("Reset Settings", null);
        public static readonly string removeSettings = L10n.Tr("Remove Settings", null);
        public static readonly string resetMessage = L10n.Tr("Are you sure you want to reset these settings? This operation cannot be undone.", null);
        public static readonly string removeMessage = L10n.Tr("Are you sure you want to remove these settings? This operation cannot be undone.", null);
        public static readonly string pasteSettings = L10n.Tr("Paste Settings", null);
        public static readonly string adaptivePerformancePasteMessage = L10n.Tr("This action replaces all existing Adaptive Performance settings in this build profile, including provider settings. Are you sure you want to continue?", null);
        public static readonly string diagnostics = L10n.Tr("Diagnostics", null);

        // Build Profile Player Settings
        public static readonly string playerSettingsInfo =
            L10n.Tr("Build Profiles can have custom player settings", null);

        // Build Profile Graphics Settings
        public static readonly string graphicsSettings = L10n.Tr("Graphics Settings", null);

        // Build Profile Quality Settings
        public static readonly string qualitySettings = L10n.Tr("Quality Settings", null);

        // Build Profile Reference Component Settings
        public static readonly string referenceComponentSource = L10n.Tr("Source", null);

        // Build Profile Build Destination Settings
        public static readonly string buildDestinationSettings = L10n.Tr("Build Destination", null);
        public static readonly string buildDestinationBrowseButton = L10n.Tr("Browse", null);
        public static readonly string buildDestinationFolderTitle = L10n.Tr("Select Build Destination Folder", null);

        // Build Profile Post-process Build Callback Settings
        public static readonly string postprocessBuildSettings = L10n.Tr("Post-Build Callbacks", null);
        public static readonly string postprocessBuildNoCallbacks = L10n.Tr("No post-build callbacks yet. Add one to run code after a build that uses this profile.", null);
        public static readonly string postprocessBuildNamedMissingCallback = L10n.Tr("{0} (missing, won't run)", null);
        public static readonly string postprocessBuildNamedMissingCallbackTooltip = L10n.Tr("The class {0} was renamed, moved, or deleted, so this callback won't run. Restore the class, add the MovedFrom attribute to the renamed class, or remove this callback.", null);
        public static readonly string postprocessBuildMissingCallbacksWarning = L10n.Tr("One or more callback classes are missing: {0}. Callbacks with a renamed, moved, or deleted class won't run. To resolve this issue, restore the class or add the MovedFrom attribute to the renamed class. Until then, you can't reorder callbacks or remove a callback that appears before a missing callback. These restrictions preserve the settings of the missing callbacks.", null);
        public static readonly string postprocessBuildNoTypesFound = L10n.Tr("No IBuildProfilePostprocessBuild implementations found. Implement the interface on a serializable class.", null);
        public static readonly string postprocessBuildTooltip =
            L10n.Tr(
                "Callbacks that run in order after the player and content builds for this build profile, whether they were successful, failed, or cancelled. Similar to IPostprocessBuildWithContext callbacks.",
                null);

        // Build Profile Bootstrap View
        public static readonly string buildProfileConfiguration = L10n.Tr("Configuring Build Profile...", null);
        public static readonly string buildProfilePreparation = L10n.Tr("Preparing Build Profile...", null);
        public static readonly string buildProfileActivatingPlatform = L10n.Tr("Activating platform...", null);
        public static readonly string buildProfileLoadingExtension = L10n.Tr("Loading extensions...", null);
        public static readonly string buildProfileClaimingEntitlements = L10n.Tr("Checking package entitlements...", null);
        public static readonly string packageAddDownloading = L10n.Tr("Downloading package...", null);
        public static readonly string packageAddInstalling = L10n.Tr("Installing package...", null);
        public static readonly string packageAddError = L10n.Tr("Error adding package {0}!", null);
        public static readonly string packagesAddError = L10n.Tr("Error adding packages {0}!", null);
        public static readonly string packagesAddDownloading = L10n.Tr("Downloading packages...", null);
        public static readonly string packagesAddInstalling = L10n.Tr("Installing packages...", null);

        // Package Installation Query
        public static readonly string packageInstallationQueryTitle = L10n.Tr("{0} Package Requirement", null);
        public static readonly string packageInstallationQueryMessage = L10n.Tr("The {0} platform requires the following package(s):\n{1}\n\nWould you like to install them into your project?", null);
        public static readonly string packageInstallationQueryYes = L10n.Tr("Install", null);
        public static readonly string packageInstallationQueryNo = L10n.Tr("Don't Install", null);

        // Platform Discovery Window
        public static readonly string platformDiscoveryTitle = L10n.Tr("Platform Browser", null);
        public static readonly string noModuleFoundWarning = L10n.Tr("No module found for the selected profile.", null);
        public static readonly string notSupportedWarning = L10n.Tr("Target platform does not currently support build profiles.", null);
        public static readonly string active = L10n.Tr("Active", null);
        public static readonly string description = L10n.Tr("Description", null);
        public static readonly string keyFeaturesTitle = L10n.Tr("Key Features", null);
        public static readonly string resourcesTitle = L10n.Tr("Resources & Links", null);
        public static readonly string packageInstalled = L10n.Tr("Package already installed.", null);
        public static readonly string packageContainerTitle = L10n.Tr("Packages", null);
        public static readonly string partnerPackageListTitle = L10n.Tr("Partner Packages", null);
        public static readonly string required = L10n.Tr("Required", null);
        public static readonly string deprecated = L10n.Tr("Deprecated", null);
        // Badge glyph is intentionally not localized, matching the Package Manager's entitled package indicator.
        public static readonly string entitled = "E";
        public static readonly string entitledTooltip = L10n.Tr("This is an entitled package.", null);
        public static readonly string nda = L10n.Tr("NDA", null);
        public static readonly string ndaPackageTooltip = L10n.Tr("This is a Non-Disclosure Agreement (NDA) package.", null);
        public static readonly string ndaPackageNoAccessTooltip = L10n.Tr("Your Unity account doesn't have access to this NDA package.", null);
        public static readonly string ndaConfigurationTooltip = L10n.Tr("This is a Non-Disclosure Agreement (NDA) configuration.", null);
        public static readonly string ndaConfigurationNoAccessTooltip = L10n.Tr("Your Unity account doesn't have access to this NDA configuration.", null);
        public static readonly string ndaVariantsBlockedHelpBox = L10n.Tr("Configurations marked NDA require an NDA entitlement.", null);
        public static readonly string ndaSignInToCheckAccess = L10n.Tr("Sign in to check your access.", null);
        public static readonly string ndaContactAccountManager = L10n.Tr("Contact your Account Manager to get access.", null);
        public static readonly string publisherLabel = L10n.Tr("Publisher: {0}", null);
        public static readonly string selectAll = L10n.Tr("Select All", null);
        public static readonly string deselectAll = L10n.Tr("Deselect All", null);
        // Copy owned by DOCR-6805, to be replaced with the reviewed wording.
        public static readonly string licenseContainerTitle = L10n.Tr("License and Entitlements", null);
        public static readonly string licenseLineSingular = L10n.Tr("{0} is under the license {1}.", null);
        public static readonly string licenseLinePlural = L10n.Tr("{0} are under the license {1}.", null);
        public static readonly string licenseAgreement = L10n.Tr("I agree to the {0}.", null);
        // Names the checkbox for assistive technology, which cannot read the sentence beside it.
        public static readonly string licenseAgreementTooltip = L10n.Tr("Agree to the licenses covering the selected packages.", null);
        public static readonly string licenseAgreementRequiredTooltip = L10n.Tr("Agree to the package licenses to add a build profile.", null);
        // Stand in for packages whose product info names no license, by how the package was obtained.
        public static readonly string unityEulaName = L10n.Tr("Unity EULA", null);
        public static readonly string unityTermsOfServiceName = L10n.Tr("Unity Terms of Service", null);
        public static readonly string licenseFallbackName = L10n.Tr("License", null);
        public static readonly string listSeparator = L10n.Tr(", ", null);
        public static readonly string listFinalSeparator = L10n.Tr(" and ", null);
        public static readonly string buildProfileConfigurationLabel = L10n.Tr("Build Profile Configurations", null);
        public static readonly string noVariantSelectionWarning = L10n.Tr("Select one or more configurations to create Build Profiles.", null);
        public static readonly string browseSamplesCheckboxLabel = L10n.Tr("Browse related samples in package manager.", null);
        public static readonly string signInRequiredForPackages = L10n.Tr("{0}Sign in to view and install platform packages.", null);
        public static readonly string requiredPackagesInstalled = L10n.Tr("Required packages are installed. ", null);
        public static readonly string requiredPackagesNotInstalled = L10n.Tr("Required packages are not installed. ", null);
        public static readonly string signInButton = L10n.Tr("Sign in", null);
        public static readonly string platformDeprecatedDefaultWithDisplayName = L10n.Tr("The {0} platform is deprecated.", null);

        // Asset Import Overrides Window
        public static readonly string assetImportOverrideTitle = L10n.Tr("Asset Import Overrides", null);
        public static readonly string assetImportOverrideTooltip = L10n.Tr("Asset Import Overrides are enabled", null);
        public static readonly string maxTextureSizeLabel = L10n.Tr("Max Texture Size", null);
        public static readonly string textureCompressionLabel = L10n.Tr("Texture Compression", null);
        public static readonly string assetImportOverrideDescription =
            L10n.Tr("These settings allow you to override the compression\nand max resolution for textures in your project. This is\nuseful for local development, to speed up texture\nimporting or build target switching.", null);

        // Platform Configuration Descriptions
        public static readonly string webMobileDevelopmentDescription = L10n.Tr("Optimized for mobile builds with settings that enable fast build times for rapid development iteration.", null);
        public static readonly string webMobileReleaseDescription = L10n.Tr("Optimized for mobile builds with settings that compress and optimize the build for fast load times, ideal for final release builds.", null);
        public static readonly string webDesktopDevelopmentDescription = L10n.Tr("Optimized for desktop builds with settings that enable fast build times for rapid development iteration.", null);
        public static readonly string webDesktopReleaseDescription = L10n.Tr("Optimized for desktop builds with settings that compress and optimize the build for fast load times, ideal for final release builds.", null);

        public static string GetSettingsSectionName(string platform) => L10n.Tr($"Platform Settings ({platform})", null);
    }
}
