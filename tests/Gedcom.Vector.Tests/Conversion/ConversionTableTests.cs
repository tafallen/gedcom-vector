using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

public class ConversionTableTests
{
    /// <summary>One worked example per conversion row: input text, target, expected output text and report codes.</summary>
    internal sealed record ConversionCase(string RowId, string Input, GedcomSpecVersion Target, string Expected, GedcomDiagnosticCode[] Codes);

    private static readonly ConversionCase[] Cases =
    [
        new(
            "header-version",
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 SUBM @U1@\n1 CHAR UTF-8\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n",
            []),
        new(
            "header-version",
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n",
            [GedcomDiagnosticCode.NotInTargetVersion, GedcomDiagnosticCode.NotInTargetVersion]),
    ];

    public static TheoryData<string> RowIds()
    {
        var data = new TheoryData<string>();
        foreach (var id in ConversionTable.Rows.Select(r => r.Id).Distinct(StringComparer.Ordinal))
        {
            data.Add(id);
        }

        return data;
    }

    [Fact]
    public void EveryRowHasACase()
    {
        var rowIds = ConversionTable.Rows.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        var caseIds = Cases.Select(c => c.RowId).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(rowIds.Order(StringComparer.Ordinal), caseIds.Order(StringComparer.Ordinal));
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
