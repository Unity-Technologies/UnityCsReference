// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Bindings;

namespace UnityEditorInternal
{
    [NativeHeader("Editor/Modules/ProfilerEditor/ProfilerHistory/ProfilerFrameData.h")]
    [StructLayout(LayoutKind.Sequential)]
    public partial class ProfilerFrameDataIterator : IDisposable
    {
        private IntPtr m_Ptr;

        public ProfilerFrameDataIterator()
        {
            m_Ptr = Internal_Create();
        }

        private void FreeNativeResources()
        {
            if (m_Ptr != IntPtr.Zero)
            {
                Internal_Destroy(m_Ptr);
                m_Ptr = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            FreeNativeResources();
            GC.SuppressFinalize(this);
        }

#pragma warning disable UAC0045 // Releases the native handle; Internal_Destroy is thread-safe, so the finalizer is the safety net when Dispose is missed.
        ~ProfilerFrameDataIterator()
        {
            FreeNativeResources();
        }
#pragma warning restore UAC0045

        [NativeMethod("GetNext")]
        public extern bool Next(bool enterChildren);

        public extern int GetThreadCount(int frame);

        // Index of the GPU thread, which GetThreadCount does not include; -1 when the frame has none.
        internal extern int GetGpuThreadIndex(int frame);

        public extern double GetFrameStartS(int frame);
        public extern int GetGroupCount(int frame);

        public extern string GetGroupName();

        public extern string GetThreadName();

        public extern void SetRoot(int frame, int threadIdx);

        public extern int group
        {
            get;
        }

        public extern int depth
        {
            get;
        }

        /// <summary>
        /// The maximal depth of the stacked samples. This count includes the thread root as well as counters.
        /// </summary>
        public extern int maxDepth
        {
            get;
        }

        public extern string path
        {
            [NativeMethod("GetFunctionPath")]
            get;
        }

        public extern string name
        {
            [NativeMethod("GetFunctionName")]
            get;
        }

        public extern int sampleId
        {
            get;
        }

        [Obsolete("Use entityId instead, this will be removed in a future version", true)]
        public int id
        {
            get { return instanceId; }
        }

        [Obsolete("Use entityId instead, this will be removed in a future version", true)]
        public int instanceId => entityId;

        public extern EntityId entityId
        {
            get;
        }

        public extern float frameTimeMS
        {
            get;
        }

        public extern float frameGpuTimeMS
        {
            get;
        }

        public extern float startTimeMS
        {
            get;
        }

        public extern float durationMS
        {
            get;
        }

        public extern string extraTooltipInfo
        {
            [NativeMethod("GetExtraTooltipInfo")]
            get;
        }

        extern internal bool GetSampleCallstack(out string resolvedStack);

        private static extern IntPtr Internal_Create();

        [NativeMethod(IsThreadSafe = true)]
        private static extern void Internal_Destroy(IntPtr ptr);

        internal static class BindingsMarshaller
        {
            public static IntPtr ConvertToNative(ProfilerFrameDataIterator iter) => iter.m_Ptr;
        }
    }
}
