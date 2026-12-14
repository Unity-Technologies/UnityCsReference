// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Bindings;

namespace UnityEditor.SearchService
{
    [NativeHeader("Editor/Src/Search/SearchService.h")]
    static partial class SearchService
    {
        // Whether this Editor runs in artifact-service mode (-artifact-service-mode).
        internal static extern bool ArtifactServiceModeEnabled();

        // Whether Search indexes the project in artifact-service mode, whatever the Search settings say. Set by the
        // -artifact-service-mode-indexing argument; always false outside artifact-service mode.
        internal static extern bool ArtifactServiceModeIndexingEnabled();
    }
}
