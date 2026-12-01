// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Pool;

namespace Unity.UIToolkit.Editor;

partial class UIAssetDeleteProcessor : AssetModificationProcessor
{
    static readonly string k_DeleteTitle = L10n.Tr("Discard Unsaved Changes", null);
    static readonly string k_DeleteMessage = L10n.Tr("Deleting '{0}' discards unsaved changes to:\n{1}", null);
    static readonly string k_DeleteButton = L10n.Tr("Delete", null);
    static readonly string k_CancelButton = L10n.Tr("Cancel", null);

    [AutoStaticsCleanupOnCodeReload]
    internal static Func<string, IReadOnlyList<string>, bool> ConfirmDelete;

    static bool DefaultConfirmDelete(string assetPath, IReadOnlyList<string> unsavedPaths)
        => Application.isBatchMode || EditorUtility.DisplayDialog(k_DeleteTitle,
            string.Format(k_DeleteMessage, assetPath, string.Join("\n", unsavedPaths)), k_DeleteButton, k_CancelButton);

    static AssetDeleteResult OnWillDeleteAsset(string assetPath, RemoveAssetOptions options)
    {
        var registry = UIAssetRegistry.LiveInstance;
        if (registry == null)
            return AssetDeleteResult.DidNotDelete;

        using var _ = ListPool<UnityEngine.Object>.Get(out var dirty);
        registry.CollectDirtyAssetsAtOrUnder(assetPath, dirty);
        if (dirty.Count == 0)
            return AssetDeleteResult.DidNotDelete;

        var unsavedPaths = new List<string>(dirty.Count);
        foreach (var asset in dirty)
            unsavedPaths.Add(AssetDatabase.GetAssetPath(asset));

        if (!(ConfirmDelete ?? DefaultConfirmDelete)(assetPath, unsavedPaths))
            return AssetDeleteResult.FailedDelete;

        foreach (var asset in dirty)
            registry.DiscardSingleAsset(asset);

        return AssetDeleteResult.DidNotDelete;
    }
}
