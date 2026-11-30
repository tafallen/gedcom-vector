using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The diagnostics of a mapped date, time or age. Reading a value forces its parse (Plan 4 Ruling 1); each value raises
/// at most one code, in the order unparsed, not valid here, not sortable. A file of unknown version reads as 5.5.1, the
/// version <see cref="MapContext.Version"/> then holds.
/// </summary>
internal static class ValueChecks
{
    /// <summary>
    /// Checks a mapped date: <see cref="GedcomDiagnosticCode.UnparsedDate"/>, else
    /// <see cref="GedcomDiagnosticCode.ValueNotValidHere"/> when it is not valid in the file's version or breaks the
    /// position rule of <paramref name="typeId"/> (Ruling 11), else <see cref="GedcomDiagnosticCode.DateNotSortable"/>.
    /// </summary>
    internal static void CheckDate(GedcomDate date, GedcomStructure at, string typeId, MapContext context)
    {
        var kind = date.Kind;
        if (kind == GedcomDateKind.Unparsed)
        {
            context.Report(GedcomDiagnosticCode.UnparsedDate, at);
            return;
        }

        if (!date.IsValidIn(context.Version) || !FitsPosition(date, kind, typeId))
        {
            context.Report(GedcomDiagnosticCode.ValueNotValidHere, at);
            return;
        }

        if (kind is not (GedcomDateKind.Empty or GedcomDateKind.PhraseOnly) && !date.IsSortable)
        {
            context.Report(GedcomDiagnosticCode.DateNotSortable, at);
        }
    }

    /// <summary>Checks a mapped time: <see cref="GedcomDiagnosticCode.UnparsedTime"/>, else <see cref="GedcomDiagnosticCode.ValueNotValidHere"/>.</summary>
    internal static void CheckTime(GedcomTime time, GedcomStructure at, MapContext context)
    {
        if (!time.IsParsed)
        {
            context.Report(GedcomDiagnosticCode.UnparsedTime, at);
        }
        else if (!time.IsValidIn(context.Version))
        {
            context.Report(GedcomDiagnosticCode.ValueNotValidHere, at);
        }
    }

    /// <summary>Checks a mapped age: <see cref="GedcomDiagnosticCode.UnparsedAge"/>, else <see cref="GedcomDiagnosticCode.ValueNotValidHere"/>.</summary>
    internal static void CheckAge(GedcomAge age, GedcomStructure at, MapContext context)
    {
        if (age.Kind == GedcomAgeKind.Unparsed)
        {
            context.Report(GedcomDiagnosticCode.UnparsedAge, at);
        }
        else if (!age.IsValidIn(context.Version))
        {
            context.Report(GedcomDiagnosticCode.ValueNotValidHere, at);
        }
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
