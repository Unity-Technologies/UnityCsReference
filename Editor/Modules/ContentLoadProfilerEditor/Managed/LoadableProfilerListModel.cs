// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEditor
{
    enum LoadableProfilerColumn
    {
        Asset,
        ContentDirectory,
        ScriptReferences,
        ReferencedBy,
    }

    sealed class LoadableProfilerItem
    {
        // Tells the file apart from every other one in the frame, whatever its label: its identity, its
        // directory, and its position among the files that share both, such as files without an identity.
        public (uint, uint, uint, uint, long, byte, string, int) key { get; set; }

        public string assetLabel { get; set; }
        public string assetPath { get; set; }
        public bool notInProject { get; set; }

        // Set when the label names a sub-asset of the asset.
        public LoadableSubAsset? subAsset { get; set; }
        public int directoryIndex { get; set; }
        public string directoryName { get; set; }
        // Holds from Loadables that scripts loaded and have not released.
        public int scriptReferenceCount { get; set; }

        // Loaded scenes and files that depend on the file, plus its content directory when it holds the
        // file for a root asset.
        public int referencedByCount { get; set; }
        public bool rootAsset { get; set; }
        public bool loading { get; set; }
        public bool loadFailed { get; set; }
    }

    // What the details view lists: one item per resident content file, filtered to a content directory
    // and sorted. Items are rebuilt once per frame state, since neighboring frames without changes
    // share it.
    sealed class LoadableProfilerListModel
    {
        public const int AllDirectories = -1;

        readonly LoadableAssetNameResolver m_Names;
        readonly List<LoadableProfilerItem> m_AllItems = new List<LoadableProfilerItem>();
        readonly List<LoadableProfilerItem> m_Items = new List<LoadableProfilerItem>();
        readonly List<string> m_DirectoryNames = new List<string>();
        LoadableProfilerTables m_Tables;
        bool m_NamesStale;

        // Kept while there are no tables to show, so the filter comes back with the directory.
        string m_DirectoryFilterName;

        public LoadableProfilerListModel(ILoadableAssetNameSource names)
        {
            m_Names = new LoadableAssetNameResolver(names);
        }

        public IReadOnlyList<LoadableProfilerItem> items => m_Items;
        public IReadOnlyList<string> directoryNames => m_DirectoryNames;
        public int directoryFilter { get; private set; } = AllDirectories;
        public LoadableProfilerColumn sortColumn { get; private set; } = LoadableProfilerColumn.Asset;
        public bool sortAscending { get; private set; } = true;

        // Returns whether the items changed. The reader hands out one object per frame state, so a
        // different object is a different state, even from another capture that reuses the tables id.
        public bool SetTables(LoadableProfilerTables tables)
        {
            if (tables == m_Tables && !m_NamesStale)
                return false;

            m_Tables = tables;
            m_NamesStale = false;
            if (tables != null)
                Build(tables);
            else
            {
                m_AllItems.Clear();
                m_DirectoryNames.Clear();
                directoryFilter = AllDirectories;
            }

            Refresh();
            return true;
        }

        // For when assets were renamed, moved or deleted: the next SetTables looks every name up again.
        public void InvalidateNames()
        {
            m_Names.Clear();
            m_NamesStale = true;
        }

        // The object the item's file holds, found without loading it. None when it is not in the project.
        public EntityId GetObject(LoadableProfilerItem item)
        {
            return m_Names.GetObject(item.assetPath, item.subAsset);
        }

        public void SetDirectoryFilter(int directoryIndex)
        {
            directoryFilter = directoryIndex >= 0 && directoryIndex < m_DirectoryNames.Count ? directoryIndex : AllDirectories;
            m_DirectoryFilterName = directoryFilter != AllDirectories ? m_DirectoryNames[directoryFilter] : null;
            Refresh();
        }

        public void SetSort(LoadableProfilerColumn column, bool ascending)
        {
            sortColumn = column;
            sortAscending = ascending;
            Refresh();
        }

        public static string GetDirectoryName(in LoadableProfilerDirectory directory)
        {
            return string.IsNullOrEmpty(directory.buildName) ? $"Content directory {directory.handle}" : directory.buildName;
        }

        void Build(LoadableProfilerTables tables)
        {
            m_DirectoryNames.Clear();
            foreach (var directory in tables.directories)
                m_DirectoryNames.Add(GetDirectoryName(directory));
            NumberRepeatedNames(m_DirectoryNames);

            // The filter follows the name, since directory order changes as builds register.
            directoryFilter = m_DirectoryFilterName != null ? m_DirectoryNames.IndexOf(m_DirectoryFilterName) : AllDirectories;
            if (directoryFilter == AllDirectories)
                m_DirectoryFilterName = null;

            var names = m_Names.Resolve(tables.files);
            var occurrences = new Dictionary<(uint, uint, uint, uint, long, byte, string), int>();
            m_AllItems.Clear();
            for (var i = 0; i < tables.files.Count; ++i)
            {
                var file = tables.files[i];
                var flags = (LoadableProfilerFileFlags)file.flags;
                var directoryName = m_DirectoryNames[(int)file.directoryIndex];
                var identity = (file.assetGuid0, file.assetGuid1, file.assetGuid2, file.assetGuid3, file.localIdentifierInFile, file.kind, directoryName);
                occurrences.TryGetValue(identity, out var occurrence);
                occurrences[identity] = occurrence + 1;
                m_AllItems.Add(new LoadableProfilerItem
                {
                    key = (identity.Item1, identity.Item2, identity.Item3, identity.Item4, identity.Item5, identity.Item6, directoryName, occurrence),
                    assetLabel = names[i].label,
                    assetPath = names[i].assetPath,
                    notInProject = names[i].notInProject,
                    subAsset = names[i].subAsset,
                    directoryIndex = (int)file.directoryIndex,
                    directoryName = directoryName,
                    scriptReferenceCount = file.referenceCount - file.rootAssetReferenceCount,
                    referencedByCount = file.dependentCount + (file.rootAssetReferenceCount > 0 ? 1 : 0),
                    rootAsset = file.rootAssetReferenceCount > 0,
                    loading = (flags & LoadableProfilerFileFlags.Loading) != 0,
                    loadFailed = (flags & LoadableProfilerFileFlags.LoadFailed) != 0,
                });
            }
        }

        // Directories of separate builds can share a build name, such as every Addressables build.
        static void NumberRepeatedNames(List<string> names)
        {
            var counts = new Dictionary<string, int>();
            foreach (var name in names)
            {
                counts.TryGetValue(name, out var count);
                counts[name] = count + 1;
            }

            var numbers = new Dictionary<string, int>();
            for (var i = 0; i < names.Count; ++i)
            {
                if (counts[names[i]] < 2)
                    continue;

                numbers.TryGetValue(names[i], out var number);
                numbers[names[i]] = ++number;
                names[i] = $"{names[i]} ({number})";
            }
        }

        void Refresh()
        {
            m_Items.Clear();
            foreach (var item in m_AllItems)
            {
                if (directoryFilter == AllDirectories || item.directoryIndex == directoryFilter)
                    m_Items.Add(item);
            }

            m_Items.Sort(Compare);
        }

        int Compare(LoadableProfilerItem x, LoadableProfilerItem y)
        {
            var order = CompareColumn(sortColumn, x, y);
            if (!sortAscending)
                order = -order;

            // Ties keep a stable, readable order whatever the sort, also between files with the same label.
            if (order == 0)
                order = string.Compare(x.assetLabel, y.assetLabel, StringComparison.OrdinalIgnoreCase);
            if (order == 0)
                order = string.CompareOrdinal(x.directoryName, y.directoryName);
            if (order == 0)
                order = x.key.Item5.CompareTo(y.key.Item5);
            if (order == 0)
                order = x.key.Item6.CompareTo(y.key.Item6);
            if (order == 0)
                order = x.key.Item8.CompareTo(y.key.Item8);
            return order;
        }

        static int CompareColumn(LoadableProfilerColumn column, LoadableProfilerItem x, LoadableProfilerItem y)
        {
            switch (column)
            {
                case LoadableProfilerColumn.Asset:
                    return string.Compare(x.assetLabel, y.assetLabel, StringComparison.OrdinalIgnoreCase);
                case LoadableProfilerColumn.ContentDirectory:
                    return string.Compare(x.directoryName, y.directoryName, StringComparison.OrdinalIgnoreCase);
                case LoadableProfilerColumn.ScriptReferences:
                    return x.scriptReferenceCount.CompareTo(y.scriptReferenceCount);
                case LoadableProfilerColumn.ReferencedBy:
                    return x.referencedByCount.CompareTo(y.referencedByCount);
                default:
                    throw new ArgumentOutOfRangeException(nameof(column), column, null);
            }
        }
    }
}
