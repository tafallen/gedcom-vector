using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Conversion;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Gedzip;

public class GedzipAdapterTests
{
    private const string Text551 =
        "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n" +
        "0 @I1@ INDI\n1 NAME John /Doe/\n1 AFN 1234-AB\n1 FAMS @F1@\n0 @F1@ FAM\n1 HUSB @I1@\n0 TRLR\n";

    private const string Text70 =
        "0 HEAD\n1 GEDC\n2 VERS 7.0\n" +
        "0 @I1@ INDI\n1 NAME Zoë /Baker/\n1 BIRT\n2 DATE 1 JAN 1900\n1 FAMS @F1@\n1 _PET Rex\n0 @F1@ FAM\n1 HUSB @I1@\n0 TRLR\n";

    private readonly GedcomImportAdapter _reader = new();
    private readonly GedcomExportWriter _writer = new();

    [Fact]
    public void CreateGedzipWritesGedcomGed()
    {
        var document = Read(Text70);
        using var output = new MemoryStream();

        var result = GedzipAdapter.CreateGedzip(document, _writer, output);

        var (name, content) = Assert.Single(Entries(output.ToArray()));
        Assert.Equal("gedcom.ged", name);
        Assert.Equal(_writer.WriteToString(document), Encoding.UTF8.GetString(content));
        Assert.Null(result.Conversion);
    }

    [Theory]
    [InlineData(DowngradeStrategy.ReportAndDrop)]
    [InlineData(DowngradeStrategy.ReportAndKeepAsExtension)]
    public void CreateGedzipAlwaysWritesSevenAndReportsTheConversion(DowngradeStrategy strategy)
    {
        var document = Read(Text551);
        var options = new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70, DowngradeStrategy = strategy };
        var expected = _writer.WriteToString(document, options, out var expectedResult);
        using var output = new MemoryStream();

        var result = GedzipAdapter.CreateGedzip(document, _writer, output, strategy);

        var text = Encoding.UTF8.GetString(Assert.Single(Entries(output.ToArray())).Content);
        Assert.Contains("2 VERS 7.0", text, StringComparison.Ordinal);
        Assert.Equal(expected, text);
        Assert.NotNull(result.Conversion);
        Assert.NotEmpty(result.Conversion.Entries);
        Assert.Equal(ConversionTestHelper.Fields(expectedResult.Conversion!.Entries), ConversionTestHelper.Fields(result.Conversion.Entries));
    }

    [Fact]
    public void CreateGedzipPassesTheTargetAndTheStrategyToTheWriter()
    {
        var writer = new StubWriter((_, _) => { });

        GedzipAdapter.CreateGedzip(new GedcomDocument(), writer, new MemoryStream());
        Assert.Equal(GedcomSpecVersion.Gedcom70, writer.Options!.TargetVersion);
        Assert.Equal(DowngradeStrategy.ReportAndDrop, writer.Options.DowngradeStrategy);

        GedzipAdapter.CreateGedzip(new GedcomDocument(), writer, new MemoryStream(), DowngradeStrategy.ReportAndKeepAsExtension);
        Assert.Equal(GedcomSpecVersion.Gedcom70, writer.Options.TargetVersion);
        Assert.Equal(DowngradeStrategy.ReportAndKeepAsExtension, writer.Options.DowngradeStrategy);
    }

    // 1.x set the version of the caller's document to 7.0.
    [Fact]
    public void CreateGedzipDoesNotChangeTheDocument()
    {
        var document = Read(Text551);

        GedzipAdapter.CreateGedzip(document, _writer, new MemoryStream());

        Assert.Equal(GedcomSpecVersion.Gedcom551, document.SourceVersion);
        Assert.Empty(GedcomDocumentComparer.Compare(Read(Text551), document));
    }

    [Fact]
    public void CreateGedzipIsDeterministic()
    {
        byte[] Build()
        {
            using var output = new MemoryStream();
            GedzipAdapter.CreateGedzip(Read(Text551), new GedcomExportWriter(), output);
            return output.ToArray();
        }

        var first = Build();

        Assert.Equal(first, Build());

        // Whatever the time zone, the DOS time and date in the first local file header (offsets 10 and 12) are
        // 00:00:00 and 1980-01-01.
        Assert.Equal(0x04034B50u, BinaryPrimitives.ReadUInt32LittleEndian(first));
        Assert.Equal(0x0000, BinaryPrimitives.ReadUInt16LittleEndian(first.AsSpan(10)));
        Assert.Equal(0x0021, BinaryPrimitives.ReadUInt16LittleEndian(first.AsSpan(12)));
    }

    // The archives themselves may differ: a non-seekable output has the sizes after the data.
    [Fact]
    public void EachKindOfOutputIsDeterministicAndHoldsTheSameManifest()
    {
        byte[] Build(MemoryStream output)
        {
            using (output)
            {
                GedzipAdapter.CreateGedzip(Read(Text551), _writer, output);
                return output.ToArray();
            }
        }

        var seekable = Build(new MemoryStream());
        var nonSeekable = Build(new NonSeekableStream([]));

        Assert.Equal(seekable, Build(new MemoryStream()));
        Assert.Equal(nonSeekable, Build(new NonSeekableStream([])));
        Assert.Equal(Assert.Single(Entries(seekable)).Content, Assert.Single(Entries(nonSeekable)).Content);
    }

    [Fact]
    public void AWriteThatThrowsLeavesTheOutputEmpty()
    {
        // The writer refuses a tag with a space.
        var document = Read(Text551);
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = new GedcomStructure { Tag = "_A B" } });
        using var output = new MemoryStream();

        Assert.Throws<InvalidOperationException>(() => GedzipAdapter.CreateGedzip(document, _writer, output));
        Assert.Equal(0, output.Length);

        // A writer that had already written part of the file.
        var thrown = new IOException("test");
        var writer = new StubWriter((stream, _) =>
        {
            stream.Write("0 HEAD\n"u8);
            throw thrown;
        });

        Assert.Same(thrown, Assert.Throws<IOException>(() => GedzipAdapter.CreateGedzip(document, writer, output)));
        Assert.Equal(0, output.Length);
        Assert.True(output.CanWrite);
    }

    [Fact]
    public void CreateGedzipWritesToANonSeekableStreamAndLeavesItOpen()
    {
        var document = Read(Text70);
        using var output = new NonSeekableStream([]);

        GedzipAdapter.CreateGedzip(document, _writer, output);

        Assert.True(output.CanWrite);
        using var input = new MemoryStream(output.ToArray());
        Assert.Empty(GedcomDocumentComparer.Compare(document, GedzipAdapter.ParseGedzip(input, _reader)));
    }

    [Fact]
    public void ParseGedzipReadsGedcomGed()
    {
        using var input = new MemoryStream(Zip(("gedcom.ged", Text70), ("media/photo.jpg", "x")));

        var document = GedzipAdapter.ParseGedzip(input, _reader);

        Assert.Equal(GedcomSpecVersion.Gedcom70, document.SourceVersion);
        Assert.Empty(GedcomDocumentComparer.Compare(Read(Text70), document));
        Assert.True(input.CanRead);
    }

    [Fact]
    public void ParseGedzipReadsTheSmokeArchive()
    {
        using var input = File.OpenRead(CorpusPaths.SmokeFile("sample-70.gdz"));
        using var expected = File.OpenRead(CorpusPaths.SmokeFile("utf8-70.ged"));

        var document = GedzipAdapter.ParseGedzip(input, _reader);

        Assert.Equal(3, document.Individuals.Count);
        Assert.Empty(GedcomDocumentComparer.Compare(_reader.Parse(expected), document));
    }

    [Fact]
    public void ParseGedzipOpensAOneDotThreeArchive() =>
        AssertReads("John", ("tree.ged", Text551));

    [Fact]
    public void ParseGedzipPrefersGedcomGed() =>
        AssertReads("Zoë", ("a.ged", Text551), ("gedcom.ged", Text70), ("tree.ged", Text551));

    [Fact]
    public void ParseGedzipFindsGedcomGedInAnyCase() =>
        AssertReads("Zoë", ("a.ged", Text551), ("GEDCOM.Ged", Text70));

    [Fact]
    public void ParseGedzipPrefersTheExactCase() =>
        AssertReads("Zoë", ("GEDCOM.GED", Text551), ("gedcom.ged", Text70), ("Gedcom.ged", Text551));

    [Theory]
    [InlineData("old/tree.ged")]
    [InlineData("old/gedcom.ged")]
    [InlineData("old\\gedcom.ged")]
    public void ParseGedzipIgnoresAGedInASubfolder(string name)
    {
        AssertReads("Zoë", (name, Text551), ("TREE.GED", Text70));
        AssertThrowsInvalidData((name, Text551));
    }

    [Fact]
    public void ParseGedzipWithoutAGedThrows()
    {
        AssertThrowsInvalidData();
        AssertThrowsInvalidData(("secret.txt", Text551));
    }

    [Fact]
    public void ParseGedzipWithSeveralGedsAndNoGedcomGedThrows()
    {
        var message = AssertThrowsInvalidData(("secret.ged", Text551), ("secret2.GED", Text70));

        Assert.Contains("2", message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseGedzipOfAStreamThatIsNotAZipThrows()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(Text551));

        Assert.Throws<InvalidDataException>(() => GedzipAdapter.ParseGedzip(input, _reader));
        Assert.True(input.CanRead);
    }

    [Fact]
    public void GedzipRoundTripKeepsTheModel()
    {
        var document = Read(Text70);
        using var archive = new MemoryStream();

        GedzipAdapter.CreateGedzip(document, _writer, archive);
        archive.Position = 0;

        Assert.Empty(GedcomDocumentComparer.Compare(document, GedzipAdapter.ParseGedzip(archive, _reader)));
    }

    // The encoding detection reads the start of the file and goes back, which reopens the entry.
    [Theory]
    [InlineData("ansel-551.ged", false)]
    [InlineData("ansel-551.ged", true)]
    [InlineData("utf16le-551.ged", false)]
    [InlineData("utf16le-551.ged", true)]
    public void ParseGedzipReadsOtherEncodings(string file, bool nonSeekable)
    {
        var bytes = File.ReadAllBytes(CorpusPaths.SmokeFile(file));
        var zip = Zip(CompressionLevel.Optimal, ("gedcom.ged", bytes));
        using var input = nonSeekable ? new NonSeekableStream(zip) : new MemoryStream(zip);

        var document = GedzipAdapter.ParseGedzip(input, _reader);

        Assert.NotEmpty(document.Individuals);
        Assert.Empty(GedcomDocumentComparer.Compare(_reader.Parse(new MemoryStream(bytes)), document));
        Assert.True(input.CanRead);
    }

    [Fact]
    public void ADeclaredSizeOverTheLimitGivesFileTooLargeWithoutUnpacking()
    {
        var zip = Zip(("gedcom.ged", Text551));

        // An invalid deflate block: unpacking any of it throws.
        zip[DataOffset(zip)] = 0xFF;
        using var input = new MemoryStream(zip);

        AssertTooLarge(GedzipAdapter.ParseGedzip(input, Reader(Text551.Length - 1)));
        Assert.Throws<InvalidDataException>(() => GedzipAdapter.ParseGedzip(input, Reader(Text551.Length)));
    }

    // A stored (uncompressed) entry that is longer than it declares. Runtime 10.0.15 does not hold it to the declared
    // size, so the adapter's limit stops it: the file is FileTooLarge below the real length and whole at it. Runtime
    // 10.0.16 ends it at the declared 10 bytes, as it does a deflated entry, so the file reads as the first 10 bytes.
    // Either way the adapter never reads past its limit; any other document is a failure.
    [Fact]
    public void AStoredEntryLongerThanItDeclaresNeverPassesTheLimit()
    {
        var zip = DeclareSize(Zip(CompressionLevel.NoCompression, ("gedcom.ged", Encoding.UTF8.GetBytes(Text551))), 10);
        using var input = new MemoryStream(zip);
        var declared = Read(Text551[..10]);

        var belowLength = GedzipAdapter.ParseGedzip(input, Reader(Text551.Length - 1));
        if (belowLength.Diagnostics.Any(d => d.Code == GedcomDiagnosticCode.FileTooLarge))
        {
            AssertTooLarge(belowLength);
        }
        else
        {
            Assert.Empty(GedcomDocumentComparer.Compare(declared, belowLength));
        }

        var atLength = GedzipAdapter.ParseGedzip(input, Reader(Text551.Length));
        Assert.True(
            GedcomDocumentComparer.Compare(declared, atLength).Count == 0
            || GedcomDocumentComparer.Compare(Read(Text551), atLength).Count == 0,
            "Expected the first 10 bytes or the whole file.");
    }

    // .NET ends a deflated entry at its declared size, without an exception: a zip bomb unpacks no further, and the
    // file reads as one that was cut off.
    [Fact]
    public void ADeflatedEntryLongerThanItDeclaresEndsAtTheDeclaredSize()
    {
        var declared = Text551.IndexOf("0 @F1@", StringComparison.Ordinal);
        using var input = new MemoryStream(DeclareSize(Zip(("gedcom.ged", Text551)), declared));

        var document = GedzipAdapter.ParseGedzip(input, Reader(declared));

        Assert.Single(document.Individuals);
        Assert.Empty(document.Families);
        Assert.Contains(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.MissingTrailer);
    }

    [Fact]
    public void ACustomAdapterGetsASeekableReadOnlyStream()
    {
        var bytes = Enumerable.Range(0, 20_000).Select(i => (byte)(i % 251)).ToArray();
        using var input = new MemoryStream(Zip(CompressionLevel.Optimal, ("gedcom.ged", bytes)));
        Stream? seen = null;
        var expected = new GedcomDocument();
        var reader = new StubReader(stream =>
        {
            seen = stream;
            Assert.True(stream.CanRead);
            Assert.True(stream.CanSeek);
            Assert.False(stream.CanWrite);
            Assert.Equal(bytes.Length, stream.Length);
            Assert.Equal(0, stream.Position);

            // Forward, back, relative to each origin, and past the end.
            Assert.Equal(15_000, stream.Seek(15_000, SeekOrigin.Begin));
            Assert.Equal(bytes[15_000], stream.ReadByte());
            Assert.Equal(15_001, stream.Position);
            Assert.Equal(14_001, stream.Seek(-1000, SeekOrigin.Current));
            Assert.Equal(bytes[14_001], stream.ReadByte());
            Assert.Equal(19_999, stream.Seek(-1, SeekOrigin.End));
            Assert.Equal(bytes[19_999], stream.ReadByte());
            Assert.Equal(-1, stream.ReadByte());
            stream.Position = 30_000;
            Assert.Equal(-1, stream.ReadByte());
            Assert.Equal(30_000, stream.Position);

            stream.Position = 5;
            var array = new byte[10];
            Assert.Equal(4, stream.ReadAtLeast(array.AsSpan(3, 4), 4));
            Assert.Equal(bytes[5..9], array[3..7]);
            stream.Position = 0;
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            Assert.Equal(bytes, copy.ToArray());

            Assert.Throws<ArgumentOutOfRangeException>(() => stream.Position = -1);
            Assert.Throws<IOException>(() => stream.Seek(-1, SeekOrigin.Begin));
            Assert.Throws<ArgumentException>(() => stream.Seek(0, (SeekOrigin)9));
            Assert.Throws<NotSupportedException>(() => stream.Write(array, 0, 1));
            Assert.Throws<NotSupportedException>(() => stream.SetLength(0));
            stream.Flush();
            return expected;
        });

        Assert.Same(expected, GedzipAdapter.ParseGedzip(input, reader));
        Assert.False(seen!.CanRead);
        Assert.False(seen.CanSeek);
        Assert.Throws<ObjectDisposedException>(() => seen.ReadByte());
    }

    [Fact]
    public void AnExceptionFromTheAdapterPassesThrough()
    {
        using var input = new MemoryStream(Zip(("gedcom.ged", Text551)));
        var thrown = new IOException("test");
        Stream? seen = null;
        var reader = new StubReader(stream =>
        {
            seen = stream;
            Assert.Equal('0', stream.ReadByte());
            throw thrown;
        });

        Assert.Same(thrown, Assert.Throws<IOException>(() => GedzipAdapter.ParseGedzip(input, reader)));
        Assert.False(seen!.CanRead);
        Assert.Throws<ObjectDisposedException>(() => seen.ReadByte());
        Assert.True(input.CanRead);
    }

    [Fact]
    public async Task TheEntryStreamReadsAsynchronously()
    {
        var bytes = Encoding.UTF8.GetBytes(Text551);
        using var archive = new ZipArchive(new MemoryStream(Zip(("gedcom.ged", Text551))), ZipArchiveMode.Read);
        await using var stream = new ZipEntryStream(archive.Entries[0]);

        // Twice, so the second copy reopens the entry.
        for (var i = 0; i < 2; i++)
        {
            stream.Position = 0;
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            Assert.Equal(bytes, copy.ToArray());
        }
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        Assert.Equal("gedzipStream", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.ParseGedzip(null!, _reader)).ParamName);
        Assert.Equal("importAdapter", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.ParseGedzip(Stream.Null, null!)).ParamName);
        Assert.Equal("document", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.CreateGedzip(null!, _writer, Stream.Null)).ParamName);
        Assert.Equal("exportWriter", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.CreateGedzip(new GedcomDocument(), null!, Stream.Null)).ParamName);
        Assert.Equal("outputStream", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.CreateGedzip(new GedcomDocument(), _writer, null!)).ParamName);
    }

    private static GedcomDocument Read(string text) => WriterTestHelper.Read(text);

    private static GedcomImportAdapter Reader(long maxFileSize) =>
        new(NullLogger<GedcomImportAdapter>.Instance, Options.Create(new GedcomImportOptions { MaxFileSizeBytes = maxFileSize }));

    private static void AssertTooLarge(GedcomDocument document)
    {
        Assert.Equal(GedcomDiagnosticCode.FileTooLarge, Assert.Single(document.Diagnostics).Code);
        Assert.Empty(document.Individuals);
    }

    private void AssertReads(string givenName, params (string Name, string Text)[] entries)
    {
        using var input = new MemoryStream(Zip(entries));
        var document = GedzipAdapter.ParseGedzip(input, _reader);
        Assert.Equal(givenName, Assert.Single(Assert.Single(document.Individuals).Names).GivenName);
    }

    private string AssertThrowsInvalidData(params (string Name, string Text)[] entries)
    {
        using var input = new MemoryStream(Zip(entries));
        var message = Assert.Throws<InvalidDataException>(() => GedzipAdapter.ParseGedzip(input, _reader)).Message;
        Assert.DoesNotContain("secret", message, StringComparison.Ordinal);
        Assert.DoesNotContain("old", message, StringComparison.Ordinal);
        Assert.True(input.CanRead);
        return message;
    }

    private static byte[] Zip(params (string Name, string Text)[] entries) =>
        Zip(CompressionLevel.Optimal, [.. entries.Select(e => (e.Name, Encoding.UTF8.GetBytes(e.Text)))]);

    internal static byte[] Zip(CompressionLevel level, params (string Name, byte[] Content)[] entries)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var stream = archive.CreateEntry(name, level).Open();
                stream.Write(content);
            }
        }

        return output.ToArray();
    }

    private static List<(string Name, byte[] Content)> Entries(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        return [.. archive.Entries.Select(e =>
        {
            using var stream = e.Open();
            using var content = new MemoryStream();
            stream.CopyTo(content);
            return (e.FullName, content.ToArray());
        })];
    }

    // The first entry's data follows its 30-byte local header, name and extra field.
    internal static int DataOffset(byte[] zip) =>
        30 + BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(26)) + BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(28));

    // Sets the uncompressed size of a one-entry archive, in the local header and in the central directory.
    internal static byte[] DeclareSize(byte[] zip, int size)
    {
        BinaryPrimitives.WriteInt32LittleEndian(zip.AsSpan(22), size);
        var directory = zip.AsSpan().LastIndexOf("PK\u0001\u0002"u8);
        BinaryPrimitives.WriteInt32LittleEndian(zip.AsSpan(directory + 24), size);
        return zip;
    }

    private sealed class StubReader(Func<Stream, GedcomDocument> parse) : IGedcomImportAdapter
    {
        public GedcomDocument Parse(Stream gedcomFile) => parse(gedcomFile);

        public Task<GedcomDocument> ParseAsync(Stream gedcomFile, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<GedcomDocument[]> ParseParallelAsync(IEnumerable<Stream> gedcomFiles, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubWriter(Action<Stream, GedcomWriteOptions?> write) : IGedcomExportWriter
    {
        public GedcomWriteOptions? Options { get; private set; }

        public GedcomWriteResult Write(GedcomDocument document, Stream output, GedcomWriteOptions? options = null)
        {
            Options = options;
            write(output, options);
            return new GedcomExportWriter().Write(document, Stream.Null, options);
        }

        public Task<GedcomWriteResult> WriteAsync(
            GedcomDocument document, Stream output, GedcomWriteOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public string WriteToString(GedcomDocument document) => throw new NotSupportedException();

        public string WriteToString(GedcomDocument document, GedcomWriteOptions? options) => throw new NotSupportedException();

        public string WriteToString(GedcomDocument document, GedcomWriteOptions? options, out GedcomWriteResult result) =>
            throw new NotSupportedException();
    }

    private sealed class NonSeekableStream : MemoryStream
    {
        public NonSeekableStream(byte[] bytes)
        {
            base.Write(bytes, 0, bytes.Length);
            base.Seek(0, SeekOrigin.Begin);
        }

        public override bool CanSeek => false;

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();
    }
}
