// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Profiling;
using UnityEngine.Bindings;
using UnityEngine.UIElements.StyleSheets;

namespace UnityEngine.UIElements
{
    [VisibleToOtherModules("UnityEngine.UIElementsControlsModule")]
    internal static partial class StyleCache
    {
        // hash of a set of rules to a specified style data
        // the same set of rules will give the same specified styles, caching the hash of the matching rules before
        // resolving styles allows to skip the resolve part when an existing style data already exists
        // ClearStyleCache (registered on UnloadingUtility below) owns cleanup: it releases the
        // ComputedStyle native refcounts before clearing, which a generated Clear() would leak.
        [NoAutoStaticsCleanup] // cleaned by ClearStyleCache on unloading
        private static Dictionary<Int64, ComputedStyle> s_ComputedStyleCache = new Dictionary<Int64, ComputedStyle>();
        [NoAutoStaticsCleanup] // cleaned by ClearStyleCache on unloading
        private static Dictionary<Int64, StyleVariableContext> s_StyleVariableContextCache = new Dictionary<Int64, StyleVariableContext>();
        [NoAutoStaticsCleanup] // cleaned by ClearStyleCache on unloading
        private static Dictionary<Int64, DerivedVariableContext> s_DerivedVariableContextCache = new Dictionary<Int64, DerivedVariableContext>();

        // Cached values for TransitionData converted into a ComputedTransitionProperty array for easier access
        [NoAutoStaticsCleanup] // cleaned by ClearStyleCache on unloading
        private static Dictionary<int, ComputedTransitionProperty[]> s_ComputedTransitionsCache = new Dictionary<int, ComputedTransitionProperty[]>();

        [NoAutoStaticsCleanup] // cleaned by ClearStyleCache on unloading
        private static HashSet<Int64> s_ValidatedThisPass = new HashSet<Int64>();

        [NoAutoStaticsCleanup] // reset by every validation pass
        private static bool s_TrustValidatedEntries;

        static StyleCache()
        {
            UnloadingUtility.InitializeOnEveryCodeLoad(UnloadingSubscriber.StyleCache, Reinitialize);
        }

        static void Reinitialize()
        {
            UnloadingUtility.SubscribeToUnloading(UnloadingSubscriber.StyleCache, ClearStyleCache);
        }

        public static bool TryGetValue(Int64 hash, out ComputedStyle data)
        {
            return s_ComputedStyleCache.TryGetValue(hash, out data);
        }

        public static bool TryGetValidatedValue(Int64 hash, out ComputedStyle data)
        {
            if (!s_ComputedStyleCache.TryGetValue(hash, out data))
                return false;

            if (s_TrustValidatedEntries && s_ValidatedThisPass.Contains(hash))
                return true;

            if (ComputedStyleUtility.HasStaleAssetReference(ref data))
            {
                data = default;
                return false;
            }

            s_ValidatedThisPass.Add(hash);
            return true;
        }

        public static void BeginValidationPass(bool trustValidatedEntries)
        {
            s_ValidatedThisPass.Clear();
            s_TrustValidatedEntries = trustValidatedEntries;
        }

        public static void EndValidationPass()
        {
            s_ValidatedThisPass.Clear();
            s_TrustValidatedEntries = false;
        }

        public static void SetValue(Int64 hash, ref ComputedStyle data)
        {
            // No need to acquire ComputedStyle here because it's freshly created and already has the correct ref count.
            // Release the entry being replaced so the cache's own ref doesn't leak when an existing hash is re-resolved.
            if (s_ComputedStyleCache.TryGetValue(hash, out var existing))
                existing.Release();
            s_ComputedStyleCache[hash] = data;
            s_ValidatedThisPass.Add(hash);
        }

        public static bool TryGetVariableContext(Int64 hash, out StyleVariableContext data)
        {
            return s_StyleVariableContextCache.TryGetValue(hash, out data);
        }

        public static void SetVariableContext(Int64 hash, StyleVariableContext data)
        {
            s_StyleVariableContextCache[hash] = data;
        }

        public static bool TryGetDerivedVariableContext(Int64 key, out DerivedVariableContext data)
        {
            return s_DerivedVariableContextCache.TryGetValue(key, out data);
        }

        public static void SetDerivedVariableContext(Int64 key, DerivedVariableContext data)
        {
            s_DerivedVariableContextCache[key] = data;
        }

        public static bool TryGetValue(int hash, out ComputedTransitionProperty[] data)
        {
            return s_ComputedTransitionsCache.TryGetValue(hash, out data);
        }

        public static void SetValue(int hash, ComputedTransitionProperty[] data)
        {
            s_ComputedTransitionsCache[hash] = data;
        }

        public static void ClearStyleCache()
        {
            foreach (var kvp in s_ComputedStyleCache)
                kvp.Value.Release();

            s_ComputedStyleCache.Clear();
            s_ValidatedThisPass.Clear();
            s_StyleVariableContextCache.Clear();
            s_DerivedVariableContextCache.Clear();
            s_ComputedTransitionsCache.Clear();
        }
    }

    internal class VisualTreeStyleUpdater : VisualTreeStyleUpdater<VisualTreeStyleUpdaterTraversal, NoOpStyleProfiler>
    {
    }

    internal class VisualTreeStyleUpdater<TTraversal, TProfiler> : BaseVisualTreeUpdater
        where TTraversal : VisualTreeStyleUpdaterTraversal<TProfiler>, new()
        where TProfiler : struct, IStyleProfiler
    {
        private HashSet<VisualElement> m_TransitionPropertyUpdateList = new HashSet<VisualElement>();
        private uint m_Version = 0;
        private uint m_LastVersion = 0;
        private bool m_InUpdate;

        private TTraversal m_StyleContextHierarchyTraversal = new ();

        public TTraversal traversal
        {
            get => m_StyleContextHierarchyTraversal;
            set
            {
                m_StyleContextHierarchyTraversal = value;
                panel?.visualTree.IncrementVersion(VersionChangeType.Styles | VersionChangeType.StyleSheet | VersionChangeType.Layout | VersionChangeType.Transform);
            }
        }

        private static readonly string s_Description = "UIElements.UpdateStyle";
        private static readonly ProfilerMarker s_ProfilerMarker = new ProfilerMarker(ProfilerCategory.UIToolkit, s_Description);
        public override ProfilerMarker profilerMarker => s_ProfilerMarker;

        public void DirtyStyleSheets()
        {
            visualTree.IncrementVersion(VersionChangeType.StyleSheet); // dirty all styles
        }


        internal override VersionChangeType versionChangeInterest => VersionChangeType.StyleSheet | VersionChangeType.TransitionProperty;

        public override void OnVersionChanged(VisualElement ve, VersionChangeType versionChangeType)
        {
            if ((versionChangeType & (VersionChangeType.StyleSheet | VersionChangeType.TransitionProperty)) == 0)
                return;

            ++m_Version;

            if ((versionChangeType & VersionChangeType.StyleSheet) != 0)
            {
                m_StyleContextHierarchyTraversal.AddChangedElement(ve);
            }

            if ((versionChangeType & VersionChangeType.TransitionProperty) != 0)
            {
                m_TransitionPropertyUpdateList.Add(ve);
            }
        }

        public override void Update()
        {
            // ApplyStyles dispatches CustomStyleResolvedEvent, and a handler can reach ValidateLayout; Repaint
            // and UpdateWithoutRepaint run this phase outside ValidateLayout's own re-entrancy guard.
            if (m_Version == m_LastVersion || m_InUpdate)
                return;

            m_InUpdate = true;
            try
            {
                m_LastVersion = m_Version;
                ApplyStyles();

                var animSystem = panel?.GetUpdater(VisualTreeUpdatePhase.Animation) as VisualElementAnimationSystem;
                if (animSystem != null)
                {
                    // Before the re-apply below, so a clip removed by this pass drops its binder
                    // instead of having its last sampled value painted over the new style.
                    animSystem.FlushDirtyElementClips();

                    // Style resolution replaces computed styles wholesale via SetComputedStyle, which
                    // overwrites values that UIAnimationBinder applied via ApplyPropertyAnimation.
                    // CSS transitions are handled by ForceUpdateTransitions inside TraverseRecursive,
                    // but animation binders have no equivalent. Re-apply the last sampled binder values
                    // so they survive style re-resolution.
                    if (animSystem.hasActiveAnimationBinders)
                        animSystem.ReapplyAnimationBinderValues();
                }

                m_StyleContextHierarchyTraversal.Clear();

                foreach (var ve in m_TransitionPropertyUpdateList)
                {
                    // Allow for transitions to be cancelled if matching transition property was removed.
                    if (ve.hasRunningOrCompletedAnimations)
                    {
                        ComputedTransitionUtils.UpdateComputedTransitions(ref ve.computedStyle, out var computedTransitions);
                        m_StyleContextHierarchyTraversal.CancelAnimationsWithNoTransitionProperty(computedTransitions, ve, ref ve.computedStyle);
                    }
                }
                m_TransitionPropertyUpdateList.Clear();
            }
            finally
            {
                m_InUpdate = false;
            }
        }

        protected bool disposed { get; private set; }
        protected override void Dispose(bool disposing)
        {
            if (disposed)
                return;

            if (disposing)
                m_StyleContextHierarchyTraversal.Clear();

            disposed = true;
        }

        protected void ApplyStyles()
        {
            Debug.Assert(visualTree.panel != null);
            m_StyleContextHierarchyTraversal.PrepareTraversal(panel, panel.scaledPixelsPerPoint);
            m_StyleContextHierarchyTraversal.Traverse(visualTree);
        }
    }

    class StyleMatchingContext
    {
        private List<StyleSheet> m_StyleSheetStack;
        private List<SelectorAccelerationCacheEntry> m_CacheEntryStack;
        private int m_DuplicateCount;

        public int styleSheetCount => m_StyleSheetStack.Count;

        // Number of stack entries whose sheet also appears at a lower index.
        internal int duplicateCount => m_DuplicateCount;

        public StyleVariableContext variableContext;
        public VisualElement currentElement;
        // When true, MatchRightToLeft writes triggerPseudoMask/dependencyPseudoMask back onto
        // the visited elements. The cold-path callers (inspector, debugger) pass false to leave
        // element state untouched.
        public readonly bool applyPseudoMasks;
        public AncestorFilter ancestorFilter = new AncestorFilter();

        // Grow-only scratch for the native matcher's matched-descriptor indices. A descriptor
        // can match at most once per element x sheet call, so a sheet's descriptor count bounds
        // the output. Matching is single-threaded per context, so the buffer is reused per call.
        int[] m_MatchedIndicesScratch;

        internal int[] GetMatchedIndicesScratch(int minLength)
        {
            if (m_MatchedIndicesScratch == null || m_MatchedIndicesScratch.Length < minLength)
                m_MatchedIndicesScratch = new int[Mathf.NextPowerOfTwo(minLength)];
            return m_MatchedIndicesScratch;
        }

        public StyleMatchingContext(bool applyPseudoMasks)
        {
            m_StyleSheetStack = new List<StyleSheet>();
            m_CacheEntryStack = new List<SelectorAccelerationCacheEntry>();
            variableContext = StyleVariableContext.none;
            currentElement = null;
            this.applyPseudoMasks = applyPseudoMasks;
        }

        public void AddStyleSheet(StyleSheet sheet)
        {
            if (sheet == null)
                return;

            // First point at which the sheet is actually used for styling: validate its serialization
            // layout here rather than on load (guarded to run once per sheet).
            sheet.EnsureSerializationLayoutChecked();

            if (ContainsSheet(sheet, 0, m_StyleSheetStack.Count))
                m_DuplicateCount++;

            m_StyleSheetStack.Add(sheet);
            m_CacheEntryStack.Add(SelectorAccelerationCache.shared.GetOrCreate(sheet));
        }

        public void RemoveStyleSheetRange(int index, int count)
        {
            var end = index + count;
            Debug.Assert(end == m_StyleSheetStack.Count);

            if (m_DuplicateCount > 0)
            {
                if (index == 0)
                    m_DuplicateCount = 0;
                else
                {
                    for (var i = index; i < end; i++)
                    {
                        if (ContainsSheet(m_StyleSheetStack[i], 0, i))
                            m_DuplicateCount--;
                    }
                }
            }

            m_StyleSheetStack.RemoveRange(index, count);
            m_CacheEntryStack.RemoveRange(index, count);
        }

        bool ContainsSheet(StyleSheet sheet, int start, int end)
        {
            for (var i = start; i < end; i++)
            {
                if (ReferenceEquals(m_StyleSheetStack[i], sheet))
                    return true;
            }
            return false;
        }

        // Returns the context to its initial state, dropping anything an aborted traversal left behind.
        public void Reset()
        {
            m_StyleSheetStack.Clear();
            m_CacheEntryStack.Clear();
            m_DuplicateCount = 0;
            variableContext = StyleVariableContext.none;
            currentElement = null;
            ancestorFilter.Clear();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public StyleSheet GetStyleSheetAt(int index)
        {
            return m_StyleSheetStack[index];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SelectorAccelerationCacheEntry GetCacheEntryAt(int index)
        {
            return m_CacheEntryStack[index];
        }
    }

    internal class VisualTreeStyleUpdaterTraversal : VisualTreeStyleUpdaterTraversal<NoOpStyleProfiler> { }

    internal class VisualTreeStyleUpdaterTraversal<TStyleProfiler> : HierarchyTraversal where TStyleProfiler : struct, IStyleProfiler
    {
        private StyleVariableContext m_ProcessVarContext = new StyleVariableContext();
        private StyleVariableContext m_InlineVarContext = new StyleVariableContext();

        private List<StyleSelectorMatch> m_TempMatchResults = new List<StyleSelectorMatch>();

        private List<VisualElement> m_CustomStyleResolvedElements;
        private List<VisualElement> m_ComponentStyleSyncElements;

        internal int customStyleResolvedEventCount { get; private set; }
        internal int componentStyleSyncCount { get; private set; }

        internal int variableContextCopyCount { get; private set; }

        private float currentPixelsPerPoint { get; set; } = 1.0f;
        // Re-entrancy protection: set to true during style traversal, false before event dispatch
        private bool m_IsApplyingStyles;
        private List<VisualElement> m_ApplyStyleUpdateList = new List<VisualElement>();

        StyleMatchingContext m_StyleMatchingContext = new StyleMatchingContext(applyPseudoMasks: true);
        StylePropertyReader m_StylePropertyReader = new StylePropertyReader();

        private BaseVisualElementPanel currentPanel { get; set; }

        public StyleMatchingContext styleMatchingContext => m_StyleMatchingContext;

        public void PrepareTraversal(BaseVisualElementPanel panel, float pixelsPerPoint)
        {
            currentPanel = panel;
            currentPixelsPerPoint = pixelsPerPoint;
        }

        public override void Traverse(VisualElement element)
        {
            m_CustomStyleResolvedElements = VisualElementListPool.Get();
            m_ComponentStyleSyncElements = VisualElementListPool.Get();
            // A panel change receiver runs user code mid-traversal that may destroy assets, so validate every lookup.
            StyleCache.BeginValidationPass(trustValidatedEntries: (currentPanel as Panel)?.panelChangeReceiver == null);

            try
            {
                // Set flag to true during traversal - any AddChangedElement() calls will be queued
                m_IsApplyingStyles = true;

                try
                {
                    base.Traverse(element);
                }
                finally
                {
                    // An exception can abort TraverseRecursive at any depth without unwinding its stacks.
                    // Leftover cache entries point at native memory freed when their style sheet unloads
                    // (UUM-153734), so reset here; this relies on nothing catching mid-traversal.
                    m_StyleMatchingContext.Reset();
                    m_TempMatchResults.Clear();
                    StyleCache.EndValidationPass();

                    // Set flag to false before dispatching events - user callbacks can directly modify elements
                    m_IsApplyingStyles = false;

                    // Process elements that were queued during traversal (before m_IsApplyingStyles was set to false)
                    // Mark them dirty for next frame
                    ProcessQueuedElements();
                }

                // Components sync first, so CustomStyleResolvedEvent callbacks see their [StyleProperty] fields resolved.
                foreach (var elt in m_ComponentStyleSyncElements)
                {
                    if (elt.elementPanel != currentPanel)
                        continue;
                    componentStyleSyncCount++;
                    elt.InvokeComponentStyleSyncs();
                }

                foreach (var elt in m_CustomStyleResolvedElements)
                {
                    customStyleResolvedEventCount++;
                    using (var evt = CustomStyleResolvedEvent.GetPooled())
                    {
                        EventDispatchUtilities.SendEventDirectlyToTarget(evt, currentPanel, elt);
                    }
                }
            }
            finally
            {
                VisualElementListPool.Release(m_CustomStyleResolvedElements);
                VisualElementListPool.Release(m_ComponentStyleSyncElements);
                m_CustomStyleResolvedElements = null;
                m_ComponentStyleSyncElements = null;
            }
        }

        public void AddChangedElement(VisualElement ve)
        {
            // If we're inside style traversal, queue the element to avoid re-entrancy
            if (m_IsApplyingStyles)
            {
                m_ApplyStyleUpdateList.Add(ve);
            }
            else
            {
                ve.stylesDirty = true;
                ve.stylesDirtyAffectsDescendants = true;
                PropagateToParents(ve);
            }
        }

        public void ProcessQueuedElements()
        {
            // Move queued elements to changed list for next frame
            foreach (var ve in m_ApplyStyleUpdateList)
            {
                // Since list may contain duplicate, skip if already dirty
                // We assume ProcessQueuedElements() is called on a fully clean tree right after style updated
                // So in theory no desync between stylesDirty and stylesAncestorOfDirty is possible
                if (ve.stylesDirty)
                    continue;
                ve.stylesDirty = true;
                ve.stylesDirtyAffectsDescendants = true;
                PropagateToParents(ve);
            }
            m_ApplyStyleUpdateList.Clear();
        }

        public void Clear()
        {
            // Note: we don't need to clear flags here because they're cleared during traversal
            m_TempMatchResults.Clear();
        }

        private void PropagateToParents(VisualElement ve)
        {
            var parent = ve.hierarchy.parent;
            while (parent != null)
            {
                if (parent.stylesAncestorOfDirty)
                {
                    // Already marked, no need to continue up the chain
                    break;
                }

                parent.stylesAncestorOfDirty = true;
                parent = parent.hierarchy.parent;
            }
        }

        static bool DirtiesChildren(VisualElement parent)
        {
            return parent != null && parent.stylesDirty && parent.stylesDirtyAffectsDescendants;
        }

        public override void TraverseRecursive(VisualElement element, int depth)
        {
            // Skip if element is neither dirty nor ancestor of dirty
            var parent = element.hierarchy.parent;
            var dirtiedByParent = DirtiesChildren(parent);
            bool isDirty = element.stylesDirty || dirtiedByParent;

            if (!element.stylesAncestorOfDirty && !isDirty)
            {
                return;
            }

            // Masks set while matching descendants; restored if the descendants end up not re-matched.
            var savedTriggerPseudoMask = PseudoStates.None;
            var savedDependencyPseudoMask = PseudoStates.None;

            // If the element is dirty (either directly or inherited from parent), we need to erase pseudo masks
            // and ensure the flag is set so children can inherit it during recursion
            if (isDirty)
            {
                element.stylesDirty = true; // Propagate inherited dirty to this element's flag for children
                if (dirtiedByParent)
                    element.stylesDirtyAffectsDescendants = true; // descendant combinators span several levels
                unsafe
                {
                    ref var selectorData = ref *element.selectorDataPtr;
                    savedTriggerPseudoMask = selectorData.triggerPseudoMask;
                    savedDependencyPseudoMask = selectorData.dependencyPseudoMask;
                    selectorData.triggerPseudoMask = PseudoStates.None;
                    selectorData.dependencyPseudoMask = PseudoStates.None;
                }
            }

            int originalStyleSheetCount = m_StyleMatchingContext.styleSheetCount;
            var elementSheets = element.styleSheetList;
            if (elementSheets != null)
            {
                for (var i = 0; i < elementSheets.Count; i++)
                {
                    m_StyleMatchingContext.AddStyleSheet(elementSheets[i]);
                }
            }

            // Store the number of custom style before processing rules in case an element stop
            // to have matching custom styles the event still need to be sent and only looking
            // at the matched custom styles won't suffice.
            var originalVariableContext = m_StyleMatchingContext.variableContext;
            int originalCustomStyleCount = element.computedStyle.customPropertiesCount;
            var styleUnchanged = false;
            if (isDirty)
            {
                var previousInheritedStylesHash = element.inheritedStylesHash;
                var previousVariableContext = element.variableContext;
                var wasStyleInitialized = element.styleInitialized;
                m_StyleMatchingContext.currentElement = element;
                StyleSelectorHelper<TStyleProfiler>.FindMatches(m_StyleMatchingContext, m_TempMatchResults, originalStyleSheetCount - 1);
                var newStyle = ProcessMatchedRules(element, m_TempMatchResults);
                newStyle.Acquire();

                if (element.hasInlineStyle)
                {
                    var variableContext = m_StyleMatchingContext.variableContext;
                    var rule = element.inlineStyleAccess.inlineRule.rule;
                    if (rule != null && rule.customPropertiesCount > 0)
                        variableContext = GetInlineVariableContext(variableContext, rule);
                    element.inlineStyleAccess.ApplyInlineStyles(ref newStyle, variableContext);
                }

                // SetComputedStyle ignores a style with the same rules hash, so every transition would be a no-op.
                var sameMatchingRules = element.styleInitialized && element.computedStyle.matchingRulesHash == newStyle.matchingRulesHash;
                // A transition is the only path that moves an existing element off a destroyed asset.
                if (sameMatchingRules && !newStyle.transitionData.ReferenceEquals(InitialStyle.Get().transitionData))
                    sameMatchingRules = !ComputedStyleUtility.HasStaleAssetReference(ref element.computedStyle);

                if (!sameMatchingRules)
                {
                    ComputedTransitionUtils.UpdateComputedTransitions(ref newStyle, out var computedTransitions);

                    if (element.hasRunningAnimations &&
                        !ComputedTransitionUtils.SameTransitionProperty(ref element.computedStyle, ref newStyle))
                    {
                        CancelAnimationsWithNoTransitionProperty(computedTransitions, element, ref newStyle);
                    }

                    if (computedTransitions.Length > 0 && element.styleInitialized)
                    {
                        // Start the transitions. Note that the element still has its old style at this point.
                        ProcessTransitions(computedTransitions, element, ref element.computedStyle, ref newStyle);

                        // Set entire new computed style but immediately force the animated values to be updated again.
                        element.SetComputedStyle(ref newStyle);
                        ForceUpdateTransitions(element);
                    }
                    else
                    {
                        element.SetComputedStyle(ref newStyle);
                    }
                }

                newStyle.Release();
                element.styleInitialized = true;
                element.inheritedStylesHash = element.computedStyle.inheritedData.GetHashCode();
                // An inline write of an inherited property restyles the element without changing its rules hash.
                styleUnchanged = sameMatchingRules && ReferenceEquals(previousVariableContext, element.variableContext) &&
                    previousInheritedStylesHash == element.inheritedStylesHash;
                m_StyleMatchingContext.currentElement = null;
                m_TempMatchResults.Clear();

                // Children read their parent only through inherited data and variables.
                if (!wasStyleInitialized || element.inheritedStylesHash != previousInheritedStylesHash ||
                    !ReferenceEquals(element.variableContext, previousVariableContext))
                    element.stylesDirtyAffectsDescendants = true;

                if (!element.stylesDirtyAffectsDescendants && element.hierarchy.childCount > 0)
                {
                    // Also keeps the element's own stale bits, which only cost a spurious restyle.
                    unsafe
                    {
                        ref var selectorData = ref *element.selectorDataPtr;
                        selectorData.triggerPseudoMask |= savedTriggerPseudoMask;
                        selectorData.dependencyPseudoMask |= savedDependencyPseudoMask;
                    }
                }
            }
            else
            {
                m_StyleMatchingContext.variableContext = element.variableContext;
            }

            // Need to send the custom styles event after the inheritance is resolved because an element
            // may want to read standard styles too (TextInputFieldBase callback depends on it).
            // Accumulate elements that need the event; dispatch at the end to support future native code path.
            if (isDirty && (originalCustomStyleCount > 0 || element.computedStyle.customPropertiesCount > 0))
            {
                if (element.HasSelfEventInterests(CustomStyleResolvedEvent.EventCategory))
                    m_CustomStyleResolvedElements.Add(element);
            }

            if (isDirty)
            {
                // An unchanged style holds the values already synced; MarkDirtyStyles forces a sync anyway.
                if (element.hasComponentStyleSync && (!styleUnchanged || element.componentStyleSyncPending))
                    m_ComponentStyleSyncElements.Add(element);
                element.componentStyleSyncPending = false;
            }

            if (element.hierarchy.childCount > 0)
            {
                m_StyleMatchingContext.ancestorFilter.PushElement(element);
                Recurse(element, depth);
                m_StyleMatchingContext.ancestorFilter.PopElement();
            }

            // Clear flags after traversing children (so children can see parent's dirty state during traversal)
            element.stylesDirty = false;
            element.stylesAncestorOfDirty = false;

            m_StyleMatchingContext.variableContext = originalVariableContext;
            if (m_StyleMatchingContext.styleSheetCount > originalStyleSheetCount)
            {
                m_StyleMatchingContext.RemoveStyleSheetRange(originalStyleSheetCount, m_StyleMatchingContext.styleSheetCount - originalStyleSheetCount);
            }
        }

        private void ProcessTransitions(ComputedTransitionProperty[] computedTransitions, VisualElement element, ref ComputedStyle oldStyle, ref ComputedStyle newStyle)
        {
            for (var i = computedTransitions.Length - 1; i >= 0; i--)
            {
                var t = computedTransitions[i];

                // Need to skip inline styles because they take precedence over USS styles
                if (element.hasInlineStyle && element.inlineStyleAccess.IsValueSet(t.id))
                    continue;

                ComputedStyle.StartAnimation(element, t.id, ref oldStyle, ref newStyle, t.durationMs, t.delayMs,
                    t.easingCurve);
            }
        }

        private void ForceUpdateTransitions(VisualElement element)
        {
            element.styleAnimation.GetAllAnimations(m_AnimatedProperties);
            if (m_AnimatedProperties.Count > 0)
            {
                foreach (var id in m_AnimatedProperties)
                {
                    element.styleAnimation.UpdateAnimation(id);
                }
                m_AnimatedProperties.Clear();
            }
        }

        private readonly List<StylePropertyId> m_AnimatedProperties = new List<StylePropertyId>();
        internal void CancelAnimationsWithNoTransitionProperty(ComputedTransitionProperty[] computedTransitions, VisualElement element, ref ComputedStyle newStyle)
        {
            element.styleAnimation.GetAllAnimations(m_AnimatedProperties);
            foreach (var id in m_AnimatedProperties)
            {
                if (!computedTransitions.HasTransitionProperty(id))
                    element.styleAnimation.CancelAnimation(id);
            }
            m_AnimatedProperties.Clear();
        }

        StyleVariableContext GetInlineVariableContext(StyleVariableContext parentContext, StyleRule rule)
        {
            variableContextCopyCount++;
            m_InlineVarContext.AddInitialRange(parentContext);
            foreach (var property in rule.properties)
            {
                if (!property.isCustomProperty)
                    continue;
                // Inline styles are always local content
                var sv = new StyleVariable(property.customNameId, rule.styleSheet, property.values, StyleSheetPriority.Default);
                m_InlineVarContext.Add(sv);
            }

            var hash = m_InlineVarContext.GetVariableHash();
            if (!StyleCache.TryGetVariableContext(hash, out StyleVariableContext ctx))
            {
                ctx = new StyleVariableContext(m_InlineVarContext);
                StyleCache.SetVariableContext(hash, ctx);
            }

            m_InlineVarContext.Clear();
            return ctx;
        }

        ComputedStyle ProcessMatchedRules(VisualElement element, List<StyleSelectorMatch> matchingSelectors)
        {
            // SpanSort over the backing array uses RefComparison, skipping the per-comparison
            // struct copy that List<T>.Sort(Comparison<T>) does on this ~24B readonly struct.
            // The span is created once and reused by the loops below (sort is in-place
            // and no later step here resizes the list).
            var matches = NoAllocHelpers.CreateSpan(matchingSelectors);
            SpanSort.Sort(matches, StyleSelectorMatch.RefComparison);

            Int64 matchingRulesHash = element.typeNameId;
            // Let current DPI contribute to the hash so cache is invalidated when this changes
            matchingRulesHash = (matchingRulesHash * 397) ^ currentPixelsPerPoint.GetHashCode();

            var parentVariableContext = m_StyleMatchingContext.variableContext;
            Int64 oldVariablesHash = parentVariableContext.GetVariableHash();
            int customPropertiesCount = 0;
            Int64 derivedContextKey = oldVariablesHash;
            for (int i = 0; i < matches.Length; i++)
            {
                // UUM-87950 Don't use rule.GetHashCode() as it isn't defined on the class and
                // falls back on the base Object.GetHashCode() which have been seen to return the
                // same value for different rules across scene changes. The rule index is a good
                // alternate unique identifier for the rule.

                ref readonly var match = ref matches[i];
                var sheet = match.sheet;
                var ruleIndex = match.complexSelector.ruleIndex;
                var specificity = match.complexSelector.specificity;
                matchingRulesHash = (matchingRulesHash * 397) ^ sheet.contentHash;
                matchingRulesHash = (matchingRulesHash * 397) ^ ruleIndex;
                matchingRulesHash = (matchingRulesHash * 397) ^ specificity;

                var rule = match.complexSelector.rule;
                if (rule.customPropertiesCount > 0)
                {
                    customPropertiesCount += rule.customPropertiesCount;
                    derivedContextKey = (derivedContextKey * 397) ^ sheet.GetHashCode();
                    derivedContextKey = (derivedContextKey * 397) ^ sheet.contentHash;
                    derivedContextKey = (derivedContextKey * 397) ^ ruleIndex;
                    derivedContextKey = (derivedContextKey * 397) ^ (int)match.tier;
                }
            }

            var parent = element.hierarchy.parent;
            int inheritedStyleHash = parent?.inheritedStylesHash ?? 0;
            matchingRulesHash = (matchingRulesHash * 397) ^ inheritedStyleHash;

            if (customPropertiesCount > 0)
                m_StyleMatchingContext.variableContext = GetDerivedVariableContext(parentVariableContext, matches, derivedContextKey);

            element.variableContext = m_StyleMatchingContext.variableContext;
            matchingRulesHash = (matchingRulesHash * 397) ^ m_StyleMatchingContext.variableContext.GetVariableHash();

            // Re-resolve when a cached style's baked-in asset EntityIds were destroyed (e.g. an Addressables
            // bundle unloaded) so the reloaded asset replaces the stale, now-invalid reference.
            if (!StyleCache.TryGetValidatedValue(matchingRulesHash, out var resolvedStyles))
            {
                ref var parentStyle = ref parent?.computedStyle != null ? ref parent.computedStyle : ref InitialStyle.Get();
                resolvedStyles = ComputedStyle.Create(ref parentStyle);
                resolvedStyles.matchingRulesHash = matchingRulesHash;

                float dpiScaling = element.scaledPixelsPerPoint;
                for (int i = 0; i < matches.Length; i++)
                {
                    ref readonly var match = ref matches[i];
                    m_StylePropertyReader.SetContext(match.sheet, match.complexSelector, m_StyleMatchingContext.variableContext, dpiScaling);
                    resolvedStyles.ApplyProperties(m_StylePropertyReader, ref parentStyle);
                }

                StyleCache.SetValue(matchingRulesHash, ref resolvedStyles);
            }

            return resolvedStyles;
        }

        StyleVariableContext GetDerivedVariableContext(StyleVariableContext parentContext, Span<StyleSelectorMatch> matches, Int64 key)
        {
            if (StyleCache.TryGetDerivedVariableContext(key, out var derived) && IsDerivedFrom(derived, parentContext, matches))
                return derived.context;

            variableContextCopyCount++;
            m_ProcessVarContext.AddInitialRange(parentContext);
            int declaringRuleCount = 0;
            for (int i = 0; i < matches.Length; i++)
            {
                ref readonly var match = ref matches[i];
                var rule = match.complexSelector.rule;
                if (rule.customPropertiesCount > 0)
                {
                    ProcessMatchedVariables(match.sheet, rule, match.tier);
                    declaringRuleCount++;
                }
            }

            var context = parentContext;
            var variablesHash = m_ProcessVarContext.GetVariableHash();
            if (variablesHash != parentContext.GetVariableHash())
            {
                if (!StyleCache.TryGetVariableContext(variablesHash, out context))
                {
                    context = new StyleVariableContext(m_ProcessVarContext);
                    StyleCache.SetVariableContext(variablesHash, context);
                }
            }
            m_ProcessVarContext.Clear();

            var rules = new VariableDeclaringRule[declaringRuleCount];
            for (int i = 0, r = 0; i < matches.Length; i++)
            {
                ref readonly var match = ref matches[i];
                var rule = match.complexSelector.rule;
                if (rule.customPropertiesCount > 0)
                    rules[r++] = new VariableDeclaringRule(match.sheet, rule, match.tier);
            }
            StyleCache.SetDerivedVariableContext(key, new DerivedVariableContext(parentContext, rules, context));

            return context;
        }

        static bool IsDerivedFrom(DerivedVariableContext derived, StyleVariableContext parentContext, Span<StyleSelectorMatch> matches)
        {
            if (!ReferenceEquals(derived.parent, parentContext))
                return false;

            var rules = derived.rules;
            int r = 0;
            for (int i = 0; i < matches.Length; i++)
            {
                ref readonly var match = ref matches[i];
                var rule = match.complexSelector.rule;
                if (rule.customPropertiesCount == 0)
                    continue;
                if (r == rules.Length || !rules[r].Matches(match.sheet, rule, match.tier))
                    return false;
                r++;
            }
            return r == rules.Length;
        }

        private void ProcessMatchedVariables(StyleSheet sheet, StyleRule rule, StyleSheetPriority tier)
        {
            foreach (var property in rule.properties)
            {
                if (property.isCustomProperty)
                {
                    var sv = new StyleVariable(
                        property.customNameId,
                        sheet,
                        property.values,
                        tier
                    );
                    m_ProcessVarContext.Add(sv);
                }
            }
        }
    }
}
