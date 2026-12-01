// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering.Denoising;

namespace UnityEditor.Rendering.Denoising
{
    // The Linux editor deploys the OpenImageDenoise libraries to Data/Tools. The executable's
    // $ORIGIN/Data/Tools search path does not cover a dlopen issued from inside the scripting
    // runtime, and neither CoreCLR nor Unity's native-plugin lookup searches that directory.
    // Loading the library by path once makes the runtime's later load by SONAME resolve to it,
    // and the library's RUNPATH=$ORIGIN brings in the rest of the set from the same directory.
    static class OpenImageDenoiseLibraryResolver
    {
        const int RTLD_NOW = 2;

        // Editor assemblies target netstandard2.1, which has no NativeLibrary.
        [DllImport("libdl.so.2", EntryPoint = "dlopen")]
        static extern IntPtr dlopen(string fileName, int flags);

        [InitializeOnLoadMethod]
        static void Load()
        {
            if (Application.platform != RuntimePlatform.LinuxEditor)
                return;

            string path = Path.Combine(EditorApplication.applicationContentsPath, "Tools", OIDNNative.DllName);
            if (File.Exists(path))
                dlopen(path, RTLD_NOW);
        }
    }
}
