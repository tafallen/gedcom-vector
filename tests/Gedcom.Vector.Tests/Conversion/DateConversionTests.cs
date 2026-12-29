using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>Dates, times and ages the target version cannot hold (Rulings 10 and 11).</summary>
public class DateConversionTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n";
    private const string Out551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 SUBM @U1@\n1 CHAR UTF-8\n";
    private const string Submitter = "0 @U1@ SUBM\n1 NAME N\n";
    private const string Trailer = "0 TRLR\n";

    public static TheoryData<string, string, string, string, int> Dates551To70 => new()
    {
        { "INT 1 JAN 1900 (about then)", "", "1 JAN 1900", "about then", 5006 },
        { "(sometime)", "", "", "sometime", 5006 },
        { "@#DUNKNOWN@ 5 MAR 1900", "", "", "5 MAR 1900", 5006 },
        { "@#DJULIAN@ 12 MAR 1700", "", "JULIAN 12 MAR 1700", "", 5005 },
        { "ABT @#DHEBREW@ 5 TSH 5600", "", "ABT HEBREW 5 TSH 5600", "", 5005 },
        { "44 B.C.", "", "44 BCE", "", 5005 },
        { "1 jan 1900", "", "1 JAN 1900", "", 5005 },
        { "11 FEB 1699/00", "", "11 FEB 1700", "11 FEB 1699/00", 5005 },
        { "1 JAN 1900", "", "1 JAN 1900", "", 0 },
        { "next Tuesday", "", "", "next Tuesday", 5005 },
    };

    public static TheoryData<string, string, string, string, int> Dates70To551 => new()
    {
        { "1 JAN 1900", "New Year", "INT 1 JAN 1900 (New Year)", "", 5006 },
        { "", "unknown", "(unknown)", "", 5006 },
        { "BET 1900 AND 1910", "census", "BET 1900 AND 1910", "", 5008 },
        { "JULIAN 12 MAR 1700", "", "@#DJULIAN@ 12 MAR 1700", "", 5005 },
        { "GREGORIAN 1 JAN 1900", "", "1 JAN 1900", "", 5005 },
        { "44 BCE", "", "44 B.C.", "", 5005 },
        { "_SHIRE 3 1420", "", "(_SHIRE 3 1420)", "", 5005 },
        { "1900 _AE", "", "(1900 _AE)", "", 5005 },
        { "1 JAN 1900", "", "1 JAN 1900", "", 0 },
    };

    public static TheoryData<string, string, string, string, int> Ages551To70 => new()
    {
        { "CHILD", "", "< 8y", "Child", 5005 },
        { "INFANT", "", "< 1y", "Infant", 5005 },
        { "STILLBORN", "", "0y", "Stillborn", 5005 },
        { "<10y", "", "< 10y", "", 5005 },
        { "10y 3m", "", "10y 3m", "", 0 },
    };

    public static TheoryData<string, string, string, string, int> Ages70To551 => new()
    {
        { "3w", "", "21d", "", 5005 },
        { "1y 2w 3d", "", "1y 17d", "", 5005 },
        { "> 10y", "about", "> 10y", "", 5008 },
        { "< 10y", "", "< 10y", "", 0 },
    };

    [Theory]
    [MemberData(nameof(Dates551To70))]
    public void DateTo70(string date, string phrase, string expectedDate, string expectedPhrase, int code)
    {
        var input = Head551 + Submitter + "0 @I1@ INDI\n1 BIRT\n" + DateLines(date, phrase) + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + Submitter + "0 @I1@ INDI\n1 BIRT\n" + DateLines(expectedDate, expectedPhrase) + Trailer, output);
        AssertCodes(report, code, "INDI.BIRT.DATE");
    }

    [Theory]
    [MemberData(nameof(Dates70To551))]
    public void DateTo551(string date, string phrase, string expectedDate, string expectedPhrase, int code)
    {
        var input = Head70 + Submitter + "0 @I1@ INDI\n1 BIRT\n" + DateLines(date, phrase) + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Equal(Out551 + Submitter + "0 @I1@ INDI\n1 BIRT\n" + DateLines(expectedDate, expectedPhrase) + Trailer, output);
        AssertCodes(report, code, code == 5008 ? "INDI.BIRT.DATE.PHRASE" : "INDI.BIRT.DATE");
    }

    [Theory]
    [MemberData(nameof(Ages551To70))]
    public void AgeTo70(string age, string phrase, string expectedAge, string expectedPhrase, int code)
    {
        var input = Head551 + Submitter + "0 @I1@ INDI\n1 DEAT\n" + AgeLines(age, phrase) + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + Submitter + "0 @I1@ INDI\n1 DEAT\n" + AgeLines(expectedAge, expectedPhrase) + Trailer, output);
        AssertCodes(report, code, "INDI.DEAT.AGE");
    }

    [Theory]
    [MemberData(nameof(Ages70To551))]
    public void AgeTo551(string age, string phrase, string expectedAge, string expectedPhrase, int code)
    {
        var input = Head70 + Submitter + "0 @I1@ INDI\n1 DEAT\n" + AgeLines(age, phrase) + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Equal(Out551 + Submitter + "0 @I1@ INDI\n1 DEAT\n" + AgeLines(expectedAge, expectedPhrase) + Trailer, output);
        AssertCodes(report, code, code == 5008 ? "INDI.DEAT.AGE.PHRASE" : "INDI.DEAT.AGE");
    }

    [Fact]
    public void AnEmptyAgeWithOnlyAPhraseIsRemovedFor551()
    {
        var input = Head70 + Submitter + "0 @I1@ INDI\n1 DEAT\n2 AGE\n3 PHRASE old\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Equal(Out551 + Submitter + "0 @I1@ INDI\n1 DEAT\n" + Trailer, output);
        AssertCodes(report, 5008, "INDI.DEAT.AGE");
    }

    // A spouse with nothing left once its empty age is removed goes with it: 5.5.1 has no bare HUSB of an event.
    [Fact]
    public void ASpouseWhoseOnlyAgeIsRemovedIsRemovedFor551()
    {
        var input = Head70 + Submitter + "0 @F1@ FAM\n1 MARR\n2 HUSB\n3 AGE\n4 PHRASE old\n2 WIFE\n3 AGE 3w\n" + Trailer;

        var (output, result, _) = ConvertAndWrite(input, GedcomSpecVersion.Gedcom551);

        Assert.Equal(Out551 + Submitter + "0 @F1@ FAM\n1 MARR\n2 WIFE\n3 AGE 21d\n" + Trailer, output);
        Assert.Equal(["FAM.MARR.HUSB.AGE", "FAM.MARR.WIFE.AGE"], result.Report.Entries.Select(e => e.TagPath).ToArray());
        Assert.Equal([GedcomDiagnosticCode.ValueNotConvertible, GedcomDiagnosticCode.ValueRewritten], result.Report.Entries.Select(e => e.Code).ToArray());
        Assert.Empty(result.Report.Diagnostics);
    }

    [Fact]
    public void ASpouseAgeKeywordGetsItsPhraseFor70()
    {
        var input = Head551 + Submitter + "0 @F1@ FAM\n1 MARR\n2 WIFE\n3 AGE INFANT\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + Submitter + "0 @F1@ FAM\n1 MARR\n2 WIFE\n3 AGE < 1y\n4 PHRASE Infant\n" + Trailer, output);
        AssertCodes(report, 5005, "FAM.MARR.WIFE.AGE");
    }

    [Fact]
    public void AUtcTimeLosesItsZoneFor551()
    {
        var input = Head70 + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 10:30:00Z\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Equal(Out551 + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 10:30:00\n" + Trailer, output);
        AssertCodes(report, 5005, "INDI.CHAN.DATE.TIME");
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void ATimeValidInBothVersionsIsUnchanged(GedcomSpecVersion target)
    {
        var source = target == GedcomSpecVersion.Gedcom70 ? Head551 : Head70;
        var input = source + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 10:30\n" + Trailer;

        var (output, report) = Convert(input, target);

        Assert.Contains("\n2 DATE 1 JAN 2000\n3 TIME 10:30\n", output, StringComparison.Ordinal);
        Assert.True(report.Entries.Count == 0, Describe(report.Entries));
    }

    // Substructures of a date stay in place when a PHRASE is added after them.
    [Fact]
    public void AnAddedPhraseKeepsTheDateSubstructures()
    {
        var input = Head551 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE INT 1 JAN 1900 (about then)\n3 _X kept\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("\n2 DATE 1 JAN 1900\n3 _X kept\n3 PHRASE about then\n", output, StringComparison.Ordinal);
        AssertCodes(report, 5006, "INDI.BIRT.DATE");
    }

    // A PHRASE the 5.5.1 date already carried (an extension there) takes the new text after its own.
    [Fact]
    public void ADualYearMergesIntoAnExistingPhrase()
    {
        var input = Head551 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE 11 FEB 1699/00\n3 PHRASE old style\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("\n2 DATE 11 FEB 1700\n3 PHRASE old style; 11 FEB 1699/00\n0 TRLR", output, StringComparison.Ordinal);
        AssertCodes(report, 5005, "INDI.BIRT.DATE");
    }

    // A dual year inside an interpreted date: the phrase keeps both the text and the original date.
    [Fact]
    public void ADualYearInAnInterpretedDateMergesBothIntoThePhrase()
    {
        var input = Head551 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE INT 11 FEB 1699/00 (old style)\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("\n2 DATE 11 FEB 1700\n3 PHRASE old style; 11 FEB 1699/00\n", output, StringComparison.Ordinal);
        AssertCodes(report, 5006, "INDI.BIRT.DATE");
    }

    // A PHRASE with substructures is not consumed: the loss sweep reports it with them.
    [Fact]
    public void APhraseWithSubstructuresIsLeftForTheLossSweep()
    {
        var input = Head70 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE 1 JAN 1900\n3 PHRASE New Year\n4 _X kept\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n2 DATE 1 JAN 1900\n0 TRLR", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Equal(GedcomDiagnosticCode.NotInTargetVersion, entry.Code);
        Assert.Equal("INDI.BIRT.DATE.PHRASE", entry.TagPath);
    }

    // A 7.0 date the 5.5.1 form cannot express after a full date: B.C. follows a bare year only.
    [Fact]
    public void ABceDateWithAMonthIsKeptAsAPhraseFor551()
    {
        var input = Head70 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE 15 MAR 44 BCE\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n2 DATE (15 MAR 44 BCE)\n", output, StringComparison.Ordinal);
        AssertCodes(report, 5005, "INDI.BIRT.DATE");
    }

    // An exact date (CHAN.DATE) has no PHRASE in 7.0: the interpreted text has nowhere to go and is reported dropped.
    [Fact]
    public void AnInterpretedExactDateDropsItsPhraseFor70()
    {
        var input = Head551 + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE INT 1 JAN 2000 (new year)\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("\n1 CHAN\n2 DATE 1 JAN 2000\n0 TRLR", output, StringComparison.Ordinal);
        Assert.Equal([GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueNotConvertible], report.Entries.Select(e => e.Code).ToArray());
        Assert.Equal(["INDI.CHAN.DATE", "INDI.CHAN.DATE.PHRASE"], report.Entries.Select(e => e.TagPath).ToArray());
    }

    // A 5.5.1 exact date that is only text has no 7.0 form (DateExact has no PHRASE): it is kept as _DATE, whatever the
    // strategy, as any other value neither version allows. The CHAN, which needs a DATE in 5.5.1 too, gets no other one.
    [Theory]
    [InlineData("(sometime)", DowngradeStrategy.ReportAndDrop)]
    [InlineData("next Tuesday", DowngradeStrategy.ReportAndDrop)]
    [InlineData("next Tuesday", DowngradeStrategy.ReportAndKeepAsExtension)]
    [InlineData("@#DUNKNOWN@ 5 MAR 1900", DowngradeStrategy.ReportAndDrop)]
    public void ATextOnlyExactDateIsKeptAsAnExtensionFor70(string date, DowngradeStrategy strategy)
    {
        var input = Head551.Replace("1 SUBM @U1@\n", "1 SUBM @U1@\n1 DATE " + date + "\n", StringComparison.Ordinal)
            + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE " + date + "\n3 TIME 10:00\n" + Trailer;

        var (output, result, _) = ConvertAndWrite(input, GedcomSpecVersion.Gedcom70, strategy);

        // 7.0 writes a payload's leading @ doubled.
        var written = date.StartsWith('@') ? "@" + date : date;
        Assert.Contains("\n1 _DATE " + written + "\n", output, StringComparison.Ordinal);
        Assert.Contains("\n1 CHAN\n2 _DATE " + written + "\n3 TIME 10:00\n0 TRLR", output, StringComparison.Ordinal);
        Assert.Equal(["HEAD.DATE", "INDI.CHAN.DATE"], result.Report.Entries.Select(e => e.TagPath).ToArray());
        Assert.All(result.Report.Entries, e => Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, e.Code));
        Assert.All(result.Report.Entries, e => Assert.Equal(ConversionAction.KeptAsExtension, e.Action));
        Assert.Empty(result.Report.Diagnostics);

        var (back, backReport) = Convert(output, GedcomSpecVersion.Gedcom551);
        Assert.Contains("\n1 CHAN\n2 _DATE ", back, StringComparison.Ordinal);
        Assert.Empty(backReport.Entries);
    }

    // The same the other way: 5.5.1 has a (date phrase) for an event, not where the date must be exact.
    [Theory]
    [InlineData("sometime", DowngradeStrategy.ReportAndDrop)]
    [InlineData("sometime", DowngradeStrategy.ReportAndKeepAsExtension)]
    [InlineData("(about then)", DowngradeStrategy.ReportAndDrop)]
    public void ATextOnlyExactDateIsKeptAsAnExtensionFor551(string date, DowngradeStrategy strategy)
    {
        var input = Head70 + "1 DATE " + date + "\n1 SOUR APP\n2 DATA D\n3 DATE " + date + "\n" + Submitter
            + "0 @I1@ INDI\n1 BAPL\n2 STAT COMPLETED\n3 DATE " + date + "\n1 CHAN\n2 DATE " + date + "\n3 TIME 10:00\n" + Trailer;

        var (output, result, _) = ConvertAndWrite(input, GedcomSpecVersion.Gedcom551, strategy);

        Assert.Contains("\n1 _DATE " + date + "\n", output, StringComparison.Ordinal);
        Assert.Contains("\n2 DATA D\n3 _DATE " + date + "\n", output, StringComparison.Ordinal);
        Assert.Contains("\n2 STAT COMPLETED\n3 _DATE " + date + "\n", output, StringComparison.Ordinal);
        Assert.Contains("\n1 CHAN\n2 _DATE " + date + "\n3 TIME 10:00\n", output, StringComparison.Ordinal);
        Assert.Equal(
            ["HEAD.DATE", "HEAD.SOUR.DATA.DATE", "INDI.BAPL.STAT.DATE", "INDI.CHAN.DATE"],
            result.Report.Entries.Select(e => e.TagPath).ToArray());
        Assert.All(result.Report.Entries, e => Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, e.Code));
        Assert.All(result.Report.Entries, e => Assert.Equal(ConversionAction.KeptAsExtension, e.Action));

        Assert.Empty(result.Report.Diagnostics);
        var ordinance = Assert.Single(Assert.Single(result.Document.Individuals).LdsOrdinances);
        Assert.Equal(OrdinanceStatus.Completed, ordinance.Status?.Known);
        Assert.Null(ordinance.StatusDate);
        Assert.Equal("_DATE", Assert.Single(ordinance.StatusExtensions).Structure.Tag);

        var (back, backReport) = Convert(output, GedcomSpecVersion.Gedcom70);
        Assert.Contains("\n1 CHAN\n2 _DATE ", back, StringComparison.Ordinal);
        Assert.Empty(backReport.Entries);
    }

    [Theory]
    [InlineData("sometime", "(sometime)", 1)]
    [InlineData("(about then)", "(about then)", 0)]
    public void ATextOnlyDateThatMayBeAPhraseStaysADateFor551(string date, string expected, int entries)
    {
        var (output, report) = Convert(
            Head70 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE " + date + "\n1 BAPL\n2 DATE " + date + "\n" + Trailer, GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 BIRT\n2 DATE " + expected + "\n1 BAPL\n2 DATE " + expected + "\n", output, StringComparison.Ordinal);
        Assert.Equal(2 * entries, report.Entries.Count);
        Assert.All(report.Entries, e => Assert.Equal(GedcomDiagnosticCode.ValueRewritten, e.Code));
    }

    // Ruling 3: under ReportAndKeepAsExtension a value-level loss keeps the lost structure as _ plus its tag.
    [Theory]
    [InlineData(
        "0 @I1@ INDI\n1 BIRT\n2 DATE BET 1900 AND 1910\n3 PHRASE census\n",
        "0 @I1@ INDI\n1 BIRT\n2 DATE BET 1900 AND 1910\n3 _PHRASE census\n",
        "INDI.BIRT.DATE.PHRASE")]
    [InlineData(
        "0 @I1@ INDI\n1 DEAT\n2 AGE > 10y\n3 PHRASE about\n",
        "0 @I1@ INDI\n1 DEAT\n2 AGE > 10y\n3 _PHRASE about\n",
        "INDI.DEAT.AGE.PHRASE")]
    [InlineData(
        "0 @I1@ INDI\n1 DEAT\n2 AGE\n3 PHRASE old\n",
        "0 @I1@ INDI\n1 DEAT\n2 _AGE\n3 PHRASE old\n",
        "INDI.DEAT.AGE")]
    [InlineData(
        "0 @F1@ FAM\n1 MARR\n2 HUSB\n3 AGE\n4 PHRASE old\n",
        "0 @F1@ FAM\n1 MARR\n2 _HUSB\n3 AGE\n4 PHRASE old\n",
        "FAM.MARR.HUSB")]
    [InlineData(
        "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI OTHER\n3 PHRASE Guardian\n0 @F1@ FAM\n1 CHIL @I1@\n",
        "0 @I1@ INDI\n1 FAMC @F1@\n2 _PEDI OTHER\n3 PHRASE Guardian\n0 @F1@ FAM\n1 CHIL @I1@\n",
        "INDI.FAMC.PEDI")]
    public void AValueLossIsKeptAsAnExtensionFor551(string records, string expected, string tagPath)
    {
        var (output, report) = Convert(Head70 + Submitter + records + Trailer, GedcomSpecVersion.Gedcom551, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Equal(Out551 + Submitter + expected + Trailer, output);
        var entry = Assert.Single(report.Entries);
        Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, entry.Code);
        Assert.Equal(ConversionAction.KeptAsExtension, entry.Action);
        Assert.Equal(tagPath, entry.TagPath);
    }

    [Fact]
    public void ARolePhraseIsKeptAsAnExtensionFor551()
    {
        var input = Head70 + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 ROLE FATH\n3 PHRASE Dad\n0 @I2@ INDI\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("\n1 ASSO @I2@\n2 RELA FATH\n3 _PHRASE Dad\n", output, StringComparison.Ordinal);
        Assert.Equal([GedcomDiagnosticCode.KeptAsExtension, GedcomDiagnosticCode.TagRenamed], report.Entries.Select(e => e.Code).ToArray());
        Assert.Equal("INDI.ASSO.ROLE.PHRASE", report.Entries[0].TagPath);
    }

    [Fact]
    public void LostFoneTypeIsKeptAsAnExtensionFor70()
    {
        var input = Head551 + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 FONE c\n3 TYPE pinyin\n4 _X 1\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("\n2 TRAN c\n3 LANG und\n4 _X 1\n3 _TYPE pinyin\n", output, StringComparison.Ordinal);
        Assert.Equal([GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.KeptAsExtension], report.Entries.Select(e => e.Code).ToArray());
        Assert.Equal("INDI.NAME.FONE.TYPE", report.Entries[1].TagPath);
    }

    [Fact]
    public void AnInterpretedExactDateKeepsItsTextAsAnExtensionFor70()
    {
        var input = Head551 + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE INT 1 JAN 2000 (new year)\n" + Trailer;

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("\n1 CHAN\n2 DATE 1 JAN 2000\n3 _PHRASE new year\n0 TRLR", output, StringComparison.Ordinal);
        Assert.Equal([GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.KeptAsExtension], report.Entries.Select(e => e.Code).ToArray());
    }

    // The rows serve every type id whose rule reads a DATE, TIME or AGE payload, found from the registry.
    [Theory]
    [InlineData("DATE SDATE", "date-70", "date-551")]
    [InlineData("TIME", "time-70", "time-551")]
    [InlineData("AGE", "age-70", "age-551")]
    public void RowsCoverEveryTypeIdWithTheTag(string tags, string rowTo70, string rowTo551)
    {
        var tagSet = tags.Split(' ');
        var typeIds = MappingRegistry.Maps
            .SelectMany(m => m.Rules)
            .Where(r => tagSet.Contains(r.Tag))
            .Select(r => r.TypeId)
            .ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(typeIds);
        foreach (var rowId in new[] { rowTo70, rowTo551 })
        {
            var row = Assert.Single(ConversionTable.Rows, r => r.Id == rowId);
            Assert.Equal(typeIds.Order(StringComparer.Ordinal), row.SourceTypeIds.Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void DateRowsCoverEveryTypeIdTheDateMapReads()
    {
        var row = Assert.Single(ConversionTable.Rows, r => r.Id == "date-551");

        Assert.Equal(CommonMaps.DatePartsMap.ServedTypeIds.Order(StringComparer.Ordinal), row.SourceTypeIds.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ReportEntriesCarryNoPayload()
    {
        var input = Head551 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE INT 1 JAN 1900 (secretphrase)\n1 DEAT\n2 AGE CHILD\n" + Trailer;

        var (_, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Equal(2, report.Entries.Count);
        Assert.All(report.Entries, e => Assert.DoesNotContain("secretphrase", e.Message, StringComparison.Ordinal));
        Assert.All(report.Entries, e => Assert.DoesNotContain("1900", e.Message, StringComparison.Ordinal));
    }

    private static string DateLines(string date, string phrase) =>
        (date.Length == 0 ? "2 DATE\n" : "2 DATE " + date + "\n") + (phrase.Length == 0 ? "" : "3 PHRASE " + phrase + "\n");

    private static string AgeLines(string age, string phrase) =>
        (age.Length == 0 ? "2 AGE\n" : "2 AGE " + age + "\n") + (phrase.Length == 0 ? "" : "3 PHRASE " + phrase + "\n");

    private static void AssertCodes(ConversionReport report, int code, string tagPath)
    {
        if (code == 0)
        {
            Assert.True(report.Entries.Count == 0, Describe(report.Entries));
            return;
        }

        var entry = Assert.Single(report.Entries);
        Assert.Equal((GedcomDiagnosticCode)code, entry.Code);
        Assert.Equal(tagPath, entry.TagPath);
    }
}
