// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UnityEditor
{
    interface ISettingsPropertySource
    {
        // Integers and enums use the invariant culture, booleans are "0" or "1"
        bool TryGetValueString(string propertyPath, out string value);
        bool IsMap(string propertyPath);
        // A value the Inspector edits as one control, such as a Vector3 or a Color
        bool IsCompoundValue(string propertyPath);
        bool TryGetManagedReferenceType(string propertyPath, out string assemblyName, out string className);
        void GetFieldNames(string propertyPath, List<string> fieldNames);
    }

    enum SettingsQualifierKind
    {
        None,
        BuildTarget,
        QualityLevel,
        Tier,
    }

    readonly struct SettingsChangeKey : IEquatable<SettingsChangeKey>
    {
        public string settingsObject { get; }
        public string propertyPath { get; }
        public SettingsQualifierKind qualifierKind { get; }
        public string qualifier { get; }

        public SettingsChangeKey(string settingsObject, string propertyPath, SettingsQualifierKind qualifierKind, string qualifier)
        {
            this.settingsObject = settingsObject;
            this.propertyPath = propertyPath;
            this.qualifierKind = qualifierKind;
            this.qualifier = qualifier ?? string.Empty;
        }

        public bool Equals(SettingsChangeKey other)
        {
            return settingsObject == other.settingsObject &&
                propertyPath == other.propertyPath &&
                qualifierKind == other.qualifierKind &&
                qualifier == other.qualifier;
        }

        public override bool Equals(object obj)
        {
            return obj is SettingsChangeKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(settingsObject, propertyPath, qualifierKind, qualifier);
        }

        public override string ToString()
        {
            var path = settingsObject + "/" + propertyPath;
            return qualifierKind == SettingsQualifierKind.None ? path : path + "@" + qualifier;
        }
    }

    // Keys hold field names from code, platform names, and quality level or tier indices, never values or user text
    class SettingsPropertyPathNormalizer
    {
        const string k_ArraySegment = "Array";
        const string k_ArrayInfix = "." + k_ArraySegment + ".";
        const string k_ArraySizeSegment = "size";
        const string k_ArrayDataPrefix = "data[";
        const string k_ManagedReferencesPrefix = "managedReferences[";
        const string k_MapKeySegment = "first";
        const string k_MapValueSegment = "second";
        const string k_BuildTargetField = "m_BuildTarget";
        const string k_TierField = "m_Tier";
        const string k_CollectionSuffix = "[]";

        static readonly (string settingsObject, string arrayPath)[] k_QualityLevelArrays =
        {
            ("QualitySettings", "m_QualitySettings"),
        };

        // The field a user changed when the editor adds a per-platform entry that has more than one field
        static readonly (string settingsObject, string arrayPath, string field)[] k_NewEntryFields =
        {
            // The API list can only be edited after Auto Graphics API is turned off, which adds the entry
            ("PlayerSettings", "m_BuildTargetGraphicsAPIs", "m_Automatic"),
        };

        // Fields that one control writes together, mapped to the field that names the control
        static readonly (string settingsObject, string path, string fieldPath)[] k_FieldsWrittenTogether =
        {
            ("PlayerSettings", "m_BuildTargetGraphicsAPIs.m_UGKFlags[]", "m_BuildTargetGraphicsAPIs.m_APIs[]"),
        };

        static readonly string[] k_MapKeyFields = { k_MapKeySegment };
        static readonly string[] k_PlatformListKeyFields = { k_BuildTargetField, k_TierField };

        readonly HashSet<string> m_EnabledSettingsObjects;
        readonly Func<string, string> m_ResolvePlatformName;
        readonly Func<string, bool> m_IsUnityAssembly;

        // resolvePlatformName returns null for a map key or m_BuildTarget value that is not a platform name
        public SettingsPropertyPathNormalizer(IEnumerable<string> enabledSettingsObjects, Func<string, string> resolvePlatformName, Func<string, bool> isUnityAssembly)
        {
            m_EnabledSettingsObjects = new HashSet<string>(enabledSettingsObjects);
            m_ResolvePlatformName = resolvePlatformName;
            m_IsUnityAssembly = isUnityAssembly;
        }

        public bool IsEnabled(string settingsObject)
        {
            return settingsObject != null && m_EnabledSettingsObjects.Contains(settingsObject);
        }

        public bool TryNormalize(string settingsObject, string propertyPath, ISettingsPropertySource source, out SettingsChangeKey key)
        {
            key = default;
            if (!IsEnabled(settingsObject) || string.IsNullOrEmpty(propertyPath))
                return false;

            var segments = propertyPath.Split('.');
            var path = new StringBuilder();
            var qualifierKind = SettingsQualifierKind.None;
            string qualifier = null;
            string rawPath = null;
            bool isInPlatformEntry = false;
            int i = 0;

            if (segments[0].StartsWith(k_ManagedReferencesPrefix, StringComparison.Ordinal))
            {
                if (!TryGetUnityManagedReferenceClass(source, segments[0], out var className))
                    return false;
                path.Append(className);
                rawPath = segments[0];
                i = 1;
            }

            while (i < segments.Length)
            {
                var segment = segments[i];
                if (segment != k_ArraySegment)
                {
                    // Components of a vector or a color belong to the field the user edits as one control
                    if (rawPath != null && source.IsCompoundValue(rawPath))
                        break;
                    if (!IsIdentifier(segment))
                        return false;
                    if (path.Length > 0)
                        path.Append('.');
                    path.Append(segment);
                    rawPath = rawPath == null ? segment : rawPath + "." + segment;
                    ++i;
                    continue;
                }

                if (rawPath == null || i + 1 >= segments.Length)
                    return false;
                var arrayPath = rawPath;
                var arrayChild = segments[i + 1];
                i += 2;

                // An array in a per-platform entry is one control however its elements change, such as platform icons
                if (isInPlatformEntry)
                {
                    if (arrayChild != k_ArraySizeSegment && !TryParseArrayIndex(arrayChild, out _))
                        return false;
                    path.Append(k_CollectionSuffix);
                    break;
                }

                if (arrayChild == k_ArraySizeSegment)
                {
                    // Per-platform collections only grow and shrink as a side effect of setting a platform value
                    if (TryFindKeyedCollectionKind(source, arrayPath, out _))
                        return false;
                    path.Append(k_CollectionSuffix);
                    break;
                }

                if (!TryParseArrayIndex(arrayChild, out var index))
                    return false;
                var elementPath = arrayPath + k_ArrayInfix + arrayChild;

                if (source.IsMap(arrayPath))
                {
                    // A key that is not a platform name can be any text, so it never becomes the qualifier
                    if (i >= segments.Length || segments[i] != k_MapValueSegment)
                        return false;
                    var platform = ResolveMapKeyPlatform(source, elementPath + "." + k_MapKeySegment);
                    if (platform != null && qualifierKind == SettingsQualifierKind.None)
                    {
                        qualifierKind = SettingsQualifierKind.BuildTarget;
                        qualifier = platform;
                    }
                    else
                        path.Append(k_CollectionSuffix);
                    rawPath = elementPath + "." + k_MapValueSegment;
                    ++i;
                    continue;
                }

                if (source.TryGetManagedReferenceType(elementPath, out _, out _))
                {
                    // Managed references are stored under random ids, so the referenced type identifies the field
                    if (!TryGetUnityManagedReferenceClass(source, elementPath, out var className))
                        return false;
                    path.Clear();
                    path.Append(className);
                    rawPath = elementPath;
                    continue;
                }

                if (qualifierKind == SettingsQualifierKind.None && IsQualityLevelArray(settingsObject, arrayPath))
                {
                    qualifierKind = SettingsQualifierKind.QualityLevel;
                    qualifier = "q" + index;
                    rawPath = elementPath;
                    continue;
                }

                if (qualifierKind == SettingsQualifierKind.None &&
                    source.TryGetValueString(elementPath + "." + k_BuildTargetField, out var rawBuildTarget))
                {
                    if (i < segments.Length && (segments[i] == k_BuildTargetField || segments[i] == k_TierField))
                        return false;
                    var platform = m_ResolvePlatformName(rawBuildTarget);
                    if (platform == null)
                        path.Append(k_CollectionSuffix);
                    else if (TryGetTier(source, elementPath, out var tier))
                    {
                        qualifierKind = SettingsQualifierKind.Tier;
                        qualifier = platform + ",t" + tier;
                    }
                    else
                    {
                        qualifierKind = SettingsQualifierKind.BuildTarget;
                        qualifier = platform;
                    }
                    rawPath = elementPath;
                    isInPlatformEntry = true;

                    // Later edits of the entry name the field, so a new entry names it too when it is known
                    if (i >= segments.Length &&
                        TryGetNewEntryField(settingsObject, arrayPath, elementPath, source, out var field))
                    {
                        path.Append('.');
                        path.Append(field);
                    }
                    continue;
                }

                path.Append(k_CollectionSuffix);
                rawPath = elementPath;
            }

            if (path.Length == 0)
                return false;

            var controlPath = GetControlFieldPath(settingsObject, path.ToString());
            key = new SettingsChangeKey(settingsObject, controlPath, qualifierKind, qualifier);
            return true;
        }

        static bool TryGetNewEntryField(string settingsObject, string arrayPath, string elementPath, ISettingsPropertySource source, out string field)
        {
            foreach (var entry in k_NewEntryFields)
            {
                if (entry.settingsObject == settingsObject && entry.arrayPath == arrayPath)
                {
                    field = entry.field;
                    return true;
                }
            }

            // With more than one field, the diff of a new entry does not tell which one the user changed
            field = null;
            var fieldNames = new List<string>();
            source.GetFieldNames(elementPath, fieldNames);
            foreach (var fieldName in fieldNames)
            {
                if (fieldName == k_BuildTargetField || fieldName == k_TierField)
                    continue;
                if (field != null || !IsIdentifier(fieldName))
                {
                    field = null;
                    return false;
                }
                field = fieldName;
            }
            if (field == null)
                return false;

            if (source.TryGetValueString(elementPath + "." + field + k_ArrayInfix + k_ArraySizeSegment, out _))
                field += k_CollectionSuffix;
            return true;
        }

        static string GetControlFieldPath(string settingsObject, string path)
        {
            foreach (var entry in k_FieldsWrittenTogether)
            {
                if (entry.settingsObject == settingsObject && entry.path == path)
                    return entry.fieldPath;
            }
            return path;
        }

        // Diffs address entries by index, so an insert moves later entries, and a grown array may only report its size.
        // earlierSource has the values before the change, if they are known.
        public static void CollectLogicalChanges(IReadOnlyList<UndoPropertyModification> modifications, ISettingsPropertySource source, List<string> logicalChangePaths, ISettingsPropertySource earlierSource = null)
        {
            Dictionary<string, KeyedCollectionChanges> collections = null;
            foreach (var modification in modifications)
            {
                var propertyPath = modification.currentValue.propertyPath;
                // A per-platform list that is empty now only shows its keys in the values before the change
                if (!TryFindKeyedCollection(source, propertyPath, out var arrayPath, out var isMap) &&
                    (earlierSource == null ||
                        !TryFindKeyedCollection(earlierSource, propertyPath, out arrayPath, out isMap)))
                {
                    logicalChangePaths.Add(propertyPath);
                    continue;
                }

                collections ??= new Dictionary<string, KeyedCollectionChanges>();
                if (!collections.TryGetValue(arrayPath, out var changes))
                {
                    changes = new KeyedCollectionChanges { isMap = isMap };
                    collections.Add(arrayPath, changes);
                }
                changes.Add(modification, propertyPath.Substring(arrayPath.Length + k_ArrayInfix.Length));
            }

            if (collections == null)
                return;

            foreach (var collection in collections)
            {
                collection.Value.CollectLogicalChanges(collection.Key, source, logicalChangePaths);
            }
        }

        class KeyedCollectionChanges
        {
            public bool isMap;
            int? m_PreviousSize;
            readonly Dictionary<(int index, string field), string> m_PreviousKeyFields = new Dictionary<(int, string), string>();
            readonly List<(int index, string valueSuffix, UndoPropertyModification modification)> m_Values = new List<(int, string, UndoPropertyModification)>();

            string[] keyFields => isMap ? k_MapKeyFields : k_PlatformListKeyFields;

            public void Add(UndoPropertyModification modification, string arrayChild)
            {
                var previousValue = modification.previousValue?.value;
                if (arrayChild == k_ArraySizeSegment)
                {
                    if (TryParseNonNegative(previousValue, out var previousSize))
                        m_PreviousSize = previousSize;
                    return;
                }

                int close = arrayChild.IndexOf(']');
                if (close < 0 || !TryParseArrayIndex(arrayChild.Substring(0, close + 1), out var index))
                    return;

                var suffix = arrayChild.Substring(close + 1);
                foreach (var field in keyFields)
                {
                    if (suffix == "." + field)
                    {
                        m_PreviousKeyFields[(index, field)] = previousValue;
                        return;
                    }
                }
                m_Values.Add((index, suffix, modification));
            }

            public void CollectLogicalChanges(string arrayPath, ISettingsPropertySource source, List<string> logicalChangePaths)
            {
                if (!source.TryGetValueString(arrayPath + k_ArrayInfix + k_ArraySizeSegment, out var rawSize) ||
                    !TryParseNonNegative(rawSize, out var currentSize))
                {
                    foreach (var value in m_Values)
                    {
                        logicalChangePaths.Add(value.modification.currentValue.propertyPath);
                    }
                    return;
                }
                var previousSize = m_PreviousSize ?? currentSize;

                var previousIndices = new Dictionary<string, int>();
                bool hasUnknownPreviousKeys = false;
                for (int i = 0; i < previousSize; ++i)
                {
                    if (TryGetKey(arrayPath, i, true, currentSize, source, out var key))
                        previousIndices[key] = i;
                    else
                        hasUnknownPreviousKeys = true;
                }

                for (int i = 0; i < currentSize; ++i)
                {
                    if (!TryGetKey(arrayPath, i, false, currentSize, source, out var key))
                        continue;

                    // After a removal the diff may not name the removed key, so a key that moved would look new
                    if (!previousIndices.TryGetValue(key, out var previousIndex))
                    {
                        if (hasUnknownPreviousKeys)
                            continue;
                        var elementPath = GetElementPath(arrayPath, i);
                        logicalChangePaths.Add(isMap ? elementPath + "." + k_MapValueSegment : elementPath);
                        continue;
                    }

                    foreach (var value in m_Values)
                    {
                        if (value.index != i)
                            continue;
                        if (previousIndex == i ||
                            !TryGetPreviousValue(arrayPath, previousIndex, value.valueSuffix, currentSize, source, out var previousValue) ||
                            previousValue != value.modification.currentValue.value)
                            logicalChangePaths.Add(value.modification.currentValue.propertyPath);
                    }
                }
            }

            bool TryGetKey(string arrayPath, int index, bool previous, int currentSize, ISettingsPropertySource source, out string key)
            {
                key = null;
                foreach (var field in keyFields)
                {
                    if (!TryGetKeyField(arrayPath, index, field, previous, currentSize, source, out var value))
                    {
                        // m_Tier only exists in tier settings, the first key field is required
                        if (key == null)
                            return false;
                        continue;
                    }
                    key = key == null ? value : key + "," + value;
                }
                return key != null;
            }

            // A previous key field is in the diff if it changed, otherwise it is still in the object
            bool TryGetKeyField(string arrayPath, int index, string field, bool previous, int currentSize, ISettingsPropertySource source, out string value)
            {
                if (previous && m_PreviousKeyFields.TryGetValue((index, field), out value))
                    return value != null;

                value = null;
                return index < currentSize &&
                    source.TryGetValueString(GetElementPath(arrayPath, index) + "." + field, out value);
            }

            bool TryGetPreviousValue(string arrayPath, int previousIndex, string valueSuffix, int currentSize, ISettingsPropertySource source, out string previousValue)
            {
                foreach (var value in m_Values)
                {
                    if (value.index == previousIndex && value.valueSuffix == valueSuffix)
                    {
                        previousValue = value.modification.previousValue?.value;
                        return previousValue != null;
                    }
                }

                // Not in the diff, so the value at that index did not change
                previousValue = null;
                var previousPath = GetElementPath(arrayPath, previousIndex) + valueSuffix;
                return previousIndex < currentSize && source.TryGetValueString(previousPath, out previousValue);
            }
        }

        // The outermost map or per-platform list in the path
        static bool TryFindKeyedCollection(ISettingsPropertySource source, string propertyPath, out string arrayPath, out bool isMap)
        {
            int searchStart = 0;
            while (true)
            {
                int infix = propertyPath.IndexOf(k_ArrayInfix, searchStart, StringComparison.Ordinal);
                if (infix < 0)
                {
                    arrayPath = null;
                    isMap = false;
                    return false;
                }

                arrayPath = propertyPath.Substring(0, infix);
                if (TryFindKeyedCollectionKind(source, arrayPath, out isMap))
                    return true;
                searchStart = infix + k_ArrayInfix.Length;
            }
        }

        static bool TryFindKeyedCollectionKind(ISettingsPropertySource source, string arrayPath, out bool isMap)
        {
            isMap = source.IsMap(arrayPath);
            return isMap || source.TryGetValueString(GetElementPath(arrayPath, 0) + "." + k_BuildTargetField, out _);
        }

        // Map keys are platform names; only m_BuildTarget fields store platforms as numbers
        string ResolveMapKeyPlatform(ISettingsPropertySource source, string propertyPath)
        {
            if (!source.TryGetValueString(propertyPath, out var rawPlatform) ||
                int.TryParse(rawPlatform, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                return null;
            return m_ResolvePlatformName(rawPlatform);
        }

        static bool IsQualityLevelArray(string settingsObject, string arrayPath)
        {
            foreach (var entry in k_QualityLevelArrays)
            {
                if (entry.settingsObject == settingsObject && entry.arrayPath == arrayPath)
                    return true;
            }
            return false;
        }

        static bool TryGetTier(ISettingsPropertySource source, string elementPath, out int tier)
        {
            tier = 0;
            return source.TryGetValueString(elementPath + "." + k_TierField, out var rawTier) &&
                TryParseNonNegative(rawTier, out tier);
        }

        // Types from user code are user content, so only Unity types identify a field
        bool TryGetUnityManagedReferenceClass(ISettingsPropertySource source, string propertyPath, out string className)
        {
            if (source.TryGetManagedReferenceType(propertyPath, out var assemblyName, out className) &&
                assemblyName != null &&
                m_IsUnityAssembly(assemblyName) &&
                IsIdentifier(className))
                return true;

            className = null;
            return false;
        }

        static string GetElementPath(string arrayPath, int index)
        {
            return arrayPath + k_ArrayInfix + k_ArrayDataPrefix + index + "]";
        }

        static bool TryParseArrayIndex(string segment, out int index)
        {
            index = 0;
            if (!segment.StartsWith(k_ArrayDataPrefix, StringComparison.Ordinal) ||
                !segment.EndsWith("]", StringComparison.Ordinal))
                return false;
            var digits = segment.Substring(k_ArrayDataPrefix.Length, segment.Length - k_ArrayDataPrefix.Length - 1);
            return TryParseNonNegative(digits, out index);
        }

        static bool TryParseNonNegative(string text, out int number)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }

        static bool IsIdentifier(string segment)
        {
            if (string.IsNullOrEmpty(segment))
                return false;
            for (int i = 0; i < segment.Length; ++i)
            {
                var character = segment[i];
                bool isLetter = (character >= 'a' && character <= 'z') ||
                    (character >= 'A' && character <= 'Z') ||
                    character == '_';
                bool isDigit = character >= '0' && character <= '9';
                if (!isLetter && !(isDigit && i > 0))
                    return false;
            }
            return true;
        }
    }
}
