using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The diagnostic codes of a mapped date, time or age, as pure functions; <see cref="MapContext"/> reports them as its
/// <see cref="MapContext.ValueChecks"/> says. Reading a value forces its parse (Plan 4 Ruling 1); each value raises at
/// most one code, in the order unparsed, not valid here, not sortable. A file of unknown version reads as 5.5.1, the
/// version <see cref="MapContext.Version"/> then holds.
/// </summary>
internal static class ValueChecks
{
    /// <summary>
    /// The code of a mapped date: <see cref="GedcomDiagnosticCode.UnparsedDate"/>, else
    /// <see cref="GedcomDiagnosticCode.ValueNotValidHere"/> when it is not valid in <paramref name="version"/> or breaks
    /// the position rule of <paramref name="typeId"/> (Ruling 11), else <see cref="GedcomDiagnosticCode.DateNotSortable"/>;
    /// null when it raises none.
    /// </summary>
    internal static GedcomDiagnosticCode? DateCode(GedcomDate date, string typeId, GedcomSpecVersion version) =>
        DateCode(date, Position(typeId), version);

    /// <summary>
    /// The code of a mapped date as <see cref="DateCode(GedcomDate, string, GedcomSpecVersion)"/> gives it, with the
    /// position rule <paramref name="position"/> that <see cref="Position"/> took from its structure type id.
    /// </summary>
    internal static GedcomDiagnosticCode? DateCode(GedcomDate date, DatePosition position, GedcomSpecVersion version)
    {
        var kind = date.Kind;
        if (kind == GedcomDateKind.Unparsed)
        {
            return GedcomDiagnosticCode.UnparsedDate;
        }

        if (!date.IsValidIn(version) || !FitsPosition(date, kind, position))
        {
            return GedcomDiagnosticCode.ValueNotValidHere;
        }

        if (kind is not (GedcomDateKind.Empty or GedcomDateKind.PhraseOnly) && !date.IsSortable)
        {
            return GedcomDiagnosticCode.DateNotSortable;
        }

        return null;
    }

    /// <summary>
    /// The code of a mapped time: <see cref="GedcomDiagnosticCode.UnparsedTime"/>, else
    /// <see cref="GedcomDiagnosticCode.ValueNotValidHere"/>; null when it raises none.
    /// </summary>
    internal static GedcomDiagnosticCode? TimeCode(GedcomTime time, GedcomSpecVersion version)
    {
        if (!time.IsParsed)
        {
            return GedcomDiagnosticCode.UnparsedTime;
        }

        return time.IsValidIn(version) ? null : GedcomDiagnosticCode.ValueNotValidHere;
    }

    /// <summary>
    /// The code of a mapped age: <see cref="GedcomDiagnosticCode.UnparsedAge"/>, else
    /// <see cref="GedcomDiagnosticCode.ValueNotValidHere"/>; null when it raises none.
    /// </summary>
    internal static GedcomDiagnosticCode? AgeCode(GedcomAge age, GedcomSpecVersion version)
    {
        if (age.Kind == GedcomAgeKind.Unparsed)
        {
            return GedcomDiagnosticCode.UnparsedAge;
        }

        return age.IsValidIn(version) ? null : GedcomDiagnosticCode.ValueNotValidHere;
    }

    /// <summary>The position rule (Ruling 11) of a date whose structure type id is <paramref name="typeId"/>.</summary>
    internal static DatePosition Position(string typeId) => typeId switch
    {
        "DATE-exact" or "HEAD-DATE" => DatePosition.Exact,
        "NO-DATE" or "DATA-EVEN-DATE" => DatePosition.Period,
        _ => DatePosition.Any,
    };

    // The position rules of Ruling 11.
    private static bool FitsPosition(GedcomDate date, GedcomDateKind kind, DatePosition position)
    {
        switch (position)
        {
            case DatePosition.Exact:
                return kind == GedcomDateKind.Exact
                    && !date.Parsed.HasExtensionEpoch
                    && date.Start is { Day: not null, Month: not null, IsBce: false, DualYear: null } start
                    && start.Calendar.Raw.Length == 0;
            case DatePosition.Period:
                // PhraseOnly fits only as the 7.0 empty payload with a PHRASE, never as the 5.5.1 "(phrase)" form.
                return kind is GedcomDateKind.From or GedcomDateKind.To or GedcomDateKind.FromTo or GedcomDateKind.Empty
                    || (kind == GedcomDateKind.PhraseOnly && date.TextPhrase is null);
            default:
                return true;
        }
    }
}

/// <summary>The position rule (Ruling 11) a date's structure type id gives it.</summary>
internal enum DatePosition : byte
{
    /// <summary>Any kind of date fits.</summary>
    Any,

    /// <summary>An exact Gregorian date with day and month (<c>DATE-exact</c>, <c>HEAD-DATE</c>).</summary>
    Exact,

    /// <summary>A period, or an empty payload (<c>NO-DATE</c>, <c>DATA-EVEN-DATE</c>).</summary>
    Period,
}
