// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using Unity.ProjectAuditor.Editor.Core;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Unity.ProjectAuditor.Editor.Modules
{
    internal class AssetsModuleLightmapperAnalyzer : AssetsModuleAnalyzer
    {
        internal const string PAA8000 = nameof(PAA8000);

        internal static readonly Descriptor k_RemovedLightmapperDescriptor = new Descriptor
            (
            PAA8000,
            "Lighting Settings: Removed lightmapper",
            Areas.Quality | Areas.Upgrade,
            "These Lighting Settings were saved with a lightmapper that has been removed. Unity bakes them with the Progressive GPU Lightmapper instead, or with the Unity Compute Light Baker if it's the <b>Default Light Baker</b> in <b>Project Settings > Graphics</b>. Baked lighting results can differ, and a large scene that baked on the CPU might not fit in GPU memory.",
            "Rebake the lighting in the scenes that use these Lighting Settings. If the bake runs out of memory, set <b>GPU Baking Profile</b> in the <b>Lighting</b> window to <b>Low Memory Usage</b> or <b>Lowest Memory Usage</b>, reduce <b>Max Lightmap Size</b>, or set <b>Default Light Baker</b> in <b>Project Settings > Graphics</b> to <b>Unity Compute Light Baker</b>."
            )
        {
            MessageFormat = "'{0}' uses the removed {1} lightmapper",
            DocumentationUrl = "https://docs.unity3d.com/Manual/progressive-lightmapper.html",
            Fixer = (issue, analysisParams) =>
            {
                if (EditorApplication.isPlaying)
                {
                    Debug.LogWarning($"Cannot fix asset at '{issue.RelativePath}' in Play mode.");
                    return false;
                }

                if (InternalEditorUtility.IsReadOnlyAsset(issue.RelativePath, out _))
                {
                    Debug.LogWarning($"Cannot fix asset at '{issue.RelativePath}' because it's readonly.");
                    return false;
                }

                // Unity upgrades the lightmapper on load without marking the asset dirty, so writing the upgrade to
                // disk needs a forced reserialization.
                AssetDatabase.ForceReserializeAssets(new[] { issue.RelativePath }, ForceReserializeAssetsOptions.ReserializeAssets);
                return true;
            }
        };

        // Serialized values of LightingSettings.Lightmapper for the removed backends
        const int k_BakeBackendEnlighten = SerializedLightingSettingsReader.k_BakeBackendEnlighten;
        const int k_BakeBackendProgressiveCPU = 1;

        public override void Initialize(Action<Descriptor> registerDescriptor)
        {
            registerDescriptor(k_RemovedLightmapperDescriptor);
        }

        public override IEnumerable<ReportItem> Analyze(AssetAnalysisContext context)
        {
            var assetPath = context.AssetPath;
            if (!assetPath.EndsWith(".lighting", StringComparison.OrdinalIgnoreCase) &&
                !assetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                yield break;

            // The lightmapper is not used when Baked Global Illumination is disabled
            if (!SerializedLightingSettingsReader.TryRead(assetPath, out var settings) ||
                !settings.HasBakeBackend ||
                !settings.EnableBakedLightmaps)
                yield break;

            string lightmapperName;
            switch (settings.BakeBackend)
            {
                case k_BakeBackendEnlighten:
                    lightmapperName = "Enlighten Baked Global Illumination";
                    break;
                case k_BakeBackendProgressiveCPU:
                    lightmapperName = "Progressive CPU";
                    break;
                default:
                    yield break;
            }

            yield return context.CreateIssue
            (
                IssueCategory.AssetIssue,
                k_RemovedLightmapperDescriptor.Id,
                Path.GetFileName(assetPath),
                lightmapperName
            )
            .WithLocation(assetPath)
            .WithUpgradeProperties("7000.0", null, null);
        }
    }
}
