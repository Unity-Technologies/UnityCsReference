// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace UnityEditor
{
    // Where names come from. The project's AssetDatabase in the Editor. Fixed tables in tests.
    interface ILoadableAssetNameSource
    {
        // Empty when the GUID is not an asset of the open project.
        string GUIDToAssetPath(string guid);

        // None when the asset is not found.
        EntityId GetMainAsset(string assetPath);

        // The asset's sub-assets by local identifier, such as a model's meshes and materials.
        IReadOnlyDictionary<long, LoadableSubAsset> GetSubAssets(string assetPath);

        // Forgets what was looked up, for when assets were added, renamed, moved or deleted.
        void Clear();
    }

    readonly struct LoadableSubAsset
    {
        public LoadableSubAsset(string name, Texture2D icon, EntityId entityId)
        {
            this.name = name;
            this.icon = icon;
            this.entityId = entityId;
        }

        public string name { get; }
        public Texture2D icon { get; }
        public EntityId entityId { get; }
    }

    // Reads what the Project window shows, so none of the assets' objects is loaded.
    sealed class AssetDatabaseLoadableNameSource : ILoadableAssetNameSource
    {
        // Main assets by GUID, per folder. Finding one walks its folder, so the walk records them all.
        readonly Dictionary<string, Dictionary<string, EntityId>> m_MainAssets = new Dictionary<string, Dictionary<string, EntityId>>();

        public string GUIDToAssetPath(string guid)
        {
            return AssetDatabase.GUIDToAssetPath(guid);
        }

        public EntityId GetMainAsset(string assetPath)
        {
            var folder = GetFolder(assetPath);
            if (!m_MainAssets.TryGetValue(folder, out var mainAssets))
            {
                mainAssets = new Dictionary<string, EntityId>();
                var iterator = new HierarchyIterator(folder);
                while (iterator.Next(Array.Empty<EntityId>()))
                {
                    if (iterator.isMainRepresentation)
                        mainAssets[iterator.guid] = iterator.entityId;
                }
                m_MainAssets.Add(folder, mainAssets);
            }
            return mainAssets.TryGetValue(AssetDatabase.AssetPathToGUID(assetPath), out var mainAsset) ? mainAsset : EntityId.None;
        }

        public IReadOnlyDictionary<long, LoadableSubAsset> GetSubAssets(string assetPath)
        {
            var subAssets = new Dictionary<long, LoadableSubAsset>();
            var mainAsset = GetMainAsset(assetPath);
            if (mainAsset == EntityId.None)
                return subAssets;

            var iterator = new HierarchyIterator(GetFolder(assetPath));
            var expanded = new[] { mainAsset };
            if (iterator.Find(mainAsset, expanded))
            {
                var depth = iterator.depth;
                while (iterator.Next(expanded) && iterator.depth > depth)
                {
                    var localId = unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(iterator.entityId).targetObjectId);
                    subAssets[localId] = new LoadableSubAsset(iterator.name, iterator.icon, iterator.entityId);
                }
            }
            return subAssets;
        }

        public void Clear()
        {
            m_MainAssets.Clear();
        }

        static string GetFolder(string assetPath)
        {
            return Path.GetDirectoryName(assetPath).Replace('\\', '/');
        }
    }

    // Names the files of a frame. Consecutive frames list mostly the same files, so what was looked up
    // is kept until the project changes.
    sealed class LoadableAssetNameResolver
    {
        readonly ILoadableAssetNameSource m_Source;
        readonly Dictionary<(uint, uint, uint, uint, byte), LoadableAssetName> m_Assets = new Dictionary<(uint, uint, uint, uint, byte), LoadableAssetName>();
        readonly Dictionary<string, IReadOnlyDictionary<long, LoadableSubAsset>> m_SubAssets = new Dictionary<string, IReadOnlyDictionary<long, LoadableSubAsset>>();
        readonly Dictionary<string, int> m_FilesPerPath = new Dictionary<string, int>();

        public LoadableAssetNameResolver(ILoadableAssetNameSource source)
        {
            m_Source = source;
        }

        public void Clear()
        {
            m_Assets.Clear();
            m_SubAssets.Clear();
            m_Source.Clear();
        }

        // Several files built from one asset share its path, so those get the name of their sub-asset too.
        public LoadableAssetName[] Resolve(IReadOnlyList<LoadableProfilerFileRow> files)
        {
            var names = new LoadableAssetName[files.Count];
            m_FilesPerPath.Clear();
            for (var i = 0; i < files.Count; ++i)
            {
                var file = files[i];
                var key = (file.assetGuid0, file.assetGuid1, file.assetGuid2, file.assetGuid3, file.kind);
                if (!m_Assets.TryGetValue(key, out names[i]))
                {
                    names[i] = LoadableProfilerAssetNames.ResolveAsset(file, m_Source);
                    m_Assets.Add(key, names[i]);
                }

                if (names[i].assetPath != null)
                {
                    m_FilesPerPath.TryGetValue(names[i].assetPath, out var count);
                    m_FilesPerPath[names[i].assetPath] = count + 1;
                }
            }

            for (var i = 0; i < files.Count; ++i)
            {
                var path = names[i].assetPath;
                if (path != null && m_FilesPerPath[path] > 1 && GetSubAssets(path).TryGetValue(files[i].localIdentifierInFile, out var subAsset))
                    names[i] = new LoadableAssetName($"{path} › {subAsset.name}", path, subAsset: subAsset);
            }

            return names;
        }

        // The object to show for a file: the sub-asset its label names, otherwise the asset. None when
        // the file is not an asset of the open project.
        public EntityId GetObject(string assetPath, LoadableSubAsset? subAsset)
        {
            if (assetPath == null)
                return EntityId.None;
            return subAsset?.entityId ?? m_Source.GetMainAsset(assetPath);
        }

        IReadOnlyDictionary<long, LoadableSubAsset> GetSubAssets(string assetPath)
        {
            if (!m_SubAssets.TryGetValue(assetPath, out var subAssets))
            {
                subAssets = m_Source.GetSubAssets(assetPath);
                m_SubAssets.Add(assetPath, subAssets);
            }
            return subAssets;
        }
    }

    readonly struct LoadableAssetName
    {
        public LoadableAssetName(string label, string assetPath, bool notInProject = false, LoadableSubAsset? subAsset = null)
        {
            this.label = label;
            this.assetPath = assetPath;
            this.notInProject = notInProject;
            this.subAsset = subAsset;
        }

        public string label { get; }

        // Null when the file is not an asset of the open project, so there is nothing to select.
        public string assetPath { get; }

        // The file was built from a project asset that the open project does not have.
        public bool notInProject { get; }

        // Set when several files come from the asset and this one holds this sub-asset.
        public LoadableSubAsset? subAsset { get; }
    }

    // Turns the identity a content file reports, its source asset GUID, local identifier and kind, into a
    // label. The runtime has no names: the Editor finds them in the open project.
    static class LoadableProfilerAssetNames
    {
        const string k_BuiltinExtraResourcesGuid = "0000000000000000f000000000000000";
        const string k_HexDigits = "0123456789abcdef";

        public const string BuiltinResourcesLabel = "Built-in resources";
        public const string BuiltinExtraResourcesLabel = "Built-in extra resources";
        public const string ScriptsLabel = "Scripts";
        public const string UnknownFileLabel = "Unknown content file";

        // Same text as the native GUIDToString: every 32-bit word, lowest nibble first.
        public static string GetGuidString(in LoadableProfilerFileRow row)
        {
            var text = new StringBuilder(32);
            AppendWord(text, row.assetGuid0);
            AppendWord(text, row.assetGuid1);
            AppendWord(text, row.assetGuid2);
            AppendWord(text, row.assetGuid3);
            return text.ToString();
        }

        static void AppendWord(StringBuilder text, uint word)
        {
            for (var i = 0; i < 8; ++i)
                text.Append(k_HexDigits[(int)((word >> (i * 4)) & 0xf)]);
        }

        static bool IsEmptyGuid(in LoadableProfilerFileRow row)
        {
            return row.assetGuid0 == 0 && row.assetGuid1 == 0 && row.assetGuid2 == 0 && row.assetGuid3 == 0;
        }

        public static LoadableAssetName ResolveAsset(in LoadableProfilerFileRow file, ILoadableAssetNameSource source)
        {
            switch ((LoadableProfilerFileKind)file.kind)
            {
                case LoadableProfilerFileKind.DefaultResources:
                    return new LoadableAssetName(BuiltinResourcesLabel, null);
                case LoadableProfilerFileKind.MonoScript:
                    return new LoadableAssetName(ScriptsLabel, null);
            }

            if (IsEmptyGuid(file))
                return new LoadableAssetName(UnknownFileLabel, null);

            var guid = GetGuidString(file);
            if (guid == k_BuiltinExtraResourcesGuid)
                return new LoadableAssetName(BuiltinExtraResourcesLabel, null);

            var path = source.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? new LoadableAssetName(guid, null, true) : new LoadableAssetName(path, path);
        }
    }
}
