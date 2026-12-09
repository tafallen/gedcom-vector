using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>Xrefs that GEDCOM 7.0 does not allow, converted from 5.5.1 (Plan 6b Ruling 5).</summary>
public class XrefConversionTests
{
    private const string Head = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";

    [Fact]
    public void LowerCaseAndHyphenatedXrefsAreRenamed()
    {
        var (output, entries) = ToSeven(
            "0 @i-1@ INDI\n1 FAMS @f1@\n1 _LINK @i-1@\n2 _DEEP @f1@\n0 @f1@ FAM\n1 HUSB @i-1@\n0 @x.1@ _REC\n1 _OF @i-1@\n");

        Assert.Equal(
            "0 @I_1@ INDI\n1 FAMS @F1@\n1 _LINK @I_1@\n2 _DEEP @F1@\n0 @F1@ FAM\n1 HUSB @I_1@\n0 @X_1@ _REC\n1 _OF @I_1@\n", output);
        Assert.Equal(["@i-1@ INDI @I_1@", "@f1@ FAM @F1@", "@x.1@ _REC @X_1@"], entries);
    }

    [Theory]
    [InlineData("", "@I1_2@")]
    [InlineData("0 @I1_2@ INDI\n", "@I1_3@")]
    [InlineData("0 @F9@ FAM\n1 WIFE @I1_2@\n", "@I1_3@")]
    public void XrefsThatDifferOnlyInCaseStayApart(string taken, string expected)
    {
        var (output, entries) = ToSeven(
            "0 @i1@ INDI\n1 FAMS @F1@\n0 @I1@ INDI\n1 FAMS @F2@\n0 @F1@ FAM\n1 HUSB @i1@\n0 @F2@ FAM\n1 HUSB @I1@\n" + taken);

        Assert.Equal(
            $"0 {expected} INDI\n1 FAMS @F1@\n0 @I1@ INDI\n1 FAMS @F2@\n0 @F1@ FAM\n1 HUSB {expected}\n0 @F2@ FAM\n1 HUSB @I1@\n" + taken, output);
        Assert.Equal([$"@i1@ INDI {expected}"], entries);
    }

    [Fact]
    public void ARecordNamedVoidIsRenamed()
    {
        var (output, entries) = ToSeven("0 @VOID@ INDI\n1 FAMS @F1@\n0 @F1@ FAM\n1 HUSB @VOID@\n");

        Assert.Equal("0 @VOID_2@ INDI\n1 FAMS @F1@\n0 @F1@ FAM\n1 HUSB @VOID_2@\n", output);
        Assert.Equal(["@VOID@ INDI @VOID_2@"], entries);
    }

    [Fact]
    public void AVoidPointerStaysWhenNoRecordHasThatName()
    {
        const string body = "0 @F1@ FAM\n1 HUSB @VOID@\n";

        var (output, entries) = ToSeven(body);

        Assert.Equal(body, output);
        Assert.Empty(entries);
    }

    [Fact]
    public void ADanglingPointerIsMadeValidToo()
    {
        var (output, entries) = ToSeven("0 @f1@ FAM\n1 HUSB @i1@\n1 WIFE @void@\n1 CHIL @i1@\n0 @I1@ INDI\n");

        Assert.Equal("0 @F1@ FAM\n1 HUSB @I1_2@\n1 WIFE @VOID_2@\n1 CHIL @I1_2@\n0 @I1@ INDI\n", output);

        // The record's entry, then one per xref that only pointers name, at the first of them.
        Assert.Equal(["@f1@ FAM @F1@", "@f1@ FAM.HUSB @I1_2@", "@f1@ FAM.WIFE @VOID_2@"], entries);
    }

    [Fact]
    public void RecordsAreNamedBeforeDanglingPointers()
    {
        var (output, _) = ToSeven("0 @F1@ FAM\n1 HUSB @i-1@\n0 @i.1@ INDI\n");

        Assert.Equal("0 @F1@ FAM\n1 HUSB @I_1_2@\n0 @I_1@ INDI\n", output);
    }

    [Fact]
    public void DuplicateXrefsStayDuplicates()
    {
        var (output, entries) = ToSeven("0 @i1@ INDI\n1 SEX M\n0 @i1@ INDI\n1 SEX F\n0 @F1@ FAM\n1 HUSB @i1@\n");

        Assert.Equal("0 @I1@ INDI\n1 SEX M\n0 @I1@ INDI\n1 SEX F\n0 @F1@ FAM\n1 HUSB @I1@\n", output);
        Assert.Equal(["@i1@ INDI @I1@", "@i1@ INDI @I1@"], entries);
    }

    [Fact]
    public void ValidXrefsNeverChange()
    {
        const string body = "0 @I1@ INDI\n1 FAMS @_F_1@\n0 @_F_1@ FAM\n1 HUSB @I1@\n1 WIFE @GONE@\n0 @9@ INDI\n";

        var (output, entries) = ToSeven(body);

        Assert.Equal(body, output);
        Assert.Empty(entries);
    }

    [Fact]
    public void TextThatLooksLikeAnXrefIsLeftAlone()
    {
        var (output, entries) = ToSeven(
            "0 @i-1@ INDI\n1 NOTE @@i-1@\n1 NOTE See @i-1@ there\n2 CONT @@i-1@\n1 BIRT\n2 DATE @#DJULIAN@ 1 JAN 1700\n1 _DATE @#DGREGORIAN@\n");

        Assert.Contains("1 NOTE @@i-1@\n1 NOTE See @i-1@ there\n2 CONT @@i-1@\n1 BIRT\n2 DATE JULIAN 1 JAN 1700\n", output, StringComparison.Ordinal);
        Assert.Contains("#DGREGORIAN@\n", output, StringComparison.Ordinal);
        Assert.Equal(["@i-1@ INDI @I_1@"], entries);
    }

    [Theory]
    [InlineData("@é1@", "@_1@")]
    [InlineData("@a:b!c@", "@A_B_C@")]
    [InlineData("@I1", "@I1@")]
    public void EveryOtherCharacterBecomesAnUnderscore(string xref, string expected)
    {
        var (output, _) = ToSeven($"0 {xref} INDI\n1 SEX M\n");

        Assert.Equal($"0 {expected} INDI\n1 SEX M\n", output);
    }

    [Fact]
    public void ANameTooLongToShowIsGenerated()
    {
        const string uuid = "@3f2504e0-4f89-11d3-9a0c-0305e82c3301@";
        var (output, entries) = ToSeven(
            "0 @i12345678901234567890@ INDI\n1 FAMS @F1@\n0 @I12345678901234567890@ INDI\n1 FAMS @F1@\n"
                + $"0 {uuid} INDI\n1 FAMC @F1@\n0 @I1@ INDI\n0 @F1@ FAM\n1 HUSB @i12345678901234567890@\n1 WIFE @I12345678901234567890@\n"
                + $"1 CHIL {uuid}\n1 _X @gone-1234567890123456789@\n");

        Assert.Equal(
            "0 @I2@ INDI\n1 FAMS @F1@\n0 @I12345678901234567890@ INDI\n1 FAMS @F1@\n0 @I3@ INDI\n1 FAMC @F1@\n0 @I1@ INDI\n"
                + "0 @F1@ FAM\n1 HUSB @I2@\n1 WIFE @I12345678901234567890@\n1 CHIL @I3@\n1 _X @X1@\n",
            output);

        // An old xref over 22 characters is not shown, as in every diagnostic; the new one always is.
        Assert.Equal([" INDI @I2@", " INDI @I3@", "@F1@ FAM._X @X1@"], entries);

        var document = Read(Write(GedcomVersionConverter.Convert(Read(Head + "0 " + uuid + " INDI\n1 FAMC @F1@\n0 @F1@ FAM\n1 CHIL " + uuid + "\n0 TRLR\n"), GedcomSpecVersion.Gedcom70).Document, GedcomSpecVersion.Gedcom70, out _));
        Assert.DoesNotContain(document.Diagnostics, d => d.Code is GedcomDiagnosticCode.DanglingPointer or GedcomDiagnosticCode.PointerTargetMismatch);
        Assert.Equal("@I1@", Assert.Single(document.Families).Children![0].Xref);
    }

    [Fact]
    public void AnXrefOnASubstructureIsRenamedWithItsPointers()
    {
        var (output, entries) = ToSeven("0 @I1@ INDI\n1 @e-1@ _EV\n1 _REF @e-1@\n");

        Assert.Equal("0 @I1@ INDI\n1 @E_1@ _EV\n1 _REF @E_1@\n", output);
        Assert.Equal(["@I1@ INDI._EV @E_1@"], entries);
    }

    [Fact]
    public void CreatedRecordsAndRenamedXrefsStayApart()
    {
        // The created OBJE is @O1@, so @o1@ cannot have that name.
        var (output, _) = ToSeven("0 @I1@ INDI\n1 OBJE\n2 FILE a.jpg\n3 FORM jpg\n1 OBJE @o1@\n0 @o1@ OBJE\n1 FILE b.jpg\n2 FORM jpg\n");

        Assert.Equal(
            "0 @I1@ INDI\n1 OBJE @O1@\n1 OBJE @O1_2@\n0 @O1_2@ OBJE\n1 FILE b.jpg\n2 FORM image/jpeg\n0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n",
            output);
    }

    [Fact]
    public void ADroppedRecordsNameIsNotReused()
    {
        var (output, entries) = ToSeven("0 @N1@ SUBN\n0 @n1@ INDI\n0 @sn@ SUBN\n");

        Assert.Equal("0 @N1_2@ INDI\n", output);
        Assert.Equal(["@n1@ INDI @N1_2@"], entries);
    }

    [Fact]
    public void RenamesAreTheSameOnEveryRun()
    {
        const string body = "0 @a-1@ INDI\n1 FAMS @F.1@\n0 @a.1@ INDI\n0 @A:1@ INDI\n1 ALIA @a+1@\n";

        var first = ToSeven(body);
        var second = ToSeven(body);

        Assert.Equal("0 @A_1@ INDI\n1 FAMS @F_1@\n0 @A_1_2@ INDI\n0 @A_1_3@ INDI\n1 ALIA @A_1_4@\n", first.Output);
        Assert.Equal(first.Output, second.Output);
        Assert.Equal(first.Entries, second.Entries);
    }

    [Fact]
    public void ManyXrefsWithOneNewNameTakeLinearTime()
    {
        // Every xref of two Chinese characters becomes @__@, and half of the numbered names are taken.
        const int count = 100_000;
        const int taken = count / 2;
        var records = new List<GedcomStructure>();
        for (var i = 0; i < count; i++)
        {
            records.Add(new GedcomStructure { Tag = "INDI", Xref = $"@{(char)(0x4E00 + (i / 10_000))}{(char)(0x4E00 + (i % 10_000))}@" });
        }

        for (var i = 0; i < taken; i++)
        {
            records.Add(new GedcomStructure { Tag = "INDI", Xref = $"@___{i + 2}@" });
        }

        var report = new ConversionReport(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70);
        var rows = XrefRows.Find(new ConversionSession(records, report.From, report.To, default, report))!;
        rows.Run();

        Assert.Equal("@__@", records[0].Xref);
        Assert.Equal($"@___{count + taken}@", records[count - 1].Xref);
        Assert.Equal(count + taken, rows.Probes);
        Assert.Equal(count, report.Entries.Count);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom551)]
    public void OtherConversionsKeepEveryXref(GedcomSpecVersion from, GedcomSpecVersion to)
    {
        var head = from == GedcomSpecVersion.Gedcom70 ? "0 HEAD\n1 GEDC\n2 VERS 7.0\n" : Head;

        var result = GedcomVersionConverter.Convert(Read(head + "0 @i-1@ INDI\n1 FAMS @f1@\n0 @f1@ FAM\n1 HUSB @i-1@\n0 TRLR\n"), to);

        Assert.Equal("@i-1@", Assert.Single(result.Document.Individuals).Xref);
        Assert.Equal("@i-1@", Assert.Single(result.Document.Families).Husband!.Xref);
        Assert.DoesNotContain(result.Report.Entries, e => e.Code == GedcomDiagnosticCode.XrefRenamed);

        // The conversion's internal write is not one the caller asked for.
        Assert.DoesNotContain(result.Report.Diagnostics, d => d.Code == GedcomDiagnosticCode.InvalidXref);
    }

    [Fact]
    public void AGedzipFromFiveFiveOneHasOnlyValidXrefs()
    {
        using var archive = new MemoryStream();

        var result = GedzipAdapter.CreateGedzip(
            Read(Head + "0 @i-1@ INDI\n1 FAMS @VOID@\n1 _X @gone-1@\n0 @VOID@ FAM\n1 HUSB @i-1@\n0 TRLR\n"), new GedcomExportWriter(), archive);

        Assert.DoesNotContain(result.Diagnostics, d => d.Code == GedcomDiagnosticCode.InvalidXref);
        archive.Position = 0;
        using var zip = new System.IO.Compression.ZipArchive(archive);
        using var reader = new StreamReader(zip.GetEntry("gedcom.ged")!.Open(), Encoding.UTF8);
        Assert.Contains(
            "0 @I_1@ INDI\n1 FAMS @VOID_2@\n1 _X @GONE_1@\n0 @VOID_2@ FAM\n1 HUSB @I_1@\n",
            reader.ReadToEnd().ReplaceLineEndings("\n"),
            StringComparison.Ordinal);
    }

    // The converted records as text, without the header and trailer, and each 5010 entry as "xref path new-xref".
    private static (string Output, string[] Entries) ToSeven(string body)
    {
        var (output, result, diagnostics) = ConvertAndWrite(Head + body + "0 TRLR\n", GedcomSpecVersion.Gedcom70);
        Assert.DoesNotContain(diagnostics, d => d.Code == GedcomDiagnosticCode.InvalidXref);
        var renamed = result.Report.Entries.Where(e => e.Code == GedcomDiagnosticCode.XrefRenamed).ToArray();
        Assert.All(renamed, e => Assert.Equal(ConversionAction.Transformed, e.Action));
        var start = output.IndexOf("\n0 ", StringComparison.Ordinal) + 1;
        return (
            output[start..^"0 TRLR\n".Length],
            [.. renamed.Select(e => e.RecordXref + " " + e.TagPath + " " + e.Message[(e.Message.LastIndexOf(' ') + 1)..^1])]);
    }
}
