// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Runtime.InteropServices;
using Object = UnityEngine.Object;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.Bindings;

namespace UnityEditor
{
    // Defines a single modified property.
    [System.Serializable]
    [StructLayout(LayoutKind.Sequential)]
    [RequiredByNativeCode]
    [NativeAsStruct]
    public sealed class PropertyModification
    {
        // Object that will be modified
        public Object target;
        // Property path of the property being modified (Matches as SerializedProperty.propertyPath)
        public string propertyPath;
        // The value being applied
        public string value;
        // The value being applied when it is a object reference (which can not be represented as a string)
        public Object objectReference;
        // Names the target even when it is a data component, which has no Object for `target` to hold.
        // A non-null `target` wins over this id. Valid for the current session only; store a GlobalObjectId instead.
        internal EntityId targetEntityId
        {
            get => m_TargetEntityId;
            set => m_TargetEntityId = value;
        }

        // Matches the native field by name, so it must stay a field.
        EntityId m_TargetEntityId;

        internal void Apply()
        {
            ApplyPropertyModificationToObject(target, this);
        }

        internal void ApplyToObject(Object obj)
        {
            ApplyPropertyModificationToObject(obj, this);
        }

        [NativeMethod("ApplyPropertyModificationToObject", IsFreeFunction = true)]
        [NativeHeader("Editor/Src/Prefabs/PropertyModification.h")]
        extern internal static void ApplyPropertyModificationToObject([NotNull][AcceptsDataComponent] Object target, PropertyModification value);

        [NativeMethod("ApplyPropertyModificationsToObject", IsFreeFunction = true)]
        [NativeHeader("Editor/Src/Prefabs/PropertyModification.h")]
        extern internal static void ApplyPropertyModificationsToObject([NotNull][AcceptsDataComponent] Object target, PropertyModification[] value);

        [RequiredByNativeCode]
        internal static PropertyModification CreateNew(Object target, string propertyPath, string value, Object objectReference)
        {
            var ret = new PropertyModification();
            ret.target = target;
            ret.propertyPath = propertyPath;
            ret.value = value;
            ret.objectReference = objectReference;
            return ret;
        }
    }
}
