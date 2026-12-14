// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace UnityEditor
{
    // Fields of the Transform inspector when it displays values in world space.
    class TransformWorldSpaceGUI
    {
        const int k_AllAxes = (1 << 0) | (1 << 1) | (1 << 2);

        readonly EditorGUI.NumberFieldValue[] m_Values = new EditorGUI.NumberFieldValue[3];

        TransformWorldSpaceGUIData m_Data;
        SerializedProperty m_LocalPosition;
        SerializedProperty m_LocalRotation;
        SerializedProperty m_LocalScale;

        // Created once, as the fields are drawn on every GUI event.
        readonly Func<bool> m_CanCopyPosition;
        readonly Action<SerializedProperty> m_CopyPosition;
        readonly Action<SerializedProperty> m_PastePosition;
        readonly Func<bool> m_CanCopyRotation;
        readonly Action<SerializedProperty> m_CopyRotationEulerAngles;
        readonly Action<SerializedProperty> m_CopyRotationQuaternion;
        readonly Action<SerializedProperty> m_PasteRotation;
        readonly Func<bool> m_CanCopyScale;
        readonly Action<SerializedProperty> m_CopyScale;

        [NoAutoStaticsCleanup]
        static readonly Func<bool> k_CanPastePosition = () => Clipboard.hasVector3;

        [NoAutoStaticsCleanup]
        static readonly Func<bool> k_CanPasteRotation = () => Clipboard.hasQuaternion || Clipboard.hasVector3;

        [NoAutoStaticsCleanup]
        static readonly Func<bool> k_CannotPaste = () => false;

        public TransformWorldSpaceGUI(
            TransformWorldSpaceGUIData data,
            SerializedProperty localPosition,
            SerializedProperty localRotation,
            SerializedProperty localScale)
        {
            m_Data = data;
            m_LocalPosition = localPosition;
            m_LocalRotation = localRotation;
            m_LocalScale = localScale;

            m_CanCopyPosition = () => m_Data.positionMixedFlags == 0;
            m_CopyPosition = _ => Clipboard.vector3Value = (Vector3)m_Data.position;
            m_PastePosition = _ => PastePosition();
            m_CanCopyRotation = () => m_Data.rotationMixedFlags == 0;
            m_CopyRotationEulerAngles = _ => Clipboard.vector3Value = (Vector3)m_Data.eulerRotation;
            m_CopyRotationQuaternion = _ => Clipboard.quaternionValue = Quaternion.Euler((Vector3)m_Data.eulerRotation);
            m_PasteRotation = _ => PasteRotation();
            m_CanCopyScale = () => m_Data.scaleMixedFlags == 0;
            m_CopyScale = _ => Clipboard.vector3Value = (Vector3)m_Data.scale;
        }

        public void WorldPositionField(Rect rect, GUIContent label)
        {
            // The local position property drives the prefab override and animation styling, as it is what gets modified.
            int changedAxes;
            using (new ClipboardContextMenu.CopyPasteOverrideContext(m_CanCopyPosition, m_CopyPosition, k_CanPastePosition, m_PastePosition))
            {
                changedAxes = Vector3Field(rect, label, m_LocalPosition, m_Data.position, m_Data.positionMixedFlags);
            }

            if (changedAxes != 0)
            {
                m_Data.ApplyPosition(m_Values, changedAxes, m_LocalPosition.isLiveModified);
                OnTargetsModified();
            }
        }

        public void WorldRotationField(Rect rect, GUIContent label)
        {
            int changedAxes;
            using (new ClipboardContextMenu.CopyPasteOverrideContext(m_CanCopyRotation, m_CopyRotationEulerAngles, m_CopyRotationQuaternion, k_CanPasteRotation, m_PasteRotation))
            {
                changedAxes = Vector3Field(rect, label, m_LocalRotation, m_Data.eulerRotation, m_Data.rotationMixedFlags);
            }

            if (changedAxes != 0)
            {
                m_Data.ApplyRotation(m_Values, changedAxes, m_LocalRotation.isLiveModified);
                OnTargetsModified();
            }
        }

        // The world scale cannot be edited, as it cannot be represented exactly by a local scale
        // when a parent is scaled non-uniformly and rotated relative to the child.
        public void WorldScaleField(Rect rect, GUIContent label)
        {
            using (new EditorGUI.DisabledScope(true))
            using (new ClipboardContextMenu.CopyPasteOverrideContext(m_CanCopyScale, m_CopyScale, k_CannotPaste, null))
            {
                Vector3Field(rect, label, m_LocalScale, m_Data.scale, m_Data.scaleMixedFlags);
            }
        }

        void PastePosition()
        {
            m_Data.ApplyPosition(ToFieldValues(Clipboard.vector3Value), k_AllAxes, m_LocalPosition.isLiveModified);
            OnTargetsModified();
        }

        void PasteRotation()
        {
            Vector3 eulerAngles = Clipboard.hasQuaternion ? Clipboard.quaternionValue.eulerAngles : Clipboard.vector3Value;
            m_Data.ApplyRotation(ToFieldValues(eulerAngles), k_AllAxes, m_LocalRotation.isLiveModified);
            OnTargetsModified();
        }

        // A new array, as pasting from the context menu happens outside of the GUI pass that fills m_Values.
        static EditorGUI.NumberFieldValue[] ToFieldValues(Vector3 value) => new[]
        {
            new EditorGUI.NumberFieldValue(value.x),
            new EditorGUI.NumberFieldValue(value.y),
            new EditorGUI.NumberFieldValue(value.z),
        };

        // Returns a mask of the axes edited by the user, whose new values are in m_Values.
        int Vector3Field(Rect rect, GUIContent label, SerializedProperty property, Vector3Double value, int mixedFlags)
        {
            for (int axis = 0; axis < 3; axis++)
                m_Values[axis] = new EditorGUI.NumberFieldValue(value[axis]);

            label = EditorGUI.BeginProperty(rect, label, property);
            EditorGUI.showMixedValue = false;
            int changedAxes = EditorGUI.Vector3Field(rect, label, m_Values, mixedFlags);
            EditorGUI.EndProperty();

            return changedAxes;
        }

        void OnTargetsModified()
        {
            SerializedObject serializedObject = m_LocalPosition.serializedObject;
            serializedObject.Update();
            serializedObject.SetIsDifferentCacheDirty();
        }
    }
}
