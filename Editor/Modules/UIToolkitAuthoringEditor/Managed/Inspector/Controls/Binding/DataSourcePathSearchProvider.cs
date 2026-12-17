// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Properties;
using UnityEditor;
using UnityEditor.Search;
using UnityEngine.Pool;
using UnityEngine.UIElements;

namespace Unity.UIToolkit.Editor;

class DataSourcePathSearchProvider : SearchProvider
{
    internal const string ProviderId = "ui-data-source-path";
    internal const string CompatibleToken = "compatible";

    const int k_MaxDepth = 64;
    const int k_MaxVisitsPerPass = 250000;

    readonly object m_Source;
    readonly Type m_Type;
    readonly DataBinding m_Binding;
    readonly Type m_UICompatibleType;
    readonly bool m_ConvertsToUi;
    readonly List<Type> m_ToUICompatibleTypes = new();
    readonly Dictionary<Type, List<Type>> m_ToSourceCompatibleTypesMap = new();

    internal DataSourcePathSearchProvider(VisualElement element, DataBinding binding, object source, Type type)
        : base(ProviderId, L10n.Tr("Data Source Path", null))
    {
        if (source is AnyObjectField.NonUnityObjectValue nonUnityObject)
            source = nonUnityObject.data;

        m_Source = source;
        m_Type = type;
        m_Binding = binding;
        fetchItems = FetchItems;
        fetchPropositions = FetchPropositions;
        fetchDescription = FetchDescription;
        showDetails = false;

        if (binding == null)
            return;

        var property = element != null ? PropertyContainer.GetProperty(element, new PropertyPath(binding.property)) : null;
        m_UICompatibleType = property?.DeclaredValueType();
        m_ConvertsToUi = binding.bindingMode is BindingMode.TwoWay or BindingMode.ToTarget or BindingMode.ToTargetOnce;
        if (m_ConvertsToUi)
            DataBindingUtility.GetAllConversionsFromSourceToUI(binding, m_UICompatibleType, m_ToUICompatibleTypes);
    }

    internal bool HasBinding => m_Binding != null;

    static IEnumerable<SearchProposition> FetchPropositions(SearchContext context, SearchPropositionOptions options)
    {
        var category = L10n.Tr("Filter", null);
        yield return new SearchProposition(category, L10n.Tr("Compatible", null), $"{CompatibleToken}:true",
            L10n.Tr("Only paths whose type converts to and from the bound property.", null));
        yield return new SearchProposition(category, L10n.Tr("All", null), $"{CompatibleToken}:false",
            L10n.Tr("Every path, including incompatible ones.", null));
    }

    static string FetchDescription(SearchItem item, SearchContext context)
    {
        if ((item.options & SearchItemOptions.Compacted) != 0)
            return item.label;
        return item.data is PropertyPathInfo info ? info.type?.Name : null;
    }

    IEnumerator FetchItems(SearchContext context, List<SearchItem> items, SearchProvider provider)
    {
        ParseQuery(context.searchQuery, out var text, out var compatibleOnly);
        compatibleOnly &= m_Binding != null;

        if (m_Source == null && m_Type == null)
            yield break;

        using var pooled = ListPool<PropertyPathInfo>.Get(out var level);
        var previousVisits = -1;
        for (var depth = 1; depth <= k_MaxDepth; depth++)
        {
            var shallower = depth - 1;
            level.Clear();
            var cut = DataBindingUtility.GetFilteredPropertyPaths(m_Source, m_Type, depth, int.MaxValue, k_MaxVisitsPerPass,
                info => info.propertyPath.Length > shallower && Accepts(info, text, compatibleOnly), level, out var visits);

            foreach (var info in level)
            {
                var path = info.propertyPath.ToString();
                var display = path.Replace("[0]", "[index]");
                yield return provider.CreateItem(context, path, display, null, null, info);
            }

            if (cut || visits == previousVisits)
                yield break;

            previousVisits = visits;
            yield return null;
        }
    }

    internal bool TryFindClosest(string text, int maxVisits, out string path, out Type type)
    {
        path = null;
        type = null;
        if (string.IsNullOrEmpty(text) || (m_Source == null && m_Type == null))
            return false;

        var compatibleOnly = m_Binding != null;
        using var pooled = ListPool<PropertyPathInfo>.Get(out var found);
        var previousVisits = -1;
        for (var depth = 1; depth <= k_MaxDepth; depth++)
        {
            var shallower = depth - 1;
            found.Clear();
            var cut = DataBindingUtility.GetFilteredPropertyPaths(m_Source, m_Type, depth, 1, maxVisits,
                info => info.propertyPath.Length > shallower && Accepts(info, text, compatibleOnly), found, out var visits);

            if (found.Count > 0)
            {
                path = found[0].propertyPath.ToString();
                type = found[0].type;
                return true;
            }

            if (cut || visits == previousVisits)
                return false;

            previousVisits = visits;
        }

        return false;
    }

    static void ParseQuery(string query, out string text, out bool compatibleOnly)
    {
        text = string.Empty;
        compatibleOnly = false;
        if (string.IsNullOrEmpty(query))
            return;

        const string prefix = CompatibleToken + ":";
        foreach (var token in query.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                compatibleOnly = token.Substring(prefix.Length).Equals("true", StringComparison.OrdinalIgnoreCase);
            else
                text += token;
        }
    }

    bool Accepts(PropertyPathInfo info, string text, bool compatibleOnly)
    {
        if (compatibleOnly && !IsCompatible(info))
            return false;
        return text.Length == 0 || Matches(text, info.propertyPath.ToString());
    }

    internal static bool Matches(string filter, string path)
    {
        path = DataBindingUtility.ReplaceAllIndicesInPath(path, null);
        filter = DataBindingUtility.ReplaceAllIndicesInPath(filter, null);
        return !string.IsNullOrEmpty(path) && FuzzySearch.FuzzyMatch(filter, path);
    }

    bool IsCompatible(PropertyPathInfo prop)
    {
        var compatibleType = m_UICompatibleType;
        bool canConvertToUi = m_ConvertsToUi && compatibleType != null &&
                              (compatibleType == typeof(string) ||
                               CanConvert(prop.type, compatibleType, m_ToUICompatibleTypes));
        bool canConvertToSrc = false;

        if (m_Binding.bindingMode is BindingMode.TwoWay or BindingMode.ToSource)
        {
            if (!m_ToSourceCompatibleTypesMap.TryGetValue(prop.type, out var toSrcCompatibleTypes))
            {
                toSrcCompatibleTypes = new List<Type>();
                DataBindingUtility.GetAllConversionsFromUIToSource(m_Binding, prop.type, toSrcCompatibleTypes);
                m_ToSourceCompatibleTypesMap[prop.type] = toSrcCompatibleTypes;
            }

            canConvertToSrc = prop.type == typeof(string) ||
                              CanConvert(compatibleType, prop.type, toSrcCompatibleTypes);
        }

        if (m_Binding.bindingMode == BindingMode.TwoWay)
            return canConvertToUi && canConvertToSrc;
        if (m_Binding.bindingMode == BindingMode.ToSource)
            return canConvertToSrc;
        if (m_Binding.bindingMode is BindingMode.ToTarget or BindingMode.ToTargetOnce)
            return canConvertToUi;
        return false;
    }

    static bool CanConvert(Type sourceType, Type destinationType, List<Type> convertibleTypes)
    {
        return destinationType.IsAssignableFrom(sourceType) || convertibleTypes.Contains(sourceType);
    }
}
