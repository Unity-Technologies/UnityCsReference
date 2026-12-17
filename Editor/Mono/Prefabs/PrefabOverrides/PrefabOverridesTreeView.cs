// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using UnityEngine;
using System.Collections.Generic;
using Unity.Collections.LowLevel.Unsafe;
using UnityEditor.IMGUI.Controls;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using TreeView = UnityEditor.IMGUI.Controls.TreeView<UnityEngine.EntityId>;
using TreeViewItem = UnityEditor.IMGUI.Controls.TreeViewItem<UnityEngine.EntityId>;
using TreeViewUtility = UnityEditor.IMGUI.Controls.TreeViewUtility<UnityEngine.EntityId>;
using TreeViewState = UnityEditor.IMGUI.Controls.TreeViewState<UnityEngine.EntityId>;

namespace UnityEditor
{
    class PrefabOverridesTreeView : TreeView
    {
        PrefabOverrides m_AllModifications;
        string m_PrefabAssetPath { get; set; }
        GameObject m_PrefabInstanceRoot { get; set; }
        GameObject m_PrefabAssetRoot { get; set; }
        EntityId m_LastShownPreviewWindowRowID = EntityId.None;
        PrefabOverridesWindow m_Window;

        enum ToggleValue { FALSE, TRUE, MIXED }
        enum ItemType { PREFAB_OBJECT, ADDED_OBJECT, REMOVED_OBJECT }

        class PrefabOverridesTreeViewItem : TreeViewItem
        {
            public PrefabOverridesTreeViewItem(EntityId id, int depth, string displayName) : base(id, depth, displayName)
            {
            }

            public PrefabOverride singleModification;
            public Texture overlayIcon;

            public ToggleValue included { get; set; }
            public ItemType type
            {
                get { return m_Type; }
                set
                {
                    m_Type = value;

                    overlayIcon = null;
                    if (m_Type == ItemType.ADDED_OBJECT)
                        overlayIcon = EditorGUIUtility.IconContent("PrefabOverlayAdded Icon").image;
                    else if (m_Type == ItemType.REMOVED_OBJECT)
                        overlayIcon = EditorGUIUtility.IconContent("PrefabOverlayRemoved Icon").image;
                }
            }
            ItemType m_Type;

            public Object obj
            {
                get { return m_Obj; }
                set
                {
                    m_Obj = value;
                    icon = (m_Obj is GameObject) ? PrefabUtility.GetIconForGameObject((GameObject)m_Obj) : AssetPreview.GetMiniThumbnail(m_Obj);
                }
            }
            Object m_Obj;

            public string propertyPath { get; set; }
        }

        // Represents all possible modifications to a Prefab instance.
        class PrefabOverrides
        {
            List<ObjectOverride> m_ObjectOverrides = new List<ObjectOverride>();
            List<DataComponentOverride> m_DataComponentOverrides = new List<DataComponentOverride>();
            List<AddedDataComponent> m_AddedDataComponents = new List<AddedDataComponent>();
            List<RemovedDataComponent> m_RemovedDataComponents = new List<RemovedDataComponent>();
            List<AddedComponent> m_AddedComponents = new List<AddedComponent>();
            List<RemovedComponent> m_RemovedComponents = new List<RemovedComponent>();
            List<AddedGameObject> m_AddedGameObjects = new List<AddedGameObject>();
            List<RemovedGameObject> m_RemovedGameObjects = new List<RemovedGameObject>();

            public List<ObjectOverride> objectOverrides { get { return m_ObjectOverrides; } set { m_ObjectOverrides = value; } }
            public List<DataComponentOverride> dataComponentOverrides { get { return m_DataComponentOverrides; } set { m_DataComponentOverrides = value; } }
            public List<AddedDataComponent> addedDataComponents { get { return m_AddedDataComponents; } set { m_AddedDataComponents = value; } }
            public List<RemovedDataComponent> removedDataComponents { get { return m_RemovedDataComponents; } set { m_RemovedDataComponents = value; } }
            public List<AddedComponent> addedComponents { get { return m_AddedComponents; } set { m_AddedComponents = value; } }
            public List<RemovedComponent> removedComponents { get { return m_RemovedComponents; } set { m_RemovedComponents = value; } }
            public List<AddedGameObject> addedGameObjects { get { return m_AddedGameObjects; } set { m_AddedGameObjects = value; } }
            public List<RemovedGameObject> removedGameObjects { get { return m_RemovedGameObjects; } set { m_RemovedGameObjects = value; } }
        }

        static PrefabOverrides GetPrefabOverrides(GameObject prefabInstance, bool includeDefaultOverrides = false)
        {
            if (!PrefabUtility.IsPartOfNonAssetPrefabInstance(prefabInstance))
            {
                Debug.LogError("GeneratePrefabOverrides should only be called with GameObjects that are part of a prefab");
                return new PrefabOverrides();
            }

            var mods = new PrefabOverrides();
            mods.objectOverrides = PrefabOverridesUtility.GetObjectOverrides(prefabInstance, includeDefaultOverrides);
            mods.dataComponentOverrides = new List<DataComponentOverride>();
            mods.addedDataComponents = new List<AddedDataComponent>();
            mods.removedDataComponents = new List<RemovedDataComponent>();
            PrefabOverridesUtility.GetDataComponentChanges(prefabInstance, mods.dataComponentOverrides, mods.addedDataComponents, mods.removedDataComponents);
            mods.addedComponents = PrefabOverridesUtility.GetAddedComponents(prefabInstance);
            mods.removedComponents = PrefabOverridesUtility.GetRemovedComponents(prefabInstance);
            mods.addedGameObjects = PrefabOverridesUtility.GetAddedGameObjects(prefabInstance);
            mods.removedGameObjects = PrefabOverridesUtility.GetRemovedGameObjects(prefabInstance);
            return mods;
        }

        public bool hasModifications { get; private set; }

        public bool hasApplicableModifications { get; private set; }

        public bool IsValidTargetPrefabInstance()
        {
            if (m_PrefabInstanceRoot == null)
                return false;

            return PrefabUtility.GetPrefabInstanceStatus(m_PrefabInstanceRoot) == PrefabInstanceStatus.Connected;
        }

        public PrefabOverridesTreeView(GameObject selectedGameObject, TreeViewState state, PrefabOverridesWindow window) : base(state)
        {
            m_SelectedGameObject = selectedGameObject;
            m_Window = window;
            rowHeight = 18f;
            enableItemHovering = true;
        }

        public void SetApplyTarget(GameObject prefabInstanceRoot, GameObject prefabAssetRoot, string prefabAssetPath)
        {
            m_PrefabInstanceRoot = prefabInstanceRoot;
            m_PrefabAssetRoot = prefabAssetRoot;
            m_PrefabAssetPath = prefabAssetPath;
            Reload();
            ExpandAll();
            EnableAllItems(true);
        }

        public void CullNonExistingItemsFromSelection()
        {
            for (int i = state.selectedIDs.Count - 1; i >= 0; i--)
            {
                if (TreeViewUtility.FindItem(state.selectedIDs[i], rootItem) == null)
                    state.selectedIDs.RemoveAt(i);
            }

            if (state.selectedIDs.Count != 1 && PopupWindowWithoutFocus.IsVisible())
                PopupWindowWithoutFocus.Hide();
        }

        void BuildPrefabOverridesPerObject(out Dictionary<EntityId, PrefabOverrides> entityIdToPrefabOverridesMap)
        {
            entityIdToPrefabOverridesMap = new Dictionary<EntityId, PrefabOverrides>();

            foreach (var modifiedObject in m_AllModifications.objectOverrides)
            {
                EntityId entityId = EntityId.None;
                if (modifiedObject.instanceObject is GameObject)
                    entityId = modifiedObject.instanceObject.GetEntityId();
                else if (modifiedObject.instanceObject is Component)
                    entityId = ((Component)modifiedObject.instanceObject).gameObject.GetEntityId();

                if (entityId != EntityId.None)
                {
                    PrefabOverrides modificationsForObject = GetPrefabOverridesForObject(entityId, entityIdToPrefabOverridesMap);
                    modificationsForObject.objectOverrides.Add(modifiedObject);
                }
            }

            foreach (var dataComponentOverride in m_AllModifications.dataComponentOverrides)
            {
                EntityId entityId = DataComponentEntityId.GetOwner(dataComponentOverride.instanceDataComponent);
                PrefabOverrides modificationsForObject = GetPrefabOverridesForObject(entityId, entityIdToPrefabOverridesMap);
                modificationsForObject.dataComponentOverrides.Add(dataComponentOverride);
            }

            foreach (var addedDataComponent in m_AllModifications.addedDataComponents)
            {
                EntityId entityId = DataComponentEntityId.GetOwner(addedDataComponent.instanceDataComponent);
                PrefabOverrides modificationsForObject = GetPrefabOverridesForObject(entityId, entityIdToPrefabOverridesMap);
                modificationsForObject.addedDataComponents.Add(addedDataComponent);
            }

            foreach (var removedDataComponent in m_AllModifications.removedDataComponents)
            {
                EntityId entityId = removedDataComponent.containingInstanceGameObject.GetEntityId();
                PrefabOverrides modificationsForObject = GetPrefabOverridesForObject(entityId, entityIdToPrefabOverridesMap);
                modificationsForObject.removedDataComponents.Add(removedDataComponent);
            }

            foreach (var addedGameObject in m_AllModifications.addedGameObjects)
            {
                EntityId entityId = addedGameObject.instanceGameObject.GetEntityId();
                PrefabOverrides modificationsForObject = GetPrefabOverridesForObject(entityId, entityIdToPrefabOverridesMap);
                modificationsForObject.addedGameObjects.Add(addedGameObject);
            }

            foreach (var removedGameObject in m_AllModifications.removedGameObjects)
            {
                EntityId entityId = removedGameObject.parentOfRemovedGameObjectInInstance.gameObject.GetEntityId();
                PrefabOverrides modificationsForObject = GetPrefabOverridesForObject(entityId, entityIdToPrefabOverridesMap);
                modificationsForObject.removedGameObjects.Add(removedGameObject);
            }

            foreach (var addedComponent in m_AllModifications.addedComponents)
            {
                // This is possible if there's a component with a missing script.
                if (addedComponent.instanceComponent == null)
                    continue;
                var entityId = addedComponent.instanceComponent.gameObject.GetEntityId();
                PrefabOverrides modificationsForObject = GetPrefabOverridesForObject(entityId, entityIdToPrefabOverridesMap);
                modificationsForObject.addedComponents.Add(addedComponent);
            }

            foreach (var removedComponent in m_AllModifications.removedComponents)
            {
                // This is possible if there's a component with a missing script.
                if (removedComponent.assetComponent == null)
                    continue;
                EntityId entityId = removedComponent.containingInstanceGameObject.gameObject.GetEntityId();
                PrefabOverrides modificationsForObject = GetPrefabOverridesForObject(entityId, entityIdToPrefabOverridesMap);
                modificationsForObject.removedComponents.Add(removedComponent);
            }
        }

        internal void ComparisonPopupClosed(Object instanceObject, bool ownerNeedsRefresh)
        {
            if(ownerNeedsRefresh)
                ReloadOverridesDisplay();

            if (instanceObject != null && instanceObject is GameObject)
                SyncTreeViewItemNameForGameObject((GameObject)instanceObject);
        }

        void SyncTreeViewItemNameForGameObject(GameObject gameObject)
        {
            if (gameObject == null)
                return;

            foreach (var item in GetRows())
            {
                var poItem = item as PrefabOverridesTreeViewItem;
                if (poItem != null && poItem.obj == gameObject)
                {
                    item.displayName = poItem.obj.name;
                    Repaint();
                    return;
                }
            }
        }

        protected override TreeViewItem BuildRoot()
        {
            Debug.Assert(m_PrefabInstanceRoot != null, "We should always have a valid apply target");

            // Inner prefab asset root.
            m_AllModifications = GetPrefabOverrides(m_PrefabInstanceRoot, false);

            Dictionary<EntityId, PrefabOverrides> entityIdToPrefabOverridesMap;
            BuildPrefabOverridesPerObject(out entityIdToPrefabOverridesMap);

            var hiddenRoot = new TreeViewItem { id = EntityId.None, depth = -1, displayName = "Hidden Root" };

            hasApplicableModifications = false;
            hasModifications = AddTreeViewItemRecursive(hiddenRoot, m_PrefabInstanceRoot, entityIdToPrefabOverridesMap);
            if (!hasModifications)
            {
                var noOverridesItemId = SessionState.GetEntityId("NoOverridesItemId", EntityId.None);
                if (noOverridesItemId == EntityId.None)
                {
                    noOverridesItemId = EntityIdStore.AllocateEntityId();
                    SessionState.SetEntityId("NoOverridesItemId", noOverridesItemId);
                }
                hiddenRoot.AddChild(new TreeViewItem { id = noOverridesItemId, depth = 0, displayName = "No Overrides" });
            }
            else
            {
                bool CanAnyPropertiesBeApplied()
                {
                    if (m_AllModifications.addedComponents.Count != 0 || m_AllModifications.addedDataComponents.Count != 0 || m_AllModifications.removedDataComponents.Count != 0 || m_AllModifications.removedComponents.Count != 0 || m_AllModifications.addedGameObjects.Count != 0 || m_AllModifications.removedGameObjects.Count != 0)
                        return true;

                    foreach (var dataComponentOverride in m_AllModifications.dataComponentOverrides)
                    {
                        if (PrefabUtility.HasApplicableDataComponentOverrides(dataComponentOverride.instanceDataComponent, false))
                            return true;
                    }

                    foreach (var objectOverride in m_AllModifications.objectOverrides)
                    {
                        if (PrefabUtility.HasApplicableObjectOverrides(objectOverride.instanceObject, false))
                            return true;
                    }

                    return false;
                }

                hasApplicableModifications = CanAnyPropertiesBeApplied();
            }

            return hiddenRoot;
        }



        // Returns true if input gameobject or any of its descendants have modifications, otherwise returns false.
        bool AddTreeViewItemRecursive(TreeViewItem parentItem, GameObject gameObject, Dictionary<EntityId, PrefabOverrides> prefabOverrideMap)
        {
            var gameObjectItem = new PrefabOverridesTreeViewItem
                (
                gameObject.GetEntityId(),
                parentItem.depth + 1,
                gameObject.name
                );
            gameObjectItem.obj = gameObject;

            // We don't know yet if this item should be added to the parent.
            bool shouldAddGameObjectItemToParent = false;

            PrefabOverrides objectModifications;
            prefabOverrideMap.TryGetValue(gameObject.GetEntityId(), out objectModifications);
            if (objectModifications != null)
            {
                // Added GameObject - note that this earlies out!
                AddedGameObject addedGameObjectData = objectModifications.addedGameObjects.Find(x => x.instanceGameObject == gameObject);
                if (addedGameObjectData != null)
                {
                    gameObjectItem.singleModification = addedGameObjectData;
                    gameObjectItem.type = ItemType.ADDED_OBJECT;

                    parentItem.AddChild(gameObjectItem);
                    return true;
                }
                else
                {
                    // Modified GameObject
                    ObjectOverride modifiedGameObjectData = objectModifications.objectOverrides.Find(x => x.instanceObject == gameObject);
                    if (modifiedGameObjectData != null)
                    {
                        gameObjectItem.singleModification = modifiedGameObjectData;
                        gameObjectItem.type = ItemType.PREFAB_OBJECT;
                        shouldAddGameObjectItemToParent = true;
                    }
                }

                // Added components and component modifications
                foreach (var component in gameObject.GetComponents<Component>())
                {
                    // GetComponents will return Missing Script components as null, we will skip them here to prevent NullReferenceExceptions. (case 1197599)
                    if (component == null)
                        continue;

                    // Data components have their own passes
                    if (component.isDataComponent)
                        continue;

                    // Skip coupled components (they are merged into the display of their owning component)
                    if (component.IsCoupledComponent())
                        continue;

                    var componentItem = new PrefabOverridesTreeViewItem
                        (
                        component.GetEntityId(),
                        gameObjectItem.depth + 1,
                        ObjectNames.GetInspectorTitle(component)
                        );
                    componentItem.obj = component;

                    AddedComponent addedComponentData = objectModifications.addedComponents.Find(x => x.instanceComponent == component);
                    if (addedComponentData != null)
                    {
                        // Skip coupled components (they are merged into the display of their owning component)
                        if (addedComponentData.instanceComponent.IsCoupledComponent())
                            continue;

                        componentItem.singleModification = addedComponentData;
                        componentItem.type = ItemType.ADDED_OBJECT;
                        gameObjectItem.AddChild(componentItem);
                        shouldAddGameObjectItemToParent = true;
                    }
                    else
                    {
                        var coupledComponent = component.GetCoupledComponent();
                        ObjectOverride modifiedObjectData = objectModifications.objectOverrides.Find(x => x.instanceObject == component);
                        ObjectOverride modifiedCoupledObjectData = (coupledComponent != null) ? objectModifications.objectOverrides.Find(x => x.instanceObject == coupledComponent) : null;

                        if (modifiedObjectData != null || modifiedCoupledObjectData != null)
                        {
                            // If only the coupled component has modifications, create an
                            // ObjectOverride object for the main component since it doesn't exist yet.
                            if (modifiedObjectData == null)
                                modifiedObjectData = new ObjectOverride() { instanceObject = component };

                            modifiedObjectData.coupledOverride = modifiedCoupledObjectData;

                            componentItem.singleModification = modifiedObjectData;
                            componentItem.type = ItemType.PREFAB_OBJECT;
                            gameObjectItem.AddChild(componentItem);
                            shouldAddGameObjectItemToParent = true;
                        }
                    }
                }

                // Data component modifications
                foreach (var dataComponentOverride in objectModifications.dataComponentOverrides)
                {
                    var dataComponentItem = new PrefabOverridesTreeViewItem
                        (
                        dataComponentOverride.instanceDataComponent,
                        gameObjectItem.depth + 1,
                        GetDataComponentTitle(dataComponentOverride.instanceDataComponent)
                        );
                    dataComponentItem.icon = EditorGUIUtility.LoadIcon("DataComponent Icon");
                    dataComponentItem.singleModification = dataComponentOverride;
                    dataComponentItem.type = ItemType.PREFAB_OBJECT;
                    gameObjectItem.AddChild(dataComponentItem);
                    shouldAddGameObjectItemToParent = true;
                }

                // Added data components
                foreach (var addedDataComponent in objectModifications.addedDataComponents)
                {
                    var dataComponentItem = new PrefabOverridesTreeViewItem
                        (
                        addedDataComponent.instanceDataComponent,
                        gameObjectItem.depth + 1,
                        GetDataComponentTitle(addedDataComponent.instanceDataComponent)
                        );
                    dataComponentItem.icon = EditorGUIUtility.LoadIcon("DataComponent Icon");
                    dataComponentItem.singleModification = addedDataComponent;
                    dataComponentItem.type = ItemType.ADDED_OBJECT;
                    gameObjectItem.AddChild(dataComponentItem);
                    shouldAddGameObjectItemToParent = true;
                }

                // Removed data components. The item has the asset data component's id, as a removed component's item has the asset component's.
                foreach (var removedDataComponent in objectModifications.removedDataComponents)
                {
                    var dataComponentItem = new PrefabOverridesTreeViewItem
                        (
                        removedDataComponent.assetDataComponent,
                        gameObjectItem.depth + 1,
                        GetDataComponentTitle(removedDataComponent.assetDataComponent)
                        );
                    dataComponentItem.icon = EditorGUIUtility.LoadIcon("DataComponent Icon");
                    dataComponentItem.singleModification = removedDataComponent;
                    dataComponentItem.type = ItemType.REMOVED_OBJECT;
                    gameObjectItem.AddChild(dataComponentItem);
                    shouldAddGameObjectItemToParent = true;
                }

                // Removed components
                foreach (var removedComponent in objectModifications.removedComponents)
                {
                    // Skip coupled components (they are merged into the display of their owning component)
                    if (removedComponent.assetComponent.IsCoupledComponent())
                        continue;

                    var removedComponentItem = new PrefabOverridesTreeViewItem
                        (
                        removedComponent.assetComponent.GetEntityId(),
                        gameObjectItem.depth + 1,
                        ObjectNames.GetInspectorTitle(removedComponent.assetComponent)
                        );
                    removedComponentItem.obj = removedComponent.assetComponent;
                    removedComponentItem.singleModification = removedComponent;
                    removedComponentItem.type = ItemType.REMOVED_OBJECT;
                    gameObjectItem.AddChild(removedComponentItem);
                    shouldAddGameObjectItemToParent = true;
                }
            }

            // Recurse into children
            foreach (Transform childTransform in gameObject.transform)
            {
                var childGameObject = childTransform.gameObject;
                shouldAddGameObjectItemToParent |= AddTreeViewItemRecursive(gameObjectItem, childGameObject, prefabOverrideMap);
            }

            if (objectModifications != null)
            {
                // Removed GameObjects
                foreach (var removedGameObject in objectModifications.removedGameObjects)
                {
                    string objectName = removedGameObject.assetGameObject.name;
                    var instanceModifications = PrefabUtility.GetPropertyModifications(gameObject);
                    foreach (var mod in instanceModifications)
                    {
                        if (mod.target == removedGameObject.assetGameObject && mod.propertyPath == "m_Name")
                        {
                            objectName = mod.value;
                            break;
                        }
                    }

                    var removedGameObjectItem = new PrefabOverridesTreeViewItem
                        (
                        removedGameObject.assetGameObject.GetEntityId(),
                        gameObjectItem.depth + 1,
                        objectName
                        );
                    removedGameObjectItem.obj = removedGameObject.assetGameObject;
                    removedGameObjectItem.singleModification = removedGameObject;
                    removedGameObjectItem.type = ItemType.REMOVED_OBJECT;
                    gameObjectItem.AddChild(removedGameObjectItem);
                    shouldAddGameObjectItemToParent = true;
                }
            }

            if (shouldAddGameObjectItemToParent)
            {
                parentItem.AddChild(gameObjectItem);
                if (maxDepthItem == null || gameObjectItem.depth > maxDepthItem.depth)
                    maxDepthItem = gameObjectItem;

                return true;
            }

            return false;
        }

        static string GetDataComponentTitle(EntityId dataComponent)
        {
            Type type = PrefabUtility.GetDataComponentType(dataComponent);
            return type != null ? ObjectNames.GetInspectorTitle(type) : "Component";
        }

        static PrefabOverrides GetPrefabOverridesForObject(EntityId entityId, Dictionary<EntityId, PrefabOverrides> map)
        {
            PrefabOverrides modificationsForObject;
            if (!map.TryGetValue(entityId, out modificationsForObject))
            {
                modificationsForObject = new PrefabOverrides();
                map[entityId] = modificationsForObject;
            }
            return modificationsForObject;
        }

        public void EnableAllItems(bool enable)
        {
            var topItem = rootItem.children[0] as PrefabOverridesTreeViewItem;
            if (topItem != null)
                UpdateChildrenIncludedState(topItem, enable);
        }

        static void UpdateChildrenIncludedState(PrefabOverridesTreeViewItem item, bool v)
        {
            item.included = v ? ToggleValue.TRUE : ToggleValue.FALSE;
            if (item.hasChildren)
            {
                foreach (var child in item.children)
                {
                    UpdateChildrenIncludedState(child as PrefabOverridesTreeViewItem, v);
                }
            }
        }

        protected override void RowGUI(RowGUIArgs args)
        {
            baseIndent = 4f;

            var item = args.item as PrefabOverridesTreeViewItem;
            if (item == null)
                return;

            // Grey out items that does not have overrides
            using (new EditorGUI.DisabledScope(item.singleModification == null))
            {
                base.RowGUI(args);
            }

            // Draw overlay icon.
            if (Event.current.type == EventType.Repaint)
            {
                if (item.overlayIcon != null)
                {
                    Rect rect = GetRowRect(args.row);
                    rect.xMin += GetContentIndent(args.item);
                    rect.width = 16;
                    GUI.DrawTexture(rect, item.overlayIcon, ScaleMode.ScaleToFit);
                }
            }
        }

        internal void ReloadOverridesDisplay()
        {
            // Driven properties are ignored when collecting overrides.
            // Properties that affect which properties are driven may have changed
            // due to an apply or revert since we last reloaded the overrides display.
            // Execute a layout call to get driven properties into a stable state
            // before collecting overrides.
            Canvas.ForceUpdateCanvases();

            if (m_Window != null)
                m_Window.RefreshStatus();
        }

        protected override void SelectionChanged(IList<EntityId> selectedIds)
        {
            DoPreviewPopup();
        }

        protected override void SingleClickedItem(EntityId id)
        {
            // Ensure preview is shown when clicking on an already selected item
            // (the preview might have been closed).
            DoPreviewPopup();
        }

        void DoPreviewPopup()
        {
            if (state.selectedIDs.Count != 1)
            {
                PopupWindowWithoutFocus.Hide();
                return;
            }

            var item = FindItem(state.selectedIDs[0], rootItem) as PrefabOverridesTreeViewItem;

            var dataComponentOverride = item?.singleModification as DataComponentPrefabOverride;
            var removedDataComponent = item?.singleModification as RemovedDataComponent;
            if (item == null || (item.obj == null && dataComponentOverride == null && removedDataComponent == null))
                return;

            if (PopupWindowWithoutFocus.IsVisible())
            {
                if (item.id == m_LastShownPreviewWindowRowID)
                    return;
            }

            int row = FindRowOfItem(item);
            if (row == -1)
                return;

            Rect buttonRect = GetRowRect(row);
            buttonRect.width = EditorGUIUtility.currentViewWidth;
            m_LastShownPreviewWindowRowID = item.id;

            if (dataComponentOverride != null)
            {
                EntityId instanceDataComponent = dataComponentOverride.instanceDataComponent;
                PopupWindowWithoutFocus.Show(
                    buttonRect,
                    new ComparisonViewPopup(PrefabUtility.GetCorrespondingDataComponentFromSource(instanceDataComponent), instanceDataComponent, dataComponentOverride, this),
                    new[] { PopupLocation.Right, PopupLocation.Left, PopupLocation.Below });
                return;
            }

            if (removedDataComponent != null)
            {
                PopupWindowWithoutFocus.Show(
                    buttonRect,
                    new ComparisonViewPopup(removedDataComponent.assetDataComponent, EntityId.None, removedDataComponent, this),
                    new[] { PopupLocation.Right, PopupLocation.Left, PopupLocation.Below });
                return;
            }

            Object rowObject = item.obj;

            Object instance, source;
            if (item.type == ItemType.REMOVED_OBJECT)
            {
                instance = null;
                source = rowObject;
            }
            else if (item.type == ItemType.ADDED_OBJECT)
            {
                instance = rowObject;
                source = null;
            }
            else
            {
                instance = rowObject;
                source = PrefabUtility.GetCorrespondingObjectFromSource(rowObject);
            }

            PopupWindowWithoutFocus.Show(
                buttonRect,
                new ComparisonViewPopup(source, instance, item.singleModification, this),
                new[] { PopupLocation.Right, PopupLocation.Left, PopupLocation.Below });
        }

        public GameObject selectedGameObject
        {
            get { return m_SelectedGameObject; }
        }

        GameObject m_SelectedGameObject;

        public float maxItemWidth { get { return maxDepthItem != null ? GetContentIndent(maxDepthItem) + k_FixedContentWidth : 0; } }

        const float k_FixedContentWidth = 150f;
        TreeViewItem maxDepthItem { get; set; }

        struct ChangedModification
        {
            public Object target { get; set; }
            public string propertyPath { get; set; }
        }

        public PrefabOverride FindOverride(EntityId itemId)
        {
            var item = FindItem(itemId, rootItem) as PrefabOverridesTreeViewItem;
            if (item == null)
                return null;
            return item.singleModification;
        }

        class IdSequence
        {
            public ulong get() { return m_NextId++; }
            ulong m_NextId = 1;
        }

        class ComparisonViewPopup : PopupWindowContent
        {
            readonly PrefabOverridesTreeView m_Owner;
            readonly PrefabOverride m_Modification;
            readonly Object m_Source;
            readonly Object m_Instance;
            // A data component has no Object, so it is shown through an Editor made from its EntityId.
            readonly EntityId m_SourceDataComponent;
            readonly EntityId m_InstanceDataComponent;
            readonly List<Editor> m_DataComponentEditors = new List<Editor>();
            readonly bool m_Unappliable;

            bool hasSource => m_Source != null || m_SourceDataComponent != EntityId.None;
            bool hasInstance => m_Instance != null || m_InstanceDataComponent != EntityId.None;

            bool m_OwnerNeedsRefresh;

            static class Styles
            {
                public const string ussPath = "StyleSheets/Prefab/ComparisonViewPopup.uss";
                public const string rootClass = "unity-prefab-compare__root";
                public const string dualViewClass = "unity-prefab-compare-dual";
                public const string headerClass = "unity-prefab-compare__header";
                public const string cellClass = "unity-prefab-compare__cell";
                public const string contentClass = "unity-prefab-compare__content";
                public const string rightClass = "unity-prefab-compare__right";
                public const string headerButtonClass = "unity-prefab-compare__header-buttons";

                public static readonly GUIStyle headerGroupStyle = new GUIStyle();
                public static readonly GUIContent sourceContent = L10n.TextContent("Prefab Source", null, null, null);
                public static readonly GUIContent instanceContent = L10n.TextContent("Override", null, null, null);
                public static readonly GUIContent removedContent = L10n.TextContent("Removed", null, null, null);
                public static readonly GUIContent addedContent = L10n.TextContent("Added", null, null, null);
                public static readonly GUIContent noModificationsContent = L10n.TextContent("No Overrides", null, null, null);
                public static readonly GUIContent applyContent = L10n.TextContent("Apply", "Apply overrides on this object.", null, null);
                public static readonly GUIContent revertContent = L10n.TextContent("Revert", "Revert overrides on this object.", null, null);

                static Styles()
                {
                    headerGroupStyle.padding = new RectOffset(0, 0, 3, 3);
                }
            }

            public ComparisonViewPopup(Object source, Object instance, PrefabOverride modification, PrefabOverridesTreeView owner)
            {
                m_Owner = owner;
                m_Source = source;
                m_Instance = instance;
                m_Modification = modification;
                if (modification != null)
                    m_Unappliable = !PrefabUtility.IsPartOfPrefabThatCanBeAppliedTo(modification.GetAssetObject());
                else
                    m_Unappliable = false;

                if (modification is ObjectOverride || modification is DataComponentOverride)
                    #pragma warning disable UAL0015 // rebuilt/resubscribed wholesale on the next reload via this object's own lifecycle; a stale value in the interim is never observed
                    Undo.postprocessModifications += RecheckOverrideStatus;
                    #pragma warning restore UAL0015
            }

            public ComparisonViewPopup(EntityId sourceDataComponent, EntityId instanceDataComponent, PrefabOverride modification, PrefabOverridesTreeView owner)
                : this(null, null, modification, owner)
            {
                m_SourceDataComponent = sourceDataComponent;
                m_InstanceDataComponent = instanceDataComponent;
            }

            public override void OnClose()
            {
                Undo.postprocessModifications -= RecheckOverrideStatus;
                foreach (var editor in m_DataComponentEditors)
                    Object.DestroyImmediate(editor);
                m_DataComponentEditors.Clear();
                m_Owner.ComparisonPopupClosed(m_Instance, m_OwnerNeedsRefresh);
                base.OnClose();
            }

            UndoPropertyModification[] RecheckOverrideStatus(UndoPropertyModification[] modifications)
            {
                if (!InstanceHasOverride())
                {
                    // Delay update and close since if there's multiple undo events, RecheckOverrideStatus
                    // gets called for each, and we only want to recheck after the last one.
                    // This fixes an issue where the tree view would still show a component with no more
                    // modifications on it, if it was a component with a coupled component.
                    EditorApplication.tick -= UpdateAndCloseOnNextTick;
                    EditorApplication.tick += UpdateAndCloseOnNextTick;
                }
                return modifications;
            }

            bool InstanceHasOverride()
            {
                if (m_InstanceDataComponent != EntityId.None)
                    return PrefabUtility.HasDataComponentOverride(m_InstanceDataComponent);
                return m_Instance != null && PrefabUtility.HasObjectOverride(m_Instance);
            }

            void UpdateAndCloseOnNextTick()
            {
                EditorApplication.tick -= UpdateAndCloseOnNextTick;
                UpdateAndClose();
            }

            public override VisualElement CreateGUI()
            {
                var root = new VisualElement();
                root.AddStyleSheetPath(Styles.ussPath);
                root.AddToClassList(Styles.rootClass);
                if (m_Modification != null && hasSource && hasInstance)
                    root.AddToClassList(Styles.dualViewClass);

                var header = CreateHeader();
                root.Add(header);

                if (m_Modification != null)
                {
                    var comparisonView = CreateComparisonView();
                    root.Add(comparisonView);

                    // Header is outside the ScrollView, so compensate for the scrollbar width to keep splits aligned. (UUM-125064)
                    comparisonView.contentViewport.RegisterCallback<GeometryChangedEvent>(evt =>
                        header.style.paddingRight = Mathf.Max(0f, comparisonView.layout.width - evt.newRect.width));
                }

                return root;
            }

            VisualElement CreateHeader()
            {
                var container = new VisualElement();
                container.AddToClassList(Styles.headerClass);

                if (m_Modification == null)
                {
                    container.Add(CreateHeaderCell(Styles.noModificationsContent.text));
                    return container;
                }

                if (hasSource && hasInstance)
                {
                    var sourceHeader = CreateHeaderCell(Styles.sourceContent.text);
                    var instanceHeader = CreateHeaderCell(Styles.instanceContent.text);
                    instanceHeader.AddToClassList(Styles.rightClass);
                    instanceHeader.Add(CreateHeaderButtons());

                    container.Add(sourceHeader);
                    container.Add(instanceHeader);
                }
                else
                {
                    string headerContentText = hasSource ? Styles.removedContent.text : Styles.addedContent.text;
                    var header = CreateHeaderCell(headerContentText);
                    header.Add(CreateHeaderButtons());
                    container.Add(header);
                }

                return container;
            }

            VisualElement CreateHeaderButtons()
            {
                var container = new IMGUIContainer(DrawRevertApplyButtons);
                container.AddToClassList(Styles.headerButtonClass);
                return container;
            }

            ScrollView CreateComparisonView()
            {
                var comparisonView = new ScrollView
                {
                    mode = ScrollViewMode.Vertical,
                    verticalScrollerVisibility = ScrollerVisibility.Auto
                };
                comparisonView.RegisterCallback<SerializedObjectChangeEvent>(OnObjectChanged);

                if (hasSource && hasInstance)
                    comparisonView.Add(CreateDualObjectView());
                else
                    comparisonView.Add(CreateSingleObjectView());

                return comparisonView;
            }

            void OnObjectChanged(SerializedObjectChangeEvent obj)
            {
                m_OwnerNeedsRefresh = true;
            }

            VisualElement CreateSingleObjectView()
            {
                if (hasSource)
                {
                    var inspector = CreateSourceInspector(EditorGUIUtility.ComparisonViewMode.Original);
                    inspector.enabledSelf = false;
                    return inspector;
                }
                else
                {
                    var inspector = CreateInstanceInspector(EditorGUIUtility.ComparisonViewMode.Original);
                    inspector.enabledSelf = true;
                    return inspector;
                }
            }

            VisualElement CreateDualObjectView()
            {
                var sourceInspector = CreateSourceInspector(EditorGUIUtility.ComparisonViewMode.Original);
                var instanceInspector = CreateInstanceInspector(EditorGUIUtility.ComparisonViewMode.Modified);

                sourceInspector.enabledSelf = false;
                sourceInspector.AddToClassList(Styles.cellClass);
                instanceInspector.AddToClassList(Styles.cellClass);
                instanceInspector.AddToClassList(Styles.rightClass);

                var container = new VisualElement();
                container.AddToClassList(Styles.contentClass);
                container.Add(sourceInspector);
                container.Add(instanceInspector);
                return container;
            }

            void DrawRevertApplyButtons()
            {
                GUILayout.BeginHorizontal(Styles.headerGroupStyle);
                GUILayout.FlexibleSpace();

                if (GUILayout.Button(Styles.revertContent, EditorStyles.miniButton, GUILayout.Width(55)))
                {
                    m_Modification.Revert();
                    UpdateAndClose();
                    GUIUtility.ExitGUI();
                }

                using (new EditorGUI.DisabledScope(m_Unappliable))
                {
                    Rect applyRect = GUILayoutUtility.GetRect(GUIContent.none, "MiniPulldown", GUILayout.Width(55));
                    if (EditorGUI.DropdownButton(applyRect, Styles.applyContent, FocusType.Passive))
                    {
                        GenericMenu menu = new GenericMenu();
                        m_Modification.HandleApplyMenuItems(menu, Apply);
                        menu.DropDown(applyRect);
                    }
                }

                GUILayout.EndHorizontal();
            }

            void Apply(object prefabAssetPathObject)
            {
                string prefabAssetPath = (string)prefabAssetPathObject;
                if (!PrefabUtility.PromptAndCheckoutPrefabIfNeeded(prefabAssetPath, PrefabUtility.SaveVerb.Apply))
                    return;
                m_Modification.Apply(prefabAssetPath);
                EditorUtility.ForceRebuildInspectors(); // handles applying RemovedComponents

                UpdateAndClose();
            }

            void UpdateAndClose()
            {
                m_OwnerNeedsRefresh = true;
                editorWindow?.Close();
            }

            VisualElement CreateSourceInspector(EditorGUIUtility.ComparisonViewMode viewMode)
            {
                return m_Source != null ? CreateObjectInspector(m_Source, viewMode) : CreateDataComponentInspector(m_SourceDataComponent, viewMode);
            }

            VisualElement CreateInstanceInspector(EditorGUIUtility.ComparisonViewMode viewMode)
            {
                return m_Instance != null ? CreateObjectInspector(m_Instance, viewMode) : CreateDataComponentInspector(m_InstanceDataComponent, viewMode);
            }

            VisualElement CreateDataComponentInspector(EntityId dataComponent, EditorGUIUtility.ComparisonViewMode viewMode)
            {
                var editor = Editor.CreateEditorForEntityIds(new[] { dataComponent });
                if (editor == null)
                    return new VisualElement();

                m_DataComponentEditors.Add(editor);
                return CreateInspectorContainer(new InspectorElement(editor) { comparisonViewMode = viewMode }, viewMode);
            }

            static VisualElement CreateObjectInspector(Object obj, EditorGUIUtility.ComparisonViewMode viewMode)
            {
                return CreateInspectorContainer(new InspectorElement(obj) { comparisonViewMode = viewMode }, viewMode);
            }

            static VisualElement CreateInspectorContainer(InspectorElement inspector, EditorGUIUtility.ComparisonViewMode viewMode)
            {
                var container = new VisualElement();
                if (inspector.boundObject != null)
                    inspector.TrackSerializedObjectValue(inspector.boundObject);

                container.Add(new IMGUIContainer(() => DrawObjectHeader(inspector.editor, viewMode)));
                container.Add(inspector);
                return container;
            }

            static VisualElement CreateHeaderCell(string label)
            {
                var headerCell = new VisualElement();
                headerCell.AddToClassList(Styles.cellClass);
                headerCell.Add(new Label(label));
                return headerCell;
            }

            static void DrawObjectHeader(Editor editor, EditorGUIUtility.ComparisonViewMode viewMode)
            {
                if (editor == null) return;

                // The comparison view mode must be set while the header draws (not just the body) so that the
                // GameObject inspector header suppresses its prefab toolbar (Overrides/Select/Open). Otherwise the
                // embedded inspector would expose an "Overrides" dropdown that re-opens this whole window, allowing
                // the comparison popup to be stacked recursively. (UUM-111882)
                var originalComparisonMode = EditorGUIUtility.comparisonViewMode;
                var originalHierarchyMode = EditorGUIUtility.hierarchyMode;
                EditorGUIUtility.comparisonViewMode = viewMode;
                try
                {
                    if (editor.target is GameObject)
                        editor.DrawHeader();
                    else
                    {
                        EditorGUIUtility.hierarchyMode = true;
                        EditorGUILayout.InspectorTitlebar(true, editor);
                    }
                }
                finally
                {
                    EditorGUIUtility.comparisonViewMode = originalComparisonMode;
                    EditorGUIUtility.hierarchyMode = originalHierarchyMode;
                }
            }
        }
    }
}
