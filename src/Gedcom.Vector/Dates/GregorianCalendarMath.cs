namespace Gedcom.Vector.Dates;

/// <summary>Day numbers for the proleptic Gregorian calendar. Years are astronomical: 1 BCE is 0.</summary>
internal static class GregorianCalendarMath
{
    public static int MonthsInYear(long year) => 12;

    public static bool IsLeapYear(long year) =>
        CalendarMath.FloorMod(year, 4) == 0
        && (CalendarMath.FloorMod(year, 100) != 0 || CalendarMath.FloorMod(year, 400) == 0);

    public static int DaysInMonth(long year, int month) => month switch
    {
        2 => IsLeapYear(year) ? 29 : 28,
        4 or 6 or 9 or 11 => 30,
        >= 1 and <= 12 => 31,
        _ => 0,
    };

    public static long ToJdn(long year, int month, int day)
    {
        long a = (14 - month) / 12;
        var y = year + 4800 - a;
        var m = month + (12 * a) - 3;
        return day + (((153 * m) + 2) / 5) + (365 * y)
            + CalendarMath.FloorDiv(y, 4) - CalendarMath.FloorDiv(y, 100) + CalendarMath.FloorDiv(y, 400) - 32045;
    }
}
