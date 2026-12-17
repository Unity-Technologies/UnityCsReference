// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;
using UnityEngine.Bindings;

namespace Unity.Entities
{
    [NativeHeader("Modules/Entities/Public/SceneEntityBindings.bindings.h")]
    static unsafe partial class SceneEntityBridge
    {
        [FreeFunction("SceneEntityBindings::UnloadScenes")]
        internal static extern void UnloadScenes(EntityId* scenes, int count);
    }
}
