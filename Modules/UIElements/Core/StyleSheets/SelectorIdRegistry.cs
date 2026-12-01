// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using Unity.Scripting.LifecycleManagement;

namespace UnityEngine.UIElements
{
    // Grow-only sets of the class and name ids used by any selector that was ever flattened into the
    // selector acceleration cache. Ids are never removed: a stale entry only costs a spurious restyle.
    internal static class SelectorIdRegistry
    {
        // Ids persist across code reload with UniqueStyleString's tables, so the registered sets must too.
        [NoAutoStaticsCleanup]
        static ulong[] s_ClassIds = Array.Empty<ulong>();
        [NoAutoStaticsCleanup]
        static ulong[] s_NameIds = Array.Empty<ulong>();

        // A complex selector is a chain of compound selectors joined by combinators. The rightmost compound is the
        // subject, the element the rule styles; every compound left of a combinator is non-subject and is tested
        // against that element's ancestors.
        //
        //   .menu:hover .item     subject: .item          non-subject: .menu, :hover
        //   #toolbar > .button    subject: .button        non-subject: #toolbar
        //   .row.selected:hover   subject: the whole selector (no combinator)
        //
        // Toggling a subject-only class or name on an element can only change the rules that match the element itself,
        // so its descendants are re-matched only if its inherited values or variables changed. Toggling a non-subject
        // one (.menu above) can change which rules match its descendants, so the whole subtree must be re-matched.
        // These sets hold the non-subject class and name ids. Pseudo-state changes always re-match the subtree: the
        // element's trigger and dependency masks already decide whether they restyle at all.
        [NoAutoStaticsCleanup]
        static ulong[] s_NonSubjectClassIds = Array.Empty<ulong>();
        [NoAutoStaticsCleanup]
        static ulong[] s_NonSubjectNameIds = Array.Empty<ulong>();

        public static void Register(StyleSelectorType type, int id)
        {
            if (id <= UniqueStyleString.Empty.id)
                return;

            if (type == StyleSelectorType.Class)
                Set(ref s_ClassIds, id);
            else if (type == StyleSelectorType.ID)
                Set(ref s_NameIds, id);
        }

        public static void RegisterNonSubject(StyleSelectorType type, int id)
        {
            if (id <= UniqueStyleString.Empty.id)
                return;

            if (type == StyleSelectorType.Class)
                Set(ref s_NonSubjectClassIds, id);
            else if (type == StyleSelectorType.ID)
                Set(ref s_NonSubjectNameIds, id);
        }

        public static bool IsClassUsed(int id) => IsSet(s_ClassIds, id);

        public static bool IsNameUsed(int id) => IsSet(s_NameIds, id);

        public static bool IsAnyClassUsed(ReadOnlySpan<int> ids) => IsAnySet(s_ClassIds, ids);

        public static bool IsAnyClassUsed(ReadOnlySpan<UniqueStyleString> classNames) => IsAnySet(s_ClassIds, classNames);

        public static bool IsClassUsedOutsideSubject(int id) => IsSet(s_NonSubjectClassIds, id);

        public static bool IsNameUsedOutsideSubject(int id) => IsSet(s_NonSubjectNameIds, id);

        public static bool IsAnyClassUsedOutsideSubject(ReadOnlySpan<int> ids) => IsAnySet(s_NonSubjectClassIds, ids);

        public static bool IsAnyClassUsedOutsideSubject(ReadOnlySpan<UniqueStyleString> classNames) => IsAnySet(s_NonSubjectClassIds, classNames);


        static void Set(ref ulong[] bits, int id)
        {
            var word = id >> 6;
            if (word >= bits.Length)
                Array.Resize(ref bits, Math.Max(word + 1, bits.Length * 2));
            bits[word] |= 1UL << (id & 63);
        }

        static bool IsSet(ulong[] bits, int id)
        {
            var word = (uint)id >> 6;
            return word < (uint)bits.Length && (bits[word] & (1UL << (id & 63))) != 0;
        }

        static bool IsAnySet(ulong[] bits, ReadOnlySpan<int> ids)
        {
            foreach (var id in ids)
            {
                if (IsSet(bits, id))
                    return true;
            }
            return false;
        }

        static bool IsAnySet(ulong[] bits, ReadOnlySpan<UniqueStyleString> classNames)
        {
            foreach (var className in classNames)
            {
                if (IsSet(bits, className.id))
                    return true;
            }
            return false;
        }
    }
}
