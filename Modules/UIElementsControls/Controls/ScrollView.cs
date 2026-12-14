// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using System;
using System.Runtime.CompilerServices;
using Unity.Properties;
using UnityEngine.Bindings;
using UnityEngine.Scripting.APIUpdating;

namespace UnityEngine.UIElements
{
    // Assuming a ScrollView parent with a flex-direction column.
    // The modes follow these rules :
    //
    // Vertical
    // ---------------------
    // Require elements with an height, width will stretch.
    // If the ScrollView parent is set to flex-direction row the elements height will not stretch.
    // How measure works :
    // Width is restricted, height is not. content-container is set to overflow: scroll
    //
    // Horizontal
    // ---------------------
    // Require elements with a width. If ScrollView is set to flex-grow elements height stretch else they require a height.
    // If the ScrollView parent is set to flex-direction row the elements height will stretch.
    // How measure works :
    // Height is restricted, width is not. content-container is set to overflow: scroll
    //
    // VerticalAndHorizontal
    // ---------------------
    // Require elements with an height, width will stretch.
    // The difference with the Vertical type is that content will not wrap (white-space has no effect).
    // How measure works :
    // Nothing is restricted, the content-container will stop shrinking so that all the content fit and scrollers will appear.
    // To achieve this content-viewport is set to overflow: scroll and flex-direction: row.
    // content-container is set to flex-direction: column, flex-grow: 1 and align-self:flex-start.
    //
    // This type is more tricky, it requires the content-viewport and content-container to have a different flex-direction.
    // "flex-grow:1" is to make elements stretch horizontally.
    // "align-self:flex-start" prevent the content-container from shrinking below the content size vertically.
    // "overflow:scroll" on the content-viewport and content-container is to not restrict measured elements in any direction.

    /// <summary>
    /// Configurations of the <see cref="ScrollView"/> to influence the layout of its contents and how scrollbars appear.
    /// <see cref="ScrollView.mode"/>
    /// </summary>
    /// <remarks>
    /// The default is <see cref="ScrollViewMode.Vertical"/>.
    ///
    /// For more information, refer to [[wiki:UIE-uxml-element-ScrollView|UXML element ScrollView]].
    /// </remarks>
    [MovedFrom(false, sourceAssembly: UpgradeConstants.UIElementsModuleAssembly)]
    public enum ScrollViewMode
    {
        /// <summary>
        /// Configure <see cref="ScrollView"/> for vertical scrolling.
        /// </summary>
        /// <remarks>
        /// Requires elements with the height property explicitly defined. A ScrollView configured with this mode has the
        /// <see cref="ScrollView.verticalVariantUssClassName"/> class in its class list.
        /// </remarks>
        Vertical,
        /// <summary>
        /// Configure <see cref="ScrollView"/> for horizontal scrolling.
        /// </summary>
        /// <remarks>
        /// Requires elements with the width property explicitly defined. A ScrollView configured with this mode has the
        /// <see cref="ScrollView.horizontalVariantUssClassName"/> class in its class list.
        /// If <see cref="ScrollView"/> is set to flex-grow or if it's parent is set to <see cref="FlexDirection.Row"/>
        /// elements height stretch else they require a height.
        /// </remarks>
        Horizontal,
        /// <summary>
        /// Configure <see cref="ScrollView"/> for vertical and horizontal scrolling.
        /// </summary>
        /// <remarks>
        /// Requires elements with the height property explicitly defined. A ScrollView configured with this mode has the
        /// <see cref="ScrollView.verticalHorizontalVariantUssClassName"/> class in its class list.
        /// The difference with the vertical mode is that content will not wrap.
        /// </remarks>
        VerticalAndHorizontal
    }

    /// <summary>
    /// Options for controlling the visibility of scroll bars in the <see cref="ScrollView"/>.
    /// </summary>
    [MovedFrom(false, sourceAssembly: UpgradeConstants.UIElementsModuleAssembly)]
    public enum ScrollerVisibility
    {
        /// <summary>
        /// Displays a scroll bar only if the content does not fit in the scroll view. Otherwise, hides the scroll bar.
        /// </summary>
        Auto,
        /// <summary>
        /// The scroll bar is always visible.
        /// </summary>
        AlwaysVisible,
        /// <summary>
        /// The scroll bar is always hidden.
        /// </summary>
        Hidden
    }

    /// <summary>
    /// Displays its contents inside a scrollable frame. For more information, refer to the [[wiki:UIE-uxml-element-ScrollView|ScrollView]] user manual page.
    /// </summary>
    /// <remarks>
    /// Both the <see cref="ListView"/> and the <see cref="TreeView"/> contain a ScrollView that you can  manipulate through C# code.
    /// </remarks>
    /// <example>
    /// This example creates a ScrollView that contains multiple labels and uses a Button to scroll to a selected label.
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/ScrollView_ScrollTo.cs"/>
    /// </example>
    ///
    [UxmlElement(libraryPath = "Containers")]
    [Icon("UIToolkit/Icons/ScrollView.png")]
    [MovedFrom(false, sourceAssembly: UpgradeConstants.UIElementsModuleAssembly)]
    public partial class ScrollView : VisualElement
    {
        internal static readonly BindingId horizontalScrollerVisibilityProperty = nameof(horizontalScrollerVisibility);
        internal static readonly BindingId verticalScrollerVisibilityProperty = nameof(verticalScrollerVisibility);
        internal static readonly BindingId scrollOffsetProperty = nameof(scrollOffset);
        internal static readonly BindingId horizontalPageSizeProperty = nameof(horizontalPageSize);
        internal static readonly BindingId verticalPageSizeProperty = nameof(verticalPageSize);
        internal static readonly BindingId mouseWheelScrollSizeProperty = nameof(mouseWheelScrollSize);
        internal static readonly BindingId scrollDecelerationRateProperty = nameof(scrollDecelerationRate);
        internal static readonly BindingId elasticityProperty = nameof(elasticity);
        internal static readonly BindingId touchScrollBehaviorProperty = nameof(touchScrollBehavior);
        internal static readonly BindingId touchScrollDirectionProperty = nameof(touchScrollDirection);
        internal static readonly BindingId nestedInteractionKindProperty = nameof(nestedInteractionKind);
        internal static readonly BindingId modeProperty = nameof(mode);
        internal static readonly BindingId elasticAnimationIntervalMsProperty = nameof(elasticAnimationIntervalMs);

        VisualElement m_DeferredScrollToElement;
        IVisualElementScheduledItem m_DeferredScrollTo;
        Vector2 m_LastDeferredScrollOffset;
        int m_DeferredScrollToAttempts;

        // Safety cap when the ScrollView never lays out (e.g. display: none).
        const int k_MaxDeferredScrollToAttempts = 60;

        // ScrollViews can take more than 3 passes to stabilize. This can be the case when a scrollview contains elements with height bound to their width (e.g label with wrapped text).
        // Beyond 5 passes, we assume that the layout may never be stabilized then we stop updating the visibility of the scrollers.
        private const int k_MaxLocalLayoutPassCount = 5;
        private int m_FirstLayoutPass = -1; // The layout pass when the first geometry changed occurred. It may not be layoutPass = 0, which could occur when you have nested ScrollViews.

        private ScrollViewMode m_Mode;

        /// <summary>
        /// Controls how the ScrollView allows the user to scroll the contents.
        /// <seealso cref="ScrollViewMode"/>
        /// </summary>
        /// <remarks>
        /// The default is <see cref="ScrollViewMode.Vertical"/>.
        /// Writing to this property modifies the class list of the ScrollView according to the specified value of
        /// <see cref="ScrollViewMode"/>. When the value changes, the class list matching the old value is removed and
        /// the class list matching the new value is added.
        /// </remarks>
        [UxmlAttribute]
        [CreateProperty]
        public ScrollViewMode mode
        {
            get => m_Mode;
            set
            {
                var previous = m_Mode;
                SetScrollViewMode(value);
                if (previous != m_Mode)
                    NotifyPropertyChanged(modeProperty);
            }
        }

        NestedInteractionKind m_NestedInteractionKind;

        /// <summary>
        /// The behavior to use when scrolling reaches limits of a nested <see cref="ScrollView"/>.
        /// </summary>
        [UxmlAttribute]
        [CreateProperty]
        public NestedInteractionKind nestedInteractionKind
        {
            get => m_NestedInteractionKind;
            set
            {
                var previous = m_NestedInteractionKind;
                m_NestedInteractionKind = value;
                if (previous != m_NestedInteractionKind)
                    NotifyPropertyChanged(nestedInteractionKindProperty);
            }
        }

        ScrollerVisibility m_HorizontalScrollerVisibility;

        /// <summary>
        /// Specifies whether the horizontal scroll bar is visible.
        /// </summary>
        [UxmlAttribute]
        [CreateProperty]
        public ScrollerVisibility horizontalScrollerVisibility
        {
            get { return m_HorizontalScrollerVisibility; }
            set
            {
                var previous = m_HorizontalScrollerVisibility;
                m_HorizontalScrollerVisibility = value;
                UpdateScrollers(needsHorizontal, needsVertical);

                if (previous != m_HorizontalScrollerVisibility)
                    NotifyPropertyChanged(horizontalScrollerVisibilityProperty);
            }
        }

        ScrollerVisibility m_VerticalScrollerVisibility;

        /// <summary>
        /// Specifies whether the vertical scroll bar is visible.
        /// </summary>
        [UxmlAttribute]
        [CreateProperty]
        public ScrollerVisibility verticalScrollerVisibility
        {
            get { return m_VerticalScrollerVisibility; }
            set
            {
                var previous = m_VerticalScrollerVisibility;
                m_VerticalScrollerVisibility = value;
                UpdateScrollers(needsHorizontal, needsVertical);
                if (previous != m_VerticalScrollerVisibility)
                    NotifyPropertyChanged(verticalScrollerVisibilityProperty);
            }
        }

        /// <summary>
        /// Obsolete. Use <see cref="ScrollView.horizontalScrollerVisibility"/> instead.
        /// </summary>
        [Obsolete("showHorizontal is obsolete. Use horizontalScrollerVisibility instead")]
        public bool showHorizontal
        {
            get => horizontalScrollerVisibility == ScrollerVisibility.AlwaysVisible;
            set => m_HorizontalScrollerVisibility = value ? ScrollerVisibility.AlwaysVisible : ScrollerVisibility.Auto;
        }

        /// <summary>
        /// Obsolete. Use <see cref="ScrollView.verticalScrollerVisibility"/> instead.
        /// </summary>
        [Obsolete("showVertical is obsolete. Use verticalScrollerVisibility instead")]
        public bool showVertical
        {
            get => verticalScrollerVisibility == ScrollerVisibility.AlwaysVisible;
            set => m_VerticalScrollerVisibility = value ? ScrollerVisibility.AlwaysVisible : ScrollerVisibility.Auto;
        }

        // Case 1297053: ScrollableWidth/Height may contain some numerical imprecisions.
        const float k_SizeThreshold = 0.001f;

        float m_SingleLineHeight = UIElementsUtility.singleLineHeight;
        bool m_SingleLineHeightDirtyFlag;
        static readonly UniqueStyleString k_SingleLineHeightPropertyName = new("--unity-scroll-view-line-height");

        const float k_ScrollPageOverlapFactor = 0.1f;
        internal const float k_UnsetPageSizeValue = -1.0f;

        internal const float k_MouseWheelScrollSizeDefaultValue = 18.0f;
        internal const float k_MouseWheelScrollSizeUnset = -1.0f;
        internal bool m_MouseWheelScrollSizeIsInline;

        internal bool needsHorizontal => mode != ScrollViewMode.Vertical && horizontalScrollerVisibility == ScrollerVisibility.AlwaysVisible || (horizontalScrollerVisibility == ScrollerVisibility.Auto && scrollableWidth > k_SizeThreshold);

        internal bool needsVertical
        {
            get
            {
                return mode != ScrollViewMode.Horizontal &&
                       verticalScrollerVisibility == ScrollerVisibility.AlwaysVisible ||
                       (verticalScrollerVisibility == ScrollerVisibility.Auto && scrollableHeight > k_SizeThreshold);
            }
        }

        internal bool isVerticalScrollDisplayed
        {
            get
            {
                return verticalScroller.resolvedStyle.display == DisplayStyle.Flex;
            }
        }

        internal bool isHorizontalScrollDisplayed
        {
            get
            {
                return horizontalScroller.resolvedStyle.display == DisplayStyle.Flex;
            }
        }

        [SerializeField, DontCreateProperty]
        private Vector2 m_ScrollOffset;

        /// <summary>
        /// The current scrolling position.
        /// </summary>
        /// <remarks>
        /// You can set this property to scroll the content to a specific position. For example,
        /// to scroll to the bottom of the ScrollView, set this property to the maximum value of the vertical scroller.
        /// Refer to the [[wiki:UIE-uxml-element-ScrollView|UXML element ScrollView]] user manual page for an example.
        /// </remarks>
        [CreateProperty]
        public Vector2 scrollOffset
        {
            get { return m_ScrollOffset; }
            set
            {
                if (value != m_ScrollOffset)
                {
                    horizontalScroller.value = value.x;
                    verticalScroller.value = value.y;

                    // Can't directly use the value's x and y as they might be clamped by the slider.
                    m_ScrollOffset = new Vector2(horizontalScroller.value, verticalScroller.value);
                    SaveViewData();

                    if (panel != null)
                    {
                        // We only want to refresh the high/low values if two conditions are true, 1) something changed them before a scrollOffset call and
                        // 2) it has not exceeded the scrollable point. For any other use cases, the geometry change code path should refresh them accordingly.
                        if (!Mathf.Approximately(m_ContentAndVerticalScrollContainer.layout.height - contentViewport.layout.height, 0))
                        {
                            UpdateScrollers(needsHorizontal, needsVertical);
                        }
                        UpdateContentViewTransform();
                    }

                    NotifyPropertyChanged(scrollOffsetProperty);
                }
            }
        }

        private float m_HorizontalPageSize;

        /// <summary>
        /// This property controls the speed of the horizontal scrolling when using a keyboard or the on-screen scrollbar buttons (arrows and handle), based on the size of the page.
        /// </summary>
        /// <remarks>
        /// When scrolling, the page size is applied to the offset for each scroll step, so the final offset will be the page size multiplied by the number of steps.
        ///\\
        /// SA: [[UIElements.BaseSlider_1.pageSize]]
        /// </remarks>
        [UxmlAttribute]
        [CreateProperty]
        public float horizontalPageSize
        {
            get { return m_HorizontalPageSize; }
            set
            {
                var previous = m_HorizontalPageSize;
                m_HorizontalPageSize = value;
                UpdateHorizontalSliderPageSize();

                if (!Mathf.Approximately(previous, m_HorizontalPageSize))
                    NotifyPropertyChanged(horizontalPageSizeProperty);
            }
        }

        private float m_VerticalPageSize;

        /// <summary>
        /// This property controls the speed of the vertical scrolling when using a keyboard or the on-screen scrollbar buttons (arrows and handle), based on the size of the page.
        /// </summary>
        /// <remarks>
        /// The speed is calculated by multiplying the page size by the specified value. For example, a value of `2` means that each scroll movement covers a distance equal to twice the width of the page.\\
        /// SA: [[UIElements.BaseSlider_1.pageSize]]
        /// </remarks>
        [UxmlAttribute]
        [CreateProperty]
        public float verticalPageSize
        {
            get { return m_VerticalPageSize; }
            set
            {
                var previous = m_VerticalPageSize;
                m_VerticalPageSize = value;
                UpdateVerticalSliderPageSize();

                if (!Mathf.Approximately(previous, m_VerticalPageSize))
                    NotifyPropertyChanged(verticalPageSizeProperty);
            }
        }

        private float m_MouseWheelScrollSize = k_MouseWheelScrollSizeDefaultValue;

        /// <summary>
        /// This property controls the scrolling speed only when using a mouse scroll wheel, based on the size of the page.
        /// </summary>
        /// <remarks>
        /// This property takes precedence over the @@--unity-metrics-single_line-height@@ USS variable. If both the property and the variable
        /// are set, the property value is used.
        /// </remarks>
        /// <example>
        /// The following example demonstrates how to use the @@mouseWheelScrollSize@@ property to control the "speed" of a scroll
        /// when using the mouse wheel. Notice the difference in feel when selecting different values:
        /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/ScrollView_MouseWheelScrollSize.cs"/>
        /// </example>
        [UxmlAttribute]
        [CreateProperty]
        public float mouseWheelScrollSize
        {
            get { return m_MouseWheelScrollSize; }
            set
            {
                var previous = m_MouseWheelScrollSize;
                if (Math.Abs(m_MouseWheelScrollSize - value) > float.Epsilon)
                {
                    m_MouseWheelScrollSizeIsInline = true;
                    m_MouseWheelScrollSize = value;
                    NotifyPropertyChanged(mouseWheelScrollSizeProperty);
                }
            }
        }

        private TouchScrollBehavior m_TouchScrollBehavior;
        /// <summary>
        /// The behavior to use when a user tries to scroll past the boundaries of the ScrollView content using a touch interaction.
        /// </summary>
        [UxmlAttribute("touch-scroll-type")]
        [CreateProperty]
        public TouchScrollBehavior touchScrollBehavior
        {
            get { return m_TouchScrollBehavior; }
            set
            {
                var previous = m_TouchScrollBehavior;
                m_TouchScrollBehavior = value;
                if (m_TouchScrollBehavior == TouchScrollBehavior.Clamped)
                {
                    horizontalScroller.slider.clamped = true;
                    verticalScroller.slider.clamped = true;
                }
                else
                {
                    horizontalScroller.slider.clamped = false;
                    verticalScroller.slider.clamped = false;
                }
                if (previous != m_TouchScrollBehavior)
                    NotifyPropertyChanged(touchScrollBehaviorProperty);
            }
        }

        private TouchScrollDirection m_TouchScrollDirection;
        /// <summary>
        /// The direction in which the content moves when a user drags it using touch, a pen, or a tracked device.
        /// </summary>
        /// <remarks>
        /// This applies to touch, pen, and tracked device input, such as XR controllers, on both screen-space and
        /// world-space panels. It doesn't affect dragging with a mouse, dragging the scrollers, or scrolling with a
        /// mouse wheel.
        /// The default is <see cref="TouchScrollDirection.Natural"/>.
        /// </remarks>
        [UxmlAttribute]
        [CreateProperty]
        public TouchScrollDirection touchScrollDirection
        {
            get => m_TouchScrollDirection;
            set
            {
                if (m_TouchScrollDirection == value)
                    return;

                m_TouchScrollDirection = value;
                NotifyPropertyChanged(touchScrollDirectionProperty);
            }
        }


        internal float scrollableWidth
        {
            get
            {
                var width = contentContainer.boundingBox.width;
                if (width > contentContainer.layout.width)
                {
                    var padding = contentContainer.resolvedStyle.paddingRight;
                    if (!float.IsNaN(padding))
                        width += padding;
                }
                return width - contentViewport.layout.width;
            }
        }

        internal float scrollableHeight
        {
            get
            {
                var height = contentContainer.boundingBox.height;
                if (height > contentContainer.layout.height)
                {
                    var padding = contentContainer.resolvedStyle.paddingBottom;
                    if (!float.IsNaN(padding))
                        height += padding;
                }
                return height - contentViewport.layout.height;
            }
        }

        // For inertia: how quickly the scrollView stops from moving after PointerUp.
        private bool hasInertia => scrollDecelerationRate > 0f;
        private static readonly float k_DefaultScrollDecelerationRate = 0.135f;
        private float m_ScrollDecelerationRate = k_DefaultScrollDecelerationRate;
        private float k_ScaledPixelsPerPointMultiplier = 10.0f;
        // Equivalent to 240Hz.
        private float k_TouchScrollInertiaBaseTimeInterval = 0.004167f;

        /// <summary>
        /// Controls the rate at which the scrolling movement slows after a user scrolls using a touch interaction.
        /// </summary>
        /// <remarks>
        /// The deceleration rate is the speed reduction per second. A value of 0.5 halves the speed each second. A value of 0 stops the scrolling immediately.
        /// </remarks>
        [UxmlAttribute]
        [CreateProperty]
        public float scrollDecelerationRate
        {
            get { return m_ScrollDecelerationRate; }
            set
            {
                var previous = m_ScrollDecelerationRate;
                m_ScrollDecelerationRate = Mathf.Max(0f, value);

                if (!Mathf.Approximately(previous, m_ScrollDecelerationRate))
                    NotifyPropertyChanged(scrollDecelerationRateProperty);
            }
        }

        // For elastic behavior: how long it takes to go back to original position.
        private static readonly float k_DefaultElasticity = 0.1f;
        private float m_Elasticity = k_DefaultElasticity;
        /// <summary>
        /// The amount of elasticity to use when a user tries to scroll past the boundaries of the scroll view.
        /// </summary>
        /// <remarks>
        /// Elasticity is only used when <see cref="touchScrollBehavior"/> is set to Elastic.
        /// </remarks>
        [UxmlAttribute]
        [CreateProperty]
        public float elasticity
        {
            get { return m_Elasticity; }
            set
            {
                var previous = m_Elasticity;
                m_Elasticity = Mathf.Max(0f, value);

                if (!Mathf.Approximately(previous, m_Elasticity))
                    NotifyPropertyChanged(elasticityProperty);
            }
        }

        long m_ElasticAnimationIntervalMs = 16;

        /// <summary>
        /// The minimum amount of time, in milliseconds, between executions of elastic spring animation.
        /// </summary>
        [UxmlAttribute]
        [CreateProperty]
        public long elasticAnimationIntervalMs
        {
            get { return m_ElasticAnimationIntervalMs; }
            set
            {
                var previous = m_ElasticAnimationIntervalMs;
                m_ElasticAnimationIntervalMs = value;
                if (previous != m_ElasticAnimationIntervalMs)
                {
                    NotifyPropertyChanged(elasticAnimationIntervalMsProperty);
                    m_PostPointerUpAnimation = schedule.Execute(PostPointerUpAnimation).Every(m_ElasticAnimationIntervalMs);
                }
            }
        }

        /// <summary>
        /// The behavior to use when a user tries to scroll past the end of the ScrollView content using a touch interaction.
        /// </summary>
        public enum TouchScrollBehavior
        {
            /// <summary>
            /// The content position can move past the ScrollView boundaries.
            /// </summary>
            Unrestricted,
            /// <summary>
            /// The content position can overshoot the ScrollView boundaries, but then "snaps" back within them.
            /// </summary>
            Elastic,
            /// <summary>
            /// The content position is clamped to the ScrollView boundaries.
            /// </summary>
            Clamped,
        }

        /// <summary>
        /// The direction in which the content of a <see cref="ScrollView"/> moves when a user drags it using touch, a pen, or a tracked device.
        /// </summary>
        public enum TouchScrollDirection
        {
            /// <summary>
            /// The content follows the pointer, so the point under the finger or pen stays under it.
            /// </summary>
            Natural,
            /// <summary>
            /// The content moves opposite to the pointer, like when dragging a scroller.
            /// </summary>
            Inverted,
        }

        /// <summary>
        /// Options for controlling how nested <see cref="ScrollView"/> handles scrolling when reaching
        /// the limits of the scrollable area.
        /// </summary>
        /// <remarks>
        /// This Enum is only relevant when used for a ScrollView that is nested inside another ScrollView.
        /// </remarks>
        /// <example>
        /// The following example demonstrates how to use the NestedInteractionKind enum to control the behavior of a nested ScrollView.
        /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/ScrollView_NestedInteraction_Example.cs"/>
        /// </example>
        public enum NestedInteractionKind
        {
            /// <summary>
            /// Automatically selects the behavior according to the context in which the UI runs. For touch input, typically mobile devices,
            /// NestedInteractionKind.StopScrolling is used. For scroll wheel input, NestedInteractionKind.ForwardScrolling is used.
            /// </summary>
            Default,
            /// <summary>
            /// Scrolling capture will remain in the scroll view if it initiated the drag.
            /// </summary>
            StopScrolling,
            /// <summary>
            /// Scrolling will continue to the parent when no movement is possible in the scrolled direction.
            /// </summary>
            ForwardScrolling
        }

        void OnHorizontalScrollDragElementChanged(GeometryChangedEvent evt)
        {
            if (evt.oldRect.size == evt.newRect.size)
            {
                return;
            }

            UpdateHorizontalSliderPageSize();
        }

        void OnVerticalScrollDragElementChanged(GeometryChangedEvent evt)
        {
            if (evt.oldRect.size == evt.newRect.size)
            {
                return;
            }

            UpdateVerticalSliderPageSize();
        }

        void UpdateHorizontalSliderPageSize()
        {
            var containerWidth = horizontalScroller.resolvedStyle.width;
            var horizontalSliderPageSize = m_HorizontalPageSize;

            if (containerWidth > 0f)
            {
                if (Mathf.Approximately(m_HorizontalPageSize, k_UnsetPageSizeValue))
                {
                    var sliderDragElementWidth = horizontalScroller.slider.dragElement.resolvedStyle.width;
                    horizontalSliderPageSize = sliderDragElementWidth * (1f - k_ScrollPageOverlapFactor);
                }
            }

            if (horizontalSliderPageSize >= 0)
            {
                horizontalScroller.slider.pageSize = horizontalSliderPageSize;
            }
        }

        void UpdateVerticalSliderPageSize()
        {
            var containerHeight = verticalScroller.resolvedStyle.height;
            var verticalSliderPageSize = m_VerticalPageSize;

            if (containerHeight > 0f)
            {
                if (Mathf.Approximately(m_VerticalPageSize, k_UnsetPageSizeValue))
                {
                    var sliderDragElementHeight = verticalScroller.slider.dragElement.resolvedStyle.height;
                    verticalSliderPageSize = sliderDragElementHeight * (1f - k_ScrollPageOverlapFactor);
                }
            }

            if (verticalSliderPageSize >= 0)
            {
                verticalScroller.slider.pageSize = verticalSliderPageSize;
            }
        }

        internal void UpdateContentViewTransform()
        {
            // Adjust contentContainer's position
            var t = contentContainer.resolvedStyle.translate;

            var offset = scrollOffset;
            if (needsVertical)
                offset.y += contentContainer.resolvedStyle.top;

            t.x = this.RoundToPanelPixelSize(-offset.x);
            t.y = this.RoundToPanelPixelSize(-offset.y);
            contentContainer.style.translate = t;

            // TODO: Can we get rid of this?
            this.IncrementVersion(VersionChangeType.Repaint);

        }

        /// <summary>
        /// Scroll to a specific child element.
        /// </summary>
        /// <param name="child">The child to scroll to.</param>
        /// <example>
        /// This example creates a ScrollView that contains multiple labels. A Button is used to scroll to a selected label.
        /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/ScrollView_ScrollTo.cs"/>
        /// </example>
        public void ScrollTo(VisualElement child)
        {
            if (child == null)
                throw new ArgumentNullException(nameof(child));

            if (!contentContainer.Contains(child))
                throw new ArgumentException("Cannot scroll to a VisualElement that's not a child of the ScrollView content-container.");

            if (ShouldDeferScrollTo())
                StartDeferredScrollTo(child);
            else
                StopDeferredScrollTo();

            ApplyScrollTo(child);
            m_LastDeferredScrollOffset = scrollOffset;
        }

        void ApplyScrollTo(VisualElement child)
        {
            m_Velocity = Vector2.zero;
            float yDeltaOffset = 0, xDeltaOffset = 0;

            if (scrollableHeight > 0)
            {
                yDeltaOffset = GetYDeltaOffset(child);
                verticalScroller.value = scrollOffset.y + yDeltaOffset;
            }
            if (scrollableWidth > 0)
            {
                xDeltaOffset = GetXDeltaOffset(child);
                horizontalScroller.value = scrollOffset.x + xDeltaOffset;
            }

            if (yDeltaOffset == 0 && xDeltaOffset == 0)
                return;

            UpdateContentViewTransform();
        }

        bool ShouldDeferScrollTo() => contentContainer.panel.isDirty;

        void StartDeferredScrollTo(VisualElement target)
        {
            if (m_DeferredScrollToElement != target)
                m_DeferredScrollToAttempts = 0;
            m_DeferredScrollToElement = target;

            if (m_DeferredScrollTo == null)
                m_DeferredScrollTo = schedule.Execute(PerformDeferredScrollTo).Every(0);
            else if (!m_DeferredScrollTo.isActive)
                m_DeferredScrollTo.Resume();
        }

        void StopDeferredScrollTo()
        {
            m_DeferredScrollToElement = null;
            if (m_DeferredScrollTo == null)
                return;

            if (m_DeferredScrollTo.isActive)
                m_DeferredScrollTo.Pause();
        }

        void PerformDeferredScrollTo()
        {
            if (m_DeferredScrollToElement == null)
            {
                StopDeferredScrollTo();
                return;
            }

            if (!contentContainer.Contains(m_DeferredScrollToElement))
            {
                StopDeferredScrollTo();
                return;
            }

            // External scroll input — stop instead of reverting it. (UUM-142486)
            if (scrollOffset != m_LastDeferredScrollOffset)
            {
                StopDeferredScrollTo();
                return;
            }

            if (++m_DeferredScrollToAttempts > k_MaxDeferredScrollToAttempts)
            {
                StopDeferredScrollTo();
                return;
            }

            ApplyScrollTo(m_DeferredScrollToElement);
            m_LastDeferredScrollOffset = scrollOffset;

            if (!ShouldDeferScrollTo())
                StopDeferredScrollTo();
        }

        private float GetXDeltaOffset(VisualElement child)
        {
            float xTransform = contentContainer.resolvedStyle.translate.x * -1;

            var contentWB = contentViewport.worldBound;
            float viewMin = contentWB.xMin + xTransform;
            float viewMax = contentWB.xMax + xTransform;

            var childWB = child.worldBound;
            float childBoundaryMin = childWB.xMin + xTransform;
            float childBoundaryMax = childWB.xMax + xTransform;

            if ((childBoundaryMin >= viewMin && childBoundaryMax <= viewMax) || float.IsNaN(childBoundaryMin) || float.IsNaN(childBoundaryMax))
                return 0;

            float deltaDistance = GetDeltaDistance(viewMin, viewMax, childBoundaryMin, childBoundaryMax);

            return deltaDistance * horizontalScroller.highValue / scrollableWidth;
        }

        private float GetYDeltaOffset(VisualElement child)
        {
            float yTransform = contentContainer.resolvedStyle.translate.y * -1;

            var contentWB = contentViewport.worldBound;
            float viewMin = contentWB.yMin + yTransform;
            float viewMax = contentWB.yMax + yTransform;

            var childWB = child.worldBound;
            float childBoundaryMin = childWB.yMin + yTransform;
            float childBoundaryMax = childWB.yMax + yTransform;

            if ((childBoundaryMin >= viewMin && childBoundaryMax <= viewMax) || float.IsNaN(childBoundaryMin) || float.IsNaN(childBoundaryMax))
                return 0;

            float deltaDistance = GetDeltaDistance(viewMin, viewMax, childBoundaryMin, childBoundaryMax);

            return deltaDistance * verticalScroller.highValue / scrollableHeight;
        }

        private float GetDeltaDistance(float viewMin, float viewMax, float childBoundaryMin, float childBoundaryMax)
        {
            var viewSize = viewMax - viewMin;
            var childSize = childBoundaryMax - childBoundaryMin;
            if (childSize > viewSize)
            {
                if (viewMin > childBoundaryMin && childBoundaryMax > viewMax)
                    return 0f;

                return childBoundaryMin > viewMin ? childBoundaryMin - viewMin : childBoundaryMax - viewMax;
            }

            float deltaDistance = childBoundaryMax - viewMax;
            if (deltaDistance < -1)
            {
                deltaDistance = childBoundaryMin - viewMin;
            }

            return deltaDistance;
        }

        /// <summary>
        /// Represents the visible part of contentContainer.
        /// </summary>
        /// <remarks>It can only be accessed.</remarks>
        public VisualElement contentViewport { get; }

        /// <summary>
        /// Horizontal scrollbar.
        /// </summary>
        public Scroller horizontalScroller { get; }
        /// <summary>
        /// Gets the vertical scrollbar for the scroll view.
        /// </summary>
        /// <remarks>
        /// The <c>verticalScroller</c> property provides access to the vertical scrollbar of the <see cref="ScrollView"/>.
        /// You can use it to control or monitor vertical scrolling, such as setting the scroll value, scrolling by a page,
        /// or handling scroll events. Refer to [[wiki:ScrollView documentation|UIE-uxml-element-ScrollView]] for example usage and additional details.
        /// </remarks>
        public Scroller verticalScroller { get; }

        private VisualElement m_ContentContainer;
        private VisualElement m_ContentAndVerticalScrollContainer;

        private float previousVerticalTouchScrollTimeStamp = 0f;
        private float previousHorizontalTouchScrollTimeStamp = 0f;

        private float elapsedTimeSinceLastVerticalTouchScroll = 0f;
        private float elapsedTimeSinceLastHorizontalTouchScroll = 0f;

        /// <summary>
        /// Contains full content, potentially partially visible.
        /// </summary>
        public override VisualElement contentContainer // Contains full content, potentially partially visible
        {
            get { return m_ContentContainer; }
        }

        // Use for available content height — unlike the viewport, this isn't shrunk by align-self in v+h mode.
        internal VisualElement contentAndVerticalScrollContainer => m_ContentAndVerticalScrollContainer;

        /// <summary>
        /// USS class name of elements of this type.
        /// </summary>
        public static readonly string ussClassName = "unity-scroll-view";
        internal static readonly UniqueStyleString ussClassNameUnique = new(ussClassName);

        /// <summary>
        /// USS class name of viewport elements in elements of this type.
        /// </summary>
        public static readonly string viewportUssClassName = ussClassName + "__content-viewport";
        internal static readonly UniqueStyleString viewportUssClassNameUnique = new(viewportUssClassName);

        /// <summary>
        /// USS class name that's added when the Viewport is in horizontal mode.
        /// <seealso cref="ScrollViewMode.Horizontal"/>
        /// </summary>
        public static readonly string horizontalVariantViewportUssClassName = viewportUssClassName + "--horizontal";
        internal static readonly UniqueStyleString horizontalVariantViewportUssClassNameUnique = new(horizontalVariantViewportUssClassName);

        /// <summary>
        /// USS class name that's added when the Viewport is in vertical mode.
        /// <seealso cref="ScrollViewMode.Vertical"/>
        /// </summary>
        public static readonly string verticalVariantViewportUssClassName = viewportUssClassName + "--vertical";
        internal static readonly UniqueStyleString verticalVariantViewportUssClassNameUnique = new(verticalVariantViewportUssClassName);

        /// <summary>
        /// USS class name that's added when the Viewport is in both horizontal and vertical mode.
        /// <seealso cref="ScrollViewMode.VerticalAndHorizontal"/>
        /// </summary>
        public static readonly string verticalHorizontalVariantViewportUssClassName = viewportUssClassName + "--vertical-horizontal";
        internal static readonly UniqueStyleString verticalHorizontalVariantViewportUssClassNameUnique = new(verticalHorizontalVariantViewportUssClassName);

        /// <summary>
        /// USS class name of content elements in elements of this type.
        /// </summary>
        public static readonly string contentAndVerticalScrollUssClassName = ussClassName + "__content-and-vertical-scroll-container";
        internal static readonly UniqueStyleString contentAndVerticalScrollUssClassNameUnique = new(contentAndVerticalScrollUssClassName);

        /// <summary>
        /// USS class name of content elements in elements of this type.
        /// </summary>
        public static readonly string contentUssClassName = ussClassName + "__content-container";
        internal static readonly UniqueStyleString contentUssClassNameUnique = new(contentUssClassName);

        /// <summary>
        /// USS class name that's added when the ContentContainer is in horizontal mode.
        /// <seealso cref="ScrollViewMode.Horizontal"/>
        /// </summary>
        public static readonly string horizontalVariantContentUssClassName = contentUssClassName + "--horizontal";
        internal static readonly UniqueStyleString horizontalVariantContentUssClassNameUnique = new(horizontalVariantContentUssClassName);

        /// <summary>
        /// USS class name that's added when the ContentContainer is in vertical mode.
        /// <seealso cref="ScrollViewMode.Vertical"/>
        /// </summary>
        public static readonly string verticalVariantContentUssClassName = contentUssClassName + "--vertical";
        internal static readonly UniqueStyleString verticalVariantContentUssClassNameUnique = new(verticalVariantContentUssClassName);

        /// <summary>
        /// USS class name that's added when the ContentContainer is in both horizontal and vertical mode.
        /// <seealso cref="ScrollViewMode.VerticalAndHorizontal"/>
        /// </summary>
        public static readonly string verticalHorizontalVariantContentUssClassName = contentUssClassName + "--vertical-horizontal";
        internal static readonly UniqueStyleString verticalHorizontalVariantContentUssClassNameUnique = new(verticalHorizontalVariantContentUssClassName);

        /// <summary>
        /// USS class name of horizontal scrollers in elements of this type.
        /// </summary>
        public static readonly string hScrollerUssClassName = ussClassName + "__horizontal-scroller";
        internal static readonly UniqueStyleString hScrollerUssClassNameUnique = new(hScrollerUssClassName);

        /// <summary>
        /// USS class name of vertical scrollers in elements of this type.
        /// </summary>
        public static readonly string vScrollerUssClassName = ussClassName + "__vertical-scroller";
        internal static readonly UniqueStyleString vScrollerUssClassNameUnique = new(vScrollerUssClassName);

        /// <summary>
        /// USS class name applied to the ScrollView when it is in navigation-driven scrolling mode.
        /// In this mode, directional <see cref="NavigationMoveEvent"/>s scroll the content instead of moving focus.
        /// This class is toggled by <see cref="NavigationSubmitEvent"/> when the ScrollView itself is focused,
        /// and is cleared when focus leaves the ScrollView.
        /// </summary>
        public static readonly string scrollingUssClassName = ussClassName + "--scrolling";
        internal static readonly UniqueStyleString scrollingUssClassNameUnique = new(scrollingUssClassName);

        /// <summary>
        /// USS class name that's added when the ScrollView is in horizontal mode.
        /// <seealso cref="ScrollViewMode.Horizontal"/>
        /// </summary>
        public static readonly string horizontalVariantUssClassName = ussClassName + "--horizontal";
        internal static readonly UniqueStyleString horizontalVariantUssClassNameUnique = new(horizontalVariantUssClassName);

        /// <summary>
        /// USS class name that's added when the ScrollView is in vertical mode.
        /// <seealso cref="ScrollViewMode.Vertical"/>
        /// </summary>
        public static readonly string verticalVariantUssClassName = ussClassName + "--vertical";
        internal static readonly UniqueStyleString verticalVariantUssClassNameUnique = new(verticalVariantUssClassName);

        /// <summary>
        /// USS class name that's added when the ScrollView is in both horizontal and vertical mode.
        /// <seealso cref="ScrollViewMode.VerticalAndHorizontal"/>
        /// </summary>
        public static readonly string verticalHorizontalVariantUssClassName = ussClassName + "--vertical-horizontal";
        internal static readonly UniqueStyleString verticalHorizontalVariantUssClassNameUnique = new(verticalHorizontalVariantUssClassName);

        /// <undoc/>
        // TODO why does this exist? It is set in all cases...
        public static readonly string scrollVariantUssClassName = ussClassName + "--scroll";
        internal static readonly UniqueStyleString scrollVariantUssClassNameUnique = new(scrollVariantUssClassName);

        static ScrollView()
        {
            AccessibilityRoleRegistry.Register(typeof(ScrollView), new ControlsAccessibility.ScrollViewAdapter());
            AccessibilityRoleRegistry.RegisterContentViewportClass(viewportUssClassNameUnique);
        }

        /// <summary>
        /// Constructor.
        /// </summary>
        public ScrollView() : this(ScrollViewMode.Vertical) { }

        /// <summary>
        /// Constructor.
        /// </summary>
        public ScrollView(ScrollViewMode scrollViewMode)
        {
            AddToClassList(ussClassNameUnique);

            m_ContentAndVerticalScrollContainer = new VisualElement() { name = "unity-content-and-vertical-scroll-container" };
            m_ContentAndVerticalScrollContainer.AddToClassList(contentAndVerticalScrollUssClassNameUnique);

            hierarchy.Add(m_ContentAndVerticalScrollContainer);

            contentViewport = new VisualElement() { name = "unity-content-viewport" };
            contentViewport.AddToClassList(viewportUssClassNameUnique);
            Callbacks.OnContentGeometryChanged.Register(contentViewport);
            contentViewport.pickingMode = PickingMode.Ignore;

            Callbacks.OnContentAndVerticalScrollAttach.Register(m_ContentAndVerticalScrollContainer);
            Callbacks.OnContentAndVerticalScrollDetach.Register(m_ContentAndVerticalScrollContainer);
            m_ContentAndVerticalScrollContainer.Add(contentViewport);

            m_ContentContainer = new VisualElement() { name = "unity-content-container" };
            // Content container overflow is set to scroll which clip but we need to disable clipping in this case
            // or else absolute elements might not be shown. The viewport is in charge of clipping.
            // See case 1247583
            m_ContentContainer.disableClipping = true;
            Callbacks.OnContentGeometryChanged.Register(m_ContentContainer);
            m_ContentContainer.AddToClassList(contentUssClassNameUnique);
            m_ContentContainer.usageHints = UsageHints.GroupTransform;
            contentViewport.Add(m_ContentContainer);

            SetScrollViewMode(scrollViewMode);

            const int defaultMinScrollValue = 0;
            const int defaultMaxScrollValue = int.MaxValue;

            horizontalScroller = new Scroller(defaultMinScrollValue, defaultMaxScrollValue,
                (value) =>
                {
                    scrollOffset = new Vector2(value, scrollOffset.y);
                    UpdateContentViewTransform();
                }, SliderDirection.Horizontal)
            { viewDataKey = "HorizontalScroller" };

            horizontalScroller.AddToClassList(hScrollerUssClassNameUnique);
            horizontalScroller.style.display = DisplayStyle.None;
            hierarchy.Add(horizontalScroller);

            verticalScroller = new Scroller(defaultMinScrollValue, defaultMaxScrollValue,
                (value) =>
                {
                    scrollOffset = new Vector2(scrollOffset.x, value);
                    UpdateContentViewTransform();
                }, SliderDirection.Vertical)
            { viewDataKey = "VerticalScroller" };

            verticalScroller.slider.viewDataRestored += OnVerticalSliderViewDataRestored;
            horizontalScroller.slider.viewDataRestored += OnHorizontalSliderViewDataRestored;

            horizontalScroller.slider.onSetValueWithoutNotify += OnHorizontalScrollerSetValueWithoutNotify;
            verticalScroller.slider.onSetValueWithoutNotify += OnVerticalScrollerSetValueWithoutNotify;

            horizontalScroller.slider.clampedDragger.draggingEnded += UpdateElasticBehaviour;
            verticalScroller.slider.clampedDragger.draggingEnded += UpdateElasticBehaviour;

            horizontalScroller.lowButton.AddAction(UpdateElasticBehaviour);
            horizontalScroller.highButton.AddAction(UpdateElasticBehaviour);
            verticalScroller.lowButton.AddAction(UpdateElasticBehaviour);
            verticalScroller.highButton.AddAction(UpdateElasticBehaviour);

            verticalScroller.AddToClassList(vScrollerUssClassNameUnique);
            verticalScroller.style.display = DisplayStyle.None;
            m_ContentAndVerticalScrollContainer.Add(verticalScroller);

            touchScrollBehavior = TouchScrollBehavior.Clamped;

            Callbacks.OnScrollWheel.Register(this);
            Callbacks.OnNavigationMove.Register(this);
            Callbacks.OnNavigationSubmit.Register(this);
            Callbacks.OnFocusOut.Register(this);
            Callbacks.OnScrollerGeometryChanged.Register(verticalScroller);
            Callbacks.OnScrollerGeometryChanged.Register(horizontalScroller);

            horizontalPageSize = k_UnsetPageSizeValue;
            verticalPageSize = k_UnsetPageSizeValue;

            Callbacks.OnHorizontalScrollDragElementGeometry.Register(horizontalScroller.slider.dragElement);
            Callbacks.OnVerticalScrollDragElementGeometry.Register(verticalScroller.slider.dragElement);

            m_CapturedTargetPointerMoveCallback = OnPointerMove;
            m_CapturedTargetPointerUpCallback = OnPointerUp;
            m_CapturedTargetDetachCallback = _ => ClearCapturedTarget();
            scrollOffset = Vector2.zero;

            m_ContentContainer.receivesHierarchyGeometryChangedEvents = true;
        }

        private void SetScrollViewMode(ScrollViewMode mode)
        {
            m_Mode = mode;

            RemoveFromClassList(verticalVariantUssClassNameUnique);
            RemoveFromClassList(horizontalVariantUssClassNameUnique);
            RemoveFromClassList(verticalHorizontalVariantUssClassNameUnique);
            RemoveFromClassList(scrollVariantUssClassNameUnique);

            contentContainer.RemoveFromClassList(verticalVariantContentUssClassNameUnique);
            contentContainer.RemoveFromClassList(horizontalVariantContentUssClassNameUnique);
            contentContainer.RemoveFromClassList(verticalHorizontalVariantContentUssClassNameUnique);

            contentViewport.RemoveFromClassList(verticalVariantViewportUssClassNameUnique);
            contentViewport.RemoveFromClassList(horizontalVariantViewportUssClassNameUnique);
            contentViewport.RemoveFromClassList(verticalHorizontalVariantViewportUssClassNameUnique);

            switch (mode)
            {
                case ScrollViewMode.Vertical:
                    AddToClassList(scrollVariantUssClassNameUnique);
                    AddToClassList(verticalVariantUssClassNameUnique);
                    contentViewport.AddToClassList(verticalVariantViewportUssClassNameUnique);
                    contentContainer.AddToClassList(verticalVariantContentUssClassNameUnique);
                    break;
                case ScrollViewMode.Horizontal:
                    AddToClassList(scrollVariantUssClassNameUnique);
                    AddToClassList(horizontalVariantUssClassNameUnique);
                    contentViewport.AddToClassList(horizontalVariantViewportUssClassNameUnique);
                    contentContainer.AddToClassList(horizontalVariantContentUssClassNameUnique);
                    break;
                case ScrollViewMode.VerticalAndHorizontal:
                    AddToClassList(scrollVariantUssClassNameUnique);
                    AddToClassList(verticalHorizontalVariantUssClassNameUnique);
                    contentViewport.AddToClassList(verticalHorizontalVariantViewportUssClassNameUnique);
                    contentContainer.AddToClassList(verticalHorizontalVariantContentUssClassNameUnique);
                    break;
            }
        }

        private void OnAttachToPanel(AttachToPanelEvent evt)
        {
            if (evt.destinationPanel == null)
            {
                return;
            }

            Callbacks.OnCustomStyleResolved.Register(this);
            MarkSingleLineHeightDirty();

            Callbacks.OnContentAndVerticalScrollPointerMove.Register(m_ContentAndVerticalScrollContainer);
            Callbacks.OnContentContainerPointer.Register(contentContainer);

            evt.destinationPanel.visualTree.RegisterCallback<PointerUpEvent>(OnRootPointerUp, TrickleDown.TrickleDown);
        }

        private void OnDetachFromPanel(DetachFromPanelEvent evt)
        {
            m_ScheduledLayoutPassResetItem?.Pause();
            ResetLayoutPass();
            ClearCapturedTarget();

            if (evt.originPanel == null)
            {
                return;
            }

            Callbacks.OnCustomStyleResolved.Unregister(this);

            Callbacks.OnContentAndVerticalScrollPointerMove.Unregister(m_ContentAndVerticalScrollContainer);
            Callbacks.OnContentContainerPointer.Unregister(contentContainer);

            evt.originPanel.visualTree.UnregisterCallback<PointerUpEvent>(OnRootPointerUp, TrickleDown.TrickleDown);
        }

        void OnPointerCapture(PointerCaptureEvent evt)
        {
            ClearCapturedTarget();
            m_CapturedTarget = evt.elementTarget;

            if (m_CapturedTarget == null)
                return;

            m_TouchPointerMoveAllowed = true;
            m_CapturedTarget.RegisterCallback(m_CapturedTargetPointerMoveCallback);
            m_CapturedTarget.RegisterCallback(m_CapturedTargetPointerUpCallback);
            m_CapturedTarget.RegisterCallback(m_CapturedTargetDetachCallback);
        }

        void ClearCapturedTarget()
        {
            if (m_CapturedTarget == null)
                return;

            m_CapturedTarget.UnregisterCallback(m_CapturedTargetPointerMoveCallback);
            m_CapturedTarget.UnregisterCallback(m_CapturedTargetPointerUpCallback);
            m_CapturedTarget.UnregisterCallback(m_CapturedTargetDetachCallback);
            m_CapturedTarget = null;
        }

        void OnPointerCaptureOut(PointerCaptureOutEvent evt)
        {
            ReleaseScrolling(evt.pointerId, evt.target);
            ClearCapturedTarget();
        }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            // Only affected by dimension changes
            if (evt.oldRect.size == evt.newRect.size)
            {
                return;
            }

            // Get the initial information on the necessity of the scrollbars
            bool needsVerticalCached = needsVertical;
            bool needsHorizontalCached = needsHorizontal;

            if (m_FirstLayoutPass == -1)
                m_FirstLayoutPass = evt.layoutPass;
            else
            {
                // Here, we update the visibility of the scrollbars for only few layout pass.
                // Exceeding this limit could suggest that the layout will never be stabilized if we keep showing/hiding the scrollbars.
                if ((evt.layoutPass - m_FirstLayoutPass) > k_MaxLocalLayoutPassCount)
                {
                    needsVerticalCached = needsVerticalCached || isVerticalScrollDisplayed;
                    needsHorizontalCached = needsHorizontalCached || isHorizontalScrollDisplayed;
                }
            }

            UpdateScrollers(needsHorizontalCached, needsVerticalCached);
            UpdateContentViewTransform();
            ScheduleResetLayoutPass();
        }

        void OnVerticalSliderViewDataRestored()
        {
            verticalScroller.highValue = float.IsNaN(scrollableHeight) ? verticalScroller.highValue : scrollableHeight;
            UpdateContentViewTransform();
        }

        void OnHorizontalSliderViewDataRestored()
        {
            horizontalScroller.highValue = float.IsNaN(scrollableWidth) ? horizontalScroller.highValue : scrollableWidth;
            UpdateContentViewTransform();
        }

        void OnVerticalScrollerSetValueWithoutNotify(float value)
        {
            m_ScrollOffset = new Vector2(scrollOffset.x, value);
            SaveViewData();
        }

        void OnHorizontalScrollerSetValueWithoutNotify(float value)
        {
            m_ScrollOffset = new Vector2(value, scrollOffset.y);
            SaveViewData();
        }

        private IVisualElementScheduledItem m_ScheduledLayoutPassResetItem;

        void ScheduleResetLayoutPass()
        {
            // Reset the cached layout pass information in the next frame.
            if (m_ScheduledLayoutPassResetItem == null)
            {
                m_ScheduledLayoutPassResetItem = schedule.Execute(ResetLayoutPass);
            }
            else
            {
                m_ScheduledLayoutPassResetItem.Pause();
                m_ScheduledLayoutPassResetItem.Resume();
            }
        }

        void ResetLayoutPass()
        {
            m_FirstLayoutPass = -1;
        }

        private const float k_VelocityLerpTimeFactor = 10;
        internal const float ScrollThresholdSquared = 100;
        private Vector2 m_StartPosition;
        private Vector2 m_PointerStartPosition;
        private Vector2 m_Velocity;
        private Vector2 m_SpringBackVelocity;
        private Vector2 m_LowBounds;
        private Vector2 m_HighBounds;
        private float m_LastVelocityLerpTime;
        private int m_TouchDraggingPointerId = PointerId.invalidPointerId;
        private bool m_StartedMoving;
        private bool m_TouchPointerMoveAllowed;
        private bool m_TouchStoppedVelocity;
        // Internal for tests
        internal VisualElement m_CapturedTarget;
        EventCallback<PointerMoveEvent> m_CapturedTargetPointerMoveCallback;
        EventCallback<PointerUpEvent> m_CapturedTargetPointerUpCallback;
        EventCallback<DetachFromPanelEvent> m_CapturedTargetDetachCallback;

        // Internal for tests
        internal IVisualElementScheduledItem m_PostPointerUpAnimation;

        // Compute the new scroll view offset from a pointer delta, taking elasticity into account.
        // Low and high limits are the values beyond which the scrollview starts to show resistance to scrolling (elasticity).
        // Low and high hard limits are the values beyond which it is infinitely hard to scroll.
        // The mapping between the normalized pointer delta and normalized scroll view offset delta in the
        // elastic zone is: offsetDelta = 1 - 1 / (pointerDelta + 1)
        private static float ComputeElasticOffset(float deltaPointer, float initialScrollOffset, float lowLimit,
            float hardLowLimit, float highLimit, float hardHighLimit)
        {
            // initialScrollOffset should be between hardLowLimit and hardHighLimit.
            // Add safety margin to avoid division by zero in code below.
            initialScrollOffset = Mathf.Max(initialScrollOffset, hardLowLimit * .95f);
            initialScrollOffset = Mathf.Min(initialScrollOffset, hardHighLimit * .95f);

            float delta;
            float scaleFactor;

            if (initialScrollOffset < lowLimit && hardLowLimit < lowLimit)
            {
                scaleFactor = lowLimit - hardLowLimit;
                // Find the current potential energy of current scroll offset
                var currentEnergy = (lowLimit - initialScrollOffset) / scaleFactor;
                // Find the cursor displacement that was needed to get there.
                // Because initialScrollOffset > hardLowLimit, we have currentEnergy < 1
                delta = currentEnergy * scaleFactor / (1 - currentEnergy);

                // Merge with deltaPointer
                delta += deltaPointer;
                // Now it is as if the initial offset was at low limit and the pointer delta was delta.
                initialScrollOffset = lowLimit;
            }
            else if (initialScrollOffset > highLimit && hardHighLimit > highLimit)
            {
                scaleFactor = hardHighLimit - highLimit;
                // Find the current potential energy of current scroll offset
                var currentEnergy = (initialScrollOffset - highLimit) / scaleFactor;
                // Find the cursor displacement that was needed to get there.
                // Because initialScrollOffset > hardLowLimit, we have currentEnergy < 1
                delta = -1 * currentEnergy * scaleFactor / (1 - currentEnergy);

                // Merge with deltaPointer
                delta += deltaPointer;
                // Now it is as if the initial offset was at high limit and the pointer delta was delta.
                initialScrollOffset = highLimit;
            }
            else
            {
                delta = deltaPointer;
            }

            var newOffset = initialScrollOffset - delta;
            float direction;
            if (newOffset < lowLimit)
            {
                // Apply elasticity on the portion below lowLimit
                delta = lowLimit - newOffset;
                initialScrollOffset = lowLimit;
                scaleFactor = lowLimit - hardLowLimit;
                direction = 1f;
            }
            else if (newOffset <= highLimit)
            {
                return newOffset;
            }
            else
            {
                // Apply elasticity on the portion beyond highLimit
                delta = newOffset - highLimit;
                initialScrollOffset = highLimit;
                scaleFactor = hardHighLimit - highLimit;
                direction = -1f;
            }

            if (Mathf.Abs(delta) < UIRUtility.k_Epsilon)
            {
                return initialScrollOffset;
            }

            // Compute energy given by the pointer displacement
            // normalizedDelta = delta / scaleFactor;
            // energy = 1 - 1 / (normalizedDelta + 1) = delta / (delta + scaleFactor)
            var energy = delta / (delta + scaleFactor);
            // Scale energy and use energy to do work on the offset
            energy *= scaleFactor;
            energy *= direction;
            newOffset = initialScrollOffset - energy;
            return newOffset;
        }

        private void ComputeInitialSpringBackVelocity()
        {
            if (touchScrollBehavior != TouchScrollBehavior.Elastic)
            {
                m_SpringBackVelocity = Vector2.zero;
                return;
            }

            if (scrollOffset.x < m_LowBounds.x)
            {
                m_SpringBackVelocity.x = m_LowBounds.x - scrollOffset.x;
            }
            else if (scrollOffset.x > m_HighBounds.x)
            {
                m_SpringBackVelocity.x = m_HighBounds.x - scrollOffset.x;
            }
            else
            {
                m_SpringBackVelocity.x = 0;
            }

            if (scrollOffset.y < m_LowBounds.y)
            {
                m_SpringBackVelocity.y = m_LowBounds.y - scrollOffset.y;
            }
            else if (scrollOffset.y > m_HighBounds.y)
            {
                m_SpringBackVelocity.y = m_HighBounds.y - scrollOffset.y;
            }
            else
            {
                m_SpringBackVelocity.y = 0;
            }
        }

        private void SpringBack()
        {
            if (touchScrollBehavior != TouchScrollBehavior.Elastic)
            {
                m_SpringBackVelocity = Vector2.zero;
                return;
            }
            var newOffset = scrollOffset;

            if (newOffset.x < m_LowBounds.x)
            {
                newOffset.x = Mathf.SmoothDamp(newOffset.x, m_LowBounds.x, ref m_SpringBackVelocity.x, elasticity,
                    Mathf.Infinity, elapsedTimeSinceLastHorizontalTouchScroll);
                if (Mathf.Abs(m_SpringBackVelocity.x) < scaledPixelsPerPoint)
                {
                    m_SpringBackVelocity.x = 0;
                }
            }
            else if (newOffset.x > m_HighBounds.x)
            {
                newOffset.x = Mathf.SmoothDamp(newOffset.x, m_HighBounds.x, ref m_SpringBackVelocity.x, elasticity,
                    Mathf.Infinity, elapsedTimeSinceLastHorizontalTouchScroll);
                if (Mathf.Abs(m_SpringBackVelocity.x) < scaledPixelsPerPoint)
                {
                    m_SpringBackVelocity.x = 0;
                }
            }
            else
            {
                m_SpringBackVelocity.x = 0;
            }

            if (newOffset.y < m_LowBounds.y)
            {
                newOffset.y = Mathf.SmoothDamp(newOffset.y, m_LowBounds.y, ref m_SpringBackVelocity.y, elasticity,
                    Mathf.Infinity, elapsedTimeSinceLastVerticalTouchScroll);
                if (Mathf.Abs(m_SpringBackVelocity.y) < scaledPixelsPerPoint)
                {
                    m_SpringBackVelocity.y = 0;
                }
            }
            else if (newOffset.y > m_HighBounds.y)
            {
                newOffset.y = Mathf.SmoothDamp(newOffset.y, m_HighBounds.y, ref m_SpringBackVelocity.y, elasticity,
                    Mathf.Infinity, elapsedTimeSinceLastVerticalTouchScroll);
                if (Mathf.Abs(m_SpringBackVelocity.y) < scaledPixelsPerPoint)
                {
                    m_SpringBackVelocity.y = 0;
                }
            }
            else
            {
                m_SpringBackVelocity.y = 0;
            }

            scrollOffset = newOffset;
        }

        // Internal for tests.
        internal void ApplyScrollInertia()
        {
            if (hasInertia && m_Velocity != Vector2.zero)
            {
                var additionalOffset = Vector2.zero;
                var cumulativeDeltaTimeCovered = 0f;
                while (cumulativeDeltaTimeCovered < elapsedTimeSinceLastVerticalTouchScroll)
                {
                    m_Velocity *= Mathf.Pow(scrollDecelerationRate, k_TouchScrollInertiaBaseTimeInterval);
                    cumulativeDeltaTimeCovered += k_TouchScrollInertiaBaseTimeInterval;
                    additionalOffset += m_Velocity * k_TouchScrollInertiaBaseTimeInterval;
                }

                var remainingTimeDifference = elapsedTimeSinceLastVerticalTouchScroll - cumulativeDeltaTimeCovered;
                if (remainingTimeDifference > 0 && remainingTimeDifference < k_TouchScrollInertiaBaseTimeInterval)
                {
                    m_Velocity *= Mathf.Pow(scrollDecelerationRate, remainingTimeDifference);
                    additionalOffset += m_Velocity * remainingTimeDifference;
                }

                var scaledSpeedLimit = scaledPixelsPerPoint * k_ScaledPixelsPerPointMultiplier;

                if (Mathf.Abs(m_Velocity.x) <= scaledSpeedLimit ||
                    touchScrollBehavior == TouchScrollBehavior.Elastic && (scrollOffset.x < m_LowBounds.x || scrollOffset.x > m_HighBounds.x))
                {
                    m_Velocity.x = 0;
                }

                if (Mathf.Abs(m_Velocity.y) <= scaledSpeedLimit ||
                    touchScrollBehavior == TouchScrollBehavior.Elastic && (scrollOffset.y < m_LowBounds.y || scrollOffset.y > m_HighBounds.y))
                {
                    m_Velocity.y = 0;
                }

                scrollOffset += additionalOffset;
            }
            else
            {
                m_Velocity = Vector2.zero;
            }
        }

        private void PostPointerUpAnimation()
        {
            elapsedTimeSinceLastVerticalTouchScroll = Time.unscaledTime - previousVerticalTouchScrollTimeStamp;
            previousVerticalTouchScrollTimeStamp = Time.unscaledTime;

            elapsedTimeSinceLastHorizontalTouchScroll = Time.unscaledTime - previousHorizontalTouchScrollTimeStamp;
            previousHorizontalTouchScrollTimeStamp = Time.unscaledTime;
            ApplyScrollInertia();
            SpringBack();

            // This compares with epsilon.
            if (m_SpringBackVelocity == Vector2.zero && m_Velocity == Vector2.zero)
            {
                m_PostPointerUpAnimation.Pause();
                elapsedTimeSinceLastVerticalTouchScroll = 0f;
                elapsedTimeSinceLastHorizontalTouchScroll = 0f;
                previousVerticalTouchScrollTimeStamp = 0f;
                previousHorizontalTouchScrollTimeStamp = 0f;
            }
        }

        void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.pointerType == PointerType.mouse)
                return;

            if (!evt.isPrimary)
                return;

            if (evt.pointerId != PointerId.invalidPointerId)
            {
                ReleaseScrolling(evt.pointerId, evt.target);
            }

            m_PostPointerUpAnimation?.Pause();

            var touchStopsVelocityOnly = Mathf.Abs(m_Velocity.x) > 10 || Mathf.Abs(m_Velocity.y) > 10;

            m_TouchPointerMoveAllowed = true;
            m_StartedMoving = false;
            InitTouchScrolling(evt.position, evt.pointerId);

            if (touchStopsVelocityOnly)
            {
                contentContainer.CapturePointer(evt.pointerId);
                contentContainer.panel.PreventCompatibilityMouseEvents(evt.pointerId);
                evt.StopPropagation();
                m_TouchStoppedVelocity = true;
            }
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerType == PointerType.mouse || !m_TouchPointerMoveAllowed)
                return;

            // UUM-138133: A native dropdown menu can consume the pointer-up, so the ScrollView never receives a
            // PointerUp/PointerCancel/PointerCaptureOut to disarm drag-scrolling. If the pointer driving the drag is
            // no longer pressed, the drag is over: disarm and bail. Gated to the dragging pointer so a secondary
            // hovering pointer (pressedButtons == 0) can't cancel an ongoing drag (see UUM-135860 below).
            if (m_TouchDraggingPointerId != PointerId.invalidPointerId && m_TouchDraggingPointerId == evt.pointerId && evt.pressedButtons == 0)
            {
                ReleaseScrolling(evt.pointerId, evt.target);
                return;
            }

            // UUM-135860: Don't allow multiple pointers to drive the scrolling behavior at once.
            if (m_TouchDraggingPointerId != PointerId.invalidPointerId && evt.pointerId != m_TouchDraggingPointerId)
                return;

            if (!evt.isPrimary)
                return;

            if (evt.isHandledByDraggable)
            {
                m_PointerStartPosition = evt.position;
                m_StartPosition = scrollOffset;
                return;
            }

            // Calculate the movement delta based on the current pointer position.
            var position = (Vector2)evt.position;
            var delta = ConvertTouchScrollDelta(position - m_PointerStartPosition);

            // Handle large, unreasonable XR deltas caused by coordinate system jumps (e.g., UI layer exit/re-entry).
            if (evt.pointerType == PointerType.tracked)
            {
                const float maxReasonableDelta = 1000f; // Pixels per frame, 10 meters at the default 100 pixels per unit.
                if (delta.sqrMagnitude > maxReasonableDelta * maxReasonableDelta)
                {
                    // Reset tracking and zero out the delta for this frame, but keep scrolling state active.
                    m_PointerStartPosition = position;
                    m_StartPosition = scrollOffset;
                    delta = Vector2.zero;
                }
            }

            if (touchScrollDirection == TouchScrollDirection.Inverted)
                delta = -delta;

            // Restrict movement based on the ScrollView's mode (horizontal, vertical, or both).
            if (mode == ScrollViewMode.Horizontal)
                delta.y = 0;
            else if (mode == ScrollViewMode.Vertical)
                delta.x = 0;

            // Check if the movement exceeds the threshold to start scrolling.
            if (!m_TouchStoppedVelocity && !m_StartedMoving && delta.sqrMagnitude < ScrollThresholdSquared)
                return;

            // Compute the new scroll position using the processed delta.
            var scrollPosition = m_PointerStartPosition + delta;
            var scrollResult = ComputeTouchScrolling(scrollPosition);

            // If the scroll is not forwarded, handle the event and capture the pointer.
            if (scrollResult != TouchScrollingResult.Forward)
            {
                evt.isHandledByDraggable = true;
                evt.StopPropagation();

                if (!contentContainer.HasPointerCapture(evt.pointerId))
                    contentContainer.CapturePointer(evt.pointerId);
            }
            else
            {
                m_Velocity = Vector2.zero;
            }
        }

        void OnPointerCancel(PointerCancelEvent evt)
        {
            ReleaseScrolling(evt.pointerId, evt.target);
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (ReleaseScrolling(evt.pointerId, evt.target))
            {
                contentContainer.panel.PreventCompatibilityMouseEvents(evt.pointerId);
                evt.StopPropagation();
            }
        }

        // Internal for tests.
        internal enum TouchScrollingResult
        {
            Apply,
            Forward,
            Block
        }

        // Internal for tests.
        internal void InitTouchScrolling(Vector2 position) =>
            InitTouchScrolling(position, PointerId.invalidPointerId);

        // World-space panels report pointer positions in the document's local space, which is scaled by
        // 1 / pixelsPerUnit and Y-flipped relative to the panel. Convert the delta through the panel component's root
        // element so a drag matches panel pixels, as it does on flat panels. The root does not move when a parent
        // ScrollView scrolls, and transforms between the root and this element are ignored, as on flat panels.
        Vector2 ConvertTouchScrollDelta(Vector2 pointerDelta)
        {
            if (elementPanel is { isFlat: false } && GetFirstOfType<IPanelComponentRootElement>() is VisualElement root)
                return root.worldTransformInverse.MultiplyVector(pointerDelta);
            return pointerDelta;
        }

        private void InitTouchScrolling(Vector2 position, int pointerId)
        {
            m_TouchDraggingPointerId = pointerId;
            m_PointerStartPosition = position;
            m_StartPosition = scrollOffset;
            m_Velocity = Vector2.zero;
            m_SpringBackVelocity = Vector2.zero;

            UpdateTouchScrollingBounds();
        }

        void UpdateTouchScrollingBounds()
        {
            // UUM-142498: highValue is the scrollable extent and goes negative when the content fits
            // the viewport.
            var horizontalHighBound = Mathf.Max(0f, horizontalScroller.highValue);
            var verticalHighBound = Mathf.Max(0f, verticalScroller.highValue);

            m_LowBounds = new Vector2(
                Mathf.Min(horizontalScroller.lowValue, horizontalHighBound),
                Mathf.Min(verticalScroller.lowValue, verticalHighBound));
            m_HighBounds = new Vector2(
                Mathf.Max(horizontalScroller.lowValue, horizontalHighBound),
                Mathf.Max(verticalScroller.lowValue, verticalHighBound));
        }


        // Internal for tests.
        internal TouchScrollingResult ComputeTouchScrolling(Vector2 position)
        {
            // Calculate offset based on touch scroll behavior.
            Vector2 newScrollOffset;
            if (touchScrollBehavior == TouchScrollBehavior.Clamped)
            {
                newScrollOffset = m_StartPosition - (position - m_PointerStartPosition);
                newScrollOffset = Vector2.Max(newScrollOffset, m_LowBounds);
                newScrollOffset = Vector2.Min(newScrollOffset, m_HighBounds);
            }
            else if (touchScrollBehavior == TouchScrollBehavior.Elastic)
            {
                Vector2 deltaPointer = position - m_PointerStartPosition;
                newScrollOffset.x = ComputeElasticOffset(deltaPointer.x, m_StartPosition.x,
                    m_LowBounds.x, m_LowBounds.x - contentViewport.resolvedStyle.width,
                    m_HighBounds.x, m_HighBounds.x + contentViewport.resolvedStyle.width);
                newScrollOffset.y = ComputeElasticOffset(deltaPointer.y, m_StartPosition.y,
                    m_LowBounds.y, m_LowBounds.y - contentViewport.resolvedStyle.height,
                    m_HighBounds.y, m_HighBounds.y + contentViewport.resolvedStyle.height);

                previousVerticalTouchScrollTimeStamp = Time.unscaledTime;
                previousHorizontalTouchScrollTimeStamp = Time.unscaledTime;
            }
            else
            {
                newScrollOffset = m_StartPosition - (position - m_PointerStartPosition);
            }

            // Cancel opposite axis if mode is set to only a single direction.
            if (mode == ScrollViewMode.Vertical)
                newScrollOffset.x = m_LowBounds.x;
            else if (mode == ScrollViewMode.Horizontal)
                newScrollOffset.y = m_LowBounds.y;

            var shouldScrollOffsetChange = scrollOffset != newScrollOffset;
            if (shouldScrollOffsetChange)
            {
                return ApplyTouchScrolling(newScrollOffset) ? TouchScrollingResult.Apply : TouchScrollingResult.Forward;
            }

            var shouldBlock = m_StartedMoving && nestedInteractionKind != NestedInteractionKind.ForwardScrolling;
            return shouldBlock ? TouchScrollingResult.Block : TouchScrollingResult.Forward;
        }

        bool ApplyTouchScrolling(Vector2 newScrollOffset)
        {
            m_StartedMoving = true;

            if (hasInertia)
            {
                // Reset velocity if we reached bounds.
                if (newScrollOffset == m_LowBounds || newScrollOffset == m_HighBounds)
                {
                    m_Velocity = Vector2.zero;
                    scrollOffset = newScrollOffset;
                    return false;
                }

                // Account for idle pointer time.
                if (m_LastVelocityLerpTime > 0)
                {
                    var deltaTimeSinceLastLerp = Time.unscaledTime - m_LastVelocityLerpTime;
                    m_Velocity = Vector2.Lerp(m_Velocity, Vector2.zero, deltaTimeSinceLastLerp * k_VelocityLerpTimeFactor);
                }

                m_LastVelocityLerpTime = Time.unscaledTime;

                var deltaTime = k_TouchScrollInertiaBaseTimeInterval;
                var newVelocity = (newScrollOffset - scrollOffset) / deltaTime;
                m_Velocity = Vector2.Lerp(m_Velocity, newVelocity, deltaTime * k_VelocityLerpTimeFactor);
            }

            var scrollOffsetChanged = scrollOffset != newScrollOffset;
            scrollOffset = newScrollOffset;
            return scrollOffsetChanged;
        }

        bool ReleaseScrolling(int pointerId, IEventHandler target)
        {
            m_TouchDraggingPointerId = PointerId.invalidPointerId;
            m_TouchStoppedVelocity = false;
            m_StartedMoving = false;
            m_TouchPointerMoveAllowed = false;

            if (target != contentContainer || !contentContainer.HasPointerCapture(pointerId))
                return false;

            previousVerticalTouchScrollTimeStamp = Time.unscaledTime;
            previousHorizontalTouchScrollTimeStamp = Time.unscaledTime;
            if (touchScrollBehavior == TouchScrollBehavior.Elastic || hasInertia)
            {
                ExecuteElasticSpringAnimation();
            }

            contentContainer.ReleasePointer(pointerId);
            return true;
        }

        void ExecuteElasticSpringAnimation()
        {
            ComputeInitialSpringBackVelocity();

            if (m_PostPointerUpAnimation == null)
            {
                m_PostPointerUpAnimation = schedule.Execute(PostPointerUpAnimation).Every(m_ElasticAnimationIntervalMs);
            }
            else
            {
                m_PostPointerUpAnimation.Resume();
            }
        }

        void AdjustScrollers()
        {
            float horizontalFactor = contentContainer.boundingBox.width > UIRUtility.k_Epsilon ? contentViewport.layout.width / contentContainer.boundingBox.width : 1f;
            float verticalFactor = contentContainer.boundingBox.height > UIRUtility.k_Epsilon ? contentViewport.layout.height / contentContainer.boundingBox.height : 1f;

            horizontalScroller.Adjust(horizontalFactor);
            verticalScroller.Adjust(verticalFactor);
        }
        internal void UpdateScrollers(bool displayHorizontal, bool displayVertical)
        {
            AdjustScrollers();

            var canScrollVertical = scrollableHeight > 0;
            var canScrollHorizontal = scrollableWidth > 0;

            // Set availability
            horizontalScroller.SetEnabled(canScrollHorizontal);
            verticalScroller.SetEnabled(canScrollVertical);

            verticalScroller.slider.clampedDragger.acceptClicksIfDisabled = canScrollVertical;
            verticalScroller.lowButton.acceptClicksIfDisabled = canScrollVertical;
            verticalScroller.highButton.acceptClicksIfDisabled = canScrollVertical;
            horizontalScroller.slider.clampedDragger.acceptClicksIfDisabled = canScrollHorizontal;
            horizontalScroller.lowButton.acceptClicksIfDisabled = canScrollHorizontal;
            horizontalScroller.highButton.acceptClicksIfDisabled = canScrollHorizontal;

            var newShowHorizontal = displayHorizontal && m_HorizontalScrollerVisibility != ScrollerVisibility.Hidden;
            var newShowVertical = displayVertical && m_VerticalScrollerVisibility != ScrollerVisibility.Hidden;
            var newHorizontalDisplay = newShowHorizontal ? DisplayStyle.Flex : DisplayStyle.None;
            var newVerticalDisplay = newShowVertical ? DisplayStyle.Flex : DisplayStyle.None;

            // Set display as necessary
            if (newHorizontalDisplay != horizontalScroller.style.display)
            {
                horizontalScroller.style.display = newHorizontalDisplay;
            }
            if (newVerticalDisplay != verticalScroller.style.display)
            {
                verticalScroller.style.display = newVerticalDisplay;
            }

            // Need to set always, for touch scrolling.
            verticalScroller.lowValue = 0f;
            verticalScroller.highValue = float.IsNaN(scrollableHeight) ? verticalScroller.highValue : scrollableHeight;
            horizontalScroller.lowValue = 0f;
            horizontalScroller.highValue = float.IsNaN(scrollableWidth) ? horizontalScroller.highValue : scrollableWidth;
        }

        private void OnScrollersGeometryChanged(GeometryChangedEvent evt)
        {
            if (evt.oldRect.size == evt.newRect.size)
            {
                return;
            }

            var newShowHorizontal = needsHorizontal && m_HorizontalScrollerVisibility != ScrollerVisibility.Hidden;

            // Align the right side of the horizontal scroller with the left side of the vertical scroller.
            if (newShowHorizontal)
            {
                horizontalScroller.style.marginRight = verticalScroller.layout.width;
            }

            AdjustScrollers();
        }

        // TODO: Same behaviour as IMGUI Scroll view
        void OnScrollWheel(WheelEvent evt)
        {
            // We don't want to treat zoom as a scroll anyway on any platform.
            // Also fixes UUM-104506 - On Windows, control key is used for trackpads to tell if users are pinching (zooming).
            if (Application.platform == RuntimePlatform.OSXEditor || Application.platform == RuntimePlatform.OSXPlayer)
            {
                if (evt.commandKey)
                    return;
            }
            else if (evt.ctrlKey)
            {
                return;
            }

            var updateContentViewTransform = false;
            var canUseVerticalScroll = mode != ScrollViewMode.Horizontal && scrollableHeight > 0;
            var canUseHorizontalScroll = mode != ScrollViewMode.Vertical && scrollableWidth > 0;
            // Keep the vertical wheel for a vertically-scrollable ancestor instead of diverting it to horizontal scrolling (StopScrolling opts out).
            var remapVerticalWheelToHorizontal = canUseHorizontalScroll && !canUseVerticalScroll &&
                (nestedInteractionKind == NestedInteractionKind.StopScrolling || !CanAncestorScrollVertically());
            var horizontalScrollDelta = remapVerticalWheelToHorizontal && Mathf.Abs(evt.delta.y) > Mathf.Abs(evt.delta.x) ? evt.delta.y : evt.delta.x;

            if ((canUseHorizontalScroll || canUseVerticalScroll) && !m_MouseWheelScrollSizeIsInline)
            {
                if (m_SingleLineHeightDirtyFlag)
                {
                    ReadSingleLineHeight();
                }
            }

            var mouseScrollFactor = m_MouseWheelScrollSizeIsInline ? mouseWheelScrollSize : m_SingleLineHeight;

            if (canUseVerticalScroll)
            {
                var oldVerticalValue = verticalScroller.value;
                verticalScroller.value += evt.delta.y * (verticalScroller.lowValue < verticalScroller.highValue ? 1f : -1f) * mouseScrollFactor;

                if (nestedInteractionKind == NestedInteractionKind.StopScrolling || !Mathf.Approximately(verticalScroller.value, oldVerticalValue))
                {
                    evt.StopPropagation();
                    updateContentViewTransform = true;
                }
            }

            if (canUseHorizontalScroll)
            {
                var oldHorizontalValue = horizontalScroller.value;
                horizontalScroller.value += horizontalScrollDelta * (horizontalScroller.lowValue < horizontalScroller.highValue ? 1f : -1f) * mouseScrollFactor;

                if (nestedInteractionKind == NestedInteractionKind.StopScrolling || !Mathf.Approximately(horizontalScroller.value, oldHorizontalValue))
                {
                    evt.StopPropagation();
                    updateContentViewTransform = true;
                }
            }

            if (updateContentViewTransform)
            {
                UpdateElasticBehaviour();
                UpdateContentViewTransform();
            }
        }

        bool CanAncestorScrollVertically()
        {
            for (var p = parent; p != null; p = p.parent)
            {
                if (p is ScrollView { mode: not ScrollViewMode.Horizontal, scrollableHeight: > 0 })
                    return true;
            }

            return false;
        }

        void OnNavigationMove(NavigationMoveEvent evt)
        {
            if (evt.isPropagationStopped)
                return;

            Scroller targetScroller;
            bool scrollIncrease;
            switch (evt.direction)
            {
                case NavigationMoveEvent.Direction.Up:
                    if (mode == ScrollViewMode.Horizontal || scrollableHeight <= 0) return;
                    targetScroller = verticalScroller;
                    scrollIncrease = false;
                    break;
                case NavigationMoveEvent.Direction.Down:
                    if (mode == ScrollViewMode.Horizontal || scrollableHeight <= 0) return;
                    targetScroller = verticalScroller;
                    scrollIncrease = true;
                    break;
                case NavigationMoveEvent.Direction.Left:
                    if (mode == ScrollViewMode.Vertical || scrollableWidth <= 0) return;
                    targetScroller = horizontalScroller;
                    scrollIncrease = false;
                    break;
                case NavigationMoveEvent.Direction.Right:
                    if (mode == ScrollViewMode.Vertical || scrollableWidth <= 0) return;
                    targetScroller = horizontalScroller;
                    scrollIncrease = true;
                    break;
                default:
                    return;
            }

            // When not in scrolling mode, allow focus to move to other focusable elements instead of scrolling.
            // This prevents the ScrollView from trapping arrow key navigation.
            //
            // The search scope depends on the event target:
            //   - ScrollView itself: Search the entire panel to find siblings (excluding the ScrollView's own
            //                        children so scrollbars don't interfere).
            //   - Child element:     Search only within the content area (outer elements are reached when the
            //                        unconsumed event bubbles up).
            if (!ClassListContains(scrollingUssClassNameUnique))
            {
                var focused = evt.target as VisualElement;
                var svIsTarget = evt.target == (object)this;
                var searchRoot = svIsTarget ? panel?.visualTree : contentViewport;
                var excludeSubtree = svIsTarget ? this : null;
                if (searchRoot != null && focused != null &&
                    NavigateFocusRing.HasFocusableInDirection(searchRoot, focused, evt.direction, excludeSubtree))
                {
                    return;
                }
            }

            var oldValue = targetScroller.value;
            if (scrollIncrease) targetScroller.ScrollPageDown();
            else targetScroller.ScrollPageUp();

            // Don't consume the event at scroll boundaries — allow focus traversal to move out of the ScrollView.
            if (Mathf.Approximately(targetScroller.value, oldValue))
                return;

            UpdateElasticBehaviour();
            evt.StopPropagation();
            focusController?.IgnoreEvent(evt);
        }

        void OnNavigationSubmit(NavigationSubmitEvent evt)
        {
            if (evt.target != (object)this)
                return;
            EnableInClassList(scrollingUssClassNameUnique, !ClassListContains(scrollingUssClassNameUnique));
            evt.StopPropagation();
            focusController?.IgnoreEvent(evt);
        }

        void OnFocusOut(FocusOutEvent evt)
        {
            if (evt.target != (object)this)
                return;
            RemoveFromClassList(scrollingUssClassNameUnique);
        }

        void OnCustomStyleResolved(CustomStyleResolvedEvent evt)
        {
            MarkSingleLineHeightDirty();
        }

        void MarkSingleLineHeightDirty()
        {
            m_SingleLineHeightDirtyFlag = true;
        }

        void OnRootPointerUp(PointerUpEvent evt)
        {
            m_TouchPointerMoveAllowed = false;
        }

        void ReadSingleLineHeight()
        {
            if (computedStyle.customProperties.TryGetValue(k_SingleLineHeightPropertyName, out var customProp) &&
                customProp.sheet.TryReadDimension(customProp.handle, out var dimension))
            {
                m_SingleLineHeight = dimension.value;
            }
            else
            {
                m_SingleLineHeight = UIElementsUtility.singleLineHeight;
            }

            m_SingleLineHeightDirtyFlag = false;
        }

        void UpdateElasticBehaviour()
        {
            if (touchScrollBehavior == TouchScrollBehavior.Elastic)
            {
                UpdateTouchScrollingBounds();

                ExecuteElasticSpringAnimation();
            }
        }

        internal void SetScrollOffsetWithoutNotify(Vector2 value)
        {
            horizontalScroller.slider.SetValueWithoutNotify(value.x);
            verticalScroller.slider.SetValueWithoutNotify(value.y);
            // Can't directly use the value's x and y as they might be clamped by the slider.
            m_ScrollOffset = new Vector2(horizontalScroller.value, verticalScroller.value);
            SaveViewData();
        }

        internal override void OnViewDataReady()
        {
            base.OnViewDataReady();

            // There is a viewDataKey set in the inspector's scrollview. For PropertyEditor, we disable the scrollbar's
            // persistance by removing the viewDataKey. To comply with this use case, we want to skip the restore as not
            // every inspector will be used as a PropertyEditor.
            if (string.IsNullOrEmpty(verticalScroller.viewDataKey) &&
                string.IsNullOrEmpty(verticalScroller.slider.viewDataKey) &&
                string.IsNullOrEmpty(horizontalScroller.viewDataKey) &&
                string.IsNullOrEmpty(horizontalScroller.slider.viewDataKey))
            {
                return;
            }

            var key = GetFullHierarchicalViewDataKey();
            OverwriteFromViewData(this, key);
            UpdateContentViewTransform();
        }

        private static partial class Callbacks
        {
            // Use with ?. syntax to avoid possible exceptions on events during DetachFromPanel
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static ScrollView GetScrollView(VisualElement child) => child.GetFirstAncestorOfType<ScrollView>();

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<ScrollView> OnScrollWheel =
                EventCallback.Create<WheelEvent, ScrollView>(static (e, self) => self.OnScrollWheel(e),
                    CallbackOptions.IncludeDisabled);

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<ScrollView> OnNavigationMove =
                EventCallback.Create<NavigationMoveEvent, ScrollView>(static (e, self) => self.OnNavigationMove(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<ScrollView> OnNavigationSubmit =
                EventCallback.Create<NavigationSubmitEvent, ScrollView>(static (e, self) => self.OnNavigationSubmit(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<ScrollView> OnFocusOut =
                EventCallback.Create<FocusOutEvent, ScrollView>(static (e, self) => self.OnFocusOut(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<ScrollView> OnCustomStyleResolved =
                EventCallback.Create<CustomStyleResolvedEvent, ScrollView>(static (e, self) =>
                    self.OnCustomStyleResolved(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<VisualElement> OnContentGeometryChanged =
                EventCallback.Create<GeometryChangedEvent, VisualElement>(static (e, content) =>
                    GetScrollView(content)?.OnGeometryChanged(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<VisualElement> OnContentAndVerticalScrollAttach =
                EventCallback.Create<AttachToPanelEvent, VisualElement>(static (e, contentAndVerticalScroll) =>
                    GetScrollView(contentAndVerticalScroll)?.OnAttachToPanel(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<VisualElement> OnContentAndVerticalScrollDetach =
                EventCallback.Create<DetachFromPanelEvent, VisualElement>(static (e, contentAndVerticalScroll) =>
                    GetScrollView(contentAndVerticalScroll)?.OnDetachFromPanel(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<VisualElement> OnContentAndVerticalScrollPointerMove =
                EventCallback.Create<PointerMoveEvent, VisualElement>(static (e, contentAndVerticalScroll) =>
                    GetScrollView(contentAndVerticalScroll)?.OnPointerMove(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<Scroller> OnScrollerGeometryChanged =
                EventCallback.Create<GeometryChangedEvent, Scroller>(static (e, scroller) =>
                    GetScrollView(scroller)?.OnScrollersGeometryChanged(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<VisualElement> OnHorizontalScrollDragElementGeometry =
                EventCallback.Create<GeometryChangedEvent, VisualElement>(static (e, dragElement) =>
                    GetScrollView(dragElement)?.OnHorizontalScrollDragElementChanged(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackDefinition<VisualElement> OnVerticalScrollDragElementGeometry =
                EventCallback.Create<GeometryChangedEvent, VisualElement>(static (e, dragElement) =>
                    GetScrollView(dragElement)?.OnVerticalScrollDragElementChanged(e));

            [NoAutoStaticsCleanup]
            public static readonly EventCallbackGroup<VisualElement> OnContentContainerPointer = new(
                EventCallback.Create<PointerDownEvent, VisualElement>(static (e, contentContainer) =>
                    GetScrollView(contentContainer)?.OnPointerDown(e), CallbackOptions.TrickleDown),
                EventCallback.Create<PointerCancelEvent, VisualElement>(static (e, contentContainer) =>
                    GetScrollView(contentContainer)?.OnPointerCancel(e)),
                EventCallback.Create<PointerUpEvent, VisualElement>(static (e, contentContainer) =>
                    GetScrollView(contentContainer)?.OnPointerUp(e), CallbackOptions.TrickleDown),
                EventCallback.Create<PointerCaptureEvent, VisualElement>(static (e, contentContainer) =>
                    GetScrollView(contentContainer)?.OnPointerCapture(e)),
                EventCallback.Create<PointerCaptureOutEvent, VisualElement>(static (e, contentContainer) =>
                    GetScrollView(contentContainer)?.OnPointerCaptureOut(e)));
        }
    }
}
