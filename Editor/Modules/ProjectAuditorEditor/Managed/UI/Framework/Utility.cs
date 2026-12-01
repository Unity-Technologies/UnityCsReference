// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.ProjectAuditor.Editor.Core;
using Unity.ProjectAuditor.Editor.Utils;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Experimental;
using UnityEditor.Search;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Search;

namespace Unity.ProjectAuditor.Editor.UI.Framework
{
    internal static partial class Utility
    {
        public enum IconType
        {
            Info,
            Warning,
            Error,

            Critical,
            Major,
            Moderate,
            Minor,
            Ignored,

            Help,
            Refresh,
            Settings,

            StatusWheel,
            Hierarchy,
            ZoomTool,
            Fix,
            Load,
            Save,
            Trash,
            View,
            WhiteCheckMark,
            GreenCheckMark,
            AdditionalAnalysis,
            FoldoutExpanded,
            FoldoutFolded,

            Square
        }

        // Log level
        const string k_InfoIconName = "console.infoicon";
        const string k_WarningIconName = "console.warnicon";
        const string k_ErrorIconName = "console.erroricon";

        // Severity
        const string k_CriticalIconName = "Critical";
        const string k_MajorIconName = "Major";
        const string k_ModerateIconName = "Moderate";
        const string k_MinorIconName = "Minor";
        const string k_IgnoredIconName = "Ignored";

        const string k_HelpIconName = "_Help";
        const string k_RefreshIconName = "Refresh";
        const string k_SettingsIconName = "Settings";

        const string k_WhiteCheckMarkIconName = "FilterSelectedOnly";
        const string k_GreenCheckMarkIconName = "TestPassed";
        const string k_HierarchyIconName = "UnityEditor.SceneHierarchyWindow";
        const string k_ZoomToolIconName = "ViewToolZoom";
        const string k_FixIconName = "Profiler.Custom";
        const string k_LoadIconName = "Import";
        const string k_SaveIconName = "SaveAs";
        const string k_TrashIconName = "TreeEditor.Trash";
        const string k_ViewIconName = "ViewToolOrbit";
        const string k_AdditionalAnalysisIconName = "AdditionalAnalysis";
        const string k_FoldoutExpandedIconName = "ClassicFoldoutArrow-Open";
        const string k_FoldoutFoldedIconName = "ClassicFoldoutArrow-Close";

        [NoAutoStaticsCleanup] // Lazily loaded from asset database by fixed name; survives code reload
        static Texture2D s_CriticalIcon;
        [NoAutoStaticsCleanup] // Lazily loaded from asset database by fixed name; survives code reload
        static Texture2D s_MajorIcon;
        [NoAutoStaticsCleanup] // Lazily loaded from asset database by fixed name; survives code reload
        static Texture2D s_ModerateIcon;
        [NoAutoStaticsCleanup] // Lazily loaded from asset database by fixed name; survives code reload
        static Texture2D s_MinorIcon;
        [NoAutoStaticsCleanup] // Lazily loaded from asset database by fixed name; survives code reload
        static Texture2D s_IgnoredIcon;

        [NoAutoStaticsCleanup] // Lazily loaded from asset database by fixed name; survives code reload
        static Texture2D s_AdditionalAnalysisIcon;
        [NoAutoStaticsCleanup] // Lazily loaded from asset database by fixed name; survives code reload
        static Texture2D s_FoldoutExpandedIcon;
        [NoAutoStaticsCleanup] // Lazily loaded from asset database by fixed name; survives code reload
        static Texture2D s_FoldoutFoldedIcon;

        // Spinner icon frames: 12 fixed built-in WaitSpin icons (strings + native-backed textures, nothing
        // reloadable), safe to keep across code reloads like the other icon caches in this class. Clearing
        // it instead made GetIcon's return value trip UAL0018 at every call site that stores the result.
        [NoAutoStaticsCleanup]
        static GUIContent[] s_StatusWheel;

        [NoAutoStaticsCleanup]
        static byte[] s_LetterWidths;
        [NoAutoStaticsCleanup]
        static GUIStyle s_Style;
        [NoAutoStaticsCleanup]
        static GUIContent s_TempContent;

        [NoAutoStaticsCleanup] // Plain floats, rewritten on every toolbar draw
        static float s_ToolbarY;
        [NoAutoStaticsCleanup] // Plain floats, rewritten on every toolbar draw
        static float s_ToolbarHeight;

        public static readonly GUIContent ClearSelection = L10n.TextContent("Clear Selection", null, null, null);
        public static readonly GUIContent CopyRowToClipboard = L10n.TextContent("Copy Row(s) to Clipboard", null, null, null);
        public static readonly GUIContent CopyCellToClipboard = L10n.TextContent("Copy Column Item(s) to Clipboard", null, null, null);
        public static readonly GUIContent OpenIssue = L10n.TextContent("Open Issue", null, null, null);
        public static readonly GUIContent OpenScriptReference = L10n.TextContent("Open Script Reference", null, null, null);

        internal class DropdownItem
        {
            public GUIContent Content;
            public GUIContent SelectionContent;
            public bool Enabled;
            public object UserData;
        }

        public static bool BoldFoldout(bool toggle, GUIContent content, string greySuffix = null)
        {
            var style = SharedStyles.Foldout;
            Vector2 textSize = style.CalcSize(content);
            // Reserve the full available width for layout so parent containers don't shrink horizontally
            // when the foldout is the only visible child, but limit the foldout's hit area to just the
            // arrow + label so clicks in the empty space to the right don't toggle it.
            Rect fullRect = GUILayoutUtility.GetRect(content, style, GUILayout.ExpandWidth(true));
            Rect hitRect = new Rect(fullRect.x, fullRect.y, textSize.x, fullRect.height);

            var result = EditorGUI.Foldout(hitRect, toggle, content, true, style);

            if (!string.IsNullOrEmpty(greySuffix))
            {
                var greyStyle = SharedStyles.LabelGrey;
                var suffixRect = new Rect(hitRect.xMax + 4, hitRect.y, greyStyle.CalcSize(TempContent(greySuffix)).x, hitRect.height);
                EditorGUI.LabelField(suffixRect, greySuffix, greyStyle);
            }

            return result;
        }

        public static void ToolbarDropdownList(DropdownItem[] items, int selectionIndex,
            GenericMenu.MenuFunction2 callback, params GUILayoutOption[] options)
        {
            var selectionContent = items[selectionIndex].SelectionContent;
            var r = GUILayoutUtility.GetRect(selectionContent, SharedStyles.TableToolbarButton, options);
            var clicked = EditorGUI.DropdownButton(r, selectionContent, FocusType.Passive, SharedStyles.TableToolbarDropDown);
            DrawToolbarDropDownArrow(r);
            DrawToolbarControlDivider(r);
            if (clicked)
            {
                var menu = new GenericMenu();

                for (var i = 0; i != items.Length; i++)
                    if (items[i].Enabled)
                        menu.AddItem(items[i].Content, i == selectionIndex, callback, items[i].UserData);
                    else
                        menu.AddDisabledItem(items[i].Content);
                menu.DropDown(r);
            }
        }

        internal static bool ToolbarButtonWithDropdownList(GUIContent content, string[] buttonNames,
            GenericMenu.MenuFunction2 callback, params GUILayoutOption[] options)
        {
            var rect = GUILayoutUtility.GetRect(content, SharedStyles.TableToolbarDropDown, options);
            var dropDownRect = rect;

            if (Event.current.type == EventType.MouseDown && dropDownRect.Contains(Event.current.mousePosition))
            {
                var menu = new GenericMenu();
                for (var i = 0; i != buttonNames.Length; i++)
                    menu.AddItem(new GUIContent(buttonNames[i]), false, callback, i);

                menu.DropDown(rect);
                Event.current.Use();

                return false;
            }

            var buttonClicked = GUI.Button(rect, content, SharedStyles.TableToolbarDropDown);
            Utility.DrawToolbarDropDownArrow(rect);
            Utility.DrawToolbarControlDivider(rect, false);

            return buttonClicked;
        }

        public static void DrawHelpBoxWithButton(string text, GUIContent buttonText, MessageType messageType, Action onClicked, params GUILayoutOption[] layoutOptions)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, layoutOptions);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(EditorGUIUtility.GetHelpIcon(messageType), GUILayout.ExpandWidth(false));
            GUILayout.Space(5);
            GUILayout.Label(text, EditorStyles.wordWrappedLabel, GUILayout.ExpandWidth(true));
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(5);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(buttonText))
                onClicked();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        public static void DrawSelectedText(string text)
        {
            const int kBorder = 4;

            var treeViewSelectionStyle = SharedStyles.TextBoxBackground;
            var textStyle = SharedStyles.IconLabel;

            var content = TempContent(text);
            var size = textStyle.CalcSize(content);
            var rect = EditorGUILayout.GetControlRect(GUILayout.MaxWidth(size.x + kBorder), GUILayout.Height(size.y + kBorder));

            GUI.Box(rect, GUIContent.none, treeViewSelectionStyle);
            GUI.Label(rect, content, textStyle);
        }

        public static void DrawVerticalDivider(Rect rect, bool onRightEdge)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            var x = onRightEdge ? rect.xMax - SharedStyles.DividerSize : rect.x;
            EditorGUI.DrawRect(new Rect(x, rect.y, SharedStyles.DividerSize, rect.height), SharedStyles.DividerColor);
        }

        public static void DrawHorizontalDivider(Rect rect)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - SharedStyles.DividerSize, rect.width, SharedStyles.DividerSize), SharedStyles.DividerColor);
        }

        public static void DrawOutline(Rect rect)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            var color = SharedStyles.DividerColor;
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, SharedStyles.DividerSize), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - SharedStyles.DividerSize, rect.width, SharedStyles.DividerSize), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, SharedStyles.DividerSize, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - SharedStyles.DividerSize, rect.y, SharedStyles.DividerSize, rect.height), color);
        }

        public static Rect BeginSummaryBox(params GUILayoutOption[] options)
        {
            return EditorGUILayout.BeginVertical(SharedStyles.SummaryBox, options);
        }

        public static void EndSummaryBox(Rect boxRect)
        {
            EditorGUILayout.EndVertical();
            DrawOutline(boxRect);
        }

        public static void SetToolbarBounds(Rect toolbarRect)
        {
            s_ToolbarY = toolbarRect.y;
            s_ToolbarHeight = toolbarRect.height;
        }

        public static void DrawToolbarControlDivider(Rect controlRect, bool onRightEdge = true)
        {
            DrawVerticalDivider(new Rect(controlRect.x, s_ToolbarY, controlRect.width, s_ToolbarHeight), onRightEdge);
        }

        public static void DrawToolbarDropDownArrow(Rect controlRect)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            var arrow = EditorGUIUtility.IconContent("icon dropdown").image;
            if (arrow == null)
                return;

            var arrowRect = new Rect(
                controlRect.xMax - SharedStyles.DropDownArrowSize - 4,
                controlRect.y + (controlRect.height - SharedStyles.DropDownArrowSize) * 0.5f,
                SharedStyles.DropDownArrowSize,
                SharedStyles.DropDownArrowSize);
            GUI.DrawTexture(arrowRect, arrow);
        }

        public static string GetTreeViewSelectedSummary(TreeViewSelection selection, string[] names)
        {
            var selectedStrings = selection.GetSelectedStrings(names);
            var numStrings = selectedStrings.Length;

            if (numStrings == 0)
                return "None";

            if (numStrings == 1)
                return selectedStrings[0];

            return Formatting.CombineStrings(selectedStrings);
        }

        static string GetPlatformIconName(BuildTargetGroup buildTargetGroup)
        {
            string platformName;
            if (buildTargetGroup == BuildTargetGroup.Unknown)
                return "BuildSettings.Broadcom";

            switch (buildTargetGroup)
            {
                case BuildTargetGroup.WSA:
                    platformName = "Metro";
                    break;
                case BuildTargetGroup.GameCoreXboxSeries:
                    platformName = "GameCoreScarlett";
                    break;
                default:
                    platformName = buildTargetGroup.ToString();
                    break;
            }

            return $"BuildSettings.{platformName}.Small";
        }

        public static GUIContent GetPlatformIconWithName(BuildTarget buildTarget)
        {
            var iconName = GetPlatformIconName(BuildPipeline.GetBuildTargetGroup(buildTarget));

            return L10n.TextContentWithIcon(Formatting.GetModernBuildTargetName(buildTarget), null, iconName, null);
        }

        public static GUIContent GetIcon(IconType iconType, string tooltip = null)
        {
            switch (iconType)
            {
                // log level icons
                case IconType.Info:
                    if (string.IsNullOrEmpty(tooltip))
                        tooltip = "Info";
                    return L10n.IconContent(k_InfoIconName, tooltip, null);
                case IconType.Warning:
                    if (string.IsNullOrEmpty(tooltip))
                        tooltip = "Warning";
                    return L10n.IconContent(k_WarningIconName, tooltip, null);
                case IconType.Error:
                    if (string.IsNullOrEmpty(tooltip))
                        tooltip = "Error";
                    return L10n.IconContent(k_ErrorIconName, tooltip, null);

                // Severity icons
                case IconType.Critical:
                    if (string.IsNullOrEmpty(tooltip))
                        tooltip = "Critical";
                    if (s_CriticalIcon == null)
                        s_CriticalIcon = LoadIcon(k_CriticalIconName, "d_");
                    return L10n.IconContent(s_CriticalIcon, tooltip, null);
                case IconType.Major:
                    if (string.IsNullOrEmpty(tooltip))
                        tooltip = "Major";
                    if (s_MajorIcon == null)
                        s_MajorIcon = LoadIcon(k_MajorIconName, "d_");
                    return L10n.IconContent(s_MajorIcon, tooltip, null);
                case IconType.Moderate:
                    if (string.IsNullOrEmpty(tooltip))
                        tooltip = "Moderate";
                    if (s_ModerateIcon == null)
                        s_ModerateIcon = LoadIcon(k_ModerateIconName, "d_");
                    return L10n.IconContent(s_ModerateIcon, tooltip, null);
                case IconType.Minor:
                    if (string.IsNullOrEmpty(tooltip))
                        tooltip = "Minor";
                    if (s_MinorIcon == null)
                        s_MinorIcon = LoadIcon(k_MinorIconName, "d_");
                    return L10n.IconContent(s_MinorIcon, tooltip, null);
                case IconType.Ignored:
                    if (string.IsNullOrEmpty(tooltip))
                        tooltip = "Ignored";
                    if (s_IgnoredIcon == null)
                        s_IgnoredIcon = LoadIcon(k_IgnoredIconName, "d_");
                    return L10n.IconContent(s_IgnoredIcon, tooltip, null);

                case IconType.AdditionalAnalysis:
                    if (string.IsNullOrEmpty(tooltip))
                        tooltip = "Not Analyzed";
                    if (s_AdditionalAnalysisIcon == null)
                        s_AdditionalAnalysisIcon = LoadIcon(k_AdditionalAnalysisIconName, "d_");
                    return L10n.IconContent(s_AdditionalAnalysisIcon, tooltip, null);
                case IconType.FoldoutExpanded:
                    if (s_FoldoutExpandedIcon == null)
                        s_FoldoutExpandedIcon = LoadIcon(k_FoldoutExpandedIconName);
                    return L10n.IconContent(s_FoldoutExpandedIcon, null, null);
                case IconType.FoldoutFolded:
                    if (s_FoldoutFoldedIcon == null)
                        s_FoldoutFoldedIcon = LoadIcon(k_FoldoutFoldedIconName);
                    return L10n.IconContent(s_FoldoutFoldedIcon, null, null);

                case IconType.Hierarchy:
                    return L10n.IconContent(k_HierarchyIconName, tooltip, null);
                case IconType.ZoomTool:
                    return L10n.IconContent(k_ZoomToolIconName, tooltip, null);
                case IconType.Fix:
                    return L10n.IconContent(k_FixIconName, tooltip, null);
                case IconType.View:
                    return L10n.IconContent(k_ViewIconName, tooltip, null);
                case IconType.Help:
                    return L10n.IconContent(k_HelpIconName, tooltip, null);
                case IconType.Refresh:
                    return L10n.IconContent(k_RefreshIconName, tooltip, null);
                case IconType.Settings:
                    return L10n.IconContent(k_SettingsIconName, tooltip, null);
                case IconType.Load:
                    return L10n.IconContent(k_LoadIconName, tooltip, null);
                case IconType.Save:
                    return L10n.IconContent(k_SaveIconName, tooltip, null);
                case IconType.Trash:
                    return L10n.IconContent(k_TrashIconName, tooltip, null);
                case IconType.StatusWheel:
                    return GetStatusWheel();
                case IconType.WhiteCheckMark:
                    return L10n.IconContent(k_WhiteCheckMarkIconName, tooltip, null);
                case IconType.GreenCheckMark:
                    return L10n.IconContent(k_GreenCheckMarkIconName, tooltip, null);
            }

            return null;
        }

        public static GUIContent GetIconWithText(IconType iconType, string displayName, string tooltip = null)
        {
            switch (iconType)
            {
                case IconType.Refresh:
                    return L10n.TextContentWithIcon(displayName, tooltip, k_RefreshIconName, null);
            }

            return null;
        }

        public static GUIContent GetLogLevelIcon(LogLevel logLevel, string tooltip = null)
        {
            switch (logLevel)
            {
                case LogLevel.Info:
                    return GetIcon(IconType.Info, tooltip);
                case LogLevel.Warning:
                    return GetIcon(IconType.Warning, tooltip);
                case LogLevel.Error:
                    return GetIcon(IconType.Error, tooltip);
                default:
                    return GetIcon(IconType.Help, tooltip);
            }
        }

        public static GUIContent GetLogLevelIconWithText(LogLevel logLevel)
        {
            switch (logLevel)
            {
                case LogLevel.Info:
                    return L10n.TextContentWithIcon("Info", "Info", k_InfoIconName, null);
                case LogLevel.Warning:
                    return L10n.TextContentWithIcon("Warning", "Warning", k_WarningIconName, null);
                case LogLevel.Error:
                    return L10n.TextContentWithIcon("Error", "Error", k_ErrorIconName, null);
                default:
                    return L10n.TextContentWithIcon("Unknown", MessageType.None, null);
            }
        }

        static readonly Color[] k_DarkSkinSeverityColors =
        [
            new Color(0.6627f, 0.4118f, 0.9059f),   // Critical
            new Color(1.0000f, 0.2196f, 0.2078f),   // Major
            new Color(0.9608f, 0.5059f, 0.0000f),   // Moderate
            new Color(0.3137f, 0.5843f, 0.7922f),   // Minor
            new Color(0.6700f, 0.6700f, 0.6700f)    // Ignored
        ];

        static readonly Color[] k_LightSkinSeverityColors =
        [
            new Color(0.5529f, 0.1059f, 0.8706f),   // Critical
            new Color(0.7020f, 0.1725f, 0.0000f),   // Major
            new Color(0.8431f, 0.4275f, 0.0000f),   // Moderate
            new Color(0.2235f, 0.5373f, 0.7725f),   // Minor
            new Color(0.4300f, 0.4300f, 0.4300f)    // Ignored
        ];

        public static Color[] GetSeverityColors()
        {
            return SharedStyles.IsDarkMode ? k_DarkSkinSeverityColors : k_LightSkinSeverityColors;
        }

        public static GUIContent GetSeverityIcon(Severity severity)
        {
            switch (severity)
            {
                case Severity.Error:
                    return GetIcon(IconType.Error);
                case Severity.Critical:
                    return GetIcon(IconType.Critical);
                case Severity.Major:
                    return GetIcon(IconType.Major);
                case Severity.Moderate:
                case Severity.Default:
                    return GetIcon(IconType.Moderate);
                default:
                    return GetIcon(IconType.Minor);
            }
        }

        public static GUIContent GetSeverityIconWithText(Severity severity)
        {
            switch (severity)
            {
                case Severity.Minor:
                    if (s_MinorIcon == null)
                        s_MinorIcon = LoadIcon(k_MinorIconName);
                    return L10n.TextContentWithIcon("Minor", s_MinorIcon, null);
                case Severity.Moderate:
                case Severity.Default:
                    if (s_ModerateIcon == null)
                        s_ModerateIcon = LoadIcon(k_ModerateIconName);
                    return L10n.TextContentWithIcon("Moderate", s_ModerateIcon, null);
                case Severity.Major:
                    if (s_MajorIcon == null)
                        s_MajorIcon = LoadIcon(k_MajorIconName);
                    return L10n.TextContentWithIcon("Major", s_MajorIcon, null);
                case Severity.Critical:
                    if (s_CriticalIcon == null)
                        s_CriticalIcon = LoadIcon(k_CriticalIconName);
                    return L10n.TextContentWithIcon("Critical", s_CriticalIcon, null);
                case Severity.Error:
                    return L10n.TextContentWithIcon("Error", null, k_ErrorIconName, null);
                default:
                    return L10n.TextContentWithIcon("Unknown", MessageType.None, null);
            }
        }

        static readonly Color[] k_DarkSkinCategoryColors =
        [
            new Color(0.847f, 0.451f, 0.706f),  // Code
            new Color(0.863f, 0.910f, 0.498f),  // Assets
            new Color(0.647f, 0.545f, 0.941f),  // Game Objects
            new Color(0.247f, 0.729f, 0.557f)   // Settings
        ];

        static readonly Color[] k_LightSkinCategoryColors =
        [
            new Color(0.549f, 0.176f, 0.431f),  // Code
            new Color(0.349f, 0.392f, 0.000f),  // Assets
            new Color(0.416f, 0.247f, 0.769f),  // Game Objects
            new Color(0.000f, 0.420f, 0.322f)   // Settings
        ];

        public static Color[] GetCategoryColors()
        {
            return SharedStyles.IsDarkMode ? k_DarkSkinCategoryColors : k_LightSkinCategoryColors;
        }

        public static int GetStatusWheelFrame()
        {
            return (int)Mathf.Repeat(Time.realtimeSinceStartup * 10, 11.99f);
        }

        static GUIContent GetStatusWheel()
        {
            if (s_StatusWheel == null)
            {
                s_StatusWheel = new GUIContent[12];
                for (int i = 0; i < 12; i++)
                    s_StatusWheel[i] = EditorGUIUtility.IconContent("WaitSpin" + i.ToString("00"));
            }

            int frame = GetStatusWheelFrame();
            return s_StatusWheel[frame];
        }

        public static GUIContent GetTextContentWithAssetIcon(string displayName, string assetPath)
        {
            var icon = AssetDatabase.GetCachedIcon(assetPath);
            return L10n.TextContentWithIcon(displayName, assetPath, icon, null);
        }

        static Texture2D LoadIcon(string iconName, string darkModePrefix = "")
        {
            if (SharedStyles.IsDarkMode)
                iconName = darkModePrefix + iconName;
            return EditorResources.Load<Texture2D>($"{ProjectAuditor.s_DataPath}/Icons/{iconName}.png");
        }

        public static Texture2D MakeColorTexture(Color col)
        {
            var pix = new Color[1];
            pix[0] = col;

            var result = new Texture2D(1, 1);
            result.SetPixels(pix);
            result.Apply();

            return result;
        }

        // A quick and dirty way to get a rough width of a string, in comparison to other strings that also get passed to this method.
        // Used to find the widest string in a column. Pass that string to GetWidth_SlowButAccurate to get an actual width that includes kerning.
        public static float EstimateWidth(string text)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            if (s_LetterWidths == null)
                s_LetterWidths = new byte[256];

            var style = GUI.skin.box;
            int totalWidth = 0;
            int len = text.Length;
            for (int i = 0; i < len; ++i)
            {
                var currChar = text[i];
                // Yes, we are crunching a 16-bit Unicode character down to a single byte, and will likely end up with
                // the wrong widths for non-English characters as a result. Why? Because the error will probably be
                // comparatively small, and because we want s_LetterWidths to fit into a cache-friendly 64 bytes rather than
                // a whole 16KB. We're in an extremely hot code path here, and speed is more important than accuracy.
                var charByte = (byte)currChar;
                byte charWidth = s_LetterWidths[charByte];
                if (charWidth == 0)
                {
                    var content = new GUIContent(currChar.ToString());
                    charWidth = (byte)((int)style.CalcSize(content).x);
                    s_LetterWidths[charByte] = charWidth;
                }

                totalWidth += charWidth;
            }

            return totalWidth;
        }

        public static float GetWidth_SlowButAccurate(string text)
        {
            if (s_Style == null)
                s_Style = EditorStyles.label;

            var content = TempContent(text);
            var width = s_Style.CalcSize(content).x;
            return width;
        }

        internal static GUIContent TempContent(string text, string tooltip = null)
        {
            if (s_TempContent == null)
                s_TempContent = new GUIContent();
            s_TempContent.text = text;
            s_TempContent.tooltip = tooltip;
            return s_TempContent;
        }

        public static bool IsInternalDocsLink(string url)
        {
            return url.Contains("docs.unity3d.com", StringComparison.Ordinal);
        }

        // Transforms versionless https://docs.unity3d.com/Manual/... and .../ScriptReference/... URLs to
        // include the current editor version, matching how the rest of the editor constructs help links.
        public static string GetVersionedDocsUrl(string url)
        {
            const string baseUrl = "https://docs.unity3d.com/";
            if (!url.StartsWith(baseUrl, StringComparison.Ordinal))
                return url;

            var path = url.Substring(baseUrl.Length);

            // Leave already-versioned URLs ("6000.0/...") and package URLs ("Packages/...") unchanged.
            if (path.Length > 0 && (char.IsDigit(path[0]) || path.StartsWith("Packages/", StringComparison.Ordinal)))
                return url;

            var version = InternalEditorUtility.GetUnityVersion();
            return $"{baseUrl}{version.Major}.{version.Minor}/Documentation/{path}";
        }

        public static int VersionToInt(string version)
        {
            var parts = version.Split('.');
            return int.Parse(parts[0]) * 100 + int.Parse(parts[1]); // Just any integer that can be used for comparison
        }

        // Compares two package version strings using Semantic Versioning precedence rules
        // (https://semver.org, §11). Crucially, a pre-release version (e.g. "1.0.3-pre.1") has LOWER
        // precedence than its associated release ("1.0.3").
        // Returns -1 if lhs has lower precedence than rhs, 1 if higher, 0 if they are equal.
        public static int CompareVersions(string lhs, string rhs)
        {
            SplitVersion(lhs, out var leftCore, out var leftPreRelease);
            SplitVersion(rhs, out var rightCore, out var rightPreRelease);

            var coreComparison = CompareCoreVersions(leftCore, rightCore);
            if (coreComparison != 0)
                return Math.Sign(coreComparison);

            // Equal core versions: a release outranks a pre-release of the same version.
            var leftHasPreRelease = leftPreRelease.Length > 0;
            var rightHasPreRelease = rightPreRelease.Length > 0;
            if (!leftHasPreRelease && !rightHasPreRelease)
                return 0;
            if (!leftHasPreRelease)
                return 1;
            if (!rightHasPreRelease)
                return -1;

            return Math.Sign(ComparePreRelease(leftPreRelease, rightPreRelease));
        }

        static void SplitVersion(string version, out string core, out string preRelease)
        {
            version = (version ?? string.Empty).Trim();

            // Build metadata ("+...") does not affect precedence, so discard it.
            var plusIndex = version.IndexOf('+');
            if (plusIndex >= 0)
                version = version.Substring(0, plusIndex);

            var dashIndex = version.IndexOf('-');
            if (dashIndex >= 0)
            {
                core = version.Substring(0, dashIndex);
                preRelease = version.Substring(dashIndex + 1);
            }
            else
            {
                core = version;
                preRelease = string.Empty;
            }
        }

        static int CompareCoreVersions(string leftCore, string rightCore)
        {
            var left = leftCore.Split('.');
            var right = rightCore.Split('.');
            var count = Math.Max(left.Length, right.Length);
            for (var i = 0; i < count; i++)
            {
                var leftValue = i < left.Length ? ParseNumericIdentifier(left[i]) : 0;
                var rightValue = i < right.Length ? ParseNumericIdentifier(right[i]) : 0;
                if (leftValue != rightValue)
                    return leftValue < rightValue ? -1 : 1;
            }
            return 0;
        }

        static int ParseNumericIdentifier(string identifier)
        {
            return int.TryParse(identifier, out var value) ? value : 0;
        }

        // Compares dot-separated pre-release identifiers per SemVer §11: numeric identifiers compare
        // numerically and rank below alphanumeric ones, which compare by ASCII order. When all shared
        // identifiers are equal, the version with more identifiers has higher precedence.
        static int ComparePreRelease(string leftPreRelease, string rightPreRelease)
        {
            var left = leftPreRelease.Split('.');
            var right = rightPreRelease.Split('.');
            var count = Math.Min(left.Length, right.Length);
            for (var i = 0; i < count; i++)
            {
                var comparison = ComparePreReleaseIdentifier(left[i], right[i]);
                if (comparison != 0)
                    return comparison;
            }
            return left.Length.CompareTo(right.Length);
        }

        static int ComparePreReleaseIdentifier(string left, string right)
        {
            var leftIsNumeric = int.TryParse(left, out var leftValue);
            var rightIsNumeric = int.TryParse(right, out var rightValue);

            if (leftIsNumeric && rightIsNumeric)
                return leftValue.CompareTo(rightValue);
            if (leftIsNumeric)
                return -1; // numeric identifiers have lower precedence than alphanumeric ones
            if (rightIsNumeric)
                return 1;
            return string.CompareOrdinal(left, right);
        }

        public static void DrawUpgradePopup(ViewStates viewStates)
        {
            int selectedIndex = Array.IndexOf(ObsoleteLibrary.UnityVersions, viewStates.upgradeTargetVersion);
            if (selectedIndex == -1)
            {
                viewStates.upgradeTargetVersion = ObsoleteLibrary.UnityVersions[^1];
                selectedIndex = ObsoleteLibrary.UnityVersions.Length - 1;
            }

            selectedIndex = EditorGUILayout.Popup(selectedIndex, ObsoleteLibrary.UnityVersions, GUILayout.Width(100));
            viewStates.upgradeTargetVersion = ObsoleteLibrary.UnityVersions[selectedIndex];
        }

        public static ISearchView SearchWindow(string providerId, string title, string searchText = "")
        {
            var provider = SearchService.GetProvider(providerId);
            var searchContext = SearchService.CreateContext(provider, searchText);
            var viewState = new SearchViewState(searchContext, SearchViewFlags.TableView) { title = title };
            return SearchService.ShowWindow(viewState);
        }

        public static string ManualUrl
        {
            get
            {
                var versionParts = Application.unityVersion.Split('.');
                return "https://docs.unity.com/en-us/engine/" + versionParts[0] + "." + versionParts[1] +
                    "/manual/analysis/project-auditor";
            }
        }
    }
}
