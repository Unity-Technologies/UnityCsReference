// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using UnityEngine.Bindings;
using UnityEngine.Scripting;

namespace UnityEngine.UIElements
{
    // Only referenced by panel registration, so a build without runtime panels strips the native entry points.
    [NativeHeader("Modules/UIElements/Core/Native/UIElementsOverlaySource.bindings.h")]
    internal static class UIElementsOverlaySource
    {
        [FreeFunction("UIElementsOverlaySource::Register")]
        internal static extern void Register();

        [FreeFunction("UIElementsOverlaySource::Unregister")]
        internal static extern void Unregister();

        [FreeFunction("UIElementsOverlaySource::AppendOverlayLayers")]
        internal static extern void AppendOverlayLayers(ReadOnlySpan<int> sortKeys);

        [RequiredByNativeCode(optional: true)]
        [RequiredMember]
        static void CollectOverlayLayers(int displayIndex)
        {
            UIElementsRuntimeUtility.CollectOverlayLayers(displayIndex);
        }

        [RequiredByNativeCode(optional: true)]
        [RequiredMember]
        static void RenderOverlayLayers(int displayIndex, int first, int last)
        {
            UIElementsRuntimeUtility.RenderOverlayLayers(displayIndex, first, last);
        }

        [RequiredByNativeCode(optional: true)]
        [RequiredMember]
        static void EndRenderOverlays(int displayIndex)
        {
            UIElementsRuntimeUtility.EndRenderOverlays(displayIndex);
        }

        [RequiredByNativeCode(optional: true)]
        [RequiredMember]
        static bool IsDisplayUsedByOverlays(int displayIndex)
        {
            return UIElementsRuntimeUtility.IsDisplayUsedByOverlays(displayIndex);
        }
    }
}
