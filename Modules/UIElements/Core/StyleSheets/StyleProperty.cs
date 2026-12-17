// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine.Bindings;
using UnityEngine.Pool;
using UnityEngine.UIElements.Layout;
using UnityEngine.UIElements.StyleSheets;
using UnityEngine.UIElements.Unmanaged;

namespace UnityEngine.UIElements
{
    [Serializable]
    [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
    internal partial class StyleProperty
    {
        [SerializeField]
        StylePropertyId m_Id;

        public StylePropertyId id
        {
            get => m_Id;
            internal set
            {
                if (value is StylePropertyId.Unknown or StylePropertyId.Custom)
                    throw new ArgumentException(nameof(value));
                m_Id = value;
                m_CustomName = null;
                customNameId = -1;
            }
        }

        [SerializeField]
        string m_CustomName;

        public string name
        {
            get
            {
                switch (id)
                {
                    case StylePropertyId.Unknown:
                    case StylePropertyId.Custom:
                        return m_CustomName;
                }

                return StylePropertyUtil.stylePropertyIdToPropertyName[id];
            }
            internal set => CacheId(value);
        }

        [SerializeField]
        int m_Line;

        public int line
        {
            get
            {
                return m_Line;
            }
            internal set
            {
                m_Line = value;
            }
        }

        [SerializeField]
        StyleValueHandle[] m_Values = Array.Empty<StyleValueHandle>();

        public StyleValueHandle[] values
        {
            get
            {
                return m_Values;
            }
            internal set
            {
                m_Values = value;
            }
        }

        internal int handleCount
        {
            get => m_Values?.Length ?? 0;
        }

        internal bool isCustomProperty
        {
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            get => id == StylePropertyId.Custom;
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        [NonSerialized]
        internal bool requireVariableResolve;

        // Cached UniqueStyleString id for m_CustomName. -1 = not custom / not yet computed.
        // Populated eagerly: by CacheId when a custom name is set, and by StyleSheet.SetupReferences
        // for properties deserialized from a stylesheet. Reset to -1 wherever m_CustomName clears.
        [NonSerialized]
        internal int customNameId = -1;

        internal StyleProperty()
        {
        }

        internal void CacheId(string value)
        {
            m_Id = StylePropertyId.Unknown;
            m_CustomName = value;
            customNameId = -1;
            if (string.IsNullOrEmpty(value))
            {
                m_Id = StylePropertyId.Unknown;
            }
            else if (StringUtils.StartsWith(value, "--"))
            {
                m_Id = StylePropertyId.Custom;
                customNameId = new UniqueStyleString(value).id;
            }
            else if (StylePropertyUtil.propertyNameToStylePropertyId.TryGetValue(value, out var valueId))
            {
                m_Id = valueId;
                m_CustomName = null;
            }
        }

        public bool ContainsVariable()
        {
            foreach (var value in values)
            {
                if (value.IsVarFunction())
                    return true;
            }

            return false;
        }

        public bool HasValue() => handleCount != 0;

        public void ClearValue()
        {
            m_Values = Array.Empty<StyleValueHandle>();
        }

        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal void SetName(StyleSheet styleSheet, string value)
        {
            name = value;
            styleSheet.MarkAsChanged();
        }

        /// <summary>
        /// Sets a <see cref="StyleValueKeyword"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal void SetKeyword(StyleSheet styleSheet, StyleValueKeyword value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteKeyword(ref m_Values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="StyleValueKeyword"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetKeyword(StyleSheet styleSheet, out StyleValueKeyword value)
        {
            if (handleCount == 1)
                return styleSheet.TryReadKeyword(m_Values[0], out value);

            value = default;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="float"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetFloat(StyleSheet styleSheet, float value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteFloat(ref m_Values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="float"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetFloat(StyleSheet styleSheet, out float value)
        {
            if (handleCount == 1)
                return styleSheet.TryReadFloat(m_Values[0], out value);

            value = 0.0f;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="Dimension"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal void SetDimension(StyleSheet styleSheet, Dimension value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteDimension(ref m_Values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="Dimension"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetDimension(StyleSheet styleSheet, out Dimension value)
        {
            if (handleCount == 1)
                return styleSheet.TryReadDimension(m_Values[0], out value);

            value = default;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="Color"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetColor(StyleSheet styleSheet, Color value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteColor(ref m_Values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="Color"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetColor(StyleSheet styleSheet, out Color value)
        {
            if (handleCount == 1)
                return styleSheet.TryReadColor(m_Values[0], out value);

            value = default;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="string"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetString(StyleSheet styleSheet, string value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteString(ref values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="string"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetString(StyleSheet styleSheet, out string value)
        {
            if (handleCount == 1)
                return styleSheet.TryReadString(m_Values[0], out value);

            value = null;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="Enum"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetEnum(StyleSheet styleSheet, Enum value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteEnum(ref m_Values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Sets a <see cref="Enum"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="enumStr">The value to store.</param>
        [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
        internal void SetEnumAsString(StyleSheet styleSheet, string enumStr)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteEnumAsString(ref m_Values[0], enumStr);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Sets a <see cref="Enum"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetEnum<TEnum>(StyleSheet styleSheet, TEnum value)
            where TEnum: struct, Enum
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteEnum(ref m_Values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="Enum"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetEnumString(StyleSheet styleSheet, out string value)
        {
            if (handleCount == 1)
                return styleSheet.TryReadEnum(m_Values[0], out value);

            value = default;
            return false;
        }

        /// <summary>
        /// Tries to read a <typeparamref name="TEnum"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetEnum<TEnum>(StyleSheet styleSheet, out TEnum value)
            where TEnum : struct, Enum
        {
            if (handleCount == 1)
                return styleSheet.TryReadEnum(m_Values[0], out value);

            value = default;
            return false;
        }

        /// <summary>
        /// Sets a variable reference as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="variableName">The name of the variable.</param>
        public void SetVariableReference(StyleSheet styleSheet, string variableName)
        {
            SetSize(ref m_Values, 3);
            styleSheet.WriteFunction(ref m_Values[0], StyleValueFunction.Var);
            styleSheet.WriteFloat(ref m_Values[1], 1);
            styleSheet.WriteVariable(ref m_Values[2], variableName);
            requireVariableResolve = true;
        }

        /// <summary>
        /// Tries to read a variable name from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="variableName">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetVariableReference(StyleSheet styleSheet, out string variableName)
        {
            if (handleCount == 3 &&
                styleSheet.TryReadFunction(m_Values[0], out var function) && function == StyleValueFunction.Var &&
                styleSheet.TryReadFloat(m_Values[1], out var argCount) && (int)argCount == 1)
            {
                return styleSheet.TryReadVariable(m_Values[2], out variableName);
            }

            variableName = null;
            return false;
        }

        /// <summary>
        /// Sets a resource path as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="resource">The resolved path value.</param>
        public void SetResourcePath(StyleSheet styleSheet, ResolvedResourcePath resource)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteResourcePath(ref m_Values[0], resource);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a resource path from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="resourcePath">The resolved path value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetResourcePath(StyleSheet styleSheet, out ResolvedResourcePath resourcePath)
        {
            if (handleCount == 1)
                return styleSheet.TryReadResourcePath(m_Values[0], out resourcePath);
            resourcePath = default;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="Background"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetBackground(StyleSheet styleSheet, Background value)
        {
            // No image: write the gradient, or `none` when that is empty too - a null asset reference warns on resolve.
            if (value.GetSelectedImage() == null)
            {
                SetBackgroundGradient(styleSheet, value.gradient);
                return;
            }

            SetSize(ref m_Values, 1);
            styleSheet.WriteAssetReference(ref m_Values[0], value.GetSelectedImage());
            requireVariableResolve = false;
        }

        /// <summary>
        /// Writes a <see cref="BackgroundGradient"/> as a background-image gradient
        /// function value (empty gradients collapse to <c>none</c>). Layout matches what
        /// <see cref="StylePropertyReader"/>.ReadBackgroundGradient parses.
        /// </summary>
        public void SetBackgroundGradient(StyleSheet styleSheet, BackgroundGradient value)
        {
            SetBackgroundGradient(styleSheet, value, GradientVarBindings.none);
        }

        // Maps gradient value slots to var() names so an edit through the resolved gradient
        // can be written back without destroying the variable references. Slot scheme
        // (assigned before any elision): linear - 0 = angle, stop i color = 1+2i,
        // position = 2+2i; radial - 0 = shape, 1 = extent, 2 = pos x, 3 = pos y,
        // stop i color = 4+2i, position = 5+2i.
        public readonly struct GradientVarBindings
        {
            readonly string[] m_SlotNames;
            // Raw handles of the whole var() construct captured at read time, so fallback
            // arguments survive the write; null entries fall back to a bare var(name).
            readonly StyleValueHandle[][] m_SlotHandles;
            readonly bool m_HasAny;

            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            internal GradientVarBindings(string[] slotNames)
                : this(slotNames, null)
            {
            }

            internal GradientVarBindings(string[] slotNames, StyleValueHandle[][] slotHandles)
            {
                m_SlotNames = slotNames;
                m_SlotHandles = slotHandles;
                m_HasAny = false;
                if (slotNames != null)
                {
                    foreach (var name in slotNames)
                    {
                        if (name != null)
                        {
                            m_HasAny = true;
                            break;
                        }
                    }
                }
            }

            public bool hasAny => m_HasAny;

            public string GetName(int slot)
                => m_SlotNames != null && slot >= 0 && slot < m_SlotNames.Length ? m_SlotNames[slot] : null;

            internal StyleValueHandle[] GetHandles(int slot)
                => m_SlotHandles != null && slot >= 0 && slot < m_SlotHandles.Length ? m_SlotHandles[slot] : null;

            public static GradientVarBindings none => default;

            // Returns a copy with the given slot cleared. Used to drop the var reference for a
            // slot whose concrete value the user just changed, so the write emits the new value
            // instead of re-emitting the (now stale) var().
            public GradientVarBindings WithoutSlot(int slot)
            {
                if (m_SlotNames == null || slot < 0 || slot >= m_SlotNames.Length || m_SlotNames[slot] == null)
                    return this;
                var names = (string[])m_SlotNames.Clone();
                names[slot] = null;
                var handles = m_SlotHandles;
                if (handles != null && slot < handles.Length && handles[slot] != null)
                {
                    handles = (StyleValueHandle[][])handles.Clone();
                    handles[slot] = null;
                }
                return new GradientVarBindings(names, handles);
            }

            // Drops the raw handles captured at read time. Needed when bindings decoded from
            // one sheet are re-emitted into another, where handle indices would be meaningless.
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            internal GradientVarBindings WithoutHandles() => new GradientVarBindings(m_SlotNames);

            // Restores the raw handles captured at read time for slots still bound to the same
            // variable name; matched by name so bindings survive slot shifts.
            [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
            internal GradientVarBindings WithHandlesFrom(in GradientVarBindings source)
            {
                if (m_SlotNames == null || source.m_SlotHandles == null)
                    return this;

                StyleValueHandle[][] handles = null;
                for (int i = 0; i < m_SlotNames.Length; ++i)
                {
                    if (m_SlotNames[i] == null)
                        continue;
                    var match = source.FindHandlesByName(m_SlotNames[i]);
                    if (match == null)
                        continue;
                    handles ??= new StyleValueHandle[m_SlotNames.Length][];
                    handles[i] = match;
                }

                return handles == null ? this : new GradientVarBindings(m_SlotNames, handles);
            }

            StyleValueHandle[] FindHandlesByName(string name)
            {
                if (m_SlotHandles == null || m_SlotNames == null)
                    return null;
                for (int i = 0; i < m_SlotHandles.Length && i < m_SlotNames.Length; ++i)
                {
                    if (m_SlotHandles[i] != null && m_SlotNames[i] == name)
                        return m_SlotHandles[i];
                }
                return null;
            }

            // Slot indices per the scheme documented above the struct.
            public static int AngleSlot() => 0;
            public static int RadialShapeSlot() => 0;
            public static int RadialExtentSlot() => 1;
            public static int RadialPositionXSlot() => 2;
            public static int RadialPositionYSlot() => 3;
            public static int StopColorSlot(int stopIndex, bool isLinear) => (isLinear ? 1 : 4) + 2 * stopIndex;
            public static int StopPositionSlot(int stopIndex, bool isLinear) => (isLinear ? 2 : 5) + 2 * stopIndex;
        }

        /// <summary>
        /// Reads the var() references of the currently stored gradient value, keyed by the
        /// slot scheme of <see cref="GradientVarBindings"/>. Uses <paramref name="value"/>
        /// (the new gradient about to be written) to anchor the stop count; any structural
        /// mismatch drops all bindings. <paramref name="resolveVariableColor"/> tells a leading
        /// var() holding a color (first stop) from one holding a prefix value (angle, shape).
        /// </summary>
        public bool TryReadGradientVarBindings(
            StyleSheet styleSheet,
            in BackgroundGradient value,
            out GradientVarBindings bindings,
            Func<string, Color?> resolveVariableColor = null)
        {
            bindings = GradientVarBindings.none;

            var stops = value.stops;
            if (value.IsEmpty() || stops == null || stops.Length == 0)
                return false;

            if (handleCount < 2 || !styleSheet.TryReadFunction(m_Values[0], out var function))
                return false;

            bool isLinear = function == StyleValueFunction.LinearGradient;
            if (function != StyleValueFunction.LinearGradient && function != StyleValueFunction.RadialGradient)
                return false;
            if (isLinear != (value.type == GradientType.Linear))
                return false;

            // Tokenize the flat args: a var() construct (Function(Var) + Float(n) + n handles,
            // fallback commas included) collapses to a single token carrying its variable name.
            var tokens = new List<(int handleIndex, string varName, int spanLength)>(handleCount - 2);
            int cursor = 2;
            while (cursor < handleCount)
            {
                if (m_Values[cursor].IsVarFunction())
                {
                    if (cursor + 2 >= handleCount ||
                        !styleSheet.TryReadFloat(m_Values[cursor + 1], out var innerCount) ||
                        !styleSheet.TryReadVariable(m_Values[cursor + 2], out var varName))
                        return false;
                    tokens.Add((cursor, varName, 2 + (int)innerCount));
                    cursor += 2 + (int)innerCount;
                }
                else
                {
                    tokens.Add((cursor, null, 1));
                    ++cursor;
                }
            }

            bool IsComma(int t) => tokens[t].varName == null
                && m_Values[tokens[t].handleIndex].valueType == StyleValueType.CommaSeparator;

            // Split into comma-separated segments.
            var segments = new List<(int start, int count)>();
            int segStart = 0;
            for (int t = 0; t <= tokens.Count; ++t)
            {
                if (t == tokens.Count || IsComma(t))
                {
                    segments.Add((segStart, t - segStart));
                    segStart = t + 1;
                }
            }

            bool IsStopPosition(int t)
            {
                if (tokens[t].varName != null)
                    return false;
                var type = m_Values[tokens[t].handleIndex].valueType;
                return type == StyleValueType.Dimension || type == StyleValueType.Float;
            }

            // A value truncated to MaxStops breaks count anchoring, so classify the leading segment first.
            bool? IsStopSegment(int start, int count)
            {
                if (count == 0)
                    return null;
                var (handleIndex, varName, _) = tokens[start];
                if (varName != null)
                {
                    if (resolveVariableColor?.Invoke(varName) != null)
                        return true;
                    return count > 1 && isLinear && IsStopPosition(start + 1) ? true : (bool?)null;
                }

                var handle = m_Values[handleIndex];
                if (handle.valueType == StyleValueType.Color)
                    return true;
                if (styleSheet.TryReadEnum(handle, out string ident))
                {
                    if (isLinear ? string.Equals(ident, "to", StringComparison.OrdinalIgnoreCase) : StylePropertyReader.IsRadialGradientPrefixKeyword(ident))
                        return false;
                    return StyleSheetColor.TryGetColor(ident, out _) ? true : (bool?)null;
                }
                if (isLinear && (handle.valueType == StyleValueType.Dimension || handle.valueType == StyleValueType.Float))
                    return false;
                return null;
            }

            bool hasPrefix;
            var leadingIsStop = IsStopSegment(segments[0].start, segments[0].count);
            if (leadingIsStop.HasValue)
                hasPrefix = !leadingIsStop.Value;
            else if (segments.Count == stops.Length + 1)
                hasPrefix = true;
            else if (segments.Count == stops.Length)
                hasPrefix = false;
            else
                return false;

            int stopSegmentCount = segments.Count - (hasPrefix ? 1 : 0);
            bool isTruncated = stops.Length == UnmanagedBackgroundGradient.MaxStops && stopSegmentCount > stops.Length;
            if (stopSegmentCount != stops.Length && !isTruncated)
                return false;

            int stopSlotBase = isLinear ? 1 : 4;
            var slotNames = new string[stopSlotBase + 2 * stops.Length];
            var slotHandles = new StyleValueHandle[slotNames.Length][];

            void Bind(int slot, int t)
            {
                var (handleIndex, varName, spanLength) = tokens[t];
                slotNames[slot] = varName;
                if (varName == null)
                    return;
                var copy = new StyleValueHandle[spanLength];
                Array.Copy(m_Values, handleIndex, copy, 0, spanLength);
                slotHandles[slot] = copy;
            }

            if (hasPrefix)
            {
                var (start, count) = segments[0];
                if (isLinear)
                {
                    // Only a lone var binds; a keyword form (`to bottom`) has nothing to preserve.
                    if (count == 1)
                        Bind(0, start);
                }
                else
                {
                    int atIndex = -1;
                    for (int t = start; t < start + count; ++t)
                    {
                        if (tokens[t].varName == null &&
                            styleSheet.TryReadEnum(m_Values[tokens[t].handleIndex], out string ident) &&
                            ident == "at")
                        {
                            atIndex = t;
                            break;
                        }
                    }

                    // A lone var before `at` is ambiguous (shape or extent) and stays unbound;
                    // an extent var is unambiguous right after an explicit shape keyword.
                    int prefixEnd = atIndex >= 0 ? atIndex : start + count;
                    if (prefixEnd - start == 2 && tokens[start].varName == null
                        && tokens[start + 1].varName != null
                        && styleSheet.TryReadEnum(m_Values[tokens[start].handleIndex], out string shape)
                        && (shape == "circle" || shape == "ellipse"))
                    {
                        Bind(GradientVarBindings.RadialExtentSlot(), start + 1);
                    }

                    if (atIndex >= 0)
                    {
                        if (atIndex + 1 < start + count)
                            Bind(2, atIndex + 1);
                        if (atIndex + 2 < start + count)
                            Bind(3, atIndex + 2);
                    }
                }
            }

            for (int i = 0; i < stops.Length; ++i)
            {
                var (start, count) = segments[hasPrefix ? i + 1 : i];
                if (count < 1 || count > 2)
                    return false;
                Bind(stopSlotBase + 2 * i, start);
                if (count == 2)
                    Bind(stopSlotBase + 2 * i + 1, start + 1);
            }

            bindings = new GradientVarBindings(slotNames, slotHandles);
            return true;
        }

        /// <summary>
        /// Same as <see cref="SetBackgroundGradient(StyleSheet, BackgroundGradient)"/>, but
        /// re-emits a var() reference for every slot bound in <paramref name="bindings"/>.
        /// </summary>
        public void SetBackgroundGradient(StyleSheet styleSheet, BackgroundGradient value, in GradientVarBindings bindings)
        {
            if (value.IsEmpty())
            {
                SetSize(ref m_Values, 1);
                m_Values[0] = new StyleValueHandle((int)StyleValueKeyword.None, StyleValueType.Keyword);
                requireVariableResolve = false;
                return;
            }

            var plan = new List<HandleWriteOp>(8 + (value.stops?.Length ?? 0) * 3);

            // Local copy: `in` parameters cannot be captured by local functions.
            var boundNames = bindings;
            bool hasVar = false;
            bool hasRawVar = false;
            bool TryAddVar(int slot)
            {
                // Raw handles captured at read time re-emit the whole construct verbatim,
                // preserving var() fallback arguments.
                var raw = boundNames.GetHandles(slot);
                if (raw != null)
                {
                    plan.Add(HandleWriteOp.Raw(raw));
                    hasVar = true;
                    hasRawVar = true;
                    return true;
                }

                var name = boundNames.GetName(slot);
                if (name == null)
                    return false;
                plan.Add(HandleWriteOp.Var(name));
                hasVar = true;
                return true;
            }

            plan.Add(HandleWriteOp.Function(value.type == GradientType.Linear
                ? StyleValueFunction.LinearGradient
                : StyleValueFunction.RadialGradient));

            // Arg-count slot is backfilled once we know how many we wrote.
            int argCountSlot = plan.Count;
            plan.Add(HandleWriteOp.Float(0f));
            int argStart = plan.Count;

            bool hasPrefix;
            if (value.type == GradientType.Linear)
            {
                if (!TryAddVar(0))
                {
                    if (value.angleIsToCorner)
                    {
                        // Only the keywords keep the corner, an angle doesn't.
                        BackgroundGradient.GetCornerKeywords(value.angle, out var vertical, out var horizontal);
                        plan.Add(HandleWriteOp.EnumIdent("to"));
                        plan.Add(HandleWriteOp.EnumIdent(vertical));
                        plan.Add(HandleWriteOp.EnumIdent(horizontal));
                    }
                    else
                    {
                        // Explicit unit — writer→parser stable, no `to bottom` guesswork.
                        plan.Add(HandleWriteOp.Dimension(GradientAngleToDimension(value.angle, value.angleUnit)));
                    }
                }
                hasPrefix = true;
            }
            else
            {
                // Elide CSS defaults (`ellipse farthest-corner at 50% 50%`).
                // A var-bound extent is always written out, even when it resolves to the default.
                bool isCircle = value.shape == BackgroundGradientShape.Circle;
                bool sizeIsDefault = value.size == BackgroundGradientSize.FarthestCorner
                                  && boundNames.GetName(GradientVarBindings.RadialExtentSlot()) == null;
                bool positionIsDefault = Mathf.Approximately(value.position.x, 0.5f)
                                      && Mathf.Approximately(value.position.y, 0.5f)
                                      && boundNames.GetName(GradientVarBindings.RadialPositionXSlot()) == null
                                      && boundNames.GetName(GradientVarBindings.RadialPositionYSlot()) == null;

                if (isCircle)
                    plan.Add(HandleWriteOp.EnumIdent("circle"));

                if (!sizeIsDefault)
                {
                    // Emit the shape with the extent for clarity, even though the parser accepts
                    // extent alone; the shape also anchors the extent var on the next read.
                    if (!isCircle)
                        plan.Add(HandleWriteOp.EnumIdent("ellipse"));
                    if (!TryAddVar(GradientVarBindings.RadialExtentSlot()))
                    {
                        string extent = value.size switch
                        {
                            BackgroundGradientSize.ClosestSide => "closest-side",
                            BackgroundGradientSize.ClosestCorner => "closest-corner",
                            BackgroundGradientSize.FarthestSide => "farthest-side",
                            _ => "farthest-corner",
                        };
                        plan.Add(HandleWriteOp.EnumIdent(extent));
                    }
                }

                if (!positionIsDefault)
                {
                    plan.Add(HandleWriteOp.EnumIdent("at"));
                    if (!TryAddVar(2))
                        plan.Add(HandleWriteOp.Dimension(new Dimension(RoundUnitConversion(value.position.x * 100.0), Dimension.Unit.Percent)));
                    if (!TryAddVar(3))
                        plan.Add(HandleWriteOp.Dimension(new Dimension(RoundUnitConversion(value.position.y * 100.0), Dimension.Unit.Percent)));
                }

                hasPrefix = isCircle || !sizeIsDefault || !positionIsDefault;
            }

            // Comma before stops only when a prefix was actually emitted.
            if (hasPrefix)
                plan.Add(HandleWriteOp.CommaSeparator());

            var stops = value.stops;
            int stopSlotBase = value.type == GradientType.Linear ? 1 : 4;

            // Drop explicit positions when they match what the parser would auto-distribute,
            // unless a position slot is var-bound and must be re-emitted.
            bool omitPositions = AreStopsAutoDistributed(stops);
            for (int i = 0; omitPositions && i < stops.Length; ++i)
            {
                if (boundNames.GetName(stopSlotBase + 2 * i + 1) != null)
                    omitPositions = false;
            }

            for (int i = 0; i < stops.Length; ++i)
            {
                var stop = stops[i];
                if (!TryAddVar(stopSlotBase + 2 * i))
                    plan.Add(HandleWriteOp.Color(stop.color));
                if (!omitPositions && !TryAddVar(stopSlotBase + 2 * i + 1) && !stop.positionIsAuto)
                {
                    plan.Add(stop.positionIsPercent
                        ? HandleWriteOp.Dimension(new Dimension(RoundUnitConversion(stop.position * 100.0), Dimension.Unit.Percent))
                        : HandleWriteOp.Dimension(new Dimension(stop.position, Dimension.Unit.Pixel)));
                }
                if (i < stops.Length - 1)
                    plan.Add(HandleWriteOp.CommaSeparator());
            }

            int argCount = plan.Count - argStart;
            plan[argCountSlot] = HandleWriteOp.Float(argCount);

            int totalHandles = 0;
            for (int i = 0; i < plan.Count; ++i)
                totalHandles += plan[i].handleCount;

            SetSize(ref m_Values, totalHandles);
            // Re-emitted raw var() handles alias value-table entries; stale recycled
            // handles must not be written in place over them, so force the append path.
            if (hasRawVar)
                Array.Clear(m_Values, 0, m_Values.Length);
            int index = 0;
            for (int i = 0; i < plan.Count; ++i)
                plan[i].Apply(styleSheet, m_Values, ref index);

            requireVariableResolve = hasVar;

            // Newly written var names must be re-registered in the sheet's variable-name id
            // cache before the next apply, or the resolver won't find them until reimport.
            if (hasVar)
                styleSheet.RequestRebuild(StyleSheet.RebuildOptions.Synchronous);
        }

        // Unit conversions amplify float noise (0.3f * 100f == 30.000002f); rounding in
        // double keeps authored values stable under CoreCLR's round-trippable ToString.
        static float RoundUnitConversion(double value) => (float)Math.Round(value, 4);

        static Dimension GradientAngleToDimension(float radians, AngleUnit unit)
        {
            var (perRadian, dimensionUnit) = unit switch
            {
                AngleUnit.Gradian => (200.0 / Math.PI, Dimension.Unit.Gradian),
                AngleUnit.Radian => (1.0, Dimension.Unit.Radian),
                AngleUnit.Turn => (0.5 / Math.PI, Dimension.Unit.Turn),
                _ => (180.0 / Math.PI, Dimension.Unit.Degree),
            };
            return new Dimension((float)Math.Round(radians * perRadian, Angle.GetPrecision(unit)), dimensionUnit);
        }

        // True when stops match the parser's auto-distribute (percent 0..100 evenly).
        static bool AreStopsAutoDistributed(BackgroundGradientStop[] stops)
        {
            if (stops == null || stops.Length < 2)
                return false;
            const float kTol = 1e-4f;
            for (int i = 0; i < stops.Length; ++i)
            {
                if (!stops[i].positionIsPercent)
                    return false;
                float expected = (float)i / (stops.Length - 1);
                if (Mathf.Abs(stops[i].position - expected) > kTol)
                    return false;
            }
            return true;
        }

        // Deferred handle-write op so the arg-count slot can be backfilled in one pass.
        struct HandleWriteOp
        {
            StyleValueType m_Type;
            StyleValueFunction m_Func;
            float m_Float;
            Dimension m_Dim;
            Color m_Color;
            string m_Str;
            StyleValueHandle[] m_RawHandles;

            public static HandleWriteOp Function(StyleValueFunction f)
                => new() { m_Type = StyleValueType.Function, m_Func = f };
            public static HandleWriteOp Float(float v)
                => new() { m_Type = StyleValueType.Float, m_Float = v };
            public static HandleWriteOp Dimension(Dimension d)
                => new() { m_Type = StyleValueType.Dimension, m_Dim = d };
            public static HandleWriteOp Color(Color c)
                => new() { m_Type = StyleValueType.Color, m_Color = c };
            public static HandleWriteOp EnumIdent(string s)
                => new() { m_Type = StyleValueType.Enum, m_Str = s };
            public static HandleWriteOp CommaSeparator()
                => new() { m_Type = StyleValueType.CommaSeparator };
            public static HandleWriteOp Var(string name)
                => new() { m_Type = StyleValueType.Variable, m_Str = name };
            public static HandleWriteOp Raw(StyleValueHandle[] handles)
                => new() { m_Type = StyleValueType.Variable, m_RawHandles = handles };

            // A var() reference expands to Function(Var) + Float(1) + Variable;
            // raw handles re-emit a captured construct verbatim.
            public int handleCount => m_Type == StyleValueType.Variable ? (m_RawHandles?.Length ?? 3) : 1;

            public void Apply(StyleSheet sheet, StyleValueHandle[] values, ref int index)
            {
                switch (m_Type)
                {
                    case StyleValueType.Function:
                        sheet.WriteFunction(ref values[index++], m_Func);
                        break;
                    case StyleValueType.Float:
                        sheet.WriteFloat(ref values[index++], m_Float);
                        break;
                    case StyleValueType.Dimension:
                        sheet.WriteDimension(ref values[index++], m_Dim);
                        break;
                    case StyleValueType.Color:
                        sheet.WriteColor(ref values[index++], m_Color);
                        break;
                    case StyleValueType.Enum:
                        sheet.WriteEnumAsString(ref values[index++], m_Str);
                        break;
                    case StyleValueType.CommaSeparator:
                        sheet.WriteCommaSeparator(ref values[index++]);
                        break;
                    case StyleValueType.Variable:
                        if (m_RawHandles != null)
                        {
                            for (int i = 0; i < m_RawHandles.Length; ++i)
                                values[index++] = m_RawHandles[i];
                            break;
                        }
                        sheet.WriteFunction(ref values[index++], StyleValueFunction.Var);
                        sheet.WriteFloat(ref values[index++], 1f);
                        sheet.WriteVariable(ref values[index++], m_Str);
                        break;
                }
            }
        }

        /// <summary>
        /// Tries to read a <see cref="Object"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetBackground(StyleSheet styleSheet, out Background value)
        {
            if (handleCount == 1)
            {
                if (styleSheet.TryReadAssetReference(m_Values[0], out var objectValue))
                {
                    value = Background.FromObject(objectValue);
                    return !value.IsEmpty();
                }
            }

            value = null;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="Object"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetAssetReference(StyleSheet styleSheet, Object value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteAssetReference(ref m_Values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="Object"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetAssetReference(StyleSheet styleSheet, out Object value)
        {
            if (handleCount == 1)
                return styleSheet.TryReadAssetReference(m_Values[0], out value);

            value = null;
            return false;
        }

        /// <summary>
        /// Tries to read a <typeparamref name="TObject"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetAssetReference<TObject>(StyleSheet styleSheet, out TObject value)
            where TObject : Object
        {
            if (TryGetAssetReference(styleSheet, out Object objectValue) &&
                objectValue is TObject typedValue)
            {
                value = typedValue;
                return true;
            }
            value = null;
            return false;
        }

        /// <summary>
        /// Sets a missing asset reference url as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The url.</param>
        public void SetMissingAssetReferenceUrl(StyleSheet styleSheet, string value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteMissingAssetReferenceUrl(ref m_Values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a missing asset reference url from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetMissingAssetReferenceUrl(StyleSheet styleSheet, out string value)
        {
            if (handleCount == 1)
                return styleSheet.TryReadMissingAssetReferenceUrl(m_Values[0], out value);

            value = null;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="ScalableImage"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The url.</param>
        public void SetScalableImage(StyleSheet styleSheet, ScalableImage value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteScalableImage(ref m_Values[0], value);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="ScalableImage"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetScalableImage(StyleSheet styleSheet, out ScalableImage value)
        {
            if (handleCount == 1)
                return styleSheet.TryReadScalableImage(m_Values[0], out value);

            value = default;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="StyleKeyword"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetKeyword(StyleSheet styleSheet, StyleKeyword value)
        {
            SetKeyword(styleSheet, value.ToStyleValueKeyword());
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="StyleKeyword"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetKeyword(StyleSheet styleSheet, out StyleKeyword value)
        {
            if (handleCount == 1)
                return TryReadKeyword(styleSheet, ref m_Values[0], out value);

            value = default;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="BackgroundRepeat"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetBackgroundRepeat(StyleSheet styleSheet, BackgroundRepeat value)
        {
            SetSize(ref m_Values, 2);
            styleSheet.WriteEnum(ref values[0], value.x);
            styleSheet.WriteEnum(ref values[1], value.y);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="BackgroundRepeat"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetBackgroundRepeat(StyleSheet styleSheet, out BackgroundRepeat value)
        {
            if (handleCount is <= 0 or > 2)
            {
                value = default;
                return false;
            }

            var val1 = new StylePropertyValue { handle = values[0], sheet = styleSheet };
            var val2 = handleCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadBackgroundRepeat(handleCount, val1, val2);
            return true;
        }

        /// <summary>
        /// Sets a <see cref="BackgroundSize"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetBackgroundSize(StyleSheet styleSheet, BackgroundSize value)
        {
            switch (value.sizeType)
            {
                case BackgroundSizeType.Length:
                    SetSize(ref m_Values, 2);
                    styleSheet.WriteLength(ref values[0], value.x);
                    styleSheet.WriteLength(ref values[1], value.y);
                    break;
                case BackgroundSizeType.Cover:
                    SetSize(ref m_Values, 1);
                    styleSheet.WriteKeyword(ref values[0], StyleValueKeyword.Cover);
                    break;
                case BackgroundSizeType.Contain:
                    SetSize(ref m_Values, 1);
                    styleSheet.WriteKeyword(ref values[0], StyleValueKeyword.Contain);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="BackgroundSize"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetBackgroundSize(StyleSheet styleSheet, out BackgroundSize value)
        {
            if (handleCount is <= 0 or > 2)
            {
                value = default;
                return false;
            }

            var val1 = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var val2 = handleCount > 1 ? new StylePropertyValue() { handle = values[1], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadBackgroundSize(handleCount, val1, val2);
            return true;
        }

        /// <summary>
        /// Sets a <see cref="BackgroundPosition"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetBackgroundPosition(StyleSheet styleSheet, BackgroundPosition value)
        {
            if (value.keyword == BackgroundPositionKeyword.Center)
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteEnum(ref values[0], value.keyword);
                requireVariableResolve = false;
                return;
            }

            SetSize(ref m_Values, 2);
            styleSheet.WriteEnum(ref values[0], value.keyword);
            styleSheet.WriteDimension(ref values[1], value.offset.ToDimension());
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="BackgroundPosition"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <param name="axis">The axis to use if the value has not provided it.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        internal bool TryGetBackgroundPosition(StyleSheet styleSheet, out BackgroundPosition value, BackgroundPosition.Axis axis)
        {
            if (handleCount is <= 0 or > 2)
            {
                value = default;
                return false;
            }

            var val1 = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var val2 = handleCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadBackgroundPosition(handleCount, val1, val2, axis == BackgroundPosition.Axis.Horizontal
                ? BackgroundPositionKeyword.Left
                : BackgroundPositionKeyword.Top);
            return true;
        }

        /// <summary>
        /// Sets a <see cref="int"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetInt(StyleSheet styleSheet, int value)
        {
            SetFloat(styleSheet, value);
        }

        /// <summary>
        /// Tries to read a <see cref="int"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetInt(StyleSheet styleSheet, out int value)
        {
            if (TryGetFloat(styleSheet, out var floatValue))
            {
                value = (int)floatValue;
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="Length"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetLength(StyleSheet styleSheet, Length value)
        {
            if (value.IsAuto())
                SetKeyword(styleSheet, StyleValueKeyword.Auto);
            else if (value.IsNone())
                SetKeyword(styleSheet, StyleValueKeyword.None);
            else
                SetDimension(styleSheet, value.ToDimension());
        }

        /// <summary>
        /// Tries to read a <see cref="Length"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetLength(StyleSheet styleSheet, out Length value)
        {
            if (handleCount != 1)
            {
                value = default;
                return false;
            }

            if (styleSheet.TryReadKeyword(m_Values[0], out var keyword))
            {
                switch (keyword)
                {
                    case StyleValueKeyword.Initial:
                        value = default;
                        return true;
                    case StyleValueKeyword.Auto:
                        value = Length.Auto();
                        return true;
                    case StyleValueKeyword.None:
                        value = Length.None();
                        return true;
                    default:
                        value = default;
                        return false;
                }
            }

            if (styleSheet.TryReadDimension(m_Values[0], out var dimension) && dimension.IsLength())
            {
                value = dimension.ToLength();
                return true;
            }
            value = default;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="Translate"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetTranslate(StyleSheet styleSheet, Translate value)
        {
            if (value.IsNone())
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteKeyword(ref m_Values[0], StyleValueKeyword.None);
                return;
            }

            if (value.z == 0.0f)
            {
                SetSize(ref m_Values, 2);
                styleSheet.WriteDimension(ref m_Values[0], value.x.ToDimension());
                styleSheet.WriteDimension(ref m_Values[1], value.y.ToDimension());
                return;
            }

            SetSize(ref m_Values, 3);
            styleSheet.WriteDimension(ref m_Values[0], value.x.ToDimension());
            styleSheet.WriteDimension(ref m_Values[1], value.y.ToDimension());
            styleSheet.WriteDimension(ref m_Values[2], new Length(value.z).ToDimension());
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="Translate"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetTranslate(StyleSheet styleSheet, out Translate value)
        {
            if (handleCount is <= 0 or > 3)
            {
                value = default;
                return false;
            }

            var valCount = handleCount;
            var x = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var y = valCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;
            var z = valCount > 2 ? new StylePropertyValue { handle = values[2], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadTranslate(valCount, x, y, z);
            return true;
        }

        /// <summary>
        /// Sets a <see cref="Ratio"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetRatio(StyleSheet styleSheet, Ratio value)
        {
            SetSize(ref m_Values, 1);
            styleSheet.WriteRatio(ref m_Values[0], value);
        }

        /// <summary>
        /// Sets a <see cref="GridLine"/> as the current value (CSS Grid). Written as tokens
        /// (auto | &lt;line&gt; | span &lt;n&gt;) so it round-trips through the reader.
        /// </summary>
        public void SetGridLine(StyleSheet styleSheet, GridLine value)
        {
            if (value.isSpan)
            {
                SetSize(ref m_Values, 2);
                styleSheet.WriteEnumAsString(ref m_Values[0], "span");
                styleSheet.WriteFloat(ref m_Values[1], value.span);
            }
            else
            {
                SetSize(ref m_Values, 1);
                if (value.isAuto)
                    styleSheet.WriteKeyword(ref m_Values[0], StyleValueKeyword.Auto);
                else
                    styleSheet.WriteFloat(ref m_Values[0], value.line);
            }
        }

        /// <summary>
        /// Tries to read a <see cref="Ratio"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetRatio(StyleSheet styleSheet, out Ratio value)
        {
            if (handleCount != 1)
            {
                value = default;
                return false;
            }

            if (styleSheet.TryReadRatio(m_Values[0], out value))
            {
                return true;
            }

            value = Ratio.Auto();
            return false;
        }

        /// <summary>
        /// Sets a <see cref="Rotate"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetRotate(StyleSheet styleSheet, Rotate value)
        {
            if (value.IsNone())
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteKeyword(ref values[0], StyleValueKeyword.None);
                requireVariableResolve = false;
                return;
            }

            if (value.axis == Vector3.forward)
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteAngle(ref values[0], value.angle);
                requireVariableResolve = false;
                return;
            }

            SetSize(ref m_Values, 4);
            var axis = value.axis;
            styleSheet.WriteFloat(ref values[0], axis.x);
            styleSheet.WriteFloat(ref values[1], axis.y);
            styleSheet.WriteFloat(ref values[2], axis.z);
            styleSheet.WriteAngle(ref values[3], value.angle);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="Rotate"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetRotate(StyleSheet styleSheet, out Rotate value)
        {
            if (handleCount is <= 0 or > 4)
            {
                value = default;
                return false;
            }

            var valCount = handleCount;
            var val1 = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var val2 = valCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;
            var val3 = valCount > 2 ? new StylePropertyValue { handle = values[2], sheet = styleSheet } : default;
            var val4 = valCount > 2 ? new StylePropertyValue { handle = values[3], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadRotate(valCount, val1, val2, val3, val4);
            return true;
        }

        /// <summary>
        /// Sets a <see cref="Curvature"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetCurvature(StyleSheet styleSheet, Curvature value)
        {
            if (value.IsNone())
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteKeyword(ref values[0], StyleValueKeyword.None);
                requireVariableResolve = false;
                return;
            }

            // A flat vertical axis round-trips as a single angle (horizontal bend only).
            if (value.y.value == 0f)
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteAngle(ref values[0], value.x);
                requireVariableResolve = false;
                return;
            }

            SetSize(ref m_Values, 2);
            styleSheet.WriteAngle(ref values[0], value.x);
            styleSheet.WriteAngle(ref values[1], value.y);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="Curvature"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetCurvature(StyleSheet styleSheet, out Curvature value)
        {
            if (handleCount is <= 0 or > 2)
            {
                value = default;
                return false;
            }

            var valCount = handleCount;
            var val1 = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var val2 = valCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;

            return StylePropertyReader.TryReadCurvature(valCount, val1, val2, out value);
        }

        /// <summary>
        /// Sets a <see cref="BoxShadow"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetBoxShadow(StyleSheet styleSheet, BoxShadow value)
        {
            requireVariableResolve = false;

            if (value.IsNone())
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteKeyword(ref values[0], StyleValueKeyword.None);
                return;
            }

            var index = 0;
            SetSize(ref m_Values, value.inset ? 6 : 5);
            if (value.inset)
                styleSheet.WriteEnumAsString(ref values[index++], "inset");
            styleSheet.WriteDimension(ref values[index++], new Dimension(value.offset.x, Dimension.Unit.Pixel));
            styleSheet.WriteDimension(ref values[index++], new Dimension(value.offset.y, Dimension.Unit.Pixel));
            styleSheet.WriteDimension(ref values[index++], new Dimension(value.blurRadius, Dimension.Unit.Pixel));
            styleSheet.WriteDimension(ref values[index++], new Dimension(value.spreadRadius, Dimension.Unit.Pixel));
            styleSheet.WriteColor(ref values[index], value.color);
        }

        /// <summary>
        /// Tries to read a <see cref="BoxShadow"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetBoxShadow(StyleSheet styleSheet, out BoxShadow value)
        {
            if (handleCount is <= 0 or > 6)
            {
                value = default;
                return false;
            }

            var valCount = handleCount;
            var val1 = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var val2 = valCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;
            var val3 = valCount > 2 ? new StylePropertyValue { handle = values[2], sheet = styleSheet } : default;
            var val4 = valCount > 3 ? new StylePropertyValue { handle = values[3], sheet = styleSheet } : default;
            var val5 = valCount > 4 ? new StylePropertyValue { handle = values[4], sheet = styleSheet } : default;
            var val6 = valCount > 5 ? new StylePropertyValue { handle = values[5], sheet = styleSheet } : default;

            return StylePropertyReader.TryReadBoxShadow(valCount, val1, val2, val3, val4, val5, val6, out value);
        }

        /// <summary>
        /// Sets a <see cref="BoxShadow"/> as the current value, keeping the variable references whose resolved value
        /// doesn't change.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        /// <param name="variableContext">The variables that the current value's references resolve to.</param>
        public void SetBoxShadow(StyleSheet styleSheet, BoxShadow value, StyleVariableContext variableContext)
        {
            Span<float> lengths = stackalloc float[] { value.offset.x, value.offset.y, value.blurRadius, value.spreadRadius };
            if (value.IsNone() || !TrySetShadowKeepingVariables(styleSheet, variableContext, lengths, value.color, Color.black, false, true, value.inset))
                SetBoxShadow(styleSheet, value);
        }

        /// <summary>
        /// Sets a <see cref="Scale"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetScale(StyleSheet styleSheet, Scale value)
        {
            if (value.IsNone())
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteKeyword(ref values[0], StyleValueKeyword.None);
                requireVariableResolve = false;
                return;
            }

            if (Mathf.Approximately(value.value.z, 1.0f))
            {
                SetSize(ref m_Values, 2);
                styleSheet.WriteFloat(ref values[0], value.value.x);
                styleSheet.WriteFloat(ref values[1], value.value.y);
                requireVariableResolve = false;
                return;
            }

            SetSize(ref m_Values, 3);
            styleSheet.WriteFloat(ref values[0], value.value.x);
            styleSheet.WriteFloat(ref values[1], value.value.y);
            styleSheet.WriteFloat(ref values[2], value.value.z);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="Scale"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetScale(StyleSheet styleSheet, out Scale value)
        {
            if (handleCount is <= 0 or > 3)
            {
                value = default;
                return false;
            }

            var valCount = handleCount;
            var x = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var y = valCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;
            var z = valCount > 2 ? new StylePropertyValue { handle = values[2], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadScale(valCount, x, y, z);
            return true;
        }

        /// <summary>
        /// Sets a <see cref="TextShadow "/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetTextShadow(StyleSheet styleSheet, TextShadow value)
        {
            SetSize(ref m_Values, 4);
            styleSheet.WriteDimension(ref values[0], new Dimension { value = value.offset.x, unit = Dimension.Unit.Pixel });
            styleSheet.WriteDimension(ref values[1], new Dimension { value = value.offset.y, unit = Dimension.Unit.Pixel });
            styleSheet.WriteDimension(ref values[2], new Dimension { value = value.blurRadius, unit = Dimension.Unit.Pixel });
            styleSheet.WriteColor(ref values[3], value.color);
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="TextShadow "/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetTextShadow(StyleSheet styleSheet, out TextShadow  value)
        {
            if (handleCount is <= 0 or > 4)
            {
                value = default;
                return false;
            }

            var valCount = handleCount;
            var val1 = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var val2 = valCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;
            var val3 = valCount > 2 ? new StylePropertyValue { handle = values[2], sheet = styleSheet } : default;
            var val4 = valCount > 3 ? new StylePropertyValue { handle = values[3], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadTextShadow(valCount, val1, val2, val3, val4);
            return true;
        }

        /// <summary>
        /// Sets a <see cref="TextShadow"/> as the current value, keeping the variable references whose resolved value
        /// doesn't change.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        /// <param name="variableContext">The variables that the current value's references resolve to.</param>
        public void SetTextShadow(StyleSheet styleSheet, TextShadow value, StyleVariableContext variableContext)
        {
            Span<float> lengths = stackalloc float[] { value.offset.x, value.offset.y, value.blurRadius };
            if (!TrySetShadowKeepingVariables(styleSheet, variableContext, lengths, value.color, Color.clear, true, false, false))
                SetTextShadow(styleSheet, value);
        }

        // Edits the components of the current value that change, so the others keep their var() references and the
        // author's order. A var() reference counts as one component. False when the current value has no variables, or
        // when a component isn't a single length, color or inset keyword, in which case nothing is changed.
        // insertedLengthsNeedColor: text-shadow reads a third value as the color, so an inserted blur radius needs one after it.
        bool TrySetShadowKeepingVariables(StyleSheet styleSheet, StyleVariableContext variableContext,
            ReadOnlySpan<float> lengths, Color color, Color omittedColor, bool insertedLengthsNeedColor, bool supportsInset, bool inset)
        {
            if (variableContext == null || !ContainsVariable())
                return false;

            using var offsetsHandle = ListPool<int>.Get(out var offsets);
            StyleSheetUtility.GetValueOffsets(styleSheet, m_Values, offsets);

            Span<int> lengthComponents = stackalloc int[lengths.Length];
            Span<float> currentLengths = stackalloc float[lengths.Length];
            var lengthCount = 0;
            var lengthsDone = false;
            var colorComponent = -1;
            var currentColor = omittedColor;
            var insetComponent = -1;
            var resolver = new StyleVariableResolver { variableContext = variableContext };

            for (var i = 0; i < offsets.Count; ++i)
            {
                var value = new StylePropertyValue { sheet = styleSheet, handle = m_Values[offsets[i]] };
                if (value.handle.IsVarFunction())
                {
                    var index = offsets[i];
                    resolver.Init(this, styleSheet, m_Values);
                    if (!resolver.ResolveVarFunction(ref index) || resolver.resolvedValues.Count != 1)
                        return false;
                    value = resolver.resolvedValues[0];
                }

                var valueType = value.handle.valueType;
                if (valueType is StyleValueType.Dimension or StyleValueType.Float)
                {
                    var dimension = value.sheet.ReadDimension(value.handle);
                    if (lengthsDone || lengthCount == lengths.Length || (dimension.unit != Dimension.Unit.Pixel && dimension.unit != Dimension.Unit.Unitless))
                        return false;
                    lengthComponents[lengthCount] = i;
                    currentLengths[lengthCount++] = dimension.value;
                    continue;
                }

                lengthsDone = lengthCount > 0;
                if (supportsInset && insetComponent < 0 && valueType == StyleValueType.Enum &&
                    string.Equals(value.sheet.ReadEnum(value.handle), "inset", StringComparison.OrdinalIgnoreCase))
                    insetComponent = i;
                else if (colorComponent < 0 && value.sheet.TryReadColor(value.handle, out currentColor))
                    colorComponent = i;
                else
                    return false;
            }

            if (lengthCount < 2)
                return false;

            // Omitted trailing lengths are 0. The ones up to the last non-zero length must be written.
            var writtenLengthCount = lengthCount;
            for (var i = lengthCount; i < lengths.Length; ++i)
            {
                if (lengths[i] != 0)
                    writtenLengthCount = i + 1;
            }

            var manipulator = GetManipulator(styleSheet);

            // Replacing a component keeps the component indices, so do it before inserting or removing any.
            for (var i = 0; i < lengthCount; ++i)
            {
                if (currentLengths[i] != lengths[i])
                    manipulator.SetDimension(lengthComponents[i], new Dimension(lengths[i], Dimension.Unit.Pixel));
            }

            if (colorComponent >= 0)
            {
                if (currentColor != color)
                    manipulator.SetColor(colorComponent, color);
            }
            else if (color != omittedColor || (insertedLengthsNeedColor && writtenLengthCount > lengthCount))
                manipulator.AddColor(color);

            var insertLengthsAt = lengthComponents[lengthCount - 1] + 1;
            var removeInset = insetComponent >= 0 && !inset;
            if (removeInset && insetComponent >= insertLengthsAt)
                manipulator.RemoveValue(insetComponent);

            for (var i = lengthCount; i < writtenLengthCount; ++i)
                manipulator.InsertDimension(insertLengthsAt + i - lengthCount, new Dimension(lengths[i], Dimension.Unit.Pixel));

            if (removeInset && insetComponent < insertLengthsAt)
                manipulator.RemoveValue(insetComponent);
            else if (inset && insetComponent < 0)
                manipulator.InsertEnum(0, "inset");

            requireVariableResolve = ContainsVariable();
            return true;
        }

        /// <summary>
        /// Sets a <see cref="TextAutoSize "/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetTextAutoSize(StyleSheet styleSheet, TextAutoSize value)
        {
            if (value.mode == TextAutoSizeMode.None)
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteEnum(ref m_Values[0], value.mode);
                return;
            }

            SetSize(ref m_Values, 3);
            styleSheet.WriteEnum(ref m_Values[0], value.mode);
            styleSheet.WriteDimension(ref values[1], new Dimension { value = value.minSize.value, unit = Dimension.Unit.Pixel });
            styleSheet.WriteDimension(ref values[2], new Dimension { value = value.maxSize.value, unit = Dimension.Unit.Pixel });
        }

        /// <summary>
        /// Tries to read a <see cref="TextAutoSize"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetTextAutoSize(StyleSheet styleSheet, out TextAutoSize value)
        {
            if (handleCount is <= 0 or > 3)
            {
                value = TextAutoSize.None();
                return false;
            }

            var valCount = handleCount;
            var val1 = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var val2 = valCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;
            var val3 = valCount > 2 ? new StylePropertyValue { handle = values[2], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadTextAutoSize(valCount, val1, val2, val3);
            return true;
        }

        /// <summary>
        /// Sets a <see cref="TransformOrigin"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetTransformOrigin(StyleSheet styleSheet, TransformOrigin value)
        {
            var xOffset = GetTransformOriginOffset(value.x, true);
            var yOffset = GetTransformOriginOffset(value.y, false);

            var writeZ = value.z != 0.0f;

            if (!writeZ)
            {
                if (yOffset is TransformOriginOffset.Center)
                {
                    SetSize(ref m_Values, 1);
                    if (xOffset.HasValue)
                        styleSheet.WriteEnum(ref m_Values[0], xOffset.Value);
                    else
                        styleSheet.WriteDimension(ref m_Values[0], value.x.ToDimension());
                    requireVariableResolve = false;
                    return;
                }

                if (xOffset.HasValue && yOffset.HasValue && xOffset.Value == TransformOriginOffset.Center)
                {
                    SetSize(ref m_Values, 1);
                    styleSheet.WriteEnum(ref m_Values[0], yOffset.Value);
                    requireVariableResolve = false;
                    return;
                }
            }

            SetSize(ref m_Values, 2 + (writeZ ? 1 : 0));
            if (xOffset.HasValue)
                styleSheet.WriteEnum(ref m_Values[0], xOffset.Value);
            else
                styleSheet.WriteDimension(ref m_Values[0], value.x.ToDimension());

            if (yOffset.HasValue)
                styleSheet.WriteEnum(ref m_Values[1], yOffset.Value);
            else
                styleSheet.WriteDimension(ref m_Values[1], value.y.ToDimension());

            if (writeZ)
                styleSheet.WriteDimension(ref m_Values[2], new Dimension(value.z, Dimension.Unit.Pixel));
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="TransformOrigin"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetTransformOrigin(StyleSheet styleSheet, out TransformOrigin value)
        {
            if (handleCount is <= 0 or > 3)
            {
                value = default;
                return false;
            }

            var valCount = handleCount;
            var val1 = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var val2 = valCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;
            var val3 = valCount > 2 ? new StylePropertyValue { handle = values[2], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadTransformOrigin(valCount, val1, val2, val3);
            return true;
        }

        /// <summary>
        /// Tries to read a <see cref="Font"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetFont(StyleSheet styleSheet, out Font value)
        {
            if (TryGetAssetReference(styleSheet, out var objectValue) && objectValue is Font fontValue)
            {
                value = fontValue;
                return true;
            }

            value = null;
            return false;
        }

        /// <summary>
        /// Sets a <see cref="FontDefinition"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetFontDefinition(StyleSheet styleSheet, FontDefinition value)
        {
            if (value.fontAsset)
                SetAssetReference(styleSheet, value.fontAsset);
            else if (value.font)
                SetAssetReference(styleSheet, value.font);
            else
                SetAssetReference(styleSheet, null);
        }

        /// <summary>
        /// Tries to read a <see cref="FontDefinition"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetFontDefinition(StyleSheet styleSheet, out FontDefinition value)
        {
            if (TryGetAssetReference(styleSheet, out var objectValue))
            {
                value = FontDefinition.FromObject(objectValue);
                return !value.IsEmpty();
            }

            value = default;
            return false;
        }
        internal static int ArgumentCountForMaterialPropertyValueType(MaterialPropertyValueType type)
        {
            switch (type)
            {
                case MaterialPropertyValueType.Color:
                case MaterialPropertyValueType.Float:
                case MaterialPropertyValueType.Texture:
                    return 1;
                case MaterialPropertyValueType.Vector:
                    return 4;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        /// <summary>
        /// Sets a <see cref="MaterialDefinition"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetMaterialDefinition(StyleSheet styleSheet, MaterialDefinition value)
        {
            int totalSize = 1; // Material reference
            if (value.propertyValues != null)
            {
                foreach (var prop in value.propertyValues)
                    totalSize += ArgumentCountForMaterialPropertyValueType(prop.type) + 3; // Func + ArgCount + Name
            }

            SetSize(ref m_Values, totalSize);

            styleSheet.WriteAssetReference(ref values[0], value.material);

            if (value.propertyValues == null)
                return; // We're done here

            int i = 1;
            foreach (var prop in value.propertyValues)
            {
                styleSheet.WriteFunction(ref values[i++], StyleValueFunction.MaterialProperty);
                styleSheet.WriteFloat(ref values[i++], ArgumentCountForMaterialPropertyValueType(prop.type) + 1);
                styleSheet.WriteString(ref values[i++], prop.name);

                switch (prop.type)
                {
                    case MaterialPropertyValueType.Color:
                        var color = value.GetColor(prop.name);
                        styleSheet.WriteColor(ref values[i++], color);
                        break;
                    case MaterialPropertyValueType.Float:
                        var floatVal = value.GetFloat(prop.name);
                        styleSheet.WriteFloat(ref values[i++], floatVal);
                        break;
                    case MaterialPropertyValueType.Vector:
                        var vector = value.GetVector(prop.name);
                        styleSheet.WriteFloat(ref values[i++], vector.x);
                        styleSheet.WriteFloat(ref values[i++], vector.y);
                        styleSheet.WriteFloat(ref values[i++], vector.z);
                        styleSheet.WriteFloat(ref values[i++], vector.w);
                        break;
                    case MaterialPropertyValueType.Texture:
                        var tex = value.GetTexture(prop.name);
                        styleSheet.WriteAssetReference(ref values[i++], tex);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }
        }

        /// <summary>
        /// Tries to read a <see cref="MaterialDefinition"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetMaterialDefinition(StyleSheet styleSheet, ref UnmanagedMaterialDefinition value)
        {
            if (handleCount < 1)
                return false;

            if (!styleSheet.TryReadAssetReference(values[0], out var matObj))
            {
                if (!styleSheet.TryReadResourcePath(values[0], out var resourcePath))
                    return false;
                else
                    matObj = resourcePath.LoadResource<Material>(1.0f);
            }

            // Read material properties
            using (var tmpList = new UnmanagedTempList<UnmanagedMaterialPropertyValue>(2))
            {
                for (int i = 1; i < values.Length;)
                {
                    var fnType = (StyleValueFunction)values[i++].valueIndex;
                    if (fnType != StyleValueFunction.MaterialProperty)
                        break;

                    if (!styleSheet.TryReadFloat(values[i++], out var ac))
                        return false;

                    int argCount = (int)ac;

                    if (!styleSheet.TryReadString(values[i++], out string propertyName))
                        return false;

                    var valueType = values[i].valueType;
                    var propID = Shader.PropertyToID(propertyName);

                    UnmanagedMaterialPropertyValue propertyValue;

                    if (valueType == StyleValueType.Float)
                    {
                        int vecDim = argCount - 1; // -1 to account for the property name
                        var vec = Vector4.zero;
                        int vecIndex = 0;
                        while (vecIndex < vecDim)
                        {
                            if (!styleSheet.TryReadFloat(values[i++], out var f))
                                return false;
                            vec[vecIndex++] = f;
                        }

                        var type = (vecDim > 1) ? MaterialPropertyValueType.Vector : MaterialPropertyValueType.Float;

                        propertyValue = new UnmanagedMaterialPropertyValue()
                        {
                            name = propID,
                            type = type,
                            packedValue = vec
                        };
                    }
                    else if (valueType == StyleValueType.Color || valueType == StyleValueType.Enum)
                    {
                        if (!styleSheet.TryReadColor(values[i++], out var c))
                            return false;
                        propertyValue = new UnmanagedMaterialPropertyValue()
                        {
                            name = propID,
                            type = MaterialPropertyValueType.Color,
                            packedValue = new Vector4(c.r, c.g, c.b, c.a)
                        };
                    }
                    else if (valueType == StyleValueType.AssetReference || valueType == StyleValueType.ResourcePath || valueType == StyleValueType.MissingAssetReference)
                    {
                        Object tex = null;
                        if (valueType != StyleValueType.MissingAssetReference)
                        {
                            if (values[i].valueType == StyleValueType.AssetReference)
                            {
                                if (!styleSheet.TryReadAssetReference(values[i++], out tex))
                                    return false;
                            }
                            else if (values[i].valueType == StyleValueType.ResourcePath)
                            {
                                if (!styleSheet.TryReadResourcePath(values[i++], out var resourcePath))
                                    return false;
                                tex = resourcePath.LoadResource<Texture>(1.0f);
                            }
                        }
                        else
                            ++i;

                        propertyValue = new UnmanagedMaterialPropertyValue()
                        {
                            name = propID,
                            type = MaterialPropertyValueType.Texture,
                            textureValue = tex != null ? tex.GetEntityId() : EntityId.None
                        };
                    }
                    else
                    {
                        Debug.LogError($"Unexpected value type {valueType} in material property argument");
                        return false;
                    }

                    tmpList.Add(propertyValue);
                }

                var material = matObj as Material;

                value.material = material != null ? material.GetEntityId() : EntityId.None;
                value.propertyValues.CopyFrom(tmpList.Span);
            }

            return true;
        }

        /// <summary>
        /// Sets a <see cref="Cursor"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetCursor(StyleSheet styleSheet, Cursor value)
        {
            if (value.defaultCursorId != 0)
            {
                Debug.LogWarning("Runtime cursors other than the default cursor need to be defined using a texture.");
            }

            // No texture: a null asset reference warns on resolve and serializes as url("").
            if (value.texture == null)
            {
                SetKeyword(styleSheet, StyleValueKeyword.Initial);
                return;
            }

            if (value.hotspot != Vector2.zero)
            {
                SetSize(ref m_Values, 3);
                styleSheet.WriteAssetReference(ref values[0], value.texture);
                styleSheet.WriteFloat(ref values[1], value.hotspot.x);
                styleSheet.WriteFloat(ref values[2], value.hotspot.y);
            }
            else
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteAssetReference(ref values[0], value.texture);
            }

            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="Cursor"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetCursor(StyleSheet styleSheet, out Cursor value)
        {
            if (handleCount is <= 0 or > 3)
            {
                value = default;
                return false;
            }

            var valCount = handleCount;
            var val1 = new StylePropertyValue() { handle = values[0], sheet = styleSheet };
            var val2 = valCount > 1 ? new StylePropertyValue { handle = values[1], sheet = styleSheet } : default;
            var val3 = valCount > 2 ? new StylePropertyValue { handle = values[2], sheet = styleSheet } : default;

            value = StylePropertyReader.ReadCursor(handleCount, val1, val2, val3);
            return true;
        }

        /// <summary>
        /// Sets a <see cref="List{TimeValue}"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetTimeValueList(StyleSheet styleSheet, List<TimeValue> value)
        {
            SetSize(ref m_Values, value.Count * 2 - 1);
            for (var i = 0; i < value.Count; ++i)
            {
                var handleIndex = i * 2;
                styleSheet.WriteDimension(ref values[handleIndex], value[i].ToDimension());
                if (i < value.Count - 1)
                    styleSheet.WriteCommaSeparator(ref values[handleIndex + 1]);
            }
            requireVariableResolve = false;
        }


        // Writes one sizing value (the min or max side of a track, or a plain single track).
        static void WriteGridTrackPart(StyleSheet styleSheet, ref StyleValueHandle handle, float value, GridTrackSizeUnit unit)
        {
            switch (unit)
            {
                case GridTrackSizeUnit.Auto:
                    styleSheet.WriteKeyword(ref handle, StyleValueKeyword.Auto);
                    break;
                case GridTrackSizeUnit.MinContent:
                    styleSheet.WriteEnumAsString(ref handle, "min-content");
                    break;
                case GridTrackSizeUnit.MaxContent:
                    styleSheet.WriteEnumAsString(ref handle, "max-content");
                    break;
                case GridTrackSizeUnit.Percent:
                    styleSheet.WriteDimension(ref handle, new Dimension(value, Dimension.Unit.Percent));
                    break;
                case GridTrackSizeUnit.Fraction:
                    styleSheet.WriteDimension(ref handle, new Dimension(value, Dimension.Unit.Fraction));
                    break;
                default:
                    styleSheet.WriteDimension(ref handle, new Dimension(value, Dimension.Unit.Pixel));
                    break;
            }
        }

        // A repeat(auto-fill|auto-fit, …) pattern is stored in the track's own min/max fields; min != max
        // means the pattern was a minmax(), otherwise it is a plain single track.
        static bool IsMinmaxPattern(GridTrackSize track)
            => track.minValue != track.maxValue || track.minUnit != track.maxUnit;

        // Number of StyleValueHandles a single GridTrackSize occupies once written.
        static int GridTrackHandleCount(GridTrackSize track)
        {
            switch (track.m_Kind)
            {
                case GridTrackKind.Minmax:
                    return 2 + 3;                                        // Function + argCount + [min, comma, max]
                case GridTrackKind.FitContent:
                    return 2 + 1;                                        // Function + argCount + [len]
                case GridTrackKind.AutoFill:
                case GridTrackKind.AutoFit:
                    return 2 + 2 + (IsMinmaxPattern(track) ? (2 + 3) : 1); // Function + argCount + [enum, comma, <pattern>]
                default:
                    return 1;                                           // plain track: single handle
            }
        }

        static void WriteGridTrackSize(StyleSheet styleSheet, StyleValueHandle[] values, ref int index, GridTrackSize track)
        {
            switch (track.m_Kind)
            {
                case GridTrackKind.Minmax:
                    styleSheet.WriteFunction(ref values[index++], StyleValueFunction.Minmax);
                    styleSheet.WriteFloat(ref values[index++], 3);      // min, comma, max
                    WriteGridTrackPart(styleSheet, ref values[index++], track.minValue, track.minUnit);
                    styleSheet.WriteCommaSeparator(ref values[index++]);
                    WriteGridTrackPart(styleSheet, ref values[index++], track.maxValue, track.maxUnit);
                    break;
                case GridTrackKind.FitContent:
                    styleSheet.WriteFunction(ref values[index++], StyleValueFunction.FitContent);
                    styleSheet.WriteFloat(ref values[index++], 1);
                    WriteGridTrackPart(styleSheet, ref values[index++], track.maxValue, track.maxUnit);
                    break;
                case GridTrackKind.AutoFill:
                case GridTrackKind.AutoFit:
                {
                    bool minmaxPattern = IsMinmaxPattern(track);
                    styleSheet.WriteFunction(ref values[index++], StyleValueFunction.Repeat);
                    // Top-level arg count (enum, comma, <pattern>): a nested function counts as one arg,
                    // matching the USS importer and the exporter's walker.
                    styleSheet.WriteFloat(ref values[index++], 3);
                    styleSheet.WriteEnumAsString(ref values[index++], track.m_Kind == GridTrackKind.AutoFill ? "auto-fill" : "auto-fit");
                    styleSheet.WriteCommaSeparator(ref values[index++]);
                    if (minmaxPattern)
                    {
                        styleSheet.WriteFunction(ref values[index++], StyleValueFunction.Minmax);
                        styleSheet.WriteFloat(ref values[index++], 3);
                        WriteGridTrackPart(styleSheet, ref values[index++], track.minValue, track.minUnit);
                        styleSheet.WriteCommaSeparator(ref values[index++]);
                        WriteGridTrackPart(styleSheet, ref values[index++], track.maxValue, track.maxUnit);
                    }
                    else
                    {
                        WriteGridTrackPart(styleSheet, ref values[index++], track.maxValue, track.maxUnit);
                    }
                    break;
                }
                default:
                    WriteGridTrackPart(styleSheet, ref values[index++], track.maxValue, track.maxUnit);
                    break;
            }
        }

        /// <summary>
        /// Sets a <see cref="List{GridTrackSize}"/> as the current value (space-separated track list).
        /// </summary>
        public void SetGridTrackSizeList(StyleSheet styleSheet, List<GridTrackSize> value)
        {
            if (value == null || value.Count == 0)
            {
                SetSize(ref m_Values, 1);
                styleSheet.WriteKeyword(ref values[0], StyleValueKeyword.None);
                requireVariableResolve = false;
                return;
            }

            int total = 0;
            for (var i = 0; i < value.Count; ++i)
                total += GridTrackHandleCount(value[i]);

            SetSize(ref m_Values, total);
            int index = 0;
            for (var i = 0; i < value.Count; ++i)
                WriteGridTrackSize(styleSheet, values, ref index, value[i]);
            requireVariableResolve = false;
        }

        static bool IsRepeatCountEntry(GridTrackTemplateEntry entry)
            => entry.isRepeat && !entry.track.isAutoFill && !entry.track.isAutoFit;

        // Writes an authored track list, keeping repeat(<count>, <track>) entries as repeat() tokens.
        public void SetGridTrackTemplate(StyleSheet styleSheet, IReadOnlyList<GridTrackTemplateEntry> value)
        {
            if (value == null || value.Count == 0)
            {
                SetGridTrackSizeList(styleSheet, null);
                return;
            }

            int total = 0;
            foreach (var entry in value)
                total += GridTrackHandleCount(entry.track) + (IsRepeatCountEntry(entry) ? 4 : 0);

            SetSize(ref m_Values, total);
            int index = 0;
            foreach (var entry in value)
            {
                if (IsRepeatCountEntry(entry))
                {
                    styleSheet.WriteFunction(ref values[index++], StyleValueFunction.Repeat);
                    styleSheet.WriteFloat(ref values[index++], 3); // count, comma, <track>
                    styleSheet.WriteFloat(ref values[index++], entry.repeatCount);
                    styleSheet.WriteCommaSeparator(ref values[index++]);
                }
                WriteGridTrackSize(styleSheet, values, ref index, entry.track);
            }
            requireVariableResolve = false;
        }

        // Reads the authored track list without expanding repeat(<count>, <track>).
        public bool TryGetGridTrackTemplate(StyleSheet styleSheet, List<GridTrackTemplateEntry> value)
        {
            value.Clear();
            if (styleSheet == null || ContainsVariable())
                return false;

            var reader = new StylePropertyReader();
            reader.SetInlineContext(styleSheet, new[] { this }, null);
            if (reader.valueCount == 0)
                return false;
            return reader.ReadGridTrackTemplate(value, 0);
        }

        /// <summary>
        /// Tries to read a <see cref="List{TimeValue}"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetTimeValueList(StyleSheet styleSheet, out List<TimeValue> value)
        {
            if (ContainsVariable())
            {
                value = null;
                return false;
            }

            value = new List<TimeValue>();
            return TryGetTimeValueList(styleSheet, value);
        }

        /// <summary>
        /// Tries to read a <see cref="List{TimeValue}"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetTimeValueList(StyleSheet styleSheet, List<TimeValue> value)
        {
            if (value == null)
                throw new ArgumentNullException(nameof(value));

            value.Clear();

            if (ContainsVariable())
                return false;

            for (var i = 0; i < m_Values.Length; i+=2)
            {
                var commaIndex = i + 1;

                if (!styleSheet.TryReadTimeValue(m_Values[i], out TimeValue timeValue) ||
                    commaIndex < m_Values.Length && values[commaIndex].valueType != StyleValueType.CommaSeparator)
                {
                    value.Clear();
                    return false;
                }
                value.Add(timeValue);
            }

            return true;
        }

        public void SetAnimationIterationCountList(StyleSheet styleSheet, List<AnimationIterationCount> value)
        {
            SetSize(ref m_Values, value.Count * 2 - 1);
            for (var i = 0; i < value.Count; ++i)
            {
                var handleIndex = i * 2;
                styleSheet.WriteAnimationIterationCount(ref values[handleIndex], value[i]);
                if (i < value.Count - 1)
                    styleSheet.WriteCommaSeparator(ref values[handleIndex + 1]);
            }
            requireVariableResolve = false;
        }

        public bool TryGetAnimationIterationCountList(StyleSheet styleSheet, out List<AnimationIterationCount> value)
        {
            if (ContainsVariable())
            {
                value = null;
                return false;
            }

            value = new List<AnimationIterationCount>();
            return TryGetAnimationIterationCountList(styleSheet, value);
        }

        public bool TryGetAnimationIterationCountList(StyleSheet styleSheet, List<AnimationIterationCount> value)
        {
            if (value == null)
                throw new ArgumentNullException(nameof(value));

            value.Clear();

            if (ContainsVariable())
                return false;

            for (var i = 0; i < m_Values.Length; i += 2)
            {
                var commaIndex = i + 1;

                if (!styleSheet.TryReadAnimationIterationCount(m_Values[i], out AnimationIterationCount count) ||
                    commaIndex < m_Values.Length && values[commaIndex].valueType != StyleValueType.CommaSeparator)
                {
                    value.Clear();
                    return false;
                }
                value.Add(count);
            }

            return true;
        }

        /// <summary>
        /// Sets a <see cref="List{StylePropertyName}"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetStylePropertyNameList(StyleSheet styleSheet, List<StylePropertyName> value)
        {
            SetSize(ref m_Values, value.Count * 2 - 1);
            for (var i = 0; i < value.Count; ++i)
            {
                var handleIndex = i * 2;
                styleSheet.WriteStylePropertyName(ref values[handleIndex], value[i]);
                if (i < value.Count - 1)
                    styleSheet.WriteCommaSeparator(ref values[handleIndex + 1]);
            }
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="List{StylePropertyName}"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetStylePropertyNameList(StyleSheet styleSheet, out List<StylePropertyName> value)
        {
            if (ContainsVariable())
            {
                value = null;
                return false;
            }

            value = new List<StylePropertyName>();
            return TryGetStylePropertyNameList(styleSheet, value);
        }

        /// <summary>
        /// Tries to read a <see cref="List{StylePropertyName}"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetStylePropertyNameList(StyleSheet styleSheet, List<StylePropertyName> value)
        {
            if (value == null)
                throw new ArgumentNullException(nameof(value));

            value.Clear();

            if (ContainsVariable())
                return false;

            for (var i = 0; i < m_Values.Length; i+=2)
            {
                var commaIndex = i + 1;

                if (!styleSheet.TryReadStylePropertyName(m_Values[i], out var propertyName) ||
                    commaIndex < m_Values.Length && values[commaIndex].valueType != StyleValueType.CommaSeparator)
                {
                    value.Clear();
                    return false;
                }

                value.Add(propertyName);
            }

            return true;
        }

        /// <summary>
        /// Sets a <see cref="List{EasingFunction}"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetEasingFunctionList(StyleSheet styleSheet, List<EasingFunction> value)
        {
            SetSize(ref m_Values, value.Count * 2 - 1);
            for (var i = 0; i < value.Count; ++i)
            {
                var handleIndex = i * 2;
                styleSheet.WriteEnum(ref values[handleIndex], value[i].mode);
                if (i < value.Count - 1)
                    styleSheet.WriteCommaSeparator(ref values[handleIndex + 1]);
            }
            requireVariableResolve = false;
        }

        /// <summary>
        /// Tries to read a <see cref="List{EasingFunction}"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetEasingFunctionList(StyleSheet styleSheet, out List<EasingFunction> value)
        {
            if (ContainsVariable())
            {
                value = null;
                return false;
            }

            value = new List<EasingFunction>();
            return TryGetEasingFunctionList(styleSheet, value);
        }

        /// <summary>
        /// Tries to read a <see cref="List{EasingFunction}"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetEasingFunctionList(StyleSheet styleSheet, List<EasingFunction> value)
        {
            if (value == null)
                throw new ArgumentNullException(nameof(value));

            value.Clear();

            if (ContainsVariable())
                return false;

            for (var i = 0; i < m_Values.Length; i+=2)
            {
                var commaIndex = i + 1;

                if (!styleSheet.TryReadEnum(m_Values[i], out EasingMode easingMode) ||
                    commaIndex < m_Values.Length && values[commaIndex].valueType != StyleValueType.CommaSeparator)
                {
                    value.Clear();
                    return false;
                }

                value.Add(new EasingFunction(easingMode));
            }

            return true;
        }

        /// <summary>
        /// Sets a <see cref="List{Single}"/> as the current value (comma-separated animation-* longhands).
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetFloatList(StyleSheet styleSheet, List<float> value)
        {
            SetSize(ref m_Values, value.Count * 2 - 1);
            for (var i = 0; i < value.Count; ++i)
            {
                var handleIndex = i * 2;
                styleSheet.WriteFloat(ref values[handleIndex], value[i]);
                if (i < value.Count - 1)
                    styleSheet.WriteCommaSeparator(ref values[handleIndex + 1]);
            }
            requireVariableResolve = false;
        }

        /// <summary>
        /// Sets a <see cref="List{AnimationDirection}"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetAnimationDirectionList(StyleSheet styleSheet, List<AnimationDirection> value)
        {
            SetSize(ref m_Values, value.Count * 2 - 1);
            for (var i = 0; i < value.Count; ++i)
            {
                var handleIndex = i * 2;
                styleSheet.WriteEnum(ref values[handleIndex], value[i]);
                if (i < value.Count - 1)
                    styleSheet.WriteCommaSeparator(ref values[handleIndex + 1]);
            }
            requireVariableResolve = false;
        }

        /// <summary>
        /// Sets a <see cref="List{AnimationPlayState}"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetAnimationPlayStateList(StyleSheet styleSheet, List<AnimationPlayState> value)
        {
            SetSize(ref m_Values, value.Count * 2 - 1);
            for (var i = 0; i < value.Count; ++i)
            {
                var handleIndex = i * 2;
                styleSheet.WriteEnum(ref values[handleIndex], value[i]);
                if (i < value.Count - 1)
                    styleSheet.WriteCommaSeparator(ref values[handleIndex + 1]);
            }
            requireVariableResolve = false;
        }

        /// <summary>
        /// Sets a <see cref="List{UIAnimationClip}"/> as the current value (comma-separated animation-name).
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        public void SetUIAnimationClipList(StyleSheet styleSheet, List<UIAnimationClip> value)
        {
            SetSize(ref m_Values, value.Count * 2 - 1);
            for (var i = 0; i < value.Count; ++i)
            {
                var handleIndex = i * 2;
                styleSheet.WriteAssetReference(ref values[handleIndex], value[i]);
                if (i < value.Count - 1)
                    styleSheet.WriteCommaSeparator(ref values[handleIndex + 1]);
            }
            requireVariableResolve = false;
        }

        /// <summary>
        /// Sets a <see cref="List{FilterFunction}"/> as the current value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The value to store.</param>
        /// <remarks>
        /// </remarks>
        public void SetFilterFunctionList(StyleSheet styleSheet, List<FilterFunction> value)
        {
            // Count the required number of values.
            int valueCount = 0;
            foreach (var ff in value)
                valueCount += GetNumberOfValuesForFilterFunction(ff);

            SetSize(ref m_Values, valueCount);

            int index = 0;
            foreach (var ff in value)
            {
                styleSheet.WriteFunction(ref values[index++], ToStyleValueFunction(ff.type));

                int argCount = ff.parameterCount;
                if (ff.customDefinition != null)
                    ++argCount;

                styleSheet.WriteFloat(ref values[index++], argCount);

                if (ff.customDefinition != null)
                    styleSheet.WriteAssetReference(ref values[index++], ff.customDefinition);

                for (int i = 0; i < ff.parameterCount; ++i)
                    WriteFilterParameter(styleSheet, ref values[index++], ff.GetParameter(i));
            }
        }

        static void WriteFilterParameter(StyleSheet styleSheet, ref StyleValueHandle handle, FilterParameter parameter)
        {
            switch (parameter.type)
            {
                case FilterParameterType.Float when parameter.unit != Dimension.Unit.Unitless:
                    styleSheet.WriteDimension(ref handle, ConvertFilterFloatToDimension(parameter.floatValue, parameter.unit));
                    break;
                case FilterParameterType.Float:
                    styleSheet.WriteFloat(ref handle, parameter.floatValue);
                    break;
                case FilterParameterType.Color:
                    styleSheet.WriteColor(ref handle, parameter.colorValue);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(parameter));
            }
        }

        static bool TryReadFilterParameter(StyleSheet styleSheet, StyleValueHandle handle, out FilterParameter parameter)
        {
            if (styleSheet.TryReadDimension(handle, out var dim))
            {
                parameter = new FilterParameter(ConvertDimensionToFilterFloat(dim), dim.unit);
                return true;
            }

            if (styleSheet.TryReadColor(handle, out var color))
            {
                parameter = new FilterParameter(color);
                return true;
            }

            parameter = default;
            return false;
        }

        /// <summary>
        /// Tries to read a <see cref="List{FilterFunction}"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetFilterFunctionList(StyleSheet styleSheet, out List<FilterFunction> value)
        {
            if (ContainsVariable())
            {
                value = null;
                return false;
            }

            value = new List<FilterFunction>();
            return TryGetFilterFunctionList(styleSheet, value);
        }

        /// <summary>
        /// Tries to read a <see cref="List{FilterFunction}"/> from the <see cref="StyleProperty"/>'s value.
        /// </summary>
        /// <param name="styleSheet">The data store.</param>
        /// <param name="value">The read value.</param>
        /// <returns><see langword="true"/> if the value could be read; <see langword="false"/> otherwise.</returns>
        public bool TryGetFilterFunctionList(StyleSheet styleSheet, List<FilterFunction> value)
        {
            if (value == null)
                throw new ArgumentNullException(nameof(value));

            value.Clear();

            if (ContainsVariable())
                return false;

            for (var i = 0; i < m_Values.Length; )
            {
                if (!styleSheet.TryReadFunction(m_Values[i++], out StyleValueFunction func))
                {
                    value.Clear();
                    return false;
                }

                if (!styleSheet.TryReadFloat(m_Values[i++], out float fCount))
                {
                    value.Clear();
                    return false;
                }

                int argCount = (int)fCount;

                FilterFunctionDefinition customDef = null;
                if (func == StyleValueFunction.CustomFilter && argCount > 0)
                {
                    if (!styleSheet.TryReadAssetReference(m_Values[i++], out var customDefObj))
                    {
                        value.Clear();
                        return false;
                    }

                    customDef = customDefObj as FilterFunctionDefinition;
                    if (customDef == null)
                    {
                        value.Clear();
                        return false;
                    }

                    --argCount;
                }

                var args = new FixedBuffer4<FilterParameter>();
                for (int p = 0; p < argCount; ++p)
                {
                    if (!TryReadFilterParameter(styleSheet, m_Values[i++], out var param))
                    {
                        value.Clear();
                        return false;
                    }

                    if (p < FixedBuffer4<FilterParameter>.Length)
                        args[p] = param;
                }

                if (func == StyleValueFunction.CustomFilter)
                    value.Add(new FilterFunction(customDef, args, argCount));
                else
                    value.Add(new FilterFunction(StyleProperty.ToFilterFunctionType(func), args, argCount));
            }

            return true;
        }

        static internal int GetNumberOfValuesForFilterFunction(FilterFunction ff)
        {
            int valueCount = 0;

            var def = ff.GetDefinition();
            int paramCount = def?.parameters.Length ?? 0;
            if (ff.customDefinition != null)
                ++valueCount; // Filter definition asset

            valueCount += paramCount + 2; // Function type and parameters

            return valueCount;
        }

        static internal FilterFunctionType ToFilterFunctionType(StyleValueFunction function)
        {
            switch (function)
            {
                case StyleValueFunction.CustomFilter:    return FilterFunctionType.Custom;
                case StyleValueFunction.FilterTint:      return FilterFunctionType.Tint;
                case StyleValueFunction.FilterOpacity:   return FilterFunctionType.Opacity;
                case StyleValueFunction.FilterInvert:    return FilterFunctionType.Invert;
                case StyleValueFunction.FilterGrayscale: return FilterFunctionType.Grayscale;
                case StyleValueFunction.FilterSepia:     return FilterFunctionType.Sepia;
                case StyleValueFunction.FilterBlur:      return FilterFunctionType.Blur;
                case StyleValueFunction.FilterContrast:  return FilterFunctionType.Contrast;
                case StyleValueFunction.FilterHueRotate: return FilterFunctionType.HueRotate;
                case StyleValueFunction.FilterDropShadow: return FilterFunctionType.DropShadow;
                default:
                    return FilterFunctionType.None;
            }
        }

        static internal StyleValueFunction ToStyleValueFunction(FilterFunctionType type)
        {
            switch (type)
            {
                case FilterFunctionType.None:      return StyleValueFunction.NoneFilter;
                case FilterFunctionType.Tint:      return StyleValueFunction.FilterTint;
                case FilterFunctionType.Opacity:   return StyleValueFunction.FilterOpacity;
                case FilterFunctionType.Invert:    return StyleValueFunction.FilterInvert;
                case FilterFunctionType.Grayscale: return StyleValueFunction.FilterGrayscale;
                case FilterFunctionType.Sepia:     return StyleValueFunction.FilterSepia;
                case FilterFunctionType.Blur:      return StyleValueFunction.FilterBlur;
                case FilterFunctionType.Contrast:  return StyleValueFunction.FilterContrast;
                case FilterFunctionType.HueRotate: return StyleValueFunction.FilterHueRotate;
                case FilterFunctionType.DropShadow: return StyleValueFunction.FilterDropShadow;
                default:
                    return StyleValueFunction.CustomFilter;
            }
        }

        static internal float ConvertDimensionToFilterFloat(Dimension dim)
        {
            // Convert percentages to 0-1 range.
            // Convert angles to radians.
            // Convert time to seconds.
            switch (dim.unit)
            {
                case Dimension.Unit.Percent:     return dim.value * 0.01f;
                case Dimension.Unit.Degree:      return dim.value * Mathf.Deg2Rad;
                case Dimension.Unit.Turn:        return dim.value * Mathf.PI * 2.0f;
                case Dimension.Unit.Gradian:     return dim.value * Mathf.PI / 200.0f;
                case Dimension.Unit.Millisecond: return dim.value * 0.001f;
                default:
                    return dim.value;
            }
        }

        static internal Dimension ConvertFilterFloatToDimension(float value, Dimension.Unit unit)
        {
            // Counterpart to ConvertDimensionToFilterFloat
            double converted;
            switch (unit)
            {
                case Dimension.Unit.Percent:     converted = value * 100.0; break;
                case Dimension.Unit.Degree:      converted = value * (180.0 / Math.PI); break;
                case Dimension.Unit.Turn:        converted = value / (Math.PI * 2.0); break;
                case Dimension.Unit.Gradian:     converted = value * (200.0 / Math.PI); break;
                case Dimension.Unit.Millisecond: converted = value * 1000.0; break;
                default:
                    return new Dimension(value, unit);
            }

            // The forward conversion is done in float, so 30deg comes back as 30.000002deg without rounding.
            // Use the shortest rounding that still reads back as the same value, so large angles keep their precision.
            for (int digits = k_MinFilterUnitSignificantDigits; digits <= k_MaxFilterUnitSignificantDigits; ++digits)
            {
                var rounded = new Dimension(RoundToSignificantDigits(converted, digits), unit);
                if (ConvertDimensionToFilterFloat(rounded) == value)
                    return rounded;
            }

            return new Dimension((float)converted, unit);
        }

        const int k_MinFilterUnitSignificantDigits = 6;
        const int k_MaxFilterUnitSignificantDigits = 9;

        static float RoundToSignificantDigits(double value, int digits)
        {
            if (value == 0.0 || double.IsNaN(value) || double.IsInfinity(value))
                return (float)value;

            var scale = Math.Pow(10.0, digits - 1 - Math.Floor(Math.Log10(Math.Abs(value))));
            return (float)(Math.Round(value * scale) / scale);
        }

        private static void SetSize(ref StyleValueHandle[] store, int size)
        {
            if (store?.Length == size)
                return;
            store = new StyleValueHandle[size];
        }

        internal static bool TryReadKeyword(StyleSheet styleSheet, ref StyleValueHandle handle, out StyleKeyword value)
        {
            if (handle.valueType == StyleValueType.Keyword)
            {
                var valueKeyword = (StyleValueKeyword)handle.valueIndex;
                switch (valueKeyword)
                {
                    case StyleValueKeyword.Initial:
                        value = StyleKeyword.Initial;
                        return true;
                    case StyleValueKeyword.Auto:
                        value = StyleKeyword.Auto;
                        return true;
                    case StyleValueKeyword.None:
                        value = StyleKeyword.None;
                        return true;
                }
            }

            value = default;
            return false;
        }

        static TransformOriginOffset? GetTransformOriginOffset(Length dim, bool horizontal)
        {
            TransformOriginOffset? offset = null;

            if (Mathf.Approximately(dim.value, 0))
            {
                offset = horizontal ? TransformOriginOffset.Left : TransformOriginOffset.Top;
            }
            else if (dim.unit == LengthUnit.Percent)
            {
                if (Mathf.Approximately(dim.value, 50))
                {
                    offset = TransformOriginOffset.Center;
                }
                else if (Mathf.Approximately(dim.value, 100))
                {
                    offset = horizontal ? TransformOriginOffset.Right : TransformOriginOffset.Bottom;
                }
            }

            return offset;
        }
    }
}
