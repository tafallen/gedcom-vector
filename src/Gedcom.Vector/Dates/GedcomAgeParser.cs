using Gedcom.Vector.Model;

namespace Gedcom.Vector.Dates;

/// <summary>
/// Parses GEDCOM 5.5.1 and 7.0 age values with one grammar: an optional bound, an optional space, then units in
/// <c>y m w d</c> order, or a keyword on its own. Matching is lenient (any case, runs of spaces); the validity flags
/// record whether the text is in the strict form of each version. A bound with no space after it is valid in 5.5.1 only.
/// </summary>
internal static class GedcomAgeParser
{
    /// <summary>Parses an age payload. Never throws; text that does not match is <see cref="GedcomAgeKind.Unparsed"/>.</summary>
    /// <param name="raw">The payload text.</param>
    /// <returns>The parsed age.</returns>
    public static ParsedAge Parse(string raw)
    {
        var strict = true;

        // 7.0 requires a space after a bound ([[ageBound D] ageDuration]); 5.5.1 takes one space or none.
        var boundUnspaced = false;
        var text = raw.AsSpan();
        var start = 0;
        while (start < text.Length && text[start] == ' ')
        {
            start++;
        }

        var end = text.Length;
        while (end > start && text[end - 1] == ' ')
        {
            end--;
        }

        if (start != 0 || end != text.Length)
        {
            strict = false;
        }

        var body = text[start..end];
        if (body.IsEmpty)
        {
            return new ParsedAge(GedcomAgeKind.Empty, AgeBound.None, null, null, null, null, false, strict);
        }

        if (TryKeyword(body, out var keyword))
        {
            var exact = strict && body.SequenceEqual(KeywordText(keyword));
            return new ParsedAge(keyword, AgeBound.None, null, null, null, null, exact, false);
        }

        var pos = 0;
        var bound = AgeBound.None;
        if (body[0] is '<' or '>')
        {
            bound = body[0] == '<' ? AgeBound.LessThan : AgeBound.GreaterThan;
            pos = 1;
            var spaces = CountSpaces(body, pos);
            if (spaces > 1)
            {
                strict = false;
            }

            boundUnspaced = spaces == 0;

            pos += spaces;
        }

        int? years = null;
        int? months = null;
        int? weeks = null;
        int? days = null;
        var lastUnit = -1;
        while (true)
        {
            var digits = 0;
            long number = 0;
            while (pos + digits < body.Length && body[pos + digits] is >= '0' and <= '9')
            {
                number = (number * 10) + (body[pos + digits] - '0');
                if (number > int.MaxValue)
                {
                    return ParsedAge.Unparsed;
                }

                digits++;
            }

            if (digits == 0 || pos + digits >= body.Length)
            {
                return ParsedAge.Unparsed;
            }

            var letter = body[pos + digits];
            var unit = letter switch
            {
                'y' or 'Y' => 0,
                'm' or 'M' => 1,
                'w' or 'W' => 2,
                'd' or 'D' => 3,
                _ => -1,
            };
            if (unit < 0 || unit <= lastUnit)
            {
                return ParsedAge.Unparsed;
            }

            if (letter is 'Y' or 'M' or 'W' or 'D')
            {
                strict = false;
            }

            lastUnit = unit;
            switch (unit)
            {
                case 0:
                    years = (int)number;
                    break;
                case 1:
                    months = (int)number;
                    break;
                case 2:
                    weeks = (int)number;
                    break;
                default:
                    days = (int)number;
                    break;
            }

            pos += digits + 1;
            if (pos == body.Length)
            {
                break;
            }

            var gap = CountSpaces(body, pos);
            if (gap != 1)
            {
                strict = false;
            }

            pos += gap;
        }

        var validIn70 = strict && !boundUnspaced;
        var validIn551 = strict && weeks is null;
        return new ParsedAge(GedcomAgeKind.Duration, bound, years, months, weeks, days, validIn551, validIn70);
    }

    private static int CountSpaces(ReadOnlySpan<char> text, int start)
    {
        var count = 0;
        while (start + count < text.Length && text[start + count] == ' ')
        {
            count++;
        }

        return count;
    }

    private static bool TryKeyword(ReadOnlySpan<char> body, out GedcomAgeKind kind)
    {
        if (body.Equals("CHILD", StringComparison.OrdinalIgnoreCase))
        {
            kind = GedcomAgeKind.Child;
        }
        else if (body.Equals("INFANT", StringComparison.OrdinalIgnoreCase))
        {
            kind = GedcomAgeKind.Infant;
        }
        else if (body.Equals("STILLBORN", StringComparison.OrdinalIgnoreCase))
        {
            kind = GedcomAgeKind.Stillborn;
        }
        else
        {
            kind = GedcomAgeKind.Unparsed;
            return false;
        }

        return true;
    }

    private static ReadOnlySpan<char> KeywordText(GedcomAgeKind kind) => kind switch
    {
        GedcomAgeKind.Child => "CHILD",
        GedcomAgeKind.Infant => "INFANT",
        _ => "STILLBORN",
    };
}
