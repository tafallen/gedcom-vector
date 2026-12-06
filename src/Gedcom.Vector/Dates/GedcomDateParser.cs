using Gedcom.Vector.Model;

namespace Gedcom.Vector.Dates;

/// <summary>
/// Parses GEDCOM 5.5.1 and 7.0 date values with one grammar. Matching is lenient (any case, runs of spaces); the
/// validity flags record whether the text is in the strict form of each version.
/// </summary>
internal static class GedcomDateParser
{
    // Prefix, two dates of up to six tokens each (calendar, day, month, year, epoch) and AND or TO.
    private const int MaxTokens = 16;

    private static readonly GedcomEnumValue<GedcomCalendar> DefaultCalendar = new(GedcomCalendar.Gregorian, "");

    private static readonly (string Text, GedcomCalendar? Known)[] Escapes =
    [
        ("@#DGREGORIAN@", GedcomCalendar.Gregorian),
        ("@#DJULIAN@", GedcomCalendar.Julian),
        ("@#DHEBREW@", GedcomCalendar.Hebrew),
        ("@#DFRENCH R@", GedcomCalendar.FrenchRepublican),
        ("@#DUNKNOWN@", null),
        ("@#DROMAN@", null),
    ];

    private static readonly (string Text, GedcomCalendar Known)[] Keywords =
    [
        ("GREGORIAN", GedcomCalendar.Gregorian),
        ("JULIAN", GedcomCalendar.Julian),
        ("HEBREW", GedcomCalendar.Hebrew),
        ("FRENCH_R", GedcomCalendar.FrenchRepublican),
    ];

    internal static readonly string[] GregorianMonths =
        ["JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC"];

    internal static readonly string[] HebrewMonths =
        ["TSH", "CSH", "KSL", "TVT", "SHV", "ADR", "ADS", "NSN", "IYR", "SVN", "TMZ", "AAV", "ELL"];

    internal static readonly string[] FrenchMonths =
        ["VEND", "BRUM", "FRIM", "NIVO", "PLUV", "VENT", "GERM", "FLOR", "PRAI", "MESS", "THER", "FRUC", "COMP"];

    /// <summary>Parses a date payload. Never throws; text that does not match is <see cref="GedcomDateKind.Unparsed"/>.</summary>
    /// <param name="raw">The payload text.</param>
    /// <param name="hasPhrase">Whether the date has a 7.0 <c>PHRASE</c> substructure, which makes an empty payload <see cref="GedcomDateKind.PhraseOnly"/>.</param>
    public static ParsedDate Parse(string raw, bool hasPhrase)
    {
        var validity = Validity.Both;
        var extensionEpoch = false;
        var text = raw.AsSpan();
        var offset = 0;
        while (offset < text.Length && text[offset] == ' ')
        {
            offset++;
        }

        var end = text.Length;
        while (end > offset && text[end - 1] == ' ')
        {
            end--;
        }

        if (offset != 0 || end != text.Length)
        {
            validity.Neither();
        }

        var body = text[offset..end];
        if (body.IsEmpty)
        {
            validity.Only70();
            return Build(hasPhrase ? GedcomDateKind.PhraseOnly : GedcomDateKind.Empty, null, null, null, validity, false);
        }

        if (body[0] == '(')
        {
            if (body.Length < 2 || body[^1] != ')')
            {
                return ParsedDate.Unparsed;
            }

            validity.Only551();
            return Build(GedcomDateKind.PhraseOnly, null, null, raw.Substring(offset + 1, body.Length - 2), validity, false);
        }

        var firstSpace = body.IndexOf(' ');
        if (MatchKeyword(firstSpace < 0 ? body : body[..firstSpace], "INT", ref validity))
        {
            return ParseInterpreted(raw, offset, body, validity);
        }

        Span<Range> tokens = stackalloc Range[MaxTokens];
        var count = Tokenize(body, tokens, ref validity);
        if (count <= 0)
        {
            return ParsedDate.Unparsed;
        }

        tokens = tokens[..count];
        var kind = ReadPrefix(body[tokens[0]], ref validity);
        var index = kind == GedcomDateKind.Exact ? 0 : 1;

        if (kind is GedcomDateKind.Between or GedcomDateKind.From)
        {
            var separator = FindKeyword(body, tokens, index, kind == GedcomDateKind.Between ? "AND" : "TO", ref validity);
            if (separator >= 0)
            {
                if (!ParseDate(body, tokens[index..separator], ref validity, ref extensionEpoch, out var first)
                    || !ParseDate(body, tokens[(separator + 1)..], ref validity, ref extensionEpoch, out var second))
                {
                    return ParsedDate.Unparsed;
                }

                return Build(kind == GedcomDateKind.From ? GedcomDateKind.FromTo : kind, first, second, null, validity, extensionEpoch);
            }

            if (kind == GedcomDateKind.Between)
            {
                return ParsedDate.Unparsed;
            }
        }

        return ParseDate(body, tokens[index..], ref validity, ref extensionEpoch, out var single)
            ? Build(kind, single, null, null, validity, extensionEpoch)
            : ParsedDate.Unparsed;
    }

    // INT date (phrase): the phrase runs from the first '(' to the final character, which must be ')'.
    private static ParsedDate ParseInterpreted(string raw, int offset, ReadOnlySpan<char> body, Validity validity)
    {
        var open = body.IndexOf('(');
        if (open < 0 || body[^1] != ')')
        {
            return ParsedDate.Unparsed;
        }

        validity.Only551();

        // The date sits between "INT " and " (". The keyword is followed by a space, since it was read as a whole token.
        var dateText = body[4..open];
        if (dateText.Length > 0 && dateText[^1] == ' ')
        {
            dateText = dateText[..^1];
        }
        else
        {
            validity.Neither();
        }

        Span<Range> tokens = stackalloc Range[MaxTokens];
        var count = Tokenize(dateText, tokens, ref validity);
        var extensionEpoch = false;
        if (count <= 0 || !ParseDate(dateText, tokens[..count], ref validity, ref extensionEpoch, out var date))
        {
            return ParsedDate.Unparsed;
        }

        var phrase = raw.Substring(offset + open + 1, body.Length - open - 2);
        return Build(GedcomDateKind.Interpreted, date, null, phrase, validity, extensionEpoch);
    }

    private static ParsedDate Build(
        GedcomDateKind kind,
        DateValue? start,
        DateValue? end,
        string? textPhrase,
        Validity validity,
        bool extensionEpoch) =>
        new(kind, start, end, textPhrase, validity.In551, validity.In70, extensionEpoch);

    private static GedcomDateKind ReadPrefix(ReadOnlySpan<char> token, ref Validity validity)
    {
        if (MatchKeyword(token, "ABT", ref validity))
        {
            return GedcomDateKind.About;
        }

        if (MatchKeyword(token, "CAL", ref validity))
        {
            return GedcomDateKind.Calculated;
        }

        if (MatchKeyword(token, "EST", ref validity))
        {
            return GedcomDateKind.Estimated;
        }

        if (MatchKeyword(token, "BEF", ref validity))
        {
            return GedcomDateKind.Before;
        }

        if (MatchKeyword(token, "AFT", ref validity))
        {
            return GedcomDateKind.After;
        }

        if (MatchKeyword(token, "BET", ref validity))
        {
            return GedcomDateKind.Between;
        }

        if (MatchKeyword(token, "FROM", ref validity))
        {
            return GedcomDateKind.From;
        }

        return MatchKeyword(token, "TO", ref validity) ? GedcomDateKind.To : GedcomDateKind.Exact;
    }

    // Returns the first token equal to the separator, ignoring case. Deliberately simple: under an extension calendar
    // the month is any tag, so a month spelt "TO" or "AND" ("FROM _X 1 TO 1900 TO 1910") is taken as the separator
    // and the date is unparsed. No standard month code is "TO" or "AND", so known calendars are not affected.
    private static int FindKeyword(
        ReadOnlySpan<char> body,
        ReadOnlySpan<Range> tokens,
        int from,
        string keyword,
        ref Validity validity)
    {
        for (var i = from; i < tokens.Length; i++)
        {
            if (MatchKeyword(body[tokens[i]], keyword, ref validity))
            {
                return i;
            }
        }

        return -1;
    }

    // Splits on runs of spaces. A calendar escape "@#D...@" is one token, even when it contains a space.
    // Returns -1 when there are too many tokens or an escape is not closed.
    private static int Tokenize(ReadOnlySpan<char> text, Span<Range> tokens, ref Validity validity)
    {
        if (text.IsEmpty)
        {
            return 0;
        }

        if (text[0] == ' ' || text[^1] == ' ')
        {
            validity.Neither();
        }

        var count = 0;
        var i = 0;
        while (i < text.Length)
        {
            if (text[i] == ' ')
            {
                var run = i;
                while (i < text.Length && text[i] == ' ')
                {
                    i++;
                }

                if (i - run > 1)
                {
                    validity.Neither();
                }

                continue;
            }

            var start = i;
            if (text[i..].StartsWith("@#D", StringComparison.OrdinalIgnoreCase))
            {
                var close = text[(i + 3)..].IndexOf('@');
                if (close < 0)
                {
                    return -1;
                }

                i += 3 + close + 1;

                // Deliberately lenient: an escape glued to the next token ("@#DJULIAN@1900") still splits after the
                // closing '@' and parses, but is valid in neither version.
                if (i < text.Length && text[i] != ' ')
                {
                    validity.Neither();
                }
            }
            else
            {
                while (i < text.Length && text[i] != ' ')
                {
                    i++;
                }
            }

            if (count == tokens.Length)
            {
                return -1;
            }

            tokens[count++] = new Range(start, i);
        }

        return count;
    }

    // date = [calendar] [[day] month] year [epoch], where the 7.0 epoch is "BCE" or an extTag. Sets extensionEpoch when
    // the date ends in an extension epoch, which DateValue does not hold.
    private static bool ParseDate(
        ReadOnlySpan<char> body,
        ReadOnlySpan<Range> tokens,
        ref Validity validity,
        ref bool extensionEpoch,
        out DateValue value)
    {
        value = default;
        if (tokens.IsEmpty)
        {
            return false;
        }

        var calendar = DefaultCalendar;
        var rest = tokens;
        if (TryReadCalendar(body[tokens[0]], ref validity, out var named))
        {
            calendar = named;
            rest = tokens[1..];
        }

        var isBce = false;
        var hasExtensionEpoch = false;
        if (calendar.Known is GedcomCalendar.Gregorian or GedcomCalendar.Julian
            && rest.Length > 1
            && TryReadEpoch(body[rest[^1]], ref validity))
        {
            isBce = true;
            rest = rest[..^1];
        }
        else if (rest.Length > 1 && body[rest[^1]] is ['_', ..] && IsTag(body[rest[^1]], ref validity))
        {
            // A 7.0 extension epoch, allowed after any calendar. Its year numbering is unknown, so the date does not sort.
            validity.Only70();
            hasExtensionEpoch = true;
            rest = rest[..^1];
        }

        // A dual year with an epoch is rejected: before the common era the "later" year is the smaller number, so
        // DualYear (Year + 1) would name the wrong year, and under an extension epoch its meaning is unknown.
        if (rest.IsEmpty || rest.Length > 3
            || !TryReadYear(body[rest[^1]], calendar.Known == GedcomCalendar.Gregorian, ref validity, out var year, out var dualYear)
            || ((isBce || hasExtensionEpoch) && dualYear is not null))
        {
            return false;
        }

        int? month = null;
        int? day = null;
        if (calendar.Known is { } known)
        {
            if (rest.Length >= 2)
            {
                if (!TryReadMonth(known, body[rest[^2]], ref validity, out var monthNumber))
                {
                    return false;
                }

                month = monthNumber;
            }

            if (rest.Length == 3)
            {
                if (!TryReadInt(body[rest[0]], out var dayNumber))
                {
                    return false;
                }

                day = dayNumber;
            }

            long checkedYear = dualYear ?? year;
            if (!CalendarMath.IsValidDay(known, isBce ? 1 - checkedYear : checkedYear, month ?? 1, day ?? 1))
            {
                return false;
            }
        }
        else
        {
            // An extension calendar: only the year is read. The day must still be a number and the month a tag.
            if ((rest.Length >= 2 && !IsTag(body[rest[^2]], ref validity))
                || (rest.Length == 3 && !TryReadInt(body[rest[0]], out _)))
            {
                return false;
            }
        }

        // 5.5.1 allows B.C. after a bare year only (DATE_GREG := YEAR_GREG [B.C.] | MONTH YEAR_GREG | DAY MONTH
        // YEAR_GREG); 7.0 allows BCE after any date.
        if (isBce && rest.Length > 1)
        {
            validity.Only70();
        }

        extensionEpoch |= hasExtensionEpoch;
        value = new DateValue(calendar, year, month, day, isBce, dualYear);
        return true;
    }

    private static bool TryReadCalendar(
        ReadOnlySpan<char> token,
        ref Validity validity,
        out GedcomEnumValue<GedcomCalendar> calendar)
    {
        if (token.StartsWith("@#D", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var (text, known) in Escapes)
            {
                if (MatchKeyword(token, text, ref validity))
                {
                    validity.Only551();
                    calendar = new GedcomEnumValue<GedcomCalendar>(known, AsWritten(token, text));
                    return true;
                }
            }
        }
        else if (token.Length > 0 && token[0] == '_')
        {
            if (IsTag(token, ref validity))
            {
                validity.Only70();
                calendar = new GedcomEnumValue<GedcomCalendar>(null, token.ToString());
                return true;
            }
        }
        else
        {
            foreach (var (text, known) in Keywords)
            {
                if (MatchKeyword(token, text, ref validity))
                {
                    validity.Only70();
                    calendar = new GedcomEnumValue<GedcomCalendar>(known, AsWritten(token, text));
                    return true;
                }
            }
        }

        calendar = default;
        return false;
    }

    private static bool TryReadEpoch(ReadOnlySpan<char> token, ref Validity validity)
    {
        if (MatchKeyword(token, "B.C.", ref validity))
        {
            validity.Only551();
            return true;
        }

        if (MatchKeyword(token, "BCE", ref validity))
        {
            validity.Only70();
            return true;
        }

        if (MatchKeyword(token, "BC", ref validity))
        {
            validity.Neither();
            return true;
        }

        return false;
    }

    // year = digits that fit int, at least 1. In the Gregorian calendar a 5.5.1 dual year NNNN/DD is allowed, where
    // DD is the last two digits of the next year.
    private static bool TryReadYear(
        ReadOnlySpan<char> token,
        bool allowDualYear,
        ref Validity validity,
        out int year,
        out int? dualYear)
    {
        dualYear = null;
        var slash = token.IndexOf('/');
        if (slash < 0)
        {
            return TryReadInt(token, out year) && year >= 1;
        }

        var second = token[(slash + 1)..];
        if (!allowDualYear || second.Length != 2
            || !TryReadInt(token[..slash], out year) || year < 1 || year == int.MaxValue
            || !TryReadInt(second, out var lastDigits) || lastDigits != (year + 1) % 100)
        {
            year = 0;
            return false;
        }

        validity.Only551();
        dualYear = year + 1;
        return true;
    }

    private static bool TryReadMonth(GedcomCalendar calendar, ReadOnlySpan<char> token, ref Validity validity, out int month)
    {
        var codes = calendar switch
        {
            GedcomCalendar.Hebrew => HebrewMonths,
            GedcomCalendar.FrenchRepublican => FrenchMonths,
            _ => GregorianMonths,
        };

        for (var i = 0; i < codes.Length; i++)
        {
            if (MatchKeyword(token, codes[i], ref validity))
            {
                month = i + 1;
                return true;
            }
        }

        month = 0;
        return false;
    }

    // Digits only, no sign, and the value must fit int.
    private static bool TryReadInt(ReadOnlySpan<char> token, out int value)
    {
        value = 0;
        if (token.IsEmpty)
        {
            return false;
        }

        long result = 0;
        foreach (var c in token)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }

            result = (result * 10) + (c - '0');
            if (result > int.MaxValue)
            {
                return false;
            }
        }

        value = (int)result;
        return true;
    }

    // A 7.0 stdTag or extTag: a letter or underscore, then letters, digits or underscores. Strictly upper case.
    private static bool IsTag(ReadOnlySpan<char> token, ref Validity validity)
    {
        if (token.IsEmpty || (token[0] == '_' && token.Length == 1) || !(char.IsAsciiLetter(token[0]) || token[0] == '_'))
        {
            return false;
        }

        var lowerCase = false;
        foreach (var c in token)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c == '_'))
            {
                return false;
            }

            lowerCase |= char.IsAsciiLetterLower(c);
        }

        if (lowerCase)
        {
            validity.Neither();
        }

        return true;
    }

    // Matches ignoring case. A match in any other case than the canonical one is valid in neither version.
    private static bool MatchKeyword(ReadOnlySpan<char> token, string keyword, ref Validity validity)
    {
        if (!token.Equals(keyword, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!token.SequenceEqual(keyword))
        {
            validity.Neither();
        }

        return true;
    }

    // The canonical string when the text is written canonically, so the common case allocates nothing.
    private static string AsWritten(ReadOnlySpan<char> token, string canonical) =>
        token.SequenceEqual(canonical) ? canonical : token.ToString();

    private struct Validity
    {
        public bool In551;
        public bool In70;

        public static Validity Both => new() { In551 = true, In70 = true };

        public void Only551() => In70 = false;

        public void Only70() => In551 = false;

        public void Neither()
        {
            In551 = false;
            In70 = false;
        }
    }
}
