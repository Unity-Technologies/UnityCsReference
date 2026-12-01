// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEditorInternal;
using UnityEngine.Bindings;

namespace UnityEditor
{
    // A frame builds on tables that an earlier frame carried. Clearing the profiler drops that frame
    // while the target keeps recording, so the target is asked to send the tables again.
    [NativeHeader("Editor/Modules/ContentLoadProfilerEditor/Source/ContentLoadProfilerEditor.h")]
    static class LoadableProfilerTablesRequest
    {
        [InitializeOnLoadMethod]
        static void Register()
        {
            ProfilerDriver.profileCleared -= OnProfileCleared;
            ProfilerDriver.profileCleared += OnProfileCleared;
        }

        static void OnProfileCleared()
        {
            RequestTables(ProfilerDriver.connectedProfiler);
        }

        [FreeFunction("ContentLoadProfilerEditor::RequestTables")]
        static extern void RequestTables(int target);
    }
}
