// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;
using UnityEngine.Pool;
using Unity.Properties;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Base class for objects that can get the focus.
    /// </summary>
    /// <remarks>
    /// The focus is used to designate an element that will receive keyboard and navigation events.
    ///
    /// You can retrieve a panel's current focused element using its FocusController's <see cref="FocusController.focusedElement"/> property.
    /// </remarks>
    /// <example>
    /// <code source="../Tests/UIElementsExamples/Assets/Examples/FocusExample.cs"/>
    /// </example>
    /// <seealso cref="UIElements.KeyboardEventBase{T}"/>
    /// <seealso cref="UIElements.NavigationEventBase{T}"/>
    public abstract class Focusable : CallbackEventHandler
    {
        internal static readonly BindingId focusableProperty = nameof(focusable);
        internal static readonly BindingId tabIndexProperty = nameof(tabIndex);
        internal static readonly BindingId delegatesFocusProperty = nameof(delegatesFocus);
        internal static readonly BindingId canGrabFocusProperty = nameof(canGrabFocus);

        protected Focusable()
        {
            UIElementsRuntimeUtilityNative.VisualElementCreation();
            focusable = true;
            tabIndex = 0;
        }

        /// <summary>
        /// Returns the focus controller for this element.
        /// </summary>
        public abstract FocusController focusController { get; }

        /// <summary>
        /// Whether an element can potentially receive focus.
        /// </summary>
        /// <remarks>
        /// If false, the element can't receive focus.
        /// If true, the element receives focus only when its <see cref="Focusable.canGrabFocus"/> property is also true.
        /// </remarks>
        /// <seealso cref="Focusable.Focus"/>
        [CreateProperty]
        public virtual bool focusable
        {
            get => GetFlag(VisualElementFlags.IsFocusable);
            set
            {
                // Reads the stored bit, not the virtual getter, which a subclass may override.
                if (GetFlag(VisualElementFlags.IsFocusable) == value)
                    return;
                SetFlag(VisualElementFlags.IsFocusable, value);
                NotifyPropertyChanged(focusableProperty);
            }
        }

        private int m_TabIndex;

        // See http://w3c.github.io/html/editing.html#the-tabindex-attribute
        /// <summary>
        /// An integer used to sort focusable elements in the focus ring. Must be greater than or equal to zero.
        /// </summary>
        /// <remarks>
        /// Setting the `tabIndex` value to less than `0` (for example, `−1`) removes the element from the focus ring and tab navigation.
        /// </remarks>
        [CreateProperty]
        public int tabIndex
        {
            get => m_TabIndex;
            set
            {
                if (m_TabIndex == value)
                    return;
                m_TabIndex = value;
                NotifyPropertyChanged(tabIndexProperty);
            }
        }

        /// <summary>
        /// Whether the element delegates the focus to its children.
        /// </summary>
        /// <remarks>
        /// If the element delegates its focus, when it becomes focused, one of its child or recursive child
        /// elements is selected to receive focus in its place.
        ///
        ///\\
        /// The element that receives the focus cannot be chosen manually.
        /// Instead, it's determined automatically using a set of rules.
        ///
        /// The chosen element will be the first child or recursive child that
        ///
        ///- can be <see cref="Focusable.canGrabFocus">focused</see>,
        ///- does not delegate its own focus,
        ///- is not the child or recursive child of a content container or of another element that delegates focus, and
        ///- is part of the <see cref="IFocusRing">focus ring</see> navigation sequence.
        ///
        /// For more information, refer to [[wiki:UIE-focus-order|Focus system in UI Toolkit]].
        /// </remarks>
        /// <seealso cref="VisualElement.contentContainer"/>
        /// <seealso cref="IFocusRing"/>
        [CreateProperty]
        public bool delegatesFocus
        {
            get => GetFlag(VisualElementFlags.DelegatesFocus);
            set
            {
                if (GetFlag(VisualElementFlags.DelegatesFocus) == value)
                    return;
                SetFlag(VisualElementFlags.DelegatesFocus, value);
                NotifyPropertyChanged(delegatesFocusProperty);
            }
        }

        // Used when we want then children of a composite to appear at
        // composite root tabIndex position in the focus ring, but
        // we do not want the root itself to be part of the ring.
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal bool excludeFromFocusRing
        {
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            get => GetFlag(VisualElementFlags.ExcludeFromFocusRing);
            set
            {
                if (!((VisualElement)this).isCompositeRoot)
                {
                    throw new InvalidOperationException("excludeFromFocusRing should only be set on composite roots.");
                }
                SetFlag(VisualElementFlags.ExcludeFromFocusRing, value);
            }
        }

        /// <summary>
        /// When clicking on a disabled element, the focus should be given to the first focusable parent.
        /// This property is used to prevent certain elements from receiving the focus in this case (e.g Foldout)
        /// <see cref="FocusController.GetFocusableParentForPointerEvent(Focusable, out Focusable)"/>
        /// </summary>
        // Defaults to true: its bit is part of VisualElementFlags.Init.
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal bool isEligibleToReceiveFocusFromDisabledChild
        {
            get => GetFlag(VisualElementFlags.EligibleToReceiveFocusFromDisabledChild);
            set => SetFlag(VisualElementFlags.EligibleToReceiveFocusFromDisabledChild, value);
        }

        /// <summary>
        /// Whether the element can be focused.
        /// </summary>
        /// <remarks>
        /// Returns true if the element meets all the following conditions:
        ///
        ///- It's <see cref="Focusable.focusable">focusable</see>.
        ///- It's <see cref="VisualElement.enabledInHierarchy">enabled</see>.
        ///- It's <see cref="VisualElement.visible">visible</see>.
        ///- It's display style isn't <see cref="DisplayStyle.None"/>.
        ///- It has a parent that <see cref="Focusable.delegatesFocus">delegates focus</see>, and the parent must also meet these conditions.
        ///
        /// For more information, refer to [[wiki:UIE-focus-order|Focus system in UI Toolkit]].
        /// </remarks>
        /// <seealso cref="IStyle.display"/>
        /// <seealso cref="Focusable.Focus"/>
        [CreateProperty(ReadOnly = true)]
        public virtual bool canGrabFocus => focusable;

        /// <summary>
        /// Attempts to give the focus to this element.
        /// </summary>
        /// <remarks>
        /// The element might not become focused if:
        ///
        ///- The element cannot be <see cref="Focusable.canGrabFocus">focused</see>.
        ///- The element <see cref="Focusable.delegatesFocus">delegates its focus</see>.
        ///
        /// A Panel's current focused element can be retrieved using its FocusController's focusedElement property.
        ///
        /// As long as an element is focused, it receives all keyboard and navigation events sent to its Panel.
        ///
        /// If a focus change is requested during another event's propagation, the change is only applied
        /// after all the events currently in the event queue have been fully dispatched and propagated.
        /// </remarks>
        /// <example>
        /// <code source="../Tests/UIElementsExamples/Assets/Examples/FocusExample.cs"/>
        /// </example>
        /// <seealso cref="IFocusRing"/>
        /// <seealso cref="FocusController.focusedElement"/>
        public virtual void Focus()
        {
            if (focusController != null)
            {
                if (canGrabFocus)
                {
                    var elementGettingFocused = GetFocusDelegate();
                    focusController.SwitchFocus(elementGettingFocused, this != elementGettingFocused);
                }
                else
                {
                    focusController.SwitchFocus(null);
                }
            }
        }

        /// <summary>
        /// Tell the element to release the focus.
        /// </summary>
        /// <remarks>
        /// If the element is not currently focused, calling this method has no effect.
        /// </remarks>
        /// <seealso cref="Focusable.Focus"/>
        public virtual void Blur()
        {
            focusController?.Blur(this);
        }

        internal void BlurImmediately()
        {
            focusController?.Blur(this, dispatchMode: DispatchMode.Immediate);
        }

        // Use the tree to find the first focusable child.
        // FIXME: we should use the focus ring; however, it may happens that the
        // children are focusable but not part of the ring.
        internal Focusable GetFocusDelegate()
        {
            var f = this;

            while (f != null && f.delegatesFocus)
            {
                f = GetFirstFocusableChild(f as VisualElement);
            }

            return f;
        }

        static Focusable GetFirstFocusableChild(VisualElement ve)
        {
            int veChildCount = ve.hierarchy.childCount;
            for (int i = 0; i < veChildCount; ++i)
            {
                var child = ve.hierarchy[i];

                if (child.canGrabFocus && child.tabIndex >= 0)
                {
                    return child;
                }

                bool isSlot = child.hierarchy.parent != null && child == child.hierarchy.parent.contentContainer;
                if (!child.isCompositeRoot && !isSlot)
                {
                    var f = GetFirstFocusableChild(child);
                    if (f != null)
                    {
                        return f;
                    }
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Base class for defining in which direction the focus moves in a focus ring.
    /// </summary>
    /// <remarks>
    /// Focus ring implementations can move the focus in various direction; they can derive from this class to formalize the various ways the focus can change from one element to the other.
    /// </remarks>
    public class FocusChangeDirection : IDisposable
    {
        /// <summary>
        /// Focus came from an unspecified direction, for example after a mouse down.
        /// </summary>
        [NoAutoStaticsCleanup]
        public static FocusChangeDirection unspecified { get; } = new FocusChangeDirection(-1);

        /// <summary>
        /// The null direction. This is usually used when the focus stays on the same element.
        /// </summary>
        [NoAutoStaticsCleanup]
        public static FocusChangeDirection none { get; } = new FocusChangeDirection(0);

        /// <summary>
        /// Last value for the direction defined by this class.
        /// </summary>
        [NoAutoStaticsCleanup]
        protected static FocusChangeDirection lastValue { get; } = none;

        readonly int m_Value;

        protected FocusChangeDirection(int value)
        {
            m_Value = value;
        }

        /// <undoc/>
        public static implicit operator int(FocusChangeDirection fcd)
        {
            return fcd?.m_Value ?? 0;
        }

        void IDisposable.Dispose() => Dispose();

        /// <summary>
        /// This method will be called when FocusController has finished treating this focus change directive. If the reference came from a pool, this method can be used to release the data back to the pool.
        /// </summary>
        protected virtual void Dispose() {}

        internal virtual void ApplyTo(FocusController focusController, Focusable f)
        {
            focusController.SwitchFocus(f, this);
        }
    }

    /// <summary>
    /// Interface for classes implementing focus rings.
    /// </summary>
    /// <remarks>
    /// When the <see cref="EventDispatcher"/> processes navigation and pointer events, it
    /// automatically uses this interface to generate corresponding Focus events if applicable.
    /// </remarks>
    /// <remarks>
    /// Each Panel's <see cref="FocusController"/> has a focus ring implementation automatically assigned to it.
    /// The type of that focus ring depends on the associated Panel's <see cref="ContextType"/>.
    ///
    /// For Editor-type Panels, only <see cref="NavigationMoveEvent"/> events in the following directions are
    /// considered:
    ///
    ///- <see cref="NavigationMoveEvent.Direction.Next"/>,
    ///- <see cref="NavigationMoveEvent.Direction.Previous"/>.
    ///
    /// For Player-type Panels, the following directions are also considered:
    ///
    ///- <see cref="NavigationMoveEvent.Direction.Left"/>,
    ///- <see cref="NavigationMoveEvent.Direction.Right"/>,
    ///- <see cref="NavigationMoveEvent.Direction.Up"/>,
    ///- <see cref="NavigationMoveEvent.Direction.Down"/>.
    ///
    /// See also
    /// [[wiki:UIE-faq-event-and-input-system.html#directional-nav|How can I change what element is focused next]] for
    /// an example of a workaround solution if the assigned focus ring navigation rules don't correspond to your needs.
    /// </remarks>
    /// <seealso cref="FocusController"/>
    public interface IFocusRing
    {
        /// <summary>
        /// Get the direction of the focus change for the given event.
        /// </summary>
        /// <remarks>
        /// For example, in a <see cref="VisualElementFocusRing"/>, when the Tab key is pressed, the focus change
        /// direction should be <see cref="VisualElementFocusChangeDirection.right"/>.
        ///
        /// When the <see cref="EventDispatcher"/> processes navigation and pointer events, it automatically calls
        /// this method to generate Focus events.
        ///
        /// The Focus event's <see cref="IFocusEvent.direction"/> matches the value returned by this method to
        /// generate it.
        /// </remarks>
        FocusChangeDirection GetFocusChangeDirection(Focusable currentFocusable, EventBase e);

        /// <summary>
        /// Get the next element in the given direction.
        /// </summary>
        /// <remarks>
        /// For example, in a <see cref="VisualElementFocusRing"/>, the next element in the
        /// <see cref="VisualElementFocusChangeDirection.right"/> by default is the element to the right of the current
        /// element.
        /// More precisely, the next element is the focusable element whose <see cref="Focusable.tabIndex"/> is the
        /// closest to the current element in increasing order.
        /// If no such element is found, the process wraps around and continues looking for a focusable element
        /// starting at tabIndex=0 and proceeding in increasing order.
        ///
        /// When the <see cref="EventDispatcher"/> processes navigation and pointer events, it automatically calls
        /// this method to generate Focus events.
        ///
        /// The Focus event's <see cref="EventBase.target"/> matches the value returned by this method to generate it.
        /// </remarks>
        Focusable GetNextFocusable(Focusable currentFocusable, FocusChangeDirection direction);
    }

    /// <summary>
    /// Class in charge of managing the focus inside a Panel.
    /// </summary>
    /// <remarks>
    /// Each Panel should have an instance of this class. The instance holds the currently focused VisualElement and is responsible for changing it.
    /// </remarks>
    /// <seealso cref="IPanel"/>
    public class FocusController
    {
        // https://w3c.github.io/uievents/#interface-focusevent

        /// <summary>
        /// Constructor.
        /// </summary>
        public FocusController(IFocusRing focusRing)
        {
            this.focusRing = focusRing;
            imguiKeyboardControl = 0;
        }

        IFocusRing focusRing { get; }

        struct FocusedElement
        {
            public VisualElement m_SubTreeRoot;
            public VisualElement m_FocusedElement;
        }

        TextElement m_SelectedTextElement;

        internal TextElement selectedTextElement
        {
            get => m_SelectedTextElement;
            set
            {
                if (m_SelectedTextElement == value)
                    return;

                // Check resourcesReleased property: unfortunately we do not clear m_SelectedTextElement
                // if this element is removed from the panel (removing an element is a precondition to releasing)
                // so if the element is released, we just don't update it to avoid errors/exceptions
                if (m_SelectedTextElement != null && !m_SelectedTextElement.resourcesReleased)
                    m_SelectedTextElement.selection.SelectNone();

                m_SelectedTextElement = value;
            }
        }

        List<FocusedElement> m_FocusedElements = new List<FocusedElement>();

        /// <summary>
        /// The currently focused VisualElement.
        /// </summary>
        public Focusable focusedElement
        {
            get
            {
                var result = GetRetargetedFocusedElement(null);
                return IsLocalElement(result) ? result : null;
            }
        }

        /// <summary>
        /// Instructs the FocusController to ignore the given event.
        /// This will prevent the event from changing the current focused VisualElement or triggering focus events.
        /// </summary>
        /// <param name="evt">The event to be ignored.</param>
        /// <remarks>
        /// In general this will have no effect if the event is not a
        /// <see cref="PointerDownEvent"/>, <see cref="MouseDownEvent"/>, or <see cref="NavigationMoveEvent"/>.
        /// </remarks>
        public void IgnoreEvent(EventBase evt)
        {
            // Setting this to true will make SwitchFocusOnEvent have no effect
            evt.processedByFocusController = true;

            if (evt is IMouseEventInternal me && me.sourcePointerEvent is EventBase pe)
                pe.processedByFocusController = true;
        }

        internal bool IsFocused(Focusable f)
        {
            if (!IsLocalElement(f))
                return false;

            foreach (var fe in m_FocusedElements)
            {
                if (fe.m_FocusedElement == f)
                {
                    return true;
                }
            }

            return false;
        }

        internal Focusable GetRetargetedFocusedElement(VisualElement retargetAgainst)
        {
            var retargetRoot = retargetAgainst?.hierarchy.parent;
            if (retargetRoot == null)
            {
                if (m_FocusedElements.Count > 0)
                {
                    return m_FocusedElements[m_FocusedElements.Count - 1].m_FocusedElement;
                }
            }
            else
            {
                while (!retargetRoot.isCompositeRoot && retargetRoot.hierarchy.parent != null)
                {
                    retargetRoot = retargetRoot.hierarchy.parent;
                }

                foreach (var fe in m_FocusedElements)
                {
                    if (fe.m_SubTreeRoot == retargetRoot)
                    {
                        return fe.m_FocusedElement;
                    }
                }
            }

            return null;
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal Focusable GetLeafFocusedElement()
        {
            if (m_FocusedElements.Count > 0)
            {
                var result = m_FocusedElements[0].m_FocusedElement;
                return IsLocalElement(result) ? result : null;
            }
            return null;
        }

        private bool IsLocalElement(Focusable f)
        {
            // Case 1378840, case 1379300: if element leaves panel, its focus is invisible to its former panel.
            // Case 1401673: however if element immediately comes back to panel, it's focus becomes visible again.
            // This is needed to preserve focus when rebuilding PropertyEditor, which clears then re-adds everything.
            return f?.focusController == this;
        }

        private Focusable m_LastFocusedElement;

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal Focusable m_LastPendingFocusedElement;
        private int m_PendingFocusCount = 0;

        internal void ValidateInternalState(IPanel panel)
        {
            if (m_PendingFocusCount != 0 && !panel.dispatcher.processingEvents)
            {
                Debug.LogWarning("FocusController has unprocessed focus events. Clearing.");
                ClearPendingFocusEvents();
            }
        }


        internal void ClearPendingFocusEvents()
        {
            m_PendingFocusCount = 0;
            m_LastPendingFocusedElement = null;
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal bool IsPendingFocus(Focusable f)
        {
            // Search for f in pending focused hierarchy
            var pending = m_LastPendingFocusedElement as VisualElement;
            while (pending != null)
            {
                if (f == pending)
                    return true;
                pending = pending.hierarchy.parent;
            }
            return false;
        }

        // m_LastFocusedElement is not cleared when its element is removed from the panel, and removing is a
        // precondition to releasing, so a released element is skipped to avoid errors/exceptions.
        bool IsLastFocusedElementUsable() =>
            m_LastFocusedElement != null &&
            !(m_LastFocusedElement is IMGUIContainer) &&
            !(m_LastFocusedElement is VisualElement { resourcesReleased: true });

        internal void SetFocusToLastFocusedElement()
        {
            if (IsLastFocusedElementUsable())
                m_LastFocusedElement.Focus();
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal void BlurLastFocusedElement()
        {
            // Unselect selected TextElement when panel loses focus
            selectedTextElement = null;

            if (IsLastFocusedElementUsable())
            {
                // Blur will change the lastFocusedElement to null
                var tmpLastFocusedElement = m_LastFocusedElement;
                m_LastFocusedElement.Blur();
                m_LastFocusedElement = tmpLastFocusedElement;
            }
        }

        // Do the focus change for real, no questions asked. This will not trigger any events.
        internal void DoFocusChange(Focusable f)
        {
            m_FocusedElements.Clear();
            GetFocusTargets(f, m_FocusedElements);
        }

        internal void ProcessPendingFocusChange(Focusable f)
        {
            m_PendingFocusCount--;
            if (m_PendingFocusCount == 0)
                m_LastPendingFocusedElement = null;

            foreach (var element in m_FocusedElements)
            {
                // Check resourcesReleased property: unfortunately we do not update m_FocusedElements
                // if an element is removed from the panel (removing an element is a precondition to releasing)
                // so if the element is released, we just don't update it to avoid errors/exceptions
                if (element.m_FocusedElement.resourcesReleased)
                    continue;
                element.m_FocusedElement.pseudoStates &= ~PseudoStates.Focus;
            }

            DoFocusChange(f);

            foreach (var element in m_FocusedElements)
                element.m_FocusedElement.pseudoStates |= PseudoStates.Focus;
        }

        private static void GetFocusTargets(Focusable f, List<FocusedElement> outTargets)
        {
            VisualElement ve = f as VisualElement;
            VisualElement subTreeRoot = ve;

            while (subTreeRoot != null)
            {
                if (subTreeRoot.hierarchy.parent == null || subTreeRoot.isCompositeRoot)
                {
                    outTargets.Add(new FocusedElement {m_SubTreeRoot = subTreeRoot, m_FocusedElement = ve});
                    ve = subTreeRoot;
                }
                subTreeRoot = subTreeRoot.hierarchy.parent;
            }
        }

        internal Focusable FocusNextInDirection(Focusable currentFocusable, FocusChangeDirection direction)
        {
            Focusable f = focusRing.GetNextFocusable(currentFocusable, direction);
            direction.ApplyTo(this, f);
            return f;
        }

        void AboutToReleaseFocus(Focusable focusable, Focusable willGiveFocusTo, FocusChangeDirection direction, DispatchMode dispatchMode)
        {
            using (FocusOutEvent e = FocusOutEvent.GetPooled(focusable, willGiveFocusTo, direction, this))
            {
                focusable.SendEvent(e, dispatchMode);
            }
        }

        void ReleaseFocus(Focusable focusable, Focusable willGiveFocusTo, FocusChangeDirection direction, DispatchMode dispatchMode)
        {
            using (ListPool<FocusedElement>.Get(out var focusedElements))
            {
                GetFocusTargets(focusable, focusedElements);
                foreach (var f in focusedElements)
                {
                    using BlurEvent e = BlurEvent.GetPooled(f.m_FocusedElement, willGiveFocusTo, direction, this);
                    e.target = f.m_FocusedElement;
                    focusable.SendEvent(e, dispatchMode);
                }
            }
        }

        void AboutToGrabFocus(Focusable focusable, Focusable willTakeFocusFrom, FocusChangeDirection direction, DispatchMode dispatchMode)
        {
            using (FocusInEvent e = FocusInEvent.GetPooled(focusable, willTakeFocusFrom, direction, this))
            {
                focusable.SendEvent(e, dispatchMode);
            }
        }

        void GrabFocus(Focusable focusable, Focusable willTakeFocusFrom, FocusChangeDirection direction, bool bIsFocusDelegated, DispatchMode dispatchMode)
        {
            using (ListPool<FocusedElement>.Get(out var focusedElements))
            {
                GetFocusTargets(focusable, focusedElements);
                foreach (var f in focusedElements)
                {
                    using FocusEvent e = FocusEvent.GetPooled(f.m_FocusedElement, willTakeFocusFrom, direction, this, bIsFocusDelegated);
                    e.target = f.m_FocusedElement;
                    focusable.SendEvent(e, dispatchMode);
                }
            }
        }

        internal void Blur(Focusable focusable, bool bIsFocusDelegated = false, DispatchMode dispatchMode = DispatchMode.Default)
        {
            var ownsFocus = m_PendingFocusCount > 0 ? IsPendingFocus(focusable) : IsFocused(focusable);
            if (ownsFocus)
            {
                SwitchFocus(null, bIsFocusDelegated, dispatchMode);
            }
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule", "UnityEngine.UIElementsControlsModule")]
        internal void SwitchFocus(Focusable newFocusedElement, bool bIsFocusDelegated = false, DispatchMode dispatchMode = DispatchMode.Default)
        {
            SwitchFocus(newFocusedElement, FocusChangeDirection.unspecified, bIsFocusDelegated, dispatchMode);
        }

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal void SwitchFocus(Focusable newFocusedElement, FocusChangeDirection direction, bool bIsFocusDelegated = false, DispatchMode dispatchMode = DispatchMode.Default)
        {
            m_LastFocusedElement = newFocusedElement;

            var oldFocusedElement = m_PendingFocusCount > 0 ? m_LastPendingFocusedElement : GetLeafFocusedElement();

            if (oldFocusedElement == newFocusedElement)
            {
                return;
            }

            if (newFocusedElement is VisualElement newFocusedVe && newFocusedElement.canGrabFocus && newFocusedVe.panel is { } newPanel)
            {
                // Retarget event.relatedTarget so it is in the same tree as event.target.
                var retargetedNewFocusedElement = newFocusedVe?.RetargetElement(oldFocusedElement as VisualElement) ?? newFocusedElement;
                var retargetedOldFocusedElement = (oldFocusedElement as VisualElement)?.RetargetElement(newFocusedVe) ?? oldFocusedElement;

                m_LastPendingFocusedElement = newFocusedElement;
                m_PendingFocusCount++; // GrabFocus will always trigger DoFocusChange, but ReleaseFocus won't

                using (new EventDispatcherGate(newPanel.dispatcher))
                {
                    if (oldFocusedElement != null)
                    {
                        AboutToReleaseFocus(oldFocusedElement, retargetedNewFocusedElement, direction, dispatchMode);
                    }

                    AboutToGrabFocus(newFocusedElement, retargetedOldFocusedElement, direction, dispatchMode);

                    if (oldFocusedElement != null)
                    {
                        // Since retargetedNewFocusedElement != null, so ReleaseFocus will not trigger DoFocusChange
                        ReleaseFocus(oldFocusedElement, retargetedNewFocusedElement, direction, dispatchMode);
                    }

                    GrabFocus(newFocusedElement, retargetedOldFocusedElement, direction, bIsFocusDelegated, dispatchMode);
                }
            }
            else if (oldFocusedElement is VisualElement oldFocusedVe)
            {
                var oldPanel = oldFocusedVe.elementPanel;
                if (oldPanel != null)
                {
                    m_LastPendingFocusedElement = null;
                    m_PendingFocusCount++; // ReleaseFocus will always trigger DoFocusChange

                    using var _ = new EventDispatcherGate(oldPanel.dispatcher);
                    AboutToReleaseFocus(oldFocusedElement, null, direction, dispatchMode);
                    ReleaseFocus(oldFocusedElement, null, direction, dispatchMode);
                }
                else
                {
                    ProcessPendingFocusChange(null);
                }
            }
        }

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal void SwitchFocusOnEvent(Focusable currentFocusable, EventBase e)
        {
            if (e.processedByFocusController)
                return;

            using (FocusChangeDirection direction = focusRing.GetFocusChangeDirection(currentFocusable, e))
            {
                if (direction != FocusChangeDirection.none)
                {
                    FocusNextInDirection(currentFocusable, direction);
                    e.processedByFocusController = true;
                    // The new element does not have the focus until the series of focus events have been handled.
                }
            }
        }

        internal void ReevaluateFocus()
        {
            if (focusedElement is VisualElement currentFocus)
            {
                // If the currently focused element is not displayed in the hierarchy or not visible, blur it.
                if (!currentFocus.areAncestorsAndSelfDisplayed || !currentFocus.visible)
                    currentFocus.Blur();
            }
        }

        internal bool GetFocusableParentForPointerEvent(Focusable target, out Focusable effectiveTarget)
        {
            // The goal of this method is to simulate the fact that focus is applied across full parent hierarchy.
            // If a disabled element is clicked, it shouldn't be focused, but we should still allow its non-disabled
            // parent chain to receive focus if it doesn't already have it.
            // This is the way IMGUIContainer behaves, as mentioned in commit 59b2a9c05b781ea8291f7bbe5f133d35383dccc6
            // on unity/unity Github.
            // If target isn't focusable, then this is like clicking in the background, and we should unset focus.
            if (target == null || !target.focusable)
            {
                effectiveTarget = target;
                return target != null;
            }
            // If target is disabled, first enabled focusable parent will receive focus.
            effectiveTarget = target;
            while (effectiveTarget is VisualElement ve && (!ve.enabledInHierarchy || !ve.focusable || !ve.isEligibleToReceiveFocusFromDisabledChild) &&
                   ve.hierarchy.parent != null)
            {
                effectiveTarget = ve.hierarchy.parent;
            }
            // However, if previously focused element is a child of that parent, don't modify focus.
            return !IsFocused(effectiveTarget);
        }

        /// <summary>
        /// This property contains the actual keyboard id of the element being focused in the case of an IMGUIContainer
        /// </summary>
        internal int imguiKeyboardControl { get; set; }

        internal void SyncIMGUIFocus(int imguiKeyboardControlID, Focusable imguiContainerHavingKeyboardControl, bool forceSwitch)
        {
            imguiKeyboardControl = imguiKeyboardControlID;

            if (forceSwitch || imguiKeyboardControl != 0)
            {
                SwitchFocus(imguiContainerHavingKeyboardControl, FocusChangeDirection.unspecified);
            }
            else
            {
                SwitchFocus(null, FocusChangeDirection.unspecified);
            }
        }
    }
}
