// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using Unity.Scripting.LifecycleManagement;

namespace Unity.UIToolkit.Editor;

internal class Clipboard
{
    public static Clipboard GetClipboardForStage()
    {
        switch (StageUtility.GetCurrentStage())
        {
            case VisualElementEditingStage uiStage:
                return uiStage.Clipboard;
        }

        return s_Clipboard;
    }

    // Fallback clipboard singleton with no rebuild path; must persist across code reloads.
    [NoAutoStaticsCleanup]
    static readonly Clipboard s_Clipboard = new();

    struct CutEntry
    {
        public EntityId DocumentId;
        public int AssetId;
        public VisualElementAsset Asset;
    }

    readonly List<CutEntry> m_CutEntries = new();
    readonly List<VisualElementAsset> m_CutElements = new();
    [NoAutoStaticsCleanup] // batch-mode copy buffer, safe to persist
    static string s_BatchModeCopyBuffer;

    public static string SystemCopyBuffer
    {
        get
        {
            if (Application.isBatchMode || !Application.isHumanControllingUs)
                return s_BatchModeCopyBuffer;
            return GUIUtility.systemCopyBuffer;
        }
        set
        {
            if (Application.isBatchMode || !Application.isHumanControllingUs)
                s_BatchModeCopyBuffer = value;
            else
                GUIUtility.systemCopyBuffer = value;
        }
    }

    public void SetCutElements(IReadOnlyList<VisualElementAsset> cutElements)
    {
        m_CutEntries.Clear();
        for (var i = 0; i < cutElements.Count; ++i)
        {
            var asset = cutElements[i];
            var document = asset?.visualTreeAsset;
            m_CutEntries.Add(new CutEntry
            {
                DocumentId = document != null ? document.GetEntityId() : EntityId.None,
                AssetId = asset?.id ?? 0,
                Asset = asset,
            });
        }
    }

    // Re-deserializing a document replaces its asset instances, so an entry that left the tree is found again by id.
    public IReadOnlyList<VisualElementAsset> GetCutElements()
    {
        m_CutElements.Clear();
        for (var i = 0; i < m_CutEntries.Count; ++i)
        {
            var entry = m_CutEntries[i];
            if (entry.DocumentId != EntityId.None)
            {
                var document = EditorUtility.EntityIdToObject(entry.DocumentId) as VisualTreeAsset;
                var root = document != null ? document.visualTreeNoAlloc : null;
                if (root == null)
                    entry.Asset = null;
                else if (entry.Asset == null || !ReferenceEquals(GetRoot(entry.Asset), root))
                    entry.Asset = FindById(root, entry.AssetId);
                m_CutEntries[i] = entry;
            }
            m_CutElements.Add(entry.Asset);
        }
        return m_CutElements;
    }

    public void GetCutEntries(List<EntityId> documentIds, List<int> assetIds)
    {
        var cutElements = GetCutElements();
        for (var i = 0; i < cutElements.Count; ++i)
        {
            var document = cutElements[i]?.visualTreeAsset;
            if (document == null)
                continue;
            documentIds.Add(document.GetEntityId());
            assetIds.Add(cutElements[i].id);
        }
    }

    public void SetCutEntries(EntityId[] documentIds, int[] assetIds)
    {
        m_CutEntries.Clear();
        m_CutElements.Clear();
        for (var i = 0; i < documentIds.Length && i < assetIds.Length; ++i)
            m_CutEntries.Add(new CutEntry { DocumentId = documentIds[i], AssetId = assetIds[i] });
    }

    public void ClearCutElements()
    {
        m_CutEntries.Clear();
        m_CutElements.Clear();
    }

    static UxmlAsset GetRoot(UxmlAsset asset)
    {
        while (asset.parentAsset != null)
            asset = asset.parentAsset;
        return asset;
    }

    static VisualElementAsset FindById(UxmlAsset asset, int id)
    {
        if (asset.id == id && asset is VisualElementAsset match)
            return match;

        for (var i = 0; i < asset.childCount; ++i)
        {
            var found = FindById(asset[i], id);
            if (found != null)
                return found;
        }
        return null;
    }

    // Clears both the internal cut-element list and the system copy buffer written by CutElementsCommand,
    // so subsequent pastes cannot re-paste the same content via TryPasteCopied.
    public void Clear()
    {
        ClearCutElements();
        SystemCopyBuffer = null;
    }

    public void Dispose()
    {
        ClearCutElements();
    }

    public static bool IsSystemCopyBufferUxml()
    {
        var buffer = SystemCopyBuffer;
        if (string.IsNullOrWhiteSpace(buffer))
            return false;

        var trimmedBuffer = buffer.Trim();
        return trimmedBuffer.StartsWith("<") && trimmedBuffer.EndsWith(">");
    }

    public static bool IsSystemCopyBufferUss()
    {
        var buffer = SystemCopyBuffer;
        if (string.IsNullOrWhiteSpace(buffer))
            return false;

        var trimmedBuffer = buffer.Trim();
        return trimmedBuffer.EndsWith("}");
    }
}
