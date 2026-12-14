using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// A level-0 record with a value where neither version gives it one, which the source holds as an extension record: a
/// conversion makes it that record again, with the value as a <c>NOTE</c>.
/// </summary>
public class RecordTextConversionTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";

    public static TheoryData<string, GedcomSpecVersion, DowngradeStrategy> Records()
    {
        var data = new TheoryData<string, GedcomSpecVersion, DowngradeStrategy>();
        foreach (var tag in new[] { "INDI", "FAM", "OBJE", "REPO", "SOUR", "SUBM" })
        {
            foreach (var from in new[] { GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70 })
            {
                data.Add(tag, from, DowngradeStrategy.ReportAndDrop);
                data.Add(tag, from, DowngradeStrategy.ReportAndKeepAsExtension);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Records))]
    public void TheValueBecomesANoteOfTheRecord(string tag, GedcomSpecVersion from, DowngradeStrategy strategy)
    {
        var (output, report) = Convert(Head(from) + "0 @X1@ " + tag + " word\n1 NOTE own\n1 _X y\n0 TRLR\n", Other(from), strategy);

        Assert.Contains("0 @X1@ " + tag + "\n1 NOTE own\n1 _X y\n1 NOTE word\n0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Equal("@X1@ " + tag + " ValueRewritten Transformed", Describe(report.Entries));
        Assert.Empty(report.Diagnostics);
    }

    [Fact]
    public void ItIsARecordOfTheModelAndPointersToItResolve()
    {
        const string input = Head551 + "0 @S1@ SOUR text\n1 TITL T\n0 INDI word\n0 @I1@ INDI\n1 SOUR @S1@\n0 TRLR\n";

        var result = GedcomVersionConverter.Convert(Read(input), GedcomSpecVersion.Gedcom70);

        var source = Assert.Single(result.Document.Sources);
        Assert.Equal(("@S1@", "T", "text"), (source.Xref, source.Title, Assert.Single(source.Notes).Text));
        Assert.Equal(2, result.Document.Individuals.Count);
        Assert.Empty(result.Document.ExtensionRecords);
        Assert.Equal(GedcomDiagnosticCode.MissingRecordXref, Assert.Single(result.Report.Diagnostics).Code);
    }

    [Fact]
    public void ItsSubstructuresAreConvertedLikeThoseOfAnyRecord()
    {
        const string record = "1 SEX male\n1 BIRT\n2 DATE INT 1900 (about)\n1 SOUR Parish register\n1 OBJE\n2 FILE my cat.jpg\n3 FORM jpg\n1 FOO x\n";

        var plain = Convert(Head551 + "0 @I1@ INDI\n" + record + "0 TRLR\n", GedcomSpecVersion.Gedcom70);
        var (output, report) = Convert(Head551 + "0 @I1@ INDI word\n" + record + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Equal(plain.Output.Replace("0 @O1@", "#", StringComparison.Ordinal), output.Replace("1 NOTE word\n", "", StringComparison.Ordinal).Replace("0 @O1@", "#", StringComparison.Ordinal));
        Assert.Equal(
            plain.Report.Entries.Select(e => e.TagPath).Append("INDI").Order(StringComparer.Ordinal),
            report.Entries.Select(e => e.TagPath).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("@I9@", "@I9@")]
    [InlineData("@i-9@", "@i-9@")]
    [InlineData("@VOID@", "@VOID@")]
    [InlineData("@@home", "@home")]
    public void AValueWithAnAtSignIsText(string value, string text)
    {
        foreach (var from in new[] { GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70 })
        {
            var (output, report) = Convert(Head(from) + "0 @I1@ INDI " + value + "\n1 CONT more\n0 TRLR\n", Other(from));

            Assert.Contains("0 @I1@ INDI\n1 NOTE @" + text + "\n2 CONT more\n0 TRLR\n", output, StringComparison.Ordinal);
            Assert.Equal("@I1@ INDI ValueRewritten Transformed", Describe(report.Entries));
            Assert.All(report.Diagnostics, d => Assert.Equal(GedcomDiagnosticCode.ContinuationMisplaced, d.Code));
            Assert.Equal(text + "\nmore", Assert.Single(Read(output).Individuals[0].Notes).Text);
        }
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void EveryLineOfTheValueIsKept(GedcomSpecVersion from)
    {
        // The reader joins a line without a level or tag to the value before it.
        var (output, _) = Convert(Head(from) + "0 @I1@ INDI one\n1 CONT\n1 CONT two\n1 SEX M\n0 TRLR\n", Other(from));

        Assert.Contains("0 @I1@ INDI\n1 SEX M\n1 NOTE one\n2 CONT\n2 CONT two\n0 TRLR\n", output, StringComparison.Ordinal);
    }

    // 5.5.1 requires HEAD.SUBM, so the conversion looks for a submitter.
    [Fact]
    public void ASubmitterWithAValueIsOneForTheHeader()
    {
        var (output, report) = Convert("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @U7@ SUBM text\n1 NAME N\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 SUBM @U7@\n", output, StringComparison.Ordinal);
        Assert.EndsWith("\n0 @U7@ SUBM\n1 NAME N\n1 NOTE text\n0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Equal([GedcomDiagnosticCode.HeaderValueRewritten, GedcomDiagnosticCode.ValueRewritten], report.Entries.Select(e => e.Code));

        var pointed = Convert("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U7@\n0 @U7@ SUBM text\n1 NAME N\n0 TRLR\n", GedcomSpecVersion.Gedcom551);
        Assert.Equal(output, pointed.Output);
        Assert.Empty(pointed.Report.Diagnostics);
    }

    // 7.0 has no SUBN record, and its record takes no NOTE there; HEAD and TRLR are the file's frame.
    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, "0 @B1@ SUBN text\n0 TRLR more\n", "0 @B1@ _SUBN text\n0 TRLR more\n")]
    [InlineData(GedcomSpecVersion.Gedcom70, "0 @B1@ SUBN text\n0 TRLR more\n", "0 @B1@ _SUBN text\n0 TRLR more\n")]
    public void OtherRecordsStayExtensions(GedcomSpecVersion from, string records, string expected)
    {
        var (output, report) = Convert(Head(from) + records, Other(from));

        Assert.EndsWith(expected, output, StringComparison.Ordinal);
        Assert.Equal("@B1@ SUBN KeptAsExtension KeptAsExtension", Describe(report.Entries));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void ACopyOrAWriteInTheSameVersionChangesNothing(GedcomSpecVersion version)
    {
        const string records = "0 @S1@ SOUR text\n1 TITL T\n0 @I1@ INDI @I9@\n0 TRLR\n";

        var (copy, report) = Convert(Head(version) + records, version);

        Assert.EndsWith(records, copy, StringComparison.Ordinal);
        Assert.EndsWith(records, Write(Read(Head(version) + records), version, out _), StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

    private static string Head(GedcomSpecVersion version) => version == GedcomSpecVersion.Gedcom551 ? Head551 : Head70;

    private static GedcomSpecVersion Other(GedcomSpecVersion version) =>
        version == GedcomSpecVersion.Gedcom551 ? GedcomSpecVersion.Gedcom70 : GedcomSpecVersion.Gedcom551;
}
