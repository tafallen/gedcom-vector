using System.Diagnostics.CodeAnalysis;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The 5.5.1 <c>LANGUAGE_ID</c> names and their BCP 47 language tags (Ruling 14): each name's ISO 639-1 code, else its
/// ISO 639-3 code. Names of a group of languages with no single code (<c>Lapp</c>, <c>Pahari</c>, <c>Prakrit</c>,
/// <c>Wendic</c>) are not in the table, so they are dropped and reported. A few 7.0 tags with no exact name map one way to the nearest name (<see cref="TryToNearest551"/>), and
/// <c>zh-yue</c> maps whole to <c>Cantonese</c>. Names match case-insensitively; a tag matches
/// on its primary language subtag only, case-insensitively, so <c>en-GB</c> gives <c>English</c>. Where two names share
/// a code (<c>Catalan</c> and <c>Catalan_Spn</c>) the tag gives the first.
/// </summary>
internal static class LanguageTable
{
    private static readonly (string Name, string Tag)[] Entries =
    [
        ("Afrikaans", "af"),
        ("Albanian", "sq"),
        ("Amharic", "am"),
        ("Anglo-Saxon", "ang"),
        ("Arabic", "ar"),
        ("Armenian", "hy"),
        ("Assamese", "as"),
        ("Belorusian", "be"),
        ("Bengali", "bn"),
        ("Braj", "bra"),
        ("Bulgarian", "bg"),
        ("Burmese", "my"),
        ("Cantonese", "yue"),
        ("Catalan", "ca"),
        ("Catalan_Spn", "ca"),
        ("Church-Slavic", "cu"),
        ("Czech", "cs"),
        ("Danish", "da"),
        ("Dogri", "doi"),
        ("Dutch", "nl"),
        ("English", "en"),
        ("Esperanto", "eo"),
        ("Estonian", "et"),
        ("Faroese", "fo"),
        ("Finnish", "fi"),
        ("French", "fr"),
        ("Georgian", "ka"),
        ("German", "de"),
        ("Greek", "el"),
        ("Gujarati", "gu"),
        ("Hawaiian", "haw"),
        ("Hebrew", "he"),
        ("Hindi", "hi"),
        ("Hungarian", "hu"),
        ("Icelandic", "is"),
        ("Indonesian", "id"),
        ("Italian", "it"),
        ("Japanese", "ja"),
        ("Kannada", "kn"),
        ("Khmer", "km"),
        ("Konkani", "kok"),
        ("Korean", "ko"),
        ("Lahnda", "lah"),
        ("Lao", "lo"),
        ("Latvian", "lv"),
        ("Lithuanian", "lt"),
        ("Macedonian", "mk"),
        ("Maithili", "mai"),
        ("Malayalam", "ml"),
        ("Mandrin", "cmn"),
        ("Manipuri", "mni"),
        ("Marathi", "mr"),
        ("Mewari", "mtr"),
        ("Navaho", "nv"),
        ("Nepali", "ne"),
        ("Norwegian", "no"),
        ("Oriya", "or"),
        ("Pali", "pi"),
        ("Panjabi", "pa"),
        ("Persian", "fa"),
        ("Polish", "pl"),
        ("Portuguese", "pt"),
        ("Pusto", "ps"),
        ("Rajasthani", "raj"),
        ("Romanian", "ro"),
        ("Russian", "ru"),
        ("Sanskrit", "sa"),
        ("Serb", "sr"),
        ("Serbo_Croa", "hbs"),
        ("Slovak", "sk"),
        ("Slovene", "sl"),
        ("Spanish", "es"),
        ("Swedish", "sv"),
        ("Tagalog", "tl"),
        ("Tamil", "ta"),
        ("Telugu", "te"),
        ("Thai", "th"),
        ("Tibetan", "bo"),
        ("Turkish", "tr"),
        ("Ukrainian", "uk"),
        ("Urdu", "ur"),
        ("Vietnamese", "vi"),
        ("Yiddish", "yi"),
    ];

    // Whole 7.0 tags matched before the primary subtag, one-way: zh-yue is Cantonese, not the Mandrin that zh gives.
    private static readonly Dictionary<string, string> NameByWholeTag = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zh-yue"] = "Cantonese",
        ["yue"] = "Cantonese",
    };

    // 7.0 tags with no exact 5.5.1 name and the nearest name (Ruling 14): one-way and approximate.
    private static readonly Dictionary<string, string> NearestNameByTag = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zh"] = "Mandrin",
        ["nb"] = "Norwegian",
        ["nn"] = "Norwegian",
        ["hr"] = "Serbo_Croa",
        ["bs"] = "Serbo_Croa",
    };

    private static readonly Dictionary<string, string> TagByName = IndexByName();

    private static readonly Dictionary<string, string> NameByTag = IndexByTag();

    /// <summary>Gets the table's names with their tags, in alphabetical order of name.</summary>
    internal static IReadOnlyList<(string Name, string Tag)> All => Entries;

    /// <summary>Returns the BCP 47 tag for the 5.5.1 language name <paramref name="name"/> (any case), if the table has it.</summary>
    public static bool TryToBcp47(string? name, [NotNullWhen(true)] out string? tag)
    {
        tag = null;
        return name is not null && TagByName.TryGetValue(name.Trim(), out tag);
    }

    /// <summary>
    /// Returns the 5.5.1 language name for the BCP 47 tag <paramref name="tag"/>, if the table has it: a whole tag with
    /// its own name (<c>zh-yue</c> and <c>yue</c> give <c>Cantonese</c>) first, else its primary language subtag; any case.
    /// </summary>
    public static bool TryTo551(string? tag, [NotNullWhen(true)] out string? name)
    {
        name = null;
        if (tag is null)
        {
            return false;
        }

        return NameByWholeTag.TryGetValue(tag.Trim(), out name) || NameByTag.TryGetValue(PrimarySubtag(tag), out name);
    }

    /// <summary>
    /// Returns the nearest 5.5.1 language name for a 7.0 tag with no exact name (<c>zh</c> gives <c>Mandrin</c>, <c>nb</c>
    /// and <c>nn</c> <c>Norwegian</c>, <c>hr</c> and <c>bs</c> <c>Serbo_Croa</c>), matched on its primary language subtag
    /// (any case). <paramref name="primary"/> is that subtag in lower case, one of the five. The mapping is one-way.
    /// </summary>
    public static bool TryToNearest551(string? tag, [NotNullWhen(true)] out string? name, [NotNullWhen(true)] out string? primary)
    {
        name = null;
        primary = null;
        if (tag is null || !NearestNameByTag.TryGetValue(PrimarySubtag(tag), out name))
        {
            return false;
        }

        primary = PrimarySubtag(tag).ToLowerInvariant();
        return true;
    }

    private static string PrimarySubtag(string tag)
    {
        var trimmed = tag.Trim();
        var dash = trimmed.IndexOf('-', StringComparison.Ordinal);
        return dash < 0 ? trimmed : trimmed[..dash];
    }

    private static Dictionary<string, string> IndexByName()
    {
        var byName = new Dictionary<string, string>(Entries.Length, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, tag) in Entries)
        {
            byName.Add(name, tag);
        }

        return byName;
    }

    private static Dictionary<string, string> IndexByTag()
    {
        var byTag = new Dictionary<string, string>(Entries.Length, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, tag) in Entries)
        {
            byTag.TryAdd(tag, name);
        }

        return byTag;
    }
}
