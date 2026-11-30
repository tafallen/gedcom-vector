namespace Gedcom.Vector.Model;

/// <summary>One calendar date inside a GEDCOM date value (7.0 <c>date</c>, 5.5.1 <c>DATE</c>).</summary>
/// <param name="Calendar">
/// The calendar. <see cref="GedcomEnumValue{TEnum}.Raw"/> is the calendar text as written (a 5.5.1 escape such as
/// <c>@#DJULIAN@</c>, a 7.0 keyword such as <c>JULIAN</c>, or an extension tag), and <c>""</c> when the default
/// Gregorian calendar is implied. <see cref="GedcomEnumValue{TEnum}.Known"/> is <see langword="null"/> for an extension
/// calendar.
/// </param>
/// <param name="Year">The year as written. With <paramref name="IsBce"/> it counts back from 1 BCE.</param>
/// <param name="Month">
/// The month number in the calendar's own order (<c>JAN</c> 1, Hebrew <c>TSH</c> 1 to <c>ELL</c> 13, French Republican
/// <c>VEND</c> 1 to <c>COMP</c> 13), or <see langword="null"/> when no month is given or the calendar is an extension.
/// </param>
/// <param name="Day">The day of the month, or <see langword="null"/> when no day is given or the calendar is an extension.</param>
/// <param name="IsBce">Whether the year has a before-common-era epoch (<c>BCE</c>, 5.5.1 <c>B.C.</c>).</param>
/// <param name="DualYear">The later year of a 5.5.1 dual year in full (<c>1699/00</c> gives 1700), otherwise <see langword="null"/>.</param>
public readonly record struct DateValue(
    GedcomEnumValue<GedcomCalendar> Calendar,
    int Year,
    int? Month,
    int? Day,
    bool IsBce,
    int? DualYear);
