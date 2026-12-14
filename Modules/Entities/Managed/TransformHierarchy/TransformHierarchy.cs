// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Unity.Burst;
using Unity.Mathematics;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Bindings;
using TransformChangeSystemMask = System.UInt64;

namespace Unity.Transforms
{
    // Mirrors TransformInternal::ChangeMaskCache in Runtime/Transform/TransformHierarchy.h.
    [StructLayout(LayoutKind.Sequential)]
    internal struct ChangeMaskCache
    {
        internal TransformChangeSystemMask localT;
        internal TransformChangeSystemMask localR;
        internal TransformChangeSystemMask localS;
        internal TransformChangeSystemMask globalT;
        internal TransformChangeSystemMask globalR;
        internal TransformChangeSystemMask globalS;
    }

    // Mirrors TransformInternal::g_ChangeMaskCache in Runtime/Transform/TransformHierarchy.h.
    // Every TransformHierarchy shares one global native change mask cache,
    // and we need to fetch its address from the native engine.
    [VisibleToOtherModules("UnityEngine.CoreModule")]
    internal static unsafe class GlobalChangeMaskCache
    {
        struct Key {}
        static readonly SharedStatic<IntPtr> s_Ptr = SharedStatic<IntPtr>.GetOrCreate<Key>();

        internal static ChangeMaskCache* Ptr
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (ChangeMaskCache*)s_Ptr.Data;
        }

        [VisibleToOtherModules("UnityEngine.CoreModule")]
        internal static void Initialize(IntPtr changeMaskCache)
        {
            s_Ptr.Data = changeMaskCache;
        }
    }

    // Lets C# skip the native sync of a transform hierarchy when it would not have to wait for a job.
    [NativeHeader("Modules/Entities/Public/EntitiesTransformDependency.bindings.h")]
    [VisibleToOtherModules("UnityEngine.CoreModule")]
    internal static unsafe partial class TransformSync
    {
        // The SharedStatic's initializer is a static constructor, which would put an IL2CPP class-init check on every
        // call into TransformSync, so it lives in its own class. Burst code reads it, since Burst cannot read plain
        // statics.
        static class BurstStatics
        {
            struct Key {}
            struct QueriesKey {}
            internal static readonly SharedStatic<IntPtr> s_PendingTransformJobCategories =
                SharedStatic<IntPtr>.GetOrCreate<Key>();
            internal static readonly SharedStatic<IntPtr> s_TransformQueriesWithPendingJobs =
                SharedStatic<IntPtr>.GetOrCreate<QueriesKey>();
        }

        [NoAutoStaticsCleanup]
        static byte* s_PendingTransformJobCategories;
        [NoAutoStaticsCleanup]
        static ulong* s_TransformQueriesWithPendingJobs;

        [BurstInitialize]
        static void Initialize()
        {
            // TransformQueryMask of outstanding jobs scheduled against transform queries
            BurstStatics.s_TransformQueriesWithPendingJobs.Data = GetTransformQueriesWithPendingJobs();
            s_TransformQueriesWithPendingJobs = (ulong*)BurstStatics.s_TransformQueriesWithPendingJobs.Data;
            // Outstanding jobs on pure Entity hierarchies or GameObject hierarchies that are not tracked per-query
            BurstStatics.s_PendingTransformJobCategories.Data = GetPendingTransformJobCategories();
            s_PendingTransformJobCategories = (byte*)BurstStatics.s_PendingTransformJobCategories.Data;
        }

        [BurstDiscard]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void ReadManagedPendingJobs(ref byte* pendingTransformJobCategories,
            ref ulong* transformQueriesWithPendingJobs)
        {
            pendingTransformJobCategories = s_PendingTransformJobCategories;
            transformQueriesWithPendingJobs = s_TransformQueriesWithPendingJobs;
        }

        // True when no job can be using the hierarchy: its job fence is clear, and no Entities job that can reach it
        // is pending. Jobs registered by hierarchy category count for every hierarchy.
        [VisibleToOtherModules("UnityEngine.CoreModule")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsSynced(TransformHierarchy* hierarchy)
        {
            byte* pendingTransformJobCategories = null;
            ulong* transformQueriesWithPendingJobs = null;
            ReadManagedPendingJobs(ref pendingTransformJobCategories, ref transformQueriesWithPendingJobs);
            if (pendingTransformJobCategories == null)
            {
                pendingTransformJobCategories = (byte*)BurstStatics.s_PendingTransformJobCategories.Data;
                transformQueriesWithPendingJobs = (ulong*)BurstStatics.s_TransformQueriesWithPendingJobs.Data;
            }
            return *(ulong*)&hierarchy->fence == 0 && pendingTransformJobCategories != null &&
                Volatile.Read(ref *pendingTransformJobCategories) == 0 &&
                (Volatile.Read(ref *transformQueriesWithPendingJobs) & hierarchy->transformQueryMask) == 0;
        }

        [FreeFunction("EntitiesTransformDependencyBindings::GetPendingTransformJobCategories", IsThreadSafe = true)]
        static extern IntPtr GetPendingTransformJobCategories();

        [FreeFunction("EntitiesTransformDependencyBindings::GetTransformQueriesWithPendingJobs", IsThreadSafe = true)]
        static extern IntPtr GetTransformQueriesWithPendingJobs();
    }

    // Mirrors the functions of Runtime/Transform/TransformHierarchy.h, both those in namespace TransformInternal
    // and those at global scope.
    [VisibleToOtherModules("UnityEngine.CoreModule")]
    internal static unsafe class TransformInternal
    {
        // Mirrors TransformInternal::GetLocalTRS(TransformAccessReadOnly) in Runtime/Transform/TransformHierarchy.h.
        [VisibleToOtherModules("UnityEngine.CoreModule")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static ref trsX GetLocalTRS(TransformHierarchy* hierarchy, int index)
        {
            return ref hierarchy->localTransforms[index];
        }

        // Mirrors TransformInternal::OnTransformChangedMask(TransformHierarchy&, UInt32, ...) in
        // Runtime/Transform/TransformHierarchy.h.
        //
        // Note that this is a race condition: combinedSystemChanged is shared by the whole hierarchy and updated with a
        // non-atomic |=, and the loop writes systemChanged for every transform in the subtree, so jobs writing
        // different transforms in the same hierarchy can lose each other's change flags.
        // It is also O(n) for setting a local transform, where n is the size of the subtree.
        internal static void OnTransformChangedMask(TransformHierarchy* hierarchy, int index,
            TransformChangeSystemMask localOnlyMask, TransformChangeSystemMask commonMask,
            TransformChangeSystemMask childrenOnlyMask)
        {
            // combinedSystemInterest is a superset of every systemInterested[i], so with no interest anywhere the
            // traversal below would OR in nothing. Only GameObject transforms register interest, so this skips pure
            // entity hierarchies.
            if (hierarchy->combinedSystemInterest == 0)
                return;

            TransformChangeSystemMask localSystemInterested = hierarchy->systemInterested[index] & (localOnlyMask | commonMask);
            hierarchy->systemChanged[index] |= localSystemInterested;
            hierarchy->combinedSystemChanged |= localSystemInterested;
            UInt32 count = hierarchy->deepChildCount[index];
            Int32 cur = hierarchy->nextIndices[index];
            for (UInt32 i = 1; i < count; i++)
            {
                TransformChangeSystemMask sysInterested = hierarchy->systemInterested[cur] & (commonMask | childrenOnlyMask);
                hierarchy->systemChanged[cur] |= sysInterested;
                hierarchy->combinedSystemChanged |= sysInterested;
                cur = hierarchy->nextIndices[cur];
            }
        }

        // Mirrors TransformInternal::OnScaleChangedCalculateTransformType in
        // Runtime/Transform/TransformHierarchy.cpp, except that native re-reads localTransforms[index].s
        // while we take the scale that was just written, to avoid the readback.
        //
        // localTransformTypes is only read on the GameObject side. An odd negative count determines front/back face,
        // and is used by renderers and collision. NonUniform and NoScale are used for optimizations in renderers,
        // collision, and light culling. It could be derived from the transform matrix when used, but caching it on
        // the TransformHierarchy saves time.
        //
        // Entities never reads it. A hierarchy with no GameObjects could skip this, but a single pure entity can't,
        // because a GameObject below it in a mixed hierarchy needs it to be correct all the way up the hierarchy.
        internal static void OnScaleChangedCalculateTransformType(TransformHierarchy* hierarchy, int index, float3 scale)
        {
            hierarchy->localTransformTypes[index] = math.CalculateTransformType(scale);
        }

        // Mirrors CalculateGlobalMatrix(TransformAccessReadOnly), at global scope in
        // Runtime/Transform/TransformHierarchy.h.
        internal static affineX CalculateGlobalMatrix(TransformHierarchy* hierarchy, int index)
        {
            affineX parentX;
            affineX globalX;

            trsX* localTransforms = hierarchy->localTransforms;
            globalX = math.convert(localTransforms[index]);

            int* parentIndices = hierarchy->parentIndices;
            int parentIndex = parentIndices[index];

            while (parentIndex >= 0)
            {
                parentX = math.convert(localTransforms[parentIndex]);
                globalX = math.mul(parentX, globalX);
                parentIndex = parentIndices[parentIndex];
            }

            return globalX;
        }

        // Mirrors CalculateGlobalMatrixInverse(TransformAccessReadOnly), at global scope in
        // Runtime/Transform/TransformHierarchy.h.
        // Same walk as CalculateGlobalMatrix, but each level is inverted and the composition order is
        // reversed: mul(globalXInv, parentXInv) rather than mul(parentX, globalX), because the inverse
        // of a composition applies in the opposite order.
        internal static affineX CalculateGlobalMatrixInverse(TransformHierarchy* hierarchy, int index)
        {
            affineX parentX;
            affineX globalX;

            trsX* localTransforms = hierarchy->localTransforms;
            globalX = math.inverse(localTransforms[index]);

            int* parentIndices = hierarchy->parentIndices;
            int parentIndex = parentIndices[index];

            while (parentIndex >= 0)
            {
                parentX = math.inverse(localTransforms[parentIndex]);
                globalX = math.mul(globalX, parentX);
                parentIndex = parentIndices[parentIndex];
            }

            return globalX;
        }

        // Mirrors CalculateGlobalPositionAndRotation(TransformAccessReadOnly, ...), at global
        // scope in Runtime/Transform/TransformHierarchy.h.
        // Note this accumulates a position and a quaternion up the parent chain rather than
        // composing matrices the way CalculateGlobalMatrix does. It's cheaper per level, and
        // doesn't have to deal with non-uniform scale in a matrix.
        internal static void CalculateGlobalPositionAndRotation(TransformHierarchy* hierarchy, int index,
            out float3 position, out quaternion rotation)
        {
            trsX* localTransforms = hierarchy->localTransforms;
            int* parentIndices = hierarchy->parentIndices;
            ref trsX trs = ref localTransforms[index];

            position = trs.t;
            float4 r = trs.q;

            int parentIndex = parentIndices[index];
            while (parentIndex >= 0)
            {
                ref trsX ptrs = ref localTransforms[parentIndex];

                position = math.mul(ptrs, position);
                r = math.scaleMulQuat(ptrs.s, r);
                r = math.quatMul(ptrs.q, r);

                parentIndex = parentIndices[parentIndex];
            }

            rotation = r;
        }

        // Mirrors InverseTransformPositionAndRotation(const TransformAccessReadOnly&, ...), at global scope in
        // Runtime/Transform/TransformHierarchy.h, and its NonRecursive half in TransformInternal. Converts a
        // world-space position and rotation into the
        // local space of transform at index by applying each ancestor's inverse transform, root first.
        //
        // TODO KERNEL-1216: make this iterative. Hierarchy depth is unbounded and job worker stacks are especially
        // small, so a deep hierarchy can overflow the stack here, and having some TransformRef APIs
        // that stackoverflow while others don't is a bad experience.
        // An iterative version has to gather the ancestor path and walk it backwards, because the
        // inverse of a composition applies in reverse while parentIndices only walks up.
        internal static void InverseTransformPositionAndRotation(TransformHierarchy* hierarchy, int index,
            ref float3 p, ref float4 r)
        {
            if (index > 0)
            {
                InverseTransformPositionAndRotation(hierarchy,
                    hierarchy->parentIndices[index], ref p, ref r);
            }

            ref trsX trs = ref hierarchy->localTransforms[index];

            p = math.invMul(trs, p);
            r = math.quatMul(math.quatConj(trs.q), r);
            r = math.scaleMulQuat(trs.s, r);
        }

        // Mirrors TransformInternal::SetLocalT(math::trsX&, const math::float3&) in
        // Runtime/Transform/TransformHierarchy.h: always stores, and returns whether the value changed.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool SetLocalT(ref trsX trs, float3 t)
        {
            bool changed = math.any(t != trs.t);
            trs.t = t;
            return changed;
        }

        // Mirrors TransformInternal::SetLocalR(math::trsX&, const math::float4&) in
        // Runtime/Transform/TransformHierarchy.h, without its normalization: stores r verbatim and compares it raw.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool SetLocalRNoNormalize(ref trsX trs, float4 r)
        {
            bool changed = math.any(r != trs.q);
            trs.q = r;
            return changed;
        }

        // Mirrors TransformInternal::SetLocalS(math::trsX&, const math::float3&) in
        // Runtime/Transform/TransformHierarchy.h.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool SetLocalS(ref trsX trs, float3 s)
        {
            bool changed = math.any(s != trs.s);
            trs.s = s;
            return changed;
        }

        // Mirrors SetLocalT(TransformAccess, const math::float3&, ...), at global scope in
        // Runtime/Transform/TransformHierarchy.h. Returns true if the local position changed.
        [VisibleToOtherModules("UnityEngine.CoreModule")]
        internal static bool SetLocalT(TransformHierarchy* hierarchy, int index, float3 t)
        {
            if (!SetLocalT(ref hierarchy->localTransforms[index], t))
                return false;

            var changeMaskCache = GlobalChangeMaskCache.Ptr;
            TransformChangeSystemMask mask = changeMaskCache->globalT;
            OnTransformChangedMask(hierarchy, index,
                changeMaskCache->localT, mask, 0);
            return true;
        }

        // Mirrors SetLocalR(TransformAccess, const math::float4&, ...), at global scope in
        // Runtime/Transform/TransformHierarchy.h, without its normalization. Returns true if the local rotation
        // changed.
        internal static bool SetLocalRNoNormalize(TransformHierarchy* hierarchy, int index, quaternion r)
        {
            if (!SetLocalRNoNormalize(ref hierarchy->localTransforms[index], r.value))
                return false;

            // A rotation change can also change the global (lossy) scale when there is non-uniform scale in the
            // hierarchy, because rotating against a non-uniform scale skews the result. We don't dispatch a scale
            // change for that skew, and native doesn't either. It is an acceptable known issue.
            var changeMaskCache = GlobalChangeMaskCache.Ptr;
            TransformChangeSystemMask mask = changeMaskCache->globalR;
            OnTransformChangedMask(hierarchy, index,
                changeMaskCache->localR, mask, changeMaskCache->globalT);
            return true;
        }

        // Mirrors SetLocalS(TransformAccess, const math::float3&, ...), at global scope in
        // Runtime/Transform/TransformHierarchy.h. Returns true if the local scale changed.
        [VisibleToOtherModules("UnityEngine.CoreModule")]
        internal static bool SetLocalS(TransformHierarchy* hierarchy, int index, float3 s)
        {
            if (!SetLocalS(ref hierarchy->localTransforms[index], s))
                return false;

            OnScaleChangedCalculateTransformType(hierarchy,
                index, s);

            var changeMaskCache = GlobalChangeMaskCache.Ptr;
            TransformChangeSystemMask mask = changeMaskCache->globalS;
            OnTransformChangedMask(hierarchy, index,
                changeMaskCache->localS, mask, changeMaskCache->globalR | changeMaskCache->globalT);
            return true;
        }

        // Mirrors SetLocalTR(TransformAccess, ...), at global scope in Runtime/Transform/TransformHierarchy.h,
        // without its normalization: one combined dispatch, for whichever of the two changed.
        internal static bool SetLocalTRNoNormalize(TransformHierarchy* hierarchy, int index, float3 t, quaternion r)
        {
            ref trsX trs = ref hierarchy->localTransforms[index];
            bool tChanged = SetLocalT(ref trs, t);
            bool rChanged = SetLocalRNoNormalize(ref trs, r.value);

            if (!(tChanged | rChanged))
                return false;

            var changeMaskCache = GlobalChangeMaskCache.Ptr;
            TransformChangeSystemMask localTMask = tChanged ? changeMaskCache->localT : 0;
            TransformChangeSystemMask globalTMask = tChanged ? changeMaskCache->globalT : 0;
            TransformChangeSystemMask localRMask = rChanged ? changeMaskCache->localR : 0;
            TransformChangeSystemMask globalRMask = rChanged ? changeMaskCache->globalR : 0;
            TransformChangeSystemMask childGlobalTMask = rChanged ? changeMaskCache->globalT : 0;
            OnTransformChangedMask(hierarchy, index,
                localTMask | localRMask,
                globalTMask | globalRMask,
                childGlobalTMask);
            return true;
        }

        // Mirrors SetLocalTRS(TransformAccess, ...), at global scope in Runtime/Transform/TransformHierarchy.h,
        // without its normalization: one combined dispatch, for whichever of the three changed.
        internal static bool SetLocalTRSNoNormalize(TransformHierarchy* hierarchy, int index, float3 t, quaternion r,
            float3 s)
        {
            ref trsX trs = ref hierarchy->localTransforms[index];
            bool tChanged = SetLocalT(ref trs, t);
            bool rChanged = SetLocalRNoNormalize(ref trs, r.value);
            bool sChanged = SetLocalS(ref trs, s);
            bool rsChanged = rChanged | sChanged;

            if (!(tChanged | rsChanged))
                return false;

            if (sChanged)
            {
                OnScaleChangedCalculateTransformType(hierarchy,
                    index, s);
            }

            var changeMaskCache = GlobalChangeMaskCache.Ptr;
            TransformChangeSystemMask localOnlyMask =
                (tChanged ? changeMaskCache->localT : 0) |
                (rChanged ? changeMaskCache->localR : 0) |
                (sChanged ? changeMaskCache->localS : 0);
            TransformChangeSystemMask commonMask =
                (tChanged ? changeMaskCache->globalT : 0) |
                (rChanged ? changeMaskCache->globalR : 0) |
                (sChanged ? changeMaskCache->globalS : 0);
            TransformChangeSystemMask childOnlyMask =
                (rsChanged ? changeMaskCache->globalT : 0) |
                (sChanged ? changeMaskCache->globalR : 0);
            OnTransformChangedMask(hierarchy, index,
                localOnlyMask, commonMask, childOnlyMask);
            return true;
        }

        // Mirrors SetGlobalTR(TransformAccess, ...), at global scope in Runtime/Transform/TransformHierarchy.h, without
        // its normalization: convert the world-space values into parent space, then do
        // an ordinary local TR write. Index 0 is always the hierarchy root, so index > 0 is the
        // "has a parent" test, same as native.
        internal static bool SetGlobalTRNoNormalize(TransformHierarchy* hierarchy, int index, float3 position,
            quaternion rotation)
        {
            float3 lt = position;
            float4 lr = rotation.value;

            if (index > 0)
            {
                InverseTransformPositionAndRotation(hierarchy,
                    hierarchy->parentIndices[index], ref lt, ref lr);
            }

            return SetLocalTRNoNormalize(hierarchy, index, lt, new quaternion(lr));
        }

        // Mirrors TransformInternal::SetLocalR(math::trsX&, const math::float4&) in
        // Runtime/Transform/TransformHierarchy.h: stores r normalized, and compares the normalized value.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool SetLocalR(ref trsX trs, float4 r)
        {
            float4 normalizedR = math.quatNormalize(r);
            bool changed = math.any(normalizedR != trs.q);
            trs.q = normalizedR;
            return changed;
        }

        // Mirrors SetLocalR(TransformAccess, const math::float4&, ...), at global scope in
        // Runtime/Transform/TransformHierarchy.h. Returns true if the local rotation changed.
        [VisibleToOtherModules("UnityEngine.CoreModule")]
        internal static bool SetLocalR(TransformHierarchy* hierarchy, int index, quaternion r)
        {
            if (!SetLocalR(ref hierarchy->localTransforms[index], r.value))
                return false;

            var changeMaskCache = GlobalChangeMaskCache.Ptr;
            OnTransformChangedMask(hierarchy, index,
                changeMaskCache->localR, changeMaskCache->globalR, changeMaskCache->globalT);
            return true;
        }

        // Mirrors SetLocalTR(TransformAccess, ...), at global scope in Runtime/Transform/TransformHierarchy.h: one
        // combined dispatch, for whichever of the two changed.
        [VisibleToOtherModules("UnityEngine.CoreModule")]
        internal static bool SetLocalTR(TransformHierarchy* hierarchy, int index, float3 t, quaternion r)
        {
            ref trsX trs = ref hierarchy->localTransforms[index];
            bool tChanged = SetLocalT(ref trs, t);
            bool rChanged = SetLocalR(ref trs, r.value);

            if (!(tChanged | rChanged))
                return false;

            var changeMaskCache = GlobalChangeMaskCache.Ptr;
            TransformChangeSystemMask localTMask = tChanged ? changeMaskCache->localT : 0;
            TransformChangeSystemMask globalTMask = tChanged ? changeMaskCache->globalT : 0;
            TransformChangeSystemMask localRMask = rChanged ? changeMaskCache->localR : 0;
            TransformChangeSystemMask globalRMask = rChanged ? changeMaskCache->globalR : 0;
            TransformChangeSystemMask childGlobalTMask = rChanged ? changeMaskCache->globalT : 0;
            OnTransformChangedMask(hierarchy, index,
                localTMask | localRMask,
                globalTMask | globalRMask,
                childGlobalTMask);
            return true;
        }
    }
}
