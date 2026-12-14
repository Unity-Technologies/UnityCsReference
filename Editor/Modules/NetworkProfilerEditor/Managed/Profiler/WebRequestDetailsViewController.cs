// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling.Editor;
using UnityEditor.UIElements;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityEditor.Networking
{
    // Details view for the Web Requests profiler module: a summary strip, every request captured so
    // far, and an inspector for the selected one.
    //
    // The design this follows also specifies an Initiator column and a Message tab. The first needs
    // the calling script and line, which is capture that does not exist; the second is a WebSocket
    // frame log and we observe no frames. Both are left out rather than shown never filling.
    internal class WebRequestDetailsViewController : ProfilerModuleViewController
    {
        const string k_UxmlResourceName = "WebRequest/UXML/Profiler/WebRequestDetailsView.uxml";
        const string k_UssResourceName = "WebRequest/StyleSheets/Profiler/WebRequestDetailsView.uss";
        const string k_UssLightResourceName = "WebRequest/StyleSheets/Profiler/WebRequestDetailsViewLight.uss";
        const string k_UssDarkResourceName = "WebRequest/StyleSheets/Profiler/WebRequestDetailsViewDark.uss";
        const string k_InsecureIconResourceName = "WebRequest/Icons/UnsafeConnection.png";

        const int k_NativeTrackedRequestCap = 1024;

        const string k_OrderColumn = "order-column";
        const string k_StatusColumn = "status-column";
        const string k_MethodColumn = "method-column";
        const string k_NameColumn = "name-column";
        const string k_SourceColumn = "source-column";
        const string k_TypeColumn = "type-column";
        const string k_SizeColumn = "size-column";
        const string k_TimeColumn = "time-column";

        const string k_CellClass = "web-request-details-view__cell";
        const string k_NameCellClass = "web-request-details-view__name-cell";
        const string k_InsecureIconClass = "web-request-details-view__insecure-icon";
        const string k_CredentialIconClass = "web-request-details-view__credential-icon";
        const string k_TruncationNoteClass = "web-request-details-view__truncation-note";
        const string k_StatusSuccessClass = "web-request-details-view__status--success";
        const string k_StatusWarningClass = "web-request-details-view__status--warning";
        const string k_StatusErrorClass = "web-request-details-view__status--error";
        const string k_StatusInFlightClass = "web-request-details-view__status--in-flight";
        const string k_CopiedClass = "web-request-details-view__body-copy--copied";
        const long k_CopiedFeedbackMs = 1500;
        const string k_HiddenClass = "web-request-details-view--hidden";
        const string k_InsecureIconHiddenClass = "web-request-details-view__insecure-icon--hidden";
        const string k_ContainerClass = "web-request-details-view__container";

        const string k_InsecureTooltip = "Sent over plain HTTP, so the request and response were not encrypted.";

        const string k_RecordingStoppedClass = "web-request-details-view__recording-stopped";

        const string k_RecordingStoppedMessage = "This request was still in progress when capture stopped, so some of its details were not captured. To see the whole request, keep recording with the Web Requests module enabled until it finishes.";

        const string k_StoppedMidRequestText = "Not captured: capture stopped before the request finished.";

        const string k_CredentialTooltip = "This value is a credential and is stored in plain text in the profiler captures. Be careful when sharing a saved capture (.raw file).";

        internal const string k_InspectorVisiblePrefKey = "ProfilerWindow.WebRequests.DetailsPanel.Visible";
        internal const string k_InspectorWidthPrefKey = "ProfilerWindow.WebRequests.DetailsPanel.Width";

        // Must match the inspector's USS min-width, or the drag line is placed where the pane is not.
        const float k_InspectorMinWidth = 220f;

        readonly WebRequestProfilerModule m_Module;
        readonly WebRequestProfilerCaptureLog m_Log;

        // What the list shows: the log's records that pass the filter, in the user's sort order. The log
        // itself stays in capture order, because the merge keys off it and the summary totals the whole
        // capture rather than the visible rows.
        readonly List<WebRequestProfilerRecord> m_Rows = new List<WebRequestProfilerRecord>();
        readonly List<SortColumnDescription> m_SortOrder = new List<SortColumnDescription>();

        string m_Filter = string.Empty;

        bool m_InspectorVisible;

        MultiColumnListView m_ListView;
        ToolbarSearchField m_Search;
        ToolbarMenu m_ExportMenu;
        Label m_SummaryRequests;
        Label m_SummaryCompleted;
        Label m_SummaryTransferred;
        Label m_SummaryPending;
        Label m_SummaryLatency;
        Label m_SummaryErrors;
        Label m_SummaryBytes;

        TwoPaneSplitView m_Split;
        VisualElement m_SplitDragLineAnchor;
        ToolbarButton m_InspectorToggle;
        VisualElement m_Inspector;
        Label m_InspectorEmpty;
        List<HelpBox> m_RecordingStoppedBoxes;
        TabView m_Tabs;
        Tab m_PayloadTab;
        Tab m_HeadersTab;
        Foldout m_QueryParameters;
        Foldout m_RequestPayload;
        Foldout m_ResponseHeaders;
        Foldout m_RequestHeaders;
        Foldout m_RequestWireHeaders;
        Label m_FieldUrl;
        Label m_FieldMethod;
        Label m_FieldStatus;
        VisualElement m_FieldStatusDot;
        Label m_FieldSource;
        Label m_FieldType;
        Label m_FieldTransferred;
        Label m_FieldDuration;
        Label m_TimingEmpty;
        VisualElement m_TimingPhases;
        VisualElement m_QueryParameterRows;
        TextField m_QueryParametersText;
        UnityEngine.UIElements.Button m_QueryParametersSource;
        UnityEngine.UIElements.Button m_RequestPayloadSource;
        UnityEngine.UIElements.Button m_ResponseBodySource;
        UnityEngine.UIElements.Button m_QueryParametersCopy;
        UnityEngine.UIElements.Button m_RequestPayloadCopy;
        UnityEngine.UIElements.Button m_ResponseBodyCopy;
        string m_SelectedUrl = string.Empty;
        bool m_QueryParametersShowSource;
        bool m_RequestPayloadShowSource;
        bool m_ResponseBodyShowSource;
        Label m_RequestPayloadStatus;
        TextField m_RequestPayloadText;
        TreeView m_RequestPayloadTree;
        Label m_ResponseBodyStatus;
        TextField m_ResponseBodyText;
        TreeView m_ResponseBodyTree;

        public WebRequestDetailsViewController(ProfilerWindow profilerWindow, WebRequestProfilerModule module)
            : base(profilerWindow)
        {
            m_Module = module;
            m_Log = module.captureLog;
        }

        protected override VisualElement CreateView()
        {
            var tree = EditorGUIUtility.LoadRequired(k_UxmlResourceName) as VisualTreeAsset;
            var style = EditorGUIUtility.LoadRequired(k_UssResourceName) as StyleSheet;

            var themedStyle = EditorGUIUtility.LoadRequired(
                EditorGUIUtility.isProSkin ? k_UssDarkResourceName : k_UssLightResourceName) as StyleSheet;

            var view = tree.Instantiate();
            view.AddToClassList(k_ContainerClass);
            view.styleSheets.Add(style);
            view.styleSheets.Add(themedStyle);

            m_SummaryRequests = view.Q<Label>("web-request-details-view__summary-requests");
            m_SummaryCompleted = view.Q<Label>("web-request-details-view__summary-completed");
            m_SummaryTransferred = view.Q<Label>("web-request-details-view__summary-transferred");
            m_SummaryPending = view.Q<Label>("web-request-details-view__summary-pending");
            m_SummaryLatency = view.Q<Label>("web-request-details-view__summary-latency");
            m_SummaryErrors = view.Q<Label>("web-request-details-view__summary-errors");
            m_SummaryBytes = view.Q<Label>("web-request-details-view__summary-bytes");

            m_Inspector = view.Q<VisualElement>("web-request-details-view__inspector");
            m_InspectorEmpty = view.Q<Label>("web-request-details-view__inspector-empty");
            m_RecordingStoppedBoxes = view.Query<HelpBox>(className: k_RecordingStoppedClass).ToList();
            foreach (var box in m_RecordingStoppedBoxes)
                box.text = k_RecordingStoppedMessage;
            m_Tabs = view.Q<TabView>("web-request-details-view__tabs");
            m_HeadersTab = view.Q<Tab>("web-request-details-view__headers-tab");
            m_PayloadTab = view.Q<Tab>("web-request-details-view__payload-tab");
            m_QueryParameters = view.Q<Foldout>("web-request-details-view__query-parameters");
            m_RequestPayload = view.Q<Foldout>("web-request-details-view__request-payload");
            MoveIntoHeader(m_QueryParameters, view.Q("web-request-details-view__query-parameters-toolbar"));
            MoveIntoHeader(m_RequestPayload, view.Q("web-request-details-view__request-payload-toolbar"));
            m_ResponseHeaders = view.Q<Foldout>("web-request-details-view__response-headers");
            m_RequestHeaders = view.Q<Foldout>("web-request-details-view__request-headers");
            m_RequestWireHeaders = view.Q<Foldout>("web-request-details-view__request-wire-headers");
            m_FieldUrl = view.Q<Label>("web-request-details-view__field-url");
            m_FieldMethod = view.Q<Label>("web-request-details-view__field-method");
            m_FieldStatus = view.Q<Label>("web-request-details-view__field-status");
            m_FieldStatusDot = view.Q("web-request-details-view__field-status-dot");
            m_FieldSource = view.Q<Label>("web-request-details-view__field-source");
            m_FieldType = view.Q<Label>("web-request-details-view__field-type");
            m_FieldTransferred = view.Q<Label>("web-request-details-view__field-transferred");
            m_FieldUrl.enableRichText = false;
            m_FieldType.enableRichText = false;
            m_FieldDuration = view.Q<Label>("web-request-details-view__field-duration");
            m_TimingEmpty = view.Q<Label>("web-request-details-view__timing-empty");
            m_TimingPhases = view.Q<VisualElement>("web-request-details-view__timing-phases");

            m_QueryParameterRows = view.Q<VisualElement>("web-request-details-view__query-parameters-rows");
            m_QueryParametersText = view.Q<TextField>("web-request-details-view__query-parameters-text");
            m_RequestPayloadStatus = view.Q<Label>("web-request-details-view__request-payload-status");
            m_RequestPayloadText = view.Q<TextField>("web-request-details-view__request-payload-text");
            m_ResponseBodyStatus = view.Q<Label>("web-request-details-view__response-body-status");
            m_ResponseBodyText = view.Q<TextField>("web-request-details-view__response-body-text");

            m_RequestPayloadTree = SetUpBodyTree(view, "web-request-details-view__request-payload-tree");
            m_ResponseBodyTree = SetUpBodyTree(view, "web-request-details-view__response-body-tree");

            m_QueryParametersSource = SetUpSourceButton(view, "web-request-details-view__query-parameters-source",
                () => m_QueryParametersShowSource = !m_QueryParametersShowSource);
            m_RequestPayloadSource = SetUpSourceButton(view, "web-request-details-view__request-payload-source",
                () => m_RequestPayloadShowSource = !m_RequestPayloadShowSource);
            m_ResponseBodySource = SetUpSourceButton(view, "web-request-details-view__response-body-source",
                () => m_ResponseBodyShowSource = !m_ResponseBodyShowSource);

            m_QueryParametersCopy = SetUpCopyButton(view, "web-request-details-view__query-parameters-copy", () => WebRequestProfilerUrl.RawQueryString(m_SelectedUrl));
            m_RequestPayloadCopy = SetUpCopyButton(view, "web-request-details-view__request-payload-copy", () => m_RequestPayloadText.value);
            m_ResponseBodyCopy = SetUpCopyButton(view, "web-request-details-view__response-body-copy", () => m_ResponseBodyText.value);

            SetUpInspectorToggle(view);

            m_Search = view.Q<ToolbarSearchField>("web-request-details-view__search");
            m_Search.RegisterValueChangedCallback(OnFilterChanged);

            m_ExportMenu = view.Q<ToolbarMenu>("web-request-details-view__export");
            PopulateExportMenu(m_ExportMenu.menu, () => m_Rows.Count > 0, ExportHar);

            m_ListView = view.Q<MultiColumnListView>("web-request-details-view__list");
            m_ListView.sortingMode = ColumnSortingMode.Custom;
            SetUpColumns();
            m_ListView.itemsSource = m_Rows;
            m_ListView.selectionChanged += OnSelectionChanged;
            m_ListView.columnSortingChanged += OnColumnSortingChanged;

            m_Module.SyncCaptureLog();
            ReloadData();
            m_Module.captureLogChanged += ReloadData;
            ProfilerWindow.recordingStateChanged += OnRecordingStateChanged;

            return view;
        }

        protected override void Dispose(bool disposing)
        {
            if (!disposing)
                return;

            m_Module.captureLogChanged -= ReloadData;
            ProfilerWindow.recordingStateChanged -= OnRecordingStateChanged;
            if (m_ListView != null)
            {
                m_ListView.selectionChanged -= OnSelectionChanged;
                m_ListView.columnSortingChanged -= OnColumnSortingChanged;
            }

            if (m_Search != null)
                m_Search.UnregisterValueChangedCallback(OnFilterChanged);

            if (m_InspectorToggle != null)
                m_InspectorToggle.clicked -= ToggleInspector;

            m_SplitDragLineAnchor?.UnregisterCallback<PointerUpEvent>(OnSplitDragFinished);

            base.Dispose(disposing);
        }

        internal static void PopulateExportMenu(DropdownMenu menu, Func<bool> hasRows, Action<bool> export)
        {
            DropdownMenuAction.Status StatusOf(DropdownMenuAction _) =>
                hasRows() ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled;

            menu.AppendAction("Save as HAR...", _ => export(false), StatusOf);
            menu.AppendAction("Save as HAR (include sensitive data)...", _ => export(true), StatusOf);
        }

        void ExportHar(bool includeSensitiveData)
        {
            if (includeSensitiveData && !EditorUtility.DisplayDialog(
                "Include sensitive data",
                "The file will contain cookies and authorization headers. Anyone who has the file can use them to act as you. Do you want to continue?",
                "Save anyway",
                "Cancel"))
            {
                return;
            }

            var path = EditorUtility.SaveFilePanel(
                "Save as HAR",
                string.Empty,
                WebRequestProfilerHarExport.DefaultFileName(DateTime.Now),
                WebRequestProfilerHarExport.k_FileExtension);
            if (string.IsNullOrEmpty(path))
                return;

            try
            {
                WebRequestProfilerHarExport.ExportToFile(path, m_Rows, includeSensitiveData);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"Could not save the HAR file to '{path}': {e.Message}");
                EditorUtility.DisplayDialog("Could not save HAR file",
                    $"Unity could not save the file to '{path}'. Check that the folder exists and that you have permission to write to it.\n\n{e.Message}",
                    "OK");
            }
        }

        void SetUpInspectorToggle(VisualElement view)
        {
            m_Split = view.Q<TwoPaneSplitView>("web-request-details-view__split");
            m_InspectorToggle = view.Q<ToolbarButton>("web-request-details-view__inspector-toggle");
            m_InspectorToggle.Q<Image>("web-request-details-view__inspector-toggle-icon").image =
                EditorGUIUtility.LoadIcon("RightPanel");
            m_InspectorToggle.clicked += ToggleInspector;

            // Without a viewDataKey the split view forgets a dragged width on its next layout pass.
            m_SplitDragLineAnchor = m_Split.Q("unity-dragline-anchor");
            m_SplitDragLineAnchor?.RegisterCallback<PointerUpEvent>(OnSplitDragFinished);

            ApplyInspectorVisible(EditorPrefs.GetBool(k_InspectorVisiblePrefKey, true));
        }

        // Only a click writes the preference, so the panel shows until the user hides it themselves -
        // opening the view can never persist a state they did not choose.
        internal void ToggleInspector()
        {
            ApplyInspectorVisible(!m_InspectorVisible);
            EditorPrefs.SetBool(k_InspectorVisiblePrefKey, m_InspectorVisible);
        }

        void ApplyInspectorVisible(bool visible)
        {
            m_InspectorVisible = visible;

            if (visible)
            {
                // Absent a banked width, the UXML's dimension stands rather than a second copy of it here.
                m_Split.fixedPaneInitialDimension = Mathf.Max(
                    EditorPrefs.GetFloat(k_InspectorWidthPrefKey, m_Split.fixedPaneInitialDimension),
                    k_InspectorMinWidth);
                m_Split.UnCollapse();
            }
            else
            {
                m_Split.CollapseChild(1);
            }
        }

        void OnSplitDragFinished(PointerUpEvent evt)
        {
            var width = m_Split.fixedPane?.resolvedStyle.width ?? float.NaN;
            if (!float.IsNaN(width) && width >= k_InspectorMinWidth)
                EditorPrefs.SetFloat(k_InspectorWidthPrefKey, width);
        }

        void SetUpColumns()
        {
            BindColumn(k_StatusColumn, (label, record) =>
            {
                label.text = WebRequestProfilerFormatting.FormatStatusCode(record);
                label.tooltip = WebRequestProfilerFormatting.FormatStatus(record);
                SetStatusClass(label, record);
            });

            // One-based: the first request a user made is "1", not "0".
            BindColumn(k_OrderColumn, (label, record) => label.text = (record.captureIndex + 1).ToString());
            BindColumn(k_MethodColumn, (label, record) => label.text = record.method);
            BindNameColumn();
            BindColumn(k_SourceColumn, (label, record) =>
            {
                label.text = WebRequestProfilerFormatting.FormatSource(record);
                label.tooltip = label.text;
            });
            BindColumn(k_TypeColumn, (label, record) =>
            {
                var notCaptured = string.IsNullOrEmpty(record.contentType)
                    && WebRequestProfilerFormatting.IsFromHttpClientDiagnostics(record);
                label.text = notCaptured ? "-" : record.contentType;
                label.tooltip = notCaptured ? WebRequestProfilerFormatting.NotCapturedForHttpClient : label.text;
            });
            BindColumn(k_SizeColumn, (label, record) =>
            {
                label.text = WebRequestProfilerFormatting.FormatDownloadSize(record);
                // Here rather than makeCell: cells are recycled, and a measured row must not keep an
                // unmeasured one's explanation.
                label.tooltip = WebRequestProfilerFormatting.HasMeasuredDownload(record)
                    ? string.Empty
                    : WebRequestProfilerFormatting.NotMeasuredTooltipFor(record);
            });
            BindColumn(k_TimeColumn, (label, record) => label.text = WebRequestProfilerFormatting.FormatDuration(record.durationNs));
        }

        void BindColumn(string columnName, Action<Label, WebRequestProfilerRecord> bind)
        {
            var column = m_ListView.columns[columnName];
            column.makeCell = () =>
            {
                var label = CapturedTextLabel();
                label.AddToClassList(k_CellClass);
                AddRowContextMenu(label);
                return label;
            };
            column.bindCell = (element, index) =>
            {
                element.userData = index;
                bind((Label)element, m_Rows[index]);
            };
        }

        // Its own factory because the cell is a row rather than a bare label: the warning sits beside the
        // URL when the request went over plain HTTP.
        void BindNameColumn()
        {
            var column = m_ListView.columns[k_NameColumn];
            column.makeCell = () =>
            {
                var cell = new VisualElement();
                cell.AddToClassList(k_NameCellClass);

                // Ahead of the label, which grows to fill the cell and would otherwise push the icon to
                // the far edge, away from the URL it refers to.
                var warning = new Image { name = "insecure" };
                warning.AddToClassList(k_InsecureIconClass);
                warning.image = EditorGUIUtility.LoadIcon(k_InsecureIconResourceName);
                cell.Add(warning);

                var label = CapturedTextLabel();
                label.AddToClassList(k_CellClass);
                cell.Add(label);

                AddRowContextMenu(cell);
                return cell;
            };
            column.bindCell = (element, index) =>
            {
                element.userData = index;
                var record = m_Rows[index];

                var label = element.Q<Label>();
                label.text = record.url;
                label.tooltip = record.url;

                var warning = element.Q<Image>("insecure");
                warning.EnableInClassList(k_InsecureIconHiddenClass, !IsInsecure(record.url));
                warning.tooltip = k_InsecureTooltip;
            };
        }

        // Loopback is exempt: Unity allows plain HTTP there whatever the insecure-connections setting is,
        // so flagging it would fire on every local test server.
        internal static bool IsInsecure(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;

            return string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase) && !uri.IsLoopback;
        }

        // On every cell, not the row: MultiColumnListView builds a row from independent cell elements, and
        // a right-click lands on whichever one is under the pointer. The bound index rides on the element
        // because the menu opens without changing the selection.
        void AddRowContextMenu(VisualElement cell)
        {
            cell.AddManipulator(new ContextualMenuManipulator(evt => PopulateRowMenu(evt, cell)));
        }

        void PopulateRowMenu(ContextualMenuPopulateEvent evt, VisualElement cell)
        {
            if (!(cell.userData is int index) || index < 0 || index >= m_Rows.Count)
                return;

            var record = m_Rows[index];
            evt.menu.AppendAction("Copy URL", _ => EditorGUIUtility.systemCopyBuffer = record.url);
            evt.menu.AppendAction("Copy Details", _ => EditorGUIUtility.systemCopyBuffer = Describe(record));
        }

        internal static string Describe(WebRequestProfilerRecord record)
        {
            var builder = new System.Text.StringBuilder();
            builder.Append(record.method).Append(' ').Append(record.url).Append('\n');
            builder.Append("Status: ").Append(WebRequestProfilerFormatting.FormatStatus(record)).Append('\n');
            builder.Append("Source: ").Append(WebRequestProfilerFormatting.FormatSource(record)).Append('\n');
            if (!string.IsNullOrEmpty(record.contentType))
                builder.Append("Content type: ").Append(record.contentType).Append('\n');
            builder.Append("Transferred: ")
                .Append(WebRequestProfilerFormatting.FormatDownloadSize(record)).Append(" down / ")
                .Append(WebRequestProfilerFormatting.FormatUploadSize(record)).Append(" up\n");
            builder.Append("Duration: ").Append(WebRequestProfilerFormatting.FormatDuration(record.durationNs));
            return builder.ToString();
        }

        static void SetStatusClass(VisualElement element, WebRequestProfilerRecord record)
        {
            element.RemoveFromClassList(k_StatusSuccessClass);
            element.RemoveFromClassList(k_StatusWarningClass);
            element.RemoveFromClassList(k_StatusErrorClass);
            element.RemoveFromClassList(k_StatusInFlightClass);
            element.AddToClassList(StatusClassFor(record));
        }

        internal static string StatusClassFor(WebRequestProfilerRecord record)
        {
            switch (record.state)
            {
                case WebRequestProfilerState.InFlight:
                    return k_StatusInFlightClass;
                case WebRequestProfilerState.Failed:
                    return k_StatusErrorClass;
                default:
                    // A request can complete transport-wise and still carry an HTTP error status.
                    if (IsWarningStatus(record.statusCode))
                        return k_StatusWarningClass;
                    return record.statusCode >= 400 ? k_StatusErrorClass : k_StatusSuccessClass;
            }
        }

        // A final 3xx means the redirect was not followed; the 4xx here are ones the caller is expected to handle.
        static bool IsWarningStatus(ushort statusCode)
        {
            switch (statusCode)
            {
                case 401:
                case 407:
                case 408:
                case 429:
                    return true;
                default:
                    return statusCode >= 300 && statusCode < 400;
            }
        }

        void ReloadData()
        {
            // Tracked by id, not row index: a newly ingested frame can add requests above this one, and
            // so can a re-sort.
            var previouslySelected = SelectedRequestId();

            RebuildRows();
            RestoreSelection(previouslySelected);
            UpdateSummary();
        }

        void OnColumnSortingChanged()
        {
            var previouslySelected = SelectedRequestId();

            RebuildRows();
            RestoreSelection(previouslySelected);
        }

        void OnFilterChanged(ChangeEvent<string> evt)
        {
            m_Filter = evt.newValue ?? string.Empty;

            var previouslySelected = SelectedRequestId();
            RebuildRows();
            RestoreSelection(previouslySelected);
            UpdateSummary();
        }

        // Filtered and sorted here rather than only when the user acts, so both outlive ingesting a frame.
        void RebuildRows()
        {
            m_Rows.Clear();
            foreach (var record in m_Log.Records)
            {
                if (MatchesFilter(record))
                    m_Rows.Add(record);
            }

            SortRows();

            m_ListView.RefreshItems();
            m_ExportMenu.SetEnabled(m_Rows.Count > 0);
        }

        bool MatchesFilter(WebRequestProfilerRecord record)
        {
            return Matches(record, m_Filter);
        }

        internal static bool Matches(WebRequestProfilerRecord record, string filter)
        {
            if (string.IsNullOrEmpty(filter))
                return true;

            // Status is skipped while in flight: its code is still 0, so every such row would match "0".
            return Contains(record.url, filter)
                || Contains(record.method, filter)
                || Contains(record.contentType, filter)
                || Contains(WebRequestProfilerFormatting.FormatSource(record), filter)
                || (record.statusCode != 0 && Contains(record.statusCode.ToString(), filter));
        }

        static bool Contains(string value, string filter)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void RestoreSelection(ulong? requestId)
        {
            var index = requestId.HasValue ? IndexOfRequest(requestId.Value) : -1;
            if (index >= 0)
                m_ListView.SetSelectionWithoutNotify(new[] { index });
            else
                m_ListView.ClearSelection();

            UpdateInspector(index);
        }

        ulong? SelectedRequestId()
        {
            var index = m_ListView.selectedIndex;
            return index >= 0 && index < m_Rows.Count ? m_Rows[index].requestId : (ulong?)null;
        }

        int IndexOfRequest(ulong requestId)
        {
            for (var i = 0; i < m_Rows.Count; ++i)
            {
                if (m_Rows[i].requestId == requestId)
                    return i;
            }

            return -1;
        }

        void SortRows()
        {
            m_SortOrder.Clear();
            if (m_ListView.sortedColumns != null)
            {
                foreach (var description in m_ListView.sortedColumns)
                    m_SortOrder.Add(description);
            }

            SortRecords(m_Rows, m_SortOrder);
        }

        // Shift-clicking headers builds a multi-column order, so every description is consulted in turn.
        internal static void SortRecords(List<WebRequestProfilerRecord> records, List<SortColumnDescription> sortOrder)
        {
            // No sorted column means capture order, which the caller already holds.
            if (sortOrder.Count == 0)
                return;

            records.Sort((a, b) => CompareRows(a, b, sortOrder));
        }

        // Ties break on requestId, which is handed out in start order. List.Sort is unstable and the
        // rows are re-sorted on every frame change, so without a total order equal rows would swap
        // places as the user scrubs.
        static int CompareRows(WebRequestProfilerRecord a, WebRequestProfilerRecord b, List<SortColumnDescription> sortOrder)
        {
            foreach (var description in sortOrder)
            {
                var comparison = CompareColumn(description.columnName, a, b);
                if (comparison != 0)
                    return description.direction == SortDirection.Ascending ? comparison : -comparison;
            }

            return a.requestId.CompareTo(b.requestId);
        }

        static int CompareColumn(string columnName, WebRequestProfilerRecord a, WebRequestProfilerRecord b)
        {
            switch (columnName)
            {
                // The capture index, not the row's position: sorting by anything else must not change
                // what this column reports, or it stops meaning call order.
                case k_OrderColumn:
                    return a.captureIndex.CompareTo(b.captureIndex);
                // In-flight rows have no status code yet, so they group together at 0.
                case k_StatusColumn:
                    return a.statusCode.CompareTo(b.statusCode);
                case k_MethodColumn:
                    return CompareText(a.method, b.method);
                case k_NameColumn:
                    return CompareText(a.url, b.url);
                // On the displayed name, not the enum, so the order matches what the column reads.
                case k_SourceColumn:
                    return CompareText(
                        WebRequestProfilerFormatting.FormatSource(a),
                        WebRequestProfilerFormatting.FormatSource(b));
                case k_TypeColumn:
                    return CompareText(a.contentType, b.contentType);
                case k_SizeColumn:
                    return a.bytesDownloaded.CompareTo(b.bytesDownloaded);
                case k_TimeColumn:
                    return a.durationNs.CompareTo(b.durationNs);
                default:
                    return 0;
            }
        }

        static int CompareText(string a, string b)
        {
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        void UpdateSummary()
        {
            var evicted = m_Log.Evicted;
            var completed = evicted.completed;
            var errors = evicted.errors;
            var pending = evicted.pending;
            var bytesDown = evicted.bytesDown;
            var bytesUp = evicted.bytesUp;
            var records = m_Log.Records;
            var durations = new List<ulong>(records.Count);

            // A capture can mix transports that count bytes with ones that do not, so a sum over some
            // of the rows is a floor and FormatTransferTotal marks it as one.
            var measuredDown = evicted.measuredDown;
            var measuredUp = evicted.measuredUp;
            var unmeasuredDown = evicted.unmeasuredDown;
            var unmeasuredUp = evicted.unmeasuredUp;

            foreach (var record in records)
            {
                if (WebRequestProfilerFormatting.HasMeasuredDownload(record))
                {
                    bytesDown += record.bytesDownloaded;
                    measuredDown = true;
                }
                else
                {
                    unmeasuredDown = true;
                }

                if (WebRequestProfilerFormatting.HasMeasuredUpload(record))
                {
                    bytesUp += record.bytesUploaded;
                    measuredUp = true;
                }
                else
                {
                    unmeasuredUp = true;
                }

                switch (record.state)
                {
                    case WebRequestProfilerState.InFlight:
                        pending++;
                        break;
                    case WebRequestProfilerState.Failed:
                        errors++;
                        durations.Add(record.durationNs);
                        break;
                    default:
                        completed++;
                        if (record.statusCode >= 400)
                            errors++;
                        durations.Add(record.durationNs);
                        break;
                }
            }

            // Every total covers the whole capture rather than the filtered rows; the request count is the
            // only one that says how many are visible, so a filter cannot make the totals mean two things.
            var captured = records.Count + evicted.count;
            var requests = m_Rows.Count == captured
                ? WebRequestProfilerFormatting.FormatCount(captured, "Request")
                : $"{m_Rows.Count} of {WebRequestProfilerFormatting.FormatCount(captured, "Request")}";


            var dropped = m_Log.DroppedRequests;
            var coverage = captured > 0
                ? m_Log.DroppedRequestsCoverage
                : WebRequestProfilerDropCoverage.Complete;
            var suffix = DropSuffix(coverage, dropped);
            m_SummaryRequests.text = suffix == null ? requests : $"{requests} · {suffix}";

            var note = evicted.count > 0
                ? $"{evicted.count} of {captured} requests are no longer listed, but are still counted in these totals."
                : string.Empty;
            var lossNote = DropNote(coverage, dropped);
            if (lossNote.Length > 0)
            {
                if (note.Length > 0)
                    note += " ";

                note += lossNote;
            }

            m_SummaryRequests.tooltip = note;
            m_SummaryCompleted.text = $"{completed} Completed";
            // Both directions in one figure, so it is a floor as soon as either of them is.
            var anyUnmeasured = unmeasuredDown || unmeasuredUp;
            m_SummaryTransferred.text = $"{WebRequestProfilerFormatting.FormatTransferTotal(bytesDown + bytesUp, measuredDown || measuredUp, anyUnmeasured)} Transferred";
            m_SummaryTransferred.tooltip = anyUnmeasured ? WebRequestProfilerFormatting.PartialTotalTooltip : string.Empty;
            m_SummaryPending.text = WebRequestProfilerFormatting.FormatCount(pending, "Pending Request");
            // No finished request means no sample, which is not the same as a latency of zero.
            var latency = durations.Count > 0
                ? WebRequestProfilerFormatting.FormatDuration(Percentile(durations, 0.95f))
                : "-";
            m_SummaryLatency.text = $"Latency p95: {latency}";
            m_SummaryLatency.tooltip = evicted.count > 0
                ? $"Over the {durations.Count} finished requests still listed. A further {evicted.count} are no longer held."
                : string.Empty;
            m_SummaryErrors.text = WebRequestProfilerFormatting.FormatCount(errors, "Error");
            m_SummaryBytes.text = $"Total Bytes Down/Up: {WebRequestProfilerFormatting.FormatTransferTotal(bytesDown, measuredDown, unmeasuredDown)} / {WebRequestProfilerFormatting.FormatTransferTotal(bytesUp, measuredUp, unmeasuredUp)}";
            m_SummaryBytes.tooltip = anyUnmeasured ? WebRequestProfilerFormatting.PartialTotalTooltip : string.Empty;
        }

        internal static string DropSuffix(WebRequestProfilerDropCoverage coverage, int dropped)
        {
            switch (coverage)
            {
                case WebRequestProfilerDropCoverage.None:
                    return "drops not recorded";
                case WebRequestProfilerDropCoverage.Partial:
                    return dropped > 0 ? $"at least {dropped} dropped" : "drops partly recorded";
                default:
                    return dropped > 0 ? $"{dropped} dropped" : null;
            }
        }

        internal static string DropNote(WebRequestProfilerDropCoverage coverage, int dropped)
        {
            const string why = "The Web Requests counters are only captured while this module is open.";

            switch (coverage)
            {
                case WebRequestProfilerDropCoverage.None:
                    return "Whether any requests were refused was not recorded in this capture. " + why;
                case WebRequestProfilerDropCoverage.Partial:
                    return "Some frames in this capture were recorded without the drop counter, so more "
                        + $"than these {dropped} may have been refused. " + why;
                default:
                    return dropped > 0
                        ? $"{dropped} more ran but were never recorded: the profiler tracks at most "
                            + $"{k_NativeTrackedRequestCap} requests at once."
                        : string.Empty;
            }
        }

        // Nearest-rank percentile: interpolating between neighbours would imply more precision than a
        // capture of a few dozen requests supports.
        static ulong Percentile(List<ulong> values, float percentile)
        {
            if (values.Count == 0)
                return 0;

            values.Sort();
            var rank = Mathf.CeilToInt(percentile * values.Count);
            var index = Mathf.Clamp(rank - 1, 0, values.Count - 1);
            return values[index];
        }

        // Stopping adds no frame, so nothing else would refresh the selected request.
        void OnRecordingStateChanged(bool _)
        {
            UpdateInspector(m_ListView.selectedIndex);
        }

        void OnSelectionChanged(IEnumerable<object> _)
        {
            var index = m_ListView.selectedIndex;
            UpdateInspector(index);
            JumpToCompletionFrame(index);
        }

        // The frame a request finished in is the one whose counters and markers cover its transfer, and
        // it is the only frame carrying its completion, so selecting the request goes there.
        void JumpToCompletionFrame(int index)
        {
            if (index < 0 || index >= m_Rows.Count)
                return;

            var frame = m_Rows[index].completedFrame;
            if (frame < 0 || frame == ProfilerWindow.selectedFrameIndex)
                return;

            // The log outlives the ring buffer, so a request can still be listed after the frame it
            // completed in has been evicted. Staying put beats jumping to an empty frame.
            if (frame < ProfilerDriver.firstFrameIndex || frame > ProfilerDriver.lastFrameIndex)
                return;

            ProfilerWindow.selectedFrameIndex = frame;
        }

        void UpdateInspector(int index)
        {
            var hasSelection = index >= 0 && index < m_Rows.Count;

            SetDisplayed(m_InspectorEmpty, !hasSelection);
            // The TabView owns each tab's content, so this one toggle covers all of them.
            SetDisplayed(m_Tabs, hasSelection);

            var stopped = hasSelection && m_Log.StoppedMidRequest(m_Rows[index], ProfilerWindow.IsSetToRecord());
            foreach (var box in m_RecordingStoppedBoxes)
                SetDisplayed(box, stopped);

            if (!hasSelection)
                return;

            var record = m_Rows[index];
            m_FieldUrl.text = record.url;
            m_FieldMethod.text = record.method;
            m_FieldStatus.text = WebRequestProfilerFormatting.FormatStatus(record);
            SetStatusClass(m_FieldStatusDot, record);
            m_FieldSource.text = WebRequestProfilerFormatting.FormatSource(record);
            m_FieldType.text = string.IsNullOrEmpty(record.contentType) ? "-" : record.contentType;
            m_FieldTransferred.text = $"{WebRequestProfilerFormatting.FormatDownloadSize(record)} down / {WebRequestProfilerFormatting.FormatUploadSize(record)} up";
            m_FieldTransferred.tooltip = WebRequestProfilerFormatting.HasMeasuredDownload(record)
                && WebRequestProfilerFormatting.HasMeasuredUpload(record)
                ? string.Empty
                : WebRequestProfilerFormatting.NotMeasuredTooltipFor(record);
            m_FieldDuration.text = WebRequestProfilerFormatting.FormatDuration(record.durationNs);

            var stoppedText = stopped ? k_StoppedMidRequestText : null;
            var notCapturedText = WebRequestProfilerFormatting.IsFromHttpClientDiagnostics(record)
                ? WebRequestProfilerFormatting.NotCapturedForHttpClient
                : null;
            PopulateHeaders(m_ResponseHeaders, record, WebRequestProfilerHeaderKind.Response, stoppedText ?? notCapturedText);
            PopulateHeaders(m_RequestHeaders, record, WebRequestProfilerHeaderKind.Request, stoppedText);
            PopulateHeaders(m_RequestWireHeaders, record, WebRequestProfilerHeaderKind.RequestWire,
                stoppedText ?? notCapturedText ?? "Not captured. The headers sent are only recorded on supported platforms, and are "
                + "unavailable if the request failed before anything went out.");

            m_SelectedUrl = record.url;

            var showQuery = ShouldShowQueryParameters(record.url);
            var showPayload = ShouldShowRequestPayload(record.requestBody);
            SetDisplayed(m_QueryParameters, showQuery);
            SetDisplayed(m_RequestPayload, showPayload);
            SetTabVisible(m_PayloadTab, showQuery || showPayload);

            if (showQuery)
                PopulateQueryParameters(record);

            PopulateBody(m_RequestPayloadStatus, m_RequestPayloadText, m_RequestPayloadTree,
                m_RequestPayloadSource, m_RequestPayloadCopy, record, record.requestBody, m_RequestPayloadShowSource,
                stopped);

            PopulateBody(m_ResponseBodyStatus, m_ResponseBodyText, m_ResponseBodyTree,
                m_ResponseBodySource, m_ResponseBodyCopy, record, record.responseBody, m_ResponseBodyShowSource,
                stopped);

            PopulateTiming(record, stopped);
        }

        static TreeView SetUpBodyTree(VisualElement view, string treeName)
        {
            var tree = view.Q<TreeView>(treeName);
            tree.selectionType = SelectionType.None;
            tree.focusable = false;
            tree.makeItem = () =>
            {
                var label = CapturedTextLabel();
                label.AddToClassList("web-request-details-view__body-tree-row");
                return label;
            };
            tree.bindItem = (element, index) =>
                ((Label)element).text = tree.GetItemDataForIndex<WebRequestProfilerJsonNode>(index).label;
            tree.itemExpandedChanged += _ => FitTreeToContent(tree);
            return tree;
        }

        static void FitTreeToContent(TreeView tree)
        {
            var visibleRows = tree.viewController?.itemsSource?.Count ?? 0;
            tree.style.height = visibleRows * tree.fixedItemHeight;
        }

        static Label CapturedTextLabel(string text = null)
        {
            var label = new Label(text);
            label.enableRichText = false;
            return label;
        }

        void SetTabVisible(Tab tab, bool visible)
        {
            if (!visible && m_Tabs.activeTab == tab)
                m_Tabs.activeTab = m_HeadersTab;

            SetDisplayed(tab, visible);
            SetDisplayed(tab.tabHeader, visible);
        }

        static void MoveIntoHeader(Foldout section, VisualElement toolbar)
        {
            section.Q(className: Foldout.inputUssClassName).Add(toolbar);
            toolbar.Query<UnityEngine.UIElements.Button>().ForEach(button => button.clicked += () => section.value = true);
        }

        static void SetDisplayed(VisualElement element, bool displayed)
        {
            element.EnableInClassList(k_HiddenClass, !displayed);
        }

        UnityEngine.UIElements.Button SetUpSourceButton(VisualElement view, string buttonName, Action toggle)
        {
            var button = view.Q<UnityEngine.UIElements.Button>(buttonName);
            button.clicked += () =>
            {
                toggle();
                UpdateInspector(m_ListView.selectedIndex);
            };
            return button;
        }

        internal static bool ShouldShowQueryParameters(string url) => WebRequestProfilerUrl.ParseQueryParameters(url).Count > 0;

        internal static bool ShouldShowRequestPayload(in WebRequestProfilerBody body) =>
            !(body.captured && body.totalLength == 0);

        internal static bool AcceptIncompleteTree(bool incomplete, bool isTruncated) =>
            !incomplete || isTruncated;

        internal static bool ShouldShowPayloadTab(string url, in WebRequestProfilerBody requestBody) =>
            ShouldShowQueryParameters(url) || ShouldShowRequestPayload(requestBody);

        // Copies what the box shows, so a truncated body copies the part that exists.
        static UnityEngine.UIElements.Button SetUpCopyButton(VisualElement view, string buttonName, Func<string> textToCopy)
        {
            // Qualified: UnityEditorInternal has a Button too, and this file uses both namespaces.
            var button = view.Q<UnityEngine.UIElements.Button>(buttonName);
            var label = button.text;
            IVisualElementScheduledItem revert = null;
            button.clicked += () =>
            {
                var text = textToCopy();
                if (string.IsNullOrEmpty(text))
                    return;

                EditorGUIUtility.systemCopyBuffer = text;
                button.text = "Copied";
                button.AddToClassList(k_CopiedClass);
                revert?.Pause();
                revert = button.schedule.Execute(() =>
                {
                    button.text = label;
                    button.RemoveFromClassList(k_CopiedClass);
                }).StartingIn(k_CopiedFeedbackMs);
            };
            return button;
        }


        void PopulateQueryParameters(WebRequestProfilerRecord record)
        {
            var raw = WebRequestProfilerUrl.RawQueryString(record.url);
            m_QueryParametersCopy.SetEnabled(raw.Length > 0);
            m_QueryParametersSource.text = m_QueryParametersShowSource ? "View Parsed" : "View Source";
            m_QueryParametersText.SetValueWithoutNotify(raw);
            SetDisplayed(m_QueryParametersText, m_QueryParametersShowSource);
            SetDisplayed(m_QueryParameterRows, !m_QueryParametersShowSource);

            if (m_QueryParametersShowSource)
                return;

            PopulateQueryParameterRows(m_QueryParameterRows, record);
        }

        internal static void PopulateQueryParameterRows(VisualElement rows, WebRequestProfilerRecord record)
        {
            rows.Clear();

            foreach (var parameter in WebRequestProfilerUrl.ParseQueryParameters(record.url))
            {
                var field = new VisualElement();
                field.AddToClassList("web-request-details-view__field");

                var nameLabel = CapturedTextLabel(parameter.Key);
                nameLabel.AddToClassList("web-request-details-view__field-label");

                var valueLabel = CapturedTextLabel(parameter.Value);
                valueLabel.AddToClassList("web-request-details-view__field-value");
                valueLabel.selection.isSelectable = true;

                field.Add(nameLabel);
                field.Add(valueLabel);
                rows.Add(field);
            }
        }

        readonly struct BodyViewKey : IEquatable<BodyViewKey>
        {
            readonly ulong m_RequestId;
            readonly WebRequestProfilerState m_State;
            readonly WebRequestProfilerBodyCapture m_BodyCapture;
            readonly string m_Text;
            readonly string m_ContentType;
            readonly ulong m_TotalLength;
            readonly uint m_CapturedLength;
            readonly WebRequestProfilerBodyFlags m_Flags;
            readonly bool m_Captured;
            readonly bool m_ShowSource;
            readonly bool m_StoppedMidRequest;

            public BodyViewKey(WebRequestProfilerRecord record, in WebRequestProfilerBody body, bool showSource,
                bool stoppedMidRequest)
            {
                m_RequestId = record.requestId;
                m_State = record.state;
                m_BodyCapture = record.bodyCapture;
                m_Text = body.text;
                m_ContentType = body.contentType;
                m_TotalLength = body.totalLength;
                m_CapturedLength = body.capturedLength;
                m_Flags = body.flags;
                m_Captured = body.captured;
                m_ShowSource = showSource;
                m_StoppedMidRequest = stoppedMidRequest;
            }

            public bool Equals(BodyViewKey other) =>
                m_RequestId == other.m_RequestId && m_State == other.m_State
                && m_BodyCapture == other.m_BodyCapture && ReferenceEquals(m_Text, other.m_Text)
                && m_ContentType == other.m_ContentType && m_TotalLength == other.m_TotalLength
                && m_CapturedLength == other.m_CapturedLength && m_Flags == other.m_Flags
                && m_Captured == other.m_Captured && m_ShowSource == other.m_ShowSource
                && m_StoppedMidRequest == other.m_StoppedMidRequest;

            public override bool Equals(object obj) => obj is BodyViewKey other && Equals(other);
            public override int GetHashCode() => (int)m_RequestId;
        }

        internal enum BodyState
        {
            Text,
            Binary,
            Empty,
            InFlight,
            StoppedMidRequest,
            TransportCannotReport,
            NotCapturedForHttpClient,
            NothingSent,
            CaptureOff,
        }

        internal static BodyState ClassifyBody(WebRequestProfilerRecord record, in WebRequestProfilerBody body,
            bool stoppedMidRequest = false)
        {
            if (!body.captured)
            {
                if (WebRequestProfilerFormatting.IsFromHttpClientDiagnostics(record))
                    return BodyState.NotCapturedForHttpClient;

                var known = (record.bodyCapture & WebRequestProfilerBodyCapture.TransportKnown) != 0;
                var supported = (record.bodyCapture & WebRequestProfilerBodyCapture.Supported) != 0;

                if (known && !supported)
                    return BodyState.TransportCannotReport;
                if (record.state == WebRequestProfilerState.InFlight)
                    return stoppedMidRequest ? BodyState.StoppedMidRequest : BodyState.InFlight;
                return known ? BodyState.CaptureOff : BodyState.NothingSent;
            }

            if (body.IsBinary)
                return BodyState.Binary;

            return body.totalLength == 0 ? BodyState.Empty : BodyState.Text;
        }

        internal static string BodyStatusText(BodyState state, in WebRequestProfilerBody body)
        {
            switch (state)
            {
                case BodyState.TransportCannotReport:
                    return "Not captured: the transport that ran this request cannot report bodies.";
                case BodyState.NotCapturedForHttpClient:
                    return WebRequestProfilerFormatting.NotCapturedForHttpClient;
                case BodyState.InFlight:
                    return "Bodies are recorded when a request finishes.";
                case BodyState.StoppedMidRequest:
                    return k_StoppedMidRequestText;
                case BodyState.NothingSent:
                    return "Not captured: nothing was sent for this request, so there is no body to record.";
                case BodyState.CaptureOff:
                    return "Not captured: this capture was recorded with body capture turned off.";
                case BodyState.Binary:
                    return $"Not captured: binary content ({WebRequestProfilerFormatting.FormatBytes(body.totalLength)}). Only text bodies are shown.";
                case BodyState.Empty:
                    return "The body is empty.";
                default:
                    return string.Empty;
            }
        }

        internal static bool CanCopyBody(BodyState state, string text) =>
            state == BodyState.Text && !string.IsNullOrEmpty(text);

        static void SetStatus(Label status, string text)
        {
            status.text = text;
            SetDisplayed(status, !string.IsNullOrEmpty(text));
        }

        // The status line says why there is no body, or what is off about the one shown. The body
        // fields only ever hold a body.
        static void PopulateBody(Label status, TextField text, TreeView tree,
            UnityEngine.UIElements.Button source, UnityEngine.UIElements.Button copy,
            WebRequestProfilerRecord record, in WebRequestProfilerBody body, bool showSource, bool stoppedMidRequest)
        {
            var key = new BodyViewKey(record, body, showSource, stoppedMidRequest);
            if (tree.userData is BodyViewKey shown && shown.Equals(key))
                return;

            tree.userData = key;

            if (source != null)
                SetDisplayed(source, false);

            SetDisplayed(tree, false);
            tree.SetRootItems(new List<TreeViewItemData<WebRequestProfilerJsonNode>>());
            tree.Rebuild();

            var state = ClassifyBody(record, body, stoppedMidRequest);
            copy.SetEnabled(CanCopyBody(state, body.text));
            if (state != BodyState.Text)
            {
                SetStatus(status, BodyStatusText(state, body));
                SetDisplayed(text, false);
                text.SetValueWithoutNotify(string.Empty);
                return;
            }

            // Set even when the tree is what gets shown: Copy reads this field, and it is what View
            // Source swaps to without having to re-decode anything.
            text.SetValueWithoutNotify(body.text);

            // Both figures are bytes, which is what the cap counts; the decoded string's length would
            // be UTF-16 code units.
            var note = body.IsTruncated
                ? $"Showing the first {WebRequestProfilerFormatting.FormatBytes(body.capturedLength)} of {WebRequestProfilerFormatting.FormatBytes(body.totalLength)}."
                : string.Empty;

            var claimsJson = WebRequestProfilerJsonTree.IsJsonContentType(body.contentType);

            List<TreeViewItemData<WebRequestProfilerJsonNode>> roots = null;
            var incomplete = false;
            var parsed = claimsJson
                && WebRequestProfilerJsonTree.TryBuild(body.text, out roots, out incomplete)
                && AcceptIncompleteTree(incomplete, body.IsTruncated);

            if (parsed && source != null)
            {
                SetDisplayed(source, true);
                source.text = showSource ? "View Parsed" : "View Source";
            }

            if (parsed && !showSource)
            {
                if (incomplete)
                {
                    note = body.IsTruncated
                        ? note + " The structure is incomplete."
                        : "The body ended mid-structure, so this tree is incomplete.";
                }

                SetStatus(status, note);
                SetDisplayed(text, false);
                tree.SetRootItems(roots);
                tree.Rebuild();
                tree.ExpandAll();
                FitTreeToContent(tree);
                SetDisplayed(tree, true);
                return;
            }

            if (claimsJson && !parsed)
            {
                note = string.IsNullOrEmpty(note)
                    ? "The body is not valid JSON. Showing the raw body."
                    : note + " The body is not valid JSON. Showing the raw body.";
            }

            SetStatus(status, note);
            SetDisplayed(text, true);
        }

        internal static void PopulateHeaders(Foldout foldout, WebRequestProfilerRecord record,
            WebRequestProfilerHeaderKind kind, string emptyText = null)
        {
            foldout.Clear();

            var count = 0;
            var truncated = false;
            if (record.headers != null)
            {
                foreach (var header in record.headers)
                {
                    if (header.kind != kind)
                        continue;

                    truncated |= header.truncated;

                    var field = new VisualElement();
                    field.AddToClassList("web-request-details-view__field");

                    var name = CapturedTextLabel(header.name);
                    name.AddToClassList("web-request-details-view__field-label");

                    var value = CapturedTextLabel(header.value);
                    value.AddToClassList("web-request-details-view__field-value");
                    value.selection.isSelectable = true;

                    field.Add(name);

                    if (header.isCredential)
                    {
                        var warning = new Image();
                        warning.AddToClassList(k_CredentialIconClass);
                        warning.image = EditorGUIUtility.LoadIcon("console.warnicon.sml");
                        field.Add(warning);

                        // On the row, not the 12px icon: hovering anywhere on it reaches the warning.
                        field.tooltip = k_CredentialTooltip;
                    }

                    field.Add(value);
                    foldout.Add(field);
                    ++count;
                }
            }

            if (count == 0)
            {
                // Headers are recorded when the request finishes, so an in-flight row genuinely has
                // none yet - say so rather than showing an empty section that looks broken. A record
                // that has any header set has been reported on, so an empty section of one kind means
                // the request carried none of that kind: the usual case is a request with response
                // headers and no custom request headers, which must not read as still waiting.
                var reported = record.headers != null || record.state != WebRequestProfilerState.InFlight;
                var text = emptyText ?? (reported ? "None captured." : "None captured yet.");
                var empty = new Label(text);
                empty.AddToClassList("web-request-details-view__inspector-empty");
                foldout.Add(empty);
            }

            if (truncated)
            {
                var note = new Label("Capture stopped after " + count
                    + " headers for this request; any beyond that were not recorded.");
                note.AddToClassList(k_TruncationNoteClass);
                foldout.Add(note);
            }
        }

        // The transport reports cumulative marks; what matters is how long each phase took, so show the
        // gaps between them. A mark of zero means the phase never happened - no TLS, or a reused
        // connection - which reads as "skipped" rather than as having taken no time.
        void PopulateTiming(WebRequestProfilerRecord record, bool stoppedMidRequest)
        {
            m_TimingPhases.Clear();

            if (!record.hasTimings)
            {
                SetDisplayed(m_TimingEmpty, true);
                if (WebRequestProfilerFormatting.IsFromHttpClientDiagnostics(record))
                    m_TimingEmpty.text = WebRequestProfilerFormatting.NotCapturedForHttpClient;
                else if (stoppedMidRequest)
                    m_TimingEmpty.text = "Not measured: capture stopped before the request finished.";
                else if (record.state == WebRequestProfilerState.InFlight)
                    m_TimingEmpty.text = "Timings are measured when the request finishes.";
                else
                    m_TimingEmpty.text = "This request's transport does not measure per-phase timings.";
                return;
            }

            SetDisplayed(m_TimingEmpty, false);

            var timings = record.timings;

            // Cumulative marks, in the order the phases occur. Names and per-phase colours follow the
            // Editor design system's palette, so the modifier is part of the contract with the two
            // themed stylesheets rather than a detail of this loop.
            //
            // Section is the design's grouping, and null repeats the section above rather than starting a
            // new one, so the headers fall out of this table instead of being tracked separately. The
            // design collapses DNS Lookup, Initial Connection and SSL into a single "Connection" row;
            // that variant was considered and rejected, because the rule is to expose every timing
            // detail curl gives us and the palette assigns those three their own colours. Its grouping is
            // kept, which is what "and Connection" in the first section name is doing.
            var phases = new (string Section, string Label, string Modifier, ulong Mark)[]
            {
                ("Resource Scheduling and Connection", "Queueing", "queueing", timings.queuedUsec),
                (null, "DNS Lookup", "dns-lookup", timings.nameLookupUsec),
                (null, "Initial Connection", "initial-connection", timings.connectUsec),
                (null, "TLS", "tls", timings.tlsHandshakeUsec),
                ("Request/Response", "Request sent", "request-sent", timings.preTransferUsec),
                (null, "Waiting for server response", "waiting", timings.startTransferUsec),
                (null, "Content Download", "content-download", timings.totalUsec),
            };

            var total = timings.totalUsec;

            var marks = new ulong[phases.Length];
            for (var i = 0; i < phases.Length; ++i)
                marks[i] = phases[i].Mark;

            var spans = ComputePhaseSpans(marks, timings.availableMarks);

            // Each section is its own panel, so rows are added to the panel rather than to the list.
            VisualElement panel = null;
            for (var i = 0; i < phases.Length; ++i)
            {
                var (section, label, modifier, _) = phases[i];
                var span = spans[i];

                if (section != null)
                {
                    panel = MakeSectionPanel(section);
                    m_TimingPhases.Add(panel);
                }

                panel.Add(span.skipped
                    ? MakePhaseRow(label, modifier, "Skipped", 0f, 0f, false)
                    : MakePhaseRow(label, modifier, FormatPhaseDuration(span.elapsedUsec),
                        span.start, span.width, true));
            }

            // Its own band below the panels rather than a row inside the last one, which is what the
            // design does and what stops it reading as another phase of Content Download.
            var totalRow = new VisualElement();
            totalRow.AddToClassList("web-request-details-view__phase-total");

            var totalLabel = new Label("Total Time");
            totalLabel.AddToClassList("web-request-details-view__phase-total-label");

            var totalValue = new Label(FormatPhaseDuration(total));
            totalValue.AddToClassList("web-request-details-view__phase-total-value");

            totalRow.Add(totalLabel);
            totalRow.Add(totalValue);
            m_TimingPhases.Add(totalRow);
        }

        // A panel per section, with its own header row carrying the section name and the "Duration"
        // column title. Rows are added to the returned element rather than to the list, so the panel's
        // background groups them the way the design does.
        static VisualElement MakeSectionPanel(string title)
        {
            var panel = new VisualElement();
            panel.AddToClassList("web-request-details-view__phase-section");

            var header = new VisualElement();
            header.AddToClassList("web-request-details-view__phase-section-header");

            var name = new Label(title);
            name.AddToClassList("web-request-details-view__phase-section-title");

            // Sits over the value column, which is what makes it a column heading rather than a caption.
            var duration = new Label("Duration");
            duration.AddToClassList("web-request-details-view__phase-section-duration");

            header.Add(name);
            header.Add(duration);
            panel.Add(header);
            return panel;
        }

        // Milliseconds to two decimals, which is what the Timing tab's design shows and what makes the
        // phases of one request comparable at a glance - a column mixing us and ms has to be read twice.
        // Deliberately not WebRequestProfilerFormatting.FormatDuration: that switches units so a
        // sub-millisecond request does not read as zero, and it is shared with the list's Duration column.
        static string FormatPhaseDuration(ulong microseconds)
        {
            return $"{microseconds / 1000f:0.00} ms";
        }

        // Where one phase bar sits on the track, as fractions of the request's total duration.
        internal struct PhaseSpan
        {
            public ulong elapsedUsec;
            public ulong startUsec;
            public float start;
            public float width;
            public bool skipped;
            // The transport could not read this mark at all, which the view says differently from
            // skipped: one is a phase that did not happen, the other a phase nobody measured.
            public bool unavailable;
        }

        // Split out of PopulateTiming so it can be tested: building the view needs a live panel, and the
        // arithmetic - not the colour - is the half of this that has gone wrong in practice. The bars
        // shipped left-aligned once, every phase starting at zero, which is a correct set of widths and
        // a useless picture.
        //
        // marks are cumulative microseconds from the start of the request, in phase order, with zero
        // meaning the phase never happened. availableMarks carries one bit per mark, in the same
        // order, saying whether the transport could read it - without which a zero cannot be told
        // apart from an unmeasured phase.
        internal static PhaseSpan[] ComputePhaseSpans(ulong[] marks, ulong availableMarks)
        {
            var spans = new PhaseSpan[marks.Length];

            // The last mark is the request total, and it is what every fraction is against. Taking it
            // from the array rather than the largest mark keeps a non-monotonic report from rescaling
            // the whole column.
            var total = marks.Length > 0 ? marks[marks.Length - 1] : 0ul;

            ulong previous = 0;
            for (var i = 0; i < marks.Length; ++i)
            {
                if ((availableMarks & (1ul << i)) == 0)
                {
                    // Unreadable on this transport, so it says nothing about the request either way and
                    // must not move the baseline - the phase after it still starts where the last
                    // measured one ended.
                    spans[i].unavailable = true;
                    continue;
                }

                if (marks[i] == 0)
                {
                    // Never happened, so it has no position either - a zero-width bar parked at the
                    // previous mark would read as an instant phase rather than an absent one.
                    spans[i].skipped = true;
                    continue;
                }

                // The marks should be monotonic, but a transport reporting them out of order must not
                // produce a negative duration.
                var elapsed = marks[i] > previous ? marks[i] - previous : 0ul;

                spans[i].elapsedUsec = elapsed;
                spans[i].startUsec = previous;
                // Starts where the last phase that actually happened ended, which is what makes the
                // column read left to right as elapsed time.
                spans[i].start = total > 0 ? (float)previous / total : 0f;
                spans[i].width = total > 0 ? (float)elapsed / total : 0f;

                // Only ever forward. Rejecting a regressed mark is not enough on its own: moving the
                // baseline back to it would hand the *next* phase the regression as extra duration and
                // start it before a phase that has already finished.
                if (marks[i] > previous)
                    previous = marks[i];
            }

            return spans;
        }

        // The track's own width is not known until layout, so this is the fraction of it a hairline may
        // need. Reserving it keeps a bar that starts near the end from being clipped away entirely by
        // the track's overflow, at the cost of placing the very last sliver slightly early - which is a
        // better trade than drawing nothing.
        const float k_MaxPhaseStart = 0.98f;

        // start and fraction are both of the request's total duration, so the bars lay out as a
        // waterfall: each one begins where the phase before it ended. Width alone would left-align every
        // phase and lose the only thing the view is for - when each one happened.
        static VisualElement MakePhaseRow(string label, string modifier, string value, float start, float fraction,
            bool hasBar)
        {
            var root = new VisualElement();
            root.AddToClassList("web-request-details-view__phase");

            var name = new Label(label);
            name.AddToClassList("web-request-details-view__phase-label");

            var bar = new VisualElement();
            bar.AddToClassList("web-request-details-view__phase-bar");

            // No fill element at all rather than a zero-width one: a skipped phase and the Total row have
            // no bar, and a minimum width applied to an empty fill would draw them a stub that says the
            // phase happened.
            if (hasBar)
            {
                var fill = new VisualElement();
                fill.AddToClassList("web-request-details-view__phase-fill");
                if (modifier != null)
                    fill.AddToClassList($"web-request-details-view__phase-fill--{modifier}");

                var left = Mathf.Clamp(start, 0f, k_MaxPhaseStart);
                // Clamped against what is left of the track rather than against 1, so a phase running to
                // the end stops at the right edge instead of being cut off by the track's overflow.
                var width = Mathf.Clamp(fraction, 0f, 1f - left);
                fill.style.left = Length.Percent(left * 100f);
                fill.style.width = Length.Percent(width * 100f);
                bar.Add(fill);
            }

            var amount = new Label(value);
            amount.AddToClassList("web-request-details-view__phase-value");

            root.Add(name);
            root.Add(bar);
            root.Add(amount);
            return root;
        }
    }
}
