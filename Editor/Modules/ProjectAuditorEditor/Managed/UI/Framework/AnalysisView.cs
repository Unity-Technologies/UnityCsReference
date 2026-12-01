// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.ProjectAuditor.Editor.Core;
using Unity.ProjectAuditor.Editor.Utils;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEditor.Search;
using UnityEngine;
using TreeViewState = UnityEditor.IMGUI.Controls.TreeViewState<int>;

namespace Unity.ProjectAuditor.Editor.UI.Framework
{
    internal class AnalysisView : IIssueFilter
    {
        enum ExportMode
        {
            All = 0,
            Filtered = 1,
            Selected
        }

        class NullFilter : IIssueFilter
        {
            public bool Match(ReportItem issue)
            {
                return true;
            }
        }

        protected Draw2D m_2D;
        protected bool m_Dirty = true;
        protected bool m_ColumnWidthsDirty;
        protected SeverityRules m_Rules;
        protected ViewStates m_ViewStates;
        protected ViewDescriptor m_Desc;
        protected List<ReportItem> m_Issues = new List<ReportItem>();
        protected IssueLayout m_Layout;
        protected internal IssueTable m_Table;
        protected TextFilter m_TextFilter;
        protected ViewManager m_ViewManager;
        protected ProjectAuditorWindow m_Window;
        protected Vector2 m_RecommendationScrollPos;

        IIssueFilter m_BaseFilter;
        DependencyView m_DependencyView;
        GUIContent m_HelpButtonContent;
        Utility.DropdownItem[] m_GroupDropdownItems;
        readonly HashSet<string> m_UserSizedColumns = new HashSet<string>();

        int m_SortPropertyIndex = -1;
        bool m_SortAscending = true;
        int m_TabButtonControlID = -1;
        int m_TabButtonClickedID = -1;
        DateTime m_TabButtonClickedStartTimer;

        Vector2 m_DetailsScrollPos;

        private Action m_NextSearchOffDelegate;
        private string m_PendingSearchString;

        public ViewDescriptor Desc => m_Desc;

        public virtual string Description => $"A list of {m_Desc.DisplayName} found in the project.";
        public virtual bool OnlyCriticalIssues() { return false; }
        public virtual bool OnlyPerfCriticalIssues() { return false; }
        public virtual bool OnlyFixableIssues() { return false; }
        public virtual bool IncludeGeneratedSource() { return true; }

        public int NumIssues => m_Issues.Count;

        public int NumFilteredIssues => m_Table.GetNumMatchingIssues();

        internal ViewManager ViewManager
        {
            get { return m_ViewManager; }
        }

        public AnalysisView(ViewManager viewManager)
        {
            m_2D = new Draw2D(ProjectAuditor.s_DataPath + "/Shaders/ProjectAuditor.shader");
            m_ViewManager = viewManager;
        }

        public virtual void Create(ViewDescriptor descriptor, IssueLayout layout, SeverityRules rules, ViewStates viewStates, ProjectAuditorWindow window, TreeViewState treeViewState)
        {
            m_Desc = descriptor;
            m_Rules = rules;
            m_ViewStates = viewStates;
            m_Window = window;
            m_BaseFilter = (IIssueFilter)window ?? new NullFilter();
            m_Layout = layout;

            if (layout.Properties == null || layout.Properties.Length == 0)
                return;

            #pragma warning disable UAC2001 // Avoid Linq
            m_GroupDropdownItems = m_Layout.Properties.Select(p => new Utility.DropdownItem
#pragma warning restore UAC2001
            {
                Content = new GUIContent(p.IsDefaultGroup ? p.Name + " (default)" : p.Name),
                SelectionContent = new GUIContent("Group By: " + p.Name),
                Enabled = p.Format == PropertyFormat.String || p.Format == PropertyFormat.Bool || p.Format == PropertyFormat.Integer,
                UserData = Array.IndexOf(m_Layout.Properties, p)
            }).ToArray();

            if (m_Table != null)
                return;

            var state = treeViewState ?? new TreeViewState();
            var columns = new MultiColumnHeaderState.Column[layout.Properties.Length];
            for (var i = 0; i < layout.Properties.Length; i++)
            {
                var property = layout.Properties[i];

                var minWidth = 20;
                var width = 80;
                switch (property.Type)
                {
                    case PropertyType.Description:
                        width = 300;
                        if (m_SortPropertyIndex == -1)
                            m_SortPropertyIndex = i;
                        break;
                    case PropertyType.Path:
                        width = 500;
                        break;
                    case PropertyType.LogLevel:
                    case PropertyType.Severity:
                        width = 24;
                        m_SortPropertyIndex = i;
                        break;
                }

                columns[i] = new MultiColumnHeaderState.Column
                {
                    headerContent = new GUIContent(property.Name, layout.Properties[i].LongName),
                    width = width,
                    minWidth = minWidth,
                    autoResize = true,
                    allowToggleVisibility = (i > 0) // Can't hide the first column (we must have at least one visible column)
                };
            }

            var headerState = new MultiColumnHeaderState(columns);

            // IsHidden only sets the default visibility, the user can still show the column. The first column is always visible.
            var visibleColumns = new List<int>(columns.Length);
            for (var i = 0; i < layout.Properties.Length; i++)
            {
                if (i == 0 || !layout.Properties[i].IsHidden)
                    visibleColumns.Add(i);
            }
            headerState.visibleColumns = visibleColumns.ToArray();

            var multiColumnHeader = new PAMultiColumnHeader(headerState)
            {
                height = LayoutSize.TableHeaderHeight
            };
            multiColumnHeader.columnSettingsChanged += OnColumnResizedByUser;

            // set default sorting column (priority: Severity/logLevel, description or first column)
            multiColumnHeader.SetSorting(m_SortPropertyIndex != -1 ? m_SortPropertyIndex : 0, m_SortAscending);

            m_Table = new IssueTable(state,
                multiColumnHeader,
                m_Desc,
                layout,
                m_Rules,
                this);

            if (m_Desc.ShowDependencyView)
                m_DependencyView = new DependencyView(new TreeViewState(), m_Desc.OnOpenIssue);

            if (m_TextFilter == null)
                m_TextFilter = new TextFilter(layout.Properties);

            var helpButtonTooltip = string.Format("Open Reference for {0}", m_Desc.DisplayName);
            m_HelpButtonContent = Utility.GetIcon(Utility.IconType.Help, helpButtonTooltip);
        }

        public virtual void AddIssues(IEnumerable<ReportItem> allIssues)
        {
            #pragma warning disable UAC2001 // Avoid Linq
            var issues = allIssues.Where(i => i.Category == m_Desc.Category).ToArray();
#pragma warning restore UAC2001
            if (issues.Length == 0)
                return;

            m_Issues.AddRange(issues);
            m_Table.AddIssues(issues);

            MarkDirty();
        }

        internal void AdjustColumnWidths()
        {
            bool flatView = m_Table.flatView;
            bool showIgnoredIssues = m_Table.showIgnoredIssues;
            bool needToExpand = flatView == false || showIgnoredIssues == true;

            // Base column widths on the contents of a flat table, skipping ignored issues.
            if (needToExpand)
            {
                m_Table.flatView = true;
                m_Table.showIgnoredIssues = false;
                m_Table.Reload();
            }

            var rows = m_Table.GetRows();

            if (rows != null && rows.Count > 0 && m_Table.GetNumMatchingIssues() > 0)
                SetColumnWidthsFromRows(rows);

            if (needToExpand)
            {
                m_Table.flatView = flatView;
                m_Table.showIgnoredIssues = showIgnoredIssues;
                m_Table.Reload();
            }
        }

        void SetColumnWidthsFromRows(IList<TreeViewItem<int>> rows)
        {
            var header = m_Table.multiColumnHeader;

            for (var columnIndex = 0; columnIndex < m_Layout.Properties.Length; columnIndex++)
            {
                var property = m_Layout.Properties[columnIndex];
                if (m_UserSizedColumns.Contains(property.Name))
                    continue;

                var propertyType = property.Type;
                var propertyFormat = property.Format;

                string widestPropString = property.Name;
                float widestPropWidth = Utility.EstimateWidth(widestPropString);

                if (propertyFormat != PropertyFormat.Bool && propertyType != PropertyType.IsIgnored) // Just use the column header for bool columns
                {
                    for (int rowIndex = 0; rowIndex < rows.Count; ++rowIndex)
                    {
                        var row = rows[rowIndex];
                        var item = ((IssueTableItem)row);
                        var issue = item.ReportItem;
                        string cellString;

                        if (PropertyTypeUtil.IsCustom(propertyType))
                        {
                            var customPropertyIndex = PropertyTypeUtil.ToCustomIndex(propertyType);

                            switch (propertyFormat)
                            {
                                case PropertyFormat.Bytes:
                                    cellString =
                                        Formatting.FormatSize(issue.GetCustomPropertyUInt64(customPropertyIndex));
                                    break;
                                case PropertyFormat.Time:
                                    cellString =
                                        Formatting.FormatTime(issue.GetCustomPropertyFloat(customPropertyIndex));
                                    break;
                                case PropertyFormat.ULong:
                                    var ulongAsString = issue.GetCustomProperty(customPropertyIndex);
                                    cellString = ulong.TryParse(ulongAsString, out var ulongValue) ? ulongAsString : "";
                                    break;
                                case PropertyFormat.Integer:
                                    var intAsString = issue.GetCustomProperty(customPropertyIndex);
                                    cellString = int.TryParse(intAsString, out var intValue) ? intAsString : "";
                                    break;
                                case PropertyFormat.Percentage:
                                    cellString = Formatting.FormatPercentage(issue.GetCustomPropertyFloat(customPropertyIndex), 1);
                                    break;
                                case PropertyFormat.Float:
                                    cellString = Formatting.FormatFloat(issue.GetCustomPropertyFloat(customPropertyIndex), property.DecimalPlaces);
                                    break;
                                default:
                                    cellString = issue.GetProperty(propertyType);
                                    break;
                            }
                        }
                        else
                        {
                            cellString = issue.GetProperty(propertyType);
                        }

                        var propWidth = Utility.EstimateWidth(cellString);

                        if (propWidth > widestPropWidth)
                        {
                            widestPropString = cellString;
                            widestPropWidth = propWidth;
                        }
                    }
                }

                var width = Utility.GetWidth_SlowButAccurate(widestPropString);

                // Space to accommodate indenting in column 0
                if (columnIndex == 0)
                {
                    width += LayoutSize.CellItemTreeIndent;
                }

                if (widestPropString != property.Name && HasIcon(property))
                    width += LayoutSize.CellItemIconSize;

                // CalcSize underestimates the width of text in cells. Why? No idea. This is a fudge.
                width += LayoutSize.CellWidthPadding;

                var clamp = property.MaxAutoWidth;
                if (clamp != 0 && width > clamp)
                    width = clamp;

                header.GetColumn(columnIndex).width = width;
            }
        }

        bool HasIcon(PropertyDefinition property)
        {
            switch (property.Type)
            {
                case PropertyType.LogLevel:
                case PropertyType.Severity:
                case PropertyType.IsIgnored:
                    return true;
                case PropertyType.Description:
                    return m_Desc.DescriptionWithIcon;
                default:
                    if (PropertyTypeUtil.IsCustom(property.Type))
                    {
                        // ULong and Integer actually CAN have icons, but only when they also have empty strings, so the size
                        // of the column is likely to be dictated by some other cell.
                        switch (property.Format)
                        {
                            case PropertyFormat.Bool:
                                return true;
                            case PropertyFormat.ULong:
                                return false;
                            case PropertyFormat.Integer:
                                return false;
                            default:
                                return false;
                        }
                    }
                    return false;
            }
        }

        public virtual void Clear()
        {
            if (m_Table == null)
                return;

            m_Issues.Clear();
            m_Table.Clear();

            MarkDirty();
        }

        /// <summary>
        /// Mark view as dirty. Use this to force a table reload.
        /// </summary>
        public void MarkDirty()
        {
            m_Dirty = true;
        }

        /// <summary>
        /// Mark column widths as dirty. Use this to force the table columns to resize to fit the displayed content.
        /// </summary>
        public void MarkColumnWidthsDirty()
        {
            m_ColumnWidthsDirty = true;
        }

        internal bool ColumnWidthsDirty => m_ColumnWidthsDirty;

        void OnColumnResizedByUser(int columnIndex)
        {
            m_UserSizedColumns.Add(m_Layout.Properties[columnIndex].Name);
        }

        void RefreshIfDirty()
        {
            if (!m_Dirty)
                return;

            m_Table.Reload();
            m_Dirty = false;
        }

        private bool cacheDiagnosticProperty = true;
        private bool diagnosticResult = false;

        // TODO: remove this method when not used anymore
        public bool IsDiagnostic()
        {
            if (cacheDiagnosticProperty)
            {
                diagnosticResult = Array.Exists(m_Layout.Properties, p => p.Type == PropertyType.Severity);
                cacheDiagnosticProperty = false;
            }

            return diagnosticResult;
        }

        public bool IsValid()
        {
            return m_Layout.Properties.Length == 0 || m_Table != null;
        }

        public virtual void DrawFilters()
        {
        }

        protected virtual void DrawRowActionButtons(Descriptor descriptor)
        {
        }

        // Whether the page this view heads has nothing that applies to the project.
        public virtual bool IsPageOutOfScope()
        {
            return false;
        }

        // Drawn in place of the content when IsPageOutOfScope() returns true.
        public virtual void DrawOutOfScopePage()
        {
        }

        public virtual void DrawContent()
        {
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                DrawTable();
            }

            GUILayout.Space(SharedStyles.SectionSpacing);

            if (m_Desc.ShowDependencyView)
            {
                var selectedIssues = GetSelection();
                DrawDependencyView(selectedIssues);
                GUILayout.Space(SharedStyles.SectionSpacing);
            }
        }

        protected virtual void DrawDetailsSummary(ReportItem[] selectedIssues, HashSet<string> descriptorIdSet)
        {
            var severity = selectedIssues[0].Severity;
            var areas = Areas.None;
            var showSeverity = true;
            string title = null;
            foreach (var issue in selectedIssues)
            {
                var descriptor = issue.IsIssue() ? issue.Id.GetDescriptor() : null;
                title = descriptor?.Title ?? issue.Description;

                showSeverity &= issue.IsIssue() && issue.Severity == severity;
                areas |= descriptor?.Areas.Value ?? 0;
            }

            EditorGUILayout.LabelField(
                (descriptorIdSet.Count == 1) ? title : SharedContents.MultipleIssues, SharedStyles.DetailsTitleLabel);

            GUILayout.Space(4.0f);

            if (showSeverity)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(Contents.Severity, EditorStyles.wordWrappedLabel, GUILayout.ExpandWidth(false));
                    GUILayout.FlexibleSpace();

                    var severityContent = Utility.GetSeverityIconWithText(severity);
                    var iconSize = EditorGUIUtility.singleLineHeight;
                    GUILayout.Label(severityContent.image, GUIStyle.none, GUILayout.Width(iconSize), GUILayout.Height(iconSize));
                    GUILayout.Label(severityContent.text, EditorStyles.wordWrappedLabel, GUILayout.ExpandWidth(false));
                }
            }

            if (areas != Areas.None)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(Contents.Areas, EditorStyles.wordWrappedLabel, GUILayout.ExpandWidth(false));
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(areas.ToFrontendString(), EditorStyles.wordWrappedLabel);
                }
            }

            EditorGUILayout.Space();
        }

        // Shows the details of the selected issues, or the view's information when nothing is selected.
        public void DrawDetailsPanel()
        {
            if (!m_Desc.ShowDetails)
                return;

            var selectedIssues = GetSelection();

            using (new EditorGUILayout.VerticalScope(SharedStyles.DetailsPanel, GUILayout.Width(LayoutSize.DetailsPanelWidth), GUILayout.ExpandHeight(true)))
            {
                if (selectedIssues.Length == 0)
                {
                    DrawInfo();
                }
                else
                {
                    var descriptorIdSet = new HashSet<string>();
                    foreach (var issue in selectedIssues)
                        descriptorIdSet.Add(issue.Id);

                    DrawDetailsSummary(selectedIssues, descriptorIdSet);
                    DrawDetails(selectedIssues, descriptorIdSet);
                }
            }

            Utility.DrawVerticalDivider(GUILayoutUtility.GetLastRect(), false);
        }

        protected virtual void DrawInfo()
        {
            EditorGUILayout.LabelField(Contents.Information, SharedStyles.DetailsTitleLabel);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(Contents.SelectToSeeDetails, EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();
        }

        // Called before the content is drawn, so drag events are handled before the table can consume them.
        public virtual void HandleDragEvents()
        {
        }

        // Drawn in the page header, below the view's description.
        public virtual void DrawDescriptionNotice()
        {
        }

        void DrawTable()
        {
            RefreshIfDirty();

            var tableArea = EditorGUILayout.BeginVertical();

            DrawToolbar();

            // Because adjusting the column width relies on GUIStyle.CalcSize, and because that method can only be called during an OnGUI event, we have to set the widths here.
            if (m_ColumnWidthsDirty)
            {
                AdjustColumnWidths();
                m_ColumnWidthsDirty = false;
            }

            var r = GUILayoutUtility.GetRect(0, 0, GUIStyle.none, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(r, SharedStyles.TableBackgroundColor);

            m_Table.OnGUI(r);

            EditorGUILayout.EndVertical();

            Utility.DrawOutline(tableArea);
        }

        public virtual void DrawSearch()
        {
            EditorGUILayout.BeginHorizontal();

            // note that we don't need to detect string changes (with EditorGUI.Begin/EndChangeCheck(), because the TreeViewController already triggers a BuildRows() when the text changes
            EditorGUILayout.LabelField(Contents.SearchStringLabel, ProjectAuditorWindow.LayoutSize.FilterOptionsLabelWidth);

            EditorGUI.BeginChangeCheck();

            m_PendingSearchString = EditorGUILayout.ToolbarSearchField(SearchString, GUILayout.Width(280));
            m_Table.searchString = m_TextFilter.searchString;

            if (EditorGUI.EndChangeCheck())
            {
                m_NextSearchOffDelegate?.Invoke();
#pragma warning disable UAL0018 // holds only the cancel token for the pending debounce; a reload drops the pending callback with the tick subscribers, and the next keystroke invokes and replaces the token, so a stale one cancels nothing
                m_NextSearchOffDelegate = EditorApplication.CallDelayed(UpdateSearchDelayed, UnityEditor.SearchUtils.debounceThresholdMs / 1000f);
#pragma warning restore UAL0018
            }
            else if (m_PendingSearchString == m_TextFilter.searchString)
            {
                m_PendingSearchString = null;
            }

            if (GUILayout.Button(Contents.SearchJumpButton, SharedStyles.OpenSearchWindowButton, GUILayout.Height(18), GUILayout.Width(18)))
                OpenIssuesInSearchWindow();


            GUILayout.FlexibleSpace();

            EditorGUILayout.EndHorizontal();
        }

        // the pending string is the text typed since the last debounce, so it is what the field shows
        string SearchString => m_PendingSearchString ?? m_TextFilter.searchString;

        internal ISearchView OpenIssuesInSearchWindow()
        {
            return Utility.SearchWindow(IssueSearchProvider.kProviderId, "Project Auditor Report", SearchString);
        }

        void UpdateSearchDelayed()
        {
            if (m_PendingSearchString != null)
            {
                m_TextFilter.searchString = m_PendingSearchString;
                m_PendingSearchString = null;
                m_Window.Repaint();
            }
        }

        void DrawToolbar()
        {
            var toolbarRect = EditorGUILayout.BeginHorizontal(SharedStyles.TableToolbar);
            Utility.SetToolbarBounds(toolbarRect);

            // Hover highlights only update on repaint, which the window doesn't request on mouse move
            if (Event.current.type == EventType.MouseMove && toolbarRect.Contains(Event.current.mousePosition))
                m_Window.Repaint();

            DrawViewOptions();

            EditorGUILayout.Space();

            DrawDataOptions();

            EditorGUILayout.EndHorizontal();

            Utility.DrawHorizontalDivider(toolbarRect);
        }

        public virtual void DrawDetails(ReportItem[] selectedIssues, HashSet<string> descriptorIdSet)
        {
            Descriptor descriptor = null;
            bool allFixed = true;
            //bool anyFixable = false;
            bool allFixable = true;
            foreach (var issue in selectedIssues)
            {
                descriptor = issue.Id.GetDescriptor();
                if (allFixed && descriptor.Fixer != null && issue.WasFixed == false)
                    allFixed = false;
                //if (!anyFixable && currentDescriptor.Fixer != null)
                //    anyFixable = true;
                if (allFixable && descriptor.Fixer == null)
                    allFixable = false;
            }

            var numSelectedIDs = descriptorIdSet.Count;
            bool multipleSelectedIDs = numSelectedIDs > 1;

            string selectedText;
            string recommendationText;
            string documentationUrl;
            if (multipleSelectedIDs)
            {
                selectedText = k_MultipleSelectionText;
                recommendationText = k_MultipleSelectionText;
                documentationUrl = null;
                descriptor = null;
            }
            else
            {
                selectedText = descriptor.Description;
                recommendationText = descriptor.Recommendation;
                documentationUrl = descriptor.DocumentationUrl;

                if (selectedIssues[0].IsUpgradeIssue)
                {
                    var recommendation = selectedIssues[0].UpgradeProperties[(int)UpgradeProperties.Recommendation];
                    recommendationText += $"\n\n<i>{recommendation}</i>";
                }
            }

            DrawDetailsHeader(SharedContents.Details, selectedText, documentationUrl);
            DrawDetailsContent(selectedText, documentationUrl);
            EditorGUILayout.Space();

            DrawDetailsHeader(SharedContents.Recommendation, recommendationText, null);
            DrawDetailsContent(recommendationText, null, ref m_RecommendationScrollPos);
            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(m_ViewManager.HasPendingCategories()))
            {
                if (allFixable) // If Quick Fix displayed a preview before applying fixes, we could show the button if only part of the selection was fixable (anyFixable), but for now, hide it to avoid confusion
                {
                    using (new EditorGUI.DisabledScope(allFixed))
                    {
                        var content = (multipleSelectedIDs || string.IsNullOrEmpty(descriptor.FixerLabel))
                            ? SharedContents.QuickFix
                            : L10n.TempContent(descriptor.FixerLabel, null);

                        DrawActionButton(allFixed ? SharedContents.QuickFixDone : content, () =>
                        {
                            ApplyQuickFixes(selectedIssues);
                        });
                    }
                }

                DrawRowActionButtons(descriptor);

                if (numSelectedIDs == 1)
                    m_ViewManager.AssistantController.DrawAskAssistantButton(descriptor, selectedIssues[0], DrawActionButton);

                var saveChanges = () =>
                {
                    ProjectAuditorSettings.instance.Save();
                    m_ViewManager.OnSelectedIssuesIgnoreRequested?.Invoke(selectedIssues);

                    if (m_Table == null)
                        return;

                    m_Table.Clear();
                    m_Table.AddIssues(m_Issues);
                    m_Table.Reload();
                };

                var setIgnoredForSelectedDescriptors = (bool ignored) =>
                {
                    // Summary views have no issues of their own, so use the report's
                    IEnumerable<ReportItem> issues = m_Table == null ? m_ViewManager.Report?.GetAllIssues() : m_Issues;
                    if (issues == null)
                        return;

                    foreach (var issue in issues)
                    {
                        if (descriptorIdSet.Contains(issue.Id))
                            issue.IsIgnored = ignored;
                    }
                };

                // Ignore
                var issuesAreIgnored = Array.TrueForAll(selectedIssues, i => i.IsIgnored);
                if (issuesAreIgnored)
                {
                    DrawActionButton(selectedIssues.Length > 1 ? Contents.DisplayAll : Contents.Display, () =>
                    {
                        foreach (var t in selectedIssues)
                            t.IsIgnored = false;

                        saveChanges();
                    });
                }
                else
                {
                    DrawActionButton(selectedIssues.Length > 1 ? Contents.IgnoreAll : Contents.Ignore, () =>
                    {
                        foreach (var t in selectedIssues)
                            t.IsIgnored = true;

                        saveChanges();
                    });
                }

                // Suppress
                var suppressedDiagnostics = UserPreferences.BuildSuppressedDiagnosticsSet();
                var issuesAreSuppressed = Array.TrueForAll(selectedIssues, i => suppressedDiagnostics.Contains(i.Id));

                if (issuesAreSuppressed)
                {
                    DrawActionButton(multipleSelectedIDs ? Contents.UnsuppressAll : Contents.Unsuppress, () =>
                    {
                        setIgnoredForSelectedDescriptors(false);
                        UserPreferences.RemoveSuppressedDiagnostics(descriptorIdSet);
                        saveChanges.Invoke();
                    });
                }
                else
                {
                    DrawActionButton(multipleSelectedIDs ? Contents.SuppressAll : Contents.Suppress, () =>
                    {
                        var title = multipleSelectedIDs ? Contents.SuppressAllTitle : Contents.SuppressTitle;
                        var message =
                            (multipleSelectedIDs ? string.Format(Contents.SuppressAllBody, descriptorIdSet.Count) : Contents.SuppressBody)
                            + "\n\n"
                            + Contents.SuppressReview;

                        var choice = EditorUtility.DisplayDialogComplex(title, message, Contents.SuppressConfirm, Contents.SuppressCancel, Contents.SuppressOpenSettings);
                        if (choice == 2)
                            EditorInterop.OpenProjectAuditorProjectSettings();

                        if (choice != 0)
                            return;

                        setIgnoredForSelectedDescriptors(true);
                        UserPreferences.AddSuppressedDiagnostics(descriptorIdSet);
                        saveChanges.Invoke();
                    });
                }
            }
        }

        protected void DrawDetailsHeader(GUIContent title, string copyText, string docsUrl)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(title, SharedStyles.BoldLabel);
                DrawDetailsButtons(copyText, docsUrl);
            }
        }
        protected void DrawDetailsContent(string text, string docsUrl)
        {
            DrawDetailsContent(text, docsUrl, ref m_DetailsScrollPos);
        }

        protected void DrawDetailsContent(string text, string docsUrl, ref Vector2 scrollPos)
        {
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(false));

            var rect = GUILayoutUtility.GetRect(L10n.TempContent(text, null), SharedStyles.TextArea, GUILayout.ExpandHeight(false));
            EditorGUI.SelectableLabel(rect, text, SharedStyles.TextArea);

            DrawDetailsExternalDocsLink(docsUrl);

            EditorGUILayout.EndScrollView();
        }

        protected void DrawDetailsExternalDocsLink(string docsUrl)
        {
            if (!string.IsNullOrEmpty(docsUrl) && !Utility.IsInternalDocsLink(docsUrl))
            {
                if (GUILayout.Button(SharedContents.DocumentationExternal, SharedStyles.LinkLabel))
                    Application.OpenURL(docsUrl); // Only show this icon for external docs

                EditorGUIUtility.AddCursorRect(GUILayoutUtility.GetLastRect(), MouseCursor.Link);
            }
        }

        public virtual void DrawViewOptions()
        {
            if (m_ViewManager.OnAnalysisRequested != null && m_ViewManager.Report.IsForCurrentProject())
            {
                GUI.enabled = !m_ViewManager.HasPendingCategories();

                DrawToolbarButton(Contents.AnalyzeNowButton, () =>
                {
                    if (m_Table.HasIgnoredUnsuppressedIssues())
                    {
                        if (EditorUtility.DisplayDialog(Contents.DiscardTitle, Contents.DiscardQuestion, Contents.DiscardIgnoredItems, Contents.Cancel))
                            m_ViewManager.OnAnalysisRequested(m_Desc.Category);
                    }
                    else
                    {
                        m_ViewManager.OnAnalysisRequested(m_Desc.Category);
                    }
                },
                GUILayout.Width(LayoutSize.ToolbarIconSize));

                GUI.enabled = true;
            }

            if (!m_Layout.IsHierarchy)
            {
                EditorGUI.BeginChangeCheck();
                m_Table.flatView = !DrawToolbarToggle(!m_Table.flatView, Contents.HierarchyButton, GUILayout.Width(LayoutSize.ToolbarIconSize));
                if (EditorGUI.EndChangeCheck())
                {
                    MarkDirty();
                }

                using (new EditorGUI.DisabledScope(m_Table.flatView))
                {
                    Utility.ToolbarDropdownList(m_GroupDropdownItems, m_Table.groupPropertyIndex,
                        (data) =>
                        {
                            var groupPropertyIndex = (int)data;
                            if (groupPropertyIndex != m_Table.groupPropertyIndex)
                            {
                                SetRowsExpanded(false);

                                m_Table.groupPropertyIndex = groupPropertyIndex;
                                m_Table.Clear();
                                m_Table.AddIssues(m_Issues);
                                m_Table.Reload();
                            }
                        }, GUILayout.MinWidth(ToolbarButtonSize * 2));

                    // collapse/expand buttons
                    DrawToolbarButton(Contents.CollapseAllButton, () => SetRowsExpanded(false));
                    DrawToolbarButton(Contents.ExpandAllButton, () => SetRowsExpanded(true));
                }
            }
        }

        void DrawDataOptions()
        {
            if (m_Desc.OnDrawToolbar != null)
                m_Desc.OnDrawToolbar(m_ViewManager);

            if (Utility.ToolbarButtonWithDropdownList(Contents.ExportButton, k_ExportModeStrings,
                (data) =>
                {
                    var mode = (ExportMode)data;
                    switch (mode)
                    {
                        case ExportMode.All:
                            Export();
                            return;
                        case ExportMode.Filtered:
                            Export(Match);
                            return;
                        case ExportMode.Selected:
                            var selectedItems = m_Table.GetSelectedItems();
                            Export(issue =>
                            {
                                return selectedItems.Exists(item => item.Find(issue));
                            });
                            return;
                    }
                }, GUILayout.Width(ToolbarButtonSize)))
            {
                Export();

                GUIUtility.ExitGUI();
            }
        }

        void DrawDependencyView(ReportItem[] issues)
        {
            if (m_ViewStates.dependencies)
                EditorGUILayout.BeginVertical(GUILayout.Height(LayoutSize.DependencyViewHeight));
            else
                EditorGUILayout.BeginVertical();

            m_ViewStates.dependencies = Utility.BoldFoldout(m_ViewStates.dependencies, m_Desc.DependencyViewGuiContent != null ? m_Desc.DependencyViewGuiContent : Contents.Dependencies);
            if (m_ViewStates.dependencies)
            {
                if (issues.Length == 0)
                {
                    EditorGUILayout.LabelField(k_NoSelectionText, SharedStyles.TextArea, GUILayout.MaxHeight(LayoutSize.FoldoutMaxHeight));
                }
                else if (issues.Length > 1)
                {
                    EditorGUILayout.LabelField(k_MultipleSelectionText, SharedStyles.TextArea, GUILayout.MaxHeight(LayoutSize.FoldoutMaxHeight));
                }
                else// if (issues.Length == 1)
                {
                    var selection = issues[0];
                    var dependencies = selection.Dependencies;

                    m_DependencyView.SetRoot(dependencies);

                    if (dependencies != null)
                    {
                        var r = EditorGUILayout.GetControlRect(GUILayout.ExpandHeight(true));

                        m_DependencyView.OnGUI(r);
                    }
                    else
                    {
                        var label = selection.HasDependencies ? k_AnalysisIsRequiredText : k_NoDependenciesText;
                        EditorGUILayout.LabelField(label, SharedStyles.TextArea, GUILayout.MaxHeight(LayoutSize.FoldoutMaxHeight));
                    }
                }
            }

            EditorGUILayout.EndVertical();
        }

        public void SetSearch(string filter)
        {
            if (m_TextFilter != null)
                m_TextFilter.searchString = filter;
        }

        public int GetSelectionCount()
        {
            var selectedItems = m_Table.GetSelectedItems();
            return selectedItems.Count;
        }

        public virtual ReportItem[] GetSelection()
        {
            return m_Table.GetSelectedReportItems();
        }

        public void SetSelection(Func<ReportItem, bool> predicate)
        {
            RefreshIfDirty();

            // Expand all rows. This is a workaround for the fact that we can't select rows that are not visible.
            SetRowsExpanded(true);

            var rows = m_Table.GetRows();
            #pragma warning disable UAC2001 // Avoid Linq
            var selectedIDs = new List<int>(rows.Select(item => item as IssueTableItem).Where(i => i != null && i.ReportItem != null && predicate(i.ReportItem)).Select(i => i.id));
#pragma warning restore UAC2001

            m_Table.SetSelection(selectedIDs);
        }

        public void FrameSelection()
        {
            var selectedItems = m_Table.GetSelectedItems();
            if (selectedItems.Count > 0)
            {
                var firstItem = selectedItems[0];
                m_Table.FrameItem(firstItem.id);
            }
        }

        public virtual void ClearSelection()
        {
            m_Table.ClearSelection();
        }

        void SetRowsExpanded(bool expanded)
        {
            if (expanded)
            {
                var rows = m_Table.GetRows();

                #pragma warning disable UAC2001 // Avoid Linq
                m_Table.SetExpanded(rows.Select(r => r.id).ToList());
#pragma warning restore UAC2001
            }
            else
            {
                m_Table.CollapseAllGroups();
            }
        }

        protected virtual IReadOnlyCollection<ReportItem> GetIssuesToExport()
        {
            return m_ViewManager.Report.FindByCategory(m_Layout.Category);
        }

        protected virtual void Export(Func<ReportItem, bool> predicate = null)
        {
            var path = EditorUtility.SaveFilePanel("Save to CSV file", UserPreferences.LoadSavePath, string.Format("project-auditor-{0}.csv", m_Desc.Category).ToLower(), "csv");
            if (path.Length != 0)
            {
                using (var exporter = new CsvExporter())
                {
                    var issues = GetIssuesToExport();
                    exporter.Export(path, m_Layout.Category, issues, issue =>
                        MatchesPage(issue) && (predicate == null || predicate(issue)));
                }

                EditorUtility.RevealInFinder(path);

                m_ViewManager.OnViewExportCompleted?.Invoke();

                UserPreferences.LoadSavePath = Path.GetDirectoryName(path);
            }
        }

        public virtual bool Match(ReportItem issue)
        {
            return m_BaseFilter.Match(issue) && m_TextFilter.Match(issue);
        }

        internal virtual bool MatchWithoutIgnoredState(ReportItem issue)
        {
            return Match(issue);
        }

        internal bool MatchesPage(ReportItem issue)
        {
            return m_Window == null || m_Window.MatchesPage(issue);
        }

        internal void OnEnable()
        {
            LoadSettings();
        }

        public virtual void LoadSettings()
        {
            if (m_Table == null)
                return;

            var headerState = m_Table.multiColumnHeader.state;
            var columns = headerState.columns;
            var visibleColumns = new List<int>(headerState.visibleColumns);
            for (int i = 0; i < m_Layout.Properties.Length; i++)
            {
                var property = m_Layout.Properties[i];
                var widthKey = GetColumnWidthPrefKey(property);
                if (EditorPrefs.HasKey(widthKey))
                {
                    columns[i].width = Math.Max(columns[i].minWidth, EditorPrefs.GetFloat(widthKey));
                    m_UserSizedColumns.Add(property.Name);
                }

                var visibleKey = GetColumnVisiblePrefKey(property);
                if (columns[i].allowToggleVisibility && EditorPrefs.HasKey(visibleKey))
                {
                    visibleColumns.Remove(i);
                    if (EditorPrefs.GetBool(visibleKey))
                        visibleColumns.Add(i);
                }
            }
            visibleColumns.Sort();
            headerState.visibleColumns = visibleColumns.ToArray();

            var defaultGroupPropertyIndex = m_Layout.DefaultGroupPropertyIndex;
            m_Table.flatView = EditorPrefs.GetBool(GetPrefKey(k_FlatModeKey), defaultGroupPropertyIndex == -1);
            m_Table.showIgnoredIssues = EditorPrefs.GetBool(GetPrefKey(k_ShowIgnoredIssuesKey), false);
            m_Table.groupPropertyIndex = FindGroupPropertyIndex(EditorPrefs.GetString(GetGroupPrefKey()), defaultGroupPropertyIndex);
            m_SortPropertyIndex = EditorPrefs.GetInt(GetPrefKey(k_SortPropertyIndexKey), 0);
            m_SortAscending = EditorPrefs.GetBool(GetPrefKey(k_SortAscendingKey), true);
            m_Table.multiColumnHeader.SetSorting(m_SortPropertyIndex, m_SortAscending);

            m_TextFilter.searchDependencies = EditorPrefs.GetBool(GetPrefKey(k_SearchDepsKey), false);
            m_TextFilter.ignoreCase = EditorPrefs.GetBool(GetPrefKey(k_SearchIgnoreCaseKey), true);
            m_TextFilter.searchString = EditorPrefs.GetString(GetPrefKey(k_SearchStringKey));
        }

        // Grouping is persisted by name because EditorPrefs are shared by every project and every installed Editor,
        // where an index would resolve to a different property in a differently ordered layout. UUM-154765
        int FindGroupPropertyIndex(string propertyName, int defaultGroupPropertyIndex)
        {
            if (string.IsNullOrEmpty(propertyName))
                return defaultGroupPropertyIndex;

            var propertyIndex = Array.FindIndex(m_Layout.Properties, p => p.Name == propertyName);
            return propertyIndex != -1 ? propertyIndex : defaultGroupPropertyIndex;
        }

        public virtual void SaveSettings()
        {
            if (m_Table == null)
                return;

            var headerState = m_Table.multiColumnHeader.state;
            var columns = headerState.columns;
            for (int i = 0; i < m_Layout.Properties.Length; i++)
            {
                var property = m_Layout.Properties[i];
                var widthKey = GetColumnWidthPrefKey(property);
                if (m_UserSizedColumns.Contains(property.Name))
                    EditorPrefs.SetFloat(widthKey, columns[i].width);
                else
                    EditorPrefs.DeleteKey(widthKey);

                if (columns[i].allowToggleVisibility)
                    EditorPrefs.SetBool(GetColumnVisiblePrefKey(property), Array.IndexOf(headerState.visibleColumns, i) != -1);
            }
            EditorPrefs.SetBool(GetPrefKey(k_FlatModeKey), m_Table.flatView);
            EditorPrefs.SetBool(GetPrefKey(k_ShowIgnoredIssuesKey), m_Table.showIgnoredIssues);
            EditorPrefs.SetString(GetGroupPrefKey(), m_Layout.Properties[m_Table.groupPropertyIndex].Name);

            EditorPrefs.SetInt(GetPrefKey(k_SortPropertyIndexKey), m_SortPropertyIndex);
            EditorPrefs.SetBool(GetPrefKey(k_SortAscendingKey), m_SortAscending);

            EditorPrefs.SetBool(GetPrefKey(k_SearchDepsKey), m_TextFilter.searchDependencies);
            EditorPrefs.SetBool(GetPrefKey(k_SearchIgnoreCaseKey), m_TextFilter.ignoreCase);
            EditorPrefs.SetString(GetPrefKey(k_SearchStringKey), m_TextFilter.searchString);
        }

        internal string GetPrefKey(string key)
        {
            return $"{k_PrefKeyPrefix}.{ProjectAuditor.GetCategoryName(m_Desc.Category)}.{key}";
        }

        string GetGroupPrefKey()
        {
            return GetPrefKey(k_GroupPropertyKey);
        }

        string GetColumnWidthPrefKey(PropertyDefinition property)
        {
            return GetPrefKey($"{k_ColumnWidthKey}.{property.Name}");
        }

        string GetColumnVisiblePrefKey(PropertyDefinition property)
        {
            return GetPrefKey($"{k_ColumnVisibleKey}.{property.Name}");
        }

        public static void DrawActionButton(GUIContent guiContent, Action onClick)
        {
            if (GUILayout.Button(guiContent, GUILayout.Height(LayoutSize.ActionButtonHeight)))
            {
                onClick();
            }

            GUILayout.Space(4.0f);
        }

        public static void DrawToolbarButton(GUIContent guiContent, Action onClick)
        {
            DrawToolbarButton(guiContent, onClick, GUILayout.Width(ToolbarButtonSize));
        }

        public static bool DrawToolbarToggle(bool value, GUIContent guiContent, params GUILayoutOption[] options)
        {
            var result = GUILayout.Toggle(value, guiContent, SharedStyles.TableToolbarButton, options);
            Utility.DrawToolbarControlDivider(GUILayoutUtility.GetLastRect());
            return result;
        }

        static void DrawToolbarButton(GUIContent guiContent, Action onClick, GUILayoutOption option)
        {
            var clicked = GUILayout.Button(guiContent, SharedStyles.TableToolbarButton, option);
            Utility.DrawToolbarControlDivider(GUILayoutUtility.GetLastRect());
            if (clicked)
                onClick();
        }

        void DrawDetailsButtons(string copyText, string docsUrl)
        {
            int size = LayoutSize.TabButtonSize;

            if (!string.IsNullOrEmpty(docsUrl))
            {
                if (Utility.IsInternalDocsLink(docsUrl)) // Only show this icon for internal docs
                {
                    var rect = GUILayoutUtility.GetRect(SharedContents.DocumentationInternal, SharedStyles.DocumentationButton, GUILayout.Width(size), GUILayout.Height(size));
                    bool result = GUI.Button(rect, SharedContents.DocumentationInternal, SharedStyles.DocumentationButton);
                    EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);

                    if (result)
                        Application.OpenURL(Utility.GetVersionedDocsUrl(docsUrl));
                }
            }

            if (copyText != null)
            {
                var evt = Event.current;
                var content = SharedContents.CopyToClipboard;
                int id = GUIUtility.GetControlID(content, FocusType.Passive);
                var styleToUse = (m_TabButtonClickedID == id) ? SharedStyles.CopyToClipboardButtonClicked : SharedStyles.CopyToClipboardButton;
                var rect = GUILayoutUtility.GetRect(content, styleToUse, GUILayout.Width(size), GUILayout.Height(size));
                var isHoverState = rect.Contains(evt.mousePosition);
                bool result = GUI.Button(rect, content, styleToUse);

                EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);

                if (result)
                    EditorInterop.CopyToClipboard(Formatting.StripRichTextTags(copyText));

                if (evt.type == EventType.MouseMove)
                {
                    if (isHoverState)
                    {
                        if (m_TabButtonControlID != id)
                        {
                            m_TabButtonControlID = id;
                            m_Window?.Repaint();
                            return;
                        }
                    }
                    else
                    {
                        if (m_TabButtonControlID == id)
                        {
                            m_TabButtonControlID = 0;
                            m_Window?.Repaint();
                            return;
                        }
                    }
                }

                // Display the clicked state for 1 second
                if (result)
                {
                    m_TabButtonClickedStartTimer = DateTime.UtcNow;
                    m_TabButtonClickedID = id;
                }
                if (evt.type == EventType.Layout)
                {
                    if (m_TabButtonClickedID == id)
                    {
                        var endTime = m_TabButtonClickedStartTimer + TimeSpan.FromSeconds(1);
                        if (DateTime.UtcNow < endTime)
                            m_Window?.Repaint();
                        else
                            m_TabButtonClickedID = 0;
                    }
                }
            }
        }

        // pref keys
        const string k_PrefKeyPrefix = "ProjectAuditor.AnalysisView.";
        const string k_ColumnWidthKey = "ColumnWidth";
        const string k_ColumnVisibleKey = "ColumnVisible";
        const string k_FlatModeKey = "FlatMode";
        const string k_ShowIgnoredIssuesKey = "ShowIgnoredIssues";
        const string k_GroupPropertyKey = "GroupProperty";
        const string k_SortPropertyIndexKey = "SortPropertyIndex";
        const string k_SortAscendingKey = "SortAscending";
        const string k_SearchDepsKey = "SearchDeps";
        const string k_SearchIgnoreCaseKey = "SearchIgnoreCase";
        const string k_SearchStringKey = "SearchString";

        // UI strings
        protected const string k_NoSelectionText = "<No selection>";
        protected const string k_NoDependenciesText = "<No dependencies>";
        protected const string k_AnalysisIsRequiredText = "<Missing Data: Please Analyze>";
        protected const string k_MultipleSelectionText = "<Multiple selection>";
        protected const string k_NoneSelectionText = "<None>";

        public static int ToolbarButtonSize => LayoutSize.ToolbarButtonSize;
        public static int ToolbarIconSize => LayoutSize.ToolbarIconSize;

        static readonly string[] k_ExportModeStrings =
        {
            "All",
            "Filtered",
            "Selected"
        };

        protected static class LayoutSize
        {
            public const int FoldoutMaxHeight = 220;
            public const int DependencyViewHeight = 200;
            public const int DetailsPanelWidth = 288;
            public const int ToolbarButtonSize = 80;
            public const int ToolbarIconSize = 32;
            public const int ActionButtonHeight = 24;
            public const int TableHeaderHeight = 26;
            public const int TabButtonSize = 16;
            public const int CellItemIconSize = 16;
            public const int CellWidthPadding = 6;
            public const int CellItemTreeIndent = 30;
        }

        static class Contents
        {
            public static readonly GUIContent AnalyzeNowButton = Utility.GetIcon(Utility.IconType.Refresh, "Analyze Now!");
            public static readonly GUIContent HierarchyButton = Utility.GetIcon(Utility.IconType.Hierarchy, "Show/Hide Hierarchy");

            public static readonly GUIContent ExportButton = new GUIContent("Export", "Export current view to .csv file");
            public static readonly GUIContent ExpandAllButton = new GUIContent("Expand All");
            public static readonly GUIContent CollapseAllButton = new GUIContent("Collapse All");

            public static readonly GUIContent Information = new GUIContent("Information");
            public static readonly GUIContent SearchStringLabel = new GUIContent("Search:", "Text search options");
            public static readonly GUIContent Dependencies = new GUIContent("Dependencies");

            public static readonly GUIContent SearchJumpButton = L10n.IconContent("SearchJump Icon", "Open in Search", null);

            public static readonly GUIContent Severity = L10n.TextContent("Severity:", null, null, null);
            public static readonly GUIContent Areas = L10n.TextContent("Areas:", null, null, null);

            public static readonly GUIContent Ignore = L10n.TextContent("Ignore Issue", "Ignore selected issue", null, null);
            public static readonly GUIContent IgnoreAll = L10n.TextContent("Ignore Issues", "Ignore selected issues", null, null);
            public static readonly GUIContent Suppress = L10n.TextContent("Suppress Issue Type", "Add this issue type to the list of suppressed issues that are not included in future reports", null, null);
            public static readonly GUIContent SuppressAll = L10n.TextContent("Suppress Issue Types", "Add these issue types to the list of suppressed issues that are not included in future reports", null, null);
            public static readonly GUIContent Display = L10n.TextContent("Display Issue", "Show selected issue", null, null);
            public static readonly GUIContent DisplayAll = L10n.TextContent("Display Issues", "Show selected issues", null, null);
            public static readonly GUIContent Unsuppress = L10n.TextContent("Unsuppress Issue Type", "Include this issue type in future reports", null, null);
            public static readonly GUIContent UnsuppressAll = L10n.TextContent("Unsuppress Issue Types", "Include these issue types in future reports", null, null);
            public static readonly GUIContent SelectToSeeDetails = L10n.TextContent("Select an item to see details and recommendations.", null, null, null);

            public static readonly string DiscardTitle = L10n.Tr("Analyze Now", null);
            public static readonly string DiscardQuestion = L10n.Tr("If you analyze this section, your currently ignored items will be discarded.", null);
            public static readonly string DiscardIgnoredItems = L10n.Tr("Discard Ignored Items", null);
            public static readonly string Cancel = L10n.Tr("Cancel", null);

            public static readonly string SuppressTitle = L10n.Tr("Suppress Issue Type", null);
            public static readonly string SuppressAllTitle = L10n.Tr("Suppress Issue Types", null);
            public static readonly string SuppressBody = L10n.Tr("Suppressing this issue type will ignore it in the current report, and exclude it from all future reports.", null);
            public static readonly string SuppressAllBody = L10n.Tr("Suppressing these {0} issue types will ignore them in the current report, and exclude them from all future reports.", null);
            public static readonly string SuppressReview = L10n.Tr("You can review and manage suppressed issue types by navigating to " + ProjectAuditor.k_ProjectSettingsPath + " > Suppressed Issues.", null);
            public static readonly string SuppressConfirm = L10n.Tr("Suppress", null);
            public static readonly string SuppressCancel = L10n.Tr("Cancel", null);
            public static readonly string SuppressOpenSettings = L10n.Tr("Open Project Settings", null);
        }

        protected void ApplyQuickFixes(IReadOnlyList<ReportItem> issues)
        {
            var showProgress = issues.Count > 1;
            try
            {
                using (new AssetDatabase.AssetEditingScope())
                {
                    for (var i = 0; i < issues.Count; i++)
                    {
                        if (showProgress)
                        {
                            EditorUtility.DisplayProgressBar(SharedContents.QuickFix.text,
                                $"Applying fix {i + 1} of {issues.Count}…",
                                (float)i / issues.Count);
                        }

                        var issue = issues[i];
                        issue.Id.GetDescriptor().Fix(issue, m_ViewManager.Report.SessionInfo);
                    }
                }
            }
            finally
            {
                if (showProgress)
                    EditorUtility.ClearProgressBar();
            }

            m_ViewManager.OnSelectedIssuesQuickFixRequested?.Invoke(issues);
        }

        protected internal static class SharedContents
        {
            public static readonly GUIContent Details = new GUIContent("Details", "Issue Details");
            public static readonly GUIContent Recommendation = new GUIContent("Recommendation", "Recommendation on how to solve the issue");
            public static readonly GUIContent CopyToClipboard = L10n.TextContent(string.Empty, "Copy to Clipboard", null, null);
            public static readonly GUIContent QuickFix = new GUIContent("Quick Fix", "Automatically fix the issue");
            public static readonly GUIContent QuickFixDone = new GUIContent("Fixed", "Quick fix applied");
            public static readonly GUIContent DocumentationInternal = L10n.TextContent(string.Empty, "Open the Unity documentation", null, null);
            public static readonly GUIContent DocumentationExternal = new GUIContent("Learn More", "Open external documentation");
            public static readonly GUIContent Show = new GUIContent("Show:");
            public static readonly GUIContent ShowIgnoredIssues = new GUIContent("Show Ignored Issues");
            public static readonly GUIContent IssuesByArea = L10n.TextContent("Issues by Area", null, null, null);
            public static readonly GUIContent Analyze = L10n.TextContent("Analyze", null, null, null);

            public static readonly string MultipleIssues = L10n.Tr("Multiple Issues", null);
        }
    }
}
