// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

namespace UnityEditor.PackageManager.UI.Internal
{
    internal class VersionHistoryItemDynamicTagLabel : DynamicTagLabel
    {
        protected override DisplayTag GetTag(IPackageVersion version)
        {
            if (version.editorCompatibility.compatibilityLevel != EditorCompatibilityLevel.Compatible)
                return DisplayTag.Incompatible;
            if (version.HasTag(PackageTag.Deprecated))
                return DisplayTag.Deprecated;

            if (!version.HasTag(PackageTag.BuiltIn | PackageTag.LegacyFormat))
            {
                var releaseTag = GetReleaseTag(version);
                if (releaseTag != DisplayTag.None)
                    return releaseTag;
            }

            // The installed version is already marked with the installed icon, so it doesn't also get a tag
            if (version.isInstalled)
                return DisplayTag.None;

            var versions = version.package?.versions;
            if (version == versions?.recommended)
                return DisplayTag.Recommended;
            if (version == versions?.latest)
                return DisplayTag.Latest;
            return DisplayTag.None;
        }
    }
}
