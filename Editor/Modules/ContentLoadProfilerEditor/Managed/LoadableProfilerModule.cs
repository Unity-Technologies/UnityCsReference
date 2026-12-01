// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Profiling;
using Unity.Profiling.Editor;
using Unity.Scripting.LifecycleManagement;

namespace UnityEditor
{
    [Serializable]
    [ProfilerModuleMetadata("Loadables",
        Tooltip = "Shows the content files that content directories hold resident and what references them.")]
    internal class LoadableProfilerModule : ProfilerModule
    {
        // The module's own category, created natively by the same name in
        // Modules/ContentLoad/Profiler/ContentLoadProfiler.cpp. Other is the palette index of the native
        // kOlive, and whichever side creates it first sets the color.
        [NoAutoStaticsCleanup]
        static readonly ProfilerCategory k_Category = new ProfilerCategory("Loadables", ProfilerCategoryColor.Other);

        // Counter names must match those registered natively in ContentLoadProfiler.cpp.
        [NoAutoStaticsCleanup]
        static readonly ProfilerCounterDescriptor[] k_ChartCounters = new ProfilerCounterDescriptor[]
        {
            new ProfilerCounterDescriptor("Content Files", k_Category),
            new ProfilerCounterDescriptor("Script References", k_Category),
            new ProfilerCounterDescriptor("Loads In Flight", k_Category),
            new ProfilerCounterDescriptor("Load Failures", k_Category),
        };

        // Recording the counters needs their category enabled while the module is active.
        [NoAutoStaticsCleanup]
        static readonly string[] k_AutoEnabledCategoryNames = new string[]
        {
            k_Category.Name,
        };

        internal static IReadOnlyList<ProfilerCounterDescriptor> chartCounters => k_ChartCounters;

        public LoadableProfilerModule()
            : base(k_ChartCounters, ProfilerModuleChartType.Line, k_AutoEnabledCategoryNames)
        {
        }

        public override ProfilerModuleViewController CreateDetailsViewController()
        {
            return new LoadableProfilerDetailsViewController(ProfilerWindow);
        }
    }
}
