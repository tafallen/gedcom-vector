using System.Globalization;
using Gedcom.Vector.Dates;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// Writes a parsed date, time or age in a target version's form (Rulings 10 and 11), from the parts the shared parsers
/// (<see cref="GedcomDateParser"/>, <see cref="GedcomTimeParser"/>, <see cref="GedcomAgeParser"/>) read. The result is
/// the payload, the 7.0 <c>PHRASE</c> to add (null when none) and whether text was lost: a 7.0 <c>PHRASE</c> the 5.5.1
/// payload could not take in, or a time zone 5.5.1 cannot hold.
/// </summary>
internal static class DateConversion
{
    private const string UnknownCalendarEscape = "@#DUNKNOWN@";

    /// <summary>
    /// Writes <paramref name="date"/> in <paramref name="target"/>'s form. For 7.0 the 5.5.1 <c>INT date (text)</c>,
    /// <c>(text)</c> and <c>@#DUNKNOWN@ text</c> forms move their text to the <c>PHRASE</c>, a dual year becomes the later
    /// year with the original date as the <c>PHRASE</c>, and a date 7.0 cannot express becomes an empty payload with its
    /// text as the <c>PHRASE</c>. For 5.5.1 the date's <see cref="GedcomDate.Phrase"/> is merged into an
    /// <c>INT date (phrase)</c> (a single exact date) or <c>(phrase)</c> (no date), and is otherwise lost; a date 5.5.1
    /// cannot express becomes <c>(text)</c>. A date already in the target's form is returned as written.
    /// </summary>
    public static (string Value, string? Phrase, bool Lossy) ToVersion(GedcomDate date, GedcomSpecVersion target)
    {
        ArgumentNullException.ThrowIfNull(date);
        return target == GedcomSpecVersion.Gedcom70 ? DateTo70(date) : DateTo551(date);
    }

    /// <summary>
    /// Writes <paramref name="time"/> in <paramref name="target"/>'s form: canonical spacing and case, and for 5.5.1
    /// without the UTC <c>Z</c> (lossy). A time that does not parse is returned as written.
    /// </summary>
    public static (string Value, string? Phrase, bool Lossy) ToVersion(GedcomTime time, GedcomSpecVersion target)
    {
        ArgumentNullException.ThrowIfNull(time);
        if (time.IsValidIn(target) || time.Hour is not { } hour || time.Minute is not { } minute)
        {
            return (time.Raw, null, false);
        }

        // The hour keeps the width it was written with (9:30 or 09:30); the parser takes one or two digits.
        var trimmed = time.Raw.AsSpan().Trim(' ');
        var hourWidth = trimmed.IndexOf(':');
        var text = hour.ToString(hourWidth == 2 ? "00" : "0", CultureInfo.InvariantCulture) + ":" + minute.ToString("00", CultureInfo.InvariantCulture);
        if (time.Second is { } second)
        {
            text += ":" + second.ToString("00", CultureInfo.InvariantCulture);
            if (time.Fraction is { } fraction)
            {
                text += "." + fraction;
            }
        }

        var to70 = target == GedcomSpecVersion.Gedcom70;
        return (to70 && time.IsUtc ? text + "Z" : text, null, !to70 && time.IsUtc);
    }

    /// <summary>
    /// Writes <paramref name="age"/> in <paramref name="target"/>'s form. For 7.0 the 5.5.1 keywords become
    /// <c>&lt; 8y</c>, <c>&lt; 1y</c> and <c>0y</c> with the <c>PHRASE</c> <c>Child</c>, <c>Infant</c> and
    /// <c>Stillborn</c>, a bound gains its space, and an age that does not parse becomes an empty payload with its text
    /// as the <c>PHRASE</c>. For 5.5.1 weeks become days, and the age's <see cref="GedcomAge.Phrase"/> is lost, as is an
    /// empty age (returned as <c>""</c>). An age already in the target's form is returned as written.
    /// </summary>
    public static (string Value, string? Phrase, bool Lossy) ToVersion(GedcomAge age, GedcomSpecVersion target)
    {
        ArgumentNullException.ThrowIfNull(age);
        if (target == GedcomSpecVersion.Gedcom70)
        {
            if (age.IsValidIn(target))
            {
                return (age.Raw, null, false);
            }

            return age.Kind switch
            {
                GedcomAgeKind.Child => ("< 8y", "Child", false),
                GedcomAgeKind.Infant => ("< 1y", "Infant", false),
                GedcomAgeKind.Stillborn => ("0y", "Stillborn", false),
                GedcomAgeKind.Duration => (Duration(age.Bound, age.Years, age.Months, age.Weeks, age.Days), null, false),
                GedcomAgeKind.Unparsed => ("", age.Raw, false),
                _ => (age.Raw, null, false),
            };
        }

        var lossy = age.Phrase is not null;
        if (age.IsValidIn(target))
        {
            return (age.Raw, null, lossy);
        }

        return age.Kind switch
        {
            GedcomAgeKind.Empty => ("", null, true),
            GedcomAgeKind.Child => ("CHILD", null, lossy),
            GedcomAgeKind.Infant => ("INFANT", null, lossy),
            GedcomAgeKind.Stillborn => ("STILLBORN", null, lossy),
            GedcomAgeKind.Duration => (Duration(age.Bound, age.Years, age.Months, null, AddWeeks(age.Days, age.Weeks)), null, lossy),
            _ => (age.Raw, null, lossy),
        };
    }

    /// <summary>
    /// Returns whether converting <paramref name="date"/> to <paramref name="target"/> moves text between the payload and
    /// a <c>PHRASE</c> (reported as <see cref="Diagnostics.GedcomDiagnosticCode.PhraseMerged"/>) rather than only rewriting
    /// the payload: the 5.5.1 <c>INT</c>, <c>(text)</c> and <c>@#DUNKNOWN@</c> forms going to 7.0, or a 7.0
    /// <c>PHRASE</c> taken into the 5.5.1 payload.
    /// </summary>
    public static bool MergesPhrase(GedcomDate date, GedcomSpecVersion target)
    {
        ArgumentNullException.ThrowIfNull(date);
        if (target == GedcomSpecVersion.Gedcom70)
        {
            return date.Kind is GedcomDateKind.Interpreted || (date.Kind is GedcomDateKind.PhraseOnly && date.TextPhrase is not null) || IsUnknownCalendar(date);
        }

        return date.Phrase is not null && !ToVersion(date, target).Lossy;
    }

    private static (string Value, string? Phrase, bool Lossy) DateTo70(GedcomDate date)
    {
        if (date.IsValidIn(GedcomSpecVersion.Gedcom70))
        {
            return (date.Raw, null, false);
        }

        var parsed = date.Parsed;
        switch (parsed.Kind)
        {
            case GedcomDateKind.PhraseOnly when parsed.TextPhrase is { } text:
                return ("", text, false);
            case GedcomDateKind.Interpreted when parsed.Start is { } start && !parsed.HasExtensionEpoch && Date70(start) is { } value:
                var phrase = parsed.TextPhrase ?? "";
                if (start.DualYear is not null && Date551(start) is { } original)
                {
                    phrase = phrase.Length == 0 ? original : phrase + "; " + original;
                }

                return Checked70(value, phrase.Length == 0 ? null : phrase, date);
            case GedcomDateKind.Unparsed or GedcomDateKind.Interpreted or GedcomDateKind.Empty or GedcomDateKind.PhraseOnly:
                return ("", date.Raw, false);
        }

        if (IsUnknownCalendar(date))
        {
            var raw = date.Raw;
            var at = raw.IndexOf(UnknownCalendarEscape, StringComparison.OrdinalIgnoreCase);
            return ("", raw[(at + UnknownCalendarEscape.Length)..].Trim(' '), false);
        }

        var range = parsed.HasExtensionEpoch ? null : Range(parsed.Kind, parsed.Start, parsed.End, Date70);
        if (range is null)
        {
            return ("", date.Raw, false);
        }

        var dual = parsed.Start?.DualYear is not null || parsed.End?.DualYear is not null;
        return Checked70(range, dual ? date.Raw : null, date);
    }

    // The rewritten date must be one 7.0 accepts; otherwise the text is kept as the phrase of an empty date.
    private static (string Value, string? Phrase, bool Lossy) Checked70(string value, string? phrase, GedcomDate date) =>
        new GedcomDate(value) { Phrase = phrase }.IsValidIn(GedcomSpecVersion.Gedcom70) ? (value, phrase, false) : ("", date.Raw, false);

    private static (string Value, string? Phrase, bool Lossy) DateTo551(GedcomDate date)
    {
        var parsed = date.Parsed;
        var phrase = date.Phrase;
        if (parsed.Kind == GedcomDateKind.PhraseOnly && phrase is not null)
        {
            return Checked551("(" + phrase + ")", false, date);
        }

        if (parsed.Kind == GedcomDateKind.Empty)
        {
            return (date.Raw, null, false);
        }

        string? value = date.IsValidIn(GedcomSpecVersion.Gedcom551) ? date.Raw : null;
        if (value is null && !parsed.HasExtensionEpoch && parsed.Kind != GedcomDateKind.Unparsed)
        {
            value = Range(parsed.Kind, parsed.Start, parsed.End, Date551);
            if (value is not null && !new GedcomDate(value).IsValidIn(GedcomSpecVersion.Gedcom551))
            {
                value = null;
            }
        }

        if (value is null)
        {
            return Checked551("(" + date.Raw + ")", phrase is not null, date);
        }

        if (phrase is null)
        {
            return (value, null, false);
        }

        if (parsed.Kind == GedcomDateKind.Exact)
        {
            var interpreted = "INT " + value + " (" + phrase + ")";
            if (new GedcomDate(interpreted).IsValidIn(GedcomSpecVersion.Gedcom551))
            {
                return (interpreted, null, false);
            }
        }

        return (value, null, true);
    }

    private static (string Value, string? Phrase, bool Lossy) Checked551(string value, bool lossy, GedcomDate date) =>
        new GedcomDate(value).IsValidIn(GedcomSpecVersion.Gedcom551) ? (value, null, lossy) : (date.Raw, null, true);

    // The 5.5.1 escape @#DUNKNOWN@ on a single date: its text is the phrase of an empty 7.0 date (Ruling 10).
    private static bool IsUnknownCalendar(GedcomDate date) =>
        date.Kind == GedcomDateKind.Exact
        && date.Start is { } start
        && start.Calendar.Known is null
        && string.Equals(start.Calendar.Raw, UnknownCalendarEscape, StringComparison.OrdinalIgnoreCase);

    private static string? Range(GedcomDateKind kind, DateValue? start, DateValue? end, Func<DateValue, string?> format)
    {
        if (start is not { } first || format(first) is not { } a)
        {
            return null;
        }

        if (kind is GedcomDateKind.Between or GedcomDateKind.FromTo)
        {
            if (end is not { } second || format(second) is not { } b)
            {
                return null;
            }

            return (kind == GedcomDateKind.Between ? "BET " : "FROM ") + a + (kind == GedcomDateKind.Between ? " AND " : " TO ") + b;
        }

        return kind switch
        {
            GedcomDateKind.Exact => a,
            GedcomDateKind.About => "ABT " + a,
            GedcomDateKind.Calculated => "CAL " + a,
            GedcomDateKind.Estimated => "EST " + a,
            GedcomDateKind.Before => "BEF " + a,
            GedcomDateKind.After => "AFT " + a,
            GedcomDateKind.From => "FROM " + a,
            GedcomDateKind.To => "TO " + a,
            _ => null,
        };
    }

    // A 7.0 date: calendar keyword (none for the default Gregorian), day, month code, the later year of a dual year, BCE.
    private static string? Date70(DateValue date)
    {
        var calendar = date.Calendar.Known switch
        {
            GedcomCalendar.Gregorian => string.IsNullOrEmpty(date.Calendar.Raw) ? "" : "GREGORIAN ",
            GedcomCalendar.Julian => "JULIAN ",
            GedcomCalendar.Hebrew => "HEBREW ",
            GedcomCalendar.FrenchRepublican => "FRENCH_R ",
            _ => null,
        };

        return calendar is null ? null : calendar + DayMonth(date) + (date.DualYear ?? date.Year).ToString(CultureInfo.InvariantCulture) + (date.IsBce ? " BCE" : "");
    }

    // A 5.5.1 date: calendar escape (none for Gregorian), day, month code, the year (dual year as written), B.C.
    private static string? Date551(DateValue date)
    {
        var calendar = date.Calendar.Known switch
        {
            GedcomCalendar.Gregorian => "",
            GedcomCalendar.Julian => "@#DJULIAN@ ",
            GedcomCalendar.Hebrew => "@#DHEBREW@ ",
            GedcomCalendar.FrenchRepublican => "@#DFRENCH R@ ",
            _ => null,
        };

        if (calendar is null)
        {
            return null;
        }

        var year = date.Year.ToString(CultureInfo.InvariantCulture);
        if (date.DualYear is { } later)
        {
            year += "/" + (later % 100).ToString("00", CultureInfo.InvariantCulture);
        }

        return calendar + DayMonth(date) + year + (date.IsBce ? " B.C." : "");
    }

    private static string DayMonth(DateValue date)
    {
        if (date.Month is not { } month || date.Calendar.Known is not { } calendar)
        {
            return "";
        }

        var codes = calendar switch
        {
            GedcomCalendar.Hebrew => GedcomDateParser.HebrewMonths,
            GedcomCalendar.FrenchRepublican => GedcomDateParser.FrenchMonths,
            _ => GedcomDateParser.GregorianMonths,
        };

        var day = date.Day is { } d ? d.ToString(CultureInfo.InvariantCulture) + " " : "";
        return day + codes[month - 1] + " ";
    }

    private static long? AddWeeks(int? days, int? weeks) =>
        weeks is { } w ? (days ?? 0) + (7L * w) : days;

    private static string Duration(AgeBound bound, int? years, int? months, int? weeks, long? days)
    {
        var parts = new List<string>(4);
        if (years is { } y)
        {
            parts.Add(y.ToString(CultureInfo.InvariantCulture) + "y");
        }

        if (months is { } m)
        {
            parts.Add(m.ToString(CultureInfo.InvariantCulture) + "m");
        }

        if (weeks is { } w)
        {
            parts.Add(w.ToString(CultureInfo.InvariantCulture) + "w");
        }

        if (days is { } d)
        {
            parts.Add(d.ToString(CultureInfo.InvariantCulture) + "d");
        }

        var prefix = bound switch
        {
            AgeBound.LessThan => "< ",
            AgeBound.GreaterThan => "> ",
            _ => "",
        };

        return prefix + string.Join(' ', parts);
    }
}
