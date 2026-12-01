// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

#nullable enable
using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Internal;
using UnityEngine.Scripting;

namespace UnityEngine
{
    // Initializes the core scripting systems in a controlled order at the earliest managed startup hook.
    // Scripting wrappers can be created as early as LoadDefaultResourcesFromEditor / InitialRefresh, which
    // run after [OnAssemblyLoaded] but before [OnCodeLoaded], so these systems must be initialized under
    // [OnAssemblyLoaded] (not lazily, and not under the later [OnCodeLoaded]). CoreModule loads first, so
    // this runs before any other assembly's code and before wrapper creation.
    internal static partial class CoreInitializer
    {
        // Survives code reloads, so the once-only steps run once per process. After startup the native call
        // before initialDomainReloadingComplete is the only call per reload; [OnAssemblyLoaded] does not refire.
        [NoAutoStaticsCleanup] static bool s_Initialized;

        [OnAssemblyLoaded]
        [RequiredByNativeCode]
        internal static unsafe void Initialize()
        {
            bool runOnceOnly = !s_Initialized;
            s_Initialized = true;

            Assertions.AssertCore.s_Fail = Assertions.Assert.Fail;

            // 0. Wrapper-marshalling offsets and scripted-object base-class table. Must run before any
            //    wrapper is resolved (Object.MarshalledUnityObject reads these when resolving a wrapper).
            //    An explicit init rather than a static ctor keeps MarshalledUnityObject .cctor-free, so
            //    resolving pays no per-call class-init check.
            if (runOnceOnly)
                Object.MarshalledUnityObject.Initialize();

            // Cache data needed for C# transform accessors
            if (runOnceOnly)
                Transform.InitializeScriptingAccess();

            // 1. EntityIdStore FIRST: every UnityEngine.Object resolves its native object through the store's
            //    native tables, which this also hands to EntityIdStore.WrapperLookup for wrapper lookups.
            //    Runs every reload: Burst zeroes its SharedStatic on each one, whatever the ALC layout.
            EntityIdStore.Initialize();

            // 2. TypeManagerV2: fetches the native RTTI layout used by CreateProxyObject's base-chain walk.
            if (runOnceOnly)
                TypeManagerV2.Initialize((IntPtr)(delegate*<EntityId, object>)&CreateBareObjectProxy);
        }

        // No factory registered anywhere in the type's chain: a bare Object is the correct proxy object.
        static object CreateBareObjectProxy(EntityId id) => new UnityEngine.Object(id);
    }
}
