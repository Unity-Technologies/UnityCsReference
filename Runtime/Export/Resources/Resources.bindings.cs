// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngineInternal;
using UnityEngine.Bindings;
using UnityEngine.Scripting;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Scripting.LifecycleManagement;

namespace UnityEngine
{
    // Managed counterpart to ResourceRequestScripting (ResourceManagerUtility.h)
    [StructLayout(LayoutKind.Sequential)]
    [RequiredByNativeCode]
    public class ResourceRequest : AsyncOperation
    {
        internal string m_Path;
        internal Type m_Type;

        protected virtual Object GetResult()
        {
            return Resources.Load(m_Path, m_Type);
        }

        public Object asset { get { return GetResult(); } }

        public ResourceRequest() { }

        protected ResourceRequest(IntPtr ptr) : base(ptr)
        { }

        new internal static class BindingsMarshaller
        {
            public static ResourceRequest ConvertToManaged(IntPtr ptr) => new ResourceRequest(ptr);
        }
    }

    [NativeHeader("Runtime/Export/Resources/Resources.bindings.h")]
    [NativeHeader("Runtime/Misc/ResourceManagerUtility.h")]
    internal static partial class ResourcesAPIInternal
    {
        [TypeInferenceRule(TypeInferenceRules.ArrayOfTypeReferencedByFirstArgument)]
        [FreeFunction("Resources_Bindings::FindObjectsOfTypeAll")]
        [return: UnityMarshalAs(NativeType.ScriptingObjectPtr)]
        public extern static Object[] FindObjectsOfTypeAll(Type type);

        [FreeFunction("GetShaderNameRegistry().FindShader")]
        public extern static Shader FindShaderByName(string name);

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedBySecondArgument)]
        [FreeFunction("Resources_Bindings::Load", ThrowsException = true)]
        public extern static Object Load(string path, [NotNull] Type systemTypeInstance);

        [FreeFunction("Resources_Bindings::LoadAll", ThrowsException = true)]
        public extern static Object[] LoadAll([NotNull] string path, [NotNull] Type systemTypeInstance);

        [FreeFunction("Resources_Bindings::GetAllPaths")]
        public extern static string[] GetAllPaths([NotNull] string path);

        [FreeFunction("Resources_Bindings::LoadAsyncInternal")]
        extern internal static ResourceRequest LoadAsyncInternal(string path, Type type);

        [FreeFunction("Scripting::UnloadAssetFromScripting")]
        public extern static void UnloadAsset(Object assetToUnload);

        // Used by Entities to register EntityIds as roots during AssetGC
        internal static partial class EntitiesAssetGC
        {
            [FreeFunction("Resources_Bindings::MarkEntityIdsAsRoot")]
            internal extern static void MarkEntityIdsAsRoot(IntPtr entityIds, int count, IntPtr state);

            internal delegate void AdditionalRootsHandlerDelegate(IntPtr state);
            [AutoStaticsCleanupOnCodeReload]
            internal static AdditionalRootsHandlerDelegate AdditionalRootsHandler;

            internal static void RegisterAdditionalRootsHandler(AdditionalRootsHandlerDelegate newAdditionalRootsHandler)
            {
                AdditionalRootsHandler += newAdditionalRootsHandler;
            }

            [RequiredByNativeCode]
            private static unsafe void GetAdditionalRoots(IntPtr state)
            {
                var entitiesRoots = new UnsafeList<EntityId>(256, Allocator.Temp);
                Unity.Entities.UnityObjectRefUtility.CollectAssetGarbageCollectionRoots(&entitiesRoots);
                MarkEntityIdsAsRoot((IntPtr)entitiesRoots.Ptr, entitiesRoots.Length, state);
                entitiesRoots.Dispose();
                AdditionalRootsHandler?.Invoke(state);
            }
        }
    }

    public partial class ResourcesAPI
    {
        [NoAutoStaticsCleanup]
        static readonly ResourcesAPI s_DefaultAPI = new ResourcesAPI(); // default fallback instance, never a user subclass; safe to persist across code reload
        // Internal code must use ActiveAPI over overrideAPI to properly fallback to default api handling
        internal static ResourcesAPI ActiveAPI => overrideAPI ?? s_DefaultAPI;

        [AutoStaticsCleanupOnCodeReload]
        public static ResourcesAPI overrideAPI { get; set; }

        protected internal ResourcesAPI() {}
        protected internal virtual Object[] FindObjectsOfTypeAll(Type systemTypeInstance) => ResourcesAPIInternal.FindObjectsOfTypeAll(systemTypeInstance);
        protected internal virtual Shader FindShaderByName(string name) => ResourcesAPIInternal.FindShaderByName(name);
        protected internal virtual Object Load(string path, Type systemTypeInstance) => ResourcesAPIInternal.Load(path, systemTypeInstance);
        protected internal virtual Object[] LoadAll(string path, Type systemTypeInstance) => ResourcesAPIInternal.LoadAll(path, systemTypeInstance);
        protected internal virtual ResourceRequest LoadAsync(string path, Type systemTypeInstance)
        {
            var req = ResourcesAPIInternal.LoadAsyncInternal(path, systemTypeInstance);
            req.m_Path = path;
            req.m_Type = systemTypeInstance;
            return req;
        }

        protected internal virtual void UnloadAsset(Object assetToUnload) => ResourcesAPIInternal.UnloadAsset(assetToUnload);
    }

    // The Resources class allows you to find and access Objects including assets.
    [NativeHeader("Runtime/Export/Resources/Resources.bindings.h")]
    [NativeHeader("Runtime/Misc/ResourceManagerUtility.h")]
    public sealed partial class Resources
    {
        internal static T[] ConvertObjects<T>(Object[] rawObjects) where T : Object
        {
            if (rawObjects == null) return null;
            T[] typedObjects = new T[rawObjects.Length];
            for (int i = 0; i < typedObjects.Length; i++)
                typedObjects[i] = (T)rawObjects[i];
            return typedObjects;
        }

        public static Object[] FindObjectsOfTypeAll(Type type)
        {
            return ResourcesAPI.ActiveAPI.FindObjectsOfTypeAll(type);
        }

        public static T[] FindObjectsOfTypeAll<T>() where T : Object
        {
            return ConvertObjects<T>(FindObjectsOfTypeAll(typeof(T)));
        }

        // Loads an asset stored at /path/ in a Resources folder.

        public static Object Load(string path)
        {
            return Load(path, typeof(Object));
        }

        public static T Load<T>(string path) where T : Object
        {
            return (T)Load(path, typeof(T));
        }

        public static Object Load(string path, Type systemTypeInstance)
        {
            return ResourcesAPI.ActiveAPI.Load(path, systemTypeInstance);
        }

        public static ResourceRequest LoadAsync(string path)
        {
            return LoadAsync(path, typeof(Object));
        }

        public static ResourceRequest LoadAsync<T>(string path) where T : Object
        {
            return LoadAsync(path, typeof(T));
        }

        public static ResourceRequest LoadAsync(string path, Type type)
        {
            return ResourcesAPI.ActiveAPI.LoadAsync(path, type);
        }

        // Loads all assets in a folder or file at /path/ in a Resources folder.
        public static Object[] LoadAll(string path, Type systemTypeInstance)
        {
            return ResourcesAPI.ActiveAPI.LoadAll(path, systemTypeInstance);
        }

        // Loads all assets in a folder or file at /path/ in a Resources folder.

        public static Object[] LoadAll(string path)
        {
            return LoadAll(path, typeof(Object));
        }

        public static T[] LoadAll<T>(string path) where T : Object
        {
            return ConvertObjects<T>(LoadAll(path, typeof(T)));
        }

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedByFirstArgument)]
        [FreeFunction("GetScriptingBuiltinResource", ThrowsException = true)]
        extern public static Object GetBuiltinResource([NotNull] Type type, string path);

        public static T GetBuiltinResource<T>(string path) where T : Object
        {
            return (T)GetBuiltinResource(typeof(T), path);
        }

        // Unloads /assetToUnload/ from memory.
        public static void UnloadAsset(Object assetToUnload)
        {
            ResourcesAPI.ActiveAPI.UnloadAsset(assetToUnload);
        }

        [FreeFunction("Scripting::UnloadAssetFromScripting")]
        extern static void UnloadAssetImplResourceManager(Object assetToUnload);

        // Unloads assets that are not used.
        [FreeFunction("Resources_Bindings::UnloadUnusedAssets")]
        extern public static AsyncOperation UnloadUnusedAssets();

        public static Object EntityIdToObject(EntityId entityId)
        {
            if (DataComponentWrapperStore.IsDataComponentId(entityId))
                return Object.DoesDataComponentExist(entityId) ? DataComponentWrapperStore.GetOrCreate(entityId) : null;
            return EntityIdToObjectInternal(entityId);
        }

        [FreeFunction("Resources_Bindings::EntityIdToObject")]
        extern static Object EntityIdToObjectInternal(EntityId entityId);

        [Obsolete("InstanceIDToObject is obsolete. Use EntityIdToObject instead.", true)]
        public static Object InstanceIDToObject(int instanceID)
        {
            return EntityIdToObject(instanceID);
        }

        [FreeFunction("Resources_Bindings::IsInstanceLoaded")]
        internal extern static bool IsObjectLoaded(EntityId entityId);

        internal static bool IsInstanceLoaded(EntityId entityId)
        {
            return IsObjectLoaded(entityId);
        }

        [FreeFunction("Resources_Bindings::EntityIdToObjectArray", IsThreadSafe = true)]
        extern private static void EntityIdToObjectArray(IntPtr entityIds, int instanceCount, [Out, NotNull] Object[] objects);

        internal static unsafe void EntityIdToObjectArray(NativeArray<EntityId> entityIds, Object[] objects)
        {
            if (!entityIds.IsCreated)
                throw new ArgumentException("NativeArray is uninitialized", nameof(entityIds));
            if (objects == null)
                throw new ArgumentNullException(nameof(objects));
            if (objects.Length < entityIds.Length)
                throw new ArgumentException("Output array is too small.", nameof(objects));

            if (entityIds.Length == 0)
                return;

            EntityIdToObjectArray((IntPtr)entityIds.GetUnsafeReadOnlyPtr(), entityIds.Length, objects);
        }

        [FreeFunction("Resources_Bindings::EntityIdToObjectList", IsThreadSafe = true)]
        extern private static void EntityIdsToObjectList(IntPtr entityIds, int instanceCount, [Out,NotNull] List<Object> objects);

        public static unsafe void EntityIdsToObjectList(NativeArray<EntityId> entityIds, List<Object> objects)
        {
            if (!entityIds.IsCreated)
                throw new ArgumentException("NativeArray is uninitialized", nameof(entityIds));
            if (objects == null)
                throw new ArgumentNullException(nameof(objects));
            if (entityIds.Length == 0)
            {
                objects.Clear();
                return;
            }
            EntityIdsToObjectList((IntPtr)entityIds.GetUnsafeReadOnlyPtr(), entityIds.Length, objects);
        }

        [Obsolete("InstanceIDToObjectList is obsolete. Use EntityIdsToObjectList instead.", true)]
        public static unsafe void InstanceIDToObjectList(NativeArray<int> instanceIDs, List<Object> objects) => throw new NotImplementedException("InstanceIDToObjectList is deprecated. Use InstanceIDToObjectList instead.");

        [FreeFunction("Resources_Bindings::EntityIdsToValidArray", IsThreadSafe = true)]
        private static extern unsafe void EntityIdsToValidArray_Internal(IntPtr entityIds, int instanceCount, IntPtr validArray, int validArrayCount);

        [FreeFunction("Resources_Bindings::DoesObjectWithEntityIdExist", IsThreadSafe = true)]
        public static extern bool EntityIdIsValid(EntityId entityId);

        [Obsolete("InstanceIDIsValid is obsolete. Use EntityIdIsValid instead.", true)]
        public static bool InstanceIDIsValid(int instanceId)
        {
            return EntityIdIsValid(instanceId);
        }

        [Obsolete("InstanceIDsToValidArray is obsolete. Use EntityIdsToValidArray instead.", true)]
        public static unsafe void InstanceIDsToValidArray(NativeArray<int> instanceIDs, NativeArray<bool> validArray) => throw new NotImplementedException("InstanceIDsToValidArray is deprecated. Use InstanceIDsToValidArray instead.");
        public static unsafe void EntityIdsToValidArray(NativeArray<EntityId> entityIDs, NativeArray<bool> validArray)
        {
            if (!entityIDs.IsCreated)
                throw new ArgumentException("NativeArray is uninitialized", nameof(entityIDs));
            if (!validArray.IsCreated)
                throw new ArgumentException("NativeArray is uninitialized", nameof(validArray));
            if (entityIDs.Length != validArray.Length)
                throw new ArgumentException("Size mismatch! Both arrays must be the same length.");
            if(entityIDs.Length == 0)
                return;

            EntityIdsToValidArray_Internal((IntPtr)entityIDs.GetUnsafeReadOnlyPtr(), entityIDs.Length, (IntPtr)validArray.GetUnsafePtr(), validArray.Length);
        }

        [Obsolete("InstanceIDsToValidArray is obsolete. Use EntityIdsToValidArray instead.", true)]
        public static unsafe void InstanceIDsToValidArray(ReadOnlySpan<int> instanceIDs, Span<bool> validArray) =>
            throw new NotImplementedException("InstanceIDsToValidArray is deprecated. Use InstanceIDsToValidArray instead.");

        public static unsafe void EntityIdsToValidArray(ReadOnlySpan<EntityId> entityIds, Span<bool> validArray)
        {
            if(entityIds.Length != validArray.Length)
                throw new ArgumentException("Size mismatch! Both arrays must be the same length.");
            if(entityIds.Length == 0)
                return;

            fixed(EntityId* entityIdsPtr = entityIds)
            fixed(bool* validArrayPtr = validArray)
            {
                EntityIdsToValidArray_Internal((IntPtr)entityIdsPtr, entityIds.Length, (IntPtr)validArrayPtr, validArray.Length);
            }
        }
    }
}
