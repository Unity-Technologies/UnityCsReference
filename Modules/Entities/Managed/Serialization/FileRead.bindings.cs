// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using UnityEngine.Bindings;

namespace Unity.Entities
{
    [NativeHeader("Modules/Entities/Public/EntitiesFileRead.bindings.h")]
    static class FileRead
    {
        // Reads the ReadCommands and waits for them; true when every command completed
        [FreeFunction("EntitiesFileRead::ReadFile", IsThreadSafe = true)]
        internal static extern unsafe bool ReadFile(string path, void* commands, uint commandCount, int subsystem);
    }
}
