using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Conversion;
using Gedcom.Vector.Writing;
using Microsoft.Extensions.Logging;
using Xunit;
using static Gedcom.Vector.Tests.Writing.WriterTestHelper;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>The public export writer over <see cref="GedcomDocumentWriter"/> (Plan 6 Task 4).</summary>
public class GedcomExportWriterTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";
    private const string Records = "0 @I1@ INDI\n1 NAME Zo\u00EB /Doe/\n1 FAMS @F1@\n0 @F1@ FAM\n1 HUSB @I1@\n0 TRLR\n";

    private static readonly GedcomWriteOptions To70 = new() { TargetVersion = GedcomSpecVersion.Gedcom70 };
    private static readonly GedcomWriteOptions To551 = new() { TargetVersion = GedcomSpecVersion.Gedcom551 };
    private static readonly GedcomWriteOptions Utf16 = new() { Encoding = GedcomOutputEncoding.Utf16 };

    private readonly GedcomExportWriter _writer = new();

    public static TheoryData<string, GedcomWriteOptions?> Writes => new()
    {
        { Head551, null },
        { Head551, Lf },
        { Head551, Utf16 },
        { Head551, To70 },
        { Head70, null },
        { Head70, To551 },
    };

    [Theory]
    [MemberData(nameof(Writes))]
    public void WriteToStringMatchesTheInternalWriter(string head, GedcomWriteOptions? options)
    {
        var document = Read(head + Records);
        var expected = GedcomDocumentWriter.WriteToString(document, options, out var expectedResult);

        Assert.Equal(expected, _writer.WriteToString(document, options));
        Assert.Equal(expected, _writer.WriteToString(document, options, out var result));
        AssertSameResult(expectedResult, result);
    }

    [Fact]
    public void WriteToStringTakesNoOptionsOrNullOptions()
    {
        var document = Read(Head551 + Records);
        var expected = (Head551 + Records).ReplaceLineEndings("\r\n");

        Assert.Equal(expected, _writer.WriteToString(document));
        Assert.Equal(expected, _writer.WriteToString(document, null));
        Assert.Equal(expected, _writer.WriteToString(document, options: null));
    }

    [Theory]
    [MemberData(nameof(Writes))]
    public void WriteMatchesTheInternalWriter(string head, GedcomWriteOptions? options)
    {
        var document = Read(head + Records);
        using var expected = new MemoryStream();
        using var actual = new MemoryStream();
        var expectedResult = GedcomDocumentWriter.Write(document, expected, options);

        var result = _writer.Write(document, actual, options);

        Assert.Equal(expected.ToArray(), actual.ToArray());
        AssertSameResult(expectedResult, result);
    }

    [Fact]
    public async Task WriteReturnsTheDiagnostics()
    {
        var document = DocumentWithADiagnostic();

        var result = _writer.Write(document, Stream.Null);
        var asyncResult = await _writer.WriteAsync(document, Stream.Null);
        _writer.WriteToString(document, null, out var stringResult);

        Assert.All([result, asyncResult, stringResult], r =>
        {
            var diagnostic = Assert.Single(r.Diagnostics);
            Assert.Equal(GedcomDiagnosticCode.ContentNotWritable, diagnostic.Code);
            Assert.Equal("@I1@", diagnostic.RecordXref);
            Assert.Null(r.Conversion);
        });
    }

    [Fact]
    public void WriteWithAnotherTargetReturnsTheConversionReport()
    {
        // 7.0 has no RFN, so the conversion has something to report.
        var document = Read(Head551 + "0 @I1@ INDI\n1 RFN 1\n0 TRLR\n");
        using var output = new MemoryStream();

        var result = _writer.Write(document, output, To70);

        Assert.NotNull(result.Conversion);
        Assert.NotEmpty(result.Conversion.Entries);
        Assert.Contains("2 VERS 7.0", Encoding.UTF8.GetString(output.ToArray()), StringComparison.Ordinal);
        Assert.Equal(GedcomSpecVersion.Gedcom551, document.SourceVersion);
    }

    [Theory]
    [InlineData(Head551)]
    [InlineData(Head70)]
    public void WriteDefaultsToTheSourceVersion(string head)
    {
        var document = Read(head + Records);
        using var output = new MemoryStream();

        var result = _writer.Write(document, output);

        Assert.Null(result.Conversion);
        Assert.Equal((head + Records).ReplaceLineEndings("\r\n"), Encoding.UTF8.GetString(output.ToArray()));
    }

    // A buffer length of 7 splits the output over many buffers, as a document over 64 MB does.
    [Theory]
    [MemberData(nameof(Writes))]
    public async Task WriteAsyncMatchesWrite(string head, GedcomWriteOptions? options)
    {
        var document = Read(head + Records);
        using var expected = new MemoryStream();
        var expectedResult = _writer.Write(document, expected, options);

        foreach (var writer in new[] { _writer, new GedcomExportWriter { MaxBufferLength = 7 } })
        {
            using var actual = new AsyncOnlyStream();
            var result = await writer.WriteAsync(document, actual, options);

            Assert.Equal(expected.ToArray(), actual.Written);
            AssertSameResult(expectedResult, result);
        }
    }

    [Fact]
    public async Task WriteAsyncHonoursCancellation()
    {
        using var output = new MemoryStream();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _writer.WriteAsync(Read(Head551 + Records), output, cancellationToken: new CancellationToken(canceled: true)));

        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task WriteAsyncHonoursCancellationDuringTheCopy()
    {
        using var source = new CancellationTokenSource();
        using var output = new AsyncOnlyStream(source.Cancel);
        var writer = new GedcomExportWriter { MaxBufferLength = 7 };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => writer.WriteAsync(Read(Head551 + Records), output, cancellationToken: source.Token));

        Assert.Equal(7, output.Written.Length);
    }

    // The check between the write into memory and the copy.
    [Fact]
    public async Task ACancelledCopyOfTheBufferWritesNothing()
    {
        using var buffer = new SegmentedWriteBuffer(4);
        buffer.Write("0 TRLR"u8);
        using var output = new MemoryStream();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => buffer.WriteToAsync(output, new CancellationToken(canceled: true)));

        Assert.Equal(0, output.Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheBufferIsSentInPieces(bool useAsync)
    {
        var bytes = new byte[(3 * SegmentedWriteBuffer.MaxWriteLength) + 5];
        new Random(1).NextBytes(bytes);
        using var buffer = new SegmentedWriteBuffer(SegmentedWriteBuffer.DefaultSegmentLength);
        buffer.Write(bytes);
        using var output = new WriteLengthsStream();

        if (useAsync)
        {
            await buffer.WriteToAsync(output, CancellationToken.None);
        }
        else
        {
            buffer.WriteTo(output);
        }

        Assert.Equal(bytes, output.ToArray());
        Assert.Equal([.. Enumerable.Repeat(SegmentedWriteBuffer.MaxWriteLength, 3), 5], output.Lengths);
    }

    [Fact]
    public async Task NullArgumentsThrow()
    {
        var document = new GedcomDocument();

        Assert.Equal("document", Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, Stream.Null)).ParamName);
        Assert.Equal("output", Assert.Throws<ArgumentNullException>(() => _writer.Write(document, null!)).ParamName);
        Assert.Equal("document", (await Assert.ThrowsAsync<ArgumentNullException>(() => _writer.WriteAsync(null!, Stream.Null))).ParamName);
        Assert.Equal("output", (await Assert.ThrowsAsync<ArgumentNullException>(() => _writer.WriteAsync(document, null!))).ParamName);
        Assert.Equal("document", Assert.Throws<ArgumentNullException>(() => _writer.WriteToString(null!)).ParamName);
        Assert.Equal("document", Assert.Throws<ArgumentNullException>(() => _writer.WriteToString(null!, null, out _)).ParamName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WriteToANonSeekableStreamStartsAtItsPositionAndLeavesItOpen(bool useAsync)
    {
        var document = Read(Head70 + Records);
        using var output = new NonSeekableStream();
        output.WriteByte((byte)'x');

        _ = useAsync ? await _writer.WriteAsync(document, output, Lf) : _writer.Write(document, output, Lf);

        Assert.False(output.Disposed);
        Assert.Equal("x" + Head70 + Records, Encoding.UTF8.GetString(output.ToArray()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnExceptionFromTheOutputPassesThrough(bool useAsync)
    {
        var document = Read(Head551 + Records);
        var expected = new IOException("disk full");
        using var output = new FailingStream(expected);

        var actual = await Assert.ThrowsAsync<IOException>(
            async () => _ = useAsync ? await _writer.WriteAsync(document, output) : _writer.Write(document, output));

        Assert.Same(expected, actual);
    }

    [Fact]
    public async Task EachWriteLogsOneSummaryOfCounts()
    {
        var logger = new CapturingLogger<GedcomExportWriter>();
        var writer = new GedcomExportWriter(logger);
        var document = DocumentWithADiagnostic();

        writer.Write(document, Stream.Null);
        await writer.WriteAsync(document, Stream.Null);
        writer.WriteToString(document);
        writer.WriteToString(document, null, out _);

        Assert.Equal(Enumerable.Repeat(LogLevel.Information, 4), logger.Levels);
        Assert.All(logger.Messages, m => Assert.Equal("Wrote GEDCOM output: 1 individuals, 0 families, 1 diagnostics, 0 conversion entries", m));
    }

    [Fact]
    public async Task AFailedWriteLogsNoSummary()
    {
        var logger = new CapturingLogger<GedcomExportWriter>();
        using var output = new FailingStream(new IOException("disk full"));

        await Assert.ThrowsAsync<IOException>(() => new GedcomExportWriter(logger).WriteAsync(new GedcomDocument(), output));

        Assert.Empty(logger.Messages);
    }

    private static GedcomDocument DocumentWithADiagnostic()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n0 TRLR\n");
        document.Individuals[0].Events.Add(new IndividualEvent { Kind = (IndividualEventKind)999 });
        return document;
    }

    private static void AssertSameResult(GedcomWriteResult expected, GedcomWriteResult actual)
    {
        Assert.Equal(Describe(expected.Diagnostics), Describe(actual.Diagnostics));
        Assert.Equal(expected.Conversion is null, actual.Conversion is null);
        Assert.Equal(ConversionTestHelper.Fields(expected.Conversion?.Entries), ConversionTestHelper.Fields(actual.Conversion?.Entries));
        Assert.Equal(Describe(expected.Conversion?.Diagnostics), Describe(actual.Conversion?.Diagnostics));
    }

    private static IEnumerable<(GedcomDiagnosticCode Code, string? Xref, string? TagPath, string Message)>? Describe(IEnumerable<GedcomDiagnostic>? diagnostics) =>
        diagnostics?.Select(d => (d.Code, d.RecordXref, d.TagPath, d.Message));

    private sealed class NonSeekableStream : MemoryStream
    {
        public bool Disposed { get; private set; }

        public override bool CanSeek => false;

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class WriteLengthsStream : MemoryStream
    {
        public List<int> Lengths { get; } = [];

        public override void Write(byte[] buffer, int offset, int count)
        {
            Lengths.Add(count);
            base.Write(buffer, offset, count);
        }
    }

    private abstract class WriteOnlyStream : Stream
    {
        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }

    /// <summary>Refuses synchronous writes, as an ASP.NET Core response body does, and runs an action after each write.</summary>
    private sealed class AsyncOnlyStream(Action? afterWrite = null) : WriteOnlyStream
    {
        private readonly List<byte> _written = [];

        public byte[] Written => _written.ToArray();

        public override void Write(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Synchronous write.");

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            _written.AddRange(buffer.Span);
            afterWrite?.Invoke();
        }
    }

    private sealed class FailingStream(Exception exception) : WriteOnlyStream
    {
        public override void Write(byte[] buffer, int offset, int count) => throw exception;
    }
}
