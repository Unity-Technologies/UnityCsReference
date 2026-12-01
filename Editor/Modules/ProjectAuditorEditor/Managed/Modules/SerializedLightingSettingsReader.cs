// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.IO;

namespace Unity.ProjectAuditor.Editor.Modules
{
    // Lighting Settings values as they are saved in a text-serialized file, before Unity upgrades or overrides them on load
    internal struct SerializedLightingSettings
    {
        // True if the file is a scene from before Lighting Settings existed, which keeps its Lighting Settings in LightmapSettings
        public bool IsLegacyScene { get; set; }

        public bool HasBakeBackend { get; set; }
        public int BakeBackend { get; set; }
        public bool EnableBakedLightmaps { get; set; }

        // The saved value, which Unity ignores in the Editor because Enlighten Realtime Global Illumination is removed
        public bool EnableRealtimeLightmaps { get; set; }
    }

    // Reads the Lighting Settings that a text-serialized scene or Lighting Settings asset is saved with:
    // from its LightingSettings object, or from the LightmapSettings of a scene from before Lighting Settings existed.
    internal static class SerializedLightingSettingsReader
    {
        const string k_UnityDirective = "%UNITY ";
        const string k_YamlDirective = "%YAML ";

        // Documents in a text-serialized file start with the class ID of the object they contain
        const string k_DocumentHeaderPrefix = "--- ";
        const string k_LightingSettingsDocumentHeader = "--- !u!850595691 ";
        const string k_LightmapSettingsDocumentHeader = "--- !u!157 ";
        const string k_LightingSettingsReferenceKey = "  m_LightingSettings: ";
        const string k_GuidKey = "guid: ";
        const string k_SerializedVersionKey = "  serializedVersion: ";
        const string k_BakeBackendKey = "  m_BakeBackend: ";
        const string k_EnableBakedLightmapsKey = "  m_EnableBakedLightmaps: ";
        const string k_EnableRealtimeLightmapsKey = "  m_EnableRealtimeLightmaps: ";
        const string k_BakeEnvironmentLightingKey = "  m_BakeEnvironmentLighting: ";
        const string k_BakeRealtimeEmissionKey = "  m_BakeRealtimeEmission: ";

        // LightmapSettings from before Lighting Settings existed keep the lightmapper in m_LightmapEditorSettings,
        // and LightmapEditorSettings from before multiple lightmappers existed always use Enlighten
        const int k_LastLegacyLightmapSettingsVersion = 11;
        const int k_LastEnlightenOnlyLightmapEditorSettingsVersion = 6;
        const string k_NestedPrefix = "    ";
        const string k_GISettingsKey = "  m_GISettings:";
        const string k_LightmapEditorSettingsKey = "  m_LightmapEditorSettings:";
        const string k_NestedSerializedVersionKey = "    serializedVersion: ";
        const string k_NestedBakeBackendKey = "    m_BakeBackend: ";
        const string k_NestedEnableBakedLightmapsKey = "    m_EnableBakedLightmaps: ";
        const string k_NestedEnableRealtimeLightmapsKey = "    m_EnableRealtimeLightmaps: ";

        // Serialized value of LightingSettings.Lightmapper for Enlighten Baked Global Illumination
        internal const int k_BakeBackendEnlighten = 0;

        enum SerializedDocument
        {
            Other,
            LightmapSettings,
            LightingSettings,
        }

        // Returns false if the file doesn't exist, is binary-serialized, or has no Lighting Settings of its own:
        // a scene which references a Lighting Settings asset, or none.
        public static bool TryRead(string assetPath, out SerializedLightingSettings settings)
        {
            settings = new SerializedLightingSettings
            {
                BakeBackend = -1,
                EnableBakedLightmaps = true,
            };

            if (!File.Exists(assetPath))
                return false;

            var foundLightingSettings = false;
            var lightmapSettingsVersion = int.MaxValue;
            var lightmapEditorSettingsVersion = int.MaxValue;

            using (var reader = new StreamReader(assetPath))
            {
                // Text-serialized files start with the %YAML directive, which 7.0 alpha builds preceded with a %UNITY directive
                var line = reader.ReadLine();
                if (line != null && line.StartsWith(k_UnityDirective, StringComparison.Ordinal))
                    line = reader.ReadLine();
                if (line == null || !line.StartsWith(k_YamlDirective, StringComparison.Ordinal))
                    return false;

                var document = SerializedDocument.Other;
                var section = string.Empty;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith(k_DocumentHeaderPrefix, StringComparison.Ordinal))
                    {
                        if (document == SerializedDocument.LightingSettings)
                            break;
                        if (document == SerializedDocument.LightmapSettings && lightmapSettingsVersion <= k_LastLegacyLightmapSettingsVersion)
                            break;

                        if (line.StartsWith(k_LightingSettingsDocumentHeader, StringComparison.Ordinal))
                        {
                            document = SerializedDocument.LightingSettings;
                            foundLightingSettings = true;
                        }
                        else if (line.StartsWith(k_LightmapSettingsDocumentHeader, StringComparison.Ordinal))
                            document = SerializedDocument.LightmapSettings;
                        else
                            document = SerializedDocument.Other;
                        continue;
                    }

                    if (document == SerializedDocument.LightingSettings)
                        ReadLightingSettingsLine(line, ref settings);
                    else if (document == SerializedDocument.LightmapSettings)
                    {
                        if (!line.StartsWith(k_NestedPrefix, StringComparison.Ordinal))
                            section = line;

                        // A scene which references a Lighting Settings asset, or none, has no embedded Lighting Settings,
                        // so there's no need to read the rest of the scene.
                        if (line.StartsWith(k_LightingSettingsReferenceKey, StringComparison.Ordinal) &&
                            (line.Contains("guid:") || line.Contains("{fileID: 0}")))
                            return false;

                        if (TryParseValue(line, k_SerializedVersionKey, out var value))
                            lightmapSettingsVersion = value;
                        else if (lightmapSettingsVersion > k_LastLegacyLightmapSettingsVersion)
                            continue;
                        else if (section == k_GISettingsKey)
                            ReadLegacyGISettingsLine(line, ref settings);
                        else if (section == k_LightmapEditorSettingsKey && TryParseValue(line, k_NestedSerializedVersionKey, out value))
                            lightmapEditorSettingsVersion = value;
                        else if (section == k_LightmapEditorSettingsKey)
                            ReadLegacyLightmapEditorSettingsLine(line, ref settings);
                    }
                }
            }

            if (lightmapSettingsVersion <= k_LastLegacyLightmapSettingsVersion)
            {
                settings.IsLegacyScene = true;
                foundLightingSettings = true;

                if (lightmapEditorSettingsVersion <= k_LastEnlightenOnlyLightmapEditorSettingsVersion)
                {
                    settings.BakeBackend = k_BakeBackendEnlighten;
                    settings.HasBakeBackend = true;
                }
            }

            return foundLightingSettings;
        }

        static void ReadLightingSettingsLine(string line, ref SerializedLightingSettings settings)
        {
            if (TryParseValue(line, k_BakeBackendKey, out var value))
            {
                settings.BakeBackend = value;
                settings.HasBakeBackend = true;
            }
            else if (TryParseValue(line, k_EnableBakedLightmapsKey, out value))
                settings.EnableBakedLightmaps = value != 0;
            else if (TryParseValue(line, k_EnableRealtimeLightmapsKey, out value))
                settings.EnableRealtimeLightmaps = value != 0;
        }

        static void ReadLegacyGISettingsLine(string line, ref SerializedLightingSettings settings)
        {
            if (TryParseValue(line, k_NestedEnableBakedLightmapsKey, out var value))
                settings.EnableBakedLightmaps = value != 0;
            else if (TryParseValue(line, k_NestedEnableRealtimeLightmapsKey, out value))
                settings.EnableRealtimeLightmaps = value != 0;
        }

        static void ReadLegacyLightmapEditorSettingsLine(string line, ref SerializedLightingSettings settings)
        {
            if (TryParseValue(line, k_NestedBakeBackendKey, out var value))
            {
                settings.BakeBackend = value;
                settings.HasBakeBackend = true;
            }
        }

        // Returns the GUID of the Lighting Settings asset that a text-serialized scene references, if any
        public static bool TryReadLightingSettingsAssetGuid(string scenePath, out string guid)
        {
            guid = null;
            if (!File.Exists(scenePath))
                return false;

            using (var reader = new StreamReader(scenePath))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (!line.StartsWith(k_LightingSettingsReferenceKey, StringComparison.Ordinal))
                        continue;

                    var guidStart = line.IndexOf(k_GuidKey, StringComparison.Ordinal);
                    if (guidStart < 0)
                        return false;

                    guidStart += k_GuidKey.Length;
                    var guidEnd = line.IndexOf(',', guidStart);
                    guid = guidEnd < 0 ? line.Substring(guidStart) : line.Substring(guidStart, guidEnd - guidStart);
                    return !string.IsNullOrEmpty(guid);
                }
            }

            return false;
        }

        // Sets m_EnableRealtimeLightmaps to 0, and m_BakeEnvironmentLighting and m_BakeRealtimeEmission to 1,
        // in the LightingSettings objects of a text-serialized file, keeping its line endings.
        // Returns false if no LightingSettings object has Realtime Global Illumination enabled.
        public static bool TryReplaceRealtimeGIWithBakeSettings(string assetPath)
        {
            if (!File.Exists(assetPath))
                return false;

            var lines = File.ReadAllText(assetPath).Split('\n');
            var document = SerializedDocument.Other;
            var hadRealtimeGI = false;
            for (var i = 0; i < lines.Length; ++i)
            {
                var line = lines[i];
                if (line.StartsWith(k_DocumentHeaderPrefix, StringComparison.Ordinal))
                {
                    document = line.StartsWith(k_LightingSettingsDocumentHeader, StringComparison.Ordinal) ? SerializedDocument.LightingSettings : SerializedDocument.Other;
                    continue;
                }

                if (document != SerializedDocument.LightingSettings)
                    continue;

                var lineEnding = line.EndsWith("\r", StringComparison.Ordinal) ? "\r" : string.Empty;
                var trimmedLine = line.TrimEnd('\r');
                if (TryParseValue(trimmedLine, k_EnableRealtimeLightmapsKey, out var value))
                {
                    hadRealtimeGI |= value != 0;
                    lines[i] = k_EnableRealtimeLightmapsKey + "0" + lineEnding;
                }
                else if (TryParseValue(trimmedLine, k_BakeEnvironmentLightingKey, out _))
                    lines[i] = k_BakeEnvironmentLightingKey + "1" + lineEnding;
                else if (TryParseValue(trimmedLine, k_BakeRealtimeEmissionKey, out _))
                    lines[i] = k_BakeRealtimeEmissionKey + "1" + lineEnding;
            }

            if (hadRealtimeGI)
                File.WriteAllText(assetPath, string.Join("\n", lines));
            return hadRealtimeGI;
        }

        static bool TryParseValue(string line, string key, out int value)
        {
            value = 0;
            return line.StartsWith(key, StringComparison.Ordinal) && int.TryParse(line.Substring(key.Length), out value);
        }
    }
}
