using Xunit;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Tests.Mapping;

public class PointerResolutionTests
{
    private const string Sentinel = "SENTINEL-VALUE-7731";

    // A test-only record map: a record P with a pointer LINK to a family and a nested SUB holding another LINK.
    private static readonly StructureMap<PRecord> RecordMap = new StructureMap<PRecord>("record-P", "P-SUB")
        .AddRead("LINK", "P-LINK", GedcomVersions.Both, static (record, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            record.Links.Add(child.Value!);
        }, pointer: PointerShape.Required, target: RecordKind.Family)
        .AddRead("WHO", "P-WHO", GedcomVersions.Both, static (record, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            record.Links.Add(child.Value!);
        }, pointer: PointerShape.Required, target: RecordKind.Individual)
        .AddRead("SUB", "P-SUB", GedcomVersions.Both, MapSub);

    private static void MapSub(PRecord record, GedcomStructure child, MapScope scope) =>
        record.Subs.Add(scope.Context.Element(child, scope, new PRecord(), RecordMap));

    private sealed class PRecord : GedcomRecord
    {
        public List<string> Links { get; } = [];

        public List<PRecord> Subs { get; } = [];
    }

    private sealed class Harness
    {
        private int _index;

        public MapContext Context { get; } = new(GedcomSpecVersion.Gedcom70, new DiagnosticBag(100), null);

        public GedcomModelMapper Mapper { get; }

        public Harness() => Mapper = new GedcomModelMapper(new GedcomDocument(), Context);

        public IReadOnlyList<GedcomDiagnostic> Diagnostics => Context.Diagnostics.Items;

        public PRecord Map(string text, RecordKind kind) =>
            MapStructure(GedcomStructure.ParseGedcomText(text, GedcomSpecVersion.Gedcom70), kind);

        public PRecord MapStructure(GedcomStructure structure, RecordKind kind)
        {
            Context.BeginRecord(structure);
            return Context.MapRecord(structure, new MapScope(Context, _index++, "record-P"), new PRecord(), RecordMap, kind);
        }

        public void Index(string text, RecordKind kind)
        {
            Context.IndexRecord(GedcomStructure.ParseGedcomText(text, GedcomSpecVersion.Gedcom70), kind);
        }
    }

    private static GedcomDiagnostic Single(Harness h, GedcomDiagnosticCode code) =>
        Assert.Single(h.Diagnostics, d => d.Code == code);

    [Fact]
    public void MappedRecordTreesAreNotKeptUntilPointersResolve()
    {
        // The index and the pointer queue keep values only, so a record's raw tree can be collected once it is mapped.
        var h = new Harness();
        var weak = MapAndForget(h, "0 @P1@ P\n1 LINK @F9@\n1 SUB\n2 SUB\n");
        MapAndForget(h, "0 @P1@ P\n");

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(weak.TryGetTarget(out _));

        h.Mapper.Complete();
        var dangling = Single(h, GedcomDiagnosticCode.DanglingPointer);
        Assert.Equal((2, "@P1@", "P.LINK"), (dangling.Line, dangling.RecordXref, dangling.TagPath));
        var duplicate = Single(h, GedcomDiagnosticCode.DuplicateXref);
        Assert.Equal((1, "@P1@", "P"), (duplicate.Line, duplicate.RecordXref, duplicate.TagPath));
        Assert.Equal(2, h.Diagnostics.Count);
    }

    // Not inlined, so no local in the caller's frame keeps the structure alive.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference<GedcomStructure> MapAndForget(Harness h, string text)
    {
        var structure = GedcomStructure.ParseGedcomText(text, GedcomSpecVersion.Gedcom70);
        h.MapStructure(structure, RecordKind.Source);
        return new WeakReference<GedcomStructure>(structure);
    }

    [Fact]
    public void VoidPointerIsAccepted()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 LINK @VOID@\n1 WHO @VOID@\n1 LINK @F9@\n", RecordKind.Source);
        h.Mapper.Complete();

        // The sibling dangling pointer proves Complete checked the queue; the two @VOID@ pointers raise nothing.
        Assert.Equal(3, h.Context.Pointers.Count);
        Assert.Equal(4, Single(h, GedcomDiagnosticCode.DanglingPointer).Line);
        Assert.Single(h.Diagnostics);
    }

    [Fact]
    public void LowercaseVoidIsAnOrdinaryDanglingPointer()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 LINK @void@\n", RecordKind.Source);
        h.Mapper.Complete();

        Assert.Equal(2, Single(h, GedcomDiagnosticCode.DanglingPointer).Line);
        Assert.Single(h.Diagnostics);
    }

    [Fact]
    public void VoidWithSurroundingWhitespaceIsNotAVoidPointer()
    {
        // Read from a line, the padded text is not a pointer at all: the rule requires one, so it is kept with 3005.
        var h = new Harness();
        var record = h.Map("0 @P1@ P\n1 LINK  @VOID@ \n", RecordKind.Source);
        h.Mapper.Complete();

        Assert.Empty(record.Links);
        Assert.Equal("LINK", Assert.Single(record.Extensions).Structure.Tag);
        Assert.Empty(h.Context.Pointers);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, Assert.Single(h.Diagnostics).Code);

        // Queued as it stands, it is compared exactly, so it names no record.
        var queued = new Harness();
        var link = new GedcomStructure { Tag = "LINK", Value = " @VOID@ ", ValueIsPointer = true, SourceLine = 2 };
        queued.Context.Pointer(link, new MapScope(queued.Context, 0, "P-LINK", RecordKind.Family));
        queued.Mapper.Complete();

        Assert.Equal(GedcomDiagnosticCode.DanglingPointer, Assert.Single(queued.Diagnostics).Code);
    }

    [Fact]
    public void MissingTargetRaisesDanglingPointer()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 LINK @F9@\n", RecordKind.Source);
        h.Mapper.Complete();

        var diagnostic = Single(h, GedcomDiagnosticCode.DanglingPointer);
        Assert.Equal(2, diagnostic.Line);
        Assert.Equal("@P1@", diagnostic.RecordXref);
        Assert.Equal("P.LINK", diagnostic.TagPath);
        Assert.Contains("LINK", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WrongKindRaisesPointerTargetMismatch()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 SUB\n2 LINK @I1@\n", RecordKind.Source);
        h.Index("0 @I1@ INDI\n", RecordKind.Individual);
        h.Mapper.Complete();

        var diagnostic = Single(h, GedcomDiagnosticCode.PointerTargetMismatch);
        Assert.Equal(3, diagnostic.Line);
        Assert.Equal("@P1@", diagnostic.RecordXref);
        Assert.Equal("P.SUB.LINK", diagnostic.TagPath);
        Assert.DoesNotContain(h.Diagnostics, d => d.Code == GedcomDiagnosticCode.DanglingPointer);
    }

    [Fact]
    public void ForwardPointerResolves()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 LINK @F1@\n1 WHO @I1@\n1 LINK @F9@\n", RecordKind.Source);
        h.Index("0 @F1@ FAM\n", RecordKind.Family);
        h.Index("0 @I1@ INDI\n", RecordKind.Individual);
        h.Mapper.Complete();

        // The records indexed after the pointers were queued resolve them; the sibling @F9@ proves the check ran.
        Assert.Equal(4, Single(h, GedcomDiagnosticCode.DanglingPointer).Line);
        Assert.Single(h.Diagnostics);
    }

    [Fact]
    public void PointerToAnExtensionRecordIsAMismatch()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 LINK @X1@\n", RecordKind.Source);
        h.Index("0 @X1@ _EXT\n", RecordKind.Extension);
        h.Mapper.Complete();

        Single(h, GedcomDiagnosticCode.PointerTargetMismatch);
    }

    [Fact]
    public void DuplicateXrefKeepsFirstAndWarns()
    {
        var h = new Harness();
        h.Map("0 @A@ P\n", RecordKind.Individual);
        h.Map("0 @A@ P\n1 LINK @A@\n", RecordKind.Family);
        h.Mapper.Complete();

        var duplicate = Single(h, GedcomDiagnosticCode.DuplicateXref);
        Assert.Equal(1, duplicate.Line);
        Assert.Equal("@A@", duplicate.RecordXref);
        Assert.Equal("P", duplicate.TagPath);

        // The first entry (Individual) stayed, so a pointer expecting a family names the wrong kind.
        Single(h, GedcomDiagnosticCode.PointerTargetMismatch);
    }

    [Fact]
    public void MissingXrefOnATypedRecordRaisesMissingRecordXref()
    {
        var h = new Harness();
        var record = h.Map("0 P\n", RecordKind.Individual);
        h.Map("0 P\n", RecordKind.Extension);
        h.Mapper.Complete();

        Assert.Equal("", record.Xref);
        var diagnostic = Single(h, GedcomDiagnosticCode.MissingRecordXref);
        Assert.Equal(1, diagnostic.Line);
        Assert.Equal("P", diagnostic.TagPath);
        Assert.Null(diagnostic.RecordXref);
    }

    [Fact]
    public void TwoTypedRecordsWithoutXrefsAreNotDuplicates()
    {
        var h = new Harness();
        h.Map("0 P\n", RecordKind.Individual);
        h.Map("0 P\n", RecordKind.Family);
        h.Mapper.Complete();

        // Each raises MissingRecordXref; neither is indexed, so the shared empty xref is no DuplicateXref.
        Assert.Equal(2, h.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.MissingRecordXref));
        Assert.DoesNotContain(h.Diagnostics, d => d.Code == GedcomDiagnosticCode.DuplicateXref);
        Assert.Equal(2, h.Diagnostics.Count);
    }

    [Fact]
    public void DiagnosticsNameXrefAndPathNotValues()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 LINK @" + Sentinel + "@\n1 SUB " + Sentinel + "\n2 WHO @I1@\n", RecordKind.Source);
        h.Map("0 @P1@ P\n", RecordKind.Source);
        h.Index("0 @I1@ FAM\n", RecordKind.Family);
        h.Mapper.Complete();

        Assert.Equal(3, h.Diagnostics.Count);
        foreach (var diagnostic in h.Diagnostics)
        {
            Assert.DoesNotContain(Sentinel, diagnostic.ToString(), StringComparison.Ordinal);
            Assert.DoesNotContain("@I1@", diagnostic.Message, StringComparison.Ordinal);
        }

        Assert.Contains(h.Diagnostics, d => d.Code == GedcomDiagnosticCode.DanglingPointer && d.TagPath == "P.LINK");
        Assert.Contains(h.Diagnostics, d => d.Code == GedcomDiagnosticCode.PointerTargetMismatch && d.TagPath == "P.SUB.WHO");
    }

    [Fact]
    public void ADeepPointerHasItsFullTagPath()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 SUB\n2 SUB\n3 SUB\n4 LINK @F9@\n", RecordKind.Source);
        h.Mapper.Complete();

        Assert.Equal("P.SUB.SUB.SUB.LINK", Single(h, GedcomDiagnosticCode.DanglingPointer).TagPath);
    }

    [Fact]
    public void CompleteChecksEveryPointerOnce()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 LINK @F9@\n1 LINK @F8@\n", RecordKind.Source);
        h.Mapper.Complete();

        Assert.Equal(2, h.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.DanglingPointer));
        Assert.Throws<InvalidOperationException>(h.Mapper.Complete);
    }

    [Fact]
    public void ExtensionRecordsAreIndexedByTheReader()
    {
        var result = MappingTestReader.Read(
            "0 @I1@ FOO\n0 @I1@ FOO\n0 @X1@ _EXT\n0 @X1@ _OTHER\n0 @I1@ _THIRD\n0 FOO\n",
            GedcomSpecVersion.Gedcom70);

        var duplicates = result.Document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.DuplicateXref).ToArray();
        var first = MappingTestReader.HeaderLines(GedcomSpecVersion.Gedcom70) + 1;
        Assert.Equal([first + 1, first + 3, first + 4], duplicates.Select(d => d.Line ?? -1).Order());
        Assert.Equal(["@I1@", "@X1@", "@I1@"], duplicates.OrderBy(d => d.Line).Select(d => d.RecordXref));

        // Extension records do not raise MissingRecordXref, even without an xref.
        Assert.DoesNotContain(result.Document.Diagnostics, d => d.Code == GedcomDiagnosticCode.MissingRecordXref);
    }

    private static string DanglingRecord(int pointers)
    {
        var builder = new System.Text.StringBuilder("0 @P1@ P\n");
        for (var i = 0; i < pointers; i++)
        {
            builder.Append("1 LINK @F").Append(i).Append("@\n");
        }

        return builder.ToString();
    }

    [Fact]
    public void DiagnosticPathWorkStopsAtTheCap()
    {
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(5), null);
        var mapper = new GedcomModelMapper(new GedcomDocument(), context);
        var first = GedcomStructure.ParseGedcomText(DanglingRecord(50), GedcomSpecVersion.Gedcom70);
        context.BeginRecord(first);
        context.MapRecord(first, new MapScope(context, 0, "record-P"), new PRecord(), RecordMap, RecordKind.Source);
        mapper.Complete();

        // The bag fills only while the pointers resolve, so each was looked up once but one path string serves them all.
        Assert.True(context.Diagnostics.IsFull);
        Assert.Equal(50, context.PathLookups);

        // Pointers queued once the bag is full capture no path at all.
        var later = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(5), null);
        for (var i = 0; i < 5; i++)
        {
            later.Diagnostics.Add(GedcomDiagnosticCode.InvalidPayload, i + 1, null, "X", "X");
        }

        var laterMapper = new GedcomModelMapper(new GedcomDocument(), later);
        var second = GedcomStructure.ParseGedcomText(DanglingRecord(50), GedcomSpecVersion.Gedcom70);
        later.BeginRecord(second);
        later.MapRecord(second, new MapScope(later, 0, "record-P"), new PRecord(), RecordMap, RecordKind.Source);
        laterMapper.Complete();

        Assert.Equal(1, context.PathsBuilt);
        Assert.Equal(6, context.Diagnostics.Items.Count);
        Assert.Equal(6, later.Diagnostics.Items.Count);
        Assert.Equal(0, later.PathLookups);
        Assert.Equal(0, later.PathsBuilt);
        Assert.Equal(50, later.Diagnostics.SuppressedCount);
    }

    [Fact]
    public void ManyDanglingPointersInOneRecordResolveInLinearWork()
    {
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(100_000), null);
        var mapper = new GedcomModelMapper(new GedcomDocument(), context);
        var text = DanglingRecord(20_000) + "1 SUB\n2 LINK @F1@\n2 LINK @F2@\n";
        var structure = GedcomStructure.ParseGedcomText(text, GedcomSpecVersion.Gedcom70);
        context.BeginRecord(structure);
        context.MapRecord(structure, new MapScope(context, 0, "record-P"), new PRecord(), RecordMap, RecordKind.Source);
        mapper.Complete();

        // One lookup per pointer, and each distinct path string built once and shared.
        var items = context.Diagnostics.Items;
        Assert.Equal(20_002, items.Count);
        Assert.Equal(20_002, context.PathLookups);
        Assert.Equal(2, context.PathsBuilt);
        Assert.Equal("P.LINK", items[19_999].TagPath);
        Assert.Same(items[0].TagPath, items[19_999].TagPath);
        Assert.Equal("P.SUB.LINK", items[20_001].TagPath);
        Assert.Same(items[20_000].TagPath, items[20_001].TagPath);
        Assert.Same(items[0].Message, items[19_999].Message);
        Assert.Equal(1, context.Diagnostics.MessagesFormatted);
    }

    [Fact]
    public void IndexIsBuiltOnceAtExactCapacity()
    {
        var h = new Harness();
        for (var i = 0; i < 5000; i++)
        {
            h.Index("0 @R" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "@ INDI\n", RecordKind.Individual);
        }

        Assert.Equal(0, h.Context.RecordIndexBuilds);
        h.Mapper.Complete();

        Assert.Equal(1, h.Context.RecordIndexBuilds);
        Assert.InRange(h.Context.RecordIndexCapacity, 5000, 6250);
    }

    [Fact]
    public void DuplicateXrefDiagnosticsFollowRecordOrder()
    {
        var h = new Harness();
        h.Index("0 @A@ INDI\n", RecordKind.Individual);
        h.Index("0 @B@ INDI\n", RecordKind.Individual);
        h.Context.Diagnostics.Add(GedcomDiagnosticCode.InvalidPayload, 99, null, "X", "X");
        h.Index("0 @B@ INDI\n", RecordKind.Individual);
        h.Index("0 @A@ INDI\n", RecordKind.Individual);
        h.Index("0 @B@ INDI\n", RecordKind.Individual);
        Assert.Single(h.Diagnostics);

        h.Mapper.Complete();

        Assert.Equal(
            ["@B@", "@A@", "@B@"],
            h.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.DuplicateXref).Select(d => d.RecordXref));
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, h.Diagnostics[0].Code);
    }

    [Fact]
    public void MapperOverheadOnExtensionRecordsStaysSmall()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(ExtensionRecordsFile(6000));

        // Warm up, then measure each read on its own.
        Read(bytes, mapModel: true);
        Read(bytes, mapModel: false);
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

        Read(bytes, mapModel: true);
        Read(bytes, mapModel: false);
        var mapped = Measure(bytes, mapModel: true);
        var raw = Measure(bytes, mapModel: false);

        // Measured 7,176,776 B extra after Task 12 (FAM mapped: 2,000 families with their spouse, wife, child and MARR
        // objects, and the 4,000 PointerTargetMismatch diagnostics gone), up from 5,764,184 B after Task 11b (lazy model
        // lists, shared diagnostic paths and messages, chunked pointer queue); the limit is that plus 20%. It covers the
        // typed model this shape fills (about 1.4 KB per INDI, about 0.7 KB per FAM).
        // Raise it only for model members a later task adds on purpose, with the new measurement.
        Assert.InRange(mapped - raw, long.MinValue, 8_612_000);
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

    private static long Measure(byte[] bytes, bool mapModel)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        Read(bytes, mapModel);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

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
