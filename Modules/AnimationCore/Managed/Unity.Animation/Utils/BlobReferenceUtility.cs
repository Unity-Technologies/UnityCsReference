// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using UnityEngine;

namespace Unity.Animations
{
    // The public API takes blob roots by ref into blob memory, such as BlobObjectReference<T>.Value. A blob root must
    // never be copied, because the relative offsets of its blob arrays are then invalid.
    static unsafe class BlobReferenceUtility
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static T* AddressOf<T>(ref T blobRoot) where T : unmanaged => (T*)UnsafeUtility.AddressOf(ref blobRoot);

        // The value of an invalid BlobObjectReference is a null reference when safety checks are disabled
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsNull<T>(ref T blobRoot) where T : unmanaged => AddressOf(ref blobRoot) == null;

        // Copies the blob that the builder holds into new blob data that the returned reference keeps alive
        internal static BlobObjectReference<T> CreateBlobObjectReference<T>(ref BlobBuilder blobBuilder, int version = 0) where T : unmanaged
        {
            using var blobAssetReference = blobBuilder.CreateBlobAssetReference<T>(Allocator.Temp);
            return blobAssetReference.ToBlobObjectReference(version);
        }
    }
}
