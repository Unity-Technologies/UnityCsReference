// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.IO;
using System.Linq;
using UnityEditor.Modules;
using UnityEngine;
using UnityEditor.Build;

namespace UnityEditor
{
    internal class DesktopPluginImporterExtension : DefaultPluginImporterExtension
    {
        internal enum DesktopPluginCPUArchitecture
        {
            None,
            AnyCPU,
            x86,
            x86_64,
            ARM64
        }

        internal class DesktopSingleCPUProperty : Property
        {
            public DesktopSingleCPUProperty(BuildTarget buildTarget, DesktopPluginCPUArchitecture architecture)
                : base(L10n.TextContent(GetArchitectureNameInGUI(buildTarget, architecture), null, null, null), cpuKey, architecture, BuildPipeline.GetBuildTargetName(buildTarget))
            {
            }

            public DesktopSingleCPUProperty(GUIContent name, BuildTarget buildTarget)
                : base(name, cpuKey, DesktopPluginCPUArchitecture.AnyCPU, BuildPipeline.GetBuildTargetName(buildTarget))
            {
            }

            internal bool IsTargetEnabled(PluginImporterInspector inspector)
            {
                PluginImporterInspector.Compatibility compatibililty = inspector.GetPlatformCompatibility(platformName);
                if (compatibililty == PluginImporterInspector.Compatibility.Mixed)
                    throw new Exception("Unexpected mixed value for '" + inspector.importer.assetPath + "', platform: " + platformName);
                if (compatibililty != PluginImporterInspector.Compatibility.Compatible)
                    return false;

                var pluginCPU = value as DesktopPluginCPUArchitecture ? ?? DesktopPluginCPUArchitecture.None;
                return pluginCPU == (DesktopPluginCPUArchitecture)defaultValue || pluginCPU == DesktopPluginCPUArchitecture.AnyCPU;
            }

            internal override void OnGUI(PluginImporterInspector inspector)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(10);
                EditorGUI.BeginChangeCheck();

                // This toggle controls two things:
                // * Is platform enabled/disabled?
                // * Platform CPU value
                bool isTargetEnabled = EditorGUILayout.Toggle(name, IsTargetEnabled(inspector));
                if (EditorGUI.EndChangeCheck())
                {
                    value = isTargetEnabled ? defaultValue : DesktopPluginCPUArchitecture.None;
                    inspector.SetPlatformCompatibility(platformName, isTargetEnabled);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        class DesktopMultiCPUProperty : Property
        {
            private readonly BuildTarget m_BuildTarget;
            private DesktopPluginCPUArchitecture[] m_SupportedArchitectures;
            private GUIContent[] m_SupportedArchitectureNames;

            public DesktopMultiCPUProperty(BuildTarget buildTarget, params DesktopPluginCPUArchitecture[] supportedArchitectures) :
                base(cpuKey, cpuKey, DesktopPluginCPUArchitecture.AnyCPU, BuildPipeline.GetBuildTargetName(buildTarget))
            {
                m_BuildTarget = buildTarget;

                // Add "None" and "AnyCPU" architectures to the supported architecture list
                m_SupportedArchitectures = new DesktopPluginCPUArchitecture[supportedArchitectures.Length + 2];
                m_SupportedArchitectures[0] = DesktopPluginCPUArchitecture.None;

                var architectureCount = supportedArchitectures.Length;
                for (int i = 0; i < architectureCount; i++)
                    m_SupportedArchitectures[i + 1] = supportedArchitectures[i];

                m_SupportedArchitectures[m_SupportedArchitectures.Length - 1] = DesktopPluginCPUArchitecture.AnyCPU;
                UpdateArchitectureNames();
            }

            void UpdateArchitectureNames()
            {
                m_SupportedArchitectureNames = new GUIContent[m_SupportedArchitectures.Length];
                for (int i = 0; i < m_SupportedArchitectures.Length; i++)
                    m_SupportedArchitectureNames[i] = L10n.TextContent(GetArchitectureNameInGUI(m_BuildTarget, m_SupportedArchitectures[i]), null, null, null);
            }

            void UpdateSupportedArchitectures(PluginImporterInspector inspector)
            {
                if (m_BuildTarget != BuildTarget.StandaloneOSX)
                    return;

                var includeMacOSIntel = IsMacOSIntelSelected(inspector);
                if (includeMacOSIntel == (Array.IndexOf(m_SupportedArchitectures, DesktopPluginCPUArchitecture.x86_64) >= 0))
                    return;

                var architectures = new List<DesktopPluginCPUArchitecture>(m_SupportedArchitectures);
                if (includeMacOSIntel)
                    architectures.Insert(1, DesktopPluginCPUArchitecture.x86_64);
                else
                    architectures.Remove(DesktopPluginCPUArchitecture.x86_64);

                m_SupportedArchitectures = architectures.ToArray();
                UpdateArchitectureNames();
            }

            DesktopPluginCPUArchitecture GetCurrentArchitecture(PluginImporterInspector inspector)
            {
                if (inspector.GetPlatformCompatibility(platformName) != PluginImporterInspector.Compatibility.Compatible)
                    return DesktopPluginCPUArchitecture.None;

                // Previous Unity versions had only two states: enabled or disabled. If it was enabled, then it means
                // it was compatible with x64 as that was the only architecture available at the time.
                var architecture = value as DesktopPluginCPUArchitecture ? ;
                if (architecture == null || architecture == DesktopPluginCPUArchitecture.None)
                    return DesktopPluginCPUArchitecture.x86_64;

                return architecture.Value;
            }

            int GetArchitectureIndex(DesktopPluginCPUArchitecture architecture)
            {
                for (int i = 0; i < m_SupportedArchitectures.Length; i++)
                {
                    if (architecture == m_SupportedArchitectures[i])
                        return i;
                }

                if (architecture == DesktopPluginCPUArchitecture.None)
                    throw new InvalidOperationException("Supported architectures did not contain DesktopPluginCPUArchitecture.None!");

                // If current architecture is something that's not in supported list, we treat it as the plugin is set to "No architecture".
                return GetArchitectureIndex(DesktopPluginCPUArchitecture.None);
            }

            internal override void OnGUI(PluginImporterInspector inspector)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(10);
                EditorGUI.BeginChangeCheck();

                UpdateSupportedArchitectures(inspector);
                int selectedIndex = GetArchitectureIndex(GetCurrentArchitecture(inspector));
                selectedIndex = EditorGUILayout.Popup(name, selectedIndex, m_SupportedArchitectureNames);

                if (EditorGUI.EndChangeCheck())
                {
                    value = m_SupportedArchitectures[selectedIndex];
                    inspector.SetPlatformCompatibility(platformName, m_SupportedArchitectures[selectedIndex] != DesktopPluginCPUArchitecture.None);
                }
                EditorGUILayout.EndHorizontal();

                if (IsMacOSIntelSelected(inspector))
                {
                    EditorGUILayout.HelpBox(L10n.Tr("This plug-in was set to the Intel 64-bit CPU architecture, " +
                                                    "which macOS no longer supports. " +
                                                    "To use this plug-in on macOS, rebuild it for Apple silicon.", null), MessageType.Warning);
                }
            }

            bool IsMacOSIntelSelected(PluginImporterInspector inspector)
            {
                return m_BuildTarget == BuildTarget.StandaloneOSX &&
                    value as DesktopPluginCPUArchitecture? == DesktopPluginCPUArchitecture.x86_64 &&
                    inspector.GetPlatformCompatibility(platformName) == PluginImporterInspector.Compatibility.Compatible;
            }
        }

        // Windows has 2 build targets. One build target for 32bit that supports 1 CPU architectue. The other for 64 bit that supports multiple 64 bit architectures (x64 and ARM64).
        private readonly DesktopSingleCPUProperty m_Windows32;
        private readonly DesktopMultiCPUProperty m_Windows64;

        // Linux has 1 build target and 2 supported CPU architectures
        private readonly DesktopMultiCPUProperty m_Linux;

        // macOS has 1 build target and only supports Apple silicon
        private readonly DesktopMultiCPUProperty m_MacOS;

        // For Managed plugins the only options for CPU architecture should be "None" or "AnyCPU", so it can be DesktopSingleCPUProperty
        private readonly DesktopSingleCPUProperty m_Windows32Managed;
        private readonly DesktopSingleCPUProperty m_Windows64Managed;
        private readonly DesktopSingleCPUProperty m_LinuxManaged;
        private readonly DesktopSingleCPUProperty m_MacOSManaged;

        private Property[] nativeProperties = null;
        private Property[] managedProperties = null;

        public DesktopPluginImporterExtension()
            : base(null)
        {
            m_Windows32 = new DesktopSingleCPUProperty(BuildTarget.StandaloneWindows, DesktopPluginCPUArchitecture.x86);
            m_Windows64 = new DesktopMultiCPUProperty(BuildTarget.StandaloneWindows64, DesktopPluginCPUArchitecture.x86_64, DesktopPluginCPUArchitecture.ARM64);

            m_Linux = new DesktopMultiCPUProperty(BuildTarget.StandaloneLinux64, DesktopPluginCPUArchitecture.x86_64, DesktopPluginCPUArchitecture.ARM64);
            m_MacOS = new DesktopMultiCPUProperty(BuildTarget.StandaloneOSX, DesktopPluginCPUArchitecture.ARM64);

            // Windows 32-bit (x86) and Windows 64-bit (ARM64/x86_64) are separate targets, so they have separate checkboxes
            // Linux and macOS each have a single 64-bit target
            m_Windows32Managed = new DesktopSingleCPUProperty(L10n.TextContent("Windows x86", null, null, null), BuildTarget.StandaloneWindows);
            m_Windows64Managed = new DesktopSingleCPUProperty(L10n.TextContent("Windows 64-bit", null, null, null), BuildTarget.StandaloneWindows64);
            m_LinuxManaged = new DesktopSingleCPUProperty(L10n.TextContent("Linux x64", null, null, null),BuildTarget.StandaloneLinux64);
            m_MacOSManaged = new DesktopSingleCPUProperty(L10n.TextContent("macOS 64-bit", null, null, null),BuildTarget.StandaloneOSX);

            nativeProperties = new Property[]
            {
                m_Windows32,
                m_Windows64,
                m_Linux,
                m_MacOS,
            };

            managedProperties = new Property[]
            {
                m_Windows32Managed,
                m_Windows64Managed,
                m_LinuxManaged,
                m_MacOSManaged
            };
        }

        private bool IsUsableOnWindows(PluginImporter imp)
        {
            if (!imp.isNativePlugin)
                return true;

            string ext = Path.GetExtension(imp.assetPath).ToLower();
            return ext == ".dll" || IsCppPluginFile(imp.assetPath);
        }

        private bool IsUsableOnOSX(PluginImporter imp)
        {
            if (!imp.isNativePlugin)
                return true;

            string ext = FileUtil.GetPathExtension(imp.assetPath).ToLower();
            return ext == "bundle" || ext == "dylib" || ext == "xcprivacy" || IsLinuxLibrary(imp.assetPath) || IsCppPluginFile(imp.assetPath);
        }

        private bool IsUsableOnLinux(PluginImporter imp)
        {
            if (!imp.isNativePlugin)
                return true;

            return IsLinuxLibrary(imp.assetPath) || IsCppPluginFile(imp.assetPath);
        }

        protected override Property[] GetPropertiesForInspector(PluginImporterInspector inspector)
        {
            return inspector.importer.isNativePlugin ? nativeProperties : managedProperties;
        }

        public override void OnPlatformSettingsGUI(PluginImporterInspector inspector)
        {
            PluginImporter imp = inspector.importer;
            EditorGUI.BeginChangeCheck();
            // skip CPU property for things that aren't native libs
            if (imp.isNativePlugin)
            {
                if (IsUsableOnWindows(imp))
                {
                    EditorGUILayout.LabelField(L10n.TextContent("Windows", null, null, null), EditorStyles.boldLabel);
                    m_Windows32.OnGUI(inspector);
                    m_Windows64.OnGUI(inspector);
                    EditorGUILayout.Space();
                }

                if (IsUsableOnLinux(imp))
                {
                    EditorGUILayout.LabelField(L10n.TextContent("Linux", null, null, null), EditorStyles.boldLabel);
                    m_Linux.OnGUI(inspector);
                    EditorGUILayout.Space();
                }

                if (IsUsableOnOSX(imp))
                {
                    EditorGUILayout.LabelField(L10n.TextContent("macOS", null, null, null), EditorStyles.boldLabel);
                    m_MacOS.OnGUI(inspector);
                    EditorGUILayout.Space();
                }
            }
            else
            {
                // Managed plugins are usable on all platforms
                m_Windows32Managed.OnGUI(inspector);
                m_Windows64Managed.OnGUI(inspector);
                EditorGUILayout.Space();

                m_LinuxManaged.OnGUI(inspector);
                EditorGUILayout.Space();

                m_MacOSManaged.OnGUI(inspector);
                EditorGUILayout.Space();
            }

            if (EditorGUI.EndChangeCheck())
                hasModified = true;
        }

        public void ValidateSingleCPUTargets(PluginImporterInspector inspector)
        {
#pragma warning disable UAC2001 // Avoid Linq
            var singleCPUTargets = GetPropertiesForInspector(inspector).OfType<DesktopSingleCPUProperty>();
#pragma warning restore UAC2001

            foreach (var target in singleCPUTargets)
            {
                target.value = target.IsTargetEnabled(inspector) ? target.defaultValue : DesktopPluginCPUArchitecture.None;

                foreach (var importer in inspector.importers)
                {
                    importer.SetPlatformData(target.platformName, cpuKey, target.value.ToString());
                }
            }
        }

        public override string CalculateFinalPluginPath(string platformName, PluginImporter imp)
        {
            BuildTarget target = BuildPipeline.GetBuildTargetByName(platformName);
            bool pluginForWindows = target == BuildTarget.StandaloneWindows || target == BuildTarget.StandaloneWindows64;
#pragma warning disable 612, 618
            bool pluginForOSX = target == BuildTarget.StandaloneOSXIntel || target == BuildTarget.StandaloneOSXIntel64 || target == BuildTarget.StandaloneOSX;
            bool pluginForLinux = target == BuildTarget.StandaloneLinux || target == BuildTarget.StandaloneLinux64 || target == BuildTarget.StandaloneLinuxUniversal || target == BuildTarget.LinuxHeadlessSimulation;
#pragma warning restore 612, 618

            if (!pluginForLinux && !pluginForOSX && !pluginForWindows)
                throw new Exception(string.Format("Failed to resolve standalone platform, platform string '{0}', resolved target '{1}'",
                    platformName, target.ToString()));

            if (pluginForWindows && !IsUsableOnWindows(imp))
                return string.Empty;
            if (pluginForOSX && !IsUsableOnOSX(imp))
                return string.Empty;
            if (pluginForLinux && !IsUsableOnLinux(imp))
                return string.Empty;

            string cpu = imp.GetPlatformData(platformName, cpuKey);

            if (string.Compare(cpu, "None", true) == 0)
                return string.Empty;

            if (pluginForWindows)
            {
                if (string.Compare(cpu, nameof(DesktopPluginCPUArchitecture.ARM64), true) == 0)
                {
                    return Path.Combine(cpu, Path.GetFileName(imp.assetPath));
                }

                // Fix case 1185926: plugins for x86_64 are supposed to be copied to Plugins/x86_64
                // Plugins for x86 are supposed to be copied to Plugins/x86
                var cpuName = target == BuildTarget.StandaloneWindows ? nameof(DesktopPluginCPUArchitecture.x86) : nameof(DesktopPluginCPUArchitecture.x86_64);
                return Path.Combine(cpuName, Path.GetFileName(imp.assetPath));
            }

            if (pluginForOSX)
            {
                // Add the correct architecture if not AnyCPU
                return base.CalculateFinalPluginPath(platformName, imp);
            }

            if(pluginForLinux)
            {
                return Path.Combine(cpu, Path.GetFileName(imp.assetPath));
            }

            // For files this will return filename, for directories, this will return last path component
            return Path.GetFileName(imp.assetPath);
        }

        // Regex that matchers strings ending in ".so" or ".so.12" or ".so.4.7" and so on.
        private static readonly Regex LinuxLibraryRegex = new Regex(@"\.so(\.[0-9]+)*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        internal static bool IsLinuxLibrary(string assetPath)
        {
            return LinuxLibraryRegex.IsMatch(assetPath);
        }

        internal static bool IsCppPluginFile(string assetPath)
        {
            var extension = Path.GetExtension(assetPath).ToLower();
            return extension == ".cpp" || extension == ".c" || extension == ".h" || extension == ".mm" || extension == ".m";
        }

        static string GetArchitectureNameInGUI(BuildTarget buildTarget, DesktopPluginCPUArchitecture architecture)
        {
            switch (architecture)
            {
                case DesktopPluginCPUArchitecture.None :
                    return "None";

                case DesktopPluginCPUArchitecture.x86:
                    return "x86";

                case DesktopPluginCPUArchitecture.x86_64:
                    return buildTarget == BuildTarget.StandaloneOSX ? "Intel 64-bit" : "x64";

                case DesktopPluginCPUArchitecture.ARM64:
                    return buildTarget == BuildTarget.StandaloneOSX ? "Apple silicon" : "ARM64";

                case DesktopPluginCPUArchitecture.AnyCPU:
                    return "Any CPU";

                default:
                    throw new NotSupportedException("Unknown DesktopPluginCPUArchitecture value: " + architecture);
            }
        }
    }
}
