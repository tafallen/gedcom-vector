namespace Gedcom.Vector.Conversion;

/// <summary>
/// The 5.5.1 <c>FORM</c> words, and the common <c>png</c> and <c>pdf</c>, which 5.5.1 does not list, with their 7.0 media
/// types (Ruling 12). Any other word <c>w</c> becomes
/// <c>application/x-w</c>, and a value that already contains <c>/</c> is kept; the reverse uses the same table, and an
/// unknown media type is kept as written.
/// </summary>
internal static class MediaTypeTable
{
    private const string ApplicationPrefix = "application/x-";

    // The first word listed for a media type is the one written going back.
    private static readonly (string Word, string Type)[] Known =
    [
        ("bmp", "image/bmp"),
        ("gif", "image/gif"),
        ("jpg", "image/jpeg"),
        ("jpeg", "image/jpeg"),
        ("tif", "image/tiff"),
        ("tiff", "image/tiff"),
        ("png", "image/png"),
        ("pdf", "application/pdf"),
        ("wav", "audio/wav"),
        ("pcx", "image/vnd.zbrush.pcx"),
        ("ole", "application/x-ole"),
    ];

    /// <summary>Returns the 7.0 media type of a 5.5.1 <c>FORM</c> word, or null to leave the value as it is.</summary>
    public static string? To70(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Contains('/', StringComparison.Ordinal) || !IsWord(value))
        {
            return null;
        }

        return FindType(value) ?? ApplicationPrefix + value.ToLowerInvariant();
    }

    /// <summary>Returns the 5.5.1 <c>FORM</c> word of a 7.0 media type, or null to leave the value as it is.</summary>
    public static string? To551(string? value)
    {
        if (string.IsNullOrEmpty(value) || !value.Contains('/', StringComparison.Ordinal))
        {
            return null;
        }

        if (FindWord(value) is { } known)
        {
            return known;
        }

        if (value.StartsWith(ApplicationPrefix, StringComparison.OrdinalIgnoreCase) && IsWord(value[ApplicationPrefix.Length..]))
        {
            return value[ApplicationPrefix.Length..].ToLowerInvariant();
        }

        return null;
    }

    /// <summary>Returns the media type the table lists for <paramref name="word"/> (any case), or null when it lists none.</summary>
    public static string? FindType(string word)
    {
        foreach (var (known, type) in Known)
        {
            if (string.Equals(known, word, StringComparison.OrdinalIgnoreCase))
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the first word the table lists for <paramref name="type"/> (any case), or null when it lists none.</summary>
    public static string? FindWord(string type)
    {
        foreach (var (word, known) in Known)
        {
            if (string.Equals(known, type, StringComparison.OrdinalIgnoreCase))
            {
                return word;
            }
        }

        return null;
    }

    private static bool IsWord(string value)
    {
        foreach (var c in value)
        {
            if (!char.IsAsciiLetterOrDigit(c))
            {
                return false;
            }
        }

        return value.Length > 0;
    }
}
