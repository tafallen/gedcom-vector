using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Dates;

public class GedcomAgeTests
{
    public static TheoryData<string, GedcomAgeKind, AgeBound, int?, int?, int?, int?, bool, bool> AgeRows => new()
    {
        { "10y", GedcomAgeKind.Duration, AgeBound.None, 10, null, null, null, true, true },
        { "> 10y 3m", GedcomAgeKind.Duration, AgeBound.GreaterThan, 10, 3, null, null, true, true },
        { "<1y 2m 3w 4d", GedcomAgeKind.Duration, AgeBound.LessThan, 1, 2, 3, 4, false, false },
        { "< 1y 2m 3w 4d", GedcomAgeKind.Duration, AgeBound.LessThan, 1, 2, 3, 4, false, true },
        { "<1y", GedcomAgeKind.Duration, AgeBound.LessThan, 1, null, null, null, true, false },
        { "<10y", GedcomAgeKind.Duration, AgeBound.LessThan, 10, null, null, null, true, false },
        { "< 10y", GedcomAgeKind.Duration, AgeBound.LessThan, 10, null, null, null, true, true },
        { "3w", GedcomAgeKind.Duration, AgeBound.None, null, null, 3, null, false, true },
        { "4d", GedcomAgeKind.Duration, AgeBound.None, null, null, null, 4, true, true },
        { "0y 0m 0d", GedcomAgeKind.Duration, AgeBound.None, 0, 0, null, 0, true, true },
        { "CHILD", GedcomAgeKind.Child, AgeBound.None, null, null, null, null, true, false },
        { "INFANT", GedcomAgeKind.Infant, AgeBound.None, null, null, null, null, true, false },
        { "STILLBORN", GedcomAgeKind.Stillborn, AgeBound.None, null, null, null, null, true, false },
        { "child", GedcomAgeKind.Child, AgeBound.None, null, null, null, null, false, false },
        { "Stillborn", GedcomAgeKind.Stillborn, AgeBound.None, null, null, null, null, false, false },
        { "", GedcomAgeKind.Empty, AgeBound.None, null, null, null, null, false, true },
        { "10Y", GedcomAgeKind.Duration, AgeBound.None, 10, null, null, null, false, false },
        { "10y  3m", GedcomAgeKind.Duration, AgeBound.None, 10, 3, null, null, false, false },
        { " 10y", GedcomAgeKind.Duration, AgeBound.None, 10, null, null, null, false, false },
        { "10y ", GedcomAgeKind.Duration, AgeBound.None, 10, null, null, null, false, false },
        { ">  10y", GedcomAgeKind.Duration, AgeBound.GreaterThan, 10, null, null, null, false, false },
        { "10y3m", GedcomAgeKind.Duration, AgeBound.None, 10, 3, null, null, false, false },
        { "2147483647y", GedcomAgeKind.Duration, AgeBound.None, int.MaxValue, null, null, null, true, true },
    };

    public static TheoryData<string> UnparsedAgeRows => new()
    {
        "10y 10y",
        "3m 10y",
        "abc",
        "> CHILD",
        "99999999999y",
        "2147483648y",
        "10",
        "y",
        "<",
        "10yx",
        "10 y",
        "-1y",
        "CHILD 1y",
    };

    [Theory]
    [MemberData(nameof(AgeRows))]
    public void ParsesTheForm(string raw, GedcomAgeKind kind, AgeBound bound, int? years, int? months, int? weeks, int? days, bool valid551, bool valid70)
    {
        var age = new GedcomAge(raw);

        Assert.Equal(kind, age.Kind);
        Assert.Equal(bound, age.Bound);
        Assert.Equal(years, age.Years);
        Assert.Equal(months, age.Months);
        Assert.Equal(weeks, age.Weeks);
        Assert.Equal(days, age.Days);
        Assert.Equal(valid551, age.IsValidIn(GedcomSpecVersion.Gedcom551));
        Assert.Equal(valid70, age.IsValidIn(GedcomSpecVersion.Gedcom70));
        Assert.Equal(raw, age.Raw);
    }

    [Theory]
    [MemberData(nameof(UnparsedAgeRows))]
    public void UnparsedAgeHasNoMembers(string raw)
    {
        var age = new GedcomAge(raw);

        Assert.Equal(GedcomAgeKind.Unparsed, age.Kind);
        Assert.Equal(AgeBound.None, age.Bound);
        Assert.Null(age.Years);
        Assert.Null(age.Months);
        Assert.Null(age.Weeks);
        Assert.Null(age.Days);
        Assert.False(age.IsValidIn(GedcomSpecVersion.Gedcom551));
        Assert.False(age.IsValidIn(GedcomSpecVersion.Gedcom70));
    }

    [Fact]
    public void IsValidInRejectsAnUndefinedVersion()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GedcomAge("1y").IsValidIn((GedcomSpecVersion)99));
    }

    [Fact]
    public void ParsingIsLazyAndCachedOnce()
    {
        var age = new GedcomAge("10y");
        Assert.Null(age.CachedParse);

        _ = age.Kind;
        var first = age.CachedParse;

        Assert.NotNull(first);
        Assert.Same(first, age.Parsed);
        Assert.Same(first, age.CachedParse);
    }

    [Fact]
    public void EqualityIgnoresTheParseCache()
    {
        var parsed = new GedcomAge("10y") { Phrase = "p" };
        var fresh = new GedcomAge("10y") { Phrase = "p" };
        _ = parsed.Kind;

        Assert.Equal(parsed, fresh);
        Assert.Equal(parsed.GetHashCode(), fresh.GetHashCode());
        Assert.NotEqual(parsed, new GedcomAge("10y"));
        Assert.NotEqual(parsed, new GedcomAge("11y") { Phrase = "p" });
    }

    [Fact]
    public void WithDropsTheCache()
    {
        var age = new GedcomAge("10y");
        _ = age.Kind;

        var copy = age with { Phrase = "x" };

        Assert.Null(copy.CachedParse);
        Assert.Equal("10y", copy.Raw);
        Assert.Equal("x", copy.Phrase);
        Assert.Equal(10, copy.Years);
        Assert.NotNull(age.CachedParse);
        Assert.Null(age.Phrase);
    }

    [Fact]
    public async Task ParallelFirstAccessGivesIdenticalResults()
    {
        var age = new GedcomAge("> 1y 2m 3w 4d");
        var tasks = Enumerable.Range(0, 8).Select(_ => Task.Run(() => (age.Kind, age.Bound, age.Years, age.Days))).ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.All(results, r => Assert.Equal((GedcomAgeKind.Duration, AgeBound.GreaterThan, (int?)1, (int?)4), r));
    }

    [Fact]
    public void ParsingNeverThrowsOnHostileInput()
    {
        foreach (var raw in new[] { "\0", "99999999999999999999y", "<<1y", "> >", "1y\t2m", new string('9', 10000) + "y" })
        {
            var age = new GedcomAge(raw);
            _ = age.Kind;
        }
    }

    [Fact]
    public void ToStringDoesNotParse()
    {
        var age = new GedcomAge("10y") { Phrase = "p" };

        Assert.Contains("10y", age.ToString(), StringComparison.Ordinal);
        Assert.Null(age.CachedParse);
    }
}
