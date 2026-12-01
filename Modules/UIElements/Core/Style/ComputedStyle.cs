// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine.Bindings;
using UnityEngine.UIElements.StyleSheets;

namespace UnityEngine.UIElements
{
    [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule", "UnityEngine.UIElementsControlsModule")]
    [StructLayout(LayoutKind.Sequential)]
    internal partial struct ComputedStyle
    {
        public CustomPropertyListRef customProperties => m_CustomProperties;
        public int customPropertiesCount => customProperties.Count;

        public static ComputedStyle Create()
        {
            return InitialStyle.Acquire();
        }

        internal void InvalidateMatchingRulesCache()
        {
            matchingRulesHash = -1;
        }

        // Curved UI: -unity-curvature is a struct property handled by non-generated code
        // (like rotate/scale/translate), so its inline application writes the rare-group field directly.
        // Non-animatable, so no transition handling.
        internal void ApplyStyleCurvature(Curvature value)
        {
            rareData.Write().unityCurvature = value;
        }

        internal void ApplyStyleBoxShadow(BoxShadow value)
        {
            // Rendered like 0, so the resolved style shows 0
            value.blurRadius = Mathf.Max(0, value.blurRadius);
            rareData.Write().boxShadow = value;
        }

        private bool ApplyGlobalKeyword(StylePropertyReader reader, ref ComputedStyle parentStyle)
        {
            if (reader.valueCount == 0)
            {
                ApplyInitialValue(reader);
                return true;
            }

            var handle = reader.GetValue(0).handle;
            if (handle.valueType == StyleValueType.Keyword)
            {
                switch ((StyleValueKeyword)handle.valueIndex)
                {
                    case StyleValueKeyword.Initial:
                        ApplyInitialValue(reader);
                        return true;
                    case StyleValueKeyword.Unset:
                        ApplyUnsetValue(reader, ref parentStyle);
                        return true;
                }
            }

            return false;
        }

        private bool ApplyGlobalKeyword(StylePropertyId id, StyleKeyword keyword, ref ComputedStyle parentStyle)
        {
            if (keyword == StyleKeyword.Initial)
            {
                ApplyInitialValue(id);
                return true;
            }

            return false;
        }

        private void RemoveCustomStyleProperty(StylePropertyReader reader)
        {
            var id = reader.property.customNameId;
            if (id < 0)
                return;

            var name = new UniqueStyleString(id);
            if (customProperties.ContainsKey(name) != true)
                return;

            customProperties.Remove(name);
        }

        private void ApplyCustomStyleProperty(StylePropertyReader reader)
        {
            dpiScaling = reader.dpiScaling;
            if (!m_CustomProperties.IsCreated())
                m_CustomProperties = CustomPropertyList.Create();

            var id = reader.property.customNameId;
            if (id < 0)
                return;

            // Custom property only support one value
            StylePropertyValue customProp = reader.GetValue(0);
            m_CustomProperties[new UniqueStyleString(id)] = customProp;
        }

        private void ApplyAllPropertyInitial()
        {
            CopyFrom(ref InitialStyle.Get());
        }

        public static bool StartAnimationInlineBoxShadow(VisualElement element, ref ComputedStyle computedStyle, StyleBoxShadow boxShadow, int durationMs, int delayMs, Func<float, float> easingCurve)
        {
            var to = boxShadow.keyword == StyleKeyword.Initial ? InitialStyle.boxShadow : boxShadow.value;
            return element.styleAnimation.Start(StylePropertyId.BoxShadow, computedStyle.rareData.Read().boxShadow, to, durationMs, delayMs, easingCurve);
        }

        public static bool StartAnimationInlineTextShadow(VisualElement element, ref ComputedStyle computedStyle, StyleTextShadow textShadow, int durationMs, int delayMs, Func<float, float> easingCurve)
        {
            var to = textShadow.keyword == StyleKeyword.Initial ? InitialStyle.textShadow : textShadow.value;
            return element.styleAnimation.Start(StylePropertyId.TextShadow, computedStyle.inheritedData.Read().textShadow, to, durationMs, delayMs, easingCurve);
        }

        public static bool StartAnimationInlineCursor(VisualElement element, ref ComputedStyle computedStyle, StyleCursor cursor, int durationMs, int delayMs, Func<float, float> easingCurve)
        {
            var to = cursor.keyword == StyleKeyword.Initial ? InitialStyle.Get().rareData.Read().cursor : cursor.value;
            return element.styleAnimation.Start(StylePropertyId.Cursor, computedStyle.rareData.Read().cursor, to, durationMs, delayMs, easingCurve);
        }

        public static bool StartAnimationInlineRotate(VisualElement element, ref ComputedStyle computedStyle, StyleRotate rotate, int durationMs, int delayMs, Func<float, float> easingCurve)
        {
            var to = rotate.keyword == StyleKeyword.Initial ? InitialStyle.rotate : rotate.value;
            var result = element.styleAnimation.Start(StylePropertyId.Rotate, computedStyle.transformData.Read().rotate, to, durationMs, delayMs, easingCurve);

            if (result && (element.usageHints & UsageHints.DynamicTransform) == 0)
            {
                element.usageHints |= UsageHints.DynamicTransform;
            }

            return result;
        }

        public static bool StartAnimationInlineTranslate(VisualElement element, ref ComputedStyle computedStyle, StyleTranslate translate, int durationMs, int delayMs, Func<float, float> easingCurve)
        {
            var to = translate.keyword == StyleKeyword.Initial ? InitialStyle.translate : translate.value;
            var result = element.styleAnimation.Start(StylePropertyId.Translate, computedStyle.transformData.Read().translate, to, durationMs, delayMs, easingCurve);

            if (result && (element.usageHints & UsageHints.DynamicTransform) == 0)
            {
                element.usageHints |= UsageHints.DynamicTransform;
            }

            return result;
        }

        public static bool StartAnimationInlineScale(VisualElement element, ref ComputedStyle computedStyle, StyleScale scale, int durationMs, int delayMs, Func<float, float> easingCurve)
        {
            var to = scale.keyword == StyleKeyword.Initial ? InitialStyle.scale : scale.value;
            var result = element.styleAnimation.Start(StylePropertyId.Scale, computedStyle.transformData.Read().scale, to, durationMs, delayMs, easingCurve);

            if (result && (element.usageHints & UsageHints.DynamicTransform) == 0)
            {
                element.usageHints |= UsageHints.DynamicTransform;
            }

            return result;
        }

        public static bool StartAnimationInlineTransformOrigin(VisualElement element, ref ComputedStyle computedStyle, StyleTransformOrigin transformOrigin, int durationMs, int delayMs, Func<float, float> easingCurve)
        {
            var to = transformOrigin.keyword == StyleKeyword.Initial ? InitialStyle.transformOrigin : transformOrigin.value;
            var result = element.styleAnimation.Start(StylePropertyId.TransformOrigin, computedStyle.transformData.Read().transformOrigin, to, durationMs, delayMs, easingCurve);

            if (result && (element.usageHints & UsageHints.DynamicTransform) == 0)
            {
                element.usageHints |= UsageHints.DynamicTransform;
            }

            return result;
        }

        public static bool StartAnimationInlineBackgroundSize(VisualElement element, ref ComputedStyle computedStyle, StyleBackgroundSize backgroundSize, int durationMs, int delayMs, Func<float, float> easingCurve)
        {
            var to = backgroundSize.keyword == StyleKeyword.Initial ? InitialStyle.backgroundSize : backgroundSize.value;
            return element.styleAnimation.Start(StylePropertyId.BackgroundSize, computedStyle.visualData.Read().backgroundSize, to, durationMs, delayMs, easingCurve);
        }
    }
}
