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
using UnityEngine.SceneManagement;

namespace Unity.ProjectAuditor.Editor.Modules
{
    internal class AssetsModuleRealtimeGIAnalyzer : AssetsModuleAnalyzer
    {
        internal const string PAA8001 = nameof(PAA8001);

        internal static readonly Descriptor k_RemovedRealtimeGIDescriptor = new Descriptor
            (
            PAA8001,
            "Lighting Settings: Removed Realtime Global Illumination",
            Areas.Quality | Areas.Upgrade,
            "These Lighting Settings have <b>Realtime Global Illumination</b> enabled. Enlighten Realtime Global Illumination has been removed, so Unity ignores this setting: real-time lights, the environment lighting and materials with real-time emission no longer add indirect lighting at runtime. Scenes that use these Lighting Settings look darker until you rebake them, and Unity doesn't prompt you to rebake.",
            "To get the indirect lighting back, enable <b>Baked Global Illumination</b> in the <b>Lighting</b> window if it's disabled, enable <b>Bake Environment Lighting</b> and <b>Bake Realtime Emission</b>, set the real-time lights that should add indirect lighting to <b>Mixed</b> or <b>Baked</b>, and rebake the scenes. For real-time indirect lighting, use Surface Cache Global Illumination in URP or Screen Space Global Illumination in HDRP."
            )
        {
            MessageFormat = "'{0}' has the removed Enlighten Realtime Global Illumination enabled",
            DocumentationUrl = "https://docs.unity3d.com/Manual/lighting-window.html",
            Fixer = (issue, analysisParams) => ReplaceRealtimeGIWithBakeSettings(issue.RelativePath)
        };

        public override void Initialize(Action<Descriptor> registerDescriptor)
        {
            registerDescriptor(k_RemovedRealtimeGIDescriptor);
        }

        public override IEnumerable<ReportItem> Analyze(AssetAnalysisContext context)
        {
            var assetPath = context.AssetPath;
            if (!assetPath.EndsWith(".lighting", StringComparison.OrdinalIgnoreCase) &&
                !assetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                yield break;

            // The C# and native getters always return false in the Editor,
            // so only the saved value tells whether the Lighting Settings used Enlighten Realtime Global Illumination
            if (!SerializedLightingSettingsReader.TryRead(assetPath, out var settings) ||
                !settings.EnableRealtimeLightmaps)
                yield break;

            yield return context.CreateIssue
            (
                IssueCategory.AssetIssue,
                k_RemovedRealtimeGIDescriptor.Id,
                Path.GetFileName(assetPath)
            )
            .WithLocation(assetPath)
            .WithUpgradeProperties("7000.0", null, null);
        }

        // Clears the saved Realtime Global Illumination setting, and enables Bake Environment Lighting and Bake Realtime Emission
        // so a rebake keeps the indirect lighting that Realtime Global Illumination added
        static bool ReplaceRealtimeGIWithBakeSettings(string assetPath)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning($"Cannot fix asset at '{assetPath}' in Play mode.");
                return false;
            }

            // Reserializing writes text only in Force Text mode. A binary file would keep the setting and hide the issue.
            if (EditorSettings.serializationMode != SerializationMode.ForceText)
            {
                Debug.LogWarning($"Cannot fix asset at '{assetPath}' because Asset Serialization Mode isn't Force Text.");
                return false;
            }

            if (InternalEditorUtility.IsReadOnlyAsset(assetPath, out _))
            {
                Debug.LogWarning($"Cannot fix asset at '{assetPath}' because it's readonly.");
                return false;
            }

            // Changing the file of an open scene makes the Editor ask to reload it, and ignoring that would save the old setting again
            var scene = SceneManager.GetSceneByPath(assetPath);
            if (scene.IsValid() && scene.isLoaded)
            {
                Debug.LogWarning($"Cannot fix scene at '{assetPath}' because it's open. Close the scene first.");
                return false;
            }

            // Reimporting the edited file would discard unsaved changes, such as settings changed in the Lighting window
            if (HasUnsavedChanges(assetPath))
            {
                Debug.LogWarning($"Cannot fix asset at '{assetPath}' because it has unsaved changes. Save the project first.");
                return false;
            }

            // Saving at the current version first writes the bake settings, which version 11 and older files don't have.
            // A scene from before Lighting Settings existed can move its settings into a new Lighting Settings asset.
            AssetDatabase.ForceReserializeAssets(new[] { assetPath }, ForceReserializeAssetsOptions.ReserializeAssets);

            var lightingSettingsPath = assetPath;
            if (assetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) &&
                SerializedLightingSettingsReader.TryReadLightingSettingsAssetGuid(assetPath, out var guid))
            {
                lightingSettingsPath = AssetDatabase.GUIDToAssetPath(guid);
                if (InternalEditorUtility.IsReadOnlyAsset(lightingSettingsPath, out _))
                {
                    Debug.LogWarning($"Cannot fix asset at '{lightingSettingsPath}' because it's readonly.");
                    return false;
                }
            }

            if (!SerializedLightingSettingsReader.TryReplaceRealtimeGIWithBakeSettings(lightingSettingsPath))
            {
                Debug.LogWarning($"Cannot find Realtime Global Illumination enabled in '{lightingSettingsPath}'.");
                return false;
            }

            AssetDatabase.ImportAsset(lightingSettingsPath, ImportAssetOptions.ForceUpdate);
            return true;
        }

        static bool HasUnsavedChanges(string assetPath)
        {
            if (!AssetDatabase.IsMainAssetAtPathLoaded(assetPath))
                return false;

            var asset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            return asset != null && EditorUtility.IsDirty(asset);
        }
    }
}
