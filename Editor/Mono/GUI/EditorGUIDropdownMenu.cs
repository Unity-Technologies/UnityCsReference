// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace UnityEditor
{
    // IMGUI counterpart to UIElements GenericDropdownMenu.
    // Items carry an optional isChecked state (shown as a checkmark) and a plain Action invoked on click.
    // The menu always closes after an enabled item is clicked unless CloseMenuOnClick is false.
    internal class EditorGUIDropdownMenu : PopupWindowContent
    {
        // -----------------------------------------------------------------------------------------
        // Styles
        // -----------------------------------------------------------------------------------------

        sealed class Styles
        {
            // MenuItem shows a checkmark image when checked but no empty box when unchecked.
            public readonly GUIStyle menu = "DropdownMenu";
            public readonly GUIStyle item = "MenuItem";
            // MenuItemMixed shows a dash (indeterminate) instead of a checkmark.
            public readonly GUIStyle itemMixed = "MenuItemMixed";
            public readonly GUIStyle separator = "MenuSeparator";
        }

        [NoAutoStaticsCleanup] // safe: lazily rebuilt GUI styles cache, recreated on demand
        static Styles s_Styles;

        static Styles EnsureStyles() => s_Styles ??= new Styles();

        // -----------------------------------------------------------------------------------------
        // Item model
        // -----------------------------------------------------------------------------------------

        abstract class Item
        {
            public readonly string label;
            public readonly bool   isEnabled;

            protected Item(string label, bool isEnabled)
            {
                this.label     = label;
                this.isEnabled = isEnabled;
            }

            internal abstract void  Draw(Styles styles, EditorWindow window, bool closeOnClick);
            internal abstract float GetHeight(Styles styles);
            internal abstract float GetPreferredWidth(Styles styles);
        }

        sealed class ActionItem : Item
        {
            readonly Func<bool> m_IsCheckedGetter;
            readonly Func<bool> m_IsMixedGetter;
            readonly Action     m_Action;
            readonly string     m_Tooltip;

            public ActionItem(string label, Func<bool> isCheckedGetter, Func<bool> isMixedGetter, bool isEnabled, Action action, string tooltip = null)
                : base(label, isEnabled)
            {
                m_IsCheckedGetter = isCheckedGetter;
                m_IsMixedGetter   = isMixedGetter ?? (() => false);
                m_Action          = action;
                m_Tooltip         = tooltip;
            }

            internal override void Draw(Styles styles, EditorWindow window, bool closeOnClick)
            {
                bool isMixed   = m_IsMixedGetter();
                bool isChecked = m_IsCheckedGetter();
                var  style     = isMixed ? styles.itemMixed : styles.item;
                var  content   = string.IsNullOrEmpty(m_Tooltip) ? new GUIContent(label) : new GUIContent(label, m_Tooltip);

                using (new EditorGUI.DisabledGroupScope(!isEnabled))
                {
                    EditorGUI.BeginChangeCheck();
                    GUILayout.Toggle(isChecked, content, style, GUILayout.ExpandWidth(true));
                    if (EditorGUI.EndChangeCheck())
                    {
                        m_Action?.Invoke();
                        if (closeOnClick)
                        {
                            window?.Close();
                            GUIUtility.ExitGUI();
                        }
                        else
                        {
                            window?.Repaint();
                        }
                    }
                }
            }

            internal override float GetHeight(Styles styles)
            {
                var s = styles.item;
                return s.margin.top + (s.fixedHeight > 0 ? s.fixedHeight : s.CalcHeight(GUIContent.none, 0f)) + s.margin.bottom;
            }

            internal override float GetPreferredWidth(Styles styles)
                => styles.item.CalcSize(new GUIContent(label)).x;
        }

        sealed class SeparatorItem : Item
        {
            public SeparatorItem() : base(string.Empty, false) { }

            internal override void Draw(Styles styles, EditorWindow window, bool closeOnClick)
            {
                var rect = GUILayoutUtility.GetRect(GUIContent.none, styles.separator, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint)
                    styles.separator.Draw(rect, GUIContent.none, false, false, false, false);
            }

            internal override float GetHeight(Styles styles)
            {
                var sep = styles.separator;
                float h = sep.fixedHeight > 0 ? sep.fixedHeight : 1f;
                return sep.margin.top + h + sep.margin.bottom;
            }

            internal override float GetPreferredWidth(Styles styles) => 0f;
        }

        // -----------------------------------------------------------------------------------------
        // State
        // -----------------------------------------------------------------------------------------

        readonly List<Item> m_Items = new();

        // When false, clicking an item invokes its action but does not close the menu.
        // Useful for multi-toggle menus such as the Static flags dropdown.
        public bool CloseMenuOnClick { get; set; } = true;

        // -----------------------------------------------------------------------------------------
        // API  (mirrors UIElements GenericDropdownMenu)
        // -----------------------------------------------------------------------------------------

        public void AddItem(string itemName, bool isChecked, Action action)
            => m_Items.Add(new ActionItem(itemName, () => isChecked, null, true, action));

        public void AddDisabledItem(string itemName, bool isChecked)
            => m_Items.Add(new ActionItem(itemName, () => isChecked, null, false, null));

        public void AddSeparator()
            => m_Items.Add(new SeparatorItem());

        // Dynamic-state overloads for menus that stay open and update checked state between repaints.
        internal void AddItem(string itemName, Func<bool> isChecked, Func<bool> isMixed, Action action)
            => m_Items.Add(new ActionItem(itemName, isChecked, isMixed, true, action));

        internal void AddDisabledItem(string itemName, Func<bool> isChecked, Func<bool> isMixed = null, string tooltip = null)
            => m_Items.Add(new ActionItem(itemName, isChecked, isMixed, false, null, tooltip));

        // -----------------------------------------------------------------------------------------
        // PopupWindowContent
        // -----------------------------------------------------------------------------------------

        public override Vector2 GetWindowSize()
        {
            var styles  = EnsureStyles();
            var padding = styles.menu.padding;

            float maxWidth    = 0f;
            float totalHeight = 0f;
            foreach (var item in m_Items)
            {
                maxWidth    = Mathf.Max(maxWidth, item.GetPreferredWidth(styles));
                totalHeight += item.GetHeight(styles);
            }

            return new Vector2(maxWidth + padding.horizontal, totalHeight + padding.vertical);
        }

        public override void OnGUI(Rect rect)
        {
            var styles  = EnsureStyles();
            var padding = styles.menu.padding;

            if (Event.current.type == EventType.Repaint)
                styles.menu.Draw(rect, GUIContent.none, false, false, false, false);

            var contentArea = new Rect(padding.left, padding.top,
                rect.width  - padding.horizontal,
                rect.height - padding.vertical);

            GUILayout.BeginArea(contentArea);
            GUILayout.BeginVertical();
            foreach (var item in m_Items)
                item.Draw(styles, editorWindow, CloseMenuOnClick);
            GUILayout.EndVertical();
            GUILayout.EndArea();

            if (Event.current.type == EventType.MouseMove)
                Event.current.Use();

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                editorWindow?.Close();
                GUIUtility.ExitGUI();
            }
        }
    }
}
