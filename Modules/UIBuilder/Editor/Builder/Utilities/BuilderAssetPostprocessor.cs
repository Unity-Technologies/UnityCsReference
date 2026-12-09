// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using UnityEditor;
using Unity.Scripting.LifecycleManagement;

namespace Unity.UI.Builder
{
    internal interface IBuilderPerFileAssetPostprocessor
    {
        void OnPostProcessAsset(string assetPath);
    }

    internal interface IBuilderAssetPostprocessor
    {
        void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths);
    }

    internal interface IBuilderOneTimeAssetPostprocessor
    {
        void OnPostProcessAsset();
    }

    internal partial class BuilderAssetPostprocessor : AssetPostprocessor
    {
        [AutoStaticsCleanupOnCodeReload]
        private static readonly HashSet<IBuilderPerFileAssetPostprocessor> m_PerFileProcessors =
            new HashSet<IBuilderPerFileAssetPostprocessor>();

        [AutoStaticsCleanupOnCodeReload]
        // Registry of live one-time postprocessors: each owner registers itself from its own
        // initialization, so the cleared set refills as those owners come back.
        [IgnoreForUAL0015("Processor registry refilled as owners re-register from their own initialization")]
        private static readonly HashSet<IBuilderOneTimeAssetPostprocessor> m_OneTimeProcessors =
            new HashSet<IBuilderOneTimeAssetPostprocessor>();

        [AutoStaticsCleanupOnCodeReload]
        private static readonly HashSet<IBuilderAssetPostprocessor> m_Processors =
            new HashSet<IBuilderAssetPostprocessor>();

        public static void Register(IBuilderPerFileAssetPostprocessor processor)
        {
            m_PerFileProcessors.Add(processor);
        }

        public static void Register(IBuilderAssetPostprocessor processor)
        {
            m_Processors.Add(processor);
        }

        public static void Register(IBuilderOneTimeAssetPostprocessor processor)
        {
            m_OneTimeProcessors.Add(processor);
        }

        public static void Unregister(IBuilderPerFileAssetPostprocessor processor)
        {
            m_PerFileProcessors.Remove(processor);
        }

        public static void Unregister(IBuilderAssetPostprocessor processor)
        {
            m_Processors.Remove(processor);
        }

        public static void Unregister(IBuilderOneTimeAssetPostprocessor processor)
        {
            m_OneTimeProcessors.Remove(processor);
        }

        static bool IsBuilderFile(string assetPath)
        {
            if (assetPath.EndsWith(BuilderConstants.UxmlExtension, StringComparison.OrdinalIgnoreCase)
                || assetPath.EndsWith(BuilderConstants.UssExtension, StringComparison.OrdinalIgnoreCase)
                || assetPath.EndsWith(BuilderConstants.TssExtension, StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }

        internal static bool IsOneTimeProcessorRegistered(IBuilderOneTimeAssetPostprocessor processor)
        {
            return m_OneTimeProcessors.Contains(processor);
        }

        static bool ContainsBuilderFile(string[] assetPaths)
        {
            foreach (var path in assetPaths)
            {
                if (!IsBuilderFile(path))
                    continue;
                return true;
            }
            return false;
        }
        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            var importedAssetsContainBuilderFile = ContainsBuilderFile(importedAssets);
            if (!importedAssetsContainBuilderFile && !ContainsBuilderFile(deletedAssets) && !ContainsBuilderFile(movedAssets) && !ContainsBuilderFile(movedFromAssetPaths))
                return;

            foreach (var processor in m_OneTimeProcessors)
                processor.OnPostProcessAsset();

            foreach (var processor in m_Processors)
                processor.OnPostprocessAllAssets(importedAssets, deletedAssets, movedAssets, movedFromAssetPaths);

            if (!importedAssetsContainBuilderFile)
                return;

            // Style sheets go first: processing a document clears the backups its style sheets are compared against.
            DispatchPerFile(importedAssets, styleSheets: true);
            DispatchPerFile(importedAssets, styleSheets: false);
        }

        static void DispatchPerFile(string[] importedAssets, bool styleSheets)
        {
            foreach (string assetPath in importedAssets)
            {
                if (!IsBuilderFile(assetPath))
                    continue;

                var isStyleSheet = !assetPath.EndsWith(BuilderConstants.UxmlExtension, StringComparison.OrdinalIgnoreCase);
                if (isStyleSheet != styleSheets)
                    continue;

                foreach (var processor in m_PerFileProcessors)
                    processor.OnPostProcessAsset(assetPath);
            }
        }
    }
}
