// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Scripting;

namespace UnityEditor.Search
{
    // Also called by the native SearchService (Editor/Src/Search/SearchService.h) through the callbacks the QuickSearch
    // module registers (Editor/Modules/QuickSearch/SearchIndexingService.h), to tell the artifact service about the indexing of
    // the default search database.
    [UnityEngine.Bindings.VisibleToOtherModules("UnityEditor.ProjectAuditorModule")]
    [RequiredByNativeCode]
    static class SearchIndexingService
    {
        [NoAutoStaticsCleanup] // Test-only bool override flag with no user references; safe to persist across reload.
        private static bool m_IsIndexReadyOverride;
        [NoAutoStaticsCleanup] // Test-only bool override flag with no user references; safe to persist across reload.
        private static bool m_IsIndexReady;
        [NoAutoStaticsCleanup] // Test-only bool override flag with no user references; safe to persist across reload.
        private static bool m_CanRestartIndexing;

        public static bool IsDeepIndexingEnabled()
        {
            var db = SearchDatabase.GetDefaultSearchDatabase();
            return db.settings.options.extended;
        }

        public static bool IsPackageIndexingEnabled()
        {
            var db = SearchDatabase.GetDefaultSearchDatabase();
            foreach(var root in db.settings.roots)
            {
                if (root.Equals("Packages", StringComparison.InvariantCultureIgnoreCase))
                    return true;
            }
            return false;
        }

        public static void ChangeIndexingSettings(bool deepIndexing, bool packageIndexing, Action indexingReady = null)
        {
            var settingsDirty = false;
            var db = SearchDatabase.GetDefaultSearchDatabase();
            if (db.settings.options.extended != deepIndexing)
            {
                db.settings.options.extended = deepIndexing;
                settingsDirty = true;
            }

            if (IsPackageIndexingEnabled() != packageIndexing)
            {
                var roots = new List<string>();
                foreach (var root in db.settings.roots)
                {
                    if (root.Equals("Packages", StringComparison.InvariantCultureIgnoreCase))
                        continue;
                    roots.Add(root);
                }
                if (packageIndexing)
                {
                    roots.Add("Packages");
                }
                db.settings.roots = roots.ToArray();
                settingsDirty = true;
            }

            if (settingsDirty)
                db.SaveSettingsOptions(true);

            if (indexingReady != null)
                WaitForForIndexReady(indexingReady);
        }

        public static bool IsIndexReady()
        {
            if (m_IsIndexReadyOverride)
                return m_IsIndexReady;
            return SearchDatabase.GetDefaultSearchDatabase().ready;
        }

        // True when the user canceled indexing and nothing will restart it on its own.
        public static bool CanRestartIndexing()
        {
            if (m_IsIndexReadyOverride)
                return m_CanRestartIndexing;
            return SearchDatabase.GetDefaultSearchDatabase().canRestartIndexing;
        }

        public static void RestartIndexing()
        {
            if (m_IsIndexReadyOverride)
            {
                m_CanRestartIndexing = false;
                return;
            }
            SearchDatabase.GetDefaultSearchDatabase().RestartIndexing();
        }

        public static void WaitForForIndexReady(Action indexingReady)
        {
            if (IsIndexReady())
            {
                indexingReady?.Invoke();
            }
            else
            {
                Utils.CallDelayed(() => WaitForForIndexReady(indexingReady), 1d);
            }
        }

        public static void ForceRebuildIndex()
        {
            SearchDatabase.ForceRebuildIndex(SearchDatabase.GetDefaultSearchDatabase());
        }

        // Keep in sync with SearchService::IndexingState (Editor/Src/Search/SearchService.h).
        internal enum IndexingState
        {
            InProgress = 0,
            Complete = 1,
            Failed = 2,
            Canceled = 3,
        }

        internal static IndexingState GetIndexingState()
        {
            if (!SearchInit.HasIndexingOnStartupStarted())
            {
                if (SearchInit.HasIndexingOnStartupFailed())
                    return IndexingState.Failed;
                return SearchInit.IsIndexingOnStartupEnabled() ? IndexingState.InProgress : IndexingState.Complete;
            }

            // Changes from the last refresh are sent to the database after a delay.
            if (SearchMonitor.HasPendingContentRefresh())
                return IndexingState.InProgress;

            var db = SearchDatabase.FindDefaultSearchDatabase();
            if (!db)
                return IndexingState.Complete;
            if (db.LoadingState == SearchDatabase.LoadState.Error)
                return IndexingState.Failed;
            if (db.LoadingState == SearchDatabase.LoadState.Canceled)
                return IndexingState.Canceled;
            return db.IsIndexingComplete() ? IndexingState.Complete : IndexingState.InProgress;
        }

        [RequiredByNativeCode]
        internal static int GetIndexingStateForNativeCode()
        {
            return (int)GetIndexingState();
        }

        // For each asset path, the class id ("assembly:namespace:class") of the index importer that indexes it, or ""
        // when the default search database does not index it.
        [RequiredByNativeCode]
        internal static string[] GetIndexImporterClassIds(string[] assetPaths)
        {
            var classIds = new string[assetPaths.Length];
            var db = SearchDatabase.FindDefaultSearchDatabase();
            var settings = db ? db.settings : SearchDatabase.LoadDefaultSettings();
            if (settings == null || settings.options.disabled)
            {
                Array.Fill(classIds, string.Empty);
                return classIds;
            }

            // Before the database exists, an indexer over in-memory storage tells which paths the settings exclude.
            using var fallbackIndex = db && db.index != null ? null : SearchDatabase.CreateIndexer(settings, null, new SearchIndexArtifactStorage());
            var index = fallbackIndex ?? db.index;
            var classIdsByType = new Dictionary<Type, string>();
            for (var i = 0; i < assetPaths.Length; ++i)
            {
                var assetPath = assetPaths[i];
                if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath) || index.SkipEntry(assetPath, true))
                {
                    classIds[i] = string.Empty;
                    continue;
                }

                var importerType = SearchDatabase.GetIndexImporterTypeForAsset(settings, assetPath);
                if (!classIdsByType.TryGetValue(importerType, out var classId))
                {
                    classId = GetClassId(importerType);
                    classIdsByType.Add(importerType, classId);
                }
                classIds[i] = classId;
            }

            return classIds;
        }

        // As BuildScriptClassId (Runtime/Mono/MonoScript.h), which names scripted importers in an ImporterID.
        static string GetClassId(Type type)
        {
            return type.Assembly.GetName().Name + ":" + type.Namespace + ":" + type.Name;
        }

        #region Test API
        internal static void SetIndexReadyOverride(bool useOverride, bool isIndexReady, bool canRestartIndexing = false)
        {
            m_IsIndexReadyOverride = useOverride;
            m_IsIndexReady = isIndexReady;
            m_CanRestartIndexing = canRestartIndexing;
        }
        #endregion
    }
}
