// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities.Serialization;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Unity.Entities
{
    /// <summary>
    /// Hands Entities, which sits below this module, what it needs from this module.
    /// </summary>
    internal static partial class CoreModuleEntitiesSetup
    {
        [BurstInitialize]
        static void Install()
        {
            EntitiesCoreCallbacksBindings.Install();
            TypeManager.UnityEngineObjectType = typeof(UnityEngine.Object);
            TypeManager.UnityEngineComponentType = typeof(Component);
#pragma warning disable 618 // Backs the obsolete object[] overloads of SerializeUtility
            SerializeUtility.EntityIdsToObjects = EntityIdsToObjects;
            SerializeUtility.ObjectToEntityId = unityObject => unityObject is UnityEngine.Object engineObject ? engineObject.GetEntityId() : EntityId.None;
#pragma warning restore 618

            // We could have done this as part of EntitiesCoreCallbacksBindings.Install() and only paid for one
            // managed-to-native transition, but it would be an unrelated side effect of that method. This makes it
            // more clear, and it's only done once at startup.
            Unity.Transforms.GlobalChangeMaskCache.Initialize(EntitiesCoreCallbacksBindings.GetChangeMaskCache());
        }

        static object[] EntityIdsToObjects(NativeArray<EntityId> entityIds)
        {
            var objects = new List<UnityEngine.Object>(entityIds.Length);
            if (entityIds.Length > 0)
                Resources.EntityIdsToObjectList(entityIds, objects);
            return objects.ToArray();
        }
    }
}
