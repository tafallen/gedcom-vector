using System;
using System.Globalization;
using System.IO;
using System.Linq;
using BenchmarkDotNet.Attributes;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;

namespace Gedcom.Vector.Benchmarks;

/// <summary>
/// The read of a large file (2.1 Plan 3): <see cref="BenchmarkData.CreateGedcom(int)"/> at <see cref="BenchmarkData.LargeScale"/>,
/// 40,000 individuals and 20,000 families, read in parallel (<c>MaxDegreeOfParallelism = 0</c>, which is opt-in; the default is 1). It is measured before reading in parallel is
/// built, so the later tasks show what they gain on a file big enough to be worth it. Its allocation is the memory figure;
/// the <c>--gc-report</c> workload <c>ReadLargeDocument</c> adds the peak heap.
/// </summary>
[MemoryDiagnoser]
public class LargeFileBenchmarks
{
    private byte[] _bytes = null!;

    [GlobalSetup]
    public void Setup()
    {
        // The file generator keeps its promises: scale 1 is the benchmark file, and a scale multiplies its records.
        var one = BenchmarkData.CreateGedcom(1);
        Check("scale 1 lines", BenchmarkData.LineCount, CountLines(one));
        Check("scale 1 records", BenchmarkData.RecordCount, CountRecords(one));

        _bytes = BenchmarkData.CreateGedcom(BenchmarkData.LargeScale);
        Check("large records", 6_000 * BenchmarkData.LargeScale + 2, CountRecords(_bytes));
        var document = MeasureReadingLargeDocument();
        Check("large individuals", 4_000 * BenchmarkData.LargeScale, document.Individuals.Count);
        Check("large families", 2_000 * BenchmarkData.LargeScale, document.Families.Count);
        Check("large diagnostics", 0, document.Diagnostics.Count);
        var single = MeasureReadingLargeDocumentSingleThreaded();
        Check("single-threaded individuals", document.Individuals.Count, single.Individuals.Count);
        Check("single-threaded families", document.Families.Count, single.Families.Count);
    }

    [Benchmark]
    public GedcomDocument MeasureReadingLargeDocument()
    {
        using var stream = new MemoryStream(_bytes);
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MaxDegreeOfParallelism = 0 }).Document;
    }

    /// <summary>The same read on one thread (<see cref="GedcomReadOptions.MaxDegreeOfParallelism"/> 1), for comparison with the parallel row, and the default read.</summary>
    [Benchmark]
    public GedcomDocument MeasureReadingLargeDocumentSingleThreaded()
    {
        using var stream = new MemoryStream(_bytes);
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MaxDegreeOfParallelism = 1 }).Document;
    }

    private static int CountLines(byte[] bytes) => bytes.Count(b => b == (byte)'\n');

    // A level-0 line starts the file or follows a line feed, and begins with "0 ".
    private static int CountRecords(byte[] bytes)
    {
        var count = 0;
        for (var i = 0; i < bytes.Length - 1; i++)
        {
            if (bytes[i] == (byte)'0' && bytes[i + 1] == (byte)' ' && (i == 0 || bytes[i - 1] == (byte)'\n'))
            {
                count++;
            }
        }

        return count;
    }

    private static void Check(string what, int expected, int actual)
    {
        if (expected != actual)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"{what}: expected {expected}, measured {actual}."));
        }
    }
}
