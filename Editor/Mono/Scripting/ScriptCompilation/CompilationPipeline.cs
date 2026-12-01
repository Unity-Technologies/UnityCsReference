// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.Modules;
using UnityEditor.Scripting;
using UnityEditor.Scripting.Compilers;
using UnityEditor.Scripting.ScriptCompilation;
using UnityEditor.Scripting.ScriptCompilation.MsBuild;
using UnityEditor.Utils;
using UnityEditorInternal;
using UnityEngine.Scripting;
using sc = UnityEditor.Scripting.ScriptCompilation;
using UnityEngine.Bindings;
using Unity.Collections;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor.Compilation
{
    [Flags]
    public enum AssemblyFlags
    {
        None = 0,
        EditorAssembly = (1 << 0)
    }

    [Flags]
    public enum RequestScriptCompilationOptions
    {
        None,
        CleanBuildCache
    }

    public class ScriptCompilerOptions
    {
        public string RoslynAnalyzerRulesetPath { get; set; }
        public string[] RoslynAnalyzerDllPaths { get; set; }
        public string[] RoslynAdditionalFilePaths { get; set; }
        public string AnalyzerConfigPath {get; set;}
        public bool AllowUnsafeCode { get; set; }

        [Obsolete("Use of reference assemblies is always enabled", true)]
        public bool EmitReferenceAssembly
        {
            get { throw new NotImplementedException("Use of reference assemblies is always enabled"); }
            set { throw new NotImplementedException("Use of reference assemblies is always enabled"); }
        }

        internal bool UseDeterministicCompilation { get; set; }
        public string[] AdditionalCompilerArguments { get; set; }
        public CodeOptimization CodeOptimization { get; set; }
        public ApiCompatibilityLevel ApiCompatibilityLevel { get; set; }
        public EditorAssembliesCompatibilityLevel EditorAssembliesCompatibilityLevel { get; set; }
        public string[] ResponseFiles { get; set; }
        public string LanguageVersion { get; internal set; } // Requires a refresh sent to the Code Editor package if made public

        public ScriptCompilerOptions()
        {
            AllowUnsafeCode = false;
            ApiCompatibilityLevel = ApiCompatibilityLevel.NET_Unity_4_8;
            EditorAssembliesCompatibilityLevel = EditorAssembliesCompatibilityLevel.Default;
            ResponseFiles = Array.Empty<string>();
            RoslynAnalyzerDllPaths = Array.Empty<string>();
            RoslynAdditionalFilePaths = Array.Empty<string>();
            LanguageVersion = "9.0";
        }

        internal ScriptCompilerOptions(ScriptCompilerOptions scriptCompilerOptions)
        {
            ResponseFiles = new List<string>(scriptCompilerOptions.ResponseFiles).ToArray();
            RoslynAnalyzerDllPaths = new List<string>(scriptCompilerOptions.RoslynAnalyzerDllPaths).ToArray();
            RoslynAnalyzerRulesetPath = scriptCompilerOptions.RoslynAnalyzerRulesetPath;
            AnalyzerConfigPath = scriptCompilerOptions.AnalyzerConfigPath;
            RoslynAdditionalFilePaths = scriptCompilerOptions.RoslynAdditionalFilePaths;
            UseDeterministicCompilation = scriptCompilerOptions.UseDeterministicCompilation;
            AllowUnsafeCode = scriptCompilerOptions.AllowUnsafeCode;
            CodeOptimization = scriptCompilerOptions.CodeOptimization;
            ApiCompatibilityLevel = scriptCompilerOptions.ApiCompatibilityLevel;
            EditorAssembliesCompatibilityLevel = scriptCompilerOptions.EditorAssembliesCompatibilityLevel;
            AdditionalCompilerArguments = scriptCompilerOptions.AdditionalCompilerArguments;
            LanguageVersion = scriptCompilerOptions.LanguageVersion;
        }
    }

    public enum AssembliesType
    {
        Editor = 0,
        Player = 1,
        PlayerWithoutTestAssemblies = 2,
    }

    [Obsolete("AssemblyDefinitionReferenceType is deprecated and will be removed in a future version. Assembly definition files (.asmdef) are being replaced by MSBuild projects (.csproj). There is no replacement.")]
    public enum AssemblyDefinitionReferenceType
    {
        Name = 0,
        Guid = 1
    }

    public enum CodeOptimization
    {
        None = 0,
        Debug = 1,
        Release = 2
    }

    public class Assembly
    {
        public string name { get; private set; }
        public string rootNamespace { get; private set; }
        public string outputPath { get; private set; }
        public string[] sourceFiles { get; private set; }
        public string[] defines { get; private set; }
        public Assembly[] assemblyReferences { get; internal set; }
        public string[] compiledAssemblyReferences { get; private set; }
        public AssemblyFlags flags { get; private set; }
        public ScriptCompilerOptions compilerOptions { get; internal set; }

#pragma warning disable UAC2001 // Avoid Linq
        public string[] allReferences { get { return assemblyReferences.Select(a => a.outputPath).Concat(compiledAssemblyReferences).ToArray(); } }
#pragma warning restore UAC2001

        public Assembly(string name,
                        string outputPath,
                        string[] sourceFiles,
                        string[] defines,
                        Assembly[] assemblyReferences,
                        string[] compiledAssemblyReferences,
                        AssemblyFlags flags)
            : this(name,
            outputPath,
            sourceFiles,
            defines,
            assemblyReferences,
            compiledAssemblyReferences,
            flags,
            new ScriptCompilerOptions(),
            string.Empty)
        {
        }

        public Assembly(string name,
                        string outputPath,
                        string[] sourceFiles,
                        string[] defines,
                        Assembly[] assemblyReferences,
                        string[] compiledAssemblyReferences,
                        AssemblyFlags flags,
                        ScriptCompilerOptions compilerOptions)
            : this(name,
            outputPath,
            sourceFiles,
            defines,
            assemblyReferences,
            compiledAssemblyReferences,
            flags,
            compilerOptions,
            string.Empty)
        {
        }

        public Assembly(string name,
                        string outputPath,
                        string[] sourceFiles,
                        string[] defines,
                        Assembly[] assemblyReferences,
                        string[] compiledAssemblyReferences,
                        AssemblyFlags flags,
                        ScriptCompilerOptions compilerOptions,
                        string rootNamespace)
        {
            this.name = name;
            this.outputPath = outputPath;
            this.sourceFiles = sourceFiles;
            this.defines = defines;
            this.assemblyReferences = assemblyReferences;
            this.compiledAssemblyReferences = compiledAssemblyReferences;
            this.flags = flags;
            this.compilerOptions = compilerOptions;
            this.rootNamespace = rootNamespace;
        }
    }

    public enum ProjectTarget
    {
        Editor = 0,
        Player = 1,
        PlayerWithTestAssemblies = 2,
    }

    public sealed class ProjectInfo
    {
        public string name { get; }
        public string projectFilePath { get; }
        public string outputPath { get; }
        public bool isEditorOnly { get; }
        public string[] defines { get; }
        public string[] sourceFileRelativePaths { get; }
        public string[] referencePaths { get; }
        public string[] referencedProjects { get; }

        internal ProjectInfo(
            string name,
            string projectFilePath,
            string outputPath,
            bool isEditorOnly,
            string[] defines,
            string[] sourceFileRelativePaths,
            string[] referencePaths,
            string[] referencedProjects)
        {
            this.name = name;
            this.projectFilePath = projectFilePath;
            this.outputPath = outputPath;
            this.isEditorOnly = isEditorOnly;
            this.defines = defines;
            this.sourceFileRelativePaths = sourceFileRelativePaths;
            this.referencePaths = referencePaths;
            this.referencedProjects = referencedProjects;
        }
    }

    public class ResponseFileData
    {
        public string[] Defines;
        public string[] FullPathReferences;
        public string[] Errors;
        public string[] OtherArguments;
        public bool Unsafe;
    }

    [Obsolete("AssemblyDefinitionPlatform is deprecated and will be removed in a future version. Assembly definition files (.asmdef) are being replaced by MSBuild projects (.csproj). There is no replacement.")]
    public struct AssemblyDefinitionPlatform
    {
        public string Name { get; private set; }
        public string DisplayName { get; private set; }
        public BuildTarget BuildTarget { get; private set; }
        public bool HasSubtarget { get; private set; }
        public int Subtarget { get; private set; }

        internal AssemblyDefinitionPlatform(string name, string displayName, BuildTarget buildTarget, bool hasSubtarget = false, int subtarget = 0) : this()
        {
            Name = name;
            DisplayName = displayName;
            BuildTarget = buildTarget;
            HasSubtarget = hasSubtarget;
            Subtarget = subtarget;
        }
    }

    [VisibleToOtherModules("UnityEditor.BurstModule")]
    internal struct CompilationDoneResult
    {
        internal CompilationDoneResult(bool isForEditor, bool isSuccessful, IReadOnlyList<string> updatedFiles, IReadOnlyList<string> deletedFiles, IReadOnlyDictionary<string, IReadOnlyList<string>> assemblyDefines)
        {
            IsForEditor = isForEditor;
            IsSuccessful = isSuccessful;
            UpdatedFiles = updatedFiles;
            DeletedFiles = deletedFiles;
            AssemblyDefines = assemblyDefines;
        }

        public bool IsForEditor { get; internal set; }

        public bool IsSuccessful { get; private set; }

        // List of the files in the publish Directory that is new or has been updated since last time.
        public IReadOnlyList<string> UpdatedFiles { get; private set; }

        // List of files that has been deleted since last time.
        public IReadOnlyList<string> DeletedFiles { get; private set; }

        public IReadOnlyDictionary<string, IReadOnlyList<string>> AssemblyDefines { get; private set; }
    }

    public static partial class CompilationPipeline
    {
        [NoAutoStaticsCleanup] // lazy cache of static platform definitions, rebuilt on demand via null-check; no user types
        static CustomScriptAssemblyPlatform[] assemblyDefinitionPlatforms;

        [AutoStaticsCleanupOnCodeReload]
        public static event Action<object> compilationStarted;
        [AutoStaticsCleanupOnCodeReload]
        public static event Action<object> compilationFinished;
        [Obsolete("Use compilationStarted, compilationFinished or assemblyCompilationFinished instead. Note that using any of these functions to do time measurements is a bad idea as they run async to actual compilation.")]
        [AutoStaticsCleanupOnCodeReload]
        public static event Action<string> assemblyCompilationStarted;
        [AutoStaticsCleanupOnCodeReload]
        public static event Action<string> assemblyCompilationNotRequired;
        [AutoStaticsCleanupOnCodeReload]
        public static event Action<string, CompilerMessage[]> assemblyCompilationFinished;

        [AutoStaticsCleanupOnCodeReload]
        public static event Action<CodeOptimization> codeOptimizationChanged;

        [AutoStaticsCleanupOnCodeReload]
        // New MSBuild events
        [VisibleToOtherModules("UnityEditor.BurstModule")]
        internal static event Action<CompilationDoneResult> buildFinished;

        public static CodeOptimization codeOptimization
        {
            get { return IsScriptDebugInfoEnabled() ? CodeOptimization.Debug : CodeOptimization.Release; }
            set
            {
                if (value == codeOptimization)
                {
                    return;
                }

                switch (value)
                {
                    case CodeOptimization.Debug:
                    {
                        EnableScriptDebugInfo();
                        break;
                    }

                    case CodeOptimization.Release:
                    {
                        DisableScriptDebugInfo();
                        break;
                    }

                    default:
                    {
                        throw new ArgumentException(string.Format("Invalid argument {0} provided.", value.ToString()));
                    }
                }
            }
        }

        internal static bool TryGetLastBuildResult(CompileTarget target, out CompilationDoneResult? lastCompilationDoneResult)
        {
            if (MsBuildCompilationInterface.Instance.TryGetLastBuildResult(target, out var result))
            {
                lastCompilationDoneResult = result;
                return true;
            }

            lastCompilationDoneResult = null;
            return false;
        }

        internal static void ReportBuildFinished(CompileTarget target, CompilationDoneResult compilationDoneResult)
        {
            buildFinished?.Invoke(compilationDoneResult);
        }

        internal static void SubscribeToEvents(EditorCompilation editorCompilation)
        {
            editorCompilation.compilationStarted += (context) =>
            {
                try
                {
                    compilationStarted?.Invoke(context);
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.Log(e);
                }
            };

            editorCompilation.compilationFinished += (context) =>
            {
                try
                {
                    compilationFinished?.Invoke(context);
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.Log(e);
                }
            };

            editorCompilation.assemblyCompilationNotRequired += (scriptAssembly) =>
            {
                try
                {
                    assemblyCompilationNotRequired?.Invoke(scriptAssembly.FullPath);
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogException(e);
                }
            };

            editorCompilation.assemblyCompilationFinished += (scriptAssembly, messages) =>
            {
                try
                {
                    assemblyCompilationFinished?.Invoke(scriptAssembly.FullPath, messages);
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogException(e);
                }
            };
        }

        // Raises the public assemblyCompilationStarted event. Both Bee (per assembly as it finishes)
        // and MSBuild (batched after a build completes) fire this via the same path so the public
        // event has one authoritative emit site. The event is [Obsolete] but still subscribed to
        // externally, so we must keep firing it.
        internal static void RaiseAssemblyCompilationStarted(string assemblyFullPath)
        {
            try
            {
#pragma warning disable 618
                assemblyCompilationStarted?.Invoke(assemblyFullPath);
#pragma warning restore 618
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
            }
        }

        [Obsolete("GetSystemAssemblyDirectories is deprecated and will be removed in a future version. MSBuild projects resolve the .NET base class library from targeting packs: use the referencePaths of the projects returned by CompilationPipeline.GetProjects, which include the .NET reference assemblies each project compiles against.")]
        public static string[] GetSystemAssemblyDirectories(ApiCompatibilityLevel apiCompatibilityLevel)
        {
            return MonoLibraryHelpers.GetSystemReferenceDirectories(apiCompatibilityLevel);
        }

        public static ResponseFileData ParseResponseFile(string relativePath, string projectDirectory, string[] systemReferenceDirectories)
        {
            return MicrosoftResponseFileParser.ParseResponseFileFromFile(relativePath, projectDirectory, systemReferenceDirectories);
        }

        const string k_GetAssembliesObsoleteMessage = "GetAssemblies is deprecated and will be removed in a future release. Use CompilationPipeline.GetProjects instead.";

        [Obsolete(k_GetAssembliesObsoleteMessage)]
        public static Assembly[] GetAssemblies()
        {
            return GetAssemblies(AssembliesType.Editor);
        }

        [Obsolete(k_GetAssembliesObsoleteMessage)]
        public static Assembly[] GetAssemblies(AssembliesType assembliesType)
        {
            if (MsBuildCompilationInterface.IsEnabled())
                return MsBuildCompilationInterface.Instance.GetAssemblies(assembliesType);
            return GetAssemblies(EditorCompilationInterface.Instance, assembliesType);
        }

        public static ProjectInfo[] GetProjects(ProjectTarget projectTarget)
        {
            if (MsBuildCompilationInterface.IsEnabled())
                return MsBuildCompilationInterface.Instance.GetProjects(projectTarget);

            var assembliesType = projectTarget switch
            {
                ProjectTarget.Player => AssembliesType.PlayerWithoutTestAssemblies,
                ProjectTarget.PlayerWithTestAssemblies => AssembliesType.Player,
                _ => AssembliesType.Editor,
            };
            return Array.ConvertAll(GetAssemblies(EditorCompilationInterface.Instance, assembliesType), ToProjectInfo);
        }

        // The legacy pipeline has no project files.
        static ProjectInfo ToProjectInfo(Assembly assembly)
        {
            return new ProjectInfo(
                assembly.name,
                null,
                Path.GetFullPath(assembly.outputPath),
                (assembly.flags & AssemblyFlags.EditorAssembly) != 0,
                assembly.defines,
                assembly.sourceFiles,
                assembly.compiledAssemblyReferences,
                Array.ConvertAll(assembly.assemblyReferences, a => a.name));
        }

        internal static Assembly[] GetAssemblies(EditorCompilation editorCompilation, AssembliesType assembliesType, string[] extraScriptingDefines = null)
        {
            return ToAssemblies(GetScriptAssemblies(editorCompilation, assembliesType, extraScriptingDefines));
        }

        internal static ScriptAssembly[] GetScriptAssemblies(IEditorCompilation editorCompilation, AssembliesType assembliesType, string[] extraScriptingDefines = null)
        {
            var options = EditorCompilationInterface.GetAdditionalEditorScriptCompilationOptions(assembliesType);

            return GetScriptAssemblies(editorCompilation, options, extraScriptingDefines);
        }

        //Danger danger: this method is used by BurstAotCompiler.cs
        [VisibleToOtherModules("UnityEditor.BurstModule")]
        internal static ScriptAssembly[] GetScriptAssemblies(IEditorCompilation editorCompilation, EditorScriptCompilationOptions options, string[] extraScriptingDefines = null)
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            var buildingForEditor = (options & EditorScriptCompilationOptions.BuildingForEditor) != 0;

            var unityAssemblies = InternalEditorUtility.GetUnityAssemblies(buildingForEditor, target);
            var precompiledAssemblies = editorCompilation.PrecompiledAssemblyProvider.GetPrecompiledAssembliesDictionary(options, target, extraScriptingDefines, includeRedirectedAssemblies: true);
            return editorCompilation.GetAllScriptAssemblies(options, unityAssemblies, precompiledAssemblies, null);
        }

        public static string GetAssemblyNameFromScriptPath(string sourceFilePath)
        {
            if (MsBuildCompilationInterface.IsEnabled())
            {
                try
                {
                    return MsBuildCompilationInterface.Instance.GetTargetAssembly(sourceFilePath).Name;
                }
                catch (Exception)
                {
                    return null;
                }
            }
            return GetAssemblyNameFromScriptPath(EditorCompilationInterface.Instance, sourceFilePath);
        }

        [Obsolete("GetAssemblyDefinitionFilePathFromScriptPath is deprecated and will be removed in a future version. Assembly definition files (.asmdef) are being replaced by MSBuild projects (.csproj). To find the project a script belongs to, use CompilationPipeline.GetAssemblyNameFromScriptPath and CompilationPipeline.GetProjects.")]
        public static string GetAssemblyDefinitionFilePathFromScriptPath(string sourceFilePath)
        {
            return FindAssemblyDefinitionFilePathFromScriptPath(sourceFilePath);
        }

        internal static string FindAssemblyDefinitionFilePathFromScriptPath(string sourceFilePath)
        {
            if (MsBuildCompilationInterface.IsEnabled())
            {
                try
                {
                    // The matcher's FilePath is a full path; the inventory's is project-relative, as in the legacy pipeline.
                    var msBuildCompilation = MsBuildCompilationInterface.Instance;
                    var csa = msBuildCompilation.FindCustomScriptAssemblyFromScriptPath(sourceFilePath);
                    return csa != null ? msBuildCompilation.TryGetAssemblyDefinitionFilePathFromReference(csa.Name) : null;
                }
                catch (Exception)
                {
                    return null;
                }
            }
            return GetAssemblyDefinitionFilePathFromScriptPath(EditorCompilationInterface.Instance, sourceFilePath);
        }

        [Obsolete("GetAssemblyDefinitionFilePathFromAssemblyName is deprecated and will be removed in a future version. Assembly definition files (.asmdef) are being replaced by MSBuild projects (.csproj). Use CompilationPipeline.GetProjects to look up a project by name.")]
        public static string GetAssemblyDefinitionFilePathFromAssemblyName(string assemblyName)
        {
            return FindAssemblyDefinitionFilePathFromAssemblyName(assemblyName);
        }

        [VisibleToOtherModules("UnityEditor.ProjectAuditorModule")]
        internal static string FindAssemblyDefinitionFilePathFromAssemblyName(string assemblyName)
        {
            // Not in the EditorCompilation overload below, so tests that pass their own instance aren't redirected to MSBuild
            if (MsBuildCompilationInterface.IsEnabled())
            {
                var name = AssetPath.GetAssemblyNameWithoutExtension(assemblyName);
                return MsBuildCompilationInterface.Instance.TryGetAssemblyDefinitionFilePathFromReference(name);
            }
            return GetAssemblyDefinitionFilePathFromAssemblyName(EditorCompilationInterface.Instance, assemblyName);
        }

        [Obsolete("GetAssemblyDefinitionFilePathFromAssemblyReference is deprecated and will be removed in a future version. Assembly definition files (.asmdef) are being replaced by MSBuild projects (.csproj). There is no replacement.")]
        public static string GetAssemblyDefinitionFilePathFromAssemblyReference(string reference)
        {
            return FindAssemblyDefinitionFilePathFromAssemblyReference(reference);
        }

        internal static string FindAssemblyDefinitionFilePathFromAssemblyReference(string reference)
        {
            // Not in the EditorCompilation overload below, so tests that pass their own instance aren't redirected to MSBuild
            if (MsBuildCompilationInterface.IsEnabled())
                return MsBuildCompilationInterface.Instance.TryGetAssemblyDefinitionFilePathFromReference(reference);
            return GetAssemblyDefinitionFilePathFromAssemblyReference(EditorCompilationInterface.Instance, reference);
        }

        [Obsolete("GetAssemblyDefinitionReferenceType is deprecated and will be removed in a future version. Assembly definition files (.asmdef) are being replaced by MSBuild projects (.csproj). There is no replacement.")]
        public static AssemblyDefinitionReferenceType GetAssemblyDefinitionReferenceType(string reference)
        {
            return GUIDReference.IsGUIDReference(reference) ? AssemblyDefinitionReferenceType.Guid : AssemblyDefinitionReferenceType.Name;
        }

        [Obsolete("GUIDToAssemblyDefinitionReferenceGUID is deprecated and will be removed in a future version. Assembly definition files (.asmdef) are being replaced by MSBuild projects (.csproj). There is no replacement.")]
        public static string GUIDToAssemblyDefinitionReferenceGUID(string guid)
        {
            return GUIDReference.GUIDToGUIDReference(guid);
        }

        [Obsolete("AssemblyDefinitionReferenceGUIDToGUID is deprecated and will be removed in a future version. Assembly definition files (.asmdef) are being replaced by MSBuild projects (.csproj). There is no replacement.")]
        public static string AssemblyDefinitionReferenceGUIDToGUID(string reference)
        {
            if (!GUIDReference.IsGUIDReference(reference))
                throw new ArgumentException($"{reference} is not a GUID reference", "reference");

            return GUIDReference.GUIDReferenceToGUID(reference);
        }

        public static string GetAssemblyRootNamespaceFromScriptPath(string sourceFilePath)
        {
            var projectRootNamespace = UnityEditor.EditorSettings.projectGenerationRootNamespace;
            if (MsBuildCompilationInterface.IsEnabled())
            {
                try
                {
                    var msBuildCompilation = MsBuildCompilationInterface.Instance;
                    var project = msBuildCompilation.FindProjectBySourceFile(msBuildCompilation.GetEditorProjectDataTarget(), sourceFilePath);
                    if (project != null)
                        return msBuildCompilation.GetProjectRootNamespace(project) ?? projectRootNamespace;

                    var csa = msBuildCompilation.FindCustomScriptAssemblyFromScriptPath(sourceFilePath);
                    return csa != null ? (csa.RootNamespace ?? projectRootNamespace) : projectRootNamespace;
                }
                catch (Exception)
                {
                    return null;
                }
            }

            return GetAssemblyRootNamespaceFromScriptPath(EditorCompilationInterface.Instance, projectRootNamespace, sourceFilePath);
        }

        [Obsolete("GetAssemblyDefinitionPlatforms is deprecated and will be removed in a future version. Assembly definition files (.asmdef) are being replaced by MSBuild projects (.csproj). There is no replacement.")]
        public static AssemblyDefinitionPlatform[] GetAssemblyDefinitionPlatforms()
        {
            return Array.ConvertAll(FindAssemblyDefinitionPlatforms(), p => new AssemblyDefinitionPlatform(p.Name, p.DisplayName, p.BuildTarget, p.HasSubTarget, p.SubTarget));
        }

        internal static CustomScriptAssemblyPlatform[] FindAssemblyDefinitionPlatforms()
        {
            if (assemblyDefinitionPlatforms == null)
            {
                assemblyDefinitionPlatforms = CustomScriptAssembly.Platforms.ToArray();
                Array.Sort(assemblyDefinitionPlatforms, CompareAssemblyDefinitionPlatformByDisplayName);
            }

            return assemblyDefinitionPlatforms;
        }

        public static string[] GetDefinesFromAssemblyName(string assemblyName)
        {
            if (MsBuildCompilationInterface.IsEnabled())
            {
                try
                {
                    var msBuildCompilation = MsBuildCompilationInterface.Instance;
                    var project = msBuildCompilation.FindProjectByName(msBuildCompilation.GetEditorProjectDataTarget(), assemblyName);
                    if (project != null)
                        return project.defines;
                    return msBuildCompilation.GetDefinesFromAssemblyName(assemblyName, BuildDefinesScriptAssemblySettings());
                }
                catch (ArgumentException)
                {
                    return null;
                }
            }
            return GetDefinesFromAssemblyName(EditorCompilationInterface.Instance, assemblyName);
        }

        internal static string[] GetDefinesFromAssemblyName(EditorCompilation editorCompilation, string assemblyName)
        {
            try
            {
                var assembly = editorCompilation.GetCustomTargetAssemblyFromName(assemblyName);
                return editorCompilation.GetTargetAssemblyDefines(assembly, BuildDefinesScriptAssemblySettings());
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        static ScriptAssemblySettings BuildDefinesScriptAssemblySettings()
        {
            var buildTarget = EditorUserBuildSettings.activeBuildTarget;
            return new ScriptAssemblySettings()
            {
                BuildTarget = buildTarget,
                CompilationOptions = EditorScriptCompilationOptions.BuildingForEditor | EditorScriptCompilationOptions.BuildingWithAsserts | EditorScriptCompilationOptions.BuildingWithInstrumentation,
                // Without this the platform's own defines are missing, so define constraints that depend on
                // them are reported as unsatisfied in the assembly definition Inspector.
                CompilationExtension = SDKPlatformCompilationUtil.CreateActiveCompilationExtension(
                        ModuleManager.FindPlatformSupportModule(ModuleManager.GetTargetStringFromBuildTarget(buildTarget)))
            };
        }

        public static string[] GetResponseFileDefinesFromAssemblyName(string assemblyName)
        {
            if (MsBuildCompilationInterface.IsEnabled())
            {
                try
                {
                    return MsBuildCompilationInterface.Instance.GetResponseFileDefinesFromAssemblyName(assemblyName);
                }
                catch (ArgumentException)
                {
                    return null;
                }
            }
            return GetResponseFileDefinesFromAssemblyName(EditorCompilationInterface.Instance, assemblyName);
        }

        internal static string[] GetResponseFileDefinesFromAssemblyName(EditorCompilation editorCompilation, string assemblyName)
        {
            try
            {
                var assembly = editorCompilation.GetCustomTargetAssemblyFromName(assemblyName);
                return assembly?.ResponseFileDefines;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public static string[] GetPrecompiledAssemblyNames()
        {
            var precompiledAssemblyProvider = EditorCompilationInterface.Instance.PrecompiledAssemblyProvider;
            return GetPrecompiledAssemblyNames(precompiledAssemblyProvider);
        }

        internal static string[] GetPrecompiledAssemblyNames(PrecompiledAssemblyProviderBase precompiledAssemblyProvider)
        {
#pragma warning disable UAC2001 // Avoid Linq
            return precompiledAssemblyProvider.GetPrecompiledAssemblies(
#pragma warning restore UAC2001
                EditorScriptCompilationOptions.BuildingForEditor | EditorScriptCompilationOptions.BuildingWithAsserts | EditorScriptCompilationOptions.BuildingWithInstrumentation,
                EditorUserBuildSettings.activeBuildTarget)
                .Where(x => (x.Flags & sc.AssemblyFlags.UserAssembly) == sc.AssemblyFlags.UserAssembly)
                .Select(x => AssetPath.GetFileName(x.Path))
                .ToArray();
        }

        public static bool IsDefineConstraintsCompatible(string[] defines, string[] defineConstraints)
        {
            return DefineConstraintsHelper.IsDefineConstraintsCompatible(defines, defineConstraints);
        }

        [Flags]
        public enum PrecompiledAssemblySources
        {
            UserAssembly = 1 << 0,
            UnityEngine = 1 << 1,
            UnityEditor = 1 << 2,
            SystemAssembly = 1 << 3,
            UnityAssembly = 1 << 4,
            All = ~0
        }

        public static string[] GetPrecompiledAssemblyPaths(PrecompiledAssemblySources precompiledAssemblySources)
        {
            var precompiledAssemblyProvider = EditorCompilationInterface.Instance.PrecompiledAssemblyProvider;
            return Array.ConvertAll(GetPrecompiledAssemblyPaths(precompiledAssemblySources, precompiledAssemblyProvider), FileUtil.GetPhysicalPath);
        }

        internal static string[] GetPrecompiledAssemblyPaths(PrecompiledAssemblySources precompiledAssemblySources, PrecompiledAssemblyProviderBase precompiledAssemblyProvider)
        {
            return GetPrecompiledAssemblyPaths(precompiledAssemblySources, precompiledAssemblyProvider, EditorUserBuildSettings.activeBuildTarget);
        }

        internal static string[] GetPrecompiledAssemblyPaths(PrecompiledAssemblySources precompiledAssemblySources, PrecompiledAssemblyProviderBase precompiledAssemblyProvider, BuildTarget buildTarget)
        {
            HashSet<string> assemblyNames = new HashSet<string>();
            sc.AssemblyFlags flags = sc.AssemblyFlags.None;
            if ((precompiledAssemblySources & PrecompiledAssemblySources.SystemAssembly) != 0)
            {
                foreach (var a in MonoLibraryHelpers.GetSystemLibraryReferences(ApiCompatibilityLevel.NET_Unity_4_8))
                {
                    assemblyNames.Add(a);
                }
            }

            if ((precompiledAssemblySources & (PrecompiledAssemblySources.UnityEngine | precompiledAssemblySources & PrecompiledAssemblySources.UnityAssembly)) != 0)
                flags |= sc.AssemblyFlags.UnityModule;

            if ((precompiledAssemblySources & (PrecompiledAssemblySources.UnityEditor | precompiledAssemblySources & PrecompiledAssemblySources.UnityAssembly)) != 0)
                flags |= sc.AssemblyFlags.EditorOnly;

            if ((precompiledAssemblySources & PrecompiledAssemblySources.UserAssembly) != 0)
                flags |= sc.AssemblyFlags.UserAssembly;

#pragma warning disable UAC2001 // Avoid Linq
            var precompiledAssemblies = precompiledAssemblyProvider.GetPrecompiledAssemblies(
#pragma warning restore UAC2001
                EditorScriptCompilationOptions.BuildingForEditor | EditorScriptCompilationOptions.BuildingWithAsserts | EditorScriptCompilationOptions.BuildingWithInstrumentation,
                buildTarget)
                .Concat(precompiledAssemblyProvider.GetUnityAssemblies(true, buildTarget));

#pragma warning disable UAC2001 // Avoid Linq
            foreach (var a in precompiledAssemblies.Where(x => (x.Flags & flags) != 0))
#pragma warning restore UAC2001
                assemblyNames.Add(a.Path);

#pragma warning disable UAC2001 // Avoid Linq
            return assemblyNames.ToArray();
#pragma warning restore UAC2001
        }

        public static string GetPrecompiledAssemblyPathFromAssemblyName(string assemblyName)
        {
            var precompiledAssemblyProvider = EditorCompilationInterface.Instance.PrecompiledAssemblyProvider;
            return GetPrecompiledAssemblyPathFromAssemblyName(assemblyName, precompiledAssemblyProvider);
        }

        internal static string GetPrecompiledAssemblyPathFromAssemblyName(string assemblyName, PrecompiledAssemblyProviderBase precompiledAssemblyProvider, string[] extraScriptingDefines = null)
        {
            var precompiledAssemblies = precompiledAssemblyProvider.GetPrecompiledAssemblies(
                EditorScriptCompilationOptions.BuildingForEditor | EditorScriptCompilationOptions.BuildingWithAsserts | EditorScriptCompilationOptions.BuildingWithInstrumentation,
                EditorUserBuildSettings.activeBuildTarget,
                extraScriptingDefines);

            foreach (var assembly in precompiledAssemblies)
            {
                if ((assembly.Flags & sc.AssemblyFlags.UserAssembly) == sc.AssemblyFlags.UserAssembly && AssetPath.GetFileName(assembly.Path) == assemblyName)
                {
                    return assembly.Path;
                }
            }
            return null;
        }

        [VisibleToOtherModules("UnityEditor.BurstModule")]
        internal static Assembly[] ToAssemblies(ScriptAssembly[] scriptAssemblies)
        {
            var assemblies = new Assembly[scriptAssemblies.Length];

            // The BCL extensions targeting pack must match the one the compiler uses (see BeeScriptCompilation), so that
            // Assembly.compiledAssemblyReferences reflects what was actually compiled. The api compatibility level is the
            // same for every assembly in a compilation (set in EditorBuildRules), so resolve a single pack from it.
#pragma warning disable CS0618
            var useNet10 = scriptAssemblies.Length > 0 && scriptAssemblies[0].CompilerOptions.ApiCompatibilityLevel == ApiCompatibilityLevel.NET;
#pragma warning restore CS0618
            var targetingPackDirectory = useNet10
                ? BCLExtensions.CoreCLRTargetingPackDirectory()
                : BCLExtensions.NetstandardTargetingPackDirectory();
            var targetingPackFiles = TargetingPackExtractor.GetAssembliesFromFrameworkList(targetingPackDirectory);
            var targetingPackReferences = Array.ConvertAll(targetingPackFiles.referenceAssemblies, p => p.MakeAbsolute().ToString());
            var targetingPackAnalyzers = Array.ConvertAll(targetingPackFiles.analyzers, p => p.MakeAbsolute().ToString());
            if (useNet10)
            {
                // Microsoft.NETCore.App.Ref provides the in-box source generators, such as System.Text.Json's
                string[] netCoreAppAnalyzers = Array.ConvertAll(
                    TargetingPackExtractor.GetAssembliesFromFrameworkList(NetCoreReferenceFinder.GetPackDirectory()).analyzers,
                    p => p.MakeAbsolute().ToString());
                string[] combinedAnalyzers = new string[targetingPackAnalyzers.Length + netCoreAppAnalyzers.Length];
                targetingPackAnalyzers.CopyTo(combinedAnalyzers, 0);
                netCoreAppAnalyzers.CopyTo(combinedAnalyzers, targetingPackAnalyzers.Length);
                targetingPackAnalyzers = combinedAnalyzers;
            }

            var physicalPaths = new Dictionary<string, string>();
            string GetPhysicalPath(string path)
            {
                if (!physicalPaths.TryGetValue(path, out var physicalPath))
                {
                    physicalPath = FileUtil.GetPhysicalPath(path);
                    physicalPaths.Add(path, physicalPath);
                }
                return physicalPath;
            }

            for (int i = 0; i < scriptAssemblies.Length; ++i)
            {
                var scriptAssembly = scriptAssemblies[i];

                var name = AssetPath.GetAssemblyNameWithoutExtension(scriptAssembly.Filename);
                var outputPath = scriptAssembly.FullPath;
                var sourceFiles = scriptAssembly.Files;
                var defines = scriptAssembly.Defines;
                var references = scriptAssembly.References;
                var compiledAssemblyReferences = new string[references.Length + targetingPackReferences.Length];
                for (int j = 0; j < references.Length; ++j)
                {
                    compiledAssemblyReferences[j] = GetPhysicalPath(references[j]);
                }
                targetingPackReferences.CopyTo(compiledAssemblyReferences, references.Length);

                var flags = AssemblyFlags.None;

                if ((scriptAssembly.Flags & sc.AssemblyFlags.EditorOnly) == sc.AssemblyFlags.EditorOnly)
                    flags |= AssemblyFlags.EditorAssembly;

                var compilerOptions = scriptAssembly.CompilerOptions;
                compilerOptions.ResponseFiles = scriptAssembly.GetResponseFiles();
                // inject analyzers
                var analyzerDllPaths = compilerOptions.RoslynAnalyzerDllPaths ?? Array.Empty<string>();
                var allAnalyzerDllPaths = new string[analyzerDllPaths.Length + targetingPackAnalyzers.Length];
                analyzerDllPaths.CopyTo(allAnalyzerDllPaths, 0);
                targetingPackAnalyzers.CopyTo(allAnalyzerDllPaths, analyzerDllPaths.Length);
                compilerOptions.RoslynAnalyzerDllPaths = allAnalyzerDllPaths;

                assemblies[i] = new Assembly(name,
                    outputPath,
                    sourceFiles,
                    defines,
                    null,
                    compiledAssemblyReferences,
                    flags,
                    compilerOptions,
                    scriptAssembly.RootNamespace);
            }

            var scriptAssemblyToAssembly = new Dictionary<ScriptAssembly, Assembly>();

            for (int i = 0; i < scriptAssemblies.Length; ++i)
                scriptAssemblyToAssembly.Add(scriptAssemblies[i], assemblies[i]);

            for (int i = 0; i < scriptAssemblies.Length; ++i)
            {
                var scriptAssembly = scriptAssemblies[i];
#pragma warning disable UAC2001 // Avoid Linq
                var assemblyReferences = scriptAssembly.ScriptAssemblyReferences.Select(a => scriptAssemblyToAssembly[a]).Where(a => !IsInternalPlugin(a.outputPath)).ToArray();
#pragma warning restore UAC2001

                assemblies[i].assemblyReferences = assemblyReferences;
            }


            return assemblies;
        }

        static bool IsInternalPlugin(string fullReference)
        {
            if (AssemblyHelper.IsInternalAssembly(fullReference))
            {
                if (!Modules.ModuleUtils.GetAdditionalReferencesForEditorCsharpProject().Contains(fullReference))
                    return true;
            }
            return false;
        }

        static int CompareAssemblyDefinitionPlatformByDisplayName(CustomScriptAssemblyPlatform p1, CustomScriptAssemblyPlatform p2)
        {
            return string.Compare(p1.DisplayName, p2.DisplayName, StringComparison.OrdinalIgnoreCase);
        }

        internal static string GetAssemblyNameFromScriptPath(EditorCompilation editorCompilation, string sourceFilePath)
        {
            try
            {
                var targetAssembly = editorCompilation.GetTargetAssembly(sourceFilePath);
                return targetAssembly.Name;
            }
            catch (Exception)
            {
                return null;
            }
        }

        internal static string GetAssemblyDefinitionFilePathFromAssemblyName(EditorCompilation editorCompilation, string assemblyName)
        {
            if (editorCompilation.TryFindCustomScriptAssemblyFromAssemblyName(assemblyName, out var customScriptAssembly))
            {
                return customScriptAssembly.FilePath;
            }

            return null;
        }

        internal static string GetAssemblyDefinitionFilePathFromAssemblyReference(EditorCompilation editorCompilation, string reference)
        {
            if (editorCompilation.TryFindCustomScriptAssemblyFromAssemblyReference(reference, out var customScriptAssembly))
            {
                return customScriptAssembly.FilePath;
            }

            return null;
        }

        internal static string GetAssemblyRootNamespaceFromScriptPath(EditorCompilation editorCompilation, string projectRootNamespace, string sourceFilePath)
        {
            try
            {
                var csa = editorCompilation.FindCustomScriptAssemblyFromScriptPath(sourceFilePath);
                return csa != null ? (csa.RootNamespace ?? projectRootNamespace) : projectRootNamespace;            }
            catch (Exception)
            {
                return null;
            }
        }

        internal static string GetAssemblyDefinitionFilePathFromScriptPath(EditorCompilation editorCompilation, string sourceFilePath)
        {
            if (editorCompilation.TryFindCustomScriptAssemblyFromScriptPath(sourceFilePath, out var customScriptAssembly))
            {
                return customScriptAssembly.FilePath;
            }

            return null;
        }

        public static void RequestScriptCompilation() => RequestScriptCompilation(RequestScriptCompilationOptions.None);
        public static void RequestScriptCompilation(RequestScriptCompilationOptions options) => EditorCompilationInterface.Instance.RequestScriptCompilation("Requested through public api", options);

        [RequiredByNativeCode]
        internal static void OnCodeOptimizationChanged(bool scriptDebugInfoEnabled)
        {
            if (codeOptimizationChanged != null)
            {
                codeOptimizationChanged(scriptDebugInfoEnabled ? CodeOptimization.Debug : CodeOptimization.Release);
            }
        }
    }
}
