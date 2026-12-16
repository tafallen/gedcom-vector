namespace Gedcom.Vector.Dates;

/// <summary>
/// Day numbers for the Hebrew calendar (Reingold and Dershowitz). Months use GEDCOM order:
/// <c>TSH</c> 1 to <c>ELL</c> 13, with <c>ADS</c> (7) empty in a year that is not a leap year.
/// </summary>
internal static class HebrewCalendarMath
{
    private const long JdnOffset = 347998;

    public static bool IsLeapYear(long year) => CalendarMath.FloorMod((7 * year) + 1, 19) < 7;

    public static int MonthsInYear(long year) => IsLeapYear(year) ? 13 : 12;

    public static int DaysInMonth(long year, int month) => month is 2 or 3
        ? DaysInMonth(year, month, YearLength(year))
        : DaysInMonth(year, month, 0);

    // The length of the year matters only to months 2 and 3 (CSH, KSL); every other month ignores it.
    private static int DaysInMonth(long year, int month, long yearLength) => month switch
    {
        1 or 5 or 8 or 10 => 30,
        4 or 9 or 11 or 13 => 29,
        2 => CalendarMath.FloorMod(yearLength, 10) == 5 ? 30 : 29,
        3 => CalendarMath.FloorMod(yearLength, 10) == 3 ? 29 : 30,
        6 => IsLeapYear(year) ? 30 : 29,
        7 => IsLeapYear(year) ? 29 : 0,
        12 => 30,
        _ => 0,
    };

    // The new year of this year and of the next are each computed once for the whole call.
    public static long ToJdn(long year, int month, int day)
    {
        var newYear = NewYear(year);
        var jdn = newYear + day - 1;
        if (month <= 1)
        {
            return jdn;
        }

        var yearLength = NewYear(year + 1) - newYear;
        for (var m = 1; m < month; m++)
        {
            jdn += DaysInMonth(year, m, yearLength);
        }

        return jdn;
    }

    private static long YearLength(long year) => NewYear(year + 1) - NewYear(year);

    private static long NewYear(long year) => JdnOffset + ElapsedDays(year) + Correction(year);

    private static long ElapsedDays(long year)
    {
        var months = CalendarMath.FloorDiv((235 * year) - 234, 19);
        var parts = 12084 + (13753 * months);
        var day = (29 * months) + CalendarMath.FloorDiv(parts, 25920);
        return CalendarMath.FloorMod(3 * (day + 1), 7) < 3 ? day + 1 : day;
    }

    private static long Correction(long year)
    {
        var current = ElapsedDays(year);
        if (ElapsedDays(year + 1) - current == 356)
        {
            return 2;
        }

        return current - ElapsedDays(year - 1) == 382 ? 1 : 0;
    }
}
