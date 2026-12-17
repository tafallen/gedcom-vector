using System;
using System.Globalization;
using System.IO;
using BenchmarkDotNet.Attributes;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Benchmarks;

/// <summary>
/// The stages of a read of <see cref="BenchmarkData"/>, each row going one stage further than the one before, so a
/// stage's cost is its row minus the row before: lines, raw structures, mapping without pointer resolution, and pointer
/// resolution. The rows are ungated (2.1 Plan 1). They follow the steps of a real read that the benchmark file needs and
/// skip the rest: ANSEL decoding, the 7.0 schema, the second read for 5.5.1 xrefs with spaces, and the placeholder
/// records for text before the header. The benchmark file has two distinct date texts, so the mapped rows hardly pay
/// for date parsing; <see cref="ParseDistinctDates"/> measures that cost apart, over 6,000 distinct dates.
/// </summary>
[MemoryDiagnoser]
public class ReadStageBenchmarks
{
    private static readonly string[] Months = ["JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC"];

    private byte[] _bytes = null!;
    private string[] _dates = null!;

    [GlobalSetup]
    public void Setup()
    {
        _bytes = BenchmarkData.CreateGedcom();
        _dates = new string[6_000];
        for (var i = 0; i < _dates.Length; i++)
        {
            _dates[i] = string.Create(CultureInfo.InvariantCulture, $"{1 + i % 28} {Months[i / 28 % 12]} {1700 + i / 336}");
        }

        // The rows stand for the real read only while they do what it does on this file.
        Check(nameof(ReadStageLines), BenchmarkData.LineCount, ReadStageLines());
        Check(nameof(ReadStageStructures), BenchmarkData.RecordCount, ReadStageStructures());
        var real = GedcomDocumentReader.Read(new MemoryStream(_bytes), new GedcomReadOptions()).Document;
        var staged = ReadStageResolved();
        Check(nameof(ReadStageResolved) + " individuals", real.Individuals.Count, staged.Individuals.Count);
        Check(nameof(ReadStageResolved) + " families", real.Families.Count, staged.Families.Count);
        Check(nameof(ReadStageResolved) + " diagnostics", real.Diagnostics.Count, staged.Diagnostics.Count);
        var noChecks = ReadStageResolvedNoChecks();
        Check(nameof(ReadStageResolvedNoChecks) + " individuals", staged.Individuals.Count, noChecks.Individuals.Count);
        Check(nameof(ReadStageResolvedNoChecks) + " families", staged.Families.Count, noChecks.Families.Count);
        Check(nameof(ParseDistinctDates), _dates.Length, ParseDistinctDates());
    }

    [Benchmark]
    public int ReadStageLines()
    {
        using var stream = new MemoryStream(_bytes);
        var encoding = GedcomEncodingDetector.Detect(stream);
        using var lines = new GedcomLineReader(stream, encoding, GedcomLineReader.DefaultBufferSize, GedcomLineReader.DefaultMaxLineLength);
        var count = 0;
        while (lines.TryReadLine(out _, out _))
        {
            count++;
        }

        return count;
    }

    [Benchmark]
    public int ReadStageStructures()
    {
        using var stream = new MemoryStream(_bytes);
        var encoding = GedcomEncodingDetector.Detect(stream);
        using var lines = new GedcomLineReader(stream, encoding, GedcomLineReader.DefaultBufferSize, GedcomLineReader.DefaultMaxLineLength);
        // The node pool as in a real read, so this row is the prefix of ReadStageMapped: each record's raw tree is taken
        // back once it is done with, and the next record reuses its nodes.
        var pool = new RawNodePool();
        var reader = new GedcomStructureReader(lines, new GedcomStringPool(GedcomDocumentReader.XrefPoolCapacity(stream)), new DiagnosticBag(10_000), null) { NodePool = pool };
        var count = 0;
        for (; reader.ReadRecord() is { } record; count++)
        {
            if (count == 0)
            {
                reader.UseVersion(GedcomSpecVersion.Gedcom551);
            }

            pool.ReturnTree(record);
        }

        return count;
    }

    /// <summary>Mapping without pointer resolution, with the value checks of a default read.</summary>
    [Benchmark]
    public GedcomDocument ReadStageMapped() => Map(resolve: false, new GedcomReadOptions().ValueChecks);

    /// <summary>Mapping and pointer resolution, with the value checks of a default read.</summary>
    [Benchmark]
    public GedcomDocument ReadStageResolved() => Map(resolve: true, new GedcomReadOptions().ValueChecks);

    /// <summary>
    /// <see cref="ReadStageResolved"/> with <see cref="GedcomValueChecks.None"/>: the ceiling of what deferring the value
    /// checks can save (2.1 Plan 2).
    /// </summary>
    [Benchmark]
    public GedcomDocument ReadStageResolvedNoChecks() => Map(resolve: true, GedcomValueChecks.None);

    [Benchmark]
    public int ParseDistinctDates()
    {
        var parsed = 0;
        foreach (var text in _dates)
        {
            // Kind forces the parse, which GedcomDate otherwise leaves until first use.
            if (new GedcomDate(text).Kind != GedcomDateKind.Unparsed)
            {
                parsed++;
            }
        }

        return parsed;
    }

    private GedcomDocument Map(bool resolve, GedcomValueChecks checks)
    {
        using var stream = new MemoryStream(_bytes);
        var encoding = GedcomEncodingDetector.Detect(stream);
        var bag = new DiagnosticBag(10_000);
        var document = new GedcomDocument();
        var pool = new RawNodePool();
        var context = new MapContext(GedcomSpecVersion.Gedcom551, bag, null) { NodePool = pool, ValueChecks = checks };
        var mapper = new GedcomModelMapper(document, context);
        using (var lines = new GedcomLineReader(stream, encoding, GedcomLineReader.DefaultBufferSize, GedcomLineReader.DefaultMaxLineLength))
        {
            var reader = new GedcomStructureReader(lines, new GedcomStringPool(GedcomDocumentReader.XrefPoolCapacity(stream)), bag, null) { NodePool = pool };
            for (var index = 0; reader.ReadRecord() is { } record; index++)
            {
                if (index == 0)
                {
                    reader.UseVersion(GedcomSpecVersion.Gedcom551);
                }

                mapper.MapRecord(record, index);
                pool.ReturnTree(record);
            }
        }

        if (resolve)
        {
            mapper.Complete();
        }

        // As the reader does: the diagnostics wait for their first read when value checks were queued.
        if (context.PendingValueChecks.Count > 0)
        {
            document.DeferDiagnostics(new DeferredValueChecks(bag, context.PendingValueChecks));
        }
        else
        {
            document.Diagnostics.AddRange(bag.Items);
        }

        return document;
    }

    private static void Check(string row, int expected, int actual)
    {
        if (expected != actual)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"{row}: expected {expected}, measured {actual}."));
        }
    }
}
