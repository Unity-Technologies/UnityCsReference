// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Collections;
using Unity.ProjectAuditor.Editor.CodeAnalysis;
using Unity.ProjectAuditor.Editor.Core;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditorInternal;
using UnityEngine;

namespace Unity.ProjectAuditor.Editor.AssemblyUtils
{
    struct CompilerMessage
    {
        /// <summary>
        ///   <para>Message code.</para>
        /// </summary>
        public string Code;
        /// <summary>
        ///   <para>Message type.</para>
        /// </summary>
        public CompilerMessageType Type;
        /// <summary>
        ///   <para>Message body.</para>
        /// </summary>
        public string Message;
        /// <summary>
        ///   <para>File for the message.</para>
        /// </summary>
        public string File;
        /// <summary>
        ///   <para>File line for the message.</para>
        /// </summary>
        public int Line;
    }

    enum CompilationStatus
    {
        NotStarted,
        IsCompiling,
        Compiled,
        MissingDependency
    }

    class AssemblyCompilation : IDisposable
    {
        Dictionary<string, AssemblyCompilationTask> m_AssemblyCompilationTasks;
        string m_OutputFolder = string.Empty;

        public string[] AssemblyNames;
        public CodeOptimization CodeOptimization = CodeOptimization.Release;
        [Obsolete("Please use CodeAnalysisFlags instead", true)]
        public CompilationMode CompilationMode = CompilationMode.Player;
        public CodeAnalysisFlags CodeAnalysisFlags = CodeAnalysisFlagsExtensions.Default;
        internal OwnerFlags OwnerFlags = OwnerFlags.User;
        public BuildTarget Platform = EditorUserBuildSettings.activeBuildTarget;
        public string[] RoslynAnalyzers;

        public Action<AssemblyCompilationResult> OnAssemblyCompilationFinished;

        readonly HashSet<string> m_ResponseFileReferenceDirectories = new HashSet<string>();
        public IReadOnlyCollection<string> ResponseFileReferenceDirectories => m_ResponseFileReferenceDirectories;

        readonly HashSet<string> m_NetReferenceDirectories = new HashSet<string>();
        public IReadOnlyCollection<string> NetReferenceDirectories => m_NetReferenceDirectories;

        public void Dispose()
        {
            if (!string.IsNullOrEmpty(m_OutputFolder) && Directory.Exists(m_OutputFolder))
            {
                #pragma warning disable UAC2001 // Avoid Linq
                foreach (var task in m_AssemblyCompilationTasks.Select(pair => pair.Value).Where(u => u.IsCompletedSuccessfully))
#pragma warning restore UAC2001
                {
                    File.Delete(task.AssemblyPath);
                    File.Delete(Path.ChangeExtension(task.AssemblyPath, ".pdb"));
                }

                m_AssemblyCompilationTasks.Clear();

                // We can't delete the folder because of the CompilationLog.txt created by the AssemblyBuilder compilationTask
                //Directory.Delete(m_OutputFolder, true);
            }
            m_OutputFolder = string.Empty;
        }

        public void Compile(out List<AssemblyInfo> compiledEditorAssemblyPaths, out List<AssemblyInfo> compiledPlayerAssemblyPaths, IProgress progress = null)
        {
            var editorAssemblyPaths = new List<AssemblyInfo>();
            var playerAssemblyPaths = new List<AssemblyInfo>();

            IEnumerator enumerator = Compile((editorPaths, playerPaths) => { editorAssemblyPaths = editorPaths; playerAssemblyPaths = playerPaths; }, progress);
            AnalysisCoroutine.ExecuteSynchronously(enumerator, this);

            compiledEditorAssemblyPaths = editorAssemblyPaths;
            compiledPlayerAssemblyPaths = playerAssemblyPaths;
        }

        internal IEnumerator Compile(Action<List<AssemblyInfo>, List<AssemblyInfo>> onComplete, IProgress progress)
        {
            GetAssemblies(out var editorAssemblies, out var playerAssemblies);

            if (AssemblyNames != null)
            {
                editorAssemblies = CollectAssemblyDependencies(editorAssemblies);
                playerAssemblies = CollectAssemblyDependencies(playerAssemblies);
            }

            // Editor assemblies are read directly from their already-compiled outputPath rather than
            // rebuilt through PrepareAssemblyBuilders, so their csc.rsp references need parsing here instead
            foreach (var assembly in editorAssemblies)
                AddResponseFileReferenceDirectories(ParseResponseFiles(assembly));

            AddNetReferenceDirectories(editorAssemblies);
            AddNetReferenceDirectories(playerAssemblies);

            IEnumerable<string> compiledPlayerPaths = null;
            yield return CompilePlayerAssemblies(playerAssemblies, (paths) => compiledPlayerPaths = paths, progress);

#pragma warning disable UAC2001 // Avoid Linq
            var editorPaths = editorAssemblies.Select(a => AssemblyInfoProvider.GetAssemblyInfoFromAssemblyPath(a.outputPath, true)).Distinct().ToList();
            var playerPaths = compiledPlayerPaths.Select(p => AssemblyInfoProvider.GetAssemblyInfoFromAssemblyPath(p, false)).Distinct().ToList();
#pragma warning restore UAC2001

            // If only auditing Unity code, remove all User assemblies (can't do this the other way around because User code depends on Unity code)
            if ((OwnerFlags & OwnerFlags.All) == OwnerFlags.Unity)
            {
#pragma warning disable UAC2001 // Avoid Linq
                editorPaths = editorPaths.Where(p => p.IsUnityOwned).ToList();
                playerPaths = playerPaths.Where(p => p.IsUnityOwned).ToList();
#pragma warning restore UAC2001
            }

            // Remove any duplicates
            if (editorPaths.Count > 0 && playerPaths.Count > 0)
#pragma warning disable UAC2001 // Avoid Linq
                editorPaths = editorPaths.Where(e => !playerPaths.Exists(p => p.Name == e.Name)).ToList();
#pragma warning restore UAC2001

            // Add Unity assemblies
            if ((OwnerFlags & OwnerFlags.Unity) != 0)
                FindUnityModuleDLLs(editorPaths, playerPaths);

            onComplete.Invoke(editorPaths, playerPaths);
        }

        private void FindUnityModuleDLLs(List<AssemblyInfo> editorPaths, List<AssemblyInfo> playerPaths)
        {
            string rootModuleDirectory = Path.GetDirectoryName(InternalEditorUtility.GetEditorAssemblyPath());
            string modulePath = Path.Combine(rootModuleDirectory, "UnityEngine");

            if (!Directory.Exists(rootModuleDirectory))
            {
                Debug.LogError($"Unity Module root directory not found at: {rootModuleDirectory}");
                return;
            }
            if (!Directory.Exists(modulePath))
            {
                Debug.LogError($"Unity Module directory not found at: {modulePath}");
                return;
            }

            if ((CodeAnalysisFlags & CodeAnalysisFlags.Editor) != 0)
                editorPaths.Add(AssemblyInfoProvider.GetAssemblyInfoFromUnityAssemblyPath(Path.Combine(rootModuleDirectory, "UnityEditor.dll"), true));
            if ((CodeAnalysisFlags & CodeAnalysisFlags.Player) != 0)
                playerPaths.Add(AssemblyInfoProvider.GetAssemblyInfoFromUnityAssemblyPath(Path.Combine(rootModuleDirectory, "UnityEngine.dll"), false));

            string[] dllFiles = Directory.GetFiles(modulePath, "*.dll");
            if (dllFiles.Length == 0)
            {
                Debug.LogError($"No Unity Module DLLs found in: {modulePath}");
                return;
            }

            foreach (string dllFile in dllFiles)
            {
                string assemblyName = Path.GetFileNameWithoutExtension(dllFile);
                bool editorAssembly = assemblyName.StartsWith("UnityEditor");

                if (editorAssembly)
                {
                    if ((CodeAnalysisFlags & CodeAnalysisFlags.Editor) != 0)
                        editorPaths.Add(AssemblyInfoProvider.GetAssemblyInfoFromUnityAssemblyPath(dllFile, true));
                }
                else
                {
                    if ((CodeAnalysisFlags & CodeAnalysisFlags.Player) != 0)
                        playerPaths.Add(AssemblyInfoProvider.GetAssemblyInfoFromUnityAssemblyPath(dllFile, false));
                }
            }
        }

        void GetAssemblies(out IReadOnlyCollection<Assembly> editorAssemblies, out IReadOnlyCollection<Assembly> playerAssemblies)
        {
            if ((CodeAnalysisFlags & CodeAnalysisFlags.Editor) != 0)
            {
#pragma warning disable CS0618 // GetAssemblies is obsolete; moving to CompilationPipeline.GetProjects is a follow-up
                editorAssemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies(AssembliesType.Editor);
#pragma warning restore CS0618
#pragma warning disable UAC2001 // Avoid Linq
                editorAssemblies = editorAssemblies.Where(a => (a.flags & AssemblyFlags.EditorAssembly) != 0).ToArray();
#pragma warning restore UAC2001

                if ((CodeAnalysisFlags & CodeAnalysisFlags.Tests) == 0)
                {
                    var result = new List<Assembly>(editorAssemblies.Count);
                    foreach (var assembly in editorAssemblies)
                    {
                        var info = AssemblyInfoProvider.GetAssemblyInfoFromAssemblyPath(assembly.outputPath, (assembly.flags & AssemblyFlags.EditorAssembly) != 0);
                        if (!info.IsTestAssembly)
                            result.Add(assembly);
                    }
                    editorAssemblies = result;
                }
            }
            else
            {
                editorAssemblies = Array.Empty<Assembly>();
            }

            if ((CodeAnalysisFlags & CodeAnalysisFlags.Player) != 0)
            {
#pragma warning disable CS0618 // GetAssemblies is obsolete; moving to CompilationPipeline.GetProjects is a follow-up
                if ((CodeAnalysisFlags & CodeAnalysisFlags.Tests) != 0)
                    playerAssemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies(AssembliesType.Player);
                else
                    playerAssemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies);
#pragma warning restore CS0618
            }
            else
            {
                playerAssemblies = Array.Empty<Assembly>();
            }
        }

        IReadOnlyCollection<Assembly> CollectAssemblyDependencies(IReadOnlyCollection<Assembly> assemblies)
        {
            var assembliesAndDependencies = new List<Assembly>();
#pragma warning disable UAC2001 // Avoid Linq
            foreach (var assembly in assemblies.Where(a => AssemblyNames.Contains(a.name)))
#pragma warning restore UAC2001
                CollectAssemblyDependenciesRecursive(assembly, assembliesAndDependencies);
            return assembliesAndDependencies;
        }

        static void CollectAssemblyDependenciesRecursive(Assembly assembly, List<Assembly> assembliesAndDependencies)
        {
            if (!assembliesAndDependencies.Contains(assembly))
                assembliesAndDependencies.Add(assembly);

#pragma warning disable UAC2001 // Avoid Linq
            var missingDependencies = assembly.assemblyReferences.Where(d => !assembliesAndDependencies.Contains(d));
#pragma warning restore UAC2001
            foreach (var dependency in missingDependencies)
                CollectAssemblyDependenciesRecursive(dependency, assembliesAndDependencies);
        }

        IEnumerator CompilePlayerAssemblies(IReadOnlyCollection<Assembly> assemblies, Action<IEnumerable<string>> onComplete, IProgress progress)
        {
            AsyncProgressState progressState = progress?.Start("Compiling Assemblies", assemblies.Count);

            m_OutputFolder = FileUtil.GetUniqueTempPathInProject();

            if (!Directory.Exists(m_OutputFolder))
                Directory.CreateDirectory(m_OutputFolder);

            PrepareAssemblyBuilders(assemblies, progress, progressState);
            yield return null;

            yield return UpdateAssemblyBuilders(progress);

            progress?.Clear(progressState);

#pragma warning disable UAC2001 // Avoid Linq
            var paths = m_AssemblyCompilationTasks.Where(pair => pair.Value.IsCompletedSuccessfully).Select(task => task.Value.AssemblyPath);
#pragma warning restore UAC2001
            onComplete.Invoke(paths);
        }

        void PrepareAssemblyBuilders(IReadOnlyCollection<Assembly> assemblies, IProgress progress, AsyncProgressState progressState)
        {
            m_AssemblyCompilationTasks = new Dictionary<string, AssemblyCompilationTask>();

            // Turn on the AutoStaticsCleanup analyzer
            string globalConfigPath = Path.Combine(m_OutputFolder, "Default.globalconfig");

            var globalConfig = new StringBuilder();
            globalConfig.Append(
                "is_global = true\n" +
                "global_level = -1\n" + // Rank below the project's own globalconfig files so user settings are preserved.
                "build_property.UnityEnableAutoStaticsCleanupAnalysis = true\n" +
                // Report the statics-cleanup diagnostics as warnings rather than the analyzer's
                // default Error severity, so that referenced assemblies still compile.
                "dotnet_diagnostic.UAL0010.severity = warning\n" +
                "dotnet_diagnostic.UAL0011.severity = warning\n" +
                "dotnet_diagnostic.UAL0012.severity = warning\n" +
                "dotnet_diagnostic.UAL0013.severity = warning\n" +
                "dotnet_diagnostic.UAL0014.severity = warning\n");
				
			// Enable all known code diagnostics, except those we have suppressed
            var diagnostics = RoslynDiagnosticsLibrary.Diagnostics;
            if (diagnostics != null)
            {
                var suppressedDiagnostics = UserPreferences.BuildSuppressedDiagnosticsSet();

                foreach (var diagnostic in diagnostics)
                {
                    if (!suppressedDiagnostics.Contains(diagnostic.Id))
                        globalConfig.Append($"dotnet_diagnostic.{diagnostic.Id}.severity = warning\n");
                }
            }

            File.WriteAllText(globalConfigPath, globalConfig.ToString());

            // first pass: create all compilation tasks
            foreach (var assembly in assemblies)
            {
                var filename = Path.GetFileName(assembly.outputPath);
                var assemblyName = Path.GetFileNameWithoutExtension(assembly.outputPath);
                var assemblyPath = Path.Combine(m_OutputFolder, filename);
#pragma warning disable 618 // disable warning for obsolete AssemblyBuilder
                var assemblyBuilder = new AssemblyBuilder(assemblyPath, assembly.sourceFiles);
#pragma warning restore 618
                assemblyBuilder.buildTarget = Platform;
                assemblyBuilder.buildTargetGroup = BuildPipeline.GetBuildTargetGroup(Platform);
                assemblyBuilder.compilerOptions = new ScriptCompilerOptions
                {
                    AdditionalCompilerArguments = assembly.compilerOptions.AdditionalCompilerArguments,
                    AllowUnsafeCode = assembly.compilerOptions.AllowUnsafeCode,
                    ApiCompatibilityLevel = assembly.compilerOptions.ApiCompatibilityLevel,
                    CodeOptimization = CodeOptimization == CodeOptimization.Release ? UnityEditor.Compilation.CodeOptimization.Release : UnityEditor.Compilation.CodeOptimization.Debug, // assembly.compilerOptions.CodeOptimization,
                    RoslynAnalyzerDllPaths = RoslynAnalyzers ?? Array.Empty<string>(),
                    AnalyzerConfigPath = globalConfigPath
                };

                // AssemblyBuilder doesn't resolve csc.rsp files the way a normal compile does, so parse and apply them ourselves
                var responseFileData = ParseResponseFiles(assembly);
                assemblyBuilder.compilerOptions.AllowUnsafeCode |= responseFileData.Unsafe;

                var additionalCompilerArguments = new List<string>(assemblyBuilder.compilerOptions.AdditionalCompilerArguments ?? Array.Empty<string>());
                additionalCompilerArguments.AddRange(responseFileData.OtherArguments);
                // Must come last: the last -warnaserror wins, and a warning must never stop the analysis
                additionalCompilerArguments.Add("-warnaserror-");
                assemblyBuilder.compilerOptions.AdditionalCompilerArguments = additionalCompilerArguments.ToArray();

                // add asmdef-specific defines
                #pragma warning disable UAC2001 // Avoid Linq
                var additionalDefines = new List<string>(assembly.defines.Except(assemblyBuilder.defaultDefines).Concat(responseFileData.Defines));
#pragma warning restore UAC2001

                assemblyBuilder.flags = AssemblyBuilderFlags.None;

                if ((CodeAnalysisFlags & CodeAnalysisFlags.DebugManagedCodeVariant) != 0)
                {
                    additionalDefines.Add("DEBUG");
                    additionalDefines.Add("UNITY_ENABLE_CHECKS");
                    additionalDefines.Add("UNITY_INCLUDE_INSTRUMENTATION");
                }
                else
                {
                    additionalDefines.Remove("DEBUG");
                    additionalDefines.Remove("UNITY_ENABLE_CHECKS");
                    additionalDefines.Remove("UNITY_INCLUDE_INSTRUMENTATION");
                }

                // temp fix for UWP compilation error (failing to find references to Windows SDK assemblies)
                additionalDefines.Remove("ENABLE_WINMD_SUPPORT");
                additionalDefines.Remove("WINDOWS_UWP");

                additionalDefines.Add("ENABLE_UNITY_COLLECTIONS_CHECKS");
                assemblyBuilder.additionalDefines = additionalDefines.ToArray();

                // add references to assemblies we need to build
                var additionalReferences = new List<string>(assembly.assemblyReferences.Length);
                foreach (var reference in assembly.assemblyReferences)
                    additionalReferences.Add(Path.Combine(m_OutputFolder, Path.GetFileName(reference.outputPath)));
                additionalReferences.AddRange(responseFileData.FullPathReferences);
                assemblyBuilder.additionalReferences = additionalReferences.ToArray();

                // Mono.Cecil needs these directories, so IL analysis can resolve the same references
                AddResponseFileReferenceDirectories(responseFileData);

                // exclude all assemblies that we are building ourselves to a Temp folder
                assemblyBuilder.excludeReferences =
                    #pragma warning disable UAC2001 // Avoid Linq
                    assemblyBuilder.defaultReferences.Where(r => r.StartsWith("Library")).ToArray();
#pragma warning restore UAC2001

                assemblyBuilder.referencesOptions = ReferencesOptions.UseEngineModules;

                bool editorAssembly = (assembly.flags & AssemblyFlags.EditorAssembly) != 0;
                m_AssemblyCompilationTasks.Add(assemblyName, new AssemblyCompilationTask(assemblyBuilder, editorAssembly, CodeAnalysisFlags, OwnerFlags)
                {
                    OnCompilationFinished = (result =>
                    {
                        progress?.Advance(progressState, assemblyName);
                        OnAssemblyCompilationFinished?.Invoke(result);
                    })
                });
            }

            // second pass: find all assembly reference builders
            foreach (var assembly in assemblies)
            {
                var dependencies = new List<AssemblyCompilationTask>();
                #pragma warning disable UAC2001 // Avoid Linq
                foreach (var referenceName in assembly.assemblyReferences.Select(r => Path.GetFileNameWithoutExtension(r.outputPath)))
#pragma warning restore UAC2001
                {
                    dependencies.Add(m_AssemblyCompilationTasks[referenceName]);
                }

                m_AssemblyCompilationTasks[assembly.name].AddDependencies(dependencies.ToArray());
            }
        }

        static ResponseFileData ParseResponseFiles(Assembly assembly)
        {
            var responseFiles = assembly.compilerOptions.ResponseFiles;
            var defines = new List<string>();
            var references = new List<string>();
            var otherArguments = new List<string>();
            var isUnsafe = false;

            if (responseFiles != null && responseFiles.Length > 0)
            {
#pragma warning disable CS0618 // GetSystemAssemblyDirectories is obsolete; this path only runs with Bee
                var systemReferenceDirectories = UnityEditor.Compilation.CompilationPipeline.GetSystemAssemblyDirectories(assembly.compilerOptions.ApiCompatibilityLevel);
#pragma warning restore CS0618

                foreach (var responseFile in responseFiles)
                {
                    var data = UnityEditor.Compilation.CompilationPipeline.ParseResponseFile(responseFile, ProjectAuditor.ProjectPath, systemReferenceDirectories);
                    foreach (var error in data.Errors)
                        Debug.LogError(error);

                    defines.AddRange(data.Defines);
                    references.AddRange(data.FullPathReferences);
                    otherArguments.AddRange(data.OtherArguments);
                    isUnsafe |= data.Unsafe;
                }
            }

            return new ResponseFileData
            {
                Defines = defines.ToArray(),
                FullPathReferences = references.ToArray(),
                OtherArguments = otherArguments.ToArray(),
                Unsafe = isUnsafe,
                Errors = Array.Empty<string>()
            };
        }

        void AddResponseFileReferenceDirectories(ResponseFileData responseFileData)
        {
            foreach (var reference in responseFileData.FullPathReferences)
                m_ResponseFileReferenceDirectories.Add(Path.GetDirectoryName(reference));
        }

        void AddNetReferenceDirectories(IReadOnlyCollection<Assembly> assemblies)
        {
            // Editor-only assemblies reference the editor assemblies level, while compilerOptions only holds the player level
            bool editorAssembliesUseNet = PlayerSettings.GetEditorAssembliesCompatibilityLevel() == EditorAssembliesCompatibilityLevel.NET;

            foreach (Assembly assembly in assemblies)
            {
                bool isEditorOnly = (assembly.flags & AssemblyFlags.EditorAssembly) != 0;
                if (assembly.compilerOptions.ApiCompatibilityLevel == ApiCompatibilityLevel.NET || (isEditorOnly && editorAssembliesUseNet))
                {
#pragma warning disable CS0618 // GetSystemAssemblyDirectories is obsolete; this path only runs with Bee
                    m_NetReferenceDirectories.UnionWith(UnityEditor.Compilation.CompilationPipeline.GetSystemAssemblyDirectories(ApiCompatibilityLevel.NET));
#pragma warning restore CS0618
                    return;
                }
            }
        }

        IEnumerator UpdateAssemblyBuilders(IProgress progress)
        {
            while (true)
            {
                if (progress?.IsCancelled ?? false)
                    break; // compilation of assemblies will continue but we won't wait for it

                bool anyPendingTasks = false;
                foreach (var task in m_AssemblyCompilationTasks.Values)
                {
                    if (!task.IsCompleted)
                    {
                        task.Update();
                        anyPendingTasks = true;
                    }
                }
                if (anyPendingTasks == false)
                    break;

                System.Threading.Thread.Sleep(10);
                yield return null;
            }
        }
    }
}
