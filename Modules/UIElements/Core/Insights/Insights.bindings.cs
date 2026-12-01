// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal enum InsightID
    {
        Button_Clicked,
        Dropdown_Selection
    }

    [NativeHeader("Modules/UIElements/Core/Native/UIElementsInsights.bindings.h")]
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal static class Insights
    {
        /// <summary>
        /// Returns true if UI insights are enabled.
        /// Validate before triggering costly processing related to insights.
        /// </summary>
        public static bool Enabled => Internal_IsEnabled();

        /// <summary>
        /// Registers an event and calculates the path to the nearest UI document container
        /// </summary>
        /// <param name="id">The type of event.</param>
        /// <param name="source">The source of the event.</param>
        public static void LogEvent(InsightID id, VisualElement source)
        {
            // Skip reporting if element has no name
            if (string.IsNullOrEmpty(source.name))
                return;

            switch (id)
            {
                case InsightID.Button_Clicked:
                    Internal_LogButtonClicked(source.name);
                    break;
                case InsightID.Dropdown_Selection:
                    Internal_LogDropdownSelection(source.name);
                    break;
            }
        }

        [FreeFunction("UIElementsInsightsBindings::Enabled")]
        static extern bool Internal_IsEnabled();

        [FreeFunction("UIElementsInsightsBindings::LogButtonClicked")]
        static extern void Internal_LogButtonClicked(string name);

        [FreeFunction("UIElementsInsightsBindings::LogDropdownSelection")]
        static extern void Internal_LogDropdownSelection(string name);
    }
}
