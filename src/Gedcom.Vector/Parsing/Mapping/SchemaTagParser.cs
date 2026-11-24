namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The one rule for a 7.0 <c>SCHMA.TAG</c> payload, <c>_TAG uri</c>, shared by the reader (which resolves extension tag
/// URIs while reading, first definition of a tag wins) and the header map (which keeps every well-formed definition in
/// <c>Header.Schema</c>, duplicates included, and keeps a <c>SCHMA</c> with a malformed one whole).
/// </summary>
internal static class SchemaTagParser
{
    /// <summary>
    /// Splits <paramref name="value"/> at its first space into a tag and a URI. Well-formed means a tag of at least two
    /// characters starting with <c>_</c> and a non-empty URI once trimmed.
    /// </summary>
    /// <param name="value">The <c>TAG</c> payload.</param>
    /// <param name="tag">The tag, or empty when malformed.</param>
    /// <param name="uri">The trimmed URI, or empty when malformed.</param>
    /// <returns>Whether the payload is well-formed.</returns>
    internal static bool TryParse(string? value, out string tag, out string uri)
    {
        tag = uri = "";
        if (value is null)
        {
            return false;
        }

        var space = value.IndexOf(' ', StringComparison.Ordinal);
        if (space <= 1 || value[0] != '_')
        {
            return false;
        }

        var rest = value.AsSpan(space + 1).Trim();
        if (rest.IsEmpty)
        {
            return false;
        }

        tag = value[..space];
        uri = rest.ToString();
        return true;
    }
}
