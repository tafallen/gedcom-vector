using System.Globalization;
using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Tests.Corpus;
using Gedcom.Vector.Writing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

/// <summary>
/// A file read in parallel (2.1 Plan 3) gives what a single-threaded read gives: the same document, the same diagnostics
/// in the same order with the same truncation, and the same exception.
/// </summary>
public class ParallelReadTests
{
    private const int Workers = 4;

    private const string Head551 = "0 HEAD\n1 SOUR TEST\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";

    private static GedcomDocument Read(byte[] bytes, int maxDegreeOfParallelism, GedcomValueChecks checks = GedcomValueChecks.OnAccess, int maxDiagnostics = 10_000, Action<GedcomStructure>? kept = null) =>
        ReadResult(bytes, maxDegreeOfParallelism, checks, maxDiagnostics, kept).Document;

    private static GedcomReadResult ReadResult(
        byte[] bytes,
        int maxDegreeOfParallelism,
        GedcomValueChecks checks = GedcomValueChecks.OnAccess,
        int maxDiagnostics = 10_000,
        Action<GedcomStructure>? kept = null,
        int maxLineLength = GedcomLineReader.DefaultMaxLineLength)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        var options = new GedcomReadOptions
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism,
            ParallelThresholdBytes = maxDegreeOfParallelism == 1 ? GedcomRecordSplitter.DefaultThresholdBytes : 0,
            ValueChecks = checks,
            MaxDiagnostics = maxDiagnostics,
            MaxLineLength = maxLineLength,
        };
        return GedcomDocumentReader.Read(stream, options, kept: kept);
    }

    private static List<(GedcomDiagnosticCode Code, GedcomDiagnosticSeverity Severity, string Message, int? Line, string? RecordXref, string? TagPath)> Shape(
        IEnumerable<GedcomDiagnostic> diagnostics) =>
        [.. diagnostics.Select(d => (d.Code, d.Severity, d.Message, d.Line, d.RecordXref, d.TagPath))];

    private static int[] Counts(GedcomDocument document) =>
    [
        document.Individuals.Count,
        document.Families.Count,
        document.Sources.Count,
        document.Repositories.Count,
        document.SharedNotes.Count,
        document.Multimedia.Count,
        document.Submitters.Count,
        document.ExtensionRecords.Count,
        document.Submission is null ? 0 : 1,
    ];

    // Every modelled record's list, xref and source order, which the writer does not show.
    private static List<(string List, string Xref, int? SourceOrder)> RecordOrder(GedcomDocument document)
    {
        var records = new List<(string, string, int?)>();
        void Add(string list, IEnumerable<GedcomRecord> items) => records.AddRange(items.Select(r => (list, r.Xref, r.SourceOrder)));
        Add("INDI", document.Individuals);
        Add("FAM", document.Families);
        Add("SOUR", document.Sources);
        Add("REPO", document.Repositories);
        Add("SNOTE", document.SharedNotes);
        Add("OBJE", document.Multimedia);
        Add("SUBM", document.Submitters);
        return records;
    }

    internal static void AssertParallelEqualsSingle(
        byte[] bytes,
        GedcomValueChecks checks = GedcomValueChecks.OnAccess,
        int maxDiagnostics = 10_000,
        bool? inParallel = true,
        int maxLineLength = GedcomLineReader.DefaultMaxLineLength)
    {
        var singleResult = ReadResult(bytes, 1, checks, maxDiagnostics, maxLineLength: maxLineLength);
        var parallelResult = ReadResult(bytes, Workers, checks, maxDiagnostics, maxLineLength: maxLineLength);
        Assert.False(singleResult.ReadInParallel);
        if (inParallel is { } expected)
        {
            Assert.Equal(expected, parallelResult.ReadInParallel);
        }

        var single = singleResult.Document;
        var parallel = parallelResult.Document;

        Assert.Equal(Shape(single.Diagnostics), Shape(parallel.Diagnostics));
        Assert.Equal(Counts(single), Counts(parallel));
        Assert.Equal(single.ExtensionRecords.Select(e => e.SourceOrder), parallel.ExtensionRecords.Select(e => e.SourceOrder));
        Assert.Equal(single.ExtensionRecords.Select(e => e.Structure.SourceLine), parallel.ExtensionRecords.Select(e => e.Structure.SourceLine));
        Assert.Equal(RecordOrder(single), RecordOrder(parallel));
        Assert.Equal(single.SourceVersion, parallel.SourceVersion);
        Assert.Equal(GedcomDocumentWriter.WriteToString(single, null, out _), GedcomDocumentWriter.WriteToString(parallel, null, out _));
    }

    // Individuals and families in the benchmark file's shape, with what each record gets added by the caller.
    internal static string Generate(int individuals, Func<int, string>? individualExtra = null, string head = Head551, string trailer = "0 TRLR\n")
    {
        var sb = new StringBuilder(head);
        for (var n = 1; n <= individuals; n++)
        {
            sb.Append(CultureInfo.InvariantCulture, $"0 @I{n}@ INDI\n1 NAME John{n} /Doe/\n2 GIVN John\n2 SURN Doe\n1 SEX M\n1 BIRT\n2 DATE 1 JAN 1900\n2 PLAC New York, USA\n");
            sb.Append(CultureInfo.InvariantCulture, $"1 FAMC @F{(n + 1) / 2}@\n");
            sb.Append(individualExtra?.Invoke(n) ?? "");
        }

        for (var n = 1; n <= individuals / 2; n++)
        {
            sb.Append(CultureInfo.InvariantCulture, $"0 @F{n}@ FAM\n1 CHIL @I{n * 2 - 1}@\n1 CHIL @I{n * 2}@\n1 MARR\n2 DATE 1 JUN 1925\n");
        }

        sb.Append(trailer);
        return sb.ToString();
    }

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    [Theory]
    [InlineData(GedcomValueChecks.Full)]
    [InlineData(GedcomValueChecks.OnAccess)]
    public void ParallelEqualsSingleThreadedLargeFile(GedcomValueChecks checks)
    {
        // Something in most records: an unparsed date, an unknown standard tag and an extension the model keeps.
        var text = Generate(3000, n => (n % 7) switch
        {
            0 => "1 DEAT\n2 DATE 1900?\n",
            1 => "1 _FOO bar\n2 _BAR baz\n",
            2 => "1 FOO x\n",
            _ => "",
        });

        AssertParallelEqualsSingle(Utf8(text), checks);
    }

    [Theory]
    [MemberData(nameof(PublicCorpus.PresentFiles), MemberType = typeof(PublicCorpus))]
    public void ParallelEqualsSingleThreadedPublicCorpus(string path)
    {
        var bytes = PublicCorpus.ReadBytes(path);
        if (PublicCorpus.IsGedzip(path))
        {
            var capture = new CapturingAdapter();
            using var archive = new MemoryStream(bytes, writable: false);
            GedzipAdapter.ParseGedzip(archive, capture);
            bytes = capture.Bytes!;
        }

        // Some files are read single-threaded: UTF-16, or a form the splitter cannot count.
        AssertParallelEqualsSingle(bytes, GedcomValueChecks.Full, inParallel: null);
        AssertParallelEqualsSingle(bytes, GedcomValueChecks.OnAccess, inParallel: null);
    }

    [Theory]
    [InlineData("\r")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("mixed")]
    public void ParallelEqualsSingleThreadedLineEndings(string ending)
    {
        var lines = Generate(600, n => n % 5 == 0 ? "1 NOTE first\n2 CONT second\n2 CONC third\n" : "").Split('\n');
        string[] cycle = ["\r", "\n", "\r\n"];
        var sb = new StringBuilder();
        for (var i = 0; i < lines.Length; i++)
        {
            sb.Append(lines[i]);
            if (i < lines.Length - 1)
            {
                sb.Append(ending == "mixed" ? cycle[i % cycle.Length] : ending);
            }
        }

        AssertParallelEqualsSingle(Utf8(sb.ToString()));
    }

    [Theory]
    [InlineData(3, GedcomValueChecks.Full)]
    [InlineData(3, GedcomValueChecks.OnAccess)]
    [InlineData(50, GedcomValueChecks.Full)]
    [InlineData(50, GedcomValueChecks.OnAccess)]
    [InlineData(83, GedcomValueChecks.Full)]
    [InlineData(83, GedcomValueChecks.OnAccess)]
    public void ParallelEqualsSingleThreadedAtTheCap(int maxDiagnostics, GedcomValueChecks checks)
    {
        // A value warning and another warning in every individual, and errors that are kept past the cap now and then.
        // 800 individuals and 400 families in 16 chunks: about 75 records, so over 100 warnings, in each.
        var text = Generate(800, n => "1 DEAT\n2 DATE 1900?\n1 FOO x\n" + (n % 97 == 0 ? "1 @X1@ NOTE x\n" : ""));
        var single = Read(Utf8(text), 1, checks, maxDiagnostics);
        Assert.Equal(GedcomDiagnosticCode.DiagnosticsTruncated, single.Diagnostics[^1].Code);

        AssertParallelEqualsSingle(Utf8(text), checks, maxDiagnostics);
    }

    [Fact]
    public void ParallelEqualsSingleThreadedOncePerFileNotes()
    {
        // Blank lines and leading whitespace are each noted once per file, though they appear in many chunks.
        var text = Generate(800, n => n % 50 == 0 ? "\n\n  1 NOTE spaced\n" : "");

        AssertParallelEqualsSingle(Utf8(text));
        AssertParallelEqualsSingle(Utf8(text), GedcomValueChecks.OnAccess, 2);

        // With a warning in every record, a chunk is full before its first blank line, so it suppresses its own note.
        var crowded = Generate(800, n => "1 FOO x\n" + (n % 50 == 25 ? "\n\n  1 NOTE spaced\n" : ""));
        AssertParallelEqualsSingle(Utf8(crowded), GedcomValueChecks.OnAccess, 5);
    }

    private const int ShortMaxLineLength = 70_000;

    // A defect on the level-0 line of every record after the header, which the structure reader flags as it reads the
    // line, before the record before is mapped; with a warning in HEAD and a value warning and another warning in every
    // individual, so every boundary between parts has mapping diagnostics on one side and a line diagnostic on the other.
    // With the value check last in a record, a check queued by the record before a part's last one has the position the
    // last record's diagnostics start at, and still belongs before the next part's first line.
    private static byte[] LevelZeroDefects(string defect, int individuals, bool valueCheckLast = false)
    {
        var head = Head551 + "1 FOO head\n";
        var extra = valueCheckLast ? "1 FOO x\n1 DEAT\n2 DATE 1900?\n" : "1 DEAT\n2 DATE 1900?\n1 FOO x\n";
        var text = Generate(individuals, _ => extra, head);
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("0 @", StringComparison.Ordinal))
            {
                continue;
            }

            lines[i] = defect switch
            {
                "extra delimiter" => lines[i].Replace("@ ", "@  ", StringComparison.Ordinal),
                "malformed xref" => lines[i].Replace("@ ", "x ", StringComparison.Ordinal),
                "too long" => lines[i] + " " + new string('v', ShortMaxLineLength + 10),
                _ => throw new ArgumentOutOfRangeException(nameof(defect)),
            };
        }

        return Utf8(string.Join('\n', lines));
    }

    private static int IndividualsFor(string defect) => defect == "too long" ? 40 : 800;

    [Theory]
    [InlineData("extra delimiter", GedcomValueChecks.Full)]
    [InlineData("extra delimiter", GedcomValueChecks.OnAccess)]
    [InlineData("malformed xref", GedcomValueChecks.Full)]
    [InlineData("malformed xref", GedcomValueChecks.OnAccess)]
    [InlineData("too long", GedcomValueChecks.Full)]
    [InlineData("too long", GedcomValueChecks.OnAccess)]
    public void ParallelEqualsSingleThreadedLevelZeroLineDefects(string defect, GedcomValueChecks checks)
    {
        var bytes = LevelZeroDefects(defect, IndividualsFor(defect));
        var single = Read(bytes, 1, checks);
        var code = defect switch
        {
            "extra delimiter" => GedcomDiagnosticCode.ExtraDelimiter,
            "malformed xref" => GedcomDiagnosticCode.MalformedXref,
            _ => GedcomDiagnosticCode.LineTooLong,
        };

        // The first record's line flag comes before the header's own warning.
        if (defect != "too long")
        {
            Assert.Equal(code, single.Diagnostics[0].Code);
        }
        else
        {
            single = ReadResult(bytes, 1, checks, maxLineLength: ShortMaxLineLength).Document;
            Assert.Equal(code, single.Diagnostics[0].Code);
        }

        AssertParallelEqualsSingle(bytes, checks, maxLineLength: ShortMaxLineLength);
    }

    [Theory]
    [InlineData("extra delimiter", GedcomValueChecks.Full, false)]
    [InlineData("extra delimiter", GedcomValueChecks.OnAccess, false)]
    [InlineData("extra delimiter", GedcomValueChecks.OnAccess, true)]
    [InlineData("malformed xref", GedcomValueChecks.OnAccess, false)]
    [InlineData("malformed xref", GedcomValueChecks.OnAccess, true)]
    public void ParallelEqualsSingleThreadedLevelZeroLineDefectsAtEveryCap(string defect, GedcomValueChecks checks, bool valueCheckLast)
    {
        // 64 individuals and 32 families in 16 chunks: every cap from 1 up falls on each boundary in turn.
        var bytes = LevelZeroDefects(defect, 64, valueCheckLast);
        var uncapped = Read(bytes, 1, checks).Diagnostics.Count;
        for (var cap = 1; cap <= uncapped; cap++)
        {
            AssertParallelEqualsSingle(bytes, checks, cap);
        }
    }

    [Fact]
    public void ParallelEqualsSingleThreadedSpacedXrefs()
    {
        // Records with spaced xrefs, and pointers to them, spread over the file, so each chunk has some of both.
        var text = Generate(800, n => n % 40 == 0 ? string.Create(CultureInfo.InvariantCulture, $"1 NOTE @N {n}@\n1 NOTE @N {n + 400}@\n2 CONC tail\n") : "")
            .Replace("0 TRLR\n", "", StringComparison.Ordinal);
        var sb = new StringBuilder(text);
        for (var n = 40; n <= 800; n += 40)
        {
            sb.Append(CultureInfo.InvariantCulture, $"0 @N {n}@ NOTE Shared note {n}\n");
        }

        sb.Append("0 TRLR\n");
        var spaced = Read(Utf8(sb.ToString()), 1);
        Assert.Contains(spaced.Individuals[39].Notes, note => note.SharedNoteXref == "@N 40@");

        AssertParallelEqualsSingle(Utf8(sb.ToString()));
    }

    [Fact]
    public void ParallelEqualsSingleThreadedAnsel()
    {
        // 0x80 is undefined in ANSEL: one in a record near the start and one near the end, so in two chunks.
        var text = Generate(800, n => n is 30 or 770 ? "1 NOTE a\u0080b\n" : "", Head551.Replace("CHAR UTF-8", "CHAR ANSEL", StringComparison.Ordinal));
        var bytes = Encoding.Latin1.GetBytes(text);
        var single = Read(bytes, 1);
        Assert.Single(single.Diagnostics, d => d.Code == GedcomDiagnosticCode.UndecodableText);

        AssertParallelEqualsSingle(bytes);
    }

    [Fact]
    public void ParallelEqualsSingleThreadedUndecodableUtf8()
    {
        var text = Generate(800, n => n is 30 or 770 ? "1 NOTE a\u0001b\n" : "");
        var bytes = Utf8(text);
        for (var i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == 1)
            {
                bytes[i] = 0xFF;
            }
        }

        var single = Read(bytes, 1);
        Assert.Single(single.Diagnostics, d => d.Code == GedcomDiagnosticCode.UndecodableText);

        AssertParallelEqualsSingle(bytes);
    }

    [Fact]
    public void ParallelEqualsSingleThreadedDuplicateAndDanglingXrefs()
    {
        var text = Generate(800, n => n switch
        {
            20 => "1 FAMS @F9999@\n",
            780 => "1 ASSO @I9998@\n2 RELA friend\n",
            _ => "",
        }).Replace("0 TRLR\n", "0 @I10@ INDI\n1 NAME Again /Doe/\n0 TRLR\n", StringComparison.Ordinal);
        var single = Read(Utf8(text), 1);
        Assert.Contains(single.Diagnostics, d => d.Code == GedcomDiagnosticCode.DuplicateXref);
        Assert.Contains(single.Diagnostics, d => d.Code == GedcomDiagnosticCode.DanglingPointer);

        AssertParallelEqualsSingle(Utf8(text));
    }

    [Fact]
    public void ParallelEqualsSingleThreadedStrayTextBeforeHeader()
    {
        var text = "stray text\n" + Generate(800);

        AssertParallelEqualsSingle(Utf8(text));
    }

    [Fact]
    public void ParallelEqualsSingleThreadedWithByteOrderMark()
    {
        byte[] bytes = [0xEF, 0xBB, 0xBF, .. Utf8(Generate(800, n => n % 100 == 0 ? "1 NOTE caf\u00e9\n" : ""))];

        AssertParallelEqualsSingle(bytes);
    }

    [Fact]
    public void ParallelFallsBackForUnsplittable()
    {
        var text = Generate(800).Replace("0 TRLR\n", "0 @S1@ SUBN\n0 @S2@ SUBN\n0 TRLR\n", StringComparison.Ordinal);

        AssertParallelEqualsSingle(Utf8(text), inParallel: false);
    }

    [Fact]
    public void ParallelGateKeepsUtf16SingleThreaded()
    {
        byte[] bytes = [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(Generate(800).Replace("CHAR UTF-8", "CHAR UNICODE", StringComparison.Ordinal))];

        AssertParallelEqualsSingle(bytes, inParallel: false);
    }

    [Theory]
    [InlineData(0, 1000, false)]
    [InlineData(4, 1000, false)]
    [InlineData(4, 0, true)]
    [InlineData(2, 0, true)]
    [InlineData(1, 0, false)]
    public void ParallelGateNeedsSizeAndWorkers(int maxDegreeOfParallelism, int thresholdKilobytes, bool inParallel)
    {
        var bytes = Utf8(Generate(800));
        using var stream = new MemoryStream(bytes, writable: false);
        var options = new GedcomReadOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism, ParallelThresholdBytes = thresholdKilobytes * 1024 };

        Assert.Equal(inParallel && (maxDegreeOfParallelism != 0 || Environment.ProcessorCount > 1), GedcomDocumentReader.Read(stream, options).ReadInParallel);
    }

    [Fact]
    public void ParallelGateKeepsCollectorAndAccountingSingleThreaded()
    {
        var bytes = Utf8(Generate(800));
        var options = new GedcomReadOptions { MaxDegreeOfParallelism = Workers, ParallelThresholdBytes = 0 };
        using (var stream = new MemoryStream(bytes, writable: false))
        {
            Assert.False(GedcomDocumentReader.Read(stream, options, new DiagnosticBag(10)).ReadInParallel);
        }

        using (var stream = new MemoryStream(bytes, writable: false))
        {
            Assert.False(GedcomDocumentReader.Read(stream, new GedcomReadOptions { MaxDegreeOfParallelism = Workers, ParallelThresholdBytes = 0, RecordLineAccounting = true }).ReadInParallel);
        }

        using (var stream = new MemoryStream(bytes, writable: false))
        {
            Assert.False(GedcomDocumentReader.Read(stream, new GedcomReadOptions { MaxDegreeOfParallelism = Workers, ParallelThresholdBytes = 0, MapModel = false }).ReadInParallel);
        }
    }

    [Fact]
    public void LineReaderNumbersFromFirstLineNumber()
    {
        using var stream = new MemoryStream(Utf8("0 @I1@ INDI\n1 NAME A\n"), writable: false);
        using var lines = new GedcomLineReader(stream, new GedcomEncodingResult(new UTF8Encoding(false), false, 0)) { FirstLineNumber = 41 };

        Assert.True(lines.TryReadLine(out _, out var first));
        Assert.True(lines.TryReadLine(out _, out var second));
        Assert.Equal((41, 42), (first, second));
    }

    [Fact]
    public void ParallelRethrowsLowestChunkException()
    {
        // An extension in an early record and one in a late record: the hook throws for both, the early one after a delay
        // so that the late one throws first.
        var text = Generate(800, n => n is 50 or 750 ? "1 _MARK x\n" : "");
        var bytes = Utf8(text);
        var lines = text.Split('\n');
        var early = Array.IndexOf(lines, "1 _MARK x") + 1;
        var late = Array.LastIndexOf(lines, "1 _MARK x") + 1;
        Assert.True(late > early);

        var running = 0;
        var calls = 0;
        void Hook(GedcomStructure structure)
        {
            Interlocked.Increment(ref running);
            Interlocked.Increment(ref calls);
            try
            {
                if (structure.SourceLine == early)
                {
                    Thread.Sleep(200);
                    throw new InvalidOperationException("line " + early.ToString(CultureInfo.InvariantCulture));
                }

                if (structure.SourceLine == late)
                {
                    throw new InvalidOperationException("line " + late.ToString(CultureInfo.InvariantCulture));
                }

                Thread.Sleep(1);
            }
            finally
            {
                Interlocked.Decrement(ref running);
            }
        }

        var singleException = Assert.Throws<InvalidOperationException>(() => Read(bytes, 1, kept: Hook));
        Assert.Equal("line " + early.ToString(CultureInfo.InvariantCulture), singleException.Message);

        Assert.True(ReadResult(bytes, Workers).ReadInParallel);
        var exception = Assert.Throws<InvalidOperationException>(() => Read(bytes, Workers, kept: Hook));
        Assert.Equal("line " + early.ToString(CultureInfo.InvariantCulture), exception.Message);
        Assert.Equal(0, Volatile.Read(ref running));
    }

    [Fact]
    public async Task ParseParallelAsyncReadsEachFileSingleThreaded()
    {
        var adapter = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, Options.Create(new GedcomImportOptions { MaxDegreeOfParallelism = Workers }));
        Assert.Equal(Workers, adapter.ReadOptions.MaxDegreeOfParallelism);
        Assert.Equal(1, adapter.PerFileReadOptions.MaxDegreeOfParallelism);

        var bytes = Utf8(Generate(800));
        using var first = new MemoryStream(bytes, writable: false);
        using var second = new MemoryStream(bytes, writable: false);
        var documents = await adapter.ParseParallelAsync([first, second]);

        Assert.All(documents, d => Assert.Equal(800, d.Individuals.Count));
    }

    // Takes the bytes of the GEDCOM file inside an archive.
    private sealed class CapturingAdapter : IGedcomImportAdapter
    {
        public byte[]? Bytes { get; private set; }

        public GedcomDocument Parse(Stream gedcomFile)
        {
            using var copy = new MemoryStream();
            gedcomFile.CopyTo(copy);
            Bytes = copy.ToArray();
            return new GedcomDocument();
        }

        public Task<GedcomDocument> ParseAsync(Stream gedcomFile, CancellationToken cancellationToken = default) => Task.FromResult(Parse(gedcomFile));

        public Task<GedcomDocument[]> ParseParallelAsync(IEnumerable<Stream> gedcomFiles, CancellationToken cancellationToken = default) =>
            Task.FromResult(gedcomFiles.Select(Parse).ToArray());
    }
}
