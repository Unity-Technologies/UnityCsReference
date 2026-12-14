// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

// 
// Copyright SmartFormat Project maintainers and contributors.
// Licensed under the MIT license.

using System;
using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;

namespace Unity.SmartStrings.Utilities;

#pragma warning disable S3776 // disable sonar cognitive complexity warnings
#pragma warning disable S3358 // disable sonar ternary operations warnings

/// <summary>
/// Maps two-letter ISO language codes to their pluralization rules.
/// <see cref="PluralRules"/> are used by extensions like <c>TimeFormatter</c> and <c>PluralLocalizationFormatter</c>.
/// </summary>
public static partial class PluralRules
{
    // Built-in rules, never mutated; IsoLangToDelegate and RestoreDefault copy from it.
    [NoAutoStaticsCleanup]
    static readonly Dictionary<string, PluralRuleDelegate> k_DefaultLangToDelegate =
        new() {
            // Singular
            { "az", Singular }, // Azerbaijani
            { "bm", Singular }, // Bambara
            { "bo", Singular }, // Tibetan
            { "dz", Singular }, // Dzongkha
            { "fa", Singular }, // Persian
            { "hu", Singular }, // Hungarian
            { "id", Singular }, // Indonesian
            { "ig", Singular }, // Igbo
            { "ii", Singular }, // Sichuan Yi
            { "ja", Singular }, // Japanese
            { "jv", Singular }, // Javanese
            { "ka", Singular }, // Georgian
            { "kde", Singular }, // Makonde
            { "kea", Singular }, // Kabuverdianu
            { "km", Singular }, // Khmer
            { "kn", Singular }, // Kannada
            { "ko", Singular }, // Korean
            { "ms", Singular }, // Malay
            { "my", Singular }, // Burmese
            { "root", Singular }, // Root (?)
            { "sah", Singular }, // Sakha
            { "ses", Singular }, // Koyraboro Senni
            { "sg", Singular }, // Sango
            { "th", Singular }, // Thai
            { "to", Singular }, // Tonga
            { "vi", Singular }, // Vietnamese
            { "wo", Singular }, // Wolof
            { "yo", Singular }, // Yoruba
            { "zh", Singular }, // Chinese
            // Dual: one (n == 1), other
            { "af", DualOneOther }, // Afrikaans
            { "bem", DualOneOther }, // Bembda
            { "bg", DualOneOther }, // Bulgarian
            { "bn", DualOneOther }, // Bengali
            { "brx", DualOneOther }, // Bodo
            { "ca", DualOneOther }, // Catalan
            { "cgg", DualOneOther }, // Chiga
            { "chr", DualOneOther }, // Cherokee
            { "da", DualOneOther }, // Danish
            { "de", DualOneOther }, // German
            { "dv", DualOneOther }, // Divehi
            { "ee", DualOneOther }, // Ewe
            { "el", DualOneOther }, // Greek
            { "en", DualOneOther }, // English
            { "eo", DualOneOther }, // Esperanto
            { "es", DualOneOther }, // Spanish
            { "et", DualOneOther }, // Estonian
            { "eu", DualOneOther }, // Basque
            { "fi", DualOneOther }, // Finnish
            { "fo", DualOneOther }, // Faroese
            { "fur", DualOneOther }, // Friulian
            { "fy", DualOneOther }, // Western Frisian
            { "gl", DualOneOther }, // Galician
            { "gsw", DualOneOther }, // Swiss German
            { "gu", DualOneOther }, // Gujarati
            { "ha", DualOneOther }, // Hausa
            { "haw", DualOneOther }, // Hawaiian
            { "he", DualOneOther }, // Hebrew
            { "is", Icelandic }, // Icelandic
            { "it", DualOneOther }, // Italian
            { "kk", DualOneOther }, // Kazakh
            { "kl", DualOneOther }, // Kalaallisut
            { "ku", DualOneOther }, // Kurdish
            { "lb", DualOneOther }, // Luxembourgish
            { "lg", DualOneOther }, // Ganda
            { "lo", DualOneOther }, // Lao
            { "mas", DualOneOther }, // Masai
            { "ml", DualOneOther }, // Malayalam
            { "mn", DualOneOther }, // Mongolian
            { "mr", DualOneOther }, // Marathi
            { "nah", DualOneOther }, // Nahuatl
            { "nb", DualOneOther }, // Norwegian Bokmål
            { "ne", DualOneOther }, // Nepali
            { "nl", DualOneOther }, // Dutch
            { "nn", DualOneOther }, // Norwegian Nynorsk
            { "no", DualOneOther }, // Norwegian
            { "nyn", DualOneOther }, // Nyankole
            { "om", DualOneOther }, // Oromo
            { "or", DualOneOther }, // Oriya
            { "pa", DualOneOther }, // Punjabi
            { "pap", DualOneOther }, // Papiamento
            { "ps", DualOneOther }, // Pashto
            { "pt", DualOneOther }, // Portuguese
            { "rm", DualOneOther }, // Romansh
            { "saq", DualOneOther }, // Samburu
            { "so", DualOneOther }, // Somali
            { "sq", DualOneOther }, // Albanian
            { "ssy", DualOneOther }, // Saho
            { "sw", DualOneOther }, // Swahili
            { "sv", DualOneOther }, // Swedish
            { "syr", DualOneOther }, // Syriac
            { "ta", DualOneOther }, // Tamil
            { "te", DualOneOther }, // Telugu
            { "tk", DualOneOther }, // Turkmen
            { "tr", DualOneOther }, // Turkish
            { "ur", DualOneOther }, // Urdu
            { "wae", DualOneOther }, // Walser
            { "xog", DualOneOther }, // Soga
            { "zu", DualOneOther }, // Zulu
            // DualWithZero: one (n == 0..1), other
            { "ak", DualWithZero }, // Akan
            { "am", DualWithZero }, // Amharic
            { "bh", DualWithZero }, // Bihari
            { "fil", DualWithZero }, // Filipino
            { "guw", DualWithZero }, // Gun
            { "hi", DualWithZero }, // Hindi
            { "ln", DualWithZero }, // Lingala
            { "mg", DualWithZero }, // Malagasy
            { "nso", DualWithZero }, // Northern Sotho
            { "ti", DualWithZero }, // Tigrinya
            { "tl", DualWithZero }, // Tagalog
            { "wa", DualWithZero }, // Walloon
            // DualFromZeroToTwo: one (n == 0..2 fractionate and n != 2), other
            { "ff", DualFromZeroToTwo }, // Fulah
            { "fr", DualFromZeroToTwo }, // French
            { "kab", DualFromZeroToTwo }, // Kabyle
            // Triple: one (n == 1), two (n == 2), other
            { "ga", Irish }, // Irish
            { "iu", TripleOneTwoOther }, // Inuktitut
            { "ksh", TripleOneTwoOther }, // Colognian
            { "kw", TripleOneTwoOther }, // Cornish
            { "se", TripleOneTwoOther }, // Northern Sami
            { "sma", TripleOneTwoOther }, // Southern Sami
            { "smi", TripleOneTwoOther }, // Sami language
            { "smj", TripleOneTwoOther }, // Lule Sami
            { "smn", TripleOneTwoOther }, // Inari Sami
            { "sms", TripleOneTwoOther }, // Skolt Sami
            // Russian & Serbo-Croatian
            { "be", RussianSerboCroatian }, // Belarusian
            { "bs", RussianSerboCroatian }, // Bosnian
            { "hr", RussianSerboCroatian }, // Croatian
            { "ru", RussianSerboCroatian }, // Russian
            { "sh", RussianSerboCroatian }, // Serbo-Croatian
            { "sr", RussianSerboCroatian }, // Serbian
            { "uk", RussianSerboCroatian }, // Ukrainian
            // Unique
            // Arabic
            { "ar", Arabic },
            // Breton
            { "br", Breton },
            // Czech
            { "cs", Czech },
            // Welsh
            { "cy", Welsh },
            // Manx
            { "gv", Manx },
            // Langi
            { "lag", Langi },
            // Lithuanian
            { "lt", Lithuanian },
            // Latvian
            { "lv", Latvian },
            // Macedonian
            { "mk", Macedonian },
            // Moldavian
            { "mo", Moldavian },
            // Maltese
            { "mt", Maltese },
            // Polish
            { "pl", Polish },
            // Romanian
            { "ro", Romanian },
            // Tachelhit
            { "shi", Tachelhit },
            // Slovak
            { "sk", Slovak },
            // Slovenian
            { "sl", Slovenian },
            // Central Morocco Tamazight
            { "tzm", CentralMoroccoTamazight }
        };

    /// <summary>
    /// Mapping of each two-letter ISO language code to its <see cref="PluralRuleDelegate"/>.
    /// </summary>
    [AutoStaticsCleanupOnCodeReload] // public dictionary of delegates; drop user-added entries on reload
    public static Dictionary<string, PluralRuleDelegate> IsoLangToDelegate { get; internal set; } = new(k_DefaultLangToDelegate);

    /// <summary>
    /// Restores the built-in pluralization rule for every language.
    /// </summary>
    /// <remarks>
    /// Refills <see cref="IsoLangToDelegate"/> with only the built-in rules, which discards every rule you added or
    /// replaced. A change to <see cref="IsoLangToDelegate"/> applies to all formatting in the project, so call this
    /// method once you no longer need your custom rules, for example at the end of a test that registers one.
    /// </remarks>
    /// <example>
    /// <code source="../../../../../Modules/SmartStrings/Tests/UTFTests/SmartFormat.Samples/CustomPluralRuleExample.cs"/>
    /// </example>
    /// <seealso cref="IsoLangToDelegate"/>
    /// <seealso cref="GetPluralRule"/>
    public static void RestoreDefault()
    {
        IsoLangToDelegate.Clear();
        foreach (var rule in k_DefaultLangToDelegate)
            IsoLangToDelegate.Add(rule.Key, rule.Value);
    }

    static PluralRuleDelegate Unsigned(PluralRuleDelegate rule) =>
        (value, pluralWordsCount) => rule(Math.Abs(value), pluralWordsCount);

    static PluralRuleDelegate Singular => (value, pluralWordsCount) => 0;

    static PluralRuleDelegate DualOneOther => (value, pluralWordsCount) =>
    {
        return pluralWordsCount switch {
            2 => Math.Abs(value) == 1 ? 0 : 1,
            3 => Math.Abs(value) switch {
                0 => 0,
                1 => 1,
                _ => 2
            },
            4 => value < 0 ? 0 : value == 0 ? 1 : value == 1 ? 2 : 3,
            _ => -1
        };
    }; // Dual: one (n == 1), other

    static PluralRuleDelegate DualWithZero =>
        Unsigned((value, pluralWordsCount) => value == 0 || value == 1 ? 0 : 1); // DualWithZero: one (n == 0..1), other

    static PluralRuleDelegate DualFromZeroToTwo => (value, pluralWordsCount) =>
    {
        if (pluralWordsCount == 2) return Math.Abs(value) < 2 ? 0 : 1;

        if (pluralWordsCount == 3) return GetWordsCount3Value(Math.Abs(value));

        if (pluralWordsCount == 4) return GetWordsCount4Value(value);

        return -1;
    }; // DualFromZeroToTwo: one (n == 0..2 fractionate and n != 2), other

    static int GetWordsCount3Value(decimal n)
    {
        return n switch {
            0 => 0,
            > 0 and < 2 => 1,
            _ => 2
        };
    }

    static int GetWordsCount4Value(decimal n)
    {
        return n switch {
            < 0 => 0,
            0 => 1,
            > 0 and < 2 => 2,
            _ => 3
        };
    }
    
    static PluralRuleDelegate TripleOneTwoOther => Unsigned((value, pluralWordsCount) => value == 1 ? 0 : value == 2 ? 1 : 2); // Triple: one (n == 1), two (n == 2), other
    static PluralRuleDelegate RussianSerboCroatian => Unsigned((value, pluralWordsCount) =>
        value % 10 == 1 && value % 100 != 11 ? 0 : // one
        (value % 10).Between(2, 4) && !(value % 100).Between(12, 14) ? 1 : // few
        2); // Russian & Serbo-Croatian
    static PluralRuleDelegate Arabic => Unsigned((value, pluralWordsCount) =>
        value == 0 ? 0 : // zero
        value == 1 ? 1 : // one
        value == 2 ? 2 : // two
        (value % 100).Between(3, 10) ? 3 : // few
        (value % 100).Between(11, 99) ? 4 : // many
        5); // other
    static PluralRuleDelegate Breton => Unsigned((value, pluralWordsCount) =>
        value switch
        {
            0 => 0, // zero
            1 => 1, // one
            2 => 2, // two
            3 => 3, // few
            6 => 4, // many
            _ => 5  // other
        }); 
    static PluralRuleDelegate Czech => Unsigned((value, pluralWordsCount) =>
        value == 1 ? 0 : // one
        value.Between(2, 4) ? 1 : // few
        2);
    static PluralRuleDelegate Welsh => Unsigned((value, pluralWordsCount) =>
        value switch
        {
            0 => 0, // zero
            1 => 1, // one
            2 => 2, // two
            3 => 3, // few
            6 => 4, // many
            _ => 5  // other
        });
    static PluralRuleDelegate Manx => Unsigned((value, pluralWordsCount) =>
        (value % 10).Between(1, 2) || value % 20 == 0
            ? 0
            : // one
            1);
    static PluralRuleDelegate Langi => Unsigned((value, pluralWordsCount) =>
        value == 0 ? 0 : // zero
        value is > 0 and < 2 ? 1 : // one
        2);
    static PluralRuleDelegate Lithuanian => Unsigned((value, pluralWordsCount) =>
        value % 10 == 1 && !(value % 100).Between(11, 19) ? 0 : // one
        (value % 10).Between(2, 9) && !(value % 100).Between(11, 19) ? 1 : // few
        2);
    static PluralRuleDelegate Latvian => Unsigned((value, pluralWordsCount) =>
        value % 10 == 0 || (value % 100).Between(11, 19) ? 0 : // zero
        value % 10 == 1 ? 1 : // one
        2);
    static PluralRuleDelegate Icelandic => (value, pluralWordsCount) =>
    {
        var isOne = IsIcelandicOne(Math.Abs(value));
        return pluralWordsCount switch {
            2 => isOne ? 0 : 1,
            3 => Math.Abs(value) == 0 ? 0 : isOne ? 1 : 2,
            4 => value < 0 ? 0 : value == 0 ? 1 : isOne ? 2 : 3,
            _ => -1
        };
    };
    static bool IsIcelandicOne(decimal value) => value % 10 == 1 && value % 100 != 11;
    static PluralRuleDelegate Irish => Unsigned((value, pluralWordsCount) =>
        pluralWordsCount == 5
            ? value == 1 ? 0 : // one
              value == 2 ? 1 : // two
              value.Between(3, 6) ? 2 : // few
              value.Between(7, 10) ? 3 : // many
              4
            : value == 1 ? 0 : value == 2 ? 1 : 2);
    static PluralRuleDelegate Macedonian => Unsigned((value, pluralWordsCount) =>
        value % 10 == 1 && value % 100 != 11
            ? 0
            : // one
            1);
    static PluralRuleDelegate Moldavian => Unsigned((value, pluralWordsCount) =>
        value == 1 ? 0 : // one
        value == 0 || value != 1 && (value % 100).Between(1, 19) ? 1 : // few
        2);
    static PluralRuleDelegate Maltese => Unsigned((value, pluralWordsCount) =>
        value == 1 ? 0 : // one
        value == 0 || (value % 100).Between(2, 10) ? 1 : // few
        (value % 100).Between(11, 19) ? 2 : // many
        3);
    static PluralRuleDelegate Polish => Unsigned((value, pluralWordsCount) =>
        value == 1 ? 0 : // one
        (value % 10).Between(2, 4) && !(value % 100).Between(12, 14) ? 1 : // few
        (value % 10).Between(0, 1) || (value % 10).Between(5, 9) || (value % 100).Between(12, 14) ? 2 : // many
        3);
    static PluralRuleDelegate Romanian => Unsigned((value, pluralWordsCount) =>
        value == 1 ? 0 : // one
        value == 0 || (value % 100).Between(1, 19) ? 1 : // few
        2);
    static PluralRuleDelegate Tachelhit => Unsigned((value, pluralWordsCount) =>
        value >= 0 && value <= 1 ? 0 : // one
        value.Between(2, 10) ? 1 : // few
        2);
    static PluralRuleDelegate Slovak => Unsigned((value, pluralWordsCount) =>
        value == 1 ? 0 : // one
        value.Between(2, 4) ? 1 : // few
        2);
    static PluralRuleDelegate Slovenian => Unsigned((value, pluralWordsCount) =>
        value % 100 == 1 ? 0 : // one
        value % 100 == 2 ? 1 : // two
        (value % 100).Between(3, 4) ? 2 : // few
        3);
    static PluralRuleDelegate CentralMoroccoTamazight => Unsigned((value, pluralWordsCount) =>
        value.Between(0, 1) || value.Between(11, 99)
            ? 0
            : // one
            1);

    /// <summary>
    /// Determines which singular or plural word to use for a given quantity.
    /// This allows each language to define its own behavior for singular or plural words.
    /// </summary>
    /// <param name="value">The value referenced by the singular or plural words.</param>
    /// <param name="pluralWordsCount">The number of plural words available.</param>
    /// <returns>The zero-based index of the plural word to use.</returns>
    public delegate int PluralRuleDelegate(decimal value, int pluralWordsCount);
    
    /// <summary>Gets the pluralization rule for the specified language code.</summary>
    /// <param name="twoLetterIsoLanguageName">The language code in two-letter ISO-639 format.</param>
    /// <returns>The <see cref="PluralRuleDelegate"/> that selects the plural form for the specified language.</returns>
    /// <remarks>
    /// The pluralization rules are taken from
    /// http://unicode.org/repos/cldr-tmp/trunk/diff/supplemental/language_plural_rules.html
    /// </remarks>
    public static PluralRuleDelegate GetPluralRule(string twoLetterIsoLanguageName)
    {
        if (twoLetterIsoLanguageName != null && IsoLangToDelegate.ContainsKey(twoLetterIsoLanguageName)) 
            return IsoLangToDelegate[twoLetterIsoLanguageName];

        throw new ArgumentException($"{nameof(IsoLangToDelegate)} not found for {twoLetterIsoLanguageName ?? "'null'"}", nameof(twoLetterIsoLanguageName));
    }

    /// <summary>
    /// Returns <see langword="true"/> if the value is inclusively between the min and max and has no fraction.
    /// </summary>
    static bool Between(this decimal value, decimal min, decimal max)
    {
        return value % 1 == 0 && value >= min && value <= max;
    }
#pragma warning restore S3358
#pragma warning restore S3776
}
