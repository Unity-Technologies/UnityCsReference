// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Bindings;

namespace Unity.Entities
{
    [NativeHeader("NativeKernel/Threads/ThreadChecks.h")]
    internal static class ThreadChecks
    {
        [FreeFunction("CurrentThreadIsMainThread", IsThreadSafe = true)]
        internal static extern bool CurrentThreadIsMainThread();
    }
}
