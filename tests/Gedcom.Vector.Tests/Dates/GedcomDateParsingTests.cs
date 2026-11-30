using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Dates;

public class GedcomDateParsingTests
{
    private static readonly GedcomEnumValue<GedcomCalendar> DefaultGregorian = new(GedcomCalendar.Gregorian, "");

    public static TheoryData<string, GedcomDateKind, DateValue?, DateValue?, string?, bool, bool> FormRows => new()
    {
        { "1 JAN 1900", GedcomDateKind.Exact, Greg(1900, 1, 1), null, null, true, true },
        { "JAN 1900", GedcomDateKind.Exact, Greg(1900, 1), null, null, true, true },
        { "1900", GedcomDateKind.Exact, Greg(1900), null, null, true, true },
        { "ABT 1900", GedcomDateKind.About, Greg(1900), null, null, true, true },
        { "CAL 1900", GedcomDateKind.Calculated, Greg(1900), null, null, true, true },
        { "EST 1900", GedcomDateKind.Estimated, Greg(1900), null, null, true, true },
        { "BEF 1900", GedcomDateKind.Before, Greg(1900), null, null, true, true },
        { "AFT 1900", GedcomDateKind.After, Greg(1900), null, null, true, true },
        { "BET 1900 AND 1910", GedcomDateKind.Between, Greg(1900), Greg(1910), null, true, true },
        { "FROM 1900", GedcomDateKind.From, Greg(1900), null, null, true, true },
        { "TO 1910", GedcomDateKind.To, Greg(1910), null, null, true, true },
        { "FROM 1900 TO 1910", GedcomDateKind.FromTo, Greg(1900), Greg(1910), null, true, true },
        { "INT 1900 (about then)", GedcomDateKind.Interpreted, Greg(1900), null, "about then", true, false },
        { "(unknown date)", GedcomDateKind.PhraseOnly, null, null, "unknown date", true, false },
        { "", GedcomDateKind.Empty, null, null, null, false, true },
        { "@#DJULIAN@ 1 JAN 1700", GedcomDateKind.Exact, Cal(GedcomCalendar.Julian, "@#DJULIAN@", 1700, 1, 1), null, null, true, false },
        { "JULIAN 1 JAN 1700", GedcomDateKind.Exact, Cal(GedcomCalendar.Julian, "JULIAN", 1700, 1, 1), null, null, false, true },
        { "@#DHEBREW@ 1 ADR 5784", GedcomDateKind.Exact, Cal(GedcomCalendar.Hebrew, "@#DHEBREW@", 5784, 6, 1), null, null, true, false },
        { "HEBREW 1 ADS 5784", GedcomDateKind.Exact, Cal(GedcomCalendar.Hebrew, "HEBREW", 5784, 7, 1), null, null, false, true },
        { "@#DFRENCH R@ 11 FRIM 13", GedcomDateKind.Exact, Cal(GedcomCalendar.FrenchRepublican, "@#DFRENCH R@", 13, 3, 11), null, null, true, false },
        { "FRENCH_R 11 FRIM 13", GedcomDateKind.Exact, Cal(GedcomCalendar.FrenchRepublican, "FRENCH_R", 13, 3, 11), null, null, false, true },
        { "@#DUNKNOWN@ 1900", GedcomDateKind.Exact, Cal(null, "@#DUNKNOWN@", 1900), null, null, true, false },
        { "_MARTIAN 3 _X 12", GedcomDateKind.Exact, Cal(null, "_MARTIAN", 12), null, null, false, true },
        { "1 JAN 1699/00", GedcomDateKind.Exact, Greg(1699, 1, 1) with { DualYear = 1700 }, null, null, true, false },
        { "44 B.C.", GedcomDateKind.Exact, Greg(44) with { IsBce = true }, null, null, true, false },
        { "44 BCE", GedcomDateKind.Exact, Greg(44) with { IsBce = true }, null, null, false, true },
        { "44 BC", GedcomDateKind.Exact, Greg(44) with { IsBce = true }, null, null, false, false },
        { "abt 1900", GedcomDateKind.About, Greg(1900), null, null, false, false },
        { "Bet 1900 and 1910", GedcomDateKind.Between, Greg(1900), Greg(1910), null, false, false },
        { "1  JAN 1900", GedcomDateKind.Exact, Greg(1900, 1, 1), null, null, false, false },
        { "BET @#DJULIAN@ 1700 AND 1701", GedcomDateKind.Between, Cal(GedcomCalendar.Julian, "@#DJULIAN@", 1700), Greg(1701), null, true, false },
        { "@#DJULIAN@ 29 FEB 1900", GedcomDateKind.Exact, Cal(GedcomCalendar.Julian, "@#DJULIAN@", 1900, 2, 29), null, null, true, false },
        { "FROM @#DFRENCH R@ 1 VEND 12 TO @#DJULIAN@ 1 JAN 1805", GedcomDateKind.FromTo, Cal(GedcomCalendar.FrenchRepublican, "@#DFRENCH R@", 12, 1, 1), Cal(GedcomCalendar.Julian, "@#DJULIAN@", 1805, 1, 1), null, true, false },
        { "BET 1 JAN 1900 AND HEBREW 1 TSH 5784", GedcomDateKind.Between, Greg(1900, 1, 1), Cal(GedcomCalendar.Hebrew, "HEBREW", 5784, 1, 1), null, false, true },
        { "FROM 1900 to 1910", GedcomDateKind.FromTo, Greg(1900), Greg(1910), null, false, false },
        { "@#djulian@ 1900", GedcomDateKind.Exact, Cal(GedcomCalendar.Julian, "@#djulian@", 1900), null, null, false, false },
        { "44 bce", GedcomDateKind.Exact, Greg(44) with { IsBce = true }, null, null, false, false },
        { "_MARTIAN 12 _AE", GedcomDateKind.Exact, Cal(null, "_MARTIAN", 12), null, null, false, true },
        { "GREGORIAN 1900 _AE", GedcomDateKind.Exact, Cal(GedcomCalendar.Gregorian, "GREGORIAN", 1900), null, null, false, true },
        { "1 JAN 1900 _AE", GedcomDateKind.Exact, Greg(1900, 1, 1), null, null, false, true },
        { "1 JAN 44 B.C.", GedcomDateKind.Exact, Greg(44, 1, 1) with { IsBce = true }, null, null, false, false },
        { "JAN 44 B.C.", GedcomDateKind.Exact, Greg(44, 1) with { IsBce = true }, null, null, false, false },
        { "1 JAN 44 BCE", GedcomDateKind.Exact, Greg(44, 1, 1) with { IsBce = true }, null, null, false, true },
    };

    [Theory]
    [MemberData(nameof(FormRows))]
    public void ParsesEveryForm(
        string raw,
        GedcomDateKind kind,
        DateValue? start,
        DateValue? end,
        string? textPhrase,
        bool validIn551,
        bool validIn70)
    {
        var date = new GedcomDate(raw);

        Assert.Equal(kind, date.Kind);
        Assert.Equal(start, date.Start);
        Assert.Equal(end, date.End);
        Assert.Equal(textPhrase, date.TextPhrase);
        Assert.Equal(validIn551, date.IsValidIn(GedcomSpecVersion.Gedcom551));
        Assert.Equal(validIn70, date.IsValidIn(GedcomSpecVersion.Gedcom70));
        Assert.Equal(raw, date.Raw);
    }

    [Fact]
    public void EmptyWithPhraseIsPhraseOnly()
    {
        var date = new GedcomDate("") { Phrase = "x" };

        Assert.Equal(GedcomDateKind.PhraseOnly, date.Kind);
        Assert.Null(date.Start);
        Assert.Null(date.TextPhrase);
    }

    [Theory]
    [InlineData("1900?")]
    [InlineData("31 FEB 1900")]
    [InlineData("29 FEB 1900")]
    [InlineData("0 JAN 1900")]
    [InlineData("1 JAN 0")]
    [InlineData("@#DGREGORIAN@ 1 VEND 12")]
    [InlineData("HEBREW 1 ADS 5785")]
    [InlineData("1 JAN 1699/02")]
    [InlineData("JULIAN 1 JAN 1700/01")]
    [InlineData("BET 1900")]
    [InlineData("FROM 1900 AND 1910")]
    [InlineData("INT 1900")]
    [InlineData("ABT")]
    [InlineData("1 JAN")]
    [InlineData("1 JAN 1900 junk")]
    [InlineData("1 JAN 99999999999")]
    [InlineData("GREGORIAN 1 JAN 1900 BCE junk")]
    [InlineData("1699/00 B.C.")]
    public void RejectsImpossibleOrMalformedText(string raw)
    {
        var date = new GedcomDate(raw);

        Assert.Equal(GedcomDateKind.Unparsed, date.Kind);
        Assert.Null(date.Start);
        Assert.False(date.IsValidIn(GedcomSpecVersion.Gedcom551));
        Assert.False(date.IsValidIn(GedcomSpecVersion.Gedcom70));
    }

    [Theory]
    [InlineData("(")]
    [InlineData("@#D")]
    [InlineData("@#DJULIAN@")]
    [InlineData("@#DMARTIAN@ 1900")]
    [InlineData("INT (x)")]
    [InlineData("INT 1900 (x")]
    [InlineData("BET AND")]
    [InlineData("BET 1900 AND")]
    [InlineData("FROM TO 1900")]
    [InlineData("1 JAN 1699/")]
    [InlineData("/00")]
    [InlineData("2147483647/00")]
    [InlineData("_")]
    [InlineData("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17")]
    public void HostileTextIsUnparsedWithoutThrowing(string raw)
    {
        var date = new GedcomDate(raw);

        Assert.Equal(GedcomDateKind.Unparsed, date.Kind);
        Assert.False(date.Parsed.IsSortable);
    }

    [Theory]
    [InlineData("1900", true)]
    [InlineData("BET @#DJULIAN@ 1700 AND 1701", true)]
    [InlineData("FRENCH_R 1 VEND 14", true)]
    [InlineData("FRENCH_R 1 VEND 15", false)]
    [InlineData("@#DUNKNOWN@ 1900", false)]
    [InlineData("BET 1700 AND _X 1701", false)]
    [InlineData("", false)]
    [InlineData("(x)", false)]
    [InlineData("_MARTIAN 12 _AE", false)]
    [InlineData("GREGORIAN 1900 _AE", false)]
    public void SortabilityFollowsTheSyntax(string raw, bool sortable)
    {
        var date = new GedcomDate(raw);

        Assert.Equal(sortable, date.Parsed.IsSortable);
        Assert.Equal(sortable, date.SortRange is not null);
    }

    [Fact]
    public void ParsesTheLargestYear()
    {
        var date = new GedcomDate("1 JAN 2147483647");

        Assert.Equal(GedcomDateKind.Exact, date.Kind);
        Assert.Equal(Greg(int.MaxValue, 1, 1), date.Start);
    }

    [Fact]
    public void ParsingIsLazyAndCachedOnce()
    {
        var date = new GedcomDate("ABT 1900");
        Assert.Null(date.CachedParse);

        _ = date.Kind;
        var first = date.CachedParse;

        Assert.NotNull(first);
        Assert.Same(first, date.Parsed);
        Assert.Same(first, date.CachedParse);
    }

    [Fact]
    public void EqualityIgnoresTheParseCache()
    {
        var parsed = new GedcomDate("ABT 1900");
        var fresh = new GedcomDate("ABT 1900");
        _ = parsed.Kind;

        Assert.True(parsed.Equals(fresh));
        Assert.Equal(parsed.GetHashCode(), fresh.GetHashCode());
        Assert.NotEqual(parsed, parsed with { Phrase = "x" });
        Assert.NotEqual(parsed, parsed with { Time = new GedcomTime("10:00") });
    }

    [Fact]
    public void WithDropsTheCache()
    {
        var d = new GedcomDate("");
        _ = d.Kind;

        var e = d with { Phrase = "x" };

        Assert.Null(e.CachedParse);
        Assert.Equal(GedcomDateKind.PhraseOnly, e.Kind);
        Assert.Equal(GedcomDateKind.Empty, d.Kind);
        Assert.Equal("", e.Raw);
    }

    [Fact]
    public async Task ParallelFirstAccessAgrees()
    {
        var date = new GedcomDate("BET @#DJULIAN@ 1700 AND 1701");
        using var gate = new ManualResetEventSlim();

        var tasks = new Task<(GedcomDateKind Kind, DateValue? Start, DateValue? End)>[8];
        for (var i = 0; i < tasks.Length; i++)
        {
            tasks[i] = Task.Run(() =>
            {
                gate.Wait();
                return (date.Kind, date.Start, date.End);
            });
        }

        gate.Set();
        var results = await Task.WhenAll(tasks);

        Assert.All(results, r => Assert.Equal(results[0], r));
        Assert.Equal(GedcomDateKind.Between, results[0].Kind);
        Assert.Equal(Cal(GedcomCalendar.Julian, "@#DJULIAN@", 1700), results[0].Start);
        Assert.Equal(Greg(1701), results[0].End);
    }

    [Fact]
    public void ToStringDoesNotParse()
    {
        var date = new GedcomDate("ABT 1900") { Phrase = "p" };

        Assert.Contains("ABT 1900", date.ToString(), StringComparison.Ordinal);
        Assert.Null(date.CachedParse);
    }

    private static DateValue Greg(int year, int? month = null, int? day = null) =>
        new(DefaultGregorian, year, month, day, false, null);

    private static DateValue Cal(GedcomCalendar? known, string raw, int year, int? month = null, int? day = null) =>
        new(new GedcomEnumValue<GedcomCalendar>(known, raw), year, month, day, false, null);
}
