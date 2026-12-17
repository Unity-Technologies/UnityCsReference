// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditorInternal;

namespace UnityEditor.Networking
{
    // What a capture is, for a caller with no window open: the switch the native capture gate reads,
    // the target it is reading, and how much of it is in the ring buffer.
    struct WebRequestProfilerCaptureStatus
    {
        public bool profilerEnabled;
        public bool recording;
        public bool profileEditor;
        public bool deepProfiling;
        public bool targetIsEditor;
        public string targetName;
        public int targetId;
        public long firstFrame;
        public long lastFrame;
        public int frameCount;
        public int requestCount;
        public int inFlightCount;
        public int evictedCount;
        public int droppedCount;
        public WebRequestProfilerDropCoverage dropCoverage;
        public bool httpClientSourcePresent;
    }

    struct WebRequestProfilerGroupCount
    {
        public string name;
        public int count;
    }

    sealed class WebRequestProfilerSummary
    {
        public int total;
        public int inFlight;
        public int completed;
        public int failed;

        public List<WebRequestProfilerGroupCount> hosts = new List<WebRequestProfilerGroupCount>();
        public List<WebRequestProfilerGroupCount> statuses = new List<WebRequestProfilerGroupCount>();

        // Percentiles are over finished requests only: an in-flight duration is elapsed-so-far, and
        // mixing those in drags both figures down by an amount nobody can see.
        public int durationSamples;
        public ulong p50DurationNs;
        public ulong p95DurationNs;

        public ulong bytesDownloaded;
        public ulong bytesUploaded;
        // A transport that cannot count bytes contributes nothing, so the totals above are a floor
        // rather than a measurement whenever either of these is set.
        public bool anyUnmeasuredDownload;
        public bool anyUnmeasuredUpload;

        public List<WebRequestProfilerRecord> slowest = new List<WebRequestProfilerRecord>();
        public List<WebRequestProfilerRecord> failures = new List<WebRequestProfilerRecord>();
    }

    // Every field is "match anything" as constructed, so a caller only sets what it filters on.
    sealed class WebRequestProfilerFilter
    {
        public string urlPattern;
        public string method;
        public WebRequestProfilerState? state;
        public WebRequestProfilerSource? source;

        // An exact code, or the leading digit of a class - 4 for 4xx. Zero means either is unset.
        public ushort statusCode;
        public int statusClass;
        public bool failedOnly;

        public ulong minDurationNs;

        // Inclusive, and in frame indices. A request matches when it was alive at any point in the
        // range, which is what a frame range means when the request outlives it in both directions.
        public long frameFrom = -1;
        public long frameTo = long.MaxValue;
    }

    // Filters and aggregates a capture for callers that have no view - the CLI commands and their
    // tests. The view's capture log lives only while its window is open, so this keeps its own.
    static partial class WebRequestProfilerQuery
    {
        [NoAutoStaticsCleanup] // released by ReleaseLog
        static WebRequestProfilerCaptureLog s_Log;

        [OnCodeUnloading]
        static void ReleaseLog()
        {
            ProfilerDriver.profileCleared -= OnProfileCleared;
            s_Log = null;
        }

        public static WebRequestProfilerCaptureLog SyncedLog()
        {
            if (s_Log == null)
            {
                s_Log = new WebRequestProfilerCaptureLog();
                ProfilerDriver.profileCleared += OnProfileCleared;
            }

            s_Log.Sync(ProfilerDriver.firstFrameIndex, ProfilerDriver.lastFrameIndex);
            return s_Log;
        }

        static void OnProfileCleared()
        {
            // A replacement capture at least as long as the one ingested renumbers no frame, so Sync
            // cannot see it. Without this the log would answer out of the previous recording.
            s_Log?.Clear();
        }

        public static WebRequestProfilerCaptureStatus ReadStatus()
        {
            var log = SyncedLog();

            var status = new WebRequestProfilerCaptureStatus
            {
                // The gate the native capture reads is this one, not the Record toggle: see
                // ShouldTrackRequests in Modules/UnityWebRequest/Profiler/WebRequestProfilerCapture.cpp.
                profilerEnabled = UnityEngine.Profiling.Profiler.enabled,
                recording = ProfilerDriver.enabled,
                profileEditor = ProfilerDriver.profileEditor,
                deepProfiling = ProfilerDriver.deepProfiling,
                targetIsEditor = ProfilerDriver.IsConnectionEditor(),
                targetId = ProfilerDriver.connectedProfiler,
                firstFrame = ProfilerDriver.firstFrameIndex,
                lastFrame = ProfilerDriver.lastFrameIndex,
                requestCount = log.Records.Count,
                evictedCount = log.Evicted.count,
                droppedCount = log.DroppedRequests,
                dropCoverage = log.DroppedRequestsCoverage,
            };

            status.targetName = ProfilerDriver.GetConnectionIdentifier(status.targetId);
            status.frameCount = status.lastFrame < 0 ? 0 : (int)(status.lastFrame - status.firstFrame + 1);

            foreach (var record in log.Records)
            {
                if (record.state == WebRequestProfilerState.InFlight)
                    ++status.inFlightCount;

                if (IsHttpClient(record.source))
                    status.httpClientSourcePresent = true;
            }

            return status;
        }

        public static List<WebRequestProfilerRecord> Select(WebRequestProfilerCaptureLog log,
            WebRequestProfilerFilter filter)
        {
            var matched = new List<WebRequestProfilerRecord>();
            foreach (var record in log.Records)
            {
                if (Matches(record, filter))
                    matched.Add(record);
            }

            return matched;
        }

        public static WebRequestProfilerRecord Find(WebRequestProfilerCaptureLog log, ulong requestId)
        {
            foreach (var record in log.Records)
            {
                if (record.requestId == requestId)
                    return record;
            }

            return null;
        }

        internal static bool Matches(WebRequestProfilerRecord record, WebRequestProfilerFilter filter)
        {
            if (filter == null)
                return true;

            if (!string.IsNullOrEmpty(filter.urlPattern)
                && !MatchesUrlPattern(record.url, filter.urlPattern))
                return false;

            if (!string.IsNullOrEmpty(filter.method)
                && !string.Equals(record.method, filter.method, StringComparison.OrdinalIgnoreCase))
                return false;

            if (filter.state.HasValue && record.state != filter.state.Value)
                return false;

            if (filter.source.HasValue && IsHttpClient(record.source) != IsHttpClient(filter.source.Value))
                return false;

            if (filter.failedOnly && record.state != WebRequestProfilerState.Failed)
                return false;

            if (filter.statusCode != 0 && record.statusCode != filter.statusCode)
                return false;

            // An in-flight row's code is still 0, so a class filter must not read it as 0xx.
            if (filter.statusClass != 0
                && (record.statusCode == 0 || record.statusCode / 100 != filter.statusClass))
                return false;

            if (record.durationNs < filter.minDurationNs)
                return false;

            // A request never ingested has no frames, so a bounded range cannot include it.
            if (filter.frameFrom >= 0 || filter.frameTo != long.MaxValue)
            {
                if (record.firstSeenFrame < 0)
                    return false;

                if (record.firstSeenFrame > filter.frameTo || record.lastSeenFrame < filter.frameFrom)
                    return false;
            }

            return true;
        }

        // '*' is the only wildcard, and a pattern without one is a substring match - which is what
        // typing part of a url into the details view's filter already does.
        internal static bool MatchesUrlPattern(string url, string pattern)
        {
            if (string.IsNullOrEmpty(pattern))
                return true;

            if (url == null)
                return false;

            if (pattern.IndexOf('*') < 0)
                return url.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0;

            var segments = pattern.Split('*');
            var position = 0;

            for (var i = 0; i < segments.Length; ++i)
            {
                var segment = segments[i];

                // An empty segment is a '*' at one end of the pattern, or two in a row.
                if (segment.Length == 0)
                    continue;

                if (i == 0)
                {
                    if (!url.StartsWith(segment, StringComparison.OrdinalIgnoreCase))
                        return false;

                    position = segment.Length;
                    continue;
                }

                if (i == segments.Length - 1)
                {
                    // Anchored at the end, and it must not reuse characters an earlier segment
                    // already matched - "a*a" does not match "a".
                    return url.EndsWith(segment, StringComparison.OrdinalIgnoreCase)
                        && url.Length - segment.Length >= position;
                }

                var found = url.IndexOf(segment, position, StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                    return false;

                position = found + segment.Length;
            }

            return true;
        }

        public static WebRequestProfilerSummary Summarize(List<WebRequestProfilerRecord> records,
            int slowestCount)
        {
            var summary = new WebRequestProfilerSummary { total = records.Count };

            var hosts = new Dictionary<string, int>();
            var statuses = new Dictionary<string, int>();
            var finishedDurations = new List<ulong>();

            foreach (var record in records)
            {
                switch (record.state)
                {
                    case WebRequestProfilerState.InFlight:
                        ++summary.inFlight;
                        break;
                    case WebRequestProfilerState.Failed:
                        ++summary.failed;
                        summary.failures.Add(record);
                        break;
                    default:
                        ++summary.completed;
                        break;
                }

                Increment(hosts, HostOf(record.url));
                Increment(statuses, StatusKeyOf(record));

                if (record.state != WebRequestProfilerState.InFlight)
                    finishedDurations.Add(record.durationNs);

                if (WebRequestProfilerFormatting.HasMeasuredDownload(record))
                    summary.bytesDownloaded += record.bytesDownloaded;
                else
                    summary.anyUnmeasuredDownload = true;

                if (WebRequestProfilerFormatting.HasMeasuredUpload(record))
                    summary.bytesUploaded += record.bytesUploaded;
                else
                    summary.anyUnmeasuredUpload = true;
            }

            finishedDurations.Sort();
            summary.durationSamples = finishedDurations.Count;
            summary.p50DurationNs = Percentile(finishedDurations, 50);
            summary.p95DurationNs = Percentile(finishedDurations, 95);

            summary.hosts = Rank(hosts);
            summary.statuses = Rank(statuses);

            var slowest = new List<WebRequestProfilerRecord>(records);
            slowest.Sort(CompareByDurationDescending);
            for (var i = 0; i < slowest.Count && i < slowestCount; ++i)
                summary.slowest.Add(slowest[i]);

            return summary;
        }

        // Ties break on requestId, which is handed out in start order: List.Sort is unstable, so
        // without it the same capture can rank two equal durations differently on each call.
        static int CompareByDurationDescending(WebRequestProfilerRecord a, WebRequestProfilerRecord b)
        {
            var byDuration = b.durationNs.CompareTo(a.durationNs);
            return byDuration != 0 ? byDuration : a.requestId.CompareTo(b.requestId);
        }

        static void Increment(Dictionary<string, int> counts, string key)
        {
            counts.TryGetValue(key, out var count);
            counts[key] = count + 1;
        }

        static List<WebRequestProfilerGroupCount> Rank(Dictionary<string, int> counts)
        {
            var ranked = new List<WebRequestProfilerGroupCount>(counts.Count);
            foreach (var pair in counts)
                ranked.Add(new WebRequestProfilerGroupCount { name = pair.Key, count = pair.Value });

            ranked.Sort((a, b) =>
            {
                var byCount = b.count.CompareTo(a.count);
                return byCount != 0 ? byCount : string.CompareOrdinal(a.name, b.name);
            });

            return ranked;
        }

        public const string UnknownHost = "(unknown)";

        internal static bool IsHttpClient(WebRequestProfilerSource source)
        {
            return source != WebRequestProfilerSource.UnityWebRequest;
        }

        public static string HostOf(string url)
        {
            if (string.IsNullOrEmpty(url))
                return UnknownHost;

            // Relative urls reach the capture - UnityWebRequest resolves them against the player's
            // own address - and Uri would throw on them rather than report no host.
            return Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
                ? uri.Host
                : UnknownHost;
        }

        static string StatusKeyOf(WebRequestProfilerRecord record)
        {
            if (record.state == WebRequestProfilerState.InFlight)
                return "in flight";

            if (record.statusCode == 0)
                return record.state == WebRequestProfilerState.Failed ? "failed" : "no status";

            return record.statusCode.ToString();
        }

        // Nearest rank, so both figures are durations something actually took rather than an
        // interpolation between two measurements.
        internal static ulong Percentile(List<ulong> sortedAscending, int percent)
        {
            if (sortedAscending.Count == 0)
                return 0;

            var rank = (int)Math.Ceiling(percent / 100.0 * sortedAscending.Count) - 1;
            if (rank < 0)
                rank = 0;
            if (rank >= sortedAscending.Count)
                rank = sortedAscending.Count - 1;

            return sortedAscending[rank];
        }
    }
}
