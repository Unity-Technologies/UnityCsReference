// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor.UIElements
{
    internal partial class EditorElement : VisualElement, IEditorElement
    {
        // Local method use only -- created here to reduce garbage collection. Collection must be cleared before use
        [AutoStaticsCleanupOnCodeReload]
        static List<VisualElement> s_Decorators = new List<VisualElement>();
        [AutoStaticsCleanupOnCodeReload]
        static EditorElementDecoratorCollection s_EditorDecoratorCollection = new EditorElementDecoratorCollection();

        /// <summary>
        /// Adds the given editor decorator.
        /// </summary>
        /// <param name="editorDecorator">The editor decorator instance to be added.</param>
        internal static void AddDecorator(IEditorElementDecorator editorDecorator) => s_EditorDecoratorCollection.Add(editorDecorator);

        /// <summary>
        /// Removes the given editor decorator.
        /// </summary>
        /// <param name="editorDecorator">The editor decorator instance to be removed.</param>
        internal static void RemoveDecorator(IEditorElementDecorator editorDecorator) => s_EditorDecoratorCollection.Remove(editorDecorator);

        readonly IPropertyView inspectorWindow;
        Editor[] m_EditorCache;

        // getting activeEditors is costly, so pass in the previously retrieved editor array where possible
        private Editor[] PopulateCache(Editor[] editors = null)
        {
            if (editors == null)
                editors = inspectorWindow.tracker.activeEditors;
            m_EditorCache = editors;
            return m_EditorCache;
        }

        Editor[] m_Editors
        {
            get
            {
                if (m_EditorCache == null || m_EditorIndex >= m_EditorCache.Length || !m_EditorCache[m_EditorIndex])
                {
                    PopulateCache();
                }
                return m_EditorCache;
            }
        }
#pragma warning disable UAC2001 // Avoid Linq
        public IEnumerable<Editor> Editors => m_Editors.AsEnumerable();
#pragma warning restore UAC2001

        Object m_EditorTarget;
        EntityId m_EditorTargetEntityId;
        Editor m_EditorUsedInDecorators;

        int m_EditorIndex;
        public Editor editor
        {
            get
            {
                if (m_EditorIndex < m_Editors.Length)
                {
                    return m_Editors[m_EditorIndex];
                }
                return null;
            }
        }

        private bool IsEditorValid()
        {
            if (m_EditorIndex < m_Editors.Length)
            {
                return m_Editors[m_EditorIndex];
            }
            return false;
        }

        Rect m_DragRect;
        Rect m_ContentRect;

        VisualElement m_PrefabElement;

        VisualElement m_Header;
        IMGUIContainer m_HeaderIMGUIContainer;
        InspectorElement m_InspectorElement;
        VisualElement m_DecoratorsElement;
        IMGUIContainer m_Footer;

        const string k_EmptyClassName = "editor-element-inspector--empty";

        bool m_WasVisible;
        bool m_IsCulled;

        static partial class Styles
        {
            [NoAutoStaticsCleanup]
            public static GUIStyle importedObjectsHeaderStyle = new GUIStyle("IN BigTitle");

            static Styles()
            {
                importedObjectsHeaderStyle.font = EditorStyles.label.font;
                importedObjectsHeaderStyle.fontSize = EditorStyles.label.fontSize;
                importedObjectsHeaderStyle.alignment = TextAnchor.UpperLeft;
            }
        }

        internal EditorElement(int editorIndex, IPropertyView iw, Editor[] editors, bool isCulled = false)
        {
            m_EditorIndex = editorIndex;
            inspectorWindow = iw;
            m_IsCulled = isCulled;
            pickingMode = PickingMode.Ignore;

            var editor = editors == null || editors.Length == 0 || m_EditorIndex < 0 || m_EditorIndex >= editors.Length ? null : editors[m_EditorIndex];
            name = GetNameFromEditor(editor);

            // Register ui callbacks
            RegisterCallback<AttachToPanelEvent>(OnAttachToPanel);
            RegisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);

            if (isCulled)
            {
                InitCulled(editors);
                return;
            }

            Init(editors);
        }

        void InitCulled(Editor[] editors)
        {
            RemoveFromClassList("editor-element-inspector");
            PopulateCache(editors);

            var container = inspectorWindow.CreateIMGUIContainer(() =>
            {
                if (editor != null)
                {
                    // Reset dirtiness when repainting, just like in EditorElement.HeaderOnGUI.
                    if (Event.current.type == EventType.Repaint)
                    {
                        editor.isInspectorDirty = false;
                    }
                }
            }, name);

            Add(container);
        }

        void Init(Editor[] editors)
        {
            AddToClassList("editor-element-inspector");
            RemoveFromClassList(k_EmptyClassName);
            PopulateCache(editors);
            m_EditorTarget = editor.target;
            m_EditorTargetEntityId = editor.targetEntityId;
            EnableInClassList("game-object-inspector", m_EditorTarget is GameObject);
            var editorTitle = editor.GetInspectorTitle(editor.targetCount > 1);

            m_Header = BuildHeaderElement(editorTitle, out m_HeaderIMGUIContainer);
            m_Footer = BuildFooterElement(editorTitle);

            Add(m_Header);
            Add(m_Footer);

            if (InspectorElement.disabledThrottling)
                CreateInspectorElement();
        }

        InspectorElement BuildInspectorElement()
        {
            var editors = PopulateCache();
            var editorTitle = editor.GetInspectorTitle(multiEditing: false);

            var inspectorElement = new InspectorElement(editor)
            {
                focusable = false,
                name = editorTitle + "Inspector",
                style =
                {
                    paddingBottom = PropertyEditor.kEditorElementPaddingBottom
                }
            };

            if (EditorNeedsVerticalOffset(editors, m_EditorTarget))
            {
                inspectorElement.style.overflow = Overflow.Hidden;
            }

            return inspectorElement;
        }

        void OnAttachToPanel(AttachToPanelEvent evt)
        {
            s_EditorDecoratorCollection.OnAdd += OnEditorDecoratorAdded;
            s_EditorDecoratorCollection.OnRemove += OnEditorDecoratorRemoved;
        }

        void OnDetachFromPanel(DetachFromPanelEvent evt)
        {
            s_EditorDecoratorCollection.OnAdd -= OnEditorDecoratorAdded;
            s_EditorDecoratorCollection.OnRemove -= OnEditorDecoratorRemoved;
        }

        public void ReinitCulled(int editorIndex, Editor[] editors)
        {
            if (m_Header != null)
            {
                m_EditorIndex = editorIndex;
                m_Header = m_Footer = null;
                m_EditorUsedInDecorators = null;
                m_DecoratorsElement = null;
                m_IsCulled = true;
                Clear();
                InitCulled(editors);
                return;
            }

            PopulateCache(editors);
        }

        public void Reinit(int editorIndex, Editor[] editors)
        {
            if (m_Header == null)
            {
                m_EditorIndex = editorIndex;
                m_EditorUsedInDecorators = null;
                m_IsCulled = false;
                Clear();
                Init(editors);
                return;
            }

            PopulateCache(editors);
            Object editorTarget = editor.target;
            name = GetNameFromEditor(editor);
            string editorTitle = editor.GetInspectorTitle(multiEditing: false);

            // If the target change we need to invalidate IMGUI container cached measurements
            // See https://fogbugz.unity3d.com/f/cases/1279830/
            if (m_EditorTargetEntityId != editor.targetEntityId)
            {
                m_HeaderIMGUIContainer.MarkDirtyLayout();
                m_Footer.MarkDirtyLayout();
            }

            m_EditorTarget = editorTarget;
            m_EditorTargetEntityId = editor.targetEntityId;
            EnableInClassList("game-object-inspector", m_EditorTarget is GameObject);
            m_EditorIndex = editorIndex;

            m_HeaderIMGUIContainer.onGUIHandler = HeaderOnGUI;
            m_Footer.onGUIHandler = FooterOnGUI;

            m_Header.name = editorTitle + "Header";
            m_Footer.name = editorTitle + "Footer";

            if (m_InspectorElement != null)
            {
                m_InspectorElement.SetEditor(editor);
                m_InspectorElement.name = editorTitle + "Inspector";

                // InspectorElement should be enabled only if the Editor is open for edit.
                m_InspectorElement.SetEnabled(editor.IsOpenForEdit());

                // Update decorators
                if (m_EditorUsedInDecorators != editor)
                {
                    m_EditorUsedInDecorators = editor;
                    UpdateDecoratorsElement(m_EditorUsedInDecorators, editorTitle);
                }
            }

            UpdateInspectorVisibility();
        }

        public void CreateInspectorElement()
        {
            if (null == editor || null != m_InspectorElement || m_IsCulled)
                return;

            //set the current PropertyHandlerCache to the current editor
            ScriptAttributeUtility.propertyHandlerCache = editor.propertyHandlerCache;

            // The editor may come from a tracker built for an older selection, for example while a Scene view rect
            // selection delays tracker rebuilds; multi-object edit detection needs the editors of the current one.
            var tracker = inspectorWindow.tracker;
            if (tracker.isLocked)
                tracker.RebuildIfNecessary();
            else
                tracker.RebuildIfNotBuiltForSelection();

            var updateInspectorVisibility = false;

            // If the editor targets contain many targets and multi editing is not supported, we should not add this inspector.
            if (null != editor && (editor.targetCount <= 1 || PropertyEditor.IsMultiEditingSupported(editor, editor.targetType, inspectorWindow.inspectorMode)))
            {
                m_InspectorElement = BuildInspectorElement();
                Insert(IndexOf(m_Header) + 1, m_InspectorElement);
                SetElementVisible(m_InspectorElement, m_WasVisible);
                updateInspectorVisibility = true;
            }

            // Create decorators
            if (m_InspectorElement != null && m_EditorUsedInDecorators != editor)
            {
                m_EditorUsedInDecorators = editor;
                UpdateDecoratorsElement(m_EditorUsedInDecorators);
                updateInspectorVisibility = true;
            }

            if (updateInspectorVisibility)
                UpdateInspectorVisibility();
        }

        string GetNameFromEditor(Editor editor)
        {
            if (editor == null)
                return "Nothing Selected";
            // targetType is m_NonObjectTargetType for editors with no target Object and the
            // first target's runtime type otherwise; falls back to "Component" if the
            // type isn't resolvable.
            var typeName = editor.targetType != null ? editor.targetType.Name : "Component";
            return $"{editor.GetType().Name}_{typeName}_{EntityId.ToULong(editor.targetEntityId)}";
        }

        void UpdateInspectorVisibility()
        {
            if (editor.CanBeExpandedViaAFoldoutWithoutUpdate())
            {
                if (m_Footer != null)
                    m_Footer.style.marginTop = m_WasVisible ? 0 : -kFooterDefaultHeight;

                if (m_DecoratorsElement != null)
                {
                    if (m_InspectorElement != null)
                        m_InspectorElement.style.paddingBottom = 0;

                    m_DecoratorsElement.style.paddingBottom = PropertyEditor.kEditorElementPaddingBottom;
                }
                else
                {
                    if (m_InspectorElement != null)
                        m_InspectorElement.style.paddingBottom = PropertyEditor.kEditorElementPaddingBottom;
                }
            }
            else
            {
                if (m_DecoratorsElement != null)
                {
                    if (m_Footer != null)
                        m_Footer.style.marginTop = m_WasVisible ? 0 : -kFooterDefaultHeight;

                    m_DecoratorsElement.style.paddingBottom = PropertyEditor.kEditorElementPaddingBottom;
                }
                else
                {
                    if (m_Footer != null)
                        m_Footer.style.marginTop = -kFooterDefaultHeight;
                }


                if (m_InspectorElement != null)
                    m_InspectorElement.style.paddingBottom = 0;
            }
        }

        public void AddPrefabComponent(VisualElement comp)
        {
            if (m_PrefabElement != null)
            {
                m_PrefabElement.RemoveFromHierarchy();
                m_PrefabElement = null;
            }

            if (comp != null)
            {
                m_PrefabElement = comp;
                Insert(0, m_PrefabElement);
            }
        }

        #region Header

        VisualElement BuildHeaderElement(string editorTitle, out IMGUIContainer headerImguiContainer)
        {
            //Create and IMGUIContainer to enclose the header
            // This also needs to validate the state of the editor tracker (stuff that was already done in the original DrawEditors
            var headerContainer = new VisualElement();
            headerImguiContainer = inspectorWindow.CreateIMGUIContainer(HeaderOnGUI, editorTitle + "Header");
            headerContainer.Add(headerImguiContainer);
            return headerContainer;
        }

        [AutoStaticsCleanupOnCodeReload]
        private static UQueryState<IMGUIContainer> ImguiContainersQuery = new UQueryBuilder<IMGUIContainer>(null).SingleBaseType().Build();


        internal static void InvalidateIMGUILayouts(VisualElement element)
        {
            if (element != null)
            {
                var q = ImguiContainersQuery.RebuildOn(element);
                q.ForEach(e => e.MarkDirtyLayout());
            }
        }

        private bool m_LastOpenForEdit;

        void HeaderOnGUI()
        {
            var editors = PopulateCache();
            if (!IsEditorValid())
            {
                EnableInClassList(k_EmptyClassName, true);
                if (m_InspectorElement != null)
                {
                    SetElementVisible(m_InspectorElement, false);
                }
                if (m_DecoratorsElement != null)
                {
                    SetElementVisible(m_DecoratorsElement, false);
                }
                return;
            }

            // Avoid drawing editor if native target object is not alive, unless it's a MonoBehaviour/ScriptableObject
            // We want to draw the generic editor with a warning about missing/invalid script
            // Case 891450:
            // - ActiveEditorTracker will automatically create editors for materials of components on tracked game objects
            // - UnityEngine.UI.Mask will destroy this material in OnDisable (e.g. disabling it with the checkbox) causing problems when drawing the material editor
            //
            // Data-component and entity editors intentionally have a null target (their targets are
            // the EntityIds in m_TargetEntityIds); they must proceed with rendering.
            var target = editor.target;
            if (editor.hasDestroyedObjectTarget && !NativeClassExtensionUtilities.ExtendsANativeType(target))
            {
                EnableInClassList(k_EmptyClassName, true);
                if (m_InspectorElement != null)
                {
                    SetElementVisible(m_InspectorElement, false);
                }
                if (m_DecoratorsElement != null)
                {
                    SetElementVisible(m_DecoratorsElement, false);
                }
                return;
            }

            EnableInClassList(k_EmptyClassName, false);

            // Active polling of "open for edit" changes.
            // If the header is moving to UI Toolkit, we may have to rely on a scheduler instead.
            if (editor != null)
            {
                bool openForEdit = editor.IsOpenForEdit();
                if (openForEdit != m_LastOpenForEdit)
                {
                    m_LastOpenForEdit = openForEdit;
                    m_InspectorElement?.SetEnabled(openForEdit);
                }
            }

            m_WasVisible = inspectorWindow.WasEditorVisible(editors, m_EditorIndex);

            GUIUtility.GetControlID(editor.targetEntityId.GetHashCode(), FocusType.Passive);
            EditorGUIUtility.ResetGUIState();
            GUI.color = playModeTintColor;

            if (editor.target is AssetImporter)
                inspectorWindow.editorsWithImportedObjectLabel.Add(m_EditorIndex + 1);

            //set the current PropertyHandlerCache to the current editor
            ScriptAttributeUtility.propertyHandlerCache = editor.propertyHandlerCache;
            using (new InspectorWindowUtils.LayoutGroupChecker())
            {
                m_DragRect = DrawEditorHeader(editors, target, ref m_WasVisible);
            }

            if (GUI.changed)
            {
                // If the header changed something, we must trigger a layout calculating on imgui children
                // Fixes Material editor toggling layout issues (case 1148706)
                InvalidateIMGUILayouts(this);
            }

            if (m_InspectorElement != null && m_WasVisible != IsElementVisible(m_InspectorElement))
            {
                SetElementVisible(m_InspectorElement, m_WasVisible);
            }
            if (m_DecoratorsElement != null && m_WasVisible != IsElementVisible(m_DecoratorsElement))
            {
                SetElementVisible(m_DecoratorsElement, m_WasVisible);
            }

            UpdateInspectorVisibility();

            var multiEditingSupported = PropertyEditor.IsMultiEditingSupported(editor, editor.targetType, inspectorWindow.inspectorMode);

            if (!multiEditingSupported && m_WasVisible)
            {
                GUILayout.Label("Multi-object editing not supported.", EditorStyles.helpBox);
                return;
            }

            // Reset dirtiness when repainting
            if (Event.current.type == EventType.Repaint)
            {
                editor.isInspectorDirty = false;
            }

            // Case 1359247:
            // Object might have been unloaded. Calling into native code down here will crash the editor.
            if (editor.target != null)
            {
                bool excludedClass = InspectorWindowUtils.IsExcludedClass(target);
                if (excludedClass)
                    EditorGUILayout.HelpBox(
                        "The module which implements this component type has been force excluded in player settings. This object will be removed in play mode and from any builds you make.",
                        MessageType.Warning);
            }

            if (m_WasVisible)
            {
                m_ContentRect = m_InspectorElement?.layout ?? Rect.zero;
            }
            else
            {
                Rect r = m_Header.layout;
                r.y = r.y + r.height - 1;
                r.height = kFooterDefaultHeight;
                m_ContentRect = r;
            }
        }

        Rect DrawEditorHeader(Editor[] editors, Object target, ref bool wasVisible)
        {
            var largeHeader = DrawEditorLargeHeader(editors, ref wasVisible);

            // Dragging handle used for editor reordering
            var dragRect = largeHeader
                ? new Rect()
                : DrawEditorSmallHeader(editors, target, wasVisible);
            return dragRect;
        }

        bool DrawEditorLargeHeader(Editor[] editors, ref bool wasVisible)
        {
            if (!IsEditorValid())
            {
                return true;
            }

            bool largeHeader = InspectorWindow.EditorHasLargeHeader(m_EditorIndex, editors);

            // Draw large headers before we do the culling of unsupported editors below,
            // so the large header is always shown even when the editor can't be.
            if (largeHeader)
            {
                bool IsOpenForEdit = editor.IsOpenForEdit();
                wasVisible = true;

                if (inspectorWindow.editorsWithImportedObjectLabel.Contains(m_EditorIndex))
                {
                    var importedObjectBarRect = GUILayoutUtility.GetRect(16, 20);
                    importedObjectBarRect.height = 21;

                    var headerText = "Imported Object";
                    if (editors.Length > 1)
                    {
                        if (editors[0] is PrefabImporterEditor && editors[1] is GameObjectInspector)
                            headerText = "Root in Prefab Asset (Open for full editing support)";
                    }

                    GUILayout.Label(headerText, Styles.importedObjectsHeaderStyle, GUILayout.ExpandWidth(true));
                    GUILayout.Space(-7f); // Ensures no spacing between this header and the next header
                }

                // Header
                using (new EditorGUI.DisabledScope(!IsOpenForEdit)) // Only disable the entire header if the asset is locked by VCS
                {
                    // Use the UI Toolkit header if available, otherwise fall back to the IMGUI OnHeaderGUI.
                    if (m_InspectorElement?.inspectorHeaderContent == null)
                        editor.DrawHeader();
                }
            }

            return largeHeader;
        }

        // Draw small headers (the header above each component) after the culling above
        // so we don't draw a component header for all the components that can't be shown.
        Rect DrawEditorSmallHeader(Editor[] editors, Object target, bool wasVisible)
        {
            var currentEditor = editor;

            if (currentEditor == null)
                return GUILayoutUtility.GetLastRect();

            using (new EditorGUI.DisabledScope(!currentEditor.IsEnabled()))
            {
                bool isVisible = EditorGUILayout.InspectorTitlebar(wasVisible, currentEditor);

                if (wasVisible != isVisible)
                {
                    inspectorWindow.tracker.SetVisible(m_EditorIndex, isVisible ? 1 : 0);
                    currentEditor.SetInspectorExpanded(isVisible);
                    if (isVisible)
                    {
                        inspectorWindow.lastInteractedEditor = currentEditor;
                    }
                    else if (inspectorWindow.lastInteractedEditor == currentEditor)
                    {
                        inspectorWindow.lastInteractedEditor = null;
                    }
                }
            }
            return GUILayoutUtility.GetLastRect();
        }

        private bool IsElementVisible(VisualElement ve)
        {
            return (ve.resolvedStyle.display != DisplayStyle.None);
        }

        internal static void SetElementVisible(VisualElement ve, bool visible)
        {
            if (visible)
            {
                ve.style.display = DisplayStyle.Flex;
                SetInspectorElementChildIMGUIContainerFocusable(ve, true);
            }
            else
            {
                ve.style.display = DisplayStyle.None;
                SetInspectorElementChildIMGUIContainerFocusable(ve, false);
            }
        }

        static void SetInspectorElementChildIMGUIContainerFocusable(VisualElement ve, bool focusable)
        {
            var childCount = ve.childCount;

            for (int i = 0; i < childCount; ++i)
            {
                var child = ve[i];
                if (child.isIMGUIContainer)
                {
                    var imguiContainer = (IMGUIContainer)child;
                    imguiContainer.focusable = focusable;
                }
            }
        }

        #endregion Header

        #region Footer
        const float kFooterDefaultHeight = 5;
        IMGUIContainer BuildFooterElement(string editorTitle)
        {
            IMGUIContainer footerElement = inspectorWindow.CreateIMGUIContainer(FooterOnGUI, editorTitle + "Footer");
            footerElement.style.height = kFooterDefaultHeight;
            footerElement.AddToClassList("editor-element-inspector__footer");
            return footerElement;
        }

        void FooterOnGUI()
        {
            var editors = m_EditorCache;
            var ed = editor;

            if (ed == null)
            {
                return;
            }

            m_ContentRect.y = -m_ContentRect.height;
            inspectorWindow.editorDragging.HandleDraggingToEditor(editors, m_EditorIndex, m_DragRect, m_ContentRect);
            HandleComponentScreenshot(m_ContentRect, ed);

            var target = ed.target;
            var comp = target as Component;

            if (EditorGUI.ShouldDrawOverrideBackground(ed.targets, Event.current, comp) || EditorGUI.ShouldDrawDataComponentOverrideBackground(ed, Event.current))
            {
                var rect = GUILayoutUtility.kDummyRect;
                bool wasVisible = inspectorWindow.WasEditorVisible(editors, m_EditorIndex);
                // if the inspector is currently visible then the override background drawn by the footer needs to be slightly larger than if the inspector is collapsed
                if (wasVisible)
                {
                    rect.y -= 1;
                    rect.height += 1;
                }
                else
                {
                    rect.y += 1;
                    rect.height -= 1;
                }

                EditorGUI.DrawOverrideBackgroundApplicable(rect, true);
            }
        }

        void HandleComponentScreenshot(Rect content, Editor editor)
        {
            if (ScreenShots.s_TakeComponentScreenshot)
            {
                content.yMin -= 16;
                if (content.Contains(Event.current.mousePosition))
                {
                    Rect globalComponentRect = GUIClip.Unclip(content);
                    globalComponentRect.position =
                        globalComponentRect.position + inspectorWindow.parent.screenPosition.position;
                    ScreenShots.ScreenShotComponent(globalComponentRect, editor.targetType);
                }
            }
        }

        #endregion Footer

        #region Decorator
        private class EditorElementDecoratorCollection : IEnumerable<IEditorElementDecorator>
        {
            readonly List<IEditorElementDecorator> m_EditorDecorators = new List<IEditorElementDecorator>();

            internal Action<IEditorElementDecorator> OnAdd;
            internal Action<IEditorElementDecorator> OnRemove;

            internal int Count => m_EditorDecorators.Count;

            internal void Add(IEditorElementDecorator editorDecorator)
            {
                if (m_EditorDecorators.Contains(editorDecorator))
                    return;

                m_EditorDecorators.Add(editorDecorator);
                OnAdd?.Invoke(editorDecorator);
            }

            internal void Remove(IEditorElementDecorator editorDecorator)
            {
                if (!m_EditorDecorators.Contains(editorDecorator))
                    return;

                m_EditorDecorators.Remove(editorDecorator);
                OnRemove?.Invoke(editorDecorator);
            }

            IEnumerator<IEditorElementDecorator> IEnumerable<IEditorElementDecorator>.GetEnumerator()
                => m_EditorDecorators.GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator()
                => m_EditorDecorators.GetEnumerator();
        }

        static bool TryGetDecorators(Editor editor, List<VisualElement> decorators)
        {
            if (null == editor || editor.inspectorMode != InspectorMode.Normal)
                return false;

            decorators.Clear();
            foreach (var editorDecorator in s_EditorDecoratorCollection)
            {
                var decorator = editorDecorator.OnCreateFooter(editor);
                if (decorator != null)
                    decorators.Add(decorator);
            }

            return decorators.Count != 0;
        }

        void OnEditorDecoratorAdded(IEditorElementDecorator editorDecorator)
        {
            if (null == editor || null == m_InspectorElement || m_IsCulled)
                return;

            m_EditorUsedInDecorators = editor;
            UpdateDecoratorsElement(m_EditorUsedInDecorators);
            UpdateInspectorVisibility();
        }

        void OnEditorDecoratorRemoved(IEditorElementDecorator editorDecorator)
        {
            if (null == editor || null == m_InspectorElement || m_IsCulled)
                return;

            m_EditorUsedInDecorators = editor;
            UpdateDecoratorsElement(m_EditorUsedInDecorators);
            UpdateInspectorVisibility();
        }

        void UpdateDecoratorsElement(Editor editor, string editorTitle = null)
        {
            if (s_EditorDecoratorCollection.Count != 0 && TryGetDecorators(editor, s_Decorators))
            {
                editorTitle ??= editor.GetInspectorTitle(editor.targetCount > 1);
                CreateDecoratorsElement(editorTitle, s_Decorators);
                SetElementVisible(m_DecoratorsElement, m_WasVisible);
            }
            else if (m_DecoratorsElement != null)
            {
                m_DecoratorsElement.Clear();
                m_DecoratorsElement.RemoveFromHierarchy();
                m_DecoratorsElement = null;
            }
        }

        void CreateDecoratorsElement(string editorTitle, List<VisualElement> children)
        {
            if (m_DecoratorsElement == null)
            {
                m_DecoratorsElement = BuildDecoratorsElement(editorTitle);
            }
            else
            {
                m_DecoratorsElement.Clear();
                m_DecoratorsElement.RemoveFromClassList(InspectorElement.uIEInspectorVariantUssClassName);
                m_DecoratorsElement.name = editorTitle + "Decorators";
            }

            if (editor.UseDefaultMargins())
            {
                m_DecoratorsElement.AddToClassList(InspectorElement.uIEInspectorVariantUssClassName);
                m_DecoratorsElement.style.paddingTop = 0;
            }

            foreach (var child in children)
                m_DecoratorsElement.Add(child);

            if (m_DecoratorsElement.parent != this)
                Insert(IndexOf(m_Footer), m_DecoratorsElement);
        }

        VisualElement BuildDecoratorsElement(string editorTitle)
        {
            var decoratorsParent = new VisualElement() { name = editorTitle + "Decorators" };
            decoratorsParent.AddToClassList(PropertyField.decoratorDrawersContainerClassName);
            return decoratorsParent;
        }

        #endregion Decorator

        internal bool EditorNeedsVerticalOffset(Editor[] editors, Object target)
        {
            return m_EditorIndex > 0 && IsEditorValid() && editors[m_EditorIndex - 1]?.target is GameObject && target is Component;
        }

        internal InspectorElement GetInspectorElementInternal()
        {
            return m_InspectorElement;
        }
    }
}
