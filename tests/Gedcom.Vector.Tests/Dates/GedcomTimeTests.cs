using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Dates;

public class GedcomTimeTests
{
    public static TheoryData<string, int, int, int?, string?, bool, bool, bool> TimeRows => new()
    {
        { "12:34", 12, 34, null, null, false, true, true },
        { "1:02", 1, 2, null, null, false, true, true },
        { "00:00", 0, 0, null, null, false, true, true },
        { "23:59:59", 23, 59, 59, null, false, true, true },
        { "12:34:56", 12, 34, 56, null, false, true, true },
        { "12:34:56.05", 12, 34, 56, "05", false, true, true },
        { "12:34:56Z", 12, 34, 56, null, true, false, true },
        { "12:34:56.789Z", 12, 34, 56, "789", true, false, true },
        { "12:34Z", 12, 34, null, null, true, false, true },
        { "12:34z", 12, 34, null, null, true, false, false },
        { " 12:34", 12, 34, null, null, false, false, false },
        { "12:34:56Z ", 12, 34, 56, null, true, false, false },
        { " 1:02  ", 1, 2, null, null, false, false, false },
    };

    public static TheoryData<string> UnparsedTimeRows => new()
    {
        "",
        "  ",
        "24:00",
        "12:60",
        "12:5",
        "12:34:60",
        "12:34:56.",
        "noon",
        "123:45",
        "12:34.5",
        "12:34:56Zx",
        "12:34:5",
        "12-34",
    };

    [Theory]
    [MemberData(nameof(TimeRows))]
    public void ParsesTheForm(string raw, int hour, int minute, int? second, string? fraction, bool isUtc, bool valid551, bool valid70)
    {
        var time = new GedcomTime(raw);

        Assert.True(time.IsParsed);
        Assert.Equal(hour, time.Hour);
        Assert.Equal(minute, time.Minute);
        Assert.Equal(second, time.Second);
        Assert.Equal(fraction, time.Fraction);
        Assert.Equal(isUtc, time.IsUtc);
        Assert.Equal(valid551, time.IsValidIn(GedcomSpecVersion.Gedcom551));
        Assert.Equal(valid70, time.IsValidIn(GedcomSpecVersion.Gedcom70));
        Assert.Equal(raw, time.Raw);
    }

    [Theory]
    [MemberData(nameof(UnparsedTimeRows))]
    public void UnparsedTimeHasNoMembers(string raw)
    {
        var time = new GedcomTime(raw);

        Assert.False(time.IsParsed);
        Assert.Null(time.Hour);
        Assert.Null(time.Minute);
        Assert.Null(time.Second);
        Assert.Null(time.Fraction);
        Assert.False(time.IsUtc);
        Assert.False(time.IsValidIn(GedcomSpecVersion.Gedcom551));
        Assert.False(time.IsValidIn(GedcomSpecVersion.Gedcom70));
    }

    [Fact]
    public void FractionKeepsLeadingZerosAndLength()
    {
        Assert.Equal("05", new GedcomTime("1:02:03.05").Fraction);
        Assert.Equal("5", new GedcomTime("1:02:03.5").Fraction);
    }

    [Fact]
    public void IsValidInRejectsAnUndefinedVersion()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GedcomTime("12:34").IsValidIn((GedcomSpecVersion)99));
    }

    [Fact]
    public void ParsingIsLazyAndCachedOnce()
    {
        var time = new GedcomTime("12:34");
        Assert.Null(time.CachedParse);

        _ = time.Hour;
        var first = time.CachedParse;

        Assert.NotNull(first);
        Assert.Same(first, time.Parsed);
        Assert.Same(first, time.CachedParse);
    }

    [Fact]
    public void EqualityIgnoresTheParseCache()
    {
        var parsed = new GedcomTime("12:34");
        var fresh = new GedcomTime("12:34");
        _ = parsed.Hour;

        Assert.Equal(parsed, fresh);
        Assert.Equal(parsed.GetHashCode(), fresh.GetHashCode());
        Assert.NotEqual(parsed, new GedcomTime("12:35"));
        Assert.NotEqual(parsed, new GedcomTime("12:34z"));
    }

    [Fact]
    public void WithDropsTheCache()
    {
        var time = new GedcomTime("12:34");
        _ = time.Hour;

        var copy = time with { };

        Assert.Null(copy.CachedParse);
        Assert.Equal("12:34", copy.Raw);
        Assert.Equal(12, copy.Hour);
    }

    [Fact]
    public async Task ParallelFirstAccessGivesIdenticalResults()
    {
        var time = new GedcomTime("12:34:56.78Z");
        var tasks = Enumerable.Range(0, 8).Select(_ => Task.Run(() => (time.Hour, time.Second, time.Fraction, time.IsUtc))).ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.All(results, r => Assert.Equal(((int?)12, (int?)56, "78", true), (r.Hour, r.Second, r.Fraction, r.IsUtc)));
    }

    [Fact]
    public void ParsingNeverThrowsOnHostileInput()
    {
        foreach (var raw in new[] { "99999999999:00", "1:2:3:4", ":::", "\0", "12:34:56.99999999999999999999999Z" })
        {
            var time = new GedcomTime(raw);
            _ = time.IsParsed;
        }
    }

    [Fact]
    public void ToStringDoesNotParse()
    {
        var time = new GedcomTime("12:34");

        Assert.Contains("12:34", time.ToString(), StringComparison.Ordinal);
        Assert.Null(time.CachedParse);
    }
}
