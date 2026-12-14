// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Collections.Generic;
using System.IO;
using System.Text;
using System;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.Profiling;
using UnityEngine;

namespace UnityEditor.Search
{
    static partial class SearchInit
    {
        const string k_IndexingOnEditorStartupStartedKey = "IndexingOnEditorStartup_Started";

        // A code reload schedules the startup indexing again.
        [AutoStaticsCleanupOnCodeReload]
        static bool s_IndexingOnStartupFailed;

        [InitializeOnLoadMethod]
        internal static void ScheduleIndexationOnStartup()
        {
            EditorApplication.wantsToQuit -= UnityQuit;
            EditorApplication.wantsToQuit += UnityQuit;

            var indexOnStartup = IsIndexingOnStartupEnabled();
            Console.WriteLine($"ScheduleIndexationOnStartup MainProcess:{Utils.IsMainProcess()} IndexOnStartup:{indexOnStartup}");

            // Further code reloads must not restart the indexing once it has started.
            if (!indexOnStartup || HasIndexingOnStartupStarted())
            {
                return;
            }

            EditorApplication.delayCall -= IndexationOnStartup;
            EditorApplication.delayCall += IndexationOnStartup;
        }

        // Do not run indexing on startup if we are in a secondary process. In artifact-service mode, only the
        // -artifact-service-mode-indexing argument decides, whatever the Search settings say.
        internal static bool IsIndexingOnStartupEnabled()
        {
            if (!Utils.IsMainProcess() || EditorUtility.isInSafeMode)
                return false;

            if (UnityEditor.SearchService.SearchService.ArtifactServiceModeEnabled())
                return UnityEditor.SearchService.SearchService.ArtifactServiceModeIndexingEnabled();

            return SearchSettings.indexOnEditorStartup;
        }

        internal static bool HasIndexingOnStartupStarted()
        {
            return SessionState.GetBool(k_IndexingOnEditorStartupStartedKey, false);
        }

        internal static bool HasIndexingOnStartupFailed()
        {
            return s_IndexingOnStartupFailed;
        }

        struct MarkerData
        {
            public string name;
            public double avgTime;
            public int sampleCount;
            public double totalTime;
        }

        static void LogPerf(StringBuilder builder, string lineMsg)
        {
            builder.AppendLine(lineMsg);
        }

        internal static bool UnityQuit()
        {
            if (SearchSettings.logIndexingPerformanceReport)
            {
                var perTypeMarkers = new List<MarkerData>();
                var genericMarkers = new List<MarkerData>();

                var reportDir = "Logs/IndexingPerformanceReport";
                if (!Directory.Exists(reportDir))
                {
                    Directory.CreateDirectory(reportDir);
                }

                var report = new StringBuilder();
                LogPerf(report, $"[Indexing Performance] All time units in seconds");
                var trackerNames = EditorPerformanceTracker.GetAvailableTrackers();
                foreach (var trackerName in trackerNames)
                {
                    if (trackerName.StartsWith("SearchImporter") || trackerName.StartsWith("NativeImporter"))
                    {
                        var sampleCount = EditorPerformanceTracker.GetSampleCount(trackerName);
                        var totalTime = EditorPerformanceTracker.GetTotalTime(trackerName);
                        var avgTime = EditorPerformanceTracker.GetAverageTime(trackerName);

                        var markerData = new MarkerData()
                        {
                            name = trackerName,
                            avgTime = avgTime,
                            sampleCount = sampleCount,
                            totalTime = totalTime
                        };
                        if (trackerName.StartsWith("SearchImporter.per_ext"))
                        {
                            perTypeMarkers.Add(markerData);
                        }
                        else
                        {
                            genericMarkers.Add(markerData);
                        }
                    }
                }

                foreach (var marker in genericMarkers)
                {
                    LogPerf(report, $"{marker.name} samples:{marker.sampleCount} totalTime:{marker.totalTime} avgTime:{marker.avgTime}");
                }

                foreach (var marker in perTypeMarkers)
                {
                    LogPerf(report, $"{marker.name} samples:{marker.sampleCount} totalTime:{marker.totalTime} avgTime:{marker.avgTime}");
                }

                var projectName = Path.GetFileName(Application.dataPath.Replace("/Assets", ""));
                var dateTime = DateTime.Now;
                var fileName = $"{reportDir}/{projectName}{dateTime:yyyy-MM-dd_HH-mm-ss}.log";
                File.WriteAllText(fileName, report.ToString());
            }
            return true;
        }

        internal static void IndexationOnStartup()
        {
            Console.WriteLine("Start Indexing on Editor startup");

            SearchDatabase db;
            try
            {
                // Acessing the default DB will import it and start Indexing.
                db = SearchDatabase.GetDefaultSearchDatabase();
            }
            catch (Exception e)
            {
                s_IndexingOnStartupFailed = true;
                Debug.LogException(e);
                return;
            }

            // IndexingOnEditorStartup_Started is Used to signal that we already have started indexing and that further code reload shouldn't restart it.
            SessionState.SetBool(k_IndexingOnEditorStartupStartedKey, true);
            Console.WriteLine($"[Indexing] Starting Initial Indexing for {db.name}");
        }
    }
}
