// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Experimental;
using UnityEditor.StyleSheets;
using UnityEngine;

namespace Unity.ProjectAuditor.Editor.UI.Framework
{
    internal static partial class SharedStyles
    {
        const int k_RowSize = 22;
        const int k_PaneTopPadding = 20;
        const float k_ToolbarHoverAlpha = 0.06f;

        public const int PanePadding = 28;
        public const int DividerSize = 1;
        public const int SectionSpacing = 8;
        public const int StatusBarPadding = 8;
        public const int DropDownArrowSize = 12;

        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_Foldout;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_BoldLabel;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_IconLabel;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_IconLabelLeft;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_Label;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_LabelRightEllipsis;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_LabelWithRichText;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_LabelWithRichTextGrey;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_LinkLabel;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_TextArea;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_TextAreaCentered;

        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; isProSkin is session-stable so cached value remains valid
        static GUIStyle s_LabelGreyDark;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; isProSkin is session-stable so cached value remains valid
        static GUIStyle s_LabelGreyLight;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_WelcomeTextArea;

        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_MediumTitleLabel;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_LargeLabel;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_DetailsTitleLabel;
        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on domain reload
        static GUIStyle s_DetailsPanel;
        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on domain reload
        static GUIStyle s_ContentPane;
        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on domain reload
        static GUIStyle s_SummaryBox;
        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on domain reload
        static GUIStyle s_TableToolbar;
        [AutoStaticsCleanupOnCodeReload] // Embeds MakeColorTexture Texture2D overlays
        static GUIStyle s_TableToolbarButton;
        [AutoStaticsCleanupOnCodeReload] // Embeds MakeColorTexture Texture2D overlays
        static GUIStyle s_TableToolbarDropDown;
        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_WhiteLargeLabel;

        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on code reload
        static GUIStyle s_RowDark;
        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on code reload
        static GUIStyle s_RowAlternateDark;
        [NoAutoStaticsCleanup] // No embedded Texture2D; pure style settings survive code reload
        static GUIStyle s_RowLight;
        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on code reload
        static GUIStyle s_RowAlternateLight;
        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on code reload
        static GUIStyle s_RowSelected;

        [NoAutoStaticsCleanup] // Background loaded by fixed name via EditorGUIUtility.LoadIcon; survives code reload
        static GUIStyle s_DocumentationButtonDark;
        [NoAutoStaticsCleanup] // Background loaded by fixed name via EditorGUIUtility.LoadIcon; survives code reload
        static GUIStyle s_DocumentationButtonLight;
        [NoAutoStaticsCleanup] // Background loaded from asset database by fixed path; survives code reload
        static GUIStyle s_CopyToClipboardButtonDark;
        [NoAutoStaticsCleanup] // Background loaded from asset database by fixed path; survives code reload
        static GUIStyle s_CopyToClipboardButtonLight;
        [NoAutoStaticsCleanup] // Background loaded from asset database by fixed path; survives code reload
        static GUIStyle s_CopyToClipboardButtonClickedDark;
        [NoAutoStaticsCleanup] // Background loaded from asset database by fixed path; survives code reload
        static GUIStyle s_CopyToClipboardButtonClickedLight;
        [NoAutoStaticsCleanup] // Background loaded from asset database by fixed path; survives code reload
        static GUIStyle s_TabButtonDark;
        [NoAutoStaticsCleanup] // Background loaded from asset database by fixed path; survives code reload
        static GUIStyle s_TabButtonLight;
        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on code reload
        static GUIStyle s_TabBackgroundDark;
        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on code reload
        static GUIStyle s_TabBackgroundLight;

        [NoAutoStaticsCleanup] // Lazily wraps EditorStyles; style survives code reload
        static GUIStyle s_MiniPulldown;
        [NoAutoStaticsCleanup] // No embedded Texture2D; pure style settings survive code reload
        static GUIStyle s_OpenSearchWindowButton;

        [AutoStaticsCleanupOnCodeReload] // Embeds a MakeColorTexture Texture2D which is destroyed on code reload
        public static GUIStyle s_DarkTextBoxBackground;
        [NoAutoStaticsCleanup] // No embedded Texture2D; pure style settings survive code reload
        public static GUIStyle s_LightTextBoxBackground;

        static readonly Color k_TabBottomActiveColor = new Color(0.23f, 0.55f, 0.82f, 1);
        static readonly Color k_TabBottomHoverDarkModeColor = new Color(0.9f, 0.9f, 0.9f, 1);
        static readonly Color k_TabBottomHoverLightModeColor = new Color(0.2f, 0.2f, 0.2f, 1);

        public static bool IsDarkMode => EditorGUIUtility.isProSkin;

        public static Color TabBottomActiveColor => k_TabBottomActiveColor;
        public static Color TabBottomHoverColor =>
            IsDarkMode ? k_TabBottomHoverDarkModeColor : k_TabBottomHoverLightModeColor;

        public static GUIStyle DocumentationButton
        {
            get
            {
                if (IsDarkMode)
                {
                    if (s_DocumentationButtonDark == null)
                    {
                        var normalBackground = EditorGUIUtility.LoadIcon("_Help");

                        s_DocumentationButtonDark = new GUIStyle()
                        {
                            normal = { background = normalBackground, textColor = Color.white },
                            hover = { background = normalBackground, textColor = Color.white },
                            active = { background = normalBackground, textColor = Color.white },
                            margin = new RectOffset(4, 4, 4, 4),
                            alignment = TextAnchor.MiddleCenter
                        };
                    }

                    return s_DocumentationButtonDark;
                }
                else
                {
                    if (s_DocumentationButtonLight == null)
                    {
                        var normalBackground = EditorGUIUtility.LoadIcon("_Help");

                        s_DocumentationButtonLight = new GUIStyle()
                        {
                            normal = { background = normalBackground, textColor = Color.white },
                            hover = { background = normalBackground, textColor = Color.white },
                            active = { background = normalBackground, textColor = Color.white },
                            margin = new RectOffset(4, 4, 4, 4),
                            alignment = TextAnchor.MiddleCenter
                        };
                    }

                    return s_DocumentationButtonLight;
                }
            }
        }

        public static GUIStyle CopyToClipboardButton
        {
            get
            {
                if (IsDarkMode)
                {
                    if (s_CopyToClipboardButtonDark == null)
                    {
                        var normalBackground = EditorResources.Load<Texture2D>("Icons/PackageManager/Dark/Copy.png");

                        s_CopyToClipboardButtonDark = new GUIStyle()
                        {
                            normal = { background = normalBackground, textColor = Color.white },
                            hover = { background = normalBackground, textColor = Color.white },
                            active = { background = normalBackground, textColor = Color.white },
                            margin = new RectOffset(4, 4, 4, 4),
                            alignment = TextAnchor.MiddleCenter
                        };
                    }

                    return s_CopyToClipboardButtonDark;
                }
                else
                {
                    if (s_CopyToClipboardButtonLight == null)
                    {
                        var normalBackground = EditorResources.Load<Texture2D>("Icons/PackageManager/Light/Copy.png");

                        s_CopyToClipboardButtonLight = new GUIStyle()
                        {
                            normal = { background = normalBackground, textColor = Color.white },
                            hover = { background = normalBackground, textColor = Color.white },
                            active = { background = normalBackground, textColor = Color.white },
                            margin = new RectOffset(4, 4, 4, 4),
                            alignment = TextAnchor.MiddleCenter
                        };
                    }

                    return s_CopyToClipboardButtonLight;
                }
            }
        }

        public static GUIStyle CopyToClipboardButtonClicked
        {
            get
            {
                if (IsDarkMode)
                {
                    if (s_CopyToClipboardButtonClickedDark == null)
                    {
                        var activeBackground = EditorResources.Load<Texture2D>("Icons/PackageManager/Dark/Check.png");

                        s_CopyToClipboardButtonClickedDark = new GUIStyle()
                        {
                            normal = { background = activeBackground, textColor = Color.white },
                            hover = { background = activeBackground, textColor = Color.white },
                            active = { background = activeBackground, textColor = Color.white },
                            margin = new RectOffset(4, 4, 4, 4),
                            alignment = TextAnchor.MiddleCenter
                        };
                    }

                    return s_CopyToClipboardButtonClickedDark;
                }
                else
                {
                    if (s_CopyToClipboardButtonClickedLight == null)
                    {
                        var activeBackground = EditorResources.Load<Texture2D>("Icons/PackageManager/Light/Check.png");

                        s_CopyToClipboardButtonClickedLight = new GUIStyle()
                        {
                            normal = { background = activeBackground, textColor = Color.white },
                            hover = { background = activeBackground, textColor = Color.white },
                            active = { background = activeBackground, textColor = Color.white },
                            margin = new RectOffset(4, 4, 4, 4),
                            alignment = TextAnchor.MiddleCenter
                        };
                    }

                    return s_CopyToClipboardButtonClickedLight;
                }
            }
        }

        public static GUIStyle TextBoxBackground
        {
            get
            {
                if (IsDarkMode)
                {
                    if (s_DarkTextBoxBackground == null || s_DarkTextBoxBackground.normal.background == null)
                    {
                        var darkBackgroundTex = Utility.MakeColorTexture(new Color(0.173f, 0.173f, 0.173f, 1));

                        s_DarkTextBoxBackground = new GUIStyle()
                        {
                            normal = { background = darkBackgroundTex },
                            border = new RectOffset(2, 2, 2, 2),
                        };
                    }

                    return s_DarkTextBoxBackground;
                }
                else
                {
                    if (s_LightTextBoxBackground == null)
                    {
                        s_LightTextBoxBackground = new GUIStyle();
                    }

                    return s_LightTextBoxBackground;
                }
            }
        }

        public static GUIStyle TabButton
        {
            get
            {
                if (IsDarkMode)
                {
                    if (s_TabButtonDark == null)
                    {
                        s_TabButtonDark = new GUIStyle()
                        {
                            normal = { textColor = Color.white },
                            hover = { textColor = Color.white },
                            active = { textColor = Color.white },
                            margin = new RectOffset(0, 0, 0, 0),
                            alignment = TextAnchor.MiddleCenter,
                            fontSize = 14
                        };
                    }

                    return s_TabButtonDark;
                }
                else
                {
                    if (s_TabButtonLight == null)
                    {
                        s_TabButtonLight = new GUIStyle()
                        {
                            margin = new RectOffset(0, 0, 0, 0),
                            alignment = TextAnchor.MiddleCenter,
                            fontSize = 14
                        };
                    }

                    return s_TabButtonLight;
                }
            }
        }

        public static GUIStyle TabBackground
        {
            get
            {
                if (IsDarkMode)
                {
                    if (s_TabBackgroundDark == null || s_TabBackgroundDark.normal.background == null)
                    {
                        var darkBackgroundTex = Utility.MakeColorTexture(new Color(0.173f, 0.173f, 0.173f, 1.0f));

                        s_TabBackgroundDark = new GUIStyle()
                        {
                            normal = { background = darkBackgroundTex },
                            margin = new RectOffset(0, 0, 0, 0),
                            border = new RectOffset(0, 0, 0, 0),
                        };
                    }

                    return s_TabBackgroundDark;
                }
                else
                {
                    if (s_TabBackgroundLight == null || s_TabBackgroundLight.normal.background == null)
                    {
                        var lightBackgroundTex = Utility.MakeColorTexture(new Color(0.81f, 0.81f, 0.81f, 1.0f));

                        s_TabBackgroundLight = new GUIStyle()
                        {
                            normal = { background = lightBackgroundTex },
                            margin = new RectOffset(0, 0, 0, 0),
                            border = new RectOffset(0, 0, 0, 0),
                        };
                    }

                    return s_TabBackgroundLight;
                }
            }
        }

        public static GUIStyle Foldout
        {
            get
            {
                if (s_Foldout == null)
                    s_Foldout = new GUIStyle(EditorStyles.foldout)
                    {
                        fontStyle = FontStyle.Bold
                    };
                return s_Foldout;
            }
        }

        public static GUIStyle BoldLabel
        {
            get
            {
                if (s_BoldLabel == null)
                    s_BoldLabel = new GUIStyle(EditorStyles.label)
                    {
                        fontStyle = FontStyle.Bold,
                        wordWrap = false
                    };
                return s_BoldLabel;
            }
        }

        public static GUIStyle IconLabel
        {
            get
            {
                if (s_IconLabel == null)
                    s_IconLabel = new GUIStyle(EditorStyles.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        wordWrap = false
                    };
                return s_IconLabel;
            }
        }

        public static GUIStyle IconLabelLeft
        {
            get
            {
                if (s_IconLabelLeft == null)
                    s_IconLabelLeft = new GUIStyle(EditorStyles.label)
                    {
                        alignment = TextAnchor.MiddleLeft,
                        wordWrap = false
                    };
                return s_IconLabelLeft;
            }
        }

        public static GUIStyle LabelRightEllipsis
        {
            get
            {
                if (s_LabelRightEllipsis == null)
                    s_LabelRightEllipsis = new GUIStyle(Label)
                    {
                        alignment = TextAnchor.MiddleRight,
                        clipping = TextClipping.Ellipsis
                    };
                return s_LabelRightEllipsis;
            }
        }

        public static GUIStyle Label
        {
            get
            {
                if (s_Label == null)
                    s_Label = new GUIStyle(EditorStyles.label)
                    {
                        wordWrap = false
                    };
                return s_Label;
            }
        }

        public static GUIStyle LabelRichText
        {
            get
            {
                if (s_LabelWithRichText == null)
                    s_LabelWithRichText = new GUIStyle(EditorStyles.label)
                    {
                        richText = true
                    };
                return s_LabelWithRichText;
            }
        }

        public static GUIStyle LabelRichTextGrey
        {
            get
            {
                if (s_LabelWithRichTextGrey == null)
                {
                    s_LabelWithRichTextGrey = new GUIStyle(EditorStyles.label) { richText = true };
                    s_LabelWithRichTextGrey.active.textColor = Color.grey;
                    s_LabelWithRichTextGrey.hover.textColor = Color.grey;
                    s_LabelWithRichTextGrey.normal.textColor = Color.grey;
                }
                return s_LabelWithRichTextGrey;
            }
        }

        public static GUIStyle LinkLabel
        {
            get
            {
                if (s_LinkLabel == null)
                    s_LinkLabel = new GUIStyle(GetStyle("LinkLabel"))
                    {
                        alignment = TextAnchor.MiddleLeft
                    };
                return s_LinkLabel;
            }
        }

        public static GUIStyle TextArea
        {
            get
            {
                if (s_TextArea == null)
                {
                    s_TextArea = new GUIStyle(EditorStyles.label);
                    s_TextArea.richText = true;
                    s_TextArea.wordWrap = true;
                    s_TextArea.alignment = TextAnchor.UpperLeft;
                    s_TextArea.focused.textColor = s_TextArea.normal.textColor;
                    s_TextArea.active.textColor = s_TextArea.normal.textColor;
                }

                return s_TextArea;
            }
        }

        public static GUIStyle TextAreaCentered
        {
            get
            {
                if (s_TextAreaCentered == null)
                {
                    s_TextAreaCentered = new GUIStyle(EditorStyles.label);
                    s_TextAreaCentered.richText = true;
                    s_TextAreaCentered.wordWrap = true;
                    s_TextAreaCentered.alignment = TextAnchor.MiddleCenter;
                }

                return s_TextAreaCentered;
            }
        }

        public static GUIStyle LabelGrey
        {
            get
            {
                if (IsDarkMode)
                {
                    if (s_LabelGreyDark == null)
                        s_LabelGreyDark = new GUIStyle(EditorStyles.label)
                        {
                            normal = { textColor = Color.gray6 },
                            wordWrap = false
                        };
                    return s_LabelGreyDark;
                }
                else
                {
                    if (s_LabelGreyLight == null)
                        s_LabelGreyLight = new GUIStyle(EditorStyles.label)
                        {
                            normal = { textColor = Color.gray3 },
                            wordWrap = false
                        };
                    return s_LabelGreyLight;
                }
            }
        }

        public static GUIStyle WelcomeTextArea
        {
            get
            {
                if (s_WelcomeTextArea == null)
                {
                    s_WelcomeTextArea = new GUIStyle(EditorStyles.label);
                    s_WelcomeTextArea.fontSize = 14;
                    s_WelcomeTextArea.richText = true;
                    s_WelcomeTextArea.wordWrap = true;
                    s_WelcomeTextArea.alignment = TextAnchor.MiddleCenter;
                }

                return s_WelcomeTextArea;
            }
        }

        public static GUIStyle MediumTitleLabel
        {
            get
            {
                if (s_MediumTitleLabel == null)
                {
                    s_MediumTitleLabel = new GUIStyle(EditorStyles.boldLabel);
                    s_MediumTitleLabel.fontSize = 20;
                    s_MediumTitleLabel.fixedHeight = 30;
                }
                return s_MediumTitleLabel;
            }
        }

        public static GUIStyle LargeLabel
        {
            get
            {
                if (s_LargeLabel == null)
                {
                    s_LargeLabel = new GUIStyle(EditorStyles.boldLabel);
                    s_LargeLabel.fontSize = 14;
                    s_LargeLabel.fixedHeight = 22;
                }
                return s_LargeLabel;
            }
        }

        public static GUIStyle DetailsTitleLabel
        {
            get
            {
                if (s_DetailsTitleLabel == null)
                {
                    s_DetailsTitleLabel = new GUIStyle(EditorStyles.boldLabel);
                    s_DetailsTitleLabel.fontSize = 14;
                    s_DetailsTitleLabel.wordWrap = true;
                }
                return s_DetailsTitleLabel;
            }
        }

        [NoAutoStaticsCleanup] // theme-defined style value; SVC is self-managing and safe to keep
        static readonly SVC<Color> k_PaneBackgroundColor = new SVC<Color>("--background-panel-secondary");
        [NoAutoStaticsCleanup] // theme-defined style value; SVC is self-managing and safe to keep
        static readonly SVC<Color> k_SidePanelBackgroundColor = new SVC<Color>("--background-panel-primary");
        [NoAutoStaticsCleanup] // theme-defined style value; SVC is self-managing and safe to keep
        static readonly SVC<Color> k_TableHeaderBackgroundColor = new SVC<Color>("--unity-colors-headerbar_column-background");
        [NoAutoStaticsCleanup] // theme-defined style value; SVC is self-managing and safe to keep
        static readonly SVC<Color> k_DividerColor = new SVC<Color>("--border-panel-inset");

        public static Color PaneBackgroundColor => k_PaneBackgroundColor;

        public static Color SidePanelBackgroundColor => k_SidePanelBackgroundColor;

        public static Color TableBackgroundColor => SidePanelBackgroundColor;

        public static Color DetailsPanelBackgroundColor => SidePanelBackgroundColor;

        public static Color SidebarBackgroundColor => SidePanelBackgroundColor;

        public static Color TableHeaderBackgroundColor => k_TableHeaderBackgroundColor;

        public static Color ToolbarHoverColor => new Color(1.0f, 1.0f, 1.0f, k_ToolbarHoverAlpha);

        public static Color DividerColor => k_DividerColor;

        public static GUIStyle TableToolbar
        {
            get
            {
                if (s_TableToolbar == null || s_TableToolbar.normal.background == null)
                {
                    s_TableToolbar = new GUIStyle(EditorStyles.toolbar)
                    {
                        normal =
                        {
                            background = Utility.MakeColorTexture(TableHeaderBackgroundColor),
                            scaledBackgrounds = Array.Empty<Texture2D>()
                        },
                        border = new RectOffset(0, 0, 0, 0),
                        padding = new RectOffset(0, 0, 0, 0),
                        margin = new RectOffset(0, 0, 0, 0)
                    };
                }

                return s_TableToolbar;
            }
        }

        public static GUIStyle TableToolbarButton
        {
            get
            {
                if (s_TableToolbarButton == null || s_TableToolbarButton.hover.background == null)
                    s_TableToolbarButton = CreateTransparentToolbarStyle(EditorStyles.toolbarButton, TextAnchor.MiddleCenter);

                return s_TableToolbarButton;
            }
        }

        public static GUIStyle TableToolbarDropDown
        {
            get
            {
                if (s_TableToolbarDropDown == null || s_TableToolbarDropDown.hover.background == null)
                {
                    s_TableToolbarDropDown = CreateTransparentToolbarStyle(EditorStyles.toolbarDropDown, TextAnchor.MiddleLeft);
                    s_TableToolbarDropDown.padding.right = DropDownArrowSize + 6;
                }

                return s_TableToolbarDropDown;
            }
        }

        static GUIStyle CreateTransparentToolbarStyle(GUIStyle source, TextAnchor alignment)
        {
            var hoverTexture = Utility.MakeColorTexture(ToolbarHoverColor);
            var activeTexture = Utility.MakeColorTexture(new Color(1.0f, 1.0f, 1.0f, 0.12f));

            // Built from GUIStyle.none so none of the source style's backgrounds can be drawn
            var style = new GUIStyle(GUIStyle.none)
            {
                font = source.font,
                fontSize = source.fontSize,
                fontStyle = source.fontStyle,
                alignment = alignment,
                clipping = source.clipping,
                imagePosition = source.imagePosition,
                padding = new RectOffset(source.padding.left, source.padding.right, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                fixedHeight = 0,
                stretchHeight = true,
                normal = { textColor = source.normal.textColor },
                onNormal = { textColor = source.onNormal.textColor, background = activeTexture },
                hover = { textColor = source.hover.textColor, background = hoverTexture },
                onHover = { textColor = source.onHover.textColor, background = activeTexture },
                active = { textColor = source.active.textColor, background = activeTexture },
                onActive = { textColor = source.onActive.textColor, background = activeTexture },
                focused = { textColor = source.focused.textColor },
                onFocused = { textColor = source.onFocused.textColor, background = activeTexture },
            };

            return style;
        }

        public static GUIStyle ContentPane
        {
            get
            {
                if (s_ContentPane == null || s_ContentPane.normal.background == null)
                {
                    s_ContentPane = new GUIStyle(GUIStyle.none)
                    {
                        normal = { background = Utility.MakeColorTexture(PaneBackgroundColor) },
                        padding = new RectOffset(PanePadding, PanePadding, k_PaneTopPadding, 0)
                    };
                }

                return s_ContentPane;
            }
        }

        public static GUIStyle SummaryBox
        {
            get
            {
                if (s_SummaryBox == null || s_SummaryBox.normal.background == null)
                {
                    s_SummaryBox = new GUIStyle(GUIStyle.none)
                    {
                        normal = { background = Utility.MakeColorTexture(DetailsPanelBackgroundColor) },
                        padding = new RectOffset(8, 8, 8, 8),
                        margin = new RectOffset(0, 0, 4, 4)
                    };
                }

                return s_SummaryBox;
            }
        }

        public static GUIStyle DetailsPanel
        {
            get
            {
                if (s_DetailsPanel == null || s_DetailsPanel.normal.background == null)
                {
                    s_DetailsPanel = new GUIStyle(GUIStyle.none)
                    {
                        normal = { background = Utility.MakeColorTexture(DetailsPanelBackgroundColor) },
                        padding = new RectOffset(16 + DividerSize, 16, 16, 16)
                    };
                }

                return s_DetailsPanel;
            }
        }

        public static GUIStyle WhiteLargeLabel
        {
            get
            {
                if (s_WhiteLargeLabel == null)
                {
                    s_WhiteLargeLabel = new GUIStyle(EditorStyles.boldLabel);
                    s_WhiteLargeLabel.fontSize = 14;
                    s_WhiteLargeLabel.fixedHeight = 22;
                    s_WhiteLargeLabel.normal.textColor = Color.white;
                    s_WhiteLargeLabel.hover.textColor = Color.white;
                }
                return s_WhiteLargeLabel;
            }
        }

        static GUIStyle GetStyle(string styleName)
        {
            var s = GUI.skin.FindStyle(styleName);
            if (s == null)
                s = EditorGUIUtility.GetBuiltinSkin(EditorSkin.Inspector).FindStyle(styleName);
            if (s == null)
            {
                Debug.LogError("Missing built-in guistyle " + styleName);
                s = new GUIStyle();
            }
            return s;
        }

        public static GUIStyle Row
        {
            get
            {
                if (IsDarkMode)
                {
                    if (s_RowDark == null || s_RowDark.normal.background == null)
                    {
                        s_RowDark = new GUIStyle(GUIStyle.none)
                        {
                            normal = { background = Utility.MakeColorTexture(new Color(0.22f, 0.22f, 0.22f, 1.0f)) },
                            fixedHeight = k_RowSize
                        };
                    }

                    return s_RowDark;
                }
                else
                {
                    if (s_RowLight == null)
                    {
                        s_RowLight = new GUIStyle(GUIStyle.none)
                        {
                            fixedHeight = k_RowSize
                        };
                    }

                    return s_RowLight;
                }
            }
        }

        public static GUIStyle RowSelected
        {
            get
            {
                if (s_RowSelected == null || s_RowSelected.normal.background == null)
                {
                    var color = IsDarkMode ? new Color(0.17f, 0.36f, 0.53f, 1.0f) : new Color(0.24f, 0.49f, 0.91f, 1.0f);
                    s_RowSelected = new GUIStyle(GUIStyle.none)
                    {
                        normal = { background = Utility.MakeColorTexture(color) },
                        fixedHeight = k_RowSize
                    };
                }

                return s_RowSelected;
            }
        }

        public static GUIStyle RowAlternate
        {
            get
            {
                if (IsDarkMode)
                {
                    if (s_RowAlternateDark == null || s_RowAlternateDark.normal.background == null)
                    {
                        s_RowAlternateDark = new GUIStyle(GUIStyle.none)
                        {
                            normal = { background = Utility.MakeColorTexture(new Color(0.275f, 0.275f, 0.275f, 1.0f)) },
                            fixedHeight = k_RowSize
                        };
                    }

                    return s_RowAlternateDark;
                }
                else
                {
                    if (s_RowAlternateLight == null || s_RowAlternateLight.normal.background == null)
                    {
                        s_RowAlternateLight = new GUIStyle(GUIStyle.none)
                        {
                            normal = { background = Utility.MakeColorTexture(new Color(0.729f, 0.729f, 0.729f, 1.0f)) },
                            fixedHeight = k_RowSize
                        };
                    }

                    return s_RowAlternateLight;
                }
            }
        }


        public static GUIStyle MiniPulldown
        {
            get
            {
                if (s_MiniPulldown == null)
                {
                    s_MiniPulldown = new GUIStyle(EditorStyles.miniPullDown)
                    {
                        alignment = TextAnchor.MiddleCenter,
                    };
                }

                return s_MiniPulldown;
            }
        }

        public static GUIStyle OpenSearchWindowButton
        {
            get
            {
                if (s_OpenSearchWindowButton == null)
                {
                    s_OpenSearchWindowButton = new GUIStyle()
                    {
                        border = new RectOffset(0, 0, 0, 0),
                        padding = new RectOffset(1, 1, 1, 1),
                        alignment = TextAnchor.MiddleCenter
                    };
                }

                return s_OpenSearchWindowButton;
            }
        }
    }
}
