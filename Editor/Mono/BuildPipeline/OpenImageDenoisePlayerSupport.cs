// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using UnityEditor.Build.Reporting;

namespace UnityEditor.Rendering
{
    /// <summary>
    /// Implement this interface to request the OpenImageDenoise native libraries in a player
    /// build. Unity asks every implementation when it builds a player and ships the libraries
    /// when any of them returns true.
    /// </summary>
    /// <remarks>
    /// The libraries are large, so they only ship when something in the player will use them.
    /// Render pipelines implement this to request them when the project's content needs
    /// denoising; projects that call the denoising API directly can force the decision either
    /// way with the OpenImageDenoise module include setting. The editor always has the
    /// libraries regardless of this setting.
    /// </remarks>
    public interface IOpenImageDenoisePlayerBuildRequest
    {
        /// <summary>
        /// Returns true when the player described by <paramref name="report"/> needs the
        /// OpenImageDenoise libraries.
        /// </summary>
        /// <param name="report">The player build in progress.</param>
        /// <returns>True to ship the libraries with this player.</returns>
        bool RequiresOpenImageDenoise(BuildReport report);
    }

    internal static class OpenImageDenoisePlayerSupport
    {
        internal static bool ShouldIncludeInPlayerBuild(BuildReport report)
        {
            // ModuleMetadata follows the active build target; the module is only in its
            // list on platforms that declare ENABLE_OPEN_IMAGE_DENOISE.
            if (Array.IndexOf(ModuleMetadata.GetModuleNames(), "OpenImageDenoise") < 0)
                return false;

            switch (ModuleMetadata.GetModuleIncludeSettingForModule("OpenImageDenoise"))
            {
                case ModuleIncludeSetting.ForceInclude:
                    return true;
                case ModuleIncludeSetting.ForceExclude:
                    return false;
            }

            foreach (var type in TypeCache.GetTypesDerivedFrom<IOpenImageDenoisePlayerBuildRequest>())
            {
                if (type.IsAbstract || type.IsInterface)
                    continue;
                var request = (IOpenImageDenoisePlayerBuildRequest)Activator.CreateInstance(type);
                if (request.RequiresOpenImageDenoise(report))
                    return true;
            }

            return false;
        }
    }
}
