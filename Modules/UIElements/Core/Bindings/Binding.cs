// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Properties;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Option to tell a binding when to update.
    /// </summary>
    public enum BindingUpdateTrigger
    {
        /// <summary>
        /// Only when <see cref="Binding.MarkDirty"/> has been called.
        /// </summary>
        WhenDirty,
        /// <summary>
        /// Only when a change is detected in the source or <see cref="Binding.MarkDirty"/> has been called.
        /// </summary>
        OnSourceChanged,
        /// <summary>
        /// On every update, regardless of data source changes.
        /// </summary>
        EveryUpdate,
    }

    /// <summary>
    /// Conditions on the target element in which a binding skips its updates.
    /// </summary>
    /// <remarks>
    /// A binding that skips an update for an element updates it in the first update in which none of its conditions
    /// apply, even if its data source didn't change since. The conditions are evaluated once per element, before any of
    /// its bindings are updated, using the layout of the previous frame. As a result, changes of display apply with a
    /// one-frame delay: an element that becomes displayed shows the values of its last update for one frame, and an
    /// element that stops being displayed is updated one more time. An element that gets a new data source or data source
    /// path, for example because it was just added to a panel or because it's a pooled row that a ListView shows for
    /// another item, updates in the same frame, unless it or one of its ancestors isn't displayed.
    /// </remarks>
    [System.Flags]
    public enum BindingUpdateSkipConditions
    {
        /// <summary>
        /// The binding updates regardless of the state of its element.
        /// </summary>
        None = 0,
        /// <summary>
        /// The binding skips its updates when its element isn't displayed, because <see cref="IStyle.display"/> is
        /// <see cref="DisplayStyle.None"/> on the element or on an ancestor, or when its element is hidden, because
        /// its resolved <see cref="IStyle.visibility"/> is <see cref="Visibility.Hidden"/>.
        /// </summary>
        NonVisible = 1 << 0,
    }

    /// <summary>
    /// Base class for defining a binding.
    /// </summary>
    [UxmlObject]
    [System.Serializable]
    public abstract partial class Binding
    {
        /// <summary>
        /// Sets the log level for all binding failures.
        /// </summary>
        /// <remarks>This can be overriden per panel using <see cref="SetPanelLogLevel"/>.</remarks>
        /// <param name="logLevel">The log level.</param>
        public static void SetGlobalLogLevel(BindingLogLevel logLevel)
        {
            DataBindingManager.globalLogLevel = logLevel;
        }

        /// <summary>
        /// Gets the global log level for all binding failures.
        /// </summary>
        /// <returns>The global log level.</returns>
        public static BindingLogLevel GetGlobalLogLevel()
        {
            return DataBindingManager.globalLogLevel;
        }

        /// <summary>
        /// Sets the log level for binding failures on a panel.
        /// </summary>
        /// <param name="panel">The panel to apply to.</param>
        /// <param name="logLevel">The log level.</param>
        public static void SetPanelLogLevel(IPanel panel, BindingLogLevel logLevel)
        {
            if (panel is BaseVisualElementPanel elementPanel)
            {
                elementPanel.dataBindingManager.logLevel = logLevel;
            }
        }

        /// <summary>
        /// Gets the log level for binding failures on a panel.
        /// </summary>
        /// <returns>The global log level.</returns>
        public static BindingLogLevel GetPanelLogLevel(IPanel panel)
        {
            if (panel is BaseVisualElementPanel elementPanel)
            {
                return elementPanel.dataBindingManager.logLevel;
            }

            return BindingLogLevel.None;
        }

        /// <summary>
        /// Resets the log level for binding failures on a panel to use the global setting.
        /// </summary>
        /// <remarks>You can use <see cref="SetGlobalLogLevel"/> to reset the global log level.</remarks>
        /// <param name="panel">The panel to reset the global log level.</param>
        public static void ResetPanelLogLevel(IPanel panel)
        {
            if (panel is BaseVisualElementPanel elementPanel)
            {
                elementPanel.dataBindingManager.ResetLogLevel();
            }
        }

        private bool m_Dirty;
        private BindingUpdateTrigger m_UpdateTrigger;
        private BindingUpdateSkipConditions m_SkipUpdateWhen;

        [UxmlAttribute, HideInInspector, UxmlInternalField]
        internal string property
        {
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            get;
            set;
        }

        /// <summary>
        /// When set to <see langword="true"/>, the binding instance updates during the next update cycle.
        /// When set to <see langword="false"/>, the binding instance updates only if a change is detected.
        /// </summary>
        /// <remarks>
        /// A binding that skips its updates while its element isn't visible stays dirty while it skips them. The skipped
        /// update happens in the first update after the element becomes visible, even if another element that uses the
        /// same binding already cleared the dirty state. See <see cref="skipUpdateWhen"/>.
        /// </remarks>
        public bool isDirty => m_Dirty;

        internal const string k_UpdateTriggerTooltip = "This informs the binding system of whether the binding object " +
    "should be updated on every frame, when a change occurs in the source or on every frame if change detection " +
    "is impossible, and when explicitly marked as dirty.";

        /// <summary>
        /// When set to <see cref="BindingUpdateTrigger.EveryUpdate"/>, the binding instance updates in every update, regardless of the
        /// data source version.
        /// </summary>
        [CreateProperty]
        [UxmlAttribute, HideInInspector]
        [Tooltip(k_UpdateTriggerTooltip)]
        public BindingUpdateTrigger updateTrigger
        {
            get => m_UpdateTrigger;
            set => m_UpdateTrigger = value;
        }

        internal const string k_SkipUpdateWhenTooltip = "Determines whether the binding skips updates while its element is not visible.";

        /// <summary>
        /// The conditions on the target element in which the binding skips its updates from the data source to the UI.
        /// </summary>
        /// <remarks>
        /// Skipping the updates of elements that can't be seen, such as the content of an inactive tab, reduces the
        /// cost of the bindings of complex UI. A skipped update happens in the first update after the element becomes
        /// visible, even if the data source didn't change since. Updates from the UI to the data source aren't skipped.
        /// The default value is <see cref="BindingUpdateSkipConditions.None"/>.
        ///
        /// An element with a resolved <see cref="IStyle.visibility"/> of <see cref="Visibility.Hidden"/> keeps its space
        /// in the layout. The layout uses the values of its last update, for example the size of its last text, until
        /// it's visible again.
        ///
        /// A binding that skips its updates can't make its own element visible again. For example, a binding on
        /// <see cref="IStyle.display"/> with <see cref="BindingUpdateSkipConditions.NonVisible"/> stops updating when it
        /// hides its element. Use this only when something else shows the element again, such as the code that opens a
        /// popup. In that case, update the data source before you show the element, because the skipped update
        /// happens after the element is shown and can hide it again.
        /// </remarks>
        [CreateProperty]
        [UxmlAttribute, BindingUpdateSkipConditionsDrawer, HideInInspector]
        [Tooltip(k_SkipUpdateWhenTooltip)]
        public BindingUpdateSkipConditions skipUpdateWhen
        {
            get => m_SkipUpdateWhen;
            set => m_SkipUpdateWhen = value;
        }

        internal Binding()
        {
            m_Dirty = true;
        }

        /// <summary>
        /// Notifies the binding system to process this binding.
        /// </summary>
        /// <remarks>
        /// If the binding skips its updates while its element isn't visible, it's processed in the first update after
        /// the element becomes visible. See <see cref="skipUpdateWhen"/>.
        /// </remarks>
        public void MarkDirty()
        {
            m_Dirty = true;
        }

        internal void ClearDirty()
        {
            m_Dirty = false;
        }

        // Stamps of the last binding update in which this binding was seen dirty, and in which it updated the UI.
        internal int dirtyUpdateStamp { get; set; }
        internal int uiUpdateStamp { get; set; }

        /// <summary>
        /// Called when the binding becomes active for a specific <see cref="VisualElement"/>.
        /// </summary>
        /// <param name="context">Context object.</param>
        protected internal virtual void OnActivated(in BindingActivationContext context)
        {
        }

        /// <summary>
        /// Called when the binding is no longer active for a specific <see cref="VisualElement"/>.
        /// </summary>
        /// <param name="context">Context object.</param>
        protected internal virtual void OnDeactivated(in BindingActivationContext context)
        {
        }

        /// <summary>
        /// Called when the resolved data source of a binding changes.
        /// </summary>
        /// <param name="context">Context object.</param>
        protected internal virtual void OnDataSourceChanged(in DataSourceContextChanged context)
        {
        }
    }
}
