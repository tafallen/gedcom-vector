namespace Gedcom.Vector.Parsing;

/// <summary>The shape of a tokenized GEDCOM line.</summary>
internal enum GedcomLineKind
{
    /// <summary>Level, optional xref, tag and optional value were found.</summary>
    Structure,

    /// <summary>The line is empty or only spaces and tabs.</summary>
    Blank,

    /// <summary>The line does not start with a level.</summary>
    NoLevel,

    /// <summary>A level was found but no tag follows it.</summary>
    NoTag,
}

/// <summary>
/// One tokenized GEDCOM line. All spans point into the tokenized input. For <see cref="GedcomLineKind.NoTag"/>
/// the level and xref are filled in as far as they were found.
/// </summary>
internal readonly ref struct GedcomLine
{
    public GedcomLine(
        GedcomLineKind kind,
        ReadOnlySpan<char> text,
        bool hadLeadingWhitespace,
        int level = 0,
        ReadOnlySpan<char> xref = default,
        ReadOnlySpan<char> tag = default,
        ReadOnlySpan<char> value = default,
        bool hasValue = false,
        bool xrefMalformed = false,
        bool tagInvalid = false,
        bool extraDelimiter = false,
        bool xrefHasSpaces = false)
    {
        Kind = kind;
        Text = text;
        HadLeadingWhitespace = hadLeadingWhitespace;
        Level = level;
        Xref = xref;
        Tag = tag;
        Value = value;
        HasValue = hasValue;
        XrefMalformed = xrefMalformed;
        TagInvalid = tagInvalid;
        ExtraDelimiter = extraDelimiter;
        XrefHasSpaces = xrefHasSpaces;
    }

    public GedcomLineKind Kind { get; }

    /// <summary>The whole input line after leading whitespace is skipped.</summary>
    public ReadOnlySpan<char> Text { get; }

    public bool HadLeadingWhitespace { get; }

    public int Level { get; }

    public ReadOnlySpan<char> Xref { get; }

    public ReadOnlySpan<char> Tag { get; }

    public ReadOnlySpan<char> Value { get; }

    public bool HasValue { get; }

    public bool XrefMalformed { get; }

    public bool TagInvalid { get; }

    /// <summary>More than one space separated the level, xref or tag from the token after it.</summary>
    public bool ExtraDelimiter { get; }

    /// <summary>The xref is a well-formed one with spaces in it (<see cref="GedcomValueCodec.SpacedXrefLength"/>).</summary>
    public bool XrefHasSpaces { get; }
}

/// <summary>
/// Splits a GEDCOM line into level, xref, tag and value with span operations only. Raises no diagnostics. A run of
/// spaces between level and xref, xref and tag, or level and tag counts as one delimiter (flagged as
/// <see cref="GedcomLine.ExtraDelimiter"/>). An xref ends at the first space. Only on a level-0 line where a tag
/// follows it (<see cref="CanFollowSpacedXref"/>) can it be one with spaces in it (<see cref="GedcomValueCodec.SpacedXrefLength"/>): 5.5.1 allows it, and the
/// version is not known here. The value starts after exactly one space following the tag, so its own leading spaces are
/// kept. Most lines are plain and take a short path (<see cref="TryTokenizePlain"/>), which may only take a line that
/// <see cref="TokenizeFull"/> reads the same way.
/// </summary>
internal static class GedcomLineTokenizer
{
    private const int MaxLevelDigits = 3;

    // The shortest tag that need not be a standard or an extension one. A shorter word, such as I, is more likely one of a text.
    private const int MinOtherTagLength = 3;

    public static GedcomLine Tokenize(ReadOnlySpan<char> line) =>
        TryTokenizePlain(line, out var plain) ? plain : TokenizeFull(line);

    /// <summary>
    /// Reads a plain line: one digit, one space, a valid tag, then the end of the line or a space and the value. False,
    /// with no result, for any other line.
    /// </summary>
    internal static bool TryTokenizePlain(ReadOnlySpan<char> line, out GedcomLine result)
    {
        result = default;
        if (line.Length < 3 || !char.IsAsciiDigit(line[0]) || line[1] != ' ')
        {
            return false;
        }

        var end = 2;
        while (end < line.Length && IsTagCharacter(line[end]))
        {
            end++;
        }

        if (end == 2 || (end < line.Length && line[end] != ' '))
        {
            return false;
        }

        var value = end < line.Length ? line[(end + 1)..] : default;
        result = new GedcomLine(
            GedcomLineKind.Structure,
            line,
            hadLeadingWhitespace: false,
            line[0] - '0',
            tag: line[2..end],
            value: value,
            hasValue: !value.IsEmpty);
        return true;
    }

    /// <summary>Reads any line, plain or not.</summary>
    internal static GedcomLine TokenizeFull(ReadOnlySpan<char> line)
    {
        var start = 0;
        while (start < line.Length && line[start] is ' ' or '\t')
        {
            start++;
        }

        var hadLeading = start > 0;
        var text = line[start..];
        if (text.IsEmpty)
        {
            return new GedcomLine(GedcomLineKind.Blank, text, hadLeading);
        }

        var digits = 0;
        while (digits < text.Length && char.IsAsciiDigit(text[digits]))
        {
            digits++;
        }

        if (digits is 0 or > MaxLevelDigits || (digits < text.Length && text[digits] != ' '))
        {
            return new GedcomLine(GedcomLineKind.NoLevel, text, hadLeading);
        }

        var level = 0;
        for (var i = 0; i < digits; i++)
        {
            level = (level * 10) + (text[i] - '0');
        }

        if (digits == text.Length)
        {
            return new GedcomLine(GedcomLineKind.NoTag, text, hadLeading, level);
        }

        var extraDelimiter = false;
        var rest = SkipDelimiter(text[digits..], ref extraDelimiter);
        var xref = default(ReadOnlySpan<char>);
        var xrefMalformed = false;
        var xrefHasSpaces = false;
        if (!rest.IsEmpty && rest[0] == '@')
        {
            var end = rest.IndexOf(' ');
            if (level == 0 && end > 1 && rest[end - 1] != '@' && GedcomValueCodec.SpacedXrefLength(rest) is > 0 and var spaced && StartsWithTagAfterSpacedXref(rest[spaced..]))
            {
                end = spaced;
                xrefHasSpaces = true;
            }

            xref = end < 0 ? rest : rest[..end];
            xrefMalformed = xref.Length < 3 || xref[^1] != '@' || xref[1..^1].Contains('@');
            if (end < 0)
            {
                return new GedcomLine(GedcomLineKind.NoTag, text, hadLeading, level, xref, xrefMalformed: xrefMalformed, extraDelimiter: extraDelimiter);
            }

            rest = SkipDelimiter(rest[end..], ref extraDelimiter);
        }

        var tagEnd = rest.IndexOf(' ');
        var tag = tagEnd < 0 ? rest : rest[..tagEnd];
        if (tag.IsEmpty)
        {
            return new GedcomLine(GedcomLineKind.NoTag, text, hadLeading, level, xref, xrefMalformed: xrefMalformed, extraDelimiter: extraDelimiter);
        }

        var value = tagEnd < 0 ? default : rest[(tagEnd + 1)..];
        return new GedcomLine(
            GedcomLineKind.Structure,
            text,
            hadLeading,
            level,
            xref,
            tag,
            value,
            !value.IsEmpty,
            xrefMalformed,
            !IsValidTag(tag),
            extraDelimiter,
            xrefHasSpaces);
    }

    /// <summary>True when every character of <paramref name="tag"/> is a letter A to Z in either case, a digit or <c>_</c>.</summary>
    internal static bool IsValidTag(ReadOnlySpan<char> tag)
    {
        foreach (var c in tag)
        {
            if (!IsTagCharacter(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsTagCharacter(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    /// <summary>
    /// True when <paramref name="tag"/>, after an xref with spaces, shows that it is one: a standard or an extension tag, or
    /// another valid tag of three characters or more without a lower-case letter. Any other word is one of a text that
    /// holds an <c>@</c>, as in <c>0 @I8 Ann x@ said hello</c>, where the closing <c>@</c> of <c>@I8</c> is missing.
    /// </summary>
    public static bool CanFollowSpacedXref(ReadOnlySpan<char> tag) =>
        StandardTags.IsStandardOrExtension(tag) || (tag.Length >= MinOtherTagLength && IsValidTag(tag) && !tag.ContainsAnyInRange('a', 'z'));

    private static bool StartsWithTagAfterSpacedXref(ReadOnlySpan<char> text)
    {
        var rest = text.TrimStart(' ');
        var end = rest.IndexOf(' ');
        var tag = end < 0 ? rest : rest[..end];
        return CanFollowSpacedXref(tag);
    }

    // Skips the run of spaces that starts span; sets extra when the run is longer than one space and a token follows.
    private static ReadOnlySpan<char> SkipDelimiter(ReadOnlySpan<char> span, scoped ref bool extra)
    {
        var count = 0;
        while (count < span.Length && span[count] == ' ')
        {
            count++;
        }

        if (count > 1 && count < span.Length)
        {
            extra = true;
        }

        return span[count..];
    }
}
