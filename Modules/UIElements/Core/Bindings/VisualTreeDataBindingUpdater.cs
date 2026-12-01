// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using Unity.Properties;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Assertions;

namespace UnityEngine.UIElements
{
    enum BindingUpdateStage
    {
        UpdateUI,
        UpdateSource
    }

    class VisualTreeDataBindingsUpdater : BaseVisualTreeUpdater
    {
        static readonly ProfilerMarker s_UpdateProfilerMarker = new ProfilerMarker(ProfilerCategory.UIToolkit, "UIElements.UpdateRuntimeBindings");
        static readonly ProfilerMarker s_ProcessBindingRequestsProfilerMarker = new ProfilerMarker(ProfilerCategory.UIToolkit, "Process Binding Requests");
        static readonly ProfilerMarker s_ProcessDataSourcesProfilerMarker = new ProfilerMarker(ProfilerCategory.UIToolkit, "Process Data Sources");
        static readonly ProfilerMarker s_ShouldUpdateBindingProfilerMarker = new ProfilerMarker(ProfilerCategory.UIToolkit, "Should Update Binding");
        static readonly ProfilerMarker s_UpdateBindingProfilerMarker = new ProfilerMarker(ProfilerCategory.UIToolkit, "Update Binding");

        DataBindingManager bindingManager => panel.dataBindingManager;

        public override ProfilerMarker profilerMarker => s_UpdateProfilerMarker;

        readonly BindingUpdater m_Updater = new();
        readonly List<VisualElement> m_BindingRegistrationRequests = new();
        readonly HashSet<VisualElement> m_DataSourceChangedRequests = new();
        readonly HashSet<VisualElement> m_RemovedElements = new();

        public VisualTreeDataBindingsUpdater()
        {
            panelChanged += OnPanelChanged;
        }

        protected void OnHierarchyChange(VisualElement ve, HierarchyChangeType type, IReadOnlyList<VisualElement> additionalContext = null)
        {
            // Invalidating cached data sources can do up to a full hierarchy traversal, so if nothing is registered, we
            // can safely skip the invalidation step completely.
            if (bindingManager.GetBoundElementsCount() == 0 && bindingManager.GetTrackedDataSourcesCount() == 0)
                return;

            // The order of the bound elements only needs to be recomputed when bound elements move. Elements attached
            // to or detached from the panel already dirty the order when their bindings are registered or unregistered.
            var affectsBindingOrder = false;
            switch (type)
            {
                case HierarchyChangeType.RemovedFromParent:
                    m_DataSourceChangedRequests.Remove(ve);
                    m_RemovedElements.Add(ve);
                    affectsBindingOrder = bindingManager.IsTrackingAnyElementInHierarchy(ve, true);
                    break;
                case HierarchyChangeType.AddedToParent:
                    m_RemovedElements.Remove(ve);
                    m_DataSourceChangedRequests.Add(ve);
                    affectsBindingOrder = bindingManager.IsTrackingAnyElementInHierarchy(ve, true);
                    break;
                case HierarchyChangeType.ChildrenReordered:
                    m_RemovedElements.Remove(ve);
                    m_DataSourceChangedRequests.Add(ve);
                    affectsBindingOrder = bindingManager.IsTrackingAnyElementInHierarchy(ve, false);
                    break;
                case HierarchyChangeType.AttachedToPanel:
                    m_DataSourceChangedRequests.Add(ve);
                    for (var i = 0; i < additionalContext.Count; ++i)
                    {
                        var added = additionalContext[i];
                        m_RemovedElements.Remove(added);

                        // The invalidation stops at descendants that have a data source, but their data source could
                        // change while they were outside of the panel.
                        if (added.dataSource != null)
                            m_DataSourceChangedRequests.Add(added);
                    }
                    affectsBindingOrder = bindingManager.IsTrackingAnyElement(additionalContext);
                    break;
                case HierarchyChangeType.DetachedFromPanel:
                    for (var i = 0; i < additionalContext.Count; ++i)
                    {
                        var removed = additionalContext[i];
                        m_DataSourceChangedRequests.Remove(ve);
                        m_RemovedElements.Add(removed);
                    }
                    affectsBindingOrder = bindingManager.IsTrackingAnyElement(additionalContext);
                    break;
            }

            if (affectsBindingOrder)
                bindingManager.DirtyBindingOrder();
        }

        internal override VersionChangeType versionChangeInterest => VersionChangeType.BindingRegistration | VersionChangeType.DataSource;

        public override void OnVersionChanged(VisualElement ve, VersionChangeType versionChangeType)
        {
            if ((versionChangeType & VersionChangeType.BindingRegistration) == VersionChangeType.BindingRegistration)
                m_BindingRegistrationRequests.Add(ve);

            if ((versionChangeType & VersionChangeType.DataSource) == VersionChangeType.DataSource)
                m_DataSourceChangedRequests.Add(ve);
        }

        void CacheAndLogBindingResult(bool appliedOnUiCache, in DataBindingManager.BindingData bindingData, in BindingResult result)
        {
            var logLevel = bindingManager.logLevel;

            if (logLevel == BindingLogLevel.None)
            {
                // Log nothing.
            }
            else if (logLevel == BindingLogLevel.Once)
            {
                BindingResult previousResult;
                if (appliedOnUiCache)
                    bindingManager.TryGetLastUIBindingResult(bindingData, out previousResult);
                else
                    bindingManager.TryGetLastSourceBindingResult(bindingData, out previousResult);

                if (previousResult.status != result.status || previousResult.message != result.message)
                {
                    LogResult(result);
                }
            }
            else
            {
                LogResult(result);
            }

            if (appliedOnUiCache)
                bindingManager.CacheUIBindingResult(bindingData, result);
            else
                bindingManager.CacheSourceBindingResult(bindingData, result);
        }

        void LogResult(in BindingResult result)
        {
            if (string.IsNullOrWhiteSpace(result.message))
                return;

            var panelName = (panel as Panel)?.name ?? panel.visualTree.name;
            Debug.LogWarning($"{result.message} ({panelName})");
        }

        // Identifies a single binding update across all panels, so per update state can be stored on the bindings and
        // on the sources instead of in sets that must be cleared after every update.
        [NoAutoStaticsCleanup]
        static int s_UpdateStamp;

        private readonly List<VisualElement> m_BoundsElement = new();
        private readonly List<DataBindingManager.BindingDataCollection> m_BoundCollections = new();
        private readonly List<DataBindingManager.SourceInfo> m_VersionedSources = new();
        private readonly List<DataBindingManager.SourceInfo> m_ChangedSources = new();
        private BaseVisualElementPanel m_AttachedPanel;

        public override void Update()
        {
            var stamp = ++s_UpdateStamp;
            var manager = bindingManager;

            ProcessAllBindingRequests();
            ProcessDataSourceChangedRequests();

            ProcessPropertyChangedEvents(stamp);

            m_BoundsElement.AddRange(manager.GetBoundElements());
            m_BoundCollections.AddRange(manager.GetOrderedBindingCollections());
            for (var elementIndex = 0; elementIndex < m_BoundsElement.Count; ++elementIndex)
            {
                var element = m_BoundsElement[elementIndex];
                var bindings = manager.GetBindingData(element, m_BoundCollections[elementIndex]);

                // Determined once before the element's bindings run, so a binding that shows or hides its own element
                // doesn't affect the other bindings of the element until the next update. Only determined when a
                // binding of the element needs an update, so the frames without changes don't read the styles.
                bool? isVisible = null;
                var contextChanged = false;

                for (var i = 0; i < bindings.Count; ++i)
                {
                    // An earlier binding in this pass may have changed an ancestor's dataSource
                    ProcessDataSourceChangedRequests();

                    var bindingData = bindings[i];
                    PropertyPath resolvedDataSourcePath;
                    object source;
                    using (s_ShouldUpdateBindingProfilerMarker.Auto())
                    {
                        ref readonly var resolvedContext = ref manager.GetResolvedDataSourceContextRef(element, bindingData);
                        source = resolvedContext.dataSource;
                        resolvedDataSourcePath = resolvedContext.dataSourcePath;

                        if (bindingData.contextChanged)
                        {
                            bindingData.contextChanged = false;
                            contextChanged = true;
                        }

                        var sourceInfo = manager.GetSourceInfo(source, bindingData);
                        var (changed, version) = GetDataSourceVersion(source, sourceInfo);

                        // Getting the version can trigger an update, for example by refreshing the SerializedObject
                        // in that case the element with the binding might disappear (a managed reference changed type for example)
                        var binding = bindingData.binding;
                        if (binding == null) continue;

                        // We want to track the earliest version of the source, in case one of the bindings changes it
                        if (null != sourceInfo && sourceInfo.versionStamp != stamp)
                        {
                            sourceInfo.versionStamp = stamp;
                            sourceInfo.versionAtUpdateStart = version;
                            m_VersionedSources.Add(sourceInfo);
                        }

                        // Cleared even when no binding of the source is processed, so the changes don't accumulate
                        if (null != sourceInfo && changed && sourceInfo.changesStamp != stamp)
                        {
                            sourceInfo.changesStamp = stamp;
                            m_ChangedSources.Add(sourceInfo);
                        }

                        if (binding.isDirty)
                            binding.dirtyUpdateStamp = stamp;

                        var dirty = binding.dirtyUpdateStamp == stamp || bindingData.updateSkipped;
                        if (!m_Updater.ShouldProcessBindingAtStage(binding, BindingUpdateStage.UpdateUI, changed, dirty))
                            continue;

                        if (binding.updateTrigger == BindingUpdateTrigger.OnSourceChanged && !dirty && IsChangeTracked(source, sourceInfo, resolvedDataSourcePath))
                        {
                            var changedPaths = sourceInfo?.detectedChangesNoAlloc;
                            var hasChangedPaths = null != changedPaths && changedPaths.Count > 0;
                            if (sourceInfo is not { hasCollectionChanges: true })
                            {
                                if (!hasChangedPaths)
                                    continue;

                                // Special case when binding against the data source itself.
                                if (!resolvedDataSourcePath.IsEmpty && !ContainsPrefixOf(changedPaths, resolvedDataSourcePath))
                                    continue;
                            }
                            else if (!resolvedDataSourcePath.IsEmpty &&
                                     !IsAffectedByIndexChange(resolvedDataSourcePath, sourceInfo.firstChangedIndex) &&
                                     !IsInReplacedRange(resolvedDataSourcePath, sourceInfo) &&
                                     !(hasChangedPaths && ContainsPrefixOf(changedPaths, resolvedDataSourcePath)) &&
                                     !IsChangedItem(source, resolvedDataSourcePath, sourceInfo.changedItemsNoAlloc))
                                continue;
                        }

                        isVisible ??= !AnySkipsWhenNonVisible(bindings) || IsVisible(element, bindings, i + 1, contextChanged);
                        if ((binding.skipUpdateWhen & BindingUpdateSkipConditions.NonVisible) != 0 && isVisible == false)
                        {
                            // The update is deferred until the element can be seen
                            bindingData.updateSkipped = true;
                            continue;
                        }
                    }

                    var wasDirty = bindingData.binding.isDirty;
                    bindingData.binding.ClearDirty();
                    var wasSkipped = bindingData.updateSkipped;
                    bindingData.updateSkipped = false;

                    var context = new BindingContext
                    (
                        element,
                        bindingData.target.bindingId,
                        resolvedDataSourcePath,
                        source
                    );

                    BindingResult result = default;
                    var bindingVersion = bindingData.version;
                    using (s_UpdateBindingProfilerMarker.Auto())
                    {
                        result = m_Updater.UpdateUI(in context, bindingData);
                    }

                    CacheAndLogBindingResult(true, bindingData, result);

                    // Ensure that the binding update didn't remove itself in a synced fashion (i.e. removing itself from the panel)
                    if (bindingData.version == bindingVersion)
                    {
                        switch (result.status)
                        {
                            case BindingStatus.Success:
                                bindingData.binding.uiUpdateStamp = stamp;
                                break;
                            case BindingStatus.Pending:
                                if (wasDirty)
                                    bindingData.binding.MarkDirty();
                                bindingData.updateSkipped = wasSkipped;
                                break;
                        }
                    }
                }
            }

            foreach (var sourceInfo in m_VersionedSources)
            {
                sourceInfo.lastVersion = sourceInfo.versionAtUpdateStart;
            }

            foreach (var sourceInfo in m_ChangedSources)
            {
                sourceInfo.ClearChanges();
            }

            // The changes that the controls write back to their data sources are kept for the next update, so that the
            // other bindings of these data sources see them.
            ProcessPropertyChangedEvents(stamp);

            m_BoundsElement.Clear();
            m_BoundCollections.Clear();
            m_VersionedSources.Clear();
            m_ChangedSources.Clear();

            manager.ClearSourceCache();
        }

        private static (bool changed, long version) GetDataSourceVersion(object source, DataBindingManager.SourceInfo sourceInfo)
        {
            if (null != sourceInfo)
            {
                var version = sourceInfo.lastVersion;

                // If the data source is not versioned, we touch the version every update to keep it "fresh"
                if (source is not IDataSourceViewHashProvider versioned)
                    return (true, version + 1);

                var currentVersion = versioned.GetViewHashCode();

                // Version didn't change, no need to update the UI
                return currentVersion == version ? (false, version) : (true, currentVersion);
            }
            else if (source is IDataSourceViewHashProvider versioned)
            {
                return (true, versioned.GetViewHashCode());
            }

            return (null != source, 0L);
        }

        // The layout updates the displayed flag after the bindings, so a change of display is seen with a one-frame delay.
        // An element that gets new data, for example a newly attached element or a pooled ListView row shown for
        // another item, checks the display styles of its ancestors instead, so it shows the new data in the same frame.
        static bool IsVisible(VisualElement element, List<DataBindingManager.BindingData> bindings, int firstUnprocessed, bool contextChanged)
        {
            if (!element.areAncestorsAndSelfDisplayed)
            {
                // The bindings processed earlier in this update already resolved their context, so their change is in contextChanged
                if (!contextChanged && !HasOutdatedContext(bindings, firstUnprocessed))
                    return false;

                for (var ve = element; ve != null && !ve.areAncestorsAndSelfDisplayed; ve = ve.hierarchy.parent)
                {
                    if (ve.computedStyle.display == DisplayStyle.None)
                        return false;
                }
            }

            return element.computedStyle.visibility != Visibility.Hidden;
        }

        static bool AnySkipsWhenNonVisible(List<DataBindingManager.BindingData> bindings)
        {
            for (var i = 0; i < bindings.Count; ++i)
            {
                var binding = bindings[i].binding;
                if (binding != null && (binding.skipUpdateWhen & BindingUpdateSkipConditions.NonVisible) != 0)
                    return true;
            }

            return false;
        }

        static bool HasOutdatedContext(List<DataBindingManager.BindingData> bindings, int start)
        {
            for (var i = start; i < bindings.Count; ++i)
            {
                if (bindings[i].IsContextOutdated())
                    return true;
            }

            return false;
        }

        // A collection that only reports collection changes says nothing about the content of its items or about its other
        // properties, so only the collection itself (the empty path) and the paths that stop at an item, such as "[3]",
        // can wait for a notification.
        private static bool IsChangeTracked(object source, DataBindingManager.SourceInfo sourceInfo, in PropertyPath path)
        {
            if (null != sourceInfo)
            {
                if (sourceInfo.notifiesPropertyChanges)
                    return true;
                if (!sourceInfo.notifiesCollectionChanges)
                    return false;
            }
            else if (source is INotifyBindablePropertyChanged)
                return true;
            else if (source is not INotifyBindableCollectionChanged)
                return false;

            return path.IsEmpty || (path.Length == 1 && path[0].Kind == PropertyPathPartKind.Index);
        }

        // The collection reports changed items without their index, so the item at the index of the path is looked up.
        private static bool IsChangedItem(object source, in PropertyPath path, HashSet<object> changedItems)
        {
            if (null == changedItems || changedItems.Count == 0)
                return false;

            var firstPart = path[0];
            if (firstPart.Kind != PropertyPathPartKind.Index || source is not IList list)
                return false;

            var index = firstPart.Index;
            return index >= 0 && index < list.Count && changedItems.Contains(list[index]);
        }

        // Paths that do not start with an index can depend on the number of items.
        private static bool IsAffectedByIndexChange(in PropertyPath path, int firstChangedIndex)
        {
            if (firstChangedIndex == int.MaxValue)
                return false;

            var firstPart = path[0];
            return firstPart.Kind != PropertyPathPartKind.Index || firstPart.Index >= firstChangedIndex;
        }

        private static bool IsInReplacedRange(in PropertyPath path, DataBindingManager.SourceInfo sourceInfo)
        {
            var firstPart = path[0];
            return firstPart.Kind == PropertyPathPartKind.Index && sourceInfo.IsInReplacedRange(firstPart.Index);
        }

        internal static bool ContainsPrefixOf(HashSet<PropertyPath> changedPaths, in PropertyPath path)
        {
            // Looking up every prefix of the path is cheaper than comparing the path against many changes.
            // Only for paths whose strict prefixes fit in the inline parts, since longer prefixes allocate.
            if (path.Length <= PropertyPath.k_InlineCount + 1 && changedPaths.Count > path.Length + 1)
            {
                for (var length = 0; length <= path.Length; ++length)
                {
                    if (changedPaths.Contains(PropertyPath.SubPath(path, 0, length)))
                        return true;
                }

                return false;
            }

            foreach (var changedPath in changedPaths)
            {
                if (IsPrefix(changedPath, path))
                    return true;
            }

            return false;
        }

        private static bool IsPrefix(in PropertyPath prefix, in PropertyPath path)
        {
            if (path.Length < prefix.Length)
                return false;

            for (var i = 0; i < prefix.Length; ++i)
            {
                if (!prefix[i].Equals(path[i]))
                    return false;
            }

            return true;
        }

        void ProcessDataSourceChangedRequests()
        {
            if (m_DataSourceChangedRequests.Count == 0 && m_RemovedElements.Count == 0)
                return;

            using var marker = s_ProcessDataSourcesProfilerMarker.Auto();

            // skip elements that don't belong here. This can happen when a binding request happen while
            // an element is inside a panel, but then removed before this updater can run.
            m_DataSourceChangedRequests.RemoveWhere(e => null == e.panel);

            bindingManager.InvalidateCachedDataSource(m_DataSourceChangedRequests, m_RemovedElements);
            m_DataSourceChangedRequests.Clear();
            m_RemovedElements.Clear();
        }

        private void OnPanelChanged(BaseVisualElementPanel p)
        {
            if (m_AttachedPanel == p)
                return;

            if (null != m_AttachedPanel)
                m_AttachedPanel.hierarchyChanged -= OnHierarchyChange;

            m_AttachedPanel = p;

            if (null != m_AttachedPanel)
                m_AttachedPanel.hierarchyChanged += OnHierarchyChange;
        }

        protected override void Dispose(bool disposing)
        {
            ProcessAllBindingRequests();
            ProcessDataSourceChangedRequests();
            base.Dispose(disposing);
            bindingManager.Dispose();
        }

        void ProcessAllBindingRequests()
        {
            using var marker = s_ProcessBindingRequestsProfilerMarker.Auto();

            for (var i = 0; i < m_BindingRegistrationRequests.Count; ++i)
            {
                var element = m_BindingRegistrationRequests[i];
                // skip elements that don't belong here. This can happen when a binding request happen while
                // an element is inside a panel, but then removed before this updater can run.
                if (element.panel != panel)
                    continue;

                ProcessBindingRequests(element);
            }

            m_BindingRegistrationRequests.Clear();
        }

        void ProcessBindingRequests(VisualElement element)
        {
            bindingManager.ProcessBindingRequests(element);
        }

        void ProcessPropertyChangedEvents(int updateStamp)
        {
            var data = bindingManager.GetChangedDetectedFromUI();

            for (var index = 0; index < data.Count; index++)
            {
                var change = data[index];
                if (!change.IsValid)
                    continue;

                var bindingData = change.bindingData;
                var binding = bindingData.binding;

                var element = bindingData.target.element;

                if (!m_Updater.ShouldProcessBindingAtStage(binding, BindingUpdateStage.UpdateSource, true, false))
                    continue;

                // Skip bindings that already updated the UI during this update.
                if (binding.uiUpdateStamp == updateStamp)
                    continue;

                ProcessDataSourceChangedRequests();
                var resolvedContext = bindingManager.GetResolvedDataSourceContext(bindingData.target.element, bindingData);
                var source = resolvedContext.dataSource;
                var resolvedSourcePath = resolvedContext.dataSourcePath;

                var toDataSourceContext = new BindingContext
                (
                    element,
                    bindingData.target.bindingId,
                    resolvedSourcePath,
                    source
                );
                var result = m_Updater.UpdateSource(in toDataSourceContext, binding);
                CacheAndLogBindingResult(false, bindingData, result);

                if (result.status == BindingStatus.Success)
                {
                    // Binding was unregistered during the update.
                    if (!change.IsValid)
                        continue;

                    var wasDirty = bindingData.binding.isDirty;
                    bindingData.binding.ClearDirty();

                    // Check if we should update the UI back. We are forcing the dirty flag here to make sure that the
                    // UI will be updated if the binding mode is compatible. This is done because the source might have
                    // changed the value that was set internally.
                    if (!m_Updater.ShouldProcessBindingAtStage(binding, BindingUpdateStage.UpdateUI, true, true))
                        continue;

                    var context = new BindingContext
                    (
                        element,
                        bindingData.target.bindingId,
                        resolvedSourcePath,
                        source
                    );

                    using (bindingManager.IgnoreChangesScope(element, context.bindingId, binding))
                    {
                        result = m_Updater.UpdateUI(in context, bindingData);
                        CacheAndLogBindingResult(true, bindingData, result);
                    }

                    if (result.status == BindingStatus.Pending)
                    {
                        if (wasDirty)
                            bindingData.binding.MarkDirty();
                        else
                            bindingData.binding.ClearDirty();
                    }
                }
            }

            data.Clear();
        }

        internal void PollElementsWithBindings(Action<VisualElement, IBinding> callback)
        {
            if (bindingManager.GetBoundElementsCount() > 0)
            {
                foreach (var element in bindingManager.GetUnorderedBoundElements())
                {
                    if (element.elementPanel == panel)
                    {
                        callback(element, null);
                    }
                }
            }
        }
    }
}
