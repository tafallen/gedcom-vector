using System.Text;
using Gedcom.Vector;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Writing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Gedcom;

public class GedcomImportAdapterSizeLimitTests
{
    private static readonly byte[] SmallFile =
        Encoding.UTF8.GetBytes("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 CHAR UTF-8\n0 @I1@ INDI\n1 NAME John /Doe/\n0 TRLR\n");

    private static GedcomImportAdapter CreateAdapter(GedcomImportOptions options) =>
        new(NullLogger<GedcomImportAdapter>.Instance, Options.Create(options));

    [Fact]
    public async Task AFileOfExactlyTheMaximumSizeParsesNormally()
    {
        var adapter = CreateAdapter(new GedcomImportOptions { MaxFileSizeBytes = SmallFile.Length });

        foreach (var document in new[] { adapter.Parse(new MemoryStream(SmallFile)), await adapter.ParseAsync(new MemoryStream(SmallFile)) })
        {
            Assert.Single(document.Individuals);
            Assert.DoesNotContain(document.Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Error);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ATooLargeFileGivesFileTooLarge(bool useAsync)
    {
        var adapter = CreateAdapter(new GedcomImportOptions { MaxFileSizeBytes = SmallFile.Length - 1 });
        using var stream = new CountingStream(SmallFile);

        // The whole file counts, wherever the position is.
        stream.Position = 20;
        var document = useAsync ? await adapter.ParseAsync(stream) : adapter.Parse(stream);

        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.FileTooLarge, diagnostic.Code);
        Assert.Equal(GedcomDiagnosticSeverity.Error, diagnostic.Severity);

        // True as well of a file that grew past the limit while it was read.
        Assert.Equal("The file is larger than the configured maximum file size; the document holds nothing of it.", diagnostic.Message);
        Assert.Empty(document.Individuals);
        Assert.Empty(document.Families);
        Assert.Empty(document.ExtensionRecords);
        Assert.Equal(0, stream.Reads);
    }

    // A memory buffer cannot hold such a file, so ParseAsync reads the stream itself rather than failing where Parse works.
    [Fact]
    public async Task ParseAsyncReadsAFileTooLongForABufferDirectly()
    {
        var adapter = CreateAdapter(new GedcomImportOptions { MaxFileSizeBytes = long.MaxValue });
        using var stream = new HugeLengthStream(SmallFile);

        Assert.Single((await adapter.ParseAsync(stream)).Individuals);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TheConstructorRejectsAMaxDiagnosticsBelowOne(int maxDiagnostics)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => CreateAdapter(new GedcomImportOptions { MaxDiagnostics = maxDiagnostics }));

        Assert.Equal("options", exception.ParamName);
        Assert.Contains("MaxDiagnostics", exception.Message, StringComparison.Ordinal);
    }

    // As in 1.x: only DI validates MaxFileSizeBytes, and without it a zero limit makes every file too large.
    [Fact]
    public void TheConstructorAcceptsAZeroMaxFileSize()
    {
        var document = CreateAdapter(new GedcomImportOptions { MaxFileSizeBytes = 0 }).Parse(new MemoryStream(SmallFile));

        Assert.Equal(GedcomDiagnosticCode.FileTooLarge, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void MaxDiagnosticsCapsWarningsAndKeepsALaterError()
    {
        // Lines 1 to 5 are the header, 6 the record and 7 to 11 five unknown SEX values; line 12 is over the 1 MiB line limit.
        var body = "0 @I1@ INDI\n" + string.Concat(Enumerable.Repeat("1 SEX Q\n", 5)) + "1 NOTE " + new string('x', 1_048_576) + "\n";

        var document = CreateAdapter(new GedcomImportOptions { MaxDiagnostics = 2 }).Parse(GedcomTestData.ToStream(body));

        Assert.Equal(2, document.Diagnostics.Count(d => d.Severity != GedcomDiagnosticSeverity.Error && d.Code != GedcomDiagnosticCode.DiagnosticsTruncated));
        Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.DiagnosticsTruncated);
        Assert.Equal(GedcomDiagnosticCode.DiagnosticsTruncated, document.Diagnostics[^1].Code);
        var error = Assert.Single(document.Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Error);
        Assert.Equal(GedcomDiagnosticCode.LineTooLong, error.Code);
        Assert.Equal(12, error.Line);
    }

    // The limit holds for the bytes read, not only for the length at the start: a file may grow while it is read.
    [Theory]
    [InlineData("Parse")]
    [InlineData("ParseAsync")]
    [InlineData("ParseAsync, read directly")]
    [InlineData("ParseParallelAsync")]
    public async Task AFileThatGrowsPastTheMaximumSizeGivesFileTooLarge(string path)
    {
        const int Limit = 10_000;
        var logger = new CapturingLogger<GedcomImportAdapter>();
        using var stream = new GrowingStream(GedcomOfLength(500_000), initialLength: 1000);

        var document = await Run(path, Options.Create(new GedcomImportOptions { MaxFileSizeBytes = Limit }), stream, logger);

        Assert.Equal(GedcomDiagnosticCode.FileTooLarge, Assert.Single(document.Diagnostics).Code);
        Assert.Empty(document.Individuals);
        Assert.Empty(document.ExtensionRecords);
        Assert.Empty(logger.Messages);

        // One byte past the limit shows that there is more; the encoding detection reads its 4096 bytes first.
        Assert.InRange(stream.BytesRead, Limit, Limit + 1 + 4096);
        Assert.True(stream.CanRead);
    }

    [Theory]
    [InlineData("Parse")]
    [InlineData("ParseAsync")]
    [InlineData("ParseAsync, read directly")]
    [InlineData("ParseParallelAsync")]
    public async Task AFileThatGrowsToExactlyTheMaximumSizeParsesNormally(string path)
    {
        var bytes = GedcomOfLength(10_000);
        using var stream = new GrowingStream(bytes, initialLength: 1000);

        var document = await Run(path, Options.Create(new GedcomImportOptions { MaxFileSizeBytes = bytes.Length }), stream);

        Assert.DoesNotContain(document.Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Error);
        Assert.Empty(GedcomDocumentComparer.Compare(new GedcomImportAdapter().Parse(new MemoryStream(bytes)), document));
        Assert.NotEmpty(document.Individuals);
    }

    // The file outgrows the copy's buffer, but not the configured limit: it is read directly instead.
    [Fact]
    public async Task ParseAsyncReadsAFileThatOutgrowsTheBufferDirectly()
    {
        var bytes = GedcomOfLength(10_000);
        using var stream = new GrowingStream(bytes, initialLength: 1000);
        var adapter = new GedcomImportAdapter { MaxBufferLength = 5000 };

        var document = await adapter.ParseAsync(stream);

        // The copy stopped one byte past its buffer, and the file was then read from its start.
        Assert.InRange(stream.BytesRead, 15_001, 15_001 + 4096);
        Assert.Empty(GedcomDocumentComparer.Compare(new GedcomImportAdapter().Parse(new MemoryStream(bytes)), document));
        Assert.NotEmpty(document.Individuals);
    }

    [Theory]
    [InlineData("Parse")]
    [InlineData("ParseAsync")]
    [InlineData("ParseAsync, read directly")]
    [InlineData("ParseParallelAsync")]
    public async Task AnExceptionFromTheStreamPassesThrough(string path)
    {
        var thrown = new IOException("test");
        using var stream = new FailingStream(SmallFile, thrown);

        Assert.Same(thrown, await Assert.ThrowsAsync<IOException>(() => Run(path, Options.Create(new GedcomImportOptions()), stream)));
    }

    private static async Task<GedcomDocument> Run(
        string path, IOptions<GedcomImportOptions> options, Stream stream, ILogger<GedcomImportAdapter>? logger = null)
    {
        var adapter = new GedcomImportAdapter(logger ?? NullLogger<GedcomImportAdapter>.Instance, options)
        {
            MaxBufferLength = path == "ParseAsync, read directly" ? 10 : Array.MaxLength,
        };
        return path switch
        {
            "Parse" => adapter.Parse(stream),
            "ParseParallelAsync" => Assert.Single(await adapter.ParseParallelAsync([stream])),
            _ => await adapter.ParseAsync(stream),
        };
    }

    // The length only sizes the buffer of the copy: a stream that reports none is still read in large pieces.
    [Fact]
    public async Task ParseAsyncReadsAStreamThatReportsNoLengthInLargePieces()
    {
        using var stream = new GrowingStream(GedcomOfLength(200_000), initialLength: 0);

        var document = await CreateAdapter(new GedcomImportOptions()).ParseAsync(stream);

        Assert.NotEmpty(document.Individuals);
        Assert.Equal(200_000, stream.BytesRead);
        Assert.InRange(stream.Reads, 1, 60);
    }

    // A valid file of exactly the given length: whole INDI records, then a note that fills the rest.
    private static byte[] GedcomOfLength(int length)
    {
        const string End = "0 TRLR\n";
        var text = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 CHAR UTF-8\n");
        for (var i = 1; text.Length < length - 200; i++)
        {
            text.Append("0 @I").Append(i).Append("@ INDI\n1 NAME John /Doe/\n");
        }

        text.Append("1 NOTE ");
        text.Append('x', length - text.Length - 1 - End.Length).Append('\n').Append(End);
        return Encoding.UTF8.GetBytes(text.ToString());
    }

    /// <summary>A stream that reports <paramref name="initialLength"/> until it is first read, then all its bytes.</summary>
    private sealed class GrowingStream(byte[] bytes, long initialLength) : MemoryStream(bytes)
    {
        public long BytesRead { get; private set; }

        public int Reads { get; private set; }

        public override long Length => BytesRead > 0 ? base.Length : initialLength;

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = base.Read(buffer, offset, count);
            BytesRead += read;
            Reads++;
            return read;
        }
    }

    private sealed class FailingStream(byte[] bytes, Exception exception) : MemoryStream(bytes)
    {
        public override int Read(byte[] buffer, int offset, int count) => throw exception;
    }

    private sealed class CountingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public int Reads { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            Reads++;
            return base.Read(buffer, offset, count);
        }
    }

    private sealed class HugeLengthStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override long Length => 1L + Array.MaxLength;
    }
}
