// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using UnityEngine.UIElements;
using PlatformPackageList = UnityEditor.BuildTargetDiscovery.PlatformPackageList;

namespace UnityEditor.Build.Profile
{
    /// <summary>
    /// <see cref="PlatformDiscoveryWindow"/> required and recommended package list item.
    /// </summary>
    internal class PlatformPackageItem : VisualElement
    {
        const string k_Uxml = "BuildProfile/UXML/PlatformPackageItemElement.uxml";

        readonly Toggle m_ShouldInstallToggle;
        readonly Label m_DisplayName;
        readonly Label m_RequiredIndicator;
        readonly Label m_DeprecatedIndicator;
        readonly Label m_EntitledIndicator;
        readonly Label m_NDAIndicator;
        readonly Label m_InstalledIndicator;
        readonly Label m_Description;
        readonly Label m_Publisher;
        readonly Image m_Thumbnail;
        PlatformPackageEntry m_Entry;
        readonly VisualElement m_DisplayNamePlaceholder;
        readonly VisualElement m_DescriptionPlaceholder;
        readonly VisualElement m_PublisherPlaceholder;
        readonly VisualElement m_ThumbnailPlaceholder;

        internal delegate void OnPackageSelectionChanged();
        OnPackageSelectionChanged m_SelectionChanged;

        internal PlatformPackageItem()
        {
            var uxml = EditorGUIUtility.LoadRequired(k_Uxml) as VisualTreeAsset;
            var stylesheet = EditorGUIUtility.LoadRequired(Util.k_StyleSheet) as StyleSheet;
            styleSheets.Add(stylesheet);
            uxml.CloneTree(this);

            m_ShouldInstallToggle = this.Q<Toggle>("package-list-toggle-active");
            m_ShouldInstallToggle.RegisterValueChangedCallback(evt =>
            {
                if (m_Entry != null)
                    m_Entry.shouldInstalled = evt.newValue;
                m_SelectionChanged?.Invoke();
            });
            m_DisplayName = this.Q<Label>("package-list-label-name");
            m_RequiredIndicator = this.Q<Label>("package-list-label-required");
            m_RequiredIndicator.text = TrText.required;
            m_DeprecatedIndicator = this.Q<Label>("package-list-label-deprecated");
            m_DeprecatedIndicator.text = TrText.deprecated;
            m_EntitledIndicator = this.Q<Label>("package-list-label-entitled");
            m_EntitledIndicator.text = TrText.entitled;
            m_EntitledIndicator.tooltip = TrText.entitledTooltip;
            m_NDAIndicator = this.Q<Label>("package-list-label-nda");
            m_NDAIndicator.text = TrText.nda;
            m_NDAIndicator.tooltip = TrText.ndaPackageTooltip;
            m_InstalledIndicator = this.Q<Label>("package-list-label-installed");
            m_InstalledIndicator.tooltip = TrText.packageInstalled;
            m_Description = this.Q<Label>("package-list-description");
            m_Publisher = this.Q<Label>("package-list-publisher");
            m_Thumbnail = this.Q<Image>("package-list-thumbnail");
            m_DisplayNamePlaceholder = this.Q<VisualElement>("package-label-name-placeholder");
            m_DescriptionPlaceholder = this.Q<VisualElement>("package-description-placeholder");
            m_PublisherPlaceholder = this.Q<VisualElement>("package-publisher-placeholder");
            m_ThumbnailPlaceholder = this.Q<VisualElement>("package-thumbnail-placeholder");
            m_ThumbnailPlaceholder.Q<Image>("package-thumbnail-placeholder-icon").image = BuildProfileModuleUtil.GetRawImageIcon();
        }

        internal void Set(PlatformPackageEntry entry, OnPackageSelectionChanged selectionChanged = null)
        {
            m_Entry = entry;
            m_SelectionChanged = selectionChanged;

            switch (BuildProfileContext.packageServiceInfoProvider.currentRequestState)
            {
                case PlatformPackageServiceInfoProvider.RequestState.Pending:
                {
                    ShowPackageInfoPlaceholders();
                    SetInstalledIndicator(false);
                    SetRequiredIndicator(false);
                    SetDeprecatedIndicator(false);
                    m_DeprecatedIndicator.tooltip = string.Empty;
                    SetEntitledIndicator(false);
                    SetNDAIndicator(false);
                    m_ShouldInstallToggle.SetEnabled(false);
                    m_ShouldInstallToggle.tooltip = string.Empty;

                    if (!entry.hasThumbnail)
                        m_ThumbnailPlaceholder.Hide();

                    break;
                }
                case PlatformPackageServiceInfoProvider.RequestState.Success:
                case PlatformPackageServiceInfoProvider.RequestState.Failure:
                case PlatformPackageServiceInfoProvider.RequestState.Timeout:
                default:
                {
                    HidePackageInfoPlaceholders();
                    m_DisplayName.text = string.IsNullOrEmpty(entry.displayName) ? entry.qualifiedName : entry.displayName;
                    SetInstalledIndicator(entry.isInstalled);
                    SetRequiredIndicator(entry.required);
                    SetDeprecatedIndicator(entry.deprecated);
                    m_DeprecatedIndicator.tooltip = entry.deprecationTooltip;
                    SetEntitledIndicator(entry.entitled);
                    SetNDAIndicator(entry.isNDA);
                    m_ShouldInstallToggle.SetValueWithoutNotify(entry.shouldInstalled || entry.isInstalled);
                    m_ShouldInstallToggle.SetEnabled(!entry.blocked && !entry.required && !entry.isInstalled);
                    m_ShouldInstallToggle.tooltip = entry.blocked ? TrText.ndaPackageNoAccessTooltip : string.Empty;
                    m_Description.text = entry.description;

                    if (string.IsNullOrEmpty(entry.publisher))
                        m_Publisher.Hide();
                    else
                        m_Publisher.text = string.Format(TrText.publisherLabel, entry.publisher);

                    if (!entry.hasThumbnail)
                        m_Thumbnail.Hide();
                    else if (entry.thumbnail == null)
                    {
                        m_ThumbnailPlaceholder.Show();
                        m_Thumbnail.Hide();
                    }
                    else
                        m_Thumbnail.image = entry.thumbnail;

                    break;
                }
            }
        }

        void ShowPackageInfoPlaceholders()
        {
            m_DisplayName.Hide();
            m_Description.Hide();
            m_Publisher.Hide();
            m_Thumbnail.Hide();

            m_DisplayNamePlaceholder.Show();
            m_DescriptionPlaceholder.Show();
            m_PublisherPlaceholder.Show();
            m_ThumbnailPlaceholder.Show();
        }

        void HidePackageInfoPlaceholders()
        {
            m_DisplayNamePlaceholder.Hide();
            m_DescriptionPlaceholder.Hide();
            m_PublisherPlaceholder.Hide();
            m_ThumbnailPlaceholder.Hide();

            m_DisplayName.Show();
            m_Description.Show();
            m_Publisher.Show();
            m_Thumbnail.Show();
        }

        internal void SetShouldInstallToggle(bool selection)
        {
            // Required entries are always selected in package list view.
            if (m_Entry.required || m_Entry.isInstalled)
                return;

            m_ShouldInstallToggle.value = selection;
        }

        void SetInstalledIndicator(bool active)
        {
            if (active)
                m_InstalledIndicator.Show();
            else
                m_InstalledIndicator.Hide();
        }

        void SetRequiredIndicator(bool active)
        {
            if (active)
                m_RequiredIndicator.Show();
            else
                m_RequiredIndicator.Hide();
        }

        void SetEntitledIndicator(bool active)
        {
            if (active)
                m_EntitledIndicator.Show();
            else
                m_EntitledIndicator.Hide();
        }

        void SetNDAIndicator(bool active)
        {
            if (active)
                m_NDAIndicator.Show();
            else
                m_NDAIndicator.Hide();
        }

        void SetDeprecatedIndicator(bool active)
        {
            if (active)
                m_DeprecatedIndicator.Show();
            else
            {
                m_DeprecatedIndicator.Hide();
                m_DeprecatedIndicator.tooltip = string.Empty;
            }
        }

        public static PlatformPackageEntry[] CreateItemSource(PlatformPackageList packageList)
        {
            var requiredPackages = packageList.requiredPackages;
            var recommendedPackages = packageList.recommendedPackages;
            var result = new PlatformPackageEntry[requiredPackages.Length + recommendedPackages.Length];

            for (int index = 0; index < requiredPackages.Length; index++)
            {
                var package = requiredPackages[index];
                result[index] = new PlatformPackageEntry(package, true, true,
                    PackageManager.PackageInfo.IsPackageRegistered(package.qualifiedName));
            }

            for (int index = 0; index < recommendedPackages.Length; index++)
            {
                var package = recommendedPackages[index];
                bool isPackageInstalled = PackageManager.PackageInfo.IsPackageRegistered(package.qualifiedName);
                result[index + requiredPackages.Length] = new PlatformPackageEntry(package, isPackageInstalled, false, isPackageInstalled);
            }

            return result;
        }

        public static PlatformPackageItem Make()
        {
            var item = new PlatformPackageItem();
            return item;
        }
    }
}
