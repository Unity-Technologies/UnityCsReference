// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Unity.Properties;
using UnityEngine.Bindings;
using UnityEngine.UIElements.StyleSheets;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Makes a text field for entering Angle.
    /// </summary>
    [VisibleToOtherModules("UnityEditor.UIBuilderModule", "UnityEditor.UIToolkitAuthoringModule")]
    [UxmlElement(visibility = LibraryVisibility.Hidden)]
    internal partial class AngleField : TextValueField<Angle>, IValueField<Angle>
    {
        public static readonly BindingId showUnitAsDropdownProperty = nameof(showUnitAsDropdown);

        /// <summary>
        /// USS class name of elements of this type.
        /// </summary>
        public new static readonly string ussClassName = "unity-style-field";
        internal new static readonly UniqueStyleString ussClassNameUnique = new(ussClassName);

        /// <summary>
        /// USS class name of elements of this type.
        /// </summary>
        public static readonly string angleFieldUssClassName = "unity-angle-field";
        internal static readonly UniqueStyleString angleFieldUssClassNameUnique = new(angleFieldUssClassName);

        /// <summary>
        /// USS class name of the visual input in elements of this type.
        /// </summary>
        public new static readonly string inputUssClassName = ussClassName + "__visual-input";
        internal new static readonly UniqueStyleString inputUssClassNameUnique = new(inputUssClassName);

        /// <summary>
        /// USS class name of options popup container in elements of this type.
        /// </summary>
        public static readonly string unitDropdownContainerUssClass = ussClassName + "__options-popup-container";
        internal static readonly UniqueStyleString k_UnitDropdownContainerUssClass = new(unitDropdownContainerUssClass);

        /// <summary>
        /// USS class name of options popup in elements of this type.
        /// </summary>
        public static readonly string unitDropdownUssClass = ussClassName + "__options-popup";
        internal static readonly UniqueStyleString k_UnitDropdownUssClass = new(unitDropdownUssClass);

        /// <summary>
        /// USS class name of the options dropdown element of this type when invisible.
        /// </summary>
        public static readonly string invisibleUnitDropdownUssClass = unitDropdownUssClass + "--invisible";
        internal static readonly UniqueStyleString k_InvisibleUnitDropdownUssClass = new(invisibleUnitDropdownUssClass);

        // Keywords
        public static readonly string KeywordInitial = "initial";
        public static readonly string KeywordNone = "none";

        // Units
        public const string UnitDegree = "deg";
        public const string UnitGrad = "grad";
        public const string UnitRad = "rad";
        public const string UnitTurn = "turn";

        static readonly string[] KLDefaultUnits = new[] { UnitDegree, UnitGrad, UnitRad, UnitTurn };
        static readonly string[] AllKeywords = new[] { KeywordNone, KeywordInitial };

        internal static readonly string s_NoOptionString = "-";

        AngleInput angleInput => (AngleInput)textInputBase;

        bool m_ShowUnitAsDropdown;

        readonly PopupField<string> m_OptionsPopup;
        readonly List<string> m_AllOptionsList = new();

        [CreateProperty]
        [UxmlAttribute]
        public bool showUnitAsDropdown
        {
            get => m_ShowUnitAsDropdown;
            set
            {
                if (m_ShowUnitAsDropdown == value)
                    return;

                m_ShowUnitAsDropdown = value;
                UpdateFields();
                NotifyPropertyChanged(showUnitAsDropdownProperty);
            }
        }

        protected internal PopupField<string> optionsPopup => m_OptionsPopup;

        /// <summary>
        /// Constructor.
        /// </summary>
        public AngleField() : this(null) {}

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="maxAngle">Maximum number of characters the field can take.</param>
        public AngleField(int maxAngle)
            : this(null, maxAngle) {}

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="label">The Label text.</param>
        /// <param name="maxAngle">Maximum number of characters the field can take.</param>
        [SuppressMessage("CodeReloadSafety", "UAL0015:Auto cleaned up symbol assigned by constructor", Justification = "Visual Elements are re-created on Code Reload")]
        public AngleField(string label, int maxAngle = kMaxValueFieldLength)
            : base(label, maxAngle, new AngleInput())
        {
            AddToClassList(ussClassNameUnique);
            AddToClassList(angleFieldUssClassNameUnique);

            AddLabelDragger<Angle>();

            var popupContainer = new VisualElement();
            popupContainer.name = unitDropdownContainerUssClass;
            popupContainer.AddToClassList(k_UnitDropdownContainerUssClass);

            // Keywords are not listed: none of them is a unit, so selecting one could not change the value.
            m_AllOptionsList.AddRange(KLDefaultUnits);
            m_OptionsPopup = new PopupField<string>(m_AllOptionsList, 0, OnFormatSelectedValue);
            m_OptionsPopup.AddToClassList(k_UnitDropdownUssClass);
            popupContainer.Add(m_OptionsPopup);

            angleInput.parentField = this;

            angleInput.AddToClassList(inputUssClassNameUnique);
            angleInput.delegatesFocus = true;
            Add(popupContainer);

            m_OptionsPopup.RegisterValueChangedCallback(OnPopupFieldValueChange);
            RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
            UpdateFields();
            showUnitAsDropdown = true;
        }

        // Hides the base method so the label dragger, which calls it through IValueField, restarts the step count.
        public new void StartDragging()
        {
            angleInput.ResetDragSteps();
            base.StartDragging();
        }

        public override void SetValueWithoutNotify(Angle newValue)
        {
            base.SetValueWithoutNotify(newValue);

            SetOptionsPopupFromValue();
        }

        /// <summary>
        /// Applies the values of a 3D delta and a speed from an input device.
        /// </summary>
        /// <param name="delta">A vector used to compute the value change.</param>
        /// <param name="speed">A multiplier for the value change.</param>
        /// <param name="startValue">The start value.</param>
        public override void ApplyInputDeviceDelta(Vector3 delta, DeltaSpeed speed, Angle startValue)
        {
            angleInput.ApplyInputDeviceDelta(delta, speed, startValue);
        }

        /// <summary>
        /// Converts the given double to a string.
        /// </summary>
        /// <param name="v">The Angle to be converted to string.</param>
        /// <returns>The Angle as string.</returns>
        protected override string ValueToString(Angle v)
        {
            if (showUnitAsDropdown && !v.IsNone())
                return v.value.ToString(formatString, CultureInfo.InvariantCulture.NumberFormat);

            return v.ToString();
        }

        /// <summary>
        /// Converts a string to a Angle.
        /// </summary>
        /// <param name="str">The string to convert.</param>
        /// <returns>The Angle parsed from the string.</returns>
        protected override Angle StringToValue(string str)
        {
            var trimmedInput = str.AsSpan().Trim();

            if (trimmedInput.Equals(KeywordNone, StringComparison.OrdinalIgnoreCase))
                return Angle.None();

            var unit = value.unit;
            if (unit != AngleUnit.Degree && unit != AngleUnit.Gradian && unit != AngleUnit.Radian && unit != AngleUnit.Turn)
                unit = AngleUnit.Degree;

            if (trimmedInput.EndsWith(UnitDegree, StringComparison.Ordinal))
            {
                trimmedInput = trimmedInput[..^UnitDegree.Length];
                unit = AngleUnit.Degree;
            }
            else if (trimmedInput.EndsWith(UnitGrad, StringComparison.Ordinal))
            {
                trimmedInput = trimmedInput[..^UnitGrad.Length];
                unit = AngleUnit.Gradian;
            }
            else if (trimmedInput.EndsWith(UnitRad, StringComparison.Ordinal))
            {
                trimmedInput = trimmedInput[..^UnitRad.Length];
                unit = AngleUnit.Radian;
            }
            else if (trimmedInput.EndsWith(UnitTurn, StringComparison.Ordinal))
            {
                trimmedInput = trimmedInput[..^UnitTurn.Length];
                unit = AngleUnit.Turn;
            }

            return UINumericFieldsUtils.TryConvertStringToFloat(trimmedInput.ToString(), textInputBase.originalText, out var result, out _) ? new Angle(result, unit) : value;
        }

        internal override bool CanTryParse(string textString) => double.TryParse(textString, out _);

        void UpdateFields()
        {
            text = ValueToString(value);
            m_OptionsPopup.EnableInClassList(k_InvisibleUnitDropdownUssClass, !showUnitAsDropdown);
        }

        static string OnFormatSelectedValue(string value)
        {
            return Array.IndexOf(AllKeywords, value) < 0 ? value : s_NoOptionString;
        }

        void SetOptionsPopupFromValue()
        {
            if (value.IsNone())
                m_OptionsPopup.SetValueWithoutNotify(KeywordNone);

            var unitStr = value.unit.ToDisplayString();
            var isValid = string.Compare(unitStr, s_NoOptionString, StringComparison.OrdinalIgnoreCase) != 0;
            if (isValid)
                m_OptionsPopup.SetValueWithoutNotify(unitStr);
        }

        void OnNavigationMove(NavigationMoveEvent evt)
        {
            // Stop the navigation event before the field's own tab handling re-routes focus back onto
            // the unit selector and traps it there (UUM-147715).
            if (evt.elementTarget?.parent == m_OptionsPopup)
                evt.StopPropagation();
        }

        void OnPopupFieldValueChange(ChangeEvent<string> evt)
        {
            // There's a bug in UIE that makes the PopupField send a ChangeEvent<string> even
            // if you called SetValueWithoutNotify(). It's the PopupTextElement.text that
            // sends it. Hence, this check.
            if (evt.target != optionsPopup)
            {
                evt.StopImmediatePropagation();
                return;
            }

            var newUnit = evt.newValue switch
            {
                UnitDegree => AngleUnit.Degree,
                UnitGrad => AngleUnit.Gradian,
                UnitRad => AngleUnit.Radian,
                UnitTurn => AngleUnit.Turn,
                _ => (AngleUnit)(-1)
            };
            if ((int)newUnit < 0)
            {
                // An unknown entry has no unit to convert to, so the selector snaps back to the current one.
                SetOptionsPopupFromValue();
            }
            else if (newUnit != value.unit)
            {
                // Switching the unit converts the angle (90deg -> 100grad) rather than reinterpreting
                // the number, matching the UI Builder's dimension-field convention.
                var converted = value;
                converted.ConvertTo(newUnit);
                value = converted;
            }

            evt.StopImmediatePropagation();
        }

        class AngleInput : TextValueInput
        {
            internal AngleField parentField { get; set; }

            double m_DragSteps;

            internal void ResetDragSteps() => m_DragSteps = 0;

            internal AngleInput()
            {
                formatString = UINumericFieldsUtils.k_DoubleFieldFormatString;
            }

            protected override string allowedCharacters => UINumericFieldsUtils.k_AllowedCharactersForFloat;

            // One degree per step in every unit, so a drag turns the angle at the same speed whatever the unit.
            static float GetDragStep(AngleUnit unit) => unit switch
            {
                AngleUnit.Gradian => 400f / 360f,
                AngleUnit.Radian => Mathf.Deg2Rad,
                AngleUnit.Turn => 1f / 360f,
                _ => 1f,
            };

            public override void ApplyInputDeviceDelta(Vector3 delta, DeltaSpeed speed, Angle startValue)
            {
                float step = GetDragStep(startValue.unit);
                double sensitivity = NumericFieldDraggerUtility.CalculateIntDragSensitivity(startValue.value / step);
                float acceleration =
                    NumericFieldDraggerUtility.Acceleration(speed == DeltaSpeed.Fast, speed == DeltaSpeed.Slow);
                // Steps are counted from the drag start, so partial steps add up and rounding never accumulates.
                double previousSteps = Math.Truncate(m_DragSteps);
                m_DragSteps += NumericFieldDraggerUtility.NiceDelta(delta, acceleration) * sensitivity;
                double steps = Math.Truncate(m_DragSteps);
                if (steps == previousSteps)
                    return;

                var dragged = new Angle((float)Math.Round(startValue.value + steps * step, Angle.GetPrecision(startValue.unit)), startValue.unit);
                if (parentField.isDelayed)
                {
                    text = ValueToString(dragged);
                }
                else
                {
                    parentField.value = dragged;
                }
            }

            protected override string ValueToString(Angle v)
            {
                return parentField.showUnitAsDropdown
                    ? v.value.ToString(CultureInfo.InvariantCulture)
                    : v.ToString();
            }

            protected override Angle StringToValue(string str)
            {
                return Angle.TryParseString(str, out var v) ? v : parentField.value;
            }
        }
    }
}
