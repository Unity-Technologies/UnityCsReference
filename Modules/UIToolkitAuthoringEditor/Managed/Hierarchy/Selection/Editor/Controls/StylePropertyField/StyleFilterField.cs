// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

#pragma warning disable UAL0015,UAL0018,UAL0019,UAL0020,UAL0021 // AutoStaticsCleanup usage analysis: UIToolkitAuthoringFramework not yet converted
using System.Collections.Generic;
using JetBrains.Annotations;
using UnityEngine.Bindings;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.UIElements;

namespace Unity.UIToolkit.Editor
{
    [VisibleToOtherModules("UnityEditor.UIBuilderModule")]
    [UxmlElement]
    [UsedImplicitly]
    [MovedFrom("Unity.UI.Builder")]
    internal partial class StyleFilterField : StylePropertyField<StyleList<FilterFunction>, FilterStyleField, List<FilterFunction>>
    {
        // This is needed in order to not share references with the value being set
        public override StyleList<FilterFunction> value
        {
            get => base.value;
            set
            {
                if (!EqualsCurrentValue(value))
                {
                    if (value.keyword == StyleKeyword.Undefined)
                    {
                        base.value = new StyleList<FilterFunction>(new List<FilterFunction>(value.value));
                    }
                    else
                        base.value = new StyleList<FilterFunction>(value.keyword);
                }
            }
        }

        /// <summary>
        /// USS class name of elements of this type.
        /// </summary>
        public new static readonly string ussClassName = "unity-filter-field";
        /// <summary>
        /// USS class name of labels in elements of this type.
        /// </summary>
        public new static readonly string labelUssClassName = ussClassName + "__label";
        /// <summary>
        /// USS class name of input elements in elements of this type.
        /// </summary>
        public new static readonly string inputUssClassName = ussClassName + "__input";

        public StyleFilterField() : this(null) {}

        public StyleFilterField(string label) : base(label, new FilterStyleField())
        {
            AddToClassList(ussClassName);
            labelElement.AddToClassList(labelUssClassName);
            visualInput.AddToClassList(inputUssClassName);

            // If label is null, remove the labelElement added with the affordance
            if (Contains(labelElement) && string.IsNullOrEmpty(labelElement.text))
            {
                AddToClassList(noLabelVariantUssClassName);
                labelElement.RemoveFromHierarchy();
            }

            valueField.RegisterCallback<FilterListChangedEvent>((e) =>
            {
                if (value.keyword == StyleKeyword.Undefined && e.newFilterList.Count == 0)
                {
                    value = StyleKeyword.None;
                }
            });

            // Reordering does not send a change event, so we need to handle that manually.
            valueField.RegisterCallback<FilterFunctionReorderedEvent>(e =>
            {
                using (var evt = ChangeEvent<StyleList<FilterFunction>>.GetPooled(null, value))
                {
                    evt.elementTarget = this;
                    SendEvent(evt);
                }
            });
        }

        protected override FilterStyleField CreateValueField()
        {
            return new FilterStyleField();
        }

        protected override StyleList<FilterFunction> CreateStyleValue(List<FilterFunction> v)
        {
            return v;
        }

        // Compares units too, so that the field refreshes when only the authored unit changes.
        internal override bool EqualsCurrentValue(StyleList<FilterFunction> v)
        {
            var current = value;
            if (v.keyword != current.keyword)
                return false;
            if (v.keyword != StyleKeyword.Undefined || ReferenceEquals(v.value, current.value))
                return true;
            if (v.value == null || current.value == null || v.value.Count != current.value.Count)
                return false;

            for (var i = 0; i < v.value.Count; ++i)
            {
                if (!v.value[i].IdenticalTo(current.value[i]))
                    return false;
            }

            return true;
        }
    }
}
#pragma warning restore UAL0015,UAL0018,UAL0019,UAL0020,UAL0021
