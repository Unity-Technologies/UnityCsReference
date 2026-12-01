// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Unity.Animations
{
    static partial class HumanoidWarnings
    {
        [NoAutoStaticsCleanup]
        static readonly HashSet<EntityId> s_WarnedAssets = new HashSet<EntityId>();

        [OnAssemblyUnloading]
        static void ClearWarnedAssets()
        {
            s_WarnedAssets.Clear();
        }

        internal static bool WarnIfHumanoid(AnimationClip clip, string consequence)
        {
            if (clip == null || !clip.humanMotion)
                return false;

            if (s_WarnedAssets.Add(clip.GetEntityId()))
            {
                Debug.LogWarning(
                    $"The AnimationClip '{clip.name}' is a Humanoid clip. Unity.Animations supports only Generic clips and Avatars. {consequence}",
                    clip);
            }
            return true;
        }

        internal static void WarnIfHumanoid(AnimationClip[] clips, string consequence)
        {
            if (clips == null)
                return;

            foreach (var clip in clips)
                WarnIfHumanoid(clip, consequence);
        }

        internal static bool WarnIfHumanoid(Avatar avatar, string consequence)
        {
            if (avatar == null || !avatar.isHuman)
                return false;

            if (s_WarnedAssets.Add(avatar.GetEntityId()))
            {
                Debug.LogWarning(
                    $"The Avatar '{avatar.name}' is a Humanoid Avatar. Unity.Animations supports only Generic clips and Avatars. {consequence}",
                    avatar);
            }
            return true;
        }
    }
}
