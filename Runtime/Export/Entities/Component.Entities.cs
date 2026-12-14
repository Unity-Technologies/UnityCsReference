// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Entities;

namespace UnityEngine
{
    public partial class Component
    {
        public bool HasComponentData<T>() where T : unmanaged, IComponentData => gameObject.HasComponentData<T>();

        public bool AddComponentData<T>() where T : unmanaged, IComponentData => gameObject.AddComponentData<T>();

        public bool AddComponentData<T>(T componentData) where T : unmanaged, IComponentData => gameObject.AddComponentData(componentData);

        public bool RemoveComponentData<T>() where T : unmanaged, IComponentData => gameObject.RemoveComponentData<T>();

        public T GetComponentData<T>() where T : unmanaged, IComponentData => gameObject.GetComponentData<T>();

        public RefRW<T> GetComponentDataRW<T>() where T : unmanaged, IComponentData => gameObject.GetComponentDataRW<T>();

        public void SetComponentData<T>(T componentData) where T : unmanaged, IComponentData => gameObject.SetComponentData(componentData);

        public bool HasBuffer<T>() where T : unmanaged, IBufferElementData => gameObject.HasBuffer<T>();

        public DynamicBuffer<T> AddBuffer<T>() where T : unmanaged, IBufferElementData => gameObject.AddBuffer<T>();

        public bool RemoveBuffer<T>() where T : unmanaged, IBufferElementData => gameObject.RemoveBuffer<T>();

        public DynamicBuffer<T> GetBufferRO<T>() where T : unmanaged, IBufferElementData => gameObject.GetBufferRO<T>();

        public DynamicBuffer<T> GetBufferRW<T>() where T : unmanaged, IBufferElementData => gameObject.GetBufferRW<T>();

        public bool IsComponentEnabled<T>() where T : unmanaged, IEnableableComponent => gameObject.IsComponentEnabled<T>();

        public void SetComponentEnabled<T>(bool value) where T : unmanaged, IEnableableComponent => gameObject.SetComponentEnabled<T>(value);
    }
}
