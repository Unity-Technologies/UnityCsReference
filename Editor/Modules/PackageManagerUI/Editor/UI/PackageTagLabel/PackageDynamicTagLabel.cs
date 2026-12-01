// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

namespace UnityEditor.PackageManager.UI.Internal
{
    internal class PackageDynamicTagLabel : DynamicTagLabel
    {
        protected override DisplayTag GetTag(IPackageVersion version)
        {
            if (version.HasTag(PackageTag.BuiltIn | PackageTag.LegacyFormat))
                return DisplayTag.None;

            var sourceTag = GetSourceTag(version);
            if (sourceTag != DisplayTag.None)
                return sourceTag;

            // We don't want to see the Deprecated tag in the packageItem, but we also want to hide any other tags
            if (version.HasTag(PackageTag.Deprecated))
                return DisplayTag.None;

            return GetReleaseTag(version);
        }

        private static DisplayTag GetSourceTag(IPackageVersion version)
        {
            if (version.HasTag(PackageTag.Custom))
                return DisplayTag.Custom;
            if (version.HasTag(PackageTag.Local))
                return DisplayTag.Local;
            if (version.HasTag(PackageTag.Tarball))
                return DisplayTag.Tarball;
            if (version.HasTag(PackageTag.Git))
                return DisplayTag.Git;
            return DisplayTag.None;
        }
    }
}
