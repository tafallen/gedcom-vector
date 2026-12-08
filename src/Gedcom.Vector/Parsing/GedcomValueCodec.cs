namespace Gedcom.Vector.Parsing;

/// <summary>Recognises and converts raw GEDCOM line values.</summary>
internal static class GedcomValueCodec
{
    /// <summary>The 7.0 pointer to no record.</summary>
    public const string VoidPointer = "@VOID@";

    /// <summary>
    /// True when <paramref name="raw"/> is a pointer such as <c>@I1@</c> or <c>@VOID@</c>: it starts and ends with
    /// <c>@</c>, is at least 3 characters, its second character is neither <c>@</c> nor <c>#</c>, and it contains no
    /// other <c>@</c> and no whitespace.
    /// </summary>
    public static bool IsPointer(ReadOnlySpan<char> raw)
    {
        if (raw.Length < 3 || raw[0] != '@' || raw[^1] != '@' || raw[1] is '@' or '#')
        {
            return false;
        }

        foreach (var c in raw[1..^1])
        {
            if (c == '@' || char.IsWhiteSpace(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// True when GEDCOM 7.0 allows <paramref name="xref"/> as a pointer: only <c>A</c> to <c>Z</c>, digits and <c>_</c>, and
    /// at least one of them, between <c>@</c> signs. Such a value is always <see cref="IsPointer"/>.
    /// </summary>
    public static bool IsXref70(ReadOnlySpan<char> xref)
    {
        if (xref.Length < 3 || xref[0] != '@' || xref[^1] != '@')
        {
            return false;
        }

        foreach (var c in xref[1..^1])
        {
            if (!IsXrefCharacter70(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when GEDCOM 7.0 allows <paramref name="xref"/> as the xref of a record: <see cref="IsXref70"/>, and not <c>@VOID@</c>.</summary>
    public static bool IsRecordXref70(string xref) => IsXref70(xref) && xref != VoidPointer;

    /// <summary>True when GEDCOM 7.0 allows <paramref name="c"/> between the <c>@</c> signs of an xref.</summary>
    public static bool IsXrefCharacter70(char c) => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_';

    /// <summary>
    /// Removes the escape from a raw value: a value starting with <c>@@</c> loses its first <c>@</c>. Nothing else is
    /// rewritten, so mid-value <c>@@</c>, 5.5.1 escapes such as <c>@#DJULIAN@</c> and pointers stay verbatim. In 5.5.1 a
    /// value starting <c>@@#</c> is also left unchanged, so literal text <c>@@#DJULIAN@</c> stays distinct from the
    /// calendar escape <c>@#DJULIAN@</c>; in 7.0 it decodes like any other <c>@@</c> value.
    /// </summary>
    public static string? Decode(string? raw, GedcomSpecVersion version) =>
        raw is not null && !DecodeLeavesUnchanged(raw, version) && raw.StartsWith("@@", StringComparison.Ordinal) ? raw[1..] : raw;

    /// <summary>
    /// The per-line form of <see cref="Decode"/> for a <c>CONT</c> or <c>CONC</c> line value: a segment starting with
    /// <c>@@</c> loses its first <c>@</c>, except a 5.5.1 segment starting <c>@@#</c>, which stays unchanged. Every line
    /// value is escaped on its own, so each continuation line is decoded on its own too.
    /// </summary>
    public static ReadOnlySpan<char> DecodeSegment(ReadOnlySpan<char> raw, GedcomSpecVersion version) =>
        !DecodeLeavesUnchanged(raw, version) && raw.StartsWith("@@", StringComparison.Ordinal) ? raw[1..] : raw;

    private static bool DecodeLeavesUnchanged(ReadOnlySpan<char> raw, GedcomSpecVersion version) =>
        version == GedcomSpecVersion.Gedcom551 && raw.StartsWith("@@#", StringComparison.Ordinal);

    /// <summary>
    /// The inverse of <see cref="Decode"/>: a non-pointer value starting with <c>@</c> gains a leading <c>@</c>, except
    /// a 5.5.1 value starting <c>@#</c> (an escape sequence such as a calendar escape) or <c>@@#</c> (literal text kept
    /// distinct from one), which stays verbatim.
    /// </summary>
    public static string? Encode(string? value, bool isPointer, GedcomSpecVersion version) =>
        value is not null && NeedsEscape(value, isPointer, version) ? "@" + value : value;

    /// <summary>
    /// True when the line value <paramref name="value"/> (the first line of a value, or one continuation segment)
    /// must gain a leading <c>@</c> when written; see <see cref="Encode"/>.
    /// </summary>
    public static bool NeedsEscape(ReadOnlySpan<char> value, bool isPointer, GedcomSpecVersion version) =>
        !isPointer
        && value.StartsWith('@')
        && !(version == GedcomSpecVersion.Gedcom551 && (value.StartsWith("@#", StringComparison.Ordinal) || value.StartsWith("@@#", StringComparison.Ordinal)));
}
