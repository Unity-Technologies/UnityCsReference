// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Runtime.CompilerServices;
using Unity.Entities;

namespace UnityEngine
{
    public sealed partial class GameObject
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Entity GetEntity() => GetEntityId().GetEntity();

        public WorldUnmanaged GetWorldUnmanaged() => GlobalEntityManager.GetWorldUnmanaged(GetEntity());

        public bool HasComponentData<T>() where T : unmanaged, IComponentData => GlobalEntityManager.HasComponentData<T>(GetEntity());

        public bool AddComponentData<T>() where T : unmanaged, IComponentData => GlobalEntityManager.AddComponentData<T>(GetEntity());

        public bool AddComponentData<T>(T componentData) where T : unmanaged, IComponentData => GlobalEntityManager.AddComponentData(GetEntity(), componentData);

        public bool RemoveComponentData<T>() where T : unmanaged, IComponentData => GlobalEntityManager.RemoveComponentData<T>(GetEntity());

        public T GetComponentData<T>() where T : unmanaged, IComponentData => GlobalEntityManager.GetComponentData<T>(GetEntity());

        public RefRW<T> GetComponentDataRW<T>() where T : unmanaged, IComponentData => GlobalEntityManager.GetComponentDataRW<T>(GetEntity());

        public void SetComponentData<T>(T componentData) where T : unmanaged, IComponentData => GlobalEntityManager.SetComponentData(GetEntity(), componentData);

        public bool HasBuffer<T>() where T : unmanaged, IBufferElementData => GlobalEntityManager.HasBuffer<T>(GetEntity());

        public DynamicBuffer<T> AddBuffer<T>() where T : unmanaged, IBufferElementData => GlobalEntityManager.AddBuffer<T>(GetEntity());

        public bool RemoveBuffer<T>() where T : unmanaged, IBufferElementData => GlobalEntityManager.RemoveBuffer<T>(GetEntity());

        public DynamicBuffer<T> GetBufferRO<T>() where T : unmanaged, IBufferElementData => GlobalEntityManager.GetBufferRO<T>(GetEntity());

        public DynamicBuffer<T> GetBufferRW<T>() where T : unmanaged, IBufferElementData => GlobalEntityManager.GetBufferRW<T>(GetEntity());

        public bool IsComponentEnabled<T>() where T : unmanaged, IEnableableComponent => GlobalEntityManager.IsComponentEnabled<T>(GetEntity());

        public void SetComponentEnabled<T>(bool value) where T : unmanaged, IEnableableComponent => GlobalEntityManager.SetComponentEnabled<T>(GetEntity(), value);
    }
}
