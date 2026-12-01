// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Loading;
using System.Collections.Generic;
using UnityEngine.Bindings;

namespace UnityEngine.SceneManagement
{
    [System.Serializable]
    public partial struct Scene
    {
        internal enum LoadingState
        {
            NotLoaded = 0,
            Loading = 1,
            Loaded = 2,
            Unloading = 3
        }

        internal Scene(SceneHandle handle) { m_Handle = handle; }

        [SerializeField]
        [HideInInspector]
        private SceneHandle m_Handle;

        public SceneHandle handle { get { return m_Handle; } }

        internal Scene.LoadingState loadingState
        {
            get { return GetLoadingStateInternal(handle); }
        }

        internal GUID guid
        {
            get { return GetGUIDInternal(handle); }
        }

        /// <summary>
        /// The <see cref="Unity.Loading.LoadableSceneId"/> that identifies this scene's source asset, or an invalid id if not from built content.
        /// </summary>
        public LoadableSceneId loadableSceneId
        {
            get { return GetLoadableSceneIdInternal(handle); }
        }

        public bool IsValid()
        {
            return IsValidInternal(handle);
        }

        public string path
        {
            get { return GetPathInternal(handle); }
        }

        public string name
        {
            get { return GetNameInternal(handle); }
            set { SetNameInternal(handle, value); }
        }

        public bool isLoaded
        {
            get { return GetIsLoadedInternal(handle); }
        }

        public int buildIndex
        {
            get { return GetBuildIndexInternal(handle); }
        }

        public bool isDirty
        {
            get { return GetIsDirtyInternal(handle); }
        }

        internal int dirtyID
        {
            get { return GetDirtyID(handle); }
        }

        public int rootCount
        {
            get { return GetRootCountInternal(handle); }
        }

        public bool isSubScene
        {
            get { return IsSubScene(handle); }
            set { SetIsSubScene(handle, value); }
        }

        // The World holding the entity whose id is the scene's handle. Default when no World holds it.
        [VisibleToOtherModules]
        internal Unity.Entities.WorldUnmanaged GetWorld()
        {
            var entityId = handle.ToEntityId();
            var entity = Unity.Collections.LowLevel.Unsafe.UnsafeUtility.As<EntityId, Unity.Entities.Entity>(ref entityId);
            return Unity.Entities.GlobalEntityManager.Exists(entity) ? Unity.Entities.GlobalEntityManager.GetWorldUnmanaged(entity) : default;
        }

        internal static unsafe void AttachScenesWithoutWorld(Unity.Entities.WorldUnmanaged world) =>
            AttachScenesWithoutWorld(&world);

        internal EntityId defaultParent
        {
            get => GetDefaultParent(handle);
            set => SetDefaultParent(handle, value);
        }

        private bool ValidateGetRootGameObjects()
        {
            if (!IsValid())
                throw new System.ArgumentException("The scene is invalid.");

            if (!Application.isPlaying && !isLoaded)
                throw new System.ArgumentException("The scene is not loaded.");

            if (rootCount == 0)
                return false;

            return true;
        }

        public GameObject[] GetRootGameObjects()
        {
            if (!ValidateGetRootGameObjects())
                return Array.Empty<GameObject>();

            GameObject[] rootGameObjects = new GameObject[rootCount];
            GetRootGameObjectsInternalArray(handle, rootGameObjects);
            return rootGameObjects;
        }

        public void GetRootGameObjects(List<GameObject> rootGameObjects)
        {
            if (!ValidateGetRootGameObjects())
                return;

            GetRootGameObjectsInternalList(handle, rootGameObjects);
        }

        public static bool operator==(Scene lhs, Scene rhs)
        {
            return lhs.handle == rhs.handle;
        }

        public static bool operator!=(Scene lhs, Scene rhs)
        {
            return lhs.handle != rhs.handle;
        }

        public override int GetHashCode()
        {
            return m_Handle.GetHashCode();
        }

        public override bool Equals(object other)
        {
            if (!(other is Scene))
                return false;

            Scene rhs = (Scene)other;
            return handle == rhs.handle;
        }

        internal void SetPathAndGuid(string path, GUID guid)
        {
            SetPathAndGUIDInternal(m_Handle, path, guid);
        }
    }
}
