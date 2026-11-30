using Gedcom.Vector.Model;

namespace Gedcom.Vector.Dates;

/// <summary>The parsed form of a <see cref="GedcomDate"/>, built once and then shared read-only.</summary>
internal sealed class ParsedDate
{
    private SortRangeHolder? _sortRange;

    public ParsedDate(
        GedcomDateKind kind,
        DateValue? start,
        DateValue? end,
        string? textPhrase,
        bool validIn551,
        bool validIn70,
        bool hasExtensionEpoch)
    {
        Kind = kind;
        Start = start;
        End = end;
        TextPhrase = textPhrase;
        ValidIn551 = validIn551;
        ValidIn70 = validIn70;
        HasExtensionEpoch = hasExtensionEpoch;
        IsSortable = !hasExtensionEpoch
            && kind is not (GedcomDateKind.Empty or GedcomDateKind.PhraseOnly or GedcomDateKind.Unparsed)
            && start is not null
            && IsSortableDate(start)
            && (kind is not (GedcomDateKind.Between or GedcomDateKind.FromTo) || end is not null)
            && IsSortableDate(end);
    }

    /// <summary>The value for text that does not match the grammar.</summary>
    public static ParsedDate Unparsed { get; } = new(GedcomDateKind.Unparsed, null, null, null, false, false, false);

    public GedcomDateKind Kind { get; }

    public DateValue? Start { get; }

    public DateValue? End { get; }

    public string? TextPhrase { get; }

    public bool ValidIn551 { get; }

    public bool ValidIn70 { get; }

    /// <summary>Whether a date ends in a 7.0 extension epoch (<c>_X</c>). Its year numbering is unknown, so it does not sort.</summary>
    public bool HasExtensionEpoch { get; }

    /// <summary>
    /// Whether a sort range can be computed: every date has a known calendar, no extension epoch, and a year that
    /// calendar can number.
    /// </summary>
    public bool IsSortable { get; }

    /// <summary>Whether the sort range has been computed (including a computed null). For tests.</summary>
    internal bool HasCachedSortRange => Volatile.Read(ref _sortRange) is not null;

    /// <summary>The range of days the date may mean, computed on first access, or <see langword="null"/> when it is not sortable.</summary>
    public DateSortRange? SortRange
    {
        get
        {
            // Benign race: two threads may both compute equal holders; either may win.
            var holder = Volatile.Read(ref _sortRange);
            if (holder is null)
            {
                holder = new SortRangeHolder(ComputeSortRange());
                Volatile.Write(ref _sortRange, holder);
            }

            return holder.Value;
        }
    }

    private DateSortRange? ComputeSortRange()
    {
        if (!IsSortable || Start is not { } start || CalendarMath.DateRange(start) is not { } first)
        {
            return null;
        }

        var earliest = first.First;
        var latest = first.Last;
        switch (Kind)
        {
            case GedcomDateKind.Before or GedcomDateKind.To:
                return new DateSortRange(long.MinValue, latest);
            case GedcomDateKind.After or GedcomDateKind.From:
                return new DateSortRange(earliest, long.MaxValue);
            case GedcomDateKind.Between or GedcomDateKind.FromTo:
                if (End is not { } end || CalendarMath.DateRange(end) is not { } second)
                {
                    return null;
                }

                return new DateSortRange(Math.Min(earliest, second.First), Math.Max(latest, second.Last));
            default:
                return new DateSortRange(earliest, latest);
        }
    }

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

    private sealed class SortRangeHolder(DateSortRange? value)
    {
        public DateSortRange? Value { get; } = value;
    }
}
