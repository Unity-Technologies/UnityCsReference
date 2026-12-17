// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using RequiredByNativeCodeAttribute = UnityEngine.Scripting.RequiredByNativeCodeAttribute;
using System;
using UnityEditor.Build;
using UnityEditor.Compilation;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Scripting.ScriptCompilation.MsBuild;
using UnityEngine;
using CompilerMessageType = UnityEditor.Scripting.Compilers.CompilerMessageType;
using UnityEngine.Bindings;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor.Scripting.ScriptCompilation
{
    [VisibleToOtherModules("UnityEditor.BurstModule")]
    static partial class EditorCompilationInterface
    {
        [AutoStaticsCleanupOnCodeReload] // this object has events
        // Lazy singleton: the Instance getter constructs a new EditorCompilation on the next access after
        // cleanup nulls it, and re-subscribes CompilationPipeline's public events to it.
        [IgnoreForUAL0015("Lazy singleton recreated on demand by the Instance getter")]
        static EditorCompilation editorCompilation;

        public static EditorCompilation Instance
        {
            get
            {
                if (editorCompilation == null)
                {
                    editorCompilation = new EditorCompilation();
                    CompilationPipeline.SubscribeToEvents(editorCompilation);
                }

                return editorCompilation;
            }
        }

        [OnCodeLoaded]
        static void RegisterQuitHandler()
        {
            EditorApplication.quitting += CancelAndWaitForActiveBuildOnQuit;
        }

        // Under MSBU, whether the build that raised compilationStarted is for the Editor rather than a player.
        public static bool IsMsBuildCompilingForEditor() => MsBuildCompilationInterface.Instance.IsCompilingForEditor;

        static void CancelAndWaitForActiveBuildOnQuit()
        {
            editorCompilation?.CancelAndWaitForActiveBuild();
        }

        static void LogException(Exception exception)
        {
            bool exceptionProcessed = Instance.CompilationSetupErrorsTracker.ProcessException(exception);
            if (exceptionProcessed)
                return;
            UnityEngine.Debug.LogException(exception);
        }

        static void EmitExceptionsAsErrors(IEnumerable<Exception> exceptions)
        {
            if (exceptions == null)
                return;

            foreach (var exception in exceptions)
                LogException(exception);
        }

        static T EmitExceptionAsError<T>(Func<T> func, T returnValue)
        {
            try
            {
                return func();
            }
            catch (Exception e)
            {
                LogException(e);
                return returnValue;
            }
        }

        static void LogWarning(string warning, string assetPath)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
            Debug.LogWarning(warning, asset);
        }

        [RequiredByNativeCode]
        public static void SetAssetPathsMetaData(AssetPathMetaData[] assetPathMetaDatas)
        {
            Instance.SetAssetPathsMetaData(assetPathMetaDatas);
        }

        [RequiredByNativeCode]
        public static void SetAdditionalVersionMetaDatas(VersionMetaData[] versionMetaDatas)
        {
            Instance.SetAdditionalVersionMetaDatas(versionMetaDatas);
        }

        [RequiredByNativeCode]
        public static void SetAllScripts(string[] allScripts)
        {
            Instance.SetAllScripts(allScripts);
        }

        [RequiredByNativeCode]
        public static bool HaveScriptsForEditorBeenCompiledSinceLastDomainReload()
        {
            return Instance.HaveScriptsForEditorBeenCompiledSinceLastDomainReload();
        }

        [RequiredByNativeCode]
        public static void RequestScriptCompilation(string reason)
        {
            Instance.RequestScriptCompilation(reason);
        }

        [RequiredByNativeCode]
        public static void SkipCustomScriptAssemblyGraphValidation(bool skipValidation)
        {
            Instance.SkipCustomScriptAssemblyGraphValidation(skipValidation);
        }

        [RequiredByNativeCode]
        public static void ClearCustomScriptAssemblies()
        {
            Instance.ClearCustomScriptAssemblies();
        }

        [RequiredByNativeCode]
        public static void DeleteScriptAssemblies()
        {
            Instance.DeleteScriptAssemblies();
        }

        [RequiredByNativeCode]
        public static void SetAllUnityAssemblies(PrecompiledAssembly[] unityAssemblies)
        {
            Instance.SetAllUnityAssemblies(unityAssemblies);
        }

        // Burst package depends on this method, so we can't remove it.
        [RequiredByNativeCode]
        public static void SetCompileScriptsOutputDirectory(string directory)
        {
            Instance.SetCompileScriptsOutputDirectory(directory);
        }

        [RequiredByNativeCode]
        public static string GetCompileScriptsOutputDirectory()
        {
            return EmitExceptionAsError(() => Instance.GetCompileScriptsOutputDirectory(), string.Empty);
        }

        [RequiredByNativeCode]
        public static void SetAllCustomScriptAssemblyReferenceJsons(string[] allAssemblyReferenceJsons, string[] allAssemblyReferenceJsonContents)
        {
            EmitExceptionsAsErrors(Instance.SetAllCustomScriptAssemblyReferenceJsonsContents(allAssemblyReferenceJsons, allAssemblyReferenceJsonContents));
        }

        [RequiredByNativeCode]
        public static void SetAllCustomScriptAssemblyJsonContents(string[] allAssemblyJsonPaths, string[] allAssemblyJsonContents, string[] guids)
        {
            EmitExceptionsAsErrors(Instance.SetAllCustomScriptAssemblyJsonContents(allAssemblyJsonPaths, allAssemblyJsonContents, guids));
        }

        [RequiredByNativeCode]
        public static EditorCompilation.TargetAssemblyInfo[] GetAllCompiledAndResolvedTargetAssemblies(EditorScriptCompilationOptions options, BuildTarget buildTarget)
        {
            EditorCompilation.CustomScriptAssemblyAndReference[] assembliesWithMissingReference = null;

            var result = EmitExceptionAsError(() => Instance.GetAllCompiledAndResolvedTargetAssemblies(options, buildTarget, out assembliesWithMissingReference), Array.Empty<EditorCompilation.TargetAssemblyInfo>());

            if (assembliesWithMissingReference != null && assembliesWithMissingReference.Length > 0)
            {
                foreach (var assemblyAndReference in assembliesWithMissingReference)
                {
                    LogWarning(string.Format("The assembly for Assembly Definition File '{0}' will not be loaded. Because the assembly for its reference '{1}'' does not exist on the file system. " +
                        "This can be caused by the reference assembly not being compiled due to errors or not having any scripts associated with it.",
                        assemblyAndReference.Assembly.FilePath,
                        assemblyAndReference.Reference.FilePath),
                        assemblyAndReference.Assembly.FilePath);
                }
            }

            // Check we do not have any assembly definition references (asmref) without matching assembly definitions (asmdef)
            List<CustomScriptAssemblyReference> referencesWithMissingAssemblies;
            Instance.GetAssemblyDefinitionReferencesWithMissingAssemblies(out referencesWithMissingAssemblies);
            LogAssemblyDefinitionReferencesWithMissingAssemblies(referencesWithMissingAssemblies);

            return result;
        }

        internal static void LogAssemblyDefinitionReferencesWithMissingAssemblies(List<CustomScriptAssemblyReference> referencesWithMissingAssemblies)
        {
            foreach (var asmref in referencesWithMissingAssemblies)
            {
                var warning = $"The Assembly Definition Reference file '{asmref.FilePath}' will not be used. ";
                if (string.IsNullOrEmpty(asmref.Reference))
                    warning += "It does not contain a reference to an Assembly Definition File.";
                else
                    warning += $"The reference to the Assembly Definition File with the name '{asmref.Reference}' could not be found.";
                LogWarning(warning, asmref.FilePath);
            }
        }

        [RequiredByNativeCode]
        public static EditorCompilation.CompileStatus CompileScripts(EditorScriptCompilationOptions definesOptions, BuildTarget platform, int subtarget, string[] extraScriptingDefines = null)
        {
            return EmitExceptionAsError(() => Instance.CompileScripts(definesOptions, platform, subtarget, extraScriptingDefines),
                EditorCompilation.CompileStatus.CompilationFailed);
        }

        [RequiredByNativeCode]
        public static bool DoesProjectFolderHaveAnyScripts()
        {
            return Instance.DoesProjectFolderHaveAnyScripts();
        }

        [RequiredByNativeCode]
        public static bool IsCompilationPending()
        {
            if (MsBuildCompilationInterface.IsEnabled())
                return MsBuildCompilationInterface.Instance.IsScriptCompilationPending();
            return Instance.IsScriptCompilationRequested();
        }

        [RequiredByNativeCode]
        // Unlike IsCompiling, this will only return true if compilation has actually started (and not if compilation
        // is requested but has not started yet). We are using this for the BuildPlayer check (to not allow starting
        // a player build if script compilation is in progress). We do allow starting a player build if compilation is
        // requested (with a warning), as a common flow used in user build scripts is "Change defines -> Build Player".
        public static bool IsCompilationInProgress()
        {
#pragma warning disable CS0612 // Type or member is obsolete
            return Instance.IsCompilationTaskCompiling() || Instance.IsAnyAssemblyBuilderCompiling();
#pragma warning restore CS0612 // Type or member is obsolete
        }

        [RequiredByNativeCode]
        public static void IsCompiling(out bool isCompiling)
        {
            isCompiling = MsBuildCompilationInterface.IsEnabled() ? MsBuildCompilationInterface.Instance.IsCompiling() : Instance.IsCompiling();
        }

        [RequiredByNativeCode]
        public static EditorCompilation.CompileStatus TickCompilationPipeline(EditorScriptCompilationOptions options, BuildTarget platform, int subtarget, string[] extraScriptingDefines, bool allowBlocking)
        {
            try
            {
                return Instance.TickCompilationPipeline(options, platform, subtarget, extraScriptingDefines, allowBlocking);
            }
            catch (Exception e)
            {
                LogException(e);
                return EditorCompilation.CompileStatus.CompilationFailed;
            }
        }

        [RequiredByNativeCode]
        public static EditorCompilation.TargetAssemblyInfo[] GetTargetAssemblyInfos()
        {
            return Instance.GetTargetAssemblyInfos();
        }

        [RequiredByNativeCode]
        public static EditorCompilation.TargetAssemblyInfo[] GetCompatibleTargetAssemblyInfos(EditorScriptCompilationOptions definesOptions, BuildTarget platform, string[] extraScriptingDefines = null)
        {
            var scriptAssemblySettings = Instance.CreateScriptAssemblySettings(platform, EditorUserBuildSettings.GetActiveSubtargetFor(platform), definesOptions, extraScriptingDefines);
            return Instance.GetTargetAssemblyInfos(scriptAssemblySettings);
        }

        [RequiredByNativeCode]
        internal static void DeconstructTargetAssemblyInfoArrayElementRaw(EditorCompilation.TargetAssemblyInfo[] array, int index, out object name, out int flags)
        {
            ref EditorCompilation.TargetAssemblyInfo tmp = ref array[index];
            name = tmp.Name;
            flags = (int)tmp.Flags;
        }

        [RequiredByNativeCode]
        internal static void ReconstructPrecompiledAssemblyArrayElementRaw(PrecompiledAssembly[] array, int index, string path, int flags)
        {
            ref PrecompiledAssembly tmp = ref array[index];
            tmp.Path = path;
            tmp.Flags = (AssemblyFlags)flags;
        }

        public static EditorCompilation.TargetAssemblyInfo GetTargetAssembly(string scriptPath)
        {
            if (MsBuildCompilationInterface.IsEnabled())
                return MsBuildCompilationInterface.Instance.GetTargetAssembly(scriptPath);
            return Instance.GetTargetAssembly(scriptPath);
        }

        [RequiredByNativeCode]
        private static void GetTargetAssemblyNameAndFlags(string scriptPath, out string name, out int flags)
        {
            var info = GetTargetAssembly(scriptPath);
            name = info.Name;
            flags = (int)info.Flags;
        }

        public static EditorScriptCompilationOptions GetAdditionalEditorScriptCompilationOptions(
            AssembliesType assembliesType)
        {
            var options = GetAdditionalEditorScriptCompilationOptions();

            switch (assembliesType)
            {
                case AssembliesType.Editor:
                    options |= EditorScriptCompilationOptions.BuildingIncludingTestAssemblies;
                    options |= EditorScriptCompilationOptions.BuildingForEditor;
                    options |= EditorScriptCompilationOptions.BuildingWithAsserts;
                    options |= EditorScriptCompilationOptions.BuildingWithInstrumentation;
                    break;
                case AssembliesType.Player:
                    options |= EditorScriptCompilationOptions.BuildingIncludingTestAssemblies;
                    options &= ~EditorScriptCompilationOptions.BuildingForEditor;
                    options |= GetManagedCodeVariantOptions(NamedBuildTarget.FromActiveSettings(EditorUserBuildSettings.activeBuildTarget));
                    break;
                case AssembliesType.PlayerWithoutTestAssemblies:
                    options &= ~EditorScriptCompilationOptions.BuildingIncludingTestAssemblies;
                    options &= ~EditorScriptCompilationOptions.BuildingForEditor;
                    options |= GetManagedCodeVariantOptions(NamedBuildTarget.FromActiveSettings(EditorUserBuildSettings.activeBuildTarget));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(assembliesType));
            }

            return options;
        }

        internal static EditorScriptCompilationOptions GetManagedCodeVariantOptions(NamedBuildTarget buildTarget)
            => GetManagedCodeVariantOptions(PlayerSettings.GetManagedCodeVariant(buildTarget));

        internal static EditorScriptCompilationOptions GetManagedCodeVariantOptions(ManagedCodeVariant variant)
        {
            var options = EditorScriptCompilationOptions.BuildingEmpty;
            if (variant <= ManagedCodeVariant.Instrumented)
            {
                options |= EditorScriptCompilationOptions.BuildingWithInstrumentation;
                if (variant <= ManagedCodeVariant.Checked)
                {
                    options |= EditorScriptCompilationOptions.BuildingWithAsserts;
                    if (variant == ManagedCodeVariant.Debug)
                        options |= EditorScriptCompilationOptions.BuildingWithoutOptimization;
                }
            }
            return options;
        }

        public static EditorScriptCompilationOptions GetAdditionalEditorScriptCompilationOptions()
        {
            var options = EditorScriptCompilationOptions.BuildingEmpty;

            if (PlayerSettings.UseDeterministicCompilation)
                options |= EditorScriptCompilationOptions.BuildingUseDeterministicCompilation;

            return options;
        }
    }
}
