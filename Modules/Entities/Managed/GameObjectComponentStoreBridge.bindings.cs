// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;
using UnityEngine.Bindings;

namespace Unity.Entities
{
    [NativeHeader("Modules/Entities/Public/GameObjectEntityTypes.h")]
    [NativeHeader("Modules/Entities/Public/GameObjectDataComponentBindings.bindings.h")]
    static unsafe partial class GameObjectComponentStoreBridge
    {
        [FreeFunction("GameObjectEntityTypes::Set")]
        static extern void SetGameObjectEntityTypes(uint* typeIds, int count);

        // Makes each owner's GameObject list its entity's data components and no others
        [FreeFunction("GameObjectDataComponentBindings::SyncGameObjects")]
        static extern void SyncGameObjects(EntityId* owners, int count);
    }
}
