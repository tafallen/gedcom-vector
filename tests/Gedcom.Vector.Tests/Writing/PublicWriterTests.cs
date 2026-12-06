using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Writing.WriterTestHelper;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>The writer options and the version converter as public API (Plan 6 Task 1), and the writer items closed with them.</summary>
public class PublicWriterTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";

    public static TheoryData<GedcomSpecVersion> Versions => new() { GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70 };

    private static string Head(GedcomSpecVersion version) => version == GedcomSpecVersion.Gedcom70 ? Head70 : Head551;

    [Theory]
    [InlineData(typeof(GedcomWriteOptions))]
    [InlineData(typeof(GedcomOutputEncoding))]
    [InlineData(typeof(GedcomLineEnding))]
    [InlineData(typeof(GedcomWriteResult))]
    [InlineData(typeof(GedcomVersionConverter))]
    [InlineData(typeof(ConversionResult))]
    [InlineData(typeof(ConversionReport))]
    [InlineData(typeof(ConversionEntry))]
    [InlineData(typeof(ConversionAction))]
    [InlineData(typeof(DowngradeStrategy))]
    public void PublicApiExposesTheWriterAndConverter(Type type)
    {
        Assert.True(type.IsPublic, type.Name);
    }

    [Fact]
    public void PublicApiKeepsTheWriterAndReaderEntryPointsInternal()
    {
        Assert.False(typeof(GedcomDocumentWriter).IsPublic);
        Assert.False(typeof(global::Gedcom.Vector.Parsing.GedcomDocumentReader).IsPublic);
        Assert.NotNull(typeof(GedcomVersionConverter).GetMethod(nameof(GedcomVersionConverter.Convert)));
        Assert.True(typeof(GedcomVersionConverter).GetMethod(nameof(GedcomVersionConverter.Convert))!.IsPublic);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(1)]
    [InlineData(31)]
    [InlineData(-1)]
    public void OptionsValidationNamesTheOptionsParameter(int maxLineLength)
    {
        var document = Read(Head551 + "0 TRLR\n");
        var options = new GedcomWriteOptions { MaxLineLength = maxLineLength };

        var toString = Assert.Throws<ArgumentOutOfRangeException>(() => GedcomDocumentWriter.WriteToString(document, options, out _));
        var toStream = Assert.Throws<ArgumentOutOfRangeException>(() => GedcomDocumentWriter.Write(document, new MemoryStream(), options));

        Assert.Equal("options", toString.ParamName);
        Assert.Equal("options", toStream.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void OptionsValidationAcceptsNoFoldingAndTheShortestFold(int maxLineLength)
    {
        var document = Read(Head551 + "0 TRLR\n");

        var text = GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { MaxLineLength = maxLineLength, LineEnding = GedcomLineEnding.Lf }, out _);

        Assert.Equal(Head551 + "0 TRLR\n", text);
    }

    [Fact]
    public void ASevenWriteIgnoresAShortFoldLength()
    {
        var document = Read(Head70 + "0 TRLR\n");

        var text = GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { MaxLineLength = 20, LineEnding = GedcomLineEnding.Lf }, out _);

        Assert.Equal(Head70 + "0 TRLR\n", text);
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void AnEventOfTheWrongOwnerKindIsReportedNotWritable(GedcomSpecVersion version)
    {
        // Every defined IndividualEventKind has an individual rule in both versions (EventMaps.AddEventsAndAttributes),
        // and the model cannot place a family event kind on an IndividualEvent, so the only kind without an individual
        // rule is a value outside the enumeration.
        var document = Read(Head(version) + "0 @I1@ INDI\n0 TRLR\n");
        document.Individuals[0].Events.Add(new IndividualEvent { Kind = (IndividualEventKind)999, Value = "Y" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.EndsWith("0 @I1@ INDI\n0 TRLR\n", text, StringComparison.Ordinal);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.ContentNotWritable, diagnostic.Code);
        Assert.Equal("@I1@", diagnostic.RecordXref);
        Assert.Equal("INDI", diagnostic.TagPath);
        Assert.Contains("IndividualEvent.Kind", diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void EveryKindOfTheWrongOwnerIsReportedNotWritable(GedcomSpecVersion version)
    {
        var document = Read(Head(version) + "0 @I1@ INDI\n0 @F1@ FAM\n0 TRLR\n");
        document.Individuals[0].Attributes.Add(new IndividualAttributeStructure { Kind = (IndividualAttributeKind)999, Value = "v" });
        document.Families[0].Events.Add(new FamilyEvent { Kind = (FamilyEventKind)999 });
        document.Families[0].Attributes.Add(new FamilyAttributeStructure { Kind = (FamilyAttributeKind)999, Value = "v" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.EndsWith("0 @I1@ INDI\n0 @F1@ FAM\n0 TRLR\n", text, StringComparison.Ordinal);
        Assert.Equal(
            ["INDI IndividualAttributeStructure.Kind", "FAM FamilyEvent.Kind", "FAM FamilyAttributeStructure.Kind"],
            result.Diagnostics.Select(d => d.TagPath + " " + Member(d)).ToArray());
        Assert.All(result.Diagnostics, d => Assert.Equal(GedcomDiagnosticCode.ContentNotWritable, d.Code));
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void EveryDefinedEventKindIsWrittenWithoutAReport(GedcomSpecVersion version)
    {
        var document = Read(Head(version) + "0 @I1@ INDI\n0 @F1@ FAM\n0 TRLR\n");
        foreach (var kind in Enum.GetValues<IndividualEventKind>())
        {
            document.Individuals[0].Events.Add(new IndividualEvent { Kind = kind, Value = kind == IndividualEventKind.Event ? "e" : "Y" });
        }

        foreach (var kind in Enum.GetValues<IndividualAttributeKind>())
        {
            document.Individuals[0].Attributes.Add(new IndividualAttributeStructure { Kind = kind, Value = kind == IndividualAttributeKind.ChildCount || kind == IndividualAttributeKind.MarriageCount ? "1" : "v" });
        }

        foreach (var kind in Enum.GetValues<FamilyEventKind>())
        {
            document.Families[0].Events.Add(new FamilyEvent { Kind = kind, Value = kind == FamilyEventKind.Event ? "e" : "Y" });
        }

        var familyKinds = Enum.GetValues<FamilyAttributeKind>()
            .Where(kind => version == GedcomSpecVersion.Gedcom70 || kind != FamilyAttributeKind.Fact)
            .ToArray();
        foreach (var kind in familyKinds)
        {
            document.Families[0].Attributes.Add(new FamilyAttributeStructure { Kind = kind, Value = kind == FamilyAttributeKind.ChildCount ? "1" : "v" });
        }

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain(result.Diagnostics, d => d.Code == GedcomDiagnosticCode.ContentNotWritable);
        var lines = text.Split('\n');
        Assert.Equal(
            Enum.GetValues<IndividualEventKind>().Length + Enum.GetValues<IndividualAttributeKind>().Length,
            lines.SkipWhile(l => l != "0 @I1@ INDI").Skip(1).TakeWhile(l => !l.StartsWith("0 ", StringComparison.Ordinal)).Count());
        Assert.Equal(
            Enum.GetValues<FamilyEventKind>().Length + familyKinds.Length,
            lines.SkipWhile(l => l != "0 @F1@ FAM").Skip(1).TakeWhile(l => !l.StartsWith("0 ", StringComparison.Ordinal)).Count());
    }

    [Fact]
    public void LineLengthInsideAnExtensionNamesTheDeepestPath()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n0 TRLR\n");
        var root = new GedcomStructure { Tag = "_A" };
        var second = new GedcomStructure { Tag = "_B" };
        var third = new GedcomStructure { Tag = "_C", Value = "a" + new string(' ', 60) + "b" };
        second.Children.Add(third);
        root.Children.Add(second);
        document.Individuals[0].Extensions.Add(new GedcomExtension { Structure = root });

        GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { LineEnding = GedcomLineEnding.Lf, MaxLineLength = 32 }, out var result);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.LineLengthExceeded, diagnostic.Code);
        Assert.Equal("@I1@", diagnostic.RecordXref);
        Assert.Equal("INDI._A._B._C", diagnostic.TagPath);
    }

    [Fact]
    public void LineLengthOfAnExtensionRootNamesTheRoot()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n0 TRLR\n");
        document.Individuals[0].Extensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_A", Value = "a" + new string(' ', 60) + "b" } });

        GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { LineEnding = GedcomLineEnding.Lf, MaxLineLength = 32 }, out var result);

        Assert.Equal("INDI._A", Assert.Single(result.Diagnostics).TagPath);
    }

    [Fact]
    public void ValidationRunsBeforeConversion()
    {
        // The record's xref cannot be written, so the conversion's own-version write would throw InvalidOperationException.
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom551 };
        document.Individuals.Add(new Individual { Xref = "I1" });
        var options = new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70, Encoding = GedcomOutputEncoding.Utf16 };

        var toString = Assert.Throws<ArgumentException>(() => GedcomDocumentWriter.WriteToString(document, options, out _));
        var toStream = Assert.Throws<ArgumentException>(() => GedcomDocumentWriter.Write(document, new MemoryStream(), options));

        Assert.Equal("options", toString.ParamName);
        Assert.Equal("options", toStream.ParamName);
    }

    [Fact]
    public void AnUnknownEncodingIsRejectedBeforeConversion()
    {
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom551 };
        document.Individuals.Add(new Individual { Xref = "I1" });
        var options = new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70, Encoding = (GedcomOutputEncoding)7 };

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => GedcomDocumentWriter.WriteToString(document, options, out _));

        Assert.Equal("options", exception.ParamName);
    }

    // The member name the ContentNotWritable message carries: the text between "member " and " holds".
    private static string Member(GedcomDiagnostic diagnostic)
    {
        const string Before = "The model member ";
        var start = diagnostic.Message.IndexOf(Before, StringComparison.Ordinal) + Before.Length;
        var end = diagnostic.Message.IndexOf(" holds", start, StringComparison.Ordinal);
        return diagnostic.Message[start..end];
    }
}
