// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using NiceIO;
using Unity.AsmDefToCSProj;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEditor.Compilation;
using UnityEditor.Modules;
using UnityEditor.MSBuild;
using UnityEditor.Utils;
using UnityEditorInternal;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor.Scripting.ScriptCompilation.MsBuild;

class UnityEditorMSBuildPropsTargetsGeneration
{
    // Session-scoped cache for PrecompiledAssemblyProvider results to avoid repeated queries
    [NoAutoStaticsCleanup] // session-scoped cache of plugin/module paths (string data only), safe to persist across reload
    private static PrecompiledAssemblyProviderCache s_assemblyProviderCache;
    [NoAutoStaticsCleanup] // value-type cache key paired with s_assemblyProviderCache, safe to persist across reload
    private static BuildTarget s_cachedBuildTarget;
    [NoAutoStaticsCleanup] // value-type cache key paired with s_assemblyProviderCache, safe to persist across reload
    private static ScriptingImplementation s_cachedScriptingBackend;
    [NoAutoStaticsCleanup] // lock object, safe to persist across reload
    private static readonly object s_cacheLock = new object();

    private class PrecompiledAssemblyProviderCache
    {
        public List<string> EditorPluginPaths { get; set; }
        public List<string> PlayerPluginPaths { get; set; }
        public HashSet<string> TestOnlyPlayerPluginPaths { get; set; }
        public HashSet<string> AllPlugins { get; set; }
        public string[] EditorModulePaths { get; set; }
        public string[] EditorOnlyModulePaths { get; set; }
        public string[] PlayerModulePaths { get; set; }
        public string[] DisabledModulePaths { get; set; }
    }

    private static PrecompiledAssemblyProviderCache GetOrCreateCache(BuildTarget buildTarget)
    {
        // Player module paths resolve to the variation of the active scripting backend
        var scriptingBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.FromActiveSettings(buildTarget));

        lock (s_cacheLock)
        {
            if (s_assemblyProviderCache != null && s_cachedBuildTarget == buildTarget && s_cachedScriptingBackend == scriptingBackend)
            {
                return s_assemblyProviderCache;
            }

            var cache = new PrecompiledAssemblyProviderCache();

            // Cache plugin paths
            cache.EditorPluginPaths = GetPluginsAssemblyPaths(true, buildTarget);
            for (int i = 0; i < cache.EditorPluginPaths.Count; i++)
            {
                cache.EditorPluginPaths[i] = Path.GetFullPath(FileUtil.GetPhysicalPath(cache.EditorPluginPaths[i]));
            }

            cache.PlayerPluginPaths = GetPluginsAssemblyPaths(false, buildTarget);
            for (int i = 0; i < cache.PlayerPluginPaths.Count; i++)
            {
                cache.PlayerPluginPaths[i] = Path.GetFullPath(FileUtil.GetPhysicalPath(cache.PlayerPluginPaths[i]));
            }
            cache.TestOnlyPlayerPluginPaths = GetTestOnlyPlugins(cache.PlayerPluginPaths, buildTarget);

            cache.AllPlugins = new HashSet<string>();
            foreach (var plugin in GetAllPlugins())
            {
                cache.AllPlugins.Add(Path.GetFullPath(FileUtil.GetPhysicalPath(plugin)));
            }

            // Cache module paths
            cache.EditorModulePaths = GetModulesAssemblyPaths(true, buildTarget, out var disabledModulePaths);
            cache.EditorOnlyModulePaths = GetEditorOnlyPrecompiledAssemblyPaths();
            cache.PlayerModulePaths = GetModulesAssemblyPaths(false, buildTarget, out _);
            cache.DisabledModulePaths = disabledModulePaths;

            s_assemblyProviderCache = cache;
            s_cachedBuildTarget = buildTarget;
            s_cachedScriptingBackend = scriptingBackend;
            return cache;
        }
    }

    public static void InvalidateCache()
    {
        lock (s_cacheLock)
        {
            s_assemblyProviderCache = null;
        }
    }

    public static void UpdateGeneratedMSBuildFileIfNeeded(BuildTarget buildTarget, MSBuildCompilationOptions compilationOptions, string[] globalAnalyzers)
    {
        ProjectGenerator.Instance.GenerateEntryPointProjectIfMissing("Main");
        var unityNugetLocalFeed = Path.Combine(EditorApplication.applicationScriptingPath, "MSBuild/sdk-nugets");
        ProjectGenerator.Instance.MaintainGlobalJson(GetUnitySdkVersion(unityNugetLocalFeed), GetDotnetRuntimeVersion(), "global.json");
        ProjectGenerator.Instance.MaintainNugetConfig(unityNugetLocalFeed, "NuGet.config");

        UpdateUnityEditorVersion();
        UpdateDefinesProps(buildTarget, compilationOptions);
        UpdateAutoStaticsCleanupAnalysisDefine();
        UpdateReferencesProps(buildTarget);
        UpdatePluginsProps(buildTarget);
        UpdateSystemSearchPaths(buildTarget);
        UpdateRoslynAnalyzersProps(globalAnalyzers);

        PropsGenerator.Instance.UpdateUnityContentLocation(EditorApplication.applicationScriptingPath, EditorApplication.applicationBuildPipelinePath, MsBuildProjectCacheSettings.effectiveCacheFolder);
        PropsGenerator.Instance.UpdateBuildConfigurationProperties(buildTarget.ToString(), CompilationPipeline.codeOptimization == CodeOptimization.Release, PlayerSettings.UseDeterministicCompilation,
            BeeScriptCompilation.GetCompilerMessagesCulture(), GetNoWarnCodes(buildTarget));
    }

    // Matches EditorCompilation.CreateScriptAssemblySettings; CS1701 and CS1702 are already in the .NET SDK's NoWarn.
    static readonly string[] k_CommonWarningCodes = { "CS0169", "CS0649", "CS0282" };

    internal static string[] GetNoWarnCodes(BuildTarget buildTarget)
    {
        var codes = new List<string>();
        if (PlayerSettings.suppressCommonWarnings)
            codes.AddRange(k_CommonWarningCodes);

        var namedBuildTarget = NamedBuildTarget.FromTargetAndSubtarget(buildTarget, EditorUserBuildSettings.GetActiveSubtargetFor(buildTarget));
        foreach (var argument in PlayerSettings.GetAdditionalCompilerArguments(namedBuildTarget))
            codes.AddRange(ParseNoWarnArgument(argument));

        return codes.ToArray();
    }

    internal static IEnumerable<string> ParseNoWarnArgument(string argument)
    {
        if (string.IsNullOrWhiteSpace(argument))
            yield break;

        var trimmed = argument.Trim();
        if (trimmed.Length < 2 || (trimmed[0] != '/' && trimmed[0] != '-'))
            yield break;

        var colon = trimmed.IndexOf(':');
        if (colon < 0 || !string.Equals(trimmed.Substring(1, colon - 1), "nowarn", StringComparison.OrdinalIgnoreCase))
            yield break;

        foreach (var code in trimmed.Substring(colon + 1).Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmedCode = code.Trim().Trim('"');
            if (trimmedCode.Length == 0)
                continue;

            // csc reads a bare number as a CS diagnostic; MSBuild's NoWarn also covers analyzer IDs, so make it explicit.
            yield return int.TryParse(trimmedCode, out var number) ? "CS" + number.ToString("D4") : trimmedCode;
        }
    }

    private static void UpdateRoslynAnalyzersProps(string[] globalAnalyzers)
    {
        PropsGenerator.Instance.UpdateRoslynAnalyzersProps(globalAnalyzers);
    }

    [NoAutoStaticsCleanup] // built-in analyzer paths resolved from the fixed editor install location, safe to persist across reload
    private static string[] s_builtinAnalyzerPaths;

    // Editor-shipped built-in analyzers/generators live under the editor install, outside the project, so
    // the converter can't discover them; read them from the native registry (cheap, not the asmdef graph)
    // and isolate the editor-shipped ones by their install location. They are fixed for the editor session,
    // so resolve once and cache.
    public static string[] GetBuiltinRoslynAnalyzerPaths()
    {
        if (s_builtinAnalyzerPaths != null)
            return s_builtinAnalyzerPaths;

        // Trailing separator included so the prefix test cannot also match a sibling install folder
        // whose name merely starts with the contents folder's name.
        var contentsPath = Path.GetFullPath(EditorApplication.applicationContentsPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var all = new PrecompiledAssemblyProvider().GetRoslynAnalyzerPaths();
        var builtins = new List<string>();
        foreach (var path in all)
        {
            if (string.IsNullOrEmpty(path))
                continue;
            if (Path.GetFullPath(path).StartsWith(contentsPath, StringComparison.OrdinalIgnoreCase))
                builtins.Add(path);
        }
        return s_builtinAnalyzerPaths = builtins.ToArray();
    }

    /// <summary>
    /// Updates only essential props required for initial graph evaluation.
    /// Defers expensive plugin/reference props generation to restore phase.
    /// </summary>
    public static void UpdateEssentialPropsOnly(BuildTarget buildTarget)
    {
        ProjectGenerator.Instance.GenerateEntryPointProjectIfMissing("Main");
        var unityNugetLocalFeed = Path.Combine(EditorApplication.applicationScriptingPath, "MSBuild/sdk-nugets");
        ProjectGenerator.Instance.MaintainGlobalJson(GetUnitySdkVersion(unityNugetLocalFeed), GetDotnetRuntimeVersion(), "global.json");
        ProjectGenerator.Instance.MaintainNugetConfig(unityNugetLocalFeed, "NuGet.config");

        var optimization = CompilationPipeline.codeOptimization;
        var editorVersion = Application.unityVersion;

        PropsGenerator.Instance.UpdateEssentialPropsOnly(
            EditorApplication.applicationScriptingPath,
            EditorApplication.applicationBuildPipelinePath,
            editorVersion,
            MsBuildProjectCacheSettings.effectiveCacheFolder);
    }

    // Every graph build loads the entry point, and tools that clean *.csproj from the project root delete it too.
    public static void EnsureEntryPointProject()
    {
        ProjectGenerator.Instance.GenerateEntryPointProjectIfMissing("Main");
    }

    public static void UpdateProjectCacheLocation()
    {
        PropsGenerator.Instance.UpdateUnityContentLocation(
            EditorApplication.applicationScriptingPath,
            EditorApplication.applicationBuildPipelinePath,
            MsBuildProjectCacheSettings.effectiveCacheFolder);
    }

    /// <summary>
    /// Updates deferrable props (defines, references, plugins, search paths) in parallel.
    /// Uses cached PrecompiledAssemblyProvider results to avoid repeated queries.
    /// </summary>
    public static void UpdateDeferrablePropsInParallel(BuildTarget buildTarget, MSBuildCompilationOptions compilationOptions, string[] globalAnalyzers, string[] defineConstraintSymbols, bool buildingForEditor, string[] extraPlayerScriptingDefines = null)
    {
        var cache = GetOrCreateCache(buildTarget);

        // Get defines
        var subtarget = EditorUserBuildSettings.GetActiveSubtargetFor(buildTarget);
        var scriptCompilationOptions = MapMSBuildCompilationOptions(compilationOptions);

        var editorScriptCompilationOptions =
            scriptCompilationOptions | EditorScriptCompilationOptions.BuildingForEditor;
        var editorApiCompatibility =
            PlayerSettings.EditorAssemblyCompatibilityToApiCompatibility(PlayerSettings
                .GetEditorAssembliesCompatibilityLevel());
        var editorExtensionDefines = GetCompilationExtensionDefines(buildTarget, true);
        var editorOnlyCompatibleDefines = AppendExtraDefines(AppendCSharpVersionDefines(InternalEditorUtility.GetCompilationDefines(
            editorScriptCompilationOptions, buildTarget, subtarget, editorApiCompatibility)), editorExtensionDefines);
        var playerApiCompatibility = GetPlayerApiCompatibility(buildTarget, subtarget);
        var editorRuntimeCompatibleDefines = AppendExtraDefines(AppendCSharpVersionDefines(InternalEditorUtility.GetCompilationDefines(
            editorScriptCompilationOptions, buildTarget, subtarget, playerApiCompatibility)), editorExtensionDefines);

        // An editor build's options are not a player build's, so its player defines would differ and churn the file.
        var playerAssembliesDefines = buildingForEditor
            ? null
            : AppendExtraDefines(
                AppendExtraDefines(
                    AppendCSharpVersionDefines(InternalEditorUtility.GetCompilationDefines(scriptCompilationOptions, buildTarget, subtarget, playerApiCompatibility)),
                    GetCompilationExtensionDefines(buildTarget, false)),
                extraPlayerScriptingDefines);
        var playerCompilationExtensionReferences = buildingForEditor ? null : GetCompilationExtensionReferences(buildTarget);

        // Before the deferrable props, which include the restore inputs that a framework change has to rewrite too.
        UpdateTargetFrameworkProps(editorApiCompatibility, playerApiCompatibility);

        // Get search paths
        var searchPaths = BuildPlayerDataGenerator.GetStaticSearchPaths(buildTarget);

        UpdateAutoStaticsCleanupAnalysisDefine();

        // `globalAnalyzers` was already resolved by the converter during SetAllScripts; nothing to do here.
        PropsGenerator.Instance.UpdateDeferrablePropsInParallel(
            editorOnlyCompatibleDefines,
            editorRuntimeCompatibleDefines,
            playerAssembliesDefines,
            defineConstraintSymbols,
            cache.EditorModulePaths,
            cache.PlayerModulePaths,
            cache.EditorOnlyModulePaths,
            cache.EditorPluginPaths,
            cache.PlayerPluginPaths,
            cache.AllPlugins,
            cache.TestOnlyPlayerPluginPaths,
            searchPaths,
            globalAnalyzers,
            buildTarget.ToString(),
            CompilationPipeline.codeOptimization == CodeOptimization.Release,
            PlayerSettings.UseDeterministicCompilation,
            BeeScriptCompilation.GetCompilerMessagesCulture(),
            GetNoWarnCodes(buildTarget),
            cache.DisabledModulePaths,
            playerCompilationExtensionReferences);
    }

    private static string GetCurrentDotNETRuntimeId()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            switch (RuntimeInformation.ProcessArchitecture)
            {
                case Architecture.Arm64:
                    return "win-arm64";
                case Architecture.X64:
                    return "win-x64";
                default:
                    throw new NotSupportedException($"Unsupported architecture {RuntimeInformation.ProcessArchitecture} on Windows");
            }
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            return "linux-x64";
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            switch (RuntimeInformation.ProcessArchitecture)
            {
                case Architecture.Arm64:
                    return "osx-arm64";
                case Architecture.X64:
                    return "osx-x64";
                default:
                    throw new NotSupportedException($"Unsupported architecture {RuntimeInformation.ProcessArchitecture} on macOS");
            }
        }

        throw new NotSupportedException($"Unsupported OS platform {RuntimeInformation.OSDescription}");
    }

    [NoAutoStaticsCleanup] // cached Unity SDK version string (fixed per install), safe to persist across reload
    private static string s_cachedUnitySdkVersion;

    // Reads the version from Unity.Sdk.<version>.nupkg so global.json tracks CI's bumped value
    // (in sdk/UnitySdksCommon.props) instead of a hardcoded literal. When multiple versions are
    // present (e.g. a dev iterating on the SDK accumulates older .nupkgs alongside the current
    // one), picks the highest version by numeric comparison. Prior to that fix this returned
    // whichever file the OS enumerated first, which was typically the oldest alphabetically
    // (1.0.70 winning over 1.0.81) and silently kept dev machines pinned to a stale SDK.
    private static string GetUnitySdkVersion(string sdkNugetsPath)
    {
        if (s_cachedUnitySdkVersion != null)
            return s_cachedUnitySdkVersion;

        const string prefix = "Unity.Sdk.";
        const string suffix = ".nupkg";

        if (!Directory.Exists(sdkNugetsPath))
            throw new DirectoryNotFoundException($"Unity SDK nuget feed not found at {sdkNugetsPath}");

        string bestCandidate = null;
        Version bestVersion = null;
        foreach (var file in Directory.EnumerateFiles(sdkNugetsPath, $"{prefix}*{suffix}"))
        {
            var name = Path.GetFileName(file);
            if (name.EndsWith(".symbols.nupkg", StringComparison.OrdinalIgnoreCase))
                continue;

            var candidate = name.Substring(prefix.Length, name.Length - prefix.Length - suffix.Length);
            if (candidate.Length == 0 || !char.IsDigit(candidate[0]))
                continue;

            if (!Version.TryParse(candidate, out var parsed))
                continue;

            if (bestVersion == null || parsed > bestVersion)
            {
                bestVersion = parsed;
                bestCandidate = candidate;
            }
        }

        if (bestCandidate == null)
            throw new FileNotFoundException($"No {prefix}*{suffix} package found in {sdkNugetsPath}");

        s_cachedUnitySdkVersion = bestCandidate;
        return bestCandidate;
    }

    [NoAutoStaticsCleanup] // cached .NET SDK version string (fixed per install), safe to persist across reload
    private static string s_cachedDotnetRuntimeVersion;

    // The .NET SDK version written to the generated global.json (sdk.version) must match the .NET SDK
    // Unity ships. Read it from the SDK's authoritative ".version" metadata (the version is on the
    // second line) rather than trusting the folder name, so a .NET upgrade (8 -> 10 -> ...) needs no
    // change here. We return the full version (e.g. "10.0.102"), preserving minor/patch, and pick the
    // highest if more than one SDK is present.
    private static string GetDotnetRuntimeVersion()
    {
        if (s_cachedDotnetRuntimeVersion != null)
            return s_cachedDotnetRuntimeVersion;

        var sdkRoot = Path.Combine(EditorApplication.applicationScriptingPath, "DotNetSdk", "sdk");
        if (!Directory.Exists(sdkRoot))
            throw new DirectoryNotFoundException($"Bundled dotnet SDK not found at {sdkRoot}");

        string bestVersion = null;
        Version bestParsed = null;
        foreach (var dir in Directory.EnumerateDirectories(sdkRoot))
        {
            // Each SDK folder ships a ".version" file whose second line is the SDK version, e.g.
            //   <commit hash>
            //   8.0.318
            //   <rid>
            var versionFile = Path.Combine(dir, ".version");
            if (!File.Exists(versionFile))
                continue;
            var lines = File.ReadAllLines(versionFile);
            if (lines.Length < 2)
                continue;
            var version = lines[1].Trim();
            if (version.Length == 0)
                continue;
            // Strip any "-preview.x" suffix for comparison, but return the full version string.
            var numeric = version;
            var dash = numeric.IndexOf('-');
            if (dash >= 0)
                numeric = numeric.Substring(0, dash);
            if (!Version.TryParse(numeric, out var parsed))
                continue;
            if (bestParsed == null || parsed > bestParsed)
            {
                bestParsed = parsed;
                bestVersion = version;
            }
        }

        if (bestVersion == null)
            throw new FileNotFoundException($"No SDK with a valid .version file found under {sdkRoot}");

        return s_cachedDotnetRuntimeVersion = bestVersion;
    }

    public static void UpdateInstallPathFile()
    {
        Directory.CreateDirectory(Path.Combine("Library", "MSBuild"));

        //This is used by the host to find certain important files thats part of the unity install
        File.WriteAllText(Path.Combine("Library", "MSBuild", "unitylocation.txt"), EditorApplication.applicationContentsPath);
    }

    // Must match the UnityScriptUpdaterConfigFile default in Unity.Sdk's Sdk.targets.
    private static readonly NPath k_ScriptUpdaterConfigPath = new NPath("Library/MSBuild/ScriptUpdater/unity.scriptupdater.json");

    private const string k_WrittenScriptUpdaterConfigHashKey = "MsBuild.WrittenScriptUpdaterConfigHash";
    private const string k_WrittenScriptUpdaterConfigTimestampKey = "MsBuild.WrittenScriptUpdaterConfigTimestamp";

    // Mirrors ScriptUpdaterConfig in Unity.MSBuildScriptUpdater.
    [Serializable]
    class ScriptUpdaterConfig
    {
        public string dotnetPath;
        public string scriptUpdaterDll;
        public string editorContentsPath;
        public string projectRoot;
        public string configurationSourcesFilter;
        public string[] attemptedAssemblies;
    }

    // Shared by every project in the build; Unity.Sdk passes this path to the script updater Csc task.
    // Same program and arguments as UnityScriptUpdater uses in the Bee pipeline.
    public static void UpdateScriptUpdaterConfig(string configurationSourcesFilter, IEnumerable<string> attemptedAssemblies)
    {
        var config = JsonUtility.ToJson(new ScriptUpdaterConfig
        {
            dotnetPath = NetCoreProgram.GetDotNetMuxerPath(),
            scriptUpdaterDll = Path.GetFullPath(Path.Combine(EditorApplication.applicationBuildPipelinePath, "Compilation", "ApiUpdater", "ScriptUpdater.dll")),
            editorContentsPath = EditorApplication.applicationContentsPath,
            projectRoot = Path.GetFullPath(Directory.GetCurrentDirectory()),
            configurationSourcesFilter = configurationSourcesFilter,
            attemptedAssemblies = [ ..attemptedAssemblies ],
        }, prettyPrint: true);

        if (GetScriptUpdaterConfigTimestamp() == SessionState.GetString(k_WrittenScriptUpdaterConfigTimestampKey, null))
            return;

        var hash = Hash128.Compute(config).ToString();
        if (hash == SessionState.GetString(k_WrittenScriptUpdaterConfigHashKey, null))
            return;

        k_ScriptUpdaterConfigPath.WriteAllText(config);
        SessionState.SetString(k_WrittenScriptUpdaterConfigHashKey, hash);
        SessionState.SetString(k_WrittenScriptUpdaterConfigTimestampKey, GetScriptUpdaterConfigTimestamp());
    }

    private static string GetScriptUpdaterConfigTimestamp() => k_ScriptUpdaterConfigPath.GetLastWriteTimeUtc().Ticks.ToString();

    private static void UpdateReferencesProps(BuildTarget buildTarget)
    {
        var editorBuildReferences = GetModulesAssemblyPaths(true, buildTarget, out var disabledModulePaths);
        var playerBuildReferences = GetModulesAssemblyPaths(false, buildTarget, out _);
        PropsGenerator.Instance.UpdateReferencesProps(editorBuildReferences, playerBuildReferences, disabledModulePaths, GetEditorOnlyPrecompiledAssemblyPaths());
    }

    private static void UpdatePluginsProps(BuildTarget buildTarget)
    {
        var editorBuildReferences = GetPluginsAssemblyPaths(true, buildTarget);
        for (int i = 0; i < editorBuildReferences.Count; i++)
        {
            editorBuildReferences[i] = Path.GetFullPath(FileUtil.GetPhysicalPath(editorBuildReferences[i]));
        }

        var playerBuildReferences = GetPluginsAssemblyPaths(false, buildTarget);
        for (int i = 0; i < playerBuildReferences.Count; i++)
        {
            playerBuildReferences[i] = Path.GetFullPath(FileUtil.GetPhysicalPath(playerBuildReferences[i]));
        }

        var allPlugins = new HashSet<string>();
        foreach (var plugin in GetAllPlugins())
        {
            allPlugins.Add(Path.GetFullPath(FileUtil.GetPhysicalPath(plugin)));
        }

        PropsGenerator.Instance.UpdatePluginsProps(editorBuildReferences, playerBuildReferences, allPlugins, GetTestOnlyPlugins(playerBuildReferences, buildTarget));
    }

    // nunit.framework, and the plugins whose define constraints only hold when the build includes test assemblies
    private static HashSet<string> GetTestOnlyPlugins(List<string> playerPluginPaths, BuildTarget buildTarget)
    {
        var pluginsWithoutTests = new HashSet<string>();
        foreach (var plugin in GetPluginsAssemblyPaths(false, buildTarget, includeTestAssemblies: false))
        {
            pluginsWithoutTests.Add(Path.GetFullPath(FileUtil.GetPhysicalPath(plugin)));
        }

        var testOnlyPlugins = new HashSet<string>();

        // Like TestBuildAssemblyFilter, which keeps nunit in players when the setting is on
        if (PlayerSettings.playModeTestRunnerEnabled)
            return testOnlyPlugins;

        foreach (var plugin in playerPluginPaths)
        {
            if (string.Equals(Path.GetFileName(plugin), TestRunnerHelpers.NunitAssemblyName, StringComparison.OrdinalIgnoreCase) ||
                !pluginsWithoutTests.Contains(plugin))
            {
                testOnlyPlugins.Add(plugin);
            }
        }
        return testOnlyPlugins;
    }

    private static void UpdateSystemSearchPaths(BuildTarget buildTarget)
    {
        var searchPaths = BuildPlayerDataGenerator.GetStaticSearchPaths(buildTarget);
        PropsGenerator.Instance.UpdateSearchPaths(searchPaths);
    }

    private static void UpdateUnityEditorVersion()
    {
        var editorVersion = Application.unityVersion;
        PropsGenerator.Instance.UpdateVersionProps(editorVersion);
    }

    private static PrecompiledAssembly[] GetPrecompiledAssemblies(bool isEditor, BuildTarget buildTarget, bool includeTestAssemblies = true)
    {
        var editorOptions = EditorScriptCompilationOptions.BuildingForEditor | EditorScriptCompilationOptions.BuildingWithAsserts | EditorScriptCompilationOptions.BuildingWithInstrumentation;
        var options = isEditor ? editorOptions : EditorScriptCompilationOptions.BuildingEmpty;
        if (includeTestAssemblies)
            options |= EditorScriptCompilationOptions.BuildingIncludingTestAssemblies;
        return new PrecompiledAssemblyProvider().GetPrecompiledAssemblies(options, buildTarget, Array.Empty<string>());
    }

    internal static string[] GetPrecompiledAssemblyFileNames(BuildTarget buildTarget)
    {
        var fileNames = new HashSet<string>();
        foreach (var isEditor in new[] { true, false })
        {
            foreach (var assembly in GetPrecompiledAssemblies(isEditor, buildTarget))
            {
                fileNames.Add(Path.GetFileName(assembly.Path));
            }
        }

        var result = new string[fileNames.Count];
        fileNames.CopyTo(result);
        return result;
    }

    private static List<string> GetPluginsAssemblyPaths(bool isEditor, BuildTarget buildTarget, bool includeTestAssemblies = true)
    {
        var assemblies = GetPrecompiledAssemblies(isEditor, buildTarget, includeTestAssemblies);

        var pluginPaths = new List<string>();
        foreach (var assembly in assemblies)
        {
            if ((assembly.Flags & AssemblyFlags.UserAssembly) == AssemblyFlags.UserAssembly)
            {
                pluginPaths.Add(assembly.Path);
            }
        }

        return pluginPaths;
    }

    private static List<string> GetAllPlugins()
    {
        var precompiledAssemblyProvider = new PrecompiledAssemblyProvider();

        var plugins = precompiledAssemblyProvider.GetAllPrecompiledAssemblies();

        var pluginPaths = new List<string>();
        foreach (var assembly in plugins)
        {
            if ((assembly.Flags & AssemblyFlags.UserAssembly) != AssemblyFlags.UserAssembly)
            {
                continue;
            }

            pluginPaths.Add(assembly.Path);
        }

        return pluginPaths;
    }

    private static void UpdateDefinesProps(BuildTarget buildTarget, MSBuildCompilationOptions compilationOptions)
    {
        var subtarget = EditorUserBuildSettings.GetActiveSubtargetFor(buildTarget);
        var scriptCompilationOptions = MapMSBuildCompilationOptions(compilationOptions);

        var editorScriptCompilationOptions =
            scriptCompilationOptions | EditorScriptCompilationOptions.BuildingForEditor | EditorScriptCompilationOptions.BuildingWithAsserts | EditorScriptCompilationOptions.BuildingWithInstrumentation;
        var editorApiCompatibility =
            PlayerSettings.EditorAssemblyCompatibilityToApiCompatibility(PlayerSettings
                .GetEditorAssembliesCompatibilityLevel());
        var editorExtensionDefines = GetCompilationExtensionDefines(buildTarget, true);
        var editorOnlyCompatibleDefines = AppendExtraDefines(AppendCSharpVersionDefines(InternalEditorUtility.GetCompilationDefines(
            editorScriptCompilationOptions, buildTarget, subtarget, editorApiCompatibility)), editorExtensionDefines);

        var playerApiCompatibility = GetPlayerApiCompatibility(buildTarget, subtarget);
        var editorRuntimeCompatibleDefines = AppendExtraDefines(AppendCSharpVersionDefines(InternalEditorUtility.GetCompilationDefines(
            editorScriptCompilationOptions, buildTarget, subtarget, playerApiCompatibility)), editorExtensionDefines);
        var playerAssembliesDefines = AppendExtraDefines(AppendCSharpVersionDefines(InternalEditorUtility.GetCompilationDefines(
            scriptCompilationOptions, buildTarget, subtarget, playerApiCompatibility)), GetCompilationExtensionDefines(buildTarget, false));
        PropsGenerator.Instance.UpdateDefinesProps(editorOnlyCompatibleDefines, playerAssembliesDefines);
        PropsGenerator.Instance.UpdateEditorRuntimeApiDefines(editorOnlyCompatibleDefines, editorRuntimeCompatibleDefines);
        UpdateTargetFrameworkProps(editorApiCompatibility, playerApiCompatibility);
    }

    // Mirrors BeeScriptCompilation and MonoLibraryHelpers.GetDefaultLanguageVersion: the .NET level compiles against
    // net10.0 with the latest C#, the .NET Standard levels against netstandard2.1 with C# 9.
    private static void UpdateTargetFrameworkProps(ApiCompatibilityLevel editorApiCompatibility, ApiCompatibilityLevel playerApiCompatibility)
    {
        PropsGenerator.Instance.UpdateTargetFrameworkProps(
            GetTargetFramework(editorApiCompatibility),
            MonoLibraryHelpers.GetDefaultLanguageVersion(editorApiCompatibility),
            GetTargetFramework(playerApiCompatibility),
            MonoLibraryHelpers.GetDefaultLanguageVersion(playerApiCompatibility));
    }

    private static string GetTargetFramework(ApiCompatibilityLevel apiCompatibilityLevel)
    {
#pragma warning disable CS0618
        return apiCompatibilityLevel == ApiCompatibilityLevel.NET ? NetCoreReferenceFinder.TargetFramework : "netstandard2.1";
#pragma warning restore CS0618
    }
    private static void UpdateAutoStaticsCleanupAnalysisDefine()
    {
        var excluded = new List<string>(CustomScriptAssembly.k_AutoStaticsCleanupExcludedPackages);
        if (EditorSettings.IsDomainReloadDisabled)
            excluded.AddRange(GetImmutablePackageRoots());
        PropsGenerator.Instance.UpdateAutoStaticsCleanupAnalysisDefine(EditorSettings.IsDomainReloadDisabled, excluded.ToArray());
    }

    // Like CustomScriptAssembly.AssemblyFlags; a source build resolves built-in packages outside Library/PackageCache
    private static List<string> GetImmutablePackageRoots()
    {
        var roots = new List<string>();
        foreach (var package in PackageManager.PackageInfo.GetAllRegisteredPackages())
        {
            if (string.IsNullOrEmpty(package.resolvedPath) || string.IsNullOrEmpty(package.assetPath))
                continue;
            if (!AssetDatabase.TryGetAssetFolderInfo(package.assetPath, out _, out var immutable) || !immutable)
                continue;
            roots.Add(package.resolvedPath.Replace('\\', '/').TrimEnd('/') + "/");
        }
        roots.Sort(StringComparer.Ordinal);
        return roots;
    }

    // Mirrors EditorCompilation.GetCompilationExtensionDefines; InternalEditorUtility.GetCompilationDefines lacks these.
    private static string[] GetCompilationExtensionDefines(BuildTarget buildTarget, bool buildingForEditor)
    {
        var compilationExtension = CreateCompilationExtension(buildTarget);
        if (compilationExtension == null)
            return Array.Empty<string>();

        return buildingForEditor
            ? compilationExtension.GetAdditionalEditorDefines()
            : compilationExtension.GetAdditionalDefines();
    }

    // Mirrors PlatformSupportModuleHelpers.AddAdditionalPlatformSupportData, which the legacy pipeline applies to player assemblies only.
    private static string[] GetCompilationExtensionReferences(BuildTarget buildTarget)
    {
        var compilationExtension = CreateCompilationExtension(buildTarget);
        if (compilationExtension == null)
            return Array.Empty<string>();

        // References are emitted by file name
        var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var references = new List<string>();
        AddUniqueReferences(compilationExtension.GetAdditionalAssemblyReferences(), fileNames, references);
        AddUniqueReferences(compilationExtension.GetWindowsMetadataReferences(), fileNames, references);
        return references.ToArray();
    }

    private static void AddUniqueReferences(string[] candidates, HashSet<string> fileNames, List<string> references)
    {
        if (candidates == null)
            return;

        foreach (var reference in candidates)
        {
            if (!string.IsNullOrEmpty(reference) && fileNames.Add(Path.GetFileName(reference)))
                references.Add(reference);
        }
    }

    private static ICompilationExtension CreateCompilationExtension(BuildTarget buildTarget)
        => SDKPlatformCompilationUtil.CreateActiveCompilationExtension(
            ModuleManager.FindPlatformSupportModule(ModuleManager.GetTargetStringFromBuildTarget(buildTarget)));

    // Mirrors EditorCompilation.CreateScriptAssemblySettings: assemblies that are not editor-only use the player's level.
    private static ApiCompatibilityLevel GetPlayerApiCompatibility(BuildTarget buildTarget, int subtarget)
        => PlayerSettings.GetApiCompatibilityLevel(NamedBuildTarget.FromTargetAndSubtarget(buildTarget, subtarget));

    // Mirrors EditorBuildRules.GetScriptAssemblies, which appends the C# language-version
    // defines to every assembly. The legacy pipeline adds these per-assembly; MSBU emits them
    // into the shared DefineConstants props so all generated projects compile with them.
    private static string[] AppendExtraDefines(string[] defines, string[] extraDefines)
    {
        if (extraDefines == null || extraDefines.Length == 0)
            return defines;

        var result = new List<string>(defines);
        foreach (var define in extraDefines)
        {
            if (!string.IsNullOrEmpty(define) && !result.Contains(define))
                result.Add(define);
        }
        return result.ToArray();
    }

    private static string[] AppendCSharpVersionDefines(string[] defines)
    {
        var versionDefines = EditorBuildRules.s_CSharpVersionDefines;
        var result = new string[defines.Length + versionDefines.Length];
        Array.Copy(defines, result, defines.Length);
        Array.Copy(versionDefines, 0, result, defines.Length, versionDefines.Length);
        return result;
    }

    private static EditorScriptCompilationOptions MapMSBuildCompilationOptions(
        MSBuildCompilationOptions compilationOptions)
    {
        EditorScriptCompilationOptions editorScriptCompilationOptions = EditorScriptCompilationOptions.BuildingEmpty;

        if ((compilationOptions & MSBuildCompilationOptions.BuildingForIl2Cpp) == MSBuildCompilationOptions.BuildingForIl2Cpp)
        {
            editorScriptCompilationOptions |= EditorScriptCompilationOptions.BuildingForIl2Cpp;
        }
        if ((compilationOptions & MSBuildCompilationOptions.BuildingWithAsserts) == MSBuildCompilationOptions.BuildingWithAsserts)
        {
            editorScriptCompilationOptions |= EditorScriptCompilationOptions.BuildingWithAsserts;
        }
        if ((compilationOptions & MSBuildCompilationOptions.BuildingWithInstrumentation) == MSBuildCompilationOptions.BuildingWithInstrumentation)
        {
            editorScriptCompilationOptions |= EditorScriptCompilationOptions.BuildingWithInstrumentation;
        }
        if ((compilationOptions & MSBuildCompilationOptions.BuildingWithDebug) == MSBuildCompilationOptions.BuildingWithDebug)
        {
            editorScriptCompilationOptions |= EditorScriptCompilationOptions.BuildingWithoutOptimization;
        }

        return editorScriptCompilationOptions;
    }

    // Like EditorBuildRules.GetUnityReferences, only editor-only assemblies reference modules of disabled built-in packages
    private static string[] GetModulesAssemblyPaths(bool isEditor, BuildTarget buildTarget, out string[] disabledModulePaths)
    {
        var precompiledAssemblyProvider = new PrecompiledAssemblyProvider();
        var modulePaths = new List<string>();
        var disabledModules = new List<string>();
        foreach (var assembly in precompiledAssemblyProvider.GetUnityAssemblies(isEditor, buildTarget))
        {
            if (string.IsNullOrEmpty(assembly.Path))
                continue;

            if ((assembly.Flags & AssemblyFlags.ExcludedForRuntimeCode) == AssemblyFlags.ExcludedForRuntimeCode)
            {
                if (isEditor)
                    disabledModules.Add(assembly.Path);
                continue;
            }

            // For editor builds, include every Unity assembly (modules plus the base
            // UnityEngine.dll / UnityEditor.dll). The base UnityEditor.dll is required
            // for editor packages that use types like UnityEditor.Editor or types in
            // UnityEditor.Web (e.g. com.unity.analytics' editor scripts) — these are
            // type-forwarded from UnityEditor.dll, so the C# compiler emits CS0012 if
            // the forwarder assembly isn't referenced even when the forwardee module
            // is. Player builds keep the legacy module-only filter to avoid pulling
            // editor-only assemblies into player compilation. See MSBU-698.
            if (isEditor || (assembly.Flags & AssemblyFlags.UnityModule) == AssemblyFlags.UnityModule)
            {
                modulePaths.Add(assembly.Path);
            }
        }

        // EditorModules are also in the PrecompiledAssemblies list, so lest fetch them.
        // It only contains Editor platform extensions
        if (isEditor)
        {
            foreach (var assembly in precompiledAssemblyProvider.GetAllPrecompiledAssemblies())
            {
                if ((assembly.Flags & AssemblyFlags.UserAssembly) != AssemblyFlags.UserAssembly && !string.IsNullOrEmpty(assembly.Path) &&
                    !disabledModules.Contains(assembly.Path))
                {
                    modulePaths.Add(assembly.Path);
                }
            }

            AddPlatformModuleReferencesForUserScripts(modulePaths);
        }

        disabledModulePaths = disabledModules.ToArray();
        return modulePaths.ToArray();
    }

    // UnityEditor.Graphs and the editor platform extensions, which GetModulesAssemblyPaths adds for editor builds
    private static string[] GetEditorOnlyPrecompiledAssemblyPaths()
    {
        var paths = new List<string>();
        foreach (var assembly in new PrecompiledAssemblyProvider().GetAllPrecompiledAssemblies())
        {
            if ((assembly.Flags & AssemblyFlags.UserAssembly) != AssemblyFlags.UserAssembly &&
                (assembly.Flags & AssemblyFlags.EditorOnly) == AssemblyFlags.EditorOnly &&
                !string.IsNullOrEmpty(assembly.Path))
            {
                paths.Add(assembly.Path);
            }
        }
        return paths.ToArray();
    }

    // Platform modules register these as internal precompiled assemblies, which GetAllPrecompiledAssemblies
    // skips, so fetch them the same way the legacy pipeline does (EditorBuildRules.EditorAssemblyReferences).
    private static void AddPlatformModuleReferencesForUserScripts(List<string> modulePaths)
    {
        // References are emitted by file name, and several platforms ship the same assembly (e.g. Xcode API)
        var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in modulePaths)
        {
            fileNames.Add(Path.GetFileName(path));
        }

        foreach (var path in ModuleUtils.GetAdditionalReferencesForUserScripts())
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                continue;

            if (fileNames.Add(Path.GetFileName(path)))
                modulePaths.Add(path);
        }
    }

}
