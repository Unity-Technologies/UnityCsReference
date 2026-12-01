// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Accessibility;
using UnityEngine.Bindings;

namespace UnityEngine.UIElements
{
    /// <summary>
    /// Maps <see cref="VisualElement"/> types to the <see cref="AccessibilityAdapter"/> that describes
    /// their accessibility behavior, including the <see cref="AccessibilityRole"/> their generated
    /// nodes carry.
    /// </summary>
    /// <remarks>
    /// The registry only answers "what adapter does this element type have"; whether an element
    /// without a role produces a node at all (kept, flattened or omitted) is decided by
    /// <see cref="AccessibilityTreeGenerator"/>. Types without a role can never be announced as
    /// interactive. Each built-in control registers its adapter from its static constructor.
    /// </remarks>
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal static partial class AccessibilityRoleRegistry
    {
        // Only ever holds engine types, registered from their static constructors, so nothing here can
        // pin a user assembly across a code reload; safe to persist.
        [NoAutoStaticsCleanup]
        static readonly Dictionary<Type, AccessibilityAdapter> s_Adapters = new();

        // Interface registrations are consulted after the whole class chain, in registration order.
        [NoAutoStaticsCleanup]
        static readonly List<(Type type, AccessibilityAdapter adapter)> s_InterfaceAdapters = new();

        // Resolution runs per element in every generation, refresh and scope-resolution walk, and
        // the base-chain/open-generic search is reflection-heavy; the answer is a property of the
        // element's type, so it is resolved once per type. Grows only with the number of distinct
        // element types — effectively bounded.
        [AutoStaticsCleanupOnCodeReload]
        [IgnoreForUAL0015("Per-type cache refilled on demand by TryGetAdapter after cleanup clears it")]
        static readonly Dictionary<Type, AccessibilityAdapter> s_ResolvedAdapters = new();

        /// <summary>
        /// The class identifying the rows of an open dropdown menu, which have no type of their own.
        /// </summary>
        [NoAutoStaticsCleanup]
        [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
        internal static UniqueStyleString dropdownMenuItemClass { get; set; }

        [NoAutoStaticsCleanup]
        static readonly List<UniqueStyleString> s_ContentViewportClasses = new();

        /// <summary>
        /// Registers the class of a content host's viewport, the boundary where the host's clip
        /// stops hiding content (see <see cref="AccessibilityFrameProjection"/>).
        /// </summary>
        public static void RegisterContentViewportClass(UniqueStyleString viewportClass)
        {
            if (!s_ContentViewportClasses.Contains(viewportClass))
                s_ContentViewportClasses.Add(viewportClass);
        }

        internal static bool HasContentViewportClass(VisualElement element)
        {
            for (var i = 0; i < s_ContentViewportClasses.Count; i++)
            {
                if (element.ClassListContains(s_ContentViewportClasses[i]))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Registers the adapter for a type, an open generic type definition or an interface.
        /// </summary>
        public static void Register(Type type, AccessibilityAdapter adapter)
        {
            if (type.IsInterface)
            {
                s_InterfaceAdapters.RemoveAll(entry => entry.type == type);
                s_InterfaceAdapters.Add((type, adapter));
            }
            else
            {
                s_Adapters[type] = adapter;
            }

            s_ResolvedAdapters.Clear();
        }

        internal static void Unregister(Type type)
        {
            if (type.IsInterface)
                s_InterfaceAdapters.RemoveAll(entry => entry.type == type);
            else
                s_Adapters.Remove(type);

            s_ResolvedAdapters.Clear();
        }

        /// <summary>
        /// Finds the adapter registered for the element's type, walking up the inheritance chain so
        /// derived controls (for example a custom Button subclass) keep their base control's
        /// behavior. Along the walk, a generic type also matches an adapter registered for its open
        /// definition, so control families like <c>TextInputBaseField&lt;T&gt;</c> register once for
        /// every value type. Interfaces match last. Resolutions are cached per type.
        /// </summary>
        public static bool TryGetAdapter(VisualElement element, out AccessibilityAdapter adapter)
        {
            var elementType = element.GetType();
            if (!s_ResolvedAdapters.TryGetValue(elementType, out adapter))
            {
                adapter = ResolveAdapter(elementType);
                s_ResolvedAdapters[elementType] = adapter;
            }

            return adapter != null;
        }

        /// <summary>
        /// Finds the role of the element's adapter; elements without one, or whose adapter reports
        /// no role, have none.
        /// </summary>
        public static bool TryGetRole(VisualElement element, out AccessibilityRole role)
        {
            if (TryGetAdapter(element, out var adapter))
                return adapter.TryGetRole(out role);

            role = AccessibilityRole.None;
            return false;
        }

        static AccessibilityAdapter ResolveAdapter(Type elementType)
        {
            for (var type = elementType; type != null && typeof(VisualElement).IsAssignableFrom(type); type = type.BaseType)
            {
                if (s_Adapters.TryGetValue(type, out var adapter))
                    return adapter;

                if (type.IsGenericType && s_Adapters.TryGetValue(type.GetGenericTypeDefinition(), out adapter))
                    return adapter;
            }

            foreach (var (type, adapter) in s_InterfaceAdapters)
            {
                if (type.IsAssignableFrom(elementType))
                    return adapter;
            }

            return null;
        }
    }
}
