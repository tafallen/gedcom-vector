using System.Globalization;
using Gedcom.Vector.Dates;
using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Dates;

public class CalendarMathTests
{
    private const long TicksPerDay = TimeSpan.TicksPerDay;
    private const long JdnOfDayZero = 1721426;

    private static long JdnOf(DateTime date) => (date.Ticks / TicksPerDay) + JdnOfDayZero;

    private static void CheckGregorianAndJulian(DateTime day, GregorianCalendar gregorian, JulianCalendar julian)
    {
        var jdn = JdnOf(day);
        Assert.Equal(
            jdn,
            GregorianCalendarMath.ToJdn(gregorian.GetYear(day), gregorian.GetMonth(day), gregorian.GetDayOfMonth(day)));
        Assert.Equal(
            jdn,
            JulianCalendarMath.ToJdn(julian.GetYear(day), julian.GetMonth(day), julian.GetDayOfMonth(day)));
    }

    [Fact]
    public void GregorianAndJulianMatchTheFrameworkCalendars()
    {
        var gregorian = new GregorianCalendar();
        var julian = new JulianCalendar();

        var start = new DateTime(1583, 1, 1);
        var end = new DateTime(2239, 9, 29);
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            CheckGregorianAndJulian(day, gregorian, julian);
        }

        var first = new DateTime(1, 1, 3);
        var totalDays = (int)((new DateTime(9999, 12, 31) - first).TotalDays);
        for (var offset = 0; offset <= totalDays; offset += 97)
        {
            CheckGregorianAndJulian(first.AddDays(offset), gregorian, julian);
        }
    }

    [Fact]
    public void HebrewMatchesTheFrameworkCalendar()
    {
        var hebrew = new HebrewCalendar();
        var start = new DateTime(1583, 1, 1);
        var end = new DateTime(2239, 9, 29);
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            var year = hebrew.GetYear(day);
            var month = hebrew.GetMonth(day);
            if (!hebrew.IsLeapYear(year) && month > 6)
            {
                month++;
            }

            Assert.Equal(JdnOf(day), HebrewCalendarMath.ToJdn(year, month, hebrew.GetDayOfMonth(day)));
        }
    }

    [Theory]
    [InlineData(GedcomCalendar.Gregorian, 2000, 1, 1, 2451545L)]
    [InlineData(GedcomCalendar.Gregorian, 1582, 10, 15, 2299161L)]
    [InlineData(GedcomCalendar.Julian, 1582, 10, 4, 2299160L)]
    [InlineData(GedcomCalendar.Julian, -4712, 1, 1, 0L)]
    [InlineData(GedcomCalendar.Gregorian, 0, 1, 1, 1721060L)]
    [InlineData(GedcomCalendar.Gregorian, 1792, 9, 22, 2375840L)]
    [InlineData(GedcomCalendar.Hebrew, 5785, 1, 1, 2460587L)]
    [InlineData(GedcomCalendar.Hebrew, 5784, 6, 1, 2460351L)]
    [InlineData(GedcomCalendar.Hebrew, 5784, 7, 1, 2460381L)]
    [InlineData(GedcomCalendar.Hebrew, 5785, 6, 1, 2460736L)]
    [InlineData(GedcomCalendar.Hebrew, 5785, 8, 1, 2460765L)]
    public void AnchorDates(GedcomCalendar calendar, long year, int month, int day, long jdn)
    {
        Assert.True(CalendarMath.IsValidDay(calendar, year, month, day));
        Assert.Equal(jdn, ToJdn(calendar, year, month, day));
    }

    [Theory]
    [InlineData(1, 1, 1, 2375840L)]
    [InlineData(11, 13, 6, 2379857L)]
    [InlineData(12, 1, 1, 2379858L)]
    [InlineData(13, 3, 11, 2380293L)]
    [InlineData(14, 1, 1, 2380588L)]
    [InlineData(14, 4, 10, 2380687L)]
    public void FrenchRepublicanMatchesTheHistoricalConcordance(long year, int month, int day, long jdn)
    {
        Assert.Equal(jdn, FrenchRepublicanCalendarMath.ToJdn(year, month, day));
    }

    [Fact]
    public void FrenchRepublicanYearStartsMatchTheConcordance()
    {
        // The September day on which each of years I to XIV starts, in 1792 to 1805.
        int[] days = [22, 22, 22, 23, 22, 22, 22, 23, 23, 23, 23, 24, 23, 23];
        for (var year = 1; year <= 14; year++)
        {
            var expected = GregorianCalendarMath.ToJdn(1791 + year, 9, days[year - 1]);
            Assert.Equal(expected, FrenchRepublicanCalendarMath.ToJdn(year, 1, 1));
        }
    }

    [Fact]
    public void DaysInMonthRules()
    {
        Assert.Equal(28, GregorianCalendarMath.DaysInMonth(1900, 2));
        Assert.Equal(29, GregorianCalendarMath.DaysInMonth(2000, 2));
        Assert.Equal(29, JulianCalendarMath.DaysInMonth(1900, 2));

        Assert.Equal(355, HebrewYearLength(5785));
        Assert.Equal(383, HebrewYearLength(5784));
        Assert.Equal(0, HebrewCalendarMath.DaysInMonth(5785, 7));
        Assert.Equal(30, HebrewCalendarMath.DaysInMonth(5784, 6));
        Assert.Equal(29, HebrewCalendarMath.DaysInMonth(5785, 6));
        Assert.Equal(12, HebrewCalendarMath.MonthsInYear(5785));
        Assert.Equal(13, HebrewCalendarMath.MonthsInYear(5784));

        Assert.Equal(6, FrenchRepublicanCalendarMath.DaysInMonth(11, 13));
        Assert.Equal(5, FrenchRepublicanCalendarMath.DaysInMonth(12, 13));
    }

    [Fact]
    public void HugeYearsDoNotOverflow()
    {
        foreach (var calendar in new[] { GedcomCalendar.Gregorian, GedcomCalendar.Julian, GedcomCalendar.Hebrew })
        {
            var first = ToJdn(calendar, int.MaxValue, 1, 1);
            var second = ToJdn(calendar, int.MaxValue, 2, 1);
            Assert.True(first < second);
        }
    }

    [Fact]
    public void NegativeYearsUseFloorArithmetic()
    {
        Assert.Equal(29, JulianCalendarMath.DaysInMonth(-4, 2));
        Assert.Equal(28, JulianCalendarMath.DaysInMonth(-2, 2));
        Assert.Equal(
            JulianCalendarMath.ToJdn(-1, 1, 1) + 365,
            JulianCalendarMath.ToJdn(0, 1, 1));
        Assert.Equal(
            GregorianCalendarMath.ToJdn(-1, 1, 1) + 365,
            GregorianCalendarMath.ToJdn(0, 1, 1));
        Assert.Equal(
            GregorianCalendarMath.ToJdn(0, 1, 1) + 366,
            GregorianCalendarMath.ToJdn(1, 1, 1));
        Assert.Equal(29, GregorianCalendarMath.DaysInMonth(-400, 2));
        Assert.Equal(28, GregorianCalendarMath.DaysInMonth(-100, 2));
    }

    [Fact]
    public void ValidityChecksMonthAndDay()
    {
        Assert.False(CalendarMath.IsValidDay(GedcomCalendar.Gregorian, 1900, 2, 29));
        Assert.True(CalendarMath.IsValidDay(GedcomCalendar.Julian, 1900, 2, 29));
        Assert.False(CalendarMath.IsValidDay(GedcomCalendar.Gregorian, 1900, 13, 1));
        Assert.False(CalendarMath.IsValidDay(GedcomCalendar.Gregorian, 1900, 1, 0));
        Assert.False(CalendarMath.IsValidDay(GedcomCalendar.Hebrew, 5785, 7, 1));
        Assert.True(CalendarMath.IsValidDay(GedcomCalendar.Hebrew, 5784, 7, 29));
        Assert.True(CalendarMath.IsValidDay(GedcomCalendar.Hebrew, 5785, 13, 29));
        Assert.False(CalendarMath.IsValidDay(GedcomCalendar.Hebrew, 5785, 14, 1));
        Assert.True(CalendarMath.IsValidDay(GedcomCalendar.FrenchRepublican, 12, 13, 5));
        Assert.False(CalendarMath.IsValidDay(GedcomCalendar.FrenchRepublican, 12, 13, 6));
        Assert.True(CalendarMath.IsValidDay(GedcomCalendar.FrenchRepublican, 99, 13, 6));
        Assert.True(CalendarMath.IsValidDay(GedcomCalendar.FrenchRepublican, 99, 12, 30));
    }

    [Fact]
    public void SortableYears()
    {
        Assert.True(CalendarMath.IsSortableYear(GedcomCalendar.Gregorian, -500));
        Assert.True(CalendarMath.IsSortableYear(GedcomCalendar.Julian, 0));
        Assert.False(CalendarMath.IsSortableYear(GedcomCalendar.Hebrew, 0));
        Assert.True(CalendarMath.IsSortableYear(GedcomCalendar.Hebrew, 1));
        Assert.False(CalendarMath.IsSortableYear(GedcomCalendar.FrenchRepublican, 0));
        Assert.True(CalendarMath.IsSortableYear(GedcomCalendar.FrenchRepublican, 1));
        Assert.True(CalendarMath.IsSortableYear(GedcomCalendar.FrenchRepublican, 14));
        Assert.False(CalendarMath.IsSortableYear(GedcomCalendar.FrenchRepublican, 15));
    }

    [Fact]
    public void RangesCoverTheYearAndMonth()
    {
        var year = CalendarMath.YearRange(GedcomCalendar.Gregorian, 2000);
        Assert.Equal(2451545L, year.First);
        Assert.Equal(2451545L + 365, year.Last);

        var feb = CalendarMath.MonthRange(GedcomCalendar.Gregorian, 2000, 2);
        Assert.Equal(2451545L + 31, feb.First);
        Assert.Equal(feb.First + 28, feb.Last);

        var hebrew = CalendarMath.YearRange(GedcomCalendar.Hebrew, 5785);
        Assert.Equal(2460587L, hebrew.First);
        Assert.Equal(2460587L + 355 - 1, hebrew.Last);

        var french = CalendarMath.YearRange(GedcomCalendar.FrenchRepublican, 11);
        Assert.Equal(2379492L, french.First);
        Assert.Equal(2379857L, french.Last);

        var comp = CalendarMath.MonthRange(GedcomCalendar.FrenchRepublican, 12, 13);
        Assert.Equal(5, comp.Last - comp.First + 1);
    }

    private static long ToJdn(GedcomCalendar calendar, long year, int month, int day) => calendar switch
    {
        GedcomCalendar.Gregorian => GregorianCalendarMath.ToJdn(year, month, day),
        GedcomCalendar.Julian => JulianCalendarMath.ToJdn(year, month, day),
        GedcomCalendar.Hebrew => HebrewCalendarMath.ToJdn(year, month, day),
        _ => FrenchRepublicanCalendarMath.ToJdn(year, month, day),
    };

    private static long HebrewYearLength(long year) =>
        HebrewCalendarMath.ToJdn(year + 1, 1, 1) - HebrewCalendarMath.ToJdn(year, 1, 1);
}
