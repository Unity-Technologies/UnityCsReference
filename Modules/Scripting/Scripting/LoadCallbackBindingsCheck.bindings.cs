// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Runtime.CompilerServices;
using UnityEngine.Bindings;

[assembly: InternalsVisibleTo("Unity.Entities")]

namespace UnityEngine.Scripting
{
    [NativeHeader("Scripting/ScriptingThreadSafeCheck_LowLevel.h")]
    [VisibleToOtherModules]
    internal static class LoadCallbackBindingsCheck
    {
        [FreeFunction("ThreadAndSerializationSafeCheck::SuspendLoadCallbackChecks", IsThreadSafe = true, IsSafeDuringLoadCallbacks = true)]
        [VisibleToOtherModules]
        internal static extern int Suspend();

        [FreeFunction("ThreadAndSerializationSafeCheck::RestoreLoadCallbackChecks", IsThreadSafe = true, IsSafeDuringLoadCallbacks = true)]
        [VisibleToOtherModules]
        internal static extern void Restore(int suspended);

        [FreeFunction("ThreadAndSerializationSafeCheck::SetExecutingAssemblyLoadedCallbacks", IsThreadSafe = true, IsSafeDuringLoadCallbacks = true)]
        [VisibleToOtherModules]
        internal static extern void SetExecutingAssemblyLoadedCallbacks(bool executing);

        [FreeFunction("ThreadAndSerializationSafeCheck::SetExecutingAssemblyUnloadingCallbacks", IsThreadSafe = true, IsSafeDuringLoadCallbacks = true)]
        [VisibleToOtherModules]
        internal static extern void SetExecutingAssemblyUnloadingCallbacks(bool executing);
    }
}
