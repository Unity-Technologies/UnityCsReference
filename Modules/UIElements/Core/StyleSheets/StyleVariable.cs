// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Bindings;
using UnityEngine.UIElements.StyleSheets;
using UnityEngine.UIElements.StyleSheets.Syntax;

namespace UnityEngine.UIElements
{
    [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
    internal readonly struct StyleVariable
    {
        // UniqueStyleString id for the variable name; lets TryFindVariable compare ints
        // instead of running string equality on every backward-scan step.
        public readonly int nameId;
        // Precomputed from nameId, sheet, handles and tier. Not unique: different declarations can collide.
        public readonly int hash;
        public readonly StyleSheet sheet;
        public readonly StyleValueHandle[] handles;
        // Effective tier of the match that declared the variable — a property of the use, not of
        // the asset (a plain USS imported by a theme carries the theme's tier here even though the
        // sheet itself is Default). Editor authoring code keys "theme content" off this.
        public readonly StyleSheetPriority tier;
        // Mixed independently of hash, so declarations that collide on hash still tell contexts apart.
        // Declared last so it fills tier's padding: the struct stays 32 bytes under sequential layout.
        public readonly int secondaryHash;

        // Recovered from nameId via UniqueStyleString's id→string table; kept as a
        // computed property for inspector / authoring callers that still want the name.
        // Negative ids never resolve to a string (the id table is 0-based), so return
        // null rather than indexing out of range.
        public string name => nameId < 0 ? null : new UniqueStyleString(nameId).value;

        public StyleVariable(int nameId, StyleSheet sheet, StyleValueHandle[] handles, StyleSheetPriority tier)
        {
            this.nameId = nameId;
            this.sheet = sheet;
            this.handles = handles;
            this.tier = tier;
            var sheetHash = sheet.GetHashCode();
            var handlesHash = handles.GetHashCode();
            unchecked
            {
                int h = nameId;
                h = (h * 397) ^ sheetHash;
                h = (h * 397) ^ handlesHash;
                h = (h * 397) ^ (int)tier;
                hash = h;

                var s = (uint)handlesHash * 0x85EBCA77u ^ (uint)sheetHash * 0xC2B2AE3Du ^
                    (uint)nameId * 0x27D4EB2Fu ^ (uint)tier;
                s = (s ^ (s >> 15)) * 0x2C1B3C6Du;
                secondaryHash = (int)(s ^ (s >> 16));
            }
        }

        internal StyleVariable(int nameId, StyleSheet sheet, StyleValueHandle[] handles, StyleSheetPriority tier, int hash)
            : this(nameId, sheet, handles, tier)
        {
            this.hash = hash;
        }

        public bool IsSameDeclaration(in StyleVariable other)
        {
            return hash == other.hash && nameId == other.nameId && tier == other.tier &&
                ReferenceEquals(handles, other.handles) && ReferenceEquals(sheet, other.sheet);
        }

        public override int GetHashCode() => hash;
    }

    [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
    internal partial class StyleVariableContext
    {
        [NoAutoStaticsCleanup]
        public static readonly StyleVariableContext none = new StyleVariableContext();

        internal const int k_IndexedLookupThreshold = 32;
        internal const int k_ScansBeforeIndexing = 8;

        private int m_VariableHash;
        private int m_SecondaryVariableHash;
        private List<StyleVariable> m_Variables;
        private List<int> m_SortedHash;
        private Dictionary<int, int> m_IndexByNameId;
        private bool m_IndexByNameIdValid;
        private int m_ScansSinceChange;

        public List<StyleVariable> variables => m_Variables;

        internal bool isIndexed => m_IndexByNameIdValid;

        internal IReadOnlyList<int> sortedHashes => m_SortedHash;

        // Reversible and order-sensitive; the secondary multiplier is odd so the term keeps every bit of the hash.
        void ToggleOrderTerms(int index, in StyleVariable sv)
        {
            unchecked
            {
                m_VariableHash ^= (index + 1) * sv.hash;
                m_SecondaryVariableHash ^= (2 * index + 1) * sv.secondaryHash;
            }
        }

        public void Add(StyleVariable sv)
        {
            var hash = sv.hash;

            // Avoid duplicates. Otherwise the variable context explodes as hierarchy gets deeper.
            var hashIndex = m_SortedHash.BinarySearch(hash);
            if (hashIndex >= 0)
            {
                // UUM-32738: if the variable is already there, we need to move it to the end.
                // Reading via a Span avoids the struct copy that List<T>.this[int] does on
                // every read; every span read happens before RemoveAt, so it never goes stale.
                var span = NoAllocHelpers.CreateReadOnlySpan(m_Variables);

                // The new variable is already at the end. Nothing to update.
                var variableIndex = span.Length - 1;
                if (span[variableIndex].IsSameDeclaration(sv))
                    return;

                // Look for the variable starting from the end. If this is a variable that gets redefined a lot,
                // it has more chances to be near the end.
                for (variableIndex--; variableIndex >= 0; variableIndex--)
                {
                    if (span[variableIndex].IsSameDeclaration(sv))
                        break;
                }

                if (variableIndex >= 0)
                {
                    // Found the variable: Remove it and let it be re-added at the end.
                    ToggleOrderTerms(variableIndex, span[variableIndex]);
                    int shiftTerms = 0;
                    int secondaryShiftTerms = 0;
                    unchecked
                    {
                        for (int i = variableIndex + 1; i < span.Length; i++)
                        {
                            // Entry shifts down a slot: (i + 1) * h -> i * h and (2i + 1) * h2 -> (2i - 1) * h2.
                            ref readonly var shifted = ref span[i];
                            var h = shifted.hash;
                            var ih = i * h;
                            shiftTerms ^= (ih + h) ^ ih;
                            var h2 = shifted.secondaryHash;
                            var twoIh2 = 2 * i * h2;
                            secondaryShiftTerms ^= (twoIh2 + h2) ^ (twoIh2 - h2);
                        }
                    }
                    m_VariableHash ^= shiftTerms;
                    m_SecondaryVariableHash ^= secondaryShiftTerms;
                    m_Variables.RemoveAt(variableIndex);
                }
                else
                {
                    m_SortedHash.Insert(hashIndex, hash);   // hash collision: one entry per variable
                }
            }
            else
            {
                m_SortedHash.Insert(~hashIndex, hash);
            }

            ToggleOrderTerms(m_Variables.Count, sv);
            m_Variables.Add(sv);
            InvalidateIndex();
        }

        public void AddInitialRange(StyleVariableContext other)
        {
            if (other.m_Variables.Count > 0)
            {
                Debug.Assert(m_Variables.Count == 0);

                m_VariableHash = other.m_VariableHash;
                m_SecondaryVariableHash = other.m_SecondaryVariableHash;
                m_Variables.AddRange(other.m_Variables);
                m_SortedHash.AddRange(other.m_SortedHash);
                InvalidateIndex();
            }
        }

        public void Clear()
        {
            if (m_Variables.Count > 0)
            {
                m_Variables.Clear();
                m_VariableHash = 0;
                m_SecondaryVariableHash = 0;
                m_SortedHash.Clear();
                InvalidateIndex();
            }
        }

        public StyleVariableContext()
        {
            m_Variables = new List<StyleVariable>();
            m_VariableHash = 0;
            m_SortedHash = new List<int>();
        }

        public StyleVariableContext(StyleVariableContext other)
        {
            m_Variables = new List<StyleVariable>(other.m_Variables);
            m_VariableHash = other.m_VariableHash;
            m_SecondaryVariableHash = other.m_SecondaryVariableHash;
            m_SortedHash = new List<int>(other.m_SortedHash);
        }

        public bool TryFindVariable(int nameId, out StyleVariable v)
        {
            // -1 is the sentinel for "no id assigned yet" on both StyleProperty.customNameId
            // and StyleSheet.ReadVariableId. Treat it as a miss instead of letting the scan
            // collide with an entry that legitimately has that id.
            if (nameId < 0)
            {
                v = default(StyleVariable);
                return false;
            }

            // Span access skips the List<T>.this[int] per-iteration struct copy: critical
            // because this scan fires per var() resolution during style updates.
            var span = NoAllocHelpers.CreateReadOnlySpan(m_Variables);
            bool useIndex = span.Length > k_IndexedLookupThreshold
                && (m_IndexByNameIdValid || ++m_ScansSinceChange > k_ScansBeforeIndexing);
            if (useIndex)
            {
                if (!m_IndexByNameIdValid)
                    BuildIndexByNameId(span);

                if (m_IndexByNameId.TryGetValue(nameId, out var index))
                {
                    v = span[index];
                    return true;
                }

                v = default(StyleVariable);
                return false;
            }

            for (int i = span.Length - 1; i >= 0; --i)
            {
                if (span[i].nameId == nameId)
                {
                    v = span[i];
                    return true;
                }
            }

            v = default(StyleVariable);
            return false;
        }

        void InvalidateIndex()
        {
            m_IndexByNameIdValid = false;
            m_ScansSinceChange = 0;
        }

        void BuildIndexByNameId(System.ReadOnlySpan<StyleVariable> span)
        {
            if (m_IndexByNameId == null)
                m_IndexByNameId = new Dictionary<int, int>(span.Length);
            else
                m_IndexByNameId.Clear();

            for (int i = 0; i < span.Length; ++i)
                m_IndexByNameId[span[i].nameId] = i;

            m_IndexByNameIdValid = true;
        }

        public long GetVariableHash()
        {
            return ((long)m_VariableHash << 32) | (uint)m_SecondaryVariableHash;
        }
    }

    internal readonly struct VariableDeclaringRule
    {
        public readonly StyleSheet sheet;
        public readonly int contentHash;
        public readonly StyleRule rule;
        public readonly StyleSheetPriority tier;

        public VariableDeclaringRule(StyleSheet sheet, StyleRule rule, StyleSheetPriority tier)
        {
            this.sheet = sheet;
            contentHash = sheet.contentHash;
            this.rule = rule;
            this.tier = tier;
        }

        public bool Matches(StyleSheet sheet, StyleRule rule, StyleSheetPriority tier)
        {
            return ReferenceEquals(this.sheet, sheet) && contentHash == sheet.contentHash && ReferenceEquals(this.rule, rule) && this.tier == tier;
        }
    }

    // The variable context an element gets from its parent's context and its variable-declaring rules, in match order.
    internal sealed class DerivedVariableContext
    {
        public readonly StyleVariableContext parent;
        public readonly VariableDeclaringRule[] rules;
        public readonly StyleVariableContext context;

        public DerivedVariableContext(StyleVariableContext parent, VariableDeclaringRule[] rules, StyleVariableContext context)
        {
            this.parent = parent;
            this.rules = rules;
            this.context = context;
        }
    }

    [VisibleToOtherModules("UnityEditor.UIToolkitAuthoringModule")]
    internal partial class StyleVariableResolver
    {
        private enum Result
        {
            Valid,
            Invalid,
            NotFound
        }

        private struct ResolveContext
        {
            public StyleSheet sheet;
            public StyleValueHandle[] handles;
        }

        // Max resolves is to protect against long variables : https://drafts.csswg.org/css-variables/#long-variables
        internal const int kMaxResolves = 100;
        [AutoStaticsCleanupOnCodeReload]
        private static StyleSyntaxParser s_SyntaxParser = new StyleSyntaxParser();

        private StylePropertyValueMatcher m_Matcher = new StylePropertyValueMatcher();
        private List<StylePropertyValue> m_ResolvedValues = new List<StylePropertyValue>();
        private Stack<int> m_ResolvedVarStack = new Stack<int>();

        private StyleProperty m_Property;
        private Stack<ResolveContext> m_ContextStack = new Stack<ResolveContext>();
        private ResolveContext m_CurrentContext;

        private StyleSheet currentSheet => m_CurrentContext.sheet;
        private StyleValueHandle[] currentHandles => m_CurrentContext.handles;

        public List<StylePropertyValue> resolvedValues => m_ResolvedValues;
        public StyleVariableContext variableContext { get; set; }

        public void Init(StyleProperty property, StyleSheet sheet, StyleValueHandle[] handles)
        {
            m_ResolvedValues.Clear();
            m_ContextStack.Clear();

            m_Property = property;
            PushContext(sheet, handles);
        }

        private void PushContext(StyleSheet sheet, StyleValueHandle[] handles)
        {
            m_CurrentContext = new ResolveContext() { sheet = sheet, handles = handles };
            m_ContextStack.Push(m_CurrentContext);
        }

        private void PopContext()
        {
            m_ContextStack.Pop();
            m_CurrentContext = m_ContextStack.Peek();
        }

        public void AddValue(StyleValueHandle handle)
        {
            m_ResolvedValues.Add(new StylePropertyValue() {sheet = currentSheet, handle = handle});
        }

        // Resolves a variable the way a lone var() reference to it would, so cycle detection
        // starts at the variable itself.
        public bool ResolveVariableReference(int variableNameId)
        {
            m_ResolvedVarStack.Clear();
            return ResolveVariable(variableNameId) == Result.Valid;
        }

        public bool ResolveVarFunction(ref int index)
        {
            m_ResolvedVarStack.Clear();

            ParseVarFunction(currentSheet, currentHandles, ref index, out var argc, out var varNameId);

            var result = ResolveVarFunction(ref index, argc, varNameId);
            return result == Result.Valid;
        }

        private Result ResolveVarFunction(ref int index, int argc, int varNameId)
        {
            var result = ResolveVariable(varNameId);

            // Always consume all tokens and move the index to the end of the var() function
            if (argc > 1)
            {
                var handle = currentHandles[++index];
                Debug.Assert(handle.valueType == StyleValueType.CommaSeparator,
                    $"Unexpected value type {handle.valueType} in var() fallback; expected CommaSeparator.");
                if (handle.valueType == StyleValueType.CommaSeparator && index + 1 < currentHandles.Length)
                {
                    ++index;
                    // If variable not found, look for fallback; otherwise skip it
                    result = ResolveFallback(ref index, appendValues: result == Result.NotFound);
                }
            }

            return result;
        }


        public bool ValidateResolvedValues()
        {
            // Cannot validate custom property before it's assigned so it's always true in this case
            if (m_Property.isCustomProperty)
                return true;

            if (!StylePropertyCache.TryGetSyntax(m_Property.name, out var syntax))
            {
                Debug.LogAssertion($"Unknown style property {m_Property.name}");
                return false;
            }

            var validationExpression = s_SyntaxParser.Parse(syntax);
            var result = m_Matcher.Match(validationExpression, m_ResolvedValues);
            return result.success;
        }

        private Result ResolveVariable(int variableNameId)
        {
            // Every var() name reachable here has been pre-registered by StyleSheet.SetupReferences
            // and addressed by its UniqueStyleString id. An id that no Add ever stored (including
            // the -1 sentinel from a sheet that never went through SetupReferences) simply misses
            // the scan and returns NotFound — same outcome as before.
            if (!variableContext.TryFindVariable(variableNameId, out var sv))
                return Result.NotFound;

            if (m_ResolvedVarStack.Contains(sv.nameId))
            {
                // Cyclic dependencies : https://drafts.csswg.org/css-variables/#cycles
                return Result.NotFound;
            }

            m_ResolvedVarStack.Push(sv.nameId);
            var result = Result.Valid;
            for (int i = 0; i < sv.handles.Length && result == Result.Valid; ++i)
            {
                if (m_ResolvedValues.Count + 1 > kMaxResolves)
                    return Result.Invalid;

                var h = sv.handles[i];
                if (h.IsVarFunction())
                {
                    PushContext(sv.sheet, sv.handles);

                    ParseVarFunction(sv.sheet, sv.handles, ref i, out var argc, out var varNameId);
                    result = ResolveVarFunction(ref i, argc, varNameId);

                    PopContext();
                }
                else
                {
                    m_ResolvedValues.Add(new StylePropertyValue() { sheet = sv.sheet, handle = h});
                }
            }
            m_ResolvedVarStack.Pop();

            return result;
        }

        private Result ResolveFallback(ref int index, bool appendValues)
        {
            var result = Result.Valid;

            for (; index < currentHandles.Length && result == Result.Valid; ++index)
            {
                var handle = currentHandles[index];

                if (handle.IsVarFunction())
                {
                    ParseVarFunction(currentSheet, currentHandles, ref index, out var argc, out var varNameId);

                    if (appendValues)
                    {
                        var nestedVarFunctionResult = ResolveVarFunction(ref index, argc, varNameId);
                        if (nestedVarFunctionResult != Result.Valid)
                            result = nestedVarFunctionResult;
                    }
                    else
                    {
                        // Nested fallback like : var(--unknown, var(--unknown2, 10px))
                        if (argc > 1)
                        {
                            var separator = currentHandles[++index];
                            Debug.Assert(separator.valueType == StyleValueType.CommaSeparator);
                            if (separator.valueType == StyleValueType.CommaSeparator && index + 1 < currentHandles.Length)
                            {
                                ++index;
                                ResolveFallback(ref index, appendValues: false);
                            }
                        }
                    }
                }
                else if (appendValues)
                {
                    m_ResolvedValues.Add(new StylePropertyValue() { sheet = currentSheet, handle = handle });
                }
            }

            return result;
        }

        private static void ParseVarFunction(StyleSheet sheet, StyleValueHandle[] handles, ref int index,
            out int argCount, out int variableNameId)
        {
            argCount = (int)sheet.ReadFloat(handles[++index]);
            variableNameId = sheet.ReadVariableId(handles[++index]);
        }
    }
}
