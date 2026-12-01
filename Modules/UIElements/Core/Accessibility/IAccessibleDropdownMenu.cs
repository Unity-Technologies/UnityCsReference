// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// A dropdown menu the accessibility bridge represents while it is open. The menu marks its
    /// content container with itself as userData while open.
    /// </summary>
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal interface IAccessibleDropdownMenu
    {
        VisualElement targetElement { get; }
        VisualElement menuContainer { get; }

        void Hide(bool giveFocusBack);

        string GetItemLabel(VisualElement itemElement);

        // Runs the item's actions like the menu's own keyboard submit path; false when not handled.
        bool InvokeItem(VisualElement itemElement);
    }
}
