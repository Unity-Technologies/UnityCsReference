// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Unity.VectorGraphics
{
    internal class SVGPropertySheet : Dictionary<string, string> { }

    internal class SVGStyleSheet
    {
        private List<KeyValuePair<string, SVGPropertySheet>> m_Selectors = new List<KeyValuePair<string, SVGPropertySheet>>();

        public SVGPropertySheet this[string key]
        {
            get
            {
                int i = m_Selectors.FindIndex(x => x.Key == key);
                if (i != -1)
                    return m_Selectors[i].Value;
                return null;
            }
            set
            {
                var v = new KeyValuePair<string, SVGPropertySheet>(key, value);
                int i = m_Selectors.FindIndex(x => x.Key == key);
                if (i != -1)
                    m_Selectors[i] = v;
                else
                    m_Selectors.Add(v);
            }
        }

        public IEnumerable<string> selectors
        {
            get
            {
                foreach (var kvp in m_Selectors)
                    yield return kvp.Key;
            }
        }

        public int Count
        {
            get { return m_Selectors.Count; }
        }

        public void Clear()
        {
            m_Selectors.Clear();
        }

        public IReadOnlyList<KeyValuePair<string, SVGPropertySheet>> rules
        {
            get { return m_Selectors; }
        }

        // Unlike the indexer, this keeps an earlier rule with the same selector
        public void AddRule(string selector, SVGPropertySheet props)
        {
            m_Selectors.Add(new KeyValuePair<string, SVGPropertySheet>(selector, props));
        }
    };

    internal static class SVGStyleSheetUtils
    {
        static readonly Regex k_ImportantFlag = new Regex(@"\s*!\s*important\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static List<KeyValuePair<string, SVGPropertySheet>> ParseRules(string cssText)
        {
            var rules = new List<KeyValuePair<string, SVGPropertySheet>>();
            var tokens = Tokenize(cssText);

            var sheet = new SVGStyleSheet();
            while (ParseSelector(tokens, sheet))
            {
                rules.AddRange(sheet.rules);
                sheet.Clear();
            }

            return rules;
        }

        public static SVGPropertySheet ParseInline(string cssText)
        {
            var tokens = Tokenize(cssText);
            var props = new SVGPropertySheet();
            ParseProperties(tokens, props);
            return props;
        }

        private static bool ParseSelector(List<string> tokens, SVGStyleSheet sheet)
        {
            if (tokens.Count == 0)
                return false;

            if (PeekToken(tokens).StartsWith("@"))
            {
                SkipRule(tokens);
                return true;
            }

            var newSheet = new SVGStyleSheet();
            bool expectSelector = true;
            bool hasEmptySelector = false;
            while (PeekToken(tokens) != "" && PeekToken(tokens) != "{")
            {
                if (PeekToken(tokens) == ",")
                {
                    hasEmptySelector |= expectSelector;
                    expectSelector = true;
                    PopToken(tokens);
                    continue;
                }

                var selectorName = PopToken(tokens);

                while (PeekToken(tokens) != "" && PeekToken(tokens) != "," && PeekToken(tokens) != "{")
                    selectorName += " " + PopToken(tokens);

                newSheet[selectorName] = new SVGPropertySheet();
                expectSelector = false;
            }

            // An empty selector invalidates the whole rule, which is skipped without affecting the following rules
            if ((expectSelector || hasEmptySelector) && PeekToken(tokens) == "{")
            {
                SkipRule(tokens);
                return true;
            }

            var sep = PopToken(tokens);
            if (sep != "{")
            {
                Debug.LogError("Invalid CSS selector opening bracket: \"" + sep + "\"");
                return false;
            }

            var props = new SVGPropertySheet();
            ParseProperties(tokens, props);

            // Transfer properties to the new selectors
            foreach (var key in newSheet.selectors)
                sheet[key] = CopyProperties(props);
            
            sep = PopToken(tokens);
            if (sep != "}")
            {
                Debug.LogError("Invalid CSS selector closing bracket: \"" + sep + "\"");
                return false;
            }
            
            return true;
        }

        // Skips an unsupported at-rule (@import, @media, @font-face...) or an invalid rule
        private static void SkipRule(List<string> tokens)
        {
            int depth = 0;
            int parenDepth = 0;
            while (tokens.Count > 0)
            {
                var token = PopToken(tokens);
                if (token == "(")
                    ++parenDepth;
                else if (token == ")")
                    parenDepth = Math.Max(0, parenDepth - 1);
                else if (parenDepth > 0)
                    continue; // Semicolons and braces inside url(...) or quoted values don't end the rule
                else if (token == ";" && depth == 0)
                    return;
                else if (token == "{")
                    ++depth;
                else if (token == "}" && --depth <= 0)
                    return;
            }
        }

        private static SVGPropertySheet CopyProperties(SVGPropertySheet props)
        {
            var newProps = new SVGPropertySheet();
            foreach (var v in props)
                newProps[v.Key] = v.Value;
            return newProps;
        }

        private static bool ParseProperties(List<string> tokens, SVGPropertySheet props)
        {
            string name;
            string value;
            while (ParseProperty(tokens, out name, out value))
            {
                if (value.Length > 0)
                    props[name] = value;
                while (PeekToken(tokens) == ";")
                    PopToken(tokens);
            }
            return true;
        }

        private static bool ParseProperty(List<string> tokens, out string name, out string value)
        {
            name = null;
            value = null;

            if (PeekToken(tokens) == "" || PeekToken(tokens) == "}")
                return false;

            name = PopToken(tokens);

            var sep = PopToken(tokens);
            if (sep != ":")
            {
                Debug.LogError("Invalid CSS property separator: \"" + sep + "\"");
                return false;
            }

            value = "";
            while (PeekToken(tokens) != "" && PeekToken(tokens) != ";" && PeekToken(tokens) != "}")
            {
                value = (value == "") ? PopToken(tokens) : value + " " + PopToken(tokens);
                if (PeekToken(tokens) == "(")
                    value += ParseParenValue(tokens);
            }

            value = k_ImportantFlag.Replace(value, "");
            return true;
        }

        private static string ParseParenValue(List<string> tokens)
        {
            var opening = PopToken(tokens);
            if (opening != "(")
            {
                Debug.LogError("Invaid CSS value opening");
                return "";
            }

            var value = opening;
            while (PeekToken(tokens) != "" && PeekToken(tokens) != ")")
                value += PopToken(tokens);
            
            if (PeekToken(tokens) != ")")
            {
                Debug.LogError("Invaid CSS value closing");
                return "";
            }

            value += PopToken(tokens);
            return value;
        }

        /// <summary>Breaks a CSS input into tokens</summary>
        /// <param name="cssText">The CSS text</param>
        /// <returns>A list of tokens</returns>
        public static List<string> Tokenize(string cssText)
        {
            var tokens = new List<string>();

            cssText = cssText.Replace(System.Environment.NewLine, ""); // Remove newlines
            cssText = Regex.Replace(cssText, @"/\*.*?\*/", ""); // Remove CSS comments
            cssText = Regex.Replace(cssText, @"<!--.*?-->", ""); // Remove XML comments

            int from = 0;
            int to = 0;

            while (from < cssText.Length)
            {
                while (from < cssText.Length && IsWhitespace(cssText[from]))
                    ++from;

                to = from;

                while (to < cssText.Length && !IsSeparator(cssText[to]))
                    ++to;

                if (from == to)
                {
                    if (from < cssText.Length)
                        tokens.Add(cssText[from].ToString());
                    ++to;
                }
                else
                {
                    tokens.Add(cssText.Substring(from, to-from));
                }

                from = to;
            }
            
            return tokens;
        }

        private static string PeekToken(List<string> tokens)
        {
            if (tokens.Count == 0)
                return "";
            return tokens[0];
        }

        private static string PopToken(List<string> tokens)
        {
            if (tokens.Count == 0)
                return "";
            var tok = tokens[0];
            tokens.RemoveAt(0);
            return tok;
        }

        private static bool IsSeparator(char ch)
        {
            return IsWhitespace(ch) || ch == ';' || ch == ':' || ch == '{' || ch == '}' || ch == '(' || ch == ')' || ch == ',';
        }

        private static bool IsWhitespace(char ch)
        {
            return ch == ' ' || ch == '\n' || ch == '\t';
        }
    }
} // namespace
