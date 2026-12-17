// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEditor;
using UnityEditor.Modules;

namespace UnityEditor
{
    internal class EditorPluginImporterExtension : DefaultPluginImporterExtension
    {
        internal enum EditorPluginCPUArchitecture
        {
            AnyCPU = 0,
            x86_64,
            ARM64
        }

        internal enum EditorPluginOSArchitecture
        {
            AnyOS,
            [InspectorName("macOS")]
            OSX,
            Windows,
            Linux
        }

        internal class EditorProperty : Property
        {
            public EditorProperty(GUIContent name, string key, object defaultValue)
                : base(name, key, defaultValue, BuildPipeline.GetEditorTargetName())
            {
            }

            internal override void Reset(PluginImporterInspector inspector)
            {
                string valueString = inspector.importer.GetEditorData(key);
                ParseStringValue(inspector, valueString);
            }

            internal override void Apply(PluginImporterInspector inspector)
            {
                inspector.importer.SetEditorData(key, value.ToString());
            }
        }

        internal class CPUProperty : Property
        {
            private readonly Func<Enum, bool> validArch;
            private EditorPluginOSArchitecture currentOS;
            EditorPluginCPUArchitecture[] m_Architectures;
            GUIContent[] m_ArchitectureNames;

            public CPUProperty(GUIContent name, string key, EditorPluginCPUArchitecture defaultValue, Func<Enum, bool> validArch)
                : base(name, key, defaultValue, BuildPipeline.GetEditorTargetName())
            {
                this.validArch = validArch;
                this.currentOS = EditorPluginOSArchitecture.AnyOS;
                RebuildArchitectureList(false);
            }

            internal override void Reset(PluginImporterInspector inspector)
            {
                string valueString = inspector.importer.GetEditorData(key);
                ParseStringValue(inspector, valueString);
            }

            internal override void Apply(PluginImporterInspector inspector)
            {
                inspector.importer.SetEditorData(key, value.ToString());
            }

            internal override void OnGUI(PluginImporterInspector inspector)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                int selectedIndex = Array.IndexOf(m_Architectures, GetCurrentArchitecture(inspector));
                selectedIndex = EditorGUILayout.Popup(name, selectedIndex, m_ArchitectureNames);
                if (EditorGUI.EndChangeCheck() && selectedIndex >= 0)
                {
                    value = m_Architectures[selectedIndex];
                }
                EditorGUILayout.EndHorizontal();
            }

            private EditorPluginCPUArchitecture GetCurrentArchitecture(PluginImporterInspector inspector)
            {
                var arch = value as EditorPluginCPUArchitecture?;
                if (arch == null)
                {
                    return EditorPluginCPUArchitecture.AnyCPU;
                }
                return arch.Value;
            }

            public void UpdateArchitectureNames(EditorPluginOSArchitecture osValue)
            {
                // show x86_64 on macOS if the value was already serialized
                // otherwise don't include this option because Intel arch is not supported on macOS anymore
                var includeMacOSIntel = osValue == EditorPluginOSArchitecture.OSX &&
                    value as EditorPluginCPUArchitecture? == EditorPluginCPUArchitecture.x86_64;
                var listsMacOSIntel = currentOS == EditorPluginOSArchitecture.OSX &&
                    Array.IndexOf(m_Architectures, EditorPluginCPUArchitecture.x86_64) >= 0;
                if (currentOS != osValue || includeMacOSIntel != listsMacOSIntel)
                {
                    currentOS = osValue;
                    RebuildArchitectureList(includeMacOSIntel);
                }
            }

            void RebuildArchitectureList(bool includeMacOSIntel)
            {
                var architectures = new List<EditorPluginCPUArchitecture>();
                foreach (EditorPluginCPUArchitecture architecture in Enum.GetValues(typeof(EditorPluginCPUArchitecture)))
                {
                    if (IsSupportedArchitecture(currentOS, architecture) || (includeMacOSIntel && architecture == EditorPluginCPUArchitecture.x86_64))
                        architectures.Add(architecture);
                }

                m_Architectures = architectures.ToArray();
                m_ArchitectureNames = new GUIContent[m_Architectures.Length];
                for (int i = 0; i < m_Architectures.Length; i++)
                {
                    m_ArchitectureNames[i] = L10n.TextContent(GetArchitectureName(currentOS, m_Architectures[i]), null, null, null);
                }
            }

            static string GetArchitectureName(EditorPluginOSArchitecture os, EditorPluginCPUArchitecture architecture)
            {
                switch (architecture)
                {
                    case EditorPluginCPUArchitecture.x86_64:
                        return os == EditorPluginOSArchitecture.OSX ? "Intel 64-bit" : "x64";

                    case EditorPluginCPUArchitecture.ARM64:
                        return os == EditorPluginOSArchitecture.OSX ? "Apple silicon" : "Arm64";

                    case EditorPluginCPUArchitecture.AnyCPU:
                        return "Any CPU";

                    default:
                        throw new NotSupportedException("Unknown EditorPluginCPUArchitecture value: " + architecture);
                }
            }
        }

        static bool IsSupportedArchitecture(EditorPluginOSArchitecture os, EditorPluginCPUArchitecture architecture)
        {
            return os != EditorPluginOSArchitecture.OSX || architecture != EditorPluginCPUArchitecture.x86_64;
        }

        private CPUProperty editorCPUProperty;
        private EditorProperty editorOSProperty;

        public EditorPluginImporterExtension() : base(null)
        {
            editorCPUProperty = new CPUProperty(L10n.TextContent("CPU", "The processor architectiure that this plugin is compatible with", null, null), "CPU", EditorPluginCPUArchitecture.AnyCPU, (Enum e) => CanSelectArch(e));
            editorOSProperty = new EditorProperty(L10n.TextContent("OS", "The Editor operating system that this plugin is compatible with", null, null), "OS", EditorPluginOSArchitecture.AnyOS);

            properties = new Property[] { editorOSProperty, editorCPUProperty };
        }

        public override void OnPlatformSettingsGUI(PluginImporterInspector inspector)
        {
            EditorGUI.BeginChangeCheck();

            editorOSProperty.OnGUI(inspector);
            editorCPUProperty.UpdateArchitectureNames((EditorPluginOSArchitecture)editorOSProperty.value);
            editorCPUProperty.OnGUI(inspector);

            if (EditorGUI.EndChangeCheck())
            {
                if (!CanSelectArch(editorCPUProperty.value as Enum))
                    editorCPUProperty.value = EditorPluginCPUArchitecture.AnyCPU;

                hasModified = true;
            }

            if ((EditorPluginOSArchitecture)editorOSProperty.value == EditorPluginOSArchitecture.OSX &&
                editorCPUProperty.value as EditorPluginCPUArchitecture? == EditorPluginCPUArchitecture.x86_64)
            {
                EditorGUILayout.HelpBox(L10n.Tr("This plug-in was set to the Intel 64-bit CPU architecture, " +
                                                "which macOS no longer supports, so the Editor doesn't load it. " +
                                                "To use this plug-in on macOS, rebuild it for Apple silicon.", null), MessageType.Warning);
            }
        }

        private bool CanSelectArch(Enum value)
        {
            var arch = (EditorPluginCPUArchitecture)value;
            var os = (EditorPluginOSArchitecture)editorOSProperty.value;

            switch (os)
            {
                case EditorPluginOSArchitecture.AnyOS:
                    return arch == EditorPluginCPUArchitecture.AnyCPU;
                case EditorPluginOSArchitecture.OSX:
                case EditorPluginOSArchitecture.Windows:
                    return IsSupportedArchitecture(os, arch);
                case EditorPluginOSArchitecture.Linux:
                    return arch != EditorPluginCPUArchitecture.ARM64;
                default:
                    return false;
            }
        }
    }
}
