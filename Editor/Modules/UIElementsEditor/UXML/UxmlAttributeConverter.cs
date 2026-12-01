// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEditor.StyleSheets;
using UnityEditor.UIElements.StyleSheets;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Bindings;
using UnityEngine.Pool;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using UnityEngine.UIElements.StyleSheets;
using Cursor = UnityEngine.UIElements.Cursor;
using Object = UnityEngine.Object;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor.UIElements
{
    internal interface IUxmlAttributeConverter
    {
        public object FromString(string value, CreationContext cc);
        public string ToString(object value, VisualTreeAsset visualTreeAsset);
    }

    [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
    internal readonly struct UxmlAttributeConversionResult
    {
        public readonly bool success;
        public readonly string error;
        public readonly Object context;
        public readonly Exception exception;

        public bool hasError => !string.IsNullOrEmpty(error) || exception != null;

        UxmlAttributeConversionResult(bool success, string error = null, Object context = null, Exception exception = null)
        {
            this.success = success;
            this.error = error;
            this.context = context;
            this.exception = exception;
        }

        public string GenerateFullErrorMessage(string attributeName)
        {
            if (!hasError)
                return null;

            var message = error;
            if (exception != null)
                message = string.IsNullOrEmpty(message) ? exception.ToString() : $"{message}\n{exception}";

            return $"{attributeName}: {message}";
        }

        public void DefaultErrorAction()
        {
            if (success || !hasError)
                return;

            if (exception == null)
                Debug.LogError(error, context);
            else if (string.IsNullOrEmpty(error))
                Debug.LogException(exception, context);
            else
                Debug.LogException(new Exception(error, exception), context);
        }

        public static UxmlAttributeConversionResult Success()
            => new(true);

        public static UxmlAttributeConversionResult Failure(string error = null, Object context = null, Exception exception = null) 
            => new(false, error, context, exception);
    }

    [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
    internal static partial class UxmlAttributeConverter
    {
        [AutoStaticsCleanupOnCodeReload]
        // Rebuilt from scratch on every code load by the [OnCodeLoaded] Initialize() scan below, and
        // TryGetConverterType re-adds the derived enum/List/array entries on the next miss.
        [IgnoreForUAL0015("Rebuilt on every code load by [OnCodeLoaded] Initialize() and re-filled on demand")]
        private static Dictionary<Type, Type> s_RegisteredConverterTypes = new();
        [AutoStaticsCleanupOnCodeReload]
        // Holds instances of IUxmlAttributeConverter, an interface user code can implement; clear on
        // reload so a stale converter instance for a changed/removed type doesn't pin the old ALC.
        [IgnoreForUAL0015("Lazy converter cache, re-created on demand by GetOrCreateConverter after cleanup")]
        private static Dictionary<Type, IUxmlAttributeConverter> s_Converters = new();

        // s_RegisteredConverterTypes is cleared on code reload, and the create-on-miss fallback in
        // TryGetConverterType only derives enum/List/array shapes from the entries registered here, so
        // the scan has to re-run on every code load rather than once per static-constructor run.
        [OnCodeLoaded]
        static void Initialize()
        {
            var types = TypeCache.GetTypesDerivedFrom<IUxmlAttributeConverter>();
            foreach (var converterType in types)
            {
                var attributes = converterType.Attributes;
                if ((attributes & TypeAttributes.Abstract) != 0)
                    continue;

                Type conversionType = null;
                var t = converterType;
                while (t.BaseType != null && conversionType == null)
                {
                    t = t.BaseType;
                    if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(UxmlAttributeConverter<>))
                    {
                        conversionType = t.GetGenericArguments()[0];

                        if (conversionType.IsGenericType && conversionType.ContainsGenericParameters)
                            conversionType = conversionType.GetGenericTypeDefinition();
                    }
                }

                // Some converers such as List, Array and Unity Object are invoked manually.
                if (conversionType != null)
                    s_RegisteredConverterTypes[conversionType] = converterType;
            }
        }

        public static UxmlAttributeConversionResult TryConvertFromString(Type type, string value, CreationContext cc, out object result)
        {
            result = default;

            if (TryGetConverter(type, out var converter))
            {
                try
                {
                    result = converter.FromString(value, cc);
                    return UxmlAttributeConversionResult.Success();
                }
                catch (Exception e)
                {
                    return UxmlAttributeConversionResult.Failure($"Failed to convert value '{value}' to type {type.Name}", null, e);
                }
            }

            return UxmlAttributeConversionResult.Failure();
        }

        public static bool TryConvertToString(object value, VisualTreeAsset visualTreeAsset, out string result)
        {
            return TryConvertToString(value.GetType(), value, visualTreeAsset, out result);
        }

        public static bool TryConvertToString<T>(object value, VisualTreeAsset visualTreeAsset, out string result)
        {
            return TryConvertToString(typeof(T), value, visualTreeAsset, out result);
        }

        static bool TryConvertToString(Type type, object value, VisualTreeAsset visualTreeAsset, out string result)
        {
            Assert.IsTrue(type.IsInstanceOfType(value));

            // Handle RuntimeType.
            if (typeof(Type).IsAssignableFrom(type))
                type = typeof(Type);

            if (TryGetConverter(type, out var converter))
            {
                result = converter.ToString(value, visualTreeAsset);
                return true;
            }

            result = default;
            return false;
        }

        public static bool TryGetConverter<T>(out IUxmlAttributeConverter converter)
        {
            return TryGetConverter(typeof(T), out converter);
        }

        internal static string[] SplitListItems<T>(string value)
        {
            if (typeof(T) == typeof(Color) && value.Contains("("))
                return SplitTokens(value, splitOnCommas: true).ToArray();

            if (typeof(T) == typeof(FilterFunction) && value.Contains("("))
                return SplitTokens(value, splitOnCommas: true, splitOnWhitespace: false).ToArray();

            return value.Split(',');
        }

        // Splits on spaces (and optionally commas), except inside parentheses so that rgba(...) stays a single token,
        // and inside quotes so that a url('...') path can hold any character
        internal static List<string> SplitTokens(string value, bool splitOnCommas = false, bool splitOnWhitespace = true)
        {
            var tokens = new List<string>();
            var depth = 0;
            var quote = '\0';
            var start = -1;
            for (var i = 0; i <= value.Length; ++i)
            {
                var c = i < value.Length ? value[i] : ' ';
                if (quote != '\0')
                {
                    if (c == quote)
                        quote = '\0';
                }
                else if (c == '\'' || c == '"')
                    quote = c;
                else if (c == '(')
                    depth++;
                else if (c == ')')
                    depth = Math.Max(0, depth - 1);

                var isSeparator = i == value.Length || (splitOnWhitespace && char.IsWhiteSpace(c)) || (splitOnCommas && c == ',');
                if (isSeparator && depth == 0 && quote == '\0')
                {
                    if (start >= 0)
                        tokens.Add(value.Substring(start, i - start));
                    start = -1;
                }
                else if (start < 0)
                    start = i;
            }
            if (start >= 0)
                tokens.Add(value.Substring(start));
            return tokens;
        }

        public static bool TryGetConverterType(Type type, out Type converterType)
        {
            if (s_RegisteredConverterTypes.TryGetValue(type, out converterType))
                return true;

            if (type.IsEnum)
            {
                converterType = typeof(EnumAttributeConverter<>).MakeGenericType(type);
                s_RegisteredConverterTypes[type] = converterType;
                return true;
            }

            if (type.IsGenericType)
            {
                var genericTypeDefinition = type.GetGenericTypeDefinition();
                if (genericTypeDefinition == typeof(List<>))
                {
                    var genericTypeArgument0 = type.GetGenericArguments()[0];
                    if (HasConverter(genericTypeArgument0))
                    {
                        converterType = typeof(ListAttributeConverter<>).MakeGenericType(genericTypeArgument0);
                        s_RegisteredConverterTypes[type] = converterType;
                        return true;
                    }
                }
                else if (genericTypeDefinition == typeof(StyleList<>))
                {
                    var genericTypeArgument0 = type.GetGenericArguments()[0];
                    if (HasConverter(genericTypeArgument0))
                    {
                        converterType = typeof(StyleListAttributeConverter<>).MakeGenericType(genericTypeArgument0);
                        s_RegisteredConverterTypes[type] = converterType;
                        return true;
                    }
                }
                else if (s_RegisteredConverterTypes.TryGetValue(genericTypeDefinition, out var genericConverterType))
                {
                    // Check for a generic converter type
                    converterType = genericConverterType.MakeGenericType(type.GetGenericArguments());
                    s_RegisteredConverterTypes[type] = converterType;
                    return true;
                }
            }

            if (type.IsArray)
            {
                var elementType = type.GetElementType();
                if (HasConverter(elementType))
                {
                    converterType = typeof(ArrayAttributeConverter<>).MakeGenericType(elementType);
                    s_RegisteredConverterTypes[type] = converterType;
                    return true;
                }
            }

            // Unity object reference
            if (typeof(Object).IsAssignableFrom(type))
            {
                converterType = typeof(UnityObjectConverter<>).MakeGenericType(type);
                s_RegisteredConverterTypes[type] = converterType;
                return true;
            }

            if (type == typeof(TemplateContainer.TemplateUXML))
            {
                converterType = typeof(TemplateContainerConverter);
                s_RegisteredConverterTypes[type] = converterType;
                return true;
            }

            return false;
        }

        public static bool HasConverter(Type type) => TryGetConverterType(type, out _);

        public static bool TryGetConverter(Type type, out IUxmlAttributeConverter converter)
        {
            if (TryGetConverterType(type, out var converterType))
            {
                converter = GetOrCreateConverter(type);
                return true;
            }

            converter = null;
            return false;
        }

        private static IUxmlAttributeConverter GetOrCreateConverter(Type type)
        {
            if (!s_Converters.TryGetValue(type, out var converter))
            {
                Assert.IsTrue(s_RegisteredConverterTypes.ContainsKey(type));
                var converterType = s_RegisteredConverterTypes[type];
                converter = Activator.CreateInstance(converterType) as IUxmlAttributeConverter;
                s_Converters[type] = converter;
            }
            return converter;
        }
    }

    /// <summary>
    /// Converts a UxmlAttribute type to and from a string.
    /// </summary>
    /// <remarks>
    /// Fields marked with <see cref="UxmlAttributeAttribute"/> are represented in UXML by a single string attribute,
    /// however, to properly serialize these attributes, you must declare a UxmlAttributeConverter.
    /// This converter converts the string attribute value into the appropriate data type for the marked field.
    /// Additionally, the data type must be serializable by the Unity serializer and adhere to
    /// the [[wiki:script-serialization-rules|serialization rules]].
    ///
    ///
    /// __Note:__ The following types have native support and you can use them without declaring a UxmlAttributeConverter:
    ///
    ///* bool
    ///* byte
    ///* sbyte
    ///* char
    ///* string
    ///* short
    ///* ushort
    ///* int
    ///* uint
    ///* long
    ///* ulong
    ///* Enum
    ///* float
    ///* double
    ///* Type([[UxmlTypeReferenceAttribute]])
    ///* [[Color]]
    ///* [[Hash128]]
    ///* [[Length]]
    ///* [[Bounds]]
    ///* [[BoundsInt]]
    ///* [[Rect]]
    ///* [[RectInt]]
    ///* [[Vector2]]
    ///* [[Vector2Int]]
    ///* [[Vector3]]
    ///* [[Vector3Int]]
    ///* [[Vector4]]
    ///* [[Gradient]]
    ///* [[AnimationCurve]]
    ///* [[ToggleButtonGroupState]]
    /// </remarks>
    /// <example>
    /// The following example creates a custom control that uses a class instance and a list of class instances as its attributes.
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_MyClassWithData.cs"/>
    /// </example>
    /// <example>
    /// To support the class, declare a converter:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_MyClassWithDataConverter.cs"/>
    /// </example>
    /// <example>
    /// Example UXML:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_MyClassWithDataConverter.uxml"/>
    /// </example>
    /// <example>
    /// You can also use generic attribute converters. However, you must declare the attribute with the generic type. To use a type derived from a generic type, declare a new converter specifically for it.
    /// The following example uses a generic attribute converter and a custom property drawer to create a generic serialized dictionary:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_SerializableDictionary.cs"/>
    /// </example>
    /// <example>
    /// Generic attribute converter:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_SerializableDictionaryConverter.cs"/>
    /// </example>
    /// <example>
    /// Custom property drawer:
    /// <code source="../../../../Modules/UIElements/Tests/UIElementsExamples/Assets/Examples/UxmlAttribute_SerializableDictionaryPropertyDrawer.cs"/>
    /// </example>
    /// <typeparam name="T"></typeparam>
    public abstract class UxmlAttributeConverter<T> : IUxmlAttributeConverter
    {
        /// <summary>
        /// Provides a type converted from a string representation.
        /// </summary>
        /// <remarks>
        /// Returns an instance or value of a type from the string representation.
        /// If the conversion fails, throw an exception with a clear error message
        /// describing the issue. The UXML import process catches and reports the exception.
        /// </remarks>
        /// <param name="value">A string representation of the type.</param>
        /// <returns>Instance of type from the string value.</returns>
        public abstract T FromString(string value);

        /// <summary>
        /// Provides a string representation of a type.
        /// </summary>
        /// <remarks>
        /// Returns a string that represents a type and its values.
        /// </remarks>
        /// <param name="value">The value to be converted into a string.</param>
        /// <returns>A string representation of the type.</returns>
        public virtual string ToString(T value) => Convert.ToString(value, CultureInfo.InvariantCulture);

        string IUxmlAttributeConverter.ToString(object value, VisualTreeAsset visualTreeAsset) => ToString((T)value);
        object IUxmlAttributeConverter.FromString(string value, CreationContext cc) => FromString(value);
    }

    internal class BoolAttributeConverter : UxmlAttributeConverter<bool>
    {
        public override bool FromString(string value) => UxmlUtility.ParseBool(value);

        public override string ToString(bool value) => value ? "true" : "false";
    }

    internal class ByteAttributeConverter : UxmlAttributeConverter<byte>
    {
        public override byte FromString(string value) => UxmlUtility.ParseByte(value);
    }

    internal class SByteAttributeConverter : UxmlAttributeConverter<sbyte>
    {
        public override sbyte FromString(string value) => UxmlUtility.ParseSByte(value);
    }

    internal class ShortAttributeConverter : UxmlAttributeConverter<short>
    {
        public override short FromString(string value) => UxmlUtility.ParseShort(value);
    }

    internal class UShortAttributeConverter : UxmlAttributeConverter<ushort>
    {
        public override ushort FromString(string value) => UxmlUtility.ParseUShort(value);
    }

    internal class IntAttributeConverter : UxmlAttributeConverter<int>
    {
        public override int FromString(string value) => UxmlUtility.ParseInt(value);
    }

    internal class LongAttributeConverter : UxmlAttributeConverter<long>
    {
        public override long FromString(string value) => UxmlUtility.ParseLong(value);
    }

    internal class UnsignedIntAttributeConverter : UxmlAttributeConverter<uint>
    {
        public override uint FromString(string value) => UxmlUtility.ParseUint(value);
    }

    internal class UnsignedLongAttributeConverter : UxmlAttributeConverter<ulong>
    {
        public override ulong FromString(string value) => UxmlUtility.ParseULong(value);
    }

    internal class FloatAttributeConverter : UxmlAttributeConverter<float>
    {
        public override float FromString(string value) => UxmlUtility.ParseFloat(value);
    }

    internal class DoubleAttributeConverter : UxmlAttributeConverter<double>
    {
        public override double FromString(string value) => UxmlUtility.ParseDouble(value);
    }

    internal class EnumAttributeConverter<T> : UxmlAttributeConverter<Enum>
    {
        public override Enum FromString(string value)
        {
            if (!string.IsNullOrEmpty(value))
                return (Enum)Enum.Parse(typeof(T), value, true);
            return default;
        }
    }

    internal class ColorAttributeConverter : UxmlAttributeConverter<Color>
    {
        static readonly Color k_DefaultColor = Color.clear;
        public override Color FromString(string value)
        {
            TryFromString(value, out var color);
            return color;
        }

        // False when the value isn't a color, in which case color is transparent
        public static bool TryFromString(string value, out Color color)
        {
            color = k_DefaultColor;
            if (string.IsNullOrEmpty(value))
                return false;

            if (ColorUtility.TryParseHtmlString(value, out color))
                return true;

            if (StyleSheetColor.TryGetColor(value, out color))
                return true;

            // Use AsSpan and slice directly without allocating a new string
            var spanValue = value.AsSpan();

            // Find the indices of the parentheses
            var startIndex = spanValue.IndexOf('(') + 1;
            var endIndex = spanValue.IndexOf(')');

            if (startIndex <= 0 || endIndex <= 0 || endIndex <= startIndex)
            {
                color = k_DefaultColor;
                return false;
            }

            // Slice the span directly between the parentheses and trim
            var spanStr = spanValue.Slice(startIndex, endIndex - startIndex).Trim();

            Span<float> floatValues = stackalloc float[4]; // Allocating on the stack for up to 4 floats
            var valueCount = UxmlUtility.SplitValues(spanStr, floatValues, ',');

            // Using rgb with 4 values is invalid and using rgba with 3 values is invalid
            if ((spanValue.IndexOf("rgba(", StringComparison.OrdinalIgnoreCase) >= 0 && valueCount != 4) ||
                (spanValue.IndexOf("rgb(", StringComparison.OrdinalIgnoreCase) >= 0 && valueCount != 3))
            {
                color = k_DefaultColor;
                return false;
            }

            // If alpha is outside of the range [0, 1], clamp it
            if (valueCount == 4)
                floatValues[3] = Mathf.Clamp(floatValues[3], 0, 1);

            color = new Color(
                floatValues[0]/255f,
                floatValues[1]/255f,
                floatValues[2]/255f,
                valueCount == 3 ? 1 : floatValues[3]
            );
            return true;
        }

        public override string ToString(Color value)
        {
            return StyleSheetToUss.ToUssString(value);
        }
    }

    internal class Hash128AttributeConverter : UxmlAttributeConverter<Hash128>
    {
        public override Hash128 FromString(string value) => Hash128.Parse(value);
    }

    internal class GUIDAttributeConverter : UxmlAttributeConverter<GUID>
    {
        public override GUID FromString(string value) => new GUID(value);
    }

    internal class TypeAttributeConverter : UxmlAttributeConverter<Type>
    {
        public override Type FromString(string value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                var type = Type.GetType(value, true);
                return type;
            }
            return null;
        }

        public override string ToString(Type value) => UxmlUtility.TypeToString(value);
    }

    internal class StringAttributeConverter : UxmlAttributeConverter<string>
    {
        public override string FromString(string value) => value;
    }

    internal class CharAttributeConverter : UxmlAttributeConverter<char>
    {
        public override char FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
                return default;
            return value[0];
        }
    }

    internal class LengthAttributeConverter : UxmlAttributeConverter<Length>
    {
        public override Length FromString(string value) => Length.ParseString(value);
    }

    internal class LayerMaskConverter : UxmlAttributeConverter<LayerMask>
    {
        public override LayerMask FromString(string value) => UxmlUtility.ParseInt(value);
        public override string ToString(LayerMask lm) => lm.value.ToString();
    }

    internal class RenderingLayerMaskConverter : UxmlAttributeConverter<RenderingLayerMask>
    {
        public override RenderingLayerMask FromString(string value) => UxmlUtility.ParseUint(value);
        public override string ToString(RenderingLayerMask lm) => lm.value.ToString();
    }

    internal class BoundsAttributeConverter : UxmlAttributeConverter<Bounds>
    {
        public override Bounds FromString(string value)
        {
            // Expected format value="cx,cy,cz,sx,sy,sz"
            var items = value.Split(',');
            if (items.Length != 6)
                throw new FormatException("Expected 6 comma-separated values for Bounds");

            return new Bounds(new Vector3(UxmlUtility.ParseFloat(items[0]), UxmlUtility.ParseFloat(items[1]), UxmlUtility.ParseFloat(items[2])),
                new Vector3(UxmlUtility.ParseFloat(items[3]), UxmlUtility.ParseFloat(items[4]), UxmlUtility.ParseFloat(items[5])));
        }

        public override string ToString(Bounds value) => UxmlUtility.ValueToString(value);
    }

    internal class BoundsIntAttributeConverter : UxmlAttributeConverter<BoundsInt>
    {
        public override BoundsInt FromString(string value)
        {
            // Expected format value="px,py,pz,sx,sy,sz"
            var items = value.Split(',');
            if (items.Length != 6)
                throw new FormatException("Expected 6 comma-separated values for Bounds");

            return new BoundsInt(UxmlUtility.ParseInt(items[0]), UxmlUtility.ParseInt(items[1]), UxmlUtility.ParseInt(items[2]),
                UxmlUtility.ParseInt(items[3]), UxmlUtility.ParseInt(items[4]), UxmlUtility.ParseInt(items[5]));
        }

        public override string ToString(BoundsInt value) => UxmlUtility.ValueToString(value);
    }

    internal class RectAttributeConverter : UxmlAttributeConverter<Rect>
    {
        public override Rect FromString(string value)
        {
            // Expected format value="x,y,w,h"
            var items = value.Split(',');
            if (items.Length != 4)
                throw new FormatException("Expected 4 comma-separated values for Rect");

            return new Rect(UxmlUtility.ParseFloat(items[0]), UxmlUtility.ParseFloat(items[1]), UxmlUtility.ParseFloat(items[2]), UxmlUtility.ParseFloat(items[3]));
        }

        public override string ToString(Rect value) => UxmlUtility.ValueToString(value);
    }

    internal class RectIntAttributeConverter : UxmlAttributeConverter<RectInt>
    {
        public override RectInt FromString(string value)
        {
            // Expected format value="x,y,w,h"
            var items = value.Split(',');
            if (items.Length != 4)
                throw new FormatException("Expected 4 comma-separated values for Rect");

            return new RectInt(UxmlUtility.ParseInt(items[0]), UxmlUtility.ParseInt(items[1]), UxmlUtility.ParseInt(items[2]), UxmlUtility.ParseInt(items[3]));
        }

        public override string ToString(RectInt value) => UxmlUtility.ValueToString(value);
    }

    internal class Vector2AttributeConverter : UxmlAttributeConverter<Vector2>
    {
        public override Vector2 FromString(string value)
        {
            // Expected format value="x,y"
            var items = value.Split(',');
            if (items.Length != 2)
                throw new FormatException("Expected 2 comma-separated values for Vector2");

            return new Vector2(UxmlUtility.ParseFloat(items[0]), UxmlUtility.ParseFloat(items[1]));
        }

        public override string ToString(Vector2 value) => UxmlUtility.ValueToString(value);
    }

    internal class Vector2IntAttributeConverter : UxmlAttributeConverter<Vector2Int>
    {
        public override Vector2Int FromString(string value)
        {
            // Expected format value="x,y"
            var items = value.Split(',');
            if (items.Length != 2)
                throw new FormatException("Expected 2 comma-separated values for Vector2");

            return new Vector2Int(UxmlUtility.ParseInt(items[0]), UxmlUtility.ParseInt(items[1]));
        }

        public override string ToString(Vector2Int value) => UxmlUtility.ValueToString(value);
    }

    internal class Vector3AttributeConverter : UxmlAttributeConverter<Vector3>
    {
        public override Vector3 FromString(string value)
        {
            // Expected format value="x,y,z"
            var items = value.Split(',');
            if (items.Length != 3)
                throw new FormatException("Expected 3 comma-separated values for Vector3");

            return new Vector3(UxmlUtility.ParseFloat(items[0]), UxmlUtility.ParseFloat(items[1]), UxmlUtility.ParseFloat(items[2]));
        }

        public override string ToString(Vector3 value) => UxmlUtility.ValueToString(value);
    }

    internal class Vector3IntAttributeConverter : UxmlAttributeConverter<Vector3Int>
    {
        public override Vector3Int FromString(string value)
        {
            // Expected format value="x,y,z"
            var items = value.Split(',');
            if (items.Length != 3)
                throw new FormatException("Expected 3 comma-separated values for Vector3");

            return new Vector3Int(UxmlUtility.ParseInt(items[0]), UxmlUtility.ParseInt(items[1]), UxmlUtility.ParseInt(items[2]));
        }

        public override string ToString(Vector3Int value) => UxmlUtility.ValueToString(value);
    }

    internal class Vector4AttributeConverter : UxmlAttributeConverter<Vector4>
    {
        public override Vector4 FromString(string value)
        {
            // Expected format value="x,y,z,w"
            var items = value.Split(',');
            if (items.Length != 4)
                throw new FormatException("Expected 4 comma-separated values for Vector4");

            return new Vector4(UxmlUtility.ParseFloat(items[0]), UxmlUtility.ParseFloat(items[1]), UxmlUtility.ParseFloat(items[2]), UxmlUtility.ParseFloat(items[3]));
        }

        public override string ToString(Vector4 value) => UxmlUtility.ValueToString(value);
    }

    internal class QuaternionAttributeConverter : UxmlAttributeConverter<Quaternion>
    {
        public override Quaternion FromString(string value)
        {
            // Expected format value="x,y,z", euler angles in degrees
            var items = value.Split(',');
            if (items.Length != 3)
                throw new FormatException("Expected 3 comma-separated euler angles for Quaternion");

            var eulerAngles = new Vector3(UxmlUtility.ParseFloat(items[0]), UxmlUtility.ParseFloat(items[1]), UxmlUtility.ParseFloat(items[2]));
            for (var i = 0; i < 3; i++)
            {
                if (float.IsNaN(eulerAngles[i]) || float.IsInfinity(eulerAngles[i]))
                    throw new FormatException("Expected finite euler angles for Quaternion");
            }

            return Quaternion.Euler(eulerAngles);
        }

        public override string ToString(Quaternion value) => UxmlUtility.ValueToString(value);
    }

    internal class UnityObjectConverter<T> : IUxmlAttributeConverter where T : Object
    {
        public object FromString(string value, CreationContext cc)
        {
            // Optional support for referencing by template alias
            if (typeof(T) == typeof(VisualTreeAsset))
            {
                var vta = cc.visualTreeAsset.ResolveTemplate(value);
                if (vta != null)
                    return vta;
            }

            var asset = cc.visualTreeAsset.GetAsset(value, typeof(T));

            // This lets us handle assets that are "Missing (Type)" in the inspector.
            if (asset?.GetEntityId() == null)
            {
                // When dealing with asset overriddes the asset may not be in the direct visualTreeAsset so we fallback to Asset Database. (UUM-91641)
                var relativePath = AssetDatabase.GetAssetPath(cc.visualTreeAsset);
                var result = URIHelpers.ValidateAssetURL(relativePath, value);

                if (result.resolvedQueryAsset is T resolvedAsset)
                    asset = resolvedAsset;
                else if (result.result == URIValidationResult.OK)
                    asset = AssetDatabase.LoadAssetAtPath<T>(result.resolvedProjectRelativePath);
            }

            return asset;
        }

        public string ToString(object value, VisualTreeAsset visualTreeAsset)
        {
            var obj = value as Object;
            var result = URIHelpers.MakeAssetUri(obj);
            if (visualTreeAsset != null && !string.IsNullOrEmpty(result) && !visualTreeAsset.AssetEntryExists(result, typeof(T)))
                visualTreeAsset.RegisterAssetEntry(result, typeof(T), obj);
            return result;
        }
    }

    /// <summary>
    /// Specialized converter for TemplateContainer which can have an attribute "template" that is either a string or a file reference.
    /// </summary>
    internal class TemplateContainerConverter : IUxmlAttributeConverter
    {
        public object FromString(string value, CreationContext cc)
        {
            var result = new TemplateContainer.TemplateUXML();
            if (UxmlAttributeConverter.TryConvertFromString(typeof(VisualTreeAsset), value, cc, out var asset).success)
                result.templateAsset = asset as VisualTreeAsset;
            result.templateId = value;
            return result;
        }

        public string ToString(object value, VisualTreeAsset visualTreeAsset)
        {
            var templateUxml = (TemplateContainer.TemplateUXML)value;

            if (!string.IsNullOrEmpty(templateUxml.templateId))
                return templateUxml.templateId;
            if (templateUxml.templateAsset != null)
                return UxmlAttributeConverter.TryConvertToString(templateUxml.templateAsset, visualTreeAsset, out var result) ? result : string.Empty;
            return null;
        }
    }

    internal class ListAttributeConverter<T> : IUxmlAttributeConverter
    {
        public object FromString(string value, CreationContext cc)
        {
            if (value == null)
                return null;

            var items = UxmlAttributeConverter.SplitListItems<T>(value);

            if (items.Length <= 0 || !UxmlAttributeConverter.TryGetConverter<T>(out var converter))
                return null;

            // An empty entry is a real value for strings; for any other type it is a stray separator.
            var keepEmptyItems = typeof(T) == typeof(string) && items.Length > 1;

            var result = new List<T>();
            for (var i = 0; i < items.Length; i++)
            {
                var s = items[i].Trim();
                if (s.Length == 0 && !keepEmptyItems)
                    continue;

                var decoded = UxmlUtility.DecodeListItem(s);
                result.Add((T)converter.FromString(decoded, cc));
            }

            return result;
        }

        public string ToString(object value, VisualTreeAsset visualTreeAsset)
        {
            var list = value as IList<T>;
            if (!UxmlAttributeConverter.TryGetConverter<T>(out var converter))
                return string.Empty;

            var sb = StringBuilderPool.Get();
            for (int i = 0; i < list.Count; i++)
            {
                var s = converter.ToString(list[i], visualTreeAsset);
                if (typeof(T) == typeof(Color) && s.Contains("("))
                {
                    sb.Append(s);
                }
                else
                {
                    var encoded = UxmlUtility.EncodeListItem(s);
                    sb.Append(encoded);
                }

                if (i + 1 != list.Count)
                    sb.Append(",");
            }

            var result = sb.ToString();
            StringBuilderPool.Release(sb);
            return result;
        }
    }

    internal class ArrayAttributeConverter<T> : IUxmlAttributeConverter
    {
        [NoAutoStaticsCleanup]
        private static ListAttributeConverter<T> s_ListAttributeConverter;

        public object FromString(string value, CreationContext cc)
        {
            s_ListAttributeConverter ??= new ListAttributeConverter<T>();
            var result = (List<T>)s_ListAttributeConverter.FromString(value, cc);
            return result.ToArray();
        }

        public string ToString(object value, VisualTreeAsset visualTreeAsset)
        {
            var array = value as T[];
            if (!UxmlAttributeConverter.TryGetConverter<T>(out var converter))
                return string.Empty;

            var sb = StringBuilderPool.Get();
            for (int i = 0; i < array.Length; i++)
            {
                var s = converter.ToString(array[i], visualTreeAsset);
                if (typeof(T) == typeof(Color) && s.Contains("("))
                {
                    sb.Append(s);
                }
                else
                {
                    var encoded = UxmlUtility.EncodeListItem(s);
                    sb.Append(encoded);
                }

                if (i + 1 != array.Length)
                    sb.Append(",");
            }

            var result = sb.ToString();
            StringBuilderPool.Release(sb);
            return result;
        }
    }

    internal class AnimationCurveAttributeConverter : UxmlAttributeConverter<AnimationCurve>
    {
        public override AnimationCurve FromString(string value)
        {
            if (value == null)
                throw new ArgumentOutOfRangeException(nameof(value), "Cannot parse a null string to an AnimationCurve.");

            var wrapModesSeparator = value.LastIndexOf("+(", StringComparison.Ordinal);
            if (wrapModesSeparator < 0)
                throw new ArgumentOutOfRangeException(nameof(value), "AnimationCurve does not have the correct format.");

            var keyFramesGroup = value[..wrapModesSeparator].Trim();
            var keyFrameItems = keyFramesGroup.Length == 0 ? Array.Empty<string>() : keyFramesGroup.Split(';');

            using var pool = ListPool<Keyframe>.Get(out var keyFrames);
            foreach (var untrimmedItem in keyFrameItems)
            {
                var item = untrimmedItem.Trim();
                if (item.Length < 2 || item[0] != '{' || item[^1] != '}')
                    throw new ArgumentOutOfRangeException(nameof(value), "AnimationCurve's KeyFrame does not have the correct format.");

                var keyItems = item[1..^1].Split(',');
                if (keyItems.Length < 10)
                    throw new ArgumentOutOfRangeException(nameof(value), "AnimationCurve's KeyFrame does not have enough values.");

                var success = UxmlUtility.TryParseFloat(keyItems[0], out var keyTime);
                success &= UxmlUtility.TryParseFloat(keyItems[1], out var keyValue);
                success &= UxmlUtility.TryParseFloat(keyItems[2], out var inTangent);
                success &= UxmlUtility.TryParseFloat(keyItems[3], out var outTangent);
                success &= UxmlUtility.TryParseFloat(keyItems[4], out var inWeight);
                success &= UxmlUtility.TryParseFloat(keyItems[5], out var outWeight);
                success &= Enum.TryParse<AnimationUtility.TangentMode>(keyItems[6], out var leftTangent);
                success &= Enum.TryParse<AnimationUtility.TangentMode>(keyItems[7], out var rightTangent);
                success &= bool.TryParse(keyItems[8], out var broken);
                success &= Enum.TryParse<WeightedMode>(keyItems[9], out var gradientMode);

                if (!success)
                    throw new ArgumentOutOfRangeException(nameof(value), "AnimationCurve's KeyFrame does not have the correct format.");

                var keyFrame = new Keyframe(keyTime, keyValue, inTangent, outTangent, inWeight, outWeight) { weightedMode = gradientMode };
                AnimationUtility.SetKeyLeftTangentMode(ref keyFrame, leftTangent);
                AnimationUtility.SetKeyRightTangentMode(ref keyFrame, rightTangent);
                AnimationUtility.SetKeyBroken(ref keyFrame, broken);
                keyFrames.Add(keyFrame);
            }

            var wrapModesGroup = value[(wrapModesSeparator + 1)..].Trim();
            var wrapModes = wrapModesGroup.EndsWith(')') ? wrapModesGroup[1..^1].Split(',') : Array.Empty<string>();
            var preWrapMode = default(WrapMode);
            var postWrapMode = default(WrapMode);
            var parsed = wrapModes.Length == 2 &&
                Enum.TryParse(wrapModes[0], out preWrapMode) &&
                Enum.TryParse(wrapModes[1], out postWrapMode);

            if (!parsed)
                throw new ArgumentOutOfRangeException(nameof(value), "AnimationCurve's wrap modes do not have the correct format.");

            return new AnimationCurve(keyFrames.ToArray()) { preWrapMode = preWrapMode, postWrapMode = postWrapMode };
        }

        public override string ToString(AnimationCurve value)
        {
            using var pool = StringBuilderPool.Get(out var sb);
            for (var i = 0; i < value.keys.Length; i++)
            {
                var key = value.keys[i];
                sb.Append($"{{{UxmlUtility.ValueToString(key.time)},");
                sb.Append($"{UxmlUtility.ValueToString(key.value)},");
                sb.Append($"{UxmlUtility.ValueToString(key.inTangent)},");
                sb.Append($"{UxmlUtility.ValueToString(key.outTangent)},");
                sb.Append($"{UxmlUtility.ValueToString(key.inWeight)},");
                sb.Append($"{UxmlUtility.ValueToString(key.outWeight    )},");
                sb.Append($"{AnimationUtility.GetKeyLeftTangentMode(key)},");
                sb.Append($"{AnimationUtility.GetKeyRightTangentMode(key)},");
                sb.Append($"{AnimationUtility.GetKeyBroken(key)},");
                sb.Append($"{key.weightedMode}}}");

                if (i + 1 < value.keys.Length)
                {
                    sb.Append(";");
                }
            }

            sb.Append($"+({value.preWrapMode},{value.postWrapMode})");

            var result = sb.ToString();
            return result;
        }
    }

    internal class GradientAttributeConverter : UxmlAttributeConverter<Gradient>
    {
        public override Gradient FromString(string value)
        {
            if (value == null)
                throw new ArgumentOutOfRangeException(nameof(value), "Cannot parse a null string to a Gradient.");

            var index = value.IndexOf(":", StringComparison.Ordinal);
            if (index == -1)
                throw new ArgumentOutOfRangeException(nameof(value), "Gradient mode does not have the correct format.");

            var mode = value[..index].Trim();
            var keys = value.Remove(0, index + 1);
            var parsedMode = Enum.TryParse<GradientMode>(mode, out var gradientMode);
            if (!parsedMode)
                throw new ArgumentOutOfRangeException(nameof(value), "Gradient mode cannot be parsed correctly.");

            var alphaKeysSeparator = -1;
            var depth = 0;
            for (var i = 0; i < keys.Length; i++)
            {
                var c = keys[i];
                if (c == '{')
                    depth++;
                else if (c == '}' && depth > 0)
                    depth--;
                else if (c == '+' && depth == 0)
                {
                    alphaKeysSeparator = i;
                    break;
                }
            }
            if (alphaKeysSeparator < 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Gradient's keys do not have the correct format.");

            using var poolColor = ListPool<GradientColorKey>.Get(out var gradientColorKeys);
            var colorKeyItems = keys[..alphaKeysSeparator].Split(';');
            foreach (var untrimmedItem in colorKeyItems)
            {
                var item = untrimmedItem.Trim();
                if (item.Length < 2 || item[0] != '{' || item[^1] != '}')
                    throw new ArgumentOutOfRangeException(nameof(value), "Gradient's color key does not have the correct format.");

                // HDR color keys append their exact RGB values after the clamped hex color.
                var colorKeys = item[1..^1].Split(',');
                if (colorKeys.Length != 2 && colorKeys.Length != 5)
                    throw new ArgumentOutOfRangeException(nameof(value), "Gradient's color key does not have the expected number of values.");

                var success = UxmlUtility.TryParseFloat(colorKeys[0], out var time);
                success &= ColorUtility.TryParseHtmlString(colorKeys[1].Trim(), out var color);

                if (colorKeys.Length == 5)
                {
                    success &= UxmlUtility.TryParseFloat(colorKeys[2], out color.r);
                    success &= UxmlUtility.TryParseFloat(colorKeys[3], out color.g);
                    success &= UxmlUtility.TryParseFloat(colorKeys[4], out color.b);
                }

                if (!success)
                    throw new ArgumentOutOfRangeException(nameof(value), "Gradient's color key could not be parsed correctly.");

                gradientColorKeys.Add(new GradientColorKey(color, time));
            }

            using var poolAlpha = ListPool<GradientAlphaKey>.Get(out var gradientAlphaKeys);
            var alphaKeyItems = keys[(alphaKeysSeparator + 1)..].Split(';');
            foreach (var untrimmedItem in alphaKeyItems)
            {
                var item = untrimmedItem.Trim();
                if (item.Length < 2 || item[0] != '{' || item[^1] != '}')
                    throw new ArgumentOutOfRangeException(nameof(value), "Gradient's alpha key does not have the correct format.");

                var alphaKeys = item[1..^1].Split(',');
                if (alphaKeys.Length != 2)
                    throw new ArgumentOutOfRangeException(nameof(value), "Gradient's alpha key does not have the expected number of values.");

                var success = UxmlUtility.TryParseFloat(alphaKeys[0], out var time);
                success &= UxmlUtility.TryParseFloat(alphaKeys[1], out var alpha);

                if (!success)
                    throw new ArgumentOutOfRangeException(nameof(value), "Gradient's alpha key could not be parsed correctly.");

                gradientAlphaKeys.Add(new GradientAlphaKey(alpha, time));
            }

            var gradient = new Gradient { mode = gradientMode};
            gradient.SetKeys(gradientColorKeys.ToArray(), gradientAlphaKeys.ToArray());
            return gradient;
        }

        public override string ToString(Gradient value)
        {
            var sb = StringBuilderPool.Get();
            sb.Append($"{value.mode}:");

            for (var i = 0; i < value.colorKeys.Length; i++)
            {
                var colorKey = value.colorKeys[i];
                var color = colorKey.color;
                sb.Append($"{{{colorKey.time.ToString(CultureInfo.InvariantCulture)},#{ColorUtility.ToHtmlStringRGBA(color)}");
                if (color.maxColorComponent > 1f || color.r < 0f || color.g < 0f || color.b < 0f)
                {
                    sb.Append(',');
                    sb.Append(UxmlUtility.ValueToString(new Vector3(color.r, color.g, color.b)));
                }
                sb.Append("}");

                if (i + 1 != value.colorKeys.Length)
                    sb.Append(";");
            }

            sb.Append("+");

            for (var i = 0; i < value.alphaKeys.Length; i++)
            {
                var colorKey = value.alphaKeys[i];
                var s = $"{{{colorKey.time.ToString(CultureInfo.InvariantCulture)},{colorKey.alpha.ToString(CultureInfo.InvariantCulture)}}}";
                sb.Append(s);

                if (i + 1 != value.alphaKeys.Length)
                    sb.Append(";");
            }

            var result = sb.ToString();
            StringBuilderPool.Release(sb);
            return result;
        }
    }

    internal class ToggleButtonGroupStateAttributeConverter : UxmlAttributeConverter<ToggleButtonGroupState>
    {
        public override ToggleButtonGroupState FromString(string value)
        {
            ulong state = 0;
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] == '0')
                    continue;

                state |= 1UL << (value.Length - 1 - i);
            }

            return new ToggleButtonGroupState(state, value.Length);
        }

        public override string ToString(ToggleButtonGroupState value)
        {
            return value.ToString();
        }
    }

    internal class AngleAttributeConverter : UxmlAttributeConverter<Angle>
    {
        public override Angle FromString(string value) => UxmlUtility.ParseAngle(value);

        public override string ToString(Angle value) => value.ToString();
    }

    internal class BackgroundAttributeConverter : UxmlAttributeConverter<Background>
    {
        public override Background FromString(string value)
        {
            if (value.AsSpan().Trim().Equals("none", StringComparison.OrdinalIgnoreCase))
                return new Background();

            var assetPath = Path.GetFileNameWithoutExtension(value);
            var response = URIHelpers.ValidateAssetURL(assetPath, value);
            if (response.result == URIValidationResult.OK && response.resolvedQueryAsset !=null)
            {
                return Background.FromObject(response.resolvedQueryAsset);
            }
            return new Background();
        }

        public override string ToString(Background value)
        {
            var image = value.GetSelectedImage();
            if (image != null)
                return URIHelpers.MakeAssetUri(image);
            return "none";
        }
    }

    // Stub — gradients aren't authored from UXML; converter exists only to silence codegen.
    internal class BackgroundGradientAttributeConverter : UxmlAttributeConverter<BackgroundGradient>
    {
        public override BackgroundGradient FromString(string value) => default;
        public override string ToString(BackgroundGradient value) => string.Empty;
    }

    internal class BackgroundPositionAttributeConverter : UxmlAttributeConverter<BackgroundPosition>
    {
        public override BackgroundPosition FromString(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return BackgroundPosition.Initial();

            var span = value.AsSpan().Trim();

            var firstSpace = span.IndexOf(' ');
            if (firstSpace == -1)
            {
                // Only one part
                var part = span;
                return char.IsLetter(part[0])
                    ? new BackgroundPosition(Enum.TryParse<BackgroundPositionKeyword>(part.ToString(), true, out var k) ? k : BackgroundPositionKeyword.Center)
                    : new BackgroundPosition(BackgroundPositionKeyword.Center, Length.ParseString(part.ToString()));
            }

            var part1 = span.Slice(0, firstSpace).Trim();
            var part2 = span.Slice(firstSpace + 1).Trim();

            // Check if there's a third part
            if (part2.IndexOf(' ') != -1)
                return BackgroundPosition.Initial();

            if (char.IsLetter(part1[0]))
            {
                if (Enum.TryParse<BackgroundPositionKeyword>(part1.ToString(), true, out var keyword))
                    return new BackgroundPosition(keyword, Length.ParseString(part2.ToString()));
                else
                    return BackgroundPosition.Initial();
            }

            // If first part is not a keyword, treat as Length
            return new BackgroundPosition(BackgroundPositionKeyword.Center, Length.ParseString(part1.ToString()));
        }

        public override string ToString(BackgroundPosition value)
        {
            // Following the syntax: "[ [ left | center | right | top | bottom | <length-percentage> ]
            // | [ left | center | right | <length-percentage> ] [ top | center | bottom | <length-percentage> ]
            // | [ center | [ left | right ] <length-percentage>? ] && [ center | [ top | bottom ] <length-percentage>? ] ]"
            var keywordString = value.keyword.ToString().ToLower();
            var offsetString = value.offset.ToString();

            return offsetString != "0" ? $"{keywordString} {offsetString}" : keywordString;
        }
    }

    internal class BackgroundRepeatAttributeConverter : UxmlAttributeConverter<BackgroundRepeat>
    {
        static readonly string s_RepeatXKebabCase = RepeatXY.RepeatX.ToString().ToKebabCase().ToLowerInvariant();
        static readonly string s_RepeatYKebabCase = RepeatXY.RepeatY.ToString().ToKebabCase().ToLowerInvariant();

        public override BackgroundRepeat FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return BackgroundRepeat.Initial();
            }

            var parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            var backgroundRepeat = BackgroundRepeat.Initial();

            if (parts.Length == 1)
            {
                if (Enum.TryParse<RepeatXY>(parts[0].ToCamelCase(), true, out var repeatXY))
                {
                    if (repeatXY == RepeatXY.RepeatX)
                    {
                        backgroundRepeat.x = Repeat.Repeat;
                        backgroundRepeat.y = Repeat.NoRepeat;
                    }
                    else if (repeatXY == RepeatXY.RepeatY)
                    {
                        backgroundRepeat.x = Repeat.NoRepeat;
                        backgroundRepeat.y = Repeat.Repeat;
                    }
                }
                else
                {
                    Enum.TryParse(parts[0].Replace("-", ""), true, out backgroundRepeat.x);
                    backgroundRepeat.y = backgroundRepeat.x;
                }
            }
            else
            {
                if (Enum.TryParse<Repeat>(parts[0].Replace("-", ""), true, out var x) && Enum.TryParse<Repeat>(parts[1].Replace("-", ""), true, out var y))
                {
                    backgroundRepeat.x = x;
                    backgroundRepeat.y = y;
                }
                else
                {
                    return BackgroundRepeat.Initial();
                }
            }

            return backgroundRepeat;
        }

        public override string ToString(BackgroundRepeat value)
        {
            // Following the syntax: "repeat-x | repeat-y | [ repeat | space | round | no-repeat ]{1,2}"
            // Check for repeat-x
            if (value.x == Repeat.Repeat && value.y == Repeat.NoRepeat)
                return s_RepeatXKebabCase;

            // Check for repeat-y
            if (value.y == Repeat.Repeat && value.x == Repeat.NoRepeat)
                return s_RepeatYKebabCase;

            // Check for single value
            if (value.x == value.y)
                return value.x.ToString().ToKebabCase().ToLowerInvariant();

            return $"{value.x.ToString().ToKebabCase().ToLowerInvariant()} {value.y.ToString().ToKebabCase().ToLowerInvariant()}";
        }
    }

    internal class BackgroundSizeAttributeConverter : UxmlAttributeConverter<BackgroundSize>
    {
        public override BackgroundSize FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return BackgroundSize.Initial();
            }

            var parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            var backgroundSize = BackgroundSize.Initial();

            if (parts.Length == 1)
            {
                if (char.IsLetter(parts[0][0]))
                {
                    if (parts[0].AsSpan().Trim().Equals("none", StringComparison.OrdinalIgnoreCase))
                    {
                        backgroundSize.x = Length.Auto();
                        backgroundSize.y = Length.Auto();
                    }
                    else if (Enum.TryParse<BackgroundSizeType>(parts[0], true, out var sizeType))
                    {
                        backgroundSize.sizeType = sizeType;
                    }
                    else
                    {
                        // Invalid value
                        return backgroundSize;
                    }
                }
                else
                {
                    backgroundSize.x = Length.ParseString(parts[0]);
                    backgroundSize.y = Length.Auto();
                }
            }
            else if (parts.Length == 2)
            {
                backgroundSize.x = parts[0].AsSpan().Trim().Equals("auto", StringComparison.OrdinalIgnoreCase) ? Length.Auto() : Length.ParseString(parts[0]);
                backgroundSize.y = parts[1].AsSpan().Trim().Equals("auto", StringComparison.OrdinalIgnoreCase) ? Length.Auto() : Length.ParseString(parts[1]);
            }

            return backgroundSize;
        }

        public override string ToString(BackgroundSize value)
        {
           // Following the syntax: "[ <length-percentage> | auto ]{1,2} | cover | contain"
           if (value.sizeType != BackgroundSizeType.Length)
               return value.sizeType.ToString().ToLowerInvariant();

           return value.y == Length.Auto() ? value.x.ToString() : $"{value.x} {value.y}";
        }
    }

    internal class CursorAttributeConverter : UxmlAttributeConverter<Cursor>
    {
        public override Cursor FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return new Cursor();
            }

            var parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            var cursor = new Cursor();

            switch (parts.Length)
            {
                case 3:
                {
                    var x = UxmlUtility.ParseFloat(parts[1]);
                    var y = UxmlUtility.ParseFloat(parts[2]);

                    cursor.hotspot = new Vector2(x, y);
                    goto case 1; // Go parse the texture
                }
                case 1:
                {
                    if (Enum.TryParse<MouseCursor>(parts[0], true, out var cursorId))
                    {
                        cursor.defaultCursorId = (int)cursorId;
                        return cursor;
                    }

                    var assetPath = Path.GetFileNameWithoutExtension(parts[0]);
                    var response = URIHelpers.ValidateAssetURL(assetPath, parts[0]);
                    if (response.result == URIValidationResult.OK && response.resolvedQueryAsset is Texture2D tex)
                    {
                        cursor.texture = tex;
                        return cursor;
                    }

                    break;
                }
            }

            return new Cursor();
        }

        public override string ToString(Cursor value)
        {
            // Following the syntax of: "[ [ <resource> | <url> ] [ <integer> <integer> ]? ] | [ arrow | text | resize-vertical | resize-horizontal | link | slide-arrow | resize-up-right | resize-up-left | move-arrow | rotate-arrow | scale-arrow | arrow-plus | arrow-minus | pan | orbit | zoom | fps | split-resize-up-down | split-resize-left-right | not-allowed ]"
            if (value.defaultCursorId != 0)
            {
                return ((MouseCursor)value.defaultCursorId).ToString();
            }

            var path = URIHelpers.MakeAssetUri(value.texture);

            return value.hotspot != Vector2.zero ? FormattableString.Invariant($"{path} {value.hotspot.x} {value.hotspot.y}") : path;
        }
    }

    internal class FilterFunctionAttributeConverter : UxmlAttributeConverter<FilterFunction>
    {
        const string k_CustomFilterName = StyleValueFunctionExtension.k_CustomFilter;

        public override FilterFunction FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
                return new FilterFunction();

            value = value.Trim();
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
                return new FilterFunction(FilterFunctionType.None);

            var openParenIndex = value.IndexOf('(');
            if (openParenIndex == -1)
                return new FilterFunction();

            var closeParenIndex = value.LastIndexOf(')');
            if (closeParenIndex == -1 || closeParenIndex <= openParenIndex)
                return new FilterFunction();

            var functionName = value.Substring(0, openParenIndex).Trim().ToLower();
            var argsString = value.Substring(openParenIndex + 1, closeParenIndex - openParenIndex - 1).Trim();

            if (functionName == k_CustomFilterName)
                return ParseCustomFilter(argsString);

            FilterFunctionType functionType = functionName switch
            {
                "tint" => FilterFunctionType.Tint,
                "opacity" => FilterFunctionType.Opacity,
                "invert" => FilterFunctionType.Invert,
                "grayscale" => FilterFunctionType.Grayscale,
                "sepia" => FilterFunctionType.Sepia,
                "blur" => FilterFunctionType.Blur,
                "contrast" => FilterFunctionType.Contrast,
                "hue-rotate" => FilterFunctionType.HueRotate,
                "drop-shadow" => FilterFunctionType.DropShadow,
                _ => FilterFunctionType.None
            };

            if (functionType == FilterFunctionType.None)
                return new FilterFunction();

            var filterFunction = new FilterFunction(functionType);

            if (string.IsNullOrEmpty(argsString))
                return filterFunction;

            var args = UxmlAttributeConverter.SplitTokens(argsString, splitOnCommas: true);
            AddParameters(ref filterFunction, args, 0);
            return filterFunction;
        }

        static FilterFunction ParseCustomFilter(string argsString)
        {
            var args = UxmlAttributeConverter.SplitTokens(argsString, splitOnCommas: true);
            if (args.Count == 0 || !TryResolveFilterDefinition(args[0], out var definition))
                return new FilterFunction();

            var filterFunction = new FilterFunction(definition);
            AddParameters(ref filterFunction, args, 1);
            return filterFunction;
        }

        static bool TryResolveFilterDefinition(string token, out FilterFunctionDefinition definition)
        {
            var uri = token.Trim();
            if (uri.StartsWith("url(", StringComparison.OrdinalIgnoreCase) && uri.EndsWith(")"))
                uri = uri[4..^1].Trim();
            if (uri.Length >= 2 && (uri[0] == '\'' || uri[0] == '"') && uri[^1] == uri[0])
                uri = uri[1..^1];

            var response = URIHelpers.ValidateAssetURL(Path.GetFileNameWithoutExtension(uri), uri);
            if (response.result != URIValidationResult.OK)
            {
                definition = null;
                return false;
            }

            definition = response.resolvedQueryAsset as FilterFunctionDefinition;
            if (definition == null)
                definition = AssetDatabase.LoadAssetAtPath<FilterFunctionDefinition>(response.resolvedProjectRelativePath);
            return definition != null;
        }

        static void AddParameters(ref FilterFunction filterFunction, List<string> args, int startIndex)
        {
            for (var i = startIndex; i < args.Count; i++)
            {
                var trimmedArg = args[i].Trim();
                if (string.IsNullOrEmpty(trimmedArg))
                    continue;

                if (ColorAttributeConverter.TryFromString(trimmedArg, out var colorValue))
                {
                    filterFunction.AddParameter(new FilterParameter(colorValue));
                }
                else if (TryParseFloatParameter(trimmedArg, out var floatParameter))
                {
                    filterFunction.AddParameter(floatParameter);
                }
            }
        }

        static bool TryParseFloatParameter(string value, out FilterParameter result)
        {
            result = default;
            if (UxmlUtility.TryParseFloat(value, out var unitlessValue))
            {
                result = new FilterParameter(unitlessValue);
                return true;
            }

            var unitStart = value.Length;
            while (unitStart > 0 && (char.IsLetter(value[unitStart - 1]) || value[unitStart - 1] == '%'))
                unitStart--;

            if (unitStart == 0 || unitStart == value.Length || !UxmlUtility.TryParseFloat(value[..unitStart], out var number))
                return false;

            var unitString = value[unitStart..];
            for (var unit = Dimension.Unit.Pixel; unit <= Dimension.Unit.Fraction; unit++)
            {
                if (string.Equals(StyleSheetUtility.GetDimensionUnitExportString(unit), unitString, StringComparison.OrdinalIgnoreCase))
                {
                    result = new FilterParameter(StyleProperty.ConvertDimensionToFilterFloat(new Dimension(number, unit)), unit);
                    return true;
                }
            }

            return false;
        }

        public override string ToString(FilterFunction value)
        {
            var customDefinition = value.customDefinition;
            var isPersistentCustomFilter = customDefinition != null && AssetDatabase.Contains(customDefinition);
            var def = value.GetDefinition();
            if (!isPersistentCustomFilter && (def == null || string.IsNullOrEmpty(def.filterName)))
            {
                if (value.type == FilterFunctionType.None)
                    return "none";
                return string.Empty;
            }

            var sb = StringBuilderPool.Get();
            if (isPersistentCustomFilter)
            {
                sb.Append(k_CustomFilterName);
                sb.Append("(url('");
                sb.Append(URIHelpers.MakeAssetUri(customDefinition));
                sb.Append("')");
            }
            else
            {
                sb.Append(def.filterName);
                sb.Append("(");
            }

            for (int i = 0; i < value.parameterCount; i++)
            {
                if (i > 0 || isPersistentCustomFilter)
                    sb.Append(" ");

                var param = value.GetParameter(i);
                if (param.type == FilterParameterType.Color)
                {
                    sb.Append(StyleSheetToUss.ToUssString(param.colorValue));
                }
                else if (param.unit != Dimension.Unit.Unitless)
                {
                    sb.Append(StyleProperty.ConvertFilterFloatToDimension(param.floatValue, param.unit).ToString());
                }
                else
                {
                    sb.Append(param.floatValue.ToString(CultureInfo.InvariantCulture));
                }
            }

            sb.Append(")");

            var result = sb.ToString();
            StringBuilderPool.Release(sb);
            return result;
        }
    }

    // CSS Grid: lets StyleList<GridTrackSize> (grid-template/auto columns/rows) serialize
    // in UXML via the generic StyleList converter, which delegates to this element converter.
    internal class GridTrackSizeAttributeConverter : UxmlAttributeConverter<GridTrackSize>
    {
        public override GridTrackSize FromString(string value) => GridTrackSize.Parse(value);
        public override string ToString(GridTrackSize value) => value.ToString();
    }

    // CSS Grid. A grid-line placement (auto | <line> | span <n>) for grid-column/row-start/end.
    internal class GridLineAttributeConverter : UxmlAttributeConverter<GridLine>
    {
        public override GridLine FromString(string value) => GridLine.TryParse(value, out var v) ? v : GridLine.Auto;
        public override string ToString(GridLine value) => value.ToString();
    }

    internal class StyleGridLineAttributeConverter : UxmlAttributeConverter<StyleGridLine>
    {
        public override StyleGridLine FromString(string value) => new StyleGridLine(GridLine.TryParse(value, out var v) ? v : GridLine.Auto);
        public override string ToString(StyleGridLine value) => value.ToString();
    }


    internal class FontAttributeConverter : UxmlAttributeConverter<Font>
    {
        public override Font FromString(string value)
        {
            if (string.IsNullOrEmpty(value) || value.AsSpan().Trim().Equals("none", StringComparison.OrdinalIgnoreCase))
                return default;

            var assetPath = Path.GetFileNameWithoutExtension(value);
            var response = URIHelpers.ValidateAssetURL(assetPath, value);
            if (response.result == URIValidationResult.OK && response.resolvedQueryAsset is Font font)
            {
                return font;
            }

            return null;
        }

        public override string ToString(Font value)
        {
            return value != null ? URIHelpers.MakeAssetUri(value) : "none";
        }
    }

    internal class FontDefinitionAttributeConverter : UxmlAttributeConverter<FontDefinition>
    {
        public override FontDefinition FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
                return default;

            var assetPath = Path.GetFileNameWithoutExtension(value);
            var response = URIHelpers.ValidateAssetURL(assetPath, value);
            if (response.result == URIValidationResult.OK)
            {
                switch (response.resolvedQueryAsset)
                {
                    case Font font:
                        return new FontDefinition { font = font };
                    case FontAsset fontAsset:
                        return new FontDefinition { fontAsset = fontAsset };
                }
            }

            return new FontDefinition();
        }

        public override string ToString(FontDefinition value)
        {
            if (value.font != null)
                return URIHelpers.MakeAssetUri(value.font);
            if (value.fontAsset != null)
                return URIHelpers.MakeAssetUri(value.fontAsset);

            return string.Empty;
        }
    }

    internal class MaterialDefinitionAttributeConverter : UxmlAttributeConverter<MaterialDefinition>
    {
        const string k_EmptyState = "none";

        public override MaterialDefinition FromString(string value)
        {
            if (value.AsSpan().Trim().Equals(k_EmptyState, StringComparison.OrdinalIgnoreCase))
            {
                return new MaterialDefinition();
            }

            var assetPath = Path.GetFileNameWithoutExtension(value);
            var response = URIHelpers.ValidateAssetURL(assetPath, value);
            if (response.result == URIValidationResult.OK && response.resolvedQueryAsset != null)
            {
                return MaterialDefinition.FromObject(response.resolvedQueryAsset);
            }

            return new MaterialDefinition();
        }

        public override string ToString(MaterialDefinition value)
        {
            var material = value.material;
            return material != null ? URIHelpers.MakeAssetUri(material) : k_EmptyState;
        }
    }

    internal class UIAnimationClipAttributeConverter : UxmlAttributeConverter<UIAnimationClip>
    {
        public override UIAnimationClip FromString(string value)
        {
            if (string.IsNullOrEmpty(value) || value.AsSpan().Trim().Equals("none", StringComparison.OrdinalIgnoreCase))
                return null;

            var assetPath = Path.GetFileNameWithoutExtension(value);
            var response = URIHelpers.ValidateAssetURL(assetPath, value);
            if (response.result == URIValidationResult.OK && response.resolvedQueryAsset is UIAnimationClip clip)
                return clip;

            return null;
        }

        public override string ToString(UIAnimationClip value)
        {
            return value != null ? URIHelpers.MakeAssetUri(value) : "none";
        }
    }

    internal class RotateAttributeConverter : UxmlAttributeConverter<Rotate>
    {
        public override Rotate FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return Rotate.Initial();
            }

            var spanStr = value.AsSpan().Trim();
            if (spanStr.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                return Rotate.None();
            }

            var parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            switch (parts.Length)
            {
                case 1:
                {
                    // Only angle with unit
                    var angle = Angle.TryParseString(parts[0], out var result) ? result : default;
                    return new Rotate(angle);
                }
                case 2:
                {
                    // Axis and angle
                    var axis = ParseAxis(parts[0]);
                    var angle = Angle.TryParseString(parts[1], out var result) ? result : default;
                    return new Rotate(angle, axis);
                }
                case 4:
                {
                    // Vector and angle
                    var axis = new Vector3(UxmlUtility.ParseFloat(parts[0]), UxmlUtility.ParseFloat(parts[1]), UxmlUtility.ParseFloat(parts[2]));
                    var angle = Angle.TryParseString(parts[3], out var result) ? result : default;
                    return new Rotate(angle, axis);
                }
                default:
                    return Rotate.Initial();
            }

            static Vector3 ParseAxis(string axisString)
            {
                if (axisString.Equals("x", StringComparison.OrdinalIgnoreCase))
                    return Vector3.right;
                if (axisString.Equals("y", StringComparison.OrdinalIgnoreCase))
                    return Vector3.up;
                return Vector3.forward;
            }
        }

        public override string ToString(Rotate value)
        {
            // Following the syntax: "none | [ x | y | z | <number>{3} ] && <angle> | <angle>"
            if (value.IsNone())
                return "none";

            // Reduce the expression to just the angle if possible
            if (value.axis == Vector3.forward)
            {
                return value.angle.ToString();
            }

            // Reduce the expression if possible
            if (value.axis == Vector3.right)
            {
                return $"x {value.angle.ToString()}";
            }

            if (value.axis == Vector3.up)
            {
                return $"y {value.angle.ToString()}";
            }

            return FormattableString.Invariant($"{value.axis.x} {value.axis.y} {value.axis.z} {value.angle}");
        }
    }

    internal class CurvatureAttributeConverter : UxmlAttributeConverter<Curvature>
    {
        public override Curvature FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return Curvature.Initial();
            }

            var spanStr = value.AsSpan().Trim();
            if (spanStr.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                return Curvature.None();
            }

            var parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            switch (parts.Length)
            {
                case 1:
                {
                    // Single angle: X bend only (curves the vertical extent), flat around Y.
                    var x = Angle.TryParseString(parts[0], out var rx) ? rx : default;
                    return new Curvature(x);
                }
                case 2:
                {
                    // Bi-axial: X (vertical extent) then Y (horizontal extent).
                    var x = Angle.TryParseString(parts[0], out var rx) ? rx : default;
                    var y = Angle.TryParseString(parts[1], out var ry) ? ry : default;
                    return new Curvature(x, y);
                }
                default:
                    return Curvature.Initial();
            }
        }

        public override string ToString(Curvature value)
        {
            // Following the syntax: "none | <angle>{1,2}". A flat Y axis reduces to a single X angle.
            if (value.IsNone())
                return "none";

            if (value.y.value == 0f)
                return value.x.ToString();

            return FormattableString.Invariant($"{value.x} {value.y}");
        }
    }

    internal class ScaleAttributeConverter : UxmlAttributeConverter<Scale>
    {
        public override Scale FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return Scale.Initial();
            }

            var spanStr = value.AsSpan().Trim();
            if (spanStr.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                return Scale.None();
            }

            Span<float> values = stackalloc float[3]; // Allocating on the stack for up to 3 floats
            var valueCount = UxmlUtility.SplitValues(spanStr, values, ' ');

            switch (valueCount)
            {
                case 1:
                    return new Scale(new Vector2(values[0], values[0])); // Uniform scale
                case 2:
                    return new Scale(new Vector2(values[0], values[1])); // Two-axis scale
                case 3:
                    return new Scale(new Vector3(values[0], values[1], values[2])); // Full 3-axis scale
                default:
                    return Scale.Initial();
            }
        }

        public override string ToString(Scale value)
        {
            // Check for "none" case
            if (value.IsNone())
                return "none";

            // Check for uniform scale
            if (Mathf.Approximately(value.value.x, value.value.y) && Mathf.Approximately(value.value.y, value.value.z))
            {
                return value.value.x.ToString(CultureInfo.InvariantCulture);
            }

            // Check for Two-axis scale
            if (Mathf.Approximately(value.value.z, 1))
            {
                return $"{value.value.x.ToString(CultureInfo.InvariantCulture)} {value.value.y.ToString(CultureInfo.InvariantCulture)}";
            }

            // Return full three-component scale
            return FormattableString.Invariant($"{value.value.x} {value.value.y} {value.value.z}");
        }
    }

    internal class TextAutoSizeAttributeConverter : UxmlAttributeConverter<TextAutoSize>
    {
        // Following the syntax: none | [best-fit && <length-percentage>{2}]
        public override TextAutoSize FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return TextAutoSize.None();
            }

            var spanStr = value.AsSpan().Trim();
            if (spanStr.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                return TextAutoSize.None();
            }

            var parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            // Expected format: "best-fit minSize maxSize"
            if (parts.Length == 3 && parts[0].Equals("best-fit", StringComparison.OrdinalIgnoreCase))
            {
                var minSize = Length.ParseString(parts[1]);
                var maxSize = Length.ParseString(parts[2]);
                return new TextAutoSize(TextAutoSizeMode.BestFit, minSize, maxSize);
            }

            return TextAutoSize.None();
        }

        public override string ToString(TextAutoSize value)
        {
            return value.mode switch
            {
                TextAutoSizeMode.None => "none",
                TextAutoSizeMode.BestFit => $"best-fit {value.minSize} {value.maxSize}",
                _ => null
            };
        }
    }

    internal class TextShadowAttributeConverter : UxmlAttributeConverter<TextShadow>
    {
        private readonly ColorAttributeConverter k_ColorConverter = new();

        public override TextShadow FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return new TextShadow();
            }

            var textShadow = new TextShadow();

            // Split string into parts (numbers and color)
            var parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            // If the third part is a Length, then the format is offset.x offset.y blur radius color
            var colorPart = "";
            int indexForColorPart;

            if (parts.Length < 3)
            {
                return textShadow;
            }

            if (parts[2].Equals("0px", StringComparison.OrdinalIgnoreCase) || parts[2].Equals("0") || Length.ParseString(parts[2]) != default)
            {
                var offsetX = Length.ParseString(parts[0]).pixelValue;
                var offsetY = Length.ParseString(parts[1]).pixelValue;
                textShadow.offset = new Vector2(offsetX, offsetY);
                textShadow.blurRadius = Length.ParseString(parts[2]).pixelValue;
                indexForColorPart = 3;
            }
            else
            {
                var offset = Length.ParseString(parts[0]).pixelValue;
                textShadow.offset = new Vector2(offset, offset);
                textShadow.blurRadius = Length.ParseString(parts[1]).pixelValue;
                indexForColorPart = 2;
            }


            for (var i = indexForColorPart; i < parts.Length; i++)
            {
                colorPart += parts[i];
            }

            if (!string.IsNullOrEmpty(colorPart))
            {
                textShadow.color = k_ColorConverter.FromString(colorPart);
            }

            return textShadow;
        }


        public override string ToString(TextShadow value)
        {
            // Following the syntax of: "<length>{2,3} && <color>?"
            var lengths = value.offset.x == value.offset.y
                ? FormattableString.Invariant($"{value.offset.x}px {value.blurRadius}px")
                : FormattableString.Invariant($"{value.offset.x}px {value.offset.y}px {value.blurRadius}px");
            return lengths + " " + k_ColorConverter.ToString(value.color);
        }
    }

    internal class BoxShadowAttributeConverter : UxmlAttributeConverter<BoxShadow>
    {
        const string k_None = "none";
        const string k_Inset = "inset";
        const string k_Pixel = "px";
        readonly ColorAttributeConverter k_ColorConverter = new();

        // Accepts the same declarations as USS: "none | [ inset? && <length>{2,4} && <color>? ]"
        public override BoxShadow FromString(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim() == k_None)
                return BoxShadow.None();

            var parser = new BoxShadow.Parser();
            foreach (var token in UxmlAttributeConverter.SplitTokens(value))
            {
                if (token == k_Inset)
                    parser.AddInset();
                else if (TryParseLength(token, out var length))
                    parser.AddLength(length);
                else if (ColorAttributeConverter.TryFromString(token, out var color))
                    parser.AddColor(color);
                else
                    parser.AddInvalid();
            }

            parser.TryGetValue(out var boxShadow);
            return boxShadow;
        }

        public override string ToString(BoxShadow value)
        {
            if (value.IsNone())
                return k_None;

            var lengths = FormattableString.Invariant($"{value.offset.x}px {value.offset.y}px {value.blurRadius}px {value.spreadRadius}px") + " " + k_ColorConverter.ToString(value.color);
            return value.inset ? $"{k_Inset} {lengths}" : lengths;
        }

        // A number in pixels, or unitless
        static bool TryParseLength(string token, out float length)
        {
            var number = token.EndsWith(k_Pixel, StringComparison.Ordinal) ? token.Substring(0, token.Length - k_Pixel.Length) : token;
            return float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out length);
        }
    }

    internal class TimeValueAttributeConverter : UxmlAttributeConverter<TimeValue>
    {
        public override TimeValue FromString(string value) => TimeValue.TryParseString(value, out var result) ? result : default;

        public override string ToString(TimeValue value) => value.ToString();
    }

    internal class TransformOriginAttributeConverter : UxmlAttributeConverter<TransformOrigin>
    {
        public override TransformOrigin FromString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return TransformOrigin.Initial();
            }

            var parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            Length x = Length.Percent(50) , y = Length.Percent(50);
            float z = 0;

            switch (parts.Length)
            {
                case 1: //Single parameter, Could be x-offset(length or %) or offset-keyword (left, right, top, bottom, or center)
                {
                    var val = ReadTransformOriginEnum(parts[0], out _, out var isHorizontal);
                    if (isHorizontal)     //We apply on X by default, except if we have top or bottom
                        x = val;
                    else
                        y = val;
                    break;
                }
                case 3: // xyz
                    z = UxmlUtility.ParseFloat(parts[2]);

                    goto case 2; //Go parse the first arguments
                case 2: //two parameter ( x, y ) whether they are value or keyword. The order can be inverted if using keywords (ie top, left)
                {
                    var len1 = ReadTransformOriginEnum(parts[0], out var isVertical1, out var isHorizontal1);
                    var len2 = ReadTransformOriginEnum(parts[1], out var isVertical2, out var isHorizontal2);

                    if (!isHorizontal1 || !isVertical2)    //Argument probably are "swapped" if one of both cant be assigned "in order" to x, y
                    {
                        if (isHorizontal2 && isVertical1)
                        {
                            x = len2;
                            y = len1;
                        }
                    }
                    else
                    {
                        x = len1;
                        y = len2;
                    }

                    break;
                }
            }


            return new TransformOrigin(x, y, z);
        }

        static private Length ReadTransformOriginEnum(string value, out bool isVertical, out bool isHorizontal)
        {
            var spanStr = value.AsSpan().Trim();
            if (spanStr.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                isVertical = true; isHorizontal = true;
                return Length.Auto();
            }

            if (spanStr.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                isVertical = true; isHorizontal = true;
                return Length.None();
            }

            if (char.IsLetter(value[0]))
            {
                var enumValue = Enum.Parse<TransformOriginOffset>(value.Replace(",", ""), true);
                switch (enumValue)
                {
                    case TransformOriginOffset.Left:
                        isVertical = false; isHorizontal = true;
                        return Length.Percent(0);
                    case TransformOriginOffset.Top:
                        isVertical = true; isHorizontal = false;
                        return Length.Percent(0);
                    case TransformOriginOffset.Center:
                        isVertical = true; isHorizontal = true;
                        return Length.Percent(50);
                    case TransformOriginOffset.Right:
                        isVertical = false; isHorizontal = true;
                        return Length.Percent(100);
                    case TransformOriginOffset.Bottom:
                        isVertical = true; isHorizontal = false;
                        return Length.Percent(100);
                }
            }
            else
            {
                isVertical = true; isHorizontal = true;
                return Length.ParseString(value, Length.Percent(50));
            }

            isVertical = false; isHorizontal = false; // should not matter because there would be no ambiguity
            return Length.Auto();
        }

        public override string ToString(TransformOrigin value)
        {
            var sb = StringBuilderPool.Get();
            var hasY = false;

            string result;

            // Handle y-axis reduction (top, bottom, center, or specific value)
            if (value.y.value == 0)
            {
                sb.Append("top");
                hasY = true;
            }
            else if (value.y == new Length(100, LengthUnit.Percent))
            {
                sb.Append("bottom");
                hasY = true;
            }

            // Handle x-axis reduction (left, right, center, or specific value)
            if (value.x.value == 0)
            {
                if (hasY) sb.Append(' ');
                sb.Append("left");
            }
            else if (value.x == new Length(100, LengthUnit.Percent))
            {
                if (hasY) sb.Append(' ');
                sb.Append("right");
            }
            else if (value.x == new Length(50, LengthUnit.Percent) && !hasY)
            {
                sb.Append("center");
                if (value.y == new Length(50, LengthUnit.Percent))
                {
                    result = sb.ToString();
                    StringBuilderPool.Release(sb);
                    return result;
                }
            }
            else if (value.x != new Length(50, LengthUnit.Percent))
            {
                if (hasY) sb.Append(' ');
                sb.Append(value.x.ToString());
            }

            // If we still haven't written y
            if (!hasY && value.y != new Length(50, LengthUnit.Percent))
            {
                sb.Append(' ');
                sb.Append(value.y.ToString());
            }

            // Handle z-value (optional)
            if (value.z != 0)
            {
                sb.Append($" {value.z}");
            }

            result = sb.ToString();
            StringBuilderPool.Release(sb);
            return result;
        }
    }

    internal class TranslateAttributeConverter : UxmlAttributeConverter<Translate>
    {
        public override Translate FromString(string value)
        {
            var spanStr = value.AsSpan().Trim();
            if (string.IsNullOrEmpty(value) || spanStr.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                return Translate.None();
            }

            var parts = value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            Length x = 0, y = 0;
            float z = 0;

            switch (parts.Length)
            {
                case 1: // If only one argument, the translation is along both axes
                    x = y = Length.ParseString(parts[0]);
                    break;
                case 2: //X Y value
                        x = Length.ParseString(parts[0]);
                        y = Length.ParseString(parts[1]);
                    break;
                case 3: //X Y Z value
                    if (!UxmlUtility.TryParseFloat(parts[2], out z))
                        z = Length.ParseString(parts[2]).value;
                    goto case 2; //Parse the first 2 parameters
            }
            return new Translate(x, y, z);
        }

        public override string ToString(Translate value)
        {
            // Check for "none" case
            if (value.IsNone())
                return "none";

            // Check for uniform scale
            if (Length.Approximately(value.x, value.y) && Mathf.Approximately(value.z, 0))
            {
                return value.x.ToString();
            }

            // Check for Two-axis scale
            if (Mathf.Approximately(value.z, 0))
            {
                return $"{value.x.ToString()} {value.y.ToString()}";
            }

            // Return full three-component scale
            return $"{value.x.ToString()} {value.y.ToString()} {value.z.ToString(CultureInfo.InvariantCulture)}";
        }
    }

    internal class RatioAttributeConverter : UxmlAttributeConverter<Ratio>
    {
        public override Ratio FromString(string value)
        {
            if (value.StartsWith("auto", StringComparison.OrdinalIgnoreCase))
            {
                return Ratio.Auto();
            }

            if (value.Contains("/") || value.Contains(":"))
            {
                var parts = value.Split('/', ':');
                if (parts.Length == 2)
                {
                    if (UxmlUtility.TryParseDouble(parts[0], out double w) && UxmlUtility.TryParseDouble(parts[1], out double h))
                    {
                        if (h <= 0 || w <= 0 || double.IsNaN(h) || double.IsNaN(w))
                        {
                            return Ratio.Auto();
                        }

                        return new Ratio((float)(w / h));
                    }
                }
            }

            if (UxmlUtility.TryParseDouble(value, out double val))
            {
                if (val <= 0 || double.IsNaN(val))
                {
                    return Ratio.Auto();
                }

                return new Ratio((float)val);
            }

            return Ratio.Auto();
        }

        public override string ToString(Ratio value)
        {
            if (value.IsAuto())
            {
                return string.Empty;
            }
            return value.ToString();
        }
    }

    internal class AnimationIterationCountAttributeConverter : UxmlAttributeConverter<AnimationIterationCount>
    {
        public override AnimationIterationCount FromString(string value)
        {
            if (string.Equals(value, "infinite", StringComparison.OrdinalIgnoreCase))
                return AnimationIterationCount.Infinite();
            if (UxmlUtility.TryParseFloat(value, out var count))
                return new AnimationIterationCount(count);
            return new AnimationIterationCount(1f);
        }

        public override string ToString(AnimationIterationCount value) => value.ToString();
    }
}
