// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Collections;
using System.Collections.Generic;
using UnityEngineInternal;
using UnityEngine.SceneManagement;
using UnityEngine.Bindings;
using UnityEngine.Scripting;
using uei = UnityEngine.Internal;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;


namespace UnityEngine
{
    [ExcludeFromPreset]
    [UsedByNativeCode]
    [global::UnityEngine.NativeClass("GameObject", PersistentTypeId = 1)]
    [NativeHeader("Runtime/Export/Scripting/GameObject.bindings.h")]
    public sealed partial class GameObject : Object
    {
        [FreeFunction("GameObjectBindings::CreatePrimitive")]
        public extern static GameObject CreatePrimitive(PrimitiveType type);

        [System.Security.SecuritySafeCritical]
        public unsafe T GetComponent<T>()
        {
            if (typeof(T).IsValueType)
            {
                VerifyComponentTypeArgument<T>();
                return default;
            }
            var component = GetComponentFastPath(typeof(T));
            // Because there is no constraint on T, a user could pass a value type that is larger than a reference
            // If so we need to ensure that the ref we pass to UnsafeUtility.As is larger enough so we don't read
            // random stack data. In that case we can assume that component will null, so we will return a zero'd T
            var tuple = (component, default(T));
            return UnsafeUtility.As<Component, T>(ref tuple.component);
        }

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedByFirstArgument)]
        [FreeFunction(Name = "GameObjectBindings::GetComponentFromType", HasExplicitThis = true, ThrowsException = true)]
        public extern Component GetComponent(Type type);

        [FreeFunction(Name = "GameObjectBindings::GetComponentFastPath", HasExplicitThis = true, ThrowsException = true)]
        internal extern Component GetComponentFastPath(Type type);

        [FreeFunction(Name = "Scripting::GetScriptingWrapperOfComponentOfGameObject", HasExplicitThis = true)]
        internal extern Component GetComponentByName(string type);

        [FreeFunction(Name = "Scripting::GetScriptingWrapperOfComponentOfGameObjectWithCase", HasExplicitThis = true)]
        internal extern Component GetComponentByNameWithCase(string type, bool caseSensitive);

        public Component GetComponent(string type)
        {
            return GetComponentByName(type);
        }

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedByFirstArgument)]
        [FreeFunction(Name = "GameObjectBindings::GetComponentInChildren", HasExplicitThis = true, ThrowsException = true)]
        public extern Component GetComponentInChildren(Type type, bool includeInactive);

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedByFirstArgument)]
        public Component GetComponentInChildren(Type type)
        {
            return GetComponentInChildren(type, false);
        }

        [uei.ExcludeFromDocs]
        public T GetComponentInChildren<T>()
        {
            bool includeInactive = false;
            return GetComponentInChildren<T>(includeInactive);
        }

        public T GetComponentInChildren<T>([uei.DefaultValue("false")] bool includeInactive)
        {
            if (typeof(T).IsValueType)
            {
                VerifyComponentTypeArgument<T>();
                return default;
            }
            return (T)(object)GetComponentInChildren(typeof(T), includeInactive);
        }

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedByFirstArgument)]
        [FreeFunction(Name = "GameObjectBindings::GetComponentInParent", HasExplicitThis = true, ThrowsException = true)]
        public extern Component GetComponentInParent(Type type, bool includeInactive);

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedByFirstArgument)]
        public Component GetComponentInParent(Type type)
        {
            return GetComponentInParent(type, false);
        }

        [uei.ExcludeFromDocs]
        public T GetComponentInParent<T>()
        {
            bool includeInactive = false;
            return GetComponentInParent<T>(includeInactive);
        }

        public T GetComponentInParent<T>([uei.DefaultValue("false")] bool includeInactive)
        {
            if (typeof(T).IsValueType)
            {
                VerifyComponentTypeArgument<T>();
                return default;
            }
            return (T)(object)GetComponentInParent(typeof(T), includeInactive);
        }

        [FreeFunction(Name = "GameObjectBindings::GetComponentsInternal", HasExplicitThis = true, ThrowsException = true)]
        private extern System.Array GetComponentsInternal(Type type, bool useSearchTypeAsArrayReturnType, bool recursive, bool includeInactive, bool reverse);

        // T may be an interface; native code fills the list as a List<Component>.
        [FreeFunction(Name = "GameObjectBindings::GetComponentsForListInternal", HasExplicitThis = true, ThrowsException = true)]
        private extern void GetComponentsForListInternal<T>(Type type, bool recursive, bool includeInactive, bool reverse,
            [Out][UnityMarshalAs(NativeType.MarshalAsType, MarshalAsType = typeof(List<Component>))] List<T> resultList);

        public Component[] GetComponents(Type type)
        {
            if (CanFindDataComponents(type))
                return GetComponentsByEntityId(type, false, true, false);
            return (Component[])GetComponentsInternal(type, false, false, true, false);
        }

        // The native array can't hold data components; a struct type may be one, and Component lists them
        static bool CanFindDataComponents(Type type) => type != null && (type.IsValueType || type == typeof(Component));

        // Returned as one array; C# resolves each id, so it can hold data components
        [FreeFunction(Name = "GameObjectBindings::GetComponentsByEntityId", HasExplicitThis = true, ThrowsException = true)]
        extern Component[] GetComponentsByEntityId(Type type, bool recursive, bool includeInactive, bool reverse);

        public T[] GetComponents<T>()
        {
            VerifyComponentTypeArgument<T>();
            // Not CanFindDataComponents: a struct T can't hold a wrapper
            if (typeof(T) == typeof(Component))
                return (T[])(object)GetComponentsByEntityId(typeof(Component), false, true, false);
            return (T[])GetComponentsInternal(typeof(T), true, false, true, false);
        }

        public void GetComponents(Type type, List<Component> results)
        {
            GetComponentsForListInternal<Component>(type, false, true, false, results);
        }

        public void GetComponents<T>(List<T> results)
        {
            if (RejectValueTypeListArgument(results))
                return;
            GetComponentsForListInternal(typeof(T), false, true, false, results);
        }

        [uei.ExcludeFromDocs]
        public Component[] GetComponentsInChildren(Type type)
        {
            bool includeInactive = false;
            return GetComponentsInChildren(type, includeInactive);
        }

        public Component[] GetComponentsInChildren(Type type, [uei.DefaultValue("false")] bool includeInactive)
        {
            if (CanFindDataComponents(type))
                return GetComponentsByEntityId(type, true, includeInactive, false);
            return (Component[])GetComponentsInternal(type, false, true, includeInactive, false);
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive)
        {
            VerifyComponentTypeArgument<T>();
            if (typeof(T) == typeof(Component))
                return (T[])(object)GetComponentsByEntityId(typeof(Component), true, includeInactive, false);
            return (T[])GetComponentsInternal(typeof(T), true, true, includeInactive, false);
        }

        public void GetComponentsInChildren<T>(bool includeInactive, List<T> results)
        {
            if (RejectValueTypeListArgument(results))
                return;
            GetComponentsForListInternal(typeof(T), true, includeInactive, false, results);
        }

        public T[] GetComponentsInChildren<T>()
        {
            return GetComponentsInChildren<T>(false);
        }

        public void GetComponentsInChildren<T>(List<T> results)
        {
            GetComponentsInChildren<T>(false, results);
        }

        [uei.ExcludeFromDocs]
        public Component[] GetComponentsInParent(Type type)
        {
            bool includeInactive = false;
            return GetComponentsInParent(type, includeInactive);
        }

        public Component[] GetComponentsInParent(Type type, [uei.DefaultValue("false")] bool includeInactive)
        {
            if (CanFindDataComponents(type))
                return GetComponentsByEntityId(type, true, includeInactive, true);
            return (Component[])GetComponentsInternal(type, false, true, includeInactive, true);
        }

        public void GetComponentsInParent<T>(bool includeInactive, List<T> results)
        {
            if (RejectValueTypeListArgument(results))
                return;
            GetComponentsForListInternal(typeof(T), true, includeInactive, true, results);
        }

        public T[] GetComponentsInParent<T>(bool includeInactive)
        {
            VerifyComponentTypeArgument<T>();
            if (typeof(T) == typeof(Component))
                return (T[])(object)GetComponentsByEntityId(typeof(Component), true, includeInactive, true);
            return (T[])GetComponentsInternal(typeof(T), true, true, includeInactive, true);
        }

        public T[] GetComponentsInParent<T>()
        {
            return GetComponentsInParent<T>(false);
        }

        // The native check accepts a data component struct, but a generic T can't hold its wrapper
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void VerifyComponentTypeArgument<T>()
        {
            if (typeof(T).IsValueType)
                ThrowValueTypeComponentArgument(typeof(T));
        }

        // Also in Players: native code would write a data component's wrapper into the list's struct array
        internal static bool RejectValueTypeListArgument<T>(List<T> results)
        {
            if (!typeof(T).IsValueType)
                return false;
            VerifyComponentTypeArgument<T>();
            results?.Clear();
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ThrowValueTypeComponentArgument(Type type)
        {
            throw new ArgumentException($"GetComponent requires that the requested component '{type.Name}' derives from MonoBehaviour or Component or is an interface.");
        }

        [System.Security.SecuritySafeCritical]
        public unsafe bool TryGetComponent<T>(out T component)
        {
            if (typeof(T).IsValueType)
            {
                VerifyComponentTypeArgument<T>();
                // As `component != null` below, which is always true for a struct
                component = default;
                return true;
            }
            var componentFound = TryGetComponentFastPath(typeof(T));
            // Because there is no constraint on T, a user could pass a value type that is larger than a reference
            // If so we need to ensure that the ref we pass to UnsafeUtility.As is larger enough so we don't read
            // random stack data. In that case we can assume that component will null, so we will return a zero'd T
            var tuple = (componentFound, default(T));
            component = UnsafeUtility.As<Component, T>(ref tuple.componentFound);
            return component != null;

        }

        public bool TryGetComponent(Type type, out Component component)
        {
            component = TryGetComponentInternal(type);
            return component != null;
        }

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedByFirstArgument)]
        [FreeFunction(Name = "GameObjectBindings::TryGetComponentFromType", HasExplicitThis = true, ThrowsException = true)]
        internal extern Component TryGetComponentInternal(Type type);

        [FreeFunction(Name = "GameObjectBindings::TryGetComponentFastPath", HasExplicitThis = true, ThrowsException = true)]
        internal extern Component TryGetComponentFastPath(Type type);

        public static GameObject FindWithTag(string tag)
        {
            return FindGameObjectWithTag(tag);
        }

        [FreeFunction(Name = "GameObjectBindings::FindGameObjectsWithTagForListInternal", ThrowsException = true)]
        private static extern void FindGameObjectsWithTagForListInternal(string tag, [Out, NotNull] List<GameObject> results);

        public static void FindGameObjectsWithTag(string tag, List<GameObject> results)
        {
            FindGameObjectsWithTagForListInternal(tag, results);
        }

        public void SendMessageUpwards(string methodName, SendMessageOptions options)
        {
            SendMessageUpwards(methodName, null, options);
        }

        public void SendMessage(string methodName, SendMessageOptions options)
        {
            SendMessage(methodName, null, options);
        }

        public void BroadcastMessage(string methodName, SendMessageOptions options)
        {
            BroadcastMessage(methodName, null, options);
        }

        [FreeFunction(Name = "MonoAddComponent", HasExplicitThis = true)]
        internal extern Component AddComponentInternal(string className);

        [FreeFunction(Name = "MonoAddComponentWithType", HasExplicitThis = true)]
        private extern Component Internal_AddComponentWithType(Type componentType);

        [TypeInferenceRule(TypeInferenceRules.TypeReferencedByFirstArgument)]
        public Component AddComponent(Type componentType)
        {
            return Internal_AddComponentWithType(componentType);
        }

        public T AddComponent<T>() where T : Component
        {
            return AddComponent(typeof(T)) as T;
        }

        public extern int GetComponentCount();

        [FreeFunction(Name = "GameObjectBindings::QueryComponentAtIndex", HasExplicitThis = true)]
        internal extern Component QueryComponentAtIndex(int index);

        public Component GetComponentAtIndex(int index)
        {
            if (index < 0 || index >= GetComponentCount()) throw new ArgumentOutOfRangeException(nameof(index), "Valid range is 0 to GetComponentCount() - 1.");
            return QueryComponentAtIndex(index);
        }

        public T GetComponentAtIndex<T>(int index) where T : Component
        {
            T component = (T)GetComponentAtIndex(index);
            if(component == null) throw new InvalidCastException();
            return component;
        }

        public extern int GetComponentIndex([AcceptsDataComponent] Component component);


        public extern Transform transform
        {
            [FreeFunction("GameObjectBindings::GetTransform", HasExplicitThis = true)]
            get;
        }

        public extern TransformHandle transformHandle
        {
            [FreeFunction("GameObjectBindings::GetTransformHandle", HasExplicitThis = true)]
            get;
        }

        public extern int layer { get; set; }

        [NativeMethod(Name = "SetSelfActive")]
        public extern void SetActive(bool value);

        public extern bool activeSelf
        {
            [NativeMethod(Name = "IsSelfActive")]
            get;
        }

        public extern bool activeInHierarchy
        {
            [NativeMethod(Name = "IsActive")]
            get;
        }

        public extern bool isStatic
        {
            [NativeMethod(Name = "GetIsStaticDeprecated")]
            get;
            [NativeMethod(Name = "SetIsStaticDeprecated")]
            set;
        }


        internal extern bool isStaticBatchable
        {
            [NativeMethod(Name = "IsStaticBatchable")]
            get;
        }

        public extern string tag
        {
            [FreeFunction("GameObjectBindings::GetTag", HasExplicitThis = true)]
            get;
            [FreeFunction("GameObjectBindings::SetTag", HasExplicitThis = true)]
            set;
        }

        public bool CompareTag(string tag) => CompareTag_Internal(tag);
        public bool CompareTag(TagHandle tag) => CompareTagHandle_Internal(tag);

        [FreeFunction(Name = "GameObjectBindings::CompareTag", HasExplicitThis = true)]
        private extern bool CompareTag_Internal(string tag);

        [FreeFunction(Name = "GameObjectBindings::CompareTagHandle", HasExplicitThis = true)]
        private extern bool CompareTagHandle_Internal(TagHandle tag);

        [FreeFunction(Name = "GameObjectBindings::FindGameObjectWithTag", ThrowsException = true)]
        public static extern GameObject FindGameObjectWithTag(string tag);

        [FreeFunction(Name = "GameObjectBindings::FindGameObjectsWithTag", ThrowsException = true)]
        public static extern GameObject[] FindGameObjectsWithTag(string tag);

        [FreeFunction(Name = "Scripting::SendScriptingMessageUpwards", HasExplicitThis = true)]
        extern public void SendMessageUpwards(string methodName, [uei.DefaultValue("null")] object value, [uei.DefaultValue("SendMessageOptions.RequireReceiver")] SendMessageOptions options);

        [uei.ExcludeFromDocs]
        public void SendMessageUpwards(string methodName, object value)
        {
            SendMessageOptions options = SendMessageOptions.RequireReceiver;
            SendMessageUpwards(methodName, value, options);
        }

        [uei.ExcludeFromDocs]
        public void SendMessageUpwards(string methodName)
        {
            SendMessageOptions options = SendMessageOptions.RequireReceiver;
            object value = null;
            SendMessageUpwards(methodName, value, options);
        }

        [FreeFunction(Name = "Scripting::SendScriptingMessage", HasExplicitThis = true)]
        extern public void SendMessage(string methodName, [uei.DefaultValue("null")] object value, [uei.DefaultValue("SendMessageOptions.RequireReceiver")] SendMessageOptions options);

        [uei.ExcludeFromDocs]
        public void SendMessage(string methodName, object value)
        {
            SendMessageOptions options = SendMessageOptions.RequireReceiver;
            SendMessage(methodName, value, options);
        }

        [uei.ExcludeFromDocs]
        public void SendMessage(string methodName)
        {
            SendMessageOptions options = SendMessageOptions.RequireReceiver;
            object value = null;
            SendMessage(methodName, value, options);
        }

        [FreeFunction(Name = "Scripting::BroadcastScriptingMessage", HasExplicitThis = true)]
        extern public void BroadcastMessage(string methodName, [uei.DefaultValue("null")] object parameter, [uei.DefaultValue("SendMessageOptions.RequireReceiver")] SendMessageOptions options);

        [uei.ExcludeFromDocs]
        public void BroadcastMessage(string methodName, object parameter)
        {
            SendMessageOptions options = SendMessageOptions.RequireReceiver;
            BroadcastMessage(methodName, parameter, options);
        }

        [uei.ExcludeFromDocs]
        public void BroadcastMessage(string methodName)
        {
            SendMessageOptions options = SendMessageOptions.RequireReceiver;
            object parameter = null;
            BroadcastMessage(methodName, parameter, options);
        }

        public GameObject(string name)
        {
            Unity.Entities.GameObjectComponentStoreBridge.CheckGameObjectCreationAllowed();
            Internal_CreateGameObject(this, name);
        }

        internal GameObject(global::UnityEngine.EntityId id) : base(id) {}

        public GameObject()
        {
            Unity.Entities.GameObjectComponentStoreBridge.CheckGameObjectCreationAllowed();
            Internal_CreateGameObject(this, null);
        }

        public GameObject(string name, params Type[] components)
        {
            Unity.Entities.GameObjectComponentStoreBridge.CheckGameObjectCreationAllowed();
            Internal_CreateGameObject(this, name);
            foreach (Type t in components)
                AddComponent(t);
        }

        // [Writable]: native binds this object as the wrapper before adding the Transform, so callbacks that run
        // while the component is added (e.g. ObjectFactory.componentWasAdded) see this instance as the GameObject.
        [FreeFunction(Name = "GameObjectBindings::Internal_CreateGameObject")]
        static extern void Internal_CreateGameObject([Writable] GameObject self, string name);

        [FreeFunction(Name = "GameObjectBindings::Find")]
        public static extern GameObject Find(string name);

        [FreeFunction(Name = "GameObjectBindings::SetGameObjectsActiveByEntityId")]
        extern private static void SetGameObjectsActive(IntPtr entityIds, int instanceCount, bool active);

        [Obsolete("Obsolete. Please use GameObject.SetGameObjectsActive(NativeArray<EntityId>, bool) instead.", true)]
        public static unsafe void SetGameObjectsActive(NativeArray<int> instanceIDs, bool active)
            => throw new NotImplementedException("Please use SetGameObjectsActive(NativeArray<EntityId>, bool) instead.");

        public static unsafe void SetGameObjectsActive(NativeArray<EntityId> entityIds, bool active)
        {
            if (!entityIds.IsCreated)
                throw new ArgumentException("NativeArray is uninitialized", nameof(entityIds));

            if (entityIds.Length == 0)
                return;

            SetGameObjectsActive((IntPtr)entityIds.GetUnsafeReadOnlyPtr(), entityIds.Length, active);
        }

        [Obsolete("Obsolete. Please use GameObject.SetGameObjectsActive(ReadOnlySpan<EntityId>, bool) instead.", true)]
        public static unsafe void SetGameObjectsActive(ReadOnlySpan<int> instanceIDs, bool active) => throw new NotImplementedException("Deprecated. Please use SetGameObjectsActive(ReadOnlySpan<EntityId>, bool) instead.");

        public static unsafe void SetGameObjectsActive(ReadOnlySpan<EntityId> entityIds, bool active)
        {
            if (entityIds.Length == 0)
                return;

            fixed (EntityId* entityIdsPtr = entityIds)
            {
                SetGameObjectsActive((IntPtr)entityIdsPtr, entityIds.Length, active);
            }
        }

        [FreeFunction("GameObjectBindings::InstantiateGameObjectsByEntityId")]
        extern private static void InstantiateGameObjects(EntityId sourceEntityId, IntPtr newEntityIds, IntPtr newTransformEntityIds, int count, Scene destinationScene);

        [Obsolete("Obsolete. Please use GameObject.InstantiateGameObjects(EntityId, int, NativeArray<EntityId>, NativeArray<EntityId>, Scene) instead.", true)]
        public static unsafe void InstantiateGameObjects(int sourceInstanceID, int count, NativeArray<int> newInstanceIDs, NativeArray<int> newTransformInstanceIDs, Scene destinationScene = default)
            => throw new NotImplementedException("Deprecated. Please use GameObject.InstantiateGameObjects(EntityId, int, NativeArray<EntityId>, NativeArray<EntityId>, Scene) instead.");

        public static unsafe void InstantiateGameObjects(EntityId sourceEntityId, int count, NativeArray<EntityId> newEntityIds, NativeArray<EntityId> newTransformEntityIds, Scene destinationScene = default)
        {
            if (!newEntityIds.IsCreated)
                throw new ArgumentException("NativeArray is uninitialized", nameof(newEntityIds));
            if (!newTransformEntityIds.IsCreated)
                throw new ArgumentException("NativeArray is uninitialized", nameof(newTransformEntityIds));
            if (count == 0)
                return;
            if ((count != newEntityIds.Length) || (count != newTransformEntityIds.Length))
                throw new ArgumentException("Size mismatch! Both arrays must already be the size of count.");

            InstantiateGameObjects(sourceEntityId, (IntPtr)newEntityIds.GetUnsafeReadOnlyPtr(), (IntPtr)newTransformEntityIds.GetUnsafeReadOnlyPtr(), newEntityIds.Length, destinationScene);
        }

        [FreeFunction(Name = "GameObjectBindings::GetSceneByEntityId")]
        static extern Scene GetSceneInternal(EntityId entityId);
        public static Scene GetScene(EntityId entityId) => GetSceneInternal(entityId);

        public extern Scene scene
        {
            [FreeFunction("GameObjectBindings::GetScene", HasExplicitThis = true)]
            get;
        }

        public extern ulong sceneCullingMask
        {
            [FreeFunction(Name = "GameObjectBindings::GetSceneCullingMask", HasExplicitThis = true)]
            get;
        }

        [FreeFunction(Name = "GameObjectBindings::CalculateBounds", HasExplicitThis = true)]
        internal extern Bounds CalculateBounds();

        internal extern int IsMarkedVisible();

        public GameObject gameObject { get { return this; } }

        public extern bool IsDestroying();
    }
}
