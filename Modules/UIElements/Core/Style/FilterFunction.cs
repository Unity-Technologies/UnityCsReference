// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements.Layout; // For FixedBuffer4<T>
using UnityEngine.UIElements.StyleSheets;
using System.Data.Common;
using System.Runtime.InteropServices;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// The filter function type for a <see cref="FilterFunction"/> .
    /// </summary>
    [Serializable]
    public enum FilterFunctionType
    {
        /// <undoc/>
        None,

        /// <summary>A custom filter function to be used with a <see cref="FilterFunctionDefinition"/>.</summary>
        Custom,

        /// <summary>A built-in tint filter function that expects a single color value (tint).</summary>
        Tint,

        /// <summary>A built-in opacity filter function that expects a single float value between 0.0f and 1.0f (opacity).</summary>
        Opacity,

        /// <summary>A built-in invert filter function that expects a single float value between 0.0f and 1.0f (invert percentage).</summary>
        Invert,

        /// <summary>A built-in grayscale filter function that expects a single float value between 0.0f and 1.0f (grayscale percentage).</summary>
        Grayscale,

        /// <summary>A built-in sepia filter function that expects a single float value between 0.0f and 1.0f (sepia percentage).</summary>
        Sepia,

        /// <summary>A built-in blur filter function that expects a single float value (sigma).</summary>
        Blur,

        /// <summary>A built-in contrast filter function that expects a single float value (percent).</summary>
        Contrast,

        /// <summary>A built-in hue-rotation filter function that expects a single float value (angle).</summary>
        HueRotate,

        /// <summary>
        /// A built-in drop-shadow filter function that expects four parameters in order:
        /// offsetX (float, pixels), offsetY (float, pixels), blur sigma (float, pixels), color (Color).
        /// </summary>
        DropShadow,

        /// <undoc/>
        [Obsolete("Use Enum.GetValues(typeof(FilterFunctionType)).Length instead", true)]
        Count
    }

    /// <summary>
    /// The type of a filter parameter.
    /// </summary>
    [Serializable]
    public enum FilterParameterType
    {
        /// <summary>A float value.</summary>
        Float,

        /// <summary>A color value.</summary>
        Color
    }

    /// <summary>
    /// Represents a filter parameter for a <see cref="FilterFunctionDefinition"/>.
    /// </summary>
    [Serializable, StructLayout(LayoutKind.Sequential)]
    public struct FilterParameter : IEquatable<FilterParameter>
    {
        [SerializeField]
        private FilterParameterType m_Type;

        /// <summary>The type of the filter parameter.</summary>
        public FilterParameterType type
        {
            get => m_Type;
            set => m_Type = value;
        }

        [SerializeField]
        private float m_FloatValue;

        /// <summary>The float value of the filter parameter.</summary>
        public float floatValue
        {
            get => m_FloatValue;
            set => m_FloatValue = value;
        }

        [SerializeField]
        private Color m_ColorValue;

        /// <summary>The color value of the filter parameter.</summary>
        public Color colorValue
        {
            get => m_ColorValue;
            set => m_ColorValue = value;
        }

        // Authored USS unit of a float value, kept so that editors can write it back.
        [SerializeField]
        private Dimension.Unit m_Unit;

        internal Dimension.Unit unit
        {
            get => m_Unit;
            set => m_Unit = value;
        }

        /// <summary>
        /// Creates a float filter parameter.
        /// </summary>
        /// <param name="value">The float value.</param>
        public FilterParameter(float value)
        {
            m_Type = FilterParameterType.Float;
            m_FloatValue = value;
            m_ColorValue = Color.clear;
            m_Unit = Dimension.Unit.Unitless;
        }

        internal FilterParameter(float value, Dimension.Unit unit)
            : this(value)
        {
            m_Unit = unit;
        }

        /// <summary>
        /// Creates a color filter paramter.
        /// </summary>
        /// <param name="value">The color value.</param>
        public FilterParameter(Color value)
        {
            m_Type = FilterParameterType.Color;
            m_ColorValue = value;
            m_FloatValue = 0.0f;
            m_Unit = Dimension.Unit.Unitless;
        }

        /// <undoc/>
        public static bool operator==(FilterParameter a, FilterParameter b)
        {
            if (a.type != b.type)
                return false;
            if (a.type == FilterParameterType.Float)
                return a.floatValue == b.floatValue;
            return a.colorValue == b.colorValue;
        }

        // Unlike equality, also compares the authored unit, so that 90deg and 0.25turn differ.
        internal bool IdenticalTo(FilterParameter other)
        {
            return this == other && (type != FilterParameterType.Float || unit == other.unit);
        }

        /// <undoc/>
        public static bool operator!=(FilterParameter a, FilterParameter b)
        {
            return !(a == b);
        }

        /// <undoc/>
        public override bool Equals(object obj)
        {
            return obj is FilterParameter parameter && this == parameter;
        }

        /// <undoc/>
        public bool Equals(FilterParameter other)
        {
            return this == other;
        }

        /// <undoc/>
        public override int GetHashCode()
        {
            return type == FilterParameterType.Float ? floatValue.GetHashCode() : colorValue.GetHashCode();
        }

        /// <undoc/>
        public override string ToString()
        {
            return type == FilterParameterType.Float ? floatValue.ToString(CultureInfo.InvariantCulture) : colorValue.ToString();
        }
    }

    /// <summary>
    /// Represents a filter function that holds the definition and parameters of a filter.
    /// </summary>
    [Serializable, StructLayout(LayoutKind.Sequential)]
    public partial struct FilterFunction : IEquatable<FilterFunction>
    {
        [SerializeField]
        private FilterFunctionType m_Type;

        /// <summary>
        /// The type of the filter function.
        /// </summary>
        /// <remarks>
        /// When using a <see cref="FilterFunctionType.Custom"/> type, a <see cref="FilterFunction.customDefinition"/> must be provided.
        /// </remarks>
        public FilterFunctionType type
        {
            get => m_Type;
            set => m_Type = value;
        }

        [SerializeField]
        private FixedBuffer4<FilterParameter> m_Parameters;
        internal FixedBuffer4<FilterParameter> parameters
        {
            get => m_Parameters;
            set => m_Parameters = value;
        }

        [SerializeField]
        int m_ParameterCount = 0;

        /// <summary>The number of parameters in the filter function.</summary>
        public int parameterCount => m_ParameterCount;

        [SerializeField]
        private FilterFunctionDefinition m_CustomDefinition;

        /// <summary>
        /// The custom filter function definition, when the filter function type is <see cref="FilterFunctionType.Custom"/>.
        /// </summary>
        public FilterFunctionDefinition customDefinition
        {
            get => m_CustomDefinition;
            set => m_CustomDefinition = value;
        }

        /// <summary>
        /// Adds a parameter to the filter function.
        /// </summary>
        /// <param name="p">The parameter to add.</param>
        public void AddParameter(FilterParameter p)
        {
            int index = m_ParameterCount;
            System.Diagnostics.Debug.Assert(index >= 0);

            if (index >= FixedBuffer4<FilterParameter>.Length)
                throw new ArgumentOutOfRangeException($"FilterFunction.AddParameter only support up to {FixedBuffer4<FilterParameter>.Length} parameters");

            m_Parameters[index] = p;
            ++m_ParameterCount;
        }

        /// <summary>
        /// Sets a parameter to the filter function at the provided index.
        /// </summary>
        /// <param name="index">The parameter index.</param>
        /// <param name="p">The parameter to set.</param>
        public void SetParameter(int index, FilterParameter p)
        {
            if (index < 0 || index >= m_ParameterCount)
                throw new ArgumentOutOfRangeException($"FilterFunction.SetParameter index out of range");

            m_Parameters[index] = p;
        }

        /// <summary>
        /// Gets the parameter at the specified index.
        /// </summary>
        /// <param name="index">The parameter index.</param>
        /// <returns>The filter parameter at the provided index.</returns>
        public FilterParameter GetParameter(int index)
        {
            if (index < 0 || index >= parameterCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            return m_Parameters[index];
        }

        /// <summary>
        /// Clears all parameters from the filter function.
        /// </summary>
        public void ClearParameters()
        {
            m_ParameterCount = 0;
        }

        /// <summary>
        /// Initializes a new filter function with the specified <see cref="FilterFunctionType"/>.
        /// </summary>
        public FilterFunction(FilterFunctionType type)
        {
            m_Type = type;
            m_CustomDefinition = null;
            m_Parameters = new FixedBuffer4<FilterParameter>();
        }

        /// <summary>
        /// Initializes a new custom filter function with the specified <see cref="FilterFunctionDefinition"/>.
        /// </summary>
        public FilterFunction(FilterFunctionDefinition filterDef)
        {
            if (filterDef == null)
                throw new ArgumentNullException(nameof(filterDef));

            m_Type = FilterFunctionType.Custom;
            m_CustomDefinition = filterDef;
            m_Parameters = new FixedBuffer4<FilterParameter>();
        }

        /// <summary>
        /// Convenience constructor for a filter function with a single float parameter.
        /// </summary>
        internal FilterFunction(FilterFunctionType type, float arg)
            : this(type, new FixedBuffer4<FilterParameter> { [0] = new FilterParameter(arg) }, 1)
        {
        }

        /// <summary>
        /// Convenience constructor for a filter function with a single color parameter.
        /// </summary>
        internal FilterFunction(FilterFunctionType type, Color arg)
            : this(type, new FixedBuffer4<FilterParameter> { [0] = new FilterParameter(arg) }, 1)
        {
        }

        internal FilterFunction(FilterFunctionType type, FixedBuffer4<FilterParameter> parameters, int paramCount)
        {
            m_Type = type;
            m_CustomDefinition = null;
            m_Parameters = parameters;
            m_ParameterCount = paramCount;

            var def = GetDefinition();
            if (def != null)
                ReconcileParametersWithDefinition(def, paramCount);
        }

        internal FilterFunction(FilterFunctionDefinition customDefinition, FixedBuffer4<FilterParameter> parameters, int paramCount)
        {
            m_Type = FilterFunctionType.Custom;
            m_CustomDefinition = customDefinition;
            m_Parameters = parameters;
            m_ParameterCount = paramCount;

            if (customDefinition != null)
                ReconcileParametersWithDefinition(customDefinition, paramCount);
            else
                m_ParameterCount = 0;
        }

        // paramCount is the number of arguments written in USS and can exceed the stored parameters.
        void ReconcileParametersWithDefinition(FilterFunctionDefinition def, int paramCount)
        {
            int expectedParamCount = def.parameters?.Length ?? 0;

            // defaultValue isn't serialized, so a custom definition deserialized from disk never has it set.
            bool isBuiltin = m_Type != FilterFunctionType.Custom;

            if (paramCount < expectedParamCount)
            {
                Debug.LogWarning($"FilterFunction '{def.filterName}' expects {expectedParamCount} parameters but only {paramCount} were provided. Missing parameters will be set to their default values.");

                // The definition has more parameters than provided. We will pad with default values.
                for (int i = paramCount; i < expectedParamCount; ++i)
                {
                    var pDef = def.parameters[i];
                    m_Parameters[i] = isBuiltin ? pDef.defaultValue : pDef.interpolationDefaultValue;
                }
            }

            // Sanitize the types
            for (int i = 0; i < expectedParamCount; ++i)
            {
                var pDef = def.parameters[i];
                var pVal = m_Parameters[i];
                if (pDef.interpolationDefaultValue.type != pVal.type)
                {
                    Debug.LogWarning($"FilterFunction '{def.filterName}' expects parameter {i} to be of type {pDef.interpolationDefaultValue.type} but got {pVal.type}. The parameter will be reset to its default value.");
                    m_Parameters[i] = isBuiltin ? pDef.defaultValue : pDef.interpolationDefaultValue;
                }
            }

            if (paramCount > expectedParamCount)
            {
                Debug.LogWarning($"FilterFunction '{def.filterName}' expects {expectedParamCount} parameters but {paramCount} were provided. Extra parameters will be ignored.");
            }

            m_ParameterCount = expectedParamCount;
        }

        internal FilterFunction(FilterFunctionType type, FixedBuffer4<FilterParameter> parameters, int paramCount, FilterFunctionDefinition customDefinition)
        {
            m_Type = type;
            m_Parameters = parameters;
            m_ParameterCount = paramCount;
            m_CustomDefinition = customDefinition;
        }

        [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
        internal FilterFunctionDefinition GetDefinition()
        {
            if (m_Type == FilterFunctionType.Custom)
                return m_CustomDefinition;

            return FilterFunctionDefinitionUtils.GetBuiltinDefinition(m_Type);
        }

        // Clamping happens at consumption (margins/settings callbacks), not at parse or data entry,
        // so an out-of-range specified value (e.g. blur(10000) from USS) can't hang the GPU (UUM-134044).
        internal FilterFunction GetClampedToDefinition()
        {
            var def = GetDefinition();
            var declarations = def != null ? def.parameters : null;
            if (declarations == null)
                return this;

            var result = this;
            int count = Math.Min(m_ParameterCount, declarations.Length);
            for (int i = 0; i < count; ++i)
            {
                var p = m_Parameters[i];
                if (p.type != FilterParameterType.Float)
                    continue;

                float clamped = declarations[i].ClampFloat(p.floatValue);
                if (clamped != p.floatValue)
                    result.m_Parameters[i] = new FilterParameter(clamped, p.unit);
            }

            return result;
        }

        /// <undoc/>
        public static bool operator==(FilterFunction lhs, FilterFunction rhs)
        {
            if (lhs.m_Type != rhs.m_Type || lhs.m_ParameterCount != rhs.m_ParameterCount)
                return false;
            if (lhs.m_CustomDefinition != rhs.m_CustomDefinition)
                return false;

            for (int i = 0; i < FixedBuffer4<FilterParameter>.Length; ++i)
            {
                if (lhs.m_Parameters[i] != rhs.m_Parameters[i])
                    return false;
            }

            return true;
        }

        /// <undoc/>
        public static bool operator!=(FilterFunction lhs, FilterFunction rhs)
        {
            return !(lhs == rhs);
        }

        // Unlike equality, also compares the authored units of the parameters.
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal bool IdenticalTo(FilterFunction other)
        {
            if (this != other)
                return false;

            for (int i = 0; i < FixedBuffer4<FilterParameter>.Length; ++i)
            {
                if (!m_Parameters[i].IdenticalTo(other.m_Parameters[i]))
                    return false;
            }

            return true;
        }

        /// <undoc/>
        public bool Equals(FilterFunction other)
        {
            return other == this;
        }

        /// <undoc/>
        public override bool Equals(object obj)
        {
            return obj is FilterFunction other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = ((int)m_Type * 397) ^ m_ParameterCount;
                hash = (hash * 397) ^ m_Parameters.GetHashCode();
                return (hash * 397) ^ (m_CustomDefinition != null ? m_CustomDefinition.GetHashCode() : 0);
            }
        }

        /// <undoc/>
        public override string ToString()
        {
            var sb = new StringBuilder();
            var def = GetDefinition();
            if (!string.IsNullOrEmpty(def?.filterName))
                sb.Append(def.filterName);
            else if (type == FilterFunctionType.Custom)
                sb.Append("custom");
            else if (type == FilterFunctionType.None)
                sb.Append("none");

            sb.Append("(");
            for (int i = 0; i < parameterCount; i++)
            {
                if (i > 0) sb.Append(" ");
                sb.Append(parameters[i].ToString());
            }
            sb.Append(")");

            return sb.ToString();
        }
    }

    /// <summary>
    /// Unmanaged equivalent of FilterFunction, for ComputedStyle.
    /// </summary>
    /// <seealso cref="FilterFunction"/>
    [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct UnmanagedFilterFunction : IEquatable<UnmanagedFilterFunction>
    {
        private readonly FilterFunctionType m_Type;
        private readonly FixedBuffer4<FilterParameter> m_Parameters;
        private readonly int m_ParameterCount = 0;
        private readonly EntityId m_CustomDefinition;

        private UnmanagedFilterFunction(FilterFunction filterFunction)
        {
            m_Type = filterFunction.type;
            m_Parameters = filterFunction.parameters;
            m_ParameterCount = filterFunction.parameterCount;
            m_CustomDefinition = filterFunction.customDefinition != null
                ? filterFunction.customDefinition.GetEntityId()
                : EntityId.None;
        }

        private FilterFunction ToManaged()
        {
            var customDefinition = m_CustomDefinition != EntityId.None
                ? (FilterFunctionDefinition)Resources.EntityIdToObject(m_CustomDefinition)
                : null;
            return new FilterFunction(m_Type, m_Parameters, m_ParameterCount, customDefinition);
        }

        public static implicit operator UnmanagedFilterFunction(FilterFunction filterFunction)
        {
            return new UnmanagedFilterFunction(filterFunction);
        }

        public static implicit operator FilterFunction(UnmanagedFilterFunction unmanagedFilterFunction)
        {
            return unmanagedFilterFunction.ToManaged();
        }

        /// <undoc/>
        public static bool operator==(UnmanagedFilterFunction lhs, UnmanagedFilterFunction rhs)
        {
            if (lhs.m_Type != rhs.m_Type || lhs.m_ParameterCount != rhs.m_ParameterCount)
                return false;
            if (lhs.m_CustomDefinition != rhs.m_CustomDefinition)
                return false;

            for (int i = 0; i < FixedBuffer4<FilterParameter>.Length; ++i)
            {
                if (lhs.m_Parameters[i] != rhs.m_Parameters[i])
                    return false;
            }

            return true;
        }

        /// <undoc/>
        public static bool operator!=(UnmanagedFilterFunction lhs, UnmanagedFilterFunction rhs)
        {
            return !(lhs == rhs);
        }

        // Unlike equality, also compares the authored units of the parameters.
        internal bool IdenticalTo(UnmanagedFilterFunction other)
        {
            if (this != other)
                return false;

            // The indexer returns a ref into the buffer, so index local copies rather than the readonly fields.
            var parameters = m_Parameters;
            var otherParameters = other.m_Parameters;
            for (int i = 0; i < FixedBuffer4<FilterParameter>.Length; ++i)
            {
                if (!parameters[i].IdenticalTo(otherParameters[i]))
                    return false;
            }

            return true;
        }

        /// <undoc/>
        public bool Equals(UnmanagedFilterFunction other)
        {
            return other == this;
        }

        /// <undoc/>
        public override bool Equals(object obj)
        {
            return obj is UnmanagedFilterFunction other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = ((int)m_Type * 397) ^ m_ParameterCount;
                hash = (hash * 397) ^ m_Parameters.GetHashCode();
                return (hash * 397) ^ (m_CustomDefinition != EntityId.None ? m_CustomDefinition.GetHashCode() : 0);
            }
        }
    }
}
