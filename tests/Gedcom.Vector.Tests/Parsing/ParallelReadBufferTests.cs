using System.Text;
using Gedcom.Vector.Parsing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

/// <summary>
/// A parallel read of a memory stream that exposes its buffer reads that buffer instead of copying the file, so
/// <see cref="GedcomImportAdapter.ParseAsync"/>, which buffers the file itself, holds it once. The allocation counts are
/// process-wide (the workers allocate on their own threads), so these run with no other test running.
/// </summary>
[Collection(AllocationBudgetGroup.Name)]
public class ParallelReadBufferTests
{
    private const int Runs = 3;

    // About 6 MB, well above the default threshold.
    private static readonly byte[] Bytes = Encoding.UTF8.GetBytes(ParallelReadTests.Generate(30_000));

    private static readonly GedcomReadOptions Options = new() { MaxDegreeOfParallelism = 4 };

    // The fewest bytes allocated by the whole process in one run, after a warm-up run.
    private static long Smallest(Func<long> run)
    {
        run();
        var smallest = long.MaxValue;
        for (var i = 0; i < Runs; i++)
        {
            smallest = Math.Min(smallest, run());
        }

        return smallest;
    }

    private static long ReadAllocating(Func<MemoryStream> create)
    {
        using var stream = create();
        var before = GC.GetTotalAllocatedBytes(precise: true);
        var result = GedcomDocumentReader.Read(stream, Options);
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - before;
        Assert.True(result.ReadInParallel);
        return allocated;
    }

    private static MemoryStream Exposed()
    {
        var stream = new MemoryStream(Bytes.Length);
        stream.Write(Bytes);
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void ParallelReadReusesAnExposedBuffer()
    {
        var copied = Smallest(() => ReadAllocating(() => new MemoryStream(Bytes, writable: false)));
        var reused = Smallest(() => ReadAllocating(Exposed));

        Assert.True(copied - reused > Bytes.Length * 3L / 4, $"copied {copied:N0} B, reused {reused:N0} B, file {Bytes.Length:N0} B");
    }

    [Fact]
    public async Task ParseAsyncHoldsTheFileOnce()
    {
        var adapter = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, Microsoft.Extensions.Options.Options.Create(new GedcomImportOptions { MaxDegreeOfParallelism = 4 }));

        // Parse reads through a size-limited stream, which the parallel read copies once; ParseAsync copies the file into
        // its own buffer, which the parallel read then reuses.
        var parse = Smallest(() =>
        {
            using var stream = new MemoryStream(Bytes, writable: false);
            var before = GC.GetTotalAllocatedBytes(precise: true);
            adapter.Parse(stream);
            return GC.GetTotalAllocatedBytes(precise: true) - before;
        });

        await adapter.ParseAsync(new MemoryStream(Bytes, writable: false));
        var parseAsync = long.MaxValue;
        for (var i = 0; i < Runs; i++)
        {
            using var stream = new MemoryStream(Bytes, writable: false);
            var before = GC.GetTotalAllocatedBytes(precise: true);
            await adapter.ParseAsync(stream);
            parseAsync = Math.Min(parseAsync, GC.GetTotalAllocatedBytes(precise: true) - before);
        }

        Assert.True(parseAsync - parse < Bytes.Length / 2, $"ParseAsync {parseAsync:N0} B, Parse {parse:N0} B, file {Bytes.Length:N0} B");
    }
}
