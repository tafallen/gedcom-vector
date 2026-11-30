using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Dates;

public class GedcomDateSortRangeTests
{
    public static TheoryData<string, long, long> SortRangeRows => new()
    {
        { "1 JAN 2000", 2451545, 2451545 },
        { "1900", 2415021, 2415385 },
        { "FEB 1900", 2415052, 2415079 },
        { "ABT 1900", 2415021, 2415385 },
        { "BEF 1900", long.MinValue, 2415385 },
        { "TO 1900", long.MinValue, 2415385 },
        { "AFT 1900", 2415021, long.MaxValue },
        { "FROM 1900", 2415021, long.MaxValue },
        { "BET 1700 AND 1900", 2341973, 2415385 },
        { "BET 1900 AND 1700", 2341973, 2415385 },
        { "FROM 1700 TO 1900", 2341973, 2415385 },
        { "INT 1900 (x)", 2415021, 2415385 },
        { "@#DJULIAN@ 4 OCT 1582", 2299160, 2299160 },
        { "15 OCT 1582", 2299161, 2299161 },
        { "1 JAN 1699/00", 2341973, 2341973 },
        { "@#DJULIAN@ 1700", 2341983, 2342348 },
        { "BET @#DJULIAN@ 1700 AND 1700", 2341973, 2342348 },
        { "@#DHEBREW@ 1 TSH 5785", 2460587, 2460587 },
        { "@#DHEBREW@ 5785", 2460587, 2460941 },
        { "@#DHEBREW@ ADR 5785", 2460736, 2460764 },
        { "@#DFRENCH R@ 11 FRIM 13", 2380293, 2380293 },
        { "@#DFRENCH R@ 14", 2380588, 2380952 },
        { "1 JAN 1 B.C.", 1721060, 1721060 },
        { "@#DJULIAN@ 1 JAN 4713 B.C.", 0, 0 },
        { "BET 1910 AND 1900", 2415021, 2419037 },
        { "@#DHEBREW@ 1 ADR 5784", 2460351, 2460351 },
        { "@#DHEBREW@ 1 ADS 5784", 2460381, 2460381 },
        { "BEF 44 B.C.", long.MinValue, 1705719 },
        { "AFT 1699/00", 2341973, long.MaxValue },
    };

    [Theory]
    [MemberData(nameof(SortRangeRows))]
    public void SortRangeMatchesTheExpectedDays(string raw, long earliest, long latest)
    {
        var date = new GedcomDate(raw);

        Assert.True(date.IsSortable);
        Assert.Equal(new DateSortRange(earliest, latest), date.SortRange);
    }

    [Fact]
    public void MixedCalendarsTakeTheSmallerEarliestAndLargerLatest()
    {
        var first = new GedcomDate("@#DJULIAN@ 1700").SortRange!.Value;
        var second = new GedcomDate("1701").SortRange!.Value;

        var range = new GedcomDate("BET @#DJULIAN@ 1700 AND 1701").SortRange!.Value;

        Assert.Equal(Math.Min(first.EarliestJdn, second.EarliestJdn), range.EarliestJdn);
        Assert.Equal(Math.Max(first.LatestJdn, second.LatestJdn), range.LatestJdn);
    }

    [Theory]
    [InlineData("")]
    [InlineData("(x)")]
    [InlineData("@#DUNKNOWN@ 1900")]
    [InlineData("_MARTIAN 12")]
    [InlineData("@#DFRENCH R@ 15")]
    [InlineData("1900?")]
    public void NoSortRangeRows(string raw)
    {
        var date = new GedcomDate(raw);

        Assert.Null(date.SortRange);
        Assert.False(date.IsSortable);
    }

    [Fact]
    public void HugeYearHasAFiniteRange()
    {
        var range = new GedcomDate("1 JAN 2147483647").SortRange;

        Assert.NotNull(range);
        Assert.True(range.Value.EarliestJdn > 0);
    }

    [Fact]
    public void SortRangeIsLazy()
    {
        var date = new GedcomDate("1900");

        _ = date.Kind;
        _ = date.IsSortable;
        Assert.False(date.CachedParse!.HasCachedSortRange);

        _ = date.SortRange;
        Assert.True(date.CachedParse!.HasCachedSortRange);
    }

    [Fact]
    public void ANullSortRangeIsCachedToo()
    {
        var date = new GedcomDate("_MARTIAN 12");

        Assert.Null(date.SortRange);
        Assert.True(date.CachedParse!.HasCachedSortRange);
    }

    [Fact]
    public void ParallelFirstAccessGivesIdenticalRanges()
    {
        var date = new GedcomDate("BET @#DHEBREW@ 5785 AND 1900");
        var results = new DateSortRange?[8];

        Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => results[i] = date.SortRange);

        Assert.All(results, r => Assert.Equal(results[0], r));
        Assert.NotNull(results[0]);
    }
}
