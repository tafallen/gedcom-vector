using System.Text;
using Gedcom.Vector;
using Gedcom.Vector.Diagnostics;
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
