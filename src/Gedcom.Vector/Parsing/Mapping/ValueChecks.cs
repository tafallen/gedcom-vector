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
    internal static GedcomDiagnosticCode? DateCode(GedcomDate date, string typeId, GedcomSpecVersion version)
    {
        var kind = date.Kind;
        if (kind == GedcomDateKind.Unparsed)
        {
            return GedcomDiagnosticCode.UnparsedDate;
        }

        if (!date.IsValidIn(version) || !FitsPosition(date, kind, typeId))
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

    // The position rules of Ruling 11. Every other type id takes any kind.
    private static bool FitsPosition(GedcomDate date, GedcomDateKind kind, string typeId)
    {
        switch (typeId)
        {
            case "DATE-exact":
            case "HEAD-DATE":
                return kind == GedcomDateKind.Exact
                    && !date.Parsed.HasExtensionEpoch
                    && date.Start is { Day: not null, Month: not null, IsBce: false, DualYear: null } start
                    && start.Calendar.Raw.Length == 0;
            case "NO-DATE":
            case "DATA-EVEN-DATE":
                // PhraseOnly fits only as the 7.0 empty payload with a PHRASE, never as the 5.5.1 "(phrase)" form.
                return kind is GedcomDateKind.From or GedcomDateKind.To or GedcomDateKind.FromTo or GedcomDateKind.Empty
                    || (kind == GedcomDateKind.PhraseOnly && date.TextPhrase is null);
            default:
                return true;
        }
    }
}
