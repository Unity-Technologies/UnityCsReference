// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.UIElements;

namespace UnityEditor.PackageManager.UI.Internal
{
    [UxmlElement]
    internal partial class Alert : ExtendedHelpBox
    {
        public Alert() : this(ServicesContainer.instance.Resolve<IApplicationProxy>())
        {
        }

        public Alert(IApplicationProxy application) : base(application)
        {
        }

        public void RefreshError(UIError error)
        {
            var showHelpBox = error != null;
            UIUtils.SetElementDisplay(this, showHelpBox);
            if (!showHelpBox)
                return;

            var message = error.message ?? string.Empty;
            if (error.HasAttribute(UIError.Attribute.DetailInConsole))
                message = string.Format(L10n.Tr("{0} See console for more details.", null), message);
            text = message;

            messageType = error.HasAttribute(UIError.Attribute.Warning) ? HelpBoxMessageType.Warning : HelpBoxMessageType.Error;

            RefreshActionButton(error);
        }

        private void RefreshActionButton(UIError error)
        {
            readMoreUrl = string.Empty;
            readMoreAnalyticsId = string.Empty;
            if (!string.IsNullOrEmpty(error.readMoreURL))
            {
                readMoreAnalyticsId = $"alert-help-box-{error.errorCode}";
                readMoreUrl = error.readMoreURL;
            }
        }
    }
}
