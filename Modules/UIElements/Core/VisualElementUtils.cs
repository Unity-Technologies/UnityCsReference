// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal static partial class VisualElementUtils
    {
        [NoAutoStaticsCleanup]
        private static readonly HashSet<string> s_usedNames = new HashSet<string>();
        [NoAutoStaticsCleanup]
        private static Type s_FoldoutType;
        private static readonly UniqueStyleString s_InspectorElementUssClassName = new("unity-inspector-element");

        // To help with code stripping
        public static void SetFoldoutType(Type foldoutType)
        {
            s_FoldoutType = foldoutType;
        }


        public static string GetUniqueName(string nameBase)
        {
            string name = nameBase;
            int counter = 2;
            while (s_usedNames.Contains(name))
            {
                name = nameBase + counter;
                counter++;
            }
            s_usedNames.Add(name);
            return name;
        }

        /// <summary>
        /// Computes the depth of the visual element, i.e. the number of parenting foldouts.
        /// </summary>
        /// <param name="element">The visual element to check.</param>
        /// <returns>The foldout depth.</returns>
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static int GetFoldoutDepth(this VisualElement element)
        {
            var depth = 0;
            if (s_FoldoutType != null && element.parent != null)
            {
                var currentParent = element.parent;
                while (currentParent != null)
                {
                    if (s_FoldoutType.IsAssignableFrom(currentParent.GetType()))
                    {
                        depth++;
                    }
                    currentParent = currentParent.parent;
                }
            }

            return depth;
        }

        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static void AssignInspectorStyleIfNecessary(this VisualElement element, UniqueStyleString classNameToEnable)
        {
            var inspector = element.GetFirstAncestorWhere((i) => i.ClassListContains(s_InspectorElementUssClassName));
            element.EnableInClassList(classNameToEnable, inspector != null);
        }
    }
}
