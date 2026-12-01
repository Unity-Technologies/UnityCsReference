// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using Unity.ProjectAuditor.Editor.Core;
using UnityEditor;
using UnityEngine;

namespace Unity.ProjectAuditor.Editor.Modules
{
    internal class AssetsModuleLightingDataAnalyzer : AssetsModuleAnalyzer
    {
        internal const string PAA8002 = nameof(PAA8002);

        internal static readonly Descriptor k_EnlightenLightingDataDescriptor = new Descriptor
            (
            PAA8002,
            "Lighting Data: Unused Enlighten Realtime Global Illumination data",
            Areas.Quality | Areas.Upgrade,
            "This Lighting Data asset contains Enlighten Realtime Global Illumination data. Enlighten Realtime Global Illumination has been removed, so Unity no longer uses this data, and the scene that uses this asset gets no real-time indirect lighting from it. The scene looks darker until you rebake it, and Unity doesn't prompt you to rebake.",
            "Rebake the scene that uses this Lighting Data asset. This replaces the asset with one that has no Enlighten data. To keep the indirect lighting, first enable <b>Bake Environment Lighting</b> and <b>Bake Realtime Emission</b> in the <b>Lighting</b> window, and set the real-time lights that should add indirect lighting to <b>Mixed</b> or <b>Baked</b>."
            )
        {
            MessageFormat = "'{0}' contains unused Enlighten Realtime Global Illumination data",
            DocumentationUrl = "https://docs.unity3d.com/Manual/lighting-window.html",
        };

        public override void Initialize(Action<Descriptor> registerDescriptor)
        {
            registerDescriptor(k_EnlightenLightingDataDescriptor);
        }

        public override IEnumerable<ReportItem> Analyze(AssetAnalysisContext context)
        {
            var assetPath = context.AssetPath;
            if (!assetPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) ||
                AssetDatabase.GetMainAssetTypeAtPath(assetPath) != typeof(LightingDataAsset))
                yield break;

            var wasLoaded = AssetDatabase.IsMainAssetAtPathLoaded(assetPath);
            var lightingData = AssetDatabase.LoadAssetAtPath<LightingDataAsset>(assetPath);
            if (lightingData == null)
                yield break;

            // Enlighten systems for realtime lightmaps, or probe sets for realtime light probes only
            var hasEnlightenData = lightingData.hasEnlightenData;

            // Enlighten data can be large, so don't keep Lighting Data assets in memory that only the analysis loaded
            if (!wasLoaded)
                Resources.UnloadAsset(lightingData);

            if (!hasEnlightenData)
                yield break;

            yield return context.CreateIssue
            (
                IssueCategory.AssetIssue,
                k_EnlightenLightingDataDescriptor.Id,
                GetDisplayName(assetPath)
            )
            .WithLocation(assetPath)
            .WithUpgradeProperties("7000.0", null, null);
        }

        // Baked Lighting Data assets share one file name and sit in a folder named after their scene
        static string GetDisplayName(string assetPath)
        {
            return Path.GetFileName(Path.GetDirectoryName(assetPath)) + "/" + Path.GetFileName(assetPath);
        }
    }
}
