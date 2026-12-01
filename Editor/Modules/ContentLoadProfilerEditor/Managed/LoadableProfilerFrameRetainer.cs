// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditorInternal;

namespace UnityEditor
{
    // The profiler drops its oldest frames while later frames in its history still build on the tables
    // and changes they carried. This copies those rows as their frames are recorded, keeps them until
    // no frame in the history builds on them, and reads them in place of the dropped frames.
    sealed class LoadableProfilerFrameRetainer : ILoadableProfilerFrameSource
    {
        readonly struct Changes
        {
            public Changes(in LoadableProfilerHeaderRow header, LoadableProfilerFileRow[] changedFiles, ulong[] removedFiles)
            {
                this.header = header;
                this.changedFiles = changedFiles;
                this.removedFiles = removedFiles;
            }

            public LoadableProfilerHeaderRow header { get; }
            public LoadableProfilerFileRow[] changedFiles { get; }
            public ulong[] removedFiles { get; }
        }

        // The rows of one tables frame and of the frames that carry changes to those tables.
        sealed class Tables
        {
            public long frameIndex;
            public ulong id;
            public LoadableProfilerDirectoryRow[] directories;
            public LoadableProfilerFileRow[] files;
            public byte[] strings;
            public readonly Dictionary<long, Changes> changes = new Dictionary<long, Changes>();
        }

        // Holds rows of engine types only, so it is safe to keep across code reloads.
        [NoAutoStaticsCleanup]
        static LoadableProfilerFrameRetainer s_ProfilerHistory;

        readonly ILoadableProfilerFrameSource m_History;

        // Ordered by frame.
        readonly List<Tables> m_Tables = new List<Tables>();
        long m_NextFrameIndex;

        public LoadableProfilerFrameRetainer(ILoadableProfilerFrameSource history)
        {
            m_History = history;
        }

        // Over the Profiler window's frame history.
        public static LoadableProfilerFrameRetainer profilerHistory
        {
            get
            {
                if (s_ProfilerHistory == null)
                    s_ProfilerHistory = new LoadableProfilerFrameRetainer(new ProfilerDriverLoadableFrameSource());
                return s_ProfilerHistory;
            }
        }

        internal int retainedTablesCount => m_Tables.Count;

        [InitializeOnLoadMethod]
        static void Register()
        {
            ProfilerDriver.NewProfilerFrameRecorded -= OnFrameRecorded;
            ProfilerDriver.NewProfilerFrameRecorded += OnFrameRecorded;
            ProfilerDriver.profileCleared -= OnProfileReplaced;
            ProfilerDriver.profileCleared += OnProfileReplaced;
            ProfilerDriver.profileLoaded -= OnProfileReplaced;
            ProfilerDriver.profileLoaded += OnProfileReplaced;
        }

        static void OnFrameRecorded(int connectionId, int frameIndex)
        {
            profilerHistory.Update(ProfilerDriver.firstFrameIndex, ProfilerDriver.lastFrameIndex);
        }

        static void OnProfileReplaced()
        {
            profilerHistory.Clear();
        }

        public void Clear()
        {
            m_Tables.Clear();
            m_NextFrameIndex = 0;
        }

        // To call when the history gains or loses frames.
        public void Update(long firstFrameIndex, long lastFrameIndex)
        {
            if (firstFrameIndex < 0 || lastFrameIndex < firstFrameIndex)
                return;

            // Frame indices only grow within a history, so this is another one.
            if (lastFrameIndex < m_NextFrameIndex - 1)
                Clear();

            for (var frameIndex = Math.Max(m_NextFrameIndex, firstFrameIndex); frameIndex <= lastFrameIndex; ++frameIndex)
            {
                Retain(frameIndex);
            }
            m_NextFrameIndex = lastFrameIndex + 1;

            // Frames build on tables until the next tables frame, so they are needed until that frame is the oldest.
            while (m_Tables.Count > 1 && m_Tables[1].frameIndex <= firstFrameIndex)
            {
                m_Tables.RemoveAt(0);
            }
        }

        void Retain(long frameIndex)
        {
            if (!m_History.TryReadHeader(frameIndex, out var header) || header.schemaVersion != LoadableProfilerData.SchemaVersion)
                return;

            var flags = (LoadableProfilerHeaderFlags)header.flags;
            if ((flags & LoadableProfilerHeaderFlags.HasTables) != 0)
            {
                if (m_History.TryReadTables(frameIndex, header.tablesId, out var directories, out var files, out var strings))
                    m_Tables.Add(new Tables { frameIndex = frameIndex, id = header.tablesId, directories = directories, files = files, strings = strings });
            }
            else if ((flags & LoadableProfilerHeaderFlags.HasChanges) != 0 && m_Tables.Count > 0)
            {
                var tables = m_Tables[m_Tables.Count - 1];
                if (tables.id == header.tablesId && frameIndex - header.framesSinceTables == tables.frameIndex &&
                    m_History.TryReadChanges(frameIndex, out var changesHeader, out var changedFiles, out var removedFiles))
                    tables.changes[frameIndex] = new Changes(changesHeader, changedFiles, removedFiles);
            }
        }

        public bool TryReadHeader(long frameIndex, out LoadableProfilerHeaderRow header)
        {
            return m_History.TryReadHeader(frameIndex, out header);
        }

        public bool TryReadTables(long frameIndex, ulong tablesId, out LoadableProfilerDirectoryRow[] directories, out LoadableProfilerFileRow[] files, out byte[] strings)
        {
            if (m_History.TryReadTables(frameIndex, tablesId, out directories, out files, out strings))
                return true;

            foreach (var tables in m_Tables)
            {
                if (tables.frameIndex != frameIndex || tables.id != tablesId)
                    continue;

                directories = (LoadableProfilerDirectoryRow[])tables.directories.Clone();
                files = (LoadableProfilerFileRow[])tables.files.Clone();
                strings = (byte[])tables.strings.Clone();
                return true;
            }
            return false;
        }

        public bool TryReadChanges(long frameIndex, out LoadableProfilerHeaderRow header, out LoadableProfilerFileRow[] changedFiles, out ulong[] removedFiles)
        {
            if (m_History.TryReadChanges(frameIndex, out header, out changedFiles, out removedFiles))
                return true;

            foreach (var tables in m_Tables)
            {
                if (!tables.changes.TryGetValue(frameIndex, out var changes))
                    continue;

                header = changes.header;
                changedFiles = (LoadableProfilerFileRow[])changes.changedFiles.Clone();
                removedFiles = (ulong[])changes.removedFiles.Clone();
                return true;
            }
            return false;
        }
    }
}
