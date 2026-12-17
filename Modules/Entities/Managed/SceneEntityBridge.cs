// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.Scripting;
using Debug = Unity.Scripting.LowLevel.Debug;

namespace Unity.Entities
{
    static unsafe partial class SceneEntityBridge
    {
        // The id is the scene's handle and holds no Object, so destroy/dispose detaches it instead of releasing it
        public struct IsScene : IComponentData {}

        [RequiredByNativeCode]
        static void AttachSceneEntities(IntPtr world, ulong* entities, int count)
        {
            try
            {
                using var detached = new NativeList<Entity>(count, Allocator.Temp);
                for (var i = 0; i < count; i++)
                {
                    var entity = UnsafeUtility.As<ulong, Entity>(ref entities[i]);
                    if (EntityComponentStore.s_entityStore.Data.Exists(entity) && EntityComponentStore.s_entityStore.Data.GetEntityInChunk(entity).Equals(EntityInChunk.Null))
                        detached.Add(entity);
                }
                if (detached.Length == 0)
                    return;

                var access = ((WorldUnmanagedImpl*)world)->m_EntityManager.GetCheckedEntityDataAccess();
                var type = ComponentType.ReadWrite<IsScene>();
                access->PrepareForAdditiveStructuralChanges();
                var changes = access->BeginAdditiveStructuralChanges();
                var archetype = access->CreateArchetype(&type, 1, true);
                access->CheckIsAdditiveArchetypeStructuralChangePossible(archetype.Archetype);
                access->AllocateAndAssignChunksToExistingEntities(archetype, detached.GetUnsafePtr(), detached.Length);
                access->EndStructuralChanges(ref changes);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }
}
