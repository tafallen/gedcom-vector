using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

/// <summary>
/// A typed read (2.1 Plan 4) shares one instance among equal values of the listed tags, decoded as today; raw reads
/// do not pool, the pool's bound leaves values equal, and a parallel read still equals a single-threaded one.
/// </summary>
public class ValuePoolTests
{
    private const string Head551 = "0 HEAD\n1 SOUR TEST\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";
    private static readonly GedcomEncodingResult Utf8Encoding = new(new UTF8Encoding(false), false, 0);

    private static GedcomDocument Read(string text, bool mapModel = true)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text), writable: false);
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = mapModel }).Document;
    }

    private static string TwoIndividuals(string extra) =>
        Head551
        + "0 @I1@ INDI\n1 NAME A /B/\n1 BIRT\n2 DATE 1 JAN 1900\n2 PLAC New York, USA\n" + extra
        + "0 @I2@ INDI\n1 NAME C /D/\n1 BIRT\n2 DATE 1 JAN 1900\n2 PLAC New York, USA\n" + extra
        + "0 @S1@ SOUR\n1 TITL T\n0 TRLR\n";

    [Fact]
    public void EqualPlacesShareOneInstance()
    {
        var document = Read(TwoIndividuals(""));

        var first = document.Individuals[0].Events[0].Detail.Place?.Name;
        var second = document.Individuals[1].Events[0].Detail.Place?.Name;
        Assert.Equal("New York, USA", first);
        Assert.Same(first, second);
    }

    [Fact]
    public void EqualPagesShareOneInstance()
    {
        var document = Read(TwoIndividuals("1 SOUR @S1@\n2 PAGE Page 12, line 3\n"));

        var first = document.Individuals[0].Citations[0].Page;
        var second = document.Individuals[1].Citations[0].Page;
        Assert.Equal("Page 12, line 3", first);
        Assert.Same(first, second);
    }

    [Fact]
    public void EqualDatesDoNotShare()
    {
        // DATE was dropped from the list in tuning: sharing date texts made the typed read slower.
        var document = Read(TwoIndividuals(""));

        var first = document.Individuals[0].Events[0].Detail.Date?.Raw;
        var second = document.Individuals[1].Events[0].Detail.Date?.Raw;
        Assert.Equal("1 JAN 1900", first);
        Assert.Equal(first, second);
        Assert.NotSame(first, second);
    }

    [Fact]
    public void EqualExtensionValuesShareOneInstance()
    {
        var document = Read(TwoIndividuals("1 SOUR @S1@\n2 PAGE p\n2 _APID 1,7602::12345\n"));

        var first = Assert.Single(document.Individuals[0].Citations[0].Extensions).Structure.Value;
        var second = Assert.Single(document.Individuals[1].Citations[0].Extensions).Structure.Value;
        Assert.Equal("1,7602::12345", first);
        Assert.Same(first, second);
    }

    [Fact]
    public void UnlistedTagsDoNotShare()
    {
        var document = Read(TwoIndividuals("1 NOTE The same note\n"));

        var first = document.Individuals[0].Notes[0].Text;
        var second = document.Individuals[1].Notes[0].Text;
        Assert.Equal("The same note", first);
        Assert.Equal(first, second);
        Assert.NotSame(first, second);
    }

    [Fact]
    public void RawReadDoesNotPool()
    {
        var document = Read(TwoIndividuals(""), mapModel: false);

        var places = document.ExtensionRecords
            .Where(r => r.Structure.Tag == "INDI")
            .Select(r => r.Structure.ChildSpan.ToArray().Single(c => c.Tag == "BIRT").ChildSpan.ToArray().Single(c => c.Tag == "PLAC").Value)
            .ToList();
        Assert.Equal(2, places.Count);
        Assert.Equal("New York, USA", places[0]);
        Assert.Equal(places[0], places[1]);
        Assert.NotSame(places[0], places[1]);
    }

    [Fact]
    public void DecodedValuePooledAsDecoded()
    {
        // In 7.0 a leading "@@" decodes to "@"; the second PAGE's raw text is already that decoded text.
        var text = Head70
            + "0 @I1@ INDI\n1 SOUR @S1@\n2 PAGE @@p 4\n"
            + "0 @I2@ INDI\n1 SOUR @S1@\n2 PAGE @p 4\n"
            + "0 @S1@ SOUR\n1 TITL T\n0 TRLR\n";

        var document = Read(text);

        var first = document.Individuals[0].Citations[0].Page;
        var second = document.Individuals[1].Citations[0].Page;
        Assert.Equal("@p 4", first);
        Assert.Equal("@p 4", second);
        Assert.Same(first, second);
    }

    [Fact]
    public void PoolBoundStillReadsEqual()
    {
        var sb = new StringBuilder(Head551);
        for (var n = 0; n < 40; n++)
        {
            sb.Append("0 @I").Append(n).Append("@ INDI\n1 SOUR @S1@\n2 PAGE Page ").Append(n % 20).Append('\n');
        }

        sb.Append("0 TRLR\n");
        var text = sb.ToString();
        var pool = new GedcomValuePool(4);

        var pooled = ReadValues(text, pool);
        var unpooled = ReadValues(text, null);

        Assert.Equal(unpooled, pooled);
        Assert.InRange(pool.Count, 1, 4);
    }

    [Fact]
    public void ValuePoolOfOneSlotKeepsTheLastValue()
    {
        var pool = new GedcomValuePool(1);
        var a = pool.GetOrAdd("a");
        Assert.Same(a, pool.GetOrAdd(new string('a', 1)));

        var b = pool.GetOrAdd("b");
        Assert.Same(b, pool.GetOrAdd(new string('b', 1)));

        var again = pool.GetOrAdd("a");
        Assert.Equal("a", again);
        Assert.NotSame(a, again);
        Assert.Equal(1, pool.Count);
    }

    [Fact]
    public void ValuePoolGivesEqualValuesOfEveryLength()
    {
        var pool = new GedcomValuePool(64);
        var values = Enumerable.Range(0, 2000).Select(n => new string('x', n % 9) + n.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        foreach (var value in values)
        {
            var pooled = pool.GetOrAdd(value.AsSpan());
            Assert.Equal(value, pooled);
            Assert.Same(pooled, pool.GetOrAdd(new string(value.AsSpan())));
        }

        Assert.InRange(pool.Count, 1, 64);
        Assert.Same(string.Empty, pool.GetOrAdd(ReadOnlySpan<char>.Empty));
    }

    [Fact]
    public void PooledTagsAreTheListedOnes()
    {
        var pool = new GedcomStringPool(16, GedcomStructureReader.IsPooledTag);

        foreach (var tag in new[] { "PAGE", "PLAC", "SEX", "GIVN", "SURN", "TYPE", "_APID", "_" })
        {
            pool.GetOrAdd(tag, out var added);
            pool.GetOrAdd(tag, out var found);
            Assert.True(added, tag);
            Assert.True(found, tag);
        }

        foreach (var tag in new[] { "DATE", "NOTE", "NAME", "TEXT", "CONC", "PAG", "PLACE" })
        {
            pool.GetOrAdd(tag, out var added);
            pool.GetOrAdd(tag, out var found);
            Assert.False(added, tag);
            Assert.False(found, tag);
        }

        pool.GetOrAdd("", out var empty);
        Assert.False(empty);
    }

    [Fact]
    public void EditAfterReadChangesOneObject()
    {
        var document = Read(TwoIndividuals(""));

        document.Individuals[0].Events[0].Detail.Place!.Name = "Boston, USA";

        Assert.Equal("Boston, USA", document.Individuals[0].Events[0].Detail.Place?.Name);
        Assert.Equal("New York, USA", document.Individuals[1].Events[0].Detail.Place?.Name);
    }

    [Fact]
    public void ParallelReadStillEqual()
    {
        var text = ParallelReadTests.Generate(3000, n => $"1 SOUR @S1@\n2 PAGE Page {n % 50}\n1 RESI\n2 PLAC Town {n % 30}\n")
            .Replace("0 TRLR\n", "0 @S1@ SOUR\n1 TITL T\n0 TRLR\n", StringComparison.Ordinal);

        ParallelReadTests.AssertParallelEqualsSingle(Encoding.UTF8.GetBytes(text));
    }

    // Every structure's tag and value, in order, as a structure reader gives them with or without a value pool.
    private static List<(string Tag, string? Value)> ReadValues(string text, GedcomValuePool? valuePool)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text), writable: false);
        using var lines = new GedcomLineReader(stream, Utf8Encoding);
        var reader = new GedcomStructureReader(lines, new GedcomStringPool(), new DiagnosticBag(100), null) { ValuePool = valuePool };
        var values = new List<(string, string?)>();
        var work = new Stack<GedcomStructure>();
        while (reader.ReadRecord() is { } record)
        {
            work.Push(record);
            while (work.Count > 0)
            {
                var structure = work.Pop();
                values.Add((structure.Tag, structure.Value));
                for (var i = structure.ChildSpan.Length - 1; i >= 0; i--)
                {
                    work.Push(structure.ChildSpan[i]);
                }
            }
        }

        return values;
    }
}
