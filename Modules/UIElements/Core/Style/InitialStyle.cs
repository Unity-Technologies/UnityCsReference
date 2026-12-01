// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Bindings;
namespace UnityEngine.UIElements.StyleSheets;

[VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
partial class InitialStyle
{
    // The generated s_InitialStyle is [NoAutoStaticsCleanup]: Release, registered here, owns the
    // teardown by dropping the ComputedStyle native refcount.
    static InitialStyle()
    {
        UnloadingUtility.InitializeOnEveryCodeLoad(UnloadingSubscriber.InitialStyle, Reinitialize);
    }

    static void Reinitialize()
    {
        UnloadingUtility.SubscribeToUnloading(UnloadingSubscriber.InitialStyle, Release);
        Initialize();
    }
}
