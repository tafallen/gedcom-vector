using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

public class MappingCoreTests
{
    private static readonly StructureMap<Probe> ProbeMap = new StructureMap<Probe>("PROBE", "PROBE-SUB")
        .Add("NAME", "PROBE-NAME", GedcomVersions.Both, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, []))
            {
                probe.Name = child.Value;
            }
        }, single: true)
        .Add("SUB", "PROBE-SUB", GedcomVersions.Both, MapSub)
        .Add("DATE", "PROBE-DATE", GedcomVersions.Both, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, ["TIME"]))
            {
                probe.Date = child.Value;
                probe.Time = child.Children.Count > 0 ? child.Children[0].Value : null;
            }
        }, single: true)
        .Add("PHRASE", "PHRASE", GedcomVersions.V70, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, []))
            {
                probe.Phrase = child.Value;
            }
        }, single: true)
        .Add("LINK", "PROBE-LINK", GedcomVersions.Both, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, []))
            {
                probe.Links.Add(child.Value ?? "");
                scope.Context.Pointer(child, scope);
            }
        }, pointer: PointerShape.Required, target: RecordKind.Individual)
        .Add("HUSB", "PROBE-HUSB", GedcomVersions.Both, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, []))
            {
                probe.Husband = child.Value;
                scope.Context.Pointer(child, scope);
            }
        }, single: true, pointer: PointerShape.Required, target: RecordKind.Individual)
        .Add("RESN", "RESN", GedcomVersions.Both, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, []))
            {
                probe.Restrictions.Add(scope.Context.Enum<Restriction>(child));
            }
        })
        .Add("TEXT", "PROBE-TEXT", GedcomVersions.Both, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, []))
            {
                probe.Texts.Add(child.Value);
            }
        })
        .Add("SEX", "SEX", GedcomVersions.Both, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, []))
            {
                probe.Sexes.Add(scope.Context.Enum<Sex>(child));
            }
        })
        .Add("ROLE", "ROLE", GedcomVersions.Both, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, []))
            {
                probe.Roles.Add(scope.Context.Enum<AssociationRole>(child));
            }
        })
        .Add("ONLY", "PROBE-ONLY", GedcomVersions.Both, static (probe, child, scope) =>
        {
            if (scope.Context.Leaf(child, probe, scope, []))
            {
                probe.Only = child.Value;
            }
        }, under: ["PROBE-SUB"]);

    private static void MapSub(Probe probe, GedcomStructure child, MapScope scope) =>
        probe.Subs.Add(scope.Context.Element(child, scope, new Probe(), ProbeMap));

    private static readonly Action<Probe, GedcomExtension> KeepOnProbe =static (probe, extension) => probe.Extensions.Add(extension);

    private sealed class Probe : GedcomElement
    {
        public string? Name { get; set; }

        public string? Date { get; set; }

        public string? Time { get; set; }

        public string? Phrase { get; set; }

        public string? Only { get; set; }

        public string? Husband { get; set; }

        public List<GedcomEnumValue<Restriction>> Restrictions { get; } = [];

        public List<Probe> Subs { get; } = [];

        public List<string> Links { get; } = [];

        public List<string?> Texts { get; } = [];

        public List<GedcomEnumValue<Sex>> Sexes { get; } = [];

        public List<GedcomEnumValue<AssociationRole>> Roles { get; } = [];
    }

    private sealed record Mapped(Probe Probe, GedcomStructure Structure, MapContext Context, MappingAccounting Accounting)
    {
        public IReadOnlyList<GedcomDiagnostic> Diagnostics => Context.Diagnostics.Items;
    }

    private static Mapped MapProbe(string text, GedcomSpecVersion version = GedcomSpecVersion.Gedcom70)
    {
        var structure = GedcomStructure.ParseGedcomText(text, version);
        var accounting = new MappingAccounting();
        var context = new MapContext(version, new DiagnosticBag(100), accounting);
        var probe = new Probe();
        accounting.Record(structure, MappingDisposition.Modelled);
        ProbeMap.MapChildren(probe, structure, "PROBE", context, KeepOnProbe);
        ModelAssert.FullyAccounted(structure, accounting);
        return new Mapped(probe, structure, context, accounting);
    }

    private static GedcomDiagnostic SingleDiagnostic(Mapped mapped, GedcomDiagnosticCode code) =>
        Assert.Single(mapped.Diagnostics, d => d.Code == code);

    [Fact]
    public void UnmatchedChildBecomesExtensionWithItsIndex()
    {
        var mapped = MapProbe("0 PROBE\n1 NAME a\n1 _X b\n2 _Y c\n1 SUB\n2 _Z d\n");

        Assert.Equal("a", mapped.Probe.Name);
        var extension = Assert.Single(mapped.Probe.Extensions);
        Assert.Equal(1, extension.SourceOrder);
        Assert.Same(mapped.Structure.Children[1], extension.Structure);
        Assert.Equal(MappingDisposition.Extension, Disposition(mapped, extension.Structure));
        var sub = Assert.Single(mapped.Probe.Subs);
        Assert.Equal(2, sub.SourceOrder);
        Assert.Equal(0, Assert.Single(sub.Extensions).SourceOrder);
        Assert.Empty(mapped.Diagnostics);
    }

    [Fact]
    public void StandardTagWithoutRuleRaisesUnmodelledStandardTag()
    {
        var mapped = MapProbe("0 PROBE\n1 FOO secret\n1 _FOO secret\n1 SUB\n2 BAR secret\n");

        Assert.Equal(2, mapped.Probe.Extensions.Count);
        var diagnostics = mapped.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).ToList();
        Assert.Equal(2, diagnostics.Count);
        Assert.Equal(GedcomDiagnosticSeverity.Info, diagnostics[0].Severity);
        Assert.Equal(2, diagnostics[0].Line);
        Assert.Equal("FOO", diagnostics[0].TagPath);
        Assert.Equal(
            "A standard tag FOO is not defined at this position in this GEDCOM version; it was kept as an extension.",
            diagnostics[0].Message);
        Assert.Equal(5, diagnostics[1].Line);
        Assert.Equal("SUB.BAR", diagnostics[1].TagPath);
        Assert.All(mapped.Diagnostics, d => Assert.DoesNotContain("secret", d.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void RuleForOtherVersionIsIgnored()
    {
        var in551 = MapProbe("0 PROBE\n1 PHRASE words\n", GedcomSpecVersion.Gedcom551);

        Assert.Null(in551.Probe.Phrase);
        Assert.Equal(0, Assert.Single(in551.Probe.Extensions).SourceOrder);
        Assert.Equal("PHRASE", SingleDiagnostic(in551, GedcomDiagnosticCode.UnmodelledStandardTag).TagPath);

        var in70 = MapProbe("0 PROBE\n1 PHRASE words\n", GedcomSpecVersion.Gedcom70);

        Assert.Equal("words", in70.Probe.Phrase);
        Assert.Empty(in70.Probe.Extensions);
        Assert.Empty(in70.Diagnostics);
    }

    [Fact]
    public void RuleOutsideItsUnderListIsIgnored()
    {
        var mapped = MapProbe("0 PROBE\n1 ONLY top\n1 SUB\n2 ONLY nested\n");

        Assert.Null(mapped.Probe.Only);
        Assert.Single(mapped.Probe.Extensions);
        Assert.Equal("nested", Assert.Single(mapped.Probe.Subs).Only);
        Assert.Equal("ONLY", SingleDiagnostic(mapped, GedcomDiagnosticCode.UnmodelledStandardTag).TagPath);
    }

    [Fact]
    public void SecondSingleBecomesExtensionWithCardinalityExceeded()
    {
        var mapped = MapProbe("0 PROBE\n1 NAME first\n1 _X x\n1 NAME second\n1 SUB\n2 NAME own\n");

        Assert.Equal("first", mapped.Probe.Name);
        Assert.Equal([1, 2], mapped.Probe.Extensions.Select(e => e.SourceOrder ?? -1));
        Assert.Same(mapped.Structure.Children[2], mapped.Probe.Extensions[1].Structure);
        var diagnostic = SingleDiagnostic(mapped, GedcomDiagnosticCode.CardinalityExceeded);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(4, diagnostic.Line);
        Assert.Equal("NAME", diagnostic.TagPath);
        Assert.Equal("NAME appeared more often than allowed here; the extra occurrence was kept as an extension.", diagnostic.Message);

        // Single is tracked per parent: the nested NAME is the first under its own SUB.
        Assert.Equal("own", Assert.Single(mapped.Probe.Subs).Name);
    }

    [Fact]
    public void LeafWithUnexpectedChildIsKeptWhole()
    {
        var kept = MapProbe("0 PROBE\n1 DATE 1900\n2 _QUAL x\n");

        Assert.Null(kept.Probe.Date);
        var extension = Assert.Single(kept.Probe.Extensions);
        Assert.Equal(0, extension.SourceOrder);
        Assert.Same(kept.Structure.Children[0], extension.Structure);
        Assert.Equal(MappingDisposition.Extension, Disposition(kept, extension.Structure));
        var diagnostic = SingleDiagnostic(kept, GedcomDiagnosticCode.UnexpectedSubstructure);
        Assert.Equal(2, diagnostic.Line);
        Assert.Equal("DATE", diagnostic.TagPath);
        Assert.Equal("DATE has substructures the model does not hold at this position; the whole structure was kept as an extension.", diagnostic.Message);

        var withTime = MapProbe("0 PROBE\n1 DATE 1900\n2 TIME 12:00\n");

        Assert.Equal("1900", withTime.Probe.Date);
        Assert.Equal("12:00", withTime.Probe.Time);
        Assert.Empty(withTime.Probe.Extensions);
        Assert.Equal(MappingDisposition.Modelled, Disposition(withTime, withTime.Structure.Children[0].Children[0]));

        foreach (var text in new[] { "0 PROBE\n1 DATE 1900\n2 TIME 1\n2 TIME 2\n", "0 PROBE\n1 DATE 1900\n2 TIME 1\n3 _X y\n" })
        {
            var repeated = MapProbe(text);
            Assert.Null(repeated.Probe.Date);
            Assert.Single(repeated.Probe.Extensions);
            SingleDiagnostic(repeated, GedcomDiagnosticCode.UnexpectedSubstructure);
        }
    }

    [Fact]
    public void PointerShapeMismatchIsKeptAsExtension()
    {
        var mapped = MapProbe("0 PROBE\n1 LINK Smith family\n1 LINK\n1 TEXT @I1@\n1 LINK @I2@\n1 TEXT plain\n");

        Assert.Equal(["@I2@"], mapped.Probe.Links);
        Assert.Equal(["plain"], mapped.Probe.Texts);
        Assert.Equal([0, 1, 2], mapped.Probe.Extensions.Select(e => e.SourceOrder ?? -1));
        var diagnostics = mapped.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.InvalidPayload).ToList();
        Assert.Equal([2, 3, 4], diagnostics.Select(d => d.Line ?? -1));
        Assert.Equal(["LINK", "LINK", "TEXT"], diagnostics.Select(d => d.TagPath));
        Assert.Equal("LINK has a payload of the wrong kind; it was kept as written.", diagnostics[0].Message);
        Assert.Equal(3, mapped.Diagnostics.Count);
        Assert.All(mapped.Diagnostics, d => Assert.DoesNotContain("Smith", d.ToString(), StringComparison.Ordinal));

        var pointer = Assert.Single(mapped.Context.Pointers);
        Assert.Equal("@I2@", pointer.Xref);
        Assert.Equal(RecordKind.Individual, pointer.Expected);
        Assert.Same(mapped.Structure.Children[3], pointer.At);
    }

    [Fact]
    public void EnumValuesOutsideTheTableWarnExceptExtensionsAndRoleDescriptors()
    {
        var in70 = MapProbe("0 PROBE\n1 SEX m\n1 SEX Q\n1 SEX _NB\n1 ROLE (Witness)\n");

        Assert.Equal(new Sex?[] { Sex.Male, null, null }, in70.Probe.Sexes.Select(s => s.Known));
        Assert.Equal(["m", "Q", "_NB"], in70.Probe.Sexes.Select(s => s.Raw));
        var unknown = in70.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnknownEnumValue).ToList();
        Assert.Equal([3, 5], unknown.Select(d => d.Line ?? -1));
        Assert.Equal("SEX has a value outside its enumeration; the value was kept as written.", unknown[0].Message);

        var in551 = MapProbe("0 PROBE\n1 ROLE (Witness)\n1 ROLE CHIL\n", GedcomSpecVersion.Gedcom551);

        Assert.Equal("(Witness)", in551.Probe.Roles[0].Raw);
        Assert.Null(in551.Probe.Roles[0].Known);
        Assert.Equal(AssociationRole.Child, in551.Probe.Roles[1].Known);
        Assert.Empty(in551.Diagnostics);
    }

    [Theory]
    [InlineData("CONFIDENTIAL, _X", false)]
    [InlineData("_X, BOGUS", true)]
    [InlineData("_X", false)]
    [InlineData("LOCKED, BOGUS", true)]
    [InlineData("PRIVACY", false)]
    public void ListEnumExemptsExtensionTokensOneByOne(string payload, bool warns)
    {
        var mapped = MapProbe("0 PROBE\n1 RESN " + payload + "\n");

        Assert.Equal(payload, Assert.Single(mapped.Probe.Restrictions).Raw);
        Assert.Equal(warns ? 1 : 0, mapped.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnknownEnumValue));
    }

    [Fact]
    public void ParenthesisedExemptionIsForRoleDescriptorsOnly()
    {
        var in551 = MapProbe("0 PROBE\n1 SEX (x)\n1 ROLE (Witness)\n", GedcomSpecVersion.Gedcom551);

        Assert.Equal("(x)", Assert.Single(in551.Probe.Sexes).Raw);
        var diagnostic = SingleDiagnostic(in551, GedcomDiagnosticCode.UnknownEnumValue);
        Assert.Equal(2, diagnostic.Line);
        Assert.Equal("SEX", diagnostic.TagPath);
    }

    [Fact]
    public void PointerShapeMismatchDoesNotUseUpTheSingleSlot()
    {
        var mapped = MapProbe("0 PROBE\n1 HUSB Smith family\n1 HUSB @I1@\n");

        Assert.Equal("@I1@", mapped.Probe.Husband);
        Assert.Equal(0, Assert.Single(mapped.Probe.Extensions).SourceOrder);
        SingleDiagnostic(mapped, GedcomDiagnosticCode.InvalidPayload);
        Assert.DoesNotContain(mapped.Diagnostics, d => d.Code == GedcomDiagnosticCode.CardinalityExceeded);
        var pointer = Assert.Single(mapped.Context.Pointers);
        Assert.Equal(RecordKind.Individual, pointer.Expected);
        Assert.Same(mapped.Structure.Children[1], pointer.At);
    }

    [Fact]
    public void LeafFailureUsesUpTheSingleSlot()
    {
        var mapped = MapProbe("0 PROBE\n1 DATE 1900\n2 _QUAL x\n1 DATE 1901\n");

        Assert.Null(mapped.Probe.Date);
        Assert.Equal([0, 1], mapped.Probe.Extensions.Select(e => e.SourceOrder ?? -1));
        Assert.Equal(2, SingleDiagnostic(mapped, GedcomDiagnosticCode.UnexpectedSubstructure).Line);
        Assert.Equal(4, SingleDiagnostic(mapped, GedcomDiagnosticCode.CardinalityExceeded).Line);
    }

    [Fact]
    public void PointerTakesItsKindFromTheRule()
    {
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(10), null);
        var pointer = GedcomStructure.ParseGedcomText("0 FAMC @F1@\n");
        var text = GedcomStructure.ParseGedcomText("0 FAMC Smith\n");

        context.Pointer(pointer, new MapScope(context, 3, "INDI-FAMC", RecordKind.Family));

        var queued = Assert.Single(context.Pointers);
        Assert.Equal("@F1@", queued.Xref);
        Assert.Equal(RecordKind.Family, queued.Expected);
        Assert.Throws<InvalidOperationException>(() => context.Pointer(pointer, new MapScope(context, 3, "INDI-FAMC")));
        Assert.Throws<InvalidOperationException>(() => context.Pointer(text, new MapScope(context, 3, "INDI-FAMC", RecordKind.Family)));
    }

    [Fact]
    public void UnderMustNameAServedTypeId()
    {
        var map = new StructureMap<Probe>("PROBE", "PROBE-SUB");
        map.Add("ONLY", "PROBE-ONLY", GedcomVersions.Both, static (_, _, _) => { }, under: ["PROBE-SUB"]);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            map.Add("ELSE", "PROBE-ELSE", GedcomVersions.Both, static (_, _, _) => { }, under: ["PROBE", "NOT-SERVED"]));
        Assert.Contains("NOT-SERVED", exception.Message, StringComparison.Ordinal);
        Assert.Single(map.Rules);
    }

    [Fact]
    public void ElementSetsSourceOrderAndExtendsTheTagPath()
    {
        var structure = GedcomStructure.ParseGedcomText("0 @I1@ INDI\n1 _A a\n1 SUB\n2 FOO x\n", GedcomSpecVersion.Gedcom70);
        var accounting = new MappingAccounting();
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(10), accounting);
        context.BeginRecord(structure);

        // As a record rule would: the record is the element, at its index among the level-0 records.
        var probe = context.Element(structure, new MapScope(context, 4, "PROBE"), new Probe(), ProbeMap);

        Assert.Equal(4, probe.SourceOrder);
        Assert.Equal(0, Assert.Single(probe.Extensions).SourceOrder);
        Assert.Equal(1, Assert.Single(probe.Subs).SourceOrder);
        var diagnostic = Assert.Single(context.Diagnostics.Items);
        Assert.Equal("INDI.SUB.FOO", diagnostic.TagPath);
        Assert.Equal("@I1@", diagnostic.RecordXref);
        Assert.Equal(4, diagnostic.Line);
        ModelAssert.FullyAccounted(structure, accounting);
    }

    [Fact]
    public void MapRecordSetsTheXref()
    {
        var records = new StructureMap<ProbeRecord>("record-PROBE");
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(10), null);
        var withXref = GedcomStructure.ParseGedcomText("0 @P1@ PROBE\n1 _X y\n");
        var withoutXref = GedcomStructure.ParseGedcomText("0 PROBE\n");

        var first = context.MapRecord(withXref, new MapScope(context, 2, "record-PROBE"), new ProbeRecord(), records, RecordKind.Individual);
        var second = context.MapRecord(withoutXref, new MapScope(context, 3, "record-PROBE"), new ProbeRecord(), records, RecordKind.Individual);

        Assert.Equal("@P1@", first.Xref);
        Assert.Equal(2, first.SourceOrder);
        Assert.Single(first.Extensions);
        Assert.Equal("", second.Xref);
    }

    private sealed class ProbeRecord : GedcomRecord
    {
    }

    [Fact]
    public void EveryStructureIsRecordedOnce()
    {
        var accounting = new MappingAccounting();
        var structure = new GedcomStructure { Tag = "NAME", Value = "secret", SourceLine = 7 };
        accounting.Record(structure, MappingDisposition.Modelled);

        var exception = Assert.Throws<InvalidOperationException>(() => accounting.Record(structure, MappingDisposition.Extension));
        Assert.Contains("NAME", exception.Message, StringComparison.Ordinal);
        Assert.Contains("7", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", exception.Message, StringComparison.Ordinal);
        Assert.True(accounting.TryGet(structure, out var disposition));
        Assert.Equal(MappingDisposition.Modelled, disposition);
        Assert.Equal(1, accounting.Count);

        // A model delegate that records a structure itself and then hands it to Leaf trips the same guard.
        var twice = new StructureMap<Probe>("PROBE").Add("NAME", "PROBE-NAME", GedcomVersions.Both, static (probe, child, scope) =>
        {
            scope.Context.Accounting?.Record(child, MappingDisposition.Modelled);
            scope.Context.Leaf(child, probe, scope, []);
        });
        var root = GedcomStructure.ParseGedcomText("0 PROBE\n1 NAME a\n");
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(10), new MappingAccounting());
        Assert.Throws<InvalidOperationException>(() => twice.MapChildren(new Probe(), root, "PROBE", context, KeepOnProbe));
    }

    [Fact]
    public void UnknownRecordsStayExtensionRecordsInOrder()
    {
        // Every standard record is mapped, so the records kept as extension records are extensions, an unknown standard
        // tag and a line with no tag.
        var result = MappingTestReader.Read("0 _X a\n0 FOO secret\n0 @Y1@ FOO\n1 _Y b\n0 @N1@\n", GedcomSpecVersion.Gedcom70);
        var document = result.Document;

        Assert.Equal(["_X", "FOO", "FOO", ""], document.ExtensionRecords.Select(r => r.Structure.Tag));
        Assert.Equal([1, 2, 3, 4], document.ExtensionRecords.Select(r => r.SourceOrder ?? -1));
        var diagnostics = document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).ToArray();
        Assert.Equal([5, 6], diagnostics.Select(d => d.Line));
        Assert.Equal(["FOO", "FOO"], diagnostics.Select(d => d.TagPath));
        Assert.DoesNotContain(document.Diagnostics, d => d.ToString().Contains("secret", StringComparison.Ordinal));
        Assert.Empty(document.Sources);
    }

    [Fact]
    public void VersionSpecificRecordsAreExtensionsInTheOtherVersion()
    {
        var in70 = MappingTestReader.Read("0 @S1@ SUBN\n0 @N1@ NOTE text\n0 @N2@ SNOTE text\n", GedcomSpecVersion.Gedcom70).Document;

        Assert.Equal(["SUBN", "NOTE"], in70.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).Select(d => d.TagPath));

        var in551 = MappingTestReader.Read("0 @S1@ SUBN\n0 @N1@ NOTE text\n0 @N2@ SNOTE text\n", GedcomSpecVersion.Gedcom551).Document;

        Assert.Equal(["SNOTE"], in551.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).Select(d => d.TagPath));
        Assert.NotNull(in551.Submission);
        Assert.Equal(["SNOTE"], in551.ExtensionRecords.Select(r => r.Structure.Tag));
        Assert.Equal("@N1@", Assert.Single(in551.SharedNotes).Xref);
    }

    [Fact]
    public void TrailerIsModelled()
    {
        var result = MappingTestReader.Read("", GedcomSpecVersion.Gedcom551);

        Assert.Empty(result.Document.ExtensionRecords);
        var trailer = result.ModelAccounting!.Records[^1];
        Assert.Equal("TRLR", trailer.Tag);
        Assert.True(result.ModelAccounting.TryGet(trailer, out var disposition));
        Assert.Equal(MappingDisposition.Modelled, disposition);
        Assert.Empty(result.Document.Diagnostics);
    }

    [Fact]
    public void SecondTrailerHeaderOrSubmissionIsCardinalityExceeded()
    {
        var result = MappingTestReader.Read("0 HEAD\n0 @S1@ SUBN\n0 @S2@ SUBN\n0 TRLR\n", GedcomSpecVersion.Gedcom551);
        var document = result.Document;

        // Lines 1 to 5 are the header; the body is lines 6 to 9 and the test reader's TRLR is line 10.
        Assert.Equal(["HEAD", "SUBN", "TRLR"], document.ExtensionRecords.Select(r => r.Structure.Tag));
        Assert.Equal("@S1@", document.Submission!.Xref);
        Assert.Equal([1, 3, 5], document.ExtensionRecords.Select(r => r.SourceOrder ?? -1));
        var exceeded = document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded).ToList();
        Assert.Equal(["HEAD", "SUBN", "TRLR"], exceeded.Select(d => d.TagPath));
        Assert.Equal("@S2@", exceeded[1].RecordXref);
        Assert.Equal([6, 8, 10], exceeded.Select(d => d.Line ?? -1));
    }

    [Fact]
    public void TrailerWithSubstructuresIsKeptAsAnExtensionRecord()
    {
        var document = MappingTestReader.Read("0 TRLR\n1 _X y\n", GedcomSpecVersion.Gedcom70).Document;

        // The TRLR its delegate rejects uses up the single trailer, so the test reader's own TRLR is kept too.
        Assert.Equal(["TRLR", "TRLR"], document.ExtensionRecords.Select(r => r.Structure.Tag));
        Assert.Equal(4, Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnexpectedSubstructure).Line);
        Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.CardinalityExceeded);
    }

    [Fact]
    public void TrailerWithAPayloadIsKeptAsAnExtensionRecord()
    {
        var document = MappingTestReader.Read("0 TRLR junk\n", GedcomSpecVersion.Gedcom70).Document;

        // A payload is the wrong shape for the rule, which leaves the trailer slot free: the test reader's TRLR is modelled.
        Assert.Equal(["TRLR"], document.ExtensionRecords.Select(r => r.Structure.Tag));
        Assert.Equal(4, Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.InvalidPayload).Line);
        Assert.DoesNotContain(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.CardinalityExceeded);
        Assert.DoesNotContain(document.Diagnostics, d => d.ToString().Contains("junk", StringComparison.Ordinal));
    }

    [Fact]
    public void MapModelOffKeepsEveryRecordRaw()
    {
        var text = "0 HEAD\n1 GEDC\n2 VERS 7.0\n0 FOO x\n0 TRLR\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));

        var result = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = false, RecordLineAccounting = true });

        Assert.Equal(["HEAD", "FOO", "TRLR"], result.Document.ExtensionRecords.Select(r => r.Structure.Tag));
        Assert.Null(result.ModelAccounting);
        Assert.Empty(result.Document.Diagnostics);
    }

    [Fact]
    public void RegistryServesTheDocumentMap()
    {
        Assert.True(MappingRegistry.TryGetMap("", out var map));
        Assert.Same(RecordMaps.DocumentMap, map);
        Assert.Contains(map.Rules, r => r.Tag == "TRLR" && r.TypeId == "TRLR" && r.Single);
        Assert.False(MappingRegistry.TryGetMap("PROBE", out _));
    }

    private static MappingDisposition Disposition(Mapped mapped, GedcomStructure structure)
    {
        Assert.True(mapped.Accounting.TryGet(structure, out var disposition));
        return disposition;
    }
}
