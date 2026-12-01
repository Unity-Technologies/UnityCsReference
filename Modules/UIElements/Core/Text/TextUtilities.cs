// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using System;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements.UIR;
using UnityEngine.Bindings;

#pragma warning disable CS0618 // TextSettings.defaultFontAsset is obsolete

namespace UnityEngine.UIElements
{
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal static partial class TextUtilities
    {
        [AutoStaticsCleanupOnCodeReload]
        // Editor-side implementation slot: EditorDelegateRegistration.Initialize() runs on every code
        // load and reinstalls it, so the value cleared on reload is back before anything reads it.
        [IgnoreForUAL0015("Editor implementation reinstalled on every code load by EditorDelegateRegistration.Initialize()")]
        public static Func<TextSettings> getEditorTextSettings;
        [AutoStaticsCleanupOnCodeReload]
        private static TextSettings s_TextSettings;

        public static TextSettings textSettings
        {
            get
            {
                if (s_TextSettings == null)
                {
                    s_TextSettings = getEditorTextSettings();
                }

                return s_TextSettings;
            }
        }

        private static Vector2 PostProcessMeasuredSize(TextElement te, Vector2 measuredSize, float width, VisualElement.MeasureMode widthMode, float height, VisualElement.MeasureMode heightMode, float pixelsPerPoint)
        {
            float measuredWidth = measuredSize.x;
            float measuredHeight = measuredSize.y;

            if (widthMode == VisualElement.MeasureMode.Exactly)
            {
                measuredWidth = width;
            }
            else if (widthMode == VisualElement.MeasureMode.AtMost)
            {
                measuredWidth = Mathf.Min(measuredWidth, width);
            }

            if (heightMode == VisualElement.MeasureMode.Exactly)
            {
                measuredHeight = height;
            }
            else if (heightMode == VisualElement.MeasureMode.AtMost)
            {
                measuredHeight = Mathf.Min(measuredHeight, height);
            }

            if (IsAdvancedTextEnabledForElement(te))
                return new Vector2(measuredWidth, measuredHeight);

            float roundedWidth = AlignmentUtils.CeilToPixelGrid(measuredWidth, pixelsPerPoint, 0.0f);
            float roundedHeight = AlignmentUtils.CeilToPixelGrid(measuredHeight, pixelsPerPoint, 0.0f);
            var roundedValues = new Vector2(roundedWidth, roundedHeight);

            te.uitkTextHandle.MeasuredWidth = measuredWidth;
            te.uitkTextHandle.RoundedWidth = roundedWidth;
            te.uitkTextHandle.LastPixelPerPoint = pixelsPerPoint;

            return roundedValues;
        }

        internal static void LogStaticFontAssetError(FontAsset fontAsset)
        {
            Debug.LogError($"Static font assets aren't supported by the Advanced Text Generator. Convert '{fontAsset.faceInfo.familyName}' in the <a openfontassetmigration=\"true\">Font Asset Migration window</a>.");
        }

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static Vector2 MeasureVisualElementTextSize(TextElement te, string textToMeasure, float width, VisualElement.MeasureMode widthMode, float height, VisualElement.MeasureMode heightMode, float? fontsize = null)
        {
            if (!IsFontAssigned(te))
                return new Vector2(float.NaN, float.NaN);

            float pixelsPerPoint = te.panel?.scaledPixelsPerPoint ?? 1.0f;
            if (pixelsPerPoint <= 0)
                return Vector2.zero;

            Vector2 measuredSize = Vector2.zero;
            if (widthMode != VisualElement.MeasureMode.Exactly || heightMode != VisualElement.MeasureMode.Exactly)
            {
                measuredSize = te.uitkTextHandle.ComputeTextSize(textToMeasure, width, widthMode, height, heightMode, fontsize);
            }

            return PostProcessMeasuredSize(te, measuredSize, width, widthMode, height, heightMode, pixelsPerPoint);
        }


        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static Vector2 MeasureVisualElementTextSize(TextElement te, in RenderedText textToMeasure, float width, VisualElement.MeasureMode widthMode, float height, VisualElement.MeasureMode heightMode, float? fontsize = null)
        {
            if (!IsFontAssigned(te))
                return new Vector2(float.NaN, float.NaN);

            float pixelsPerPoint = te.panel?.scaledPixelsPerPoint ?? 1.0f;
            if (pixelsPerPoint <= 0)
                return Vector2.zero;

            Vector2 measuredSize = Vector2.zero;
            if (widthMode != VisualElement.MeasureMode.Exactly || heightMode != VisualElement.MeasureMode.Exactly)
            {
                measuredSize = te.uitkTextHandle.ComputeTextSize(textToMeasure, width, height, fontsize);
            }

            return PostProcessMeasuredSize(te, measuredSize, width, widthMode, height, heightMode, pixelsPerPoint);
        }

        internal static FontAsset GetFontAsset(VisualElement ve)
        {
            var fontAsset = GetFontAssetFromStyle_MainThreadOnly(ve);
            if (fontAsset != null)
                return fontAsset;

            var textSettings = GetTextSettingsFrom(ve);
            if (!Equals(textSettings, null))
                return textSettings.GetFontAsset();

            return null;
        }

        internal static FontAsset GetFontAssetFromStyle_MainThreadOnly(VisualElement ve)
        {
            var fontDefinition = FontDefinition.From(ve.computedStyle.unityFontDefinition);
            if (fontDefinition.fontAsset != null)
                return fontDefinition.fontAsset;

            // Text settings is accessed here but GetCachedFontAsset does not depend on which instance is used.
            var textSettings = GetTextSettingsFrom(ve);
            if (!Equals(fontDefinition.font, null))
                return textSettings.GetCachedFontAsset(fontDefinition.font);

            var font = (Font)Resources.EntityIdToObject(ve.computedStyle.unityFont);
            if (!Equals(font, null))
                return textSettings.GetCachedFontAsset(font);

            return null;
        }

        internal static bool IsFontAssigned(VisualElement ve)
        {
            return ve.computedStyle.unityFont != EntityId.None ||
                   ve.computedStyle.unityFontDefinition != EntityId.None ||
                   GetTextSettingsFrom(ve)?.GetFontAsset() != null;
        }

        internal static TextSettings GetTextSettingsFrom(VisualElement ve)
        {
            if (ve.panel is IRuntimePanel runtimePanel)
            {
                TextSettings result = null;
                var panelSettings = runtimePanel.panelSettings;

                if(panelSettings != null)
                    result = panelSettings.textSettings;

                if(result == null)
                    result = PanelTextSettings.defaultPanelTextSettings;

                return result;
            }

            return getEditorTextSettings();
        }

        internal static bool IsAdvancedTextEnabledForElement(VisualElement ve)
        {
            if (ve == null)
                return true;
            return ve.computedStyle.unityTextGenerator == TextGeneratorType.Advanced;
        }

        internal static TextCoreSettings GetTextCoreSettingsForElement(TextElement te, bool ignoreColors)
        {
            var fontAsset = te.cachedFontAsset;
            if (fontAsset == null)
            {
                var textSettings = TextUtilities.GetTextSettingsFrom(te);
                fontAsset = textSettings.GetFontAsset();
            }
            if (fontAsset == null)
                return new TextCoreSettings();

            var resolvedStyle = te.resolvedStyle;
            ref var computedStyle = ref te.computedStyle;
            TextShadow textShadow = computedStyle.textShadow;

            float factor = TextHandle.ConvertPixelUnitsToTextCoreRelativeUnits(computedStyle.fontSize, fontAsset);

            float outlineWidth = Mathf.Clamp(resolvedStyle.unityTextOutlineWidth * factor, 0.0f, 1.0f);
            float underlaySoftness = Mathf.Clamp(textShadow.blurRadius * factor, 0.0f, 1.0f);

            Vector2 underlayOffset = textShadow.offset * factor;
            float offsetMax = 1.0f - underlaySoftness;
            if (underlayOffset.magnitude > offsetMax)
            {
                // Clamps the offset to the atlas padding capacity
                underlayOffset = underlayOffset.normalized * offsetMax;
            }

            Color faceColor, underlayColor, outlineColor;
            if (ignoreColors)
            {
                faceColor = Color.white;
                underlayColor = Color.white;
                outlineColor = Color.white;
            }
            else
            {
                bool isMultiChannel = ((Texture2D)fontAsset.material.mainTexture).format != TextureFormat.Alpha8;
                faceColor = resolvedStyle.color;
                outlineColor = resolvedStyle.unityTextOutlineColor;
                if (outlineWidth < UIRUtility.k_Epsilon)
                    outlineColor.a = 0.0f;
                underlayColor = textShadow.color;

                if (isMultiChannel)
                {
                    // "Textured" Shader Path
                    // With colored emojis, the render type is "textured"
                    // The TextCore data will be used if the DynamicColor usage hint is set
                    // We don't premultiply but we use the alpha only
                    faceColor = new Color(1, 1, 1, faceColor.a);
                }
                else
                {
                    // "Text" Shader Path
                    // These are only used for SDF, independently of DynamicColor
                    underlayColor.r *= faceColor.a;
                    underlayColor.g *= faceColor.a;
                    underlayColor.b *= faceColor.a;
                    outlineColor.r *= outlineColor.a;
                    outlineColor.g *= outlineColor.a;
                    outlineColor.b *= outlineColor.a;
                }
            }

            return new TextCoreSettings()
            {
                faceColor = faceColor,
                outlineColor = outlineColor,
                outlineWidth = outlineWidth,
                underlayColor = textShadow.color,
                underlayOffset = underlayOffset,
                underlaySoftness = underlaySoftness
            };
        }

        public static TextWrappingMode toTextWrappingMode(this WhiteSpace whiteSpace, bool isSingleLineInputField)
        {
            if (isSingleLineInputField)
            {
                return whiteSpace switch
                {
                    WhiteSpace.Normal or WhiteSpace.NoWrap => TextWrappingMode.NoWrap,
                    WhiteSpace.Pre or WhiteSpace.PreWrap => TextWrappingMode.PreserveWhitespaceNoWrap,
                    _ => TextWrappingMode.NoWrap
                };
            }
            return whiteSpace switch
            {
                WhiteSpace.Normal => TextWrappingMode.Normal,
                WhiteSpace.NoWrap => TextWrappingMode.NoWrap,
                WhiteSpace.PreWrap => TextWrappingMode.PreserveWhitespace,
                WhiteSpace.Pre => TextWrappingMode.PreserveWhitespaceNoWrap,
                _ => TextWrappingMode.Normal
            };
        }

        public static TextCore.TextOverflow toTextCore(this TextOverflow textOverflow, OverflowInternal overflow, TextOverflowPosition position)
        {
            if (textOverflow != TextOverflow.Ellipsis || overflow != OverflowInternal.Hidden)
                return TextCore.TextOverflow.Clip;

            return position switch
            {
                TextOverflowPosition.End => TextCore.TextOverflow.Ellipsis,
                TextOverflowPosition.Start => TextCore.TextOverflow.EllipsisStart,
                TextOverflowPosition.Middle => TextCore.TextOverflow.EllipsisMiddle,
                _ => TextCore.TextOverflow.Clip
            };
        }
    }
}
