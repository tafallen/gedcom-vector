using System;
using System.IO;
using System.Linq;
using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>
/// The allocation budgets count this thread's allocations, and the writer rents from shared pools, so they run with
/// no other test running.
/// </summary>
[CollectionDefinition(AllocationBudgetGroup.Name, DisableParallelization = true)]
public sealed class AllocationBudgetGroup
{
    public const string Name = "Allocation budget";

    private const int Runs = 5;

    /// <summary>
    /// Runs <paramref name="operation"/> once to warm up (JIT, static initialisation and the pools), then measures several
    /// runs and returns the fewest bytes this thread allocated in one. A garbage collection can trim the shared pools at any
    /// time, and the next run then allocates its buffers again; what the operation itself allocates is in every run.
    /// </summary>
    public static long MeasureSmallest(Action operation)
    {
        operation();
        long smallest = long.MaxValue;
        for (int i = 0; i < Runs; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            operation();
            smallest = Math.Min(smallest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return smallest;
    }
}

/// <summary>
/// Pins the export allocation defect found on 2026-11-22: the 1.3.2 writer allocates about 3.8 times its
/// output, mostly on the large object heap, costing one Gen2 collection per call and about 40% under
/// background GC on .NET 10. See docs/benchmarks/2026-11-22-export-gc-investigation.md and design section 8.
/// The Plan 5 writer (<see cref="GedcomDocumentWriter"/>) must meet both budgets below.
/// </summary>
[Collection(AllocationBudgetGroup.Name)]
public class ExportAllocationBudgetTests
{
    /// <summary>The smallest allocation that goes to the large object heap.</summary>
    private const long LargeObjectThreshold = 85_000;

    [Fact]
    public void WriteToStringAllocatesAtMostOneAndAHalfTimesTheReturnedString()
    {
        var document = ReadBenchmarkShapedDocument();
        string output = "";
        long allocated = AllocationBudgetGroup.MeasureSmallest(() => output = GedcomDocumentWriter.WriteToString(document, null, out _));

        long stringBytes = (long)output.Length * sizeof(char);
        Assert.True(
            allocated <= stringBytes * 3 / 2,
            $"WriteToString allocated {allocated:N0} bytes for a {stringBytes:N0}-byte string ({(double)allocated / stringBytes:F2}x); budget is 1.5x.");
    }

    [Fact]
    public void WriteToStreamAllocatesNoLargeObject()
    {
        var document = ReadBenchmarkShapedDocument();
        long allocated = AllocationBudgetGroup.MeasureSmallest(() => GedcomDocumentWriter.Write(document, Stream.Null));

        Assert.True(
            allocated < LargeObjectThreshold,
            $"Write to a stream allocated {allocated:N0} bytes in total; budget is under {LargeObjectThreshold:N0}.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ListOrderUsesNoExtraAllocation(bool edited)
    {
        // Any allocation per record, or per list, would exceed the budget. An edited document uses pooled arrays.
        const int Budget = 16_000;
        var sb = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n");
        for (int i = 1; i <= 2000; i++)
        {
            sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"0 @I{i}@ INDI\n1 DEAT Y\n1 NAME A\n1 OCCU b\n1 BIRT Y\n1 NAME B\n1 CAST c\n1 NOTE d\n");
        }

        var document = WriterTestHelper.Read(sb.Append("0 TRLR\n").ToString());
        if (edited)
        {
            document.Individuals.Reverse();
            document.Individuals.ForEach(i => i.Events.Reverse());
        }

        long allocated = AllocationBudgetGroup.MeasureSmallest(() => GedcomDocumentWriter.Write(document, Stream.Null));

        Assert.True(allocated < Budget, $"The write allocated {allocated:N0} bytes; budget is {Budget:N0}.");
    }

    [Fact]
    public void WriteToStreamUsesNoLargeObjectHeapBuffer()
    {
        var value = GedcomLineWriterTests.Words(300_000);
        using var writer = new GedcomLineWriter(GedcomSpecVersion.Gedcom551, GedcomLineEnding.CrLf, 255);
        writer.WriteStructure(GedcomLineWriterTests.Note(value), 0);
        var encoding = new UTF8Encoding(false);
        var allocated = AllocationBudgetGroup.MeasureSmallest(() => writer.WriteTo(Stream.Null, encoding));

        Assert.True(writer.Length > 300_000);
        Assert.True(allocated < LargeObjectThreshold, "allocated " + allocated);
    }

    [Theory]
    [InlineData(5_000, null)]
    [InlineData(15_000, null)] // past the cap of 10,000 diagnostics
    [InlineData(5_000, GedcomSpecVersion.Gedcom70)]
    public void ReportingLongLinesOfOneExtensionTakesLinearWork(int lines, GedcomSpecVersion? target)
    {
        // Searching from the extension's root for each reported line allocated 1.3 GB for 5,000 lines, so the allocation
        // shows quadratic work without a clock.
        var root = new GedcomStructure { Tag = "_REC", Xref = "@X1@" };
        for (int i = 0; i < lines; i++)
        {
            root.Children.Add(new GedcomStructure { Tag = "_V", Value = "a" + new string(' ', 300) + "b" });
        }

        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom551 };
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = root });

        long before = GC.GetAllocatedBytesForCurrentThread();
        var result = GedcomDocumentWriter.Write(document, Stream.Null, new GedcomWriteOptions { TargetVersion = target });
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(allocated < lines * 10_000L, $"The write allocated {allocated:N0} bytes for {lines:N0} lines.");
        if (target is null)
        {
            Assert.Equal("_REC._V", result.Diagnostics.Last(d => d.Code == GedcomDiagnosticCode.LineLengthExceeded).TagPath);
        }
    }

    // Similar shape to ParserBenchmarks (4000 individuals, 2000 families).
    private static GedcomDocument ReadBenchmarkShapedDocument()
    {
        var sb = new StringBuilder();
        sb.Append("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n");
        for (int i = 1; i <= 4000; i++)
        {
            sb.Append(System.Globalization.CultureInfo.InvariantCulture,
                $"0 @I{i}@ INDI\n1 NAME John{i} /Doe/\n1 SEX M\n1 BIRT\n2 DATE 1 JAN 1900\n2 PLAC New York, USA\n");
            if (i <= 2000)
                sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"1 FAMS @F{(i + 1) / 2}@\n");
            else
                sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"1 FAMC @F{i - 2000}@\n");
        }
        for (int i = 1; i <= 2000; i++)
        {
            sb.Append(System.Globalization.CultureInfo.InvariantCulture,
                $"0 @F{i}@ FAM\n1 HUSB @I{i * 2 - 1}@\n1 WIFE @I{i * 2}@\n1 CHIL @I{i + 2000}@\n1 MARR\n2 DATE 1 JUN 1925\n");
        }
        sb.Append("0 TRLR\n");

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(sb.ToString()));
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
    }
}
