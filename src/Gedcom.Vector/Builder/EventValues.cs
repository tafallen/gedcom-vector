using Gedcom.Vector.Model;

namespace Gedcom.Vector.Builder;

/// <summary>The date and place a builder was given for one event.</summary>
internal sealed class EventValues
{
    private string? _date;
    private string? _place;

    /// <summary>Replaces the date, and the place unless <paramref name="place"/> is null.</summary>
    public void Set(string? date, string? place)
    {
        _date = date;
        _place = place ?? _place;
    }

    /// <summary>Fills <paramref name="detail"/> and returns whether there was a date or a place.</summary>
    public bool Fill(EventDetail detail)
    {
        // White space around a date is not part of it: the date grammar has none.
        if (GedcomBuilder.TrimmedOrNull(_date) is { } date)
        {
            detail.Date = new GedcomDate(date);
        }

        if (GedcomBuilder.NullIfBlank(_place) is { } place)
        {
            detail.Place = new Place { Name = place };
        }

        return detail.Date is not null || detail.Place is not null;
    }
}
