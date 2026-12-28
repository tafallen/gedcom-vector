using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Gedcom.Vector.Tests.Corpus;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// Spec 7, test 3: a document converted to the other GEDCOM version and back keeps its model. Every difference the
/// <see cref="GedcomDocumentComparer"/> then finds must belong to a record that has an entry in one of the two
/// conversion reports. An entry without a record xref belongs to the header or to a record without one, which its tag
/// path names: such an entry explains the one record of that tag without an xref that differs, and none when several do.
/// A record a conversion created is explained by its <see cref="GedcomDiagnosticCode.RecordCreated"/> entry, and so is the model member that
/// holds the only reference to it (the header's pointer to the submitter of Ruling 9, a note lifted into a record). An
/// entry at <c>HEAD.SCHMA</c> explains the extension URIs that the schema declared, and one for an added <c>HEAD.SUBM</c> the
/// header's pointer to the first submitter. Before the comparison, the records
/// the upgrade lifted out of inline structures are put back inline (<see cref="InlineCreatedRecords"/>), since the
/// downgrade does not re-inline them, with the several texts that a lift joins into one apart again
/// (<see cref="SplitJoinedTexts"/>), and the header lines that only name the version, form and character set of the file
/// are taken as unchanged (<see cref="NormaliseHeader"/>).
/// </summary>
public class CrossVersionRoundTripTests
{
    private const string HeaderKey = "HEAD";
    private const string FixturePrefix = "fixture-";
    private const string SchemaPath = "HEAD.SCHMA";
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";

    // The labels GedcomDocumentComparer gives a record in a list: its tag, then its xref.
    private static readonly string[] RecordTags = ["INDI", "FAM", "SOUR", "REPO", "SNOTE", "OBJE", "SUBM", "SUBN"];

    private const string HeaderSubmitterPath = "HEAD.SUBM";
    private const string LineageLinked = "LINEAGE-LINKED";
    private const string Utf8 = "UTF-8";

    // The standard 5.5.1 character sets, which a conversion to 7.0 removes with no entry (Task 3 ruling).
    private static readonly string[] StandardCharacterSets = ["ANSEL", "ASCII", "UNICODE", "UTF-8"];

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertyCache = new();

    /// <summary>The two conversions of a round trip: to the other version (<c>There</c>) and back (<c>Back</c>).</summary>
    internal sealed record RoundTripConversions(ConversionResult There, ConversionResult Back);

    public static TheoryData<string> FiveFiveOneInputs() => Inputs(GedcomSpecVersion.Gedcom551);

    public static TheoryData<string> SevenInputs() => Inputs(GedcomSpecVersion.Gedcom70);

    public static TheoryData<string> AllInputs()
    {
        var data = new TheoryData<string>();
        foreach (var version in new[] { GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70 })
        {
            foreach (var input in Inputs(version))
            {
                data.Add(input);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(FiveFiveOneInputs))]
    public void FiveFiveOneToSevenAndBackKeepsTheModel(string input)
    {
        var original = Load(input);
        Assert.Equal(GedcomSpecVersion.Gedcom551, original.SourceVersion);

        AssertExplained(input, UnexplainedDifferences(original, ConvertThereAndBack(original)));
    }

    [Theory]
    [MemberData(nameof(SevenInputs))]
    public void SevenToFiveFiveOneAndBackKeepsTheModel(string input)
    {
        var original = Load(input);
        Assert.Equal(GedcomSpecVersion.Gedcom70, original.SourceVersion);

        AssertExplained(input, UnexplainedDifferences(original, ConvertThereAndBack(original)));
    }

    [Theory]
    [MemberData(nameof(AllInputs))]
    public void ConvertedOutputReadsBackWithoutErrors(string input)
    {
        var errors = ReadBackErrors(ConvertThereAndBack(Load(input)));

        Assert.True(errors.Count == 0, input + ":" + Environment.NewLine + string.Join(Environment.NewLine, errors));
    }

    [Theory]
    [MemberData(nameof(PublicCorpus.PresentFiles), MemberType = typeof(PublicCorpus))]
    public void PublicCorpusConvertsBothWays(string path) =>
        ExpectedFailures.Run(path, ExpectedFailures.CrossVersion, () => BothWays(PublicCorpus.ReadDocument(path)));

    [SkippableFact]
    public void PrivateCorpusConvertsBothWays()
    {
        var files = PrivateCorpus.Files();
        var failures = new List<string>();
        for (var i = 0; i < files.Count; i++)
        {
            var path = files[i];
            var index = i;
            if (RoundTripTests.FileFailure(i, () => BothWays(RoundTripTests.ReadBytes(PrivateCorpus.ReadBytes(path, index)))) is { } failure)
            {
                failures.Add(failure);
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void AnInlineCitationIsPutBackInline()
    {
        const string Input = Head551 + "0 @S1@ SOUR\n1 TITL Kept\n0 @I1@ INDI\n1 BIRT\n2 SOUR Parish register\n3 TEXT Baptised\n3 PAGE 4\n0 TRLR\n";
        var original = ConversionTestHelper.Read(Input);
        var conversions = ConvertThereAndBack(original);
        Assert.Equal(2, conversions.Back.Document.Sources.Count);

        var members = InlineCreatedRecords(conversions.Back.Document, conversions.There.Report);

        Assert.Equal("INDI @I1@ .Events[0].Detail.Citations[0]", Assert.Single(members, h => h.Key == "@S2@").Value);
        Assert.Equal("@S1@", Assert.Single(conversions.Back.Document.Sources).Xref);
        Assert.Empty(GedcomDocumentComparer.Compare(original, conversions.Back.Document));
    }

    [Fact]
    public void AnEmbeddedObjectIsPutBackInline()
    {
        const string Input = Head551 + "0 @I1@ INDI\n1 OBJE\n2 FILE a.jpg\n3 FORM jpg\n2 FILE b.jpg\n3 FORM jpg\n2 TITL Portraits\n0 TRLR\n";
        var original = ConversionTestHelper.Read(Input);
        var conversions = ConvertThereAndBack(original);
        Assert.Single(conversions.Back.Document.Multimedia);

        var members = InlineCreatedRecords(conversions.Back.Document, conversions.There.Report);

        Assert.Equal("INDI @I1@ .Media[0]", Assert.Single(members).Value);
        Assert.Empty(conversions.Back.Document.Multimedia);
        Assert.Empty(GedcomDocumentComparer.Compare(original, conversions.Back.Document));
    }

    [Fact]
    public void ARecordReferencedTwiceIsLeftAsARecord()
    {
        var original = ConversionTestHelper.Read(Head551 + "0 @I1@ INDI\n1 SOUR Parish register\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        var back = conversions.Back.Document;
        back.Individuals[0].Citations.Add(new SourceCitation { SourceXref = back.Sources[0].Xref });

        Assert.Empty(InlineCreatedRecords(back, conversions.There.Report));
        Assert.Single(back.Sources);
    }

    [Fact]
    public void AnUnexplainedDifferenceNamesItsRecordAndPathOnly()
    {
        var original = ConversionTestHelper.Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 NAME Secretvalue /Lee/\n0 @I2@ INDI\n1 SEX M\n1 DEAT\n2 AGE 3w\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        conversions.Back.Document.Individuals[0].Names[0].Value = "Changedvalue /Lee/";
        conversions.Back.Document.Individuals[1].Sex = null;

        var unexplained = UnexplainedDifferences(original, conversions);

        // @I2@ has an entry (the age in weeks), @I1@ has none; the created submitter and its pointer are explained.
        Assert.Equal(["INDI @I1@ .Names[0].Value"], unexplained);
        Assert.DoesNotContain(unexplained, d => d.Contains("Secretvalue", StringComparison.Ordinal) || d.Contains("Changedvalue", StringComparison.Ordinal));
    }

    [Fact]
    public void ARenameExplainsOnlyThePointerThatHoldsTheNewXref()
    {
        var original = ConversionTestHelper.Read(Head551 + "0 @s-1@ SOUR\n1 TITL T\n0 @I1@ INDI\n1 SOUR @s-1@\n2 PAGE 4\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        var citation = conversions.Back.Document.Individuals[0].Citations[0];
        Assert.Equal("@S_1@", citation.SourceXref);
        Assert.Empty(UnexplainedDifferences(original, conversions));

        citation.SourceXref = "@S9@";
        citation.Page = "999";

        Assert.Equal(["INDI @I1@ .Citations[0].Page", "INDI @I1@ .Citations[0].SourceXref"], UnexplainedDifferences(original, conversions).Order(StringComparer.Ordinal));
    }

    // An entry of the way back names the record by its new xref, a difference by its old one. Only 7.0 has the NO.
    [Fact]
    public void AnEntryUnderTheNewXrefExplainsTheRenamedRecord()
    {
        var original = ConversionTestHelper.Read(Head551 + "0 @I-1@ INDI\n1 NAME A\n1 NO MARR\n0 @I-2@ INDI\n1 NAME C\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.DoesNotContain(conversions.There.Report.Entries, e => e.RecordXref == "@I-1@" && e.Code != GedcomDiagnosticCode.XrefRenamed);
        Assert.Contains(conversions.Back.Report.Entries, e => e is { RecordXref: "@I_1@", TagPath: "INDI.NO" });
        Assert.NotEmpty(GedcomDocumentComparer.Compare(original, conversions.Back.Document));
        Assert.Empty(UnexplainedDifferences(original, conversions));

        conversions.Back.Document.Individuals[1].Names[0].Value = "D";

        Assert.Equal(["INDI @I-2@ .Names[0].Value"], UnexplainedDifferences(original, conversions));
    }

    // A diagnostic never shows an xref with a space, so the entry of the dropped record has none.
    [Fact]
    public void ADroppedSubmissionWithASpacedXrefIsExplained()
    {
        var original = ConversionTestHelper.Read("0 HEAD\n1 SUBM @U1@\n1 SUBN @N 1@\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @N 1@ SUBN\n1 ANCE 3\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n");
        Assert.Equal("@N 1@", original.Submission?.Xref);
        var conversions = ConvertThereAndBack(original);
        Assert.Contains(conversions.There.Report.Entries, e => e is { RecordXref: null, TagPath: "SUBN", Action: ConversionAction.Dropped });

        Assert.Empty(UnexplainedDifferences(original, conversions));
    }

    [Fact]
    public void ARenameExplainsNothingElseOfTheRecordsItTouches()
    {
        // @s-9@ only pointers name, so its entry is at @I1@; @s-1@ is a renamed record that @I2@ points to.
        var original = ConversionTestHelper.Read(Head551
            + "0 @I1@ INDI\n1 NAME A /B/\n1 SOUR @s-9@\n2 PAGE 4\n0 @s-1@ SOUR\n1 TITL U\n0 @I2@ INDI\n1 NAME C /D/\n1 SOUR @s-1@\n2 PAGE 5\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Equal(2, conversions.There.Report.Entries.Count(e => e.Code == GedcomDiagnosticCode.XrefRenamed));
        Assert.Empty(UnexplainedDifferences(original, conversions));

        var document = conversions.Back.Document;
        document.Individuals[0].Citations[0].Page = "999";
        document.Individuals[0].Names[0].Value = "Z /Q/";
        document.Sources[0].Title = "Changed";
        document.Individuals[1].Citations[0].Page = "888";

        Assert.Equal(
            ["INDI @I1@ .Citations[0].Page", "INDI @I1@ .Names[0].Value", "INDI @I2@ .Citations[0].Page", "SOUR @s-1@ .Title"],
            UnexplainedDifferences(original, conversions).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("@S1@")]
    [InlineData("@Z9@")]
    [InlineData("@X2@")]
    public void ARenamedPointerMustHoldTheNewNameOfItsOwnXref(string other)
    {
        var original = ConversionTestHelper.Read(Head551 + "0 @S1@ SOUR\n1 TITL T\n0 @I1@ INDI\n1 SOUR @s-9@\n2 PAGE 4\n1 _REF @x-1@\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        var individual = conversions.Back.Document.Individuals[0];
        Assert.Equal(("@X1@", "@X2@"), (individual.Citations[0].SourceXref, individual.Extensions[0].Structure.Value));
        Assert.Empty(UnexplainedDifferences(original, conversions));

        individual.Citations[0].SourceXref = other;
        Assert.Equal(["INDI @I1@ .Citations[0].SourceXref"], UnexplainedDifferences(original, conversions));

        individual.Citations[0].SourceXref = "@X1@";
        individual.Extensions[0].Structure.Value = other == "@X2@" ? "@X1@" : other;
        Assert.Equal(["INDI @I1@ .Extensions[0].Structure (_REF).Value"], UnexplainedDifferences(original, conversions));
    }

    [Fact]
    public void SwappedPointersToTwoRenamedXrefsAreReported()
    {
        var original = ConversionTestHelper.Read(Head551 + "0 @I1@ INDI\n1 _REF @x-1@\n1 _REF @x-2@\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        var extensions = conversions.Back.Document.Individuals[0].Extensions;
        Assert.Empty(UnexplainedDifferences(original, conversions));

        (extensions[0].Structure.Value, extensions[1].Structure.Value) = (extensions[1].Structure.Value, extensions[0].Structure.Value);

        Assert.Equal(
            ["INDI @I1@ .Extensions[0].Structure (_REF).Value", "INDI @I1@ .Extensions[1].Structure (_REF).Value"],
            UnexplainedDifferences(original, conversions).Order(StringComparer.Ordinal));
    }

    // Text shaped like a pointer is an extension in the 5.5.1 model and the same text, escaped, in both conversions.
    [Fact]
    public void TextShapedLikeAPointerMustComeBackAsTheSameText()
    {
        var original = ConversionTestHelper.Read(Head551
            + "0 @I1@ INDI\n1 NAME @john.smith@\n2 GIVN John\n1 OCCU @see.below@\n2 CONT more\n1 DSCR @n.o@\n"
            + "0 @I2@ INDI\n1 UID @a-b@\n1 NOTE @Born-in-Leeds@\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Single(conversions.There.Report.Entries, e => e.Code == GedcomDiagnosticCode.XrefRenamed);
        Assert.Equal("@john.smith@", conversions.There.Document.Individuals[0].Names[0].Value);
        Assert.Empty(UnexplainedDifferences(original, conversions));

        // @I1@ has no entry, so nothing else explains its changes; @I2@ has the entries of the NOTE and the UID.
        Assert.DoesNotContain(conversions.There.Report.Entries.Concat(conversions.Back.Report.Entries), e => e.RecordXref == "@I1@");
        var individual = conversions.Back.Document.Individuals[0];
        individual.Names[0].Value = "@X9@";
        individual.Attributes[0].Value = "@see.below@";

        Assert.Equal(["INDI @I1@ .Attributes[0].Value", "INDI @I1@ .Names[0].Value"], UnexplainedDifferences(original, conversions).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ALevelZeroExtensionWithItsOwnXrefAndAPointerIsExplained()
    {
        var original = ConversionTestHelper.Read(Head551 + "0 @a-1@ _CUSTOM @x-1@\n0 @I1@ INDI\n1 _REF @a-1@\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Equal(2, conversions.There.Report.Entries.Count(e => e.Code == GedcomDiagnosticCode.XrefRenamed));

        Assert.Empty(UnexplainedDifferences(original, conversions));
    }

    [Fact]
    public void ACreatedRecordExplainsOnlyTheMemberThatHoldsItsReference()
    {
        // A 5.5.1 inline note holding a citation (a source extension there) is a 7.0 note with a citation, which comes back
        // as a 5.5.1 NOTE record and a pointer: the note changes under a record that has no entry of its own.
        var original = ConversionTestHelper.Read(Head551 + "0 @S1@ SOUR\n1 TITL T\n0 @I1@ INDI\n1 SEX M\n1 NOTE Hello\n2 SOUR @S1@\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Equal("@N1@", Assert.Single(conversions.Back.Report.Entries, e => e.Code == GedcomDiagnosticCode.RecordCreated).RecordXref);
        Assert.Contains("INDI @I1@ .Notes[0].SharedNoteXref is set but was not expected", GedcomDocumentComparer.Compare(original, conversions.Back.Document));
        conversions.Back.Document.Individuals[0].Sex = null;

        // The note's entry explains the note member, not the rest of the individual.
        Assert.Equal(["INDI @I1@ .Sex is missing"], UnexplainedDifferences(original, conversions));
    }

    [Fact]
    public void AnInlinedRecordsEntriesExplainOnlyTheLinkThatHeldIt()
    {
        // A FORM already a media type has no entry going to 7.0; going back it is rewritten and reported at the lifted
        // record, which is then put back inline under the individual, which has no entry of its own.
        var original = ConversionTestHelper.Read(Head551 + "0 @I1@ INDI\n1 SEX M\n1 OBJE\n2 FILE a.jpg\n3 FORM image/jpeg\n2 TITL Portrait\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Contains(conversions.Back.Report.Entries, e => e.RecordXref == "@O1@" && e.Code != GedcomDiagnosticCode.RecordCreated);
        Assert.DoesNotContain(conversions.There.Report.Entries.Concat(conversions.Back.Report.Entries), e => e.RecordXref == "@I1@");
        conversions.Back.Document.Individuals[0].Sex = null;

        // The rewrite under the link is explained, the rest of the individual is not.
        Assert.Equal(["INDI @I1@ .Sex is missing"], UnexplainedDifferences(original, conversions));
    }

    [Fact]
    public void AnEmbeddedObjectWhoseFileHasItsOwnTitleIsPutBackInline()
    {
        // The link's title goes to the two files without one; the third keeps its own.
        const string Input = Head551 + "0 @I1@ INDI\n1 OBJE\n2 FILE a.jpg\n3 FORM jpg\n2 FILE b.jpg\n3 FORM jpg\n2 FILE c.jpg\n3 FORM jpg\n3 TITL Front\n2 TITL Portraits\n0 TRLR\n";
        var original = ConversionTestHelper.Read(Input);
        var conversions = ConvertThereAndBack(original);
        Assert.Null(conversions.Back.Document.Individuals[0].Media[0].Title);

        Assert.Single(InlineCreatedRecords(conversions.Back.Document, conversions.There.Report));

        Assert.Empty(GedcomDocumentComparer.Compare(original, conversions.Back.Document));
    }

    [Fact]
    public void ASchemaEntryExplainsExtensionUrisOnly()
    {
        // 5.5.1 has no SCHMA: its loss is reported once, at HEAD.SCHMA, and the extension comes back without its URI.
        var original = ConversionTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SCHMA\n2 TAG _SHOE https://example.com/shoe\n0 @I1@ INDI\n1 _SHOE 42\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Contains("INDI @I1@ .Extensions[0].Structure (_SHOE).ExtensionUri", GedcomDocumentComparer.Compare(original, conversions.Back.Document));
        conversions.Back.Document.Individuals[0].Extensions[0].Structure.Value = "43";

        // The entry explains the URI, not the extension's other members.
        Assert.Equal(["INDI @I1@ .Extensions[0].Structure (_SHOE).Value"], UnexplainedDifferences(original, conversions));
    }

    [Theory]
    [InlineData("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 COPR c\n0 @U2@ SUBM\n1 NAME A\n0 @U1@ SUBM\n1 NAME B\n0 TRLR\n")]
    [InlineData("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 COPR c\n0 @U2@ SUBM\n1 NAME A\n0 @U1@ SUBM\n1 NAME B\n0 TRLR\n")]
    public void AnAddedHeaderSubmitterIsExplainedAndNothingElseOfTheHeader(string input)
    {
        var original = ConversionTestHelper.Read(input);
        var conversions = ConvertThereAndBack(original);
        Assert.Equal(["Header.SubmitterXref is set but was not expected"], GedcomDocumentComparer.Compare(original, conversions.Back.Document));
        Assert.Empty(UnexplainedDifferences(original, conversions));

        // Another submitter than the first, a pointer without an entry, and another header member.
        var header = conversions.Back.Document.Header;
        header.SubmitterXref = "@U1@";
        Assert.Equal(["Header.SubmitterXref is set but was not expected"], UnexplainedDifferences(original, conversions));
        header.SubmitterXref = "@U2@";
        var none = new ConversionReport(conversions.There.Report.From, conversions.There.Report.To);
        Assert.Equal(
            ["Header.SubmitterXref is set but was not expected"],
            UnexplainedDifferences(original, new RoundTripConversions(new ConversionResult(conversions.There.Document, none), new ConversionResult(conversions.Back.Document, none))));
        header.Copyright = null;
        Assert.Equal(["Header.Copyright is missing"], UnexplainedDifferences(original, conversions));
    }

    [Fact]
    public void AnEntryWithoutAnXrefExplainsItsTagOnly()
    {
        // The age in weeks has an entry at INDI.DEAT.AGE, without an xref. It is of the second individual, and not of the
        // header, the family without an xref or the individual with one.
        var original = ConversionTestHelper.Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n1 COPR c\n0 @I1@ INDI\n1 SEX M\n0 INDI\n1 DEAT\n2 AGE 3w\n0 FAM\n1 NCHI 2\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Contains("Individuals[1].Events[0].Age", GedcomDocumentComparer.Compare(original, conversions.Back.Document));
        Assert.Empty(UnexplainedDifferences(original, conversions));

        var back = conversions.Back.Document;
        back.Header.Copyright = null;
        back.Individuals[0].Sex = null;
        back.Families[0].Attributes.Clear();

        Assert.Equal(
            ["Families[0].Attributes count 1 became 0", "Header.Copyright is missing", "INDI @I1@ .Sex is missing"],
            UnexplainedDifferences(original, conversions).Order(StringComparer.Ordinal));
    }

    // An entry without an xref does not say which record it is of, so it cannot explain two.
    [Theory]
    [InlineData("0 INDI\n", "0 INDI\n")]
    [InlineData("0 @John Smith@ INDI\n", "0 INDI\n")]
    public void AnEntryWithoutAnXrefExplainsOneRecordOnly(string first, string second)
    {
        var original = ConversionTestHelper.Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n" + first + "1 DEAT\n2 AGE 3w\n" + second + "1 SEX M\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Contains("Individuals[0].Events[0].Age", GedcomDocumentComparer.Compare(original, conversions.Back.Document));
        Assert.DoesNotContain(UnexplainedDifferences(original, conversions), d => d.Contains(".Age", StringComparison.Ordinal));

        conversions.Back.Document.Individuals[1].Sex = null;
        var unexplained = UnexplainedDifferences(original, conversions);
        Assert.Contains("Individuals[0].Events[0].Age", unexplained);
        Assert.Contains("Individuals[1].Sex is missing", unexplained);
    }

    [Theory]
    [InlineData("0 HEAD\n0 @I1@ INDI\n0 TRLR\n")]
    [InlineData("0 HEAD\n1 SUBM @U1@\n1 GEDC\n2 VERS 5.5\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n")]
    [InlineData("0 HEAD\n1 SUBM @U1@\n1 GEDC\n2 VERS 5.5\n2 FORM Lineage-Linked\n1 CHAR ANSEL\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n")]
    [InlineData("0 HEAD\n1 SUBM @U1@\n1 CHAR UTF-8\n1 GEDC\n2 VERS 7.0.3\n2 FORM LINEAGE-LINKED\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n")]
    public void HeaderLinesThatNameTheFileAreNormalised(string input)
    {
        var original = ConversionTestHelper.Read(input);
        var conversions = ConvertThereAndBack(original);

        Assert.Empty(UnexplainedDifferences(original, conversions));

        // Any other version is not what a conversion writes, so it is reported, and so is anything else in the GEDC.
        var header = conversions.Back.Document.Header;
        header.Format ??= new GedcomFormat();
        header.Format.Version = "9.9";
        header.Format.Extensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_X" } });
        var unexplained = UnexplainedDifferences(original, conversions);
        Assert.NotEmpty(unexplained);
        Assert.All(unexplained, d => Assert.StartsWith("Header.Format", d, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("1 CHAR ANSI\n", "", "Header.Extensions count 1 became 0")]
    [InlineData("1 CHAR UTF-8\n2 _X y\n", "", "Header.Extensions count 1 became 0")]
    [InlineData("1 CHAR UTF-8\n2 VERS 1\n3 _X y\n", "", "Header.Extensions count 1 became 0")]
    [InlineData("", "2 FORM LINEAGE-LINKED\n3 _X y\n", "Header.Format.Extensions count 1 became 0")]
    [InlineData("", "2 FORM Event\n", "Header.Format.Extensions count 1 became 0")]
    public void AHeaderLineThatSevenDoesNotImplyIsNotPutBack(string head, string format, string expected)
    {
        var original = ConversionTestHelper.Read("0 HEAD\n" + head + "1 GEDC\n2 VERS 7.0\n" + format + "1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n");
        var back = ConversionTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n");
        var none = new ConversionReport(GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom551);

        Assert.Equal([expected], UnexplainedDifferences(original, new RoundTripConversions(new ConversionResult(back, none), new ConversionResult(back, none))));
    }

    [Theory]
    [InlineData("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n2 VERS 1\n3 _X y\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n")]
    [InlineData("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 CHAR UTF-8\n2 VERS 1\n3 _X y\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n")]
    public void WhatStandsUnderTheCharacterSetVersionIsNotLostWithoutAnEntry(string input)
    {
        var original = ConversionTestHelper.Read(input);

        Assert.Empty(UnexplainedDifferences(original, ConvertThereAndBack(original)));
    }

    // 7.0 implies the form alone, so what stands under it is not taken as unchanged.
    [Theory]
    [InlineData("3 VERS 5.5.1\n")]
    [InlineData("3 VERS 5.5.1\n3 _X y\n")]
    public void AFormWithSubstructuresNeedsAnEntry(string under)
    {
        const string Rest = "1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n";
        var original = ConversionTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n" + under + Rest);
        Assert.NotEmpty(original.Header.Format!.Form!.Extensions);
        Assert.Empty(UnexplainedDifferences(original, ConvertThereAndBack(original)));

        var back = ConversionTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n" + Rest);
        var none = new ConversionReport(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70);
        var unexplained = UnexplainedDifferences(original, new RoundTripConversions(new ConversionResult(back, none), new ConversionResult(back, none)));

        Assert.StartsWith("Header.Format.Form.Extensions count ", Assert.Single(unexplained), StringComparison.Ordinal);
    }

    [Fact]
    public void SeveralTextsOfAnInlineCitationAreSplitAgain()
    {
        // A 7.0 SOUR record holds one TEXT, so the lift joins them with line breaks (Ruling 6).
        var original = ConversionTestHelper.Read(Head551 + "0 @I1@ INDI\n1 SOUR Register\n2 TEXT one\n2 TEXT two\n3 CONT three\n2 TEXT\n0 TRLR\n");
        Assert.Equal(3, original.Individuals[0].Citations[0].InlineTexts.Count);
        Assert.Empty(UnexplainedDifferences(original, ConvertThereAndBack(original)));

        // Only text that joins to exactly the same is split: a lost text is still reported.
        var conversions = ConvertThereAndBack(original);
        conversions.Back.Document.Sources[0].Text!.Text = "one\ntwo\nthree";
        Assert.Equal(
            ["INDI @I1@ .Citations[0].InlineTexts count 3 became 1", "INDI @I1@ .Citations[0].InlineTexts[0].Text"],
            UnexplainedDifferences(original, conversions));
    }

    [Fact]
    public void AnExtensionRecordThatBecomesARecordNeedsAnEntry()
    {
        // 7.0 has no NOTE record. As 5.5.1 the line is one, which the way back renames to SNOTE, with an entry.
        var original = ConversionTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @N1@ NOTE Text\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n");
        Assert.Equal("NOTE", Assert.Single(original.ExtensionRecords, r => r.Structure.Tag == "NOTE").Structure.Tag);
        var conversions = ConvertThereAndBack(original);
        Assert.Contains("SharedNotes count 0 became 1", GedcomDocumentComparer.Compare(original, conversions.Back.Document));
        Assert.Empty(UnexplainedDifferences(original, conversions));

        // A note that no extension record had is not explained.
        conversions.Back.Document.SharedNotes.Add(new SharedNoteRecord { Xref = "@N2@" });
        Assert.Equal(["SharedNotes count 0 became 2"], UnexplainedDifferences(original, conversions));

        // The note must arrive, with its text.
        var notes = conversions.Back.Document.SharedNotes;
        notes.RemoveAt(1);
        Assert.Empty(UnexplainedDifferences(original, conversions));
        notes[0].Text = "Tex";
        Assert.Equal(["ExtensionRecords count 1 became 0", "SharedNotes count 0 became 1"], UnexplainedDifferences(original, conversions).Order(StringComparer.Ordinal));
        notes.Clear();
        Assert.Equal(["ExtensionRecords count 1 became 0"], UnexplainedDifferences(original, conversions));
    }

    [Fact]
    public void AnExtensionRecordWithoutAnXrefThatGetsAnUnderscoreNeedsAnEntry()
    {
        var original = ConversionTestHelper.Read(Head551 + "0 XXX a\n0 XXX b\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Equal(2, conversions.There.Report.Entries.Count(e => e.TagPath == "XXX"));
        Assert.Empty(UnexplainedDifferences(original, conversions));

        // The entries explain the tags, not the values.
        conversions.Back.Document.ExtensionRecords[0].Structure.Value = "c";
        Assert.Single(UnexplainedDifferences(original, conversions));
    }

    [Theory]
    [InlineData("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n")]
    [InlineData(Head551)]
    public void ARecordWithAValueComesBackAsTheRecordWithANote(string head)
    {
        var original = ConversionTestHelper.Read(head + "0 @S1@ SOUR text\n1 TITL T\n0 INDI @I9@\n0 TRLR\n");
        Assert.Equal(2, original.ExtensionRecords.Count);
        var conversions = ConvertThereAndBack(original);
        Assert.Equal(2, conversions.There.Report.Entries.Count);
        Assert.Empty(UnexplainedDifferences(original, conversions));

        // The entries explain the notes, and nothing else of the records.
        conversions.Back.Document.Individuals[0].Notes[0].Text = "@I8@";
        conversions.Back.Document.Sources[0].Title = "U";
        Assert.Equal(["Individuals[0].Notes[0].Text", "SOUR @S1@ .Title"], UnexplainedDifferences(original, conversions).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AnExtensionRecordThatTheOtherVersionDropsNeedsAnEntry()
    {
        // 7.0 has no SUBN record. As 5.5.1 the line is one, which the way back drops, with an entry.
        var original = ConversionTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @N1@ SUBN\n1 ANCE 3\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        Assert.Equal(["ExtensionRecords count 1 became 0"], GedcomDocumentComparer.Compare(original, conversions.Back.Document));
        Assert.Empty(UnexplainedDifferences(original, conversions));
    }

    [Fact]
    public void ADeclaredCharacterSetIsNormalisedOnlyFromAStandardSetToUtf8()
    {
        // ANSEL, a standard 5.5.1 set, is removed with no entry going to 7.0 and comes back as UTF-8 without its VERS.
        Assert.Empty(CharacterSetDifferences(sourceDeclares: null, wayBackDeclares: null));

        // Any other pair still differs: the way back declares another set, or the source declares a set that is not standard.
        Assert.Equal(["Header.CharacterSet", "Header.CharacterSetVersion is missing"], CharacterSetDifferences(sourceDeclares: null, wayBackDeclares: "ASCII"));
        Assert.Equal(["Header.CharacterSet", "Header.CharacterSetVersion is missing"], CharacterSetDifferences(sourceDeclares: "ANSI", wayBackDeclares: null));

        // A missing VERS is part of the rewrite; a different one is not.
        Assert.Equal(["Header.CharacterSetVersion"], CharacterSetDifferences(sourceDeclares: null, wayBackDeclares: null, wayBackVersion: "2"));
    }

    /// <summary>Converts <paramref name="original"/> to the other version, and the result back to its own version.</summary>
    internal static RoundTripConversions ConvertThereAndBack(GedcomDocument original)
    {
        ArgumentNullException.ThrowIfNull(original);
        var there = GedcomVersionConverter.Convert(original, Other(original.SourceVersion));
        return new RoundTripConversions(there, GedcomVersionConverter.Convert(there.Document, original.SourceVersion));
    }

    /// <summary>
    /// Puts the records the upgrade lifted back inline in the document converted back (which this changes), compares it
    /// with <paramref name="original"/> and returns the differences no report entry explains (Task 10 ruling): a
    /// difference is explained when its record has an entry in either report. The record is the header for a
    /// <c>Header</c> path (entries at <c>HEAD</c>), the labelled record (<c>INDI @I1@ .Names[0]</c>), a record without an
    /// xref (<c>Individuals[5].Names[0]</c>, by the entries without one at its tag, when no other such record of that tag differs), the
    /// submission record, an extension record by its xref, or the records a child-order difference names. A change in
    /// the count of a record list is explained when each record on one side only has an entry: a
    /// <see cref="GedcomDiagnosticCode.RecordCreated"/> one for a record the conversions added, any for an
    /// extension record that became a shared note with the same text, since the other version can define a tag (<c>NOTE</c>,
    /// <c>SNOTE</c>) that the source version does not. An extension record that is gone must have become one or have an
    /// entry that it was dropped. A created record's entry
    /// also explains the differences under the model member that holds the only reference to it (the header's pointer
    /// to the submitter of Ruling 9, a note lifted into a record), and nothing else of its holder. An entry at
    /// <c>HEAD.SCHMA</c> explains differences in <c>ExtensionUri</c> members only. The entries of a record put back
    /// inline explain the differences under the member that now holds its content (the link or citation that pointed to
    /// it), and nothing else of its holder, except its RecordCreated entry, whose lift was undone. An
    /// <see cref="GedcomDiagnosticCode.XrefRenamed"/> entry explains no record: it explains only the renamed xref of a
    /// record and each pointer to it, the xref or pointer property or extension value alone, and only where the
    /// round-tripped document holds the new xref that the entry of that very old xref names (<see cref="RenamedXrefs"/>).
    /// Text that is only shaped like a pointer must come back as that text (<see cref="WithTextValues"/>). The header lines
    /// that name the file's version, form and character set are normalised first (<see cref="NormaliseHeader"/>), and so
    /// are texts that a lift joined (<see cref="SplitJoinedTexts"/>).
    /// </summary>
    internal static List<string> UnexplainedDifferences(GedcomDocument original, RoundTripConversions conversions)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(conversions);
        var (there, back) = conversions;
        original = WithTextValues(original, there.Report.Entries);
        var upgrade = original.SourceVersion == GedcomSpecVersion.Gedcom551 ? there.Report : back.Report;
        var inlined = InlineCreatedRecords(back.Document, upgrade);
        SplitJoinedTexts(original, back.Document, inlined.Values);
        NormaliseHeader(original, back.Document);
        TakeOffUnderscores(original, back.Document, there.Report.Entries.Concat(back.Report.Entries));

        var withEntries = new HashSet<string>(StringComparer.Ordinal);
        var created = new HashSet<string>(StringComparer.Ordinal);
        var dropped = new HashSet<string>(StringComparer.Ordinal);
        var inlinedMembers = new List<string>();
        var schemaReported = false;
        var submitterAdded = false;
        foreach (var entry in there.Report.Entries.Concat(back.Report.Entries))
        {
            schemaReported |= entry.RecordXref is null && entry.TagPath == SchemaPath;
            if (entry.Code == GedcomDiagnosticCode.XrefRenamed || IsRecordValue(entry))
            {
                continue;
            }

            if (entry is { Code: GedcomDiagnosticCode.HeaderValueRewritten, RecordXref: null, TagPath: HeaderSubmitterPath })
            {
                submitterAdded = true;
                continue;
            }

            var key = entry.RecordXref ?? entry.TagPath.Split('.')[0];
            var isCreation = entry.Code == GedcomDiagnosticCode.RecordCreated;
            if (isCreation)
            {
                created.Add(key);
            }

            if (entry is { Action: ConversionAction.Dropped, RecordXref: not null } && !entry.TagPath.Contains('.', StringComparison.Ordinal))
            {
                dropped.Add(key);
            }

            if (!inlined.TryGetValue(key, out var member))
            {
                withEntries.Add(key);
            }
            else if (!isCreation)
            {
                inlinedMembers.Add(member);
            }
        }

        // An entry names a renamed record by its new xref, a difference by its old one.
        var renamed = RenamedXrefs(original, upgrade);
        foreach (var (oldXref, newXref) in renamed)
        {
            foreach (var keys in new[] { withEntries, dropped })
            {
                if (keys.Contains(newXref))
                {
                    keys.Add(oldXref);
                }
            }
        }

        var actual = back.Document;
        var members = CreatedRecordMembers(actual, created);
        members.AddRange(inlinedMembers);
        members.AddRange(RenamedPaths(original, actual, renamed));
        var explained = new Explanations(withEntries, created, dropped, members, schemaReported, submitterAdded);
        var unexplained = GedcomDocumentComparer.Compare(original, actual)
            .Where(difference => !IsExplained(difference, original, actual, explained))
            .ToList();

        // An entry without a record xref does not say which record of its tag it is of, so it explains one, not several.
        var alone = unexplained
            .Select(difference => RecordWithoutXref(difference, original))
            .OfType<(string Tag, int Index)>()
            .Distinct()
            .GroupBy(record => record.Tag, StringComparer.Ordinal)
            .Where(records => records.Count() == 1 && withEntries.Contains(records.Key))
            .Select(records => records.Single())
            .ToHashSet();
        unexplained.RemoveAll(difference => RecordWithoutXref(difference, original) is { } record && alone.Contains(record));
        return unexplained;
    }

    /// <summary>
    /// Takes the underscore off one extension record without an xref for each entry that says one was added, so that the
    /// rest of the record is still compared. This changes <paramref name="actual"/>.
    /// </summary>
    private static void TakeOffUnderscores(GedcomDocument original, GedcomDocument actual, IEnumerable<ConversionEntry> entries)
    {
        foreach (var entry in entries)
        {
            if (entry is { RecordXref: null, Code: GedcomDiagnosticCode.KeptAsExtension } && !entry.TagPath.Contains('.', StringComparison.Ordinal))
            {
                var index = original.ExtensionRecords.Zip(actual.ExtensionRecords).TakeWhile(
                    pair => pair.First.Structure is not { Xref: null } source || source.Tag != entry.TagPath || pair.Second.Structure.Tag != "_" + entry.TagPath).Count();
                if (index < Math.Min(original.ExtensionRecords.Count, actual.ExtensionRecords.Count))
                {
                    actual.ExtensionRecords[index].Structure.Tag = entry.TagPath;
                }
            }
        }
    }

    /// <summary>
    /// The header lines that name the file itself, which the conversions write without an entry because they are the
    /// conversion (the release notes of Plan 5b): <c>GEDC.VERS</c>, <c>GEDC.FORM LINEAGE-LINKED</c> and a standard
    /// <c>CHAR</c>. Where <paramref name="actual"/>, converted there and back, has exactly the line a conversion writes
    /// (<c>7.0</c>, or <c>5.5.1</c> with <c>LINEAGE-LINKED</c> and <c>UTF-8</c>), it is given what
    /// <paramref name="original"/> has, as the same-version round trip does for a rewritten line
    /// (<see cref="WriterTestHelper.NormaliseRewrittenHeader"/>). A 7.0 header that holds <c>CHAR</c> or <c>FORM</c>, as
    /// extensions, gets them back when they say what 7.0 implies. This changes <paramref name="actual"/>.
    /// </summary>
    private static void NormaliseHeader(GedcomDocument original, GedcomDocument actual)
    {
        var (source, header) = (original.Header, actual.Header);
        var is551 = original.SourceVersion == GedcomSpecVersion.Gedcom551;
        if (header.Format is { } format)
        {
            if (format.Version == Name(original.SourceVersion))
            {
                format.Version = source.Format?.Version;
            }

            if (is551 && format.Form is { Name: LineageLinked, Extensions.Count: 0 } && (source.Format?.Form is not { } form || (IsLineageLinked(form.Name) && form.Extensions.Count == 0)))
            {
                format.Form = source.Format?.Form;
            }

            if (!is551 && source.Format is { } sourceFormat)
            {
                PutBack(sourceFormat, format, "FORM", IsLineageLinked, versionAllowed: false);
            }

            if (source.Format is null && format is { Version: null, Form: null, Extensions.Count: 0 })
            {
                header.Format = null;
            }
        }

        if (is551 && header.CharacterSet == Utf8 && (source.CharacterSet is null || IsStandardCharacterSet(source.CharacterSet)))
        {
            // A missing VERS is part of the rewrite; a different one is not.
            header.CharacterSet = source.CharacterSet;
            header.CharacterSetVersion ??= source.CharacterSetVersion;
        }

        if (!is551)
        {
            PutBack(source, header, "CHAR", IsStandardCharacterSet, versionAllowed: true);
        }
    }

    private static bool IsLineageLinked(string? form) => string.Equals(form, LineageLinked, StringComparison.OrdinalIgnoreCase);

    private static bool IsStandardCharacterSet(string? value) =>
        Array.Exists(StandardCharacterSets, set => string.Equals(set, value, StringComparison.OrdinalIgnoreCase));

    // Puts the extension tag of source back in the same place when actual has none and its value is implied.
    private static void PutBack(GedcomElement source, GedcomElement actual, string tag, Func<string?, bool> isImplied, bool versionAllowed)
    {
        var index = source.Extensions.FindIndex(e => e.Structure.Tag == tag);
        if (index >= 0
            && source.Extensions[index].Structure is { } structure
            && isImplied(structure.Value)
            && structure.Children.TrueForAll(c => versionAllowed && c is { Tag: "VERS", Children.Count: 0 })
            && !actual.Extensions.Exists(e => e.Structure.Tag == tag))
        {
            actual.Extensions.Insert(Math.Min(index, actual.Extensions.Count), new GedcomExtension { Structure = structure });
        }
    }

    /// <summary>
    /// A lifted inline citation with several <c>TEXT</c>s comes back with one, since a 7.0 <c>SOUR</c> record holds one
    /// (Plan 5b Ruling 6). In each citation at one of <paramref name="members"/> whose one text is exactly the source's
    /// texts joined with line breaks, they are taken apart again. This changes <paramref name="actual"/>.
    /// </summary>
    private static void SplitJoinedTexts(GedcomDocument original, GedcomDocument actual, IEnumerable<string> members)
    {
        Dictionary<string, SourceCitation>? expected = null;
        Dictionary<string, SourceCitation>? found = null;
        foreach (var member in members)
        {
            if (Citations(original, ref expected).TryGetValue(member, out var source)
                && source.InlineTexts.Count > 1
                && source.InlineTexts.TrueForAll(t => t.Extensions.Count == 0)
                && Citations(actual, ref found).TryGetValue(member, out var citation)
                && citation.InlineTexts is [{ Extensions.Count: 0 } joined]
                && joined.Text == string.Join('\n', source.InlineTexts.Select(t => t.Text)))
            {
                citation.InlineTexts.Clear();
                citation.InlineTexts.AddRange(source.InlineTexts.Select(t => new SourceText { Text = t.Text }));
            }
        }
    }

    // Every source citation in the document, by its comparer path, collected once.
    private static Dictionary<string, SourceCitation> Citations(GedcomDocument document, ref Dictionary<string, SourceCitation>? found)
    {
        if (found is null)
        {
            found = new Dictionary<string, SourceCitation>(StringComparer.Ordinal);
            CollectCitations(document, "", found);
        }

        return found;
    }

    private static void CollectCitations(object owner, string path, Dictionary<string, SourceCitation> found)
    {
        if (owner is SourceCitation citation)
        {
            found[path] = citation;
        }

        foreach (var property in Properties(owner.GetType()))
        {
            var name = path.Length == 0 ? property.Name : path + "." + property.Name;
            switch (property.GetValue(owner))
            {
                case GedcomStructure:
                    break;
                case IList list:
                    for (var i = 0; i < list.Count; i++)
                    {
                        if (list[i] is { } item && IsModel(item.GetType()))
                        {
                            CollectCitations(item, GedcomDocumentComparer.ItemPath(name, i, item), found);
                        }
                    }

                    break;
                case { } value when IsModel(value.GetType()):
                    CollectCitations(value, name, found);
                    break;
            }
        }
    }

    // For each created record still in the document and referenced exactly once, the comparer path of the member that
    // holds that reference.
    private static List<string> CreatedRecordMembers(GedcomDocument document, HashSet<string> created)
    {
        var references = References(document);
        var members = new List<string>();
        foreach (var xref in created)
        {
            if (references.TryGetValue(xref, out var found) && found.Count == 1)
            {
                members.Add(found[0].Member);
            }
        }

        return members;
    }

    /// <summary>
    /// The new name of each xref that <paramref name="upgrade"/> renamed, by its old xref. The converter reads the document
    /// written in its own version and reports the renamed records first, in record order, then each xref that no record
    /// has at its first pointer, in file order; its entries are paired with the old xrefs of that text in those orders.
    /// Whether an old xref is a record's is decided from that text, not from the entry.
    /// </summary>
    internal static Dictionary<string, string> RenamedXrefs(GedcomDocument original, ConversionReport upgrade)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(upgrade);
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        var entries = upgrade.Entries.Where(e => e.Code == GedcomDiagnosticCode.XrefRenamed).ToList();
        if (entries.Count == 0)
        {
            return renamed;
        }

        var records = OwnVersionRecords(original);
        var recordXrefs = new HashSet<string>(StringComparer.Ordinal);
        var oldXrefs = new List<string>();
        foreach (var record in records)
        {
            if (record.Xref is { } xref && recordXrefs.Add(xref) && !GedcomValueCodec.IsRecordXref70(xref))
            {
                oldXrefs.Add(xref);
            }
        }

        var voidIsRecord = recordXrefs.Contains(GedcomValueCodec.VoidPointer);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var work = new Stack<GedcomStructure>();
        foreach (var record in records)
        {
            work.Push(record);
            while (work.Count > 0)
            {
                var node = work.Pop();
                if (!ReferenceEquals(node, record) && node.Xref is { } xref && !GedcomValueCodec.IsRecordXref70(xref) && !recordXrefs.Contains(xref) && seen.Add(xref))
                {
                    oldXrefs.Add(xref);
                }

                if (node.ValueIsPointer && node.Value is { } pointer
                    && (pointer == GedcomValueCodec.VoidPointer ? voidIsRecord : !GedcomValueCodec.IsXref70(pointer))
                    && !recordXrefs.Contains(pointer) && seen.Add(pointer))
                {
                    oldXrefs.Add(pointer);
                }

                var children = node.ChildSpan;
                for (var i = children.Length - 1; i >= 0; i--)
                {
                    work.Push(children[i]);
                }
            }
        }

        const string Marker = "renamed to ";
        foreach (var (old, entry) in oldXrefs.Zip(entries))
        {
            renamed[old] = entry.Message[(entry.Message.LastIndexOf(Marker, StringComparison.Ordinal) + Marker.Length)..].TrimEnd('.');
        }

        return renamed;
    }

    // The document as the converter reads it: written in its own version and read back as raw structures.
    private static List<GedcomStructure> OwnVersionRecords(GedcomDocument document)
    {
        using var stream = new MemoryStream();
        GedcomDocumentWriter.Write(document, stream);
        stream.Position = 0;
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = false, PointersByForm = true }).Document.ExtensionRecords.Select(r => r.Structure).ToList();
    }

    /// <summary>
    /// The model a round trip of <paramref name="original"/> must give back: <paramref name="original"/> itself or, when it
    /// holds text shaped like a pointer that 7.0 does not allow, the document read with exactly those values escaped. They
    /// are the values under a tag whose rule takes no pointer, in the document's version or, for a tag only 7.0 has and a
    /// value that is no record's xref, in 7.0. A <c>CONT</c> line after such a value then continues it.
    /// A record that was an extension record only because it has a value, and that has an entry in <paramref name="there"/>
    /// saying the value was rewritten, must come back as that record with the value as its last <c>NOTE</c>.
    /// </summary>
    private static GedcomDocument WithTextValues(GedcomDocument original, IEnumerable<ConversionEntry> there)
    {
        var records = OwnVersionRecords(original);
        var recordXrefs = records.Select(r => r.Xref).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var versions = original.SourceVersion == GedcomSpecVersion.Gedcom70 ? GedcomVersions.V70 : GedcomVersions.V551;
        var changed = false;
        foreach (var entry in there.Where(IsRecordValue))
        {
            var record = records.First(r => r.Tag == entry.TagPath && DiagnosticArguments.SafeXref(r.Xref) == entry.RecordXref && !string.IsNullOrEmpty(r.Value));
            XrefRows.JoinContinuations(record);
            record.Children.Add(new GedcomStructure { Tag = "NOTE", Value = record.Value });
            (record.Value, record.ValueIsPointer) = (null, false);
            changed = true;
        }

        var work = new Stack<(GedcomStructure Node, string ParentTypeId)>(records.Select(r => (r, "")));
        while (work.Count > 0)
        {
            var (node, parentTypeId) = work.Pop();
            var isInvalid = node.ValueIsPointer
                && (node.Value == GedcomValueCodec.VoidPointer ? recordXrefs.Contains(node.Value) : !GedcomValueCodec.IsXref70(node.Value));
            var covered = MappingRegistry.Covers(parentTypeId, node.Tag, versions, out var rule);
            var isText = covered
                ? StructureMap.IsWrongShape(rule!.Pointer, node)
                : MappingRegistry.Covers(parentTypeId, node.Tag, GedcomVersions.V70, out var later) && StructureMap.IsWrongShape(later.Pointer, node) && !recordXrefs.Contains(node.Value!);
            if (isInvalid && isText)
            {
                node.ValueIsPointer = false;
                changed = true;
            }

            if (covered && !StructureMap.IsWrongShape(rule!.Pointer, node))
            {
                foreach (var child in node.Children)
                {
                    work.Push((child, rule.TypeId));
                }
            }
        }

        if (!changed)
        {
            return original;
        }

        var expected = ConversionTestHelper.Read(string.Concat(records.Select(r => r.ToGedcomText(original.SourceVersion))));
        expected.Header = original.Header;
        return expected;
    }

    // Whether the entry says that the value of a level-0 record became a NOTE, which WithTextValues expects.
    private static bool IsRecordValue(ConversionEntry entry) =>
        entry.Code == GedcomDiagnosticCode.ValueRewritten && !entry.TagPath.Contains('.', StringComparison.Ordinal);

    // The comparer paths that a rename explains: the xref of a renamed record (or extension record) and each pointer to
    // it, where actual holds the new name in the same place.
    private static List<string> RenamedPaths(GedcomDocument original, GedcomDocument actual, Dictionary<string, string> renamed)
    {
        var paths = new List<string>();
        if (renamed.Count == 0)
        {
            return paths;
        }

        // The comparer names a record by its path in original, so a pointer under a renamed record is found by that path.
        var labels = new Dictionary<string, (string Actual, string Original)>(StringComparer.Ordinal);
        foreach (var property in Properties(typeof(GedcomDocument)))
        {
            switch (property.GetValue(original), property.GetValue(actual))
            {
                case (GedcomRecord record, GedcomRecord copy):
                    AddRecordXref(record, copy.Xref, property.Name + ".Xref");
                    break;
                case (IList list, IList copies) when property.Name != nameof(GedcomDocument.Diagnostics):
                    for (var i = 0; i < Math.Min(list.Count, copies.Count); i++)
                    {
                        switch (list[i], copies[i])
                        {
                            case (GedcomRecord record, GedcomRecord copy):
                                var path = GedcomDocumentComparer.ItemPath(property.Name, i, record);
                                AddRecordXref(record, copy.Xref, path + ".Xref");
                                if (copy.Xref is { } copyXref && copy.Xref != record.Xref)
                                {
                                    labels[copyXref] = (GedcomDocumentComparer.ItemPath(property.Name, i, copy), path);
                                }

                                break;
                            case (ExtensionRecord extension, ExtensionRecord copy) when extension.Structure.Xref is { } xref
                                && renamed.TryGetValue(xref, out var name) && copy.Structure.Xref == name:
                                paths.Add(property.Name + "[" + i.ToString(CultureInfo.InvariantCulture) + "].Structure (" + LineAccountingTests.TagOf(extension.Structure) + ").Xref");
                                break;
                        }
                    }

                    break;
            }
        }

        var actualValues = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (xref, found) in References(actual))
        {
            foreach (var reference in found)
            {
                var path = PointerPath(reference);
                if (labels.TryGetValue(reference.Holder, out var label) && path.StartsWith(label.Actual, StringComparison.Ordinal))
                {
                    path = label.Original + path[label.Actual.Length..];
                }

                if (!actualValues.TryGetValue(path, out var values))
                {
                    actualValues[path] = values = [];
                }

                values.Add(xref);
            }
        }

        foreach (var (xref, found) in References(original))
        {
            if (!renamed.TryGetValue(xref, out var name))
            {
                continue;
            }

            foreach (var reference in found)
            {
                var path = PointerPath(reference);
                if (actualValues.TryGetValue(path, out var values) && values.Contains(name))
                {
                    paths.Add(path);
                }
            }
        }

        return paths;

        void AddRecordXref(GedcomRecord record, string? copy, string path)
        {
            if (record.Xref is { } xref && renamed.TryGetValue(xref, out var name) && copy == name)
            {
                paths.Add(path);
            }
        }
    }

    // The comparer path of the pointer itself: an extension's value, or the model property that holds the xref.
    private static string PointerPath(Reference reference) =>
        reference.Owner is GedcomStructure ? reference.Member + ".Value"
        : reference.Member.EndsWith("." + reference.Property, StringComparison.Ordinal) ? reference.Member
        : reference.Member + "." + reference.Property;

    // Whether the difference is the member itself or lies below it.
    private static bool IsUnder(string difference, string member) =>
        difference.StartsWith(member, StringComparison.Ordinal)
        && (difference.Length == member.Length || difference[member.Length] is '.' or ' ' or '[');

    /// <summary>
    /// The error diagnostics of reading back each converted document written in its version with the default options,
    /// as direction, code, record xref and tag path (no values).
    /// </summary>
    internal static List<string> ReadBackErrors(RoundTripConversions conversions)
    {
        ArgumentNullException.ThrowIfNull(conversions);
        var errors = new List<string>();
        foreach (var (result, direction) in new[] { (conversions.There, "there"), (conversions.Back, "back") })
        {
            var version = result.Report.To;
            using var stream = new MemoryStream();
            GedcomDocumentWriter.Write(result.Document, stream, new GedcomWriteOptions { TargetVersion = version });
            foreach (var diagnostic in RoundTripTests.ReadBytes(stream.ToArray()).Diagnostics)
            {
                if (diagnostic.Severity >= GedcomDiagnosticSeverity.Error)
                {
                    errors.Add(direction + " (" + Name(version) + "): " + ((int)diagnostic.Code).ToString(CultureInfo.InvariantCulture)
                        + " " + (diagnostic.RecordXref ?? "-") + " " + (diagnostic.TagPath ?? "-"));
                }
            }
        }

        return errors;
    }

    /// <summary>
    /// Spec 7's normalisation, for this test only. Each record that <paramref name="upgrade"/> created
    /// (<see cref="GedcomDiagnosticCode.RecordCreated"/>, <see cref="ConversionAction.Transformed"/>) from an inline
    /// 5.5.1 citation or an embedded 5.5.1 <c>OBJE</c> (Rulings 6 and 7), that <paramref name="document"/> references
    /// exactly once and that holds no more than the lift put there, is turned back into the inline form at its
    /// reference and removed. Returns, for each record put back, the comparer path of the member that now holds its
    /// content: the citation or link that pointed to it.
    /// </summary>
    /// <remarks>
    /// The inverse is exact except where the lift merges: several inline <c>TEXT</c>s joined into one record <c>TEXT</c>
    /// come back as that one, and a link <c>TITL</c> that Ruling 7 copied to the files without one comes back as the
    /// title most files share, with only the file titles equal to it cleared, also where a file had its own equal title.
    /// What is put back has no source order, so the comparer does not compare its position among its new siblings.
    /// </remarks>
    internal static Dictionary<string, string> InlineCreatedRecords(GedcomDocument document, ConversionReport upgrade)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(upgrade);
        var members = new Dictionary<string, string>(StringComparer.Ordinal);
        var references = References(document);
        foreach (var entry in upgrade.Entries)
        {
            if (entry.Code != GedcomDiagnosticCode.RecordCreated
                || entry.Action != ConversionAction.Transformed
                || entry.RecordXref is not { } xref
                || !references.TryGetValue(xref, out var found)
                || found.Count != 1)
            {
                continue;
            }

            var reference = found[0];
            var inlined = reference.Owner switch
            {
                SourceCitation citation when reference.Property == nameof(SourceCitation.SourceXref)
                    && document.Sources.Find(s => s.Xref == xref) is { } source => InlineSource(document, source, citation),
                MultimediaLink link when reference.Property == nameof(MultimediaLink.MultimediaXref)
                    && document.Multimedia.Find(m => m.Xref == xref) is { } media => InlineMedia(document, media, link),
                _ => false,
            };

            if (inlined)
            {
                members[xref] = reference.Member;
            }
        }

        return members;
    }

    // Asserts that every difference of the input is explained.
    private static void AssertExplained(string input, List<string> unexplained)
    {
        Assert.True(unexplained.Count == 0, input + ": unexplained " + GedcomDocumentComparer.Describe(unexplained, 50));
    }

    // The unexplained differences of an ANSEL document's round trip, after the source's or the way back's declared set is
    // changed (null keeps it), so that no report entry names the header.
    private static List<string> CharacterSetDifferences(string? sourceDeclares, string? wayBackDeclares, string? wayBackVersion = null)
    {
        var original = ConversionTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR ANSEL\n2 VERS 1\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n");
        var conversions = ConvertThereAndBack(original);
        var back = conversions.Back.Document.Header;
        Assert.Equal("UTF-8", back.CharacterSet);
        original.Header.CharacterSet = sourceDeclares ?? original.Header.CharacterSet;
        back.CharacterSet = wayBackDeclares ?? back.CharacterSet;
        back.CharacterSetVersion = wayBackVersion ?? back.CharacterSetVersion;
        return UnexplainedDifferences(original, conversions);
    }

    // A 5.5.1 inline citation from its lifted SOUR record (Ruling 6): the TITL is the description and the TEXT the text.
    private static bool InlineSource(GedcomDocument document, SourceRecord record, SourceCitation citation)
    {
        var lifted = new SourceRecord { Xref = record.Xref, SourceOrder = record.SourceOrder, Title = record.Title, Text = record.Text };
        if (citation.InlineDescription is not null || citation.InlineTexts.Count > 0 || !HoldsOnly(record, lifted, static d => d.Sources))
        {
            return false;
        }

        citation.SourceXref = null;
        citation.InlineDescription = record.Title;
        if (record.Text is { } text)
        {
            text.SourceOrder = null;
            citation.InlineTexts.Add(text);
        }

        document.Sources.Remove(record);
        return true;
    }

    // A 5.5.1 embedded link from its lifted OBJE record (Ruling 7): the files, and the title. A TITL the lift left on the
    // link (one with substructures, or a link without files) is the embedded title; otherwise the lift copied the link's
    // TITL to each file without one, so the title most files share (the first such on a tie, as the sort is stable) is
    // taken as the link's, and only the file titles equal to it are cleared.
    private static bool InlineMedia(GedcomDocument document, MultimediaRecord record, MultimediaLink link)
    {
        var lifted = new MultimediaRecord { Xref = record.Xref, SourceOrder = record.SourceOrder };
        lifted.Files.AddRange(record.Files);
        if (link.Embedded is not null || !HoldsOnly(record, lifted, static d => d.Multimedia))
        {
            return false;
        }

        var files = record.Files;
        var title = link.Title;
        link.Title = null;
        if (title is null && files.Count > 0)
        {
            title = files.Where(static f => f.Title is not null)
                .GroupBy(static f => f.Title, StringComparer.Ordinal)
                .OrderByDescending(static g => g.Count())
                .Select(static g => g.Key)
                .FirstOrDefault();
            foreach (var file in files)
            {
                if (title is not null && file.Title == title)
                {
                    file.Title = null;
                }
            }
        }

        var embedded = new EmbeddedMultimedia { Title = title };
        foreach (var file in files)
        {
            file.SourceOrder = null;
            embedded.Files.Add(file);
        }

        link.MultimediaXref = null;
        link.Embedded = embedded;
        document.Multimedia.Remove(record);
        return true;
    }

    // Whether the record holds only what its lift put there: compared, as the comparer does, with a copy holding just that.
    private static bool HoldsOnly<T>(T record, T lifted, Func<GedcomDocument, List<T>> list)
    {
        var actual = new GedcomDocument();
        list(actual).Add(record);
        var expected = new GedcomDocument();
        list(expected).Add(lifted);
        return GedcomDocumentComparer.Compare(expected, actual).Count == 0;
    }

    /// <summary>
    /// What the two reports explain: the record keys with an entry, the created records, the records dropped whole, the members whose subtree an
    /// entry explains (the one holding the only reference to a created record, or the content of a record put back
    /// inline that has an entry), whether <c>HEAD.SCHMA</c> has an entry, and whether the header was given its submitter.
    /// </summary>
    private sealed record Explanations(HashSet<string> WithEntries, HashSet<string> Created, HashSet<string> Dropped, List<string> Members, bool SchemaReported, bool SubmitterAdded);

    private static bool IsExplained(string difference, GedcomDocument expected, GedcomDocument actual, Explanations explained)
    {
        var (withEntries, created, dropped, members, schemaReported, submitterAdded) = explained;

        // A created record explains the member holding its only reference, and a record put back inline the member now
        // holding its content; nothing else of the holder.
        if (members.Exists(member => IsUnder(difference, member)))
        {
            return true;
        }

        // A HEAD.SCHMA entry explains the extension URIs the schema declared, and nothing else.
        if (schemaReported && difference.EndsWith(".ExtensionUri", StringComparison.Ordinal))
        {
            return true;
        }

        // The entry of an added HEAD.SUBM explains a pointer to the first submitter, and nothing else of the header.
        if (submitterAdded && difference == "Header.SubmitterXref is set but was not expected" && actual.Header.SubmitterXref == actual.Submitters.Find(s => s.Xref.Length > 0)?.Xref)
        {
            return true;
        }

        if (difference.StartsWith("Header.", StringComparison.Ordinal))
        {
            return withEntries.Contains(HeaderKey);
        }

        if (RecordLabelXref(difference) is { } xref)
        {
            return withEntries.Contains(xref);
        }

        if (difference.StartsWith("Submission", StringComparison.Ordinal))
        {
            // A document has one, so an entry without an xref names it too.
            return (expected.Submission?.Xref ?? actual.Submission?.Xref) is { } submission
                && withEntries.Contains(DiagnosticArguments.SafeXref(submission) ?? "SUBN");
        }

        if (difference.StartsWith("ExtensionRecords[", StringComparison.Ordinal))
        {
            var end = difference.IndexOf(']', StringComparison.Ordinal);
            var index = int.Parse(difference.AsSpan("ExtensionRecords[".Length, end - "ExtensionRecords[".Length), CultureInfo.InvariantCulture);
            return index < expected.ExtensionRecords.Count && expected.ExtensionRecords[index].Structure.Xref is { } extension && withEntries.Contains(extension);
        }

        if (difference.StartsWith("(child order) ", StringComparison.Ordinal))
        {
            var named = difference.Split(' ').Where(IsXref).ToList();
            return named.Count > 0 && named.TrueForAll(withEntries.Contains);
        }

        if (RecordListCountChange(difference) is { } property)
        {
            var before = RecordXrefs(expected, property);
            var after = RecordXrefs(actual, property);
            var added = after.Except(before).ToList();
            var removed = before.Except(after).ToList();
            return added.Count + removed.Count > 0 && added.TrueForAll(IsExplainedAddition)
                && removed.TrueForAll(property.Name == nameof(GedcomDocument.ExtensionRecords) ? xref => dropped.Contains(xref) || IsExplainedAddition(xref) : withEntries.Contains);
        }

        return false;

        // Created, or an extension record of the source that the other version has a record for: a NOTE in 7.0 or an SNOTE
        // in 5.5.1, which must have arrived as a shared note with the same text.
        bool IsExplainedAddition(string xref) =>
            created.Contains(xref)
            || (withEntries.Contains(xref)
                && expected.ExtensionRecords.Find(r => r.Structure.Xref == xref) is { Structure: { Tag: "NOTE" or "SNOTE" } structure }
                && actual.SharedNotes.Find(n => n.Xref == xref) is { } note
                && (note.Text ?? "") == (structure.Value ?? ""));
    }

    // The xref of a difference that starts with a record label ("INDI @I1@ .Names[0]"), else null.
    private static string? RecordLabelXref(string difference)
    {
        var parts = difference.Split(' ', 3);
        return parts.Length == 3 && Array.IndexOf(RecordTags, parts[0]) >= 0 && IsXref(parts[1]) ? parts[1] : null;
    }

    // The tag and index of the record that a difference in a record without an xref, or with one that no entry shows,
    // starts with ("Individuals[5].Names[0]"), else null.
    private static (string Tag, int Index)? RecordWithoutXref(string difference, GedcomDocument expected)
    {
        var open = difference.IndexOf('[', StringComparison.Ordinal);
        var close = difference.IndexOf(']', StringComparison.Ordinal);
        return open > 0 && close > open
            && typeof(GedcomDocument).GetProperty(difference[..open])?.GetValue(expected) is IList list
            && int.TryParse(difference.AsSpan(open + 1, close - open - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            && index < list.Count
            && list[index] is GedcomRecord record
                ? (GedcomDocumentComparer.RecordLabel(record).Split(' ')[0], index)
                : null;
    }

    private static bool IsXref(string text) => text.Length > 2 && text[0] == '@' && text[^1] == '@';

    // The record list property of a count change at the document level ("Sources count 1 became 2"), else null.
    private static PropertyInfo? RecordListCountChange(string difference)
    {
        var space = difference.IndexOf(' ', StringComparison.Ordinal);
        if (space < 0 || !difference.AsSpan(space).StartsWith(" count ", StringComparison.Ordinal))
        {
            return null;
        }

        var property = typeof(GedcomDocument).GetProperty(difference[..space]);
        return property?.GetValue(new GedcomDocument()) is IList ? property : null;
    }

    // The xrefs of the records in one of the document's record lists (an extension record's by its structure).
    private static HashSet<string> RecordXrefs(GedcomDocument document, PropertyInfo property)
    {
        var xrefs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in (IList)property.GetValue(document)!)
        {
            var xref = item switch
            {
                GedcomRecord record => record.Xref,
                ExtensionRecord extension => extension.Structure.Xref,
                _ => null,
            };
            if (xref is not null)
            {
                xrefs.Add(xref);
            }
        }

        return xrefs;
    }

    /// <summary>
    /// A pointer in the model: the object holding it, its property, the record key of the record it is in, and the
    /// comparer path of the member that holds it: the element owning the pointer, or the pointer property itself when a
    /// record or the header owns it directly.
    /// </summary>
    private sealed record Reference(object Owner, string Property, string Holder, string Member);

    // Every pointer in the document, by the xref it points to: a model member named ...Xref (other than a record's own
    // Xref) or ...Xrefs, and an extension structure with a pointer payload. Paths follow GedcomDocumentComparer.
    private static Dictionary<string, List<Reference>> References(GedcomDocument document)
    {
        var references = new Dictionary<string, List<Reference>>(StringComparer.Ordinal);
        foreach (var property in Properties(typeof(GedcomDocument)))
        {
            var path = property.Name;
            switch (property.GetValue(document))
            {
                case Header header:
                    AddReferences(header, HeaderKey, path, root: true, references);
                    break;
                case SubmissionRecord submission:
                    AddReferences(submission, submission.Xref, path, root: true, references);
                    break;
                case IList list when property.Name != nameof(GedcomDocument.Diagnostics):
                    for (var i = 0; i < list.Count; i++)
                    {
                        switch (list[i])
                        {
                            case GedcomRecord record:
                                AddReferences(record, record.Xref, GedcomDocumentComparer.ItemPath(path, i, record), root: true, references);
                                break;
                            case ExtensionRecord extension:
                                AddReferences(extension, extension.Structure.Xref ?? "", GedcomDocumentComparer.ItemPath(path, i, extension), root: true, references);
                                break;
                        }
                    }

                    break;
            }
        }

        return references;
    }

    // Adds the pointers under owner, whose comparer path is path. A root (record, header, submission, extension record)
    // holds its own pointers as members by themselves; any other owner is the member that holds its pointers.
    private static void AddReferences(object owner, string holder, string path, bool root, Dictionary<string, List<Reference>> references)
    {
        if (owner is GedcomStructure structure)
        {
            var label = path + " (" + LineAccountingTests.TagOf(structure) + ")";
            if (structure.ValueIsPointer && structure.Value is { } pointer)
            {
                Add(references, pointer, new Reference(structure, nameof(GedcomStructure.Value), holder, label));
            }

            for (var i = 0; i < structure.Children.Count; i++)
            {
                AddReferences(structure.Children[i], holder, label + ".Children[" + i.ToString(CultureInfo.InvariantCulture) + "]", root: false, references);
            }

            return;
        }

        foreach (var property in Properties(owner.GetType()))
        {
            var name = path.Length == 0 ? property.Name : path + "." + property.Name;
            var member = root ? name : path;
            switch (property.GetValue(owner))
            {
                case string text when property.Name.EndsWith("Xref", StringComparison.Ordinal) && !(owner is GedcomRecord && property.Name == nameof(GedcomRecord.Xref)):
                    Add(references, text, new Reference(owner, property.Name, holder, member));
                    break;
                case List<string> texts when property.Name.EndsWith("Xrefs", StringComparison.Ordinal):
                    foreach (var text in texts)
                    {
                        Add(references, text, new Reference(owner, property.Name, holder, member));
                    }

                    break;
                case IList list:
                    for (var i = 0; i < list.Count; i++)
                    {
                        if (list[i] is { } item && IsModel(item.GetType()))
                        {
                            AddReferences(item, holder, GedcomDocumentComparer.ItemPath(name, i, item), root: false, references);
                        }
                    }

                    break;
                case { } value when IsModel(value.GetType()):
                    AddReferences(value, holder, name, root: false, references);
                    break;
            }
        }
    }

    private static void Add(Dictionary<string, List<Reference>> references, string xref, Reference reference)
    {
        if (!references.TryGetValue(xref, out var list))
        {
            references[xref] = list = [];
        }

        list.Add(reference);
    }

    private static bool IsModel(Type type) =>
        !type.IsValueType && type.Namespace?.StartsWith("Gedcom.Vector.Model", StringComparison.Ordinal) == true;

    // The members the comparer compares: public properties with a public setter, and get-only lists.
    private static PropertyInfo[] Properties(Type type) =>
        PropertyCache.GetOrAdd(type, static t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0)
            .Where(p => p.SetMethod is { IsPublic: true }
                || (p.SetMethod is null && p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(List<>)))
            .ToArray());

    // Both directions for one corpus document: its version to the other and back, then the other version's document
    // (the first conversion) to the first version and back. Null when each held, else what failed by direction: error
    // diagnostics as code, xref and tag path, and unexplained differences as record labels and paths. No value, name,
    // date or entry message is ever shown.
    private static string? BothWays(GedcomDocument document)
    {
        var failures = new List<string>();
        var original = document;
        for (var direction = 0; direction < 2; direction++)
        {
            var conversions = ConvertThereAndBack(original);
            var label = Name(original.SourceVersion) + " to " + Name(conversions.There.Report.To) + " and back";
            var errors = ReadBackErrors(conversions);
            if (errors.Count > 0)
            {
                failures.Add(label + ": " + errors.Count.ToString(CultureInfo.InvariantCulture) + " error(s) reading back:"
                    + Environment.NewLine + string.Join(Environment.NewLine, errors.Take(20)));
            }

            var unexplained = UnexplainedDifferences(original, conversions);
            if (unexplained.Count > 0)
            {
                failures.Add(label + ": unexplained " + GedcomDocumentComparer.Describe(unexplained));
            }

            original = conversions.There.Document;
        }

        return failures.Count == 0 ? null : string.Join(Environment.NewLine, failures);
    }

    // An input by name: "fixture-551-0" and the like for a generated spec fixture, else a smoke corpus file.
    private static GedcomDocument Load(string input)
    {
        if (input.StartsWith(FixturePrefix, StringComparison.Ordinal))
        {
            var parts = input.Split('-');
            var version = parts[1] == "70" ? GedcomSpecVersion.Gedcom70 : GedcomSpecVersion.Gedcom551;
            return ConversionTestHelper.Read(SpecFixture.Build(version, int.Parse(parts[2], CultureInfo.InvariantCulture)));
        }

        return RoundTripTests.ReadBytes(File.ReadAllBytes(CorpusPaths.SmokeFile(input)));
    }

    // The spec fixture variants of the version, then each smoke corpus file in that version.
    private static TheoryData<string> Inputs(GedcomSpecVersion version)
    {
        var name = version == GedcomSpecVersion.Gedcom70 ? "70" : "551";
        var data = new TheoryData<string> { FixturePrefix + name + "-0", FixturePrefix + name + "-1" };
        foreach (var file in CorpusPaths.SmokeFiles())
        {
            var fileName = Path.GetFileName(file);
            if (Load(fileName).SourceVersion == version)
            {
                data.Add(fileName);
            }
        }

        return data;
    }

    private static GedcomSpecVersion Other(GedcomSpecVersion version) =>
        version == GedcomSpecVersion.Gedcom70 ? GedcomSpecVersion.Gedcom551 : GedcomSpecVersion.Gedcom70;

    private static string Name(GedcomSpecVersion version) => version == GedcomSpecVersion.Gedcom70 ? "7.0" : "5.5.1";
}
