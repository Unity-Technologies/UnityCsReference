// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.AddComponent;
using UnityEditor.VersionControl;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEditorInternal;
using UnityEditorInternal.VersionControl;
using UnityEditor.StyleSheets;
using UnityEngine.Assertions.Comparers;
using UnityEngine.UIElements;
using UnityEditor.SceneManagement;

using Object = UnityEngine.Object;
using AssetImporterEditor = UnityEditor.AssetImporters.AssetImporterEditor;
using JetBrains.Annotations;
using Unity.Collections;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.UIElements;
using UnityEngine.Pool;
using Button = UnityEngine.UIElements.Button;

namespace UnityEditor
{
    interface IPropertyView
    {
        ActiveEditorTracker tracker { get; }
        InspectorMode inspectorMode { get; }
        HashSet<int> editorsWithImportedObjectLabel { get; }
        Editor lastInteractedEditor { get; set; }
        GUIView parent { get; }
        EditorDragging editorDragging { get; }

        IMGUIContainer CreateIMGUIContainer(Action headerOnGUI, string v);
        bool WasEditorVisible(Editor[] editors, int editorIndex);
        bool ShouldCullEditor(Editor[] editors, int editorIndex);
        void Repaint();
        void UnsavedChangesStateChanged(Editor editor, bool value);
    }

    interface IPropertySourceOpener
    {
        Object hoveredObject { get; }
    }

    partial class PropertyEditor : EditorWindow, IPropertyView, IHasCustomMenu
    {
        internal const string k_AssetPropertiesMenuItemName = "Assets/Properties... _&P";
        protected const string s_MultiEditClassName = "unity-inspector-no-multi-edit-warning";
        protected const string s_EditorListClassName = "unity-inspector-editors-list";
        protected const string s_AddComponentClassName = "unity-inspector-add-component-button";
        protected const string s_HeaderInfoClassName = "unity-inspector-header-info";
        internal const string s_StickyHeaderContainerClassName = "unity-inspector-sticky-header-container";
        protected const string s_FooterInfoClassName = "unity-inspector-footer-info";
        internal const string s_MainContainerClassName = "unity-inspector-main-container";
        protected const string s_PreviewContainer = "preview-container";
        protected const string s_Footer = "footer";
        protected const string s_dragline = "unity-dragline";
        protected const string s_draglineAnchor = "unity-dragline-anchor";
        protected const string s_DebugInfoClassName = "unity-inspector-debug-info";

        protected const float kBottomToolbarHeight = 21f;
        protected const float kAddComponentButtonHeight = 45f;
        internal const float kEditorElementPaddingBottom = 2f;
        protected const float k_MinAreaAbovePreview = 130;
        protected const float k_InspectorPreviewMinHeight = 130;
        protected const float k_InspectorPreviewMinTotalHeight = k_InspectorPreviewMinHeight + kBottomToolbarHeight;
        protected const int k_MinimumRootVisualHeight = 81;
        protected const int k_MinimumWindowWidth = 275;
        protected const int k_AutoScrollZoneHeight = 24;
        const float m_PreviewDefaultHeight = 200;
        const float m_PreviewMinHeight = 20;
        static readonly string k_DebugInfoPanelTooltip = L10n.Tr("In Debug mode, the Inspector also displays the item's private properties and doesn't use custom inspector code.", null);
        static readonly string k_ExitDebugButtonTooltip = L10n.Tr("Change the Inspector window back to Normal mode.", null);
        static readonly string k_DebugModeLabel = L10n.Tr("Inspector mode: Debug", null);
        static readonly string k_ExitDebugModeButton = L10n.Tr("Exit Debug", null);
        static readonly string k_DebugInternalModeLabel = L10n.Tr("Inspector mode: Debug Internal", null);
        static readonly string k_ExitDebugInternalModeButton = L10n.Tr("Exit Debug Internal", null);

        float m_CachedPreviewHeight = m_PreviewDefaultHeight;
        bool m_IsPreviewPoppedOut = false;

        protected const long delayRepaintWhilePlayingAnimation = 150; // Delay between repaints in milliseconds while playing animation
        protected long m_LastUpdateWhilePlayingAnimation = 0;

        /// <summary>
        /// The number of inspector elements to create on the initial draw.
        /// </summary>
        const int k_CreateInspectorElementMinCount = 2;

        /// <summary>
        /// The target number of milliseconds to spend on creating inspector elements per update.
        /// </summary>
        const int k_CreateInspectorElementTargetUpdateTime = 5;

        [SerializeField] protected List<Object> m_ObjectsLockedBeforeSerialization = new List<Object>();
        [SerializeField] protected List<EntityId> m_EntityIdsLockedBeforeSerialization = new List<EntityId>();
        [SerializeField] protected PreviewResizer m_PreviewResizer = new PreviewResizer();
                         protected LabelGUI m_LabelGUI = new LabelGUI();
        [SerializeField] protected float m_LastVerticalScrollValue = 0;
        [SerializeField] protected string m_GlobalObjectId = "";
        [SerializeField] protected InspectorMode m_InspectorMode = InspectorMode.Normal;

        [AutoStaticsCleanupOnCodeReload]
        private static List<PropertyEditor> m_AllPropertyEditors = new List<PropertyEditor>();
        private Object m_InspectedObject;
        private string m_ExpectedTitle;
        [AutoStaticsCleanupOnCodeReload]
        // Only used to cascade the position of the next property editor window; ShowPropertyEditorWindow
        // reassigns it every time such a window is opened.
        [IgnoreForUAL0015("Last-opened window reference, reassigned whenever a property editor window is shown")]
        private static PropertyEditor s_LastPropertyEditor;
        protected EntityId m_LastInitialEditorEntityId;
        protected Component[] m_ComponentsInPrefabSource;
        protected HashSet<Component> m_RemovedComponents;
        protected HashSet<Component> m_SuppressedComponents;
        // Map that maps from editorIndex to list of removed asset components
        // This is later used to determine if removed components visual elements need to be added to some editor at some index
        protected Dictionary<int, List<Component>> m_RemovedComponentDict;
        // List of removed components at the end of the editor list that needs to have visual elements append to the editor list
        protected List<Component> m_AdditionalRemovedComponents;
        // A data component has no Component to put in m_RemovedComponents, so a removed one is held by its asset EntityId.
        protected List<EntityId> m_RemovedDataComponents;
        protected bool m_ResetKeyboardControl;
        internal bool m_OpenAddComponentMenu = false;
        protected ActiveEditorTracker m_Tracker;
        protected AssetBundleNameGUI m_AssetBundleNameGUI = new AssetBundleNameGUI();
        InspectedAssets m_InspectedAssets;
        readonly List<Object> m_LockedObjects = new List<Object>();
        protected TypeSelectionList m_TypeSelectionList = null;
        protected double m_lastRenderedTime;
        protected List<IPreviewable> m_Previews;
        protected Dictionary<Type, List<Type>> m_PreviewableTypes;
        protected IPreviewable m_SelectedPreview;
        internal IPreviewable selectedPreview => m_SelectedPreview;
        protected VisualElement m_EditorsElement;
        protected VisualElement editorsElement => m_EditorsElement ?? (m_EditorsElement = FindVisualElementInTreeByClassName(s_EditorListClassName));
        protected VisualElement m_RemovedPrefabComponentsElement;
        protected VisualElement m_PreviewAndLabelElement;
        protected VisualElement previewAndLabelElement => m_PreviewAndLabelElement ?? (m_PreviewAndLabelElement = FindVisualElementInTreeByClassName(s_FooterInfoClassName));
        protected VisualElement m_VersionControlElement;
        protected VisualElement versionControlElement => m_VersionControlElement ?? (m_VersionControlElement = FindVisualElementInTreeByClassName(s_HeaderInfoClassName));
        [AutoStaticsCleanupOnCodeReload]
        protected static Dictionary<Editor, VersionControlBarState> m_VersionControlBarState = new Dictionary<Editor, VersionControlBarState>();
        [AutoStaticsCleanupOnCodeReload]
        static int s_VersionControlBarStateStatusVersion;
        protected VisualElement m_MultiEditLabel;
        protected ScrollView m_ScrollView;
        protected bool m_TrackerResetInserted;
        internal bool m_FirstInitialize;
        protected float m_PreviousFooterHeight = -1;
        protected bool m_PreviousPreviewExpandedState;
        protected bool m_HasPreview;
        protected HashSet<EntityId> m_DrawnSelection = new HashSet<EntityId>();
        readonly List<Type> m_EditorTargetTypes = new List<Type>();

        VisualElement m_DebugInfoPanel;
        Label m_DebugInfoLabel;
        Button m_ExitDebugModeButton;

        public GUIView parent => m_Parent;
        public HashSet<int> editorsWithImportedObjectLabel { get; } = new HashSet<int>();
        public EditorDragging editorDragging { get; }
        public Editor lastInteractedEditor { get; set; }
        [AutoStaticsCleanupOnCodeReload]
        internal static PropertyEditor HoveredPropertyEditor { get; private set; }
        [AutoStaticsCleanupOnCodeReload]
        internal static PropertyEditor FocusedPropertyEditor { get; private set; }

        EditorElementUpdater m_EditorElementUpdater;

        /// <summary>
        /// Delayer used to periodically check if the return value of <see cref="IPreviewable.HasPreviewGUI"/> has changed.
        /// </summary>
        Delayer m_HasPreviewPeriodicCheckDelayer;

        /// <summary>
        /// Stores the last return value of <see cref="IPreviewable.HasPreviewGUI"/> in <see cref="HasPreviewPeriodicCheck"/>.
        /// </summary>
        bool m_LastHasPreviewPeriodicCheck;

        public InspectorMode inspectorMode
        {
            get { return m_InspectorMode; }
            set { SetMode(value); }
        }

        public ActiveEditorTracker tracker
        {
            get
            {
                CreateTracker();
                return m_Tracker;
            }
        }

        protected Rect bottomAreaDropRectangle
        {
            get
            {
                var worldEditorRect = editorsElement.LocalToWorld(editorsElement.rect);
                var worldRootRect = rootVisualElement.LocalToWorld(rootVisualElement.rect);
                return new Rect(
                    worldEditorRect.x,
                    worldEditorRect.y + worldEditorRect.height,
                    worldEditorRect.width,
                    worldRootRect.y + worldRootRect.height - worldEditorRect.height - worldEditorRect.y);
            }
        }

        internal Rect scrollViewportRect => m_ScrollView.contentViewport.rect;

        internal static readonly string k_PasteComponentAsNewMenuText = L10n.Tr("Paste Component As New", null);

        protected static partial class Styles
        {
            public static readonly GUIStyle preToolbar = "preToolbar";
            public static readonly GUIStyle preToolbar2 = "preToolbar2";
            public static readonly GUIStyle preToolbarLabel = "ToolbarBoldLabel";
            public static readonly GUIStyle preDropDown = "preDropDown";
            public static readonly GUIStyle dragHandle = "RL DragHandle";
            public static readonly GUIStyle lockButton = "IN LockButton";
            public static readonly GUIStyle insertionMarker = "InsertionMarker";
            public static readonly GUIContent preTitle = L10n.TextContent("Preview", null, null, null);
            public static readonly GUIContent labelTitle = L10n.TextContent("Asset Labels", null, null, null);
            public static readonly GUIContent addComponentLabel = L10n.TextContent("Add Component", null, null, null);
            public static readonly GUIStyle preBackground = "preBackground";
            public static readonly GUIStyle footer = "IN Footer";
            public static readonly GUIStyle preMargins = new GUIStyle() {margin = new RectOffset(0, 0, 0, 4)};
            public static readonly GUIStyle preOptionsButton = new GUIStyle(EditorStyles.toolbarButtonRight) { padding = new RectOffset(), contentOffset = new Vector2(1, 0) };
            public static readonly GUIStyle addComponentArea = EditorStyles.inspectorTitlebar;
            public static readonly GUIStyle addComponentButtonStyle = "AC Button";
            public static readonly GUIContent menuIcon = L10n.IconContent("_Menu", null, null);
            public static readonly GUIStyle previewMiniLabel = EditorStyles.whiteMiniLabel;
            public static readonly GUIStyle typeSelection = "IN TypeSelection";

            public static readonly GUIContent vcsCheckoutHint = L10n.TextContent("Under Version Control\nCheck out this asset in order to make changes.", EditorGUIUtility.GetHelpIcon(MessageType.Info), null);
            public static readonly GUIContent vcsNotConnected = L10n.TextContent("VCS ({0}) is not connected", null, null, null);
            public static readonly GUIContent vcsOffline = L10n.TextContent("Work Offline option is active", null, null, null);
            public static readonly GUIContent vcsSettings = L10n.TextContent("Settings", null, null, null);
            public static readonly GUIContent vcsCheckout = L10n.TextContent("Check Out", null, null, null);
            public static readonly GUIContent vcsCheckoutMeta = L10n.TextContent("Check Out Meta", null, null, null);
            public static readonly GUIContent vcsAdd = L10n.TextContent("Add", null, null, null);
            public static readonly GUIContent vcsLock = L10n.TextContent("Lock", null, null, null);
            public static readonly GUIContent vcsUnlock = L10n.TextContent("Unlock", null, null, null);
            public static readonly GUIContent vcsSubmit = L10n.TextContent("Submit", null, null, null);
            public static readonly GUIContent vcsRevert = L10n.TextContent("Revert", null, null, null);
            public static readonly GUIContent vcsRevertUnchanged = L10n.TextContent("Revert Unchanged", null, null, null);
            public static readonly GUIContent[] vcsRevertMenuNames = {vcsRevertUnchanged};
            [NoAutoStaticsCleanup] // ok the static method assigned here is stateless
            public static readonly GenericMenu.MenuFunction2[] vcsRevertMenuActions = {DoRevertUnchanged};
            public static readonly GUIStyle vcsButtonStyle = EditorStyles.miniButton;
            [NoAutoStaticsCleanup] // GUIStyle persists safely; static constructor applies modifiers on first access
            public static GUIStyle vcsRevertStyle = new GUIStyle(EditorStyles.dropDownList);
            public static readonly GUIStyle vcsBarStyleOneRow = EditorStyles.toolbar;
            [NoAutoStaticsCleanup] // GUIStyle persists safely; static constructor applies modifiers on first access
            public static GUIStyle vcsBarStyleTwoRows = new GUIStyle(EditorStyles.toolbar);
            public static readonly string objectDisabledModuleWarningFormat = L10n.Tr(
                "The built-in package '{0}', which implements this component type, has been disabled in Package Manager. This object will be removed in play mode and from any builds you make."
            , null);
            public static readonly string objectDisabledModuleWithDependencyWarningFormat = L10n.Tr(
                "The built-in package '{0}', which is required by the package '{1}', which implements this component type, has been disabled in Package Manager. This object will be removed in play mode and from any builds you make."
            , null);

            static Styles()
            {
                vcsRevertStyle.padding.right = 15;
                vcsBarStyleTwoRows.fixedHeight *= 2;
            }
        }

        protected class VersionControlBarState
        {
            public bool settings;
            public bool revert;
            public bool revertUnchanged;
            public bool checkout;
            public bool add;
            public bool submit;
            public bool @lock;
            public bool unlock;

            Editor m_Editor;
            public Editor Editor
            {
                get
                {
                    if (m_Editor == null && editors != null) m_Editor = InspectorWindowUtils.GetFirstNonImportInspectorEditor(editors);
                    return m_Editor;
                }
                private set
                {
                    m_Editor = value;
                }
            }
            public Editor[] editors;
            public AssetList assets = new AssetList();

            public int GetButtonCount()
            {
                var c = 0;
                if (settings) ++c;
                if (revert) ++c; // revertUnchanged is same button in a drop-down
                if (checkout) ++c;
                if (add) ++c;
                if (submit) ++c;
                if (@lock) ++c;
                if (unlock) ++c;
                return c;
            }

            public static VersionControlBarState Calculate(Editor[] assetEditors, Asset asset, bool connected)
            {
                var res = new VersionControlBarState();
                if (!connected)
                {
                    res.settings = true;
                    return res;
                }

                var isFolder = asset.isFolder && !Provider.isVersioningFolders;

                res.editors = assetEditors;
#pragma warning disable UAC2001 // Avoid Linq
                res.assets.AddRange(res.Editor.targets.Select(o => Provider.GetAssetByPath(AssetDatabase.GetAssetPath(o))));
#pragma warning restore UAC2001
                res.assets = Provider.ConsolidateAssetList(res.assets, CheckoutMode.Both);

                res.revert = Provider.RevertIsValid(res.assets, RevertMode.Normal);
                res.revertUnchanged = Provider.RevertIsValid(res.assets, RevertMode.Unchanged);

                bool checkoutBoth = res.Editor.target == null || AssetDatabase.CanOpenAssetInEditor(res.Editor.target.GetEntityId());
                res.checkout = isFolder || Provider.CheckoutIsValid(res.assets, checkoutBoth ? CheckoutMode.Both : CheckoutMode.Meta);
                res.add = Provider.AddIsValid(res.assets);
                res.submit = Provider.SubmitIsValid(null, res.assets);
                res.@lock = Provider.hasLockingSupport && !isFolder && Provider.LockIsValid(res.assets);
                res.unlock = Provider.hasLockingSupport && !isFolder && Provider.UnlockIsValid(res.assets);
                return res;
            }
        }

        internal PropertyEditor()
        {
            editorDragging = new EditorDragging(this);
            minSize = new Vector2(k_MinimumWindowWidth, minSize.y);
            m_EditorElementUpdater = new EditorElementUpdater(this);
        }

        [UsedImplicitly]
        protected virtual void OnDestroy()
        {
            if (m_Tracker != null)
                m_Tracker.Destroy();
        }

        [UsedImplicitly]
        protected virtual void OnFocusChanged(bool focus)
        {
            // focusing away from the editor flushes VCS state cache and might get
            // updated states from external clients
            VersionControlManager.IncrementStatusVersion();
        }

        [UsedImplicitly]
        protected virtual void OnEnable()
        {
            LoadVisualTreeFromUxml();
            m_PreviewResizer.localFrame = true;
            m_PreviewResizer.Init("InspectorPreview");
            m_LabelGUI.OnEnable();
            m_FirstInitialize = true;
            m_SerializedDataModeController = null;
            CreateTracker();

            EditorApplication.focusChanged += OnFocusChanged;
            Undo.undoRedoEvent += OnUndoRedoPerformed;
            PrefabUtility.prefabInstanceUnpacked += OnPrefabInstanceUnpacked;
            ObjectChangeEvents.changesPublished += OnObjectChanged;

            rootVisualElement.RegisterCallback<DragUpdatedEvent>(DragOverBottomArea);
            rootVisualElement.RegisterCallback<DragPerformEvent>(DragPerformInBottomArea);
            rootVisualElement.RegisterCallback<PointerDownEvent>(OnPointerDownInEmptyArea);
            rootVisualElement.RegisterCallback<PointerUpEvent>(OnPointerUpInEmptyArea);
            rootVisualElement.RegisterCallback<PointerMoveEvent>(OnPointerMoveInEmptyArea);
            rootVisualElement.RegisterCallback<KeyUpEvent>(OnKeyUpInEmptyArea);
            rootVisualElement.RegisterCallback<ContextualMenuPopulateEvent>(PopulateEmptyAreaMenu);
            rootVisualElement.RegisterCallback<MouseEnterEvent>(OnMouseEnter);
            rootVisualElement.RegisterCallback<MouseLeaveEvent>(OnMouseLeave);
            rootVisualElement.RegisterCallback<FocusInEvent>(OnFocusIn);
            rootVisualElement.RegisterCallback<FocusOutEvent>(OnFocusOut);

            if (!m_AllPropertyEditors.Contains(this))
                m_AllPropertyEditors.Add(this);

            // Setup a periodic check to determine if we need to rebuild the contents containers
            m_HasPreviewPeriodicCheckDelayer = Delayer.Throttle(HasPreviewPeriodicCheck, TimeSpan.FromMilliseconds(200));

            // Restrict the minimum height of the content area so it can't be collapsed to nothing
            m_ScrollView.style.minHeight = 150;

            // Ensures we are displaying the inspector mode properly
            UpdateInspectorModeStyle();
        }

        /// <summary>
        /// Periodic check if the preview editor has changed its HasPreviewGUI return value.
        /// This is not executed on every frame because getting the editor that controls the preview is expensive.
        /// </summary>
        void HasPreviewPeriodicCheck(object _)
        {
            var previewEditor = GetEditorThatControlsPreview();

            // Check if the return value of HasPreviewGUI has changed, and rebuild the contents containers if it did
            var hasPreview = previewEditor != null && previewEditor.HasPreviewGUI();
            if (hasPreview != m_LastHasPreviewPeriodicCheck)
            {
                RebuildContentsContainers();
                m_LastHasPreviewPeriodicCheck = hasPreview;
            }
        }

        [UsedImplicitly]
        protected virtual void OnDisable()
        {
            m_InspectedAssets = null;

            if (m_HasPreviewPeriodicCheckDelayer != null)
            {
                m_HasPreviewPeriodicCheckDelayer.Dispose();
                m_HasPreviewPeriodicCheckDelayer = null;
            }

            ClearPreviewables();

            // Persist the live scroll offset so it survives a code reload.
            if (m_ScrollView != null)
                m_LastVerticalScrollValue = m_ScrollView.verticalScroller.value;

            EditorApplication.focusChanged -= OnFocusChanged;
            Undo.undoRedoEvent -= OnUndoRedoPerformed;
            PrefabUtility.prefabInstanceUnpacked -= OnPrefabInstanceUnpacked;
            ObjectChangeEvents.changesPublished -= OnObjectChanged;

            rootVisualElement.UnregisterCallback<DragUpdatedEvent>(DragOverBottomArea);
            rootVisualElement.UnregisterCallback<DragPerformEvent>(DragPerformInBottomArea);
            rootVisualElement.UnregisterCallback<PointerDownEvent>(OnPointerDownInEmptyArea);
            rootVisualElement.UnregisterCallback<PointerUpEvent>(OnPointerUpInEmptyArea);
            rootVisualElement.UnregisterCallback<PointerMoveEvent>(OnPointerMoveInEmptyArea);
            rootVisualElement.UnregisterCallback<KeyUpEvent>(OnKeyUpInEmptyArea);
            rootVisualElement.UnregisterCallback<ContextualMenuPopulateEvent>(PopulateEmptyAreaMenu);
            rootVisualElement.UnregisterCallback<MouseEnterEvent>(OnMouseEnter);
            rootVisualElement.UnregisterCallback<MouseLeaveEvent>(OnMouseLeave);
            rootVisualElement.UnregisterCallback<FocusInEvent>(OnFocusIn);
            rootVisualElement.UnregisterCallback<FocusOutEvent>(OnFocusOut);

            m_AllPropertyEditors.Remove(this);
        }

        internal void SetPreviewPopOutStateAndRebuild(bool poppedOut)
        {
            m_IsPreviewPoppedOut = poppedOut;

            var draglineAnchor = m_SplitView?.Q(s_draglineAnchor);
            var previewContainer = m_SplitView?.Q(s_PreviewContainer);

            var displayStyle = m_IsPreviewPoppedOut ? DisplayStyle.None : DisplayStyle.Flex;

            if (previewContainer != null)
                previewContainer.style.display = displayStyle;
            if (draglineAnchor != null)
                draglineAnchor.style.display = displayStyle;

            RebuildContentsContainers();
        }

        private void OnMouseEnter(MouseEnterEvent e) => HoveredPropertyEditor = this;

        private void OnMouseLeave(MouseLeaveEvent e) => HoveredPropertyEditor = null;

        private void OnFocusIn(FocusInEvent e) => FocusedPropertyEditor = this;

        private void OnFocusOut(FocusOutEvent e) => FocusedPropertyEditor = null;

        [UsedImplicitly]
        protected virtual void OnLostFocus()
        {
            m_LabelGUI.OnLostFocus();
        }

        protected virtual bool CloseIfEmpty()
        {
            // We can rely on the tracker to always keep valid Objects
            // even after an assemblyreload or assetdatabase refresh.
            List<Object> locked = new List<Object>();
            tracker.GetObjectsLockedByThisTracker(locked);
            if (locked.Exists(o => o != null))
                return false;

            EditorApplication.delayCall += Close;
            return true;
        }

        [UsedImplicitly]
        protected virtual void OnInspectorUpdate()
        {
            // OnInspectorUpdate can get called before GUISkin.current is set
            if (GUISkin.current == null)
                return;

            if (CloseIfEmpty())
                return;

            // Check if scripts have changed without calling set dirty
            tracker.VerifyModifiedMonoBehaviours();
            InspectorUtility.DirtyLivePropertyChanges(tracker);

            if (!tracker.isDirty || !ReadyToRepaint())
                return;

            if (tracker.isDirty)
                UpdateHeader();

            Repaint();
        }

        [UsedImplicitly]
        protected virtual void OnGUI()
        {
            if (m_FirstInitialize)
                RebuildContentsContainers();
            else
                m_HasPreviewPeriodicCheckDelayer?.Execute();
        }

        [AutoStaticsCleanupOnCodeReload]
        static List<Editor> s_Editors = new List<Editor>();

        [UsedImplicitly]
        protected virtual void Update()
        {
            ActiveEditorTracker.Internal_GetActiveEditorsNonAlloc(tracker, s_Editors);
            if (s_Editors.Count == 0)
                return;

            bool wantsRepaint = false;
            foreach (var myEditor in s_Editors)
            {
                if (myEditor != null && myEditor.RequiresConstantRepaint() && !EditorUtility.IsHiddenInInspector(myEditor))
                    wantsRepaint = true;
            }

            m_EditorElementUpdater.CreateInspectorElementsForMilliseconds(k_CreateInspectorElementTargetUpdateTime);

            if (wantsRepaint && m_lastRenderedTime + 0.033f < EditorApplication.timeSinceStartup)
            {
                m_lastRenderedTime = EditorApplication.timeSinceStartup;
                Repaint();
            }

            if (m_InspectedObject && !string.Equals(m_ExpectedTitle, titleContent.text))
                UpdateWindowObjectNameTitle();
        }

        internal static IEnumerable<PropertyEditor> GetPropertyEditors()
        {
#pragma warning disable UAC2001 // Avoid Linq
            return m_AllPropertyEditors.AsEnumerable();
#pragma warning restore UAC2001
        }

        protected void SetMode(InspectorMode mode)
        {
            if (m_InspectorMode != mode)
            {
                m_InspectorMode = mode;
                RefreshTitle();
                UpdateInspectorModeStyle();
                // Clear the editors Element so that a real rebuild is done
                editorsElement.Clear();
                m_EditorElementUpdater.Clear();
                tracker.inspectorMode = mode;
                m_ResetKeyboardControl = true;
                SceneView.SetActiveEditorsDirty(true);
            }
        }

        protected void SetTitle(Object obj)
        {
            var objTitle = ObjectNames.GetInspectorTitle(obj);
            var titleTooltip = objTitle;

            if (obj is GameObject go)
                titleTooltip = EditorUtility.GetHierarchyPath(go);
            else if (obj is Component c)
                titleTooltip = $"{EditorUtility.GetHierarchyPath(c.gameObject)} ({objTitle})";
            else if (GlobalObjectId.TryParse(m_GlobalObjectId, out var gid))
                titleTooltip = AssetDatabase.GUIDToAssetPath(gid.assetGUID);

            m_ExpectedTitle = string.IsNullOrEmpty(obj.name) ? objTitle : obj.name;
            titleContent = new GUIContent(m_ExpectedTitle, EditorGUIUtility.LoadIconRequired("UnityEditor.InspectorWindow"), titleTooltip);
            titleContent.image = AssetPreview.GetMiniThumbnail(obj);
        }

        protected virtual void RefreshTitle()
        {
            var obj = GetInspectedObject();
            if (!obj)
                return;
            SetTitle(obj);
        }

        private VisualElement FindVisualElementInTreeByClassName(string elementClassName)
        {
            return rootVisualElement.Q(className: elementClassName);
        }

        internal static void ClearVersionControlBarState()
        {
            var vco = VersionControlManager.activeVersionControlObject;
            if (vco != null)
                vco.GetExtension<IInspectorWindowExtension>()?.InvalidateVersionControlBarState();
            m_VersionControlBarState.Clear();
        }

        protected void LoadVisualTreeFromUxml()
        {
            var tpl = EditorGUIUtility.Load("UXML/InspectorWindow/InspectorWindow.uxml") as VisualTreeAsset;
            var fContainer = rootVisualElement.Query(null, s_MainContainerClassName).First();
            VisualElement container = fContainer ?? tpl.Instantiate();
            container.AddToClassList(s_MainContainerClassName);
            rootVisualElement.hierarchy.Add(container);
            m_ScrollView = container.Q<ScrollView>();
            var viewport = container.Q<VisualElement>("unity-content-viewport");
            viewport.AddToClassList("unity-inspector-viewport");

            m_DebugInfoPanel = container.Q<VisualElement>(className: s_DebugInfoClassName);
            m_DebugInfoLabel = m_DebugInfoPanel.Q<Label>();
            m_ExitDebugModeButton = container.Q<Button>();
            m_ExitDebugModeButton.tooltip = k_ExitDebugButtonTooltip;
            m_ExitDebugModeButton.clickable.clicked += SetNormal;

            // We need to disable view-data persistence on the scrollbars of the ScrollView.
            // There are a bunch of places that assume the Inspector will always refresh
            // fully scrolled up. Users also had this behaviour since the beginning of time.
            // While we need m_ScrollView to have a view data key so users inside of an Editor
            // can use view data persistence, adding a key will enable persistence of the
            // scrollbars.
            m_ScrollView.verticalScroller.viewDataKey = null;
            m_ScrollView.horizontalScroller.viewDataKey = null;
            m_ScrollView.verticalScroller.slider.viewDataKey = null;
            m_ScrollView.horizontalScroller.slider.viewDataKey = null;

            var multiContainer = rootVisualElement.Q(className: s_MultiEditClassName);
            multiContainer.Query<TextElement>().ForEach((label) => label.text = L10n.Tr(label.text, null));
            multiContainer.RemoveFromHierarchy();

            m_MultiEditLabel = multiContainer;

            rootVisualElement.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            rootVisualElement.AddStyleSheetPath("StyleSheets/InspectorWindow/InspectorWindow.uss");
        }

        private void OnGeometryChanged(GeometryChangedEvent e)
        {
            if (m_PreviewResizer.GetExpanded())
            {
                if (previewAndLabelElement.layout.height > 0 &&
                    rootVisualElement.layout.height <= k_MinimumRootVisualHeight + m_PreviewResizer.containerMinimumHeightExpanded)
                {
                    m_PreviewResizer.SetExpanded(false);
                }
            }
        }

        internal static void ClearAndRebuildAll()
        {
            // Needs to be delayCall because it forces redrawing of UI which messes with the current IMGUI context of the Settings window.
            EditorApplication.delayCall += ClearAndRebuildAllDelayed;
        }

        static void ClearAndRebuildAllDelayed()
        {
            // Cannot use something like EditorUtility.ForceRebuildInspectors() because this only refreshes
            // the inspector's values and IMGUI state, but otherwise, if the target did not change we
            // re-use the Editors. We need a special clear function to properly recreate the UI using
            // the new setting.
            var propertyEditors = Resources.FindObjectsOfTypeAll<PropertyEditor>();
            foreach (var propertyEditor in propertyEditors)
                propertyEditor.ClearEditorsAndRebuild();
        }

        internal void ClearEditorsAndRebuild()
        {
            // Clear the editors Element so that a real rebuild is done
            editorsElement.Clear();
            m_EditorElementUpdater.Clear();
            RebuildContentsContainers();
        }

        private void SetDebug()
        {
            inspectorMode = InspectorMode.Debug;
        }

        private void SetNormal()
        {
            inspectorMode = InspectorMode.Normal;
        }

        private void SetDebugInternal()
        {
            inspectorMode = InspectorMode.DebugInternal;
        }

        private void UpdateInspectorModeStyle()
        {
            switch (inspectorMode)
            {
                case InspectorMode.Normal:
                {
                    m_DebugInfoPanel.style.display = DisplayStyle.None;
                    break;
                }
                case InspectorMode.Debug:
                {
                    m_DebugInfoPanel.style.display = DisplayStyle.Flex;
                    m_DebugInfoPanel.tooltip = k_DebugInfoPanelTooltip;
                    m_DebugInfoLabel.text = k_DebugModeLabel;
                    m_ExitDebugModeButton.text = k_ExitDebugModeButton;

                    break;
                }
                case InspectorMode.DebugInternal:
                {
                    m_DebugInfoPanel.style.display = DisplayStyle.Flex;
                    m_DebugInfoPanel.tooltip = null;
                    m_DebugInfoLabel.text = k_DebugInternalModeLabel;
                    m_ExitDebugModeButton.text = k_ExitDebugInternalModeButton;

                    break;
                }
                default:
                {
                    throw new ArgumentOutOfRangeException(nameof(inspectorMode), inspectorMode, null);
                }
            }
        }

        public virtual void AddDebugItemsToMenu(GenericMenu menu)
        {
            menu.AddItem(L10n.TextContent("Normal", null, null, null), m_InspectorMode == InspectorMode.Normal, SetNormal);
            menu.AddItem(L10n.TextContent("Debug", null, null, null), m_InspectorMode == InspectorMode.Debug, SetDebug);

            if (Unsupported.IsDeveloperMode())
            {
                menu.AddItem(L10n.TextContent("Debug-Internal", null, null, null), m_InspectorMode == InspectorMode.DebugInternal, SetDebugInternal);
            }
        }

        public virtual void AddItemsToMenu(GenericMenu menu)
        {
            AddDebugItemsToMenu(menu);
            menu.AddSeparator(String.Empty);

            if (IsAnyComponentCollapsed())
                menu.AddItem(L10n.TextContent("Expand All Components", null, null, null), false, ExpandAllComponents);
            else
                menu.AddDisabledItem(L10n.TextContent("Expand All Components", null, null, null));

            if (IsAnyComponentExpanded())
                menu.AddItem(L10n.TextContent("Collapse All Components", null, null, null), false, CollapseAllComponents);
            else
                menu.AddDisabledItem(L10n.TextContent("Collapse All Components", null, null, null));

            if (m_Tracker != null)
            {
                bool addedSeparator = false;
                foreach (var editor in m_Tracker.activeEditors)
                {
                    var menuContainer = editor as IHasCustomMenu;
                    if (menuContainer != null)
                    {
                        if (!addedSeparator)
                        {
                            menu.AddSeparator(String.Empty);
                            addedSeparator = true;
                        }
                        menuContainer.AddItemsToMenu(menu);
                    }
                }
            }

            menu.AddSeparator("");
            menu.AddItem(L10n.TextContent("Ping", null, null, null), false, () => EditorGUIUtility.PingObject(GetInspectedObject()));
            menu.AddItem(L10n.TextContent("Open in Import Activity Window", null, null, null), false, () => ImportActivityWindow.OpenFromPropertyEditor(GetInspectedObject()));
        }

        private void SetTrackerExpandedState(ActiveEditorTracker tracker, int editorIndex, bool expanded)
        {
            tracker.SetVisible(editorIndex, expanded ? 1 : 0);
            var editor = tracker.activeEditors[editorIndex];
            if (editor != null)
                editor.SetInspectorExpanded(expanded);
        }

        protected void ExpandAllComponents()
        {
            var editors = tracker.activeEditors;
            for (int i = 1; i < editors.Length; i++)
                SetTrackerExpandedState(tracker, i, expanded: true);
        }

        protected bool IsAnyComponentCollapsed()
        {
            if (Selection.activeGameObject == null)
                return false; // If the selection is not a game object then disable the option.

            var editors = tracker.activeEditors;
            for (int i = 1; i < editors.Length; i++)
            {
                if (tracker.GetVisible(i) == 0)
                    return true;
            }
            return false;
        }

        protected void CollapseAllComponents()
        {
            var editors = tracker.activeEditors;
            for (int i = 1; i < editors.Length; i++)
                SetTrackerExpandedState(tracker, i, expanded: false);
        }

        protected bool IsAnyComponentExpanded()
        {
            if (Selection.activeGameObject == null)
                return false;

            var editors = this.tracker.activeEditors;
            for (int i = 1; i < editors.Length; i++)
            {
                if (this.tracker.GetVisible(i) == 1)
                    return true;
            }
            return false;
        }

        protected bool LoadPersistedObject()
        {
            if (String.IsNullOrEmpty(m_GlobalObjectId))
                return false;

            if (!GlobalObjectId.TryParse(m_GlobalObjectId, out var gid))
                return false;

            m_InspectedObject = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid);
            if (m_InspectedObject)
            {
                SetTitle(m_InspectedObject);
                m_Tracker.SetObjectsLockedByThisTracker(new List<Object> { m_InspectedObject });
            }
            else
            {
                // Failed to load object, lets close this property editor.
                EditorApplication.delayCall += Close;
                return false;
            }

            return true;
        }

        protected virtual void CreateTracker()
        {
            if (m_Tracker != null)
                return;

            m_Tracker = new ActiveEditorTracker { inspectorMode = InspectorMode.Normal };
            if (LoadPersistedObject())
            {
                m_Tracker.ForceRebuild();
            }
        }

        private void OnTrackerRebuilt()
        {
            ExtractPrefabComponents();
            // tracker gets rebuilt when selection or objects change; make sure to recalc which VCS
            // buttons are shown
            ClearVersionControlBarState();
        }

        private void OnObjectChanged(ref ObjectChangeEventStream stream)
        {
            var inspectedObject = GetInspectedObject();
            if (inspectedObject == null)
                return;
            var inspectedEntityId = inspectedObject.GetEntityId();

            for (int i = 0; i < stream.length; ++i)
            {
                var eventType = stream.GetEventType(i);
                if (eventType == ObjectChangeKind.ChangeGameObjectOrComponentProperties)
                {
                    stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var e);
                    if (e.entityId == inspectedEntityId)
                    {
                        UpdateWindowObjectNameTitle();
                        return;
                    }
                }
            }
        }

        protected virtual void UpdateWindowObjectNameTitle()
        {
            var obj = GetInspectedObject();
            if (obj != null)
            {
                m_ExpectedTitle = string.IsNullOrEmpty(obj.name) ? ObjectNames.GetInspectorTitle(obj) : obj.name;
                titleContent.text = m_ExpectedTitle;
            }
            Repaint();
        }

        void OnUndoRedoPerformed(in UndoRedoInfo info)
        {
            // Fix for a swapping an `m_Script` field in debug mode followed by an undo/redo. This causes the serialized object
            // to be reset back to it's previous type. The editor instance remains the same, the serialized object remains the same and property iterators return
            // the previous type properties. This breaks most assumptions in the inspectors and property drawers and causes numerous errors. As a patch we do a nuclear
            // rebuild of everything if this state is detected.
            var editors = tracker.activeEditors;
            for (var i = 0; i < m_EditorTargetTypes.Count && i < editors.Length; i++)
            {
                var targetType = editors[i].target ? editors[i].target.GetType() : null;

                if (targetType == m_EditorTargetTypes[i])
                    continue;

                ActiveEditorTracker.sharedTracker.ForceRebuild();
            }

            // We need to detect and rebuild removed or suppressed component titlebars if the
            // backend changes. Situations where this detection is needed is when:
            // 1) Undo could cause a removed component to become a suppressed component and vice versa
            // 2) Undo after replacing with a new prefab instance that has the same component count but the previous had a removed component.
            // Other cases will cause the number of Editors to change which will result in the tracker being rebuilt already.
            var prevRemovedComponents = new HashSet<Component>(m_RemovedComponents ?? new HashSet<Component>());
            var prevSuppressedComponents = new HashSet<Component>(m_SuppressedComponents ?? new HashSet<Component>());
            var prevComponentsInPrefabSource = new HashSet<Component>(m_ComponentsInPrefabSource ?? Array.Empty<Component>());
            var prevRemovedDataComponents = new HashSet<EntityId>(m_RemovedDataComponents ?? new List<EntityId>());
            ExtractPrefabComponents();
            if (!prevRemovedComponents.SetEquals(m_RemovedComponents ?? new HashSet<Component>())  ||
                !prevSuppressedComponents.SetEquals(m_SuppressedComponents ?? new HashSet<Component>()) ||
                !prevComponentsInPrefabSource.SetEquals(m_ComponentsInPrefabSource ?? Array.Empty<Component>()) ||
                !prevRemovedDataComponents.SetEquals(m_RemovedDataComponents))
            {
                RebuildContentsContainers();
            }
        }

        private void DetermineInsertionPointOfVisualElementForRemovedComponent(int targetGameObjectIndex, Editor[] editors)
        {
            // Calculate which editor should have the removed component visual element added, if any.
            // The visual element for removed components is added to the top of the chosen editor.
            // It is assumed the asset components comes in the same order in the editors list, but there can be additional added
            // components in the editors list, i.e. the editors for assets components can't be moved by the user
            // Added components can appear anywhere in the editors list
            if (m_RemovedComponentDict == null)
                m_RemovedComponentDict = new Dictionary<int, List<Component>>();
            if (m_AdditionalRemovedComponents == null)
                m_AdditionalRemovedComponents = new List<Component>();

            m_RemovedComponentDict.Clear();
            m_AdditionalRemovedComponents.Clear();

            int editorIndex = targetGameObjectIndex + 1;

            foreach(var sourceComponent in m_ComponentsInPrefabSource)
            {
                // editorCounter is used to look forward in the list of editor, this is because added components might have be inserted between prefab components
                // it starts at editorIndex because there is no need to look at the previous editors, based on the assumption that asset components and instance components
                // always comes in the same order
                int editorCounter = editorIndex;

                // Move forwards through the list of editors to find one that matches the asset component
                while (editorCounter < editors.Length)
                {
                    // A data component editor has no Object target, and data components come after every Component
                    if (!editors[editorCounter].hasUnityObjectTargets)
                    {
                        ++editorCounter;
                        continue;
                    }

                    Object editorTarget = editors[editorCounter].target;

                    // Skip added Components
                    if (editorTarget is Component && PrefabUtility.GetPrefabInstanceHandle(editorTarget) == null)
                    {
                        // If editorIndex and editorCounter are identical we also increment the editor index because we don't
                        // want to add the removed component visual element to added components editors
                        // For consistency the visual element for removed components are never added to added components, so if the current
                        // editor is an added component we skip the current editor
                        if (editorIndex == editorCounter)
                            ++editorIndex;
                        ++editorCounter;
                        continue;
                    }

                    Object correspondingSource = PrefabUtility.GetCorrespondingObjectFromSource(editorTarget);
                    if (correspondingSource == sourceComponent)
                    {
                        // When we found an editor that matches the asset component, we move the start index because we don't have to test
                        // this editor again
                        editorIndex = editorCounter + 1;
                        break;
                    }

                    ++editorCounter;
                }

                // If the forward looking counter has reached the end of the editors list, the component must have been removed from the instance
                if (editorCounter >= editors.Length)
                {
                    // If the editorIndex has also reached the end we have removed components at the end of the list and those need to have their
                    // visual element added separately
                    if (editorIndex >= editors.Length)
                    {
                        m_AdditionalRemovedComponents.Add(sourceComponent);
                    }
                    else
                    {
                        if (!m_RemovedComponentDict.ContainsKey(editorIndex))
                            m_RemovedComponentDict.Add(editorIndex, new List<Component>());

                        m_RemovedComponentDict[editorIndex].Add(sourceComponent);
                    }
                }
            }
        }

        private void ExtractPrefabComponents()
        {
            m_LastInitialEditorEntityId = m_Tracker.activeEditors.Length == 0 ? EntityId.None: m_Tracker.activeEditors[0].GetEntityId();

            m_ComponentsInPrefabSource = null;
            m_RemovedComponentDict = null;
            m_AdditionalRemovedComponents = null;
            if (m_RemovedComponents == null)
            {
                m_RemovedComponents = new HashSet<Component>();
                m_SuppressedComponents = new HashSet<Component>();
            }
            m_RemovedComponents.Clear();
            m_SuppressedComponents.Clear();
            if (m_RemovedDataComponents == null)
                m_RemovedDataComponents = new List<EntityId>();
            m_RemovedDataComponents.Clear();

            if (m_Tracker.activeEditors.Length == 0)
                return;
            if (m_Tracker.activeEditors[0].targets.Length != 1)
                return;

            GameObject go = m_Tracker.activeEditors[0].target as GameObject;
            if (go == null && m_Tracker.activeEditors[0] is PrefabImporterEditor)
                go = m_Tracker.activeEditors[1].target as GameObject;
            if (go == null)
                return;

            GameObject sourceGo = PrefabUtility.GetCorrespondingConnectedObjectFromSource(go);
            if (sourceGo == null)
                return;

            // Removed data components are tracked in m_RemovedDataComponents
            var componentsInPrefabSource = new List<Component>();
            sourceGo.GetComponents(componentsInPrefabSource);
            componentsInPrefabSource.RemoveAll(component => component is { isDataComponent: true });
            m_ComponentsInPrefabSource = componentsInPrefabSource.ToArray();
            Component[] actuallyRemovedComponents = PrefabUtility.GetRemovedComponents(PrefabUtility.GetPrefabInstanceHandle(go));
            var removedComponentsList = PrefabOverridesUtility.GetRemovedComponentsForSingleGameObject(go);
            for (int i = 0; i < removedComponentsList.Count; i++)
            {
                if (actuallyRemovedComponents.Contains(removedComponentsList[i].assetComponent))
                    m_RemovedComponents.Add(removedComponentsList[i].assetComponent);
                else
                    m_SuppressedComponents.Add(removedComponentsList[i].assetComponent);
            }
            m_RemovedDataComponents.AddRange(PrefabUtility.GetRemovedDataComponents(go));
        }

        protected void CreatePreviewables()
        {
            if (m_Previews != null)
                return;

            m_Previews = new List<IPreviewable>();

            var activeEditors = tracker?.activeEditors;
            if (activeEditors == null || activeEditors.Length == 0)
                return;

            foreach (var editor in activeEditors)
            {
                var previews = GetPreviewsForType(editor);
                foreach (var preview in previews)
                {
                    m_Previews.Add(preview);
                }
            }
        }

        protected void ClearPreviewables()
        {
            if (m_Previews == null)
                return;
            for (int i = 0, c = m_Previews.Count; i < c; i++)
            {
                // Custom previews are user code; one that throws must not skip the others or the caller's cleanup.
                try
                {
                    m_Previews[i]?.Cleanup();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
            m_Previews = null;
        }

        private Dictionary<Type, List<Type>> GetPreviewableTypes()
        {
            // We initialize this list once per PropertyEditor, instead of globally.
            // This means that if the user is debugging an IPreviewable structure,
            // the PropertyEditor can be closed and reopened to refresh this list.
            //
            if (m_PreviewableTypes == null)
            {
                InspectorWindowUtils.GetPreviewableTypes(out m_PreviewableTypes);
            }

            return m_PreviewableTypes;
        }

        private IReadOnlyCollection<IPreviewable> GetPreviewsForType(Editor editor)
        {
            // Retrieve the type we are looking for.
            if (editor == null || editor.target == null)
                return Array.Empty<IPreviewable>();

            Type targetType = editor.target.GetType();
            var previewableTypes = GetPreviewableTypes();
            if (previewableTypes == null || !previewableTypes.TryGetValue(targetType, out var previewerList) || previewerList == null)
                return Array.Empty<IPreviewable>();

            List<IPreviewable> previews = new List<IPreviewable>();
            foreach (var previewerType in previewerList)
            {
                var instance = Activator.CreateInstance(previewerType);

                if (instance is IPreviewable preview)
                {
                    preview.Initialize(editor.targets);
                    previews.Add(preview);
                }
            }

            return previews;
        }

        private void ClearTrackerDirtyOnRepaint()
        {
            if (Event.current.type == EventType.Repaint)
            {
                tracker.ClearDirty();
            }
        }

        public IMGUIContainer CreateIMGUIContainer(Action onGUIHandler, string name = null)
        {
            IMGUIContainer result = null;
            if (m_TrackerResetInserted)
            {
                result = new IMGUIContainer(onGUIHandler);
            }
            else
            {
                m_TrackerResetInserted = true;
                result = new IMGUIContainer(() =>
                {
                    ClearTrackerDirtyOnRepaint();
                    onGUIHandler();
                });
            }

            if (name != null)
            {
                result.name = name;
            }

            return result;
        }

        static readonly ProfilerMarker k_CreateInspectorElements = new ProfilerMarker("PropertyEditor.CreateInspectorElements");

        protected virtual void BeginRebuildContentContainers() {}
        protected virtual void EndRebuildContentContainers() {}
        internal virtual void RebuildContentsContainers()
        {
            // Capture the live scroll offset before teardown so it survives the rebuild. Skip on the
            // first rebuild after a code reload, where the ScrollView is freshly at 0 and the
            // serialized value is authoritative.
            if (!m_FirstInitialize && m_ScrollView != null)
                m_LastVerticalScrollValue = m_ScrollView.verticalScroller.value;

            ClearPreviewables();
            m_TypeSelectionList = null;
            m_FirstInitialize = false;
            editorsWithImportedObjectLabel.Clear();
            m_LastInitialEditorEntityId = EntityId.None;

            if (m_RemovedPrefabComponentsElement != null)
            {
                m_RemovedPrefabComponentsElement.RemoveFromHierarchy();
                m_RemovedPrefabComponentsElement = null;
            }

            if (m_RemovedComponentDict != null)
            {
                m_RemovedComponentDict = null;
                m_AdditionalRemovedComponents = null;
            }

            BeginRebuildContentContainers();

            ResetKeyboardControl();

            var addComponentButton = rootVisualElement.Q(className: s_AddComponentClassName);
            if (addComponentButton != null)
                addComponentButton.Clear();
            if (versionControlElement != null)
                versionControlElement.Clear();
            if (previewAndLabelElement != null)
                previewAndLabelElement.Clear();

            Editor[] editors = tracker.activeEditors;

            // Fix for a swapping an `m_Script` field in debug mode followed by an undo/redo. This causes the serialized object to be reset back to it's previous type.
            // The editor instance remains the same, the serialized object remains the same and property iterators return the previous type properties.
            // Here we track the last built editor types which is compared during the next undo-redo operation.
            m_EditorTargetTypes.Clear();
            foreach (var editor in editors)
                m_EditorTargetTypes.Add(editor.targetType);

            if (editors.Length > 0 && versionControlElement != null)
            {
                versionControlElement.Add(CreateIMGUIContainer(
                    () => VersionControlBar(editors)));
            }

            DrawEditors(editors);

            var labelMustBeAdded = editorsElement != null && m_MultiEditLabel.parent != editorsElement;

            // The PrefabImporterEditor can hide its imported objects if it detects missing scripts. In this case
            // do not add the multi editing warning
            var assetImporter = GetAssetImporter(editors);
            if (assetImporter != null && !assetImporter.showImportedObject)
                labelMustBeAdded = false;

            if (tracker.hasComponentsWhichCannotBeMultiEdited)
            {
                if (editors.Length == 0 && !tracker.isLocked && Selection.objects.Length > 0 && editorsElement != null)
                {
                    editorsElement.Add(CreateIMGUIContainer(DrawSelectionPickerList));
                }
                else
                {
                    if (labelMustBeAdded && editorsElement != null)
                    {
                        editorsElement.Add(m_MultiEditLabel);
                    }
                }
            }
            else if (m_MultiEditLabel != null)
            {
                m_MultiEditLabel.RemoveFromHierarchy();
            }

            if (addComponentButton != null && editors.Length > 0 && RootEditorUtils.SupportsAddComponent(editors))
            {
                addComponentButton.Add(CreateIMGUIContainer(() =>
                {
                    EditorGUI.indentLevel = 0;
                    AddComponentButton(editors);
                }));
            }

            if (m_SplitView == null)
            {
                m_SplitView = rootVisualElement.Q<TwoPaneSplitView>();

                // Hide the dragline by default until we determine what kind of preview (UITK or IMGUI) we have
                m_SplitView.Q(s_draglineAnchor).style.display = DisplayStyle.None;
            }

            ClearPreview();

            if (m_PreviewResizer != null && editors.Length > 0)
            {
                if (previewAndLabelElement != null)
                {
                    CreatePreviewables();
                    m_SelectedPreview = GetEditorThatControlsPreview();
                    ResetPreviewContainer();
                }

                // Footer
                if (previewAndLabelElement?.childCount == 0)
                {
                    var footerContainer = CreateIMGUIContainer(DrawFooter, s_Footer);
                    previewAndLabelElement.Add(footerContainer);
                }
            }

            k_CreateInspectorElements.Begin();
            // Only trigger the fixed count and viewport creation if this is the first build. Otherwise let the update method handle it.
            if (m_EditorElementUpdater.Position == 0 && editors.Length > 0)
            {
                // Force create a certain number of inspector elements without invoking a layout pass.
                // We always want a minimum number of elements to be added.
                m_EditorElementUpdater.CreateInspectorElementsWithoutLayout(k_CreateInspectorElementMinCount);

                // Continue creating elements until the viewport is full.
                m_EditorElementUpdater.CreateInspectorElementsForViewport(m_ScrollView, editorsElement);
            }
            k_CreateInspectorElements.End();

            // Don't restore while an editor still points at a destroyed target, as happens for a moment when exiting
            // Play mode. Building to the offset runs a layout pass, and the reused elements of those editors still hold
            // IMGUI handlers that read the destroyed target (UUM-153587). The tracker rebuilds again once the targets are
            // valid, and the offset is restored then. Nothing lays out in between, so the live offset is kept until then.
            var restoreScroll = m_LastVerticalScrollValue > 0f && m_ScrollView != null && !HasEditorWithDestroyedTarget(editors);

            // When restoring scroll, build just enough editors for the saved offset to stay reachable, so it can be
            // re-applied below without the scroller clamping it to 0. The remaining editors keep building time-sliced.
            if (restoreScroll && editorsElement != null)
            {
                m_EditorElementUpdater.CreateInspectorElementsToReachScrollOffset(m_ScrollView, editorsElement, m_LastVerticalScrollValue);
            }

            rootVisualElement.MarkDirtyRepaint();

            ScriptAttributeUtility.ClearGlobalCache();

            EndRebuildContentContainers();

            // Re-apply the preserved scroll offset now that the content height is final.
            if (restoreScroll)
                m_ScrollView.verticalScroller.value = m_LastVerticalScrollValue;

            Repaint();
            RefreshTitle();
        }

        static bool HasEditorWithDestroyedTarget(Editor[] editors)
        {
            foreach (var editor in editors)
            {
                if (editor && editor.hasDestroyedObjectTarget)
                    return true;
            }
            return false;
        }

        void ClearPreview()
        {
            if (m_Previews == null)
            {
                if (m_SplitView?.fixedPane?.resolvedStyle != null)
                {
                    float height = m_SplitView.fixedPane.resolvedStyle.height;
                    if(height != 0 && height != m_PreviewMinHeight)
                        m_CachedPreviewHeight = height;
                }

                UpdatePreviewHeight(0);

                m_SelectedPreview = null;

                if(previewContainer?.childCount > 0 && m_PreviewRootElement != null && previewContainer.Q(m_PreviewRootElement.name) != null)
                    previewContainer.Remove(m_PreviewRootElement);

                var footer = previewAndLabelElement?.Q(s_Footer);
                if(previewAndLabelElement?.childCount > 0 && footer != null)
                    previewAndLabelElement.Remove(footer);
            }
        }

        protected virtual void ResetPreviewContainer()
        {
            if (previewAndLabelElement != null)
                previewAndLabelElement.Clear();

            VisualElement previewItem = null;

            if (m_SelectedPreview != null && m_SelectedPreview.HasPreviewGUI())
            {
                m_PreviewRootElement = new PreviewRootElement();

                previewContainer = m_SplitView.Q(s_PreviewContainer);
                previewContainer.Clear();
                previewContainer.style.minHeight = m_PreviewMinHeight;

                previewItem = m_SelectedPreview.CreatePreview(m_PreviewRootElement);
                var draglineAnchor = m_SplitView.Q(s_draglineAnchor);

                if (previewItem != null)
                {
                    // Temporary naming while in transition to UITK
                    InitUITKPreview();
                    previewContainer.Add(m_PreviewRootElement);

                    var displayStyle = m_IsPreviewPoppedOut ? DisplayStyle.None : DisplayStyle.Flex;
                    previewContainer.style.display = displayStyle;
                    draglineAnchor.style.display = displayStyle;
                }
                else if (previewAndLabelElement != null) // IMGUI fallback if no UITK preview found
                {
                    var previewAndLabelsContainer =
                        CreateIMGUIContainer(DrawPreviewAndLabels, s_PreviewContainer);
                    m_PreviewResizer.SetContainer(previewAndLabelsContainer, kBottomToolbarHeight);
                    previewAndLabelElement.Add(previewAndLabelsContainer);

                    previewContainer.style.display = DisplayStyle.None;
                    draglineAnchor.style.display = DisplayStyle.None;

                    if (previewContainer == null)
                        m_SplitView.Add(previewAndLabelElement);
                }
            }
        }

        void InitUITKPreview()
        {
            // Toolbar
            PrepareToolbar();
            UpdateHeader();

            // Dragline
            m_SplitView.AddToClassList(PreviewRootElement.Styles.ussClassName);
            var draglineAnchor = m_SplitView.Q(s_draglineAnchor);
            if (draglineAnchor != null)
                draglineAnchor.style.marginLeft = 0;
            var dragline = draglineAnchor.Q(s_dragline);
            dragline.style.height = m_PreviewMinHeight;
            dragline.RegisterCallback<GeometryChangedEvent>(e =>
                OnDraglineGeometryChange(m_PreviewRootElement, dragline));

            draglineAnchor.RegisterCallback<PointerUpEvent>(OnDragLineChange);
            UpdatePreviewHeight(m_CachedPreviewHeight);

            // IMGUI Preview
            VisualElement previewPane = m_PreviewRootElement.GetPreviewPane();
            if (previewPane.childCount == 0)
            {
                var previewAndLabelsContainer =
                    CreateIMGUIContainer(() => DrawPreview(m_SelectedPreview), "preview");
                previewPane.Add(previewAndLabelsContainer);
            }
        }

        private void OnDraglineGeometryChange(PreviewRootElement previewRoot, VisualElement dragline)
        {
            if (previewRoot == null)
                return;

            var header = previewRoot.GetHeader();
            var toolbar = previewRoot.GetButtonPane();
            var ellipsisMenu = previewRoot.GetEllipsisMenu();
            float margin = dragline.resolvedStyle.marginRight;

            if (header != null && toolbar != null && ellipsisMenu != null)
            {
                margin = toolbar.resolvedStyle.width + ellipsisMenu.resolvedStyle.width;
            }

            dragline.style.marginRight = margin;
        }

        internal void PrepareToolbar(bool isFloatingPreviewWindow = false)
        {
            if (!isFloatingPreviewWindow)
            {
                m_PreviewRootElement.GetEllipsisMenu().style.display = DisplayStyle.Flex;
                CreatePreviewEllipsisMenu();
            }
            else
            {
                m_PreviewRootElement.GetEllipsisMenu().style.display = DisplayStyle.None;
                m_PreviewRootElement.GetResizer().style.backgroundImage = null;
            }
        }

        internal void UpdateHeader()
        {
            PreviewRootElement toolbar = m_PreviewRootElement;
            if (toolbar == null)
                return;

            using var _ = ListPool<IPreviewable>.Get(out var editorsWithPreviews);
            GetEditorsWithPreviews(editorsWithPreviews);
            IPreviewable previewEditor = GetEditorThatControlsPreview(editorsWithPreviews);

            string label;
            if (previewEditor != null && previewEditor.HasPreviewGUI())
            {
                string userDefinedTitle = previewEditor.GetPreviewTitle().text;
                label = !String.IsNullOrEmpty(userDefinedTitle)? userDefinedTitle : Styles.preTitle.text;
            }
            else
            {
                label = Styles.labelTitle.text;
            }

            //If we have more than one component with Previews, show a DropDown menu.
            if (editorsWithPreviews.Count > 1)
            {
                SetupPreviewDropdown(toolbar, editorsWithPreviews, previewEditor);
                // disable label
                var labelElement = toolbar.GetTitle();
                labelElement.style.display = DisplayStyle.None;
            }
            else
            {
                // update title for the preview
                var labelElement = toolbar.GetTitle();
                labelElement.style.display = DisplayStyle.Flex;
                labelElement.text = label;

                // disable dropdown
                var dropdownElement = toolbar.GetDropdown();
                dropdownElement.style.display = DisplayStyle.None;
            }
        }

        void SetupPreviewDropdown(PreviewRootElement header, List<IPreviewable> editorsWithPreviews,
            IPreviewable currentPreview)
        {
            // Build the choices list with formatted titles.
            var choices = new List<string>();
            int selectedIndex = 0;

            for (int i = 0; i < editorsWithPreviews.Count; i++)
            {
                IPreviewable editor = editorsWithPreviews[i];
                GUIContent previewTitle = editor.GetPreviewTitle() ?? Styles.preTitle;

                string fullTitle;
                if (previewTitle == Styles.preTitle)
                {
                    string componentTitle = ObjectNames.GetTypeName(editor.target);
                    if (NativeClassExtensionUtilities.ExtendsANativeType(editor.target))
                    {
                        componentTitle = MonoScript.FromScriptedObject(editor.target).GetClass().Name;
                    }
                    fullTitle = previewTitle.text + " - " + componentTitle;
                }
                else
                {
                    fullTitle = previewTitle.text;
                }

                choices.Add(fullTitle);

                if (ReferenceEquals(editor, currentPreview) ||
                    (editor.GetType() == currentPreview?.GetType()
                     && editor.target == currentPreview.target))
                {
                    selectedIndex = i;
                }
            }

            var dropdown = header.GetDropdown();
            if (dropdown != null)
            {
                dropdown.choices = choices;
                dropdown.index = selectedIndex;
                dropdown.focusable = false;

                dropdown.UnregisterCallback<GeometryChangedEvent>(OnTitleGeometryChanged);
                dropdown.RegisterCallback<GeometryChangedEvent>(OnTitleGeometryChanged);

                dropdown.UnregisterValueChangedCallback(OnPreviewDropdownChanged);
                dropdown.RegisterValueChangedCallback(OnPreviewDropdownChanged);
            }
        }

        void OnTitleGeometryChanged(GeometryChangedEvent evt)
        {
            if (evt.newRect.width > 0)
            {
                var draglineAnchor = m_SplitView?.Q(s_draglineAnchor);
                if (draglineAnchor != null)
                {
                    // When dropdown is visible, add a margin to the dragline so that it doesn't overlap with the dropdown.
                    // Due to the dragline hierarchy complexity this is a simpler solution than trying to change the dragline position.
                    draglineAnchor.style.marginLeft = evt.newRect.width;
                }
            }
        }

        internal void SetSelectedPreviewIndex(int selectedPreviewIndex)
        {
            using var _ = ListPool<IPreviewable>.Get(out var editorsWithPreviews);
            GetEditorsWithPreviews(editorsWithPreviews);

            if (selectedPreviewIndex >= 0 && selectedPreviewIndex < editorsWithPreviews.Count)
            {
                m_SelectedPreview = editorsWithPreviews[selectedPreviewIndex];
                ResetPreviewContainer();
            }
        }

        protected virtual void OnPreviewDropdownChanged(ChangeEvent<string> evt)
        {
            var dropdown = evt.elementTarget as DropdownField;
            if (dropdown == null)
                return;

            using var _ = ListPool<IPreviewable>.Get(out var editorsWithPreviews);
            GetEditorsWithPreviews(editorsWithPreviews);

            int selectedIndex = dropdown.index;
            if (selectedIndex >= 0 && selectedIndex < editorsWithPreviews.Count)
            {
                m_SelectedPreview = editorsWithPreviews[selectedIndex];
                // In case of mixed UITK / IMGUI preview we need to rebuild the review window content
                ResetPreviewContainer();
            }
        }

        public bool showingPreview => m_SplitView?.fixedPane?.resolvedStyle.height > m_PreviewMinHeight;

        void UpdatePreviewHeight(float newHeight)
        {
            var draglineAnchor = m_SplitView?.Q(s_draglineAnchor);

            if (draglineAnchor != null && m_SplitView.fixedPane != null)
            {
                m_SplitView.fixedPane.style.height = newHeight;
                m_SplitView.fixedPaneDimension = newHeight;
                draglineAnchor.style.top = m_SplitView.resolvedStyle.height - newHeight;
            }
        }

        private void OnDragLineChange(PointerUpEvent evt)
        {
            var previewHeight = m_SplitView.fixedPane.resolvedStyle.height;
            var isSingleClick = (previewHeight == m_CachedPreviewHeight || previewHeight == m_PreviewMinHeight)
                                && Math.Abs(m_SplitView.m_Resizer.delta) <= 5;

            if (isSingleClick && evt.button == (int) MouseButton.LeftMouse)
            {
                ExpandCollapsePreview();
                return;
            }

            if (!showingPreview) return;
            m_CachedPreviewHeight = previewHeight;
        }

        internal void ExpandCollapsePreview()
        {
            if (showingPreview)
            {
                m_CachedPreviewHeight = m_SplitView.fixedPane.resolvedStyle.height;
                UpdatePreviewHeight(m_PreviewMinHeight);
            }
            else
            {
                UpdatePreviewHeight(m_CachedPreviewHeight);
            }
        }

        internal void AutoScroll(Vector2 mousePosition)
        {
            if (m_ScrollView != null)
            {
                // implement auto-scroll for easier component drag'n'drop,
                // we define a zone of height = k_AutoScrollZoneHeight
                // at the top/bottom of the scrollView viewport,
                // while dragging, when the mouse moves in these zones,
                // we automatically scroll up/down
                var localDragPosition = m_ScrollView.contentViewport.WorldToLocal(mousePosition);

                if (localDragPosition.y < k_AutoScrollZoneHeight)
                    m_ScrollView.verticalScroller.ScrollPageUp();
                else if (localDragPosition.y > m_ScrollView.contentViewport.rect.height - k_AutoScrollZoneHeight)
                    m_ScrollView.verticalScroller.ScrollPageDown();
            }
        }

        internal void ScrollTo(Vector2 position)
        {
            if (m_ScrollView != null)
            {
                var localDragPosition = m_ScrollView.contentViewport.WorldToLocal(position);

                if (localDragPosition.y < k_AutoScrollZoneHeight)
                    m_ScrollView.verticalScroller.value += localDragPosition.y - k_AutoScrollZoneHeight;
                else if (localDragPosition.y > m_ScrollView.contentViewport.rect.height - k_AutoScrollZoneHeight)
                    m_ScrollView.verticalScroller.value += localDragPosition.y - (m_ScrollView.contentViewport.rect.height - k_AutoScrollZoneHeight);
            }
        }

        private void DragOverBottomArea(DragUpdatedEvent dragUpdatedEvent)
        {
            if (DragAndDrop.objectReferences.Length > 0)
            {
                if (editorsElement != null && editorsElement.ContainsPoint(editorsElement.WorldToLocal(dragUpdatedEvent.mousePosition)))
                {
                    AutoScroll(dragUpdatedEvent.mousePosition);
                    return;
                }

                if (editorsElement != null)
                {
                    var lastChild = editorsElement.children.LastOrDefault();
                    if (lastChild == null)
                        return;

                    editorDragging.HandleDraggingInBottomArea(tracker.activeEditors, bottomAreaDropRectangle, lastChild.layout);
                }
            }
        }

        private void DragPerformInBottomArea(DragPerformEvent dragPerformedEvent)
        {
            if (editorsElement == null)
                return;

            if (editorsElement.ContainsPoint(editorsElement.WorldToLocal(dragPerformedEvent.mousePosition)))
                return;

            var lastChild = editorsElement.children.LastOrDefault();
            if (lastChild == null)
                return;

            editorDragging.HandleDragPerformInBottomArea(tracker.activeEditors, bottomAreaDropRectangle, lastChild.layout);
        }

        void OnPointerDownInEmptyArea(PointerDownEvent evt) => ShowEmptyAreaMenuIfRequested(evt, evt);
        void OnPointerUpInEmptyArea(PointerUpEvent evt) => ShowEmptyAreaMenuIfRequested(evt, evt);

        // Chorded button presses arrive as pointer moves
        void OnPointerMoveInEmptyArea(PointerMoveEvent evt) => ShowEmptyAreaMenuIfRequested(evt, evt);

        void OnKeyUpInEmptyArea(KeyUpEvent evt) => ShowEmptyAreaMenuIfRequested(evt, null);

        // The menu is only displayed when PopulateEmptyAreaMenu adds an item to it
        void ShowEmptyAreaMenuIfRequested(EventBase evt, IPointerEvent pointerEvent)
        {
            var menuManager = rootVisualElement.panel?.contextualMenuManager;
            if (menuManager == null || !menuManager.CheckIfEventMatches(evt))
                return;

            var element = evt.target as VisualElement;
            bool isInEmptyArea = pointerEvent != null ? IsInEmptyArea(element, pointerEvent.position) : IsOutsideComponentEditors(element);
            if (isInEmptyArea)
                menuManager.DisplayMenuIfEventMatches(evt, m_ScrollView);
        }

        // The empty area is the scroll view content outside the component editors, which have their own menus.
        internal bool IsInEmptyArea(VisualElement element, Vector2 worldPosition)
        {
            if (!IsOutsideComponentEditors(element) || !m_ScrollView.contentViewport.worldBound.Contains(worldPosition))
                return false;

            return editorsElement == null || !editorsElement.worldBound.Contains(worldPosition);
        }

        // Outside the component editors, which have their own menus. For the Menu key, the element is the focused one.
        internal bool IsOutsideComponentEditors(VisualElement element)
        {
            if (element == null || m_ScrollView == null)
                return false;

            // The viewport ignores picking, so below the content the pointer reaches the scroll view's internals or ancestors
            bool isScrollViewRelated = element == m_ScrollView || m_ScrollView.Contains(element) || element.Contains(m_ScrollView);
            if (!isScrollViewRelated)
                return false;

            return editorsElement == null || (element != editorsElement && !editorsElement.Contains(element));
        }

        void PopulateEmptyAreaMenu(ContextualMenuPopulateEvent evt)
        {
            if (m_ScrollView == null || evt.target != m_ScrollView)
                return;

            var targets = GetEmptyAreaMenuTargets();
            if (targets != null)
                AppendEmptyAreaMenuItems(evt.menu, targets);
        }

        GameObject[] GetEmptyAreaMenuTargets()
        {
            Editor[] editors = tracker.activeEditors;
            if (editors.Length == 0 || !RootEditorUtils.SupportsAddComponent(editors))
                return null;

            var editor = GetEditorAcceptingNewComponents(editors);
            if (editor == null)
                return null;

            var targets = new List<GameObject>(editor.targets.Length);
            foreach (var target in editor.targets)
            {
                if (target is GameObject gameObject && gameObject)
                    targets.Add(gameObject);
            }
            return targets.Count > 0 ? targets.ToArray() : null;
        }

        // With nothing copied there is no menu; a copied component that can't be pasted shows a disabled item.
        internal static void AppendEmptyAreaMenuItems(DropdownMenu menu, GameObject[] targets)
        {
            if (!ComponentUtility.HasComponentInPasteboard())
                return;

            var transformIds = GetTransformIds(targets);
            if (ComponentUtility.PasteComponentAsNew_Internal(transformIds, true))
                menu.AppendAction(k_PasteComponentAsNewMenuText, _ => ComponentUtility.PasteComponentAsNew_Internal(transformIds, false));
            else
                menu.AppendAction(k_PasteComponentAsNewMenuText, null, DropdownMenuAction.Status.Disabled);
        }

        // PasteComponentAsNew_Internal pastes onto the GameObject that owns each given component.
        static EntityId[] GetTransformIds(GameObject[] gameObjects)
        {
            var ids = new EntityId[gameObjects.Length];
            for (int i = 0; i < gameObjects.Length; ++i)
                ids[i] = gameObjects[i] ? gameObjects[i].transform.GetEntityId() : EntityId.None;
            return ids;
        }

        internal virtual Editor GetLastInteractedEditor()
        {
            return lastInteractedEditor;
        }

        protected IPreviewable GetEditorThatControlsPreview()
        {
            using var _ = ListPool<IPreviewable>.Get(out var editorsWithPreviews);
            GetEditorsWithPreviews(editorsWithPreviews);
            return GetEditorThatControlsPreview(editorsWithPreviews);
        }

        protected IPreviewable GetEditorThatControlsPreview(List<IPreviewable> editors)
        {
            if (editors.Count == 0)
                return null;

            if (m_SelectedPreview != null && m_SelectedPreview.target == null)
                m_SelectedPreview = null;

            if (m_SelectedPreview != null)
                return m_SelectedPreview;

            // Find last interacted editor, if not found check if we had an editor of similar type,
            // if not found use first editor that can show a preview otherwise return null.
            IPreviewable lastEditor = GetLastInteractedEditor();
            Type lastType = lastEditor?.GetType();

            IPreviewable firstEditorThatHasPreview = null;
            IPreviewable similarEditorAsLast = null;
            foreach (IPreviewable e in editors)
            {
                if (e == null || e.target == null)
                    continue;

                // If target is an asset, but not the same asset as the asset
                // of the first editor, then ignore it. This will prevent showing
                // preview of materials attached to a GameObject but should cover
                // future use cases as well.
                if (EditorUtility.IsPersistent(e.target) &&
                    AssetDatabase.GetAssetPath(e.target) != AssetDatabase.GetAssetPath(editors[0].target))
                    continue;

                // If main editor is an asset importer editor and this is an editor of the imported object, ignore.
                if (editors[0] is AssetImporterEditor && !(e is AssetImporterEditor))
                    continue;

                if (e.HasPreviewGUI())
                {
                    if (e == lastEditor)
                    {
                        m_SelectedPreview = e;
                        return m_SelectedPreview;
                    }

                    if (similarEditorAsLast == null && e.GetType() == lastType)
                        similarEditorAsLast = e;

                    if (firstEditorThatHasPreview == null)
                        firstEditorThatHasPreview = e;
                }
            }

            if (similarEditorAsLast != null)
                return similarEditorAsLast;

            if (firstEditorThatHasPreview != null)
                return firstEditorThatHasPreview;

            // Found no valid editor
            return null;
        }

        protected void GetEditorsWithPreviews(List<IPreviewable> outEditorsWithPreview)
        {
            Editor[] editors = tracker.activeEditors;

            outEditorsWithPreview.Clear();
            if (m_Previews == null) return;

            int i = -1;
            foreach (Editor e in editors)
            {
                ++i;
                if (!e || e.target == null)
                    continue;

                // If target is an asset, but not the same asset as the asset
                // of the first editor, then ignore it. This will prevent showing
                // preview of materials attached to a GameObject but should cover
                // future use cases as well.
                if (EditorUtility.IsPersistent(e.target) &&
                    AssetDatabase.GetAssetPath(e.target) != AssetDatabase.GetAssetPath(editors[0].target))
                    continue;

                if (!EditorUtility.IsPersistent(editors[0].target) && EditorUtility.IsPersistent(e.target))
                    continue;

                if (ShouldCullEditor(editors, i))
                    continue;

                // If main editor is an asset importer editor and this is an editor of the imported object, ignore.
                if (editors[0] is AssetImporterEditor && !(e is AssetImporterEditor))
                    continue;

                if (e.HasPreviewGUI())
                {
                    outEditorsWithPreview.Add(e);
                }
            }

            foreach (var previewable in m_Previews)
            {
                if (previewable != null && previewable.HasPreviewGUI())
                    outEditorsWithPreview.Add(previewable);
            }
        }

        internal virtual Object GetInspectedObject()
        {
            return m_InspectedObject;
        }

        private void ResetKeyboardControl()
        {
            if (m_ResetKeyboardControl)
            {
                GUIUtility.keyboardControl = 0;
                m_ResetKeyboardControl = false;
            }
        }

        internal static bool IsOpenForEdit(Object target)
        {
            if (EditorUtility.IsPersistent(target))
            {
                var assetPath = AssetDatabase.GetAssetPath(target);
                return Provider.PathHasMetaFile(assetPath) && AssetDatabase.IsMetaFileOpenForEdit(target);
            }

            return false;
        }

        private Object[] GetInspectedAssets()
        {
            // We use this technique to support locking of the inspector. An inspector locks via an editor, so we need to use an editor to get the selection
            Editor assetEditor = InspectorWindowUtils.GetFirstNonImportInspectorEditor(tracker.activeEditors);
            if (assetEditor != null && assetEditor.targets.Length == 1)
            {
                string assetPath = AssetDatabase.GetAssetPath(assetEditor.target);
                if (IsOpenForEdit(assetEditor.target) && !Directory.Exists(assetPath))
                    return assetEditor.targets;
            }

            // A locked view keeps showing what it was locked on, so its labels must not follow the selection.
            if (tracker.isLocked)
            {
                m_LockedObjects.Clear();
                tracker.GetObjectsLockedByThisTracker(m_LockedObjects);
                m_LockedObjects.RemoveAll(o => o == null || !EditorUtility.IsPersistent(o));
                return m_LockedObjects.ToArray();
            }

            // This is used if more than one asset is selected
            // Ideally the tracker should be refactored to track not just editors but also the selection that caused them, so we wouldn't need this
#pragma warning disable UAC2001 // Avoid Linq
            return Selection.objects.Where(EditorUtility.IsPersistent).ToArray();
#pragma warning restore UAC2001
        }

        protected virtual bool BeginDrawPreviewAndLabels() { return true; }
        protected virtual void EndDrawPreviewAndLabels(Event evt, Rect rect, Rect dragRect) {}
        protected virtual void CreatePreviewEllipsisMenu() {}

        protected TwoPaneSplitView m_SplitView = null;
        VisualElement previewContainer = null;
        internal PreviewRootElement m_PreviewRootElement = null;
        private void DrawPreviewAndLabels()
        {
            CreatePreviewables();
            var hasPreview = BeginDrawPreviewAndLabels();

            using var _ = ListPool<IPreviewable>.Get(out var editorsWithPreviews);
            GetEditorsWithPreviews(editorsWithPreviews);
            IPreviewable previewEditor = GetEditorThatControlsPreview(editorsWithPreviews);

            // Do we have a preview?
            m_HasPreview = previewEditor != null && previewEditor.HasPreviewGUI() && hasPreview;

            m_PreviewResizer.containerMinimumHeightExpanded = m_HasPreview ? k_InspectorPreviewMinTotalHeight : 0;

            Object[] assets = GetInspectedAssets();
            bool hasLabels = assets.Length > 0;
            bool hasBundleName = Array.Exists(assets, a => !(a is MonoScript) && AssetDatabase.IsMainAsset(a));

            if (!m_HasPreview && !hasLabels)
                return;

            Event evt = Event.current;

            // Preview / Asset Labels toolbar
            Rect dragRect;
            Rect dragIconRect = new Rect();
            const float dragPadding = 3f;
            const float minDragWidth = 20f;
            Rect rect = EditorGUILayout.BeginHorizontal(GUIContent.none, Styles.preToolbar, GUILayout.Height(kBottomToolbarHeight));
            {
                GUILayout.FlexibleSpace();
                dragRect = GUILayoutUtility.GetLastRect();

                GUIContent title;
                if (m_HasPreview)
                {
                    GUIContent userDefinedTitle = previewEditor.GetPreviewTitle();
                    title = userDefinedTitle ?? Styles.preTitle;
                }
                else
                {
                    title = Styles.labelTitle;
                }

                dragIconRect.x = dragRect.x + dragPadding;
                dragIconRect.y = dragRect.y + (kBottomToolbarHeight - Styles.dragHandle.fixedHeight) / 2;
                dragIconRect.width = dragRect.width - dragPadding * 2;
                dragIconRect.height = Styles.dragHandle.fixedHeight;

                //If we have more than one component with Previews, show a DropDown menu.
                if (editorsWithPreviews.Count > 1)
                {
                    Vector2 foldoutSize = Styles.preDropDown.CalcSize(title);
                    float maxFoldoutWidth = (dragIconRect.xMax - dragRect.xMin) - dragPadding - minDragWidth;
                    float foldoutWidth = Mathf.Min(maxFoldoutWidth, foldoutSize.x);
                    Rect foldoutRect = new Rect(dragRect.x, dragRect.y, foldoutWidth, foldoutSize.y);
                    dragRect.xMin += foldoutWidth;
                    dragIconRect.xMin += foldoutWidth;

                    if (GUI.Button(foldoutRect, title, Styles.preDropDown))
                    {
                        GUIContent[] panelOptions = new GUIContent[editorsWithPreviews.Count];
                        int selectedPreviewIndex = -1;
                        for (int index = 0; index < editorsWithPreviews.Count; index++)
                        {
                            IPreviewable currentEditor = editorsWithPreviews[index];
                            GUIContent previewTitle = currentEditor.GetPreviewTitle() ?? Styles.preTitle;

                            string fullTitle;
                            if (previewTitle == Styles.preTitle)
                            {
                                string componentTitle = ObjectNames.GetTypeName(currentEditor.target);
                                if (NativeClassExtensionUtilities.ExtendsANativeType(currentEditor.target))
                                {
                                    componentTitle = MonoScript.FromScriptedObject(currentEditor.target).GetClass()
                                        .Name;
                                }

                                fullTitle = previewTitle.text + " - " + componentTitle;
                            }
                            else
                            {
                                fullTitle = previewTitle.text;
                            }

                            panelOptions[index] = new GUIContent(fullTitle);
                            if (editorsWithPreviews[index] == previewEditor)

                            {
                                selectedPreviewIndex = index;
                            }
                        }

                        EditorUtility.DisplayCustomMenu(foldoutRect, panelOptions, selectedPreviewIndex,
                            OnPreviewSelected, editorsWithPreviews.ToArray());
                    }
                }
                else
                {
                    float maxLabelWidth = (dragIconRect.xMax - dragRect.xMin) - dragPadding - minDragWidth;
                    float labelWidth = Mathf.Min(maxLabelWidth, Styles.preToolbar2.CalcSize(title).x);
                    Rect labelRect = new Rect(dragRect.x, dragRect.y, labelWidth, dragRect.height);

                    dragIconRect.xMin = labelRect.xMax + dragPadding;

                    GUI.Label(labelRect, title, Styles.preToolbarLabel);
                }

                if (m_HasPreview && Event.current.type == EventType.Repaint)
                {
                    // workaround: To properly center the image because it already has a 1px bottom padding
                    dragIconRect.y += 1;
                    Styles.dragHandle.Draw(dragIconRect, GUIContent.none, false, false, false, false);
                }

                if (m_HasPreview && m_PreviewResizer.GetExpandedBeforeDragging())
                    previewEditor.OnPreviewSettings();

                EndDrawPreviewAndLabels(evt, rect, dragRect);
            }
            EditorGUILayout.EndHorizontal();

            // Logic for resizing and collapsing
            float previewSize;
            if (m_HasPreview)
            {
                // If we have a preview we'll use the ResizerControl which handles both resizing and collapsing
                previewSize = m_PreviewResizer.ResizeHandle(position, k_InspectorPreviewMinTotalHeight, k_MinAreaAbovePreview, kBottomToolbarHeight, dragRect);
            }
            else
            {
                // If we don't have a preview, just toggle the collapsible state with a button
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                    m_PreviewResizer.ToggleExpanded();

                previewSize = 0;
            }

            // If collapsed, early out
            if (!m_PreviewResizer.GetExpanded())
            {
                if (m_PreviousPreviewExpandedState)
                {
                    IMGUIContainer.MakeCurrentIMGUIContainerDirty();
                    m_PreviousPreviewExpandedState = false;
                }
                m_PreviousFooterHeight = previewSize;
                return;
            }

            // The preview / label area (not including the toolbar)
            GUILayout.BeginVertical(Styles.preBackground, GUILayout.Height(previewSize));
            {
                // Draw preview
                if (m_HasPreview)
                {
                    DrawPreview(previewEditor);
                }

                DrawFooter();

            }
            GUILayout.EndVertical();

            if (m_PreviousFooterHeight >= 0f && !FloatComparer.s_ComparerWithDefaultTolerance.Equals(previewSize, m_PreviousFooterHeight))
            {
                IMGUIContainer.MakeCurrentIMGUIContainerDirty();
            }

            m_PreviousFooterHeight = previewSize;
            m_PreviousPreviewExpandedState = m_PreviewResizer.GetExpanded();
        }

        private void DrawPreview(IPreviewable editor)
        {
            var previewRect = GUILayoutUtility.GetRect(0, 10240, 64, 10240);
            if (!float.IsNaN(previewRect.height) && !float.IsNaN(previewRect.width))
            {
                editor.DrawPreview(previewRect);
            }
        }

        private void DrawFooter()
        {
            Object[] assets = GetInspectedAssets();
            if (assets == null || assets.Length == 0)
                return;

            bool hasBundleName = Array.Exists(assets, a => !(a is MonoScript) && AssetDatabase.IsMainAsset(a));
            IPreviewable previewEditor = GetEditorThatControlsPreview();
            if (previewEditor == null || !previewEditor.HasPreviewGUI())
            {
                GUILayout.BeginVertical(Styles.footer);
                GUILayout.Label(Styles.labelTitle, Styles.preToolbarLabel);
                GUILayout.EndVertical();
            }

            if (m_InspectedAssets == null || !m_InspectedAssets.IsFor(assets))
                m_InspectedAssets = new InspectedAssets(assets);

            GUILayout.BeginVertical(Styles.footer);
            using (new EditorGUI.DisabledScope(m_InspectedAssets.labelsDisabled))
            {
                m_LabelGUI.OnLabelGUI(assets);
            }

            if (hasBundleName)
            {
                using (new EditorGUI.DisabledScope(m_InspectedAssets.assetBundleNameDisabled))
                {
                    m_AssetBundleNameGUI.OnAssetBundleNameGUI(m_InspectedAssets);
                }
            }
            GUILayout.EndVertical();
        }

        protected virtual void OnPreviewSelected(object userData, string[] options, int selected)
        {
            var availablePreviews = (IPreviewable[])userData;
            m_SelectedPreview = availablePreviews[selected];
            // In case of mixed UITK / IMGUI preview we need to rebuild the review window content
            ResetPreviewContainer();
        }

        internal static void VersionControlBar(Editor assetEditor) => VersionControlBar(new[] { assetEditor });

        internal static void VersionControlBar(Editor[] assetEditors)
        {
            Editor assetEditor = InspectorWindowUtils.GetFirstNonImportInspectorEditor(assetEditors);

            var vco = VersionControlManager.activeVersionControlObject;
            if (vco != null)
            {
                vco.GetExtension<IInspectorWindowExtension>()?.OnVersionControlBar(assetEditor);
                return;
            }

            if (!Provider.enabled)
                return;
            var vcsMode = VersionControlSettings.mode;
            if (vcsMode == ExternalVersionControl.Generic || vcsMode == ExternalVersionControl.Disabled || vcsMode == ExternalVersionControl.AutoDetect)
                return;

            var assetPath = AssetDatabase.GetAssetPath(assetEditor.target);
            Asset asset = Provider.GetAssetByPath(assetPath);
            if (asset == null)
                return;

            if (!VersionControlUtils.IsPathVersioned(asset.path))
                return;

            var connected = Provider.isActive;

            // Note: files under project settings do not have .meta files next to them,
            // but Provider.GetAssetByPath API helpfully (or unhelpfully, in this case)
            // checks if passed file ends with "meta" and says "here, take this asset instead"
            // if it exists -- so for files under project settings, it ends up returning
            // a valid entry for the non-existing meta file. So just don't do it.
            Asset metaAsset = null;
            if (Provider.PathHasMetaFile(asset.path))
                metaAsset = Provider.GetAssetByPath(assetPath.Trim('/') + ".meta");

            string currentState = asset.StateToString();
            string currentMetaState = metaAsset == null ? String.Empty : metaAsset.StateToString();

            // If VCS is enabled but disconnected, the assets will have "Updating" state most of the time,
            // but what we want to displays is a note that VCS is not connected.
            if (!connected)
            {
                if (EditorUserSettings.WorkOffline)
                    currentState = Styles.vcsOffline.text;
                else
                    currentState = string.Format(Styles.vcsNotConnected.text, Provider.GetActivePlugin().name);
                currentMetaState = currentState;
            }

            var hasAssetState = !string.IsNullOrEmpty(currentState);
            var hasMetaState = !string.IsNullOrEmpty(currentMetaState);

            // Cache AssetList for current selection and
            // figure out which buttons we'll need to show for them.
            if (s_VersionControlBarStateStatusVersion != VersionControlManager.statusVersion)
            {
                s_VersionControlBarStateStatusVersion = VersionControlManager.statusVersion;
                ClearVersionControlBarState();
            }

            VersionControlBarState state;
            if (!m_VersionControlBarState.TryGetValue(assetEditor, out state))
            {
                state = VersionControlBarState.Calculate(assetEditors, asset, connected);
                m_VersionControlBarState.Add(assetEditor, state);
            }
            // Based on that and the current inspector width, we might want to layout the VCS
            // bar in two rows to better fit status label & buttons.
            var approxSpaceForButtons = state.GetButtonCount() * 50;
            var useTwoRows = GUIView.current != null && GUIView.current.position.width * 0.5f < approxSpaceForButtons;

            var lineHeight = Styles.vcsBarStyleOneRow.fixedHeight;
            var barStyle = useTwoRows ? Styles.vcsBarStyleTwoRows : Styles.vcsBarStyleOneRow;
            GUILayout.BeginHorizontal(GUIContent.none, barStyle);
            var barRect = GUILayoutUtility.GetRect(GUIContent.none, barStyle, GUILayout.ExpandWidth(true));

            var icon = AssetDatabase.GetCachedIcon(assetPath) as Texture2D;
            var overlayRect = new Rect(barRect.x, barRect.y + 1, 28, 16);
            var iconRect = overlayRect;
            iconRect.x += 6;
            iconRect.width = 16;
            if (icon != null)
                GUI.DrawTexture(iconRect, icon);
            Overlay.DrawOtherOverlay(asset, metaAsset ?? asset, overlayRect);

            if (currentMetaState != currentState)
            {
                if (hasAssetState && hasMetaState)
                    currentState = currentState + "; meta: " + currentMetaState;
                else if (hasAssetState && metaAsset != null) // project settings don't even have .meta files; no point in adding "asset only" for them
                    currentState = currentState + " (asset only)";
                else if (hasMetaState)
                    currentState = currentMetaState + " (meta only)";
            }

            var buttonsRect = barRect;
            buttonsRect.yMin = buttonsRect.yMax - lineHeight;
            var buttonX = VersionControlBarButtons(state, buttonsRect, connected);
            var textRect = barRect;
            textRect.height = lineHeight;
            textRect.xMin += 26;
            if (!useTwoRows)
                textRect.xMax = buttonX;

            var content = GUIContent.Temp(currentState);
            var fullState = Asset.AllStateToString(asset.state);
            var fullMetaState = metaAsset != null ? Asset.AllStateToString(metaAsset.state) : string.Empty;
            if (fullState != fullMetaState)
                fullState = $"Asset state: {fullState}\nMeta state: {fullMetaState}";
            else
                fullState = "State: " + fullState;
            content.tooltip = fullState;
            GUI.Label(textRect, content, EditorStyles.label);
            GUILayout.EndHorizontal();

            VersionControlCheckoutHint(assetEditor, connected);
        }

        private static void VersionControlCheckoutHint(Editor assetEditor, bool connected)
        {
            if (!connected)
                return;

            const string prefKeyName = "vcs_CheckoutHintClosed";
            var removedHint = EditorPrefs.GetBool(prefKeyName);
            if (removedHint)
                return;
            if (Editor.IsAppropriateFileOpenForEdit(assetEditor.target))
                return;

            // allow clicking the help note to make it go away via prefs
            if (GUILayout.Button(Styles.vcsCheckoutHint, EditorStyles.helpBox))
                EditorPrefs.SetBool(prefKeyName, true);

            GUILayout.Space(4);
        }

        internal static void CheckoutForInspector(Object[] targets)
        {
            if (targets == null || targets.Length < 0) return;

            AssetList inspectorAssets = new AssetList();

            // Since we can't edit multiple asset types in one Inspector it is safe to say
            // that we will have to checkout all assets in the same way as the first one.
            bool needToCheckoutBoth = AssetDatabase.CanOpenAssetInEditor(targets[0].GetEntityId());

            foreach (var asset in targets)
            {
                string assetPath = AssetDatabase.GetAssetPath(asset);

                if (needToCheckoutBoth)
                {
                    Asset actualAsset = Provider.CacheStatus(assetPath);
                    if (actualAsset != null) inspectorAssets.Add(actualAsset);
                }

                Asset metaAsset = Provider.CacheStatus(AssetDatabase.GetTextMetaFilePathFromAssetPath(assetPath));
                if (metaAsset != null) inspectorAssets.Add(metaAsset);
            }

            Provider.Checkout(inspectorAssets, CheckoutMode.Exact);
        }

        private static void DoRevertUnchanged(object o)
        {
            var al = (AssetList)o;
            Provider.Revert(al, RevertMode.Unchanged);
        }

        private static float VersionControlBarButtons(VersionControlBarState presence, Rect rect, bool connected)
        {
            var buttonX = rect.xMax - 7;

            var buttonRect = rect;
            var buttonStyle = Styles.vcsButtonStyle;
            buttonRect.y += 1;
            buttonRect.height = buttonStyle.CalcSize(Styles.vcsAdd).y;

            if (!connected)
            {
                if (presence.settings)
                {
                    if (VersionControlActionButton(buttonRect, ref buttonX, Styles.vcsSettings))
                        SettingsService.OpenProjectSettings("Project/Version Control");
                }
                return buttonX;
            }

            if (presence.revert && !presence.revertUnchanged)
            {
                // just a simple revert button
                if (VersionControlActionButton(buttonRect, ref buttonX, Styles.vcsRevert))
                {
                    WindowRevert.Open(presence.assets);
                    GUIUtility.ExitGUI();
                }
            }
            else if (presence.revert || presence.revertUnchanged)
            {
                // revert + revert unchanged dropdown button
                if (VersionControlActionDropdownButton(buttonRect, ref buttonX, Styles.vcsRevert,
                    Styles.vcsRevertMenuNames, Styles.vcsRevertMenuActions, presence.assets))
                {
                    if (presence.revert)
                    {
                        WindowRevert.Open(presence.assets);
                        GUIUtility.ExitGUI();
                    }
                }
            }

            if (presence.checkout)
            {
                if (VersionControlActionButton(buttonRect, ref buttonX, AssetDatabase.CanOpenAssetInEditor(presence.Editor.target.GetEntityId()) ? Styles.vcsCheckout : Styles.vcsCheckoutMeta))
                    CheckoutForInspector(presence.Editor.targets);
            }
            if (presence.add)
            {
                if (VersionControlActionButton(buttonRect, ref buttonX, Styles.vcsAdd))
                    Provider.Add(presence.assets, true).Wait();
            }
            if (presence.submit)
            {
                if (VersionControlActionButton(buttonRect, ref buttonX, Styles.vcsSubmit))
                    WindowChange.Open(presence.assets, true);
            }
            if (presence.@lock)
            {
                if (VersionControlActionButton(buttonRect, ref buttonX, Styles.vcsLock))
                    Provider.Lock(presence.assets, true).Wait();
            }
            if (presence.unlock)
            {
                if (VersionControlActionButton(buttonRect, ref buttonX, Styles.vcsUnlock))
                    Provider.Lock(presence.assets, false).Wait();
            }

            return buttonX;
        }

        private static bool VersionControlActionDropdownButton(Rect buttonRect, ref float buttonX, GUIContent content, GUIContent[] menuNames, GenericMenu.MenuFunction2[] menuActions, object context)
        {
            var dropdownStyle = Styles.vcsRevertStyle;
            const float kDropDownButtonWidth = 20f;
            buttonRect.width = dropdownStyle.CalcSize(content).x + 6;
            buttonRect.x = buttonX - buttonRect.width;
            buttonX -= buttonRect.width;

            var dropDownRect = buttonRect;
            dropDownRect.xMin = dropDownRect.xMax - kDropDownButtonWidth;

            if (Event.current.type == EventType.MouseDown && dropDownRect.Contains(Event.current.mousePosition))
            {
                var menu = new GenericMenu();
                for (var i = 0; i < menuNames.Length; ++i)
                    menu.AddItem(menuNames[i], false, menuActions[i], context);
                menu.DropDown(buttonRect);
                Event.current.Use();
            }
            else
            {
                return GUI.Button(buttonRect, content, dropdownStyle);
            }
            return false;
        }

        private static bool VersionControlActionButton(Rect buttonRect, ref float buttonX, GUIContent content)
        {
            var buttonStyle = Styles.vcsButtonStyle;
            buttonRect.width = buttonStyle.CalcSize(content).x;
            buttonRect.x = buttonX - buttonRect.width;
            buttonX -= buttonRect.width;
            return GUI.Button(buttonRect, content, buttonStyle);
        }

        private void DrawEditors(Editor[] editors)
        {
            if (editorsElement == null)
                return;

            Dictionary<EntityId, IEditorElement> mapping = null;

            var selection = new HashSet<EntityId>(Selection.entityIds);
            if (m_DrawnSelection.SetEquals(selection))
            {
                if (editorsElement.childCount > 0 && m_DrawnSelection.Count > 0) // do we already have a hierarchy
                    mapping = ProcessEditorElementsToRebuild(editors);
            }
            else
            {
                m_DrawnSelection.Clear();
                m_DrawnSelection = selection;
            }

            if (mapping == null)
            {
                editorsElement.Clear();
                m_EditorElementUpdater.Clear();
            }

            if (editors.Length == 0)
            {
                // Release references to prefabs so they can be removed by GC
                m_ComponentsInPrefabSource = null;
                return;
            }

            Editor.m_AllowMultiObjectAccess = true;

            if (editors.Length > 0 && editors[0].GetEntityId() != m_LastInitialEditorEntityId)
                OnTrackerRebuilt();
            if (m_RemovedComponents == null)
                ExtractPrefabComponents(); // needed after assembly reload (due to HashSet not being serializable)

            int targetGameObjectIndex = -1;
            GameObject targetGameObject = null;
            if (m_ComponentsInPrefabSource != null)
            {
                targetGameObjectIndex = editors[0] is PrefabImporterEditor ? 1 : 0;
                targetGameObject = (GameObject)editors[targetGameObjectIndex].target;
            }

            if (m_ComponentsInPrefabSource != null && m_RemovedComponents.Count > 0 && m_RemovedComponentDict == null)
                DetermineInsertionPointOfVisualElementForRemovedComponent(targetGameObjectIndex, editors);

            for (int editorIndex = 0; editorIndex < editors.Length; editorIndex++)
            {
                if (!editors[editorIndex])
                    continue;
                editors[editorIndex].propertyViewer = this;

                VisualElement prefabsComponentElement = new VisualElement() { name = "PrefabComponentElement" };
                Object target = editors[editorIndex].target;

                if (m_RemovedComponentDict != null && m_RemovedComponentDict.ContainsKey(editorIndex))
                {
                    var objectList = m_RemovedComponentDict[editorIndex];
                    foreach (var sourceComponent in objectList)
                        AddRemovedPrefabComponentElement(targetGameObject, sourceComponent, prefabsComponentElement);
                }

                try
                {
                    var editor = editors[editorIndex];

                    if (ShouldCullEditor(editors, editorIndex))
                    {
                        editor.isInspectorDirty = false;

                        // Adds an empty IMGUIContainer to prevent infinite repainting (case 1264833).
                        // EXCEPT for the ParticleSystemRenderer, because it prevents the ParticleSystem inspector
                        // from working correctly when setting the Material for its renderer (case 1308966).
                        if (!(editor.target is ParticleSystemRenderer) && (mapping == null || !mapping.TryGetValue(editor.targetEntityId,
                            out var culledEditorContainer)))
                        {
                            culledEditorContainer =
                                new UIElements.EditorElement(editorIndex, this, editors, true);
                            editorsElement.Add(culledEditorContainer as VisualElement);

                            if (!InspectorElement.disabledThrottling)
                                m_EditorElementUpdater.Add(culledEditorContainer);
                        }

                        continue;
                    }

                    if (mapping == null || !mapping.TryGetValue(editors[editorIndex].targetEntityId, out var editorContainer))
                    {
                        editorContainer = new UIElements.EditorElement(editorIndex, this, editors);
                        editorsElement.Add(editorContainer as VisualElement);
                        if (!InspectorElement.disabledThrottling)
                            m_EditorElementUpdater.Add(editorContainer);
                    }

                    if (prefabsComponentElement.childCount > 0)
                    {
                        editorContainer.AddPrefabComponent(prefabsComponentElement);
                    }
                    else
                    {
                        editorContainer.AddPrefabComponent(null);
                    }
                }
                catch (Editor.SerializedObjectNotCreatableException)
                {
                    // This can happen after a code reload when the
                    // target is a pure c# object, like a MonoBehaviour
                    // We'll just attempt to recreate the EditorElement on the next frame
                    // see case 1147234
                    // For some reasons the case 1302872 is also triggering that code but does not force an inspector rebuild.
                    // Adding a delayed call to make sure a rebuild is done regardless of the magic happening behind it.
                    EditorApplication.delayCall += InspectorWindow.RefreshInspectors;
                }
            }

            // Make sure to display any remaining removed components that come after the last component on the GameObject.
            // Removed data components go last, as data components come after the Components.
            bool hasRemovedDataComponents = targetGameObject != null && m_RemovedDataComponents != null && m_RemovedDataComponents.Count > 0;
            if ((m_AdditionalRemovedComponents != null && m_AdditionalRemovedComponents.Count > 0) || hasRemovedDataComponents)
            {
                VisualElement prefabsComponentElement = new VisualElement() { name = "RemainingPrefabComponentElement" };
                if (m_AdditionalRemovedComponents != null)
                {
                    foreach (var sourceComponent in m_AdditionalRemovedComponents)
                        AddRemovedPrefabComponentElement(targetGameObject, sourceComponent, prefabsComponentElement);
                }
                if (hasRemovedDataComponents)
                {
                    foreach (var assetDataComponent in m_RemovedDataComponents)
                        AddRemovedDataComponentElement(targetGameObject, assetDataComponent, prefabsComponentElement);
                }

                if (prefabsComponentElement.childCount > 0)
                {
                    editorsElement.Add(prefabsComponentElement);
                    m_RemovedPrefabComponentsElement = prefabsComponentElement;
                }
            }
        }

        void OnPrefabInstanceUnpacked(GameObject unpackedPrefabInstance, PrefabUnpackMode unpackMode)
        {
            if (m_RemovedComponents == null)
                return;

            // We don't use the input 'unpackedPrefabInstance', instead we reuse the ExtractPrefabComponents logic to detect
            // if RebuildContentsContainers if actually needed to clear any "Component Name (Removed)" title headers.
            // This prevents performance issues when unpacking a large multiselection.
            var prevRemovedComponents = new HashSet<Component>(m_RemovedComponents);
            var prevRemovedDataComponents = new HashSet<EntityId>(m_RemovedDataComponents ?? new List<EntityId>());
            ExtractPrefabComponents();
            if (!prevRemovedComponents.SetEquals(m_RemovedComponents) || !prevRemovedDataComponents.SetEquals(m_RemovedDataComponents))
            {
                RebuildContentsContainers();
            }
        }

        private void AddRemovedPrefabComponentElement(GameObject targetGameObject, Component nextInSource, VisualElement element)
        {
            if (ShouldDisplayRemovedComponent(targetGameObject, nextInSource))
            {
                string missingComponentTitle = ObjectNames.GetInspectorTitle(nextInSource);
                var removedComponentElement =
                    CreateIMGUIContainer(() => DisplayRemovedComponent(targetGameObject, nextInSource), missingComponentTitle);
                removedComponentElement.style.paddingBottom = kEditorElementPaddingBottom;

                element.Add(removedComponentElement);
            }
        }

        private void AddRemovedDataComponentElement(GameObject targetGameObject, EntityId assetDataComponent, VisualElement element)
        {
            var removedDataComponentElement =
                CreateIMGUIContainer(() => DisplayRemovedDataComponent(targetGameObject, assetDataComponent), "RemovedDataComponent");
            removedDataComponentElement.style.paddingBottom = kEditorElementPaddingBottom;

            element.Add(removedDataComponentElement);
        }

        private static void DisplayRemovedDataComponent(GameObject go, EntityId assetDataComponent)
        {
            Rect rect = GUILayoutUtility.GetRect(GUIContent.none, EditorStyles.inspectorTitlebar);
            EditorGUI.RemovedDataComponentTitlebar(rect, go, assetDataComponent);
        }

        private bool ShouldDisplayRemovedComponent(GameObject go, Component comp)
        {
            if (m_ComponentsInPrefabSource == null || m_RemovedComponents == null)
                return false;
            if (go == null)
                return false;
            if (comp == null)
                return false;
            if ((comp.hideFlags & HideFlags.HideInInspector) != 0)
                return false;
            if (!m_RemovedComponents.Contains(comp))
                return false;
            if (comp.IsCoupledComponent())
                return false;

            return true;
        }

        private static void DisplayRemovedComponent(GameObject go, Component comp)
        {
            Rect rect = GUILayoutUtility.GetRect(GUIContent.none, EditorStyles.inspectorTitlebar);
            EditorGUI.RemovedComponentTitlebar(rect, go, comp);
        }

        public bool WasEditorVisible(Editor[] editors, int editorIndex)
        {
            int wasVisibleState = tracker.GetVisible(editorIndex);
            bool wasVisible;

            if (wasVisibleState == -1)
            {
                // Some inspectors (MaterialEditor) needs to be told when they are the main visible asset.
                if (editorIndex == 0 || (editorIndex == 1 && ShouldCullEditor(editors, 0)))
                {
                    editors[editorIndex].firstInspectedEditor = true;
                }

                // Init our state with last state
                // Large headers should always be considered visible
                // because they need to at least update their Icons when they have a static preview (Material for exemple)
                wasVisible = editors[editorIndex].IsInspectorExpanded()
                    || EditorHasLargeHeader(editorIndex, editors);
                tracker.SetVisible(editorIndex, wasVisible ? 1 : 0);
            }
            else
            {
                wasVisible = wasVisibleState == 1;
            }

            return wasVisible;
        }

        public static bool IsMultiEditingSupported(Editor editor, Object target, InspectorMode mode)
            => IsMultiEditingSupported(editor, target?.GetType(), mode);

        internal static bool IsMultiEditingSupported(Editor editor, System.Type type, InspectorMode mode)
        {
            // Culling of editors that can't be properly shown.
            // If the current editor is a GenericInspector even though a custom editor for it exists,
            // then it's either a fallback for a custom editor that doesn't support multi-object editing,
            // or we're in debug mode.
            bool multiEditingSupported = true;
            if (editor is GenericInspector && type != null && CustomEditorAttributes.FindCustomEditorTypeByType(type, false) != null)
            {
                if (mode == InspectorMode.DebugInternal)
                {
                    // Do nothing
                }
                else if (mode == InspectorMode.Normal)
                {
                    // If we're not in debug mode and it thus must be a fallback,
                    // hide the editor and show a notification.
                    multiEditingSupported = false;
                }
                else if (typeof(AssetImporter).IsAssignableFrom(type))
                {
                    // If we are in debug mode and it's an importer type,
                    // hide the editor and show a notification.
                    multiEditingSupported = false;
                }

                // If we are in debug mode and it's an NOT importer type,
                // just show the debug inspector as usual.
            }

            return multiEditingSupported;
        }

        internal static bool EditorHasLargeHeader(int editorIndex, Editor[] trackerActiveEditors)
        {
            return trackerActiveEditors[editorIndex].firstInspectedEditor || trackerActiveEditors[editorIndex].HasLargeHeader();
        }

        public bool ShouldCullEditor(Editor[] editors, int editorIndex)
        {
            if (EditorUtility.IsHiddenInInspector(editors[editorIndex]))
                return true;

            Object currentTarget = editors[editorIndex].target;

            // Editors that should always be hidden
            if (currentTarget is ParticleSystemRenderer
                || currentTarget is UnityEngine.VFX.VFXRenderer)
                return true;

            // Hide regular AssetImporters (but not inherited types)
            if (currentTarget != null && currentTarget.GetType() == typeof(AssetImporter))
                return true;

            // Let asset importers decide if the imported object should be shown or not
            if (m_InspectorMode == InspectorMode.Normal && editorIndex != 0)
            {
                AssetImporterEditor importerEditor = GetAssetImporter(editors);
                if (importerEditor != null && !importerEditor.showImportedObject)
                    return true;
            }

            return false;
        }

        public override void SaveChanges()
        {
            base.SaveChanges();
            foreach (var editor in tracker.activeEditors)
            {
                editor.SaveChanges();
            }
        }

        public override void DiscardChanges()
        {
            base.DiscardChanges();
            foreach (var editor in tracker.activeEditors)
            {
                editor.DiscardChanges();
            }
        }

        public void UnsavedChangesStateChanged(Editor editor, bool value)
        {
            tracker.UnsavedChangesStateChanged(editor, value);
            hasUnsavedChanges = tracker.hasUnsavedChanges;
            if (hasUnsavedChanges)
            {
                StringBuilder str = new StringBuilder();
                foreach (var activeEditor in tracker.activeEditors)
                {
                    if (activeEditor.hasUnsavedChanges)
                    {
                        str.AppendLine(activeEditor.saveChangesMessage);
                    }
                }
                saveChangesMessage = str.ToString();
            }
            else
            {
                saveChangesMessage = string.Empty;
            }
        }

        // GC-safe proxy for native code to call PrivateRequestRebuild with a borrowed native pointer
        [RequiredByNativeCode]
        private static bool PrivateRequestRebuild(IntPtr activeEditorTrackerNativeHandle)
        {
            // Create wrapper with borrowed native pointer, skipping native allocation
            var tracker = new ActiveEditorTracker(activeEditorTrackerNativeHandle);

            try
            {
                foreach (var inspector in Resources.FindObjectsOfTypeAll<PropertyEditor>())
                {
                    if (inspector.tracker.Equals(tracker))
                    {
                        return ContainerWindow.CanClose(inspector);
                    }
                }

                return true;
            }
            finally
            {
                // Clear to prevent finalizer from deleting the borrowed native pointer
                tracker.ClearNativeHandle();
            }
        }

        private void DrawSelectionPickerList()
        {
            if (m_TypeSelectionList == null)
                m_TypeSelectionList = new TypeSelectionList(Selection.objects);

            // Force header to be flush with the top of the window
            GUILayout.Space(0);

            Editor.DrawHeaderGUI(null, Selection.objects.Length + " Objects");

            GUILayout.Label("Narrow the Selection:", EditorStyles.label);
            GUILayout.Space(4);

            Vector2 oldSize = EditorGUIUtility.GetIconSize();
            EditorGUIUtility.SetIconSize(new Vector2(16, 16));

            foreach (TypeSelection ts in m_TypeSelectionList.typeSelections)
            {
                Rect r = GUILayoutUtility.GetRect(16, 16, GUILayout.ExpandWidth(true));
                if (GUI.Button(r, ts.label, Styles.typeSelection))
                {
                    Selection.objects = ts.objects;
                    Event.current.Use();
                }
                if (GUIUtility.hotControl == 0)
                    EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
                GUILayout.Space(4);
            }

            EditorGUIUtility.SetIconSize(oldSize);
        }

        private AssetImporterEditor GetAssetImporter(Editor[] editors)
        {
            if (editors == null || editors.Length == 0)
                return null;

            return editors[0] as AssetImporterEditor;
        }

        // The editor of the GameObjects that components can be added to, or null when components can't be added.
        Editor GetEditorAcceptingNewComponents(Editor[] editors)
        {
            // Don't add components if we are not showing imported objects for Asset Importers
            var assetImporter = GetAssetImporter(editors);
            if (assetImporter != null && !assetImporter.showImportedObject)
                return null;

            Editor editor = InspectorWindowUtils.GetFirstNonImportInspectorEditor(editors);
            if (editor == null || editor.target == null || editor.target is not GameObject || !editor.IsEnabled())
                return null;

            if (ModeService.HasExecuteHandler("inspector_read_only") && ModeService.Execute("inspector_read_only", editor.target))
                return null;

            return editor;
        }

        private void AddComponentButton(Editor[] editors)
        {
            Editor editor = GetEditorAcceptingNewComponents(editors);
            if (editor != null)
            {
                GUILayout.Space(9);
                EditorGUILayout.BeginHorizontal(GUIContent.none, GUIStyle.none, GUILayout.Height(kAddComponentButtonHeight));
                {
                    GUILayout.FlexibleSpace();
                    var content = Styles.addComponentLabel;
                    Rect rect = GUILayoutUtility.GetRect(content, Styles.addComponentButtonStyle);

                    if (EditorGUI.DropdownButton(rect, content, FocusType.Passive, Styles.addComponentButtonStyle) ||
                        m_OpenAddComponentMenu && Event.current.type == EventType.Repaint)
                    {
                        m_OpenAddComponentMenu = false;
#pragma warning disable UAC2001 // Avoid Linq
                        if (AddComponentWindow.Show(rect, editor.targets.Cast<GameObject>().Where(o => o).ToArray()))
#pragma warning restore UAC2001
                        {
                            // Repaint the inspector window to ensure the AddComponentWindow.Show
                            // does not clear the inspector window gl buffer, which blacks out the inspector window.
                            this.RepaintImmediately();
                            GUIUtility.ExitGUI();
                        }
                    }

                    GUILayout.FlexibleSpace();
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private bool ReadyToRepaint()
        {
            if (AnimationMode.InAnimationPlaybackMode())
            {
                long timeNow = DateTime.Now.Ticks / TimeSpan.TicksPerMillisecond;
                if (timeNow - m_LastUpdateWhilePlayingAnimation < delayRepaintWhilePlayingAnimation)
                    return false;
                m_LastUpdateWhilePlayingAnimation = timeNow;
            }

            return true;
        }

        private Dictionary<EntityId, IEditorElement> ProcessEditorElementsToRebuild(Editor[] editors)
        {
            Dictionary<EntityId, IEditorElement> editorToElementMap = new Dictionary<EntityId, IEditorElement>();
#pragma warning disable UAC2001 // Avoid Linq
            var currentElements = editorsElement.Children().OfType<IEditorElement>().ToList();
#pragma warning restore UAC2001
            if ((editors.Length == 0) || (rootVisualElement.panel == null && currentElements.Count == 0))
            {
                return null;
            }

            var newEditorsIndex = 0;
            var previousEditorsIndex = 0;
            while (newEditorsIndex < editors.Length && previousEditorsIndex < currentElements.Count)
            {
                var ed = editors[newEditorsIndex];
                var currentElement = currentElements[previousEditorsIndex];
                var currentEditor = currentElement.editor;

                if (currentEditor == null)
                {
                    currentElement.RemoveFromHierarchy();
                    m_EditorElementUpdater.Remove(currentElement);
                    ++previousEditorsIndex;
                    continue;
                }

                // We won't have an EditorElement for editors that are normally culled so we should skip this

                if (ShouldCullEditor(editors, newEditorsIndex))
                {
                    // Reinit culled when editor is culled to avoid NullPointerException (case 1281347)
                    // EXCEPT for the ParticleSystemRenderer, because it prevents the ParticleSystem inspector
                    // from working correctly when setting the Material for its renderer (case 1308966).
                    if (!(ed.target is ParticleSystemRenderer))
                    {
                        currentElement.ReinitCulled(newEditorsIndex, editors);
                        if (!InspectorElement.disabledThrottling)
                            m_EditorElementUpdater.Add(currentElement);
                        editorToElementMap[ed.targetEntityId] = currentElement;

                        // We need to move forward as the current element is the culled one, so we're not really
                        // interested in it.
                        ++previousEditorsIndex;
                    }
                    ++newEditorsIndex;
                    continue;
                }

                if (currentEditor && ed.targetEntityId != currentEditor.targetEntityId)
                {
                    if (editorToElementMap.Count == 0)
                        return null;

                    // Keep the matched elements so their IMGUI control IDs stay stable
                    var firstStaleChildIndex = editorsElement.IndexOf((VisualElement)currentElement);
                    for (int i = editorsElement.childCount - 1; i >= firstStaleChildIndex; --i)
                    {
                        editorsElement.RemoveAt(i);
                    }

                    m_EditorElementUpdater.Clear();
                    if (!InspectorElement.disabledThrottling)
                    {
                        foreach (var child in editorsElement.Children())
                        {
                            if (child is IEditorElement keptElement)
                                m_EditorElementUpdater.Add(keptElement);
                        }
                    }

                    return editorToElementMap;
                }

                editors[newEditorsIndex].propertyViewer = this;
                currentElement.Reinit(newEditorsIndex, editors);
                if (!InspectorElement.disabledThrottling)
                    m_EditorElementUpdater.Add(currentElement);
                editorToElementMap[ed.targetEntityId] = currentElement;
                ++newEditorsIndex;
                ++previousEditorsIndex;
            }

            // Remove any elements at the end of the PropertyEditor that don't have matching Editors
            for (int j = previousEditorsIndex; j < currentElements.Count; ++j)
            {
                currentElements[j].RemoveFromHierarchy();
                m_EditorElementUpdater.Remove(currentElements[j]);
            }

            return editorToElementMap;
        }

        [UsedImplicitly, MenuItem(k_AssetPropertiesMenuItemName, validate = true)]
        internal static bool ValidatePropertyEditorOnSelection()
        {
            return Selection.activeObject;
        }

        [UsedImplicitly, MenuItem(k_AssetPropertiesMenuItemName, priority = 99999)]
        internal static void OpenPropertyEditorOnSelection()
        {
            OpenPropertyEditor(Selection.objects);
        }

        internal static PropertyEditor OpenPropertyEditor(IList<Object> objs)
        {
            if (objs == null || objs.Count == 0)
                return null;

            var firstPropertyEditor = OpenPropertyEditor(objs[0]);
            EditorApplication.delayCall += () =>
            {
                var dock = firstPropertyEditor.m_Parent as DockArea;
                for (int i = 1; i < objs.Count; ++i)
                    dock.AddTab(OpenPropertyEditor(objs[i], false));
            };

            return firstPropertyEditor;
        }

        internal static PropertyEditor OpenPropertyEditor(Object obj, bool showWindow = true)
        {
            if (!obj)
                return null;

            var propertyEditor = CreateInstance<PropertyEditor>();
            propertyEditor.tracker.SetObjectsLockedByThisTracker(new List<Object> { obj });

            propertyEditor.m_GlobalObjectId = GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();
            propertyEditor.m_InspectedObject = obj;

            propertyEditor.SetTitle(obj);
            if (showWindow)
                ShowPropertyEditorWindow(propertyEditor);
            return propertyEditor;
        }

        private static void ShowPropertyEditorWindow(PropertyEditor propertyEditor)
        {
            propertyEditor.Show();

            // Offset new window instance.
            if (s_LastPropertyEditor)
            {
                var pos = s_LastPropertyEditor.position;
                propertyEditor.position = new Rect(pos.x + 30, pos.y + 30, propertyEditor.position.width, propertyEditor.position.height);
            }
            s_LastPropertyEditor = propertyEditor;
        }

        [ShortcutManagement.Shortcut("PropertyEditor/OpenMouseOver")]
        static void OpenHoveredItemPropertyEditor(ShortcutManagement.ShortcutArguments args)
        {
            var windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
            if (windows.Length == 0)
                return;

            foreach (var w in windows)
            {
                var pso = w as IPropertySourceOpener;
                if (pso == null)
                    continue;

                if (!w.m_Parent || !w.m_Parent.window)
                    continue;

                if (pso.hoveredObject)
                    OpenPropertyEditor(pso.hoveredObject);
            }
        }
    }
}
