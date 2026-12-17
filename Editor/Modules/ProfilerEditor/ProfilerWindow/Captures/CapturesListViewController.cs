// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using TreeView = UnityEngine.UIElements.TreeView;
using Label = UnityEngine.UIElements.Label;

namespace Unity.Profiling.Editor.UI
{
    internal class CapturesListViewController : ViewController
    {
        const string k_UxmlResourceName = "CapturesListView.uxml";
        const string k_UssClass_Dark = "captures-list-view--dark";
        const string k_UssClass_Light = "captures-list-view--light";

        const string k_UxmlTreeItemGuid = "CaptureFilesListViewItem.uxml";

        const string k_UxmlSearchField = "captures-list-view__search-field";
        const string k_UxmlTreeView = "captures-list-view__tree-view";
        const string k_UxmlIdentifierImportButton = "captures-list-view__toolbar__import-button";

        const string k_TreePersistencyKey = "unity.profiling.editor.ui.capturefileslistviewcontroller.treeview";
        const string k_TreePersistencyItemIdsKey = "unity.profiling.editor.ui.capturefileslistviewcontroller.treeview.itemids";
        const string k_UxmlTreeViewItemSession = "profiler-captures__card__session-label";
        const string k_UxmlTreeViewItemCapture = "profiler-captures__card__captures-container";
        const string k_UxmlNoCapturesHint = "profiler-captures__no-captures-message";

        // Model.
        readonly ProfilerWindow m_ProfilerWindow;
        readonly CaptureDataService m_CaptureDataService;
        readonly ScreenshotsManager m_ScreenshotsManager;
        readonly Label m_CaptureRenameWarningLabel;

        string m_CurrentSearchText;

        // View.
        ToolbarButton m_ImportButton;
        TreeView m_CapturesCollection;
        VisualElement m_NoCapturesMessage;
        Dictionary<int, CaptureFileTreeItemViewController> m_TreeViewControllers;
        ToolbarSearchField m_SearchField;

        // The row currently showing an in-place edit field, if any. The list owns this because only one
        // row may edit at a time and a row cannot see its siblings.
        CaptureFileTreeItemViewController m_EditingItem;

        readonly struct CaptureItemData
        {
            public CaptureItemData(string name, bool sessionGroup, CaptureFileModel fileData)
            {
                Name = name;
                SessionGroup = sessionGroup;
                FileData = fileData;
            }

            public string Name { get; }
            public bool SessionGroup { get; }
            public CaptureFileModel FileData { get; }
        }

        public CapturesListViewController(ProfilerWindow profilerWindow,
            CaptureDataService captureDataService, ScreenshotsManager screenshotsManager, Label captureRenameWarningLabel)
        {
            m_ProfilerWindow = profilerWindow;
            m_CaptureDataService = captureDataService;
            m_ScreenshotsManager = screenshotsManager;
            m_CaptureRenameWarningLabel = captureRenameWarningLabel;

            m_TreeViewControllers = new Dictionary<int, CaptureFileTreeItemViewController>();

            m_CaptureDataService.AllCapturesChanged += RefreshView;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                m_CaptureDataService.AllCapturesChanged -= RefreshView;

                // The window outlives this controller and would keep its view alive.
                if (m_ProfilerWindow != null && m_ProfilerWindow.rootVisualElement != null)
                    m_ProfilerWindow.rootVisualElement.UnregisterCallback<GeometryChangedEvent>(OnWindowGeometryChanged);

                m_EditingItem = null;
                foreach (var captureItemData in m_TreeViewControllers)
                    captureItemData.Value.Dispose();
            }

            base.Dispose(disposing);
        }

        protected override VisualElement LoadView()
        {
            var view = ViewControllerUtility.LoadVisualTreeFromBuiltInUxml(k_UxmlResourceName);
            if (view == null)
                throw new InvalidViewDefinedInUxmlException();

            var themeUssClass = EditorGUIUtility.isProSkin ? k_UssClass_Dark : k_UssClass_Light;
            view.AddToClassList(themeUssClass);

            GatherReferencesInView(view);

            return view;
        }

        protected override void ViewLoaded()
        {
            base.ViewLoaded();

            m_SearchField.RegisterValueChangedCallback(evt => FilterTreeView(evt.newValue));
            m_ImportButton.clicked += ImportCapture;

            RefreshView();
        }

        void FilterTreeView(string searchString)
        {
            m_CurrentSearchText = searchString;
            RefreshView();
        }

        public void RefreshView()
        {
            bool hasCaptures = m_CaptureDataService.AllCaptures.Count > 0;
            UIUtility.SetElementDisplay(m_CapturesCollection, hasCaptures);
            UIUtility.SetElementDisplay(m_NoCapturesMessage, !hasCaptures);

            RefreshTreeView();
        }

        void RefreshTreeView()
        {
            m_CapturesCollection.virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight;
            m_CapturesCollection.makeItem = MakeTreeItem;
            m_CapturesCollection.bindItem = BindTreeItem;
            m_CapturesCollection.unbindItem = UnbindTreeItem;

            var fullCaptureList = m_CaptureDataService.FullCaptureList;
            if (fullCaptureList.AllCaptures.Count == 0)
            {
                m_CapturesCollection.SetRootItems(new List<TreeViewItemData<CaptureItemData>>());
                return;
            }

            // Clear up items that have been removed from disk, or ones where
            // we need to rebuild because the file model has been changed.
            var itemsToClear = new List<int>();
            foreach (var keyValuePair in m_TreeViewControllers)
            {
                var found = false;
                foreach (var captureFileModel in fullCaptureList.AllCaptures)
                {
                    if (captureFileModel.Equals(keyValuePair.Value.Model))
                    {
                        found = true;
                        break;
                    }
                }

                if (found)
                    continue;

                // Drop the editing reference before disposing, or it keeps the disposed
                // controller and its whole view alive until some other row is edited.
                if (ReferenceEquals(m_EditingItem, keyValuePair.Value))
                    m_EditingItem = null;

                keyValuePair.Value.Dispose();
                itemsToClear.Add(keyValuePair.Key);
            }

            // Remove items from dictionary now we've finished iterating it
            foreach (var itemToClear in itemsToClear)
                m_TreeViewControllers.Remove(itemToClear);

            // Build tree
            var tree = new List<TreeViewItemData<CaptureItemData>>();
            var usedIds = new HashSet<int>();
            foreach (var sessionId in fullCaptureList.SortedSessionIds)
            {
                // add all session ids to usedIds so we can avoid duplicates in their children
                var sessionTreeItemId = (int)sessionId;
                usedIds.Add(sessionTreeItemId);
            }

            var oldItemEntries = new HashSet<int>(SessionState.GetIntArray(k_TreePersistencyItemIdsKey, Array.Empty<int>()));
            var sessionsToExpand = new HashSet<int>();
            foreach (var sessionId in fullCaptureList.SortedSessionIds)
            {
                // Add all Captures with the same session id
                var children = fullCaptureList.SessionsMap[sessionId];
                var sessionTreeItemId = (int)sessionId;
                var childrenItems = new List<TreeViewItemData<CaptureItemData>>();
                foreach (var child in children)
                {
                    if (m_CurrentSearchText?.Length > 0 && !child.Name.Contains(m_CurrentSearchText, StringComparison.CurrentCultureIgnoreCase))
                        continue;

                    // generate a persistent tree item id based on the session ID and the Capture file name.
                    var captureTreeItemId = sessionTreeItemId + child.Name.GetHashCode();

                    // in case of CaptureId clashes, increment it until it is unique
                    while (usedIds.Contains(captureTreeItemId))
                        captureTreeItemId++;

                    usedIds.Add(captureTreeItemId);
                    childrenItems.Add(new TreeViewItemData<CaptureItemData>(captureTreeItemId, new CaptureItemData(child.Name, false, child)));

                    if (!oldItemEntries.Contains(captureTreeItemId))
                        // There's been an addition/name change in the Captures of this session, so we need to expand it to show that change
                        // There is a minor chance of false positives here when we have to increment the id more often than before due to clashes,
                        // but it's not a likely scenario, nor a big deal
                        sessionsToExpand.Add(sessionTreeItemId);
                }

                // Filtering from search might mean we have no results, so don't bother adding an empty group.
                if (childrenItems.Count == 0)
                    continue;

                // Generate session name
                var sessionName = String.Format($"{m_CaptureDataService.SessionNames[sessionId]}");// - {children.First().ProductName}");
                var groupItem = new TreeViewItemData<CaptureItemData>(sessionTreeItemId, new CaptureItemData(sessionName, true, null), childrenItems);
                tree.Add(groupItem);
            }

            var usedIdsArray = new int[usedIds.Count];
            usedIds.CopyTo(usedIdsArray, 0, usedIds.Count);
            SessionState.SetIntArray(k_TreePersistencyItemIdsKey, usedIdsArray);

            // Add a delayed execution here to avoid Windows scrolling to the wrong place: PROFB-333
            m_CapturesCollection.schedule.Execute(() =>
            {
                m_CapturesCollection.SetRootItems(tree);
                m_CapturesCollection.RefreshItems();

                if (sessionsToExpand.Count > 0)
                {
                    // Expand everything next frame, as otherwise
                    // TreeView might expand it wrongly
                    m_CapturesCollection.schedule.Execute(() =>
                    {
                        foreach (var id in sessionsToExpand)
                        {
                            m_CapturesCollection.ExpandItem(id);
                        }
                    });
                }
            });
        }

        // Called by a row as it starts editing one of its fields (rename or target frame time).
        // Opening a kebab menu moves focus to a native menu window, so a row that is already
        // editing never receives a FocusOutEvent to close itself, which left two editable fields
        // open at once.
        void OnItemEditStarted(CaptureFileTreeItemViewController item)
        {
            if (m_EditingItem != null && m_EditingItem != item && !m_EditingItem.IsDisposed)
                m_EditingItem.CancelActiveEdit();

            m_EditingItem = item;
        }

        void ImportCapture()
        {
            var path = EditorUtility.OpenFilePanelWithFilters("Import Profiler Capture",
                ProfilerUserSettings.LastImportPath, new[] { "Profiler Captures (.data, .raw)", "data,raw" });
            if (path.Length == 0)
                return;

            ProfilerUserSettings.LastImportPath = path;

            if (!m_CaptureDataService.Import(path))
                Debug.LogFormat($"{path} has already been imported or is locked.");
        }

        void GatherReferencesInView(VisualElement view)
        {
            m_ImportButton = view.Q<ToolbarButton>(k_UxmlIdentifierImportButton);
            m_CapturesCollection = view.Q<TreeView>(k_UxmlTreeView);
            // Selection is not handled via the Tree View.
            // If a selection was made via the Tree View controls, e.g. by starting a click on a capture and ending it outside of it, clear it.
            // Without this, users could end up with a blue selection highlight on a capture that wasn't opened.
            m_CapturesCollection.selectedIndicesChanged += (a) => m_CapturesCollection.ClearSelection();
            m_CapturesCollection.viewDataKey = k_TreePersistencyKey;
            m_NoCapturesMessage = view.Q(k_UxmlNoCapturesHint);
            m_SearchField = view.Q<ToolbarSearchField>(k_UxmlSearchField);

            RegisterEditCancelOnUserScroll();
            RegisterEditCancelOnWindowResize();
        }

        // An in-place edit field sits on a row, so scrolling the list moves it away from the capture
        // it is editing. Cancel on genuine user scroll input only: the scroller's valueChanged is not
        // a user-input signal - it also fires when the scroller clamps after a content-size change,
        // including the change caused by showing the field, which closed it in the frame it opened
        // (UUM-143329). Wheel plus a press on the scroller covers the ways the list can be scrolled
        // while a field is being edited; arrow and page keys go to the focused field rather
        // than to the collection view, and Escape already cancels explicitly.
        //
        // The list owns this rather than the row: it owns the ScrollView and already tracks which
        // row is editing, so the row does not have to reach up out of its own subtree.
        void RegisterEditCancelOnUserScroll()
        {
            var scrollView = m_CapturesCollection?.Q<ScrollView>();
            if (scrollView == null)
                return;

            scrollView.RegisterCallback<WheelEvent>(_ => CancelActiveRowEdit(), TrickleDown.TrickleDown);
            scrollView.verticalScroller.RegisterCallback<PointerDownEvent>(_ => CancelActiveRowEdit(), TrickleDown.TrickleDown);
        }

        // Measures the window, not the list: a geometry change inside the list is caused by the
        // edit field itself, and cancelling on that is UUM-143329.
        void RegisterEditCancelOnWindowResize()
        {
            // != rather than ?., which does not go through UnityEngine.Object's equality.
            if (m_ProfilerWindow == null || m_ProfilerWindow.rootVisualElement == null)
                return;

            m_ProfilerWindow.rootVisualElement.RegisterCallback<GeometryChangedEvent>(OnWindowGeometryChanged);
        }

        void OnWindowGeometryChanged(GeometryChangedEvent evt)
        {
            // The event also fires for a move, and once for the panel's first layout.
            if (evt.oldRect.size == evt.newRect.size)
                return;

            CancelActiveRowEdit();
        }

        void CancelActiveRowEdit()
        {
            if (m_EditingItem is { IsDisposed: false })
                m_EditingItem.CancelActiveEdit();
        }

        VisualElement MakeTreeItem()
        {
            var element = ViewControllerUtility.LoadVisualTreeFromBuiltInUxml(k_UxmlTreeItemGuid);

            // The TreeView only toggles a foldout when its expand arrow is clicked. Users expect clicking the
            // session title (date) to toggle the foldout too, so wire that up here. The item id is stored in
            // the label's userData when the session row is bound.
            //
            // We use a Clickable manipulator rather than a plain ClickEvent/PointerUpEvent callback because it
            // is the exact mechanism the expand arrow's Toggle uses, and it is what keeps the row's hover
            // highlight working.
            var sessionCard = element.Q<Label>(k_UxmlTreeViewItemSession);
            sessionCard.AddManipulator(new Clickable(() => ToggleSessionFoldout(sessionCard)));

            return element;
        }

        void ToggleSessionFoldout(VisualElement sessionCard)
        {
            if (sessionCard.userData is not int itemId)
                return;

            if (m_CapturesCollection.IsExpanded(itemId))
                m_CapturesCollection.CollapseItem(itemId);
            else
                m_CapturesCollection.ExpandItem(itemId);
        }

        void BindTreeItem(VisualElement element, int index)
        {
            var itemData = m_CapturesCollection.GetItemDataForIndex<CaptureItemData>(index);

            BindRowKind(element, itemData.SessionGroup);

            var sessionCard = element.Q<Label>(k_UxmlTreeViewItemSession);
            var fileDataCard = element.Q(k_UxmlTreeViewItemCapture);
            if (!itemData.SessionGroup)
            {
                var itemId = m_CapturesCollection.GetIdForIndex(index);

                if (!m_TreeViewControllers.TryGetValue(itemId, out var viewController))
                    viewController = new CaptureFileTreeItemViewController(itemData.FileData, m_CaptureDataService, m_ScreenshotsManager, m_ProfilerWindow, m_CaptureRenameWarningLabel, OnItemEditStarted);

                viewController.IsLoaded = m_ProfilerWindow.CaptureFileIsOpen(itemData.FileData.FullPath);

                fileDataCard.Add(viewController.View);
                AddChild(viewController);
                m_TreeViewControllers[itemId] = viewController;
            }
            else
            {
                sessionCard.text = itemData.Name;
                // Store the item id so ToggleSessionFoldout can toggle this foldout when the title is clicked.
                sessionCard.userData = m_CapturesCollection.GetIdForIndex(index);
            }
        }

        internal static void BindRowKind(VisualElement element, bool sessionGroup)
        {
            UIUtility.SetElementDisplay(element.Q<Label>(k_UxmlTreeViewItemSession), sessionGroup);
            UIUtility.SetElementDisplay(element.Q(k_UxmlTreeViewItemCapture), !sessionGroup);

            // The tree only hides a leaf's toggle, leaving a gap left of the open-capture border.
            var row = element.parent;
            while (row != null && !row.ClassListContains(BaseTreeView.itemUssClassName))
                row = row.parent;

            var toggle = row?.Q(BaseTreeView.itemToggleUssClassName);
            if (toggle != null)
                toggle.style.display = sessionGroup ? new StyleEnum<DisplayStyle>(StyleKeyword.Null) : DisplayStyle.None;
        }

        void UnbindTreeItem(VisualElement element, int index)
        {
            var itemData = m_CapturesCollection.GetItemDataForIndex<CaptureItemData>(index);
            if (itemData.SessionGroup)
                return;

            var fileDataCard = element.Q(k_UxmlTreeViewItemCapture);
            fileDataCard.Clear();

            var itemId = m_CapturesCollection.GetIdForIndex(index);

            if (!m_TreeViewControllers.TryGetValue(itemId, out var viewController))
                return;

            RemoveChild(viewController);
        }
    }
}
