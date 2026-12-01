// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace UnityEngine
{
    static class NativeTextStringCache
    {
        const int k_Capacity = 512;

        [NoAutoStaticsCleanup] // holds only immutable strings; a stale entry is still a correct hit
        static readonly Dictionary<uint, string> s_Strings = new();

        [NoAutoStaticsCleanup] static string s_CallerText;
        [NoAutoStaticsCleanup] static IntPtr s_CallerTextPtr;

        // Native hands back the caller's own pinned chars, so the caller's string can be returned as is.
        internal readonly struct CallerScope : IDisposable
        {
            readonly string m_PreviousText;
            readonly IntPtr m_PreviousTextPtr;

            public unsafe CallerScope(string text, char* pinnedText)
            {
                m_PreviousText = s_CallerText;
                m_PreviousTextPtr = s_CallerTextPtr;
                s_CallerText = text;
                s_CallerTextPtr = (IntPtr)pinnedText;
            }

            public void Dispose()
            {
                s_CallerText = m_PreviousText;
                s_CallerTextPtr = m_PreviousTextPtr;
            }
        }

        internal static unsafe string Get(IntPtr text, int length)
        {
            if (text == IntPtr.Zero || length <= 0)
                return string.Empty;

            if (text == s_CallerTextPtr && length == s_CallerText.Length)
                return s_CallerText;

            var span = new ReadOnlySpan<char>((char*)text, length);
            var hash = Hash(span);
            if (s_Strings.TryGetValue(hash, out var cached) && span.SequenceEqual(cached))
                return cached;

            if (s_Strings.Count >= k_Capacity)
                s_Strings.Clear();

            var result = span.ToString();
            s_Strings[hash] = result;
            return result;
        }

        static uint Hash(ReadOnlySpan<char> text)
        {
            const uint k_FnvOffsetBasis = 2166136261;
            const uint k_FnvPrime = 16777619;

            var hash = k_FnvOffsetBasis;
            foreach (var c in text)
            {
                hash = (hash ^ c) * k_FnvPrime;
            }
            return hash;
        }
    }
}
