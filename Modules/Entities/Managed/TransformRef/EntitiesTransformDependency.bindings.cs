// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Bindings;

namespace Unity.Entities
{
    [NativeHeader("Modules/Entities/Public/EntitiesTransformDependency.bindings.h")]
    internal static unsafe class EntitiesTransformDependencyBindings
    {
        [FreeFunction("EntitiesTransformDependencyBindings::CheckManagedLayout")]
        internal static extern int CheckManagedLayout(int* values, int count);

        // Registers a World so native code can read the World's job dependencies and wait for the World's transform
        // jobs. This also lets native write its own scheduled job handles to the World's dependencies.
        // Returns the address of g_PendingTransformJobCategories, so C# can set flags on it.
        internal static byte* RegisterWorld(WorldUnmanaged world) => RegisterWorld(&world);

        internal static void UnregisterWorld(WorldUnmanaged world) => UnregisterWorld(&world);

        // The bindings generator can't marshal WorldUnmanaged
        [FreeFunction("EntitiesTransformDependencyBindings::RegisterWorld")]
        static extern byte* RegisterWorld(void* world);

        // Returns the address of the native TransformQueryMask that native transform access may have to wait for.
        [FreeFunction("EntitiesTransformDependencyBindings::GetTransformQueriesWithPendingJobs")]
        internal static extern ulong* GetTransformQueriesWithPendingJobs();

        [FreeFunction("EntitiesTransformDependencyBindings::UnregisterWorld")]
        static extern void UnregisterWorld(void* world);

        // Pseudocomponent type indices for query-defined TransformSet dependency types. Entities jobs
        // write their jobhandles to them, and native code waits for them wherever it waits for Entities jobs.
        [FreeFunction("EntitiesTransformDependencyBindings::SetTransformSetTypeIndices")]
        internal static extern void SetTransformSetTypeIndices(int* typeIndexValues, int count);
    }
}
