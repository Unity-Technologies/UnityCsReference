// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Unity.Properties;
using UnityEngine.Bindings;
using UnityEngine.UIElements.StyleSheets;

namespace UnityEngine.UIElements
{
    public partial class VisualElement : ICustomStyle
    {
        internal CustomStyleAccess customStyleAccess => new(this);

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal InlineStyleAccess inlineStyleAccess;
        internal ResolvedStyleAccess resolvedStyleAccess;

        /// <summary>
        /// Sets the style values on a <see cref="VisualElement"/>.
        /// </summary>
        /// <remarks>
        /// The returned style data, computed from USS files or inline styles written to this object
        /// in C#, doesn't represent the fully resolved styles, such as the final height and width of
        /// a VisualElement.
        /// To access these fully resolved styles, use <see cref="resolvedStyle"/>.
        /// </remarks>
        /// <remarks>
        /// For information about how to use this property and all the supported USS properties, refer to the
        /// [[wiki:UIE-apply-styles-with-csharp|Apply styles in C# scripts]] and
        /// [[wiki:UIE-USS-Properties-Reference|USS properties reference]] manual pages.
        /// </remarks>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Set the background color of the element to red.
        /// element.style.backgroundColor = Color.red;
        /// ]]>
        /// </code>
        /// </example>
        /// <remarks>
        /// SA: [[VisualElement.resolvedStyle]], [[VisualElement.customStyle]], [[StyleSheet]]
        /// </remarks>
        [CreateProperty]
        public IStyle style
        {
            get
            {
                if (inlineStyleAccess == null)
                    inlineStyleAccess = new InlineStyleAccess(this);

                return inlineStyleAccess;
            }
        }

        /// <summary>
        /// The final rendered style values of a visual element, as it's rendered in the current frame.(RO)
        /// </summary>
        /// <remarks>
        /// Use @@resolvedStyle@@ to find the actual rendered styling of a [[VisualElement]] in the
        /// current frame, such as style values for width, height, and colors. You can get
        /// the resolved style value of an element to make layout decisions, troubleshoot styling issues,
        /// or ensure visual consistency across different platforms.
        /// </remarks>
        /// <remarks>
        /// The final rendered style is computed from applied classes, inherited styles from ancestors, and
        /// inline styles defined in UXML or C# code. Therefore, the resolved style might be different from what
        /// you set through the [[VisualElement.style]] property, depending on the other styles applied to the element.
        /// </remarks>
        /// <remarks>
        /// To get the resolved style when the geometry changes, register a callback to the [[GeometryChangedEvent]] event.
        /// If the element's geometry remains unchanged, consider adding a [[IVisualElementScheduler|scheduler]] to periodically check the element's
        /// resolved style. You can also poll the value during the [[MonoBehaviour.LateUpdate]] phase at runtime if you have access to MonoBehaviours.
        /// </remarks>
        /// <remarks>
        /// For a list of all the style properties supported by UI Toolkit, refer to [[wiki:UIE-USS-Properties-Reference|USS properties reference]].
        /// </remarks>
        /// <remarks>
        /// For more information about how to use this property and an example of how style changes when layout updates,
        /// refer to [[wiki:UIE-apply-styles-with-csharp|Apply styles in C# scripts]].
        /// </remarks>
        /// <example>
        /// <code lang="cs">
        /// <![CDATA[
        /// // Get the resolved width of the element.
        /// float width = element.resolvedStyle.width;
        /// ]]>
        /// </code>
        /// </example>
        /// <remarks>
        /// SA: [[VisualElement.style]], [[VisualElement.customStyle]]
        /// </remarks>
        [CreateProperty]
        public IResolvedStyle resolvedStyle
        {
            get
            {
                if (resolvedStyleAccess == null)
                    resolvedStyleAccess = new ResolvedStyleAccess(this);

                return resolvedStyleAccess;
            }
        }

        /// <summary>
        /// The custom style properties accessor of a <see cref="VisualElement"/> (RO).
        /// </summary>
        /// <remarks>
        /// To get the custom styles properties of an element, call the <see cref="ICustomStyle.TryGetValue"/>
        /// method to query the returned object of this property.
        /// </remarks>
        /// <remarks>
        /// For more information about how to use this property, refer to the
        /// [[wiki:UIE-get-custom-styles|Get custom styles]] manual page.
        /// </remarks>
        /// <remarks>
        /// For a list of all the supported style properties, refer
        /// to the [[wiki:UIE-USS-Properties-Reference|USS properties reference]] manual page.
        /// </remarks>
        /// <remarks>
        /// SA: [[VisualElement.style]], [[VisualElement.resolvedStyle]]
        /// </remarks>
        public ICustomStyle customStyle => this;

        /// <summary>
        /// Returns a <see cref="VisualElementStyleSheetSet"/> that manipulates style sheets attached to this element.
        /// </summary>
        [CreateProperty(ReadOnly = true)]
        public VisualElementStyleSheetSet styleSheets => new VisualElementStyleSheetSet(this);

        // Absent until the element gets style sheets of its own, which in practice means panel and
        // template roots.
        ref VisualElementStyleSheetsComponent styleSheetsData
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if ((m_Flags & VisualElementFlags.HasStyleSheetsComponent) == 0)
                    return ref NullComponentRef<VisualElementStyleSheetsComponent>();

                return ref GetComponentRefOrNullRef<VisualElementStyleSheetsComponent>();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ref VisualElementStyleSheetsComponent GetOrAddStyleSheetsData()
        {
            ref var data = ref GetOrAddComponent<VisualElementStyleSheetsComponent>();
            m_Flags |= VisualElementFlags.HasStyleSheetsComponent;
            return ref data;
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal List<StyleSheet> styleSheetList
        {
            get
            {
                ref var data = ref styleSheetsData;
                return Unsafe.IsNullRef(ref data) ? null : data.styleSheetList;
            }
            set
            {
                if (value == null && (m_Flags & VisualElementFlags.HasStyleSheetsComponent) == 0)
                    return;

                GetOrAddStyleSheetsData().styleSheetList = value;
            }
        }

        private static readonly Regex s_InternalStyleSheetPath = new Regex("^instanceId:[-0-9]+$", RegexOptions.Compiled);

        [VisibleToOtherModules("UnityEditor.GraphToolkitModule")]
        internal void AddStyleSheetPath(string sheetPath)
        {
            // getting the scaling is impossible when the asset is not in a panel, and this is often the case when loading the assets.
            // instead the scaling of imgui will be used, witch could be anything. It is still better than notting.
            // TODO: fix this at some point.
#pragma warning disable CS0618
            StyleSheet sheetAsset = Panel.LoadResource(sheetPath, typeof(StyleSheet), scaledPixelsPerPoint_noChecks) as StyleSheet;
#pragma warning restore CS0618 // Type or member is obsolete

            if (sheetAsset == null)
            {
                if (!s_InternalStyleSheetPath.IsMatch(sheetPath))
                {
                    Debug.LogWarning(string.Format("Style sheet not found for path \"{0}\"", sheetPath));
                }
                return;
            }

            styleSheets.Add(sheetAsset);
        }

        internal bool HasStyleSheetPath(string sheetPath)
        {
            // getting the scaling is impossible when the asset is not in a panel, and this is often the case when loading the assets.
            // instead the scaling of imgui will be used, witch could be anything. It is still better than notting.
            // TODO: fix this at some point.
#pragma warning disable CS0618
            StyleSheet sheetAsset = Panel.LoadResource(sheetPath, typeof(StyleSheet), scaledPixelsPerPoint_noChecks) as StyleSheet;
#pragma warning restore CS0618 // Type or member is obsolete

            if (sheetAsset == null)
            {
                Debug.LogWarning(string.Format("Style sheet not found for path \"{0}\"", sheetPath));
                return false;
            }

            return styleSheets.Contains(sheetAsset);
        }

        internal void RemoveStyleSheetPath(string sheetPath)
        {
            // getting the scaling is impossible when the asset is not in a panel, and this is often the case when loading the assets.
            // instead the scaling of imgui will be used, witch could be anything. It is still better than notting.
            // TODO: fix this at some point.
#pragma warning disable CS0618
            StyleSheet sheetAsset = Panel.LoadResource(sheetPath, typeof(StyleSheet), scaledPixelsPerPoint_noChecks) as StyleSheet;
#pragma warning restore CS0618 // Type or member is obsolete

            if (sheetAsset == null)
            {
                Debug.LogWarning(string.Format("Style sheet not found for path \"{0}\"", sheetPath));
                return;
            }
            styleSheets.Remove(sheetAsset);
        }

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal StyleFloat ResolveLengthValue(Length length, bool isRow)
        {
            if (length.IsAuto())
                return new StyleFloat(StyleKeyword.Auto);

            if (length.IsNone())
                return new StyleFloat(StyleKeyword.None);

            if (length.unit != LengthUnit.Percent)
                return new StyleFloat(length.value);

            var parent = hierarchy.parent;
            if (parent == null)
                return 0f;

            float parentSize = isRow ? parent.resolvedStyle.width : parent.resolvedStyle.height;
            return length.value * parentSize / 100;
        }

        internal float ResolveGapValue(Length gap, bool isColumnGap)
        {
            var value = gap.value;
            if (gap.unit == LengthUnit.Percent)
            {
                var contentSize = isColumnGap ? contentRect.width : contentRect.height;
                value = value * contentSize / 100;
            }

            return value > 0 ? value : 0;
        }

        internal Vector3 ResolveTranslate()
        {
            var translationOperation = computedStyle.translate;
            float x;
            var x_cache = translationOperation.x;
            if (x_cache.unit == LengthUnit.Percent)
            {
                var width = resolvedStyle.width;
                x = float.IsNaN(width) ? 0 : width * x_cache.value / 100;
            }
            else // we assume unitless or pixel values
            {
                x = x_cache.value;
                x = float.IsNaN(x) ? 0.0f : x;
            }

            float y;
            var y_cache = translationOperation.y;
            if (y_cache.unit == LengthUnit.Percent)
            {
                var height = resolvedStyle.height;
                y = float.IsNaN(height) ? 0 : height * y_cache.value / 100;
            }
            else // we assume unitless or pixel values
            {
                y = y_cache.value;
                y = float.IsNaN(y) ? 0.0f : y;
            }

            float z = translationOperation.z;
            z = float.IsNaN(z) ? 0.0f : z;

            return new Vector3(x, y, z);
        }

        internal Vector3 ResolveTransformOrigin()
        {
            var transformOrigin = computedStyle.transformOrigin;

            float x = float.NaN;
            var x_cache = transformOrigin.x;
            if (x_cache.IsNone())
            {
                var width = resolvedStyle.width;
                x = float.IsNaN(width) ? 0 :  width / 2;
            }
            else if (x_cache.unit == LengthUnit.Percent)
            {
                var width = resolvedStyle.width;
                x = float.IsNaN(width) ? 0 : width * x_cache.value / 100;
            }
            else // we asume unitless or pixel values
            {
                x = x_cache.value;
            }


            float y = float.NaN;
            var y_cache = transformOrigin.y;
            if (y_cache.IsNone())
            {
                var height = resolvedStyle.height;
                y = float.IsNaN(height) ? 0 : height / 2;
            }
            else if (y_cache.unit == LengthUnit.Percent)
            {
                var height = resolvedStyle.height;
                y = float.IsNaN(height) ? 0 : height * y_cache.value  / 100;
            }
            else // we asume unitless or pixel values
            {
                y = y_cache.value;
            }

            float z = transformOrigin.z;

            return new Vector3(x, y, z);
        }

        private Quaternion ResolveRotation()
        {
            var rotate = computedStyle.rotate;
            var axis = rotate.axis;
            if (float.IsNaN(rotate.angle.value) || float.IsNaN(axis.x) || float.IsNaN(axis.y) || float.IsNaN(axis.z))
                rotate = Rotate.Initial();

            return rotate.ToQuaternion();
        }

        private Vector3 ResolveScale()
        {
            Vector3 s = computedStyle.scale.value;
            if (elementPanel is { isFlat: true })
                s.z = 1;

            s = (float.IsNaN(s.x) || float.IsNaN(s.y) || float.IsNaN(s.z)) ? Vector3.one : s;

            return s;
        }

        internal ref struct CustomStyleAccess
        {
            private CustomPropertyListRef m_CustomProperties;
            private float m_DpiScaling;

            public CustomStyleAccess(VisualElement self)
            {
                m_CustomProperties = self.computedStyle.customProperties;
                m_DpiScaling = self.computedStyle.dpiScaling;
            }

            public bool TryGetValue(CustomStyleProperty<float> property, out float value)
            {
                if (TryGetValue(property.nameId, property.name, StyleValueType.Float, out var customProp))
                {
                    if (customProp.sheet.TryReadFloat(customProp.handle, out value))
                        return true;
                }

                value = 0f;
                return false;
            }

            public bool TryGetValue(CustomStyleProperty<int> property, out int value)
            {
                if (TryGetValue(property.nameId, property.name, StyleValueType.Float, out var customProp))
                {
                    if (customProp.sheet.TryReadFloat(customProp.handle, out var tmp))
                    {
                        value = (int)tmp;
                        return true;
                    }
                }

                value = 0;
                return false;
            }

            public bool TryGetValue(CustomStyleProperty<bool> property, out bool value)
            {
                if (property.nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(property.nameId), out var customProp))
                {
                    value = customProp.sheet.ReadKeyword(customProp.handle) == StyleValueKeyword.True;
                    return true;
                }

                value = false;
                return false;
            }

            public bool TryGetValue(CustomStyleProperty<Color> property, out Color value)
            {
                if (property.nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(property.nameId), out var customProp))
                {
                    var handle = customProp.handle;
                    switch (handle.valueType)
                    {
                        case StyleValueType.Enum:
                        case StyleValueType.Color:
                            return customProp.sheet.TryReadColor(customProp.handle, out value);
                        default:
                            LogCustomPropertyWarning(property.name, StyleValueType.Color, customProp);
                            break;
                    }
                }

                value = Color.clear;
                return false;
            }

            public bool TryGetValue(CustomStyleProperty<Length> property, out Length value)
            {
                if (property.nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(property.nameId), out var customProp))
                {
                    var handle = customProp.handle;
                    // A dimension keeps its unit (12px / 50%); a plain number resolves as pixels.
                    if (handle.valueType == StyleValueType.Dimension && customProp.sheet.TryReadDimension(handle, out var dimension))
                    {
                        value = dimension.ToLength();
                        return true;
                    }
                    if (handle.valueType == StyleValueType.Float && customProp.sheet.TryReadFloat(handle, out var number))
                    {
                        value = new Length(number);
                        return true;
                    }
                    LogCustomPropertyWarning(property.name, StyleValueType.Dimension, customProp);
                }

                value = new Length();
                return false;
            }

            public bool TryGetValue<TEnum>(CustomStyleProperty<StyleEnum<TEnum>> property, out StyleEnum<TEnum> value)
                where TEnum : struct, System.Enum
            {
                if (property.nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(property.nameId), out var customProp))
                {
                    var handle = customProp.handle;
                    // An enum is stored as an identifier token (e.g. row-dense); TryReadEnum does the
                    // dash-to-member conversion (row-dense -> RowDense) and the parse.
                    if (handle.valueType == StyleValueType.Enum && customProp.sheet.TryReadEnum<TEnum>(handle, out var enumValue))
                    {
                        value = new StyleEnum<TEnum>(enumValue);
                        return true;
                    }
                    LogCustomPropertyWarning(property.name, StyleValueType.Enum, customProp);
                }

                value = default;
                return false;
            }

            public bool TryGetValue(CustomStyleProperty<Texture2D> property, out Texture2D value)
            {
                if (property.nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(property.nameId), out var customProp))
                {
                    var source = new ImageSource();
                    if (StylePropertyReader.TryGetImageSourceFromValue(customProp, m_DpiScaling, out source) && source.texture != null)
                    {
                        value = source.texture;
                        return true;
                    }
                }

                value = null;
                return false;
            }

            public bool TryGetValue(CustomStyleProperty<Sprite> property, out Sprite value)
            {
                if (property.nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(property.nameId), out var customProp))
                {
                    var source = new ImageSource();
                    if (StylePropertyReader.TryGetImageSourceFromValue(customProp, m_DpiScaling, out source) && source.sprite != null)
                    {
                        value = source.sprite;
                        return true;
                    }
                }

                value = null;
                return false;
            }

            public bool TryGetValue(CustomStyleProperty<VectorImage> property, out VectorImage value)
            {
                if (property.nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(property.nameId), out var customProp))
                {
                    var source = new ImageSource();
                    if (StylePropertyReader.TryGetImageSourceFromValue(customProp, m_DpiScaling, out source) && source.vectorImage != null)
                    {
                        value = source.vectorImage;
                        return true;
                    }
                }

                value = null;
                return false;
            }

            public bool TryGetValue<T>(CustomStyleProperty<T> property, out T value) where T : Object
            {
                if (property.nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(property.nameId), out var customProp))
                {
                    if (customProp.sheet.TryReadAssetReference(customProp.handle, out Object objValue))
                    {
                        value = objValue as T;
                        return value != null;
                    }
                }

                value = null;
                return false;
            }

            public bool TryGetValue(CustomStyleProperty<string> property, out string value)
            {
                if (property.nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(property.nameId), out var customProp))
                {
                    value = customProp.sheet.ReadAsString(customProp.handle);
                    return true;
                }

                value = string.Empty;
                return false;
            }

            private bool TryGetValue(int nameId, string nameForLog, StyleValueType valueType, out StylePropertyValue customProp)
            {
                customProp = new StylePropertyValue();
                if (nameId >= 0 && m_CustomProperties.TryGetValue(new UniqueStyleString(nameId), out customProp))
                {
                    // CustomProperty only support one value
                    var handle = customProp.handle;
                    if (handle.valueType != valueType)
                    {
                        LogCustomPropertyWarning(nameForLog, valueType, customProp);
                        return false;
                    }

                    return true;
                }

                return false;
            }

            private static void LogCustomPropertyWarning(string propertyName, StyleValueType valueType, StylePropertyValue customProp)
            {
                Debug.LogWarning($"Trying to read custom property {propertyName} value as {valueType} while parsed type is {customProp.handle.valueType}");
            }
        }

        bool ICustomStyle.TryGetValue(CustomStyleProperty<float> property, out float value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue(CustomStyleProperty<int> property, out int value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue(CustomStyleProperty<bool> property, out bool value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue(CustomStyleProperty<Color> property, out Color value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue(CustomStyleProperty<Length> property, out Length value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue<TEnum>(CustomStyleProperty<StyleEnum<TEnum>> property, out StyleEnum<TEnum> value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue(CustomStyleProperty<Texture2D> property, out Texture2D value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue(CustomStyleProperty<Sprite> property, out Sprite value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue(CustomStyleProperty<VectorImage> property, out VectorImage value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue<T>(CustomStyleProperty<T> property, out T value) =>
            customStyleAccess.TryGetValue(property, out value);
        bool ICustomStyle.TryGetValue(CustomStyleProperty<string> property, out string value) =>
            customStyleAccess.TryGetValue(property, out value);
    }
}
