// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities.LowLevel.Unsafe;
using UnityEngine.Scripting;

namespace Unity.Entities
{
    // The native GlobalEntityManager (Modules/Entities/Public/GlobalEntityManager.h) calls these. Native code names a
    // component type by its EntityId type id, which is the TypeIndex without its flag bits. A chunk component keeps
    // TypeManager.ChunkComponentTypeFlag, because nothing else tells it apart from the regular component of its type.
    static unsafe class GlobalEntityManagerNativeBridge
    {
        internal static Entity ToEntity(ulong entityId) => UnsafeUtility.As<ulong, Entity>(ref entityId);

        // Type ids are sparse, and an id without a registered type finds the null type's TypeInfo
        internal static ComponentType ToComponentType(uint typeId)
        {
            var isChunkComponent = (typeId & TypeManager.ChunkComponentTypeFlag) != 0;
            var index = (int)(typeId & ~(uint)TypeManager.ChunkComponentTypeFlag);
            var typeIndex = TypeManager.GetTypeInfo(new TypeIndex { Value = index }).TypeIndex;
            if (index == 0 || typeIndex.Index != index)
                throw new ArgumentException($"{typeId} isn't a registered component type id.");
            return ComponentType.FromTypeIndex(isChunkComponent ? TypeManager.MakeChunkComponentTypeIndex(typeIndex) : typeIndex);
        }

        static ComponentTypeSet ToComponentTypeSet(IntPtr typeIds, int count)
        {
            var types = new FixedList128Bytes<ComponentType>();
            for (var i = 0; i < count; ++i)
            {
                types.Add(ToComponentType(((uint*)typeIds)[i]));
            }
            return new ComponentTypeSet(types);
        }

        [RequiredByNativeCode]
        internal static void DestroyEntity(ulong entity) => GlobalEntityManager.DestroyEntity(ToEntity(entity));

        [RequiredByNativeCode]
        internal static bool AddComponent(ulong entity, uint typeId) => GlobalEntityManager.AddComponent(ToEntity(entity), ToComponentType(typeId));

        [RequiredByNativeCode]
        internal static bool RemoveComponent(ulong entity, uint typeId) => GlobalEntityManager.RemoveComponent(ToEntity(entity), ToComponentType(typeId));

        [RequiredByNativeCode]
        internal static void AddComponents(ulong entity, IntPtr typeIds, int count)
        {
            var types = stackalloc ComponentType[count];
            for (var i = 0; i < count; ++i)
            {
                types[i] = ToComponentType(((uint*)typeIds)[i]);
            }
            GlobalEntityManager.AddComponents(ToEntity(entity), types, count);
        }

        [RequiredByNativeCode]
        internal static void RemoveComponents(ulong entity, IntPtr typeIds, int count) => GlobalEntityManager.RemoveComponent(ToEntity(entity), ToComponentTypeSet(typeIds, count));

        [RequiredByNativeCode]
        internal static IntPtr GetChunkComponentDataPtrRO(ulong entity, uint typeId) => (IntPtr)GlobalEntityManager.GetChunkComponentDataPtrRO(ToEntity(entity), ToComponentType(typeId));

        [RequiredByNativeCode]
        internal static IntPtr GetChunkComponentDataPtrRW(ulong entity, uint typeId) => (IntPtr)GlobalEntityManager.GetChunkComponentDataPtrRW(ToEntity(entity), ToComponentType(typeId));

        [RequiredByNativeCode]
        internal static void GetBufferRO(ulong entity, uint typeId, IntPtr buffer) =>
            *(UnsafeUntypedDynamicBuffer*)buffer = GlobalEntityManager.GetBufferRO(ToEntity(entity), ToComponentType(typeId));

        [RequiredByNativeCode]
        internal static void GetBufferRW(ulong entity, uint typeId, IntPtr buffer) =>
            *(UnsafeUntypedDynamicBuffer*)buffer = GlobalEntityManager.GetBufferRW(ToEntity(entity), ToComponentType(typeId));

        [RequiredByNativeCode]
        internal static IntPtr GetSharedComponentPtrRO(ulong entity, uint typeId) => (IntPtr)GlobalEntityManager.GetSharedComponentPtrRO(ToEntity(entity), ToComponentType(typeId));

        [RequiredByNativeCode]
        internal static void SetSharedComponent(ulong entity, uint typeId, IntPtr componentData) => GlobalEntityManager.SetSharedComponent(ToEntity(entity), ToComponentType(typeId), (void*)componentData);

        [RequiredByNativeCode]
        internal static bool IsComponentEnabled(ulong entity, uint typeId) => GlobalEntityManager.IsComponentEnabled(ToEntity(entity), ToComponentType(typeId));

        [RequiredByNativeCode]
        internal static void SetComponentEnabled(ulong entity, uint typeId, bool value) => GlobalEntityManager.SetComponentEnabled(ToEntity(entity), ToComponentType(typeId), value);

        // The state crosses as native's GlobalEntityManager::ComponentObjectState, which has the same layout
        [RequiredByNativeCode]
        internal static void GetComponentObjectState(ulong entity, uint typeId, IntPtr state) =>
            *(ComponentObjectState*)state = GlobalEntityManager.GetComponentObjectState(ToEntity(entity), ToComponentType(typeId));

        [RequiredByNativeCode]
        internal static void SetComponentObjectState(ulong entity, uint typeId, IntPtr state) =>
            GlobalEntityManager.SetComponentObjectState(ToEntity(entity), ToComponentType(typeId), *(ComponentObjectState*)state);

        [RequiredByNativeCode]
        internal static bool HasComponentObjectState(ulong entity, uint typeId) => GlobalEntityManager.HasComponentObjectState(ToEntity(entity), ToComponentType(typeId));
    }
}
