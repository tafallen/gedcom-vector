using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>
/// Budgets for what the model mapper allocates on top of reading the raw structures. The reader rents from shared pools,
/// so these tests run with no other test running.
/// </summary>
[Collection(AllocationBudgetGroup.Name)]
public class MapperAllocationTests
{
    [Fact]
    public void MapperOverheadOnExtensionRecordsStaysSmall()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(ExtensionRecordsFile(6000));

        var mapped = Measure(bytes, mapModel: true);
        var raw = Measure(bytes, mapModel: false);

        // Measured 445,424 B extra for 6,000 extension records (the exact-size index dictionary and its chunks
        // and the mapper per-record work), and 445,928 B after Task 11b (the path and message tables); the limit is
        // that plus about 20%. Typed records add their own objects later, so this input deliberately keeps every
        // record an extension. Measured 537,600 B once the index kept each record's xref, tag, line and kind instead of
        // the record itself (so a mapped record's raw tree is no longer held until pointers resolve); the limit is that
        // plus 20%.
        Assert.InRange(mapped - raw, long.MinValue, 645_000);
    }

    [Fact]
    public void MapperOverheadOnTheBenchmarkShapeStaysSmall()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(BenchmarkShapedFile());

        var mapped = Measure(bytes, mapModel: true);
        var raw = Measure(bytes, mapModel: false);

        // Measured 7,176,776 B extra after Task 12 (FAM mapped: 2,000 families with their spouse, wife, child and MARR
        // objects, and the 4,000 PointerTargetMismatch diagnostics gone), up from 5,764,184 B after Task 11b (lazy model
        // lists, shared diagnostic paths and messages, chunked pointer queue); the limit is that plus 20%. It covers the
        // typed model this shape fills (about 1.4 KB per INDI, about 0.7 KB per FAM).
        // Raise it only for model members a later task adds on purpose, with the new measurement.
        Assert.InRange(mapped - raw, long.MinValue, 8_612_000);
    }

    [Fact]
    public void LookingForMisplacedMediaValuesAllocatesNothing()
    {
        var record = GedcomStructure.ParseGedcomText("0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM jpg\n2 TITL Photo\n1 NOTE n\n",GedcomSpecVersion.Gedcom551);
        Assert.False(MisplacedMedia.FindInRecord(record, GedcomVersions.V551).Any);
        Assert.False(MisplacedMedia.FindInLink(record, GedcomVersions.V551).Any);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            MisplacedMedia.FindInRecord(record, GedcomVersions.V551);
            MisplacedMedia.FindInLink(record, GedcomVersions.V551);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // The converter calls MoveRaw for every structure, so one small object per call was 6% of what a conversion allocates.
    [Theory]
    [InlineData("record-OBJE")]
    [InlineData("OBJE")]
    [InlineData("NOTE")]
    public void MovingNoMisplacedMediaValueAllocatesNothing(string typeId)
    {
        var record = GedcomStructure.ParseGedcomText("0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM jpg\n2 TITL Photo\n1 NOTE n\n", GedcomSpecVersion.Gedcom551);
        var path = new List<string> { "OBJE" };
        var diagnostics = new DiagnosticBag(10);

        var allocated = AllocationBudgetGroup.MeasureSmallest(() =>
        {
            for (var i = 0; i < 1000; i++)
            {
                MisplacedMedia.MoveRaw(record, typeId, GedcomVersions.V551, path, "@M1@", diagnostics);
            }
        });

        Assert.Equal(0, allocated);
    }

    [Fact]
    public void CheckingValidXrefsForAConversionAllocatesNothing()
    {
        var record = GedcomStructure.ParseGedcomText("0 @I1@ INDI\n1 FAMS @F1@\n1 _X\n2 _Y @VOID@\n", GedcomSpecVersion.Gedcom551);
        var report = new ConversionReport(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70);
        var session = new ConversionSession([record], report.From, report.To, default, report);
        XrefRows? found = null;

        var allocated = AllocationBudgetGroup.MeasureSmallest(() =>
        {
            for (var i = 0; i < 1000; i++)
            {
                found ??= XrefRows.Find(session);
            }
        });

        Assert.Null(found);
        Assert.Equal(0, allocated);
    }

    // A scope and a tag path for each row that has nothing to do were 11% of what a conversion allocates. What is left is
    // the reference that the walk's copy of the list of children has for each child.
    [Theory]
    [InlineData("1 SEX M\n")]
    [InlineData("1 BIRT\n")]
    [InlineData("1 BAPL\n")]
    public void ARowWithNothingToDoAllocatesNothing(string line)
    {
        long Allocated(int count)
        {
            var session = SessionOf("0 @I1@ INDI\n" + string.Concat(Enumerable.Repeat(line, count)));
            return AllocationBudgetGroup.MeasureSmallest(() => GedcomVersionConverter.ApplyRows(session));
        }

        Assert.Equal(1000 * IntPtr.Size, Allocated(1010) - Allocated(10));
    }

    // Each session is swept once: a list that the sweep makes of a structure's children is there the second time.
    [Fact]
    public void TheLossSweepAllocatesNothingForAStructureItKeeps()
    {
        static long Allocated(int count)
        {
            var sessions = new Queue<ConversionSession>();
            for (var i = 0; i < 50; i++)
            {
                sessions.Enqueue(SessionOf("0 @I1@ INDI\n" + string.Concat(Enumerable.Repeat("1 BIRT\n2 DATE 1 JAN 1900\n", count))));
            }

            return AllocationBudgetGroup.MeasureSmallest(() => LossSweep.Run(sessions.Dequeue()));
        }

        Assert.Equal(Allocated(10), Allocated(1010));
    }

    private static ConversionSession SessionOf(string record)
    {
        var report = new ConversionReport(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70);
        return new ConversionSession([GedcomStructure.ParseGedcomText(record, GedcomSpecVersion.Gedcom551)], report.From, report.To, default, report);
    }

    // The ParserBenchmarks workload: 4,000 INDI with NAME (GIVN, SURN), SEX, BIRT (DATE, PLAC) and one FAMS or FAMC,
    // and 2,000 FAM with HUSB, WIFE, CHIL and MARR (DATE), in a 5.5.1 file.
    private static string BenchmarkShapedFile()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder("0 HEAD\n1 SOUR FAMTree\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n");
        for (var i = 1; i <= 4000; i++)
        {
            sb.Append(inv, $"0 @I{i}@ INDI\n1 NAME John{i} /Doe/\n2 GIVN John\n2 SURN Doe\n1 SEX M\n1 BIRT\n2 DATE 1 JAN 1900\n2 PLAC New York, USA\n");
            if (i <= 2000)
            {
                sb.Append(inv, $"1 FAMS @F{(i + 1) / 2}@\n");
            }
            else
            {
                sb.Append(inv, $"1 FAMC @F{i - 2000}@\n");
            }
        }

        for (var i = 1; i <= 2000; i++)
        {
            sb.Append(inv, $"0 @F{i}@ FAM\n1 HUSB @I{(i * 2) - 1}@\n1 WIFE @I{i * 2}@\n1 CHIL @I{i + 2000}@\n1 MARR\n2 DATE 1 JUN 1925\n");
        }

        return sb.Append("0 TRLR\n").ToString();
    }

    private static long Measure(byte[] bytes, bool mapModel) =>
        AllocationBudgetGroup.MeasureSmallest(() => Read(bytes, mapModel));

    private static void Read(byte[] bytes, bool mapModel)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        _ = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = mapModel });
    }

    // 6,000 level-0 records that stay extension records however many record types get mapped, in a 7.0 file.
    private static string ExtensionRecordsFile(int records)
    {
        var sb = new System.Text.StringBuilder("0 HEAD\n1 GEDC\n2 VERS 7.0\n");
        for (var i = 1; i <= records; i++)
        {
            sb.Append("0 @X").Append(i).Append("@ _REC\n1 _VAL v\n");
        }

        return sb.Append("0 TRLR\n").ToString();
    }
}
