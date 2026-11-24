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
        .Add("LINK", "P-LINK", GedcomVersions.Both, static (record, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            record.Links.Add(child.Value!);
        }, pointer: PointerShape.Required, target: RecordKind.Family)
        .Add("WHO", "P-WHO", GedcomVersions.Both, static (record, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            record.Links.Add(child.Value!);
        }, pointer: PointerShape.Required, target: RecordKind.Individual)
        .Add("SUB", "P-SUB", GedcomVersions.Both, MapSub);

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

        public PRecord Map(string text, RecordKind kind)
        {
            var structure = GedcomStructure.ParseGedcomText(text, GedcomSpecVersion.Gedcom70);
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
    public void VoidPointerIsAccepted()
    {
        var h = new Harness();
        h.Map("0 @P1@ P\n1 LINK @VOID@\n1 WHO @VOID@\n", RecordKind.Source);
        h.Mapper.Complete();

        Assert.Empty(h.Diagnostics);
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
        h.Map("0 @P1@ P\n1 LINK @F1@\n1 WHO @I1@\n", RecordKind.Source);
        h.Index("0 @F1@ FAM\n", RecordKind.Family);
        h.Index("0 @I1@ INDI\n", RecordKind.Individual);
        h.Mapper.Complete();

        Assert.Empty(h.Diagnostics);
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
    public void ExtensionAndPlaceholderRecordsAreIndexedByTheReader()
    {
        var result = MappingTestReader.Read(
            "0 @I1@ INDI\n0 @I1@ INDI\n0 @X1@ _EXT\n0 @X1@ _OTHER\n0 @I1@ _THIRD\n0 INDI\n",
            GedcomSpecVersion.Gedcom70);

        var duplicates = result.Document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.DuplicateXref).ToArray();
        var first = MappingTestReader.HeaderLines(GedcomSpecVersion.Gedcom70) + 1;
        Assert.Equal([first + 1, first + 3, first + 4], duplicates.Select(d => d.Line ?? -1).Order());
        Assert.Equal(["@I1@", "@X1@", "@I1@"], duplicates.OrderBy(d => d.Line).Select(d => d.RecordXref));

        // Placeholder standard records do not raise MissingRecordXref until an area task maps them.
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
        var text = DanglingRecord(50);
        var structure = GedcomStructure.ParseGedcomText(text, GedcomSpecVersion.Gedcom70);
        context.BeginRecord(structure);
        context.MapRecord(structure, new MapScope(context, 0, "record-P"), new PRecord(), RecordMap, RecordKind.Source);
        mapper.Complete();

        Assert.Equal(6, context.Diagnostics.Items.Count);
        Assert.True(context.Diagnostics.IsFull);
        Assert.Equal(5, context.PathsBuilt);
    }

    [Fact]
    public void ManyDanglingPointersInOneRecordResolveInLinearWork()
    {
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(100_000), null);
        var mapper = new GedcomModelMapper(new GedcomDocument(), context);
        var text = DanglingRecord(20_000);
        var structure = GedcomStructure.ParseGedcomText(text, GedcomSpecVersion.Gedcom70);
        context.BeginRecord(structure);
        context.MapRecord(structure, new MapScope(context, 0, "record-P"), new PRecord(), RecordMap, RecordKind.Source);
        mapper.Complete();

        Assert.Equal(20_000, context.Diagnostics.Items.Count);
        Assert.Equal(1, context.ParentMapBuilds);
        Assert.Equal("P.LINK", context.Diagnostics.Items[19_999].TagPath);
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
    public void MappingAllocatesLittleOverStructureReading()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(BigFile(4000, 2000));

        // Warm up, then measure each read on its own.
        Read(bytes, mapModel: true);
        Read(bytes, mapModel: false);
        var mapped = Measure(bytes, mapModel: true);
        var raw = Measure(bytes, mapModel: false);

        Assert.InRange(mapped - raw, long.MinValue, 300 * 1024);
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

    // The benchmark's synthetic file: individuals and families with pointers, 6,000 records.
    private static string BigFile(int individuals, int families)
    {
        var sb = new System.Text.StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n");
        for (var i = 1; i <= individuals; i++)
        {
            sb.Append("0 @I").Append(i).Append("@ INDI\n1 NAME John").Append(i).Append(" /Doe/\n2 GIVN John\n2 SURN Doe\n1 SEX M\n1 BIRT\n2 DATE 1 JAN 1900\n2 PLAC New York, USA\n");
            sb.Append(i <= 2000 ? "1 FAMS @F" + ((i + 1) / 2) + "@\n" : "1 FAMC @F" + (i - 2000) + "@\n");
        }

        for (var i = 1; i <= families; i++)
        {
            sb.Append("0 @F").Append(i).Append("@ FAM\n1 HUSB @I").Append((i * 2) - 1).Append("@\n1 WIFE @I").Append(i * 2).Append("@\n1 CHIL @I").Append(i + 2000).Append("@\n1 MARR\n2 DATE 1 JUN 1925\n");
        }

        return sb.Append("0 TRLR\n").ToString();
    }
}
