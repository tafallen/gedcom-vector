using Gedcom.Vector.Model;

namespace Gedcom.Vector.Dates;

/// <summary>The parsed form of a <see cref="GedcomDate"/>, built once and then shared read-only.</summary>
internal sealed class ParsedDate
{
    public ParsedDate(
        GedcomDateKind kind,
        DateValue? start,
        DateValue? end,
        string? textPhrase,
        bool validIn551,
        bool validIn70)
    {
        Kind = kind;
        Start = start;
        End = end;
        TextPhrase = textPhrase;
        ValidIn551 = validIn551;
        ValidIn70 = validIn70;
        IsSortable = kind is not (GedcomDateKind.Empty or GedcomDateKind.PhraseOnly or GedcomDateKind.Unparsed)
            && IsSortableDate(start)
            && IsSortableDate(end);
    }

    /// <summary>The value for text that does not match the grammar.</summary>
    public static ParsedDate Unparsed { get; } = new(GedcomDateKind.Unparsed, null, null, null, false, false);

    public GedcomDateKind Kind { get; }

    public DateValue? Start { get; }

    public DateValue? End { get; }

    public string? TextPhrase { get; }

    public bool ValidIn551 { get; }

    public bool ValidIn70 { get; }

    /// <summary>Whether a sort range can be computed: every date has a known calendar and a year that calendar can number.</summary>
    public bool IsSortable { get; }

    private static bool IsSortableDate(DateValue? date)
    {
        if (date is not { } value)
        {
            return true;
        }

        if (value.Calendar.Known is not { } calendar)
        {
            return false;
        }

        long year = value.DualYear ?? value.Year;
        return CalendarMath.IsSortableYear(calendar, value.IsBce ? 1 - year : year);
    }
}
