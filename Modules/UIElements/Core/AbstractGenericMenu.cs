// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Mode used to calculate the width of a dropdown.
    /// </summary>
    public enum DropdownMenuSizeMode
    {
        /// <summary>
        /// The width of the dropdown matches the width of the provided Rect, but if the content is wider, it expands to fit the content.
        /// This is the only supported mode for OS menus.
        /// </summary>
        Auto,
        /// <summary>
        /// The width of the dropdown matches the width the provided Rect.
        /// </summary>
        Fixed,
        /// <summary>
        /// The width of the dropdown menu matches the width of the content.
        /// </summary>
        Content,
    }

    /// <summary>
    /// Base class for menu functionality.
    /// </summary>
    public abstract class AbstractGenericMenu
    {
        /// <summary>
        /// Adds an item to this menu.
        /// </summary>
        /// <param name="itemName">The text to display to the user.</param>
        /// <param name="isChecked">Indicates whether a checkmark next to the item is displayed.</param>
        /// <param name="action">The callback to invoke when the item is selected by the user.</param>
        public abstract void AddItem(string itemName, bool isChecked, Action action);

        /// <summary>
        /// Adds an item to this menu.
        /// </summary>
        /// <param name="itemName">The text to display to the user.</param>
        /// <param name="isChecked">Indicates whether a checkmark next to the item is displayed.</param>
        /// <param name="action">The callback to invoke when the item is selected by the user.</param>
        /// <param name="data">The object to pass to the callback as a parameter.</param>
        public abstract void AddItem(string itemName, bool isChecked, Action<object> action, object data);

        /// <summary>
        /// Adds a disabled item to this menu.
        /// </summary>
        /// <param name="itemName">The text to display to the user.</param>
        /// <param name="isChecked">Indicates whether a checkmark next to the item is displayed.</param>
        public abstract void AddDisabledItem(string itemName, bool isChecked);

        /// <summary>
        /// Adds a visual separator to this menu.
        /// </summary>
        /// <param name="path">The text to display to the user.</param>
        public abstract void AddSeparator(string path);

        /// <summary>
        /// Displays the menu at the specified position.
        /// </summary>
        /// <param name="position">The position in the coordinate space of the panel.</param>
        /// <param name="targetElement">The element determines which root to use as the menu's parent.</param>
        /// <param name="dropdownMenuSizeMode">Indicates how to format the menu size.</param>
        public abstract void DropDown(Rect position, VisualElement targetElement, DropdownMenuSizeMode dropdownMenuSizeMode = DropdownMenuSizeMode.Auto);

        // Only honored by menus that deduplicate item names, such as the Editor's OS menu
        internal virtual bool allowDuplicateNames { get; set; }
    }
}
