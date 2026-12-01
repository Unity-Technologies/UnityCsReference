// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

namespace UnityEditor.PackageManager.UI.Internal
{
    internal abstract class DynamicTagLabel : PackageBaseTagLabel
    {
        public const string k_DisableEllipsisClass = "disable-ellipsis";

        internal enum DisplayTag
        {
            None,
            Incompatible,
            Deprecated,
            PreRelease,
            Experimental,
            Custom,
            Local,
            Tarball,
            Git,
            Recommended,
            Latest,
        }

        private DisplayTag m_DisplayTag;
        public DisplayTag displayTag => m_DisplayTag;

        protected DynamicTagLabel()
        {
            m_DisplayTag = DisplayTag.None;
            UIUtils.SetElementDisplay(this, false);
        }

        public override void Refresh(IPackageVersion version)
        {
            UpdateTag(version == null ? DisplayTag.None : GetTag(version));
        }

        protected abstract DisplayTag GetTag(IPackageVersion version);

        protected static DisplayTag GetReleaseTag(IPackageVersion version)
        {
            if (version.HasTag(PackageTag.PreRelease))
                return DisplayTag.PreRelease;
            if (version.HasTag(PackageTag.Experimental))
                return DisplayTag.Experimental;
            return DisplayTag.None;
        }

        private void UpdateTag(DisplayTag newDisplayTag)
        {
            var oldTag = m_DisplayTag;
            m_DisplayTag = newDisplayTag;
            if (oldTag == newDisplayTag)
                return;

            if (oldTag != DisplayTag.None)
                RemoveFromClassList(oldTag.ToString());

            if (newDisplayTag != DisplayTag.None)
                AddToClassList(newDisplayTag.ToString());

            UIUtils.SetElementDisplay(this, newDisplayTag != DisplayTag.None);

            switch (newDisplayTag)
            {
                case DisplayTag.Incompatible:
                    text = L10n.Tr("Incompatible", null);
                    tooltip = L10n.Tr("Incompatible", null);
                    break;
                case DisplayTag.Deprecated:
                    text = L10n.Tr("Deprecated", null);
                    tooltip = L10n.Tr("Deprecated", null);
                    break;
                case DisplayTag.PreRelease:
                    text = L10n.Tr("Pre", null);
                    tooltip = L10n.Tr("Pre-release", null);
                    break;
                case DisplayTag.Experimental:
                    text = L10n.Tr("Exp", null);
                    tooltip = L10n.Tr("Experimental", null);
                    break;
                case DisplayTag.Custom:
                    text = L10n.Tr("Custom", null);
                    tooltip = L10n.Tr("Custom", null);
                    break;
                case DisplayTag.Local:
                    text = L10n.Tr("Local", null);
                    tooltip = L10n.Tr("Local", null);
                    break;
                case DisplayTag.Tarball:
                    text = L10n.Tr("Tarball", null);
                    tooltip = L10n.Tr("Tarball", null);
                    break;
                case DisplayTag.Git:
                    text = L10n.Tr("Git", null);
                    tooltip = L10n.Tr("Git", null);
                    break;
                case DisplayTag.Recommended:
                    text = L10n.Tr("Recommended", null);
                    tooltip = L10n.Tr("Recommended for this Unity release", null);
                    break;
                case DisplayTag.Latest:
                    text = L10n.Tr("Latest", null);
                    tooltip = L10n.Tr("Latest", null);
                    break;
                case DisplayTag.None:
                default:
                    text = string.Empty;
                    tooltip = string.Empty;
                    break;
            }

            // Sometimes the UI Element layout engine would calculate the size to be 1px less than it should be, causing
            // the tag to show up as just ellipsis in some cases. We are adding the special handling here so that short
            // tags never show ellipsis
            EnableInClassList(k_DisableEllipsisClass, text.Length <= 3);
        }
    }
}
