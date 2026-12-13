namespace Gedcom.Vector.Conversion;

/// <summary>
/// The enumeration words the conversion respells (Ruling 12): 5.5.1 writes them in lower case (<c>aka</c>, <c>birth</c>,
/// <c>photo</c>), 7.0 in upper case. The words are those of the 5.5.1 and 7.0 enumeration tables, matched
/// case-insensitively; the 7.0 words 5.5.1 lacks are listed apart.
/// </summary>
internal static class EnumSpellingTable
{
    /// <summary>The 5.5.1 <c>NAME.TYPE</c> words.</summary>
    public static readonly string[] NameTypes = ["aka", "birth", "immigrant", "maiden", "married"];

    /// <summary>The 7.0 <c>NAME.TYPE</c> words 5.5.1 lacks (besides <c>OTHER</c>).</summary>
    public static readonly string[] NameTypes70Only = ["professional"];

    /// <summary>The 5.5.1 <c>PEDI</c> words.</summary>
    public static readonly string[] Pedigrees = ["adopted", "birth", "foster", "sealing"];

    /// <summary>The 5.5.1 <c>MEDI</c> and <c>FORM.TYPE</c> words.</summary>
    public static readonly string[] Media =
    [
        "audio", "book", "card", "electronic", "fiche", "film", "magazine", "manuscript", "map", "newspaper", "photo", "tombstone", "video",
    ];

    /// <summary>The <c>RESN</c> words, the same in both versions, from the strongest restriction to the weakest.</summary>
    public static readonly string[] Restrictions = ["confidential", "privacy", "locked"];

    /// <summary>The event <c>ROLE</c> words 5.5.1 has (upper case in both versions).</summary>
    public static readonly string[] EventRoles = ["CHIL", "HUSB", "WIFE", "MOTH", "FATH", "SPOU"];

    /// <summary>The 7.0 <c>ROLE</c> words 5.5.1 lacks (besides <c>OTHER</c>).</summary>
    public static readonly string[] EventRoles70Only =
    [
        "CLERGY", "FRIEND", "GODP", "MULTIPLE", "NGHBR", "OFFICIATOR", "PARENT", "WITN",
    ];

    /// <summary>The word of <paramref name="words"/> that <paramref name="value"/> spells, in any case, or null.</summary>
    public static string? Find(string[] words, string? value)
    {
        if (value is null)
        {
            return null;
        }

        foreach (var word in words)
        {
            if (string.Equals(word, value, StringComparison.OrdinalIgnoreCase))
            {
                return word;
            }
        }

        return null;
    }
}
