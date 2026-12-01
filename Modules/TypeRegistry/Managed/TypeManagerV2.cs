// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

#nullable enable
using System;
using System.ComponentModel;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Bindings;
using UnityEngine.Scripting.APIUpdating;
using Debug = Unity.Scripting.LowLevel.Debug;

namespace UnityEngine.Internal
{
    [NativeHeader("Modules/TypeRegistry/Public/TypeManagerV2.bindings.h")]
    [MovedFrom(false, sourceNamespace: "UnityEngine", sourceAssembly: "UnityEngine.CoreModule")]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [ExcludeFromDocs]
    public partial class TypeManagerV2
    {
        // Registrations are grouped natively by load context — the code that dies together. On
        // CoreCLR the registrant is declared by wrapping the registration calls in a
        // BeginRegistration scope anchored on any type from the registering assembly (the source
        // generator passes its own per-assembly class); native asks the runtime which ALC owns
        // the anchor's assembly. Retirement is driven by the ALC's own death notification (fired
        // as its identity handle is freed, after every unload hook has run), so an assembly can
        // still resolve its own factories from [OnAssemblyUnloading]. The other backends have no
        // per-ALC unloads: everything shares one process-wide context, retired below on code
        // unload (a Mono code reload; never in players).

        // The active scope's resolved context. Zero = no scope: such registrations are dropped
        // natively with a warning, because a registrant we cannot attribute to a load context
        // could leave a factory dangling past its code's unload. NoAutoStaticsCleanup: only
        // non-zero inside a BeginRegistration scope, so nothing outlives a reload to clean.
        [ThreadStatic]
        [NoAutoStaticsCleanup]
        static IntPtr s_ActiveRegistrationContext;

        // The context new registrations are attributed to: the active BeginRegistration scope's
        // resolved context on CoreCLR, the domain-generation context elsewhere.
        static IntPtr CurrentRegistrationContext
        {
            get
            {
                return s_ActiveRegistrationContext;
            }
        }

        // Anchors registrations made inside the scope to the load context of the assembly that
        // declares the anchor type. Scopes nest; each restores the previous context on dispose.
        public static RegistrationScope BeginRegistration(RuntimeTypeHandle anchorTypeHandle)
        {
            IntPtr previous = s_ActiveRegistrationContext;
            IntPtr resolved = ResolveRegistrantContext(anchorTypeHandle.Value);
            // 1 = scope present but the anchor's assembly has no live Unity load context (value
            // shared with TypeManager.h's kUnresolvedRegistrantContext): a foreign ALC, or one
            // already past its unloading notification. Distinct from zero (no scope) so the two
            // drop warnings stay tellable apart.
            s_ActiveRegistrationContext = resolved == IntPtr.Zero ? (IntPtr)1 : resolved;
            return new RegistrationScope(previous);
        }

        public readonly struct RegistrationScope : IDisposable
        {
            readonly IntPtr m_Previous;

            internal RegistrationScope(IntPtr previous)
            {
                m_Previous = previous;
            }

            public void Dispose()
            {
                s_ActiveRegistrationContext = m_Previous;
                // Fill the proxy-object-factory table downward for everything this scope registered.
                // Batched here rather than per registration so a scope registering n types fills the
                // table once instead of n times; a nested scope just flushes again, which is idempotent.
                FlushProxyObjectFactoryTable();
            }
        }

        // Native-object -> managed-wrapper resolution (UnityEngine.Object.EnsureScriptingWrapperFor).
        // These are read on the proxy-object resolve path, which reads native memory directly rather than
        // calling into C++. Set once by Initialize() (CoreInitializer, before any proxy object is resolved).
        // NoAutoStaticsCleanup: process-stable native addresses/offsets, re-fetched by Initialize()
        // each generation, so keeping the last values across a reload avoids a null-base window before
        // Initialize() runs again.

        // Base of the native proxy-object-factory table: delegate*<EntityId, object> per runtime type index.
        [NoAutoStaticsCleanup] static IntPtr s_ProxyObjectFactoryTableAddress;
        // Mirrors RTTI::RuntimeTypeArray::MAX_NATIVE_RUNTIME_TYPES; native fills the whole capacity.
        const int k_MaxNativeRuntimeTypes = 1024;

        // The built-in factories native stamps into the table itself when it rebuilds it (see
        // TypeManager::SetBuiltinProxyObjectFactories); they are not registrations and never retire.

        // A scripted object's wrapper (MonoBehaviour/ScriptableObject subclass, scripted importers) is
        // the MonoScript machinery's to create; one built here would be the wrong type.
        static object? RefuseScriptedProxyObject(EntityId id) => null;

        // Fills every slot no registered runtime type owns; reaching it means a corrupted or stale
        // native object header.
        static object? ReportUnregisteredProxyObjectSlot(EntityId id)
        {
            Debug.LogError($"TypeManagerV2.CreateProxyObject: no runtime type is registered at the resolved type index (object {id}).");
            return null;
        }

        // Called by CoreInitializer before any proxy object is resolved. Fetches the one-time native
        // table address used by CreateProxyObject and hands native the built-in factories; from
        // here on the table is total over registered runtime types in every rebuild.
        // bareObjectFactoryPtr (delegate*<EntityId, object>) fills slots with no factory anywhere in
        // the type's chain; it comes from CoreModule, which owns UnityEngine.Object.
        [VisibleToOtherModules("UnityEngine.CoreModule")]
        internal static unsafe void Initialize(IntPtr bareObjectFactoryPtr)
        {
            s_ProxyObjectFactoryTableAddress = GetProxyObjectFactoryTableAddress();
            SetBuiltinProxyObjectFactories(
                bareObjectFactoryPtr,
                (IntPtr)(delegate*<EntityId, object?>)&RefuseScriptedProxyObject,
                (IntPtr)(delegate*<EntityId, object?>)&ReportUnregisteredProxyObjectSlot);
        }

        // identity is the type handle alone. typeName only feeds diagnostics.
        public static void RegisterFactory(RuntimeTypeHandle typeHandle, string typeName, IntPtr factoryPtr)
        {
            if (factoryPtr == IntPtr.Zero)
                Debug.LogError($"TypeManagerV2.RegisterFactory: factoryPtr is null for type '{typeName}'");

            RegisterManagedFactory(typeHandle.Value, factoryPtr, CurrentRegistrationContext);
        }

        // Sized collection factory: keyed by the collection type itself (T[] or List<T>), the
        // thunk is `static object F(int n)` returning the collection's backing array new T[n].
        // The read executors call it in place of Type unmarshalling + Array.CreateInstance.
        public static void RegisterSizedFactory(RuntimeTypeHandle collectionTypeHandle, string typeName, IntPtr factoryPtr)
        {
            if (factoryPtr == IntPtr.Zero)
            {
                Debug.LogError($"TypeManagerV2.RegisterSizedFactory: factoryPtr is null for type '{typeName}'");
                return;
            }

            RegisterSizedFactory(collectionTypeHandle.Value, factoryPtr, CurrentRegistrationContext);
        }

        // Registers the proxy-object factory (delegate*<EntityId, object>) for a [NativeClass] proxy-object type,
        // keyed by its native runtime type index (resolved from hardcodedPersistentId). Kept separate
        // from RegisterFactory so the common per-type registration call carries no extra arguments -
        // only hybrid types emit this second call. Retired with the active scope's context.
        // typeHandle maps the native runtime type index to the managed half; hybrid value types pass a null factory.
        public static void RegisterProxyObjectFactory(int hardcodedPersistentId, IntPtr proxyObjectFactoryPtr, RuntimeTypeHandle typeHandle)
        {
            RegisterManagedProxyObjectFactory(hardcodedPersistentId, proxyObjectFactoryPtr, typeHandle.Value, CurrentRegistrationContext);
        }

        // Metadata only, a value-type factory would box. Registered with a null factory so
        // diagnostics can distinguish "registered without a factory" from "never registered".
        public static void RegisterType(RuntimeTypeHandle typeHandle)
        {
            RegisterManagedFactory(typeHandle.Value, IntPtr.Zero, CurrentRegistrationContext);
        }

        // Marks the type as an Entities component. Separate from RegisterType/RegisterFactory because
        // class components never reach RegisterType, and most RegisterType structs are not components.
        public static void RegisterComponentType(RuntimeTypeHandle typeHandle)
        {
            RegisterComponentTypeClass(typeHandle.Value, CurrentRegistrationContext, false);
        }

        // The generator emits this for IBufferElementData types, so native never asks scripting
        // whether a component is a buffer.
        public static void RegisterBufferComponentType(RuntimeTypeHandle typeHandle)
        {
            RegisterComponentTypeClass(typeHandle.Value, CurrentRegistrationContext, true);
        }


        // Builds the managed proxy object for an existing native object, from the factory in the table
        // at its runtime type index. The table is total over registered runtime types: native fills it
        // downward at registration-scope exit (TypeManager::RebuildProxyObjectFactoryTableLockTaken),
        // so a native-only type (registered via IMPLEMENT_REGISTER_CLASS with no managed [NativeClass]
        // proxy object, e.g. NativeFormatImporter) carries its nearest managed ancestor's factory
        // (e.g. AssetImporter), a scripted type carries RefuseScriptedProxyObject, and a type with no
        // factory anywhere in its chain carries the bare-object factory passed to Initialize. One
        // indexed load, one calli, no base-chain walk, and no per-object call into C++.
        [VisibleToOtherModules("UnityEngine.CoreModule")]
        internal static unsafe object? CreateProxyObject(int runtimeTypeIndex, EntityId id)
        {
            var table = new ReadOnlySpan<IntPtr>((void*)s_ProxyObjectFactoryTableAddress, k_MaxNativeRuntimeTypes);

            // Out of range means a corrupted or stale native object header. The explicit check keeps
            // the index in the error and lets the JIT drop the span's own bounds check.
            if ((uint)runtimeTypeIndex >= (uint)table.Length)
            {
                Debug.LogError($"TypeManagerV2.CreateProxyObject: runtime type index {runtimeTypeIndex} is out of range (object {id}).");
                return null;
            }

            // Every slot holds a factory (native fills the whole capacity), so no null check.
            return ((delegate*<EntityId, object?>)table[runtimeTypeIndex])(id);
        }

        // The dense id EntityId.TypeId carries for this value-type component; minted on first call,
        // then stable while the type stays registered. Native returns zero both when the type
        // registered no component type class and when the 12-bit id space is exhausted.
        [VisibleToOtherModules("UnityEngine.CoreModule", "UnityEngine.EntitiesModule")]
        internal static int GetComponentTypeId(RuntimeTypeHandle typeHandle, bool isBuffer)
        {
            uint componentTypeId = GetOrMintComponentTypeId(typeHandle.Value);
            if (componentTypeId == 0)
            {
                // Not every component type has a generated registration: generic instantiations
                // (CompanionComponent<T>), types created on demand by TypeManager.GetOrCreateTypeIndex,
                // and reference types all reach this fallback.
                using (BeginRegistration(typeHandle))
                {
                    RegisterComponentTypeClass(typeHandle.Value, CurrentRegistrationContext, isBuffer);
                }
            }

            componentTypeId = GetOrMintComponentTypeId(typeHandle.Value);
            if (componentTypeId == 0)
                throw new ArgumentException($"No component type id for '{Type.GetTypeFromHandle(typeHandle)}': it registered no component type class, or the component type id space is exhausted.");

            return (int)componentTypeId;
        }

        // Test-only: native callers use TypeManager directly. Never mints; zero when the index is unmapped or no component-type id is minted yet.
        internal static int FindComponentTypeIdForRuntimeTypeIndex(int runtimeTypeIndex)
        {
            return (int)FindComponentTypeIdForRuntimeTypeIndexNative(runtimeTypeIndex);
        }

        // Test-only: lets managed tests find a native type's runtime type index. -1 when no native type has this persistent type id.
        internal static int GetRuntimeTypeIndexForPersistentTypeId(int persistentTypeId)
        {
            return GetRuntimeTypeIndexForPersistentTypeIdNative(persistentTypeId);
        }

        // Used in testing only
        internal static unsafe object? Produce(RuntimeTypeHandle typeHandle)
        {
            if (!IsManagedTypeRegistered(typeHandle.Value))
            {
                Debug.LogError($"TypeManagerV2.Produce: type '{Type.GetTypeFromHandle(typeHandle)}' is not registered");
                return null;
            }

            IntPtr factoryPtr = FindManagedFactory(typeHandle.Value);
            if (factoryPtr == IntPtr.Zero)
            {
                Debug.LogError($"TypeManagerV2.Produce: factory function is null for type '{Type.GetTypeFromHandle(typeHandle)}'");
                return null;
            }

            return ((delegate*<object>)factoryPtr)();
        }

        // Used in testing only
        internal static bool IsRegistered(RuntimeTypeHandle typeHandle)
        {
            return IsManagedTypeRegistered(typeHandle.Value);
        }

        // Used in testing only: raw backend pointer, for handles carried across a code reload
        // as plain numbers (the originating generation's RuntimeTypeHandle no longer exists).
        internal static bool IsRegistered(IntPtr backendTypePtr)
        {
            return IsManagedTypeRegistered(backendTypePtr);
        }

        [NativeMethod(Name = "TypeManagerV2Bindings::RegisterManagedFactory", IsFreeFunction = true, IsThreadSafe = true)]
        extern static void RegisterManagedFactory(IntPtr backendTypePtr, IntPtr factoryPtr, IntPtr contextHandle);

        [NativeMethod(Name = "TypeManagerV2Bindings::RegisterSizedFactory", IsFreeFunction = true, IsThreadSafe = true)]
        extern static void RegisterSizedFactory(IntPtr backendTypePtr, IntPtr factoryPtr, IntPtr contextHandle);

        [NativeMethod(Name = "TypeManagerV2Bindings::RegisterProxyObjectFactory", IsFreeFunction = true, IsThreadSafe = true)]
        extern static void RegisterManagedProxyObjectFactory(int persistentTypeID, IntPtr proxyObjectFactoryPtr, IntPtr backendTypePtr, IntPtr contextHandle);

        [NativeMethod(Name = "TypeManagerV2Bindings::FlushProxyObjectFactoryTable", IsFreeFunction = true, IsThreadSafe = true)]
        extern static void FlushProxyObjectFactoryTable();

        [NativeMethod(Name = "TypeManagerV2Bindings::SetBuiltinProxyObjectFactories", IsFreeFunction = true, IsThreadSafe = true)]
        extern static void SetBuiltinProxyObjectFactories(IntPtr bareObjectFactoryPtr, IntPtr scriptedRefusalFactoryPtr, IntPtr unregisteredSlotFactoryPtr);

        [NativeMethod(Name = "TypeManagerV2Bindings::FindManagedFactory", IsFreeFunction = true, IsThreadSafe = true)]
        extern static IntPtr FindManagedFactory(IntPtr backendTypePtr);

        // Mints the small dense id that EntityId.TypeId carries for value-type components and
        // records the type's scripting class for the component transfer path; retired with the
        // context like every other registration.
        [NativeMethod(Name = "TypeManagerV2Bindings::RegisterComponentTypeClass", IsFreeFunction = true, IsThreadSafe = true)]
        extern static void RegisterComponentTypeClass(IntPtr backendTypePtr, IntPtr contextHandle, bool isBuffer);

        [NativeMethod(Name = "TypeManagerV2Bindings::GetOrMintComponentTypeId", IsFreeFunction = true, IsThreadSafe = true)]
        extern static uint GetOrMintComponentTypeId(IntPtr backendTypePtr);

        [NativeMethod(Name = "TypeManagerV2Bindings::FindComponentTypeIdForRuntimeTypeIndex", IsFreeFunction = true, IsThreadSafe = true)]
        extern static uint FindComponentTypeIdForRuntimeTypeIndexNative(int runtimeTypeIndex);

        [NativeMethod(Name = "TypeManagerV2Bindings::GetRuntimeTypeIndexForPersistentTypeId", IsFreeFunction = true, IsThreadSafe = true)]
        extern static int GetRuntimeTypeIndexForPersistentTypeIdNative(int persistentTypeId);

        // Copies up to capacity RuntimeTypeHandle values of the registered Entities component types into handles and
        // returns how many there are; retry with a larger buffer when that exceeds capacity.
        [VisibleToOtherModules("UnityEngine.EntitiesModule")]
        [NativeMethod(Name = "TypeManagerV2Bindings::CopyEntityComponentTypeHandles", IsFreeFunction = true, IsThreadSafe = true)]
        internal extern static int CopyEntityComponentTypeHandles(IntPtr handles, int capacity);

        [NativeMethod(Name = "TypeManagerV2Bindings::IsManagedTypeRegistered", IsFreeFunction = true, IsThreadSafe = true)]
        extern static bool IsManagedTypeRegistered(IntPtr backendTypePtr);

        [NativeMethod(Name = "TypeManagerV2Bindings::RetireManagedFactories", IsFreeFunction = true, IsThreadSafe = true)]
        extern static void RetireManagedFactories(IntPtr contextHandle);

        [NativeMethod(Name = "TypeManagerV2Bindings::ClearRetiredContextsWindow", IsFreeFunction = true, IsThreadSafe = true)]
        extern static void ClearRetiredContextsWindow();


        [NativeMethod(Name = "TypeManagerV2Bindings::ResolveRegistrantContext", IsFreeFunction = true, IsThreadSafe = true)]
        extern static IntPtr ResolveRegistrantContext(IntPtr anchorTypePtr);

        // Proxy-object-resolution table export (read once by Initialize). CreateProxyObject then reads
        // native memory directly with no per-object call into C++.
        [NativeMethod(Name = "TypeManagerV2Bindings::GetProxyObjectFactoryTableAddress", IsFreeFunction = true, IsThreadSafe = true)]
        extern static IntPtr GetProxyObjectFactoryTableAddress();

    }
}
