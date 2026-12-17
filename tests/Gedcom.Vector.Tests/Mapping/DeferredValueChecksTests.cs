using System.Text;
using Gedcom.Vector.Builder;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Tests.Corpus;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>
/// <see cref="GedcomValueChecks.OnAccess"/>: the date, time and age checks are queued during the read and run on the
/// first read of <see cref="GedcomDocument.Diagnostics"/>, which then equals the <see cref="GedcomValueChecks.Full"/> list.
/// </summary>
public class DeferredValueChecksTests
{
    private const string Header = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";

    // Every value diagnostic interleaved with others across three records: an unparsed date, a 7.0-only date form, an
    // unparsed age, an unknown tag, a bad time, a non-sortable date, and a dangling pointer raised after every record.
    private const string Mixed =
        Header
        + "0 @I1@ INDI\n1 BIRT\n2 DATE 1900?\n1 FOO x\n1 DEAT\n2 DATE JULIAN 1700\n2 AGE xyz\n"
        + "0 @I2@ INDI\n1 FOO y\n1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 25:00\n1 BIRT\n2 DATE @#DUNKNOWN@ 1900\n"
        + "0 @F1@ FAM\n1 HUSB @I1@\n1 MARR\n2 DATE 1900?\n1 FOO z\n1 WIFE @I9@\n"
        + "0 TRLR\n";

    private static GedcomDocument Read(string text, GedcomValueChecks checks, int maxDiagnostics = 10_000)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text), writable: false);
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { ValueChecks = checks, MaxDiagnostics = maxDiagnostics }).Document;
    }

    private static List<(GedcomDiagnosticCode Code, GedcomDiagnosticSeverity Severity, string Message, int? Line, string? RecordXref, string? TagPath)> Shape(
        IEnumerable<GedcomDiagnostic> diagnostics) =>
        [.. diagnostics.Select(d => (d.Code, d.Severity, d.Message, d.Line, d.RecordXref, d.TagPath))];

    private static void AssertSameAsFull(string text, int maxDiagnostics = 10_000)
    {
        var full = Read(text, GedcomValueChecks.Full, maxDiagnostics);
        var onAccess = Read(text, GedcomValueChecks.OnAccess, maxDiagnostics);

        Assert.Equal(Shape(full.Diagnostics), Shape(onAccess.Diagnostics));
    }

    private static List<GedcomDate> Dates(GedcomDocument document)
    {
        var dates = new List<GedcomDate>();
        foreach (var individual in document.Individuals)
        {
            dates.AddRange(individual.Events.Select(e => e.Detail.Date).OfType<GedcomDate>());
            if (individual.Change?.Date is { } change)
            {
                dates.Add(change);
            }
        }

        foreach (var family in document.Families)
        {
            dates.AddRange(family.Events.Select(e => e.Detail.Date).OfType<GedcomDate>());
        }

        return dates;
    }

    [Fact]
    public void OnAccessEqualsFullSmallFile()
    {
        var full = Read(Mixed, GedcomValueChecks.Full);
        var codes = full.Diagnostics.Select(d => d.Code).ToList();
        Assert.Contains(GedcomDiagnosticCode.UnparsedDate, codes);
        Assert.Contains(GedcomDiagnosticCode.ValueNotValidHere, codes);
        Assert.Contains(GedcomDiagnosticCode.UnparsedAge, codes);
        Assert.Contains(GedcomDiagnosticCode.UnparsedTime, codes);
        Assert.Contains(GedcomDiagnosticCode.DateNotSortable, codes);
        Assert.Contains(GedcomDiagnosticCode.UnmodelledStandardTag, codes);
        Assert.Contains(GedcomDiagnosticCode.DanglingPointer, codes);

        AssertSameAsFull(Mixed);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(9)]
    [InlineData(10)]
    public void OnAccessEqualsFullAtTheCap(int maxDiagnostics)
    {
        var uncapped = Read(Mixed, GedcomValueChecks.Full).Diagnostics.Count;
        var full = Read(Mixed, GedcomValueChecks.Full, maxDiagnostics);
        if (maxDiagnostics < uncapped)
        {
            Assert.Equal(GedcomDiagnosticCode.DiagnosticsTruncated, full.Diagnostics[^1].Code);
        }

        AssertSameAsFull(Mixed, maxDiagnostics);
    }

    [Theory]
    [MemberData(nameof(PublicCorpus.PresentFiles), MemberType = typeof(PublicCorpus))]
    public void OnAccessEqualsFullPublicCorpus(string path)
    {
        var bytes = PublicCorpus.ReadBytes(path);

        Assert.Equal(Shape(ReadCorpus(path, bytes, GedcomValueChecks.Full).Diagnostics), Shape(ReadCorpus(path, bytes, GedcomValueChecks.OnAccess).Diagnostics));
    }

    [Fact]
    public void OnAccessEqualsFullSmokeCorpus()
    {
        foreach (var file in CorpusPaths.SmokeFiles())
        {
            AssertSameAsFull(Encoding.UTF8.GetString(File.ReadAllBytes(file)));
        }
    }

    private static GedcomDocument ReadCorpus(string path, byte[] bytes, GedcomValueChecks checks)
    {
        var adapter = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, Options.Create(new GedcomImportOptions { ValueChecks = checks }));
        using var stream = new MemoryStream(bytes, writable: false);
        return PublicCorpus.IsGedzip(path) ? GedzipAdapter.ParseGedzip(stream, adapter) : adapter.Parse(stream);
    }

    [Fact]
    public void OnAccessParsesNothingDuringRead()
    {
        var document = Read(Mixed, GedcomValueChecks.OnAccess);
        var dates = Dates(document);
        Assert.Equal(5, dates.Count);
        Assert.All(dates, d => Assert.Null(d.CachedParse));

        _ = document.Diagnostics;

        Assert.All(dates, d => Assert.NotNull(d.CachedParse));
        var unparsed = dates.Where(d => d.Raw == "1900?").ToList();
        Assert.Equal(2, unparsed.Count);
        Assert.Same(unparsed[0].CachedParse, unparsed[1].CachedParse);
    }

    [Fact]
    public async Task OnAccessConcurrentFirstReads()
    {
        var expected = Shape(Read(Mixed, GedcomValueChecks.Full).Diagnostics);
        for (var round = 0; round < 20; round++)
        {
            var document = Read(Mixed, GedcomValueChecks.OnAccess);
            const int Readers = 8;
            using var barrier = new Barrier(Readers);
            var tasks = Enumerable.Range(0, Readers)
                .Select(_ => Task.Factory.StartNew(
                    () =>
                    {
                        barrier.SignalAndWait();
                        return document.Diagnostics;
                    },
                    CancellationToken.None,
                    TaskCreationOptions.LongRunning,
                    TaskScheduler.Default))
                .ToArray();
            var lists = await Task.WhenAll(tasks);

            var first = lists[0];
            Assert.All(lists, list => Assert.Same(first, list));
            Assert.Equal(expected, Shape(first));
        }
    }

    [Fact]
    public void OnAccessDiagnosticsDescribeTheFileAsRead()
    {
        var document = Read(Mixed, GedcomValueChecks.OnAccess);

        document.Individuals[0].Events[0].Detail.Date = new GedcomDate("1 JAN 1900");

        Assert.Contains(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnparsedDate && d.Line == 8);
        Assert.Equal(Shape(Read(Mixed, GedcomValueChecks.Full).Diagnostics), Shape(document.Diagnostics));
    }

    [Fact]
    public void OnAccessSpacedXrefsReadTwice()
    {
        const string Text = Header + "0 @I 1@ INDI\n1 BIRT\n2 DATE 1900?\n0 @F1@ FAM\n1 HUSB @I 1@\n0 TRLR\n";

        var document = Read(Text, GedcomValueChecks.OnAccess);

        Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnparsedDate);
        AssertSameAsFull(Text);
    }

    [Fact]
    public void BuiltDocumentHasNoDeferredChecks()
    {
        Assert.Empty(new GedcomDocument().Diagnostics);

        var built = new GedcomBuilder().Build();
        Assert.Null(built.DiagnosticsOrNull);
        Assert.Empty(built.Diagnostics);
        built.Diagnostics.Add(new DiagnosticBag(1).Add(GedcomDiagnosticCode.FileTooLarge));
        Assert.Single(built.Diagnostics);
    }

    [Fact]
    public void DiagnosticsOrNullAppliesTheQueuedChecks()
    {
        var document = Read(Mixed, GedcomValueChecks.OnAccess);

        var list = document.DiagnosticsOrNull;

        Assert.NotNull(list);
        Assert.Same(list, document.Diagnostics);
        Assert.Equal(Shape(Read(Mixed, GedcomValueChecks.Full).Diagnostics), Shape(list));
    }

    [Fact]
    public void OnAccessDiagnosticsAreOneList()
    {
        var document = Read(Mixed, GedcomValueChecks.OnAccess);

        var first = document.Diagnostics;
        first.Clear();

        Assert.Same(first, document.Diagnostics);
        Assert.Empty(document.Diagnostics);
    }
}
