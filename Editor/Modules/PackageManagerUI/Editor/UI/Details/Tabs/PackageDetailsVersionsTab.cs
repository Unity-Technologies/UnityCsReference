// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.UIElements;

namespace UnityEditor.PackageManager.UI.Internal
{
    internal class PackageDetailsVersionsTab : PackageDetailsTabElement
    {
        public const string k_Id = "versions";
        private const string k_ActionOnSecondLineClass = "actionOnSecondLine";

        private readonly VisualElement m_Container;
        private readonly VisualElement m_VersionHistoryList;
        private readonly VisualElement m_VersionsToolbar;
        private readonly Label m_LoadingLabel;
        private readonly Label m_NonCompliantPackageLabel;

        private IPackageVersion m_Version;

        private readonly IResourceLoader m_ResourceLoader;
        private readonly IApplicationProxy m_ApplicationProxy;
        private readonly IPackageManagerPrefs m_PackageManagerPrefs;
        private readonly IPackageDatabase m_PackageDatabase;
        private readonly IPackageOperationDispatcher m_OperationDispatcher;
        private readonly IPageManager m_PageManager;
        private readonly IUpmCache m_UpmCache;
        private readonly IPackageLinkFactory m_PackageLinkFactory;
        public PackageDetailsVersionsTab(IUnityConnectProxy unityConnect,
            IResourceLoader resourceLoader,
            IApplicationProxy applicationProxy,
            IPackageManagerPrefs packageManagerPrefs,
            IPackageDatabase packageDatabase,
            IPackageOperationDispatcher operationDispatcher,
            IPageManager pageManager,
            IUpmCache upmCache,
            IPackageLinkFactory packageLinkFactory) : base(unityConnect)
        {
            m_Id = k_Id;
            m_DisplayName = L10n.Tr("Version History", null);
            m_ResourceLoader = resourceLoader;
            m_ApplicationProxy = applicationProxy;
            m_PackageManagerPrefs = packageManagerPrefs;
            m_PackageDatabase = packageDatabase;
            m_OperationDispatcher = operationDispatcher;
            m_PageManager = pageManager;
            m_UpmCache = upmCache;
            m_PackageLinkFactory = packageLinkFactory;

            m_ContentContainer.AddToClassList("versions");

            m_Container = new VisualElement { name = "versionsTab" };
            m_ContentContainer.Add(m_Container);

            m_VersionHistoryList = new VisualElement { name = "versionsList" };
            m_Container.Add(m_VersionHistoryList);

            m_VersionsToolbar = new VisualElement { name = "versionsToolbar" };
            m_Container.Add(m_VersionsToolbar);

            var versionsShowOthersButton = new Button { name = "versionsShowAllButton", text = L10n.Tr("See other versions", null) };
            versionsShowOthersButton.clickable.clicked += ShowOthersVersion;
            m_VersionsToolbar.Add(versionsShowOthersButton);

            m_LoadingLabel = new Label { name = "versionsLoadingLabel", text = L10n.Tr("Loading...", null) };
            m_Container.Add(m_LoadingLabel);

            m_NonCompliantPackageLabel = new Label { name = "nonCompliantPackageLabel", text = L10n.Tr("Information is unavailable because the package comes from a restricted registry.", null) };
            m_NonCompliantPackageLabel.AddToClassList("packageDetailsTabMessage");
            m_ContentContainer.Add(m_NonCompliantPackageLabel);

            m_VersionHistoryList.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            RegisterCallback<AttachToPanelEvent>(OnAttachToPanel);
            RegisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
        }

        private void OnAttachToPanel(AttachToPanelEvent evt)
        {
            evt.destinationPanel.visualTree.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        }

        private void OnDetachFromPanel(DetachFromPanelEvent evt)
        {
            evt.originPanel.visualTree.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        }

        // We have to register to a geometry change event because UIToolkit does not support a table layout
        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            // All headers share the same bounds, so we check the first one and set the class on the list.
            var firstHeader = m_VersionHistoryList.Q("versionHistoryItemHeader");
            if (panel == null || firstHeader == null)
                return;

            var visibleRight = panel.visualTree.worldBound.xMax;
            var scrollView = GetFirstAncestorOfType<ScrollView>();
            if (scrollView != null)
                visibleRight = System.Math.Min(visibleRight, scrollView.contentViewport.worldBound.xMax);

            m_VersionHistoryList.EnableInClassList(k_ActionOnSecondLineClass, firstHeader.worldBound.xMax - visibleRight > 0.5f);
        }

        private void ShowOthersVersion()
        {
            if (m_Version?.package == null)
                return;

            UIUtils.SetElementDisplay(m_LoadingLabel, true);
            UIUtils.SetElementDisplay(m_VersionsToolbar, false);

            EditorApplication.delayCall += () =>
            {
                m_UpmCache.SetLoadAllVersions(m_Version.package.name, true);
                PackageManagerWindowAnalytics.SendEvent("seeAllVersions", m_Version.package.uniqueId);

                Refresh(m_Version);
            };
        }

        public override bool IsValid(IPackageVersion version)
        {
            return version != null && version.HasTag(PackageTag.UpmFormat) && !version.HasTag(PackageTag.Feature | PackageTag.BuiltIn | PackageTag.Placeholder);
        }

        protected override void RefreshContent(IPackageVersion version)
        {
            m_Version = version;
            if (m_Version?.uniqueId != m_PackageManagerPrefs.packageDisplayedInVersionHistoryTab)
            {
                m_PackageManagerPrefs.ClearExpandedVersionHistoryItems();
                m_PackageManagerPrefs.packageDisplayedInVersionHistoryTab = m_Version?.uniqueId;
            }

            foreach (var historyItem in m_VersionHistoryList.Children().FilterByType<PackageDetailsVersionHistoryItem>())
                historyItem.StopSpinner();
            m_VersionHistoryList.Clear();

            UIUtils.SetElementDisplay(m_Container, false);
            UIUtils.SetElementDisplay(m_NonCompliantPackageLabel, false);

            var versions = m_Version?.package?.versions;
            if (versions == null)
                return;

            if (m_Version.package.compliance.status != PackageComplianceStatus.Compliant)
            {
                UIUtils.SetElementDisplay(m_NonCompliantPackageLabel, true);
                return;
            }

            UIUtils.SetElementDisplay(m_Container, true);
            UIUtils.SetElementDisplay(m_VersionsToolbar, versions.numUnloadedVersions > 0);
            UIUtils.SetElementDisplay(m_LoadingLabel, false);

            var primaryVersion = versions.primary;

            // We add the versions here in ascending order, but versions show up in descending order due to styling.
            // Due to the reversed styling we are also adding the group header after the items
            IPackageVersion registryVersion = null;
            IPackageVersion installedFromPathVersion = null;
            foreach (var v in versions)
                if (v.HasTag(PackageTag.InstalledFromPath))
                    installedFromPathVersion = v;
                else
                {
                    // Since it is impossible for upm to discover packages from multiple registries at the same time
                    // we only need to find a version from the registry list and we can use that to create group header if needed
                    registryVersion ??= v;
                    m_VersionHistoryList.Add(CreateVersionHistoryItem(v, primaryVersion));
                }

            var showGroupHeader = registryVersion != null && installedFromPathVersion != null;
            if (showGroupHeader)
                m_VersionHistoryList.Add(new VersionsGroupHeader(registryVersion, m_UpmCache));

            if (installedFromPathVersion != null)
                m_VersionHistoryList.Add(CreateVersionHistoryItem(installedFromPathVersion, primaryVersion));

            if (showGroupHeader)
                m_VersionHistoryList.Add(new VersionsGroupHeader(installedFromPathVersion, m_UpmCache));
        }

        private PackageDetailsVersionHistoryItem CreateVersionHistoryItem(IPackageVersion v, IPackageVersion primaryVersion)
        {
            PackageAction action;
            if (primaryVersion?.isInstalled ?? false)
            {
                if (v == primaryVersion)
                    action = new RemoveAction(m_OperationDispatcher, m_ApplicationProxy, m_PackageManagerPrefs, m_PackageDatabase, m_PageManager);
                else
                    action = new VersionHistoryUpdateAction(m_OperationDispatcher, m_ApplicationProxy, m_PackageDatabase, m_PageManager);
            }
            else
                action = new AddAction(m_OperationDispatcher, m_ApplicationProxy, m_PackageDatabase);

            var isExpanded = m_PackageManagerPrefs.IsVersionHistoryItemExpanded(v.uniqueId);
            var versionHistoryItem = new PackageDetailsVersionHistoryItem(m_ResourceLoader,
                m_PackageDatabase,
                m_OperationDispatcher,
                m_UpmCache,
                m_ApplicationProxy,
                m_PackageLinkFactory,
                v,
                isExpanded,
                action);
            versionHistoryItem.onToggleChanged += expanded => m_PackageManagerPrefs.SetVersionHistoryItemExpanded(versionHistoryItem.version?.uniqueId, expanded);
            return versionHistoryItem;
        }
    }
}
