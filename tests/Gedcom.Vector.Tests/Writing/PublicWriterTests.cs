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
    public void EveryReportedLineInsideExtensionsNamesItsOwnPath()
    {
        var tooLong = "a" + new string(' ', 60) + "b";
        GedcomStructure Extension()
        {
            var root = GedcomStructure.ParseGedcomText("1 _A\n2 _B\n3 _C\n2 _D ok\n3 _E\n2 _B\n", GedcomSpecVersion.Gedcom551);
            root.Children[0].Children[0].Value = tooLong + "\n" + tooLong;
            root.Children[1].Children[0].Value = "text";
            root.Children[1].Children[0].ValueIsPointer = true;
            root.Children[2].Value = tooLong;
            return root;
        }

        var document = Read(Head551 + "0 @I1@ INDI\n0 @I2@ INDI\n0 TRLR\n");
        document.Individuals[0].Extensions.Add(new GedcomExtension { Structure = Extension() });
        document.Individuals[0].Extensions.Add(new GedcomExtension { Structure = Extension() });
        document.Individuals[1].Extensions.Add(new GedcomExtension { Structure = Extension() });

        GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { LineEnding = GedcomLineEnding.Lf, MaxLineLength = 32 }, out var result);

        string[] each = ["4004 INDI._A._B._C", "4004 INDI._A._B._C", "4003 INDI._A._D._E", "4004 INDI._A._B"];
        Assert.Equal(
            [.. each.Select(e => "@I1@ " + e), .. each.Select(e => "@I1@ " + e), .. each.Select(e => "@I2@ " + e)],
            result.Diagnostics.Select(d => d.RecordXref + " " + (int)d.Code + " " + d.TagPath));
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

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, LdsOrdinanceKind.Slgs)]
    [InlineData(GedcomSpecVersion.Gedcom551, (LdsOrdinanceKind)999)]
    [InlineData(GedcomSpecVersion.Gedcom70, LdsOrdinanceKind.Slgs)]
    [InlineData(GedcomSpecVersion.Gedcom70, (LdsOrdinanceKind)999)]
    public void AnIndividualOrdinanceOfTheWrongKindIsReportedNotWritable(GedcomSpecVersion version, LdsOrdinanceKind kind)
    {
        var document = Read(Head(version) + "0 @I1@ INDI\n0 TRLR\n");
        document.Individuals[0].LdsOrdinances.Add(new LdsOrdinance { Kind = kind, Temple = "T" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);
        var converted = GedcomVersionConverter.Convert(document, version == GedcomSpecVersion.Gedcom70 ? GedcomSpecVersion.Gedcom551 : GedcomSpecVersion.Gedcom70);

        Assert.EndsWith("0 @I1@ INDI\n0 TRLR\n", text, StringComparison.Ordinal);
        AssertOrdinanceKindReported(result.Diagnostics, "@I1@", "INDI");
        AssertOrdinanceKindReported(converted.Report.Diagnostics, "@I1@", "INDI");
    }

    [Fact]
    public void AnInitiatoryInFiveFiveOneIsReportedOnceAsNotWrittenInVersion()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n0 TRLR\n");
        document.Individuals[0].LdsOrdinances.Add(new LdsOrdinance { Kind = LdsOrdinanceKind.Inil });

        GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Equal(GedcomDiagnosticCode.NotWrittenInVersion, Assert.Single(result.Diagnostics).Code);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, LdsOrdinanceKind.Endl, true)]
    [InlineData(GedcomSpecVersion.Gedcom70, LdsOrdinanceKind.Endl, true)]
    [InlineData(GedcomSpecVersion.Gedcom70, (LdsOrdinanceKind)999, true)]
    [InlineData(GedcomSpecVersion.Gedcom551, default(LdsOrdinanceKind), false)]
    [InlineData(GedcomSpecVersion.Gedcom70, default(LdsOrdinanceKind), false)]
    [InlineData(GedcomSpecVersion.Gedcom70, LdsOrdinanceKind.Slgs, false)]
    public void ASpouseSealingIsWrittenAsSlgsAndAnotherKindIsReported(GedcomSpecVersion version, LdsOrdinanceKind kind, bool reported)
    {
        var document = Read(Head(version) + "0 @F1@ FAM\n0 TRLR\n");
        document.Families[0].LdsSpouseSealings.Add(new LdsOrdinance { Kind = kind, Temple = "T" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.EndsWith("0 @F1@ FAM\n1 SLGS\n2 TEMP T\n0 TRLR\n", text, StringComparison.Ordinal);
        if (reported)
        {
            AssertOrdinanceKindReported(result.Diagnostics, "@F1@", "FAM");
        }
        else
        {
            Assert.Empty(result.Diagnostics);
        }
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void OrdinancesReadFromAFileRaiseNothingWhenWritten(GedcomSpecVersion version)
    {
        var initiatory = version == GedcomSpecVersion.Gedcom70 ? "1 INIL\n2 TEMP T\n" : "";

        // AssertRoundTrip also asserts that the write raises no diagnostic.
        AssertRoundTrip(
            Head(version) + "0 @I1@ INDI\n1 BAPL\n2 TEMP T\n1 CONL\n2 TEMP T\n1 ENDL\n2 TEMP T\n" + initiatory
            + "1 SLGC\n2 TEMP T\n2 FAMC @F1@\n0 @F1@ FAM\n1 SLGS\n2 TEMP T\n0 TRLR\n");
    }

    public static TheoryData<GedcomWriteOptions> UndefinedOptions => new()
    {
        new GedcomWriteOptions { TargetVersion = (GedcomSpecVersion)9 },
        new GedcomWriteOptions { DowngradeStrategy = (DowngradeStrategy)9 },
        new GedcomWriteOptions { LineEnding = (GedcomLineEnding)9 },
    };

    [Theory]
    [MemberData(nameof(UndefinedOptions))]
    public void AnUndefinedOptionIsRejectedBeforeAnyWork(GedcomWriteOptions options)
    {
        // The xref cannot be written, so any work on the document would throw InvalidOperationException.
        var document = new GedcomDocument();
        document.Individuals.Add(new Individual { Xref = "I1" });
        using var stream = new MemoryStream();

        var toString = Assert.Throws<ArgumentOutOfRangeException>(() => GedcomDocumentWriter.WriteToString(document, options, out _));
        var toStream = Assert.Throws<ArgumentOutOfRangeException>(() => GedcomDocumentWriter.Write(document, stream, options));

        Assert.Equal("options", toString.ParamName);
        Assert.Equal("options", toStream.ParamName);
        Assert.Equal(0, stream.Length);
    }

    [Theory]
    [InlineData((GedcomSpecVersion)9, DowngradeStrategy.ReportAndDrop, "target")]
    [InlineData(GedcomSpecVersion.Gedcom70, (DowngradeStrategy)9, "strategy")]
    public void ConvertRejectsAnUndefinedArgumentBeforeAnyWork(GedcomSpecVersion target, DowngradeStrategy strategy, string parameter)
    {
        var document = new GedcomDocument();
        document.Individuals.Add(new Individual { Xref = "I1" });

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => GedcomVersionConverter.Convert(document, target, strategy));

        Assert.Equal(parameter, exception.ParamName);
    }

    private static void AssertOrdinanceKindReported(IReadOnlyList<GedcomDiagnostic> diagnostics, string xref, string path)
    {
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GedcomDiagnosticCode.ContentNotWritable, diagnostic.Code);
        Assert.Equal(xref, diagnostic.RecordXref);
        Assert.Equal(path, diagnostic.TagPath);
        Assert.Equal("LdsOrdinance.Kind", Member(diagnostic));

        // The sealing itself was written.
        Assert.EndsWith("that value was not written.", diagnostic.Message, StringComparison.Ordinal);
    }

    // 5.5.1 counts the line terminator in its 255 characters.
    [Theory]
    [InlineData(GedcomLineEnding.CrLf, 255)]
    [InlineData(GedcomLineEnding.Lf, 254)]
    public void ADefault551LineHasAtMost255CharactersWithItsTerminator(GedcomLineEnding ending, int longest)
    {
        var document = Read(Head(GedcomSpecVersion.Gedcom551) + "0 @N1@ NOTE " + new string('x', 1000) + "\n0 TRLR\n");

        var text = GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { LineEnding = ending }, out _);

        Assert.Equal(longest, text.Split('\n').Max(line => line.Length + 1));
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
