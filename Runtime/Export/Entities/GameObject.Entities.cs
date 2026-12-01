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
    }
}
