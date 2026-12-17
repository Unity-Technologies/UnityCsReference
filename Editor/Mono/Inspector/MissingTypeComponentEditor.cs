// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine;
using UnityEngine.UIElements;

namespace UnityEditor
{
    // Stands in for a native MissingTypeComponent in the Inspector. The native object has no wrapper, so the Inspector
    // makes an unbound object of this class carrying its id, as it does a MonoBehaviour for a missing script.
    internal sealed class MissingTypeComponent : Component
    {
    }

    [CustomEditor(typeof(MissingTypeComponent))]
    [CanEditMultipleObjects]
    internal sealed class MissingTypeComponentEditor : Editor
    {
        static class Styles
        {
            public static readonly string missingTypeMessage = L10n.Tr("The type of this data component can not be found: {0}\n\nThis could be because the type has a compile error, was deleted, or was renamed without [MovedFrom]. Its values are kept and saved, and come back when the type does.", null);
            public static readonly string missingTypeMessageForPrefabInstance = L10n.Tr("The type of this data component can not be found: {0}\n\nYou must resolve missing types on prefabs on the prefab asset itself through the prefab view. Open the source prefab asset for this prefab instance to continue.", null);
        }

        static bool IsAnyTargetPartOfPrefabInstance(Editor editor)
        {
            foreach (var t in editor.targets)
            {
                if (PrefabUtility.IsInstanceIDPartOfNonAssetPrefabInstance(t.GetEntityId()))
                    return true;
            }
            return false;
        }

        string GetMessage()
        {
            var missing = EntityComponentReloadBackup.GetMissingDataComponent(target.GetEntityId());
            var typeName = string.IsNullOrEmpty(missing.namespaceName) ? missing.className : missing.namespaceName + "." + missing.className;
            if (string.IsNullOrEmpty(typeName))
                typeName = "<unknown>";
            if (!string.IsNullOrEmpty(missing.assemblyName))
                typeName += ", " + missing.assemblyName;

            var message = IsAnyTargetPartOfPrefabInstance(this) ? Styles.missingTypeMessageForPrefabInstance : Styles.missingTypeMessage;
            return string.Format(message, typeName);
        }

        public override VisualElement CreateInspectorGUI()
        {
            return new HelpBox(GetMessage(), HelpBoxMessageType.Warning);
        }

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(GetMessage(), MessageType.Warning, true);
        }
    }
}
