// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.UIElements;

namespace UnityEditor.PackageManager.UI.Internal
{
    internal class IncompatibleVersionHelpBox : PackageBaseHelpBox
    {
        public IncompatibleVersionHelpBox(IApplicationProxy application) : base(application)
        {
            messageType = HelpBoxMessageType.Warning;
        }

        public override void Refresh(IPackageVersion version)
        {
            var isVisible = version is { isInstalled: true } && version.editorCompatibility.compatibilityLevel != EditorCompatibilityLevel.Compatible;
            UIUtils.SetElementDisplay(this, isVisible);

            if (!isVisible)
                return;

            text = version.editorCompatibility.compatibilityLevel == EditorCompatibilityLevel.EditorTooLow
                ? GetEditorTooLowMessage(version)
                : GetEditorTooHighMessage(version);
        }

        private static string GetEditorTooLowMessage(IPackageVersion version)
        {
            var recommended = version.package?.versions.recommended;
            if (recommended == null || recommended == version)
                return string.Format(L10n.Tr("Version {0} requires Unity {1} or later. Upgrade the Editor to use this version.", null),
                    version.versionString, version.editorCompatibility.minimumUnityVersion);

            return string.Format(L10n.Tr("Version {0} requires Unity {1} or later. Switch to {2}, which works with this Editor, or upgrade the Editor.", null),
                version.versionString, version.editorCompatibility.minimumUnityVersion, recommended.versionString);
        }

        private string GetEditorTooHighMessage(IPackageVersion version)
        {
            if (string.IsNullOrEmpty(version.editorCompatibility.minimumPackageVersion))
                return string.Format(L10n.Tr("Version {0} isn't compatible with Unity {1} and may not work as expected.", null),
                    version.versionString, m_Application.shortUnityVersion);

            return string.Format(L10n.Tr("Version {0} isn't compatible with Unity {1} and may not work as expected. Update to {2} or later.", null),
                version.versionString, m_Application.shortUnityVersion, version.editorCompatibility.minimumPackageVersion);
        }
    }
}
