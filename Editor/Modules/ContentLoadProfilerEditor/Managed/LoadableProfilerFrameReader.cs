// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace UnityEditor
{
    enum LoadableProfilerFrameStatus
    {
        // The frame carries no Loadables data: nothing was recording it, or the Player predates the module.
        NoData,

        // The frame builds on tables or changes that are not in the profiler history, or whose frames
        // do not add up. LoadableProfilerFrameRetainer keeps the rows of frames dropped while this
        // Editor records, and tables are re-sent periodically, so this normally only affects the first
        // frames of a capture loaded from a file.
        TablesNotInHistory,

        // Written by a Player whose format this Editor does not read.
        UnsupportedSchema,

        Ready,
    }

    readonly struct LoadableProfilerDirectory
    {
        public LoadableProfilerDirectory(ulong handle, string buildName)
        {
            this.handle = handle;
            this.buildName = buildName;
        }

        public ulong handle { get; }
        public string buildName { get; }
    }

    // The resident files and directories at a frame. Shared by every frame up to the next one that
    // carries changes, so it is immutable.
    sealed class LoadableProfilerTables
    {
        public LoadableProfilerTables(ulong id, IReadOnlyList<LoadableProfilerDirectory> directories, IReadOnlyList<LoadableProfilerFileRow> files)
        {
            this.id = id;
            this.directories = directories;
            this.files = files;
        }

        public ulong id { get; }
        public IReadOnlyList<LoadableProfilerDirectory> directories { get; }
        public IReadOnlyList<LoadableProfilerFileRow> files { get; }
    }

    readonly struct LoadableProfilerFrame
    {
        public LoadableProfilerFrame(LoadableProfilerFrameStatus status, LoadableProfilerTables tables = null, bool recordedByEditor = false)
        {
            this.status = status;
            this.tables = tables;
            this.recordedByEditor = recordedByEditor;
        }

        public LoadableProfilerFrameStatus status { get; }
        public LoadableProfilerTables tables { get; }
        public bool recordedByEditor { get; }
    }

    // Where the reader gets a frame's metadata. The profiler in the Editor; synthetic frames in tests.
    interface ILoadableProfilerFrameSource
    {
        bool TryReadHeader(long frameIndex, out LoadableProfilerHeaderRow header);

        // False unless the frame carries the tables with this id. The arrays are the caller's to change.
        bool TryReadTables(long frameIndex, ulong tablesId, out LoadableProfilerDirectoryRow[] directories, out LoadableProfilerFileRow[] files, out byte[] strings);

        // The frame's header, the files it lists as added or changed and the ids of those it lists as
        // removed. The arrays are the caller's to change.
        bool TryReadChanges(long frameIndex, out LoadableProfilerHeaderRow header, out LoadableProfilerFileRow[] changedFiles, out ulong[] removedFiles);
    }

    // Resolves a frame to the files it shows. A frame carries the tables, or the files that changed
    // since the nearest earlier frame that carried anything, or nothing. The reader starts from the
    // frame's tables and applies the changes of every later frame up to it. It keeps the tables and
    // the state it last built, because neighboring frames almost always share them.
    sealed class LoadableProfilerFrameReader
    {
        readonly ILoadableProfilerFrameSource m_Source;
        readonly List<LoadableProfilerFileRow> m_Files = new List<LoadableProfilerFileRow>();
        readonly List<(LoadableProfilerFileRow[] changedFiles, ulong[] removedFiles)> m_Changes = new List<(LoadableProfilerFileRow[], ulong[])>();

        // The tables last read. Their files are sorted by id, and so is m_Files.
        long m_TablesFrameIndex;
        ulong m_TablesId;
        LoadableProfilerDirectory[] m_Directories;
        LoadableProfilerFileRow[] m_TablesFiles;

        // The frame m_Files stands at, and how many frames with changes were applied to reach it.
        long m_StateFrameIndex;
        uint m_StateChangeCount;
        LoadableProfilerTables m_State;

        public LoadableProfilerFrameReader(ILoadableProfilerFrameSource source)
        {
            m_Source = source;
        }

        public void ClearCache()
        {
            m_TablesFiles = null;
            m_State = null;
        }

        public LoadableProfilerFrame Read(long frameIndex)
        {
            if (!m_Source.TryReadHeader(frameIndex, out var header))
                return new LoadableProfilerFrame(LoadableProfilerFrameStatus.NoData);

            if (header.schemaVersion != LoadableProfilerData.SchemaVersion)
                return new LoadableProfilerFrame(LoadableProfilerFrameStatus.UnsupportedSchema);

            // A frame that carries nothing shows what the nearest earlier frame with tables or changes shows.
            var carriesState = ((LoadableProfilerHeaderFlags)header.flags & (LoadableProfilerHeaderFlags.HasTables | LoadableProfilerHeaderFlags.HasChanges)) != 0;
            var stateFrameIndex = carriesState ? frameIndex : frameIndex - header.framesSinceChanges;
            var tablesFrameIndex = frameIndex - header.framesSinceTables;
            var recordedByEditor = ((LoadableProfilerHeaderFlags)header.flags & LoadableProfilerHeaderFlags.RecordedByEditor) != 0;

            var sameTables = m_TablesFiles != null && m_TablesFrameIndex == tablesFrameIndex && m_TablesId == header.tablesId;
            if (sameTables && m_State != null && m_StateFrameIndex == stateFrameIndex)
                return new LoadableProfilerFrame(LoadableProfilerFrameStatus.Ready, m_State, recordedByEditor);

            if (!sameTables && !ReadTables(tablesFrameIndex, header.tablesId))
                return new LoadableProfilerFrame(LoadableProfilerFrameStatus.TablesNotInHistory);

            if (!ApplyChangesUpTo(stateFrameIndex, header.changeCount))
                return new LoadableProfilerFrame(LoadableProfilerFrameStatus.TablesNotInHistory);

            return new LoadableProfilerFrame(LoadableProfilerFrameStatus.Ready, m_State, recordedByEditor);
        }

        bool ReadTables(long frameIndex, ulong tablesId)
        {
            if (!m_Source.TryReadTables(frameIndex, tablesId, out var directoryRows, out var fileRows, out var strings))
                return false;

            m_Directories = new LoadableProfilerDirectory[directoryRows.Length];
            for (var i = 0; i < directoryRows.Length; ++i)
            {
                var row = directoryRows[i];
                m_Directories[i] = new LoadableProfilerDirectory(row.directoryHandle, ReadString(strings, row.buildNameOffset, row.buildNameLength));
            }

            m_TablesFiles = SortById(DropFilesOfMissingDirectories(fileRows, m_Directories.Length));
            m_TablesFrameIndex = frameIndex;
            m_TablesId = tablesId;
            ResetToTables();
            return true;
        }

        void ResetToTables()
        {
            m_Files.Clear();
            m_Files.AddRange(m_TablesFiles);
            m_StateFrameIndex = m_TablesFrameIndex;
            m_StateChangeCount = 0;
            m_State = null;
        }

        // False when a frame between the tables and this one is missing or is not part of their changes.
        bool ApplyChangesUpTo(long stateFrameIndex, uint changeCount)
        {
            // Changes only apply forward, so an earlier frame starts again from the tables.
            if (stateFrameIndex < m_StateFrameIndex)
                ResetToTables();

            // Each frame with changes points at the one before it. Follow them back to where m_Files stands.
            m_Changes.Clear();
            var changesFrameIndex = stateFrameIndex;
            while (changesFrameIndex > m_StateFrameIndex)
            {
                if (!m_Source.TryReadChanges(changesFrameIndex, out var header, out var changedFiles, out var removedFiles) ||
                    !IsChangesOfTables(header, changesFrameIndex))
                    return false;

                m_Changes.Add((changedFiles, removedFiles));
                changesFrameIndex -= header.framesSinceChanges;
            }

            if (changesFrameIndex != m_StateFrameIndex || m_StateChangeCount + (uint)m_Changes.Count != changeCount)
                return false;

            for (var i = m_Changes.Count - 1; i >= 0; --i)
            {
                RemoveFiles(m_Changes[i].removedFiles);
                AddOrReplaceFiles(m_Changes[i].changedFiles);
            }

            if (m_Changes.Count > 0 || m_State == null)
            {
                var files = changeCount == 0 ? m_TablesFiles : m_Files.ToArray();
                m_State = new LoadableProfilerTables(m_TablesId, m_Directories, files);
            }

            m_Changes.Clear();
            m_StateFrameIndex = stateFrameIndex;
            m_StateChangeCount = changeCount;
            return true;
        }

        bool IsChangesOfTables(in LoadableProfilerHeaderRow header, long frameIndex)
        {
            var flags = (LoadableProfilerHeaderFlags)header.flags;
            return header.schemaVersion == LoadableProfilerData.SchemaVersion &&
                header.tablesId == m_TablesId &&
                frameIndex - header.framesSinceTables == m_TablesFrameIndex &&
                (flags & LoadableProfilerHeaderFlags.HasChanges) != 0 &&
                (flags & LoadableProfilerHeaderFlags.HasTables) == 0 &&
                header.framesSinceChanges > 0;
        }

        void AddOrReplaceFiles(LoadableProfilerFileRow[] changedFiles)
        {
            foreach (var file in changedFiles)
            {
                // As in the tables, a row pointing past the directory table would mislabel its file.
                if (file.directoryIndex >= m_Directories.Length)
                    continue;

                var index = FindFile(file.fileId);
                if (index >= 0)
                    m_Files[index] = file;
                else
                    m_Files.Insert(~index, file);
            }
        }

        void RemoveFiles(ulong[] removedFiles)
        {
            if (removedFiles.Length == 0)
                return;

            // Both lists are sorted, so one pass drops every removed file.
            Array.Sort(removedFiles);
            var kept = 0;
            var removed = 0;
            for (var i = 0; i < m_Files.Count; ++i)
            {
                var fileId = m_Files[i].fileId;
                while (removed < removedFiles.Length && removedFiles[removed] < fileId)
                {
                    ++removed;
                }

                if (removed < removedFiles.Length && removedFiles[removed] == fileId)
                    continue;

                m_Files[kept++] = m_Files[i];
            }
            m_Files.RemoveRange(kept, m_Files.Count - kept);
        }

        // The index of the file with this id, or the complement of the index it belongs at.
        int FindFile(ulong fileId)
        {
            // Ids only grow, so a new file almost always belongs at the end.
            var low = 0;
            var high = m_Files.Count - 1;
            if (high < 0 || m_Files[high].fileId < fileId)
                return ~m_Files.Count;

            while (low <= high)
            {
                var middle = low + (high - low) / 2;
                var middleId = m_Files[middle].fileId;
                if (middleId == fileId)
                    return middle;
                if (middleId < fileId)
                    low = middle + 1;
                else
                    high = middle - 1;
            }
            return ~low;
        }

        // Rows pointing past the directory table would mislabel their file, so they are dropped.
        static LoadableProfilerFileRow[] DropFilesOfMissingDirectories(LoadableProfilerFileRow[] files, int directoryCount)
        {
            var kept = 0;
            for (var i = 0; i < files.Length; ++i)
            {
                if (files[i].directoryIndex < directoryCount)
                    files[kept++] = files[i];
            }

            if (kept != files.Length)
                Array.Resize(ref files, kept);
            return files;
        }

        static LoadableProfilerFileRow[] SortById(LoadableProfilerFileRow[] files)
        {
            var ids = new ulong[files.Length];
            for (var i = 0; i < files.Length; ++i)
            {
                ids[i] = files[i].fileId;
            }

            Array.Sort(ids, files);
            return files;
        }

        static string ReadString(byte[] strings, uint offset, uint length)
        {
            if (length == 0 || offset + (ulong)length > (ulong)strings.Length)
                return string.Empty;
            return Encoding.UTF8.GetString(strings, (int)offset, (int)length);
        }
    }

    // Reads the metadata the ContentLoad module emits on the main thread, from the profiler's frame history.
    sealed class ProfilerDriverLoadableFrameSource : ILoadableProfilerFrameSource
    {
        const int k_MainThreadIndex = 0;

        public bool TryReadHeader(long frameIndex, out LoadableProfilerHeaderRow header)
        {
            header = default;
            using (var frameData = GetFrameData(frameIndex))
            {
                if (frameData == null || !frameData.valid)
                    return false;

                var guid = LoadableProfilerData.MetadataGuid;
                if (frameData.GetFrameMetaDataCount(guid, LoadableProfilerData.TagHeader) <= 0)
                    return false;

                using (var rows = frameData.GetFrameMetaData<LoadableProfilerHeaderRow>(guid, LoadableProfilerData.TagHeader))
                {
                    if (rows.Length == 0)
                        return false;
                    header = rows[0];
                    return true;
                }
            }
        }

        public bool TryReadTables(long frameIndex, ulong tablesId, out LoadableProfilerDirectoryRow[] directories, out LoadableProfilerFileRow[] files, out byte[] strings)
        {
            directories = Array.Empty<LoadableProfilerDirectoryRow>();
            files = Array.Empty<LoadableProfilerFileRow>();
            strings = Array.Empty<byte>();

            using (var frameData = GetFrameData(frameIndex))
            {
                if (frameData == null || !frameData.valid)
                    return false;

                var guid = LoadableProfilerData.MetadataGuid;
                var headers = ReadRows<LoadableProfilerHeaderRow>(frameData, guid, LoadableProfilerData.TagHeader);
                if (headers.Length == 0 || headers[0].tablesId != tablesId
                    || ((LoadableProfilerHeaderFlags)headers[0].flags & LoadableProfilerHeaderFlags.HasTables) == 0)
                    return false;

                // An empty table is not emitted, so an absent tag reads as empty.
                directories = ReadRows<LoadableProfilerDirectoryRow>(frameData, guid, LoadableProfilerData.TagDirectories);
                files = ReadRows<LoadableProfilerFileRow>(frameData, guid, LoadableProfilerData.TagFiles);
                strings = ReadRows<byte>(frameData, guid, LoadableProfilerData.TagStrings);
                return true;
            }
        }

        public bool TryReadChanges(long frameIndex, out LoadableProfilerHeaderRow header, out LoadableProfilerFileRow[] changedFiles, out ulong[] removedFiles)
        {
            header = default;
            changedFiles = Array.Empty<LoadableProfilerFileRow>();
            removedFiles = Array.Empty<ulong>();

            using (var frameData = GetFrameData(frameIndex))
            {
                if (frameData == null || !frameData.valid)
                    return false;

                var guid = LoadableProfilerData.MetadataGuid;
                var headers = ReadRows<LoadableProfilerHeaderRow>(frameData, guid, LoadableProfilerData.TagHeader);
                if (headers.Length == 0)
                    return false;

                header = headers[0];
                changedFiles = ReadRows<LoadableProfilerFileRow>(frameData, guid, LoadableProfilerData.TagChangedFiles);
                removedFiles = ReadRows<ulong>(frameData, guid, LoadableProfilerData.TagRemovedFiles);
                return true;
            }
        }

        static RawFrameDataView GetFrameData(long frameIndex)
        {
            // ProfilerWindow hands out a long, ProfilerDriver indexes frames with an int.
            if (frameIndex < ProfilerDriver.firstFrameIndex || frameIndex > ProfilerDriver.lastFrameIndex || frameIndex > int.MaxValue)
                return null;
            return ProfilerDriver.GetRawFrameDataView((int)frameIndex, k_MainThreadIndex);
        }

        static T[] ReadRows<T>(RawFrameDataView frameData, Guid guid, int tag) where T : struct
        {
            var chunkCount = frameData.GetFrameMetaDataCount(guid, tag);
            if (chunkCount <= 0)
                return Array.Empty<T>();

            // Native emits one chunk per tag, and string offsets index that one blob.
            if (chunkCount > 1)
                Debug.LogError($"Loadables profiler metadata holds {chunkCount} chunks for tag {tag} in one frame, but only one is expected. Only the first is read.");

            using (var chunk = frameData.GetFrameMetaData<T>(guid, tag, 0))
            {
                return chunk.ToArray();
            }
        }
    }
}
