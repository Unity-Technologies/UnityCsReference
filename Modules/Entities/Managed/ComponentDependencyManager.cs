// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Diagnostics;
using UnityEngine.Assertions;
using Unity.Burst.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.Profiling;
using Assert = UnityEngine.Assertions.AssertCore;
using ProfilerMarker = Unity.Entities.EntitiesProfilerMarker;

namespace Unity.Entities
{

    /// <summary>
    /// The ComponentDependencyManager maintains JobHandles for each type with any jobs that read or write those component types.
    /// ComponentSafetyHandles which is embedded maintains a safety handle for each component type registered in the TypeManager.
    /// Safety and job handles are only maintained for components that can be modified by jobs:
    /// That means only dynamic buffer components and component data that are not tag components will have valid
    /// safety and job handles. For those components the safety handle represents ReadOnly or ReadWrite access to those
    /// components as well as their change versions.
    /// The Entity type is a special case: It can not be modified by jobs and its safety handle is used to represent the
    /// entire EntityManager state. Any job reading from any part of the EntityManager must contain either a safety handle
    /// for the Entity type OR a safety handle for any other component type.
    /// Job component systems that have no other type dependencies have their JobHandles registered on the Entity type
    /// to ensure that they are completed by CompleteAllJobsAndInvalidateArrays
    /// </summary>
    unsafe partial struct ComponentDependencyManager
    {
        struct DependencyHandle
        {
            public JobHandle WriteFence;
            public int       NumReadFences;
            public TypeIndex TypeIndex;
        }

        const int              kMaxWriteJobHandles = 1;
        const int              kMaxReadJobHandles = 17;
        const int              kMaxTypes = TypeManager.MaximumTypesCount;
        // Room for query dependencies on top of an entry per type
        internal const int     kMaxQueryDependencies = 1024;
        const int              kMaxDependencyHandles = kMaxTypes + kMaxQueryDependencies;


        // Indexed by TypeIndex, maps TypeIndex to m_DependencyHandles index
        // Does not contain entries for query-scoped component dependencies, those are in m_QueryDependencies.
        ushort*                m_TypeArrayIndices;
        // Dense array of dependencies, filled in order of first use,
        // indexed by m_TypeArrayIndices and m_QueryDependencies
        DependencyHandle*      m_DependencyHandles;
        ushort                 m_DependencyHandlesCount;
        JobHandle*             m_ReadJobFences;

        TypeIndex              EntityTypeIndex;
        TypeIndex              m_TransformRefTypeIndex;
        TypeIndex              m_EntityJobsOnGameObjectTransformsTypeIndex;
        TypeIndex              m_NativeJobsOnGameObjectTransformsTypeIndex;
        const ushort           NullTypeIndex = 0xFFFF;

        JobHandle              m_ExclusiveTransactionDependency;
        byte                   _IsInTransaction;
        uint                   m_ExclusiveTransaction;

        // The m_JobHandle of the updating system if it can reach transforms, else null. Native transform code waits for it,
        // since the system's jobs are only registered here once its update returns.
        JobHandle*             m_RunningTransformSystemJobHandle;

        // Pointer to native byte that indicates whether there is an outstanding job on GameObject hierarchies, pure
        // Entity hierarchies, or both. Null if this World is not registered with native transform code.
        byte*                  m_PendingTransformJobCategories;
        // Pointer to native Transform Query Mask that indicates which transform queries have a pending job. Null if
        // this World is not registered with native transform code.
        ulong*                 m_TransformQueriesWithPendingJobs;
        // Mirror EntitiesTransformDependency's transform job categories.
        const byte             kTransformJobCategoryPureEntities = 1;
        const byte             kTransformJobCategoryGameObjects = 2;
        const byte             kTransformJobCategoryAll = kTransformJobCategoryPureEntities | kTransformJobCategoryGameObjects;

        internal JobHandle* RunningTransformSystemJobHandle => m_RunningTransformSystemJobHandle;
        internal byte* PendingTransformJobCategories => m_PendingTransformJobCategories;

        // Query dependencies of non-transform component types. Systems whose queries are all transform queries
        // write their job handles to a query-scoped component dependency per (type, query) instead of the type's
        // component-wide dependency.
        // This allows for systems on disjoint queries, which can't share an entity, to execute jobs in parallel.
        // QueryDependencyData maps a (component, query) pair to the m_DependencyHandles index of its query-scoped
        // dependency.
        struct QueryDependencyData
        {
            // Maps the component-wide dependency's index * 64 + query bit to the query-scoped dependency's index,
            // both in m_DependencyHandles.
            internal UnsafeHashMap<int, ushort> HandleIndices;
            internal int Count;
            // A TransformQueryMask for each component type in m_DependencyHandles. Each bit set in
            // the mask indicates a TransformRef EntityQuery that includes the component.
            internal fixed ulong Masks[kMaxDependencyHandles];
            // The query bits whose TransformSet dependency may have fences that are still pending. Set when a system
            // writes its scheduled job handle to a TransformSet dependency. Cleared on main-thread TransformRef
            // write access, structural change, or ExclusiveEntityTransaction.
            // TODO KERNEL-1239: native needs to update this if it registers jobs on TransformSetNN dependencies
            //  for TransformAccessArrays
            internal ulong TransformSetsWithPendingJobs;
        }

        // This is a pointer because ComponentDependencyManager has a mirror on the native side, and we don't have
        // a way to mirror UnsafeHashMaps, so this way we can just represent it as a void*. Native never reads this.
        QueryDependencyData*   m_QueryDependencies;

        private ProfilerMarker m_Marker;
        private WorldUnmanaged m_World;

        public ComponentSafetyHandles Safety;
        public ForEachDisallowStructuralChangeSupport ForEachStructuralChange;
        // The entity store whose query recorder times waits for jobs that happen inside query calls.
        internal EntityComponentStore* QueryProfilerStore;

        ushort GetTypeArrayIndex(TypeIndex typeIndex)
        {
            var arrayIndex = m_TypeArrayIndices[typeIndex.Index];
            if (arrayIndex != NullTypeIndex)
                return arrayIndex;

            Assert.IsFalse(TypeManager.IsZeroSized(typeIndex) && !TypeManager.IsEnableable(typeIndex));
            arrayIndex = m_DependencyHandlesCount++;
            m_TypeArrayIndices[typeIndex.Index] = arrayIndex;
            m_DependencyHandles[arrayIndex].TypeIndex = typeIndex;
            m_DependencyHandles[arrayIndex].NumReadFences = 0;
            m_DependencyHandles[arrayIndex].WriteFence = new JobHandle();

            return arrayIndex;
        }

        void ClearDependencies()
        {
            for (int i = 0; i < m_DependencyHandlesCount; ++i)
                m_TypeArrayIndices[m_DependencyHandles[i].TypeIndex.Index] = NullTypeIndex;
            m_QueryDependencies->TransformSetsWithPendingJobs = 0;
            if (m_QueryDependencies->Count != 0)
            {
                UnsafeUtility.MemClear(m_QueryDependencies->Masks, sizeof(ulong) * m_DependencyHandlesCount);
                m_QueryDependencies->HandleIndices.Clear();
                m_QueryDependencies->Count = 0;
            }
            m_DependencyHandlesCount = 0;
        }

        // Native code reads this struct's memory, and the safety handles' with collection checks, so it checks that both
        // sides agree on their layout.
        internal static int FindNativeLayoutMismatch()
        {
            Span<int> values = stackalloc int[64];
            var i = 0;

            DependencyHandle handle = default;
            var handleStart = (byte*)&handle;
            values[i++] = sizeof(JobHandle);
            values[i++] = sizeof(DependencyHandle);
            values[i++] = (int)((byte*)&handle.WriteFence - handleStart);
            values[i++] = (int)((byte*)&handle.NumReadFences - handleStart);
            values[i++] = (int)((byte*)&handle.TypeIndex - handleStart);
            values[i++] = kMaxReadJobHandles;
            values[i++] = NullTypeIndex;

            ComponentDependencyManager manager = default;
            var start = (byte*)&manager;
            values[i++] = (int)((byte*)&manager.m_TypeArrayIndices - start);
            values[i++] = (int)((byte*)&manager.m_DependencyHandles - start);
            values[i++] = (int)((byte*)&manager.m_DependencyHandlesCount - start);
            values[i++] = (int)((byte*)&manager.m_ReadJobFences - start);
            values[i++] = (int)((byte*)&manager.EntityTypeIndex - start);
            values[i++] = (int)((byte*)&manager.m_TransformRefTypeIndex - start);
            values[i++] = (int)((byte*)&manager.m_EntityJobsOnGameObjectTransformsTypeIndex - start);
            values[i++] = (int)((byte*)&manager.m_NativeJobsOnGameObjectTransformsTypeIndex - start);
            values[i++] = (int)((byte*)&manager.m_ExclusiveTransactionDependency - start);
            values[i++] = (int)((byte*)&manager._IsInTransaction - start);
            values[i++] = (int)((byte*)&manager.m_ExclusiveTransaction - start);
            values[i++] = (int)((byte*)&manager.m_RunningTransformSystemJobHandle - start);
            values[i++] = (int)((byte*)&manager.m_PendingTransformJobCategories - start);
            values[i++] = (int)((byte*)&manager.m_TransformQueriesWithPendingJobs - start);
            values[i++] = (int)((byte*)&manager.m_QueryDependencies - start);
            values[i++] = (int)((byte*)&manager.m_Marker - start);
            values[i++] = (int)((byte*)&manager.m_World - start);

            values[i++] = (int)((byte*)&manager.Safety - start);
            i += ComponentSafetyHandles.GetNativeLayoutForStructMatchCheck(values.Slice(i));
            values[i++] = (int)((byte*)&manager.ForEachStructuralChange - start);
            i += ForEachDisallowStructuralChangeSupport.GetNativeLayoutForStructMatchCheck(values.Slice(i));
            values[i++] = (int)((byte*)&manager.QueryProfilerStore - start);
            values[i++] = sizeof(ComponentDependencyManager);

            i += EntityDataAccess.GetNativeLayoutForStructMatchCheck(values.Slice(i));
            values[i++] = EntityComponentStore.GetGlobalSystemVersionOffsetForStructMatchCheck();
            i += EntityManager.GetNativeLayoutForStructMatchCheck(values.Slice(i));
            values[i++] = WorldUnmanagedImpl.GetEntityManagerOffsetForStructMatchCheck();
            i += ExclusiveEntityTransaction.GetNativeLayoutForStructMatchCheck(values.Slice(i));

            fixed (int* pointer = values)
            {
                return EntitiesTransformDependencyBindings.CheckManagedLayout(pointer, i);
            }
        }

        internal static void RegisterWithNativeTransformDependencies(ComponentDependencyManager* manager, WorldUnmanaged world)
        {
            manager->m_PendingTransformJobCategories = EntitiesTransformDependencyBindings.RegisterWorld(world);
            manager->m_TransformQueriesWithPendingJobs =
                EntitiesTransformDependencyBindings.GetTransformQueriesWithPendingJobs();
        }

        // Call whenever a job, transaction or system update starts that native transform code may have to wait for.
        // Native code clears the byte again once it finds nothing to wait for.
        void MarkTransformJobsPending()
        {
            if (m_PendingTransformJobCategories != null)
                *m_PendingTransformJobCategories = kTransformJobCategoryAll;
        }

        void MarkTransformJobsPending(TypeIndex* types, int typesCount)
        {
            byte jobCategories = 0;
            ulong queries = 0;
            for (var i = 0; i != typesCount; i++)
            {
                if (types[i] == m_TransformRefTypeIndex)
                    jobCategories |= kTransformJobCategoryPureEntities;
                else if (types[i] == m_EntityJobsOnGameObjectTransformsTypeIndex)
                    jobCategories |= kTransformJobCategoryGameObjects;
                else
                {
                    int bit = TransformQuerySets.GetQueryBit(types[i]);
                    if (bit >= 0)
                        queries |= 1ul << bit;
                }
            }
            m_QueryDependencies->TransformSetsWithPendingJobs |= queries;
            if (m_PendingTransformJobCategories != null)
            {
                *m_PendingTransformJobCategories |= jobCategories;
                *m_TransformQueriesWithPendingJobs |= queries;
            }
        }

        bool IsWrittenByNativeTransformJobs(TypeIndex typeIndex)
        {
            return typeIndex == m_TransformRefTypeIndex || typeIndex == m_NativeJobsOnGameObjectTransformsTypeIndex;
        }

        // Returns the previous handle, so that nested system updates can restore it. Only systems that can reach transforms
        // pass their handle
        internal JobHandle* SetRunningTransformSystemJobHandle(JobHandle* jobHandle)
        {
            var previous = m_RunningTransformSystemJobHandle;
            m_RunningTransformSystemJobHandle = jobHandle;
            if (jobHandle != null)
                MarkTransformJobsPending();
            return previous;
        }

        public void OnCreate(WorldUnmanaged world)
        {
            m_World = world;
            var memoryLabel = Memory.CreateLabel("Entities", "Jobs.Dependencies", Allocator.Persistent);
            m_TypeArrayIndices = (ushort*)Memory.Unmanaged.Allocate(sizeof(ushort) * kMaxTypes, 16, memoryLabel);
            UnsafeUtility.MemSet(m_TypeArrayIndices, 0xFF, sizeof(ushort) * kMaxTypes);

            m_ReadJobFences = (JobHandle*)Memory.Unmanaged.Allocate(
                sizeof(JobHandle) * kMaxReadJobHandles * kMaxDependencyHandles, 16, memoryLabel);
            UnsafeUtility.MemClear(m_ReadJobFences, sizeof(JobHandle) * kMaxReadJobHandles * kMaxDependencyHandles);

            EntityTypeIndex = TypeManager.GetTypeIndex<Entity>();
            m_TransformRefTypeIndex = TypeManager.GetTypeIndex<TransformRef>();
            m_EntityJobsOnGameObjectTransformsTypeIndex = TypeManager.GetTypeIndex<EntityJobsOnGameObjectTransforms>();
            m_NativeJobsOnGameObjectTransformsTypeIndex = TypeManager.GetTypeIndex<NativeJobsOnGameObjectTransforms>();

            m_DependencyHandles = (DependencyHandle*)Memory.Unmanaged.Allocate(
                sizeof(DependencyHandle) * kMaxDependencyHandles, 16, memoryLabel);
            UnsafeUtility.MemClear(m_DependencyHandles, sizeof(DependencyHandle) * kMaxDependencyHandles);

            m_QueryDependencies = (QueryDependencyData*)Memory.Unmanaged.Allocate(
                sizeof(QueryDependencyData), 16, memoryLabel);
            UnsafeUtility.MemClear(m_QueryDependencies, sizeof(QueryDependencyData));
            m_QueryDependencies->HandleIndices = new UnsafeHashMap<int, ushort>(64, Allocator.Persistent);

            m_DependencyHandlesCount = 0;
            _IsInTransaction = 0;
            m_RunningTransformSystemJobHandle = null;
            m_PendingTransformJobCategories = null;
            m_TransformQueriesWithPendingJobs = null;
            m_ExclusiveTransactionDependency = default;

            ForEachStructuralChange.Init();

            Safety.OnCreate();
            m_Marker = new ProfilerMarker("CompleteAllJobs");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private static void AssertCompleteSyncPoint()
        {
            if (JobsUtility.IsExecutingJob)
            {
                throw new InvalidOperationException(
                    "Jobs accessing the entity manager must issue a complete sync point");
            }
        }

        public void CompleteAllJobs()
        {
            using var jobWaitScope = new EntityQueryProfiler.JobWaitScope(ref this);
            var executingSystem = m_World.ExecutingSystem;
            if (executingSystem != default)
            {
                var systemState = m_World.ResolveSystemState(executingSystem);
                if (systemState != null)
                    systemState->m_JobHandle.Complete();
            }

            if (m_DependencyHandlesCount != 0)
            {
                AssertCompleteSyncPoint();
                m_Marker.Begin();
                GetCombinedDependencyForAllTypes().Complete();
                ClearDependencies();
                m_Marker.End();
            }
        }

        public void CompleteAllJobsAndInvalidateArrays()
        {
            CompleteAllJobs();

            Safety.CompleteAllJobsAndInvalidateArrays();
        }

        public void CompleteAllJobsAndCheckDeallocateAndThrow()
        {
            CompleteAllJobs();

            Safety.CheckAllJobsCanDeallocate();
        }

        public void Dispose()
        {
            GetCombinedDependencyForAllTypes().Complete();

            var memoryLabel = Memory.CreateLabel("Entities", "Jobs.Dependencies", Allocator.Persistent);
            Memory.Unmanaged.Free(m_TypeArrayIndices, memoryLabel);
            Memory.Unmanaged.Free(m_DependencyHandles, memoryLabel);
            m_DependencyHandles = null;

            Memory.Unmanaged.Free(m_ReadJobFences, memoryLabel);
            m_ReadJobFences = null;
            m_QueryDependencies->HandleIndices.Dispose();
            Memory.Unmanaged.Free(m_QueryDependencies, memoryLabel);
            m_QueryDependencies = null;

            ForEachStructuralChange.Dispose();
            Safety.Dispose();
        }

        public void PreDisposeCheck()
        {
            GetCombinedDependencyForAllTypes().Complete();
            Safety.PreDisposeCheck();
        }

        public void CompleteDependenciesNoChecks(TypeIndex* readerTypes, int readerTypesCount, TypeIndex* writerTypes, int writerTypesCount)
        {
            using var jobWaitScope = new EntityQueryProfiler.JobWaitScope(ref this);
            var combinedJobHandle = GetDependency(readerTypes, readerTypesCount, writerTypes, writerTypesCount,
                clearReadFencesAfterCombining:true);
            combinedJobHandle.Complete();
        }

        public bool HasReaderOrWriterDependency(TypeIndex typeIndex, JobHandle dependency)
        {
            var typeArrayIndex = m_TypeArrayIndices[typeIndex.Index];
            if (typeArrayIndex == NullTypeIndex)
                return false;
            for (ulong bits = m_QueryDependencies->Masks[typeArrayIndex]; bits != 0; bits &= bits - 1)
            {
                var handleIndex = m_QueryDependencies->HandleIndices[
                    typeArrayIndex * TransformQuerySets.QueryBitCount + math.tzcnt(bits)];
                if (HasReaderOrWriterDependency(handleIndex, dependency))
                    return true;
            }
            return HasReaderOrWriterDependency(typeArrayIndex, dependency);
        }

        bool HasReaderOrWriterDependency(ushort typeArrayIndex, JobHandle dependency)
        {
            var writer = m_DependencyHandles[typeArrayIndex].WriteFence;
            if (JobHandle.CheckFenceIsDependencyOrDidSyncFence(dependency, writer))
                return true;

            var count = m_DependencyHandles[typeArrayIndex].NumReadFences;
            for (var r = 0; r < count; r++)
            {
                var reader = m_ReadJobFences[typeArrayIndex * kMaxReadJobHandles + r];
                if (JobHandle.CheckFenceIsDependencyOrDidSyncFence(dependency, reader))
                    return true;
            }

            return false;
        }

        // Whether dependency includes every fence a job on these queries must wait for on the type: the write fences,
        // and the read fences too if the job writes. Covers the component-wide DependencyHandle and the type's query
        // dependencies in queries. missing is the first fence it doesn't include, and missingQuery that fence's
        // query, or -1 for the component-wide DependencyHandle.
        internal bool IncludesQueryFences(TypeIndex type, ulong queries, bool writes, JobHandle dependency,
            out JobHandle missing, out int missingQuery)
        {
            missing = default;
            missingQuery = -1;
            var typeArrayIndex = m_TypeArrayIndices[type.Index];
            if (typeArrayIndex == NullTypeIndex)
                return true;
            if (!IncludesFences(typeArrayIndex, writes, dependency, out missing))
                return false;
            for (ulong bits = m_QueryDependencies->Masks[typeArrayIndex] & queries; bits != 0; bits &= bits - 1)
            {
                int queryBit = math.tzcnt(bits);
                var handleIndex = m_QueryDependencies->HandleIndices[
                    typeArrayIndex * TransformQuerySets.QueryBitCount + queryBit];
                if (!IncludesFences(handleIndex, writes, dependency, out missing))
                {
                    missingQuery = queryBit;
                    return false;
                }
            }
            return true;
        }

        // The same for TransformRef's dependencies, which IncludesQueryFences doesn't cover: the TransformSet
        // dependencies of queries, and NativeJobsOnGameObjectTransforms when the job's query can match GameObjects.
        internal bool IncludesTransformQueryFences(ulong queries, bool gameObjects, bool writes, JobHandle dependency,
            out JobHandle missing, out int missingQuery)
        {
            missing = default;
            for (ulong bits = queries; bits != 0; bits &= bits - 1)
            {
                missingQuery = math.tzcnt(bits);
                var handleIndex = m_TypeArrayIndices[TransformQuerySets.GetTransformSetTypeIndex(missingQuery).Index];
                if (handleIndex != NullTypeIndex && !IncludesFences(handleIndex, writes, dependency, out missing))
                    return false;
            }
            missingQuery = -1;
            if (gameObjects)
            {
                var handleIndex = m_TypeArrayIndices[m_NativeJobsOnGameObjectTransformsTypeIndex.Index];
                if (handleIndex != NullTypeIndex && !IncludesFences(handleIndex, writes, dependency, out missing))
                    return false;
            }
            return true;
        }

        bool IncludesFences(ushort handleIndex, bool writes, JobHandle dependency, out JobHandle missing)
        {
            missing = m_DependencyHandles[handleIndex].WriteFence;
            if (!JobHandle.CheckFenceIsDependencyOrDidSyncFence(missing, dependency))
                return false;
            if (writes)
            {
                int count = m_DependencyHandles[handleIndex].NumReadFences;
                for (int r = 0; r < count; r++)
                {
                    missing = m_ReadJobFences[handleIndex * kMaxReadJobHandles + r];
                    if (!JobHandle.CheckFenceIsDependencyOrDidSyncFence(missing, dependency))
                        return false;
                }
            }
            missing = default;
            return true;
        }

        // Get the combined JobHandle for the provided reader and writer types and all intersecting transform queries.
        // This is the job that must be completed to guarantee that the provided read and writes have completed.
        // If clearReadFencesAfterCombining is true, the writer types will have their read fence counts reset to zero after
        // the combined handle is computed. This should only be used when the caller is immediately going to complete the combined
        // job handle, as a minor optimization to prevent subsequent operations from needlessly gathering the old read fences.
        // When in doubt, it is always safe to pass false.
        public JobHandle GetDependency(TypeIndex* readerTypes, int readerTypesCount, TypeIndex* writerTypes, int writerTypesCount,
            bool clearReadFencesAfterCombining)
        {
            return GetDependency(readerTypes, readerTypesCount, writerTypes, writerTypesCount, ~0ul, clearReadFencesAfterCombining);
        }

        // Combine dependencies for all provided readerTypes, writerTypes, and intersecting query-scoped dependencies
        // that include those types.
        // scopedQueryMask must already include the neighbors of the caller's queries.
        internal JobHandle GetDependency(TypeIndex* readerTypes, int readerTypesCount, TypeIndex* writerTypes,
            int writerTypesCount, ulong scopedQueryMask, bool clearReadFencesAfterCombining)
        {
            int queryDependencyCount = 0;
            if (m_QueryDependencies->Count != 0)
            {
                queryDependencyCount = CountQueryDependencies(readerTypes, readerTypesCount, scopedQueryMask) +
                    CountQueryDependencies(writerTypes, writerTypesCount, scopedQueryMask);
            }
            JobHandle *allHandles = stackalloc JobHandle[readerTypesCount * kMaxWriteJobHandles +
                                                         writerTypesCount * (kMaxWriteJobHandles+kMaxReadJobHandles) +
                                                         queryDependencyCount * (kMaxWriteJobHandles+kMaxReadJobHandles)];
            var allHandleCount = 0;
            for (var i = 0; i != readerTypesCount; i++)
            {
                var typeArrayIndex = m_TypeArrayIndices[readerTypes[i].Index];
                if (typeArrayIndex == NullTypeIndex)
                    continue;
                allHandles[allHandleCount++] = m_DependencyHandles[typeArrayIndex].WriteFence;
                if (queryDependencyCount != 0)
                    AddQueryDependencyFences(typeArrayIndex, scopedQueryMask, false, false, allHandles,
                        ref allHandleCount);
            }

            for (var i = 0; i != writerTypesCount; i++)
            {
                var typeArrayIndex = m_TypeArrayIndices[writerTypes[i].Index];
                if (typeArrayIndex == NullTypeIndex)
                    continue;
                AddFences(typeArrayIndex, true, clearReadFencesAfterCombining, allHandles, ref allHandleCount);
                if (queryDependencyCount != 0)
                    AddQueryDependencyFences(typeArrayIndex, scopedQueryMask, true, clearReadFencesAfterCombining,
                        allHandles, ref allHandleCount);
            }

            if (Hint.Unlikely(allHandleCount == 0))
                return default;
            if (allHandleCount == 1)
                return allHandles[0];
            return JobHandleUnsafeUtility.CombineDependencies(allHandles, allHandleCount);
        }

        void AddFences(ushort typeArrayIndex, bool write, bool clearReadFences, JobHandle* handles, ref int count)
        {
            handles[count++] = m_DependencyHandles[typeArrayIndex].WriteFence;
            if (!write)
                return;
            int numReadFences = m_DependencyHandles[typeArrayIndex].NumReadFences;
            var readFences = m_ReadJobFences + typeArrayIndex * kMaxReadJobHandles;
            for (var j = 0; j != numReadFences; j++)
                handles[count++] = readFences[j];
            // If the caller intends to immediately complete the combined job handle, we can reset the read fence count
            // here while we already have this array element in cache.
            if (clearReadFences)
                m_DependencyHandles[typeArrayIndex].NumReadFences = 0;
        }

        int CountQueryDependencies(TypeIndex* types, int typesCount, ulong queries)
        {
            int count = 0;
            for (var i = 0; i != typesCount; i++)
            {
                var typeArrayIndex = m_TypeArrayIndices[types[i].Index];
                if (typeArrayIndex != NullTypeIndex)
                    count += math.countbits(m_QueryDependencies->Masks[typeArrayIndex] & queries);
            }
            return count;
        }

        void AddQueryDependencyFences(ushort typeArrayIndex, ulong queries, bool write, bool clearReadFences, JobHandle* handles,
            ref int count)
        {
            for (ulong bits = m_QueryDependencies->Masks[typeArrayIndex] & queries; bits != 0; bits &= bits - 1)
            {
                var handleIndex = m_QueryDependencies->HandleIndices[
                    typeArrayIndex * TransformQuerySets.QueryBitCount + math.tzcnt(bits)];
                AddFences(handleIndex, write, clearReadFences, handles, ref count);
            }
        }

        internal ushort GetQueryDependency(TypeIndex typeIndex, int queryBit)
        {
            var typeArrayIndex = GetTypeArrayIndex(typeIndex);
            int key = typeArrayIndex * TransformQuerySets.QueryBitCount + queryBit;
            if (m_QueryDependencies->HandleIndices.TryGetValue(key, out var handleIndex))
                return handleIndex;
            // When full, use the type's component-wide dependency. Every dependency on the type includes it, so the job
            // is still waited for, only by more jobs than it needs to be, until the next structural change clears the
            // table.
            // This table has the same limit as the query safety handles, so it can fill the same way, but only
            // ComponentSafetyHandles.GetQueryHandleArrayIndex warns when it does.
            if (Hint.Unlikely(m_QueryDependencies->Count >= kMaxQueryDependencies))
                return typeArrayIndex;
            // The handle keeps the type's TypeIndex, so ClearDependencies resets the type's entry along with it.
            handleIndex = m_DependencyHandlesCount++;
            m_DependencyHandles[handleIndex].TypeIndex = typeIndex;
            m_DependencyHandles[handleIndex].NumReadFences = 0;
            m_DependencyHandles[handleIndex].WriteFence = default;
            m_QueryDependencies->HandleIndices.Add(key, handleIndex);
            m_QueryDependencies->Masks[typeArrayIndex] |= 1ul << queryBit;
            m_QueryDependencies->Count++;
            return handleIndex;
        }

        // For each type and each query bit in transformQueryMask, we write the provided job handle to the write
        // fence, or add it as a read fence, on that (type, query) pair's query-scoped dependency. We do not write
        // anything to the component-wide dependencies for those types.
        internal void AddQueryDependency(TypeIndex* readerTypes, int readerTypesCount, TypeIndex* writerTypes, int writerTypesCount,
            ulong transformQueryMask, JobHandle dependency)
        {
            for (var i = 0; i != writerTypesCount; i++)
            {
                for (ulong bits = transformQueryMask; bits != 0; bits &= bits - 1)
                    m_DependencyHandles[GetQueryDependency(writerTypes[i], math.tzcnt(bits))].WriteFence = dependency;
            }
            for (var i = 0; i != readerTypesCount; i++)
            {
                for (ulong bits = transformQueryMask; bits != 0; bits &= bits - 1)
                {
                    var reader = GetQueryDependency(readerTypes[i], math.tzcnt(bits));
                    m_ReadJobFences[reader * kMaxReadJobHandles + m_DependencyHandles[reader].NumReadFences] = dependency;
                    m_DependencyHandles[reader].NumReadFences++;
                    if (m_DependencyHandles[reader].NumReadFences == kMaxReadJobHandles)
                        CombineReadDependencies(reader);
                }
            }
        }

        public JobHandle AddDependency(TypeIndex* readerTypes, int readerTypesCount, TypeIndex* writerTypes, int writerTypesCount,
            JobHandle dependency)
        {
            JobHandle* combinedDependencies = null;
            var combinedDependenciesCount = 0;
            MarkTransformJobsPending(readerTypes, readerTypesCount);
            MarkTransformJobsPending(writerTypes, writerTypesCount);
            if (readerTypesCount == 0 && writerTypesCount == 0)
            {
                ushort entityTypeArrayIndex = GetTypeArrayIndex(EntityTypeIndex);
                // if no dependency types are provided add read dependency to the Entity type
                // to ensure these jobs are still synced by CompleteAllJobsAndInvalidateArrays
                m_ReadJobFences[entityTypeArrayIndex * kMaxReadJobHandles +
                                m_DependencyHandles[entityTypeArrayIndex].NumReadFences] = dependency;
                m_DependencyHandles[entityTypeArrayIndex].NumReadFences++;

                if (m_DependencyHandles[entityTypeArrayIndex].NumReadFences == kMaxReadJobHandles)
                {
                    //@TODO: Check dynamically if the job debugger is enabled?
                    return CombineReadDependencies(entityTypeArrayIndex);
                }
                return dependency;
            }

            for (var i = 0; i != writerTypesCount; i++)
            {
                ref var writeFence = ref m_DependencyHandles[GetTypeArrayIndex(writerTypes[i])].WriteFence;
                // Native transform jobs register under these types at any time, including during a system's update, so the
                // new writer may not depend on the current write fence. Replacing it would stop those jobs from being tracked.
                // (KERNEL-1210) However, this doesn't solve the the case of a IJobParallelForTransform scheduled in the middle of 2 IJobChunks in the same system.
                if (IsWrittenByNativeTransformJobs(writerTypes[i]) && !writeFence.Equals(default(JobHandle)))
                    writeFence = JobHandle.CombineDependencies(dependency, writeFence);
                else
                    writeFence = dependency;
            }


            for (var i = 0; i != readerTypesCount; i++)
            {
                var reader = GetTypeArrayIndex(readerTypes[i]);
                m_ReadJobFences[reader * kMaxReadJobHandles + m_DependencyHandles[reader].NumReadFences] =
                    dependency;
                m_DependencyHandles[reader].NumReadFences++;

                if (m_DependencyHandles[reader].NumReadFences == kMaxReadJobHandles)
                {
                    var combined = CombineReadDependencies(reader);
                    if (combinedDependencies == null)
                    {
                        JobHandle* temp = stackalloc JobHandle[readerTypesCount];
                        combinedDependencies = temp;
                    }

                    combinedDependencies[combinedDependenciesCount++] = combined;
                }
            }

            if (combinedDependencies != null)
            {
                if (combinedDependenciesCount == 1)
                    return combinedDependencies[0];
                return JobHandleUnsafeUtility.CombineDependencies(combinedDependencies, combinedDependenciesCount);
            }

            return dependency;
        }

        internal void CompleteWriteDependencyNoChecks(TypeIndex typeIndex)
        {
            using var jobWaitScope = new EntityQueryProfiler.JobWaitScope(ref this);
            if (typeIndex == m_TransformRefTypeIndex)
                CompleteTransformSetDependencies(includeReaders: false);
            var arrayIndex = m_TypeArrayIndices[typeIndex.Index];
            if (arrayIndex == NullTypeIndex)
                return;
            if (m_QueryDependencies->Masks[arrayIndex] != 0)
            {
                CompleteDependenciesNoChecks(&typeIndex, 1, null, 0);
                return;
            }
            m_DependencyHandles[arrayIndex].WriteFence.Complete();
        }

        internal void CompleteReadAndWriteDependencyNoChecks(TypeIndex typeIndex)
        {
            using var jobWaitScope = new EntityQueryProfiler.JobWaitScope(ref this);
            if (typeIndex == m_TransformRefTypeIndex)
                CompleteTransformSetDependencies(includeReaders: true);
            var arrayIndex = m_TypeArrayIndices[typeIndex.Index];
            if (arrayIndex != NullTypeIndex && m_QueryDependencies->Masks[arrayIndex] != 0)
            {
                CompleteDependenciesNoChecks(null, 0, &typeIndex, 1);
                return;
            }
            if (arrayIndex != NullTypeIndex)
            {
                int readHandleCount = m_DependencyHandles[arrayIndex].NumReadFences;
                if (readHandleCount == 0)
                {
                    m_DependencyHandles[arrayIndex].WriteFence.Complete();
                    return;
                }
                int allHandleCount = readHandleCount + kMaxWriteJobHandles;
                var allHandles = stackalloc JobHandle[allHandleCount];
                JobHandle* readHandlesForType = m_ReadJobFences + arrayIndex * kMaxReadJobHandles;
                for (var i = 0; i < readHandleCount; ++i)
                    allHandles[i] = readHandlesForType[i];
                allHandles[readHandleCount] = m_DependencyHandles[arrayIndex].WriteFence;
                // We know there's at least one read handle and one write handle, so an early-out for
                // allHandleCount == 1 isn't needed.
                JobHandleUnsafeUtility.CombineDependencies(allHandles, allHandleCount).Complete();

                m_DependencyHandles[arrayIndex].NumReadFences = 0;
            }
        }

        // Complete transform query set dependencies that may still have pending jobs: writers only, or readers as well
        // if includeReaders is true.
        void CompleteTransformSetDependencies(bool includeReaders)
        {
            ulong pendingTransformSets = m_QueryDependencies->TransformSetsWithPendingJobs;
            if (pendingTransformSets == 0)
                return;
            var types = stackalloc TypeIndex[TransformQuerySets.QueryBitCount];
            int count = 0;
            for (ulong bits = pendingTransformSets; bits != 0; bits &= bits - 1)
                types[count++] = TransformQuerySets.GetTransformSetTypeIndex(math.tzcnt(bits));
            var dependency = includeReaders
                ? GetDependency(null, 0, types, count, clearReadFencesAfterCombining: true)
                : GetDependency(types, count, null, 0, clearReadFencesAfterCombining: true);
            dependency.Complete();
            // Completing only the write fences leaves the read fences pending.
            if (includeReaders)
                m_QueryDependencies->TransformSetsWithPendingJobs = 0;
        }

        public void CompleteWriteDependency(TypeIndex type)
        {
            CompleteWriteDependencyNoChecks(type);
            Safety.CompleteWriteDependency(type);
        }

        public void CompleteReadAndWriteDependency(TypeIndex type)
        {
            CompleteReadAndWriteDependencyNoChecks(type);
            if (TypeManager.GetTypeInfo(type).Category == TypeManager.TypeCategory.EntityData)
                throw new InvalidOperationException($"Can't complete a write-dependency for type Unity.Entities.Entity");
            Safety.CompleteReadAndWriteDependency(type);
        }

        // Replaces a write fence that the caller has just completed with the default handle, so that later
        // completions of the same type return without calling into the job system.
        internal void ClearCompletedWriteFence(TypeIndex typeIndex)
        {
            var arrayIndex = m_TypeArrayIndices[typeIndex.Index];
            if (arrayIndex == NullTypeIndex)
                return;
            m_DependencyHandles[arrayIndex].WriteFence = default;
            for (ulong bits = m_QueryDependencies->Masks[arrayIndex]; bits != 0; bits &= bits - 1)
            {
                var handleIndex = m_QueryDependencies->HandleIndices[
                    arrayIndex * TransformQuerySets.QueryBitCount + math.tzcnt(bits)];
                m_DependencyHandles[handleIndex].WriteFence = default;
            }
        }

        JobHandle CombineReadDependencies(ushort typeArrayIndex)
        {
            var combined = JobHandleUnsafeUtility.CombineDependencies(
                m_ReadJobFences + typeArrayIndex * kMaxReadJobHandles, m_DependencyHandles[typeArrayIndex].NumReadFences);

            m_ReadJobFences[typeArrayIndex * kMaxReadJobHandles] = combined;
            m_DependencyHandles[typeArrayIndex].NumReadFences = 1;

            return combined;
        }

        JobHandle GetCombinedDependencyForAllTypes()
        {
            JobHandle* allHandles = stackalloc JobHandle[m_DependencyHandlesCount*(kMaxReadJobHandles + kMaxWriteJobHandles)];
            int allHandleCount = 0;
            for (var i = 0; i != m_DependencyHandlesCount; i++)
            {
                allHandles[allHandleCount++] = m_DependencyHandles[i].WriteFence;
                int readHandleCount = m_DependencyHandles[i].NumReadFences;
                JobHandle *readHandles = m_ReadJobFences + i * kMaxReadJobHandles;
                for(int j = 0; j < readHandleCount; ++j)
                    allHandles[allHandleCount++] = readHandles[j];
            }
            if (Hint.Unlikely(allHandleCount == 0))
                return default;
            if (allHandleCount == 1)
                return allHandles[0];
            return JobHandleUnsafeUtility.CombineDependencies(allHandles, allHandleCount);
        }
    }

    // Shared code of the above two different implementation
    partial struct ComponentDependencyManager
    {
        internal bool IsInTransaction
        {
            get { return _IsInTransaction != 0; }
            set { _IsInTransaction = (byte) (value ? 1u : 0u); }
        }

        // Numbers each exclusive transaction of this World, so a holder of an ended one doesn't pass for the next
        internal uint ExclusiveTransaction => m_ExclusiveTransaction;

        public JobHandle ExclusiveTransactionDependency
        {
            get { return m_ExclusiveTransactionDependency; }
            set
            {
                if (_IsInTransaction == 0)
                    throw new InvalidOperationException(
                        "EntityManager.ExclusiveEntityTransactionDependency can only be used after EntityManager.BeginExclusiveEntityTransaction has been called.");

                if (!JobHandle.CheckFenceIsDependencyOrDidSyncFence(m_ExclusiveTransactionDependency, value))
                    throw new InvalidOperationException(
                        message: "EntityManager.ExclusiveEntityTransactionDependency must depend on the Entity Transaction job. \n" +
"Correct usage looks like EntityManager.ExclusiveEntityTransactionDependency = \n" +
"yourJob.Schedule(EntityManager.ExclusiveEntityTransactionDependency) or \n" +
"EntityManager.ExclusiveEntityTransactionDependency = \n" +
"yourJob.Schedule(JobHandle.CombineDependencies(EntityManager.ExclusiveEntityTransactionDependency, someOtherJobHandle) \n"+
                "This is so that you don't lose the pre-existing job dependency when adding your own to the chain.");
                m_ExclusiveTransactionDependency = value;
            }
        }

        public void PreEndExclusiveTransaction()
        {
            if (_IsInTransaction == 1)
            {
                m_ExclusiveTransactionDependency.Complete();
            }
        }

        public void EndExclusiveTransaction()
        {
            if (_IsInTransaction == 0)
                return;

            Safety.EndExclusiveTransaction();
            _IsInTransaction = 0;
        }

        public void BeginExclusiveTransaction()
        {
            if (_IsInTransaction == 1)
                return;

            Safety.BeginExclusiveTransaction();

            _IsInTransaction = 1;
            ++m_ExclusiveTransaction;
            MarkTransformJobsPending();
            m_ExclusiveTransactionDependency = GetCombinedDependencyForAllTypes();
            ClearDependencies();
        }
    }

    internal unsafe struct ForEachDisallowStructuralChangeSupport
    {
        const int         kMaxNestedForEachDisallowStructuralChange = 32;

        internal int      Depth;

        // The queries being iterated, null for those the check skips
        EntityQueryImpl** _forEachQueries;

        internal static int GetNativeLayoutForStructMatchCheck(Span<int> values)
        {
            ForEachDisallowStructuralChangeSupport support = default;
            var start = (byte*)&support;
            values[0] = (int)((byte*)&support.Depth - start);
            values[1] = (int)((byte*)&support._forEachQueries - start);
            return 2;
        }

        public void Init()
        {
            Depth = 0;
            var memoryLabel = Memory.CreateLabel("Entities", "Safety.StructuralChange", Allocator.Persistent);
            _forEachQueries = (EntityQueryImpl**)Memory.Unmanaged.Allocate(sizeof(EntityQueryImpl*) * kMaxNestedForEachDisallowStructuralChange, 16, memoryLabel);
        }

        // Keeps the query itself, which stays valid for the whole foreach: idiomatic foreach runs over queries owned by
        // a system, and those can't be disposed.
        internal void BeginIsInForEach(EntityQueryImpl* query)
        {
            CheckIsWithinMaxAllowedNestedForEach(Depth);
            _forEachQueries[Depth++] = query->_QueryData->HasEnableableComponents != 0 ? null : query;
        }

        void CheckIsWithinMaxAllowedNestedForEach(int value)
        {
            if (value >= kMaxNestedForEachDisallowStructuralChange)
                throw new InvalidOperationException(
                    $"The maximum allowed number of nested foreach with structural changes is {kMaxNestedForEachDisallowStructuralChange}.");
        }

        internal void SetIsInForEachDisallowStructuralChangeCounter(int counter)
        {
            CheckIsWithinMaxAllowedNestedForEach(counter);
            if (counter > Depth)
            {
                ClearEntityQueryCacheFrom(Depth);
            }

            Depth = counter;
        }

        void ClearEntityQueryCacheFrom(int index)
        {
            UnsafeUtility.MemClear(_forEachQueries + index, sizeof(EntityQueryImpl*) * (kMaxNestedForEachDisallowStructuralChange - index));
        }

        internal void EndIsInForEach()
        {
            Depth--;
        }

        internal bool IsAdditiveStructuralChangePossible(Archetype* archetype)
        {
            for (var i = 0; i < Depth; i++)
            {
                var query = _forEachQueries[i];
                if (query != null && EntityQueryManager.FindRecordIndex(query->GetRecords(), archetype) >= 0)
                    return false;
            }

            return true;
        }

        public void Dispose()
        {
            var memoryLabel = Memory.CreateLabel("Entities", "Safety.StructuralChange", Allocator.Persistent);
            Memory.Unmanaged.Free(_forEachQueries, memoryLabel);
        }
    }
}
