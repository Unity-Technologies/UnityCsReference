// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;
using UnityEditorInternal;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor
{
    internal partial class LayerVisibilityWindow : EditorWindow
    {
        private class Styles
        {
            public readonly GUIStyle background = "grey_border";
            public readonly GUIStyle menuItem = "MenuItem";
            public readonly GUIStyle listEvenBg = "ObjectPickerResultsOdd";
            public readonly GUIStyle listOddBg = "ObjectPickerResultsEven";
            public readonly GUIStyle separator = "sv_iconselector_sep";
            public readonly GUIStyle listTextStyle;
            public readonly GUIStyle listHeaderStyle;
            public readonly Texture2D visibleOn = EditorGUIUtility.LoadIcon("animationvisibilitytoggleon");
            public readonly Texture2D visibleOff = EditorGUIUtility.LoadIcon("animationvisibilitytoggleoff");
            public readonly Texture2D pickable = EditorGUIUtility.LoadIcon("scenepicking_pickable");
            public readonly Texture2D notpickable = EditorGUIUtility.LoadIcon("scenepicking_notpickable");
            public readonly GUIContent editLayers = L10n.TextContent("Edit Layers...", null, null, null);
            public Styles()
            {
                listTextStyle = new GUIStyle(EditorStyles.label);
                listTextStyle.alignment = TextAnchor.MiddleLeft;
                listTextStyle.padding.left = 10;

                listHeaderStyle = new GUIStyle(EditorStyles.boldLabel);
                listHeaderStyle.padding.left = 5;
            }
        }

        const float k_ScrollBarWidth = 14;
        const float k_FrameWidth = 1f;
        const float k_ToggleSize = 17;
        const float k_SeparatorHeight = 6;
        const string k_LayerVisible = "Show/Hide Layer";
        const string k_LayerPickable = "Toggle Pickable status this Layer. Non-Pickable items cannot be selected in the Scene View.";

        [AutoStaticsCleanupOnCodeReload]
        // ShowAtPosition recreates the popup window the next time it is opened, and OnDisable already nulls
        // this slot as part of normal operation.
        [IgnoreForUAL0015("Popup window slot recreated by ShowAtPosition; OnDisable already nulls it")]
        private static LayerVisibilityWindow s_LayerVisibilityWindow;
        [NoAutoStaticsCleanup] // safe: timestamp guard, intentionally persisted across reloads
        private static long s_LastClosedTime;
        const long k_JustClosedPeriod = 400;

        [NoAutoStaticsCleanup] // safe: lazily rebuilt GUI styles cache, recreated on demand
        private static Styles s_Styles;
        private List<string> s_LayerNames;
        private List<int> s_LayerMasks;
        private int m_AllLayersMask;

        private float m_ContentHeight;
        private Vector2 m_ScrollPosition;

        private void CalcValidLayers()
        {
            s_LayerNames = new List<string>();
            s_LayerMasks = new List<int>();
            m_AllLayersMask = 0;

            for (var i = 0; i < 32; i++)
            {
                var s = InternalEditorUtility.GetLayerName(i);
                if (s == string.Empty)
                    continue;
                s_LayerNames.Add(string.Format("{0}: {1}", i, s));
                s_LayerMasks.Add(i);
                m_AllLayersMask |= (1 << i);
            }
        }

        internal void OnEnable()
        {
            hideFlags = HideFlags.DontSave;
            wantsMouseMove = true;
        }

        internal void OnDisable()
        {
            s_LastClosedTime = System.DateTime.Now.Ticks / System.TimeSpan.TicksPerMillisecond;
            s_LayerVisibilityWindow = null;
        }

        internal static bool ShowAtPosition(Rect buttonRect)
        {
            // We could not use realtimeSinceStartUp since it is set to 0 when entering/exitting playmode, we assume an increasing time when comparing time.
            long nowMilliSeconds = System.DateTime.Now.Ticks / System.TimeSpan.TicksPerMillisecond;
            bool justClosed = nowMilliSeconds < s_LastClosedTime + k_JustClosedPeriod;
            if (!justClosed)
            {
                Event.current.Use();
                if (s_LayerVisibilityWindow == null)
                    s_LayerVisibilityWindow = CreateInstance<LayerVisibilityWindow>();
                s_LayerVisibilityWindow.Init(buttonRect);
                return true;
            }
            return false;
        }

        private void Init(Rect buttonRect)
        {
            // Has to be done before calling Show / ShowWithMode
            buttonRect = GUIUtility.GUIToScreenRect(buttonRect);

            CalcValidLayers();

            if (s_Styles == null)
                s_Styles = new Styles();

            var rowHeight = s_Styles.menuItem.fixedHeight > 0f ? s_Styles.menuItem.fixedHeight : EditorGUI.kSingleLineHeight;
            var rowCount = (s_LayerNames.Count + 2 + 1 + 1);

            var windowHeight = rowCount * rowHeight + k_SeparatorHeight;

            int sortingLayerCount = InternalEditorUtility.GetSortingLayerCount();
            if (sortingLayerCount > 1)
            {
                windowHeight += k_SeparatorHeight + rowHeight;
                windowHeight += sortingLayerCount * rowHeight;
            }
            m_ContentHeight = windowHeight;
            windowHeight += 2 * k_FrameWidth;
            windowHeight = Mathf.Min(windowHeight, 600);

            var windowSize = new Vector2(180, windowHeight);
            ShowAsDropDown(buttonRect, windowSize);
        }

        internal void OnGUI()
        {
            // We do not use the layout event
            if (Event.current.type == EventType.Layout)
                return;

            if (s_Styles == null)
                s_Styles = new Styles();

            var scrollViewRect = new Rect(k_FrameWidth, k_FrameWidth, position.width - 2 * k_FrameWidth, position.height - 2 * k_FrameWidth);
            var contentRect = new Rect(0, 0, 1, m_ContentHeight);
            bool isScrollbarVisible = m_ContentHeight > scrollViewRect.height;
            float listElementWidth = scrollViewRect.width;
            if (isScrollbarVisible)
                listElementWidth -= k_ScrollBarWidth;

            m_ScrollPosition = GUI.BeginScrollView(scrollViewRect, m_ScrollPosition, contentRect, false, false, GUI.skin.horizontalScrollbar, GUI.skin.verticalScrollbar, EditorStyles.scrollViewAlt);
            Draw(listElementWidth);
            GUI.EndScrollView();

            // Background with 1 pixel border
            GUI.Label(new Rect(0, 0, position.width, position.height), GUIContent.none, s_Styles.background);

            // Use mouse move so we get hover state correctly in the menu item rows
            if (Event.current.type == EventType.MouseMove)
                Event.current.Use();

            // Escape closes the window
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                Close();
                GUIUtility.ExitGUI();
            }
        }

        private void DrawListBackground(Rect rect, bool even)
        {
            GUIStyle backgroundStyle = even ? s_Styles.listEvenBg : s_Styles.listOddBg;
            GUI.Label(rect, GUIContent.none, backgroundStyle);
        }

        private void DrawHeader(ref Rect rect, string text, ref bool even)
        {
            DrawListBackground(rect, even);
            GUI.Label(rect, GUIContent.Temp(text), s_Styles.listHeaderStyle);
            rect.y += rect.height;
            even = !even;
        }

        private void DrawSeparator(ref Rect rect, bool even)
        {
            DrawListBackground(new Rect(rect.x + 1, rect.y, rect.width - 2, k_SeparatorHeight), even);
            GUI.Label(new Rect(rect.x + 5, rect.y + 3, rect.width - 10, 3), GUIContent.none, s_Styles.separator);
            rect.y += k_SeparatorHeight;
        }

        private void Draw(float listElementWidth)
        {
            var rowHeight = s_Styles.menuItem.fixedHeight > 0f ? s_Styles.menuItem.fixedHeight : EditorGUI.kSingleLineHeight;
            var drawPos = new Rect(0, 0, listElementWidth, rowHeight);

            bool even = false;

            DrawHeader(ref drawPos, "Layers", ref even);

            // Everything & nothing entries
            DoSpecialLayer(drawPos, true, ref even);
            drawPos.y += rowHeight;
            DoSpecialLayer(drawPos, false, ref even);
            drawPos.y += rowHeight;

            // Layers
            for (var i = 0; i < s_LayerNames.Count; ++i)
            {
                DoOneLayer(drawPos, i, ref even);
                drawPos.y += rowHeight;
            }

            // Sorting layers, if anything else than the single default one is present
            int sortingLayerCount = InternalEditorUtility.GetSortingLayerCount();
            if (sortingLayerCount > 1)
            {
                DrawSeparator(ref drawPos, even);
                DrawHeader(ref drawPos, "Sorting Layers", ref even);
                for (var i = 0; i < sortingLayerCount; ++i)
                {
                    DoOneSortingLayer(drawPos, i, ref even);
                    drawPos.y += rowHeight;
                }
            }

            // Edit Layers entry
            DrawSeparator(ref drawPos, even);
            DrawListBackground(drawPos, even);
            if (GUI.Button(drawPos, s_Styles.editLayers, s_Styles.menuItem))
            {
                Close();
                Selection.activeObject = EditorApplication.tagManager;
                GUIUtility.ExitGUI();
            }
        }

        void DoSpecialLayer(Rect rect, bool all, ref bool even)
        {
            int visibleMask = Tools.visibleLayers;
            int expectedMask = all ? m_AllLayersMask : 0;
            bool visible = (visibleMask & m_AllLayersMask) == expectedMask;
            bool visibleChanged, lockedChanged;
            DoLayerEntry(rect, all ? "Everything" : "Nothing", even, true, false, visible, false, out visibleChanged, out lockedChanged);
            if (visibleChanged)
            {
                Tools.visibleLayers = all ? ~0 : 0;
                RepaintAllSceneViews();
            }
            even = !even;
        }

        void DoOneLayer(Rect rect, int index, ref bool even)
        {
            int visibleMask = Tools.visibleLayers;
            int lockedMask = Tools.lockedLayers;
            int layerMask = 1 << (s_LayerMasks[index]);
            bool visible = (visibleMask & layerMask) != 0;
            bool locked = (lockedMask & layerMask) != 0;
            bool visibleChanged, lockedChanged;
            DoLayerEntry(rect, s_LayerNames[index], even, true, true, visible, locked, out visibleChanged, out lockedChanged);
            if (visibleChanged)
            {
                Tools.visibleLayers ^= layerMask;
                RepaintAllSceneViews();
            }
            if (lockedChanged)
            {
                Tools.lockedLayers ^= layerMask;
            }
            even = !even;
        }

        void DoOneSortingLayer(Rect rect, int index, ref bool even)
        {
            bool locked = InternalEditorUtility.GetSortingLayerLocked(index);
            bool visibleChanged, lockedChanged;
            DoLayerEntry(rect, InternalEditorUtility.GetSortingLayerName(index), even, false, true, true, locked, out visibleChanged, out lockedChanged);
            if (lockedChanged)
            {
                InternalEditorUtility.SetSortingLayerLocked(index, !locked);
            }
            even = !even;
        }

        private void DoLayerEntry(Rect rect, string layerName, bool even, bool showVisible, bool showLock, bool visible, bool picked, out bool visibleChanged, out bool lockedChanged)
        {
            DrawListBackground(rect, even);

            EditorGUI.BeginChangeCheck();
            // text (works as visibility toggle as well)
            Rect textRect = rect;
            textRect.width -= k_ToggleSize * 2;
            visible = GUI.Toggle(textRect, visible, EditorGUIUtility.TempContent(layerName), s_Styles.listTextStyle);

            // visible checkbox
            var toggleRect = new Rect(rect.width - k_ToggleSize * 2, rect.y + (rect.height - k_ToggleSize) * 0.5f, k_ToggleSize, k_ToggleSize);
            visibleChanged = false;
            if (showVisible)
            {
                var iconRect = toggleRect;
                var gc = new GUIContent(string.Empty, visible ? s_Styles.visibleOn : s_Styles.visibleOff, k_LayerVisible);
                GUI.Toggle(iconRect, visible, gc, GUIStyle.none);
                visibleChanged = EditorGUI.EndChangeCheck();
            }

            // locked checkbox
            lockedChanged = false;
            if (showLock)
            {
                toggleRect.x += k_ToggleSize;
                EditorGUI.BeginChangeCheck();
                var gc = new GUIContent(string.Empty, picked ? s_Styles.notpickable : s_Styles.pickable, k_LayerPickable);
                GUI.Toggle(toggleRect, picked, gc, GUIStyle.none);
                lockedChanged = EditorGUI.EndChangeCheck();
            }
        }

        static void RepaintAllSceneViews()
        {
            foreach (SceneView sv in Resources.FindObjectsOfTypeAll(typeof(SceneView)))
                sv.Repaint();
        }
    }
}
