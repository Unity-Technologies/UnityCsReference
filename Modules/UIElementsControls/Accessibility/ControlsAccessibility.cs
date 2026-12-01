// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Globalization;
using UnityEngine.Accessibility;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// The accessibility adapters of the built-in controls. Each control registers its own adapter
    /// with <see cref="AccessibilityRoleRegistry"/> from its static constructor, so the linker keeps
    /// only the adapters of controls a player uses.
    /// </summary>
    internal static class ControlsAccessibility
    {
        static bool TryGetRole(AccessibilityRole value, out AccessibilityRole role)
        {
            role = value;
            return true;
        }

        internal class PrefixLabelAdapter : AccessibilityAdapter
        {
            public override string GetCaption(VisualElement element) => ((IPrefixLabel)element).label;

            public override VisualElement GetCaptionElement(VisualElement element) => ((IPrefixLabel)element).labelElement;
        }

        internal class FieldAdapter : PrefixLabelAdapter
        {
            public override bool TryGetCompositeContent(VisualElement element, out VisualElement content)
            {
                content = element.contentContainer;
                return true;
            }
        }

        internal class BoolFieldAdapter : FieldAdapter
        {
            // A toggle's or radio button's optional side text is its text content, like a button's.
            public override string GetSideText(VisualElement element) => ((BaseBoolField)element).text;

            // There is no dedicated checked state; toggles and radio buttons report their checked
            // state as Selected.
            public override AccessibilityState DeriveState(VisualElement element) =>
                ((BaseBoolField)element).value ? AccessibilityState.Selected : AccessibilityState.None;
        }

        internal class ButtonAdapter : AccessibilityAdapter
        {
            public override bool TryGetRole(out AccessibilityRole role) => ControlsAccessibility.TryGetRole(AccessibilityRole.Button, out role);

            public override void WireActions(VisualElement element, AccessibilityNode node)
            {
                var button = (Button)element;
                node.invoked += () => Invoke(button);
            }

            static bool Invoke(Button button)
            {
                if (!AccessibilityTreeGenerator.CanReceiveAction(button))
                    return false;

                // The keyboard-activation path: a submitted button simulates a click, briefly showing
                // the active pseudo-state and firing clicked/clickedWithEventInfo.
                using var evt = NavigationSubmitEvent.GetPooled();
                evt.elementTarget = button;
                button.clickable?.SimulateSingleClick(evt);
                return true;
            }
        }

        internal class LabelAdapter : AccessibilityAdapter
        {
            public override bool TryGetRole(out AccessibilityRole role) => ControlsAccessibility.TryGetRole(AccessibilityRole.StaticText, out role);
        }

        internal class ToggleAdapter : BoolFieldAdapter
        {
            public override bool TryGetRole(out AccessibilityRole role) => ControlsAccessibility.TryGetRole(AccessibilityRole.Toggle, out role);

            public override void WireActions(VisualElement element, AccessibilityNode node)
            {
                var toggle = (Toggle)element;
                node.invoked += () => Invoke(toggle);
            }

            static bool Invoke(Toggle toggle)
            {
                if (!AccessibilityTreeGenerator.CanReceiveAction(toggle))
                    return false;

                toggle.value = !toggle.value;
                return true;
            }
        }

        // RadioButton maps to the Toggle role: no radio role exists yet.
        internal class RadioButtonAdapter : BoolFieldAdapter
        {
            public override bool TryGetRole(out AccessibilityRole role) => ControlsAccessibility.TryGetRole(AccessibilityRole.Toggle, out role);

            public override void WireActions(VisualElement element, AccessibilityNode node)
            {
                var radioButton = (RadioButton)element;
                node.invoked += () => Invoke(radioButton);
            }

            // Selecting is one-way, mirroring RadioButton.ToggleValue: activating an already selected
            // radio button keeps it selected (deselecting would leave its group with no choice), and
            // the action still reports handled — Windows drives it through the UIA Toggle pattern,
            // where a refusal plays an error sound.
            static bool Invoke(RadioButton radioButton)
            {
                if (!AccessibilityTreeGenerator.CanReceiveAction(radioButton))
                    return false;

                if (!radioButton.value)
                    radioButton.value = true;

                return true;
            }
        }

        internal class TextInputFieldAdapter : FieldAdapter
        {
            public override bool TryGetRole(out AccessibilityRole role) => ControlsAccessibility.TryGetRole(AccessibilityRole.TextField, out role);

            // Activation is the editing entry point: focusing starts editing and, on touch, opens
            // the on-screen keyboard — which must only happen on explicit activation, never because
            // the cursor landed. On desktop the cursor already focused the field and re-focusing is
            // a no-op, so uniform wiring costs nothing and keeps the node's invokable capability
            // consistent across platforms.
            public override void WireActions(VisualElement element, AccessibilityNode node)
            {
                node.invoked += () =>
                {
                    if (element.elementPanel == null || !element.canGrabFocus)
                        return false;

                    element.Focus();
                    return true;
                };
            }

            // The value is read off the field's inner text element — the one non-generic surface the
            // whole TextInputBaseField family shares. Its text is the real content even when the
            // field masks it on screen (masking is applied at render time), so it is masked here too:
            // the raw text of a password field never reaches the screen reader. An empty field speaks
            // nothing — its rendered placeholder is a prompt, not a value.
            public override string DeriveValue(VisualElement element)
            {
                var textElement = element.Q<TextElement>(
                    className: TextInputBaseField<int>.TextInputBase.innerTextElementUssClassName);
                var text = textElement?.text;
                if (string.IsNullOrEmpty(text))
                    return null;

                var edition = textElement.edition;
                return edition.isPassword ? new string(edition.maskChar, text.Length) : text;
            }
        }

        internal class SliderAdapter : FieldAdapter
        {
            public override bool TryGetRole(out AccessibilityRole role) => ControlsAccessibility.TryGetRole(AccessibilityRole.Slider, out role);

            public override void WireActions(VisualElement element, AccessibilityNode node)
            {
                switch (element)
                {
                    case BaseSlider<float> slider:
                        node.incremented += () => AdjustValue(slider, +1);
                        node.decremented += () => AdjustValue(slider, -1);
                        break;
                    case BaseSlider<int> slider:
                        node.incremented += () => AdjustValue(slider, +1);
                        node.decremented += () => AdjustValue(slider, -1);
                        break;
                }
            }

            public override string DeriveValue(VisualElement element)
            {
                switch (element)
                {
                    case BaseSlider<float> slider:
                        // Invariant culture is a correctness requirement, not a style choice: the
                        // Windows adapter parses the leading number to expose the UIA RangeValue
                        // pattern, and a locale decimal comma would break it.
                        return slider.value.ToString("0.##", CultureInfo.InvariantCulture);
                    case BaseSlider<int> slider:
                        return slider.value.ToString(CultureInfo.InvariantCulture);
                    default:
                        return null;
                }
            }

            // Screen readers send plain adjust actions carrying no amount of their own (a VoiceOver or
            // TalkBack swipe, Narrator's touch actions); step by a tenth of the range — the common
            // adjustable-control convention — so any slider is crossed in ten actions. The value
            // setter clamps at the ends.
            static void AdjustValue(BaseSlider<float> slider, float direction)
            {
                if (!AccessibilityTreeGenerator.CanReceiveAction(slider))
                    return;

                slider.value += direction * (slider.highValue - slider.lowValue) * 0.1f;
            }

            // Integer sliders step by at least one, so short ranges stay adjustable.
            static void AdjustValue(BaseSlider<int> slider, int direction)
            {
                if (!AccessibilityTreeGenerator.CanReceiveAction(slider))
                    return;

                // An inverted range (highValue below lowValue, a supported slider state) must still
                // step toward highValue on increment like the float sliders do, and flooring a
                // negative step at 1 would flip its direction.
                var range = slider.highValue - slider.lowValue;
                var step = Mathf.Max(1, Mathf.Abs(Mathf.RoundToInt(range * 0.1f)));
                slider.value += direction * (range < 0 ? -step : step);
            }
        }

        internal class PopupFieldAdapter : FieldAdapter
        {
            public override bool TryGetRole(out AccessibilityRole role) => ControlsAccessibility.TryGetRole(AccessibilityRole.Dropdown, out role);

            public override void WireActions(VisualElement element, AccessibilityNode node)
            {
                node.invoked += () => Invoke(element, node);
            }

            // The displayed choice lives on an internal text element (field -> input -> text, beside
            // the arrow). The class-name constant is per-instantiation, but every instantiation wraps
            // the identical string, so any closed type reads the shared value.
            public override string DeriveValue(VisualElement element)
            {
                var text = element.Q<TextElement>(className: BasePopupField<int, int>.textUssClassName)?.text;
                return string.IsNullOrEmpty(text) ? null : text;
            }

            // Activation toggles the choices menu, the platform dropdown convention: opening goes
            // through the same event the keyboard submit path uses, and collapsing closes the open
            // menu the bridge tracked for this field (Expanded is the bridge-set open marker).
            static bool Invoke(VisualElement popupField, AccessibilityNode node)
            {
                if (!AccessibilityTreeGenerator.CanReceiveAction(popupField))
                    return false;

                if ((node.state & AccessibilityState.Expanded) != 0)
                {
                    if (!UITKAccessibilityBridge.TryGetOpenDropdownMenu(popupField, out var openMenu))
                        return false;

                    openMenu.Hide(giveFocusBack: true);
                    return true;
                }

                using var evt = NavigationSubmitEvent.GetPooled();
                evt.elementTarget = popupField;
                popupField.SendEvent(evt);
                return true;
            }
        }

        internal class ScrollViewAdapter : AccessibilityAdapter
        {
            public override bool TryGetRole(out AccessibilityRole role) => ControlsAccessibility.TryGetRole(AccessibilityRole.ScrollView, out role);

            public override bool TryGetContentHost(VisualElement element, out VisualElement content, out VisualElement viewport)
            {
                var scrollView = (ScrollView)element;
                content = scrollView.contentContainer;
                viewport = scrollView.contentViewport;
                return true;
            }

            public override bool ScrollToShow(VisualElement host, VisualElement target)
            {
                var scrollView = (ScrollView)host;
                var offsetBefore = scrollView.scrollOffset;
                scrollView.ScrollTo(target);
                return scrollView.scrollOffset != offsetBefore;
            }

            public override void WireActions(VisualElement element, AccessibilityNode node)
            {
                var scrollView = (ScrollView)element;
                node.scrolled += direction => ScrollTowards(scrollView, node, direction);
            }

            public override AccessibilityPropertyImpact GetPropertyImpact(in BindingId property) =>
                property == ScrollView.scrollOffsetProperty ? AccessibilityPropertyImpact.Value : AccessibilityPropertyImpact.None;

            public override string DeriveValue(VisualElement element) =>
                AccessibilityTreeGenerator.platformUsesScrollViewValue ? DeriveScrollPercentage((ScrollView)element) : null;

            public override bool ValueIsCurrent(string value, VisualElement element)
            {
                var scrollView = (ScrollView)element;
                var span = value.AsSpan();
                switch (scrollView.mode)
                {
                    case ScrollViewMode.Horizontal:
                        return AccessibilityTreeGenerator.PercentageEquals(span, ScrollerPercentage(scrollView.horizontalScroller));

                    case ScrollViewMode.VerticalAndHorizontal:
                    {
                        var separator = span.IndexOf(',');
                        return separator >= 0 &&
                            AccessibilityTreeGenerator.PercentageEquals(span[..separator], ScrollerPercentage(scrollView.verticalScroller)) &&
                            AccessibilityTreeGenerator.PercentageEquals(span[(separator + 1)..].TrimStart(' '), ScrollerPercentage(scrollView.horizontalScroller));
                    }

                    default:
                        return AccessibilityTreeGenerator.PercentageEquals(span, ScrollerPercentage(scrollView.verticalScroller));
                }
            }

            // Scroll actions move one viewport page along the requested direction (the
            // AccessibilityScrollDirection docs define each direction's visible-region movement);
            // Forward/Backward map to the scroll view's primary axis.
            static bool ScrollTowards(ScrollView scrollView, AccessibilityNode scrollViewNode,
                AccessibilityScrollDirection direction)
            {
                if (!AccessibilityTreeGenerator.CanReceiveAction(scrollView))
                    return false;

                if (direction is not (AccessibilityScrollDirection.Up or AccessibilityScrollDirection.Down or
                    AccessibilityScrollDirection.Left or AccessibilityScrollDirection.Right or
                    AccessibilityScrollDirection.Forward or AccessibilityScrollDirection.Backward))
                    return false;

                var horizontal =
                    direction is AccessibilityScrollDirection.Left or AccessibilityScrollDirection.Right ||
                    (direction is AccessibilityScrollDirection.Forward or AccessibilityScrollDirection.Backward &&
                        scrollView.mode == ScrollViewMode.Horizontal);
                var towardStart = direction is AccessibilityScrollDirection.Up or
                    AccessibilityScrollDirection.Left or AccessibilityScrollDirection.Backward;

                var viewport = scrollView.contentViewport.layout;
                var page = (horizontal ? viewport.width : viewport.height) * (towardStart ? -1 : 1);
                var target = scrollView.scrollOffset;
                if (horizontal)
                    target.x += page;
                else
                    target.y += page;

                // The cursor's frame must be captured before scrolling: the refocus target is
                // whatever content arrives at that same position (the iOS convention — the reading
                // position advances by exactly the scrolled page, no matter which element held the
                // cursor). A cursor on the scroll view node itself stays put: the scroll view has
                // not moved.
                Rect? cursorFrame = null;
                var cursorNode = AccessibilityTreeGenerator.screenReaderFocusedNode;
                if (cursorNode != null && cursorNode != scrollViewNode &&
                    cursorNode.frameGetter != null && AccessibilityTreeGenerator.IsNodeWithin(scrollViewNode, cursorNode))
                    cursorFrame = cursorNode.frameGetter();

                // The setter clamps through the scrollers; report whether anything actually moved so
                // the platform can hand the gesture back at the edges.
                var previousOffset = scrollView.scrollOffset;
                scrollView.scrollOffset = target;
                if (scrollView.scrollOffset == previousOffset)
                    return false;

                AccessibilityNode nodeToFocus = null;
                if (cursorNode != scrollViewNode)
                {
                    // The refocus target is whatever arrived at the cursor's pre-scroll position;
                    // falls back to the top of the revealed page (clamped last page, or no cursor in
                    // this content). Element frames already reflect the scroll — worldBound
                    // recomputes on read; only the nodes' cached frames wait for the flush.
                    if (cursorFrame.HasValue)
                        nodeToFocus = AccessibilityTreeGenerator.FirstContentNodeOverlapping(scrollViewNode, cursorFrame.Value);

                    nodeToFocus ??= AccessibilityTreeGenerator.FirstContentNodeOverlapping(scrollViewNode,
                        AccessibilityFrameProjection.GetScreenFrame(scrollView.contentViewport));
                }

                AnnouncePageScrolled(scrollView, nodeToFocus, horizontal);
                return true;
            }

            // The scrolled contract asks for a page-scrolled notification after a successful
            // scroll. Numerals and "%" keep the announcement language-neutral (the engine cannot
            // localize prose like "Page 19 of 27"); Windows ignores the text and only uses the
            // focus node, computed by the caller (see ScrollTowards).
            static void AnnouncePageScrolled(ScrollView scrollView, AccessibilityNode nodeToFocus,
                bool scrolledHorizontally)
            {
                var percentage = ScrollerPercentage(
                    scrolledHorizontally ? scrollView.horizontalScroller : scrollView.verticalScroller);

                AssistiveSupport.notificationDispatcher.SendPageScrolledAnnouncement($"{percentage}%", nodeToFocus);
            }

            // Integer percentages from 0 to 100, and when the scroll view scrolls both ways, both
            // percentages with the vertical one first ("50%, 75%"). The "%" is safe for the one
            // consumer that parses the string: the Windows adapter extracts the numbers with a
            // regex and skips everything between them.
            static string DeriveScrollPercentage(ScrollView scrollView)
            {
                switch (scrollView.mode)
                {
                    case ScrollViewMode.Horizontal:
                        return $"{ScrollerPercentage(scrollView.horizontalScroller)}%";
                    case ScrollViewMode.VerticalAndHorizontal:
                        return $"{ScrollerPercentage(scrollView.verticalScroller)}%, {ScrollerPercentage(scrollView.horizontalScroller)}%";
                    default:
                        return $"{ScrollerPercentage(scrollView.verticalScroller)}%";
                }
            }

            // The scroller range is the scrollable distance; InverseLerp clamps and reads an empty
            // range (content fits) as 0, "not scrolled".
            static int ScrollerPercentage(Scroller scroller) =>
                Mathf.RoundToInt(Mathf.InverseLerp(scroller.lowValue, scroller.highValue, scroller.value) * 100);
        }
    }
}
