// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor.Search
{
    [UnityEngine.Bindings.VisibleToOtherModules("UnityEditor.ProjectAuditorModule")]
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
