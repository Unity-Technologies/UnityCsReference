// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Accessibility;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Generates <see cref="AccessibilityNode"/>s from a visual tree, and wires the inbound screen
    /// reader interactions on the nodes it creates.
    /// </summary>
    /// <remarks>
    /// The transform is pure — no bridge lifecycle, unit-testable without a screen reader — and
    /// follows these rules:
    ///
    /// - Registered types (<see cref="AccessibilityRoleRegistry"/>) become leaves with their
    ///   registered role; their internals are never traversed. Content hosts are the exception
    ///   (<see cref="TryGetContentHost"/>).
    /// - Open dropdown menus' items, identified by class, read as selectable options.
    /// - Unknown types are never announced as interactive: a labeled leaf becomes a
    ///   <see cref="AccessibilityRole.None"/> node, a labeled branch a
    ///   <see cref="AccessibilityRole.Container"/>, anything else flattens away.
    /// - Undisplayed and invisible subtrees are omitted, as are gated-off nested components and
    ///   a field's caption element (already spoken as the field's label).
    ///
    /// Reading order is depth-first tree order. The inbound half — activation, slider
    /// adjustment, page scrolling, keyboard focus following the cursor — runs through handlers
    /// wired at node creation.
    /// </remarks>
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal static partial class AccessibilityTreeGenerator
    {
        // Names carrying this prefix are internal implementation ids (unity-content-viewport,
        // unity-checkmark, ...), not author-provided labels.
        const string k_InternalNamePrefix = "unity-";

        /// <summary>
        /// Generates root-level nodes for the element and its subtree into the hierarchy,
        /// recording each element-to-node association in <paramref name="nodeMap"/>.
        /// </summary>
        public static void GenerateSubtree(VisualElement element, AccessibilityHierarchy hierarchy,
            AccessibilityNodeMap nodeMap)
        {
            var cursor = hierarchy.rootNodes.Count;
            GenerateSubtree(element, hierarchy, null, nodeMap, ref cursor, null, null);
        }

        /// <summary>
        /// Diffing variant that regenerates a scope in place: walked elements are positioned as
        /// children of <paramref name="parentNode"/> from <paramref name="cursor"/> on. An
        /// element still mapped to a live same-role node <b>from this scope's previous
        /// generation</b> (<paramref name="previousNodes"/>) keeps that node, so its identity
        /// and any screen reader focus survive. An element that moved in from another scope
        /// gets a fresh node — reuse never crosses scopes, which keeps every other scope's
        /// segment positions and sweeps valid without shared state. Placed nodes are recorded
        /// in <paramref name="visited"/> so the caller can sweep the stale remainder.
        /// </summary>
        internal static void GenerateSubtree(VisualElement element, AccessibilityHierarchy hierarchy,
            AccessibilityNode parentNode, AccessibilityNodeMap nodeMap, ref int cursor,
            HashSet<AccessibilityNode> previousNodes, HashSet<AccessibilityNode> visited)
        {
            // Starts the walk from the clip state above the root, derived once for the whole
            // subtree (see AccessibilityFrameProjection.ClipState).
            GenerateSubtree(element, hierarchy, parentNode, nodeMap, ref cursor, previousNodes, visited,
                AccessibilityFrameProjection.GetClipStateAbove(element));
        }

        // The state-accepting form, for callers that generate several sibling subtrees under one
        // context and can derive the shared inherited state once (see RegenerateChildren).
        internal static void GenerateSubtree(VisualElement element, AccessibilityHierarchy hierarchy,
            AccessibilityNode parentNode, AccessibilityNodeMap nodeMap, ref int cursor,
            HashSet<AccessibilityNode> previousNodes, HashSet<AccessibilityNode> visited,
            AccessibilityFrameProjection.ClipState inheritedClipState)
        {
            if (IsOmittedSubtree(element))
                return;

            if (AccessibilityRoleRegistry.TryGetRole(element, out var role))
            {
                // Known controls are accessibility leaves; never descend into their internals.
                var node = PlaceNode(element, role, DeriveLabel(element), hierarchy, parentNode,
                    nodeMap, ref cursor, previousNodes, visited, inheritedClipState);

                // Except a content host, whose content children are placed under its node —
                // see TryGetContentHost.
                if (TryGetContentHost(element, out var content, out var viewport))
                {
                    var contentState = AccessibilityFrameProjection.Descend(
                        AccessibilityFrameProjection.DescendToHostedContent(inheritedClipState, element, viewport),
                        content);
                    var contentCursor = 0;
                    for (var i = 0; i < content.hierarchy.childCount; i++)
                    {
                        GenerateSubtree(content.hierarchy[i], hierarchy, node, nodeMap,
                            ref contentCursor, previousNodes, visited, contentState);
                    }
                }

                return;
            }

            // Dropdown menu items are plain elements identified by their class (they have no type
            // of their own), and their label elements ignore picking, so the generic rules would
            // omit them entirely. They present as selectable options: they borrow the Toggle role
            // (no closer role exists), the checked pseudo-state marks the current choice as
            // Selected, and activation picks the item and closes the menu.
            if (IsDropdownMenuItem(element))
            {
                PlaceNode(element, AccessibilityRole.Toggle, DeriveDropdownItemLabel(element),
                    hierarchy, parentNode, nodeMap, ref cursor, previousNodes, visited, inheritedClipState);
                return;
            }

            if (element.hierarchy.childCount == 0)
            {
                var label = DeriveLabel(element);
                if (label != null && element.pickingMode != PickingMode.Ignore)
                    PlaceNode(element, AccessibilityRole.None, label, hierarchy, parentNode, nodeMap,
                        ref cursor, previousNodes, visited, inheritedClipState);
                return;
            }

            var branchLabel = element.pickingMode != PickingMode.Ignore ? DeriveLabel(element) : null;
            var childState = AccessibilityFrameProjection.Descend(inheritedClipState, element);

            if (branchLabel != null)
            {
                // A labeled branch gets a Container node; its children are positioned inside it
                // with their own cursor. Children are indexed rather than enumerated: the walk
                // runs per structural change, and Children() boxes the list enumerator.
                var containerNode = PlaceNode(element, AccessibilityRole.Container, branchLabel, hierarchy,
                    parentNode, nodeMap, ref cursor, previousNodes, visited, inheritedClipState);
                var containerCursor = 0;
                for (var i = 0; i < element.hierarchy.childCount; i++)
                {
                    GenerateSubtree(element.hierarchy[i], hierarchy, containerNode, nodeMap,
                        ref containerCursor, previousNodes, visited, childState);
                }

                return;
            }

            // An unlabeled branch is flattened: its children attach to its own parent, continuing
            // at the same position.
            for (var i = 0; i < element.hierarchy.childCount; i++)
            {
                GenerateSubtree(element.hierarchy[i], hierarchy, parentNode, nodeMap, ref cursor,
                    previousNodes, visited, childState);
            }
        }

        /// <summary>
        /// Derives the element's accessible label: prefix-label caption first, then text content,
        /// then the element name as a last resort. UI text is used verbatim; a name is an
        /// identifier, so it is humanized (see <see cref="HumanizeName"/>) before being spoken.
        /// Names inside a composite field's internals never count (see
        /// <see cref="IsInsideCompositeFieldInternals"/>). Returns null for unlabeled elements.
        /// </summary>
        internal static string DeriveLabel(VisualElement element)
        {
            var source = GetLabelSource(element, out var isName);
            return isName ? HumanizeName(source) : source;
        }

        /// <summary>
        /// Whether <see cref="DeriveLabel"/> returns a label, answered without building it: the
        /// inclusion and scope rechecks ask on every style and structural change and only need
        /// the answer, while humanizing a name allocates.
        /// </summary>
        internal static bool HasLabel(VisualElement element)
        {
            var source = GetLabelSource(element, out var isName);
            return isName ? HasWordCharacter(source) : source != null;
        }

        // The text a label comes from, and whether it is an element name still to be humanized.
        static string GetLabelSource(VisualElement element, out bool isName)
        {
            isName = false;

            AccessibilityRoleRegistry.TryGetAdapter(element, out var adapter);

            var caption = adapter?.GetCaption(element);
            if (!string.IsNullOrEmpty(caption))
                return caption;

            if (element is TextElement textElement && !string.IsNullOrEmpty(textElement.text))
                return textElement.text;

            var sideText = adapter?.GetSideText(element);
            if (!string.IsNullOrEmpty(sideText))
                return sideText;

            // Template names ("<document>-container", instanced templates) and internal
            // implementation ids are element identifiers, not labels.
            if (element is TemplateContainer)
                return null;

            var name = element.name;
            if (!string.IsNullOrEmpty(name) && !name.StartsWith(k_InternalNamePrefix, System.StringComparison.Ordinal) &&
                !IsInsideCompositeFieldInternals(element))
            {
                isName = true;
                return name;
            }

            return null;
        }

        // Composite fields name their internal wrappers without the "unity-" convention
        // (RadioButtonGroup's "choicesContentContainer", "contentContainer"), so the
        // name-as-label last resort would promote pure chrome to labeled nodes. Between an
        // unknown field and its content container, names are implementation ids, never labels;
        // inside the content container (and inside registered controls, which host author
        // content), author naming resumes.
        static bool IsInsideCompositeFieldInternals(VisualElement element)
        {
            for (var ancestor = element.hierarchy.parent; ancestor != null; ancestor = ancestor.hierarchy.parent)
            {
                if (!AccessibilityRoleRegistry.TryGetAdapter(ancestor, out var adapter))
                    continue;

                if (adapter.TryGetRole(out _))
                    return false;

                if (adapter.TryGetCompositeContent(ancestor, out var content))
                {
                    if (content == ancestor)
                        return false;

                    return content == element || !content.Contains(element);
                }
            }

            return false;
        }

        /// <summary>
        /// Converts an element name — an identifier such as "pause-button", "main_menu" or
        /// "mainMenu" — into a human-readable label ("Pause button", "Main menu"): separator
        /// characters and camel-case boundaries become spaces, the result is sentence-cased, and
        /// all-caps words are preserved as acronyms ("HUD-panel" -> "HUD panel"). Returns null
        /// when nothing readable remains.
        /// </summary>
        internal static string HumanizeName(string name)
        {
            var words = new List<string>();
            var word = new StringBuilder();

            void FlushWord()
            {
                if (word.Length > 0)
                {
                    words.Add(word.ToString());
                    word.Clear();
                }
            }

            for (var i = 0; i < name.Length; i++)
            {
                var c = name[i];

                if (IsWordSeparator(c))
                {
                    FlushWord();
                    continue;
                }

                if (char.IsUpper(c) && word.Length > 0)
                {
                    var previous = word[word.Length - 1];

                    // A new word starts where lowercase or a digit meets uppercase ("mainMenu"),
                    // and at the last capital of an all-caps sequence followed by lowercase
                    // ("HUDPanel" -> "HUD" + "Panel").
                    if (char.IsLower(previous) || char.IsDigit(previous) ||
                        (char.IsUpper(previous) && i + 1 < name.Length && char.IsLower(name[i + 1])))
                        FlushWord();
                }

                word.Append(c);
            }

            FlushWord();

            if (words.Count == 0)
                return null;

            var label = new StringBuilder(name.Length + words.Count);
            for (var i = 0; i < words.Count; i++)
            {
                if (i > 0)
                    label.Append(' ');

                var current = words[i];
                if (IsAcronym(current))
                    label.Append(current);
                else if (i == 0)
                    label.Append(char.ToUpperInvariant(current[0])).Append(current.Substring(1).ToLowerInvariant());
                else
                    label.Append(current.ToLowerInvariant());
            }

            return label.ToString();
        }

        // HumanizeName's word boundaries; a name made only of these has no readable label.
        static bool IsWordSeparator(char c) => c is '-' or '_' or '.' || char.IsWhiteSpace(c);

        static bool HasWordCharacter(string name)
        {
            foreach (var c in name)
            {
                if (!IsWordSeparator(c))
                    return true;
            }

            return false;
        }

        static bool IsAcronym(string word)
        {
            if (word.Length < 2)
                return false;

            var hasUpper = false;
            foreach (var c in word)
            {
                if (char.IsLower(c))
                    return false;
                if (char.IsUpper(c))
                    hasUpper = true;
            }

            return hasUpper;
        }

        /// <summary>
        /// Whether the element would produce a node of its own under the current transform rules —
        /// the inclusion half of the keep/flatten/omit decision, used by the live-sync flush to
        /// detect elements whose representation flipped (for example a visibility change).
        /// Ancestor-driven omission is not considered; a flip reported for an element under an
        /// omitted ancestor resolves to no regeneration context and is dropped.
        /// </summary>
        internal static bool WouldGenerateNode(VisualElement element)
        {
            if (IsOmittedSubtree(element))
                return false;

            if (AccessibilityRoleRegistry.TryGetRole(element, out _))
                return true;

            if (element.pickingMode == PickingMode.Ignore)
                return false;

            // Unknown leaves and branches alike only get a node when a label is derivable.
            return HasLabel(element);
        }

        /// <summary>
        /// Whether the element still resolves to a <see cref="AccessibilityRole.Container"/> node —
        /// the generation walk's labeled-branch case. A structural change under an element whose
        /// own answer here is unchanged cannot alter its node, which is what lets the change
        /// regenerate that element's children instead of its parent's context.
        /// </summary>
        internal static bool WouldGenerateContainerNode(VisualElement element)
        {
            return !IsOmittedSubtree(element) &&
                !AccessibilityRoleRegistry.TryGetRole(element, out _) &&
                !IsDropdownMenuItem(element) &&
                element.hierarchy.childCount > 0 &&
                element.pickingMode != PickingMode.Ignore &&
                HasLabel(element);
        }

        /// <summary>
        /// The registered controls that host represented user content instead of being pure
        /// accessibility leaves: their content children are generated under their node while
        /// their internal chrome stays unrepresented, structural changes in the content
        /// regenerate under their node, and the frame walk descends through them. Their adapter
        /// answers <see cref="AccessibilityAdapter.TryGetContentHost"/>.
        /// </summary>
        internal static bool TryGetContentHost(VisualElement element, out VisualElement content)
        {
            return TryGetContentHost(element, out content, out _);
        }

        // The three-way form also yields the host's viewport — the boundary at which the
        // enclosing scroll segment closes and the content's begins (see
        // AccessibilityFrameProjection.DescendToHostedContent) — so callers never reach for the
        // concrete host type.
        internal static bool TryGetContentHost(VisualElement element, out VisualElement content,
            out VisualElement viewport)
        {
            if (AccessibilityRoleRegistry.TryGetAdapter(element, out var adapter))
                return adapter.TryGetContentHost(element, out content, out viewport);

            content = null;
            viewport = null;
            return false;
        }

        internal static bool IsOmittedSubtree(VisualElement element)
        {
            if (element.resolvedStyle.display == DisplayStyle.None || !element.visible)
                return true;

            // A field's caption element is already spoken as its parent's label (DeriveLabel
            // reads the caption first), never as a node of its own. Registered controls are
            // leaves, so this only matters for unknown captioned branches — a composite field
            // would otherwise announce its caption twice, as the group label and again as a
            // static-text child.
            if (element.hierarchy.parent is { } parent &&
                AccessibilityRoleRegistry.TryGetAdapter(parent, out var parentAdapter) &&
                parentAdapter.GetCaptionElement(parent) == element)
                return true;

            // A nested panel component (child UIDocument) that opted out of accessibility is never
            // walked; this composes with the top-level gate the bridge evaluates at registration.
            if (element is IPanelComponentRootElement rootElement &&
                rootElement.panelComponent is { } component && !component.GetAccessibilityEnabled())
                return true;

            return false;
        }

        // Reuses the element's existing node when it belongs to the scope being regenerated
        // (previousNodes), is still live and has the same role; otherwise, creates a fresh one at
        // the cursor. Reuse is confined to the scope on purpose: pulling a node in from another
        // scope would shift that scope's positions under its own walk (see the GenerateSubtree
        // remarks). A reused node is only moved when it is not already in position — during a
        // sequential walk, every earlier position is already filled, so a surviving sibling that
        // kept its place costs one list peek and no native call.
        static AccessibilityNode PlaceNode(VisualElement element, AccessibilityRole role, string label,
            AccessibilityHierarchy hierarchy, AccessibilityNode parentNode,
            AccessibilityNodeMap nodeMap, ref int cursor, HashSet<AccessibilityNode> previousNodes,
            HashSet<AccessibilityNode> visited, AccessibilityFrameProjection.ClipState inheritedClipState)
        {
            AccessibilityNode node = null;

            if (visited != null && previousNodes != null &&
                nodeMap.TryGetNode(element, out var existing) &&
                previousNodes.Contains(existing) &&
                existing.role == role && hierarchy.ContainsNode(existing))
                node = existing;

            if (node != null)
            {
                var siblings = parentNode?.children ?? hierarchy.rootNodes;
                if (node.parent != parentNode || cursor >= siblings.Count || siblings[cursor] != node)
                    hierarchy.MoveNode(node, parentNode, cursor);

                // Refresh the derived data that may have changed since the node was generated;
                // the frame getter and inbound action handlers already capture this element.
                node.label = label;

                node.state = DeriveState(element, node.state);

                node.value = DeriveValue(element);
                node.isActive = !AccessibilityFrameProjection.IsFullyOutOfView(inheritedClipState, element.worldBound);
            }
            else
            {
                node = CreateNode(element, role, label, hierarchy, parentNode, cursor, nodeMap, inheritedClipState);
            }

            cursor++;
            visited?.Add(node);
            return node;
        }

        // Creation lives in its own method because the frame getter's closure makes the compiler
        // allocate the capture environment on every call of the method containing the lambda,
        // even when the creating branch is not taken — inlined into PlaceNode it costs one
        // allocation per REUSED node per regeneration walk.
        static AccessibilityNode CreateNode(VisualElement element, AccessibilityRole role, string label,
            AccessibilityHierarchy hierarchy, AccessibilityNode parentNode, int cursor,
            AccessibilityNodeMap nodeMap, AccessibilityFrameProjection.ClipState inheritedClipState)
        {
            var node = hierarchy.InsertNode(cursor, label, parentNode);
            node.role = role;
            node.state = DeriveState(element);
            node.value = DeriveValue(element);

            // Out-of-view content gets a node too (scroll views generate all their content;
            // parked panels stay in the tree) but may start hidden: isActive mirrors
            // IsFullyOutOfView — hidden only when no gesture can reveal the element, so scroll
            // content beyond the viewport stays active while content beyond the panel or a static
            // clip does not. The bridge keeps this current on geometry changes and combines it
            // with panel-cover hiding.
            node.isActive = !AccessibilityFrameProjection.IsFullyOutOfView(inheritedClipState, element.worldBound);
            node.frameGetter = () => AccessibilityFrameProjection.GetScreenFrame(element);
            node.focusChanged += GetFocusChangedHandler(nodeMap);

            WireActions(element, node);

            nodeMap.Set(element, node);
            return node;
        }

        // The focus event carries the node it fired for, so the element resolves through the map the
        // node was created in and one handler serves every node in that map. This getter must stay
        // lambda-free: a method that closes over an argument allocates the capture environment on
        // every call, which would cost one allocation per created node — the very cost the shared
        // handler exists to remove — so the closure lives in the rarely-taken method below.
        static Action<AccessibilityNode, bool> GetFocusChangedHandler(AccessibilityNodeMap nodeMap)
        {
            return nodeMap.focusChangedHandler ?? CreateFocusChangedHandler(nodeMap);
        }

        static Action<AccessibilityNode, bool> CreateFocusChangedHandler(AccessibilityNodeMap nodeMap)
        {
            return nodeMap.focusChangedHandler = (node, focused) =>
            {
                if (nodeMap.TryGetElement(node, out var element))
                    OnScreenReaderFocusChanged(element, node, focused);
            };
        }

        // Inbound screen reader actions are wired when the node is created, before the hierarchy
        // can be activated: platforms that push node capabilities once at native-node creation
        // (Android) must already see the handlers by then.
        static void WireActions(VisualElement element, AccessibilityNode node)
        {
            if (IsDropdownMenuItem(element))
            {
                node.invoked += () => InvokeDropdownMenuItem(element);
                return;
            }

            if (AccessibilityRoleRegistry.TryGetAdapter(element, out var adapter))
                adapter.WireActions(element, node);
        }

        // Shared guard for every inbound screen reader action: a detached or disabled control
        // takes none.
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static bool CanReceiveAction(VisualElement element) =>
            element.enabledInHierarchy && element.elementPanel != null;

        // A menu item's owning menu holds the activation (the rows carry no callbacks); the menu
        // marks its content container with itself as userData while open, which doubles as the
        // liveness check.
        static bool InvokeDropdownMenuItem(VisualElement itemElement)
        {
            if (!CanReceiveAction(itemElement))
                return false;

            return FindOwningDropdownMenu(itemElement)?.InvokeItem(itemElement) ?? false;
        }

        static IAccessibleDropdownMenu FindOwningDropdownMenu(VisualElement itemElement)
        {
            for (var current = itemElement.hierarchy.parent; current != null; current = current.hierarchy.parent)
            {
                if (current.userData is IAccessibleDropdownMenu owner)
                    return owner;
            }

            return null;
        }

        /// <summary>
        /// Whether focusing a text field opens the on-screen keyboard on this platform — the text
        /// editing stack's own answer (<see cref="TextEditingUtilities.TouchScreenKeyboardCanBeUsed"/>),
        /// so the two can never drift. Settable so tests can exercise both behaviors on any host.
        /// </summary>
        [AutoStaticsCleanupOnCodeReload] // Auto re-captures the initializer: the platform default is re-derived on reload.
        internal static bool focusOpensOnScreenKeyboard { get; set; } = TextEditingUtilities.TouchScreenKeyboardCanBeUsed();

        // The node currently holding the screen reader cursor, tracked from the focusChanged
        // events every generated node subscribes to. Feeds the page-scroll refocus (see
        // ScrollTowards). A node from a discarded generation self-heals: it can never sit under
        // a current scroll view node, so the refocus falls back.
        [AutoStaticsCleanupOnCodeReload]
        static AccessibilityNode s_ScreenReaderFocusedNode;

        internal static AccessibilityNode screenReaderFocusedNode
        {
            [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
            get => s_ScreenReaderFocusedNode;
        }

        // The element behind the focused node. Nodes do not survive a rebuild — every one is
        // replaced — so anything that must outlive one (returning the cursor where it was)
        // remembers the element and resolves the node again afterwards.
        [AutoStaticsCleanupOnCodeReload]
        static VisualElement s_ScreenReaderFocusedElement;

        internal static VisualElement screenReaderFocusedElement => s_ScreenReaderFocusedElement;

        /// <summary>
        /// Forgets the tracked cursor position. The cursor belongs to a running screen reader: no
        /// focus-loss event arrives for the node that held it when the screen reader stops, so
        /// without this, a node from the previous session would answer for the cursor's position.
        /// </summary>
        internal static void ClearScreenReaderFocusedNode()
        {
            s_ScreenReaderFocusedNode = null;
            s_ScreenReaderFocusedElement = null;
        }

        /// <summary>
        /// Re-points the tracked cursor at the element's current node after a rebuild replaced
        /// every node; null means the element is no longer represented and the position is
        /// forgotten. Without this, everything keyed on the tracked node (page-scroll refocus,
        /// arrival re-anchor) silently degrades after every rebuild.
        /// </summary>
        internal static void RetrackScreenReaderFocusedNode(AccessibilityNode node)
        {
            if (s_ScreenReaderFocusedElement == null)
                return;

            if (node == null)
            {
                ClearScreenReaderFocusedNode();
                return;
            }

            s_ScreenReaderFocusedNode = node;
        }

        // The screen reader cursor moved onto (or off) the element's node. On arrival, the
        // element is scrolled into view (the cursor's highlight must never sit on invisible
        // content) and keyboard focus follows onto focusable controls, so the control under the
        // cursor can take input right away. Cursor loss leaves UI focus alone — the native
        // desktop screen reader behavior; the next focusable arrival grabs it anyway.
        static void OnScreenReaderFocusChanged(VisualElement element, AccessibilityNode node, bool focused)
        {
            // A loss only clears the tracked cursor while no other node has taken it since —
            // the gain/loss event order is not guaranteed across platforms.
            if (focused)
            {
                s_ScreenReaderFocusedNode = node;
                s_ScreenReaderFocusedElement = element;
            }
            else
            {
                if (s_ScreenReaderFocusedNode == node)
                {
                    s_ScreenReaderFocusedNode = null;
                    s_ScreenReaderFocusedElement = null;
                }

                // The pending re-anchor self-guards by node identity, so the cancel must NOT be
                // gated on the tracked cursor still pointing here: the gain for the next node
                // can arrive before this loss, and a stale re-anchor left pending would yank
                // the cursor backward once it fired.
                UITKAccessibilityBridge.OnCursorArrivalScrollCanceled(node);
            }

            if (!focused || element.elementPanel == null)
                return;

            // An arrival that scrolls needs two follow-ups: the corrected frame is pushed right
            // here (the post-scroll worldBound is already readable) for every later reader, and
            // the bridge re-anchors the visual cursor once the frames settle — the platform
            // sampled the old geometry before delivering the focus change.
            if (ScrollAncestorsToShow(element))
            {
                node.frame = AccessibilityFrameProjection.GetScreenFrame(element);
                UITKAccessibilityBridge.OnCursorArrivalScrolled(element, node);
            }

            if (!element.canGrabFocus)
                return;

            // Where focusing a text input field pops the on-screen keyboard, the cursor merely
            // arriving must not: touch screen readers reserve editing for an explicit activation
            // (the VoiceOver/TalkBack double-tap-to-edit convention), and auto-focus oscillated
            // the TalkBack keyboard on the uGUI sample. Activation focuses it instead (see
            // FocusTextInputField).
            if (focusOpensOnScreenKeyboard && IsTextInputField(element))
                return;

            element.Focus();
        }

        // Each ancestor content host scrolls just enough to show the element, innermost first.
        // Outer hosts are asked to show the inner host, not the element: the inner host's own
        // geometry is unaffected by its content scrolling, so the outer amounts stay exact.
        // Returns whether any offset actually moved; a fully deferred scroll reads as unmoved, and
        // that rare miss only costs the cursor-redraw nudge.
        static bool ScrollAncestorsToShow(VisualElement element)
        {
            var scrolled = false;
            var target = element;
            for (var ancestor = element.hierarchy.parent; ancestor != null; ancestor = ancestor.hierarchy.parent)
            {
                if (AccessibilityRoleRegistry.TryGetAdapter(ancestor, out var adapter) &&
                    adapter.TryGetContentHost(ancestor, out var content, out _) &&
                    content.Contains(target))
                {
                    scrolled |= adapter.ScrollToShow(ancestor, target);
                    target = ancestor;
                }
            }

            return scrolled;
        }

        static string DeriveDropdownItemLabel(VisualElement itemElement) =>
            FindOwningDropdownMenu(itemElement)?.GetItemLabel(itemElement);

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static bool IsNodeWithin(AccessibilityNode root, AccessibilityNode node)
        {
            for (var current = node.parent; current != null; current = current.parent)
            {
                if (current == root)
                    return true;
            }

            return false;
        }

        // First content node in reading order whose frame overlaps the rect; edge-touching does
        // not count (Rect.Overlaps is exclusive).
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static AccessibilityNode FirstContentNodeOverlapping(AccessibilityNode hostNode, Rect rect)
        {
            var children = hostNode.children;
            for (var i = 0; i < children.Count; i++)
            {
                var child = children[i];
                if (child.frameGetter != null && child.frameGetter().Overlaps(rect))
                    return child;
            }

            return null;
        }

        internal static AccessibilityState DeriveState(VisualElement element)
        {
            var state = AccessibilityState.None;

            if (!element.enabledInHierarchy)
                state |= AccessibilityState.Disabled;

            if (AccessibilityRoleRegistry.TryGetAdapter(element, out var adapter))
                state |= adapter.DeriveState(element);

            // A dropdown menu item's checked pseudo-state marks the menu's current choice.
            if ((element.pseudoStates & PseudoStates.Checked) != 0 && IsDropdownMenuItem(element))
                state |= AccessibilityState.Selected;

            return state;
        }

        // Re-derivation for a node that already exists. Expanded is session state owned by the
        // bridge (set while the element's dropdown menu is open) and is not derivable from the
        // element, so every path that re-derives an existing node's state must carry it over.
        internal static AccessibilityState DeriveState(VisualElement element, AccessibilityState previousState)
        {
            return DeriveState(element) | (previousState & AccessibilityState.Expanded);
        }

        /// <summary>
        /// Derives the element's accessible value string from its adapter (a text field's text, a
        /// slider's current value, a scroll view's scroll percentage where the platform consumes
        /// it). Controls whose value is already announced through their state or label carry no
        /// value string.
        /// </summary>
        internal static string DeriveValue(VisualElement element)
        {
            return AccessibilityRoleRegistry.TryGetAdapter(element, out var adapter) ? adapter.DeriveValue(element) : null;
        }

        /// <summary>
        /// True when the value string already reads the element's current value, compared without
        /// allocating: the geometry flush asks this once per frame while anything translates a
        /// scroll view, where re-formatting an unchanged value only to discard it would be pure
        /// garbage.
        /// </summary>
        internal static bool ValueIsCurrent(string value, VisualElement element)
        {
            return value != null && AccessibilityRoleRegistry.TryGetAdapter(element, out var adapter) &&
                adapter.ValueIsCurrent(value, element);
        }

        // Whether the element is a text input field — the family whose focus starts text editing
        // (and opens the touch keyboard where supported). Membership is read off the registered
        // role, so activation, value and role resolve from one classifier and can never disagree.
        internal static bool IsTextInputField(VisualElement element) =>
            AccessibilityRoleRegistry.TryGetRole(element, out var role) && role == AccessibilityRole.TextField;

        // Whether the element is a row of an open dropdown menu. The rows have no type of their
        // own; their class is their identity.
        static bool IsDropdownMenuItem(VisualElement element)
        {
            var itemClass = AccessibilityRoleRegistry.dropdownMenuItemClass;
            return !itemClass.Equals(UniqueStyleString.Null) && element.ClassListContains(itemClass);
        }

        /// <summary>
        /// Whether this platform's adapter consumes a scroll view node's value. Only the Windows
        /// adapter does. Everywhere else, the string would only be spoken — macOS and iOS map
        /// values onto accessibilityValue, Android folds them into the content description — and
        /// the page-scrolled announcement already carries the position, so the value stays unset.
        /// Settable so tests can exercise both behaviors on any host.
        /// </summary>
        [AutoStaticsCleanupOnCodeReload] // Auto re-captures the initializer: the platform default is re-derived on reload.
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static bool platformUsesScrollViewValue { get; set; } = ComputePlatformUsesScrollViewValue();

        static bool ComputePlatformUsesScrollViewValue()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                    return true;
                default:
                    return false;
            }
        }

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static bool PercentageEquals(ReadOnlySpan<char> text, int percentage) =>
            int.TryParse(text.TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) &&
            parsed == percentage;
    }
}
