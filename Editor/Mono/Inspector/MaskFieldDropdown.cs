// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using static UnityEditor.MaskDropDownUtils;
using Object = UnityEngine.Object;

namespace UnityEditor
{
    internal class MaskFieldDropDown : EditorGUIDropdownMenu
    {
        internal const int m_LayerCount = 32;

        SerializedProperty m_SerializedProperty;

        // Keep a reference to the targets so we can recreate the serialized property if it becomes invalid. (UUM-72761)
        Object[] m_Targets;
        string m_PropertyName;

        SelectionModes[] m_SelectionMatch;
        string[] m_OptionNames;
        int[] m_FlagValues;
        int[] m_OptionMaskValues;
        int[] m_SelectionMaskValues;

        int m_AllLayersMask = 0;
        bool m_AutoSelectEverything = true;

        bool m_SingleSelection = false;
        EditorUtility.SelectMenuItemFunction m_MaskChangeCallback;

        public MaskFieldDropDown(SerializedProperty property)
        {
            m_SerializedProperty = property;
            m_Targets = property.serializedObject.targetObjects;
            m_PropertyName = property.propertyPath;
            m_SingleSelection = false;
            CloseMenuOnClick = false;
        }

        public MaskFieldDropDown(string[] optionNames, int[] optionMaskValues, int mask, EditorUtility.SelectMenuItemFunction maskChangeCallback)
            : this(optionNames, null, optionMaskValues, mask, maskChangeCallback)
        {
        }

        public MaskFieldDropDown(string[] optionNames, int[] flagValues, int[] optionMaskValues, int mask, EditorUtility.SelectMenuItemFunction maskChangeCallback, bool autoSelectEverything = true)
        {
            // these are not flag values, i.e. 1, 2, 4...
            // but the mask & flagValue[0..n] for each possible flag value
            // this is to ensure backwards compatibility with everything that uses MaskFieldGUI.GetSelectedValueForControl
            m_OptionMaskValues = (int[])optionMaskValues.Clone();
            m_OptionNames = (string[])optionNames.Clone();

            m_FlagValues = new int[optionNames.Length];
            m_FlagValues[0] = 0;
            m_FlagValues[1] = -1;

            if (flagValues == null)
            {
                for (int i = 2; i < m_FlagValues.Length; ++i)
                    m_FlagValues[i] = (1 << i);
            }
            else
            {
                int index = 0;
                int length = flagValues.Length;

                if (flagValues[0] == 0)
                {
                    index = 1;
                    length--;
                }

                if (flagValues[flagValues.Length - 1] == ~0)
                    length--;

                Array.Copy(flagValues, index, m_FlagValues, 2, length);
            }

            m_SelectionMatch = new SelectionModes[] { SelectionModes.All };
            m_SelectionMaskValues = new int[] { mask };

            m_SingleSelection = true;
            m_MaskChangeCallback = maskChangeCallback;
            CloseMenuOnClick = false;

            m_AllLayersMask = 0;
            foreach (var val in optionMaskValues)
                if (val != -1 && val != int.MaxValue)
                    m_AllLayersMask |= val;
            m_AutoSelectEverything = autoSelectEverything;
        }

        public void UpdateMaskValues(int mask, int[] optionMaskValues)
        {
            m_OptionMaskValues = (int[])optionMaskValues.Clone();
            m_SelectionMaskValues = new int[] { mask };
        }

        public override Vector2 GetWindowSize()
        {
            var size = base.GetWindowSize();
            size.x = Mathf.Clamp(size.x, 100, Screen.currentResolution.width * 0.95f);
            return size;
        }

        public override void OnGUI(Rect rect)
        {
            if (!m_SingleSelection && !m_SerializedProperty.isValid)
            {
                var serializedObject = new SerializedObject(m_Targets);
                m_SerializedProperty = serializedObject.FindProperty(m_PropertyName);
            }

            if (!m_SingleSelection && m_SerializedProperty.propertyType != SerializedPropertyType.LayerMask)
                return;

            base.OnGUI(rect);
        }

        void ChangeMaskValues(int maskIndex, bool add)
        {
            var selectionCount = m_SerializedProperty.serializedObject.targetObjects.Length;

            m_SelectionMaskValues = new int[selectionCount];
            for (int i = 0; i < selectionCount; i++)
            {
                var serializedObject = new SerializedObject(m_SerializedProperty.serializedObject.targetObjects[i]);
                var property = serializedObject.FindProperty(m_SerializedProperty.propertyPath);

                // Second condition is for backward compatibility, currently we use int.MaxValue to represent all flags set, previously we used -1 and the same value is stored in YAML files
                // So when we read the SerializedProperty we are getting -1, and the behaviour is not as expected.
                if (property.intValue == int.MaxValue || property.intValue == -1)
                {
                    property.intValue = 0;
                    for (int j = 0; j < m_OptionMaskValues.Length; j++)
                    {
                        var slotsToShift = (int)Math.Log((uint)m_OptionMaskValues[j], 2);
                        property.intValue |= 1 << slotsToShift;
                    }
                }
                if (add)
                    property.intValue = property.intValue |= 1 << maskIndex;
                else
                {
                    property.intValue = property.intValue |= 1 << maskIndex;
                    property.intValue = property.intValue &= ~(1 << maskIndex);
                }

                if (property.intValue == m_AllLayersMask)
                    property.intValue = -1;

                m_SelectionMaskValues[i] = property.intValue;
                serializedObject.ApplyModifiedProperties();
            }

            m_SerializedProperty.serializedObject.SetIsDifferentCacheDirty();
            m_SerializedProperty.serializedObject.Update();
        }

        public override void OnOpen()
        {
            if (!m_SingleSelection)
            {
                m_SelectionMatch = new SelectionModes[m_LayerCount];
                GetMultiSelectionValues(m_SerializedProperty, out m_SelectionMaskValues, out m_SelectionMatch, m_LayerCount);
                m_OptionMaskValues = new int[m_SelectionMaskValues.Length];
                TagManager.GetDefinedLayers(ref m_OptionNames, ref m_OptionMaskValues);
                for (int i = 0; i < m_OptionMaskValues.Length; i++)
                    m_AllLayersMask |= m_OptionMaskValues[i];
            }

            if (m_SingleSelection)
            {
                // Array/callback mode: Nothing, Everything and all flag items are already in m_OptionNames.
                for (int i = 0; i < m_OptionNames.Length; i++)
                {
                    int idx = i;
                    AddItem(
                        m_OptionNames[idx],
                        isChecked: () => ComputeArrayToggleVal(idx),
                        isMixed: () => false,
                        action: () => OnArrayItemClicked(idx));
                }
            }
            else
            {
                // SerializedProperty mode (layer mask).
                AddItem("Nothing",
                    isChecked: () => m_SerializedProperty.intValue == 0,
                    isMixed: () => m_SerializedProperty.hasMultipleDifferentValues && m_SerializedProperty.intValue == 0,
                    action: () =>
                    {
                        m_SerializedProperty.intValue = 0;
                        m_SerializedProperty.serializedObject.ApplyModifiedProperties();
                        m_SerializedProperty.serializedObject.SetIsDifferentCacheDirty();
                        m_SerializedProperty.serializedObject.Update();
                        m_SelectionMatch = new SelectionModes[m_LayerCount];
                        Array.Fill(m_SelectionMatch, SelectionModes.None);
                    });

                AddItem("Everything",
                    isChecked: () => m_SerializedProperty.intValue == -1,
                    isMixed: () => m_SerializedProperty.hasMultipleDifferentValues && m_SerializedProperty.intValue == -1,
                    action: () =>
                    {
                        m_SerializedProperty.intValue = -1;
                        m_SerializedProperty.serializedObject.ApplyModifiedProperties();
                        m_SerializedProperty.serializedObject.SetIsDifferentCacheDirty();
                        m_SerializedProperty.serializedObject.Update();
                        m_SelectionMatch = new SelectionModes[m_LayerCount];
                        Array.Fill(m_SelectionMatch, SelectionModes.All);
                    });

                for (int i = 0; i < m_OptionNames.Length; i++)
                {
                    int idx = i;
                    AddItem(
                        m_OptionNames[idx],
                        isChecked: () =>
                        {
                            int index = (int)Math.Log((uint)m_OptionMaskValues[idx], 2);
                            return m_SelectionMatch[index] is SelectionModes.All or SelectionModes.Mixed;
                        },
                        isMixed: () =>
                        {
                            int index = (int)Math.Log((uint)m_OptionMaskValues[idx], 2);
                            return m_SelectionMatch[index] == SelectionModes.Mixed;
                        },
                        action: () =>
                        {
                            int index = (int)Math.Log((uint)m_OptionMaskValues[idx], 2);
                            bool newValue = !(m_SelectionMatch[index] is SelectionModes.All or SelectionModes.Mixed);
                            m_SelectionMatch[index] = newValue ? SelectionModes.All : SelectionModes.None;
                            ChangeMaskValues(index, newValue);
                        });
                }
            }

            Undo.undoRedoEvent += OnUndoRedoPerformed;
        }

        // Mirrors the toggle-state logic from the former DrawGUIForArrays.
        bool ComputeArrayToggleVal(int i)
        {
            bool toggleVal = (m_SelectionMaskValues[0] & m_OptionMaskValues[i]) == m_OptionMaskValues[i];
            if ((m_SelectionMaskValues[0] != 0 && i == 0) || (m_SelectionMaskValues[0] != -1 && i == 1))
                toggleVal = false;
            // Check for m_AllLayersMask != 0 covers the case where only the first layer is defined:
            // optionMaskValues for Everything contains [0, -1, 0] and m_AllLayersMask is 0, so clicking
            // Nothing would incorrectly show Everything as checked without this guard.
            if (m_SelectionMaskValues[0] == m_AllLayersMask && i == 1 && m_AllLayersMask != 0 && m_AutoSelectEverything)
                toggleVal = true;
            return toggleVal;
        }

        void OnArrayItemClicked(int i)
        {
            m_SelectionMaskValues[0] = m_OptionMaskValues[i];
            var oldMaskValues = (uint[])m_OptionMaskValues.Clone();
            MaskFieldGUI.CalculateMaskValues(m_SelectionMaskValues[0], m_FlagValues, ref m_OptionMaskValues);
            // If all flag options are selected the mask becomes everythingValue to be consistent with the "Everything" option.
            // The second condition handles the edge case where clicking Nothing on a single-layer project would
            // invert to Everything — the m_OptionNames[0] != "Nothing" guard prevents that.
            if ((oldMaskValues[i] == (uint)m_AllLayersMask && i != 0
                || oldMaskValues[i] == (uint)m_AllLayersMask && i == 0 && m_OptionNames[0] != "Nothing") && m_AutoSelectEverything)
                oldMaskValues[i] = ~0u;
            m_MaskChangeCallback.Invoke(oldMaskValues, null, i);
        }

        public override void OnClose()
        {
            Undo.undoRedoEvent -= OnUndoRedoPerformed;
            Event.current?.Use();
            MaskFieldGUI.DestroyMaskCallBackInfo();
            base.OnClose();
        }

        void OnUndoRedoPerformed(in UndoRedoInfo info)
        {
            editorWindow.Close();
        }
    }

    internal class StaticFieldDropdown : EditorGUIDropdownMenu
    {
        #pragma warning disable CS0618
        const int k_LegacyUmbraFlags = (int)(StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        #pragma warning restore CS0618

        SerializedProperty m_SerializedProperty;

        SelectionModes[] m_SelectionMatch;
        string[] m_OptionNames;
        int[] m_SelectionMaskValues;
        int m_OptionCount;
        int m_AllLayersMask;
        List<int> m_FunctioningOptions = new List<int>();

        public StaticFieldDropdown(UnityEngine.Object[] targetObjects, string propertyPath)
        {
            var so = new SerializedObject(targetObjects);
            m_SerializedProperty = so.FindProperty(propertyPath);
            CloseMenuOnClick = false;
        }

        public override void OnGUI(Rect rect)
        {
            if (m_SerializedProperty.propertyType != SerializedPropertyType.Integer)
                return;
            base.OnGUI(rect);
        }

        void ChangeMaskValues(int maskIndex, bool add)
        {
            var selectionCount = m_SerializedProperty.serializedObject.targetObjects.Length;
            m_SelectionMaskValues = new int[selectionCount];

            SceneModeUtility.SetStaticFlags(m_SerializedProperty.serializedObject.targetObjects, maskIndex, add);

            for (int i = 0; i < selectionCount; i++)
                m_SelectionMaskValues[i] = m_SerializedProperty.intValue;

            m_SerializedProperty.serializedObject.ApplyModifiedProperties();
            m_SerializedProperty.serializedObject.SetIsDifferentCacheDirty();
            m_SerializedProperty.serializedObject.Update();
        }

        public override void OnOpen()
        {
            m_FunctioningOptions.Clear();
            m_OptionCount = 0;
            List<FieldInfo> filteredFields = new List<FieldInfo>();
            var fields = typeof(StaticEditorFlags).GetFields();
            foreach (var field in fields)
            {
                if (!field.IsDefined(typeof(ObsoleteAttribute), true) && !field.IsSpecialName)
                {
                    filteredFields.Add(field);
                    m_FunctioningOptions.Add((int)(field.GetValue(null)));
                    m_OptionCount++;
                }
            }

            // Add Obsolete values that were not replaced by a new value
            foreach (var field in fields)
            {
                if (field.IsDefined(typeof(ObsoleteAttribute), true) && !field.IsSpecialName)
                {
                    int value = (int)field.GetValue(null);
                    if (!m_FunctioningOptions.Contains(value))
                    {
                        filteredFields.Add(field);
                        if (EditorSettings.enableLegacyUmbraCulling && (value & k_LegacyUmbraFlags) != 0)
                            m_FunctioningOptions.Add(value);
                        m_OptionCount++;
                    }
                }
            }

            m_OptionNames = new string[m_OptionCount];
            for (int i = 0; i < m_OptionCount; i++)
            {
                var val = (int)(filteredFields[i].GetValue(null));
                var index = (int)Math.Log(val, 2);

                m_OptionNames[index] = ObjectNames.NicifyVariableName(filteredFields[i].Name);
                m_AllLayersMask |= val;
            }

            GetMultiSelectionValues(m_SerializedProperty, out m_SelectionMaskValues, out m_SelectionMatch, m_OptionCount);

            AddItem("Nothing",
                isChecked: () => m_SerializedProperty.intValue == 0,
                isMixed: () => m_SerializedProperty.hasMultipleDifferentValues && m_SerializedProperty.intValue == 0,
                action: () =>
                {
                    ChangeMaskValues(int.MaxValue, false);
                    m_SelectionMatch = new SelectionModes[m_OptionCount];
                    Array.Fill(m_SelectionMatch, SelectionModes.None);
                });

            AddItem("Everything",
                isChecked: () => ((uint)m_SerializedProperty.intValue & m_AllLayersMask) == m_AllLayersMask,
                isMixed: () => m_SerializedProperty.hasMultipleDifferentValues && ((uint)m_SerializedProperty.intValue & m_AllLayersMask) == m_AllLayersMask,
                action: () =>
                {
                    ChangeMaskValues(int.MaxValue, true);
                    m_SelectionMatch = new SelectionModes[m_OptionCount];
                    Array.Fill(m_SelectionMatch, SelectionModes.All);
                });

            for (int i = 0; i < m_OptionCount; i++)
            {
                int idx = i;
                int flagIndex = (int)Math.Pow(2, idx);
                bool isDeprecated = !m_FunctioningOptions.Contains(flagIndex);

                if (isDeprecated)
                {
                    AddDisabledItem(
                        m_OptionNames[idx],
                        isChecked: () => m_SelectionMatch[idx] is SelectionModes.All or SelectionModes.Mixed,
                        isMixed: () => m_SelectionMatch[idx] == SelectionModes.Mixed,
                        tooltip: "This static value has been deprecated.");
                }
                else
                {
                    AddItem(
                        m_OptionNames[idx],
                        isChecked: () => m_SelectionMatch[idx] is SelectionModes.All or SelectionModes.Mixed,
                        isMixed: () => m_SelectionMatch[idx] == SelectionModes.Mixed,
                        action: () =>
                        {
                            bool newValue = !(m_SelectionMatch[idx] is SelectionModes.All or SelectionModes.Mixed);
                            m_SelectionMatch[idx] = newValue ? SelectionModes.All : SelectionModes.None;
                            ChangeMaskValues(flagIndex, newValue);
                        });
                }
            }

            Undo.undoRedoEvent += OnUndoRedoPerformed;
        }

        public override void OnClose()
        {
            Undo.undoRedoEvent -= OnUndoRedoPerformed;
            base.OnClose();
        }

        void OnUndoRedoPerformed(in UndoRedoInfo info)
        {
            editorWindow.Close();
        }
    }

    internal class MaskDropDownUtils
    {
        internal enum SelectionModes
        {
            None = 0,
            All = 1,
            Mixed = 2
        };

        internal static void GetSelected(int maskValue, out uint[] selected, int size)
        {
            if (maskValue == 0)
                selected = Array.Empty<uint>();
            else if (maskValue == int.MaxValue)
#pragma warning disable UAC2001 // Avoid Linq
                selected = Enumerable.Range(1, size).Select(i => (uint)i).ToArray();
#pragma warning restore UAC2001
            else
            {
                List<uint> selectedMaskToIndex = new List<uint>();
                for (int i = 0; i < size; i++)
                {
                    if (((1 << i) & (uint)maskValue) > 0)
                    {
                        selectedMaskToIndex.Add((uint)(i + 1));
                    }
                }

                selected = selectedMaskToIndex.ToArray();
            }
        }

        internal static void GetSingleSelectionValues(int maskValue, out SelectionModes[] selectionMatch, int layerCount)
        {
            selectionMatch = new SelectionModes[layerCount];
            uint[] selected;
            GetSelected(maskValue, out selected, layerCount);

            for (int i = 0; i < selectionMatch.Length; i++)
            {
                if (Array.Exists(selected, el => el == i + 1))
                    selectionMatch[i] = SelectionModes.All;
            }
        }

        internal static void GetMultiSelectionValues(SerializedProperty serializedProperty, out int[] selectionMaskValues, out SelectionModes[] selectionMatch, int layerCount)
        {
            var selectionCount = serializedProperty.serializedObject.targetObjects.Length;
            selectionMaskValues = new int[selectionCount];
            selectionMatch = new SelectionModes[layerCount];

            for (int i = 0; i < selectionCount; i++)
            {
                var serializedObject = new SerializedObject(serializedProperty.serializedObject.targetObjects[i]);
                var property = serializedObject.FindProperty(serializedProperty.propertyPath);
                selectionMaskValues[i] = property.intValue;
            }

            if (selectionCount == 1)
            {
                GetSingleSelectionValues(selectionMaskValues[0], out selectionMatch, layerCount);
                return;
            }

            uint[] firstSelected;
            GetSelected(selectionMaskValues[0], out firstSelected, layerCount);

            for (int i = 1; i < selectionCount; i++)
            {
                uint[] secondSelected;
                GetSelected(selectionMaskValues[i], out secondSelected, layerCount);

                for (int j = 0; j < layerCount; j++)
                {
                    var firstExists = Array.Exists(firstSelected, element => element == j + 1);
                    var secondExists = Array.Exists(secondSelected, element => element == j + 1);

                    if (firstExists && secondExists && selectionMatch[j] != SelectionModes.Mixed)
                        selectionMatch[j] = SelectionModes.All;
                    else if (!firstExists && !secondExists && selectionMatch[j] != SelectionModes.Mixed)
                        selectionMatch[j] = SelectionModes.None;
                    else
                        selectionMatch[j] = SelectionModes.Mixed;
                }
            }
        }
    }
}
