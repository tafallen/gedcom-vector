using Gedcom.Vector.Dates;
using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Dates;

public class HebrewCalendarTests
{
    [Fact]
    public void HebrewDayNumbersMatchTheOldFormulaAcrossYearBoundaries()
    {
        long[] years = [1, 2, 5759, 5760, 5761, 5762];
        foreach (var year in years)
        {
            var (first, last) = CalendarMath.YearRange(GedcomCalendar.Hebrew, year);
            Assert.Equal(OldToJdn(year, 1, 1), first);
            Assert.Equal(OldToJdn(year, 13, (int)OldDaysInMonth(year, 13)), last);
            for (var month = 1; month <= 13; month++)
            {
                Assert.Equal(OldDaysInMonth(year, month), HebrewCalendarMath.DaysInMonth(year, month));
                for (var day = 1; day <= OldDaysInMonth(year, month); day++)
                {
                    Assert.Equal(OldToJdn(year, month, day), HebrewCalendarMath.ToJdn(year, month, day));
                }
            }
        }
    }

    // The formula as it stood before NewYear was computed once per call: the oracle.
    private const long JdnOffset = 347998;

    private static bool OldIsLeap(long year) => CalendarMath.FloorMod((7 * year) + 1, 19) < 7;

    private static long OldDaysInMonth(long year, int month) => month switch
    {
        1 or 5 or 8 or 10 => 30,
        4 or 9 or 11 or 13 => 29,
        2 => CalendarMath.FloorMod(OldYearLength(year), 10) == 5 ? 30 : 29,
        3 => CalendarMath.FloorMod(OldYearLength(year), 10) == 3 ? 29 : 30,
        6 => OldIsLeap(year) ? 30 : 29,
        7 => OldIsLeap(year) ? 29 : 0,
        12 => 30,
        _ => 0,
    };

    private static long OldToJdn(long year, int month, int day)
    {
        var jdn = OldNewYear(year) + day - 1;
        for (var m = 1; m < month; m++)
        {
            jdn += OldDaysInMonth(year, m);
        }

        return jdn;
    }

    private static long OldYearLength(long year) => OldNewYear(year + 1) - OldNewYear(year);

    private static long OldNewYear(long year) => JdnOffset + OldElapsedDays(year) + OldCorrection(year);

    private static long OldElapsedDays(long year)
    {
        var months = CalendarMath.FloorDiv((235 * year) - 234, 19);
        var parts = 12084 + (13753 * months);
        var day = (29 * months) + CalendarMath.FloorDiv(parts, 25920);
        return CalendarMath.FloorMod(3 * (day + 1), 7) < 3 ? day + 1 : day;
    }

    private static long OldCorrection(long year)
    {
        var current = OldElapsedDays(year);
        if (OldElapsedDays(year + 1) - current == 356)
        {
            return 2;
        }

        return current - OldElapsedDays(year - 1) == 382 ? 1 : 0;
    }
}
