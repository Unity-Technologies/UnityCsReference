// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.InteropServices;

namespace UnityEditor
{
    // Mirror of the metadata contract in Modules/ContentLoad/Profiler/ContentLoadProfilerData.h. Keep both
    // sides in sync: the rows are read straight out of the metadata blob.
    static class LoadableProfilerData
    {
        // Native writes StringToGUID("dfb7a62ab845450f9de94f6f4d958fe8"). Unity's GUID text stores each byte
        // with its nibbles swapped, and System.Guid reads its first three fields little-endian, so the same
        // GUID spells differently here. LoadableProfilerDataTests pins the raw bytes both must produce.
        public static readonly Guid MetadataGuid = new Guid("a26a7bfd-548b-f054-d99e-f4f6d459f88e");

        public const uint SchemaVersion = 1;

        public const int TagHeader = 0;
        public const int TagDirectories = 1;
        public const int TagFiles = 2;
        public const int TagStrings = 3;
        public const int TagChangedFiles = 4;
        public const int TagRemovedFiles = 5;
    }

    // Must match ContentLoadProfilerHeaderFlag.
    [Flags]
    enum LoadableProfilerHeaderFlags : uint
    {
        None = 0,
        HasTables = 1 << 0,
        HasChanges = 1 << 1,
        RecordedByEditor = 1 << 2,
    }

    // Must match ContentLoadProfilerFileFlag.
    [Flags]
    enum LoadableProfilerFileFlags : byte
    {
        None = 0,
        Loading = 1 << 0,
        LoadFailed = 1 << 1,
    }

    // Must match ContentFileSourceType in Runtime/BaseClasses/BuiltContentFileId.h.
    enum LoadableProfilerFileKind : byte
    {
        None = 0,
        ObjectCluster = 1,
        SingleImportedObject = 2,
        SingleSourceObject = 3,
        MonoScript = 4,
        DefaultResources = 5,
    }

    // Must match struct ContentLoadProfilerHeaderRow (32 bytes).
    [StructLayout(LayoutKind.Sequential)]
    struct LoadableProfilerHeaderRow
    {
        public uint schemaVersion;
        public uint flags;
        public ulong tablesId;
        public uint framesSinceTables;
        public uint framesSinceChanges;
        public uint changeCount;
        public uint padding;
    }

    // Must match struct ContentLoadProfilerDirectoryRow (16 bytes).
    [StructLayout(LayoutKind.Sequential)]
    struct LoadableProfilerDirectoryRow
    {
        public ulong directoryHandle;
        public uint buildNameOffset;
        public uint buildNameLength;
    }

    // Must match struct ContentLoadProfilerFileRow (48 bytes).
    [StructLayout(LayoutKind.Sequential)]
    struct LoadableProfilerFileRow
    {
        public ulong fileId;

        // UnityGUID::data of the source asset.
        public uint assetGuid0;
        public uint assetGuid1;
        public uint assetGuid2;
        public uint assetGuid3;
        public long localIdentifierInFile;
        public uint directoryIndex;
        public int referenceCount;
        public int dependentCount;
        public byte kind;
        public byte flags;
        public ushort rootAssetReferenceCount;
    }
}
