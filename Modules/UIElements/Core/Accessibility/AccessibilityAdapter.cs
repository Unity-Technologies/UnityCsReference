// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Accessibility;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// How a bindable property change on a mapped element affects its accessibility node.
    /// </summary>
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal enum AccessibilityPropertyImpact
    {
        None,
        Label,
        StateAndValue,
        Value,
    }

    /// <summary>
    /// The accessibility behavior of an element type: its role, label sources, state, value and
    /// the inbound screen reader actions wired on its nodes.
    /// </summary>
    /// <remarks>
    /// Adapters are registered per type with <see cref="AccessibilityRoleRegistry.Register"/>.
    /// An adapter that reports no role describes a family of unknown elements (fields with a
    /// caption, for example) without turning them into leaves.
    /// </remarks>
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal abstract class AccessibilityAdapter
    {
        public virtual bool TryGetRole(out AccessibilityRole role)
        {
            role = AccessibilityRole.None;
            return false;
        }

        // Label sources, read before and after the TextElement text respectively.
        public virtual string GetCaption(VisualElement element) => null;
        public virtual string GetSideText(VisualElement element) => null;

        // The element already spoken as this element's caption, never a node of its own.
        public virtual VisualElement GetCaptionElement(VisualElement element) => null;

        // A composite element whose internals between itself and its content are chrome.
        public virtual bool TryGetCompositeContent(VisualElement element, out VisualElement content)
        {
            content = null;
            return false;
        }

        public virtual AccessibilityState DeriveState(VisualElement element) => AccessibilityState.None;

        public virtual string DeriveValue(VisualElement element) => null;

        // Allocation-free check that the value string is still current, for per-frame paths.
        public virtual bool ValueIsCurrent(string value, VisualElement element) => false;

        public virtual void WireActions(VisualElement element, AccessibilityNode node)
        {
        }

        public virtual bool TryGetContentHost(VisualElement element, out VisualElement content, out VisualElement viewport)
        {
            content = null;
            viewport = null;
            return false;
        }

        // Scrolls the host so that target, which its content contains, is in view; returns whether it moved.
        public virtual bool ScrollToShow(VisualElement host, VisualElement target) => false;

        public virtual AccessibilityPropertyImpact GetPropertyImpact(in BindingId property) => AccessibilityPropertyImpact.None;
    }
}
