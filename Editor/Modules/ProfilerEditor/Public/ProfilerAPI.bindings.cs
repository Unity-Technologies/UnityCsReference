// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.InteropServices;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.MPE;
using UnityEditor.Profiling;
using UnityEditor.Profiling.Analytics;
using UnityEngine;
using UnityEngine.Bindings;
using UnityEngine.Profiling;
using UnityEngine.Scripting;
namespace UnityEditorInternal
{
    //@TODO: This should be renamed to LoadedObjectMemoryType like on C++. But should be done on the memory profiler branch.
    public enum MemoryInfoGCReason
    {
        SceneObject = 0,
        BuiltinResource = 1,
        MarkedDontSave = 2,
        AssetMarkedDirtyInEditor = 3,

        SceneAssetReferencedByNativeCodeOnly = 5,
        SceneAssetReferenced = 6,

        AssetReferencedByNativeCodeOnly = 8,
        AssetReferenced = 9,

        NotApplicable = 10
    }

    // Must match ProfilerMemoryRecordMode in Profiler.h!!!
    [Flags]
    public enum ProfilerMemoryRecordMode
    {
        None = 0,
        GCAlloc = 1 << 0,
        UnsafeUtilityMalloc = 1 << 1,
        JobHandleComplete = 1 << 2,
        NativeAlloc = 1 << 3
    }

    [Flags]
    public enum InstrumentedAssemblyTypes
    {
        None = 0,
        System = 1,
        Unity = 2,
        Plugins = 4,
        Script = 8,

        All = 0x7FFFFFFF
    }

    public enum ProfilerMemoryView
    {
        Simple = 0,
        Detailed = 1
    }

    public enum ProfilerAudioView
    {
        [Obsolete("This has been made obsolete. Audio stats are now shown on every subpane.", true)] Stats = 0,
        Channels = 1,
        Groups = 2,
        ChannelsAndGroups = 3,
        DSPGraph = 4,
        Clips = 5,
        Processors = 6
    }

    public enum ProfilerCaptureFlags
    {
        None = 0,
        Channels = 1,
        DSPNodes = 2,
        Clips = 4,
        All = 7
    }

    [Flags]
    [RequiredByNativeCode]
    [NativeHeader("Runtime/Profiler/Public/ProfilerStatsBase.h")]
    public enum GpuProfilingStatisticsAvailabilityStates
    {
        Gathered = 1 << 0,
        Enabled = 1 << 1,
        Supported = 1 << 2,
        [Obsolete("This has been made obsolete. GPU Profiling is supported in Edit Mode.", false)] NotSupportedWithEditorProfiling = 1 << 3,
        NotSupportedWithLegacyGfxJobs = 1 << 4,
        NotSupportedWithNativeGfxJobs = 1 << 5,
        NotSupportedByDevice = 1 << 6,
        NotSupportedByGraphicsAPI = 1 << 7,
        //GLES only
        NotSupportedDueToFrameTimingStatsAndDisjointTimerQuery = 1 << 8,
        // No longer set by the player; kept for older captures.
        NotSupportedWithVulkan = 1 << 9,
        NotSupportedWithMetal = 1 << 10,
        NotSupportedWithOpenGLGPURecorders = 1 << 11,
    }


    [Flags]
    [RequiredByNativeCode]
    [NativeHeader("Runtime/Profiler/Public/ProfilerStats.h")]
    internal enum GlobalIlluminationProfilingStatisticsAvailabilityStates
    {
        DataGathered = 1 << 0,
        ProfilerModuleEnabled = 1 << 1,
        GISupported = 1 << 2,
        GIEnabled = 1 << 3,
    }

    [RequiredByNativeCode]
    [StructLayout(LayoutKind.Sequential)]
    [System.Serializable]
    public struct EventMarker
    {
        public EntityId objectEntityId;
        [Obsolete("objectInstanceId is deprecated, use objectEntityId instead.", false)]
        public int objectInstanceId { get => objectEntityId; set => objectEntityId = value; }
        public int nameOffset;
        public int frame;
    }

    [NativeHeader("Editor/Modules/ProfilerEditor/Public/ProfilerSession.h")]
    [NativeHeader("Editor/Modules/ProfilerEditor/ProfilerHistory/ProfilerProperty.h")]
    [NativeHeader("Editor/Modules/ProfilerEditor/Public/EditorProfilerConnection.h")]
    [NativeHeader("Runtime/Profiler/Runtime/CollectProfilerStats.h")]
    [NativeHeader("NativeKernel/Utilities/MemoryUtilities.h")]
    public static partial class ProfilerDriver
    {
        // The following is a better solution for getting the constant rather than hard coding it
        // Unfortunately, this will not work with our test framework due to it only pulling managed
        // symbols and not native, which causes a runtime exception when the property is accessed
        // [NativeProperty("\"PLAYER_DIRECTCONNECT_PORT\"", true, TargetType.Field, IsThreadSafe = true)]
        // Must stay consistent with PLAYER_DIRECTCONNECT_PORT in GeneralConnection.h

        [NoAutoStaticsCleanup] // Fixed port string matching PLAYER_DIRECTCONNECT_PORT; safe to persist
        static public string directConnectionPort = "34999";

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("CleanupFrameHistory")]
        static public extern void ClearAllFrames();

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern int GetNextFrameIndex(int frame);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern int GetPreviousFrameIndex(int frame);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern int firstFrameIndex {[NativeMethod("GetFirstFrameIndex", IsThreadSafe = true)] get; }

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern int lastFrameIndex {[NativeMethod("GetLastFrameIndex", IsThreadSafe = true)] get; }

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static internal extern void SetMaxFrameHistoryLength(int frameCount);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static internal extern void SetAutomaticMemoryManagement(bool value);

        [FreeFunction("profiling::IsAddressSanitizerBuild")]
        static internal extern bool IsAddressSanitizerBuild();

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetFramesWithScreenshots", IsThreadSafe = true)]
        static internal extern int[] GetFramesWithScreenshots(int firstFrameIndex, int lastFrameIndex);

        // Bilinearly scale the screenshot for a given frame directly into dstBuffer. The buffer
        // must be at least maxWidth*maxHeight*4 bytes. On return, the first actualWidth*actualHeight*4
        // bytes (RGBA32, row-major) are the scaled image; the rest is untouched. Returns false on
        // any failure (no screenshot, wrong format, buffer too small). Safe to call concurrently
        // from background threads — native acquires the frames mutex per call.
        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetScaledScreenshotBytes", IsThreadSafe = true)]
        static internal extern bool GetScaledScreenshotBytes(int frameIndex, int maxWidth, int maxHeight,
            [Out] byte[] dstBuffer, out int actualWidth, out int actualHeight);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern string selectedPropertyPath
        {
            [NativeMethod("GetSelectedPropertyPath")]
            get;
            [NativeMethod("SetSelectedPropertyPath")]
            set;
        }

        [NativeMethod("SetProfileArea")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static public extern void SetAreaEnabled(ProfilerArea area, bool enabled);

        [NativeMethod("IsProfilingArea")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static public extern bool IsAreaEnabled(ProfilerArea area);

        [NativeMethod("SetCategoryEnabled")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static internal extern void SetCategoryEnabled(string categoryName, bool enabled);

        static public bool enabled
        {
            get
            {
                return IsProfilingEnabled();
            }

            set
            {
                SetProfilingEnabled(value);
            }
        }

        [NativeMethod("IsProfilingEnabled")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static private extern bool IsProfilingEnabled();

        [NativeMethod("SetProfilingEnabled")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static private extern void SetProfilingEnabled(bool enabled);

        static public bool profileGPU
        {
            get
            {
                return IsAreaEnabled(ProfilerArea.GPU);
            }
            set
            {
                SetAreaEnabled(ProfilerArea.GPU, value);
            }
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static public extern bool profileEditor
        {
            [NativeMethod("IsEditorProfilingEnabled")]
            get;
            [NativeMethod("SetEditorProfilingEnabled")]
            set;
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static public extern bool deepProfiling
        {
            [NativeMethod("IsDeepProfilingEnabled")]
            get;
            [NativeMethod("SetDeepProfilingEnabled")]
            set;
        }

        // True when deep profiling was already on when the session started; instrumentation is
        // then fixed for the process lifetime.
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static internal extern bool deepProfilingEnabledAtStartup
        {
            [NativeMethod("IsDeepProfilingEnabledAtStartup")]
            get;
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static public extern ProfilerMemoryRecordMode memoryRecordMode
        {
            [NativeMethod("GetMemoryRecordMode")]
            get;
            [NativeMethod("SetMemoryRecordMode")]
            set;
        }

        // Set the marker name to be filtered, or null to disable marker filtering.
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static public extern void SetMarkerFiltering(string name);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [Obsolete("Use GetFormattedCounterValue to get the stats including Profiler Counter data", false)]
        static public extern string GetFormattedStatisticsValue(int frame, int identifier);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern int GetUISystemEventMarkersCount(int firstFrame, int frameCount);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern void GetUISystemEventMarkersBatch(int firstFrame, int frameCount, [Out] EventMarker[] buffer, [Out] string[] names);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetStatisticsValuesBatch")]
        [Obsolete("Use GetCounterValuesBatch to read the stats including Profiler Counter data", false)]
        static public extern void GetStatisticsValues(int identifier, int firstFrame, float scale, [Out] float[] buffer, out float maxValue);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern string GetFormattedCounterValue(int frame, ProfilerArea area, string name);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static extern string GetFormattedCounterValueByCategory(int frame, string category, string name);

        public static string GetFormattedCounterValue(int frame, string category, string name)
        {
            return GetFormattedCounterValueByCategory(frame, category, name);
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        public static extern void GetCounterValuesBatch(ProfilerArea area, string name, int firstFrame, float scale, [Out] float[] buffer, out float maxValue);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static extern void GetCounterValuesBatchByCategory(string category, string name, int firstFrame, float scale, [Out] float[] buffer, out float maxValue);

        public static void GetCounterValuesBatch(string category, string name, int firstFrame, float scale, [Out] float[] buffer, out float maxValue)
        {
            GetCounterValuesBatchByCategory(category, name, firstFrame, scale, buffer, out maxValue);
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        internal static extern void GetCounterValuesWithAvailabilityBatch(ProfilerArea area, string name, int firstFrameIndex, float scale, float[] counterValuesBuffer, [Out] int[] dataAvailableBuffer, out float maxValue);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        internal static extern void GetCounterValuesWithAvailabilityBatchByCategory(string category, string name, int firstFrameIndex, float scale, [Out] float[] counterValuesBuffer, [Out] int[] dataAvailableBuffer, out float maxValue);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        internal static extern void GetCounterValuesBatchByCategoryFast(string categoryName, string name, int firstFrameIndex, Span<float> counterValuesBuffer, out float maxValue);

        static public void GetGpuStatisticsAvailabilityStates(int firstFrame, [In, Out] GpuProfilingStatisticsAvailabilityStates[] buffer)
        {
            unsafe
            {
                fixed(GpuProfilingStatisticsAvailabilityStates* b = buffer)
                {
                    GetGpuStatisticsAvailabilityStatesInternal(firstFrame, b, buffer.Length);
                }
            }
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetGpuStatisticsAvailabilityState")]
        static public extern GpuProfilingStatisticsAvailabilityStates GetGpuStatisticsAvailabilityState(int frame);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetGpuStatisticsAvailabilityStates")]
        static unsafe extern void GetGpuStatisticsAvailabilityStatesInternal(int firstFrame, GpuProfilingStatisticsAvailabilityStates* buffer, int size);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetStatisticsAvailabilityState")]
        static internal extern int GetStatisticsAvailabilityState(ProfilerArea area, int frame);

        static internal int GetStatisticsAvailabilityState(string category, int frame)
        {
            return GetStatisticsAvailabilityStateByCategory(category, frame);
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetStatisticsAvailabilityStateByCategory")]
        static internal extern int GetStatisticsAvailabilityStateByCategory(string category, int frame);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetStatisticsAvailabilityStates")]
        static internal extern void GetStatisticsAvailabilityStates(ProfilerArea area, int firstFrame, [Out] int[] buffer);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetStatisticsAvailabilityStatesByCategory")]
        static internal extern void GetStatisticsAvailabilityStatesByCategory(string category, int firstFrame, [Out] int[] buffer);

        static internal void GetStatisticsAvailabilityStates(string category, int firstFrame, [Out] int[] buffer)
        {
            GetStatisticsAvailabilityStatesByCategory(category, firstFrame, buffer);
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetAnyStatisticsAvailableInCategories")]
        static internal extern void GetAnyStatisticsAvailableInCategories(string[] categories, int firstFrame, [In, Out] int[] anyStatisticsAvailableBuffer);

        static public HierarchyFrameDataView GetHierarchyFrameDataView(int frameIndex, int threadIndex, HierarchyFrameDataView.ViewModes viewMode, int sortColumn, bool sortAscending)
        {
            // The GPU thread is not part of the public thread enumeration.
            using (var iter = new ProfilerFrameDataIterator())
            {
                if (threadIndex >= 0 && threadIndex == iter.GetGpuThreadIndex(frameIndex))
                    threadIndex = FrameDataView.invalidThreadIndex;
            }
            return new HierarchyFrameDataView(frameIndex, threadIndex, viewMode, sortColumn, sortAscending);
        }

        internal static HierarchyFrameDataView GetHierarchyFrameDataViewIncludingGpuThread(int frameIndex, int threadIndex, HierarchyFrameDataView.ViewModes viewMode, int sortColumn, bool sortAscending)
        {
            return new HierarchyFrameDataView(frameIndex, threadIndex, viewMode, sortColumn, sortAscending);
        }

        static public RawFrameDataView GetRawFrameDataView(int frameIndex, int threadIndex)
        {
            return RawFrameDataView.CreateForCpuThread(frameIndex, threadIndex);
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetFramesBelongToSameProfilerSession")]
        internal static extern bool GetFramesBelongToSameProfilerSession(int frame1, int frame2);
        // A Profiler Session is a session that shares the same global session and symbols data. All of its data is necessarily gathered within the same runtime (Editor or Player) session
        // A runtime session is everything that happens within one startup of the Editor or Player until its very end. There could be multiple Profiler sessions within a single runtime session.
        // Checking if the data comes from the current Editor session is mostly needed when using InstanceID information to find UnityEngine.Objects within the currently running Editor.
        internal static bool FrameDataBelongsToCurrentEditorSession(FrameDataView frameData)
        {
            if (ProcessService.level != ProcessLevel.Main)
                return false;

            return frameData.runtimeSessionId == EditorConnectionInternal.GetLocalGuid();
        }

        [AutoStaticsCleanupOnCodeReload]
        // Subscribers are profiler window modules and services that subscribe and unsubscribe with their
        // own lifecycle, so the cleared invocation list refills as they are recreated.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
        public static event Action<int, int> NewProfilerFrameRecorded;

        [RequiredByNativeCode]
        static void InvokeNewProfilerFrameRecorded(int connectionId, int newFrameIndex)
        {
            NewProfilerFrameRecorded?.Invoke(connectionId, newFrameIndex);
        }

        [AutoStaticsCleanupOnCodeReload]
        // Subscribers are profiler window modules and services that subscribe and unsubscribe with their
        // own lifecycle, so the cleared invocation list refills as they are recreated.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
        public static event Action profileLoaded;

        [RequiredByNativeCode]
        static void InvokeProfileLoaded()
        {
            profileLoaded?.Invoke();
        }

        [AutoStaticsCleanupOnCodeReload]
        // Subscribers are profiler window modules and services that subscribe and unsubscribe with their
        // own lifecycle, so the cleared invocation list refills as they are recreated.
        [IgnoreForUAL0015("Event whose subscribers re-register through their own lifecycle after a code reload")]
        public static event Action profileCleared;

        [RequiredByNativeCode]
        static void InvokeProfileCleared()
        {
            profileCleared?.Invoke();
        }

        [AutoStaticsCleanupOnCodeReload]
        internal static event Action<ProfilerAnalyticsSaveLoadData> profilerCaptureLoaded;

        [RequiredByNativeCode]
        static void InvokeProfilerCaptureLoaded(string extension, long duration, long size, uint frameCount, bool customFrameRange, string details, bool success, bool isLoad, bool isSave)
        {
            profilerCaptureLoaded?.Invoke(new ProfilerAnalyticsSaveLoadData()
            {
                extension = extension,
                duration = duration,
                size = size,
                frameCount = frameCount,
                customFrameRange = customFrameRange,
                details = details,
                success = success,
                isLoad = isLoad,
                isSave = isSave
            });
        }

        [AutoStaticsCleanupOnCodeReload]
        internal static event Action<ProfilerAnalyticsSaveLoadData> profilerCaptureSaved;

        [RequiredByNativeCode]
        static void InvokeProfilerCaptureSaved(string extension, long duration, long size, uint frameCount, bool customFrameRange, string details, bool success, bool isLoad, bool isSave)
        {
            profilerCaptureSaved?.Invoke(new ProfilerAnalyticsSaveLoadData()
            {
                extension = extension,
                duration = duration,
                size = size,
                frameCount = frameCount,
                customFrameRange = customFrameRange,
                details = details,
                success = success,
                isLoad = isLoad,
                isSave = isSave
            });
        }

        [AutoStaticsCleanupOnCodeReload]
        internal static event Action<ProfilerAnalyticsConnectionData> profilerConnected;

        [RequiredByNativeCode]
        static void InvokeProfilerConnected(bool success, string details)
        {

            profilerConnected?.Invoke(new ProfilerAnalyticsConnectionData()
            {
                success = success,
                connectionDetail = null,
                details = details
            });
        }

        [RequiredByNativeCode]
        static void InvokeProfilerConnectedWithConnectionDetail(bool success, string details, string connectionDetail)
        {

            profilerConnected?.Invoke(new ProfilerAnalyticsConnectionData()
            {
                success = success,
                connectionDetail = connectionDetail,
                details = details
            });
        }

        [AutoStaticsCleanupOnCodeReload]
        internal static event Action profilerCaptureStarted;

        [RequiredByNativeCode]
        static void InvokeProfilerCaptureStarted()
        {
            profilerCaptureStarted?.Invoke();
        }

        [Obsolete("ResetHistory is deprecated, use ClearAllFrames instead.")]
        static public void ResetHistory()
        {
            ClearAllFrames();
        }

        [NativeMethod("SaveToFile")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]

        static public extern bool SaveProfile(string filename);

        [NativeMethod("SaveToFile")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static internal extern bool SaveProfileWithCompression(string filename, bool compress);

        [NativeMethod("LoadFromFile")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static public extern bool LoadProfile(string filename, bool keepExistingData);

        [NativeMethod("GetAllStatisticsProperties")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [return: UnityMarshalAs(NativeType.ScriptingObjectPtr)]
        static public extern string[] GetAllStatisticsProperties();

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [return: UnityMarshalAs(NativeType.ScriptingObjectPtr)]
        static public extern string[] GetGraphStatisticsPropertiesForArea(ProfilerArea area);

        [Obsolete("Use GetStatisticsIdentifierForArea that takes ProfilerArea as first argument", false)]
        static public int GetStatisticsIdentifier(string propertyName)
        {
            return GetStatisticsIdentifierForArea((ProfilerArea)Profiler.areaCount, propertyName);
        }

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern void GetStatisticsAvailable(ProfilerArea profilerArea, int firstFrame, [Out] int[] buffer);

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static extern void GetStatisticsAvailableInternal(ProfilerArea profilerArea, int firstFrame, IntPtr buffer, int size);

        [Obsolete("GetStatisticsAvailable with bool buffer is obsolete, use with int array instead. (x & 1) == 1 is the same as true")]
        static public void GetStatisticsAvailable(ProfilerArea profilerArea, int firstFrame, [Out] bool[] buffer)
        {
            unsafe
            {
                var intBuffer = stackalloc int[buffer.Length];
                GetStatisticsAvailableInternal(profilerArea, firstFrame, new IntPtr(intBuffer), buffer.Length);
                for (int i = 0; i < buffer.Length; i++)
                {
                    buffer[i] = (intBuffer[i] & 1) == 1;
                }
            }
        }

        [NativeMethod("GetStatisticsIdentifier")]
        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        static public extern int GetStatisticsIdentifierForArea(ProfilerArea profilerArea, string propertyName);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        [NativeMethod("GetConnectionIdentification")]
        static public extern string GetConnectionIdentifier(int guid);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        internal static extern ushort GetConnectionPort(int guid);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        internal static extern string GetConnectionIP(int guid);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        static public extern bool IsIdentifierConnectable(int guid);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        static internal extern bool IsIdentifierOnLocalhost(int guid);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        static internal extern bool IsDeepProfilingSupported(int guid);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        static internal extern string GetConnectionUnityVersion(int guid);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        static internal extern string GetProjectName(int guid);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        [VisibleToOtherModules("UnityEditor.NetworkProfilerModule")]
        static internal extern bool IsConnectionEditor();

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        static public extern void DirectIPConnect(string IP);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        static public extern void DirectURLConnect(string IP);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        static public extern string directConnectionUrl
        {
            [NativeMethod("GetDirectConnectionURL")] get;
        }

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        static public extern int connectedProfiler
        {
            [NativeMethod("GetConnectedProfiler")]
            get;
            [NativeMethod("SetConnectedProfiler")]
            set;
        }

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        internal static extern void SetRemoteEditorConnection(int guid);

        static public extern string miniMemoryOverview
        {
            [FreeFunction("GetMiniMemoryOverview")] get;
        }

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        [NativeMethod("GetAvailableProfilers")]
        static public extern int[] GetAvailableProfilers();

        [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
        [NativeMethod("GetOverviewTextForProfilerArea")]
        static public extern string GetOverviewText(ProfilerArea profilerArea, int frame);

        static public extern uint usedHeapSize
        {
            [FreeFunction("GetUsedHeapSize")]
            get;
        }

        static public extern uint objectCount
        {
            [FreeFunction("CalculateLoadedEntityCount")]
            get;
        }

        [Obsolete("Deprecated, use GetGPUStatisticsAvailabilityState instead.")]
        static public extern bool isGPUProfilerSupportedByOS
        {
            [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
            [NativeMethod("IsGPUProfilerSupportedByOS")]
            get;
        }

        [Obsolete("Deprecated, use GetGPUStatisticsAvailabilityState instead.")]
        static public extern bool isGPUProfilerSupported
        {
            [StaticAccessor("profiling::GetProfilerSessionPtr()->GetProfilerHistory()", StaticAccessorType.Arrow)]
            [NativeMethod("IsGPUProfilerSupported")]
            get;
        }

        [Obsolete("Deprecated API, it will always return false, use GetGPUStatisticsAvailabilityState instead.")]
        static public bool isGPUProfilerBuggyOnDriver
        {
            get
            {
                return false;
            }
        }

        // Not auto-upgradable as MemoryProfiler.TakeSnapshot() needs parameters
        [Obsolete("ProfilerDriver.RequestMemorySnapshot() is deprecated, use Unity.Profiling.Memory.MemoryProfiler.TakeSnapshot() instead.")]
        static public void RequestMemorySnapshot()
        {
            UnityEditor.MemoryProfiler.MemorySnapshot.RequestNewSnapshot();
        }

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        [NativeMethod("SendGetObjectMemoryProfile")]
        static public extern void RequestObjectMemoryInfo(bool gatherObjectReferences);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        [NativeMethod("SendQueryInstrumentableFunctions")]
        static public extern void QueryInstrumentableFunctions();

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        [NativeMethod("SendQueryFunctionCallees")]
        static public extern void QueryFunctionCallees(string fullname);

        [StaticAccessor("EditorProfilerConnection::Get()", StaticAccessorType.Dot)]
        [NativeMethod("SendSetAudioCaptureFlags")]
        static public extern void SetAudioCaptureFlags(int flags);

        internal static System.Guid profilerInternalSessionMetaDataGuid
        {
            get
            {
                unsafe
                {
                    System.Guid guid;
                    GetProfilerInternalMetaDataGuidInternal(&guid, sizeof(Guid));
                    return guid;
                }
            }
        }

        [NativeMethod(Name = "GetProfilerInternalSessionMetaDataGuid", IsThreadSafe = true)]
        [StaticAccessor("profiling::GetProfilerSessionPtr()", StaticAccessorType.Arrow)]
        static unsafe extern void GetProfilerInternalMetaDataGuidInternal(void *guid, int size);
    }
}
