using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// A generic event, a fact or an identity number with no <c>TYPE</c>, which 5.5.1 allows and 7.0 does not, in a
/// conversion to 7.0: a <c>TYPE</c> is added, from the text of an <c>EVEN</c> when it has some.
/// </summary>
public class RequiredTypeConversionTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";
    private const string Terms = "https://gedcom.io/terms/v7/";

    [Theory]
    [InlineData("0 @I1@ INDI\n1 EVEN\n2 DATE 1900\n", "0 @I1@ INDI\n1 EVEN\n2 TYPE Event\n2 DATE 1900\n", "INDI.EVEN")]
    [InlineData("0 @I1@ INDI\n1 EVEN Census\n2 DATE 1900\n", "0 @I1@ INDI\n1 EVEN\n2 TYPE Census\n2 DATE 1900\n", "INDI.EVEN")]
    [InlineData("0 @F1@ FAM\n1 EVEN  Banns \n", "0 @F1@ FAM\n1 EVEN\n2 TYPE Banns\n", "FAM.EVEN")]
    [InlineData("0 @F1@ FAM\n1 EVEN Y\n", "0 @F1@ FAM\n1 EVEN Y\n2 TYPE Event\n", "FAM.EVEN")]
    [InlineData("0 @I1@ INDI\n1 EVEN one\n2 CONT two\n", "0 @I1@ INDI\n1 EVEN one\n2 CONT two\n2 TYPE Event\n", "INDI.EVEN")]
    [InlineData("0 @I1@ INDI\n1 EVEN Census\n2 TYPE\n", "0 @I1@ INDI\n1 EVEN\n2 TYPE Census\n", "INDI.EVEN")]
    [InlineData("0 @I1@ INDI\n1 FACT Brown eyes\n", "0 @I1@ INDI\n1 FACT Brown eyes\n2 TYPE Fact\n", "INDI.FACT")]
    [InlineData("0 @I1@ INDI\n1 IDNO 12345\n", "0 @I1@ INDI\n1 IDNO 12345\n2 TYPE Identifier\n", "INDI.IDNO")]
    public void ATypeIsAdded(string input, string expected, string path)
    {
        var (output, report) = Convert(Head551 + input + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + expected + "0 TRLR\n", output);
        var entry = Assert.Single(report.Entries);
        Assert.Equal((path, GedcomDiagnosticCode.TypeAdded, ConversionAction.Transformed), (entry.TagPath, entry.Code, entry.Action));
        Assert.Empty(report.Diagnostics);
    }

    [Theory]
    [InlineData("0 @I1@ INDI\n1 EVEN Census\n2 TYPE Count\n")]
    [InlineData("0 @I1@ INDI\n1 FACT Brown eyes\n2 TYPE Eyes\n1 IDNO 12345\n2 TYPE Passport\n")]
    public void AnEventWithATypeStays(string input)
    {
        var (output, report) = Convert(Head551 + input + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + input + "0 TRLR\n", output);
        Assert.Empty(report.Entries);
    }

    [Fact]
    public void AConversionToFiveFiveOneAddsNoType()
    {
        var (output, report) = Convert(Head70 + "0 @I1@ INDI\n1 EVEN\n2 DATE 1900\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 EVEN\n2 DATE 1900\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain(report.Entries, e => e.Code == GedcomDiagnosticCode.TypeAdded);
    }

    // The row serves exactly the 7.0 structures that require a TYPE.
    [Fact]
    public void TheRowServesEveryStructureThatRequiresAType()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "spec", "gedcom70", "cardinalities.tsv");
        var required = File.ReadAllLines(path)
            .Select(static line => line.Split('\t'))
            .Where(static columns => columns.Length == 3 && columns[1] == Terms + "TYPE" && columns[2].StartsWith("{1:", StringComparison.Ordinal))
            .Select(static columns => columns[0][Terms.Length..]);

        Assert.Equal(required.Order(StringComparer.Ordinal), ConversionTable.Rows.Single(r => r.Id == "type-required-70").SourceTypeIds.Order(StringComparer.Ordinal));
    }
}
