// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Profiling.Editor;
using UnityEditor.UIElements;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityEditor
{
    // Details view for the Loadables profiler module: what is loaded at the selected frame, from which
    // content directory, and what keeps it loaded.
    internal class LoadableProfilerDetailsViewController : ProfilerModuleViewController
    {
        const string k_UxmlResourceName = "ContentLoad/UXML/Profiler/LoadableProfilerDetailsView.uxml";
        const string k_UssResourceName = "ContentLoad/StyleSheets/Profiler/LoadableProfilerDetailsView.uss";

        const string k_AssetColumn = "asset-column";
        const string k_DirectoryColumn = "directory-column";
        const string k_ScriptReferencesColumn = "script-references-column";
        const string k_ReferencedByColumn = "referenced-by-column";

        const string k_CellClass = "loadable-profiler-details-view__cell";
        const string k_AssetCellClass = "loadable-profiler-details-view__asset-cell";
        const string k_SubAssetIconClass = "loadable-profiler-details-view__sub-asset-icon";
        const string k_SubAssetNameClass = "loadable-profiler-details-view__sub-asset-name";
        const string k_NumericCellClass = "loadable-profiler-details-view__cell--numeric";
        const string k_QuietCellClass = "loadable-profiler-details-view__cell--quiet";
        const string k_HiddenClass = "loadable-profiler-details-view--hidden";
        const string k_HeaderColumnClass = "unity-multi-column-header__column";

        const string k_NotInProjectTooltip = "This content file's source asset is not in the open project.";
        const string k_CopyPathMenuItem = "Copy Path";
        const string k_CopyGuidMenuItem = "Copy GUID";
        const string k_ShowInProjectMenuItem = "Show in Project";
        const string k_NotLoadedDirectlyTooltip = "No script holds this file. It is in memory because loaded content or its content directory needs it.";
        const string k_RootAssetTooltip = "Includes its content directory, which holds the file for a root asset.";

        internal const string k_NoDataMessage = "No Loadables data in this frame. Record a Player or Play mode session with content directories registered.";
        internal const string k_TablesNotInHistoryMessage = "This frame's loaded content was recorded in a frame that is no longer in the profiler history. Select a later frame to see it.";
        internal const string k_UnsupportedSchemaMessage = "This capture was recorded by a Unity version whose Loadables data this Editor cannot read.";
        internal const string k_NoDirectoriesMessage = "No content directory is registered in this frame.";
        internal const string k_NoDirectoriesInEditorMessage = k_NoDirectoriesMessage +
            " Loadables loaded from the AssetDatabase hold no content file and are not listed.";

        readonly LoadableProfilerFrameReader m_Reader;
        readonly LoadableProfilerListModel m_Model;

        ToolbarMenu m_DirectoryFilter;
        Label m_Summary;
        HelpBox m_Message;
        MultiColumnListView m_ListView;

        // Rows move whenever the list is rebuilt or re-sorted, so the selection is kept by file.
        (uint, uint, uint, uint, long, byte, string, int)? m_SelectedKey;

        // The list view reports the selection it drops while it refreshes. That is not the user's choice.
        bool m_RefreshingList;
        bool m_NamesRefreshPending;

        public LoadableProfilerDetailsViewController(ProfilerWindow profilerWindow)
            : this(profilerWindow, LoadableProfilerFrameRetainer.profilerHistory, new AssetDatabaseLoadableNameSource())
        {
        }

        internal LoadableProfilerDetailsViewController(ProfilerWindow profilerWindow, ILoadableProfilerFrameSource frameSource, ILoadableAssetNameSource nameSource)
            : base(profilerWindow)
        {
            m_Reader = new LoadableProfilerFrameReader(frameSource);
            m_Model = new LoadableProfilerListModel(nameSource);
        }

        internal LoadableProfilerListModel model => m_Model;
        internal MultiColumnListView listView => m_ListView;
        internal string summaryText => m_Summary.text;
        internal ToolbarMenu directoryFilter => m_DirectoryFilter;
        internal string messageText => m_Message.ClassListContains(k_HiddenClass) ? string.Empty : m_Message.text;
        internal HelpBoxMessageType messageType => m_Message.messageType;

        // The Profiler builds the view through an accessor its own assembly owns.
        internal VisualElement CreateViewForTests()
        {
            return CreateView();
        }

        protected override VisualElement CreateView()
        {
            var tree = EditorGUIUtility.LoadRequired(k_UxmlResourceName) as VisualTreeAsset;
            var style = EditorGUIUtility.LoadRequired(k_UssResourceName) as StyleSheet;

            var view = tree.Instantiate();
            view.AddToClassList("loadable-profiler-details-view__container");
            view.styleSheets.Add(style);

            m_DirectoryFilter = view.Q<ToolbarMenu>("loadable-profiler-details-view__directory-filter");
            m_Summary = view.Q<Label>("loadable-profiler-details-view__summary");
            m_Message = view.Q<HelpBox>("loadable-profiler-details-view__message");
            m_ListView = view.Q<MultiColumnListView>("loadable-profiler-details-view__list");

            SetUpListView();
            RefreshDirectoryFilter();

            // While following a recording, the window raises this at most twice a second with the newest frame.
            ProfilerWindow.SelectedFrameIndexChanged += OnSelectedFrameIndexChanged;
            ProfilerDriver.profileCleared += OnProfileReplaced;
            ProfilerDriver.profileLoaded += OnProfileReplaced;
            EditorApplication.projectChanged += OnProjectChanged;

            ShowFrame(ProfilerWindow.selectedFrameIndex);
            return view;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ProfilerWindow.SelectedFrameIndexChanged -= OnSelectedFrameIndexChanged;
                ProfilerDriver.profileCleared -= OnProfileReplaced;
                ProfilerDriver.profileLoaded -= OnProfileReplaced;
                EditorApplication.projectChanged -= OnProjectChanged;
                EditorApplication.delayCall -= RefreshNames;
            }

            base.Dispose(disposing);
        }

        void SetUpListView()
        {
            m_ListView.itemsSource = (IList)m_Model.items;
            m_ListView.sortingMode = ColumnSortingMode.Custom;
            m_ListView.columnSortingChanged += OnColumnSortingChanged;
            m_ListView.itemsChosen += OnItemsChosen;
            m_ListView.selectionChanged += OnSelectionChanged;
            m_ListView.RegisterCallback<TooltipEvent>(OnTooltip);

            SetUpAssetColumn();
            SetUpColumn(k_DirectoryColumn, item => item.directoryName, null, false, _ => false);
            SetUpColumn(k_ScriptReferencesColumn, item => item.scriptReferenceCount.ToString(), item => item.scriptReferenceCount == 0 ? k_NotLoadedDirectlyTooltip : null, true, item => item.scriptReferenceCount == 0);
            SetUpColumn(k_ReferencedByColumn, item => item.referencedByCount.ToString(), item => item.rootAsset ? k_RootAssetTooltip : null, true, _ => false);

            m_ListView.sortColumnDescriptions.Add(new SortColumnDescription(k_AssetColumn, SortDirection.Ascending));
        }

        // The asset path, then for a file that holds a sub-asset, its icon and name.
        void SetUpAssetColumn()
        {
            var column = m_ListView.columns[k_AssetColumn];
            column.makeCell = () =>
            {
                var cell = new VisualElement();
                cell.AddToClassList(k_AssetCellClass);
                var path = new Label();
                path.AddToClassList(k_CellClass);
                var icon = new Image();
                icon.AddToClassList(k_SubAssetIconClass);
                var subAsset = new Label();
                subAsset.AddToClassList(k_CellClass);
                subAsset.AddToClassList(k_SubAssetNameClass);
                cell.Add(path);
                cell.Add(icon);
                cell.Add(subAsset);
                cell.AddManipulator(new ContextualMenuManipulator(evt => PopulateRowMenu(evt.menu, cell.userData as LoadableProfilerItem)));
                return cell;
            };
            column.bindCell = (cell, index) =>
            {
                var item = m_Model.items[index];
                var state = item.loadFailed ? " (failed)" : item.loading ? " (loading)" : string.Empty;
                var hasSubAsset = item.subAsset != null;
                cell.userData = item;
                cell.tooltip = item.assetPath ?? (item.notInProject ? k_NotInProjectTooltip : null);

                ((Label)cell[0]).text = hasSubAsset ? $"{item.assetPath} ›" : item.assetLabel + state;
                var icon = (Image)cell[1];
                icon.image = item.subAsset?.icon;
                icon.EnableInClassList(k_HiddenClass, !hasSubAsset);
                var subAsset = (Label)cell[2];
                subAsset.text = hasSubAsset ? item.subAsset.Value.name + state : string.Empty;
                subAsset.EnableInClassList(k_HiddenClass, !hasSubAsset);
            };
        }

        void SetUpColumn(string columnName, Func<LoadableProfilerItem, string> text, Func<LoadableProfilerItem, string> tooltip, bool numeric, Func<LoadableProfilerItem, bool> quiet)
        {
            var column = m_ListView.columns[columnName];
            column.makeCell = () =>
            {
                var label = new Label();
                label.AddToClassList(k_CellClass);
                if (numeric)
                    label.AddToClassList(k_NumericCellClass);
                label.AddManipulator(new ContextualMenuManipulator(evt => PopulateRowMenu(evt.menu, label.userData as LoadableProfilerItem)));
                return label;
            };
            column.bindCell = (element, index) =>
            {
                var label = (Label)element;
                var item = m_Model.items[index];
                label.userData = item;
                label.text = text(item);
                label.tooltip = tooltip?.Invoke(item);
                label.EnableInClassList(k_QuietCellClass, quiet(item));
            };
        }

        internal static string GetHeaderTooltip(string columnName)
        {
            switch (columnName)
            {
                case k_AssetColumn:
                    return "The project asset the content file was built from.";
                case k_DirectoryColumn:
                    return "The registered content directory that loaded the file.";
                case k_ScriptReferencesColumn:
                    return "How many Loadables that scripts loaded and have not released hold this file. 0 means no script holds it, and it is in memory because something in the Referenced by column needs it.";
                case k_ReferencedByColumn:
                    return "How many loaded scenes and files depend on this file, counting its content directory when the file holds a root asset. While this is above 0, the file stays loaded even after every script releases it.";
                default:
                    return null;
            }
        }

        // Columns have no tooltip property, so the header elements, which are named after their column, get theirs here.
        void OnTooltip(TooltipEvent evt)
        {
            var header = FindHeaderColumn(evt.target as VisualElement, m_ListView);
            var tooltip = header != null ? GetHeaderTooltip(header.name) : null;
            if (tooltip == null)
                return;

            evt.tooltip = tooltip;
            evt.rect = header.worldBound;
            evt.StopPropagation();
        }

        internal static VisualElement FindHeaderColumn(VisualElement element, VisualElement list)
        {
            for (; element != null && element != list; element = element.hierarchy.parent)
            {
                if (element.ClassListContains(k_HeaderColumnClass))
                    return element;
            }
            return null;
        }

        void OnSelectedFrameIndexChanged(long frameIndex)
        {
            ShowFrame(frameIndex);
        }

        void OnProfileReplaced()
        {
            m_Reader.ClearCache();
            ShowFrame(ProfilerWindow.selectedFrameIndex);
        }

        // Every name is looked up again, so project changes raised together share one refresh.
        void OnProjectChanged()
        {
            m_Model.InvalidateNames();
            if (m_NamesRefreshPending)
                return;

            m_NamesRefreshPending = true;
            EditorApplication.delayCall += RefreshNames;
        }

        void RefreshNames()
        {
            m_NamesRefreshPending = false;
            ShowFrame(ProfilerWindow.selectedFrameIndex);
        }

        void SetDirectoryFilter(int directoryIndex)
        {
            m_Model.SetDirectoryFilter(directoryIndex);
            m_DirectoryFilter.text = GetDirectoryFilterName(m_Model.directoryFilter);
            RefreshList();
        }

        void OnColumnSortingChanged()
        {
            foreach (var description in m_ListView.sortedColumns)
            {
                m_Model.SetSort(GetColumn(description.columnName), description.direction == SortDirection.Ascending);
                break;
            }
            RefreshList();
        }

        void OnItemsChosen(IEnumerable<object> chosen)
        {
            foreach (var chosenItem in chosen)
            {
                ShowInProject(chosenItem as LoadableProfilerItem);
                break;
            }
        }

        internal void PopulateRowMenu(DropdownMenu menu, LoadableProfilerItem item)
        {
            if (item == null)
                return;

            // A file whose asset is not in the project is labelled with the asset's GUID.
            if (item.notInProject)
            {
                menu.AppendAction(k_CopyGuidMenuItem, _ => EditorGUIUtility.systemCopyBuffer = item.assetLabel);
            }
            else
            {
                menu.AppendAction(k_CopyPathMenuItem, _ => EditorGUIUtility.systemCopyBuffer = item.assetPath,
                    item.assetPath != null ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
            }
            menu.AppendAction(k_ShowInProjectMenuItem, _ => ShowInProject(item),
                item.assetPath != null ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
        }

        EntityId GetObject(LoadableProfilerItem item)
        {
            return item != null ? m_Model.GetObject(item) : EntityId.None;
        }

        void ShowInProject(LoadableProfilerItem item)
        {
            var id = GetObject(item);
            if (id == EntityId.None)
                return;

            EditorGUIUtility.PingObject(id);
            Selection.activeEntityId = id;
        }

        static LoadableProfilerColumn GetColumn(string columnName)
        {
            switch (columnName)
            {
                case k_DirectoryColumn:
                    return LoadableProfilerColumn.ContentDirectory;
                case k_ScriptReferencesColumn:
                    return LoadableProfilerColumn.ScriptReferences;
                case k_ReferencedByColumn:
                    return LoadableProfilerColumn.ReferencedBy;
                default:
                    return LoadableProfilerColumn.Asset;
            }
        }

        internal void ShowFrame(long frameIndex)
        {
            if (frameIndex < 0)
                frameIndex = ProfilerDriver.lastFrameIndex;

            var frame = m_Reader.Read(frameIndex);
            var listChanged = m_Model.SetTables(frame.status == LoadableProfilerFrameStatus.Ready ? frame.tables : null);
            if (listChanged)
            {
                RefreshDirectoryFilter();
                RefreshList();
            }

            var (message, messageType) = GetMessage(frame);
            ShowMessage(message, messageType);
        }

        (string, HelpBoxMessageType) GetMessage(in LoadableProfilerFrame frame)
        {
            switch (frame.status)
            {
                case LoadableProfilerFrameStatus.NoData:
                    return (k_NoDataMessage, HelpBoxMessageType.Info);
                case LoadableProfilerFrameStatus.TablesNotInHistory:
                    return (k_TablesNotInHistoryMessage, HelpBoxMessageType.Warning);
                case LoadableProfilerFrameStatus.UnsupportedSchema:
                    return (k_UnsupportedSchemaMessage, HelpBoxMessageType.Error);
            }

            if (frame.tables.directories.Count == 0)
                return (frame.recordedByEditor ? k_NoDirectoriesInEditorMessage : k_NoDirectoriesMessage, HelpBoxMessageType.Info);

            return (null, HelpBoxMessageType.None);
        }

        void ShowMessage(string message, HelpBoxMessageType messageType)
        {
            m_Message.text = message ?? string.Empty;
            m_Message.messageType = messageType;
            m_Message.EnableInClassList(k_HiddenClass, string.IsNullOrEmpty(message));
        }

        void RefreshDirectoryFilter()
        {
            var menu = m_DirectoryFilter.menu;
            menu.ClearItems();
            for (var i = LoadableProfilerListModel.AllDirectories; i < m_Model.directoryNames.Count; ++i)
            {
                var directoryIndex = i;
                menu.AppendAction(GetDirectoryFilterName(directoryIndex), _ => SetDirectoryFilter(directoryIndex),
                    _ => m_Model.directoryFilter == directoryIndex ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }
            m_DirectoryFilter.text = GetDirectoryFilterName(m_Model.directoryFilter);
        }

        string GetDirectoryFilterName(int directoryIndex)
        {
            return directoryIndex == LoadableProfilerListModel.AllDirectories
                ? $"All content directories ({m_Model.directoryNames.Count})"
                : m_Model.directoryNames[directoryIndex];
        }

        void OnSelectionChanged(IEnumerable<object> selection)
        {
            if (m_RefreshingList)
                return;

            m_SelectedKey = (m_ListView.selectedItem as LoadableProfilerItem)?.key;
        }

        void RefreshList()
        {
            m_RefreshingList = true;
            try
            {
                m_ListView.RefreshItems();
            }
            finally
            {
                m_RefreshingList = false;
            }

            RestoreSelection();

            var count = m_Model.items.Count;
            m_Summary.text = count == 1 ? "1 file" : $"{count} files";
        }

        // A file that is no longer listed loses the selection, and gets it back if it returns.
        void RestoreSelection()
        {
            if (m_SelectedKey == null)
                return;

            var items = m_Model.items;
            for (var i = 0; i < items.Count; ++i)
            {
                if (items[i].key == m_SelectedKey.Value)
                {
                    m_ListView.SetSelectionWithoutNotify(new[] { i });
                    return;
                }
            }
            m_ListView.SetSelectionWithoutNotify(Array.Empty<int>());
        }
    }
}
