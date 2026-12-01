// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;

namespace UnityEditor
{
    enum SettingsChangeSource
    {
        SettingsUI,
        SettingsPageCorrection,
        ScriptInEditor,
        BatchMode,
        FileEdit,
    }

    enum SettingsPanelPart
    {
        // Commands of the whole settings object, such as Reset, Paste and Presets
        TitleBar,
        Content,
    }

    // Decides whether the user made a change from what the Settings window did when the change was found.
    // A change is the user's during an input event of the window, or shortly after one when a menu it opened runs.
    class SettingsChangeAttribution
    {
        // A menu shows on the next event of the window, after an editor update, and runs its command after that
        internal const int k_UpdatesAfterInput = 3;

        bool m_IsInPanelEvent;
        bool m_IsPanelEventInput;
        bool m_HasInteraction;
        SettingsPanelPart m_InteractionPart;
        int m_UpdatesAfterInput;

        public bool isInPanelEvent => m_IsInPanelEvent;
        public bool hasInteraction => m_HasInteraction;
        public SettingsPanelPart interactionPart => m_InteractionPart;

        public SettingsChangeSource GetSource(SettingsChangeSource sourceOutsideWindow)
        {
            if (m_IsInPanelEvent && !m_IsPanelEventInput)
                return SettingsChangeSource.SettingsPageCorrection;
            return (m_IsInPanelEvent || m_HasInteraction) ? SettingsChangeSource.SettingsUI : sourceOutsideWindow;
        }

        // A title bar command can open a window, such as the preset selector, which repaints the Settings window
        public bool EndsInteraction(EventType eventType)
        {
            return m_HasInteraction && (IsUserInput(eventType) || m_InteractionPart == SettingsPanelPart.Content);
        }

        // Returns true when the event starts an interaction
        public bool BeginPanelEvent(SettingsPanelPart part, EventType eventType)
        {
            m_IsInPanelEvent = true;
            m_IsPanelEventInput = IsUserInput(eventType);
            if (!m_IsPanelEventInput)
                return false;

            m_HasInteraction = true;
            m_InteractionPart = part;
            m_UpdatesAfterInput = 0;
            return true;
        }

        public void EndPanelEvent()
        {
            m_IsInPanelEvent = false;
        }

        public void EndInteraction()
        {
            m_HasInteraction = false;
        }

        // Called on each editor update during an interaction, returns true when the interaction is over.
        // isWindowHandlingEvent: the window is still in its event, such as while it shows a menu or a dialog.
        // isOpenedWindowFocused: a window that a title bar command opened still has focus.
        public bool IsOverAfterUpdate(bool isWindowHandlingEvent, bool isOpenedWindowFocused)
        {
            if (!m_HasInteraction || isWindowHandlingEvent)
                return false;

            if (m_UpdatesAfterInput < k_UpdatesAfterInput)
                ++m_UpdatesAfterInput;
            if (m_UpdatesAfterInput < k_UpdatesAfterInput)
                return false;
            return m_InteractionPart != SettingsPanelPart.TitleBar || !isOpenedWindowFocused;
        }

        // Layout and repaint only draw, so a value changed then is the page correcting it
        internal static bool IsUserInput(EventType eventType)
        {
            switch (eventType)
            {
                case EventType.MouseDown:
                case EventType.MouseUp:
                case EventType.MouseDrag:
                case EventType.KeyDown:
                case EventType.KeyUp:
                case EventType.ContextClick:
                case EventType.DragPerform:
                case EventType.ExecuteCommand:
                    return true;
                default:
                    return false;
            }
        }
    }
}
