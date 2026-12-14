// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine.Bindings;

namespace UnityEngine
{
    /// <summary>
    /// A reference that keeps the blob data stored in a BlobObject alive, so that jobs and Burst-compiled code can read
    /// it.
    /// </summary>
    /// <remarks>
    /// Use this struct to read the blob data of a <see cref="BlobObject"/> from jobs and Burst-compiled code without
    /// copying it. Get a reference from <see cref="BlobObject.AcquireReference{T}(int)"/>, then check
    /// <see cref="IsValid"/> before you use it.
    ///
    /// The data stays alive until you call <see cref="Dispose"/>, even if the object is destroyed or its data is
    /// replaced, so always dispose the reference when you finish with it. Use <see cref="Clone"/> to get another
    /// reference that you dispose separately, for example to give another thread its own reference. Safety checks are
    /// always enabled in the Unity Editor and never in a built player.
    ///
    /// You can't store the reference in serialized data. Reference the BlobObject itself instead.
    ///
    /// The following example uses the `Unity.Animations`, `Unity.Collections`, `Unity.Entities`, and `UnityEngine`
    /// namespaces. It stores a custom blob in a `BlobObject`, reads the data back through a `BlobObjectReference`, and
    /// then disposes the reference and destroys the object.
    /// </remarks>
    /// <typeparam name="T">Type of the root of the blob.</typeparam>
    /// <example nocheck="true">
    /// <code lang="cs"><![CDATA[{code Modules/AnimationCore/Tests/UTFTests/Playmode/DocumentationExamples/BlobObjectExample.cs#BlobObjectExample}]]></code>
    /// </example>
    /// <seealso cref="BlobObject"/>
    [NativeContainer]
    [NativeContainerIsReadOnly]
    public struct BlobObjectReference<T> : IDisposable where T : unmanaged
    {
        BlobObjectReference m_Reference;
        ulong m_LeakToken;

        AtomicSafetyHandle m_Safety;

        static readonly SharedStatic<int> s_SafetyId = SharedStatic<int>.GetOrCreate<BlobSafetyIdContext, T>();

        const string k_DisposedThroughAnotherCopyMessage = "This BlobObjectReference<T> was already disposed through another copy. Dispose only one copy of each reference, and use Clone to get an independent one.";

        /// <summary>
        /// Hash that identifies the type of the blob root, used to check that a BlobObject stores the type you expect.
        /// </summary>
        /// <remarks>
        /// The hash is computed from the full name of the type, without its assembly, so it is the same in the Editor
        /// and in players. Renaming the type or moving it to another namespace changes the hash, and data stored with
        /// the old hash no longer matches.
        ///
        /// In Burst-compiled code, the value is 0 until managed code has read this property once.
        /// </remarks>
        public static ulong TypeHash => BlobTypeHash<T>.Get();

        /// <summary>
        /// Whether the reference points to blob data.
        /// </summary>
        /// <remarks>
        /// The value is `false` for a default reference, for a reference that you disposed, and for a reference that
        /// <see cref="BlobObject.AcquireReference{T}(int)"/> returned because the object was empty or stored another
        /// type or version of the blob. Destroying the object after you acquired the reference doesn't make it
        /// invalid.
        /// </remarks>
        public readonly bool IsValid
        {
            get
            {
                unsafe
                {
                    return m_Reference.BlobData != null;
                }
            }
        }

        [VisibleToOtherModules("UnityEngine.AnimationCoreModule")]
        internal readonly EntityId ObjectId => m_Reference.ObjectId;

        // Root of the blob, after its BlobAssetHeader
        [VisibleToOtherModules("UnityEngine.AnimationCoreModule")]
        internal readonly unsafe void* GetUnsafeRootPtr()
        {
            var blobData = m_Reference.BlobData;
            if (blobData != null)
                ValidateCanRead();
            return blobData != null ? blobData + BlobObject.k_BlobAssetHeaderSize : null;
        }

        // Size of the blob, without its BlobAssetHeader
        [VisibleToOtherModules("UnityEngine.AnimationCoreModule")]
        internal readonly uint PayloadSize => IsValid ? m_Reference.BlobSize - BlobObject.k_BlobAssetHeaderSize : 0;

        // Thread safe
        [VisibleToOtherModules("UnityEngine.AnimationCoreModule")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal unsafe BlobObjectReference(BlobObjectReference reference)
        {
            this = default;
            m_Reference = reference;
            if (reference.IsCreated())
            {
                m_Safety = CollectionHelper.CreateSafetyHandle(Allocator.Persistent);
                CollectionHelper.SetStaticSafetyId<BlobObjectReference<T>>(ref m_Safety, ref s_SafetyId.Data);
            }
            m_LeakToken = reference.BlobData != null ? BlobObjectReference.AcquireLeakToken(1) : 0;
        }

        /// <summary>
        /// A reference to the root of the blob data.
        /// </summary>
        /// <remarks>
        /// The returned reference points into the blob data, it isn't a copy. It stays valid only until you dispose
        /// this reference, so don't keep it after you call <see cref="Dispose"/>. To read the data from a job, store
        /// the `BlobObjectReference` in the job, not the value.
        ///
        /// The data is shared with the object it comes from and with the other references to it, so don't modify it.
        ///
        /// Keep the value in a `ref` local, and pass it by reference to the methods that take the blob. Don't copy the
        /// value into a local variable, and don't pass it as an `in` argument or store it in a `ref readonly` variable.
        /// The arrays of a blob are stored at offsets that are relative to the blob memory, so they are invalid in a
        /// copy.
        /// </remarks>
        /// <exception cref="InvalidOperationException">Thrown if safety checks are enabled and
        /// <see cref="IsValid"/> is `false`.</exception>
        /// <exception cref="ObjectDisposedException">Thrown if safety checks are enabled and another copy of this
        /// reference was disposed.</exception>
        public readonly ref T Value
        {
            get
            {
                ValidateIsValid();
                ValidateCanRead();
                unsafe
                {
                    return ref UnsafeUtility.AsRef<T>(GetUnsafeRootPtr());
                }
            }
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        readonly void ValidateIsValid()
        {
            if (!IsValid)
                throw new InvalidOperationException("The BlobObjectReference is invalid. It is a default value, it was disposed, or the object it was acquired from was empty.");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        readonly void ValidateCanRead()
        {
            AtomicSafetyHandle.CheckReadAndThrow(m_Safety);
        }

        [VisibleToOtherModules("UnityEngine.AnimationCoreModule")]
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        internal readonly void CheckCanDispose()
        {
            if (!AtomicSafetyHandle.IsDefaultValue(m_Safety))
                AtomicSafetyHandle.CheckDeallocateAndThrow(m_Safety);
        }

        /// <summary>
        /// Acquires another reference to the same data. Both references must be disposed.
        /// </summary>
        /// <remarks>
        /// You can call this method from any thread, for example to give a job its own reference to the data. Cloning
        /// an invalid reference returns an invalid reference. Dispose each clone separately from the reference it came
        /// from. Disposing the original reference doesn't invalidate the clone.
        /// </remarks>
        /// <returns>The new reference to the same blob data. You must dispose it.</returns>
        /// <exception cref="ObjectDisposedException">Thrown if safety checks are enabled and another copy of this
        /// reference was disposed.</exception>
        public BlobObjectReference<T> Clone()
        {
            if (IsValid)
                ValidateCanRead();
            return new BlobObjectReference<T>(m_Reference.Clone());
        }

        /// <summary>
        /// Releases this reference to the blob data.
        /// </summary>
        /// <remarks>
        /// After you call this method, <see cref="IsValid"/> is `false` for this copy and you must not use pointers or
        /// references to the <see cref="Value"/> that you obtained from it. This method is thread safe.
        ///
        /// Copies of the struct share the same underlying reference. Dispose only one copy of each reference, and use
        /// <see cref="Clone"/> to get an independent one.
        ///
        /// Disposing a default reference has no effect. Calling this method again on the same variable also has no
        /// effect. If safety checks are enabled, reading, cloning or disposing a copy after you dispose a different
        /// copy of the same reference throws an `ObjectDisposedException`, but <see cref="IsValid"/> stays `true` for
        /// that copy.
        /// </remarks>
        /// <exception cref="ObjectDisposedException">Thrown if safety checks are enabled and another copy of this
        /// reference was already disposed.</exception>
        /// <exception cref="InvalidOperationException">Thrown if safety checks are enabled and a scheduled job still
        /// reads this reference.</exception>
        public void Dispose()
        {
            if (!AtomicSafetyHandle.IsDefaultValue(m_Safety))
            {
                if (!AtomicSafetyHandle.IsHandleValid(m_Safety))
                    throw new ObjectDisposedException(k_DisposedThroughAnotherCopyMessage);
                CollectionHelper.DisposeSafetyHandle(ref m_Safety);
                m_Safety = default;
            }
            if (m_LeakToken != 0)
            {
                if (!BlobObjectReference.ReleaseLeakToken(m_LeakToken))
                    throw new ObjectDisposedException(k_DisposedThroughAnotherCopyMessage);
                m_LeakToken = 0;
            }
            m_Reference.Dispose();
        }

        /// <summary>
        /// Releases this reference to the blob data in a job that runs after the given dependency.
        /// </summary>
        /// <remarks>
        /// Pass the handle of the jobs that read this reference, so that the data stays alive until they complete.
        /// After you call this method, <see cref="IsValid"/> is `false` for this copy, and reading, cloning or
        /// disposing another copy throws an exception if safety checks are enabled. Disposing a default reference
        /// returns the dependency and schedules nothing.
        /// </remarks>
        /// <param name="inputDeps">The handle of the jobs that must complete before the reference is released.</param>
        /// <returns>The handle of the job that releases the reference.</returns>
        /// <exception cref="ObjectDisposedException">Thrown if safety checks are enabled and another copy of this
        /// reference was already disposed.</exception>
        /// <exception cref="InvalidOperationException">Thrown if safety checks are enabled and a scheduled job that
        /// isn't part of the dependency reads this reference.</exception>
        public JobHandle Dispose(JobHandle inputDeps)
        {
            if (!m_Reference.IsCreated())
            {
                Dispose();
                return inputDeps;
            }

            if (!AtomicSafetyHandle.IsDefaultValue(m_Safety) && !AtomicSafetyHandle.IsHandleValid(m_Safety))
                throw new ObjectDisposedException(k_DisposedThroughAnotherCopyMessage);

            var dispose = new BlobObjectReferenceDispose { Reference = m_Reference, m_Safety = m_Safety };
            var jobHandle = new BlobObjectReferenceDisposeJob { Data = dispose }.Schedule(inputDeps);

            if (!AtomicSafetyHandle.IsDefaultValue(m_Safety))
                AtomicSafetyHandle.Release(m_Safety);
            m_Safety = default;
            if (m_LeakToken != 0)
            {
                if (!BlobObjectReference.ReleaseLeakToken(m_LeakToken))
                    throw new ObjectDisposedException(k_DisposedThroughAnotherCopyMessage);
                m_LeakToken = 0;
            }
            m_Reference = default;
            return jobHandle;
        }
    }

    [NativeContainer]
    struct BlobObjectReferenceDispose
    {
        internal BlobObjectReference Reference;
        internal AtomicSafetyHandle m_Safety;
    }

    struct BlobObjectReferenceDisposeJob : IJob
    {
        internal BlobObjectReferenceDispose Data;

        public void Execute()
        {
            Data.Reference.Dispose();
        }
    }

    struct BlobTypeHashContext
    {
    }

    struct BlobSafetyIdContext
    {
    }

    // The hash is computed from the type name on the main thread. Burst code can't use typeof, so it reads the
    // cached value, which is 0 if no managed code computed it yet.
    static class BlobTypeHash<T> where T : unmanaged
    {
        static readonly SharedStatic<ulong> s_Hash = SharedStatic<ulong>.GetOrCreate<BlobTypeHashContext, T>();

        internal static ulong Get()
        {
            if (s_Hash.Data == 0)
                Compute();
            return s_Hash.Data;
        }

        [BurstDiscard]
        static void Compute()
        {
            s_Hash.Data = BlobObject.ComputeTypeHash(typeof(T).FullName);
        }
    }
}
