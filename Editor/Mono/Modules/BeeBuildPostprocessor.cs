// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Bee.BeeDriver;
using Bee.BinLog;
using NiceIO;
using PlayerBuildProgramLibrary.Data;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEditor.Build.Reporting;
using UnityEditor.CrashReporting;
using UnityEditor.InsightsEditor;
using UnityEditor.Scripting;
using UnityEditor.Scripting.ScriptCompilation;
using UnityEditor.Utils;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Scripting;

namespace UnityEditor.Modules
{
    internal abstract partial class BeeBuildPostprocessor : IBuildPostprocessor
    {
        protected BeeDriverResult BeeDriverResult { get; set; }

        public static readonly string kBackupFolderPostfix = "_BackUpThisFolder_ButDontShipItWithYourGame";

        static readonly string kXrBootSettingsKey = "xr-boot-settings";
        public virtual ILaunchReport LaunchPlayer(BuildLaunchPlayerArgs args) => throw new NotSupportedException();

        [AutoStaticsCleanupOnCodeReload]
        public static event Action<IPostStrippingModuleAdder> onAddModulesPostUnityLinker;

        public virtual void PostProcess(BuildPostProcessArgs args, out BuildProperties outProperties)
        {
            PostProcess(args);

            // NOTE: For some reason, calling PostProcess seems like it can trigger this object to be GC'd
            //  so create is just before returning
            outProperties = ScriptableObject.CreateInstance<DefaultBuildProperties>();
        }

        public virtual bool SupportsInstallInBuildFolder() => false;

        private Compression[] m_supportedCompressionsCache = null;

        // Override 'GetSupportedCompressionsForPlatform' in platform files to correctly obtain the compression types that platform supports.
        protected abstract Compression[] GetSupportedCompressionsForPlatform();

        public ReadOnlySpan<Compression> GetSupportedCompressions() => m_supportedCompressionsCache ??= GetSupportedCompressionsForPlatform();

        public bool SupportsCompression(Compression compression)
        {
            ReadOnlySpan<Compression> supportCompressions = GetSupportedCompressions();
            foreach (Compression supportedCompression in supportCompressions)
            {
                if (supportedCompression == compression)
                {
                    return true;
                }
            }
            return false;
        }

        public virtual Compression GetDefaultCompression() => Compression.None;

        public virtual void UpdateBootConfig(BuildTarget target, BootConfigData config, BuildOptions options)
        {
            config.Set("wait-for-native-debugger", "0");
            if (config.Get("player-connection-debug") == "1")
            {
                config.Set("wait-for-managed-debugger", EditorUserBuildSettings.waitForManagedDebugger ? "1" : "0");
                config.Set("managed-debugger-fixed-port", EditorUserBuildSettings.managedDebuggerFixedPort.ToString());
            }

            config.Set("hdr-display-enabled", PlayerSettings.useHDRDisplay ? "1" : "0");
            if (BuildPipeline.IsFeatureSupported("ENABLE_SCRIPTING_GC_WBARRIERS", target))
            {
                if (PlayerSettings.gcWBarrierValidation)
                    config.AddKey("validate-write-barriers");
                if (PlayerSettings.gcIncremental)
                    config.Set("gc-max-time-slice", "3");
            }

            string xrBootSettings = UnityEditor.EditorUserBuildSettings.GetPlatformSettings(BuildPipeline.GetBuildTargetName(target), kXrBootSettingsKey);
            if (!String.IsNullOrEmpty(xrBootSettings))
            {
                var bootSettings = xrBootSettings.Split(';');
                foreach (var bootSetting in bootSettings)
                {
                    var setting = bootSetting.Split(':');
                    if (setting.Length == 2 && !String.IsNullOrEmpty(setting[0]) && !String.IsNullOrEmpty(setting[1]))
                    {
                        config.Set(setting[0], setting[1]);
                    }
                }
            }


            if ((options & BuildOptions.EnableDeepProfilingSupport) != 0)
                config.Set("profiler-enable-deep-profiling-support", "1");

            var namedBuildTarget = NamedBuildTarget.FromActiveSettings(target);
            if (PlayerSettings.GetScriptingBackend(namedBuildTarget) == ScriptingImplementation.CoreCLR &&
                PlayerSettings.GetInvariantGlobalization(namedBuildTarget))
                config.Set("coreclr-config-property-globalization-invariant", "1");
        }

        protected virtual string GetIl2CppDataBackupFolderName(BuildPostProcessArgs args) => $"{args.installPath.ToNPath().FileNameWithoutExtension}{kBackupFolderPostfix}";

        public virtual string GetExtension(BuildTarget target, int subtarget, BuildOptions options) => string.Empty;

        [RequiredByNativeCode]
        static void BeginProfile() => UnityBeeDriverProfilerSession.Start($"{DagDirectory}/buildreport.json");

        [RequiredByNativeCode]
        static void BeginNativeTrace() => UnityBeeDriverProfilerSession.StartNativeTrace();

        [RequiredByNativeCode]
        static void EndProfile() => UnityBeeDriverProfilerSession.Finish();

        // The session only writes its output file when it is finished, so consumers of that file can use
        // this to check they are not running too early.
        [RequiredByNativeCode]
        static bool IsProfilerSessionActive() => UnityBeeDriverProfilerSession.PerformingPlayerBuild;

        [RequiredByNativeCode]
        static void BeginBuildSection(string name, long beganAtProfilerUs) => UnityBeeDriverProfilerSession.BeginSection(name, beganAtProfilerUs);

        [RequiredByNativeCode]
        static void EndBuildSection(long endedAtProfilerUs) => UnityBeeDriverProfilerSession.EndSection(endedAtProfilerUs);

        protected virtual IPluginImporterExtension GetPluginImpExtension() => new EditorPluginImporterExtension();

        protected virtual PluginsData PluginsDataFor(BuildPostProcessArgs args)
        {
            return new PluginsData
            {
#pragma warning disable UAC2001 // Avoid Linq
                Plugins = GetPluginBuildTargetsFor(args).SelectMany(buildTarget => GetPluginsFor(buildTarget, args)).ToArray()
#pragma warning restore UAC2001
            };
        }

        protected virtual IEnumerable<BuildTarget> GetPluginBuildTargetsFor(BuildPostProcessArgs args)
        {
            yield return args.target;
        }

        protected virtual Plugin GetPluginFor(PluginImporter imp, BuildTarget target, string destinationPath)
        {
            // Skip .cpp files. They get copied to il2cpp output folder just before code compilation
            if (DesktopPluginImporterExtension.IsCppPluginFile(imp.assetPath))
                return null;

            return new Plugin
            {
                AssetPath = imp.assetPath,
                DestinationPath = destinationPath,
            };
        }

        protected string[] GetDesktopCppPluginFilesMatchingDefineConstraints(BuildPostProcessArgs args)
        {
            var compilationContext = new EditorBuildRules.SymbolDefinitionContext(args.defineConstraints);

#pragma warning disable UAC2001 // Avoid Linq
            return PluginImporter.GetImporters(args.target)
#pragma warning restore UAC2001
                // Only desktop C++ plugin files
                .Where(imp => DesktopPluginImporterExtension.IsCppPluginFile(imp.assetPath))

                // Define constraints filtering
                .Where(imp => DefineConstraintsHelper.IsDefineConstraintsCompatibleContext(compilationContext, imp.DefineConstraints))
                .Select(imp => imp.assetPath)
                .ToArray();
        }

        protected IEnumerable<PluginImporter> GetNativePluginsMatchingDefineConstraints(BuildTarget target,
            BuildPostProcessArgs args)
        {
            var compilationContext = new EditorBuildRules.SymbolDefinitionContext(args.defineConstraints);

            foreach (PluginImporter imp in PluginImporter.GetImporters(target))
            {
                if (!IsPluginCompatibleWithCurrentBuild(target, imp))
                    continue;

                // Skip managed DLLs.
                if (!imp.isNativePlugin)
                    continue;

                // define constraints
                if (!DefineConstraintsHelper.IsDefineConstraintsCompatibleContext(compilationContext,
                        imp.DefineConstraints))
                    continue;

                yield return imp;
            }
        }

        IEnumerable<Plugin> GetPluginsFor(BuildTarget target, BuildPostProcessArgs args)
        {
            var buildTargetName = BuildPipeline.GetBuildTargetName(target);
            var pluginImpExtension = GetPluginImpExtension();

            foreach(PluginImporter nativePlugin in GetNativePluginsMatchingDefineConstraints(target,args))
            {
                // HACK: This should never happen.
                if (string.IsNullOrEmpty(nativePlugin.assetPath))
                {
                    UnityEngine.Debug.LogWarning("Got empty plugin importer path for " + target);
                    continue;
                }

                var destinationPath = pluginImpExtension.CalculateFinalPluginPath(buildTargetName, nativePlugin);
                if (string.IsNullOrEmpty(destinationPath))
                    continue;

                var plugin = GetPluginFor(nativePlugin, target, destinationPath);
                if (plugin != null)
                    yield return plugin;
            }
        }

        static IEnumerable<NPath> GetFilesWithRoleFromBuildReport(BuildReport report, params string[] roles)
        {
            var rolesToInclude = new HashSet<string>(roles);
            foreach (var file in report.GetFiles())
            {
                if (!rolesToInclude.Contains(file.role))
                    continue;

                yield return file.path.ToNPath();
            }
        }

        LinkerConfig LinkerConfigFor(BuildPostProcessArgs args)
        {
            var namedBuildTarget = GetNamedBuildTarget(args);
            var strippingLevel = PlayerSettings.GetManagedStrippingLevel(namedBuildTarget);

            // IL2CPP does not support a managed stripping level of disabled. If the player settings
            // do try this (which should not be possible from the editor), use Minimal instead.
            var scriptingBackend = GetScriptingBackend(args);
            if (scriptingBackend == ScriptingBackend.IL2CPP && strippingLevel == ManagedStrippingLevel.Disabled)
                strippingLevel = ManagedStrippingLevel.Minimal;

            var additionalArgs = new List<string>();

            var diagArgs = Debug.GetDiagnosticSwitch("VMUnityLinkerAdditionalArgs").value as string;
            if (!string.IsNullOrEmpty(diagArgs))
                additionalArgs.Add(diagArgs.Trim('\''));

            var linkerInputDirectory = DagDirectory.Combine($"artifacts/UnityLinkerInputs").CreateDirectory();

            // In Disabled mode, we pass all generated and engine assemblies to the linker as roots, as the linker
            // will only perform a simple assembly reference traversal, ignoring link.xml files and attributes which
            // would otherwise find dependent assemblies to preserve.
            // In other modes (when stripping is desired), we pass only a smaller set of user assemblies (assemblies from
            // packages if used in any scenes, as well as any assembly from the Assets folder) as roots.
            var assembliesToProcess = strippingLevel == ManagedStrippingLevel.Disabled
#pragma warning disable UAC2001 // Avoid Linq
                ? GetFilesWithRoleFromBuildReport(args.report, "ManagedLibrary", "ManagedEngineAPI").Select(f => f.FileName)
#pragma warning restore UAC2001
                : args.usedClassRegistry.GetUsedUserAssemblies();

            return new LinkerConfig
            {
                LinkXmlFiles = AssemblyStripper.GetLinkXmlFiles(args, linkerInputDirectory),
                LinkAttributesFiles = AssemblyStripper.GetLinkAttributesFiles(),
                SubstitutionFiles = AssemblyStripper.GetSubstitutionFiles(),
                EditorToLinkerData = AssemblyStripper.WriteEditorData(args, linkerInputDirectory),
                ManagedCaptureConfigFile = AssemblyStripper.WriteManagedCaptureConfig(linkerInputDirectory),
#pragma warning disable UAC2001 // Avoid Linq
                AssembliesToProcess = assembliesToProcess.ToArray(),
#pragma warning restore UAC2001
                Runtime = scriptingBackend.ToString().ToLowerInvariant(),
                Profile = IL2CPPUtils.ApiCompatibilityLevelToDotNetProfileArgument(
                    PlayerSettings.GetApiCompatibilityLevel(namedBuildTarget), args.target, scriptingBackend),
                Ruleset = strippingLevel switch
                {
                    ManagedStrippingLevel.Disabled => "Copy",
                    ManagedStrippingLevel.Minimal => "Minimal",
#pragma warning disable CS0618 // Type or member is obsolete
                    ManagedStrippingLevel.Low => throw new NotSupportedException("ManagedStrippingLevel.Low is no longer supported. Use ManagedStrippingLevel.Minimal instead."),
#pragma warning restore CS0618
                    ManagedStrippingLevel.Medium => "Aggressive",
                    ManagedStrippingLevel.High => "Experimental",
                    _ => throw new ArgumentException($"Unhandled {nameof(ManagedStrippingLevel)} value")
                },
                AdditionalArgs = additionalArgs.ToArray(),
                ModulesAssetPath = GetModulesAssetPath(args.target),
                AllowDebugging = GetAllowDebugging(args),
                PerformEngineStripping = PlayerSettings.stripEngineCode,
            };
        }

        // Installed gated feature-set modules ship their entries as modules.<FeatureSet>.gated.asset fragments next to
        // modules.asset. UnityLinker and class registration read a single file, so merge the fragments into a copy.
        static string GetModulesAssetPath(BuildTarget target)
        {
            var platformDirectory = BuildPipeline.GetPlaybackEngineDirectory(target, 0);
            var modulesAssetPath = $"{platformDirectory}/modules.asset";
            var fragments = Directory.Exists(platformDirectory) ? Directory.GetFiles(platformDirectory, "modules.*.gated.asset") : Array.Empty<string>();
            if (fragments.Length == 0)
                return modulesAssetPath;

            var merged = File.ReadAllText(modulesAssetPath);
            if (!merged.EndsWith("\n"))
                merged += "\n";
            Array.Sort(fragments, StringComparer.Ordinal);
            foreach (var fragment in fragments)
            {
                var lines = File.ReadAllLines(fragment);
                var modulesLine = Array.FindIndex(lines, l => l.TrimEnd() == "  modules:");
                for (var i = modulesLine + 1; i < lines.Length; i++)
                    merged += lines[i] + "\n";
            }

            var mergedPath = Path.GetFullPath(DagDirectory.Combine("modules.merged.asset").ToString());
            // Only rewrite when the content changed so the linker step isn't needlessly invalidated.
            if (!File.Exists(mergedPath) || File.ReadAllText(mergedPath) != merged)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(mergedPath));
                File.WriteAllText(mergedPath, merged);
            }
            return mergedPath;
        }

        static bool IsBuildOptionSet(BuildOptions options, BuildOptions flag) => (options & flag) != 0;

        static string GetConfigurationName(Il2CppCompilerConfiguration compilerConfiguration)
        {
            // In IL2CPP, Master config is called "ReleasePlus"
            return compilerConfiguration != Il2CppCompilerConfiguration.Master ? compilerConfiguration.ToString() : "ReleasePlus";
        }

        protected virtual string Il2CppBuildConfigurationNameFor(BuildPostProcessArgs args)
        {
            return GetConfigurationName(PlayerSettings.GetIl2CppCompilerConfiguration(GetNamedBuildTarget(args)));
        }

        protected virtual IEnumerable<string> AdditionalIl2CppArgsFor(BuildPostProcessArgs args)
        {
            yield break;
        }

        IEnumerable<string> SplitArgs(string args)
        {
            int startIndex = 0;
            bool inQuotes = false;
            int i = 0;
            for (; i < args.Length; i++)
            {
                if (args[i] == '"')
                    inQuotes = !inQuotes;
                if (args[i] == ' ' && !inQuotes)
                {
                    if (i - startIndex > 0)
                        yield return args.Substring(startIndex, i - startIndex);
                    startIndex = i + 1;
                }
            }
            if (i - startIndex > 0)
                yield return args.Substring(startIndex, i - startIndex);
        }


        protected virtual string Il2CppSysrootPathFor(BuildPostProcessArgs args) => null;

        protected virtual string Il2CppToolchainPathFor(BuildPostProcessArgs args) => null;

        protected virtual string Il2CppCompilerFlagsFor(BuildPostProcessArgs args) => null;

        protected virtual string[] Il2CppAdditionalLibrariesFor(BuildPostProcessArgs args) => Array.Empty<string>();
        protected virtual string[] Il2CppAdditionalDefinesFor(BuildPostProcessArgs args) => Array.Empty<string>();
        protected virtual string[] Il2CppAdditionalIncludeDirectoriesFor(BuildPostProcessArgs args) => Array.Empty<string>();
        protected virtual string[] Il2CppAdditionalLinkDirectoriesFor(BuildPostProcessArgs args) => Array.Empty<string>();

        protected virtual string Il2CppLinkerFlagsFor(BuildPostProcessArgs args) => null;

        protected virtual string Il2CppLinkerFlagsFileFor(BuildPostProcessArgs args) => null;

        protected virtual string Il2CppDataRelativePath(BuildPostProcessArgs args) => "Data";

        Il2CppConfig Il2CppConfigFor(BuildPostProcessArgs args)
        {
            var scriptingBackend = GetScriptingBackend(args);
            if (scriptingBackend != ScriptingBackend.IL2CPP)
                return null;

            var additionalArgs = new List<string>(AdditionalIl2CppArgsFor(args));

            var diagArgs = Debug.GetDiagnosticSwitch("VMIl2CppAdditionalArgs").value as string;
            if (!string.IsNullOrEmpty(diagArgs))
                additionalArgs.AddRange(SplitArgs(diagArgs.Trim('\'')));

            var playerSettingsArgs = PlayerSettings.GetAdditionalIl2CppArgs();
            if (!string.IsNullOrEmpty(playerSettingsArgs))
                additionalArgs.AddRange(SplitArgs(playerSettingsArgs));
            var sysrootPath = Il2CppSysrootPathFor(args);
            var toolchainPath = Il2CppToolchainPathFor(args);
            var compilerFlags = Il2CppCompilerFlagsFor(args);
            var additionalLibraries = Il2CppAdditionalLibrariesFor(args);
            var additionalDefines = Il2CppAdditionalDefinesFor(args);
            var additionalIncludeDirectories = Il2CppAdditionalIncludeDirectoriesFor(args);
            var additionalLinkDirectories = Il2CppAdditionalLinkDirectoriesFor(args);
            var linkerFlags = Il2CppLinkerFlagsFor(args);
            var linkerFlagsFile = Il2CppLinkerFlagsFileFor(args);
            var relativeDataPath = Il2CppDataRelativePath(args);

            // VS solution exports pick Development at compile time, so do not gate on it.
            if (CrashReportingSettings.canUploadReports)
                additionalArgs.Add("--emit-source-mapping");

            var namedBuildTarget = GetNamedBuildTarget(args);
            var apiCompatibilityLevel = PlayerSettings.GetApiCompatibilityLevel(namedBuildTarget);
            var il2cppCodeGeneration = PlayerSettings.GetIl2CppCodeGeneration(namedBuildTarget);
            var platformHasIncrementalGC = BuildPipeline.IsFeatureSupported("ENABLE_SCRIPTING_GC_WBARRIERS", args.target);
            var allowDebugging = GetAllowDebugging(args);
            var profile = IL2CPPUtils.ApiCompatibilityLevelToDotNetProfileArgument(
                PlayerSettings.GetApiCompatibilityLevel(namedBuildTarget), args.target, scriptingBackend);

            NPath extraTypesFile = null;
            if (PlayerBuildInterface.ExtraTypesProvider != null)
            {
                var extraTypes = new HashSet<string>();
                foreach (var extraType in PlayerBuildInterface.ExtraTypesProvider())
                {
                    extraTypes.Add(extraType);
                }

                extraTypesFile = "Temp/extra-types.txt";
#pragma warning disable UAC2001 // Avoid Linq
                extraTypesFile.WriteAllLines(extraTypes.ToArray());
#pragma warning restore UAC2001
            }

            return new Il2CppConfig
            {
                EnableDeepProfilingSupport = GetDevelopment(args) &&
                    IsBuildOptionSet(args.report.summary.options,
                    BuildOptions.EnableDeepProfilingSupport),
                EnableFullGenericSharing = il2cppCodeGeneration == Il2CppCodeGeneration.OptimizeSize,
                Profile = profile,
                IDEProjectDefines = IL2CPPUtils.GetBuilderDefinedDefines(args.target, apiCompatibilityLevel, allowDebugging),
                ConfigurationName = Il2CppBuildConfigurationNameFor(args),
                GcWBarrierValidation = platformHasIncrementalGC && PlayerSettings.gcWBarrierValidation,
                GcIncremental = platformHasIncrementalGC && PlayerSettings.gcIncremental &&
                    (apiCompatibilityLevel == ApiCompatibilityLevel.NET_4_6 ||
                        apiCompatibilityLevel == ApiCompatibilityLevel.NET_Standard_2_0 ||
                        apiCompatibilityLevel == ApiCompatibilityLevel.NET_Unity_4_8 ||
                        apiCompatibilityLevel == ApiCompatibilityLevel.NET_Standard ||
#pragma warning disable CS0618
                        apiCompatibilityLevel == ApiCompatibilityLevel.NET),
#pragma warning restore CS0618
                CreateSymbolFiles = !GetDevelopment(args) || GetProcessCrashReportingSymbols(args),
                AdditionalCppFiles = GetDesktopCppPluginFilesMatchingDefineConstraints(args),
                AdditionalArgs = additionalArgs.ToArray(),
                AllowDebugging = allowDebugging,
                CompilerFlags = compilerFlags,
                AdditionalLibraries = additionalLibraries,
                AdditionalDefines = additionalDefines,
                AdditionalIncludeDirectories = additionalIncludeDirectories,
                AdditionalLinkDirectories = additionalLinkDirectories,
                LinkerFlags = linkerFlags,
                LinkerFlagsFile = linkerFlagsFile,
                SysRootPath = sysrootPath,
                ToolChainPath = toolchainPath,
                RelativeDataPath = relativeDataPath,
                ExtraTypes = extraTypesFile?.ToString(),
                UsymtoolPath = GetUsymtoolPath(),
                LtoMode = (BuildProgramLTOMode)PlayerSettings.GetIl2CppLTOMode(namedBuildTarget)
            };
        }

        static string GetUsymtoolPath()
        {
            if (Application.platform == RuntimePlatform.OSXEditor)
                return Paths.Combine(EditorApplication.applicationToolsPath, "usymtool");
            if (Application.platform == RuntimePlatform.LinuxEditor)
                return Paths.Combine(EditorApplication.applicationToolsPath, "usymtool");

            return Paths.Combine(EditorApplication.applicationToolsPath, "usymtool.exe");
        }

        static bool IsNewInputSystemEnabled()
        {
            var propName = "activeInputHandler";
            var ps = PlayerSettings.GetSerializedObject();
            var newInputEnabledProp = ps.FindProperty(propName);
            if (newInputEnabledProp == null)
                throw new Exception($"Failed to find {propName}");
            return newInputEnabledProp.intValue != 0;
        }

        static GenerateNativePluginsForAssembliesSettings GetGenerateNativePluginsForAssembliesSettings(BuildPostProcessArgs args)
        {
            var settings = new GenerateNativePluginsForAssembliesSettings();
            settings.DisplayName = "Generating Native Plugins";
            if (BuildPipelineInterfaces.processors.generateNativePluginsForAssembliesProcessors != null)
            {
                foreach (var processor in BuildPipelineInterfaces.processors.generateNativePluginsForAssembliesProcessors)
                {
                    var setupResult = processor.PrepareOnMainThread(new () { report = args.report });
                    if (setupResult.additionalInputFiles != null)
#pragma warning disable UAC2001 // Avoid Linq
                        settings.AdditionalInputFiles = settings.AdditionalInputFiles.Concat(setupResult.additionalInputFiles).ToArray();
#pragma warning restore UAC2001
                    if (setupResult.displayName != null)
                        settings.DisplayName = setupResult.displayName;
                    settings.RequiresLinkedAssemblySymbols |= setupResult.requiresManagedSymbols;
                    settings.HasCallback = true;
                }
            }

            return settings;
        }

        PlayerBuildConfig PlayerBuildConfigFor(BuildPostProcessArgs args) => new PlayerBuildConfig
        {
            DestinationPath = GetInstallPathFor(args),
            StagingArea = args.stagingArea,
            CompanyName = args.companyName,
            ProductName = Paths.MakeValidFileName(args.productName),
            PlayerPackage = args.playerPackage,
            ApplicationIdentifier = PlayerSettings.GetApplicationIdentifier(GetNamedBuildTarget(args)),
            InstallIntoBuildsFolder = GetInstallingIntoBuildsFolder(args),
            GenerateIdeProject = GetCreateSolution(args),
            Development = (args.options & BuildOptions.Development) == BuildOptions.Development,
            NoGUID = (args.options & BuildOptions.NoUniqueIdentifier) == BuildOptions.NoUniqueIdentifier,
            ScriptingBackend = GetScriptingBackend(args),
            Architecture = GetArchitecture(args),
            DataFolder = GetDataFolderFor(args),
            ManagedStackTracesIncludeFileAndLineNumbers = PlayerSettings.GetManagedStackTraceInformation(GetNamedBuildTarget(args)) == ManagedStackTraceInformation.MethodFileLineNumber,
            EnableCodeCoverage = IsBuildOptionSet(args.options, BuildOptions.EnableCodeCoverage),
            InvariantGlobalization = PlayerSettings.GetInvariantGlobalization(GetNamedBuildTarget(args)),
            GenerateNativePluginsForAssembliesSettings = GetGenerateNativePluginsForAssembliesSettings(args),
            Services = new ()
            {
                EnableAnalytics = UnityEngine.Analytics.Analytics.enabled,
                EnableCrashReporting = UnityEditor.CrashReporting.CrashReportingSettings.canUploadReports,
                EnableInsights = EngineDiagnostics.EngineDiagnosticsSettings.IsEnabled(),
                EnablePerformanceReporting = UnityEngine.Analytics.PerformanceReporting.enabled,
                EnableUnityConnect = UnityEngine.Connect.UnityConnectSettings.enabled,
            },
#pragma warning disable UAC2001 // Avoid Linq
            StreamingAssetsFiles = BuildPlayerContext.ActiveInstance.StreamingAssets
#pragma warning restore UAC2001
                .Select(e => new StreamingAssetsFile { File = e.src.ToString(), RelativePath = e.dst.ToString() })
                .ToArray(),
            UseNewInputSystem = IsNewInputSystemEnabled(),
            LinkUGK = Application.HasARGV("forceLinkUGK") || PlayerSettings.IsUGKSelectedForBuild(args.target),
#pragma warning disable UAC2001 // Avoid Linq
            ManagedAssemblies = GetFilesWithRoleFromBuildReport(args.report, "ManagedLibrary", "DependentManagedLibrary", "ManagedEngineAPI")
#pragma warning restore UAC2001
                .Select(p => p.ToString())
                .ToArray()
        };

        protected virtual string GetInstallPathFor(BuildPostProcessArgs args)
        {
            // Try to minimize path lengths for windows
            NPath absoluteInstallationPath = args.installPath;
            return absoluteInstallationPath.IsChildOf(NPath.CurrentDirectory)
                ? absoluteInstallationPath.RelativeTo(NPath.CurrentDirectory).ToString()
                : absoluteInstallationPath.ToString();
        }

        protected string GetDataFolderFor(BuildPostProcessArgs args) => $"{BuildPipeline.GetDataCacheForBuildTarget(args.target, args.subtarget)}/Data";

        protected ScriptingBackend GetScriptingBackend(BuildPostProcessArgs args)
        {
            var scriptingBackend = PlayerSettings.GetScriptingBackend(GetNamedBuildTarget(args));
            switch (scriptingBackend)
            {
                case ScriptingImplementation.IL2CPP:
                    return ScriptingBackend.IL2CPP;

                case ScriptingImplementation.CoreCLR:
                    return ScriptingBackend.CoreCLR;

                default:
                    throw new NotSupportedException("Unknown scripting backend:" + scriptingBackend);
            }
        }

        protected virtual string GetPlatformNameForBuildProgram(BuildPostProcessArgs args) => args.target.ToString();
        protected virtual string GetArchitecture(BuildPostProcessArgs args) => EditorUserBuildSettings.GetPlatformSettings(BuildPipeline.GetBuildTargetName(args.target), "Architecture");
        protected Dictionary<string, Action<NodeFinishedMessage>> ResultProcessors { get; } = new ();

        RunnableProgram MakePlayerBuildProgram(BuildPostProcessArgs args)
        {
            var buildProgramAssembly = new NPath($"{args.playerPackage}/{GetPlatformNameForBuildProgram(args)}PlayerBuildProgram.exe");
            NPath buildPipelineFolder = EditorApplication.applicationBuildPipelinePath;
            NPath beePlatformFolder = $"{args.playerPackage}/Bee";
            var searchPaths = $"{beePlatformFolder}{Path.PathSeparator}";
            if (IL2CPPUtils.UsingDevelopmentBuild())
            {
                searchPaths = $"{IL2CPPUtils.ConstructBeeLibrarySearchPath()}{Path.PathSeparator}";
            }

            return new SystemProcessRunnableProgram(NetCoreProgram.DotNetMuxerPath.ToString(),
                new[]
                {
                    buildProgramAssembly.InQuotes(SlashMode.Native),
                    $"\"{searchPaths}{buildPipelineFolder}\""
                },
                new () {{ "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "1" }});
        }

        static NPath DagDirectory => "Library/Bee";

        // GetHashCode is randomized per process on CoreCLR; this name must be stable across builds
        string DagName(BuildPostProcessArgs args) => $"Player{Hash128.Compute(GetInstallPathFor(args))}";

        protected virtual IEnumerable<object> GetDataForBuildProgramFor(BuildPostProcessArgs args)
        {
            yield return PlayerBuildConfigFor(args);
            yield return PluginsDataFor(args);
            yield return LinkerConfigFor(args);
            yield return Il2CppConfigFor(args);
        }
        protected virtual RunnableProgram BeeBackendProgram(BuildPostProcessArgs args) => null;

        protected virtual BuildRequest SetupBuildRequest(BuildPostProcessArgs args)
        {
            RunnableProgram buildProgram = MakePlayerBuildProgram(args);
            var cacheMode = ((args.options & BuildOptions.CleanBuildCache) == BuildOptions.CleanBuildCache)
                ? UnityBeeDriver.CacheMode.WriteOnly
                : UnityBeeDriver.CacheMode.ReadWrite;

            var buildRequest = UnityBeeDriver.BuildRequestFor(args.target, args.options, buildProgram, DagName(args), DagDirectory.ToString(), false, "", cacheMode, UnityBeeDriver.StdOutModeForPlayerBuilds, BeeBackendProgram(args));
#pragma warning disable UAC2001 // Avoid Linq
            buildRequest.DataForBuildProgram.Add(() => GetDataForBuildProgramFor(args).Where(o=> o is not null));
#pragma warning restore UAC2001

            return buildRequest;
        }

        // Some node types produce meaningful, human readable error messages,
        // but the output files names are Unity internals, not helpful to users.
        // For such nodes, directly print the output if the action fails.
        void PrintStdoutOnErrorProcessor(NodeFinishedMessage node)
        {
            if (node.ExitCode != 0)
                Debug.LogError(node.Output);
            else
                DefaultResultProcessor(node);
        }

        void UnityLinkerResultProcessor(NodeFinishedMessage node)
        {
            if (node.ExitCode != 0 && node.Output.Contains("UnityEditor"))
            {
                var offenders = FindAssembliesFromLinkerOutput(node.Output);
                var msg = "UnityEditor.dll assembly is referenced by user code, but this is not allowed.";
                if (offenders.Count > 0)
                    msg += $"\nAssemblies referencing UnityEditor.dll:\n  - {string.Join("\n  - ", offenders)}";
                Debug.LogError(msg);
            }
            else
                DefaultResultProcessor(node);
        }

        static List<string> FindAssembliesFromLinkerOutput(string linkerOutput)
        {
            var assemblies = new HashSet<string>();
            var text = linkerOutput.AsSpan();

            const string resolveAssemblyTrigger = "Failed to resolve assembly: 'UnityEditor";
            int pos = 0;
            while (pos < text.Length)
            {
                int hit = text.Slice(pos).IndexOf(resolveAssemblyTrigger.AsSpan(), StringComparison.Ordinal);
                if (hit < 0)
                    break;
                TryExtractFromProcessingMarker(text.Slice(pos, hit), assemblies);
                pos += hit + resolveAssemblyTrigger.Length;
            }

            const string baseTypeTrigger = "Failed to resolve base type UnityEditor";
            pos = 0;
            while (pos < text.Length)
            {
                int hit = text.Slice(pos).IndexOf(baseTypeTrigger.AsSpan(), StringComparison.Ordinal);
                if (hit < 0)
                    break;
                int after = pos + hit + baseTypeTrigger.Length;
                int lineEnd = text.Slice(after).IndexOf('\n');
                var lineRest = lineEnd >= 0 ? text.Slice(after, lineEnd) : text.Slice(after);
                TryExtractFromInAssemblyMarker(lineRest, assemblies);
                pos = after;
            }

            return new List<string>(assemblies);
        }

        static void TryExtractFromProcessingMarker(ReadOnlySpan<char> textBeforeTrigger, HashSet<string> assemblies)
        {
            int prevLineEnd = textBeforeTrigger.LastIndexOf('\n');
            if (prevLineEnd < 0)
                return;
            var prevLine = textBeforeTrigger.Slice(0, prevLineEnd);
            prevLine = prevLine.Slice(prevLine.LastIndexOf('\n') + 1);
            const string marker = "in assembly '";
            int markerIndex = prevLine.IndexOf(marker.AsSpan(), StringComparison.Ordinal);
            if (markerIndex < 0)
                return;
            var assemblyName = prevLine.Slice(markerIndex + marker.Length);
            int comma = assemblyName.IndexOf(',');
            int quote = assemblyName.IndexOf('\'');
            int end = (comma >= 0 && (quote < 0 || comma < quote)) ? comma : quote;
            if (end > 0)
                assemblies.Add(assemblyName.Slice(0, end).ToString() + ".dll");
        }

        static void TryExtractFromInAssemblyMarker(ReadOnlySpan<char> lineAfterTrigger, HashSet<string> assemblies)
        {
            const string marker = "in assembly ";
            int markerIndex = lineAfterTrigger.IndexOf(marker.AsSpan(), StringComparison.Ordinal);
            if (markerIndex < 0)
                return;
            var assemblyName = lineAfterTrigger.Slice(markerIndex + marker.Length);
            int space = assemblyName.IndexOf(' ');
            int end = space >= 0 ? space : assemblyName.Length;
            if (end > 0)
                assemblies.Add(assemblyName.Slice(0, end).TrimEnd('\r').ToString());
        }

        void UsymtoolResultProcessor(NodeFinishedMessage node)
        {
            // Usymtool might print a message like "error: <something>" to stdout, even when
            // it succeeds. So only process error messages when it fails.
            if (node.ExitCode != 0)
                DefaultResultProcessor(node);
        }

        public BeeBuildPostprocessor()
        {
            ResultProcessors["IL2CPP_CodeGen"] = PrintStdoutOnErrorProcessor;
            ResultProcessors["UnityLinker"] = UnityLinkerResultProcessor;
            ResultProcessors["ExtractUsedFeatures"] = PrintStdoutOnErrorProcessor;
            ResultProcessors["Usym"] = UsymtoolResultProcessor;
        }

        protected void DefaultResultProcessor(NodeFinishedMessage node, bool printErrors = true, bool printWarnings = true)
        {
            var output = node.Node.OutputDirectory;
            if (string.IsNullOrEmpty(output))
                output = node.Node.OutputFile;

            var lines = (node.Output ?? string.Empty).Split(new[] {'\r', '\n'},
                StringSplitOptions.RemoveEmptyEntries);

            if (printErrors)
            {
                var errorKey = "error:";
#pragma warning disable UAC2001 // Avoid Linq
                foreach (var error in lines.Where(l =>
#pragma warning restore UAC2001
                    l.StartsWith(errorKey, StringComparison.InvariantCultureIgnoreCase)))
                    Debug.LogError($"{output}: {error.Substring(errorKey.Length).TrimStart()}");
            }

            if (printWarnings)
            {
                var warningKey = "warning:";
#pragma warning disable UAC2001 // Avoid Linq
                foreach (var warning in lines.Where(l =>
#pragma warning restore UAC2001
                    l.StartsWith(warningKey, StringComparison.InvariantCultureIgnoreCase)))
                    Debug.LogWarning($"{output}: {warning.Substring(warningKey.Length).TrimStart()}");
            }

            if (node.ExitCode != 0)
                Debug.LogError($"Building {output} failed with output:\n{node.Output}");
        }

        void ReportBuildResults()
        {
            foreach (var node in BeeDriverResult.NodeFinishedMessages)
            {
                var annotationAction = node.Node.Annotation.Split(' ')[0];
                if (ResultProcessors.TryGetValue(annotationAction, out var processor))
                    processor(node);
                else
                    DefaultResultProcessor(node);
            }

            foreach (var resultBeeDriverMessage in BeeDriverResult.BeeDriverMessages)
            {
                if (resultBeeDriverMessage.Kind == BeeDriverResult.MessageKind.Warning)
                    Debug.LogWarning(resultBeeDriverMessage.Text);
                else
                    Debug.LogError(resultBeeDriverMessage.Text);
            }
        }

        void ReportBuildOutputFiles(BuildPostProcessArgs args)
        {
            // Replace any previous file entries in the build report.
            // We can track any file written by the backend ourselves.
            // Once all platforms use the Bee backend, we can remove a lot
            // of code to add file entries in the native build pipeline.
            var filesOutput = BeeDriverResult.DataFromBuildProgram.Get<BuiltFilesOutput>();
#pragma warning disable UAC2001 // Avoid Linq
            args.report.ReplaceAllFileEntries(filesOutput.Files.ToNPaths().Where(f => f.FileExists() && !f.IsSymbolicLink));
#pragma warning restore UAC2001

            var config = filesOutput.BootConfigArtifact.ToNPath().ReadAllLines();
            var guidKey = "build-guid=";
#pragma warning disable UAC2001 // Avoid Linq
            var guidLine = config.FirstOrDefault(l => l.StartsWith(guidKey));
#pragma warning restore UAC2001
            if (guidLine != null)
            {
                var guid = guidLine.Substring(guidKey.Length);
                args.report.SetBuildGUID(new GUID(guid));
            }
            else
            {
                args.report.SetBuildGUID(new GUID("00000000000000000000000000000000"));
            }
        }

        public virtual string PrepareForBuild(BuildPlayerOptions buildOptions)
        {
            // Clean the Bee folder in PrepareForBuild, so that it is also clean for script compilation.
            if ((buildOptions.options & BuildOptions.CleanBuildCache) == BuildOptions.CleanBuildCache)
                EditorCompilation.ClearBeeBuildArtifacts();

            return null;
        }

        protected virtual void CleanBuildOutput(BuildPostProcessArgs args)
        {
            if (!GetInstallingIntoBuildsFolder(args))
            {
                new NPath(GetInstallPathFor(args)).DeleteIfExists(DeleteMode.Soft);
                new NPath(GetInstallPathFor(args)).Parent.Combine(GetIl2CppDataBackupFolderName(args)).DeleteIfExists(DeleteMode.Soft);
            }
        }

        static void GenerateNativePluginsForAssemblies(GenerateNativePluginsForAssembliesArgs args)
        {
            using var section = UnityBeeDriverProfilerSession.ProfilerInstance.Section(nameof(GenerateNativePluginsForAssembliesArgs));
            var generateArgs = new IGenerateNativePluginsForAssemblies.GenerateArgs { assemblyFiles = args.Assemblies };
            bool wrotePlugins = false;
            bool wroteSymbols = false;
            foreach (var processor in BuildPipelineInterfaces.processors.generateNativePluginsForAssembliesProcessors)
            {
                using var _ = UnityBeeDriverProfilerSession.ProfilerInstance.Section(processor.GetType().ToString());
                var result = processor.GenerateNativePluginsForAssemblies(generateArgs);
                if (result.generatedPlugins?.Length > 0)
                {
                    wrotePlugins = true;
                    foreach (var file in result.generatedPlugins.ToNPaths())
                        file.Copy($"{args.PluginOutputFolder}/{file.FileName}");
                }
                if (result.generatedDebugFiles?.Length > 0)
                {
                    wroteSymbols = true;
                    foreach (var file in result.generatedDebugFiles.ToNPaths())
                        file.Copy($"{args.SymbolOutputFolder}/{file.FileName}");
                }
            }

            if (!wrotePlugins)
            {
                // We need to produce a file, so Bee will not be upset when we use the `FilesOrDummy` mechanism.
                new NPath(args.PluginOutputFolder)
                    .Combine("no_plugins_were_generated.txt")
                    .WriteAllText("GenerateNativePluginsForAssemblies did not produce any output");
            }

            if (!wroteSymbols)
            {
                // We need to produce a file, so Bee will not be upset when we use the `FilesOrDummy` mechanism.
                new NPath(args.SymbolOutputFolder)
                    .Combine("no_symbols_were_generated.txt")
                    .WriteAllText("GenerateNativePluginsForAssemblies did not produce any output");
            }
        }

        public virtual void PostProcess(BuildPostProcessArgs args)
        {
            try
            {
                if ((args.options & BuildOptions.CleanBuildCache) == BuildOptions.CleanBuildCache)
                    CleanBuildOutput(args);

                var buildStep = args.report.BeginBuildStep("Setup incremental player build");

                var buildRequest = SetupBuildRequest(args);
                args.report.EndBuildStep(buildStep);

                buildStep = args.report.BeginBuildStep("Incremental player build");

                using var cancellationTokenSource = new CancellationTokenSource();

                buildRequest.Target = "Player";
                buildRequest.RegisterRPCCallback<GenerateNativePluginsForAssembliesArgs>(nameof(GenerateNativePluginsForAssemblies), GenerateNativePluginsForAssemblies);
                var activeBuild = BeeDriver.BuildAsync(buildRequest, cancellationToken: cancellationTokenSource.Token);

                while (!activeBuild.TaskObject.IsCompleted)
                {
                    activeBuild.TaskObject.Wait(100);

                    //important to keep on pumping the execution context here, as there might be async tasks being kicked off by the bee driver build that have to run on the main thread.
                    ((UnitySynchronizationContext) SynchronizationContext.Current).Exec();

                    var activeBuildStatus = activeBuild.Status;
                    float progress = activeBuildStatus.Progress.HasValue
                        ? activeBuildStatus.Progress.Value.nodesFinishedOrUpToDate / (float) activeBuildStatus.Progress.Value.totalNodesQeueued
                        : 0f;
                    if (EditorUtility.DisplayCancelableProgressBar("Incremental Player Build", activeBuildStatus.Description, progress))
                    {
                        EditorUtility.DisplayCancelableProgressBar("Incremental Player Build", "Canceling build", 1.0f);
                        cancellationTokenSource.Cancel();
                    }
                }
                args.report.EndBuildStep(buildStep);

                BeeDriverResult = activeBuild.TaskObject.Result;

                UnityBeeDriverProfilerSession.AddTaskToWaitForBeforeFinishing(BeeDriverResult.ProfileOutputWritingTask);

                if (BeeDriverResult.Success)
                {
                    PostProcessCompletedBuild(args);
                }
                ReportBuildResults();

                UnityBeeDriver.RunCleanBeeCache();

                if (BeeDriverResult.Success)
                {
                    buildStep = args.report.BeginBuildStep("Report output files");
                    ReportBuildOutputFiles(args);
                    args.report.EndBuildStep(buildStep);
                } else
                    throw new BuildFailedException($"Player build failed: {args.report.SummarizeErrors()}", silent: true);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (BuildFailedException)
            {
                throw;
            }
            catch (AggregateException e)
            {
                if (e.InnerException is OperationCanceledException or BuildFailedException)
                    throw e.InnerException;

                throw new BuildFailedException(e);
            }
            catch (Exception e)
            {
                throw new BuildFailedException(e);
            }
        }

        public virtual void PostProcessCompletedBuild(BuildPostProcessArgs args)
        {
            if (PlayerSettings.GetManagedStrippingLevel(GetNamedBuildTarget(args)) == ManagedStrippingLevel.Disabled)
                return;

            var strippingInfo = GetStrippingInfoFromBuild(args);
            if (strippingInfo != null && EditorBuildOutputPathFor(args) != null)
            {
                args.report.AddAppendix(strippingInfo);
                var linkerToEditorData = AssemblyStripper.ReadLinkerToEditorData(EditorBuildOutputPathFor(args).ToString());

                onAddModulesPostUnityLinker?.Invoke(new PostStrippingModuleAdder(linkerToEditorData));

                AssemblyStripper.UpdateBuildReport(linkerToEditorData, strippingInfo);
            }
        }

        public virtual bool AddIconsToBuild(AddIconsArgs args) => true;

        protected virtual bool GetCreateSolution(BuildPostProcessArgs args) => false;

        protected virtual NPath EditorBuildOutputPathFor(BuildPostProcessArgs buildPostProcessArgs) => null;

        protected virtual StrippingInfo GetStrippingInfoFromBuild(BuildPostProcessArgs args) => null;

        protected virtual bool IsPluginCompatibleWithCurrentBuild(BuildTarget buildTarget, PluginImporter imp)
        {
            var cpu = imp.GetPlatformData(buildTarget, "CPU");
            return !string.Equals(cpu, "None", StringComparison.OrdinalIgnoreCase);
        }

        protected NamedBuildTarget GetNamedBuildTarget(BuildPostProcessArgs args)
        {
            var buildTargetGroup = BuildPipeline.GetBuildTargetGroup(args.target);

            if (buildTargetGroup == BuildTargetGroup.Standalone)
            {
                return (StandaloneBuildSubtarget)args.subtarget == StandaloneBuildSubtarget.Server
                    ? NamedBuildTarget.Server : NamedBuildTarget.Standalone;
            }

            return NamedBuildTarget.FromBuildTargetGroup(buildTargetGroup);
        }

        protected bool GetDevelopment(BuildPostProcessArgs args) =>
            IsBuildOptionSet(args.options, BuildOptions.Development);

        // Development builds create and upload symbols only when Cloud Diagnostics crash reporting is on.
        protected bool GetProcessCrashReportingSymbols(BuildPostProcessArgs args) =>
            GetDevelopment(args) ? CrashReportingSettings.enabled : CrashReportingSettings.canUploadReports;

        protected bool GetInstallingIntoBuildsFolder(BuildPostProcessArgs args) =>
            IsBuildOptionSet(args.options, BuildOptions.InstallInBuildFolder);

        protected bool ShouldAppendBuild(BuildPostProcessArgs args) =>
            IsBuildOptionSet(args.options, BuildOptions.AcceptExternalModificationsToPlayer);

        protected virtual bool GetAllowDebugging(BuildPostProcessArgs args) => (args.report.summary.options & BuildOptions.AllowDebugging) == BuildOptions.AllowDebugging;

    }

    internal class DefaultBuildProperties : BuildProperties
    {
        public override DeploymentTargetRequirements GetTargetRequirements() { return null; }
    }
}
