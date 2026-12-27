using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

public class WriteOrderTests
{
    private const string Secret = "PRIVATE-SENTINEL-41c9";

    private static readonly StructureMap<Probe> ProbeMap = new StructureMap<Probe>("PROBE", "PROBE-SUB")
        .AddText("NAME", "PROBE-NAME", GedcomVersions.Both, static probe => probe.Name, static (probe, value) => probe.Name = value)
        .Add("SUB", "PROBE-SUB", GedcomVersions.Both, Ignore, write: WriteSubs)
        .Add("ITEM", "PROBE-SUB", GedcomVersions.Both, Ignore, write: WriteItems)
        .Add("DATE", "PROBE-DATE", GedcomVersions.Both, Ignore, single: true, write: static (probe, scope) => scope.Line(probe.Date).Leaf("TIME", probe.Time))
        .Add("SEX", "SEX", GedcomVersions.Both, Ignore, single: true, write: static (probe, scope) => scope.Enum(probe.Sex))
        .Add("COUNT", "PROBE-COUNT", GedcomVersions.Both, Ignore, single: true, write: static (probe, scope) => scope.Integer(probe.Count))
        .Add("LINK", "PROBE-LINK", GedcomVersions.Both, Ignore, pointer: PointerShape.Required, target: RecordKind.Individual, write: static (probe, scope) => scope.Pointers(probe.LinksOrNull))
        .Add("CROP", "PROBE-CROP", GedcomVersions.V70, Ignore, single: true, write: static (probe, scope) => scope.Text(probe.Crop))
        .Add("NEW", "PROBE-NEW", GedcomVersions.V70, Ignore, single: true, write: static (probe, scope) => scope.Text(probe.NewText), writtenInOtherVersionAs: "OLD")
        .Add("OLD", "PROBE-OLD", GedcomVersions.V551, Ignore, single: true, write: static (probe, scope) => scope.Text(probe.OldText), writtenInOtherVersionAs: "NEW")
        .Add("DEEP", "PROBE-DEEP", GedcomVersions.Both, Ignore, single: true, write: WriteDeep);

    private static void Ignore(Probe probe, GedcomStructure child, MapScope scope)
    {
    }

    // Four lines nested through LineScope: DEEP, A, B and C (the probe's Deep text), then a leaf of C reported as not written.
    private static void WriteDeep(Probe probe, WriteScope scope)
    {
        if (probe.Deep is null)
        {
            return;
        }

        var fourth = scope.Line("d").Leaf("A", "a").Leaf("B", "b").Leaf("C", probe.Deep);
        fourth.NotWritten("E");
    }

    private static void WriteSubs(Probe probe, WriteScope scope) => scope.Elements(probe.SubsOrNull, probe, nameof(probe.Subs), ProbeMap);

    private static void WriteItems(Probe probe, WriteScope scope) => scope.Elements(probe.ItemsOrNull, probe, nameof(probe.Items), ProbeMap, static item => item.Name);

    private sealed class Probe : GedcomElement
    {
        private List<Probe>? _subs;
        private List<Probe>? _items;
        private List<string>? _links;

        public string? Name { get; set; }

        public string? Date { get; set; }

        public string? Time { get; set; }

        public GedcomEnumValue<Sex>? Sex { get; set; }

        public int? Count { get; set; }

        public string? Crop { get; set; }

        public string? NewText { get; set; }

        public string? OldText { get; set; }

        public string? Deep { get; set; }

        public List<Probe> Subs => _subs ??= [];

        public List<Probe>? SubsOrNull => _subs;

        public List<Probe> Items => _items ??= [];

        public List<Probe>? ItemsOrNull => _items;

        public List<string> Links => _links ??= [];

        public List<string>? LinksOrNull => _links;
    }

    private sealed record Written(string Text, IReadOnlyList<GedcomDiagnostic> Diagnostics, IReadOnlyList<KeyValuePair<string, string>> ExtensionUris);

    private static Written Write(Probe probe, GedcomSpecVersion version = GedcomSpecVersion.Gedcom70, int maxLineLength = 255)
    {
        using var context = new WriteContext(version, new GedcomWriteOptions { LineEnding = GedcomLineEnding.Lf, MaxLineLength = maxLineLength });
        context.WriteElement(probe, "PROBE", "PROBE", ProbeMap, 0);
        return new Written(context.GetText(), [.. context.Diagnostics], [.. context.ExtensionUris]);
    }

    private static GedcomExtension Extension(string tag, string? value, int? sourceOrder) =>
        new() { Structure = new GedcomStructure { Tag = tag, Value = value }, SourceOrder = sourceOrder };

    [Fact]
    public void ScalarsAreWrittenBeforeElementsAndExtensions()
    {
        var probe = new Probe { Name = "n", Count = 3 };
        probe.Extensions.Add(Extension("_X", "x", 0));
        probe.Subs.Add(new Probe { SourceOrder = 1 });

        var written = Write(probe);

        Assert.Equal("0 PROBE\n1 NAME n\n1 COUNT 3\n1 _X x\n1 SUB\n", written.Text);
        Assert.Empty(written.Diagnostics);
    }

    [Fact]
    public void ElementsAndExtensionsMergeBySourceOrder()
    {
        var probe = new Probe();
        probe.Subs.Add(new Probe { Name = "a", SourceOrder = 1 });
        probe.Subs.Add(new Probe { Name = "b", SourceOrder = 3 });
        probe.Extensions.Add(Extension("_APID", "1,2::3", 2));

        var written = Write(probe);

        Assert.Equal("0 PROBE\n1 SUB\n2 NAME a\n1 _APID 1,2::3\n1 SUB\n2 NAME b\n", written.Text);
    }

    [Fact]
    public void ItemsWithoutSourceOrderFollowInRuleOrderUnlessTheirListGoesOn()
    {
        var probe = new Probe();
        probe.Extensions.Add(Extension("_LATE", null, null));
        probe.Items.Add(new Probe { Name = "item" });
        probe.Subs.Add(new Probe { Name = "before" });
        probe.Subs.Add(new Probe { Name = "read", SourceOrder = 5 });
        probe.Subs.Add(new Probe { Name = "after" });
        probe.Extensions.Add(Extension("_EARLY", null, 4));

        var written = Write(probe);

        Assert.Equal(
            "0 PROBE\n1 _EARLY\n1 SUB\n2 NAME before\n1 SUB\n2 NAME read\n1 SUB\n2 NAME after\n1 ITEM item\n2 NAME item\n1 _LATE\n",
            written.Text);
    }

    [Fact]
    public void EqualSourceOrdersKeepQueueOrder()
    {
        var probe = new Probe();
        probe.Extensions.Add(Extension("_X", null, 1));
        probe.Subs.Add(new Probe { Name = "a", SourceOrder = 1 });
        probe.Subs.Add(new Probe { Name = "b", SourceOrder = 1 });

        var written = Write(probe);

        Assert.Equal("0 PROBE\n1 SUB\n2 NAME a\n1 SUB\n2 NAME b\n1 _X\n", written.Text);
    }

    [Fact]
    public void ScalarHelpersWriteTheirValuesVerbatim()
    {
        var probe = new Probe
        {
            Name = "",
            Date = "ABT 1900",
            Time = "12:00",
            Sex = GedcomEnumValue.Parse<Sex>("m"),
            Count = -12,
        };
        probe.Links.Add("@I1@");
        probe.Links.Add("@VOID@");

        var written = Write(probe);

        Assert.Equal(
            "0 PROBE\n1 NAME\n1 DATE ABT 1900\n2 TIME 12:00\n1 SEX m\n1 COUNT -12\n1 LINK @I1@\n1 LINK @VOID@\n",
            written.Text);
    }

    [Fact]
    public void LeafIsNotWrittenWithoutItsLine()
    {
        var written = Write(new Probe { Time = "12:00" });

        Assert.Equal("0 PROBE\n", written.Text);
    }

    [Fact]
    public void RuleWithoutWriterWritesNothing()
    {
        var written = Write(new Probe());

        Assert.Equal("0 PROBE\n", written.Text);
    }

    [Fact]
    public void OtherVersionRuleWithContentRaisesNotWrittenInVersion()
    {
        var written = Write(new Probe { Crop = Secret }, GedcomSpecVersion.Gedcom551);

        Assert.Equal("0 PROBE\n", written.Text);
        var diagnostic = Assert.Single(written.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.NotWrittenInVersion, diagnostic.Code);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("PROBE.CROP", diagnostic.TagPath);
        Assert.Null(diagnostic.Line);
        Assert.DoesNotContain(Secret, diagnostic.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void OtherVersionRuleWithoutContentRaisesNothing()
    {
        var written = Write(new Probe(), GedcomSpecVersion.Gedcom551);

        Assert.Empty(written.Diagnostics);
    }

    [Fact]
    public void WrittenInOtherVersionAsSuppressesTheProbe()
    {
        var to551 = Write(new Probe { NewText = "n" }, GedcomSpecVersion.Gedcom551);
        var to70 = Write(new Probe { OldText = "o" }, GedcomSpecVersion.Gedcom70);

        Assert.Equal("0 PROBE\n", to551.Text);
        Assert.Empty(to551.Diagnostics);
        Assert.Equal("0 PROBE\n", to70.Text);
        Assert.Empty(to70.Diagnostics);
    }

    [Fact]
    public void ScopePointerOnTextRaisesPointerFlagOnTextAndWritesText()
    {
        var probe = new Probe();
        probe.Links.Add(Secret);

        var written = Write(probe);

        Assert.Equal("0 PROBE\n1 LINK " + Secret + "\n", written.Text);
        var diagnostic = Assert.Single(written.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.PointerFlagOnText, diagnostic.Code);
        Assert.Equal("PROBE.LINK", diagnostic.TagPath);
        Assert.DoesNotContain(Secret, diagnostic.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void UnfoldableLineRaisesLineLengthExceeded()
    {
        var probe = new Probe { Name = "a" + new string(' ', 60) + "b" };

        var written = Write(probe, GedcomSpecVersion.Gedcom551, maxLineLength: 32);

        Assert.Equal("0 PROBE\n1 NAME " + probe.Name + "\n", written.Text);
        var diagnostic = Assert.Single(written.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.LineLengthExceeded, diagnostic.Code);
        Assert.Equal(GedcomDiagnosticSeverity.Info, diagnostic.Severity);
        Assert.Equal("PROBE.NAME", diagnostic.TagPath);
    }

    [Fact]
    public void ExtensionUrisAreCollectedFirstSeenAndFirstUriWins()
    {
        var probe = new Probe();
        var outer = new GedcomStructure { Tag = "_A", ExtensionUri = "https://example.org/a" };
        outer.Children.Add(new GedcomStructure { Tag = "_B", ExtensionUri = "https://example.org/b" });
        probe.Extensions.Add(new GedcomExtension { Structure = outer, SourceOrder = 0 });
        probe.Extensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_A", ExtensionUri = "https://example.org/other" }, SourceOrder = 1 });
        probe.Extensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_C" }, SourceOrder = 2 });

        var written = Write(probe);

        Assert.Equal(
            [new KeyValuePair<string, string>("_A", "https://example.org/a"), new KeyValuePair<string, string>("_B", "https://example.org/b")],
            written.ExtensionUris);
    }

    [Fact]
    public void AddTextRejectsAModelThatIsNotAnElement()
    {
        var document = new StructureMap<GedcomDocument>("PROBE-DOC");
        var parts = new StructureMap<DateParts>("PROBE-PARTS");

        Assert.Throws<InvalidOperationException>(() =>
            document.AddText("NAME", "PROBE-NAME", GedcomVersions.Both, static _ => null, static (_, _) => { }));
        Assert.Throws<InvalidOperationException>(() =>
            parts.AddText("NAME", "PROBE-NAME", GedcomVersions.Both, static _ => null, static (_, _) => { }));
    }

    [Fact]
    public void ANestedLeafNamesEveryLineAboveIt()
    {
        var probe = new Probe { Deep = "a" + new string(' ', 60) + "b" };

        var written = Write(probe, GedcomSpecVersion.Gedcom551, maxLineLength: 32);

        Assert.Equal("0 PROBE\n1 DEEP d\n2 A a\n3 B b\n4 C " + probe.Deep + "\n", written.Text);
        Assert.Equal(
            ["LineLengthExceeded PROBE.DEEP.A.B.C", "NotWrittenInVersion PROBE.DEEP.A.B.C.E"],
            written.Diagnostics.Select(d => d.Code + " " + d.TagPath).ToArray());
    }

    [Fact]
    public void NestedElementPathsNameTheirTags()
    {
        var inner = new Probe { Crop = Secret };
        var probe = new Probe();
        probe.Subs.Add(inner);

        var written = Write(probe, GedcomSpecVersion.Gedcom551);

        Assert.Equal("PROBE.SUB.CROP", Assert.Single(written.Diagnostics).TagPath);
    }
}
