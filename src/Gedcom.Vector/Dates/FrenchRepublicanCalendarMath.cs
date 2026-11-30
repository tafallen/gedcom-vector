namespace Gedcom.Vector.Dates;

/// <summary>
/// Day numbers for the French Republican calendar. Months are <c>VEND</c> 1 to <c>FRUC</c> 12 and <c>COMP</c> 13.
/// Only years 1 to 14 (22 Sep 1792 to 31 Dec 1805) are defined, with the historical leap years III, VII and XI.
/// </summary>
internal static class FrenchRepublicanCalendarMath
{
    private const long Year1Jdn = 2375840;

    public static int MonthsInYear(long year) => 13;

    public static int DaysInMonth(long year, int month) => month switch
    {
        13 => IsSextile(year) ? 6 : 5,
        >= 1 and <= 12 => 30,
        _ => 0,
    };

    /// <summary>Returns the day number. Meaningful only for years 1 to 14; callers check the year first.</summary>
    public static long ToJdn(long year, int month, int day) =>
        YearStart(year) + ((month - 1) * 30L) + day - 1;

    // Years outside 1 to 14 have no defined leap rule; COMP is given its full 6 days so the date is accepted as valid.
    private static bool IsSextile(long year) => year is 3 or 7 or 11 or < 1 or > 14;

    private static long YearStart(long year)
    {
        var sextilesBefore = (year > 3 ? 1 : 0) + (year > 7 ? 1 : 0) + (year > 11 ? 1 : 0);
        return Year1Jdn + (365 * (year - 1)) + sextilesBefore;
    }
}
