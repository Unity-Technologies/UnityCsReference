// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Burst.CompilerServices;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;

namespace Unity.Entities.Internal
{
    /// <summary>
    /// This exists only for internal use and is intended to be only used by source-generated code.
    /// DO NOT USE in user code (this API will change).
    /// </summary>
    [UnityEngine.Internal.ExcludeFromDocs]
    [BurstCompile]
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static partial class InternalCompilerInterface
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static EntityStorageInfoLookup GetEntityStorageInfoLookup(
            ref EntityStorageInfoLookup entityStorageInfoLookup, ref SystemState state)
        {
            entityStorageInfoLookup.Update(ref state);
            return entityStorageInfoLookup;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool DoesEntityExist(ref EntityStorageInfoLookup entityStorageInfoLookup, ref SystemState state,
            Entity entity)
        {
            entityStorageInfoLookup.Update(ref state);
            return entityStorageInfoLookup.Exists(entity);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static EntityTypeHandle GetEntityTypeHandle(ref EntityTypeHandle entityTypeHandle, ref SystemState state)
        {
            entityTypeHandle.Update(ref state);
            return entityTypeHandle;
        }

        // Transform
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TransformLookup GetTransformLookup(
            ref TransformLookup transformLookup, ref SystemState state)
        {
            transformLookup.Update(ref state);
            return transformLookup;
        }
        // The lookup field only registers the system's access to transforms in OnCreate. Indexing it would complete no
        // jobs, so this gets the TransformRef the way EntityManager does, which completes the jobs on TransformRef and,
        // for a GameObject entity, the native jobs on its transform.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe TransformRef GetTransformRef(ref TransformLookup transformLookup, ref SystemState state, Entity entity)
        {
            return state.EntityManager.GetUncheckedEntityDataAccess()->GetTransformRef(entity, isReadOnly: false);
        }

        // Main-thread write access through a TransformTypeHandle that can reach GameObject transforms. Native jobs on
        // those register only under NativeJobsOnGameObjectTransforms, so complete them as well as TransformRef.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe void CompleteTransformDependencyBeforeRW(ref SystemState state)
        {
            var dependencyManager = state.EntityManager.GetUncheckedEntityDataAccess()->DependencyManager;
            dependencyManager->CompleteReadAndWriteDependency(TypeManager.GetTypeIndex<TransformRef>());
            dependencyManager->CompleteReadAndWriteDependency(TypeManager.GetTypeIndex<EntityJobsOnGameObjectTransforms>());
            dependencyManager->CompleteReadAndWriteDependency(TypeManager.GetTypeIndex<NativeJobsOnGameObjectTransforms>());
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TransformTypeHandle GetTransformTypeHandle(ref TransformTypeHandle transformTypeHandle, ref SystemState state)
        {
            transformTypeHandle.Update(ref state);
            return transformTypeHandle;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ComponentLookup<T> GetComponentLookup<T>(ref ComponentLookup<T> componentLookup,
            ref SystemState state) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            return componentLookup;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BufferLookup<T> GetBufferLookup<T>(ref BufferLookup<T> bufferLookup, ref SystemState state)
            where T : unmanaged, IBufferElementData
        {
            bufferLookup.Update(ref state);
            return bufferLookup;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RefRO<T> GetComponentROAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            Entity entity) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return componentLookup.GetRefRO(entity);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RefRW<T> GetComponentRWAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            Entity entity) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRW<T>();
            return componentLookup.GetRefRW(entity);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T GetComponentAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state, Entity entity)
            where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return componentLookup[entity];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RefRW<T> GetComponentRWAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            SystemHandle systemHandle) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRW<T>();
            return componentLookup.GetRefRW(systemHandle);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T GetComponentAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            SystemHandle systemHandle) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return componentLookup[systemHandle];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetComponentAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            Entity entity, out T result) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return componentLookup.TryGetComponent(entity, out result);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetComponentAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state, T component,
            Entity entity) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRW<T>();
            componentLookup[entity] = component;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetComponentAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state, T component,
            SystemHandle systemHandle) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRW<T>();
            componentLookup[systemHandle] = component;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool HasComponentAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state, Entity entity)
            where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return componentLookup.HasComponent(entity);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool HasComponentAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            SystemHandle systemHandle) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return componentLookup.HasComponent(systemHandle);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsComponentEnabledAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            Entity entity) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return componentLookup.IsComponentEnabled(entity);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsComponentEnabledAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            SystemHandle systemHandle) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return componentLookup.IsComponentEnabled(systemHandle);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetComponentEnabledAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            Entity entity, bool value) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRW<T>();
            componentLookup.SetComponentEnabled(entity, value);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetComponentEnabledAfterCompletingDependency<T>(ref ComponentLookup<T> componentLookup, ref SystemState state,
            SystemHandle systemHandle, bool value) where T : unmanaged, IComponentData
        {
            componentLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRW<T>();
            componentLookup.SetComponentEnabled(systemHandle, value);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DynamicBuffer<T> GetBufferAfterCompletingDependency<T>(ref BufferLookup<T> bufferLookup, ref SystemState state,
            Entity entity) where T : unmanaged, IBufferElementData
        {
            bufferLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRW<T>();
            return bufferLookup[entity];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool HasBufferAfterCompletingDependency<T>(ref BufferLookup<T> bufferLookup, ref SystemState state, Entity entity)
            where T : unmanaged, IBufferElementData
        {
            bufferLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return bufferLookup.HasBuffer(entity);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsBufferEnabledAfterCompletingDependency<T>(ref BufferLookup<T> bufferLookup, ref SystemState state, Entity entity)
            where T : unmanaged, IBufferElementData
        {
            bufferLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRO<T>();
            return bufferLookup.IsBufferEnabled(entity);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetBufferEnabledAfterCompletingDependency<T>(ref BufferLookup<T> bufferLookup, ref SystemState state, Entity entity, bool value) where T : unmanaged, IBufferElementData
        {
            bufferLookup.Update(ref state);
            state.EntityManager.CompleteDependencyBeforeRW<T>();
            bufferLookup.SetBufferEnabled(entity, value);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ComponentTypeHandle<T> GetComponentTypeHandle<T>(ref ComponentTypeHandle<T> componentTypeHandle,
            ref SystemState state) where T : unmanaged, IComponentData
        {
            componentTypeHandle.Update(ref state);
            return componentTypeHandle;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BufferTypeHandle<T> GetBufferTypeHandle<T>(ref BufferTypeHandle<T> bufferTypeHandle,
            ref SystemState state) where T : unmanaged, IBufferElementData
        {
            bufferTypeHandle.Update(ref state);
            return bufferTypeHandle;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SharedComponentTypeHandle<T> GetSharedComponentTypeHandle<T>(
            ref SharedComponentTypeHandle<T> sharedComponentTypeHandle, ref SystemState state)
            where T : struct, ISharedComponentData
        {
            sharedComponentTypeHandle.Update(ref state);
            return sharedComponentTypeHandle;
        }

        public static unsafe IntPtr UnsafeGetChunkNativeArrayReadOnlyIntPtr<T>(ArchetypeChunk chunk, ref ComponentTypeHandle<T> typeHandle) where T : unmanaged, IComponentData =>
            (IntPtr) chunk.GetRequiredComponentDataPtrRO(ref typeHandle);

        public static unsafe IntPtr UnsafeGetChunkNativeArrayIntPtr<T>(ArchetypeChunk chunk, ref ComponentTypeHandle<T> typeHandle) where T : unmanaged, IComponentData =>
            (IntPtr) chunk.GetRequiredComponentDataPtrRW(ref typeHandle);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool UnsafeTryGetNextEnabledBitRange(v128 mask, int firstIndexToCheck, out int nextRangeBegin, out int nextRangeEnd) =>
            EnabledBitUtility.TryGetNextRange(mask, firstIndexToCheck, out nextRangeBegin, out nextRangeEnd);

        /// <summary>
        /// There is no need to conduct the same checks in this method as we do in `GetRequiredComponentDataPtrRO` and `GetRequiredComponentDataPtrRW` --
        /// the source-generator has already ensured that everything is correctly set up.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe IntPtr UnsafeGetChunkNativeArrayReadOnlyIntPtrWithoutChecks<T>(in ArchetypeChunk chunk, ref ComponentTypeHandle<T> typeHandle) where T : unmanaged, IComponentData =>
            (IntPtr)ChunkDataUtility.GetComponentDataWithTypeRO(
                chunk.m_Chunk,
                chunk.Archetype.Archetype,
                0,
                typeHandle.m_TypeIndex,
                ref typeHandle.m_LookupCache);

        /// <summary>
        /// There is no need to conduct the same checks in this method as we do in `GetRequiredComponentDataPtrRO` and `GetRequiredComponentDataPtrRW` --
        /// the source-generator has already ensured that everything is correctly set up.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe IntPtr UnsafeGetChunkNativeArrayIntPtrWithoutChecks<T>(in ArchetypeChunk chunk, ref ComponentTypeHandle<T> typeHandle) where T : unmanaged, IComponentData
        {
            byte* ptr =
                ChunkDataUtility.GetComponentDataWithTypeRW(
                    chunk.m_Chunk,
                    chunk.Archetype.Archetype,
                    0,
                    typeHandle.m_TypeIndex,
                    typeHandle.GlobalSystemVersion,
                    ref typeHandle.m_LookupCache);

            return (IntPtr)ptr;
        }

        /// <summary>
        /// Dont USE! -`UnsafeGetUncheckedRefRO&lt;T&gt;()` is called from within source-generated code for `foreach` iterations
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UncheckedRefRO<T> UnsafeGetUncheckedRefRO<T>(IntPtr ptr, int index, ref ComponentTypeHandle<T> typeHandle) where T : unmanaged, IComponentData
        {
            return new UncheckedRefRO<T>(ptr + UnsafeUtility.SizeOf<T>() * index
                    , typeHandle.m_Safety
            );
        }

        /// <summary>
        /// Dont USE! - `UnsafeGetUncheckedRefRW&lt;T&gt;()` is called from within source-generated code for `foreach` iterations
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UncheckedRefRW<T> UnsafeGetUncheckedRefRW<T>(IntPtr ptr, int index, ref ComponentTypeHandle<T> typeHandle) where T : unmanaged, IComponentData
        {
            return new UncheckedRefRW<T>(ptr + UnsafeUtility.SizeOf<T>() * index
                    , typeHandle.m_Safety
            );
        }
        /// <summary>
        /// Dont USE! -`GetRefRO&lt;T&gt;()` is called from within source-generated `IJobChunk`s
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe RefRO<T> GetRefRO<T>(IntPtr ptr, int index, ref ComponentTypeHandle<T> typeHandle) where T : unmanaged, IComponentData
        {
            return new RefRO<T>((byte*)ptr + UnsafeUtility.SizeOf<T>() * index
                , typeHandle.m_Safety
                );
        }

        /// <summary>
        /// Dont USE! - `GetRefRW&lt;T&gt;()` is called from within source-generated `IJobChunk`s
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe RefRW<T> GetRefRW<T>(IntPtr ptr, int index, ref ComponentTypeHandle<T> typeHandle) where T : unmanaged, IComponentData
        {
            return new RefRW<T>((byte*)ptr + UnsafeUtility.SizeOf<T>() * index
                , typeHandle.m_Safety
            );
        }

        /// <summary>
        /// This type is used by source-generators to circumvent per-component safety checks when iterating through `RefRO` types in `foreach` statements,
        /// by replacing `RefRO` with `UncheckedRefRO`.
        /// </summary>
        public readonly unsafe struct UncheckedRefRO<T> where T : unmanaged, IComponentData
        {
            private readonly IntPtr _ptr;

            private readonly AtomicSafetyHandle _safety;

            public UncheckedRefRO(IntPtr ptr, AtomicSafetyHandle safety)
            {
                _ptr = ptr;
                _safety = safety;
            }
            public ref readonly T ValueRO => ref *(T*)_ptr;

            public static implicit operator RefRO<T>(UncheckedRefRO<T> @unchecked)
            {
                return new RefRO<T>((T*)@unchecked._ptr, @unchecked._safety);
            }
        }

        /// <summary>
        /// This type is used by source-generators to circumvent per-component safety checks when iterating through `RefRW` types in `foreach` statements,
        /// by replacing `RefRW` with `UncheckedRefRW`.
        /// </summary>
        public readonly unsafe struct UncheckedRefRW<T> where T : unmanaged, IComponentData
        {
            private readonly IntPtr _ptr;

            private readonly AtomicSafetyHandle _safety;

            public UncheckedRefRW(IntPtr ptr, AtomicSafetyHandle safety)
            {
                _ptr = ptr;
                _safety = safety;
            }

            public ref T ValueRW => ref *(T*)_ptr;
            public ref readonly T ValueRO => ref *(T*)_ptr;

            public static implicit operator RefRW<T>(UncheckedRefRW<T> @unchecked)
            {
                return new RefRW<T>((T*)@unchecked._ptr, @unchecked._safety);
            }
        }

        public static unsafe IntPtr UnsafeGetChunkEntityArrayIntPtr(ArchetypeChunk chunk, EntityTypeHandle typeHandle) =>
            (IntPtr) chunk.GetEntityDataPtrRO(typeHandle);

        public static unsafe T UnsafeGetCopyOfNativeArrayPtrElement<T>(IntPtr nativeArrayPtr, int elementIndex) where T : unmanaged =>
            *((T*) nativeArrayPtr + elementIndex);

        public static unsafe ref T UnsafeGetRefToNativeArrayPtrElement<T>(IntPtr nativeArrayPtr, int elementIndex) where T : unmanaged =>
            ref UnsafeUtility.AsRef<T>((T*) nativeArrayPtr + elementIndex);

        public static class EntityQueryInterface
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static bool HasComponentsRequiredForExecuteMethodToRun(ref EntityQuery userDefinedQuery, ref Span<ComponentType> componentsUsedInExecuteMethod) =>
                userDefinedQuery.HasComponentsRequiredForExecuteMethodToRun(ref componentsUsedInExecuteMethod);
        }

        public static class JobChunkInterface
        {
            public static void RunWithoutJobs<T>(ref T jobData, EntityQuery query)
                where T : struct, IJobChunk
            {
                jobData.RunByRefWithoutJobs(query);
            }

            public static void RunByRefWithoutJobs<T>(ref T jobData, EntityQuery query)
                where T : struct, IJobChunk
            {
                jobData.RunByRefWithoutJobs(query);
            }

            public static JobHandle ScheduleParallelByRef<T>(ref T jobData, EntityQuery query, JobHandle dependsOn,
                NativeArray<int> chunkBaseEntityIndices)
                where T : struct, IJobChunk
            {
                return JobChunkExtensions.ScheduleInternal(ref jobData, query, dependsOn, ScheduleMode.Parallel,
                    chunkBaseEntityIndices);
            }
        }

        /// <summary>
        /// Used internally to get a single query for when you are inside a SystemBase property or generic member method.
        /// AS A USER, PLEASE DON'T USE THIS, ANYTHING BUT THIS!!
        /// </summary>
        /// <param name="system">System to attach query to.</param>
        /// <typeparam name="T">single type to query after</typeparam>
        /// <returns>An entity query for the SystemBase</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static EntityQuery OnlyAllowedInSourceGeneratedCodeGetSingleQuery<T>(SystemBase system)
            => new EntityQueryBuilder(system.WorldUpdateAllocator).WithAllRW<T>().Build(system);

        /// <summary>
        /// Used internally by all Source Generation stubs. It throws an InvalidOperations from Source-gen not running.
        /// </summary>
        /// <returns>InvalidOperations from Source-gen not running.</returns>
        /// <exception cref="InvalidOperationException">Source-gen not run</exception>
        internal static InvalidOperationException ThrowCodeGenException() => throw new InvalidOperationException("No suitable code replacement generated, this is either due to generators failing, or lack of support in your current context");
    }
}
