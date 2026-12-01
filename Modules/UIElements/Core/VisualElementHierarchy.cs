// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Properties;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    public partial class VisualElement
    {
        static readonly PropertyName k_VisualElementAssetPropertyName = "--unity-visual-element-asset-property";
        static readonly PropertyName k_LinkedTemplateAssetOwnerPropertyName = "--unity-linked-template-asset-owner";

        internal const string k_RootVisualContainerName = "rootVisualContainer";

        /// <summary>
        ///  Access to this element physical hierarchy
        ///
        /// </summary>
        public Hierarchy hierarchy
        {
            [MethodImpl(MethodImplOptionsEx.AggressiveInlining)]
            get => new Hierarchy(this);
        }

        /// <summary>
        /// Indicates whether or not this VisualElement is a root for visual styling. For example, if it has the :root selector.
        /// </summary>
        internal bool isRootVisualContainer
        {
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            get => styleSheets.count > 0;
        }

        [Obsolete("VisualElement.cacheAsBitmap is deprecated and has no effect")]
        public bool cacheAsBitmap { get => false; set {} }

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal bool disableClipping
        {
            get => (transformFlags & VisualElementTransformFlags.DisableClipping) == VisualElementTransformFlags.DisableClipping;
            set => transformFlags = value ? transformFlags | VisualElementTransformFlags.DisableClipping : transformFlags & ~VisualElementTransformFlags.DisableClipping;
        }

        internal bool ShouldClip()
        {
            return computedStyle.overflow != OverflowInternal.Visible && !disableClipping;
        }

        internal bool disableRendering
        {
            get => (m_Flags & VisualElementFlags.DisableRendering) == VisualElementFlags.DisableRendering;
            set
            {
                var oldFlags = m_Flags;
                m_Flags = value ? m_Flags | VisualElementFlags.DisableRendering : m_Flags & ~VisualElementFlags.DisableRendering;
                if (oldFlags != m_Flags)
                {
                    IncrementVersion(VersionChangeType.DisableRendering);
                }
            }
        }

        // parent in visual tree
        private VisualElement m_PhysicalParent;
        private VisualElement m_LogicalParent;

        // Mirrors m_LogicalParent into the VisualElementSelectorData component so the native
        // selector matcher can chase parents via a direct pointer. Must be called from every
        // site that assigns m_LogicalParent. Pass null when there is no logical parent.
        // Safe to call on a released element (e.g. during recursive cleanup): the layoutNode is
        // already gone in that case and there is nothing left to update.
        private void UpdateHierarchySelectorData(VisualElement logicalParent)
        {
            if (resourcesReleased)
                return;

            unsafe
            {
                m_SelectorDataPtr->logicalParent = logicalParent != null ? logicalParent.selectorDataPtr : null;
            }
        }

        /// <summary>
        /// The parent of this VisualElement.
        /// </summary>
        /// <remarks>
        /// Unlike the <see cref="Hierarchy.parent"/> property, this property reflects for logical hierarchy.
        /// For example, if you add an element to a <see cref="T:UnityEngine.UIElements.ScrollView"/>, the logical parent of this element is
        /// the ScrollView itself, whereas the physical parent returned by the <see cref="Hierarchy.parent"/> property
        /// returns a child of <see cref="T:UnityEngine.UIElements.ScrollView"/> which acts as the parent of your element.
        /// </remarks>
        public VisualElement parent
        {
            get
            {
                return m_LogicalParent;
            }
        }

        [NoAutoStaticsCleanup]
        static readonly List<VisualElement> s_EmptyList = new List<VisualElement>();
        private List<VisualElement> m_Children;

        // each element has a ref to the root panel for internal bookkeeping
        // this will be null until a visual tree is added to a panel
        internal BaseVisualElementPanel elementPanel
        {
            [VisibleToOtherModules("UnityEditor.GraphToolkitModule", "UnityEditor.UIToolkitAuthoringModule", "UnityEngine.UIElementsControlsModule")]
            get;
            private set;
        }

        /// <summary>
        /// The panel onto which this VisualElement is attached.
        /// </summary>
        [CreateProperty(ReadOnly = true)]
        public IPanel panel { get { return elementPanel; } }

        /// <summary>
        /// Logical container where child elements are added.
        /// If a child is added to this element, the child is added to this element's content container instead.
        /// </summary>
        /// <remarks>
        /// When iterating over the  <see cref="VisualElement.Children"/> of an element, the
        /// element's content container hierarchy is used instead of the element itself.
        /// This can lead to unexpected results, such as elements being ignored by the navigation events
        /// if they are not directly in the content container's hierarchy. Refer to <see cref="IFocusRing" /> for more information.
        ///
        /// If the content container is the same as the element itself, child elements are added directly to the element.
        /// This is true for most elements but can be overridden by more complex types.
        ///
        /// The <see cref="T:UnityEngine.UIElements.ScrollView"/>, for example, has a content container that is different from itself.
        /// In that case, child elements added to the scroll view are added to its content container element instead.
        /// While the physical parent (<see cref="VisualElement.Hierarchy.parent"/>) of the child elements is the
        /// scroll view's content container element, their logical parent (<see cref="VisualElement.parent"/>)
        /// still refers to the scroll view itself.
        /// Since some of the scroll view's focusable children are not part of its logical hierarchy, like its
        /// <see cref="T:UnityEngine.UIElements.Scroller"/> elements, these focusable children are not considered by default when using
        /// sequential navigation.
        /// Refer to
        /// [[wiki:UIE-faq-event-and-input-system|How can I change what element is focused next]]
        /// for an example of a workaround solution if the default navigation rules don't correspond to your needs.
        /// </remarks>
        /// <seealso cref="VisualElement.hierarchy"/>
        /// <seealso cref="VisualElement.Children"/>
        public virtual VisualElement contentContainer
        {
            get { return this; }
        }

        // Stays a field: CloneSetupRecursively sets it on every element of a cloned tree, so it is
        // paid for by most elements anyway and private-component storage would cost more than it saves.
        private VisualTreeAsset m_VisualTreeAssetSource = null;

        /// <summary>
        /// Stores the asset reference, if the generated element is cloned from a VisualTreeAsset.
        /// </summary>
        [CreateProperty(ReadOnly = true)]
        public VisualTreeAsset visualTreeAssetSource
        {
            get => m_VisualTreeAssetSource;
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            internal set => m_VisualTreeAssetSource = value;
        }

        [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
        internal VisualElementAsset visualElementAsset
        {
            get => (VisualElementAsset)GetProperty(k_VisualElementAssetPropertyName);
            set => SetProperty(k_VisualElementAssetPropertyName, value);
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal TemplateAsset templateAsset
        {
            get => (TemplateAsset)GetProperty(k_LinkedTemplateAssetOwnerPropertyName);
            set => SetProperty(k_LinkedTemplateAssetOwnerPropertyName, value);
        }

        /// <summary>
        /// Adds an element to the <see cref="VisualElement.contentContainer">contentContainer</see> of this element.
        /// </summary>
        /// <remarks>
        /// Adds the child element to the <see cref="VisualElement.hierarchy">hierarchy</see> if this element is the content container; otherwise, adds the child element to the content container of this element.
        ///\\
        /// Exits without performing any action if the child element is <see langword="null"/>.
        ///\\
        /// Throws an InvalidOperationException if the contentContainer is <see langword="null"/>.
        /// </remarks>
        /// <param name="child">The child element to add to the content container.</param>
        /// <example>
        /// The following example shows how to add a [[Button]] to a visual element.
        /// <code source="../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/VisualElement_Add.cs"/>
        /// </example>
        public void Add(VisualElement child)
        {
            if (child == null)
            {
                return;
            }

            var container = contentContainer;

            if (container == null)
            {
                throw new InvalidOperationException("You cannot add a child to this VisualElement because its contentContainer is null. To add directly to its hierarchy, use hierarchy.Add().");
            }
            else if (container == this)
            {
                hierarchy.Add(child);
            }
            else
            {
                container?.Add(child);
            }
            child.m_LogicalParent = this;
            child.UpdateHierarchySelectorData(this);
        }

        internal void Add(VisualElement child, bool ignoreContentContainer)
        {
            if (ignoreContentContainer)
                hierarchy.Add(child);
            else
                Add(child);
        }

        /// <summary>
        /// Insert an element into this element's contentContainer
        /// </summary>
        public void Insert(int index, VisualElement element)
        {
            if (element == null)
            {
                return;
            }

            var container = contentContainer;

            if (container == null)
            {
                return;
            }
            else if (container == this)
            {
                hierarchy.Insert(index, element);
            }
            else
            {
                container.Insert(index, element);
            }

            element.m_LogicalParent = this;
            element.UpdateHierarchySelectorData(this);
        }

        internal void Insert(int index, VisualElement element, bool ignoreContentContainer)
        {
            if (ignoreContentContainer)
                hierarchy.Insert(index, element);
            else
                Insert(index, element);
        }

        /// <summary>
        /// Removes this child from the <see cref="hierarchy"/> of its <see cref="contentContainer"/>.
        /// </summary>
        /// <param name="element"> The child to be removed.</param>
        /// <remarks>
        /// If the child is not found in the hierarchy, an ArgumentException will be thrown.
        /// </remarks>
        public void Remove(VisualElement element)
        {
            if (contentContainer == this)
            {
                hierarchy.Remove(element);
            }
            else
            {
                contentContainer?.Remove(element);
            }
        }

        /// <summary>
        /// Removes a child, at the provided index, from the list of children of the current element.
        /// </summary>
        /// <remarks>
        /// Removes the element from both the child list and the layout list. This also removes and invalidates the rendering data of the element at the index
        /// and its descendants. As a result, this is an O(n) operation where n is the total number of
        /// descendants.
        ///\\
        ///\\
        /// If the index is out of range, it throws an exception.
        ///\\
        ///\\
        /// __Note__: Avoid removing an element during a layout pass to prevent invalid operation exceptions and potential side effects.
        /// </remarks>
        public void RemoveAt(int index)
        {
            if (contentContainer == this)
            {
                hierarchy.RemoveAt(index);
            }
            else
            {
                contentContainer?.RemoveAt(index);
            }
        }

        /// <summary>
        /// Removes all child elements from this element's <see cref="contentContainer"/>.
        /// </summary>
        /// <remarks>
        ///
        /// Only the child elements are removed, not the element itself.
        ///
        /// To remove all descendants, use the <see cref="Clear(VisualElementClearOptions)"/> overload with the <see cref="VisualElementClearOptions.Recursive"/> flag.
        /// </remarks>
        public void Clear()
        {
            Clear(VisualElementClearOptions.None);
        }

        /// <summary>
        /// Removes all child elements from this element's <see cref="contentContainer"/>, using the specified options. Use this method to reduce memory usage.
        /// </summary>
        /// <param name="options">Allows which actions are performed when clearing the children.</param>
        /// <remarks>
        ///
        /// Only the child elements are removed, not the element itself.
        ///
        /// The default option only removes the immediate children and doesn't perform additional actions.
        ///
        /// To remove all descendants from their parent, specify the <see cref="VisualElementClearOptions.Recursive"/> flag.
        ///
        /// To invoke the <see cref="VisualElement.ReleaseResources"/> method on all descendants, specify the <see cref="VisualElementClearOptions.RecursiveReleaseResources"/> flag.
        /// This flag implies that the hierarchy is cleared recursively, because an element must have no children when it is released.
        ///
        /// You can use the combination of these flags to clear a large number of elements from the hierarchy and immediately release resources to reduce memory usage. For more information, refer to <see cref="VisualElement.ReleaseResources"/>.
        /// This method also removes internal parent-child relationships between elements, which can improve garbage collection and troubleshoot memory leaks.
        /// </remarks>
        /// <example>
        /// The following example shows how to use this method to reduce memory usage when a custom EditorWindow is closed.
        /// <code source="../../../Modules/UIElements/Tests/UIElementsExamples/Assets/ui-toolkit-manual-code-examples/doc-examples/VisualElementRecursiveReleaseExample.cs"/>
        /// </example>
        /// <example>
        /// The following example shows how to release elements when implementing object pooling:
        /// <code source="../../../Modules/UIElements/Tests/UIElementsExamples/Assets/ui-toolkit-manual-code-examples/doc-examples/VisualElementPoolExampleWindow.cs"/>
        /// </example>
        public void Clear(VisualElementClearOptions options)
        {
            if (contentContainer == this)
            {
                hierarchy.Clear(options);
            }
            else
            {
                contentContainer?.Clear(options);
            }
        }

        /// <summary>
        /// Retrieves the child element at a specific index.
        /// </summary>
        /// <param name="index">The index of the element.</param>
        public VisualElement ElementAt(int index)
        {
            return this[index];
        }

        /// <summary>
        /// Retrieves the child element at a specific index.
        /// </summary>
        /// <param name="key">The index of the element.</param>
        public VisualElement this[int key]
        {
            get
            {
                if (contentContainer == this)
                {
                    return hierarchy[key];
                }

                return contentContainer ? [key];
            }
        }

        /// <summary>
        ///  Number of child elements in this object's contentContainer.
        ///
        /// </summary>
        [CreateProperty(ReadOnly = true)]
        public int childCount
        {
            get
            {
                if (contentContainer == this)
                {
                    return hierarchy.childCount;
                }
                return contentContainer?.childCount ?? 0;
            }
        }

        internal int ChildCount(bool ignoreContentContainer)
        {
            if (ignoreContentContainer)
                return hierarchy.childCount;
            return childCount;
        }

        /// <summary>
        /// Retrieves the child index of the specified VisualElement.
        /// </summary>
        /// <param name="element">The child element to retrieve.</param>
        /// <returns>The index of the child, or -1 if the child is not found.</returns>
        public int IndexOf(VisualElement element)
        {
            if (contentContainer == this)
            {
                return hierarchy.IndexOf(element);
            }
            return contentContainer?.IndexOf(element) ?? -1;
        }

        internal int IndexOf(VisualElement element, bool ignoreContentContainer)
        {
            if (ignoreContentContainer)
                return hierarchy.IndexOf(element);
            return IndexOf(element);
        }

        /// <summary>
        /// Retrieves a specific child element by following a path of element indexes down through the visual tree.
        /// Use this method along with <see cref="FindElementInTree"/>.
        /// </summary>
        /// <param name="childIndexes">An array of indexes that represents the path of elements that this method follows through the visual tree.</param>
        /// <returns>The child element, or null if the child is not found.</returns>
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal VisualElement ElementAtTreePath(List<int> childIndexes)
        {
            VisualElement child = this;
            foreach (var index in childIndexes)
            {
                if (index >= 0 && index < child.hierarchy.childCount)
                {
                    child = child.hierarchy[index];
                }
                else
                {
                    return null;
                }
            }

            return child;
        }

        /// <summary>
        /// Fills an array with indexes representing the path to the specified element, down the tree.
        /// Use this method along with <see cref="ElementAtTreePath"/>.
        /// </summary>
        /// <param name="element">The element to look for.</param>
        /// <param name="outChildIndexes">An empty list that this method fills with the indexes of child elements.</param>
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal bool FindElementInTree(VisualElement element, List<int> outChildIndexes)
        {
            var child = element;
            var hierarchyParent = child.hierarchy.parent;

            while (hierarchyParent != null)
            {
                outChildIndexes.Insert(0, hierarchyParent.hierarchy.IndexOf(child));

                if (hierarchyParent == this)
                {
                    return true;
                }

                child = hierarchyParent;
                hierarchyParent = hierarchyParent.hierarchy.parent;
            }

            outChildIndexes.Clear();
            return false;
        }

        /// <summary>
        /// Returns the elements from its contentContainer.
        /// </summary>
        /// <remarks>
        /// The elements returned by this method are the logical children of the element.
        /// This might differ from the physical children of the element if the element's contentContainer
        /// property doesn't return the element itself. For more information, refer to <see cref="VisualElement.contentContainer"/>.
        ///
        /// To access the physical children of the element, use <see cref="VisualElement.Hierarchy.Children"/>.
        /// </remarks>
        /// <seealso cref="VisualElement.contentContainer"/>
        /// <seealso cref="VisualElement.hierarchy"/>
        public IEnumerable<VisualElement> Children()
        {
            return children;
        }

        internal IReadOnlyList<VisualElement> children
        {
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            get
            {
                if (contentContainer == this)
                    return hierarchy.children;

                return contentContainer?.children ?? s_EmptyList;
            }
        }

        /// <summary>
        /// Reorders child elements from this VisualElement contentContainer.
        /// </summary>
        /// <param name="comp">The sorting criteria.</param>
        public void Sort(Comparison<VisualElement> comp)
        {
            if (contentContainer == this)
            {
                hierarchy.Sort(comp);
            }
            else
            {
                contentContainer?.Sort(comp);
            }
        }

        /// <summary>
        /// Brings this element to the end of its parent children list. The element will be visually in front of any overlapping sibling elements.
        /// </summary>
        public void BringToFront()
        {
            if (hierarchy.parent == null)
                return;

            hierarchy.parent.hierarchy.BringToFront(this);
        }

        /// <summary>
        /// Sends this element to the beginning of its parent children list. The element will be visually behind any overlapping sibling elements.
        /// </summary>
        public void SendToBack()
        {
            if (hierarchy.parent == null)
                return;

            hierarchy.parent.hierarchy.SendToBack(this);
        }

        /// <summary>
        /// Places this element right before the sibling element in their parent children list. If the element and the sibling position overlap, the element will be visually behind of its sibling.
        /// </summary>
        /// <param name="sibling">The sibling element.</param>
        /// <remarks>
        /// The elements must be siblings.
        /// </remarks>
        public void PlaceBehind(VisualElement sibling)
        {
            if (sibling == null)
            {
                throw new ArgumentNullException(nameof(sibling));
            }

            if (hierarchy.parent == null || sibling.hierarchy.parent != hierarchy.parent)
            {
                throw new ArgumentException("VisualElements are not siblings");
            }

            hierarchy.parent.hierarchy.PlaceBehind(this, sibling);
        }

        /// <summary>
        /// Places this element right after the sibling element in their parent children list. If the element and the sibling position overlap, the element will be visually in front of its sibling.
        /// </summary>
        /// <param name="sibling">The sibling element.</param>
        /// <remarks>
        /// The elements must be siblings.
        /// </remarks>
        public void PlaceInFront(VisualElement sibling)
        {
            if (sibling == null)
            {
                throw new ArgumentNullException(nameof(sibling));
            }

            if (hierarchy.parent == null || sibling.hierarchy.parent != hierarchy.parent)
            {
                throw new ArgumentException("VisualElements are not siblings");
            }

            hierarchy.parent.hierarchy.PlaceInFront(this, sibling);
        }

        /// <summary>
        /// Override this method to react to new elements being added to this element's children list.
        /// </summary>
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal virtual void OnChildAdded(VisualElement child) { }

        /// <summary>
        /// Override this method to react to existing elements being removed from this element's children list.
        /// </summary>
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal virtual void OnChildRemoved(VisualElement child) { }

        /// <summary>
        /// Hierarchy is a struct allowing access to the hierarchy of visual elements
        /// </summary>
        public readonly struct Hierarchy
        {
            private const string k_InvalidHierarchyChangeMsg = "Cannot modify VisualElement hierarchy during layout calculation";
            private const string k_HierarchyCycleMsg = "Cannot insert an element under one of its own descendants, as this would create a cycle in the hierarchy. Remove the descendant from the element first.";

            private readonly VisualElement m_Owner;

            /// <summary>
            /// The physical parent of this element in the hierarchy.
            /// </summary>
            public VisualElement parent
            {
                get { return m_Owner.m_PhysicalParent; }
            }

            internal List<VisualElement> children => m_Owner.m_Children;

            internal Hierarchy(VisualElement element)
            {
                m_Owner = element;
            }

            void ValidateElementCanBeModified()
            {
                if (m_Owner.elementPanel != null && m_Owner.elementPanel.duringLayoutPhase)
                    throw new InvalidOperationException(k_InvalidHierarchyChangeMsg);

                if (m_Owner.resourcesReleased)
                    throw new InvalidOperationException(k_ElementReleaseExceptionMessage);
            }

            /// <summary>
            /// Adds an element to this element's `contentContainer`.
            /// </summary>
            public void Add(VisualElement child)
            {
                if (child == null)
                    throw new ArgumentException("Cannot add null child");

                Insert(childCount, child);
            }

            /// <summary>
            /// Insert an element into this element's contentContainer
            /// </summary>
            public void Insert(int index, VisualElement child)
            {
                if (child == null)
                    throw new ArgumentException("Cannot insert null child");

                if (index > childCount)
                    throw new ArgumentOutOfRangeException("Index out of range: " + index);

                if (child == m_Owner)
                    throw new ArgumentException("Cannot insert element as its own child");

                if (child.m_Children.Count > 0 && child.Contains(m_Owner))
                    throw new ArgumentException(k_HierarchyCycleMsg);

                ValidateElementCanBeModified();

                if (child.resourcesReleased)
                    throw new InvalidOperationException("You can't insert a VisualElement after its resources are released. This usually happens when PanelRenderer releases elements during UI reload or cleanup. Make sure that you don't hold stale references to elements.");

                var oldParent = child.hierarchy.parent;
                if (oldParent != null)
                {
                    oldParent.hierarchy.Remove(child);

                    var retainedParent = child.hierarchy.parent;
                    if (retainedParent != null)
                    {
                        child.SetPanel(retainedParent.elementPanel);
                        throw new InvalidOperationException("A detach or child-removed callback moved the VisualElement to another parent while it was being inserted.");
                    }

                    // A detach or child-removed callback may have moved m_Owner under child.
                    if (child.m_Children.Count > 0 && child.Contains(m_Owner))
                        throw new ArgumentException(k_HierarchyCycleMsg);
                }

                if (ReferenceEquals(m_Owner.m_Children, s_EmptyList))
                {
                    // This list will be released if the element is cleared of its children
                    // Which we now recommend doing in contexts where many VisualElements are created/finalized
                    m_Owner.m_Children = VisualElementChildListPool.Get();
                }

                if (m_Owner.layoutNode.UsesMeasure)
                {
                    m_Owner.RemoveMeasureFunction();
                }

                PutChildAtIndex(child, index);

                int imguiContainerCount = child.imguiContainerDescendantCount + (child.isIMGUIContainer ? 1 : 0);
                if (imguiContainerCount > 0)
                {
                    m_Owner.ChangeIMGUIContainerCount(imguiContainerCount);
                }

                bool childWasEnabledInHierarchy = child.enabledInHierarchy;

                child.PropagateParentEnabled(m_Owner.enabledInHierarchy);

                child.hierarchy.SetParent(m_Owner);

                if (childWasEnabledInHierarchy && !m_Owner.enabledInHierarchy)
                    child.BlurHierarchyImmediately();

                if (child.languageDirection == LanguageDirection.Inherit)
                    child.localLanguageDirection = m_Owner.localLanguageDirection;

                child.InvokeHierarchyChanged(HierarchyChangeType.AddedToParent);
                child.IncrementVersion(VersionChangeType.Hierarchy);
                m_Owner.IncrementVersion(VersionChangeType.Hierarchy);
                m_Owner.OnChildAdded(child);
            }

            /// <summary>
            /// Removes this child from the hierarchy.
            /// </summary>
            /// <remarks>
            /// This method will first calculate the index of the child, followed by calling the <see cref="RemoveAt(int)"/> method to remove it from the hierarchy.
            /// If the element is null or not present in the hierarchy, an exception will be thrown.
            /// </remarks>
            public void Remove(VisualElement child)
            {
                if (child == null)
                    throw new ArgumentException("Cannot remove null child");

                if (child.hierarchy.parent != m_Owner)
                    throw new ArgumentException("This VisualElement is not my child");

                int index = m_Owner.m_Children.IndexOf(child);
                RemoveAt(index);
            }

            /// <summary>
            /// Removes a child, at the provided index, from the contentContainer of the current element.
            /// </summary>
            /// <remarks>
            /// Removes the element from both the child list and the layout list. This also releases the rendering data of the element at the index
            /// and its descendants. As a result, this is an O(n) operation where n is the total number of
            /// descendants.
            ///\\
            ///\\
            /// If the index is out of range, an exception will be thrown.
            ///\\
            ///\\
            /// __Note__: Avoid removing an element during a layout pass to prevent invalid operation exceptions and potential side effects.
            /// </remarks>
            public void RemoveAt(int index)
            {
                ValidateElementCanBeModified();

                if (index < 0 || index >= childCount)
                    throw new ArgumentOutOfRangeException("Index out of range: " + index);

                var child = m_Owner.m_Children[index];

                if (child.elementPanel is RuntimePanel { isFlat: false } runtimePanel)
                {
                    WorldSpaceDataStore.ClearWorldSpaceData(child);
                }

                child.InvokeHierarchyChanged(HierarchyChangeType.RemovedFromParent);
                RemoveChildAtIndex(index);

                int imguiContainerCount = child.imguiContainerDescendantCount + (child.isIMGUIContainer ? 1 : 0);
                if (imguiContainerCount > 0)
                {
                    m_Owner.ChangeIMGUIContainerCount(-imguiContainerCount);
                }

                child.hierarchy.SetParent(null);

                if (childCount == 0)
                {
                    ReleaseChildList();

                    if (m_Owner.requireMeasureFunction)
                        m_Owner.AssignMeasureFunction();
                }

                // Child is detached from the panel, notify using the panel directly.
                m_Owner.elementPanel?.OnVersionChanged(child, VersionChangeType.Hierarchy);
                m_Owner.IncrementVersion(VersionChangeType.Hierarchy);
                m_Owner.OnChildRemoved(child);
            }

            /// <summary>
            /// Removes all child elements from this element's hierarchy.
            /// </summary>
            /// <remarks>
            /// Unlike <see cref="VisualElement.Clear()"/>, this method ignores the element's <see cref="contentContainer"/>.
            ///
            /// Only the child elements are removed, not the element itself.
            /// Only the immediate children are removed. To remove all descendants, use the <see cref="VisualElement.Hierarchy.Clear(VisualElementClearOptions)"/> overload with the <see cref="VisualElementClearOptions.Recursive"/> flag.
            /// </remarks>
            public void Clear()
            {
                Clear(VisualElementClearOptions.None);
            }

            /// <summary>
            /// Removes all child elements from this element's hierarchy, using the specified options. Use this method to reduce memory usage.
            /// </summary>
            /// <param name="options">Allows which actions are performed when clearing the children.</param>
            /// <remarks>
            /// Unlike <see cref="VisualElement.Clear(VisualElementClearOptions)"/>, this method ignores the element's <see cref="contentContainer"/>.
            ///
            /// Only the child elements are removed, not the element itself.
            ///
            /// Using default options, only the immediate children are removed and no additional action is performed.
            ///
            /// To remove all descendants from their parent, specify the <see cref="VisualElementClearOptions.Recursive"/> flag.
            ///
            /// To invoke the <see cref="VisualElement.ReleaseResources"/> method on all descendants, specify the <see cref="VisualElementClearOptions.RecursiveReleaseResources"/> flag.
            /// This flag implies that the hierarchy is cleared recursively, because an element must have no children when it is released.
            ///
            /// You can use the combination of these flags to clear a large number of elements from the hierarchy and immediately release resources to reduce memory usage. For more information, refer to <see cref="VisualElement.ReleaseResources"/>.
            /// It also removes internal parent and child relationships between elements, which can help with garbage collection speed and troubleshooting memory leaks.
            /// </remarks>
            /// <example>
            /// The following example shows how to use this method to reduce memory usage when a custom EditorWindow is closed.
            /// <code source="../../../Modules/UIElements/Tests/UIElementsExamples/Assets/ui-toolkit-manual-code-examples/doc-examples/VisualElementRecursiveReleaseExample.cs"/>
            /// The following example shows how to release elements when implementing object pooling:
            /// <code source="../../../Modules/UIElements/Tests/UIElementsExamples/Assets/ui-toolkit-manual-code-examples/doc-examples/VisualElementPoolExampleWindow.cs"/>
            /// </example>
            public void Clear(VisualElementClearOptions options)
            {
                ValidateElementCanBeModified();

                if (childCount > 0)
                {
                    // Copy children to a temporary list because removing child elements from
                    // the panel may trigger modifications (DetachFromPanelEvent callback)
                    // of the same list while we are in the foreach loop.
                    var elements = VisualElementListPool.Copy(m_Owner.m_Children);

                    if (m_Owner.elementPanel is RuntimePanel { isFlat: false } runtimePanel)
                    {
                        foreach (var child in m_Owner.m_Children)
                            WorldSpaceDataStore.ClearWorldSpaceData(child);
                    }

                    // About the clearNativeData flag:
                    // We can sometimes skip this operation if we know the native side will be recycled
                    static void ClearInternal(Hierarchy hierarchy, bool clearNativeData = true)
                    {
                        hierarchy.ReleaseChildList();

                        if (!clearNativeData)
                            return;
                        hierarchy.m_Owner.layoutNode.Clear();

                        if (hierarchy.m_Owner.requireMeasureFunction)
                            hierarchy.m_Owner.AssignMeasureFunction();
                    }

                    ClearInternal(this, clearNativeData: true);

                    var elementAndDescendants = VisualElementListPool.Get();
                    foreach (VisualElement e in elements)
                    {
                        e.InvokeHierarchyChanged(HierarchyChangeType.RemovedFromParent);

                        // In the simple case, we use the standard process
                        if ((options & VisualElementClearOptions.Recursive) == 0 || e.hierarchy.childCount == 0)
                        {
                            e.hierarchy.SetParent(null);
                        }
                        // If we need to clear recursively, we gather all descendants first
                        // to avoid multiple traversals of the same hierarchy
                        else
                        {
                            elementAndDescendants.Clear();
                            elementAndDescendants.Add(e);
                            e.GatherAllChildren(elementAndDescendants);

                            // Note: list is updated automatically if callbacks modify hierarchy
                            e.hierarchy.SetParent(null, elementAndDescendants);
                        }

                        m_Owner.elementPanel?.OnVersionChanged(e, VersionChangeType.Hierarchy);
                        m_Owner.OnChildRemoved(e);

                        if ((options & VisualElementClearOptions.Recursive) == 0)
                            continue;

                        bool releaseResources = (options & VisualElementClearOptions.RecursiveReleaseResources) == VisualElementClearOptions.RecursiveReleaseResources;

                        ClearInternal(e.hierarchy, clearNativeData:!releaseResources);

                        if (releaseResources)
                        {
                            e.ReleaseResourcesNoChecks();
                        }

                        // We skip the first element because it's 'e' which is already handled above
                        // This path is specialized because we know the panel is already detached from all these elements
                        for (int i = 1; i < elementAndDescendants.Count; i++)
                        {
                            var descendant = elementAndDescendants[i];

                            ClearInternal(descendant.hierarchy, clearNativeData:!releaseResources);

                            // Note: we do not invoke any OnChildRemoved() here
                            // There isn't anything useful to do for implementations of this internal virtual method
                            // because their entire hierarchy is being cleared
                            descendant.m_PhysicalParent = null;
                            descendant.m_LogicalParent = null;


                            if (releaseResources)
                            {
                                descendant.ReleaseResourcesNoChecks();
                            }
                            else
                            {
                                // Only update this data if we're not releasing the node
                                // since otherwise nothing should be able to access this stale data
                                descendant.UpdateHierarchySelectorData(null);
                            }
                        }
                    }
                    VisualElementListPool.Release(elementAndDescendants);

                    if (m_Owner.imguiContainerDescendantCount > 0)
                    {
                        int totalChange = m_Owner.imguiContainerDescendantCount;

                        if (m_Owner.isIMGUIContainer)
                        {
                            totalChange--;
                        }

                        m_Owner.ChangeIMGUIContainerCount(-totalChange);
                    }
                    VisualElementListPool.Release(elements);

                    m_Owner.IncrementVersion(VersionChangeType.Hierarchy);
                }
            }

            [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
            internal void BringToFront(VisualElement child)
            {
                if (childCount > 1)
                {
                    int index = m_Owner.m_Children.IndexOf(child);

                    if (index >= 0 && index < childCount - 1)
                    {
                        MoveChildElement(child, index, childCount);
                    }
                }
            }

            [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
            internal void SendToBack(VisualElement child)
            {
                if (childCount > 1)
                {
                    int index = m_Owner.m_Children.IndexOf(child);

                    if (index > 0)
                    {
                        MoveChildElement(child, index, 0);
                    }
                }
            }

            internal void PlaceBehind(VisualElement child, VisualElement over)
            {
                if (childCount > 0)
                {
                    int currenIndex = m_Owner.m_Children.IndexOf(child);
                    if (currenIndex < 0)
                        return;

                    int nextIndex = m_Owner.m_Children.IndexOf(over);
                    if (nextIndex > 0 && currenIndex < nextIndex)
                    {
                        nextIndex--;
                    }

                    MoveChildElement(child, currenIndex, nextIndex);
                }
            }

            internal void PlaceInFront(VisualElement child, VisualElement under)
            {
                if (childCount > 0)
                {
                    int currentIndex = m_Owner.m_Children.IndexOf(child);
                    if (currentIndex < 0)
                        return;

                    int nextIndex = m_Owner.m_Children.IndexOf(under);
                    if (currentIndex > nextIndex)
                    {
                        nextIndex++;
                    }

                    MoveChildElement(child, currentIndex, nextIndex);
                }
            }

            private void MoveChildElement(VisualElement child, int currentIndex, int nextIndex)
            {
                ValidateElementCanBeModified();

                child.InvokeHierarchyChanged(HierarchyChangeType.RemovedFromParent);
                RemoveChildAtIndex(currentIndex);
                PutChildAtIndex(child, nextIndex);
                child.InvokeHierarchyChanged(HierarchyChangeType.AddedToParent);

                m_Owner.IncrementVersion(VersionChangeType.Hierarchy);
            }

            /// <summary>
            ///  Number of child elements in this object's contentContainer
            ///
            /// </summary>
            public int childCount
            {
                get
                {
                    return m_Owner.m_Children.Count;
                }
            }

            /// <summary>
            /// Returns the element at the specified index in the hierarchy
            /// </summary>
            /// <remarks>
            /// Throws an <see cref="IndexOutOfRangeException"/> exception if the index is invalid.
            /// </remarks>
            /// <param name="key">The index of the child</param>
            /// <returns>The <see cref="VisualElement"/> at this index</returns>
            public VisualElement this[int key]
            {
                get
                {
                    return m_Owner.m_Children[key];
                }
            }

            /// <summary>
            /// Retrieves the index of the specified VisualElement in the Hierarchy.
            /// </summary>
            /// <param name="element">The element to return the index for.</param>
            /// <returns>The index of the element, or -1 if the element is not found.</returns>
            public int IndexOf(VisualElement element)
            {
                return m_Owner.m_Children.IndexOf(element);
            }

            /// <summary>
            /// Retrieves the child element at position
            /// </summary>
            public VisualElement ElementAt(int index)
            {
                return this[index];
            }

            /// <summary>
            /// Returns the physical children of the element.
            /// </summary>
            /// <remarks>
            /// This might differ from the logical children of the element if the element's contentContainer
            /// property doesn't return the element itself. For more information, refer to <see cref="VisualElement.contentContainer"/>.
            /// </remarks>
            public IEnumerable<VisualElement> Children()
            {
                return m_Owner.m_Children;
            }

            // Please keep in sync with version below
            private void SetParent(VisualElement value)
            {
                m_Owner.m_PhysicalParent = value;
                m_Owner.m_LogicalParent = value;
                m_Owner.UpdateHierarchySelectorData(value);

                m_Owner.DirtyNextParentWithEventInterests();
                m_Owner.SetPanel(value?.elementPanel);
                if (m_Owner.m_PhysicalParent != value)
                    Debug.LogError("Modifying the parent of a VisualElement while it’s already being modified is not allowed and can cause undefined behavior. Did you change the hierarchy during an AttachToPanelEvent or DetachFromPanelEvent?");
            }

            // Please keep in sync with version above
            // This call potentially saves an additional walkdown of the hierarchy when the caller already has the list of descendants
            private void SetParent(VisualElement value, List<VisualElement> selfAndDescendants)
            {
                m_Owner.m_PhysicalParent = value;
                m_Owner.m_LogicalParent = value;
                m_Owner.UpdateHierarchySelectorData(value);

                m_Owner.DirtyNextParentWithEventInterests();
                m_Owner.SetPanelBatched(value?.elementPanel, selfAndDescendants);
                if (m_Owner.m_PhysicalParent != value)
                    Debug.LogError("Modifying the parent of a VisualElement while it’s already being modified is not allowed and can cause undefined behavior. Did you change the hierarchy during an AttachToPanelEvent or DetachFromPanelEvent?");
            }

            /// <summary>
            /// Reorders child elements from this VisualElement contentContainer.
            /// </summary>
            /// <param name="comp">Sorting criteria.</param>
            public void Sort(Comparison<VisualElement> comp)
            {
                ValidateElementCanBeModified();

                if (childCount > 1)
                {
                    m_Owner.m_Children.Sort(comp);

                    m_Owner.layoutNode.Clear();
                    foreach (var child in m_Owner.m_Children)
                    {
                        m_Owner.layoutNode.AddChild(child.layoutNode);
                    }

                    m_Owner.InvokeHierarchyChanged(HierarchyChangeType.ChildrenReordered);
                    m_Owner.IncrementVersion(VersionChangeType.Hierarchy);
                }
            }

            // manipulates the children list (without sending events or dirty flags)
            private void PutChildAtIndex(VisualElement child, int index)
            {
                if (index >= childCount)
                {
                    m_Owner.m_Children.Add(child);
                    m_Owner.layoutNode.AddChild(child.layoutNode);
                }
                else
                {
                    var nextChild = this[index];
                    m_Owner.m_Children.Insert(index, child);
                    m_Owner.layoutNode.InsertBefore(nextChild.layoutNode, child.layoutNode);
                }
            }

            // manipulates the children list (without sending events or dirty flags)
            private void RemoveChildAtIndex(int index)
            {
                var child = this[index];
                m_Owner.m_Children.RemoveAt(index);
                m_Owner.layoutNode.RemoveChild(child.layoutNode);
            }

            private void ReleaseChildList()
            {
                if (!ReferenceEquals(m_Owner.m_Children, s_EmptyList))
                {
                    var children = m_Owner.m_Children;
                    m_Owner.m_Children = s_EmptyList;
                    VisualElementChildListPool.Release(children);
                }
            }

            /// <summary>
            /// Compares instances of the Hierarchy struct for equality.
            /// </summary>
            /// <param name="other">The structure to compare with.</param>
            /// <returns>Returns true if the two instances refer to the same element, false otherwise.</returns>
            public bool Equals(Hierarchy other)
            {
                return other == this;
            }

            /// <undoc/>
            public override bool Equals(object obj)
            {
                if (ReferenceEquals(null, obj)) return false;
                return obj is Hierarchy && Equals((Hierarchy)obj);
            }

            public override int GetHashCode()
            {
                return (m_Owner != null ? m_Owner.GetHashCode() : 0);
            }

            /// <summary>
            /// Compares instances of the Hierarchy struct for equality.
            /// </summary>
            /// <param name="x">The left operand of the comparison.</param>
            /// <param name="y">The right operand of the comparison.</param>
            /// <returns>Returns true if the two instances refer to the same element, false otherwise.</returns>
            public static bool operator==(Hierarchy x, Hierarchy y)
            {
                return ReferenceEquals(x.m_Owner, y.m_Owner);
            }

            /// <summary>
            /// Compares instances of the Hierarchy struct for inequality.
            /// </summary>
            /// <param name="x">The left operand of the comparison.</param>
            /// <param name="y">The right operand of the comparison.</param>
            /// <returns>Returns false if the two instances refer to the same element, true otherwise.</returns>
            public static bool operator!=(Hierarchy x, Hierarchy y)
            {
                return !(x == y);
            }
        }

        /// <summary>
        /// Removes this element from its parent hierarchy.
        /// </summary>
        public void RemoveFromHierarchy()
        {
            if (hierarchy.parent != null)
            {
                hierarchy.parent.hierarchy.Remove(this);
            }
        }

        /// <summary>
        /// Walks up the hierarchy, starting from this element, and returns the first VisualElement of this type
        /// </summary>
        public T GetFirstOfType<T>() where T : class
        {
            if (this is T casted)
                return casted;
            return GetFirstAncestorOfType<T>();
        }

        /// <summary>
        /// Walks up the hierarchy, starting from this element's parent, and returns the first VisualElement of this type
        /// </summary>
        public T GetFirstAncestorOfType<T>() where T : class
        {
            VisualElement ancestor = hierarchy.parent;
            while (ancestor != null)
            {
                if (ancestor is T castedAncestor)
                {
                    return castedAncestor;
                }
                ancestor = ancestor.hierarchy.parent;
            }
            return null;
        }

        /// <summary>
        /// Walks up the hierarchy, starting from this element's parent, and returns the first VisualElement that satisfies the predicate.
        /// </summary>
        /// <param name="predicate">The predicate to be satisfied by the ancestor to find.</param>
        /// <returns>The first ancestor satisfying the predicate or null otherwise.</returns>
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule", "UnityEditor.GraphToolkitModule", "UnityEngine.UIElementsControlsModule")]
        internal VisualElement GetFirstAncestorWhere(Predicate<VisualElement> predicate)
        {
            VisualElement ancestor = hierarchy.parent;
            while (ancestor != null)
            {
                if (predicate(ancestor))
                {
                    return ancestor;
                }
                ancestor = ancestor.hierarchy.parent;
            }
            return null;
        }

        /// <summary>Returns the nearest visual ancestor establishing a stacking context, stopping before boundary (exclusive); null if none before the panel root.</summary>
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal static VisualElement FindStackingContextRootElement(VisualElement element, VisualElement boundary)
        {
            var ancestor = element?.hierarchy.parent;
            while (ancestor != null && ancestor != boundary)
            {
                if (ancestor.computedStyle.zIndex != int.MinValue
                    || (ancestor.renderHints & RenderHints.GroupTransform) != 0
                    || ancestor.useRenderTexture
                    || ancestor.hasBackdropFilter)
                    return ancestor;
                ancestor = ancestor.hierarchy.parent;
            }
            return null;
        }

        /// <summary>
        /// Checks if this element is an ancestor of the specified child element.
        /// </summary>
        /// <remarks>
        /// This method "walks up" the hierarchy of the child element until it reaches this element or the root of the visual tree.
        /// </remarks>
        /// <param name="child">The child element to test against.</param>
        /// <returns>Returns true if this element is a ancestor of the child element, false otherwise.</returns>
        public bool Contains(VisualElement child)
        {
            while (child != null)
            {
                if (child.m_PhysicalParent == this)
                {
                    return true;
                }

                child = child.m_PhysicalParent;
            }

            return false;
        }

        private void GatherAllChildren(List<VisualElement> elements)
        {
            if (m_Children.Count > 0)
            {
                int startIndex = elements.Count;
                elements.AddRange(m_Children);

                while (startIndex < elements.Count)
                {
                    var current = elements[startIndex];
                    elements.AddRange(current.m_Children);
                    ++startIndex;
                }
            }
        }

        /// <summary>
        /// Finds the lowest common ancestor between two VisualElements inside the VisualTree hierarchy.
        /// </summary>
        public VisualElement FindCommonAncestor(VisualElement other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            if (panel != other.panel)
            {
                return null;
            }

            // We compute the depth of the 2 elements
            VisualElement thisSide = this;
            int thisDepth = 0;
            while (thisSide != null)
            {
                thisDepth++;
                thisSide = thisSide.hierarchy.parent;
            }

            VisualElement otherSide = other;
            int otherDepth = 0;
            while (otherSide != null)
            {
                otherDepth++;
                otherSide = otherSide.hierarchy.parent;
            }

            //we reset
            thisSide = this;
            otherSide = other;

            // we then walk up until both sides are at the same depth
            while (thisDepth > otherDepth)
            {
                thisDepth--;
                thisSide = thisSide.hierarchy.parent;
            }

            while (otherDepth > thisDepth)
            {
                otherDepth--;
                otherSide = otherSide.hierarchy.parent;
            }

            // Now both are at the same depth, We then walk up the tree we hit the same element
            while (thisSide != otherSide)
            {
                thisSide = thisSide.hierarchy.parent;
                otherSide = otherSide.hierarchy.parent;
            }

            return thisSide;
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule", "UnityEngine.UIElementsControlsModule")]
        internal VisualElement GetRoot()
        {
            if (panel != null)
            {
                return panel.visualTree;
            }

            VisualElement root = this;
            while (root.m_PhysicalParent != null)
            {
                root = root.m_PhysicalParent;
            }

            return root;
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal VisualElement GetNextElementDepthFirst()
        {
            if (m_Children.Count > 0)
            {
                return m_Children[0];
            }

            var p = m_PhysicalParent;
            var c = this;

            while (p != null)
            {
                int i;
                for (i = 0; i < p.m_Children.Count; i++)
                {
                    if (p.m_Children[i] == c)
                    {
                        break;
                    }
                }

                if (i < p.m_Children.Count - 1)
                {
                    return p.m_Children[i + 1];
                }

                c = p;
                p = p.m_PhysicalParent;
            }

            return null;
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal VisualElement GetPreviousElementDepthFirst()
        {
            if (m_PhysicalParent != null)
            {
                int i;
                for (i = 0; i < m_PhysicalParent.m_Children.Count; i++)
                {
                    if (m_PhysicalParent.m_Children[i] == this)
                    {
                        break;
                    }
                }

                if (i > 0)
                {
                    var p = m_PhysicalParent.m_Children[i - 1];
                    while (p.m_Children.Count > 0)
                    {
                        p = p.m_Children[p.m_Children.Count - 1];
                    }

                    return p;
                }

                return m_PhysicalParent;
            }

            return null;
        }

        internal VisualElement RetargetElement(VisualElement retargetAgainst)
        {
            if (retargetAgainst == null)
            {
                return this;
            }

            // If retargetAgainst.isCompositeRoot is true, we want to retarget THIS to the tree that holds
            // retargetAgainst, not against the tree rooted by retargetAgainst. In this case we start
            // by setting retargetRoot to retargetAgainst.m_PhysicalParent.
            // However, if retargetAgainst.m_PhysicalParent == null, we are at the top of the main tree,
            // so retargetRoot should be retargetAgainst.
            var retargetRoot = retargetAgainst.m_PhysicalParent ?? retargetAgainst;
            while (retargetRoot.m_PhysicalParent != null && !retargetRoot.isCompositeRoot)
            {
                retargetRoot = retargetRoot.m_PhysicalParent;
            }

            var retargetCandidate = this;
            var p = m_PhysicalParent;
            while (p != null)
            {
                p = p.m_PhysicalParent;

                if (p == retargetRoot)
                {
                    return retargetCandidate;
                }

                if (p != null && p.isCompositeRoot)
                {
                    retargetCandidate = p;
                }
            }

            // THIS is not under retargetRoot
            return this;
        }

    }
}
