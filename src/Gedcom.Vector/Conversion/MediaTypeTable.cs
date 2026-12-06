namespace Gedcom.Vector.Conversion;

/// <summary>
/// The 5.5.1 <c>FORM</c> words and their 7.0 media types (Ruling 12). Any other word <c>w</c> becomes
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

        foreach (var (word, type) in Known)
        {
            if (string.Equals(word, value, StringComparison.OrdinalIgnoreCase))
            {
                return type;
            }
        }

        return ApplicationPrefix + value.ToLowerInvariant();
    }

    /// <summary>Returns the 5.5.1 <c>FORM</c> word of a 7.0 media type, or null to leave the value as it is.</summary>
    public static string? To551(string? value)
    {
        if (string.IsNullOrEmpty(value) || !value.Contains('/', StringComparison.Ordinal))
        {
            return null;
        }

        foreach (var (word, type) in Known)
        {
            if (string.Equals(type, value, StringComparison.OrdinalIgnoreCase))
            {
                return word;
            }
        }

        if (value.StartsWith(ApplicationPrefix, StringComparison.OrdinalIgnoreCase) && IsWord(value[ApplicationPrefix.Length..]))
        {
            return value[ApplicationPrefix.Length..].ToLowerInvariant();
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
