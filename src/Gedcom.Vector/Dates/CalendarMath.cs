using Gedcom.Vector.Model;

namespace Gedcom.Vector.Dates;

/// <summary>Calendar-independent day number operations, dispatching on <see cref="GedcomCalendar"/>.</summary>
internal static class CalendarMath
{
    private const long FrenchFirstYear = 1;
    private const long FrenchLastYear = 14;

    public static long FloorDiv(long value, long divisor)
    {
        var quotient = value / divisor;
        return (value % divisor != 0 && (value < 0) != (divisor < 0)) ? quotient - 1 : quotient;
    }

    public static long FloorMod(long value, long divisor) => value - (FloorDiv(value, divisor) * divisor);

    /// <summary>Whether the year can be given a day number (a sort range).</summary>
    public static bool IsSortableYear(GedcomCalendar calendar, long year) => calendar switch
    {
        GedcomCalendar.Hebrew => year >= 1,
        GedcomCalendar.FrenchRepublican => year >= FrenchFirstYear && year <= FrenchLastYear,
        _ => true,
    };

    /// <summary>Whether the month exists in the year and the day is within it.</summary>
    public static bool IsValidDay(GedcomCalendar calendar, long year, int month, int day) =>
        month >= 1 && month <= MonthSlots(calendar) && day >= 1 && day <= DaysInMonth(calendar, year, month);

    /// <summary>The first and last day of a sortable year.</summary>
    public static (long First, long Last) YearRange(GedcomCalendar calendar, long year)
    {
        var lastMonth = MonthSlots(calendar);
        return (ToJdn(calendar, year, 1, 1), ToJdn(calendar, year, lastMonth, DaysInMonth(calendar, year, lastMonth)));
    }

    /// <summary>The first and last day of a month in a sortable year.</summary>
    public static (long First, long Last) MonthRange(GedcomCalendar calendar, long year, int month) =>
        (ToJdn(calendar, year, month, 1), ToJdn(calendar, year, month, DaysInMonth(calendar, year, month)));

    /// <summary>The inclusive Julian Day Number range of one date value, or <see langword="null"/> when it has no sort range.</summary>
    public static (long First, long Last)? DateRange(DateValue date)
    {
        if (date.Calendar.Known is not { } calendar)
        {
            return null;
        }

        long year = date.DualYear ?? date.Year;
        if (date.IsBce)
        {
            year = 1 - year;
        }

        if (!IsSortableYear(calendar, year))
        {
            return null;
        }

        if (date.Month is not { } month)
        {
            return YearRange(calendar, year);
        }

        if (date.Day is not { } day)
        {
            return MonthRange(calendar, year, month);
        }

        var jdn = ToJdn(calendar, year, month, day);
        return (jdn, jdn);
    }

    // Month numbers a year can use. A Hebrew year that is not a leap year still numbers ELL as 13; ADS is empty.
    private static int MonthSlots(GedcomCalendar calendar) =>
        calendar is GedcomCalendar.Hebrew or GedcomCalendar.FrenchRepublican ? 13 : 12;

    private static int DaysInMonth(GedcomCalendar calendar, long year, int month) => calendar switch
    {
        GedcomCalendar.Gregorian => GregorianCalendarMath.DaysInMonth(year, month),
        GedcomCalendar.Julian => JulianCalendarMath.DaysInMonth(year, month),
        GedcomCalendar.Hebrew => HebrewCalendarMath.DaysInMonth(year, month),
        _ => FrenchRepublicanCalendarMath.DaysInMonth(year, month),
    };

    /// <summary>The Julian Day Number of a valid day.</summary>
    public static long ToJdn(GedcomCalendar calendar, long year, int month, int day) => calendar switch
    {
        GedcomCalendar.Gregorian => GregorianCalendarMath.ToJdn(year, month, day),
        GedcomCalendar.Julian => JulianCalendarMath.ToJdn(year, month, day),
        GedcomCalendar.Hebrew => HebrewCalendarMath.ToJdn(year, month, day),
        _ => FrenchRepublicanCalendarMath.ToJdn(year, month, day),
    };
}
