using System.Text;
using Gedcom.Vector;
using Gedcom.Vector.Tests.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Gedcom;

public class GedcomImportAdapterStreamTests
{
    private const string Family =
        "0 @I1@ INDI\n1 NAME John /Doe/\n1 SEX M\n1 FAMS @F1@\n" +
        "0 @I2@ INDI\n1 NAME Jane /Roe/\n1 SEX Q\n1 FAMS @F1@\n" +
        "0 @F1@ FAM\n1 HUSB @I1@\n1 WIFE @I2@\n";

    // ANSI (Windows-1252) text, so an encoding detected anywhere but at the start of the stream gives a wrong name.
    private static readonly byte[] AnsiFile =
        Encoding.Latin1.GetBytes("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 CHAR ANSI\n0 @I1@ INDI\n1 NAME Zo\u00EB /Baker/\n0 TRLR\n");

    [Fact]
    public async Task ParseNullStreamThrowsArgumentNullException()
    {
        var adapter = new GedcomImportAdapter();

        Assert.Throws<ArgumentNullException>(() => adapter.Parse(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => adapter.ParseAsync(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => adapter.ParseParallelAsync(null!));
    }

    [Fact]
    public async Task NonSeekableStreamThrows()
    {
        var adapter = new GedcomImportAdapter();
        using var stream = new NonSeekableStream();

        Assert.Equal("gedcomFile", Assert.Throws<ArgumentException>(() => adapter.Parse(stream)).ParamName);
        Assert.Equal("gedcomFile", (await Assert.ThrowsAsync<ArgumentException>(() => adapter.ParseAsync(stream))).ParamName);
    }

    [Fact]
    public void ParseReturnsTheTypedDocument()
    {
        var document = new GedcomImportAdapter().Parse(GedcomTestData.ToStream(Family));

        Assert.Equal(GedcomSpecVersion.Gedcom551, document.SourceVersion);
        Assert.Equal(["@I1@", "@I2@"], document.Individuals.Select(i => i.Xref));
        Assert.Equal("Doe", document.Individuals[0].Names[0].Surname);
        Assert.Equal("@F1@", Assert.Single(document.Families).Xref);
    }

    [Fact]
    public async Task ParseAsyncMatchesParse()
    {
        var adapter = new GedcomImportAdapter();

        var expected = adapter.Parse(GedcomTestData.ToStream(Family));
        var actual = await adapter.ParseAsync(GedcomTestData.ToStream(Family));

        Assert.Equal(2, actual.Individuals.Count);
        Assert.Empty(GedcomDocumentComparer.Compare(expected, actual));
        Assert.NotEmpty(expected.Diagnostics);
        Assert.Equal(expected.Diagnostics.Select(d => (d.Code, d.Line)), actual.Diagnostics.Select(d => (d.Code, d.Line)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ParsingStartsAtTheStartOfTheStreamAndLeavesItOpen(bool useAsync)
    {
        var adapter = new GedcomImportAdapter();
        using var stream = new MemoryStream(AnsiFile);
        stream.Position = stream.Length;

        var document = useAsync ? await adapter.ParseAsync(stream) : adapter.Parse(stream);

        Assert.Equal("Zo\u00EB", Assert.Single(document.Individuals).Names[0].GivenName);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public async Task ParseAsyncHonoursCancellation()
    {
        var adapter = new GedcomImportAdapter();
        var cancelled = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => adapter.ParseAsync(GedcomTestData.ToStream(Family), cancelled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => adapter.ParseParallelAsync([GedcomTestData.ToStream(Family)], cancelled));
    }

    [Fact]
    public async Task ParseAsyncHonoursCancellationDuringTheCopy()
    {
        using var source = new CancellationTokenSource();
        using var stream = new HookedStream(AnsiFile, source.Cancel);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new GedcomImportAdapter().ParseAsync(stream, source.Token));
    }

    [Fact]
    public async Task ParseParallelAsyncKeepsInputOrder()
    {
        // The first files are the largest, so they tend to finish last.
        var streams = Enumerable.Range(0, 20)
            .Select(i => GedcomTestData.ToStream($"0 @N{i}@ INDI\n" + string.Concat(Enumerable.Repeat("1 NOTE text\n", (20 - i) * 200))))
            .ToList();

        var documents = await new GedcomImportAdapter().ParseParallelAsync(streams);

        Assert.Equal(Enumerable.Range(0, 20).Select(i => $"@N{i}@"), documents.Select(d => Assert.Single(d.Individuals).Xref));
    }

    [Fact]
    public async Task ParseParallelAsyncPropagatesAFailingStream()
    {
        // The failing stream fails while the good one is in its first read, which then takes a while longer. The waits
        // are bounded and unchecked, so one processor (no parallelism) only makes the test slower.
        using var reading = new ManualResetEventSlim();
        using var failing = new ManualResetEventSlim();
        using var good = new HookedStream(AnsiFile, () =>
        {
            reading.Set();
            failing.Wait(TimeSpan.FromSeconds(5));
            Thread.Sleep(200);
        });
        using var bad = new NonSeekableStream(() =>
        {
            reading.Wait(TimeSpan.FromSeconds(5));
            failing.Set();
        });

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => new GedcomImportAdapter().ParseParallelAsync([good, bad]));

        // The good stream was read to its end before the task completed.
        Assert.Equal("gedcomFile", exception.ParamName);
        Assert.Equal(good.Length, good.Position);
        Assert.True(good.ReachedEnd);
    }

    private sealed class NonSeekableStream(Action? onCheck = null) : MemoryStream
    {
        public override bool CanSeek
        {
            get
            {
                onCheck?.Invoke();
                return false;
            }
        }
    }

    /// <summary>Runs an action during the first read, and records whether a read reached the end.</summary>
    private sealed class HookedStream(byte[] bytes, Action onFirstRead) : MemoryStream(bytes)
    {
        private bool _hooked;

        public bool ReachedEnd { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (!_hooked)
            {
                _hooked = true;
                onFirstRead();
            }

            var read = base.Read(buffer, offset, count);
            ReachedEnd |= read == 0;
            return read;
        }
    }
}
