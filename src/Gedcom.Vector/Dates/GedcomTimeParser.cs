namespace Gedcom.Vector.Dates;

/// <summary>
/// Parses GEDCOM 5.5.1 and 7.0 time values with one grammar: <c>hour ":" minute [":" second ["." fraction]] ["Z"]</c>.
/// The zone letter matches in either case; only an upper-case <c>Z</c> is valid, and only in 7.0.
/// </summary>
internal static class GedcomTimeParser
{
    /// <summary>Parses a time payload. Leading and trailing spaces are accepted but make the value valid in neither version. Never throws; text that does not match is <see cref="ParsedTime.Unparsed"/>.</summary>
    /// <param name="raw">The payload text.</param>
    /// <returns>The parsed time.</returns>
    public static ParsedTime Parse(string raw)
    {
        var padded = raw.AsSpan();
        var text = padded.Trim(' ');
        var isPadded = text.Length != padded.Length;
        var pos = 0;

        // Hour: 1 or 2 digits, then ':'.
        var hourDigits = CountDigits(text, pos);
        if (hourDigits is < 1 or > 2 || pos + hourDigits >= text.Length || text[pos + hourDigits] != ':')
        {
            return ParsedTime.Unparsed;
        }

        var hour = ReadNumber(text, pos, hourDigits);
        pos += hourDigits + 1;

        // Minute: exactly 2 digits.
        if (CountDigits(text, pos) != 2)
        {
            return ParsedTime.Unparsed;
        }

        var minute = ReadNumber(text, pos, 2);
        pos += 2;
        if (hour > 23 || minute > 59)
        {
            return ParsedTime.Unparsed;
        }

        int? second = null;
        string? fraction = null;
        if (pos < text.Length && text[pos] == ':')
        {
            pos++;
            if (CountDigits(text, pos) != 2)
            {
                return ParsedTime.Unparsed;
            }

            var value = ReadNumber(text, pos, 2);
            if (value > 59)
            {
                return ParsedTime.Unparsed;
            }

            second = value;
            pos += 2;
            if (pos < text.Length && text[pos] == '.')
            {
                pos++;
                var fractionDigits = CountDigits(text, pos);
                if (fractionDigits == 0)
                {
                    return ParsedTime.Unparsed;
                }

                fraction = text.Slice(pos, fractionDigits).ToString();
                pos += fractionDigits;
            }
        }

        var isUtc = false;
        var upperZone = false;
        if (pos < text.Length && text[pos] is 'Z' or 'z')
        {
            upperZone = text[pos] == 'Z';
            isUtc = true;
            pos++;
        }

        if (pos != text.Length)
        {
            return ParsedTime.Unparsed;
        }

        var validIn551 = !isUtc && !isPadded;
        var validIn70 = (!isUtc || upperZone) && !isPadded;
        return new ParsedTime(true, hour, minute, second, fraction, isUtc, validIn551, validIn70);
    }

    private static int CountDigits(ReadOnlySpan<char> text, int start)
    {
        var count = 0;
        while (start + count < text.Length && text[start + count] is >= '0' and <= '9')
        {
            count++;
        }

        return count;
    }

    // Only called for at most 2 digits, so it cannot overflow.
    private static int ReadNumber(ReadOnlySpan<char> text, int start, int count)
    {
        var value = 0;
        for (var i = 0; i < count; i++)
        {
            value = (value * 10) + (text[start + i] - '0');
        }

        return value;
    }
}
