// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Unity.BuildService;
using Unity.Collections;
using Unity.ProjectAuditor.Editor.AssemblyUtils;
using Unity.ProjectAuditor.Editor.CodeAnalysis;
using Unity.ProjectAuditor.Editor.Core;
using Unity.ProjectAuditor.Editor.Utils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;
using UnityEditor.Scripting.ScriptCompilation.MsBuild;
using UnityEngine;
using PropertyDefinition = Unity.ProjectAuditor.Editor.Core.PropertyDefinition;
using ThreadPriority = System.Threading.ThreadPriority;

namespace Unity.ProjectAuditor.Editor.Modules
{
    enum AssemblyProperty
    {
        ReadOnly = 0,
        CodeLocation,
        Status,
        Num
    }

    enum PrecompiledAssemblyProperty
    {
        RoslynAnalyzer = 0,
        TargetFramework,
        Num
    }

    internal enum CodeProperty
    {
        Assembly = 0,
        CodeLocation,
        PerformanceCritical,
        GeneratedSource,
        Num
    }

    enum CompilerMessageProperty
    {
        Code = 0,
        Assembly,
        CodeLocation,
        Num
    }

    internal enum ObsoleteApiProperty
    {
        Recommendation,
        AutoUpgradable,
        WarningSince,
        ErrorSince,
        RemovedIn,
        ObsoleteSince,
        Num
    };

    class CodeModule : ModuleWithAnalyzers<CodeModuleAnalyzer>
    {
        static readonly IssueLayout k_AssemblyLayout = new IssueLayout
        {
            Category = IssueCategory.Assembly,
            Properties = new[]
            {
                new PropertyDefinition { Type = PropertyType.LogLevel, Name = "Log Level"},
                new PropertyDefinition { Type = PropertyType.Description, Name = "Name", MaxAutoWidth = 800},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(AssemblyProperty.Status), Format = PropertyFormat.String, Name = "Status"},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(AssemblyProperty.ReadOnly), Format = PropertyFormat.Bool, Name = "Read Only", IsDefaultGroup = true},
                new PropertyDefinition { Type = PropertyType.Path, Name = "Asmdef Path"},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(AssemblyProperty.CodeLocation), Format = PropertyFormat.String, Name = "Location", LongName = "Code Location" },
            }
        };

        static readonly IssueLayout k_PrecompiledAssemblyLayout = new IssueLayout
        {
            Category = IssueCategory.PrecompiledAssembly,
            Properties = new[]
            {
                new PropertyDefinition { Type = PropertyType.Description, Name = "Name"},
                new PropertyDefinition { Type = PropertyType.Directory, Name = "Path", IsDefaultGroup = true},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(PrecompiledAssemblyProperty.RoslynAnalyzer), Format = PropertyFormat.Bool, Name = "Roslyn Analyzer"},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(PrecompiledAssemblyProperty.TargetFramework), Format = PropertyFormat.String, Name = "Target Framework"},
            }
        };

        internal static readonly IssueLayout k_IssueLayout = new IssueLayout
        {
            Category = IssueCategory.Code,
            Properties = new[]
            {
                new PropertyDefinition { Type = PropertyType.Description, Name = "Issue", LongName = "Issue description", MaxAutoWidth = 800 },
                new PropertyDefinition { Type = PropertyType.Id, Name = "ID", LongName = "Rule ID"},
                new PropertyDefinition { Type = PropertyType.Severity, Format = PropertyFormat.String, Name = "Severity"},
                new PropertyDefinition { Type = PropertyType.Areas, Name = "Areas", LongName = "The areas the issue might have an impact on"},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(CodeProperty.CodeLocation), Format = PropertyFormat.String, Name = "Location", LongName = "Code Location" },
                new PropertyDefinition { Type = PropertyType.Filename, Name = "Filename", LongName = "Filename and line number"},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(CodeProperty.Assembly), Format = PropertyFormat.String, Name = "Assembly", LongName = "Managed Assembly name" },
                new PropertyDefinition { Type = PropertyType.Descriptor, Name = "Descriptor", IsDefaultGroup = true},
                new PropertyDefinition { Type = PropertyType.IsIgnored, Name = "Ignored", IsHidden = true},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(CodeProperty.GeneratedSource), Format = PropertyFormat.Bool, Name = "Generated", IsHidden = true},
            }
        };

        static readonly IssueLayout k_CompilerMessageLayout = new IssueLayout
        {
            Category = IssueCategory.CodeCompilerMessage,
            Properties = new[]
            {
                new PropertyDefinition { Type = PropertyType.LogLevel, Name = "Log Level"},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(CompilerMessageProperty.Code), Format = PropertyFormat.String, Name = "ID", IsDefaultGroup = true},
                new PropertyDefinition { Type = PropertyType.Description, Format = PropertyFormat.String, Name = "Message", LongName = "Compiler Message"},
                new PropertyDefinition { Type = PropertyType.Filename, Name = "Filename", LongName = "Filename and line number"},
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(CompilerMessageProperty.Assembly), Format = PropertyFormat.String, Name = "Assembly", LongName = "Managed Assembly name" },
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(CompilerMessageProperty.CodeLocation), Format = PropertyFormat.String, Name = "Location", LongName = "Code Location" },
                new PropertyDefinition { Type = PropertyType.Path, Name = "Full Path"},
            }
        };

        static readonly IssueLayout k_ObsoleteApiLayout = new IssueLayout
        {
            Category = IssueCategory.ObsoleteAPI,
            Properties =
            [
                new PropertyDefinition { Type = PropertyType.Description, Name = "Issue", LongName = "Issue description", MaxAutoWidth = 800 },
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(ObsoleteApiProperty.AutoUpgradable), Format = PropertyFormat.Bool, Name = "Upgradable", LongName = "Automatically upgradable" },
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(ObsoleteApiProperty.ObsoleteSince), Format = PropertyFormat.String, Name = "Obsolete", LongName = "Obsolete since version", IsDefaultGroup = true },
                new PropertyDefinition { Type = PropertyTypeUtil.FromCustom(ObsoleteApiProperty.RemovedIn), Format = PropertyFormat.String, Name = "Removed", LongName = "Removed in version" }
            ]
        };

        List<OpCode> m_OpCodes;
        List<int>[] m_OpCodeAnalyzers = new List<int>[ushort.MaxValue];
        List<CodeModuleInstructionAnalyzer> m_CodeAnalyzers;
        List<CodeModulePrecompiledAssemblyAnalyzer> m_PrecompiledAssemblyAnalyzers;
        List<CodeModuleCompilerMessageAnalyzer> m_CompilerMessageAnalyzers;

        Thread m_AssemblyAnalysisThread;

        const string k_FailedToCompileStatus = "Failed to compile";
        const string kUnknownTargetFramework = "Unknown";
        const string kEditorReferenceAssemblyTargetFramework = "Editor Reference Assembly";

        string m_EditorContentsPath;

        public override string Name => "Code";

        // Match a whole "word", starting with UDR and ending with exactly 4 digits, e.g. UDR1234
        static readonly Regex s_RegEx = new Regex(@"\bUAL\d{4}\b");

        // Only IDs of this shape can be written to the globalconfig without corrupting it
        static readonly Regex s_DiagnosticIdRegEx = new Regex(@"^[A-Za-z]+\d+\z");

        static readonly char[] k_LineSeparators = { '\r', '\n' };

        public override IReadOnlyCollection<IssueLayout> SupportedLayouts => new IssueLayout[]
        {
            k_IssueLayout,
            k_AssemblyLayout,
            k_PrecompiledAssemblyLayout,
            k_CompilerMessageLayout,
            k_ObsoleteApiLayout
        };

        public override void Initialize()
        {
            base.Initialize();

            RoslynAnalyzerAssetWatcher.Initialize();
            RoslynDiagnosticsLibrary.EnsureLoaded();

#pragma warning disable UAC2001 // Avoid Linq
            m_OpCodes = new List<OpCode>(GetAnalyzers().OfType<CodeModuleInstructionAnalyzer>().Select(a => a.opCodes).SelectMany(c => c).Distinct());
#pragma warning restore UAC2001
        }

        // Compiles all scripts using an MSBuild analysis configuration ("Analysis" for the editor target, or
        // "<Target>+Analysis" for a player target) and returns a report of the compiler messages produced.
        static Task<MsBuildCompilation.CompilationMessages> RequestCompilationAsync(string analysisConfiguration, int parentProgressId, CancellationToken cancellationToken)
        {
            if (!MsBuildCompilationInterface.IsEnabled())
                throw new InvalidOperationException($"{nameof(RequestCompilationAsync)} is only supported when the MSBuild compilation pipeline is enabled.");

            static bool IsAnalysisConfiguration(string configuration) =>
                configuration is "Analysis" || (configuration is not null && configuration.EndsWith("+Analysis", StringComparison.Ordinal));

            if (!IsAnalysisConfiguration(analysisConfiguration))
            {
                throw new ArgumentException(
                    $"'{analysisConfiguration}' is not an analysis configuration. Expected \"Analysis\" or \"<Target>+Analysis\"; " +
                    "use RequestScriptCompilation() for a normal Editor compilation.", nameof(analysisConfiguration));
            }

            return MsBuildCompilationInterface.RequestAnalysisCompilationAsync(analysisConfiguration, parentProgressId, cancellationToken);
        }

        public override IEnumerator Audit(AnalysisParams analysisParams, IProgress progress)
        {
            if (m_Ids == null)
                throw new Exception("Descriptors Database not initialized.");

            // Kick off async Roslyn analyzer diagnostic loading
            // (overlaps the precompiled assembly analysis; blocks at RoslynDiagnosticsLibrary.IsLoaded()).
            RoslynDiagnosticsLibrary.EnsureLoaded();

            if (m_AssemblyAnalysisThread != null)
                m_AssemblyAnalysisThread.Join();

            var context = new AnalysisContext()
            {
                Params = analysisParams
            };

            var compatibleAnalyzers = GetCompatibleAnalyzers(analysisParams);
            m_CodeAnalyzers = new List<CodeModuleInstructionAnalyzer>();
            m_PrecompiledAssemblyAnalyzers = new List<CodeModulePrecompiledAssemblyAnalyzer>();
            m_CompilerMessageAnalyzers = new List<CodeModuleCompilerMessageAnalyzer>();
            foreach (var analyzer in compatibleAnalyzers)
            {
                if (analyzer is CodeModuleInstructionAnalyzer codeAnalyzer)
                    m_CodeAnalyzers.Add(codeAnalyzer);
                else if (analyzer is CodeModulePrecompiledAssemblyAnalyzer precompiledAssemblyAnalyzer)
                    m_PrecompiledAssemblyAnalyzers.Add(precompiledAssemblyAnalyzer);
                else if (analyzer is CodeModuleCompilerMessageAnalyzer compilerMessageAnalyzer)
                    m_CompilerMessageAnalyzers.Add(compilerMessageAnalyzer);
            }

            for (var i = 0; i < m_OpCodeAnalyzers.Length; i++)
                m_OpCodeAnalyzers[i] = null;
            foreach (var opCode in m_OpCodes)
            {
                var opCodeAnalyzers = new List<int>();
                for (int analyzerIndex = 0; analyzerIndex < m_CodeAnalyzers.Count; analyzerIndex++)
                {
                    if (m_CodeAnalyzers[analyzerIndex].opCodes.Contains(opCode))
                        opCodeAnalyzers.Add(analyzerIndex);
                }
                m_OpCodeAnalyzers[(ushort)opCode.Value] = opCodeAnalyzers;
            }

            m_EditorContentsPath = PathUtils.ReplaceSeparators(EditorApplication.applicationContentsPath);

            var precompiledAssemblyPaths = AssemblyInfoProvider.GetPrecompiledAssemblyPaths(PrecompiledAssemblyTypes.All);
            var precompiledAssemblyIssues = new List<ReportItem>(precompiledAssemblyPaths.Count);
            var onPrecompiledAssemblyIssueFoundInternal = new Action<ReportItem>(precompiledAssemblyIssues.Add);

            AsyncProgressState progressState = progress?.Start("Analyzing Precompiled Assemblies", precompiledAssemblyPaths.Count);

            long threadExecutionTimeMs = 0;
            var analysisSucceeded = true;

            // Analyze precompiled assemblies
            m_AssemblyAnalysisThread = new Thread(() =>
            {
                var startTime = DateTime.UtcNow;
                try
                {
                    AnalyzePrecompiledAssemblies(analysisParams, precompiledAssemblyPaths, onPrecompiledAssemblyIssueFoundInternal, progress, progressState);
                }
                catch (Exception e)
                {
                    analysisSucceeded = false;
                    Debug.LogError($"[{ProjectAuditor.DisplayName}] Precompiled assembly analysis failed: {e}");
                }
                threadExecutionTimeMs += (long)(DateTime.UtcNow - startTime).TotalMilliseconds;
            });
            m_AssemblyAnalysisThread.Name = "Precompiled Assembly Analysis";
            m_AssemblyAnalysisThread.Priority = ThreadPriority.BelowNormal;
            m_AssemblyAnalysisThread.Start();

            // wait for thread
            while (m_AssemblyAnalysisThread.IsAlive)
                yield return new WaitForEndOfFrame();
            m_AssemblyAnalysisThread.Join();

            progress?.Clear(progressState);

            if (precompiledAssemblyIssues.Count > 0)
                analysisParams.OnIncomingIssues(precompiledAssemblyIssues);

            yield return null;

            // Ensure the roslyn info is loaded before we start analysis.
            while (!RoslynDiagnosticsLibrary.PollLoading())
                yield return new WaitForEndOfFrame();

            // find all roslyn analyzer DLLs by label
            var roslynAnalyzerGuids = AssetDatabase.FindAssets("l:RoslynAnalyzer");

            // report all roslyn analyzers as PrecompiledAssembly issues
            var roslynAnalyzerUniqueGuids = new HashSet<string>(roslynAnalyzerGuids);
            var roslynAnalyzerAssets = new List<string>(roslynAnalyzerUniqueGuids.Count);
            var roslynAnalyzerIssues = new List<ReportItem>(roslynAnalyzerUniqueGuids.Count);
            foreach (var roslynAnalyzerDllGuid in roslynAnalyzerUniqueGuids)
            {
                var roslynAnalyzerDllPath = AssetDatabase.GUIDToAssetPath(roslynAnalyzerDllGuid);

                // UUM-156937: the Unity MSBuild SDK already adds the NET analyzers (EnableNETAnalyzers)
                if (IsNetAnalyzer(roslynAnalyzerDllPath))
                    continue;

                roslynAnalyzerAssets.Add(roslynAnalyzerDllPath);

                var targetFramework = ReadTargetFramework(FileUtil.GetPhysicalPath(roslynAnalyzerDllPath));
                roslynAnalyzerIssues.Add((ReportItem)context.CreateInsight(
                    IssueCategory.PrecompiledAssembly,
                    Path.GetFileNameWithoutExtension(roslynAnalyzerDllPath))
                    .WithCustomProperties([true, string.IsNullOrEmpty(targetFramework) ? kUnknownTargetFramework : targetFramework])
                    .WithLocation(roslynAnalyzerDllPath));
            }
            analysisParams.OnIncomingIssues(roslynAnalyzerIssues);

            yield return null;

            // The MSBuild pipeline builds the whole project in a single out-of-band "Analysis" configuration
            // with the Roslyn analyzers already wired up, and reports their diagnostics directly. None of the
            // per-assembly AssemblyBuilder compilation below applies, so finish the module here.
            if (MsBuildCompilationInterface.IsEnabled())
            {
                yield return AuditWithMsBuild(context, analysisParams, progress, threadExecutionTimeMs, analysisSucceeded, roslynAnalyzerAssets);
                yield break;
            }

            var compilationPipeline = new AssemblyCompilation
            {
                OnAssemblyCompilationFinished = (compilationResult) =>
                {
                    analysisParams.OnIncomingIssues(ProcessCompilerMessages(context, compilationResult));
                },
                CodeOptimization = analysisParams.CodeOptimization,
                CodeAnalysisFlags = analysisParams.CodeAnalysisFlags,
                OwnerFlags = analysisParams.OwnerFlags,
                Platform = analysisParams.Platform,
                // TODO: reminder to add list of analyzers to metadata
                RoslynAnalyzers = roslynAnalyzerAssets.ToArray(),
                AssemblyNames = analysisParams.AssemblyNames
            };

            // Assembly compilation
            List<AssemblyInfo> compiledEditorAssemblyPaths = null;
            List<AssemblyInfo> compiledPlayerAssemblyPaths = null;
            yield return compilationPipeline.Compile(
                (editorPaths, playerPaths) => { compiledEditorAssemblyPaths = editorPaths; compiledPlayerAssemblyPaths = playerPaths; },
                progress);

            if ((analysisParams.CodeAnalysisFlags & CodeAnalysisFlags.Editor) != 0)
            {
                var editorCompilerIssues = ProcessEditorCompilerMessages(context);
                analysisParams.OnIncomingIssues(editorCompilerIssues);
            }

            if (analysisParams.AssemblyNames != null)
            {
#pragma warning disable UAC2001 // Avoid Linq
                compiledEditorAssemblyPaths = new List<AssemblyInfo>(compiledEditorAssemblyPaths.Where(a => Array.IndexOf(analysisParams.AssemblyNames, a.Name) != -1));
                compiledPlayerAssemblyPaths = new List<AssemblyInfo>(compiledPlayerAssemblyPaths.Where(a => Array.IndexOf(analysisParams.AssemblyNames, a.Name) != -1));
#pragma warning restore UAC2001
            }

            if (compiledEditorAssemblyPaths.Count > 0)
            {
#pragma warning disable UAC2001 // Avoid Linq
                var issues = compiledEditorAssemblyPaths.Select(assemblyInfo => (ReportItem)context.CreateInsight(IssueCategory.Assembly, assemblyInfo.Name)
#pragma warning restore UAC2001
                    .WithCustomProperties(
                    [
                        assemblyInfo.IsReadOnly,
                        assemblyInfo.GetTypeString()
                    ])
                    .WithLocation(assemblyInfo.AsmDefPath))
                    .ToArray();
                if (issues.Length > 0)
                    analysisParams.OnIncomingIssues(issues);
            }

            // Add these manually because they aren't actually compiled, even though they are part of the player (they are pre-compiled)
            if (compiledPlayerAssemblyPaths.Count > 0)
            {
#pragma warning disable UAC2001 // Avoid Linq
                var issues = compiledPlayerAssemblyPaths
                    .Where(assemblyInfo => assemblyInfo.IsUnityInternalAssembly)
                    .Select(assemblyInfo => (ReportItem)context.CreateInsight(IssueCategory.Assembly, assemblyInfo.Name)
                    .WithCustomProperties(
                    [
                        assemblyInfo.IsReadOnly,
                        assemblyInfo.GetTypeString()
                    ])
                    .WithLocation(assemblyInfo.AsmDefPath))
                    .ToArray();
#pragma warning restore UAC2001
                if (issues.Length > 0)
                    analysisParams.OnIncomingIssues(issues);
            }

            #pragma warning disable UAC2001 // Avoid Linq
            var assemblyInfos = compiledEditorAssemblyPaths.Concat(compiledPlayerAssemblyPaths)
                .Where(a => AssemblyPackageFilter(a, analysisParams)).ToArray();
            #pragma warning restore UAC2001

            if (progress?.IsCancelled ?? false)
            {
                analysisParams.OnModuleCompleted?.Invoke(Name, AnalysisResult.Cancelled, 0);
                yield break;
            }
            
            AsyncProgressState assemblyProgressState = progress?.Start("Analyzing Assemblies", assemblyInfos.Length);
#pragma warning disable UAC2001 // Avoid Linq
            // Process successfully compiled assemblies
            var localAssemblyInfos = assemblyInfos.Where(info => !info.IsReadOnly).ToArray();
            var readOnlyAssemblyInfos = assemblyInfos.Where(info => info.IsReadOnly).ToArray();
#pragma warning restore UAC2001
            var foundIssues = new List<ReportItem>();
            var onIssueFoundInternal = new Action<ReportItem>(foundIssues.Add);

            // .NET reference assemblies go first so they win over the same-named .NET Framework facades
            var assemblyDirectories = new List<string>(compilationPipeline.NetReferenceDirectories);
            assemblyDirectories.AddRange(AssemblyInfoProvider.GetPrecompiledAssemblyDirectories(PrecompiledAssemblyTypes.UserAssembly | PrecompiledAssemblyTypes.UnityEngine | PrecompiledAssemblyTypes.SystemAssembly));
            if ((analysisParams.CodeAnalysisFlags & CodeAnalysisFlags.Editor) != 0)
                assemblyDirectories.AddRange(AssemblyInfoProvider.GetPrecompiledAssemblyDirectories(PrecompiledAssemblyTypes.UnityEditor));
            assemblyDirectories.AddRange(compilationPipeline.ResponseFileReferenceDirectories);

            yield return null;

            // first phase: analyze assemblies generated from editable scripts
            // second phase: analyze all remaining assemblies
            m_AssemblyAnalysisThread = new Thread(() =>
            {
                // Run analysis on the background thread
                var startTime = DateTime.UtcNow;

                try
                {
                    AnalyzeAssemblies(localAssemblyInfos, analysisParams, assemblyDirectories, onIssueFoundInternal, progress, assemblyProgressState);
                    AnalyzeAssemblies(readOnlyAssemblyInfos, analysisParams, assemblyDirectories, onIssueFoundInternal, progress, assemblyProgressState);
                }
                catch (Exception e)
                {
                    analysisSucceeded = false;
                    Debug.LogError($"[{ProjectAuditor.DisplayName}] Assembly analysis failed: {e}");
                }

                threadExecutionTimeMs += (long)(DateTime.UtcNow - startTime).TotalMilliseconds;
            });
            m_AssemblyAnalysisThread.Name = "Assembly Analysis";
            m_AssemblyAnalysisThread.Priority = ThreadPriority.BelowNormal;
            m_AssemblyAnalysisThread.Start();

            // wait for thread
            while (m_AssemblyAnalysisThread.IsAlive)
                yield return new WaitForEndOfFrame();
            m_AssemblyAnalysisThread.Join();

            // remove issues if platform does not match
            foundIssues.RemoveAll(i => i.Id.IsValid() &&
                !i.Id.GetDescriptor().IsSupported(analysisParams));

            compilationPipeline.Dispose();

            // workaround for empty 'relativePath' strings which are not all available when 'onIssueFoundInternal' is called
            if (foundIssues.Count > 0)
                analysisParams.OnIncomingIssues(foundIssues);

            progress?.Clear(assemblyProgressState);
            analysisParams.OnModuleCompleted?.Invoke(Name, analysisSucceeded ? AnalysisResult.Success : AnalysisResult.Failure, threadExecutionTimeMs);
        }

        // Matches AssemblyCompilation.AddNetReferenceDirectories for the builds the MSBuild pipeline runs
        static bool UsesNetReferences(AnalysisParams analysisParams)
        {
            if ((analysisParams.CodeAnalysisFlags & CodeAnalysisFlags.Editor) != 0 &&
                PlayerSettings.GetEditorAssembliesCompatibilityLevel() == EditorAssembliesCompatibilityLevel.NET)
                return true;

            return (analysisParams.CodeAnalysisFlags & CodeAnalysisFlags.Player) != 0 &&
                PlayerSettings.GetApiCompatibilityLevel(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(analysisParams.Platform))) == ApiCompatibilityLevel.NET;
        }

        // Runs the analysis compilation(s) through the MSBuild pipeline and reports the resulting diagnostics.
        // One build per requested target: "Analysis" for editor code, "<Platform>+Analysis" for player code.
        IEnumerator AuditWithMsBuild(AnalysisContext context, AnalysisParams analysisParams, IProgress progress, long threadExecutionTimeMs, bool analysisSucceeded, IReadOnlyCollection<string> roslynAnalyzerAssets)
        {
            var configurations = new List<(string Configuration, bool EditorAssemblies)>(2);
            if ((analysisParams.CodeAnalysisFlags & CodeAnalysisFlags.Editor) != 0)
                configurations.Add(("Analysis", true));
            if ((analysisParams.CodeAnalysisFlags & CodeAnalysisFlags.Player) != 0)
                configurations.Add(($"{analysisParams.Platform}+Analysis", false));

            WriteGlobalConfig();
            WriteAnalyzerProps(roslynAnalyzerAssets);

            // Code and assemblies shared by the editor and player builds are reported by both, so their
            // issues are merged and only reported once all builds are done.
            var issuesByKey = new Dictionary<string, ReportItem>();
            var mergedIssues = new List<ReportItem>();
            var compiledAssemblies = new Dictionary<string, (MsBuildCompilation.CompilationAssembly Assembly, bool EditorAssembly)>();

            using (var cancellationSource = new CancellationTokenSource())
            {
                foreach (var (configuration, editorAssemblies) in configurations)
                {
                    var analyzingText = configuration == "Analysis" ? "Editor" : "Player";
                    AsyncProgressState progressState = progress?.Start($"Analyzing {analyzingText} Code", 1);

                    // A busy pipeline rejects the request below, and rewriting the filter then would change the running build's selection.
                    if (!MsBuildCompilationInterface.Instance.IsCompiling())
                        WriteAssemblyFilterTargets(analysisParams.AssemblyNames);

                    var compilationTask = RequestCompilationAsync(configuration, progressState?.Id ?? -1, cancellationSource.Token);
                    while (!compilationTask.IsCompleted)
                    {
                        if ((progress?.IsCancelled ?? false) && !cancellationSource.IsCancellationRequested)
                            cancellationSource.Cancel();

                        // A blocking audit spins the main thread, so the compilation's continuations queued on it never run otherwise
                        if (analysisParams.Blocking)
                            (SynchronizationContext.Current as UnitySynchronizationContext)?.Exec();

                        yield return new WaitForEndOfFrame();
                    }

                    if (compilationTask.IsCanceled || (progress?.IsCancelled ?? false))
                    {
                        if (!(progress?.IsCancelled ?? false))
                            Debug.Log($"[{ProjectAuditor.DisplayName}] Code analysis was interrupted by a script compilation request. Analyze again once the compilation finishes.");
                        if (mergedIssues.Count > 0)
                            analysisParams.OnIncomingIssues(mergedIssues);
                        analysisParams.OnModuleCompleted?.Invoke(Name, AnalysisResult.Cancelled, threadExecutionTimeMs);
                        yield break;
                    }

                    if (compilationTask.IsFaulted)
                    {
                        Debug.LogError($"Project Auditor: '{configuration}' compilation failed: {compilationTask.Exception?.GetBaseException().Message}");
                        if (mergedIssues.Count > 0)
                            analysisParams.OnIncomingIssues(mergedIssues);
                        analysisParams.OnModuleCompleted?.Invoke(Name, AnalysisResult.Failure, threadExecutionTimeMs);
                        yield break;
                    }

                    // The build didn't run (e.g. a script compilation was already pending), so nothing was analyzed
                    var compilationMessages = compilationTask.Result;
                    if (!compilationMessages.Success && compilationMessages.Assemblies.Length == 0)
                    {
                        var reason = compilationMessages.Messages.Length > 0 ? compilationMessages.Messages[0].Msg.Message : string.Empty;
                        Debug.LogError($"Project Auditor: '{configuration}' compilation failed: {reason}");
                        if (mergedIssues.Count > 0)
                            analysisParams.OnIncomingIssues(mergedIssues);
                        analysisParams.OnModuleCompleted?.Invoke(Name, AnalysisResult.Failure, threadExecutionTimeMs);
                        yield break;
                    }

                    var errorCount = 0;
                    foreach (var compilationMessage in compilationTask.Result.Messages)
                    {
                        if (compilationMessage.Msg.MessageType == LogMessageType.Error)
                            ++errorCount;
                    }

                    if (errorCount > 0)
                        Debug.LogError($"Project Auditor: '{configuration}' compilation had {errorCount} error(s). See the Project Auditor report for details.");

                    foreach (var compiledAssembly in compilationTask.Result.Assemblies)
                        compiledAssemblies.TryAdd(compiledAssembly.OutputPath, (compiledAssembly, editorAssemblies));

                    var issues = new List<ReportItem>(compilationTask.Result.Assemblies.Length);
                    yield return AnalyzeCompilerMessages(context, compilationTask.Result, editorAssemblies, issues.Add);

                    foreach (var issue in issues)
                    {
                        var key = GetDeduplicationKey(issue);
                        if (issuesByKey.TryGetValue(key, out var existingIssue))
                        {
                            MergeIssues(existingIssue, issue);
                        }
                        else
                        {
                            issuesByKey.Add(key, issue);
                            mergedIssues.Add(issue);
                        }
                    }

                    progress?.Clear(progressState);
                    yield return null;
                }
            }

            yield return AttachCallTrees(analysisParams, compiledAssemblies, mergedIssues, progress);

            if (mergedIssues.Count > 0)
                analysisParams.OnIncomingIssues(mergedIssues);

            analysisParams.OnModuleCompleted?.Invoke(Name, analysisSucceeded ? AnalysisResult.Success : AnalysisResult.Failure, threadExecutionTimeMs);
        }

        // Roslyn diagnostics only have a file and a line, so the call graph comes from the published assemblies.
        // Each code issue gets the call tree of the innermost method whose sequence points cover its line.
        IEnumerator AttachCallTrees(AnalysisParams analysisParams, Dictionary<string, (MsBuildCompilation.CompilationAssembly Assembly, bool EditorAssembly)> compiledAssemblies, List<ReportItem> issues, IProgress progress)
        {
            AsyncProgressState progressState = progress?.Start($"Building Call Trees", compiledAssemblies.Values.Count);

            // The traversal runs on a worker, so everything it needs from Unity or from report items is read here
            var issuesByPath = new Dictionary<string, List<(ReportItem Issue, int Line, int Column)>>();
            foreach (var issue in issues)
            {
                if (issue.Category != IssueCategory.Code || issue.Line <= 0 || string.IsNullOrEmpty(issue.RelativePath))
                    continue;

                if (!issuesByPath.TryGetValue(issue.RelativePath, out var pathIssues))
                    issuesByPath.Add(issue.RelativePath, pathIssues = new List<(ReportItem, int, int)>());
                pathIssues.Add((issue, issue.Line, issue.Location.Column));
            }

            if (issuesByPath.Count == 0)
            {
                progress?.Clear(progressState);
                yield break;
            }

            // .NET reference assemblies go first so they win over the same-named .NET Framework facades
            var assemblyDirectories = new List<string>();
            if (UsesNetReferences(analysisParams))
#pragma warning disable CS0618 // GetSystemAssemblyDirectories is obsolete; it still returns the .NET reference assemblies the scan resolves against
                assemblyDirectories.AddRange(UnityEditor.Compilation.CompilationPipeline.GetSystemAssemblyDirectories(ApiCompatibilityLevel.NET));
#pragma warning restore CS0618
            assemblyDirectories.AddRange(AssemblyInfoProvider.GetPrecompiledAssemblyDirectories(PrecompiledAssemblyTypes.UserAssembly | PrecompiledAssemblyTypes.UnityEngine | PrecompiledAssemblyTypes.SystemAssembly | PrecompiledAssemblyTypes.UnityEditor));

            // An assembly shared by the Editor and Player builds is compiled once per build, with different defines
            var recordedCallsByAssembly = new Dictionary<string, HashSet<string>>();
            foreach (var (assembly, _) in compiledAssemblies.Values)
            {
                if (!recordedCallsByAssembly.TryAdd(assembly.Name, null))
                    recordedCallsByAssembly[assembly.Name] = new HashSet<string>();
            }

            var assembliesToScan = new List<(string Path, AssemblyInfo Info, HashSet<string> RecordedCalls)>();
            foreach (var (assembly, editorAssembly) in compiledAssemblies.Values)
            {
                // The MSBuild entry point project references every assembly but has no code of its own
                if (assembly.Name == "Main.EntryPoint" || !File.Exists(assembly.OutputPath))
                    continue;

                var assemblyInfo = AssemblyInfoProvider.GetAssemblyInfoFromAssemblyName(assembly.Name, editorAssembly, reportErrors: false);
                // Resolving symlinks is only safe on the main thread
                if (!string.IsNullOrEmpty(assemblyInfo.PackageResolvedPath))
                    assemblyInfo.PackageSymlinkResolvedPath ??= PathUtils.ReplaceSeparators(Unsupported.ResolveSymlinks(assemblyInfo.PackageResolvedPath));

                assemblyDirectories.Add(Path.GetDirectoryName(assembly.OutputPath));
                assembliesToScan.Add((assembly.OutputPath, assemblyInfo, recordedCallsByAssembly[assembly.Name]));
            }

            var innermostMethods = new Dictionary<ReportItem, ((int Lines, int Columns) Span, CallTreeNode Node)>();
            m_AssemblyAnalysisThread = new Thread(() =>
            {
                try
                {
                    using (var assemblyResolver = new DefaultAssemblyResolver())
                    {
                        foreach (var directory in assemblyDirectories)
                            assemblyResolver.AddSearchDirectory(directory);

                        foreach (var (assemblyPath, assemblyInfo, recordedCalls) in assembliesToScan)
                        {
                            if (AdvanceAsyncProgress(progress, progressState, assemblyInfo.Name) == false)
                                break;

                            RecordCalls(assemblyPath, assemblyInfo, analysisParams, assemblyResolver, progress, issuesByPath, innermostMethods, recordedCalls);
                        }
                    }
                }
                catch (Exception e)
                {
                    innermostMethods.Clear();
                    Debug.LogError($"[{ProjectAuditor.DisplayName}] Call tree analysis failed: {e}");
                }
            });
            m_AssemblyAnalysisThread.Name = "Call Tree Analysis";
            m_AssemblyAnalysisThread.Priority = ThreadPriority.BelowNormal;
            m_AssemblyAnalysisThread.Start();

            while (m_AssemblyAnalysisThread.IsAlive)
                yield return new WaitForEndOfFrame();
            m_AssemblyAnalysisThread.Join();

            if (!(progress?.IsCancelled ?? false))
            {
                foreach (var (issue, (_, node)) in innermostMethods)
                    issue.Dependencies = node;
            }

            progress?.Clear(progressState);
        }

        // Sequence point ends are exclusive. A diagnostic without a column is matched by line alone.
        static bool SequencePointContains(SequencePoint sequencePoint, int line, int column)
        {
            if (line < sequencePoint.StartLine || line > sequencePoint.EndLine)
                return false;

            if (column <= 0)
                return true;

            if (line == sequencePoint.StartLine && column < sequencePoint.StartColumn)
                return false;

            return line != sequencePoint.EndLine || column < sequencePoint.EndColumn;
        }

        // Runs on a worker thread: it must not call Unity APIs or read report items
        void RecordCalls(string assemblyPath, AssemblyInfo assemblyInfo, AnalysisParams analysisParams, IAssemblyResolver assemblyResolver, IProgress progress, Dictionary<string, List<(ReportItem Issue, int Line, int Column)>> issuesByPath, Dictionary<ReportItem, ((int Lines, int Columns) Span, CallTreeNode Node)> innermostMethods, HashSet<string> recordedCalls)
        {
            try
            {
                using (var assembly = AssemblyDefinition.ReadAssembly(assemblyPath,
                    new ReaderParameters { ReadSymbols = true, AssemblyResolver = assemblyResolver, MetadataResolver = new MetadataResolverWithCache(assemblyResolver) }))
                {
                    var resolvedPaths = new Dictionary<string, string>();
                    foreach (var typeDefinition in CodeAnalysis.MonoCecilHelper.AggregateAllTypeDefinitions(assembly.MainModule.Types))
                    {
                        var isPerformanceCriticalType = IsPerformanceCriticalType(typeDefinition);
                        foreach (var methodDefinition in typeDefinition.Methods)
                        {
                            if (progress?.IsCancelled ?? false)
                                return;

                            if (!methodDefinition.HasBody || !methodDefinition.DebugInformation.HasSequencePoints)
                                continue;

                            if (methodDefinition.DeclaringType.FullName.StartsWith("Unity.Burst.Editor.BurstDisassembler"))
                                continue;

                            var sequencePoints = methodDefinition.DebugInformation.SequencePoints;
                            if (!GeneratedCodePathFilter(sequencePoints[0].Document.Url, analysisParams.OwnerFlags))
                                continue;

                            var isPerformanceCriticalContext = isPerformanceCriticalType && IsPerformanceCriticalMethod(methodDefinition);

                            CallTreeNode node = null;
                            foreach (var sequencePoint in sequencePoints)
                            {
                                if (sequencePoint.IsHidden)
                                    continue;

                                var url = sequencePoint.Document.Url;
                                if (!resolvedPaths.TryGetValue(url, out var relativePath))
                                    resolvedPaths.Add(url, relativePath = AssemblyInfoProvider.ResolveAssetPath(assemblyInfo, url));

                                if (!issuesByPath.TryGetValue(relativePath, out var pathIssues))
                                    continue;

                                foreach (var (issue, line, column) in pathIssues)
                                {
                                    if (!SequencePointContains(sequencePoint, line, column))
                                        continue;

                                    // A lambda on the same line as its enclosing statement is only told apart by its columns
                                    var span = (Lines: sequencePoint.EndLine - sequencePoint.StartLine, Columns: sequencePoint.EndLine == sequencePoint.StartLine ? sequencePoint.EndColumn - sequencePoint.StartColumn : 0);
                                    if (innermostMethods.TryGetValue(issue, out var innermost) && innermost.Span.CompareTo(span) <= 0)
                                        continue;

                                    node ??= new CallTreeNode(methodDefinition)
                                    {
                                        PerfCriticalContext = isPerformanceCriticalContext,
                                        Location = new Location(() => AssemblyInfoProvider.ResolveAssetPath(assemblyInfo, url), sequencePoint.StartLine)
                                    };
                                    innermostMethods[issue] = (span, node);
                                }
                            }

                            var lastSequencePointIndex = 0;
                            foreach (var instruction in methodDefinition.Body.Instructions)
                            {
                                if (instruction.OpCode != OpCodes.Call && instruction.OpCode != OpCodes.Callvirt)
                                    continue;

                                var callee = (MethodReference)instruction.Operand;

                                // A variant of the assembly that was already scanned recorded this call site
                                if (recordedCalls != null && !recordedCalls.Add($"{methodDefinition.FastFullName()}|{instruction.Offset}|{callee.FastFullName()}"))
                                    continue;

                                // instructions and sequence points are in offset order
                                SequencePoint sequencePoint = null;
                                for (var i = lastSequencePointIndex; i < sequencePoints.Count; i++)
                                {
                                    if (instruction.Offset < sequencePoints[i].Offset)
                                        break;
                                    sequencePoint = sequencePoints[i];
                                    lastSequencePointIndex = i;
                                }

                                Location location = null;
                                if (sequencePoint != null)
                                {
                                    var documentUrl = sequencePoint.Document.Url;
                                    location = new Location(() => AssemblyInfoProvider.ResolveAssetPath(assemblyInfo, documentUrl), sequencePoint.IsHidden ? 0 : sequencePoint.StartLine);
                                }

                                analysisParams.DependencyCrawler.AddToCodeCache(callee, methodDefinition, location, isPerformanceCriticalContext);
                            }
                        }
                    }
                }
            }
            catch (FileNotFoundException ex)
            {
                // Failed to find the PDB file, log it and move on
                if (!assemblyInfo.IsUnityInternalAssembly)
                    Debug.LogWarning(ex.Message);
            }
        }

        static void MergeIssues(ReportItem existingIssue, ReportItem otherIssue)
        {
            switch (existingIssue.Category)
            {
                case IssueCategory.Assembly:
                    MergeCodeLocation(existingIssue, otherIssue, AssemblyProperty.CodeLocation);
                    MergeAssemblyIssues(existingIssue, otherIssue);
                    break;
                case IssueCategory.CodeCompilerMessage:
                    MergeCodeLocation(existingIssue, otherIssue, CompilerMessageProperty.CodeLocation);
                    break;
                default:
                    MergeCodeLocation(existingIssue, otherIssue, CodeProperty.CodeLocation);
                    break;
            }
        }

        static void MergeCodeLocation<T>(ReportItem existingIssue, ReportItem otherIssue, T property) where T : struct
        {
            var existingLocation = existingIssue.GetCustomProperty(property);
            var otherLocation = otherIssue.GetCustomProperty(property);
            if (string.IsNullOrEmpty(otherLocation) || existingLocation == otherLocation)
                return;

            var mergedLocations = new HashSet<string>(existingLocation.Split(", ", StringSplitOptions.RemoveEmptyEntries));
            mergedLocations.UnionWith(otherLocation.Split(", ", StringSplitOptions.RemoveEmptyEntries));
            existingIssue.SetCustomProperty(property, string.Join(", ", mergedLocations));
        }

        // Keeps the worst status and the union of dependencies, so a failure in either build is preserved
        static void MergeAssemblyIssues(ReportItem existingIssue, ReportItem otherIssue)
        {
            if (SeverityRank(otherIssue.Severity) < SeverityRank(existingIssue.Severity))
            {
                existingIssue.Severity = otherIssue.Severity;
                existingIssue.SetCustomProperty(AssemblyProperty.Status, otherIssue.GetCustomProperty(AssemblyProperty.Status));
            }

            var dependencyNames = new List<string>();
            foreach (var dependencies in new[] { existingIssue.Dependencies, otherIssue.Dependencies })
            {
                for (var i = 0; dependencies != null && i < dependencies.NumChildren; ++i)
                {
                    var dependencyName = dependencies.GetChild(i).Name;
                    if (!dependencyNames.Contains(dependencyName))
                        dependencyNames.Add(dependencyName);
                }
            }

            existingIssue.Dependencies = new AssemblyDependencyNode(existingIssue.Description, dependencyNames);
        }

        // Lower is more severe. Default is treated as Moderate, as the descriptors do
        static int SeverityRank(Severity severity) => (int)(severity == Severity.Default ? Severity.Moderate : severity);

        // Needed if we analyze both Editor and Player, because some code will be shared between both
        static string GetDeduplicationKey(ReportItem issue)
        {
            return $"{issue.Category}|{issue.Id}|{issue.Description}|{issue.RelativePath}|{issue.Line}";
        }

        static void WriteGlobalConfig()
        {
            var globalConfigPath = Path.Combine(ProjectAuditor.ProjectPath, "Library", "ScriptAnalysis.globalconfig");
            File.WriteAllText(globalConfigPath, BuildGlobalConfig());
        }

        internal static string BuildGlobalConfig()
        {
            var globalConfig = new StringBuilder();
            globalConfig.Append(
                "is_global = true\n" +
                "global_level = -1\n" + // Rank below the project's own globalconfig files so user settings are preserved.
                "build_property.UnityEnableAutoStaticsCleanupAnalysis = true\n" +
                // Report the statics-cleanup diagnostics as warnings rather than the analyzer's
                // default Error severity, so that referenced assemblies still compile and dependent
                // assemblies don't cascade into CS0006 (missing metadata) failures.
                "dotnet_diagnostic.UAL0010.severity = warning\n" +
                "dotnet_diagnostic.UAL0011.severity = warning\n" +
                "dotnet_diagnostic.UAL0012.severity = warning\n" +
                "dotnet_diagnostic.UAL0013.severity = warning\n" +
                "dotnet_diagnostic.UAL0014.severity = warning\n");

            var suppressedDiagnostics = UserPreferences.BuildSuppressedDiagnosticsSet();

            // Enable all known code diagnostics, except those we have suppressed
            var diagnostics = RoslynDiagnosticsLibrary.Diagnostics;
            if (diagnostics != null)
            {
                foreach (var diagnostic in diagnostics)
                {
                    if (!suppressedDiagnostics.Contains(diagnostic.Id))
                        globalConfig.Append($"dotnet_diagnostic.{diagnostic.Id}.severity = warning\n");
                }
            }

            // Some analyzer rules are enabled by default, so suppressed ones must be switched off explicitly
            foreach (var id in suppressedDiagnostics)
            {
                if (s_DiagnosticIdRegEx.IsMatch(id))
                    globalConfig.Append($"dotnet_diagnostic.{id.ToUpperInvariant()}.severity = none\n");
            }

            return globalConfig.ToString();
        }

        // Feeds every analyzer found by label into the Analysis build, with warnings-as-errors switched off.
        static void WriteAnalyzerProps(IReadOnlyCollection<string> analyzerAssetPaths)
        {
            var propsPath = Path.Combine(ProjectAuditor.ProjectPath, "Library", "ScriptAnalysis.props");
            var responseFilePath = Path.Combine(ProjectAuditor.ProjectPath, "Library", "ScriptAnalysis.rsp");

            File.WriteAllText(responseFilePath, "-warnaserror-\n");

            var settings = new XmlWriterSettings { Indent = true, IndentChars = "  ", OmitXmlDeclaration = true };
            using (var writer = XmlWriter.Create(propsPath, settings))
            {
                writer.WriteComment(" This file is auto-generated. Do not edit ");
                writer.WriteStartElement("Project");

                // Imported after the project's own props, so a warning must never stop the analysis
                writer.WriteStartElement("PropertyGroup");
                writer.WriteElementString("TreatWarningsAsErrors", "false");
                writer.WriteElementString("WarningsAsErrors", string.Empty);
                // csc.rsp switches override TreatWarningsAsErrors; only a later response file overrides them
                writer.WriteElementString("CompilerResponseFile", "$(CompilerResponseFile);$(SolutionDir)Library/ScriptAnalysis.rsp");
                writer.WriteEndElement();

                writer.WriteStartElement("ItemGroup");
                writer.WriteAttributeString("Condition", "'$(IsEntryPointProject)' != 'true'");

                foreach (var assetPath in analyzerAssetPaths)
                {
                    var analyzerPath = PathUtils.ReplaceSeparators(Path.GetFullPath(FileUtil.GetPhysicalPath(assetPath)));

                    WriteAnalyzerPropsItem(writer, "Analyzer", analyzerPath);

                    foreach (var additionalFile in FindAnalyzerAdditionalFiles(analyzerPath))
                        WriteAnalyzerPropsItem(writer, "AdditionalFiles", additionalFile);
                }

                writer.WriteEndElement();
                writer.WriteEndElement();
            }
        }

        // Trims the entry point's references to the listed assemblies; MSBuild still builds what they reference.
        // Must sort after PackageProjectReferences.targets, which adds the package references it has to trim.
        static void WriteAssemblyFilterTargets(string[] assemblyNames)
        {
            var targetsPath = Path.Combine(ProjectAuditor.ProjectPath, "Library", "MSBuild", "GeneratedPropsTargets", "EntryPoint", "ScriptAnalysis.AssemblyFilter.targets");
            if (assemblyNames == null)
            {
                if (File.Exists(targetsPath))
                    File.Delete(targetsPath);
                return;
            }

            var targets = new StringBuilder();
            var settings = new XmlWriterSettings { Indent = true, IndentChars = "  ", OmitXmlDeclaration = true };
            using (var writer = XmlWriter.Create(targets, settings))
            {
                writer.WriteComment(" This file is auto-generated. Do not edit ");
                writer.WriteStartElement("Project");
                writer.WriteStartElement("ItemGroup");
                writer.WriteAttributeString("Condition", "'$(Configuration)' == 'Analysis' Or $(Configuration.EndsWith('+Analysis'))");

                foreach (var projectName in GetProjectNames(assemblyNames, FindEntryPointProjects(Path.GetDirectoryName(targetsPath))))
                {
                    writer.WriteStartElement("_ScriptAnalysisProjectReference");
                    writer.WriteAttributeString("Include", $"@(ProjectReference->WithMetadataValue('Filename', '{EscapeMsBuildItemValue(projectName)}'))");
                    writer.WriteEndElement();
                }

                writer.WriteStartElement("ProjectReference");
                writer.WriteAttributeString("Remove", "@(ProjectReference)");
                writer.WriteEndElement();

                writer.WriteStartElement("ProjectReference");
                writer.WriteAttributeString("Include", "@(_ScriptAnalysisProjectReference)");
                writer.WriteEndElement();

                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            // The build service re-evaluates every project importing a file that changes, so leave it untouched if equal.
            var content = targets.ToString();
            if (File.Exists(targetsPath) && File.ReadAllText(targetsPath) == content)
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(targetsPath));
            File.WriteAllText(targetsPath, content);
        }

        // The projects Main.EntryPoint references: Assets/**/*.csproj and the package projects the build service lists.
        static List<string> FindEntryPointProjects(string entryPointTargetsDirectory)
        {
            var projectPaths = new List<string>(Directory.EnumerateFiles(Path.Combine(ProjectAuditor.ProjectPath, "Assets"), "*.csproj", SearchOption.AllDirectories));
            var packageReferencesPath = Path.Combine(entryPointTargetsDirectory, "PackageProjectReferences.targets");
            if (File.Exists(packageReferencesPath))
            {
                foreach (var element in ReadMsBuildElements(packageReferencesPath, "ProjectReference"))
                    projectPaths.Add(element.GetAttribute("Include"));
            }

            return projectPaths;
        }

        // Generated projects are named "<AssemblyName>.gen.csproj", but a hand-authored project can set any AssemblyName.
        internal static HashSet<string> GetProjectNames(string[] assemblyNames, IEnumerable<string> projectPaths)
        {
            var projectNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var assemblyName in assemblyNames)
                projectNames.Add(assemblyName + ".gen");

            foreach (var projectPath in projectPaths)
            {
                if (projectPath.EndsWith(".gen.csproj", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (IsProjectRequested(projectPath, assemblyNames))
                    projectNames.Add(Path.GetFileNameWithoutExtension(projectPath));
            }

            return projectNames;
        }

        static bool IsProjectRequested(string projectPath, string[] assemblyNames)
        {
            var declared = false;
            foreach (var element in ReadMsBuildElements(projectPath, "AssemblyName"))
            {
                var name = element.InnerText.Trim();
                if (name.Contains("$(") || Array.IndexOf(assemblyNames, name) != -1)
                    return true;
                declared = true;
            }

            return !declared && Array.IndexOf(assemblyNames, Path.GetFileNameWithoutExtension(projectPath)) != -1;
        }

        static IEnumerable<XmlElement> ReadMsBuildElements(string path, string elementName)
        {
            var document = new XmlDocument();
            try
            {
                document.Load(path);
            }
            catch (Exception e) when (e is XmlException || e is IOException)
            {
                return Array.Empty<XmlElement>();
            }

            var elements = new List<XmlElement>();
            foreach (XmlNode node in document.GetElementsByTagName(elementName))
            {
                if (node is XmlElement element)
                    elements.Add(element);
            }

            return elements;
        }

        static bool IsAssemblyListed(AnalysisParams analysisParams, string assemblyName)
        {
            return analysisParams.AssemblyNames == null || Array.IndexOf(analysisParams.AssemblyNames, assemblyName) != -1;
        }

        static bool IsNetAnalyzer(string assetPath)
        {
            var fileName = Path.GetFileNameWithoutExtension(assetPath);
            return fileName.Equals("Microsoft.CodeAnalysis.NetAnalyzers", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("Microsoft.CodeAnalysis.CSharp.NetAnalyzers", StringComparison.OrdinalIgnoreCase);
        }

        // Removes before including, so an analyzer the converter already resolved isn't passed to csc twice.
        static void WriteAnalyzerPropsItem(XmlWriter writer, string itemType, string path)
        {
            var value = EscapeMsBuildItemValue(path);

            foreach (var attribute in new[] { "Remove", "Include" })
            {
                writer.WriteStartElement(itemType);
                writer.WriteAttributeString(attribute, value);
                writer.WriteEndElement();
            }
        }

        // MSBuild reads these characters as syntax inside an item value: '$'/'@'/'%' introduce property, item
        // and metadata expansion, ';' separates list entries, '*'/'?' glob, and the quotes delimit attributes
        // and conditions. Escaping each as %XX keeps a path containing one a single literal item; MSBuild
        // unescapes it when the item is created. '%' must be replaced first, as it introduces the escape.
        static string EscapeMsBuildItemValue(string value)
        {
            var escaped = new StringBuilder(value.Length);

            foreach (var character in value)
            {
                if ("%$@;?*'\"".IndexOf(character) >= 0)
                    escaped.Append('%').Append(((int)character).ToString("X2"));
                else
                    escaped.Append(character);
            }

            return escaped.ToString();
        }

        // Analyzer databases ship beside their analyzer as "<Name>.<AnalyzerAssemblyName>.additionalfile",
        // the convention AnalyzerResolver reads. Without them the database-driven rules report nothing.
        static string[] FindAnalyzerAdditionalFiles(string analyzerPath)
        {
            var directory = Path.GetDirectoryName(analyzerPath);
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                return Array.Empty<string>();

            var pattern = "*." + Path.GetFileNameWithoutExtension(analyzerPath) + ".additionalfile";
            return Array.ConvertAll(Directory.GetFiles(directory, pattern), PathUtils.ReplaceSeparators);
        }

        // Converts the compiler/analyzer diagnostics reported by an MSBuild analysis build into report items.
        IEnumerator AnalyzeCompilerMessages(AnalysisContext context, MsBuildCompilation.CompilationMessages compilationMessages, bool editorAssemblies, Action<ReportItem> onAddIssue)
        {
            int count = 0;
            var includeTests = (context.Params.CodeAnalysisFlags & CodeAnalysisFlags.Tests) != 0;

            // Assemblies
            var failedAssemblyNames = new HashSet<string>();
            foreach (var compilationMessage in compilationMessages.Messages)
            {
                if (compilationMessage.Msg.MessageType == LogMessageType.Error && !string.IsNullOrEmpty(compilationMessage.AssemblyName))
                    failedAssemblyNames.Add(compilationMessage.AssemblyName);
            }

            // Maps each assembly that wasn't built to the failed assembly it depends on.
            var notBuiltAssemblies = new Dictionary<string, string>();
            foreach (var assemblyName in failedAssemblyNames)
                notBuiltAssemblies.Add(assemblyName, assemblyName);

            var notBuiltCount = -1;
            while (notBuiltCount != notBuiltAssemblies.Count)
            {
                notBuiltCount = notBuiltAssemblies.Count;
                foreach (var assembly in compilationMessages.Assemblies)
                {
                    if (notBuiltAssemblies.ContainsKey(assembly.Name))
                        continue;

                    var notBuiltReference = assembly.ReferencedAssemblyNames.Find(notBuiltAssemblies.ContainsKey);
                    if (notBuiltReference != null)
                        notBuiltAssemblies.Add(assembly.Name, notBuiltAssemblies[notBuiltReference]);
                }
            }

            (Severity, string) GetAssemblyStatus(string assemblyName)
            {
                if (failedAssemblyNames.Contains(assemblyName))
                    return (Severity.Error, k_FailedToCompileStatus);
                if (notBuiltAssemblies.TryGetValue(assemblyName, out var failedAssemblyName))
                    return (Severity.Warning, $"Not compiled: depends on {failedAssemblyName}, which failed to compile");
                return (Severity.None, string.Empty);
            }

            var assemblyInfos = new Dictionary<string, AssemblyInfo>(compilationMessages.Assemblies.Length);
            foreach (var assembly in compilationMessages.Assemblies)
            {
                ProcessAssembly(context, assembly.Name, assembly.ReferencedAssemblyNames, GetAssemblyStatus(assembly.Name), editorAssemblies, assemblyInfos, onAddIssue, includeTests);
                if (count++ % 100 == 0)
                    yield return null;
            }

            // Compilation messages
            foreach (var compilationMessage in compilationMessages.Messages)
            {
                var logMessage = compilationMessage.Msg;
                var assemblyName = compilationMessage.AssemblyName ?? string.Empty;
                var messageType = logMessage.MessageType == LogMessageType.Error ? CompilerMessageType.Error : CompilerMessageType.Warning;

                if (count++ % 100 == 0)
                    yield return null;

                // Messages emitted by the build itself rather than by the compiler (e.g. a project failed to
                // load) have no assembly or source location, so there's nothing to resolve a path against.
                if (IsBuildLevelMessage(logMessage.File, assemblyName))
                {
                    onAddIssue(context.CreateInsight(IssueCategory.CodeCompilerMessage, FormatBuildLevelMessage(logMessage.Message))
                        .WithCustomProperties([logMessage.Code ?? string.Empty, assemblyName, string.Empty])
                        .WithLogLevel(CompilerMessageTypeToLogLevel(messageType)));
                    continue;
                }

                var isAssemblyLevelMessage = IsAssemblyLevelCompilerMessage(logMessage.File);

                // Package code is filtered by file rather than by assembly, because package types can be
                // forwarded into the default assemblies during compilation.
                if (!isAssemblyLevelMessage && !PathPackageFilter(logMessage.File, context.Params.CodeAnalysisFlags, context.Params.OwnerFlags))
                    continue;

                // Get/register assembly info
                if (!assemblyInfos.TryGetValue(assemblyName, out var assemblyInfo))
                    assemblyInfo = ProcessAssembly(context, assemblyName, null, GetAssemblyStatus(assemblyName), editorAssemblies, assemblyInfos, onAddIssue, includeTests);

                if (isAssemblyLevelMessage && !PathPackageFilter(assemblyInfo.PackageResolvedPath ?? assemblyInfo.AsmDefPath ?? string.Empty, context.Params.CodeAnalysisFlags, context.Params.OwnerFlags))
                    continue;

                // Skip tests
                if (!includeTests && assemblyInfo.IsTestAssembly)
                    continue;

                // Dependencies of the listed assemblies are built too, but not reported
                if (!IsAssemblyListed(context.Params, assemblyName))
                    continue;

                var message = new AssemblyUtils.CompilerMessage
                {
                    Code = logMessage.Code ?? string.Empty,
                    Message = logMessage.Message,
                    File = logMessage.File,
                    Line = logMessage.LineNumber,
                    Type = messageType
                };

                var messageContext = new CompilerMessageAnalysisContext
                {
                    Message = message,
                    Params = context.Params
                };

                bool handled = false;
                var relativePath = ResolveCompilerMessagePath(assemblyInfo, message.File);
                var isGeneratedFile = GetGeneratedCodeOwner(message.File) != OwnerFlags.None;
                var isExcludedGeneratedFile = !GeneratedCodePathFilter(message.File, context.Params.OwnerFlags);

                foreach (var analyzer in m_CompilerMessageAnalyzers)
                {
					if (handled && isExcludedGeneratedFile)
                        break;
						
                    foreach (var issue in analyzer.Analyze(messageContext))
                    {
                        handled = true;

                        if (isExcludedGeneratedFile)
                            break;

                        onAddIssue.Invoke(issue
                            .WithLocation(relativePath, message.Line, logMessage.ColumnNumber)
                            .WithCustomProperties([assemblyInfo.Name, assemblyInfo.GetTypeString(), false, isGeneratedFile]));
                    }
                }

                // If no analyzer handled the message, add it to the list of code compiler messages
                if (!handled && !isExcludedGeneratedFile)
                {
                    onAddIssue.Invoke(context.CreateInsight(IssueCategory.CodeCompilerMessage, message.Message)
                        .WithLocation(relativePath, message.Line)
                        .WithCustomProperties([message.Code, assemblyInfo.Name, assemblyInfo.GetTypeString()])
                        .WithLogLevel(CompilerMessageTypeToLogLevel(message.Type)));
                }
            }
        }

        // The MSBuild host reports a build exception against its source assembly (e.g. "Microsoft.Build"), so File alone can't identify these.
        internal static bool IsBuildLevelMessage(string file, string assemblyName) => string.IsNullOrEmpty(file) || string.IsNullOrEmpty(assemblyName);

        // Build-level messages can span several lines (e.g. one line per project in a dependency cycle), but the table draws one line per row.
        internal static string FormatBuildLevelMessage(string message)
        {
            var lines = new List<string>();
            foreach (var line in (message ?? string.Empty).Split(k_LineSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmedLine = line.Trim();
                if (trimmedLine.Length > 0)
                    lines.Add(trimmedLine);
            }

            return string.Join(" ", lines);
        }

        // MSBuild reports diagnostics that have no source location, such as assembly-level ones, against the compiler task name.
        static bool IsAssemblyLevelCompilerMessage(string file) => string.Equals(file, "CSC", StringComparison.OrdinalIgnoreCase);

        internal static string ResolveCompilerMessagePath(AssemblyInfo assemblyInfo, string file)
        {
            if (IsAssemblyLevelCompilerMessage(file))
            {
                var isDefaultAssembly = assemblyInfo.Name == AssemblyInfo.DefaultAssemblyName || assemblyInfo.Name == AssemblyInfo.DefaultEditorAssemblyName;
                return isDefaultAssembly ? string.Empty : assemblyInfo.AsmDefPath ?? string.Empty;
            }

            return AssemblyInfoProvider.ResolveAssetPath(assemblyInfo, file);
        }

        static AssemblyInfo ProcessAssembly(AnalysisContext context, string assemblyName, List<string> referencedAssemblyNames, (Severity Severity, string Status) assemblyStatus, bool editorAssemblies, Dictionary<string, AssemblyInfo> assemblyInfos, Action<ReportItem> onAddIssue, bool includeTests)
        {
            var assemblyInfo = assemblyName.Length == 0
                ? new AssemblyInfo { Name = string.Empty, RelativePath = "Assets", IsEditorAssembly = editorAssemblies }
                : AssemblyInfoProvider.GetAssemblyInfoFromAssemblyName(assemblyName, editorAssemblies, reportErrors: false);

            assemblyInfos.Add(assemblyName, assemblyInfo);

            if (!includeTests && assemblyInfo.IsTestAssembly)
                return assemblyInfo;

            // The MSBuild entry point project references every assembly, so it isn't one the user can act on.
            if (assemblyName == "Main.EntryPoint")
                return assemblyInfo;

            if (!IsAssemblyListed(context.Params, assemblyName))
                return assemblyInfo;

            if (!PathPackageFilter(assemblyInfo.PackageResolvedPath ?? assemblyInfo.AsmDefPath ?? string.Empty, context.Params.CodeAnalysisFlags, context.Params.OwnerFlags))
                return assemblyInfo;

            onAddIssue(context.CreateInsight(IssueCategory.Assembly, assemblyInfo.Name)
                .WithCustomProperties(
                [
                    assemblyInfo.IsReadOnly,
                    assemblyInfo.GetTypeString(),
                    assemblyStatus.Status,
                ])
                .WithDependencies(new AssemblyDependencyNode(assemblyInfo.Name, referencedAssemblyNames))
                .WithLocation(assemblyInfo.AsmDefPath)
                .WithSeverity(assemblyStatus.Severity));

            return assemblyInfo;
        }

        bool AssemblyPackageFilter(AssemblyInfo assemblyInfo, AnalysisParams analysisParams)
        {
            if (!string.IsNullOrEmpty(assemblyInfo.PackageResolvedPath))
            {
                if ((analysisParams.CodeAnalysisFlags & CodeAnalysisFlags.Packages) != 0)
                {
                    if ((analysisParams.OwnerFlags & OwnerFlags.Unity) == 0)
                    {
                        if (assemblyInfo.IsUnityOwned)
                            return false;
                    }
                    if ((analysisParams.OwnerFlags & OwnerFlags.User) == 0)
                    {
                        if (!assemblyInfo.IsUnityOwned)
                            return false;
                    }
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        // Code compilation can forward types to other assemblies, effectively meaning package code can get "baked" into the Assembly-CSharp dlls.
        // So we need this extra check to detect and filter those types
        internal static bool PathPackageFilter(string path, CodeAnalysisFlags codeAnalysisFlags, OwnerFlags ownerFlags)
        {
            if (PathUtils.ReplaceSeparators(path).Contains("Library/PackageCache/", StringComparison.OrdinalIgnoreCase))
            {
                if ((codeAnalysisFlags & CodeAnalysisFlags.Packages) != 0)
                {
                    bool isUnityOwned = path.Contains("com.unity.", StringComparison.Ordinal);
                    if ((ownerFlags & OwnerFlags.Unity) == 0)
                    {
                        if (isUnityOwned)
                            return false;
                    }
                    if ((ownerFlags & OwnerFlags.User) == 0)
                    {
                        if (!isUnityOwned)
                            return false;
                    }
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        // True unless the path is generated code whose owner isn't selected in ownerFlags
        internal static bool GeneratedCodePathFilter(string path, OwnerFlags ownerFlags)
        {
            var owner = GetGeneratedCodeOwner(path);
            return owner == OwnerFlags.None || (ownerFlags & owner) != 0;
        }

        // Returns None for code that isn't generated, otherwise the owner of the generator that emitted it.
        // Bee names generated files <hash>.dag/<generatorAssembly>/<generatorType>/<file>, and MSBuild
        // Temp/GeneratedCode/<assembly>/<generatorAssembly>/<generatorType>/<file>. Without an output folder,
        // Roslyn names generated files <generatorAssembly>/<generatorType>/<hintName>, which is only recognized
        // when the generator is a known analyzer DLL or Unity's.
        internal static OwnerFlags GetGeneratedCodeOwner(string path)
        {
            if (string.IsNullOrEmpty(path))
                return OwnerFlags.None;

            if (path.IndexOf("Unity.SourceGenerator", StringComparison.OrdinalIgnoreCase) >= 0)
                return OwnerFlags.Unity;

            var normalizedPath = PathUtils.ReplaceSeparators(path);
            string generatorAssembly;
            if (normalizedPath.Contains("Library/Bee/artifacts/", StringComparison.OrdinalIgnoreCase) ||
                normalizedPath.Contains("Library/BeeAssemblyBuilder/artifacts/", StringComparison.OrdinalIgnoreCase))
            {
                generatorAssembly = GetPathSegmentAfter(normalizedPath, ".dag/", 0);
            }
            else if (normalizedPath.Contains("Temp/GeneratedCode/", StringComparison.OrdinalIgnoreCase))
            {
                generatorAssembly = GetPathSegmentAfter(normalizedPath, "Temp/GeneratedCode/", 1);
            }
            else if (!Path.IsPathRooted(normalizedPath) && GetPathSegmentAfter(normalizedPath, string.Empty, 1) != null)
            {
                generatorAssembly = GetPathSegmentAfter(normalizedPath, string.Empty, 0);
                if (!IsGeneratorAssembly(generatorAssembly))
                    return OwnerFlags.None;
            }
            else
            {
                return OwnerFlags.None;
            }

            // Generated code we can't attribute is treated as Unity's, as all generated code was before
            if (string.IsNullOrEmpty(generatorAssembly))
                return OwnerFlags.Unity;

            // A generator is Unity's if it ships in a Unity package, or is built into the editor
            if (RoslynAnalyzerAssetWatcher.TryGetAnalyzerDllPath(generatorAssembly, out var generatorDllPath))
                return generatorDllPath.Contains("com.unity.", StringComparison.Ordinal) ? OwnerFlags.Unity : OwnerFlags.User;

            return generatorAssembly.StartsWith("Unity.", StringComparison.Ordinal) ? OwnerFlags.Unity : OwnerFlags.User;
        }

        static bool IsGeneratorAssembly(string assemblyName) =>
            RoslynAnalyzerAssetWatcher.TryGetAnalyzerDllPath(assemblyName, out _) || assemblyName.StartsWith("Unity.", StringComparison.Ordinal);

        static string GetPathSegmentAfter(string path, string marker, int segmentsToSkip)
        {
            var markerIndex = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (markerIndex < 0)
                return null;

            var start = markerIndex + marker.Length;
            for (var i = 0; i < segmentsToSkip; ++i)
            {
                var separatorIndex = path.IndexOf('/', start);
                if (separatorIndex < 0)
                    return null;
                start = separatorIndex + 1;
            }

            var end = path.IndexOf('/', start);
            return end < 0 ? null : path.Substring(start, end - start);
        }

        void AnalyzePrecompiledAssemblies(AnalysisParams analysisParams, List<string> precompiledAssemblyPaths, Action<ReportItem> onIssueFound, IProgress progress, AsyncProgressState progressState)
        {
            foreach (var assemblyPath in precompiledAssemblyPaths)
            {
                var assemblyName = Path.GetFileNameWithoutExtension(assemblyPath);
                if (AdvanceAsyncProgress(progress, progressState, assemblyName) == false)
                    break;

                var targetFramework = ReadTargetFramework(assemblyPath);

                var context = new PrecompiledAssemblyAnalysisContext
                {
                    AssemblyPath = assemblyPath,
                    TargetFramework = targetFramework,
                    Params = analysisParams
                };

                onIssueFound.Invoke((ReportItem)context.CreateInsight(IssueCategory.PrecompiledAssembly, Path.GetFileNameWithoutExtension(assemblyPath))
                    .WithCustomProperties([false, GetTargetFrameworkLabel(assemblyPath, targetFramework)])
                    .WithLocation(assemblyPath));

                foreach (var analyzer in m_PrecompiledAssemblyAnalyzers)
                {
                    foreach (var issue in analyzer.Analyze(context))
                        onIssueFound.Invoke(issue.WithLocation(assemblyPath));
                }
            }
        }

        void AnalyzeAssemblies(IReadOnlyCollection<AssemblyInfo> assemblyInfos, AnalysisParams analysisParams, IReadOnlyCollection<string> assemblyDirectories, Action<ReportItem> onIssueFound, IProgress progress, AsyncProgressState progressState)
        {
            using (var assemblyResolver = new DefaultAssemblyResolver())
            {
                foreach (var path in assemblyDirectories)
                    assemblyResolver.AddSearchDirectory(path);

                #pragma warning disable UAC2001 // Avoid Linq
                foreach (var dir in assemblyInfos.Select(info => Path.GetDirectoryName(info.Path)).Distinct())
#pragma warning restore UAC2001
                    assemblyResolver.AddSearchDirectory(dir);

                // Analyze all assemblies
                foreach (var assemblyInfo in assemblyInfos)
                {
                    if (AdvanceAsyncProgress(progress, progressState, assemblyInfo.Name) == false)
                        break;

                    if (!File.Exists(assemblyInfo.Path))
                    {
                        Debug.LogError(assemblyInfo.Path + " not found.");
                        continue;
                    }

                    var onIssueFoundFiltered = (analysisParams.AssemblyNames == null) || (Array.IndexOf(analysisParams.AssemblyNames, assemblyInfo.Name) != -1) ? onIssueFound : null;
                    AnalyzeAssembly(assemblyInfo, analysisParams, assemblyResolver, onIssueFoundFiltered);
                }
            }
        }

        void AnalyzeAssembly(AssemblyInfo assemblyInfo, AnalysisParams analysisParams, IAssemblyResolver assemblyResolver, Action<ReportItem> onIssueFound)
        {
            try
            {
                using (var assembly = AssemblyDefinition.ReadAssembly(assemblyInfo.Path,
                    new ReaderParameters { ReadSymbols = true, AssemblyResolver = assemblyResolver, MetadataResolver = new MetadataResolverWithCache(assemblyResolver) }))
                {
                    object[] assemblyUserData = new object[m_CodeAnalyzers.Count];
                    for (int analyzerIndex = 0; analyzerIndex < m_CodeAnalyzers.Count; analyzerIndex++)
                        assemblyUserData[analyzerIndex] = m_CodeAnalyzers[analyzerIndex].OnAnalyzeAssembly();

                    bool isDefaultAssembly = (assemblyInfo.Name == AssemblyInfo.DefaultAssemblyName || assemblyInfo.Name == AssemblyInfo.DefaultEditorAssemblyName);

                    foreach (var typeDefinition in CodeAnalysis.MonoCecilHelper.AggregateAllTypeDefinitions(assembly.MainModule.Types))
                    {
                        var isPerformanceCriticalType = IsPerformanceCriticalType(typeDefinition);
                        foreach (var methodDefinition in typeDefinition.Methods)
                        {
                            if (!methodDefinition.HasBody)
                                continue;

                            // workaround for long analysis times when Burst is installed
                            if (methodDefinition.DeclaringType.FullName.StartsWith("Unity.Burst.Editor.BurstDisassembler"))
                                continue;

                            if (!methodDefinition.DebugInformation.HasSequencePoints)
                                continue;

                            // skip generated code from owners that weren't selected
                            var path = methodDefinition.DebugInformation.SequencePoints[0].Document.Url;
                            if (!GeneratedCodePathFilter(path, analysisParams.OwnerFlags))
                                continue;

                            // Unity forwards some package types to the default assemblies during compilation. Filter those separately from AssemblyPackageFilter.
                            if (isDefaultAssembly)
                            {
                                if (!PathPackageFilter(path, analysisParams.CodeAnalysisFlags, analysisParams.OwnerFlags))
                                    continue;
                            }

                            var isPerformanceCriticalContext = isPerformanceCriticalType && IsPerformanceCriticalMethod(methodDefinition);

                            AnalyzeMethodBody(assemblyInfo, methodDefinition, assemblyUserData, isPerformanceCriticalContext, analysisParams.OwnerFlags, analysisParams.DependencyCrawler, onIssueFound);
                        }
                    }
                }
            }
            catch (FileNotFoundException ex)
            {
                // Failed to find the PDB file, log it and move on
                if (!assemblyInfo.IsUnityInternalAssembly)
                    Debug.LogWarning(ex.Message);
            }
        }

        void AnalyzeMethodBody(AssemblyInfo assemblyInfo, MethodDefinition caller, object[] assemblyUserData, bool perfCriticalContext, OwnerFlags ownerFlags, DependencyCrawler callCrawler, Action<ReportItem> onIssueFound)
        {
            var callerNode = new CallTreeNode(caller)
            {
                PerfCriticalContext = perfCriticalContext
            };

            var sequencePoints = caller.DebugInformation.SequencePoints;

            for (int analyzerIndex = 0; analyzerIndex < m_CodeAnalyzers.Count; analyzerIndex++)
            {
                var methodContext = new MethodAnalysisContext
                {
                    MethodDefinition = caller,
                    AssemblyUserData = assemblyUserData[analyzerIndex]
                };

                var reportItemBuilder = m_CodeAnalyzers[analyzerIndex].OnAnalyzeMethodBody(methodContext);
                if (reportItemBuilder != null)
                {
                    var s = sequencePoints[0];

                    reportItemBuilder.WithDependencies(callerNode);
                    reportItemBuilder.WithLocation(new Location(() => AssemblyInfoProvider.ResolveAssetPath(assemblyInfo, s.Document.Url), s.IsHidden ? 0 : s.StartLine));
                    reportItemBuilder.WithCustomProperties([assemblyInfo.Name, assemblyInfo.GetTypeString(), perfCriticalContext, GetGeneratedCodeOwner(s.Document.Url) != OwnerFlags.None]);

                    onIssueFound(reportItemBuilder);
                }
            }

            var lastSequencePointIndex = 0;
            Document lastDocument = null;
            var isGeneratedDocument = false;
            var isExcludedDocument = false;
            var instructions = caller.Body.Instructions;
            for (var i = 0; i < instructions.Count; i++)
            {
                var inst = instructions[i];
                var analyzers = m_OpCodeAnalyzers[(ushort)inst.OpCode.Value];

                if (inst.OpCode != OpCodes.Call && inst.OpCode != OpCodes.Callvirt)
                {
                    // if issues wont be reported and the call crawler doesnt care about this instruction, immediately skip to the next one
                    if (onIssueFound == null)
                        continue;

                    // early out if we have no analyzers and the call crawler doesnt care
                    if (analyzers == null)
                        continue;
                }

                // instructions and sequence points are in offset order
                // any sequence points earlier than the last one used can be skipped
                SequencePoint s = null;
                for (var j = lastSequencePointIndex; j < sequencePoints.Count; j++)
                {
                    var potentialPoint = sequencePoints[j];
                    if (inst.Offset < potentialPoint.Offset)
                    {
                        break;
                    }
                    s = potentialPoint;
                    lastSequencePointIndex = j;
                }

                Location location = null;
                if (s != null)
                {
                    location = new Location(() => AssemblyInfoProvider.ResolveAssetPath(assemblyInfo, s.Document.Url), s.IsHidden ? 0 : s.StartLine);
                    callerNode.Location = location;
                }
                else
                {
                    // sequence point not found. Assuming caller.IsHideBySig == true
                }

                if (inst.OpCode == OpCodes.Call || inst.OpCode == OpCodes.Callvirt)
                {
                    callCrawler.AddToCodeCache(
                        (MethodReference)inst.Operand,
                        caller,
                        location,
                        perfCriticalContext
                    );
                }

                // a method can span several documents, e.g. a static constructor combining field initializers from user and generated partial classes
                if (s != null && s.Document != lastDocument)
                {
                    lastDocument = s.Document;
                    isGeneratedDocument = GetGeneratedCodeOwner(lastDocument.Url) != OwnerFlags.None;
                    isExcludedDocument = !GeneratedCodePathFilter(lastDocument.Url, ownerFlags);
                }

                // skip analyzers if we are not interested in reporting issues, or have no analyzers
                if (onIssueFound == null || analyzers == null || isExcludedDocument)
                    continue;

                var context = new InstructionAnalysisContext
                {
                    Instruction = inst,
                    MethodDefinition = caller,
                    AssemblyInfo = assemblyInfo
                };

                foreach (var analyzer in analyzers)
                {
                    context.AssemblyUserData = assemblyUserData[analyzer];
                    foreach (var reportItemBuilder in m_CodeAnalyzers[analyzer].Analyze(context))
                    {
                        onIssueFound(reportItemBuilder
                            .WithDependencies(callerNode)
                            .WithLocation(location)
                            .WithCustomProperties([assemblyInfo.Name, assemblyInfo.GetTypeString(), perfCriticalContext, isGeneratedDocument]));
                    }
                }
            }
        }

        IEnumerable<ReportItem> ProcessCompilerMessages(AnalysisContext context, AssemblyCompilationResult compilationResult)
        {
            var compilerMessages = compilationResult.Messages;
            var severity = Severity.None;
            var status = string.Empty;
            if (compilationResult.Status == CompilationStatus.MissingDependency)
            {
                severity = Severity.Warning;
                status = "Not compiled: a dependency failed to compile";
            }
            else if (compilationResult.HasErrors)
            {
                severity = Severity.Error;
                status = k_FailedToCompileStatus;
            }

            var assemblyInfo = AssemblyInfoProvider.GetAssemblyInfoFromAssemblyPath(compilationResult.AssemblyPath, compilationResult.EditorAssembly);
            if (PathPackageFilter(assemblyInfo.PackageResolvedPath ?? assemblyInfo.AsmDefPath ?? string.Empty, context.Params.CodeAnalysisFlags, context.Params.OwnerFlags))
            {
                yield return context.CreateInsight(IssueCategory.Assembly, assemblyInfo.Name)
                    .WithCustomProperties(
                    [
                        assemblyInfo.IsReadOnly,
                        assemblyInfo.GetTypeString(),
                        status,
                    ])
                    .WithDependencies(new AssemblyDependencyNode(assemblyInfo.Name, compilationResult.DependentAssemblyNames))
                    .WithLocation(assemblyInfo.AsmDefPath)
                    .WithSeverity(severity);
            }

            foreach (var message in compilerMessages)
                yield return ProcessEditorCompilerMessage(context, assemblyInfo, message);
        }

        IEnumerable<ReportItem> ProcessEditorCompilerMessages(AnalysisContext context)
        {
            int logCount = LogEntries.GetCount();
            var compilerEntries = new List<UnityEditor.Compilation.CompilerMessage>();
            LogEntries.StartGettingEntries();

            for (var i = 0; i < logCount; i++)
            {
                var entry = new LogEntry();
                LogEntries.GetEntryInternal(i, entry);
                var mode = (LogMessageFlags)entry.mode;
                if ((mode & (LogMessageFlags.kScriptCompileError | LogMessageFlags.kScriptCompileWarning)) == 0)
                    continue;

                if (!PathPackageFilter(entry.file, context.Params.CodeAnalysisFlags, context.Params.OwnerFlags))
                    continue;

                compilerEntries.Add(new UnityEditor.Compilation.CompilerMessage()
                {
                    message = entry.message.TrimEnd('\r', '\n'),
                    file = entry.file,
                    line = entry.line,
                    column = entry.column,
                    type = (mode & LogMessageFlags.kScriptCompileError) != 0 ? CompilerMessageType.Error : CompilerMessageType.Warning
                });
            }

            LogEntries.EndGettingEntries();

            var projectFolder = Path.Combine(Application.dataPath, "../");

            foreach (var unityMessage in compilerEntries)
            {
                AssemblyInfo assemblyInfo;
                var assemblyName = UnityEditor.Compilation.CompilationPipeline.GetAssemblyNameFromScriptPath(unityMessage.file);

                // Skip compiler messages for files not associated with any project assembly
                // (e.g., warnings from package cache files)
                if (string.IsNullOrEmpty(assemblyName))
                    continue;

                if (assemblyName == AssemblyInfo.DefaultAssemblyFileName || assemblyName == AssemblyInfo.DefaultEditorAssemblyFileName)
                {
                    var assemblyPath = Path.GetFullPath(Path.Combine("Library/ScriptAssemblies", assemblyName), projectFolder);
                    assemblyInfo = AssemblyInfoProvider.GetAssemblyInfoFromUnityAssemblyPath(assemblyPath, assemblyName == AssemblyInfo.DefaultEditorAssemblyFileName);
                }
                else
                {
                    var assemblyPath = Path.GetFullPath(assemblyName, projectFolder);
                    assemblyInfo = AssemblyInfoProvider.GetAssemblyInfoFromAssemblyPath(assemblyPath, null);
                }

                var message = AssemblyCompilationTask.UnityCompilerMessageToProjectAuditorCompilerMessage(unityMessage);
                yield return ProcessEditorCompilerMessage(context, assemblyInfo, message);
            }
        }

        ReportItem ProcessEditorCompilerMessage(AnalysisContext context, AssemblyInfo assemblyInfo, AssemblyUtils.CompilerMessage message)
        {
            var relativePath = AssemblyInfoProvider.ResolveAssetPath(assemblyInfo, message.File);

            // stephenm TODO - A more data-driven way to specify which view Roslyn messages should be sent to, depending on their code.
            if (s_RegEx.IsMatch(message.Code))
            {
                var description = message.Message;
                string title = "Lifecycle API issue"; // Temporary until we move to MSBuild path.

                var descriptor = new Descriptor(
                    message.Code,
                    title,
                    Areas.IterationTime | Areas.MigrationToCoreCLR,
                    description,
                    string.Empty);
                RoslynDiagnosticsLibrary.ApplyUnityMetadata(descriptor);

                DescriptorLibrary.RegisterDescriptor(descriptor.Id, descriptor);

                return context.CreateIssue(IssueCategory.Code, descriptor.Id)
                    .WithLocation(relativePath, message.Line)
                    .WithLogLevel(CompilerMessageTypeToLogLevel(message.Type))
                    .WithCustomProperties(
                    [
                        assemblyInfo.Name,
                        assemblyInfo.GetTypeString(),
                        false
                    ]);
            }
            else
            {
                return context.CreateInsight(IssueCategory.CodeCompilerMessage, message.Message)
                    .WithCustomProperties(
                    [
                        message.Code,
                        assemblyInfo.Name,
                        assemblyInfo.GetTypeString()
                    ])
                    .WithLocation(relativePath, message.Line)
                    .WithLogLevel(CompilerMessageTypeToLogLevel(message.Type));
            }
        }

        string GetTargetFrameworkLabel(string assemblyPath, string targetFramework)
        {
            if (!string.IsNullOrEmpty(targetFramework))
                return targetFramework;

            // the editor's reference assemblies are built without a TargetFrameworkAttribute
            if (!string.IsNullOrEmpty(m_EditorContentsPath)
                && assemblyPath.StartsWith(m_EditorContentsPath, StringComparison.OrdinalIgnoreCase)
                && assemblyPath.Contains("/UnityReferenceAssemblies/", StringComparison.OrdinalIgnoreCase))
            {
                return kEditorReferenceAssemblyTargetFramework;
            }

            return kUnknownTargetFramework;
        }

        // Reads the assembly-level TargetFrameworkAttribute (for example ".NETStandard,Version=v2.1") from a
        // precompiled managed assembly. Returns an empty string when the attribute is absent or the file
        // cannot be read as a managed assembly.
        static string ReadTargetFramework(string assemblyPath)
        {
            try
            {
                using (var assembly = AssemblyDefinition.ReadAssembly(assemblyPath))
                {
                    foreach (var attribute in assembly.CustomAttributes)
                    {
                        if (attribute.AttributeType.FullName == "System.Runtime.Versioning.TargetFrameworkAttribute"
                            && attribute.ConstructorArguments.Count > 0)
                        {
                            return attribute.ConstructorArguments[0].Value as string ?? string.Empty;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Unreadable or non-managed assembly — treat the target framework as unknown.
            }

            return string.Empty;
        }

        static LogLevel CompilerMessageTypeToLogLevel(CompilerMessageType compilerMessageType)
        {
            switch (compilerMessageType)
            {
                case CompilerMessageType.Error:
                    return LogLevel.Error;
                case CompilerMessageType.Warning:
                    return LogLevel.Warning;
                case CompilerMessageType.Info:
                    return LogLevel.Info;
            }

            return LogLevel.Info;
        }

        static bool IsPerformanceCriticalType(TypeDefinition typeDef)
        {
            if (MonoBehaviourAnalysis.IsMonoBehaviour(typeDef))
                return true;
            return false;
        }

        static bool IsPerformanceCriticalMethod(MethodDefinition methodDefinition)
        {
            if (MonoBehaviourAnalysis.IsMonoBehaviourUpdateMethod(methodDefinition))
                return true;
            return false;
        }
    }
}
