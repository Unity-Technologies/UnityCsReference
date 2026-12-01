// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using Unity.BuildService;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.Compilation;
using UnityEngine;

namespace UnityEditor.Scripting.ScriptCompilation.MsBuild;

// A script project as of the last build of a configuration, as the build host reported it.
[Serializable]
class MsBuildProjectData
{
    public string name;
    public string projectFile;
    public string outputPath;
    public string rootNamespace;
    public string langVersion;
    public bool allowUnsafeBlocks;
    public bool isEditorOnly;
    public bool isTestAssembly;
    public string[] sourceFiles;
    public string[] defines;
    public string[] referencedAssemblyNames;
    public string[] referencePaths;
    public string[] analyzerPaths;
}

partial class MsBuildCompilation
{
    [Serializable]
    class ProjectDataFile
    {
        public MsBuildProjectData[] projects;
    }

    class ProjectDataSet
    {
        public MsBuildProjectData[] projects;
        public string json;
        public Dictionary<string, MsBuildProjectData> byName;
        public Dictionary<string, MsBuildProjectData> bySourceFile;
    }

    const string k_ProjectDataDirectory = "Library/MSBuild/ProjectData";
    const string k_BuildDirectory = "Library/MSBuild/";
    static readonly string[] k_PredefinedAssemblyNames =
    {
        "Assembly-CSharp",
        "Assembly-CSharp-firstpass",
        "Assembly-CSharp-Editor",
        "Assembly-CSharp-Editor-firstpass",
    };

    [AutoStaticsCleanupOnCodeReload]
    static bool s_NoProjectDataLogged;

    readonly Dictionary<CompileTarget, ProjectDataSet> m_ProjectData = new Dictionary<CompileTarget, ProjectDataSet>();

    // Keeps the last build's project data of the target, and saves it so it survives domain reloads and Editor restarts.
    // A host from before project data reports none, and the previous data is kept. A successful build without script
    // projects, as in a project without scripts, keeps an empty set.
    void UpdateProjectData(CompileTarget target, BuildResultMessage buildResult)
    {
        var outputDirectory = IsEditorTarget(target) ? k_EditorScriptAssembliesDirectory : k_PlayerScriptAssembliesDirectory;
        var projects = new List<MsBuildProjectData>();
        var scriptProjectCount = 0;
        foreach (var kv in buildResult.GetProjectResults())
        {
            var projectResult = kv.Value;
            if (!IsScriptAssemblyProject(projectResult))
                continue;

            scriptProjectCount++;
            if (!projectResult.HasProjectData)
                continue;

            projects.Add(new MsBuildProjectData
            {
                name = projectResult.AssemblyName,
                projectFile = projectResult.File,
                outputPath = Path.GetFullPath(Path.Combine(outputDirectory, projectResult.AssemblyName + ".dll")),
                rootNamespace = projectResult.RootNamespace,
                langVersion = projectResult.LangVersion,
                allowUnsafeBlocks = projectResult.AllowUnsafeBlocks,
                isEditorOnly = projectResult.UnityPlatformInclude == "Editor",
                isTestAssembly = projectResult.IsTestAssembly,
                sourceFiles = GetScriptSourceFiles(projectResult.GetSourceFiles()),
                defines = GetDefines(projectResult),
                referencedAssemblyNames = ToArray(projectResult.GetReferencedAssemblyNames()),
                referencePaths = ToArray(projectResult.GetReferencePaths()),
                analyzerPaths = ToArray(projectResult.GetAnalyzerPaths()),
            });
        }

        if (projects.Count == 0 && (scriptProjectCount > 0 || !buildResult.Success))
            return;

        if (!IsEditorTarget(target))
            SaveLastPlayerProjectDataTarget(target, _inflightBuildTarget);

        projects.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        var json = JsonUtility.ToJson(new ProjectDataFile { projects = projects.ToArray() });
        var previous = GetProjectDataSet(target);
        if (previous != null && previous.json == json)
            return;

        m_ProjectData[target] = CreateProjectDataSet(projects.ToArray(), json);
        try
        {
            Directory.CreateDirectory(k_ProjectDataDirectory);
            File.WriteAllText(GetProjectDataPath(target), json);
        }
        catch (IOException e)
        {
            Debug.LogWarning($"Could not save the MSBuild project data: {e.Message}");
        }
    }

    static string[] GetDefines(ProjectResultMessage projectResult)
    {
        var defines = new List<string>();
        foreach (var define in projectResult.GetDefineConstants())
        {
            var trimmed = define.Trim();
            if (trimmed.Length > 0 && !defines.Contains(trimmed))
                defines.Add(trimmed);
        }
        return defines.ToArray();
    }

    // Null until the target has been built with a host that reports project data.
    public MsBuildProjectData[] GetProjectData(CompileTarget target) => GetProjectDataSet(target)?.projects;

    public MsBuildProjectData FindProjectByName(CompileTarget target, string assemblyName)
    {
        var dataSet = GetProjectDataSet(target);
        if (dataSet == null || string.IsNullOrEmpty(assemblyName))
            return null;

        var name = assemblyName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            ? assemblyName.Substring(0, assemblyName.Length - 4)
            : assemblyName;
        return dataSet.byName.TryGetValue(name, out var project) ? project : null;
    }

    public MsBuildProjectData FindProjectBySourceFile(CompileTarget target, string scriptPath)
    {
        var dataSet = GetProjectDataSet(target);
        if (dataSet == null || string.IsNullOrEmpty(scriptPath))
            return null;

        return dataSet.bySourceFile.TryGetValue(ToProjectDataPath(scriptPath), out var project) ? project : null;
    }

    // The project that compiled the script in the last Editor build. Otherwise, as with Bee, the asmdef that owns the folder
    // (a new script, a localization .po file), and outside one the predefined assembly from the legacy lookup.
    public EditorCompilation.TargetAssemblyInfo GetTargetAssembly(string scriptPath)
    {
        var project = FindProjectBySourceFile(GetEditorProjectDataTarget(), scriptPath);
        if (project != null)
        {
            return new EditorCompilation.TargetAssemblyInfo
            {
                Name = project.name + ".dll",
                Flags = project.isEditorOnly ? AssemblyFlags.UserAssembly | AssemblyFlags.EditorOnly : AssemblyFlags.UserAssembly,
            };
        }

        var customScriptAssembly = FindCustomScriptAssemblyFromScriptPath(scriptPath);
        if (customScriptAssembly != null)
        {
            return new EditorCompilation.TargetAssemblyInfo
            {
                Name = customScriptAssembly.Name + ".dll",
                Flags = customScriptAssembly.AssemblyFlags & (AssemblyFlags.UserAssembly | AssemblyFlags.EditorOnly),
            };
        }

        return EditorCompilationInterface.Instance.GetTargetAssembly(scriptPath);
    }

    // Null when the project sets none: the .NET SDK then defaults RootNamespace to the project file name.
    public static string GetRootNamespace(MsBuildProjectData project)
    {
        if (string.IsNullOrEmpty(project.rootNamespace))
            return null;

        var projectName = Path.GetFileNameWithoutExtension(project.projectFile ?? string.Empty).Replace(' ', '_');
        return project.rootNamespace == projectName ? null : project.rootNamespace;
    }

    // The projects of the last build, not a prediction from asmdefs. Player projects come from the last player build for the
    // active build target. Before one, they are the Editor build's projects that are not editor-only, with the Editor's
    // defines and references.
    public ProjectInfo[] GetProjects(ProjectTarget projectTarget)
    {
        var forPlayer = projectTarget != ProjectTarget.Editor;
        var projects = SelectProjects(forPlayer, projectTarget == ProjectTarget.Player, "GetProjects", "projects", out var allProjects);
        if (projects == null)
            return Array.Empty<ProjectInfo>();

        var projectNames = GetProjectNames(allProjects);
        var result = new ProjectInfo[projects.Length];
        for (int i = 0; i < projects.Length; i++)
        {
            var project = projects[i];
            result[i] = new ProjectInfo(
                project.name,
                project.projectFile,
                GetOutputPath(project, forPlayer),
                project.isEditorOnly,
                (string[])project.defines.Clone(),
                Array.ConvertAll(project.sourceFiles, ToLogicalPath),
                GetCompiledReferencePaths(project, projectNames),
                (string[])project.referencedAssemblyNames.Clone());
        }
        return result;
    }

    // Transitional data for the obsolete CompilationPipeline.GetAssemblies, from the same projects as GetProjects.
    public UnityEditor.Compilation.Assembly[] GetAssemblies(AssembliesType assembliesType)
    {
        var forPlayer = assembliesType != AssembliesType.Editor;
        var projects = SelectProjects(forPlayer, assembliesType == AssembliesType.PlayerWithoutTestAssemblies, "GetAssemblies", "assemblies", out var allProjects);
        if (projects == null)
            return Array.Empty<UnityEditor.Compilation.Assembly>();

        var projectNames = GetProjectNames(allProjects);
        var assemblies = new UnityEditor.Compilation.Assembly[projects.Length];
        var assembliesByName = new Dictionary<string, UnityEditor.Compilation.Assembly>(StringComparer.Ordinal);
        for (int i = 0; i < projects.Length; i++)
        {
            var project = projects[i];
            var compilerOptions = new ScriptCompilerOptions
            {
                AllowUnsafeCode = project.allowUnsafeBlocks,
                RoslynAnalyzerDllPaths = project.analyzerPaths,
                LanguageVersion = project.langVersion,
            };

            assemblies[i] = new UnityEditor.Compilation.Assembly(
                project.name,
                GetRelativeOutputPath(project, forPlayer),
                Array.ConvertAll(project.sourceFiles, ToLogicalPath),
                project.defines,
                Array.Empty<UnityEditor.Compilation.Assembly>(),
                GetCompiledReferencePaths(project, projectNames),
                project.isEditorOnly ? UnityEditor.Compilation.AssemblyFlags.EditorAssembly : UnityEditor.Compilation.AssemblyFlags.None,
                compilerOptions,
                GetAssemblyRootNamespace(project));
            assembliesByName[project.name] = assemblies[i];
        }

        for (int i = 0; i < projects.Length; i++)
        {
            var references = new List<UnityEditor.Compilation.Assembly>();
            foreach (var referencedName in projects[i].referencedAssemblyNames)
            {
                if (assembliesByName.TryGetValue(referencedName, out var reference))
                    references.Add(reference);
            }
            assemblies[i].assemblyReferences = references.ToArray();
        }

        return assemblies;
    }

    // Null before any build with project data. Callers such as Burst ask during every player build, so the Editor log notes
    // it once per domain reload, not the Console.
    MsBuildProjectData[] SelectProjects(bool forPlayer, bool withoutTestAssemblies, string queryName, string resultName, out MsBuildProjectData[] allProjects)
    {
        var target = (forPlayer ? GetPlayerProjectDataTarget() : null) ?? GetEditorProjectDataTarget();
        allProjects = GetProjectData(target);
        if (allProjects == null)
        {
            if (!s_NoProjectDataLogged)
            {
                s_NoProjectDataLogged = true;
                Console.WriteLine($"[ScriptCompilation] CompilationPipeline.{queryName} returned no {resultName} because no MSBuild project data is available yet. The data is available after scripts are compiled.");
            }
            return null;
        }

        var selected = new List<MsBuildProjectData>(allProjects.Length);
        foreach (var project in allProjects)
        {
            if ((forPlayer && project.isEditorOnly) || (withoutTestAssemblies && (project.isTestAssembly || IsTestFrameworkProject(project))))
                continue;
            selected.Add(project);
        }
        return selected.ToArray();
    }

    // As in CustomScriptAssembly.IsCompatibleWith, players without test assemblies leave out the test framework too.
    bool IsTestFrameworkProject(MsBuildProjectData project) =>
        TryGetCustomScriptAssemblyFromName(project.name, out var csa, out _)
        && csa.DefineConstraints != null
        && Array.IndexOf(csa.DefineConstraints, "UNITY_TESTS_FRAMEWORK") >= 0;

    static HashSet<string> GetProjectNames(MsBuildProjectData[] projects)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var project in projects)
        {
            names.Add(project.name);
        }
        return names;
    }

    // Project-relative, as the legacy pipeline reports Assembly.outputPath
    static string GetRelativeOutputPath(MsBuildProjectData project, bool forPlayer) =>
        (forPlayer ? k_PlayerScriptAssembliesDirectory : k_EditorScriptAssembliesDirectory) + "/" + project.name + ".dll";

    static string GetOutputPath(MsBuildProjectData project, bool forPlayer) =>
        Path.GetFullPath(Path.Combine(forPlayer ? k_PlayerScriptAssembliesDirectory : k_EditorScriptAssembliesDirectory, project.name + ".dll"));

    // The resolved references that are not other projects, which are reported by name.
    static string[] GetCompiledReferencePaths(MsBuildProjectData project, HashSet<string> projectNames)
    {
        var referencePaths = new List<string>(project.referencePaths.Length);
        foreach (var referencePath in project.referencePaths)
        {
            if (!projectNames.Contains(Path.GetFileNameWithoutExtension(referencePath)))
                referencePaths.Add(referencePath);
        }
        return referencePaths.ToArray();
    }

    // The last player build for the active build target. Null before any such player build with project data.
    CompileTarget? GetPlayerProjectDataTarget()
    {
        var lastPlayerTarget = LoadLastPlayerProjectDataTarget(EditorUserBuildSettings.activeBuildTarget);
        return lastPlayerTarget != null && GetProjectDataSet(lastPlayerTarget.Value) != null ? lastPlayerTarget : null;
    }

    static string LastPlayerProjectDataTargetPath => Path.Combine(k_ProjectDataDirectory, "LastPlayerTarget.txt");

    static void SaveLastPlayerProjectDataTarget(CompileTarget target, BuildTarget buildTarget)
    {
        try
        {
            Directory.CreateDirectory(k_ProjectDataDirectory);
            File.WriteAllLines(LastPlayerProjectDataTargetPath, new[] { target.ToString(), buildTarget.ToString() });
        }
        catch (IOException)
        {
            // Without it, player queries fall back to the Editor build's projects
        }
    }

    static CompileTarget? LoadLastPlayerProjectDataTarget(BuildTarget activeBuildTarget)
    {
        try
        {
            if (!File.Exists(LastPlayerProjectDataTargetPath))
                return null;

            var lines = File.ReadAllLines(LastPlayerProjectDataTargetPath);
            return lines.Length == 2 &&
                Enum.TryParse<CompileTarget>(lines[0], out var target) &&
                Enum.TryParse<BuildTarget>(lines[1], out var buildTarget) &&
                buildTarget == activeBuildTarget
                ? target
                : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    // The configuration the Editor loads its assemblies from, falling back to the other one if it hasn't been built.
    public CompileTarget GetEditorProjectDataTarget()
    {
        var current = CompilationPipeline.codeOptimization == CodeOptimization.Debug
            ? CompileTarget.EditorDebug
            : CompileTarget.EditorRelease;
        if (GetProjectDataSet(current) != null)
            return current;

        var other = current == CompileTarget.EditorDebug ? CompileTarget.EditorRelease : CompileTarget.EditorDebug;
        return GetProjectDataSet(other) != null ? other : current;
    }

    ProjectDataSet GetProjectDataSet(CompileTarget target)
    {
        if (m_ProjectData.TryGetValue(target, out var dataSet))
            return dataSet;

        dataSet = LoadProjectDataSet(target);
        m_ProjectData[target] = dataSet;
        return dataSet;
    }

    static ProjectDataSet LoadProjectDataSet(CompileTarget target)
    {
        var path = GetProjectDataPath(target);
        if (!File.Exists(path))
            return null;

        try
        {
            var json = File.ReadAllText(path);
            var file = JsonUtility.FromJson<ProjectDataFile>(json);
            return file?.projects != null ? CreateProjectDataSet(file.projects, json) : null;
        }
        catch (Exception e) when (e is IOException || e is ArgumentException)
        {
            return null;
        }
    }

    static ProjectDataSet CreateProjectDataSet(MsBuildProjectData[] projects, string json)
    {
        var dataSet = new ProjectDataSet
        {
            projects = projects,
            json = json,
            byName = new Dictionary<string, MsBuildProjectData>(StringComparer.Ordinal),
            bySourceFile = new Dictionary<string, MsBuildProjectData>(StringComparer.OrdinalIgnoreCase),
        };
        foreach (var project in projects)
        {
            dataSet.byName.TryAdd(project.name, project);
            foreach (var sourceFile in project.sourceFiles)
            {
                dataSet.bySourceFile.TryAdd(ToProjectDataPath(sourceFile), project);
            }
        }
        return dataSet;
    }

    static string GetProjectDataPath(CompileTarget target) => Path.Combine(k_ProjectDataDirectory, target + ".json");

    // Source files are reported as full physical paths; scripts are usually asked for by project-relative or package path.
    static string ToProjectDataPath(string path) => ToProjectFullPath(FileUtil.GetPhysicalPath(path)).Replace('\\', '/');

    // Leaves out sources the build generates, such as GeneratedPackageAttributes.cs, as the legacy pipeline reports scripts only.
    static string[] GetScriptSourceFiles(IReadOnlyList<string> sourceFiles)
    {
        var buildDirectory = GetProjectDirectory().Replace('\\', '/') + "/" + k_BuildDirectory;
        var scripts = new List<string>(sourceFiles.Count);
        foreach (var sourceFile in sourceFiles)
        {
            if (!sourceFile.Replace('\\', '/').StartsWith(buildDirectory, StringComparison.OrdinalIgnoreCase))
                scripts.Add(sourceFile);
        }
        return scripts.ToArray();
    }

    // As in the legacy pipeline: project-relative, and Packages/<name>/... for package files.
    static string ToLogicalPath(string path)
    {
        var logicalPath = FileUtil.GetLogicalPath(path).Replace('\\', '/');
        var projectDirectory = GetProjectDirectory().Replace('\\', '/') + "/";
        return logicalPath.StartsWith(projectDirectory, StringComparison.OrdinalIgnoreCase)
            ? logicalPath.Substring(projectDirectory.Length)
            : logicalPath;
    }

    // As in EditorBuildRules: predefined assemblies use the project's root namespace, the others their own.
    string GetAssemblyRootNamespace(MsBuildProjectData project) =>
        Array.IndexOf(k_PredefinedAssemblyNames, project.name) >= 0
            ? EditorSettings.projectGenerationRootNamespace
            : GetProjectRootNamespace(project);

    // The converter writes an empty RootNamespace both for an asmdef without one and for "rootNamespace": "", which the
    // legacy pipeline tells apart, so the asmdef's value is used when the project sets none.
    public string GetProjectRootNamespace(MsBuildProjectData project) =>
        GetRootNamespace(project) ?? (TryGetTargetAssemblyFromName(project.name, out var targetAssembly, out _) ? targetAssembly.RootNamespace : null);
}
