// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License


using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Core;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using Debug = Unity.Scripting.LowLevel.Debug;
using ProfilerMarker = Unity.Entities.EntitiesProfilerMarker;

namespace Unity.Entities
{
    /// <summary>
    /// Contains raw entity system state. Used by unmanaged systems (ISystem) as well as managed systems behind the scenes.
    /// </summary>
    [GenerateTestsForBurstCompatibility]
    [DebuggerTypeProxy(typeof(SystemState_))]
    [DebuggerDisplay("{SystemState_.GetName(m_Handle, World)}")]
    public unsafe ref struct SystemState
    {
        struct SystemStateKey { }
        readonly static SharedStatic<IntPtr> s_SystemIdCellPtr = SharedStatic<IntPtr>.GetOrCreate<SystemStateKey>();
        [NoAutoStaticsCleanup] // System IDs stay unique across code reloads.
        static int                             ms_SystemIDAllocator;

#region Always accessed during every system OnUpdate (Hot)

        // For unmanaged systems, points to user struct that was allocated to front this system state
        internal void*                         m_SystemPtr;                     // 8
        internal JobHandle                     m_JobHandle;                     // 20 (+12)
        uint                                   m_Flags;                         // 24
        internal ComponentDependencyManager*   m_DependencyManager;             // 32
        internal EntityComponentStore*         m_EntityComponentStore;          // 40
        internal uint                          m_LastSystemVersion;             // 44
        internal ProfilerMarker                m_ProfilerMarker;
        internal ProfilerMarker                m_ProfilerMarkerBurst;
        private void*                          m_Self;
        private void* This
        {
            get
            {
                fixed (void* t = &m_EntityQueries)
                {
                    return t;
                }
            }
        }
        private void CheckThis()
        {
            if (m_Self != This)
                throw new InvalidOperationException("This is a value copy of the system state that will lead to memory corruption in the original system state data");
        }


        #endregion

        #region Rarely accessed during System.OnUpdate depending on what they do (Cold)
        internal SystemTypeIndex   m_SystemTypeIndex;

        internal int                           m_SystemID;

        internal EntityManager                 m_EntityManager;

        // The type indices of components that this system reads and writes
        internal UnsafeList<TypeIndex>         m_JobDependencyForReadingSystems;
        internal UnsafeList<TypeIndex>         m_JobDependencyForWritingSystems;

        // For a system that can reach transforms (through a transform query, a TransformLookup or a
        // TransformTypeHandle): the types its Dependency must wait on, in place of
        // m_JobDependencyFor[Reading|Writing]Systems.
        // Rebuilt by UpdateTransformInputDependencyTypes when any of the cached values below changes.
        UnsafeList<TypeIndex>                  m_TransformJobInputReadTypes;
        UnsafeList<TypeIndex>                  m_TransformJobInputWriteTypes;
        uint                                   m_TransformJobInputCachedGraphVersion;
        int                                    m_TransformJobInputCachedReadTypeCount;
        int                                    m_TransformJobInputCachedWriteTypeCount;
        int                                    m_TransformJobInputCachedQueryCount;
        int                                    m_TransformJobInputCachedGlobalTypeCount;
        byte                                   m_HasTransformJobInputTypes;

        const byte k_TransformTypeHandleReads = 1;
        const byte k_TransformTypeHandleWrites = 2;
        const byte k_TransformTypeHandleGameObjects = 4;
        // Flags from every GetTransformTypeHandle call on this system: whether any handle reads transforms, writes
        // them, or can reach GameObject transforms.
        byte                                   m_TransformTypeHandleFlags;
        byte                                   m_TransformJobInputCachedTypeHandleFlags;
        // Whether a TransformTypeHandle in one of this system's jobs gets its query's AtomicSafetyHandle instead of the
        // component-wide TransformRef one.
        byte                                   m_UseTransformSetQuerySafety;

        // Types this system reaches by random access (lookups, main-thread DynamicBuffers), anything that can access
        // arbitrary entities outside of the system's queries.
        UnsafeList<TypeIndex>                  m_GlobalComponentTypes;

        // A system that only uses TransformRef queries can use finer-grained dependencies than the
        // component-wide ones.
        //
        // If we prove that a query only reaches one set of transform hierarchies, then other
        // queries that reach non-intersecting sets of entities in hierarchies are safe to run in
        // parallel.
        //
        // If two queries can reach the same entity, either because they match the entity's
        // archetype or they match the archetype of an entity in the same transform hierarchy, then
        // they are considered intersecting queries, and are not safe to run in parallel. Writing to
        // the parent of one entity matching one query's archetype can affect the world-space
        // position of a child that matches another query's archetype, thus those jobs must be
        // serialized.
        //
        // Jobs that run on queries scoped by the transform hierarchies they can reach use a
        // special set of TransformSet dependencies for transforms, and a dependency per query for
        // their other components, rather than the component-wide dependencies.

        // Type indices of non-transform components, whose dependencies can be scoped by query for this system.
        // We avoid writing to any component-wide dependencies for these types.
        UnsafeList<TypeIndex>                  m_JobReadQueryDependencies;
        UnsafeList<TypeIndex>                  m_JobWriteQueryDependencies;

        // Type indices of the components that cannot be scoped by query for this system, which may include the
        // component-wide TransformRef. Also contains type indices of any TransformSet01 (etc) pseudocomponents for the
        // system's transform queries that have registered for a query bit.
        UnsafeList<TypeIndex>                  m_ComponentWideReadDependencies;
        UnsafeList<TypeIndex>                  m_ComponentWideWriteDependencies;

        // TransformQueryMask with each query bit of the scoped queries created by this system
        ulong                                  m_SystemQueryMask;

        // TransformQueryMask with each query bit of all scoped queries that intersect this system's queries, either
        // through archetype or transform hierarchy, including the system's own queries. Every allocated query bit is
        // set if the system can reach every transform (as with TransformLookup).
        ulong                                  m_IntersectingQueryMask;

        UnsafeList<EntityQuery>                m_EntityQueries;
        UnsafeList<EntityQuery>                m_RequiredEntityQueries;

        internal WorldUnmanaged                m_WorldUnmanaged;

        // a handle to this system state that can be used as a stable, safe reference but must be resolved via the
        // associated world.
        internal SystemHandle           m_Handle;

        int                                    m_UnmanagedMetaIndex;
        internal int                           m_FunctionTableIndex;
        // used by managed systems to store a reference to the actual system
        internal GCHandle                      m_ManagedSystem;

        NativeText.ReadOnly                    m_DebugName;
#endregion


        private const uint kEnabledMask = 0x1;
        private const uint kRequireMatchingQueriesForUpdateMask = 0x2;
        private const uint kPreviouslyEnabledMask = 0x4;
        private const uint kNeedToGetDependencyFromSafetyManagerMask = 0x8;
        private const uint kIsExecutingISystemOnUpdate = 0x10;
        private const uint kDidWarnIsExecutingISystemOnUpdate = 0x20;
        private const uint kWasUsingBurstProfilerMarker = 0x40;

        private void SetFlag(uint mask, bool value) => m_Flags = value ? m_Flags | mask : m_Flags & ~mask;

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        internal void DisableIsExecutingOnUpdate()
        {
            m_Flags &= ~kIsExecutingISystemOnUpdate;
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        internal void EnableIsExecutingISystemOnUpdate()
        {
            m_Flags |= kIsExecutingISystemOnUpdate;
        }

        internal void SetWasUsingBurstProfilerMarker(bool enabled)
        {
            SetFlag(kWasUsingBurstProfilerMarker, enabled);
        }

        internal bool WasUsingBurstProfilerMarker()
        {
            return (m_Flags & kWasUsingBurstProfilerMarker) != 0;
        }

        /// <summary>
        /// Return the unmanaged type index of the system (>= 0 for ISystem-type systems), or -1 for managed systems.
        /// </summary>
        public int UnmanagedMetaIndex => m_UnmanagedMetaIndex;

        /// <summary>
        /// Return a debug name for unmanaged systems.
        /// </summary>
        public NativeText.ReadOnly DebugName => m_DebugName;

        internal ref UnsafeList<EntityQuery> EntityQueries
        {
            get
            {
                fixed(void* ptr = &m_EntityQueries)
                {
                    return ref UnsafeUtility.AsRef<UnsafeList<EntityQuery>>(ptr);
                }
            }
        }

        internal ref UnsafeList<EntityQuery> RequiredEntityQueries
        {
            get
            {
                fixed(void* ptr = &m_RequiredEntityQueries)
                {
                    return ref UnsafeUtility.AsRef<UnsafeList<EntityQuery>>(ptr);
                }
            }
        }

        /// <summary>
        /// Controls whether this system executes when its OnUpdate function is called.
        /// </summary>
        /// <value>True, if the system is enabled.</value>
        /// <remarks>The Enabled property is intended for debugging so that you can easily turn on and off systems
        /// from the Entity Debugger window. A system with Enabled set to false will not update, even if its
        /// <see cref="ShouldRunSystem"/> function returns true.</remarks>
        public bool Enabled { get => (m_Flags & kEnabledMask) != 0; set => SetFlag(kEnabledMask, value); }

        internal bool RequireMatchingQueriesForUpdate { get => (m_Flags & kRequireMatchingQueriesForUpdateMask) != 0; set => SetFlag(kRequireMatchingQueriesForUpdateMask, value); }
        internal bool PreviouslyEnabled { get => (m_Flags & kPreviouslyEnabledMask) != 0; set => SetFlag(kPreviouslyEnabledMask, value); }
        private bool NeedToGetDependencyFromSafetyManager { get => (m_Flags & kNeedToGetDependencyFromSafetyManagerMask) != 0; set => SetFlag(kNeedToGetDependencyFromSafetyManagerMask, value); }

        /// <summary>
        /// The current change version number in this <see cref="World"/>.
        /// </summary>
        /// <remarks>The system updates the component version numbers inside any <see cref="ArchetypeChunk"/> instances
        /// that this system accesses with write permissions to this value.</remarks>
        public uint GlobalSystemVersion => m_EntityComponentStore->GlobalSystemVersion;

        /// <summary>
        /// The current version of this system.
        /// </summary>
        /// <remarks>
        /// LastSystemVersion is updated to match the <see cref="GlobalSystemVersion"/> whenever a system runs.
        ///
        /// When you use <seealso cref="EntityQuery.SetChangedVersionFilter(ComponentType)"/>
        /// or <seealso cref="ArchetypeChunk.DidChange"/>, LastSystemVersion provides the basis for determining
        /// whether a component could have changed since the last time the system ran.
        ///
        /// When a system accesses a component and has write permission, it updates the change version of that component
        /// type to the current value of LastSystemVersion. The system updates the component type's version whether or not
        /// it actually modifies data in any instances of the component type -- this is one reason why you should
        /// specify read-only access to components whenever possible.
        ///
        /// For efficiency, ECS tracks the change version of component types by chunks, not by individual entities. If a system
        /// updates the component of a given type for any entity in a chunk, then ECS assumes that the components of all
        /// entities in that chunk could have been changed. Change filtering allows you to save processing time by
        /// skipping all entities in an unchanged chunk, but does not support skipping individual entities in a chunk
        /// that does contain changes.
        /// </remarks>
        /// <value>The <see cref="GlobalSystemVersion"/> the last time this system ran.</value>
        public uint LastSystemVersion => m_LastSystemVersion;

        /// <summary>
        /// The EntityManager object of the <see cref="World"/> in which this system exists.
        /// </summary>
        /// <value>The EntityManager for this system.</value>
        public EntityManager EntityManager => m_EntityManager;

        /// <summary>
        /// The World in which this system exists.
        /// </summary>
        /// <value>The World of this system.</value>
        [ExcludeFromBurstCompatTesting("Returns managed World")]
        public World World => m_EntityManager.GetUncheckedEntityDataAccess()->ManagedEntityDataAccess.World;

        /// <summary>
        /// The unmanaged portion of the world in which this system exists.
        /// </summary>
        /// <value>The unmanaged world of this system.</value>
        public WorldUnmanaged WorldUnmanaged => m_WorldUnmanaged;

        /// <summary>
        /// Retrieve the world update allocator of the World in which this system exists.
        /// </summary>
        /// <value>The Allocator retrieved.</value>
        /// <remarks>Behind the world update allocator are double rewindable allocators, and the two allocators
        /// are switched in each world update.  Therefore user cannot cache the world update allocator.</remarks>
        public Allocator WorldUpdateAllocator => m_WorldUnmanaged.UpdateAllocator.ToAllocator;

        /// <summary>
        /// Retrieve the world update rewindable allocator of the World in which this system exists.
        /// </summary>
        /// <value>The RewindableAllocator retrieved.</value>
        internal ref RewindableAllocator WorldRewindableAllocator => ref m_WorldUnmanaged.UpdateAllocator;

        /// <summary>
        /// The untyped system's handle.
        /// </summary>
        public SystemHandle SystemHandle => m_Handle;

        /// <summary> Obsolete. Use <see cref="SystemHandle"/> instead.</summary>
        [Obsolete("SystemHandle has been renamed to SystemHandle. (UnityUpgradable) -> SystemHandle", true)]
        public SystemHandle SystemHandleUntyped => m_Handle;

        /// <summary>
        /// Obsolete. The current Time data for this system's world.
        /// </summary>
        /// <remarks> **Obsolete.** Use <see cref="SystemAPI.Time"/> or <see cref="WorldUnmanaged.Time"/> instead.</remarks>
        [Obsolete("Time has been deprecated as duplicate. Use SystemAPI.Time or WorldUnmanaged.Time instead (RemovedAfter 2023-08-08)", true)]
        public ref readonly TimeData Time => ref WorldUnmanaged.Time;

        [ExcludeFromBurstCompatTesting("Returns managed system")]
        internal ComponentSystemBase ManagedSystem => m_ManagedSystem.IsAllocated ? m_ManagedSystem.Target as ComponentSystemBase : null;

        // Managed systems call this function to initialize their backing system state
        [ExcludeFromBurstCompatTesting("Takes managed system")]
        internal void InitManaged(WorldUnmanaged world, SystemHandle handle, Type managedType, ComponentSystemBase system)
        {
            m_UnmanagedMetaIndex = -1;
            m_FunctionTableIndex = SystemBaseRegistry.ManagedSystemFunctionIndex;
            m_ManagedSystem = GCHandle.Alloc(system, GCHandleType.Normal);
            var systemTypeIndex = TypeManager.GetSystemTypeIndex(managedType);

            m_DebugName = TypeManager.GetSystemName(systemTypeIndex);

            CommonInit(world, handle, systemTypeIndex);

            if (managedType != null)
            {
                var requireAttributeType = typeof(RequireMatchingQueriesForUpdateAttribute);
                var attrs = TypeManager.GetSystemAttributes(managedType, requireAttributeType);
                if (attrs.Length > 0)
                    RequireMatchingQueriesForUpdate = true;
            }

            m_ProfilerMarker = new EntitiesProfilerMarker($"{world.Name} {m_DebugName}");
            m_ProfilerMarkerBurst = default;
        }


        // Initialization common to managed and unmanaged systems
        private void CommonInit(WorldUnmanaged world, SystemHandle handle, int systemTypeIndex)
        {
            Enabled = true;
            m_SystemTypeIndex = systemTypeIndex;
            m_SystemID = ++ms_SystemIDAllocator;
            m_WorldUnmanaged = world;
            m_EntityManager = world.EntityManager;
            m_EntityComponentStore = m_EntityManager.GetCheckedEntityDataAccess()->EntityComponentStore;
            m_DependencyManager = m_EntityManager.GetCheckedEntityDataAccess()->DependencyManager;
            m_Handle = handle;

            EntityQueries = new UnsafeList<EntityQuery>(0, Allocator.Persistent);
            RequiredEntityQueries = new UnsafeList<EntityQuery>(0, Allocator.Persistent);

            m_JobDependencyForReadingSystems = new UnsafeList<TypeIndex>(0, Allocator.Persistent);
            m_JobDependencyForWritingSystems = new UnsafeList<TypeIndex>(0, Allocator.Persistent);
            m_TransformJobInputReadTypes = new UnsafeList<TypeIndex>(0, Allocator.Persistent);
            m_TransformJobInputWriteTypes = new UnsafeList<TypeIndex>(0, Allocator.Persistent);
            m_TransformJobInputCachedReadTypeCount = -1;
            m_TransformJobInputCachedWriteTypeCount = -1;
            m_HasTransformJobInputTypes = 0;
            m_TransformTypeHandleFlags = 0;
            m_TransformJobInputCachedTypeHandleFlags = 0;
            m_UseTransformSetQuerySafety = 0;
            m_GlobalComponentTypes = new UnsafeList<TypeIndex>(0, Allocator.Persistent);
            m_JobReadQueryDependencies = new UnsafeList<TypeIndex>(0, Allocator.Persistent);
            m_JobWriteQueryDependencies = new UnsafeList<TypeIndex>(0, Allocator.Persistent);
            m_ComponentWideReadDependencies = new UnsafeList<TypeIndex>(0, Allocator.Persistent);
            m_ComponentWideWriteDependencies = new UnsafeList<TypeIndex>(0, Allocator.Persistent);
            m_SystemQueryMask = 0;
            m_IntersectingQueryMask = 0;

            RequireMatchingQueriesForUpdate = false;
        }

        // Unmanaged systems call this function to initialize their backing system state
        [ExcludeFromBurstCompatTesting("Builds managed strings")]
        internal void InitUnmanaged(WorldUnmanaged world, SystemHandle handle, int unmanagedMetaIndex, void* systemptr)
        {
            Enabled = true;
            m_UnmanagedMetaIndex = unmanagedMetaIndex;
            m_FunctionTableIndex = unmanagedMetaIndex;
            m_SystemPtr = systemptr;
            m_Self = This;
            var typeIndex = TypeManager.GetSystemTypeIndex(SystemBaseRegistry.GetStructType(unmanagedMetaIndex));
            CommonInit(world, handle, typeIndex);

            m_DebugName = TypeManager.GetSystemName(typeIndex);

            var attrs = TypeManager.GetSystemAttributes(typeIndex,
                TypeManager.SystemAttributeKind.RequireMatchingQueriesForUpdate);
            if (attrs.Length > 0)
                RequireMatchingQueriesForUpdate = true;

            var profilerName = $"{world.Name} {m_DebugName}";
            m_ProfilerMarker = new EntitiesProfilerMarker(profilerName);
            m_ProfilerMarkerBurst = new EntitiesProfilerMarker(3, profilerName);
        }

        [ExcludeFromBurstCompatTesting("Returns managed string")]
        internal string GetProfilerMarkerName(World world)
        {
            return $"{world.Name} {m_DebugName}";
        }

        internal void Dispose()
        {
            DisposeQueries(ref EntityQueries);
            DisposeQueries(ref RequiredEntityQueries);

            EntityQueries.Dispose();
            EntityQueries = default;

            RequiredEntityQueries.Dispose();
            RequiredEntityQueries = default;

            if (m_ManagedSystem.IsAllocated)
            {
                m_ManagedSystem.Free();
            }

            m_JobDependencyForReadingSystems.Dispose();
            m_JobDependencyForWritingSystems.Dispose();
            m_TransformJobInputReadTypes.Dispose();
            m_TransformJobInputWriteTypes.Dispose();
            m_GlobalComponentTypes.Dispose();
            m_JobReadQueryDependencies.Dispose();
            m_JobWriteQueryDependencies.Dispose();
            m_ComponentWideReadDependencies.Dispose();
            m_ComponentWideWriteDependencies.Dispose();
        }

        private void DisposeQueries(ref UnsafeList<EntityQuery> queries)
        {
            for (var i = 0; i < queries.Length; ++i)
            {
                var query = queries[i];

                if (m_EntityManager.IsQueryValid(query))
                {
                    query._GetImpl()->_DisallowDisposing = 0;
                    query.Dispose();
                }
            }
        }

        /// <summary>
        /// The ECS-related data dependencies of the system.
        /// </summary>
        /// <remarks>
        /// Before <see cref="SystemBase.OnUpdate"/> or <see cref="ISystem.OnUpdate(ref SystemState)"/>, the Dependency property represents the combined job handles of any job that
        /// writes to the same components that the current system reads -- or reads the same components that the current
        /// system writes to.
        ///
        /// The [JobHandle] objects of any jobs scheduled with explicit dependencies are not combined with
        /// the system’s Dependency property. You must set the Dependency property manually to make sure
        /// that later systems receive the correct job dependencies.
        ///
        /// [JobHandle]: https://docs.unity3d.com/ScriptReference/Unity.Jobs.JobHandle.html
        /// </remarks>
        /// <seealso cref="SystemBase.Dependency"/>
        public JobHandle Dependency
        {
            get
            {
                if (NeedToGetDependencyFromSafetyManager)
                {
                    var depMgr = m_DependencyManager;
                    NeedToGetDependencyFromSafetyManager = false;
                    UpdateTransformInputDependencyTypes();
                    if (m_HasTransformJobInputTypes != 0)
                    {
                        m_JobHandle = depMgr->GetDependency(m_TransformJobInputReadTypes.Ptr,
                            m_TransformJobInputReadTypes.Length, m_TransformJobInputWriteTypes.Ptr,
                            m_TransformJobInputWriteTypes.Length, clearReadFencesAfterCombining:false);
                        if (m_JobReadQueryDependencies.Length + m_JobWriteQueryDependencies.Length != 0)
                        {
                            m_JobHandle = JobHandle.CombineDependencies(m_JobHandle, depMgr->GetDependency(
                                m_JobReadQueryDependencies.Ptr, m_JobReadQueryDependencies.Length,
                                m_JobWriteQueryDependencies.Ptr, m_JobWriteQueryDependencies.Length,
                                m_IntersectingQueryMask, clearReadFencesAfterCombining:false));
                        }
                    }
                    else
                    {
                        m_JobHandle = depMgr->GetDependency(m_JobDependencyForReadingSystems.Ptr,
                            m_JobDependencyForReadingSystems.Length, m_JobDependencyForWritingSystems.Ptr,
                            m_JobDependencyForWritingSystems.Length, clearReadFencesAfterCombining:false);
                    }
                }

                return m_JobHandle;
            }
            set
            {
                NeedToGetDependencyFromSafetyManager = false;
                m_JobHandle = value;
            }
        }

        /// <summary>
        /// Completes combined job handles registered with this system. See <see cref="Dependency"/> for
        /// more information.
        /// </summary>
        public void CompleteDependency()
        {
            // Previous frame job
            m_JobHandle.Complete();

            // We need to get more job handles from other systems
            if (NeedToGetDependencyFromSafetyManager)
            {
                NeedToGetDependencyFromSafetyManager = false;
                CompleteDependencyInternal();
            }
        }

        internal void CompleteDependencyInternal()
        {
            UpdateTransformInputDependencyTypes();
            if (m_HasTransformJobInputTypes != 0)
            {
                m_DependencyManager->CompleteDependenciesNoChecks(m_TransformJobInputReadTypes.Ptr,
                    m_TransformJobInputReadTypes.Length, m_TransformJobInputWriteTypes.Ptr,
                    m_TransformJobInputWriteTypes.Length);
                if (m_JobReadQueryDependencies.Length + m_JobWriteQueryDependencies.Length != 0)
                {
                    m_DependencyManager->GetDependency(
                        m_JobReadQueryDependencies.Ptr, m_JobReadQueryDependencies.Length,
                        m_JobWriteQueryDependencies.Ptr, m_JobWriteQueryDependencies.Length,
                        m_IntersectingQueryMask, clearReadFencesAfterCombining:true).Complete();
                }
                return;
            }
            m_DependencyManager->CompleteDependenciesNoChecks(m_JobDependencyForReadingSystems.Ptr,
                m_JobDependencyForReadingSystems.Length, m_JobDependencyForWritingSystems.Ptr,
                m_JobDependencyForWritingSystems.Length);
        }

        // Rebuilds the input dependencies for state.Dependency when the system's reader/writers or
        // the World's query intersection graph has changed.
        //
        // If a system does not read or write TransformRef components, this changes no dependencies
        // within the system, but it may still trigger a rescan for transform query intersections if
        // they have been invalidated.
        //
        // A system that writes transforms, through any of its queries, lookups or type handles,
        // waits on its neighbors' transform set dependencies and the component-wide TransformRef as
        // a writer, which may be more than it needs. For example, a system that writes transforms
        // through query A and only reads them through query B waits as a writer on B's neighbors
        // too, so it also waits for jobs that only read B's neighbors' transforms. A single query
        // and job per system is ideal for dependency detection.
        void UpdateTransformInputDependencyTypes()
        {
            // ========================================================================================================
            // Step 1: return early if nothing would change the lists since the last rebuild.
            //

            // Queries created and structural changes made during OnUpdate can add neighbors, so we need to check for
            // Rescan here.
            TransformQuerySets.Rescan(m_EntityComponentStore);
            QueryIntersectionGraph* graph = &m_EntityComponentStore->m_QueryIntersectionGraph;

            // Check whether either length has changed independently, since upgrading a reader to a writer moves a type
            // between the lists without changing the total length.
            int readTypeCount = m_JobDependencyForReadingSystems.Length;
            int writeTypeCount = m_JobDependencyForWritingSystems.Length;
            if (readTypeCount == m_TransformJobInputCachedReadTypeCount &&
                writeTypeCount == m_TransformJobInputCachedWriteTypeCount &&
                graph->Version == m_TransformJobInputCachedGraphVersion &&
                m_EntityQueries.Length == m_TransformJobInputCachedQueryCount &&
                m_GlobalComponentTypes.Length == m_TransformJobInputCachedGlobalTypeCount &&
                m_TransformTypeHandleFlags == m_TransformJobInputCachedTypeHandleFlags)
                return;

            m_TransformJobInputCachedReadTypeCount = readTypeCount;
            m_TransformJobInputCachedWriteTypeCount = writeTypeCount;
            m_TransformJobInputCachedGraphVersion = graph->Version;
            m_TransformJobInputCachedQueryCount = m_EntityQueries.Length;
            m_TransformJobInputCachedGlobalTypeCount = m_GlobalComponentTypes.Length;
            m_TransformJobInputCachedTypeHandleFlags = m_TransformTypeHandleFlags;
            m_UseTransformSetQuerySafety = 0;

            // ========================================================================================================
            // Step 2: find what the system reaches and writes, from its reader/writer types and TransformTypeHandles.
            //
            var transformRef = TypeManager.GetTypeIndex<TransformRef>();
            ulong systemQueryMask = 0;
            bool reachesTransforms = false;
            bool writesTransforms = false;
            bool reachesEverything = false;

            for (int i = 0; i < m_JobDependencyForReadingSystems.Length; i++)
            {
                var type = m_JobDependencyForReadingSystems[i];
                int bit = TransformQuerySets.GetQueryBit(type);
                if (bit >= 0)
                    systemQueryMask |= 1ul << bit;
                reachesEverything |= type == transformRef;
                reachesTransforms |= bit >= 0 || type == transformRef;
            }

            for (int i = 0; i < m_JobDependencyForWritingSystems.Length; i++)
            {
                var type = m_JobDependencyForWritingSystems[i];
                int bit = TransformQuerySets.GetQueryBit(type);
                if (bit >= 0)
                    systemQueryMask |= 1ul << bit;
                reachesEverything |= type == transformRef;
                writesTransforms |= bit >= 0 || type == transformRef;
            }

            // Skip the query survey on a system with no TransformTypeHandle and no transform query,
            // which doesn't need to know.
            bool allQueriesHaveQueryBits =
                (m_TransformTypeHandleFlags != 0 || systemQueryMask != 0) && AllQueriesHaveQueryBits();

            // A TransformTypeHandle is used on the chunks of whatever query a job runs over. If the system has a query
            // that isn't a transform query, a job over that query could use the handle on any chunk, so nothing bounds
            // which transforms the handle reaches. The system is then treated as reaching every transform, as with a
            // TransformLookup.
            bool typeHandlesReachEverything = m_TransformTypeHandleFlags != 0 && !allQueriesHaveQueryBits;
            if (typeHandlesReachEverything)
            {
                reachesTransforms = true;
                reachesEverything = true;
            }

            // A writable TransformTypeHandle can be used in a job over any of the system's transform queries, including
            // a query that declared TransformRef read-only. So one writable TransformTypeHandle makes the system count
            // as writing transforms. Further down, the TransformSet type of every one of its queries is added as a
            // writer.
            bool typeHandlesWrite = (m_TransformTypeHandleFlags & k_TransformTypeHandleWrites) != 0;
            writesTransforms |= typeHandlesWrite && (typeHandlesReachEverything || systemQueryMask != 0);
            reachesTransforms |= writesTransforms;
            m_HasTransformJobInputTypes = reachesTransforms ? (byte)1 : (byte)0;
            m_JobReadQueryDependencies.Clear();
            m_JobWriteQueryDependencies.Clear();

            if (!reachesTransforms)
                return;

            // ========================================================================================================
            // Step 3: rebuild the query masks and the lists of type indices.
            //

            // Masks: collect the queries that intersect the system's queries (its "neighbors"), or every allocated
            // query bit if it can reach every transform, and store the two members.
            ulong neighborQueryMask = reachesEverything ? graph->Allocated : 0;
            for (ulong bits = systemQueryMask; bits != 0; bits &= bits - 1)
                neighborQueryMask |= graph->Neighbors[math.tzcnt(bits)];

            m_SystemQueryMask = systemQueryMask;
            m_IntersectingQueryMask = neighborQueryMask | systemQueryMask;
            neighborQueryMask &= ~systemQueryMask;

            // Split: sort the system's declared types into the query-scoped lists and the component-wide lists.
            bool usesQueryScopedDependencies = systemQueryMask != 0 && allQueriesHaveQueryBits;
            m_ComponentWideReadDependencies.Clear();
            m_ComponentWideWriteDependencies.Clear();
            SplitQueryTypes(ref m_JobDependencyForReadingSystems, usesQueryScopedDependencies,
                ref m_JobReadQueryDependencies, ref m_ComponentWideReadDependencies);
            SplitQueryTypes(ref m_JobDependencyForWritingSystems, usesQueryScopedDependencies,
                ref m_JobWriteQueryDependencies, ref m_ComponentWideWriteDependencies);

            // Type handle additions: add TransformRef component-wide if the TransformTypeHandles reach everything, and
            // each of the system's queries' TransformSet types as a writer if a TransformTypeHandle writes.
            if (typeHandlesReachEverything)
                AddConditionalGlobalTransformReaderWriter();

            if (typeHandlesWrite)
            {
                for (ulong bits = systemQueryMask; bits != 0; bits &= bits - 1)
                    AddComponentWideDependency(TransformQuerySets.GetTransformSetTypeIndex(math.tzcnt(bits)), writes: true);
            }

            // Query safety: a TransformTypeHandle gets its query's AtomicSafetyHandle only if the system's dependencies
            // are scoped by query and it can't reach every transform.
            m_UseTransformSetQuerySafety = usesQueryScopedDependencies && !reachesEverything ? (byte)1 : (byte)0;

            // Input lists: start them as a copy of the component-wide lists, then add the neighbors' TransformSet
            // types, TransformRef, and the native GameObject pseudocomponent.
            m_TransformJobInputReadTypes.Clear();
            m_TransformJobInputReadTypes.AddRange(
                m_ComponentWideReadDependencies.Ptr, m_ComponentWideReadDependencies.Length);
            m_TransformJobInputWriteTypes.Clear();
            m_TransformJobInputWriteTypes.AddRange(
                m_ComponentWideWriteDependencies.Ptr, m_ComponentWideWriteDependencies.Length);

            bool waitsForNativeGameObjectJobs = (systemQueryMask & graph->GameObjectQueries) != 0;
            AddTransformInputDependencyTypes(neighborQueryMask, writesTransforms, waitsForNativeGameObjectJobs);
        }

        // For tests: whether the system registers its jobs on the type, as a writer or as a reader, through any of
        // its dependency lists.
        internal bool RegistersJobsOn(TypeIndex type, bool asWriter)
        {
            UpdateTransformInputDependencyTypes();
            if (m_HasTransformJobInputTypes == 0)
            {
                var systemReaderWriters = asWriter ? m_JobDependencyForWritingSystems : m_JobDependencyForReadingSystems;
                return systemReaderWriters.IndexOf(type) >= 0;
            }
            var queryDependencies = asWriter ? m_JobWriteQueryDependencies : m_JobReadQueryDependencies;
            var componentWideDependencies = asWriter ? m_ComponentWideWriteDependencies : m_ComponentWideReadDependencies;
            return queryDependencies.IndexOf(type) >= 0 || componentWideDependencies.IndexOf(type) >= 0;
        }

        // Add TransformRef component-wide reader/writers (and the GameObject pseudocomponents), for when the
        // TransformTypeHandles can reach everything. This depends upon all the type handles and queries created by the
        // system.
        void AddConditionalGlobalTransformReaderWriter()
        {
            bool writes = (m_TransformTypeHandleFlags & k_TransformTypeHandleWrites) != 0;
            AddComponentWideDependency(TypeManager.GetTypeIndex<TransformRef>(), writes);
            if ((m_TransformTypeHandleFlags & k_TransformTypeHandleGameObjects) != 0)
            {
                AddComponentWideDependency(TypeManager.GetTypeIndex<EntityJobsOnGameObjectTransforms>(), writes);
                AddComponentWideDependency(TypeManager.GetTypeIndex<NativeJobsOnGameObjectTransforms>(), writes);
            }
        }

        void AddComponentWideDependency(TypeIndex type, bool writes)
        {
            if (writes)
            {
                int readingIndex = m_ComponentWideReadDependencies.IndexOf(type);
                if (readingIndex >= 0)
                    m_ComponentWideReadDependencies.RemoveAtSwapBack(readingIndex);
                if (m_ComponentWideWriteDependencies.IndexOf(type) < 0)
                    m_ComponentWideWriteDependencies.Add(type);
            }
            else if (m_ComponentWideWriteDependencies.IndexOf(type) < 0 &&
                m_ComponentWideReadDependencies.IndexOf(type) < 0)
            {
                m_ComponentWideReadDependencies.Add(type);
            }
        }

        // True when the system has at least one transform query and the only other queries it has are single-type
        // system queries. This assumes those single-type IncludeSystems queries are not used to schedule jobs.
        bool AllQueriesHaveQueryBits()
        {
            int transformQueryCount = 0;
            for (int i = 0; i < m_EntityQueries.Length; i++)
            {
                var queryData = m_EntityQueries[i]._GetImpl()->_QueryData;
                if (queryData->TransformQueryBit != TransformQuerySets.NoQueryBit)
                    transformQueryCount++;
                else if (!IsSingleTypeSystemQuery(queryData))
                    return false;
            }
            return transformQueryCount != 0;
        }

        // A query for only a single type that also has the IncludeSystems flag. These queries are created by
        // RequireForUpdate<T>, GetSingletonEntityQueryInternal and the SystemAPI singleton accessors. Their presence
        // would cause a system that only used scoped queries to fall back to the slow component-wide dependency path.
        // Since they are used for utility and not often used to schedule jobs, we ignore them for the purpose of
        // calculating transform job dependencies.
        static bool IsSingleTypeSystemQuery(EntityQueryData* queryData)
        {
            if (queryData->ArchetypeQueryCount != 1 || queryData->RequiredComponentsCount != 2)
                return false;
            ref var archetypeQuery = ref queryData->ArchetypeQueries[0];
            return (archetypeQuery.Options & EntityQueryOptions.IncludeSystems) != 0 &&
                    archetypeQuery.AllCount == 1 &&
                    archetypeQuery.AnyCount == 0 &&
                    archetypeQuery.NoneCount == 0 &&
                    archetypeQuery.DisabledCount == 0 &&
                    archetypeQuery.AbsentCount == 0 &&
                    archetypeQuery.PresentCount == 0;
        }

        bool IsReachedBySingleTypeSystemQuery(TypeIndex type)
        {
            for (int i = 0; i < m_EntityQueries.Length; i++)
            {
                var queryData = m_EntityQueries[i]._GetImpl()->_QueryData;
                if (queryData->TransformQueryBit == TransformQuerySets.NoQueryBit &&
                    IsSingleTypeSystemQuery(queryData) &&
                    queryData->ArchetypeQueries[0].All[0] == type)
                    return true;
            }
            return false;
        }

        // If we know we're only running a job on this set of transforms (and thus their
        // hierarchies), we also know that it's safe to access hierarchies outside of that set, even
        // if they share the same component types. This splits apart the component-wide dependencies
        // from the ones that are partitioned by hierarchy.
        //
        // queryDependencies are components that can be partitioned by hierarchy.
        // componentWideDependencies are ones where we need the full global component dependency.
        //
        // You can't partition anything used by a Lookup, or System singletons, or the
        // component-wide TransformRef dependency, or the Entity type itself.
        void SplitQueryTypes(ref UnsafeList<TypeIndex> types, bool usesQueryScopedDependencies,
            ref UnsafeList<TypeIndex> queryDependencies, ref UnsafeList<TypeIndex> componentWideDependencies)
        {
            var entityType = TypeManager.GetTypeIndex<Entity>();
            var transformRef = TypeManager.GetTypeIndex<TransformRef>();
            var entityJobsOnGameObjects = TypeManager.GetTypeIndex<EntityJobsOnGameObjectTransforms>();
            var nativeJobsOnGameObjects = TypeManager.GetTypeIndex<NativeJobsOnGameObjectTransforms>();

            for (int i = 0; i < types.Length; i++)
            {
                var type = types[i];
                bool isQueryDependencyType =
                    usesQueryScopedDependencies &&
                    type != entityType &&
                    type != transformRef &&
                    type != entityJobsOnGameObjects &&
                    type != nativeJobsOnGameObjects &&
                    !TransformQuerySets.IsTransformSetType(type) &&
                    m_GlobalComponentTypes.IndexOf(type) < 0 &&
                    !IsReachedBySingleTypeSystemQuery(type);

                if (isQueryDependencyType)
                    queryDependencies.Add(type);
                else
                    componentWideDependencies.Add(type);
            }
        }

        const int k_MaxSafetyHandleReplacements = 64;

        struct QuerySafetyHandleReplacements
        {
            public void* JobData;
            public IntPtr ReflectionData;
            public JobHandle DependsOn;
            public int QueryBit;
            public int Count;
            public AtomicSafetyHandle* From;
            public AtomicSafetyHandle* To;
            // The type whose read-write or read-only handle From[i] is. TypeIndex.Null for a buffer handle, which a
            // job has whether it writes or not.
            public TypeIndex* Types;
            // Bit i set: From[i] is a read-write handle.
            public ulong ReadWrite;
        }

        // Type handles have component-wide AtomicSafetyHandles. In a job over one of this system's queries, this
        // replaces them with the query's, for the types the system registers per query, so that the job debugger only
        // checks the job against jobs on that query. Jobs on the query's neighbors are on other AtomicSafetyHandles, so
        // the job debugger doesn't check the job against those.
        // Instead, this checks that dependsOn includes the dependency manager's fences for each of those types the
        // job has, on the query and its neighbors. Those are the jobs of other systems only: nothing checks the job
        // against this system's jobs on the query's neighbors.
        // Returns false, and the first fence that dependsOn doesn't include, if it finds one.
        internal bool UseQuerySafetyHandles(void* jobData, IntPtr reflectionData, int queryBit, JobHandle dependsOn,
            out SystemDependencySafetyUtility.MissingQueryFence missing)
        {
            missing = default;
            UpdateTransformInputDependencyTypes();
            ulong query = 1ul << queryBit;
            if (m_HasTransformJobInputTypes == 0 || (m_SystemQueryMask & query) == 0)
                return true;

            var from = stackalloc AtomicSafetyHandle[k_MaxSafetyHandleReplacements];
            var to = stackalloc AtomicSafetyHandle[k_MaxSafetyHandleReplacements];
            var types = stackalloc TypeIndex[k_MaxSafetyHandleReplacements];
            var replacements = new QuerySafetyHandleReplacements
            {
                JobData = jobData,
                ReflectionData = reflectionData,
                DependsOn = dependsOn,
                QueryBit = queryBit,
                From = from,
                To = to,
                Types = types,
            };
            for (int i = 0; i < m_JobWriteQueryDependencies.Length; i++)
            {
                if (!AddQuerySafetyHandleReplacements(m_JobWriteQueryDependencies[i], ref replacements, ref missing))
                    return false;
            }
            for (int i = 0; i < m_JobReadQueryDependencies.Length; i++)
            {
                if (!AddQuerySafetyHandleReplacements(m_JobReadQueryDependencies[i], ref replacements, ref missing))
                    return false;
            }
            if (m_UseTransformSetQuerySafety != 0 &&
                !AddQuerySafetyHandleReplacements(TypeManager.GetTypeIndex<TransformRef>(), ref replacements, ref missing))
                return false;
            return ReplaceQuerySafetyHandles(ref replacements, ref missing);
        }

        // Adds the type's read-write, read-only and buffer handles. Replaces what has been added so far first, when
        // the arrays have no room for another type.
        bool AddQuerySafetyHandleReplacements(TypeIndex type, ref QuerySafetyHandleReplacements replacements,
            ref SystemDependencySafetyUtility.MissingQueryFence missing)
        {
            if (replacements.Count + 3 > k_MaxSafetyHandleReplacements && !ReplaceQuerySafetyHandles(ref replacements, ref missing))
                return false;
            ref var safety = ref m_DependencyManager->Safety;
            int queryBit = replacements.QueryBit;
            int count = replacements.Count;
            replacements.ReadWrite |= 1ul << count;
            replacements.Types[count] = type;
            replacements.From[count] = safety.GetSafetyHandle(type, false);
            replacements.To[count++] = safety.GetSafetyHandleForComponentTypeHandle(type, false, queryBit);
            replacements.Types[count] = type;
            replacements.From[count] = safety.GetSafetyHandle(type, true);
            replacements.To[count++] = safety.GetSafetyHandleForComponentTypeHandle(type, true, queryBit);
            if (type.IsBuffer || type.IsTransform)
            {
                replacements.Types[count] = TypeIndex.Null;
                replacements.From[count] = safety.GetBufferSafetyHandle(type);
                replacements.To[count++] = safety.GetBufferHandleForBufferTypeHandle(type, queryBit);
            }
            replacements.Count = count;
            return true;
        }

        // Replaces the handles added so far, and checks the job's dependency against the fences of the types whose
        // handles the job has.
        bool ReplaceQuerySafetyHandles(ref QuerySafetyHandleReplacements replacements,
            ref SystemDependencySafetyUtility.MissingQueryFence missing)
        {
            if (replacements.Count == 0)
                return true;
            ulong found = JobsUtility.ReplaceAtomicSafetyHandles(replacements.ReflectionData, replacements.JobData,
                replacements.From, replacements.To, replacements.Count);
            ulong readWrite = replacements.ReadWrite;
            replacements.Count = 0;
            replacements.ReadWrite = 0;
            if (!JobsUtility.JobDebuggerEnabled)
                return true;

            int queryBit = replacements.QueryBit;
            QueryIntersectionGraph* graph = &m_EntityComponentStore->m_QueryIntersectionGraph;
            ulong queries = (1ul << queryBit) | graph->Neighbors[queryBit];
            bool gameObjects = (graph->GameObjectQueries & (1ul << queryBit)) != 0;
            for (; found != 0; found &= found - 1)
            {
                int i = math.tzcnt(found);
                var type = replacements.Types[i];
                if (type == TypeIndex.Null)
                    continue;
                bool writes = (readWrite & (1ul << i)) != 0;
                if (m_DependencyManager->IncludesQueryFences(type, queries, writes, replacements.DependsOn, out var fence,
                    out int fenceQuery) &&
                    (!type.IsTransform || m_DependencyManager->IncludesTransformQueryFences(queries, gameObjects, writes,
                        replacements.DependsOn, out fence, out fenceQuery)))
                    continue;
                missing.m_Fence = fence;
                missing.m_TypeIndex = type;
                missing.m_JobQuery = queryBit;
                missing.m_FenceQuery = fenceQuery;
                missing.m_JobWrites = writes;
                return false;
            }
            return true;
        }

        internal void AddGlobalReaderWriter(ComponentType componentType)
        {
            if (m_GlobalComponentTypes.IndexOf(componentType.TypeIndex) >= 0)
            {
                AddReaderWriter(componentType);
                return;
            }
            m_GlobalComponentTypes.Add(componentType.TypeIndex);
            // A type the queries already named now waits for writers on every query, which a Dependency read before
            // now left out, so complete them even when the access itself is not new.
            bool newAccess = CalculateReaderWriterDependency.Add(componentType, ref m_JobDependencyForReadingSystems,
                ref m_JobDependencyForWritingSystems);
            CompleteDependencyInternal();
            if (newAccess)
                ExposeJobHandleToNativeTransformsIfUpdating();
        }

        void AddTransformInputDependencyTypes(ulong queries, bool writes, bool waitsForNativeGameObjectJobs)
        {
            ref var list = ref writes ? ref m_TransformJobInputWriteTypes : ref m_TransformJobInputReadTypes;
            for (ulong bits = queries; bits != 0; bits &= bits - 1)
                list.Add(TransformQuerySets.GetTransformSetTypeIndex(math.tzcnt(bits)));
            // The system can have component-wide readonly access to TransformRef while having other
            // jobs that write to a subset of TransformRefs via a transform query. In that case,
            // those jobs must also wait for the readonly component-wide TransformRef dependencies.
            //
            // Likewise, if the system writes via a transform query that can match GameObjects, it
            // needs to wait for any jobs that read or write TransformRefs on GameObjects,
            // registered with the NativeJobsOnGameObjectTransforms pseudocomponent.
            AddInputType(TypeManager.GetTypeIndex<TransformRef>(), writes);
            if (waitsForNativeGameObjectJobs)
                AddInputType(TypeManager.GetTypeIndex<NativeJobsOnGameObjectTransforms>(), writes);
        }

        void AddInputType(TypeIndex type, bool writes)
        {
            if (writes)
            {
                int readingIndex = m_TransformJobInputReadTypes.IndexOf(type);
                if (readingIndex >= 0)
                    m_TransformJobInputReadTypes.RemoveAtSwapBack(readingIndex);
                if (m_TransformJobInputWriteTypes.IndexOf(type) < 0)
                    m_TransformJobInputWriteTypes.Add(type);
            }
            else if (m_TransformJobInputWriteTypes.IndexOf(type) < 0 &&
                m_TransformJobInputReadTypes.IndexOf(type) < 0)
            {
                m_TransformJobInputReadTypes.Add(type);
            }
        }

        internal void BeforeUpdateVersioning()
        {
            m_EntityComponentStore->IncrementGlobalSystemVersion(in m_Handle);

            ref var qs = ref EntityQueries;
            for (int i = 0; i < qs.Length; ++i)
            {
                qs[i].SetChangedFilterRequiredVersion(m_LastSystemVersion);
            }
        }

        internal void AfterUpdateVersioning()
        {
            // Store global system version before incrementing it again
            m_LastSystemVersion = m_EntityComponentStore->GlobalSystemVersion;

            // Passing 'default' to mean that we are no longer within an executing system
            m_EntityComponentStore->IncrementGlobalSystemVersion(default);
        }

        [Conditional("UNITY_ENTITIES_RUNTIME_TOOLING")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void BeforeUpdateResetRunTracker()
        {
        }

        [Conditional("UNITY_ENTITIES_RUNTIME_TOOLING")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void BeforeUpdateRecordTiming()
        {
        }

        [Conditional("UNITY_ENTITIES_RUNTIME_TOOLING")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void AfterUpdateRecordTiming()
        {
        }

        [GenerateTestsForBurstCompatibility(RequiredUnityDefine = "ENABLE_UNITY_COLLECTIONS_CHECKS")]
        internal static void InitSystemIdCell()
        {
            if (s_SystemIdCellPtr.Data == IntPtr.Zero)
            {
                s_SystemIdCellPtr.Data = JobsUtility.GetSystemIdCellPtr();
                SetCurrentSystemIdForJobDebugger(0);
            }
        }

        [GenerateTestsForBurstCompatibility(RequiredUnityDefine = "ENABLE_UNITY_COLLECTIONS_CHECKS")]
        internal static int SetCurrentSystemIdForJobDebugger(int id)
        {
            var ptr = *(int**)s_SystemIdCellPtr.UnsafeDataPointer;
            var old = *ptr;
            *ptr = id;
            return old;
        }


        [ExcludeFromBurstCompatTesting("not present in players")]
        internal static SystemState* GetCurrentSystemFromJobDebugger()
        {
            var ptr = *(int**)s_SystemIdCellPtr.UnsafeDataPointer;
            if (ptr == null)
                return null;
            return World.FindSystemStateForId(*ptr);
        }

        [ExcludeFromBurstCompatTesting("not present in players")]
        internal static int GetCurrentSystemIDFromJobDebugger()
        {
            var ptr = *(int**)s_SystemIdCellPtr.UnsafeDataPointer;
            if (ptr == null)
                return 0;
            return *ptr;
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        void CheckOnUpdate_Query()
        {
            if (Burst.CompilerServices.Hint.Unlikely((m_Flags & (kIsExecutingISystemOnUpdate | kDidWarnIsExecutingISystemOnUpdate)) == kIsExecutingISystemOnUpdate))
            {
                Scripting.LowLevel.Debug.LogWarning($"'{new FixedString512Bytes(m_DebugName)}' creates a query during OnUpdate. Please create queries in OnCreate and store them in the system for use in OnUpdate instead. This is significantly faster.");
                m_Flags |= kDidWarnIsExecutingISystemOnUpdate;
            }
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        void CheckOnUpdate_Handle()
        {
            if (Burst.CompilerServices.Hint.Unlikely((m_Flags & (kIsExecutingISystemOnUpdate | kDidWarnIsExecutingISystemOnUpdate)) == kIsExecutingISystemOnUpdate))
            {
                Scripting.LowLevel.Debug.LogWarning($"'{new FixedString512Bytes(m_DebugName)}' creates a type handle during OnUpdate. Please create the type handle in OnCreate instead and use type `_MyHandle.Update(ref systemState);` in OnUpdate to keep it up to date instead. This is significantly faster.");
                m_Flags |= kDidWarnIsExecutingISystemOnUpdate;
            }
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        void CheckOnUpdate_Lookup()
        {
           if (Burst.CompilerServices.Hint.Unlikely((m_Flags & (kIsExecutingISystemOnUpdate | kDidWarnIsExecutingISystemOnUpdate)) == kIsExecutingISystemOnUpdate))
            {
                Scripting.LowLevel.Debug.LogWarning($"'{new FixedString512Bytes(m_DebugName)}' creates a Lookup object (e.g. ComponentLookup) during OnUpdate. Please create this object in OnCreate instead and use type `_MyLookup.Update(ref systemState);` in OnUpdate to keep it up to date instead. This is significantly faster.");
                m_Flags |= kDidWarnIsExecutingISystemOnUpdate;
            }
        }

        internal void BeforeOnUpdate()
        {
            BeforeUpdateVersioning();

            // Before this system schedules jobs, so native transform access waits for them on every hierarchy they
            // can reach.
            TransformQuerySets.Rescan(m_EntityComponentStore);

            // We need to wait on all previous frame dependencies, otherwise it is possible that we create infinitely long dependency chains
            // without anyone ever waiting on it
            m_JobHandle.Complete();
            NeedToGetDependencyFromSafetyManager = true;
        }

        internal void AfterOnUpdate()
        {
            AfterUpdateVersioning();
            // If m_JobHandle isn't the default we have scheduled some jobs (and they haven't been sync'd),
            // and need to batch them up or register them.
            // This is a big optimization if we only Run methods on main thread...
            if (!m_JobHandle.Equals(default(JobHandle)))
            {
                JobHandle.ScheduleBatchedJobs();
                UpdateTransformInputDependencyTypes();
                // The component-wide lists also hold the TransformTypeHandles' types when the queries don't cover
                // them.
                if (m_HasTransformJobInputTypes != 0)
                {
                    if (m_JobReadQueryDependencies.Length + m_JobWriteQueryDependencies.Length != 0)
                    {
                        m_DependencyManager->AddQueryDependency(
                            m_JobReadQueryDependencies.Ptr, m_JobReadQueryDependencies.Length,
                            m_JobWriteQueryDependencies.Ptr, m_JobWriteQueryDependencies.Length,
                            m_SystemQueryMask, m_JobHandle);
                    }
                    m_JobHandle = m_DependencyManager->AddDependency(m_ComponentWideReadDependencies.Ptr,
                        m_ComponentWideReadDependencies.Length, m_ComponentWideWriteDependencies.Ptr,
                        m_ComponentWideWriteDependencies.Length, m_JobHandle);
                }
                else
                {
                    m_JobHandle = m_DependencyManager->AddDependency(m_JobDependencyForReadingSystems.Ptr,
                        m_JobDependencyForReadingSystems.Length, m_JobDependencyForWritingSystems.Ptr,
                        m_JobDependencyForWritingSystems.Length, m_JobHandle);
                }
            }
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        [GenerateTestsForBurstCompatibility(RequiredUnityDefine = "ENABLE_UNITY_COLLECTIONS_CHECKS", CompileTarget = GenerateTestsForBurstCompatibilityAttribute.BurstCompatibleCompileTarget.Editor)]
        internal void LogSafetyErrors()
        {
            if (!JobsUtility.JobDebuggerEnabled)
                return;

            var depMgr = m_DependencyManager;
            if (SystemDependencySafetyUtility.FindSystemSchedulingErrors(m_SystemID, ref m_JobDependencyForReadingSystems, ref m_JobDependencyForWritingSystems, depMgr, out var details))
            {
                bool logged = false;
                LogSafetyDetails(details, ref logged);

                if (!logged)
                {
                    Debug.LogError("A system dependency error was detected but could not be logged accurately from Burst. Disable Burst compilation to see full error message.");
                }
            }
        }

        [BurstDiscard]
        private static void LogSafetyDetails(in SystemDependencySafetyUtility.SafetyErrorDetails details, ref bool logged)
        {
            Debug.LogError(details.FormatToString());
            logged = true;
        }


        /// <summary>
        /// Reports whether this system satisfies the criteria to update. This function is used
        /// internally to determine whether the system's OnUpdate function can be skipped.
        /// </summary>
        /// <remarks>
        /// <p>
        /// By default, systems will invoke OnUpdate every frame.
        /// </p>
        /// <p>
        /// If a system calls <see cref="RequireForUpdate{T}"/> or <see cref="RequireForUpdate(EntityQuery)"/>
        /// in OnCreate, it will only update if all of its required components exist and
        /// required queries match existing chunks. This check uses [IsEmptyIgnoreFilter], so the queries may
        /// still be empty if they use filters or [Enableable Components].
        /// </p>
        /// <p>
        /// If a system has the <see cref="RequireMatchingQueriesForUpdateAttribute"/> it will
        /// update if any EntityQuery it uses match existing chunks. This check also uses [IsEmptyIgnoreFilter],
        /// so all queries may still be empty if they use filters or [Enableable Components].
        /// </p>
        /// <p>
        /// Note: Other factors might prevent a system from updating, even if this method returns
        /// true. For example, a system will not be updated if its [Enabled] property is false.
        /// </p>
        ///
        /// [IsEmptyIgnoreFilter]: xref:Unity.Entities.EntityQuery.IsEmptyIgnoreFilter
        /// [Enableable Components]: xref:Unity.Entities.IEnableableComponent
        /// [Enabled]: xref:Unity.Entities.SystemState.Enabled
        /// </remarks>
        /// <returns>True if the system should be updated, or false if not.</returns>
        public bool ShouldRunSystem()
        {
            // If RequireForUpdate(...) was called, all those must match
            ref var required = ref RequiredEntityQueries;
            if (required.Length > 0)
            {
                for (int i = 0; i != required.Length; i++)
                {
                    EntityQuery query = required[i];
                    if (query.IsEmptyIgnoreFilter)
                        return false;
                }

                return true;
            }

            // If system has RequireMatchingQueriesForUpdate attribute, require at least one matching query
            if (RequireMatchingQueriesForUpdate)
            {
                // If all the queriesDesc are empty, skip it.
                // (There’s no way to know what the key value is without other markup)
                ref var eqs = ref EntityQueries;
                var length = EntityQueries.Length;
                for (int i = 0; i != length; i++)
                {
                    EntityQuery query = eqs[i];
                    if (!query.IsEmptyIgnoreFilter)
                        return true;
                }

                return false;
            }

            // Always update by default
            return true;
        }

        internal EntityQuery GetEntityQueryInternal(ComponentType* componentTypes, int count)
        {
            using var builder = new EntityQueryBuilder(Allocator.Temp, componentTypes, count);
            EntityQuery newQuery = GetEntityQueryInternal(builder);

            return newQuery;
        }

        internal void AddReaderWriter(ComponentType componentType)
        {
            if (CalculateReaderWriterDependency.Add(componentType, ref m_JobDependencyForReadingSystems, ref m_JobDependencyForWritingSystems))
            {
                CompleteDependencyInternal();
                ExposeJobHandleToNativeTransformsIfUpdating();
            }
        }

        internal void AddReaderWriters(EntityQuery query)
        {
            bool newTypes = query.AddReaderWritersToLists(ref m_JobDependencyForReadingSystems, ref m_JobDependencyForWritingSystems);
            // A query without a query bit adds no types if the system already has them, but it can turn the system's
            // per-query types component-wide and its TransformTypeHandles global, which a Dependency read before now
            // left out.
            var queryData = query._GetImpl()->_QueryData;
            bool widensTransformReach = queryData->TransformQueryBit == TransformQuerySets.NoQueryBit &&
                !IsSingleTypeSystemQuery(queryData) && CanReachTransforms();
            if (newTypes || widensTransformReach)
            {
                CompleteDependencyInternal();
                ExposeJobHandleToNativeTransformsIfUpdating();
            }
        }

        internal bool CanReachTransforms()
        {
            // Every way of accessing transforms registers TransformRef or a TransformSet dependency.
            UpdateTransformInputDependencyTypes();
            return m_HasTransformJobInputTypes != 0;
        }

        // Native transform code waits for the updating system's jobs only once the system can reach transforms, which can
        // first happen during its update.
        void ExposeJobHandleToNativeTransformsIfUpdating()
        {
            if (m_WorldUnmanaged.ExecutingSystem == m_Handle && CanReachTransforms())
                m_DependencyManager->SetRunningTransformSystemJobHandle((JobHandle*)UnsafeUtility.AddressOf(ref m_JobHandle));
        }

        // Entities jobs that can reach GameObject transforms register under EntityJobsOnGameObjectTransforms and also wait for
        // native transform jobs, which register under NativeJobsOnGameObjectTransforms.
        void AddGameObjectTransformKeys(bool isReadOnly)
        {
            var entityJobsOnGameObjectTransforms = TypeManager.GetTypeIndex<EntityJobsOnGameObjectTransforms>();
            var nativeJobsOnGameObjectTransforms = TypeManager.GetTypeIndex<NativeJobsOnGameObjectTransforms>();
            bool added;
            if (isReadOnly)
            {
                added = CalculateReaderWriterDependency.AddReaderTypeIndex(entityJobsOnGameObjectTransforms, ref m_JobDependencyForReadingSystems, ref m_JobDependencyForWritingSystems);
                added |= CalculateReaderWriterDependency.AddReaderTypeIndex(nativeJobsOnGameObjectTransforms, ref m_JobDependencyForReadingSystems, ref m_JobDependencyForWritingSystems);
            }
            else
            {
                added = CalculateReaderWriterDependency.AddWriterTypeIndex(entityJobsOnGameObjectTransforms, ref m_JobDependencyForReadingSystems, ref m_JobDependencyForWritingSystems);
                added |= CalculateReaderWriterDependency.AddWriterTypeIndex(nativeJobsOnGameObjectTransforms, ref m_JobDependencyForReadingSystems, ref m_JobDependencyForWritingSystems);
            }
            if (added)
                CompleteDependencyInternal();
        }

        // Records that the system got a TransformTypeHandle: whether it reads or writes transforms, and whether it can
        // reach GameObject transforms.
        internal void AddTransformTypeHandleReaderWriter(bool isReadOnly, bool excludeGameObjects)
        {
            byte flags = m_TransformTypeHandleFlags;
            flags |= isReadOnly ? k_TransformTypeHandleReads : k_TransformTypeHandleWrites;
            if (!excludeGameObjects)
                flags |= k_TransformTypeHandleGameObjects;
            if (flags == m_TransformTypeHandleFlags)
                return;
            m_TransformTypeHandleFlags = flags;
            CompleteDependencyInternal();
            ExposeJobHandleToNativeTransformsIfUpdating();
        }

        // Registers the system's access to TransformRef, and to the transforms of GameObject entities unless excludeGameObjects.
        internal void AddGlobalTransformReaderWriter(bool isReadOnly, bool excludeGameObjects)
        {
            AddReaderWriter(isReadOnly ? ComponentType.ReadOnly<TransformRef>() : ComponentType.ReadWrite<TransformRef>());
            if (!excludeGameObjects)
                AddGameObjectTransformKeys(isReadOnly);
        }

        private void AfterQueryCreated(EntityQuery query)
        {
            query.SetChangedFilterRequiredVersion(m_LastSystemVersion);
            query._GetImpl()->_DisallowDisposing = 1;

            EntityQueries.Add(query);
        }

        internal EntityQuery GetSingletonEntityQueryInternal(ComponentType type)
        {
            ref var handles = ref EntityQueries;

            for (var i = 0; i != handles.Length; i++)
            {
                var query = handles[i];
                var queryData = query._GetImpl()->_QueryData;

                // EntityQueries are constructed including the Entity ID
                if (2 != queryData->RequiredComponentsCount)
                    continue;

                if (queryData->RequiredComponents[1] != type)
                    continue;

                return query;
            }

            using (var builder = new EntityQueryBuilder(Allocator.Temp, &type, 1)
                .WithOptions(EntityQueryOptions.IncludeSystems))
            {
                var newQuery = EntityManager.CreateEntityQueryUnowned(builder);
                AfterQueryCreated(newQuery);
                AddReaderWriters(newQuery);

                return newQuery;
            }
        }

        [ExcludeFromBurstCompatTesting("Takes managed array")]
        internal EntityQuery GetEntityQueryInternal(EntityQueryDesc[] desc)
        {
            var builder = new EntityQueryBuilder(Allocator.Temp);
            EntityQueryManager.ConvertToEntityQueryBuilder(ref builder, desc);
            EntityQuery result = GetEntityQueryInternal(builder);
            builder.Dispose();
            return result;
        }

        internal EntityQuery GetEntityQueryInternal(EntityQueryBuilder desc)
        {
            desc.FinalizeQueryInternal();
            ref var handles = ref EntityQueries;

            // TODO: https://jira.unity3d.com/browse/DOTS-6524 CompareQuery sorts each component array in the builder
            // every time it's called. That sort could be moved outside this loop, or into
            // EntityQueryBuilder.FinalizeQuery(), to avoid doing it every time.
            for (var i = 0; i != handles.Length; i++)
            {
                var query = handles[i];

                if (query.CompareQuery(desc))
                {
                    return query;
                }
            }

            var newQuery = EntityManager.CreateEntityQueryUnowned(desc);

            // After AfterQueryCreated, so that the completion in AddReaderWriters sees the new query.
            AfterQueryCreated(newQuery);
            AddReaderWriters(newQuery);

            return newQuery;
        }

        [GenerateTestsForBurstCompatibility(GenericTypeArguments = new[] { typeof(BurstCompatibleBufferElement) })]
        internal DynamicBuffer<T> GetBuffer<T>(Entity entity, bool isReadOnly = false)
            where T : unmanaged, IBufferElementData
        {
            AddGlobalReaderWriter(isReadOnly ? ComponentType.ReadOnly<T>() : ComponentType.ReadWrite<T>());
            return EntityManager.GetBuffer<T>(entity, isReadOnly);
        }

        /// <summary>
        /// Gets the cached query for the specified component types, if one exists; otherwise, creates a new query
        /// instance and caches it.
        /// </summary>
        /// <param name="componentTypes">An array or comma-separated list of component types.</param>
        /// <returns>The new or cached query.</returns>
        [ExcludeFromBurstCompatTesting("Takes managed array")]
        public EntityQuery GetEntityQuery(params ComponentType[] componentTypes)
        {
            CheckOnUpdate_Query();
            fixed (ComponentType* types = componentTypes)
            {
                return GetEntityQueryInternal(types, componentTypes.Length);
            }
        }

        /// <summary>
        /// Gets the cached query for the specified component type, if one exists; otherwise, creates a new query
        /// instance and caches it.
        /// </summary>
        /// <param name="componentType">The type of component to query.</param>
        /// <returns>The new or cached query.</returns>
        public EntityQuery GetEntityQuery(ComponentType componentType)
        {
            CheckOnUpdate_Query();
            return GetEntityQueryInternal(&componentType, 1);
        }

        /// <summary>
        /// Gets the cached query for the specified component types, if one exists; otherwise, creates a new query
        /// instance and caches it.
        /// </summary>
        /// <param name="componentTypes">An array of component types.</param>
        /// <returns>The new or cached query.</returns>
        public EntityQuery GetEntityQuery(NativeArray<ComponentType> componentTypes)
        {
            CheckOnUpdate_Query();
            return GetEntityQueryInternal((ComponentType*)componentTypes.GetUnsafeReadOnlyPtr(), componentTypes.Length);
        }

        /// <summary>
        /// Combines an array of query description objects into a single query.
        /// </summary>
        /// <remarks>This function looks for a cached query matching the combined query descriptions, and returns it
        /// if one exists; otherwise, the function creates a new query instance and caches it.</remarks>
        /// <returns>The new or cached query.</returns>
        /// <param name="queryDesc">An array of query description objects to be combined to define the query.</param>
        [ExcludeFromBurstCompatTesting("Takes managed array")]
        public EntityQuery GetEntityQuery(params EntityQueryDesc[] queryDesc)
        {
            CheckOnUpdate_Query();
            return GetEntityQueryInternal(queryDesc);
        }

        /// <summary>
        /// Create an entity query from a query description builder.
        /// </summary>
        /// <remarks>This function looks for a cached query matching the combined query descriptions, and returns it
        /// if one exists; otherwise, the function creates a new query instance and caches it.</remarks>
        /// <returns>The new or cached query.</returns>
        /// <param name="builder">The description builder</param>
        public EntityQuery GetEntityQuery(in EntityQueryBuilder builder)
        {
            CheckOnUpdate_Query();
            return GetEntityQueryInternal(builder);
        }

        /// <summary>
        /// Manually gets the run-time type information required to access an array of component data in a chunk.
        /// </summary>
        /// <remarks>Remember to call <see cref="ComponentTypeHandle{T}.Update(ref SystemState)"/>. </remarks>
        /// <param name="isReadOnly">Whether the component data is only read, not written. Access components as
        /// read-only whenever possible.</param>
        /// <typeparam name="T">A struct that implements <see cref="IComponentData"/>.</typeparam>
        /// <returns>An object representing the type information required to safely access component data stored in a
        /// chunk.</returns>
        /// <remarks>Pass an <see cref="ComponentTypeHandle{T}"/> instance to a job that has access to chunk data,
        /// such as an <see cref="IJobChunk"/> job, to access that type of component inside the job.</remarks>
        /// <remarks> Prefer using <see cref="SystemAPI.GetComponentTypeHandle{T}"/> in <see cref="SystemAPI"/> as it will cache in OnCreate for you
        /// and call .Update(ref SystemState) at the call-site.</remarks>
        [GenerateTestsForBurstCompatibility(GenericTypeArguments = new[] { typeof(BurstCompatibleComponentData) })]
        public ComponentTypeHandle<T> GetComponentTypeHandle<T>(bool isReadOnly = false) where T : unmanaged, IComponentData
        {
            CheckOnUpdate_Handle();
            AddReaderWriter(isReadOnly ? ComponentType.ReadOnly<T>() : ComponentType.ReadWrite<T>());
            return EntityManager.GetComponentTypeHandle<T>(isReadOnly);
        }

        /// <summary>
        /// Manually gets the run-time type information required to access an array of component data in a chunk.
        /// </summary>
        /// <remarks>Remember to call <see cref="DynamicComponentTypeHandle.Update(ref SystemState)"/>.</remarks>
        /// <param name="componentType">Type of the component</param>
        /// <returns>An object representing the type information required to safely access component data stored in a
        /// chunk.</returns>
        /// <remarks>Pass an DynamicComponentTypeHandle instance to a job that has access to chunk data, such as an
        /// <see cref="IJobChunk"/> job, to access that type of component inside the job.</remarks>
        public DynamicComponentTypeHandle GetDynamicComponentTypeHandle(ComponentType componentType)
        {
            // NOTE: The primary use case of GetDynamicComponentTypeHandle is to get dynamic data access.
            //       in some cases for example in Netcode, this has to be done in OnUpdate. Hence we enable CheckOnUpdate_Handle warnings in this case.
            // CheckOnUpdate_Handle();

            AddReaderWriter(componentType);
            if (componentType.TypeIndex == TypeManager.GetTypeIndex<TransformRef>())
                AddGameObjectTransformKeys(componentType.AccessModeType == ComponentType.AccessMode.ReadOnly);
            return EntityManager.GetDynamicComponentTypeHandle(componentType);
        }

        /// <summary>
        /// Manually gets the run-time type information required to access an array of buffer components in a chunk.
        /// </summary>
        /// <remarks>Remember to call <see cref="BufferTypeHandle{T}.Update(ref SystemState)"/>.</remarks>
        /// <param name="isReadOnly">Whether the data is only read, not written. Access data as
        /// read-only whenever possible.</param>
        /// <typeparam name="T">A struct that implements <see cref="IBufferElementData"/>.</typeparam>
        /// <returns>An object representing the type information required to safely access buffer components stored in a
        /// chunk.</returns>
        /// <remarks>Pass a BufferTypeHandle instance to a job that has access to chunk data, such as an
        /// <see cref="IJobChunk"/> job, to access that type of buffer component inside the job.</remarks>
        /// <remarks> Prefer using <see cref="SystemAPI.GetBufferTypeHandle{T}"/> in <see cref="SystemAPI"/> as it will cache in OnCreate for you
        /// and call .Update(ref SystemState) at the call-site.</remarks>
        [GenerateTestsForBurstCompatibility(GenericTypeArguments = new[] { typeof(BurstCompatibleBufferElement) })]
        public BufferTypeHandle<T> GetBufferTypeHandle<T>(bool isReadOnly = false)
            where T : unmanaged, IBufferElementData
        {
            CheckOnUpdate_Handle();
            AddReaderWriter(isReadOnly ? ComponentType.ReadOnly<T>() : ComponentType.ReadWrite<T>());
            return EntityManager.GetBufferTypeHandle<T>(isReadOnly);
        }

        /// <summary>
        /// Manually gets the run-time type information required to access transforms in a chunk.
        /// </summary>
        /// <remarks>Remember to call <see cref="TransformTypeHandle.Update(ref SystemState)"/>.</remarks>
        /// <param name="isReadOnly">True for read-only access, or false for read/write access.</param>
        /// <returns>An object representing the type information required to safely access transforms stored in a
        /// chunk.</returns>
        /// <remarks>Pass an TransformTypeHandle instance to a job that has access to chunk data, such as an
        /// <see cref="IJobChunk"/> job, to access transforms inside the job.</remarks>
        [GenerateTestsForBurstCompatibility]
        public TransformTypeHandle GetTransformTypeHandle(bool isReadOnly = false)
        {
            return GetTransformTypeHandle(isReadOnly, excludeGameObjects: false);
        }

        /// <summary>
        /// Manually gets the run-time type information required to access transforms in a chunk, optionally excluding
        /// the transforms of GameObject entities.
        /// </summary>
        /// <remarks>Remember to call <see cref="TransformTypeHandle.Update(ref SystemState)"/>.</remarks>
        /// <param name="isReadOnly">True for read-only access, or false for read/write access.</param>
        /// <param name="excludeGameObjects">Whether the type handle cannot access the chunks of GameObject entities.</param>
        /// <returns>An object representing the type information required to safely access transforms stored in a
        /// chunk.</returns>
        [GenerateTestsForBurstCompatibility]
        public TransformTypeHandle GetTransformTypeHandle(bool isReadOnly, bool excludeGameObjects)
        {
            AddTransformTypeHandleReaderWriter(isReadOnly, excludeGameObjects);
            return EntityManager.GetTransformTypeHandle(isReadOnly, excludeGameObjects);
        }

        /// <summary>
        /// Gets the TransformRef of an entity.
        /// </summary>
        /// <param name="entity">The entity.</param>
        /// <param name="isReadOnly">True for read-only access, or false for read/write access.</param>
        /// <remarks>
        /// Using this method registers a read-only or read/write dependency for the system on TransformRef,
        /// based on the value passed to <paramref name="isReadOnly"/>. For a GameObject entity, the system's jobs
        /// also wait for, and are waited for by, native code that accesses GameObject transforms.
        /// </remarks>
        /// <returns>The TransformRef to the entity.</returns>
        [GenerateTestsForBurstCompatibility]
        public TransformRef GetTransformRef(Entity entity, bool isReadOnly)
        {
            AddReaderWriter(isReadOnly ? ComponentType.ReadOnly<TransformRef>() : ComponentType.ReadWrite<TransformRef>());
            var transformRef = EntityManager.GetTransformRef(entity, isReadOnly);

            if (m_EntityComponentStore->GetArchetype(entity)->HasGameObjectEntities)
                AddGameObjectTransformKeys(isReadOnly);
            return transformRef;
        }

        /// <summary>
        /// Manually gets the run-time type information required to access a shared component data in a chunk.
        /// </summary>
        /// <remarks>Remember to call <see cref="SharedComponentTypeHandle{T}.Update(ref SystemState)"/>.</remarks>
        /// <typeparam name="T">A struct that implements <see cref="ISharedComponentData"/>.</typeparam>
        /// <returns>An object representing the type information required to safely access shared component data stored in a
        /// chunk.</returns>
        /// <remarks> Prefer using <see cref="SystemAPI.GetSharedComponentTypeHandle{T}"/> in <see cref="SystemAPI"/> as it will cache in OnCreate for you
        /// and call .Update(ref SystemState) at the call-site.</remarks>
        // NOTE: dual-use method — see ComponentSystemBase.GetSharedComponentTypeHandle for the
        // reason this is not marked [Obsolete] in step 1.
        [GenerateTestsForBurstCompatibility(GenericTypeArguments = new[] { typeof(BurstCompatibleSharedComponentData) })]
        public SharedComponentTypeHandle<T> GetSharedComponentTypeHandle<T>()
            where T : struct, ISharedComponentData
        {
            CheckOnUpdate_Handle();
            return EntityManager.GetSharedComponentTypeHandle<T>();
        }

        /// <summary>
        /// Manually gets the run-time type information required to access a shared component data in a chunk.
        /// </summary>
        /// <remarks>Remember to call <see cref="DynamicSharedComponentTypeHandle.Update(ref SystemState)"/>.</remarks>
        /// <param name="componentType">The component type to get access to.</param>
        /// <returns>An object representing the type information required to safely access shared component data stored in a
        /// chunk.</returns>
        public DynamicSharedComponentTypeHandle GetDynamicSharedComponentTypeHandle(ComponentType componentType)
        {
            // NOTE: The primary use case of GetDynamicSharedComponentTypeHandle is to get dynamic data access.
            //       in some cases for example in Netcode, this has to be done in OnUpdate. Hence we enable CheckOnUpdate_Handle warnings in this case.
            // CheckOnUpdate_Handle();

            return EntityManager.GetDynamicSharedComponentTypeHandle(componentType);
        }

        /// <summary>
        /// Manually gets the runtime type information required to access the array of <see cref="Entity"/> objects in a chunk.
        /// </summary>
        /// <remarks>To make sure the entity type handle is up to date, call  <see cref="EntityTypeHandle.Update(ref SystemState)"/> before you use this method.
        /// It's best practice to use <see cref="SystemAPI.GetEntityTypeHandle"/> instead of this method because `SystemAPI.GetEntityTypeHandle` caches in OnCreate for you
        /// and calls Update(ref SystemState) at the call-site.</remarks>
        /// <returns>An object that represents the type information required to safely access Entity instances stored in a
        /// chunk.</returns>
        public EntityTypeHandle GetEntityTypeHandle()
        {
            CheckOnUpdate_Handle();
            return EntityManager.GetEntityTypeHandle();
        }

        /// <summary>
        /// Manually gets a dictionary-like container containing all components of type T, keyed by Entity.
        /// </summary>
        /// <remarks>Remember to call <see cref="ComponentLookup{T}.Update(ref SystemState)"/>. </remarks>
        /// <param name="isReadOnly">Whether the data is only read, not written. Access data as
        /// read-only whenever possible.</param>
        /// <typeparam name="T">A struct that implements <see cref="IComponentData"/>.</typeparam>
        /// <returns>All component data of type T.</returns>
        /// <remarks> Prefer using <see cref="SystemAPI.GetComponentLookup{T}"/> as it will cache in OnCreate for you
        /// and call .Update(ref state) at the call-site.</remarks>
        [GenerateTestsForBurstCompatibility(GenericTypeArguments = new[] { typeof(BurstCompatibleComponentData) })]
        public ComponentLookup<T> GetComponentLookup<T>(bool isReadOnly = false)
            where T : unmanaged, IComponentData
        {
            CheckOnUpdate_Lookup();
            AddGlobalReaderWriter(isReadOnly ? ComponentType.ReadOnly<T>() : ComponentType.ReadWrite<T>());
            return EntityManager.GetComponentLookup<T>(isReadOnly);
        }
        /// <summary> Obsolete. Use <see cref="GetComponentLookup{T}"/> instead.</summary>
        /// <param name="isReadOnly">Whether the data is only read, not written. Access data as
        /// read-only whenever possible.</param>
        /// <typeparam name="T">A struct that implements <see cref="IComponentData"/>.</typeparam>
        /// <returns>All component data of type T.</returns>
        [GenerateTestsForBurstCompatibility(GenericTypeArguments = new[] { typeof(BurstCompatibleComponentData) })]
        [Obsolete("This method has been renamed to GetComponentLookup<T>(). (RemovedAFter Entities 1.0) (UnityUpgradable) -> GetComponentLookup<T>(*)", false)]
        public ComponentLookup<T> GetComponentDataFromEntity<T>(bool isReadOnly = false)
            where T : unmanaged, IComponentData
        {
            return GetComponentLookup<T>(isReadOnly);
        }

        /// <summary>
        /// Manually gets a BufferLookup&lt;T&gt; object that can access a <seealso cref="DynamicBuffer{T}"/>.
        /// </summary>
        /// <remarks>Remember to call <see cref="BufferLookup{T}.Update(ref SystemState)"/>. </remarks>
        /// <remarks>Assign the returned object to a field of your Job struct so that you can access the
        /// contents of the buffer in a Job.</remarks>
        /// <param name="isReadOnly">Whether the buffer data is only read or is also written. Access data in
        /// a read-only fashion whenever possible.</param>
        /// <typeparam name="T">The type of <see cref="IBufferElementData"/> stored in the buffer.</typeparam>
        /// <returns>An array-like object that provides access to buffers, indexed by <see cref="Entity"/>.</returns>
        /// <seealso cref="ComponentLookup{T}"/>
        /// <remarks> Prefer using <see cref="SystemAPI.GetBufferLookup{T}"/> as it will cache in OnCreate for you
        /// and call .Update(ref state) at the call-site.</remarks>
        [GenerateTestsForBurstCompatibility(GenericTypeArguments = new[] { typeof(BurstCompatibleBufferElement) })]
        public BufferLookup<T> GetBufferLookup<T>(bool isReadOnly = false) where T : unmanaged, IBufferElementData
        {
            CheckOnUpdate_Lookup();
            AddGlobalReaderWriter(isReadOnly ? ComponentType.ReadOnly<T>() : ComponentType.ReadWrite<T>());
            return EntityManager.GetBufferLookup<T>(isReadOnly);
        }
        /// <summary> Obsolete. Use <see cref="GetBufferLookup{T}"/> instead.</summary>
        /// <param name="isReadOnly">Whether the buffer data is only read or is also written. Access data in
        /// a read-only fashion whenever possible.</param>
        /// <typeparam name="T">The type of <see cref="IBufferElementData"/> stored in the buffer.</typeparam>
        /// <returns>An array-like object that provides access to buffers, indexed by <see cref="Entity"/>.</returns>
        /// <seealso cref="ComponentLookup{T}"/>
        [GenerateTestsForBurstCompatibility(GenericTypeArguments = new[] { typeof(BurstCompatibleBufferElement) })]
        [Obsolete("This method has been renamed to GetBufferLookup<T>(). (RemovedAFter Entities 1.0) (UnityUpgradable) -> GetBufferLookup<T>(*)", false)]
        public BufferLookup<T> GetBufferFromEntity<T>(bool isReadOnly = false) where T : unmanaged, IBufferElementData
        {
            return GetBufferLookup<T>(isReadOnly);
        }

        /// <summary>
        /// Manually gets a dictionary-like container containing information about how entities are stored.
        /// </summary>
        /// <remarks>Remember to call <see cref="EntityStorageInfoLookup.Update(ref SystemState)"/>. </remarks>
        /// <returns>A EntityStorageInfoLookup object.</returns>
        /// <seealso cref="EntityStorageInfoLookup"/>
        /// <remarks> Prefer using <see cref="SystemAPI.GetEntityStorageInfoLookup"/> as it will cache in OnCreate for you
        /// and call .Update(ref state) at the call-site.</remarks>
        [GenerateTestsForBurstCompatibility]
        public EntityStorageInfoLookup GetEntityStorageInfoLookup()
        {
            return EntityManager.GetEntityStorageInfoLookup();
        }

        /// <summary>
        /// Manually gets a <see cref="TransformLookup"/> object that can access a <see cref="TransformRef"/>.
        /// </summary>
        /// <remarks>Remember to call <see cref="TransformLookup.Update(ref SystemState)"/>. </remarks>
        /// <remarks>Assign the returned object to a field of your Job struct so that you can access the
        /// contents of the transform in a Job. The lookup can access GameObject entities.</remarks>
        /// <param name="isReadOnly">Whether the transform data is only read or is also written. Access data in
        /// a read-only fashion whenever possible.</param>
        /// <returns>An array-like object that provides access to transform data, indexed by <see cref="Entity"/>.</returns>
        /// <seealso cref="ComponentLookup{T}"/>
        public TransformLookup GetTransformLookup(bool isReadOnly = false)
        {
            return GetTransformLookup(isReadOnly, excludeGameObjects: false);
        }

        /// <summary>
        /// Manually gets a <see cref="TransformLookup"/> object that can access a <see cref="TransformRef"/>,
        /// optionally excluding the transforms of GameObject entities.
        /// </summary>
        /// <remarks>Remember to call <see cref="TransformLookup.Update(ref SystemState)"/>. </remarks>
        /// <param name="isReadOnly">Whether the transform data is only read or is also written.</param>
        /// <param name="excludeGameObjects">Whether the lookup cannot access GameObject entities. Jobs using an excluding lookup
        /// do not wait for, and are not waited for by, native code that accesses GameObject transforms.</param>
        /// <returns>An array-like object that provides access to transform data, indexed by <see cref="Entity"/>.</returns>
        public TransformLookup GetTransformLookup(bool isReadOnly, bool excludeGameObjects)
        {
            AddGlobalTransformReaderWriter(isReadOnly, excludeGameObjects);
            return EntityManager.GetTransformLookup(isReadOnly, excludeGameObjects);
        }

        ///<summary> Obsolete. Use <see cref="GetEntityStorageInfoLookup"/> instead.</summary>
        /// <returns>A EntityStorageInfoLookup object.</returns>
        [GenerateTestsForBurstCompatibility]
        [Obsolete("This method has been renamed to GetEntityStorageInfoLookup(). (RemovedAFter Entities 1.0) (UnityUpgradable) -> GetEntityStorageInfoLookup(*)", false)]
        public EntityStorageInfoLookup GetStorageInfoFromEntity()
        {
            return EntityManager.GetEntityStorageInfoLookup();
        }

        /// <summary>
        /// Adds a query that must return entities for the system to run. You can add multiple required queries to a
        /// system; all of them must match at least one entity for the system to run.
        /// </summary>
        /// <param name="query">A query that must match entities this frame in order for this system to run.</param>
        /// <remarks>Any queries added through RequireForUpdate override all other queries cached by this system.
        /// In other words, if any required query does not find matching entities, the update is skipped even
        /// if another query created for the system (either explicitly or implicitly) does match entities and
        /// vice versa.
        ///
        /// Note that for components that implement <see cref="T:Unity.Entities.IEnableableComponent"/>
        /// this method ignores whether the component is enabled or not, it only checks whether it exists.
        /// It also ignores any other filters placed </remarks>
        /// <seealso cref="ShouldRunSystem"/>
        /// <seealso cref="RequireForUpdate{T}"/>
        /// <seealso cref="T:Unity.Entities.RequireMatchingQueriesForUpdateAttribute"/>
        public void RequireForUpdate(EntityQuery query)
        {
            CheckOnUpdate_Query();

            if (!RequiredEntityQueries.Contains(query))
                RequiredEntityQueries.Add(query);
        }

        /// <summary>
        /// Require that a specific component exist for this system to run.
        /// Also includes any components added to a system.
        /// See <see cref="Unity.Entities.SystemHandle"/> for more info on that.
        /// </summary>
        /// <typeparam name="T">The <see cref="IComponentData"/> subtype of the component.</typeparam>
        /// <remarks>Any queries added through RequireForUpdate override all other queries cached by this system.
        /// In other words, if any required query does not find matching entities, the update is skipped even
        /// if another query created for the system (either explicitly or implicitly) does match entities and
        /// vice versa.
        ///
        /// Note that for components that implement <see cref="T:Unity.Entities.IEnableableComponent"/>
        /// this method ignores whether the component is enabled or not, it only checks whether it exists.</remarks>
        /// <seealso cref="ShouldRunSystem"/>
        /// <seealso cref="RequireForUpdate(Unity.Entities.EntityQuery)"/>
        /// <seealso cref="T:Unity.Entities.RequireMatchingQueriesForUpdateAttribute"/>
        ///
        [ExcludeFromBurstCompatTesting("Eventually accesses managed World")]
        public void RequireForUpdate<T>()
        {
            var type = ComponentType.ReadOnly<T>();
            using var builder = new EntityQueryBuilder(Allocator.Temp, &type, 1).WithOptions(EntityQueryOptions.IncludeSystems);
            RequireForUpdate(GetEntityQueryInternal(builder));
        }

        /// <summary>
        /// Provide a set of queries, one of which must match entities for the system to run.
        /// </summary>
        /// <param name="queries">A set of queries, one of which must match entities this frame in order for
        /// this system to run.</param>
        /// <remarks>
        /// This method can only be called from a system's OnCreate method.
        ///
        /// You can call this method multiple times from the same system to add multiple sets of required
        /// queries. Each set must have at least one query that matches an entity for the system to run.
        ///
        /// Any queries added through RequireAnyForUpdate and [RequireForUpdate] override all other queries
        /// created by this system for the purposes of deciding whether to update. In other words, if any set
        /// of required queries does not find matching entities, the update is skipped even if another query
        /// created for the system (either explicitly or implicitly) does match entities and vice versa.
        ///
        /// [EntityQueries]: xref:Unity.Entities.EntityQuery
        /// [enableable components]: xref:T:Unity.Entities.IEnableableComponent
        /// </remarks>
        /// <seealso cref="ShouldRunSystem"/>
        /// <seealso cref="T:Unity.Entities.RequireMatchingQueriesForUpdateAttribute"/>
        [ExcludeFromBurstCompatTesting("Takes a managed array params")]
        public void RequireAnyForUpdate(params EntityQuery[] queries)
        {
            fixed(EntityQuery* queriesPtr = queries)
            {
                RequireAnyForUpdate(queriesPtr, queries.Length);
            }
        }

        /// <summary>
        /// Provide a set of queries, one of which must match entities for the system to run.
        /// </summary>
        /// <param name="queries">A set of queries, one of which must match entities this frame in order for
        /// this system to run.</param>
        /// <remarks>
        /// This method can only be called from a system's OnCreate method.
        ///
        /// You can call this method multiple times from the same system to add multiple sets of required
        /// queries. Each set must have at least one query that matches an entity for the system to run.
        ///
        /// Any queries added through RequireAnyForUpdate and [RequireForUpdate] override all other queries
        /// created by this system for the purposes of deciding whether to update. In other words, if any set
        /// of required queries does not find matching entities, the update is skipped even if another query
        /// created for the system (either explicitly or implicitly) does match entities and vice versa.
        ///
        /// [EntityQueries]: xref:Unity.Entities.EntityQuery
        /// [enableable components]: xref:T:Unity.Entities.IEnableableComponent
        /// </remarks>
        /// <seealso cref="ShouldRunSystem"/>
        /// <seealso cref="T:Unity.Entities.RequireMatchingQueriesForUpdateAttribute"/>
        [GenerateTestsForBurstCompatibility]
        public void RequireAnyForUpdate(NativeArray<EntityQuery> queries)
        {
            RequireAnyForUpdate((EntityQuery*)queries.GetUnsafeReadOnlyPtr(), queries.Length);
        }

        [GenerateTestsForBurstCompatibility]
        internal void RequireAnyForUpdate(EntityQuery* queries, int queryCount)
        {
            // We can support ORing required queries together (compared to RequireForUpdate's AND)
            // by taking each of the queries, converting them to an EntityQueryDesc, and adding
            // them all to a single EntityQuery. EntityQueries with multiple ArchetypeQueries
            // will be non-empty if any ArchetypeQueries match. Then we can add that EntityQuery
            // to the list of RequiredEntityQueries and don't need to change the logic of
            // ShouldRunSystem at all.
            //
            // This has the additional benefit of supporting more-expressive requirements
            //
            //      // ComponentA && (query1 || query2)
            //      RequireForUpdate<ComponentA>
            //      RequireAnyForUpdate(query1, query2);
            //
            //      // (query1 || query2) && (query3 || query4)
            //      RequireAnyForUpdate(query1, query2);
            //      RequireAnyForUpdate(query3, query4);
            //
            // This could be simplified by grabbing all the ArchetypeQuery pointers,
            // optionally de-duping them, then directly calling the second half of
            // EntityQueryManager.CreateEntityQuery(EntityDataAccess*,EntityQueryBuilder)

            var builder = new EntityQueryBuilder(Allocator.Temp);
            for (var q = 0; q < queryCount; q++)
            {
                var queryData = queries[q]._GetImpl()->_QueryData;
                var archetypeQueryCount = queryData->ArchetypeQueryCount;
                for (var a = 0; a < archetypeQueryCount; a++)
                {
                    var archetypeQuery = queryData->ArchetypeQueries[a];
                    for (var i = 0; i < archetypeQuery.AllCount; i++)
                    {
                        var componentType = new ComponentType{ TypeIndex = archetypeQuery.All[i], AccessModeType = (ComponentType.AccessMode)archetypeQuery.AllAccessMode[i] };
                        builder.WithAll(&componentType, 1);
                    }
                    for (var i = 0; i < archetypeQuery.AnyCount; i++)
                    {
                        var componentType = new ComponentType{ TypeIndex = archetypeQuery.Any[i], AccessModeType = (ComponentType.AccessMode)archetypeQuery.AnyAccessMode[i] };
                        builder.WithAny(&componentType, 1);
                    }
                    for (var i = 0; i < archetypeQuery.NoneCount; i++)
                    {
                        var componentType = new ComponentType{ TypeIndex = archetypeQuery.None[i], AccessModeType = (ComponentType.AccessMode)archetypeQuery.NoneAccessMode[i] };
                        builder.WithNone(&componentType, 1);
                    }
                    for (var i = 0; i < archetypeQuery.AbsentCount; i++)
                    {
                        var componentType = new ComponentType{ TypeIndex = archetypeQuery.Absent[i], AccessModeType = (ComponentType.AccessMode)archetypeQuery.AbsentAccessMode[i] };
                        builder.WithAbsent(&componentType, 1);
                    }
                    for (var i = 0; i < archetypeQuery.DisabledCount; i++)
                    {
                        var componentType = new ComponentType{ TypeIndex = archetypeQuery.Disabled[i], AccessModeType = (ComponentType.AccessMode)archetypeQuery.DisabledAccessMode[i] };
                        builder.WithDisabled(&componentType, 1);
                    }
                    for (var i = 0; i < archetypeQuery.PresentCount; i++)
                    {
                        var componentType = new ComponentType{ TypeIndex = archetypeQuery.Present[i], AccessModeType = (ComponentType.AccessMode)archetypeQuery.PresentAccessMode[i] };
                        builder.WithPresent(&componentType, 1);
                    }
                    builder.WithOptions(archetypeQuery.Options);
                    builder.FinalizeQueryInternal();
                }
            }

            var megaQuery = GetEntityQuery(builder);
            RequireForUpdate(megaQuery);
        }

        /// <summary> Obsolete. Use <see cref="RequireForUpdate{T}"/> instead.</summary>
        /// <typeparam name="T">The <see cref="IComponentData"/> subtype of the singleton component.</typeparam>
        [Obsolete("RequireSingletonForUpdate has been renamed. Use RequireForUpdate<T>() instead. (RemovedAFter Entities 1.0) (UnityUpgradable) -> RequireForUpdate<T>()", true)]
        public void RequireSingletonForUpdate<T>()
        {
            RequireForUpdate<T>();
        }
    }
}
