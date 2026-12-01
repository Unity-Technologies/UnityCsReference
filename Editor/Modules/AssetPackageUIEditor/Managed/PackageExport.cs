// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.PackageManager.UI.Internal;
using UnityEngine;
using UnityEngine.Analytics;
using UnityEngine.Scripting;
using UnityEditor.AssetPackage;
using TreeViewState = UnityEditor.IMGUI.Controls.TreeViewState<int>;

namespace UnityEditor
{
    internal class PackageExport : EditorWindow
    {
        internal sealed class DependencyContainer
        {
            private readonly Dictionary<Type, object> m_RegisteredDependencies = new();

            public DependencyContainer()
            {
                Reset();
            }

            public void Reset()
            {
                Register(new UtilityAdapter(), typeof(IUtilityAdapter));
                Register(new UnityConnectAdapter(), typeof(IUnityConnectAdapter));
                Register(new AssetDatabaseAdapter(), typeof(IAssetDatabaseAdapter));
                Register(new EditorUtilityAdapter(), typeof(IEditorUtilityAdapter));
                Register(new EditorWindowAdapter(), typeof(IEditorWindowAdapter));
                Register(new PackageManagerAdapter(), typeof(IPackageManagerAdapter));
                Register(new SelectionAdapter(), typeof(ISelectionAdapter));
            }

            public T Register<T>(T service, Type type) where T : class
            {
                if (service == null)
                    return null;
                m_RegisteredDependencies[type] = service;
                return service;
            }

            public T Resolve<T>() where T : class
            {
                return m_RegisteredDependencies.TryGetValue(typeof(T), out var result) ? result as T : null;
            }
        }


        [SerializeField] private ExportPackageItem[] m_ExportPackageItems;
        [SerializeField] private bool m_IncludeDependencies = true;
        [SerializeField] private bool m_IncludeScripts = true;
        [SerializeField] private TreeViewState m_TreeViewState;
        [SerializeField] private string[] m_ProjectBrowserSelection;
        [SerializeField] internal int m_SelectedOrgIndex = -1;
        [SerializeField] private OrganizationInfo[] m_OrganizationInfos = Array.Empty<OrganizationInfo>();
        [NonSerialized] private PackageExportTreeView m_Tree;
        [NonSerialized] private bool m_DidScheduleUpdate = false;
        [SerializeField] private bool m_OrganizationInfosParsed;
        [NonSerialized] private bool m_IsParsingOrganizationInfos;

        [NonSerialized] private readonly IUtilityAdapter m_UtilityAdapter;
        [NonSerialized] private readonly IEditorUtilityAdapter m_EditorUtilityAdapter;
        [NonSerialized] private readonly IPackageManagerAdapter m_PackageManagerAdapter;
        [NonSerialized] private readonly IUnityConnectAdapter m_UnityConnectAdapter;
        [NonSerialized] private readonly ISelectionAdapter m_SelectionAdapter;

        [NoAutoStaticsCleanup]
        public static readonly DependencyContainer dependencyContainer = new();

        public ExportPackageItem[] items => m_ExportPackageItems;

        public bool isOrgSelected => m_SelectedOrgIndex > -1;

        // The internal modifier is used (instead of private) to give our test project access to these properties/methods
        internal bool isParsingOrganizationInfos => m_IsParsingOrganizationInfos;
        internal string[] projectBrowserSelection => m_ProjectBrowserSelection;
        private bool isTrustDisabled => m_PackageManagerAdapter.IsTrustDisabled;
        private bool isSigningSkipped => isTrustDisabled || (!m_IsParsingOrganizationInfos && m_OrganizationInfos.Length == 0);

        internal static class Styles
        {
            public static readonly GUIStyle title = "LargeBoldLabel";
            public static readonly GUIStyle bottomBarBg = "ProjectBrowserBottomBarBg";
            public static readonly GUIStyle topBarBg = "OT TopBar";
            public static readonly GUIStyle loadingTextStyle = "CenteredLabel";
            public static readonly GUIContent authoringOrg = L10n.TextContent("Authoring organization:", "The organization that will be used to sign the exported package.", null, null);
            public static readonly GUIContent allText = L10n.TextContent("All", null, null, null);
            public static readonly GUIContent noneText = L10n.TextContent("None", null, null, null);
            public static readonly GUIContent includeDependenciesText = L10n.TextContent("Include dependencies", "Include all dependencies required for the selected items in the export list.", null, null);
            public static readonly GUIContent includeScriptsText = L10n.TextContent("Include all scripts", "Include all project scripts in the export list to avoid potential compilation errors.", null, null);
            public static readonly GUIContent header = L10n.TextContent("Items to Export", null, null, null);
            public static readonly string loadingOrganizations = L10n.Tr("Loading organizations...", null);
            public static readonly string unsignedNoOrganizationInfo = L10n.Tr("This package won't be signed because no organizations were loaded.", null);
            public static readonly string unsignedClosedNetworkInfo = L10n.Tr("This package won't be signed because Closed network environment is enabled in Project Settings.", null);
        }

        public PackageExport()
        {
            // Initial pos and minsize
            #pragma warning disable UAL0015 // rebuilt/resubscribed wholesale on the next reload via this object's own lifecycle; a stale value in the interim is never observed
            position = new Rect(100, 100, 400, 300);
            #pragma warning restore UAL0015
            minSize = new Vector2(350, 350);

            m_UtilityAdapter = dependencyContainer.Resolve<IUtilityAdapter>();
            m_EditorUtilityAdapter = dependencyContainer.Resolve<IEditorUtilityAdapter>();
            m_PackageManagerAdapter = dependencyContainer.Resolve<IPackageManagerAdapter>();
            m_UnityConnectAdapter = dependencyContainer.Resolve<IUnityConnectAdapter>();
            m_SelectionAdapter = dependencyContainer.Resolve<ISelectionAdapter>();
        }

        // The internal modifier is used (instead of private) to give our test project access to these properties/methods
        internal void ClearOrganizationInfos()
        {
            m_OrganizationInfos = Array.Empty<OrganizationInfo>();
            m_SelectedOrgIndex = -1;
            m_OrganizationInfosParsed = false;
            m_IsParsingOrganizationInfos = false;
        }

        // The internal modifier is used (instead of private) to give our test project access to these properties/methods
        internal void SetOrganizationInfos(OrganizationInfo[] organizationInfos)
        {
            m_OrganizationInfos = organizationInfos;
            m_SelectedOrgIndex = m_OrganizationInfos.Length == 1 ? 0 : -1;
            m_OrganizationInfosParsed = true;
        }

        // Called from menu
        [RequiredByNativeCode]
        static internal void ShowExportPackage()
        {
            var packageExportWindow = dependencyContainer.Resolve<IEditorWindowAdapter>().GetPackageExportWindow();
            packageExportWindow.ClearOrganizationInfos();
            packageExportWindow.GetCurrentProjectBrowserSelection();
            packageExportWindow.InvalidateAssetList();
            packageExportWindow.ParseOrganizationInfosIfNeeded();
        }

        internal static IEnumerable<ExportPackageItem> GetAssetItemsForExport(ICollection<string> guids, bool includeDependencies, bool includeScripts)
        {
            var assetDatabaseAdapter = dependencyContainer.Resolve<IAssetDatabaseAdapter>();
            var utilityAdapter = dependencyContainer.Resolve<IUtilityAdapter>();

            // if nothing is selected, export all
            if (0 == guids.Count)
            {
                string[] temp = Array.Empty<string>(); // <--- I dont get this API
                guids = new HashSet<string>(assetDatabaseAdapter.CollectAllChildren(AssetDatabase.assetFolderGUID, temp));
            }

#pragma warning disable UAC2001 // Avoid Linq
            var guidsArray = includeScripts ? guids.Union(UnityEditorInternal.InternalEditorUtility.GetAllScriptGUIDs()).ToArray() : guids.ToArray();
#pragma warning restore UAC2001
            var assets = utilityAdapter.BuildExportPackageItemsListWithPackageManagerWarning(guidsArray, includeDependencies, true);

            // If the user exports the root Assets folder, we need to remove it from the list
            // explicitly, as it doesn't make sense
#pragma warning disable UAC2001 // Avoid Linq
            assets = assets.Where(val => val.assetPath != "Assets").ToArray();
#pragma warning restore UAC2001

            return assets;
        }

        void GetCurrentProjectBrowserSelection()
        {
            m_ProjectBrowserSelection = m_SelectionAdapter.assetGUIDsDeepSelection;
        }

        void InvalidateAssetList()
        {
            m_ExportPackageItems = null;
        }

        bool HasValidAssetList()
        {
            return m_ExportPackageItems != null;
        }

        bool HasEmptyAssetList()
        {
            return m_ExportPackageItems != null && m_ExportPackageItems.Length == 0;
        }

        public void OnDestroy()
        {
            UnscheduleBuildAssetList();
        }

        // The internal modifier is used (instead of private) to give our test project access to these properties/methods
        internal void ParseOrganizationInfosIfNeeded()
        {
            if (m_OrganizationInfosParsed || m_IsParsingOrganizationInfos || isTrustDisabled || !m_UnityConnectAdapter.isUserLoggedIn)
                return;

            m_IsParsingOrganizationInfos = true;
            m_UnityConnectAdapter.ParseOrganizationInfos(organizationInfos =>
            {
                // This is to prevent error when user close the export window before organizations are parsed
                if (!this)
                    return;
                m_IsParsingOrganizationInfos = false;
                SetOrganizationInfos(organizationInfos);
                Repaint();
            });
        }

        // This is needed to animate the spinner while organizations load
        public void OnInspectorUpdate()
        {
            if (m_IsParsingOrganizationInfos)
                Repaint();
        }

        public void OnGUI()
        {
            ParseOrganizationInfosIfNeeded();

            if (!HasValidAssetList())
            {
                ScheduleBuildAssetList();
            }
            else if (HasEmptyAssetList())
            {
                RenderEmptyAssetList();
                return;
            }

            RenderUnsignedInfoBox();

            using (new EditorGUI.DisabledScope(!HasValidAssetList()))
            {
                RenderTopArea();
                RenderTopButtonsArea();
            }

            RenderTreeViewArea(!HasValidAssetList());

            using (new EditorGUI.DisabledScope(!HasValidAssetList()))
            {
                RenderBottomArea();
            }
        }

        private void RenderEmptyAssetList()
        {
            GUILayout.Space(20f);
            GUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("Nothing to export!", EditorStyles.boldLabel);
            GUILayout.Label("No assets to export were found in your project.", "WordWrappedLabel");
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("OK"))
            {
                Close();
                GUIUtility.ExitGUI();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void RenderUnsignedInfoBox()
        {
            string message;
            if (isTrustDisabled)
                message = Styles.unsignedClosedNetworkInfo;
            else if (!m_IsParsingOrganizationInfos && m_OrganizationInfos.Length == 0)
                message = Styles.unsignedNoOrganizationInfo;
            else
                return;

            GUILayout.BeginHorizontal();
            GUILayout.Space(5f);
            EditorGUILayout.HelpBox(message, MessageType.Info);
            GUILayout.Space(5f);
            GUILayout.EndHorizontal();
        }

        private void RenderTopArea()
        {
            var totalTopHeight = 53f;
            var topRect = GUILayoutUtility.GetRect(position.width, totalTopHeight);

            // Background
            GUI.Label(topRect, GUIContent.none, Styles.topBarBg);

            // Header
            var headerRect = new Rect(topRect.x + 5f, topRect.y + 5f, topRect.width, 20f);
            GUI.Label(headerRect, Styles.header, Styles.title);

            RenderOrganizationDropdown(topRect, headerRect);
        }

        private void RenderOrganizationDropdown(Rect topRect, Rect headerRect)
        {
            using var disabledScope = new EditorGUI.DisabledScope(isTrustDisabled || m_IsParsingOrganizationInfos || m_OrganizationInfos.Length == 0);

            // Dropdown label
            var labelSize = EditorStyles.label.CalcSize(Styles.authoringOrg);
            var yPosition = headerRect.yMax + 4f;
            var labelRect = new Rect(
                headerRect.x,
                yPosition,
                labelSize.x,
                EditorGUIUtility.singleLineHeight
            );
            GUI.Label(labelRect, Styles.authoringOrg);

            // Make dropdown fill remaining width
            var dropdownX = labelRect.xMax + 5f;
            var dropdownWidth = Mathf.Max(
                0f,
                topRect.x + topRect.width - 5f - dropdownX
            );

            GUIContent displayContent;
            if (m_IsParsingOrganizationInfos && !isTrustDisabled)
                displayContent = new GUIContent(Styles.loadingOrganizations, UnityEditorInternal.InternalEditorUtility.animatedProgressImage.image);
            else if (isOrgSelected && !isTrustDisabled)
                displayContent = new GUIContent(m_OrganizationInfos[m_SelectedOrgIndex].name);
            else
                displayContent = new GUIContent(L10n.Tr("Choose organization", null));

            var dropdownRect = new Rect(
                dropdownX,
                yPosition,
                dropdownWidth,
                EditorGUIUtility.singleLineHeight
            );

            var popupStyle = new GUIStyle(EditorStyles.popup)
            {
                clipping = TextClipping.Ellipsis,
                fixedHeight = EditorGUIUtility.singleLineHeight
            };

            if (EditorGUI.DropdownButton(dropdownRect, displayContent, FocusType.Passive, popupStyle))
            {
                var menu = new GenericMenu();
                for (int i = 0; i < m_OrganizationInfos.Length; i++)
                {
                    var capturedIndex = i; // avoid modified closure
                    menu.AddItem(
                        new GUIContent(m_OrganizationInfos[capturedIndex].name),
                        m_SelectedOrgIndex == capturedIndex,
                        () =>
                        {
                            m_SelectedOrgIndex = capturedIndex;
                            SendAnalyticsEvent("selectOrganization");
                        }
                    );
                }

                menu.DropDown(dropdownRect);
            }
        }

        private void RenderTopButtonsArea()
        {
            // Background
            GUILayout.BeginVertical();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);

            GUI.enabled = m_Tree != null ? !m_Tree.isAllItemsEnabled : true;
            if (GUILayout.Button(Styles.allText, GUILayout.Width(50)))
            {
                m_Tree.SetAllEnabled(PackageExportTreeView.EnabledState.All);
                SendAnalyticsEvent("selectAll");
            }
            GUI.enabled = true;

            GUI.enabled = m_Tree != null ? m_Tree.isAnyItemEnabled : true;
            if (GUILayout.Button(Styles.noneText, GUILayout.Width(50)))
            {
                m_Tree.SetAllEnabled(PackageExportTreeView.EnabledState.None);
                SendAnalyticsEvent("selectNone");
            }
            GUI.enabled = true;

            GUILayout.Space(10);
            GUILayout.EndHorizontal();
            GUILayout.Space(5);
            GUILayout.EndVertical();
        }

        private void RenderBottomArea()
        {
            // Background
            GUILayout.BeginVertical(Styles.bottomBarBg);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);

            EditorGUI.BeginChangeCheck();
            var includeDependenciesNewValue = GUILayout.Toggle(m_IncludeDependencies, Styles.includeDependenciesText);
            if (m_IncludeDependencies != includeDependenciesNewValue)
            {
                m_IncludeDependencies = includeDependenciesNewValue;
                SendAnalyticsEvent("toggleIncludeDependencies");
            }

            GUILayout.Space(5);
            var includeScriptsNewValue = GUILayout.Toggle(m_IncludeScripts, Styles.includeScriptsText);
            if (m_IncludeScripts != includeScriptsNewValue)
            {
                m_IncludeScripts = includeScriptsNewValue;
                SendAnalyticsEvent("toggleIncludeScripts");
            }

            if (EditorGUI.EndChangeCheck())
            {
                InvalidateAssetList();
            }

            GUILayout.FlexibleSpace();

            GUI.enabled = m_Tree?.isAnyItemEnabled == true && (isSigningSkipped || isOrgSelected);
            if (GUILayout.Button(L10n.TextContent("Export...", null, null, null)))
            {
                string invalidChars = m_EditorUtilityAdapter.GetInvalidFilenameChars();
#pragma warning disable UAC2001 // Avoid Linq
                var selectedItemWithInvalidChar = m_ExportPackageItems.FirstOrDefault(item => Path.GetFileNameWithoutExtension(item.assetPath).IndexOfAny(invalidChars.ToCharArray()) != -1 && item.enabledStatus > 0);
#pragma warning restore UAC2001
                if (selectedItemWithInvalidChar != null && !m_EditorUtilityAdapter.DisplayDialog(L10n.Tr("Cross platform incompatibility", null), L10n.Tr($"The asset “{Path.GetFileNameWithoutExtension(selectedItemWithInvalidChar.assetPath)}” contains one or more characters that are not compatible across platforms: {invalidChars}", null), L10n.Tr("I understand", null), L10n.Tr("Cancel", null)))
                {
                    GUIUtility.ExitGUI();
                    SendAnalyticsEvent("exportErrorInvalidCharInAssetName");
                    return;
                }

                Export();
                GUIUtility.ExitGUI();
            }
            GUI.enabled = true;

            GUILayout.Space(10);
            GUILayout.EndHorizontal();
            GUILayout.Space(5);
            GUILayout.EndVertical();
        }

        private void RenderTreeViewArea(bool showLoadingScreen)
        {
            Rect treeAreaRect = GUILayoutUtility.GetRect(1, 9999, 1, 99999);

            if (showLoadingScreen)
            {
                GUI.Label(treeAreaRect, "Loading...", Styles.loadingTextStyle);
                return;
            }

            if (m_ExportPackageItems != null && m_ExportPackageItems.Length > 0)
            {
                if (m_TreeViewState == null)
                    m_TreeViewState = new TreeViewState();

                if (m_Tree == null)
                    m_Tree = new PackageExportTreeView(this, m_TreeViewState, new Rect());

                m_Tree.OnGUI(treeAreaRect);
            }
        }

        private void Export()
        {
            var fileName = m_EditorUtilityAdapter.SaveFilePanel("Export package ...", "", "", "unitypackage");
            if (fileName != "")
            {
                // build guid list
                List<string> guids = new List<string>();

                foreach (ExportPackageItem ai in m_ExportPackageItems)
                {
                    if (ai.enabledStatus > 0)
                        guids.Add(ai.guid);
                }

                SendAnalyticsEvent(ExportPackage(guids.ToArray(), fileName) ? "exportSuccess" : "exportFailed");

                Close();
                GUIUtility.ExitGUI();
            }
            else
            {
                SendAnalyticsEvent("exportCancelledAtFileSelection");
            }
        }

        internal bool ExportPackage (string[] guids, string fileName)
        {
            if (isSigningSkipped)
                m_UtilityAdapter.ExportPackageWithGUIDs(guids, fileName, null);
            else
            {
                if (!isOrgSelected)
                {
                    Debug.Log(L10n.Tr("Package export failed because no authoring organization is available. Please try again.", null));
                    return false;
                }
                m_UtilityAdapter.ExportPackageWithGUIDs(guids, fileName, m_OrganizationInfos[m_SelectedOrgIndex].foreignKey);
            }

            return true;
        }

        private void ScheduleBuildAssetList()
        {
            if (!m_DidScheduleUpdate)
            {
                EditorApplication.update += BuildAssetList;
                m_DidScheduleUpdate = true;
            }
        }

        private void UnscheduleBuildAssetList()
        {
            if (m_DidScheduleUpdate)
            {
                m_DidScheduleUpdate = false;
                EditorApplication.update -= BuildAssetList;
            }
        }

        // The internal modifier is used (instead of private) to give our test project access to these properties/methods
        internal void BuildAssetList()
        {
            UnscheduleBuildAssetList();

#pragma warning disable UAC2001 // Avoid Linq
            m_ExportPackageItems = GetAssetItemsForExport(m_ProjectBrowserSelection, m_IncludeDependencies, m_IncludeScripts).ToArray();
#pragma warning restore UAC2001

            // GUI is reconstructed in OnGUI (when needed)
            m_Tree = null;
            m_TreeViewState = null;

            Repaint();
        }

        private void SendAnalyticsEvent(string action)
        {
            var numSelectedAssets = 0;
            var numTotalAssets = 0;
            foreach (var i in m_ExportPackageItems)
            {
                if (i.isFolder)
                    continue;
                numTotalAssets++;
                if (i.enabledStatus > 0)
                    numSelectedAssets++;
            }
            var organizationId = isOrgSelected && !isTrustDisabled ? m_OrganizationInfos[m_SelectedOrgIndex].foreignKey : string.Empty;
            AssetExportWindowAnalytics.SendEvent(action, numSelectedAssets, numTotalAssets, m_IncludeDependencies, m_IncludeScripts, organizationId);
        }

        [AnalyticInfo(eventName: k_EventName, vendorKey: k_VendorKey, version: 2)]
        internal class AssetExportWindowAnalytics : IAnalytic
        {
            private const string k_EventName = "assetExportWindow";
            private const string k_VendorKey = "unity.package-manager-ui";

            [Serializable]
            private class Data : IAnalytic.IData
            {
                public string action;
                public int num_selected_assets;
                public int num_total_assets;
                public bool include_dependencies;
                public bool include_scripts;
                public string organization_id;
            }

            private Data m_Data;
            private AssetExportWindowAnalytics(string action, int numSelectedAsset, int numTotalAssets, bool includeDependencies, bool includeScripts, string organizationId)
            {
                m_Data = new Data
                {
                    action = action,
                    num_selected_assets = numSelectedAsset,
                    num_total_assets = numTotalAssets,
                    include_dependencies = includeDependencies,
                    include_scripts = includeScripts,
                    organization_id = organizationId
                };
            }

            public bool TryGatherData(out IAnalytic.IData data, out Exception error)
            {
                error = null;
                data = m_Data;
                return data != null;
            }

            public static void SendEvent(string action, int numSelectedAsset, int numTotalAssets, bool includeDependencies, bool includeScripts, string organizationId)
            {
                EditorAnalytics.SendAnalytic(new AssetExportWindowAnalytics(action, numSelectedAsset, numTotalAssets, includeDependencies, includeScripts, organizationId));
            }
        }
    }
}
