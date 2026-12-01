// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Unity.UIToolkit.Editor
{
    // A toggle while NonVisible is the only condition
    [CustomPropertyDrawer(typeof(BindingUpdateSkipConditionsDrawerAttribute))]
    class BindingUpdateSkipConditionsPropertyDrawer : PropertyDrawer
    {
        const string k_Label = "Skip Update When Not Visible";

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var toggle = new Toggle(L10n.Tr(k_Label, null)) { tooltip = property.tooltip };
            toggle.AddToClassList(Toggle.alignedFieldUssClassName);

            void Update(SerializedProperty p)
            {
                var conditions = (BindingUpdateSkipConditions)p.enumValueFlag;
                toggle.SetValueWithoutNotify((conditions & BindingUpdateSkipConditions.NonVisible) != 0);
            }

            Update(property);
            toggle.TrackPropertyValue(property, Update);
            toggle.RegisterValueChangedCallback(evt =>
            {
                var conditions = (BindingUpdateSkipConditions)property.enumValueFlag;
                conditions = evt.newValue
                    ? conditions | BindingUpdateSkipConditions.NonVisible
                    : conditions & ~BindingUpdateSkipConditions.NonVisible;
                property.enumValueFlag = (int)conditions;
                property.serializedObject.ApplyModifiedProperties();
            });

            return toggle;
        }
    }
}
