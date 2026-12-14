using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// Text as the value of an event or ordinance, which neither version allows, in a conversion to 7.0: it becomes a
/// <c>NOTE</c> of the event.
/// </summary>
public class EventTextConversionTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";
    private const string Terms = "https://gedcom.io/terms/v7/";

    [Theory]
    [InlineData("0 @F1@ FAM\n1 MARR Civil\n2 DATE 1900\n2 NOTE One\n", "0 @F1@ FAM\n1 MARR\n2 DATE 1900\n2 NOTE One\n2 NOTE Civil\n", "FAM.MARR")]
    [InlineData("0 @I1@ INDI\n1 BIRT at home\n2 CONT in bed\n", "0 @I1@ INDI\n1 BIRT\n2 NOTE at home\n3 CONT in bed\n", "INDI.BIRT")]
    [InlineData("0 @I1@ INDI\n1 DEAT N\n", "0 @I1@ INDI\n1 DEAT\n2 NOTE N\n", "INDI.DEAT")]
    [InlineData("0 @I1@ INDI\n1 CENS @@home\n", "0 @I1@ INDI\n1 CENS\n2 NOTE @@home\n", "INDI.CENS")]
    [InlineData("0 @I1@ INDI\n1 CONL text\n2 DATE 1 JAN 1980\n", "0 @I1@ INDI\n1 CONL\n2 DATE 1 JAN 1980\n2 NOTE text\n", "INDI.CONL")]
    [InlineData("0 @I1@ INDI\n1 INIL text\n", "0 @I1@ INDI\n1 INIL\n2 NOTE text\n", "INDI.INIL")]
    [InlineData("0 @F1@ FAM\n1 SLGS Y\n", "0 @F1@ FAM\n1 SLGS\n2 NOTE Y\n", "FAM.SLGS")]
    [InlineData("0 @I1@ INDI\n1 DEAT y\n", "0 @I1@ INDI\n1 DEAT Y\n", "INDI.DEAT")]
    public void TheTextBecomesANote(string input, string expected, string path)
    {
        var (output, report) = Convert(Head551 + input + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + expected + "0 TRLR\n", output);
        var entry = Assert.Single(report.Entries);
        Assert.Equal((path, GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed), (entry.TagPath, entry.Code, entry.Action));
        Assert.Empty(report.Diagnostics);
    }

    [Theory]
    [InlineData("0 @I1@ INDI\n1 BIRT Y\n1 DEAT\n")]
    [InlineData("0 @I1@ INDI\n1 EVEN text\n2 TYPE t\n1 OCCU Baker\n1 RESI text\n")]
    [InlineData("0 @F1@ FAM\n1 EVEN text\n2 TYPE t\n1 BAPL\n")]
    public void AValueThatSevenAllowsStays(string input)
    {
        // The last BAPL is under a family, where no version has it.
        var (output, report) = Convert(Head551 + input + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + input.Replace("1 BAPL", "1 _BAPL", StringComparison.Ordinal) + "0 TRLR\n", output);
        Assert.DoesNotContain(report.Entries, e => e.Code == GedcomDiagnosticCode.ValueRewritten);
    }

    [Fact]
    public void APointerAsTheValueIsNotText()
    {
        var (output, _) = Convert(Head551 + "0 @I1@ INDI\n1 BIRT @I1@\n1 CONL @I1@\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Contains("\n1 _BIRT @I1@\n1 _CONL @I1@\n", output, StringComparison.Ordinal);
    }

    [Fact]
    public void AConversionToFiveFiveOneLeavesTheTextOfAnEvent()
    {
        var (output, report) = Convert(Head70 + "0 @I1@ INDI\n1 BIRT text\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 BIRT text\n", output, StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

    // The row serves exactly the events of the 7.0 payload table that take Y, and the ordinances.
    [Fact]
    public void TheRowServesEveryEventAndOrdinance()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "spec", "gedcom70", "payloads.tsv");
        var events = File.ReadAllLines(path)
            .Select(static line => line.Split('\t'))
            .Where(static columns => columns.Length == 2 && columns[1] == "Y|<NULL>")
            .Select(static columns => columns[0][Terms.Length..]);
        string[] ordinances = ["BAPL", "CONL", "ENDL", "INIL", "SLGC", "SLGS"];

        Assert.Equal(events.Concat(ordinances).Order(StringComparer.Ordinal), ConversionTable.Rows.Single(r => r.Id == "event-text-70").SourceTypeIds.Order(StringComparer.Ordinal));
        Assert.All(ordinances, o => Assert.Contains(MappingRegistry.Maps.SelectMany(m => m.Rules), r => r.TypeId == o && r.Pointer == PointerShape.Empty));
    }
}
