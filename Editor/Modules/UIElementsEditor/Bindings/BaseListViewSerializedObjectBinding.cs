// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityEditor.UIElements.Bindings
{
    // Internal reorder-only controller. External drops are handled by scrollView/foldout callbacks.
    class SerializedObjectListReorderableDragAndDropController : ListViewReorderableDragAndDropController
    {
        public SerializedObjectListReorderableDragAndDropController(BaseListView baseListView)
            : base(baseListView) {}

        public override void OnDrop(IListDragAndDropArgs args)
        {
            switch (args.dragAndDropPosition)
            {
                case DragAndDropPosition.OutsideItems:
                case DragAndDropPosition.BetweenItems:
                    // we're ok'
                    break;
                default:
                    throw new ArgumentException($"{args.dragAndDropPosition} is not supported by {nameof(SerializedObjectListReorderableDragAndDropController)}.");
            }

            base.OnDrop(args);
        }
    }

    internal class SerializedObjectList : ISerializedObjectList
    {
        public SerializedProperty ArrayProperty { get; private set; }
        public SerializedProperty ArraySize { get; private set; }

        List<SerializedProperty> properties;

        public SerializedObjectList(SerializedProperty parentProperty)
        {
            ArrayProperty = parentProperty.Copy();
            RefreshProperties();
        }

        public void RefreshProperties()
        {
            var property = ArrayProperty.Copy();
            var arrayIterator = ArrayProperty.Copy();
            var endProperty = property.GetEndProperty();

            // Using Next instead of NextVisible to cover [HideInInspector] cases.
            property = ArrayProperty.Copy();
            property.Next(true); // Expand the first child.

            properties = new List<SerializedProperty>();
            do
            {
                if (SerializedProperty.EqualContents(property, endProperty))
                    break;

                if (property.propertyType == SerializedPropertyType.ArraySize)
                {
                    ArraySize = property.Copy();

                    // Rely on the enumerator (it uses GetArrayElementAtIndex)
                    foreach (SerializedProperty serializedProperty in arrayIterator)
                    {
                        properties.Add(serializedProperty.Copy());
                    }

                    break;
                }
            }
            while (property.Next(true));

            if (ArraySize == null)
            {
                throw new ArgumentException("Can't find array size property!");
            }
        }

        void RefreshPropertiesIfCountIsNot(int expectedCount)
        {
            if (properties.Count != expectedCount)
                RefreshProperties();
        }

        void SyncPropertiesWithMinArraySize()
        {
            if (ArrayProperty.serializedObject.isEditingMultipleObjects && !IsOverMaxMultiEditLimit)
                RefreshPropertiesIfCountIsNot(ArrayProperty.minArraySize);
        }

        public object this[int index]
        {
            get
            {
                SyncPropertiesWithMinArraySize();
                return properties[index];
            }
            set { throw new NotImplementedException(); }
        }

        public bool IsReadOnly => true;

        public bool IsFixedSize => true;

        public int Count
        {
            get
            {
                if (ArrayProperty.serializedObject.isEditingMultipleObjects)
                {
                   if (IsOverMaxMultiEditLimit)
                        return 0;

                   var minArraySize = ArrayProperty.minArraySize;
                   RefreshPropertiesIfCountIsNot(minArraySize);
                   return minArraySize;
                }
                return properties != null ? properties.Count : 0;
            }
        }

        bool ICollection.IsSynchronized
        {
            get { return (properties as ICollection).IsSynchronized; }
        }

        object ICollection.SyncRoot
        {
            get { return (properties as ICollection).SyncRoot; }
        }

        internal bool IsOverMaxMultiEditLimit => ArrayProperty.minArraySize > ArrayProperty.serializedObject.maxArraySizeForMultiEditing && ArrayProperty.serializedObject.isEditingMultipleObjects;

        public int Add(object value)
        {
            throw new NotImplementedException();
        }

        public void Clear()
        {
            throw new NotImplementedException();
        }

        public bool Contains(object value)
        {
            return IndexOf(value) >= 0;
        }

        public void CopyTo(Array array, int index)
        {
            throw new NotImplementedException();
        }

        public IEnumerator GetEnumerator()
        {
            SyncPropertiesWithMinArraySize();
            return properties.GetEnumerator();
        }

        public int IndexOf(object value)
        {
            var prop = value as SerializedProperty;

            if (value != null && prop != null)
            {
                SyncPropertiesWithMinArraySize();
                return properties.IndexOf(prop);
            }

            return -1;
        }

        public void Move(int srcIndex, int destIndex)
        {
            if (srcIndex == destIndex)
                return;

            ArrayProperty.MoveArrayElement(srcIndex, destIndex);
            EditorGUIUtility.MoveArrayExpandedState(ArrayProperty, srcIndex, destIndex);
            RefreshProperties();
        }

        public int minArraySize => ArrayProperty.minArraySize;
        public int maxArraySize => ArrayProperty.maxArraySize;
        public int arraySize
        {
            get => ArrayProperty.arraySize;
            set => ArrayProperty.arraySize = value;
        }

        public void ApplyChanges()
        {
            ArrayProperty.serializedObject.ApplyModifiedProperties();
        }

        public void Insert(int index, object value)
        {
            throw new NotImplementedException();
        }

        public void Remove(object value)
        {
            RemoveAt(IndexOf(value));
        }

        public void RemoveAt(int index) => RemoveAt(index, Count);

        public void RemoveAt(int index, int listCount)
        {
            if (index >= 0 && index < listCount)
            {
                var newCount = listCount - 1;
                ArrayProperty.DeleteArrayElementAtIndex(index);

                if (index < newCount - 1)
                {
                    var currentProperty = ArrayProperty.GetArrayElementAtIndex(index);
                    for (var i = index + 1; i < newCount; i++)
                    {
                        var nextProperty = ArrayProperty.GetArrayElementAtIndex(i);
                        if (nextProperty != null && currentProperty != null)
                        {
                            currentProperty.isExpanded = nextProperty.isExpanded;
                            currentProperty = nextProperty;
                        }
                    }
                }
            }
        }
    }

    abstract class BaseListViewSerializedObjectBinding : SerializedObjectBindingBase
    {
        class TrackedIndex
        {
            public int Index { get; set; }
            public int HashCodeForPropertyPath { get; set; }

            public void Reset()
            {
                Index = -1;
                HashCodeForPropertyPath = 0;
            }
        }

        protected SerializedObjectList m_DataList;
        protected EventCallback<DragUpdatedEvent> m_HeaderDragUpdatedCallback;
        protected EventCallback<DragPerformEvent> m_DragPerformCallback;
        protected EventCallback<DragUpdatedEvent> m_ContentDragUpdatedCallback;
        protected EventCallback<DragPerformEvent> m_ContentDragPerformCallback;
        protected EventCallback<DragExitedEvent> m_ContentDragExitedCallback;
        protected EventCallback<DragLeaveEvent> m_ContentDragLeaveCallback;
        protected EventCallback<SerializedObjectBindEvent> m_SerializedObjectBindEventCallback;
        protected Func<VisualElement> m_DefaultMakeItem;
        protected Action<VisualElement, int> m_DefaultBindItem;
        protected Action<VisualElement, int> m_DefaultUnbindItem;

        VisualElement m_ExternalDropIndicator;
        int m_LastDropIndex = -1;

        int m_ListViewArraySize;

        BaseListView baseListView
        {
            get => boundElement as BaseListView;
            set => boundElement = value;
        }

        protected override string bindingId { get; } = BindingExtensions.s_SerializedBindingId;

        protected BaseListViewSerializedObjectBinding()
        {
            m_DefaultMakeItem = MakeItem;
            m_DefaultUnbindItem = UnbindListViewItem;
            m_HeaderDragUpdatedCallback = OnHeaderDragUpdated;
            m_DragPerformCallback = OnDragPerform;
            m_ContentDragUpdatedCallback = OnContentDragUpdated;
            m_ContentDragPerformCallback = OnContentDragPerform;
            m_ContentDragExitedCallback = OnContentDragExited;
            m_ContentDragLeaveCallback = OnContentDragLeave;
            m_SerializedObjectBindEventCallback = SerializedObjectBindEventCallback;
        }

        void SerializedObjectBindEventCallback(SerializedObjectBindEvent evt)
        {
            // Prevents list view items to be bound to the parent's serialized object.
            // Binding is happening on a per item basis, either from Unity or from users, so we want to stop binding the hierarchy tree from here.
            evt.StopPropagation();
        }

        void OnHeaderDragUpdated(DragUpdatedEvent evt)
        {
            ValidateObjectReferences(_ => DragAndDrop.visualMode = DragAndDropVisualMode.Copy);
        }

        void OnDragPerform(DragPerformEvent evt)
        {
            HideDropIndicator();
            bool inserted = false;
            ValidateObjectReferences(obj =>
            {
                baseListView.viewController.AddItems(1);
                m_DataList.ArrayProperty.GetArrayElementAtIndex(m_DataList.arraySize - 1).objectReferenceValue = obj;
                inserted = true;
            });
            if (inserted)
                m_DataList.ApplyChanges();
        }

        void OnContentDragUpdated(DragUpdatedEvent evt)
        {
            if (!IsArrayOfObjectReferences())
                return;

            var objReferences = DragAndDrop.objectReferences;
            if (objReferences == null || objReferences.Length == 0)
                return;

            foreach (var obj in objReferences)
            {
                var validated = EditorGUI.ValidateObjectFieldAssignment(new[] { obj }, typeof(UnityEngine.Object), m_DataList.ArrayProperty, EditorGUI.ObjectFieldValidatorOptions.None);
                if (validated != null)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    var insertIndex = GetInsertIndexFromPosition(evt.mousePosition);
                    UpdateDropIndicator(insertIndex);
                    evt.StopPropagation();
                    return;
                }
            }
        }

        void OnContentDragPerform(DragPerformEvent evt)
        {
            HideDropIndicator();

            if (!IsArrayOfObjectReferences())
                return;

            var insertIndex = GetInsertIndexFromPosition(evt.mousePosition);
            int insertOffset = 0;

            var objReferences = DragAndDrop.objectReferences;
            if (objReferences == null)
                return;

            foreach (var obj in objReferences)
            {
                var validated = EditorGUI.ValidateObjectFieldAssignment(new[] { obj }, typeof(UnityEngine.Object), m_DataList.ArrayProperty, EditorGUI.ObjectFieldValidatorOptions.None);
                if (validated != null)
                {
                    InsertExternalObjectAtIndex(insertIndex + insertOffset, validated, applyChanges: false);
                    insertOffset++;
                }
            }

            if (insertOffset > 0)
            {
                m_DataList.ApplyChanges();
                DragAndDrop.AcceptDrag();
                evt.StopPropagation();
            }
        }

        void OnContentDragExited(DragExitedEvent evt)
        {
            HideDropIndicator();
        }

        void OnContentDragLeave(DragLeaveEvent evt)
        {
            HideDropIndicator();
        }

        void UpdateDropIndicator(int insertIndex)
        {
            if (baseListView == null)
                return;

            if (m_ExternalDropIndicator == null)
            {
                m_ExternalDropIndicator = new VisualElement();
                m_ExternalDropIndicator.AddToClassList(BaseVerticalCollectionView.dragHoverBarUssClassName);
                m_ExternalDropIndicator.style.position = Position.Absolute;
                m_ExternalDropIndicator.style.height = 2;
                m_ExternalDropIndicator.pickingMode = PickingMode.Ignore;
                baseListView.scrollView.contentViewport.Add(m_ExternalDropIndicator);
            }

            if (m_LastDropIndex == insertIndex)
                return;
            m_LastDropIndex = insertIndex;

            float top = 0;
            bool foundPosition = false;

            if (m_DataList.Count == 0)
            {
                top = 0;
                foundPosition = true;
            }
            else if (insertIndex >= m_DataList.Count)
            {
                // Inserting at end - try to get the last item's position
                var lastItem = baseListView.GetRecycledItemFromIndex(m_DataList.Count - 1);
                if (lastItem != null)
                {
                    var bounds = baseListView.scrollView.contentViewport.WorldToLocal(lastItem.rootElement.worldBound);
                    top = bounds.yMax;
                    foundPosition = true;
                }
            }
            else
            {
                // Try to get the exact item position
                var item = baseListView.GetRecycledItemFromIndex(insertIndex);
                if (item != null)
                {
                    var bounds = baseListView.scrollView.contentViewport.WorldToLocal(item.rootElement.worldBound);
                    top = bounds.yMin;
                    foundPosition = true;
                }
            }

            // Fallback for virtualized lists when target item isn't realized:
            // use viewport edges to give directional feedback
            if (!foundPosition)
            {
                var activeItems = baseListView.activeItems;
                int? firstVisibleIndex = null;
                int? lastVisibleIndex = null;
                float firstVisibleTop = 0;
                float lastVisibleBottom = 0;

                foreach (var item in activeItems)
                {
                    if (firstVisibleIndex == null || item.index < firstVisibleIndex)
                    {
                        firstVisibleIndex = item.index;
                        firstVisibleTop = baseListView.scrollView.contentViewport.WorldToLocal(item.rootElement.worldBound).yMin;
                    }
                    if (lastVisibleIndex == null || item.index > lastVisibleIndex)
                    {
                        lastVisibleIndex = item.index;
                        lastVisibleBottom = baseListView.scrollView.contentViewport.WorldToLocal(item.rootElement.worldBound).yMax;
                    }
                }

                if (firstVisibleIndex.HasValue && insertIndex < firstVisibleIndex.Value)
                {
                    // Target is above visible area - show at top
                    top = firstVisibleTop;
                }
                else if (lastVisibleIndex.HasValue && insertIndex > lastVisibleIndex.Value)
                {
                    // Target is below visible area - show at bottom
                    top = lastVisibleBottom;
                }
            }

            m_ExternalDropIndicator.style.top = top;
            m_ExternalDropIndicator.style.width = baseListView.localBound.width;
            m_ExternalDropIndicator.style.visibility = Visibility.Visible;
        }

        void HideDropIndicator()
        {
            m_LastDropIndex = -1;
            if (m_ExternalDropIndicator != null)
                m_ExternalDropIndicator.style.visibility = Visibility.Hidden;
        }

        int GetInsertIndexFromPosition(Vector2 mousePosition)
        {
            if (baseListView == null || m_DataList == null)
                return 0;

            int count = m_DataList.Count;
            if (count == 0)
                return 0;

            var activeItems = baseListView.activeItems;
            foreach (var item in activeItems)
            {
                var itemBounds = item.rootElement.worldBound;
                var midPoint = itemBounds.yMin + itemBounds.height / 2;

                if (mousePosition.y < midPoint)
                    return item.index;
            }

            return count;
        }

        void ValidateObjectReferences(Action<UnityEngine.Object> onValidated)
        {
            if (!IsArrayOfObjectReferences())
                return;

            var objReferences = DragAndDrop.objectReferences;
            foreach (var o in objReferences)
            {
                var validatedObject = EditorGUI.ValidateObjectFieldAssignment(new[] { o }, typeof(UnityEngine.Object), m_DataList.ArrayProperty, EditorGUI.ObjectFieldValidatorOptions.None);
                if (validatedObject != null)
                    onValidated.Invoke(validatedObject);
            }

            DragAndDrop.AcceptDrag();
        }

        bool IsArrayOfObjectReferences()
        {
            if (m_DataList?.ArrayProperty == null || m_DataList.ArrayProperty.arraySize == 0)
                return m_DataList?.ArrayProperty?.arrayElementType?.StartsWith("PPtr<") == true;

            return m_DataList.ArrayProperty.GetArrayElementAtIndex(0).propertyType == SerializedPropertyType.ObjectReference;
        }

        void InsertExternalObjectAtIndex(int index, UnityEngine.Object obj, bool applyChanges = true)
        {
            if (m_DataList?.ArrayProperty == null)
                return;

            m_DataList.ArrayProperty.InsertArrayElementAtIndex(index);
            var element = m_DataList.ArrayProperty.GetArrayElementAtIndex(index);

            if (element.propertyType != SerializedPropertyType.ObjectReference)
            {
                m_DataList.ArrayProperty.DeleteArrayElementAtIndex(index);
                return;
            }

            element.objectReferenceValue = obj;
            if (applyChanges)
                m_DataList.ApplyChanges();
        }

        public override void OnRelease()
        {
            if (isReleased)
                return;

            isReleased = true;

            ResetContext();
            m_DataList = null;
            m_ListViewArraySize = -1;

            ClearView();

            ResetCachedValues();
            PoolRelease();
        }

        public override BindingResult OnUpdate(in BindingContext context)
        {
            if (isReleased)
            {
                return new BindingResult(BindingStatus.Pending);
            }

            try
            {
                ResetUpdate();

                if (!IsSynced())
                {
                    return new BindingResult(BindingStatus.Pending);
                }

                var currentArraySize = m_DataList.arraySize;
                var listViewShowsMixedValue = baseListView.arraySizeField is {showMixedValue: true};
                if (listViewShowsMixedValue || baseListView.arraySizeField == null)
                    return default;

                if (currentArraySize != m_ListViewArraySize)
                {
                    UpdateArraySize();
                }

                return default;
            }
            catch (NullReferenceException e) when (e.Message.Contains("SerializedObject of SerializedProperty has been Disposed."))
            {
                //this can happen when serializedObject has been disposed of
            }

            // We unbind here
            Unbind();
            return new BindingResult(BindingStatus.Failure, "Failed to update ListView binding.");
        }

        public override void OnPropertyValueChanged(SerializedProperty currentPropertyIterator)
        {
            if (isReleased)
            {
                return;
            }

            try
            {
                UpdateArraySize();
            }
            catch (NullReferenceException e) when (e.Message.Contains("SerializedObject of SerializedProperty has been Disposed."))
            {
                //this can happen when serializedObject has been disposed of
            }
        }

        protected override void ResetCachedValues()
        {
            m_ListViewArraySize = -1;
            UpdateFieldIsAttached();
        }

        private void UpdateArraySize()
        {
            m_DataList.RefreshProperties();
            m_ListViewArraySize = m_DataList.arraySize;

            var isOverMaxMultiEditLimit = m_DataList.IsOverMaxMultiEditLimit;
            baseListView.footer?.SetEnabled(!isOverMaxMultiEditLimit);
            baseListView.SetOverMaxMultiEditLimit(isOverMaxMultiEditLimit, m_DataList.ArrayProperty.serializedObject.maxArraySizeForMultiEditing);

            // RefreshItems only writes the size text when the field is not mixed, so the mixed state must be current first.
            if (baseListView.arraySizeField != null && m_DataList.ArraySize != null)
                baseListView.arraySizeField.showMixedValue = m_DataList.ArraySize.hasMultipleDifferentValues;

            baseListView.RefreshItems();
        }

        public static bool CreateBind(BaseListView baseListView,
            SerializedObjectBindingContext context,
            SerializedProperty prop)
        {
            var newBinding = baseListView switch
            {
                ListView => ListViewSerializedObjectBinding.GetFromPool(),
                MultiColumnListView => MultiColumnListViewSerializedObjectBinding.GetFromPool(),
                _ => null
            };

            if (newBinding != null)
            {
                newBinding.isReleased = false;
                baseListView.SetBinding(BindingExtensions.s_SerializedBindingId, newBinding);
                newBinding.SetBinding(baseListView, context, prop);
                return true;
            }

            return false;
        }

        private void SetBinding(BaseListView targetList, SerializedObjectBindingContext context,
            SerializedProperty prop)
        {
            m_DataList = new SerializedObjectList(prop);
            m_ListViewArraySize = m_DataList.arraySize;

            SetView(targetList);
            SetContext(context, m_DataList.ArraySize);

            targetList.RefreshItems();
        }

        private void SetView(BaseListView view)
        {
            if (baseListView != null)
            {
                Debug.LogError("[UI Toolkit] Internal ListViewBindings error. Please report this with Help -> Report a bug...");
                return;
            }

            baseListView = view;
            baseListView.SetProperty(BaseVerticalCollectionView.internalBindingKey, this);
            var parentField = baseListView.GetProperty(PropertyField.listViewBoundFieldProperty);

            SetDefaultCallbacks();

            // We prevent hierarchy binding under the contentContainer.
            baseListView.scrollView.contentContainer.RegisterCallback(m_SerializedObjectBindEventCallback);

            // ListViews instantiated by users are driven by users. We only change the reordering options if the user
            // has used a PropertyField to display the list. (Cases UUM-33402 and UUM-27687)
            var isReorderable = baseListView.reorderable;
            if (parentField != null)
            {
                isReorderable = PropertyHandler.IsArrayReorderable(m_DataList.ArrayProperty);
                baseListView.reorderMode = isReorderable ? ListViewReorderMode.Animated : ListViewReorderMode.Simple;
            }

            SetEditorViewController();

            var controller = new SerializedObjectListReorderableDragAndDropController(baseListView)
            {
                enableReordering = isReorderable
            };
            baseListView.SetDragAndDropController(controller);

            baseListView.itemsSource = m_DataList;
            baseListView.SetupArraySizeField();

            if (baseListView.arraySizeField != null)
                baseListView.arraySizeField.onValidateValue += OnValidateArraySize;

            var foldoutInput = baseListView.headerFoldout?.toggle?.visualInput;
            if (foldoutInput != null)
            {
                foldoutInput.RegisterCallback(m_HeaderDragUpdatedCallback);
                foldoutInput.RegisterCallback(m_DragPerformCallback);
            }

            baseListView.scrollView.RegisterCallback(m_ContentDragUpdatedCallback);
            baseListView.scrollView.RegisterCallback(m_ContentDragPerformCallback);
            baseListView.scrollView.RegisterCallback(m_ContentDragExitedCallback);
            baseListView.scrollView.RegisterCallback(m_ContentDragLeaveCallback);
        }

        string OnValidateArraySize(string entered)
        {
            // arraySize reports 0 once a multi-selected array passes maxArraySizeForMultiEditing, which would make
            // every size look like a huge increase. minArraySize reports the real size. (UUM-148151)
            var currentSize = m_DataList?.minArraySize ?? 0;
            var maxSize = m_DataList?.maxArraySize ?? int.MaxValue;
            return EditorGUI.TryConfirmArraySizeChange(currentSize, entered, out var newSize, maxSize)
                ? newSize.ToString()
                : currentSize.ToString();
        }

        protected void BindListViewItem(VisualElement ve, int index)
        {
            var item = m_DataList[index];
            var itemProp = item as SerializedProperty;

            BindListViewItem(ve, itemProp.propertyPath);
        }

        protected void BindListViewItem(VisualElement ve, string propertyPath)
        {
            if (m_ListViewArraySize != -1 && m_DataList.arraySize != m_ListViewArraySize)
            {
                // We need to wait for array size to be updated, which triggers a refresh anyway.
                return;
            }

            if (ve is not IBindable field)
            {
                //we find the first Bindable
                field = ve.Query().Where(x => x is IBindable).First() as IBindable;
            }

            if (field == null)
            {
                //can't default bind to anything!
                throw new InvalidOperationException("Can't find BindableElement: please provide BindableVisualElements or provide your own Listview.bindItem callback");
            }

            field.bindingPath = propertyPath;
            bindingContext.ContinueBinding(ve, null);
        }

        private void UnbindListViewItem(VisualElement ve, int index)
        {
            if (m_ListViewArraySize != -1 && m_DataList.arraySize != m_ListViewArraySize)
            {
                // We need to wait for array size to be updated, which triggers a refresh anyway.
                return;
            }

            if (ve is not IBindable field)
            {
                //we find the first Bindable
                field = ve.Query().Where(x => x is IBindable).First() as IBindable;
            }

            if (field == null)
            {
                //can't default unbind anything!
                throw new InvalidOperationException("Can't find BindableElement: please provide BindableVisualElements or provide your own Listview.unbindItem callback");
            }

            ve.Unbind();
            field.bindingPath = null;
        }

        private void ClearView()
        {
            if (baseListView == null)
            {
                Debug.LogError("[UI Toolkit] Internal ListViewBindings error during release. Please report this with Help -> Report a bug...");
                return;
            }

            if (baseListView.arraySizeField != null)
                baseListView.arraySizeField.onValidateValue -= OnValidateArraySize;

            baseListView.SetProperty(BaseVerticalCollectionView.internalBindingKey, null);
            baseListView.itemsSource = null;
            baseListView.SetupArraySizeField();
            baseListView.Rebuild();

            ResetCallbacks();

            baseListView.scrollView.contentContainer.UnregisterCallback(m_SerializedObjectBindEventCallback);

            baseListView.SetViewController(null);

            var foldoutInput = baseListView.headerFoldout?.toggle?.visualInput;
            if (foldoutInput != null)
            {
                foldoutInput.UnregisterCallback(m_HeaderDragUpdatedCallback);
                foldoutInput.UnregisterCallback(m_DragPerformCallback);
            }

            baseListView.scrollView.UnregisterCallback(m_ContentDragUpdatedCallback);
            baseListView.scrollView.UnregisterCallback(m_ContentDragPerformCallback);
            baseListView.scrollView.UnregisterCallback(m_ContentDragExitedCallback);
            baseListView.scrollView.UnregisterCallback(m_ContentDragLeaveCallback);

            if (m_ExternalDropIndicator != null)
            {
                m_ExternalDropIndicator.RemoveFromHierarchy();
                m_ExternalDropIndicator = null;
            }
            m_LastDropIndex = -1;

            baseListView = null;
        }

        protected abstract void SetEditorViewController();

        protected abstract VisualElement MakeItem();

        protected abstract void SetDefaultCallbacks();

        protected abstract bool HasDefaultBindItem();

        protected abstract void ResetCallbacks();

        protected abstract void PoolRelease();
    }
}
