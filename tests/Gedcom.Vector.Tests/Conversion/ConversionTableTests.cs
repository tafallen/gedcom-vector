using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

public class ConversionTableTests
{
    /// <summary>One worked example per conversion row: input text, target, expected output text and report codes.</summary>
    internal sealed record ConversionCase(string RowId, string Input, GedcomSpecVersion Target, string Expected, GedcomDiagnosticCode[] Codes);

    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";
    private const string Out551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n";
    private const string Submitter = "0 @U1@ SUBM\n1 NAME N\n";

    private static readonly ConversionCase[] Cases =
    [
        new(
            "header-version-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 TRLR\n",
            []),
        new(
            "header-version-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            []),

        // HEAD.CHAR and its VERS are implied by 7.0 (UTF-8 only): removed with no entry.
        new(
            "head-char-70",
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n2 VERS 1.0\n1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            []),

        // GEDC.FORM LINEAGE-LINKED is implied by 7.0: removed with no entry; another form is dropped and reported.
        new(
            "gedc-form-70",
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM Lineage-Linked\n1 CHAR UTF-8\n1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            []),
        new(
            "gedc-form-70",
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM EVENT-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.NotInTargetVersion]),

        // 5.5.1 requires GEDC.FORM: added when absent, with no entry.
        new(
            "gedc-form-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 TRLR\n",
            []),

        new(
            "head-lang-70",
            Head551 + "1 SUBM @U1@\n1 LANG English\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n1 LANG en\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "head-lang-70",
            Head551 + "1 SUBM @U1@\n1 LANG Klingon\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueNotConvertible]),
        new(
            "head-lang-551",
            Head70 + "1 SUBM @U1@\n1 LANG en\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n1 LANG English\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "head-lang-551",
            Head70 + "1 SUBM @U1@\n1 LANG en-GB\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n1 LANG English\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "head-lang-551",
            Head70 + "1 SUBM @U1@\n1 LANG tlh\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueNotConvertible]),

        new(
            "subm-lang-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "1 LANG German\n1 LANG Klingon\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "1 LANG de\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueNotConvertible]),
        new(
            "subm-lang-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "1 LANG de-AT\n1 LANG tlh\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "1 LANG German\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueNotConvertible]),

        // Ruling 9: 5.5.1 requires a submitter.
        new(
            "subm-missing-551",
            Head70 + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n0 @U1@ SUBM\n1 NAME Unknown\n0 TRLR\n",
            [GedcomDiagnosticCode.RecordCreated]),
        new(
            "subm-missing-551",
            Head70 + "0 @U1@ INDI\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U2@\n1 CHAR UTF-8\n0 @U1@ INDI\n0 @U2@ SUBM\n1 NAME Unknown\n0 TRLR\n",
            [GedcomDiagnosticCode.RecordCreated]),
    ];

    public static TheoryData<string> RowIds()
    {
        var data = new TheoryData<string>();
        foreach (var id in ConversionTable.Rows.Select(r => r.Id))
        {
            data.Add(id);
        }

        return data;
    }

    [Fact]
    public void EveryRowHasACase()
    {
        var rowIds = ConversionTable.Rows.Select(r => r.Id).ToList();
        var caseIds = Cases.Select(c => c.RowId).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(rowIds.Count, rowIds.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(rowIds.Order(StringComparer.Ordinal), caseIds.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryRowIdNamesItsTarget()
    {
        foreach (var row in ConversionTable.Rows)
        {
            var suffix = row.Target == GedcomSpecVersion.Gedcom70 ? "-70" : "-551";
            Assert.True(row.Id.EndsWith(suffix, StringComparison.Ordinal), row.Id);
        }
    }

    [Fact]
    public void EachSourceTypeAndTargetHasAtMostOneRow()
    {
        var duplicates = ConversionTable.Rows
            .GroupBy(r => (r.SourceTypeId, r.Target))
            .Where(g => g.Count() > 1)
            .Select(g => g.Key.SourceTypeId + " " + g.Key.Target)
            .ToList();

        Assert.True(duplicates.Count == 0, string.Join(", ", duplicates));
    }

    [Theory]
    [MemberData(nameof(RowIds))]
    public void RowConvertsItsCase(string rowId)
    {
        var cases = Cases.Where(c => c.RowId == rowId).ToList();
        Assert.NotEmpty(cases);
        foreach (var conversionCase in cases)
        {
            var (output, result, writeDiagnostics) = ConvertAndWrite(conversionCase.Input, conversionCase.Target);

            Assert.Equal(conversionCase.Expected, output);
            Assert.Equal(conversionCase.Codes, result.Report.Entries.Select(e => e.Code).ToArray());

            // The converted document already names the target version: the target write rewrites no GEDC.VERS.
            Assert.DoesNotContain(writeDiagnostics, d => d.Code == GedcomDiagnosticCode.HeaderValueRewritten && d.TagPath == "HEAD.GEDC.VERS");
        }
    }
}
