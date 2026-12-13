using System.Globalization;
using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>A conversion raises diagnostics in four steps; its report has one cap and one truncation entry for all of them.</summary>
public class ReportDiagnosticsCapTests
{
    private const int Cap = 10_000;

    private const string Media = "0 @O1@ OBJE\n1 FORM jpg\n2 MEDI photo\n3 PHRASE print\n1 FILE a.jpg\n";

    private const string RepeatedHeader = "0 HEAD x\n";

    private static string Repeat(string text, int count) => new StringBuilder(text.Length * count).Insert(0, text, count).ToString();

    private static ConversionReport Convert(string body)
    {
        var text = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n" + body + "0 TRLR\n";
        return GedcomVersionConverter.Convert(ConversionTestHelper.Read(text), GedcomSpecVersion.Gedcom70).Report;
    }

    private static void AssertTruncatedOnce(ConversionReport report, int suppressed)
    {
        Assert.Equal(Cap + 1, report.Diagnostics.Count);
        var entry = Assert.Single(report.Diagnostics, d => d.Code == GedcomDiagnosticCode.DiagnosticsTruncated);
        Assert.Same(entry, report.Diagnostics[^1]);
        Assert.Contains(" " + suppressed.ToString(CultureInfo.InvariantCulture) + " ", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRowsAndTheMappingShareOneCap()
    {
        const int each = Cap + 1;

        var report = Convert("0 @F1@ FAM\n" + Repeat("1 CHIL @I9@\n", each) + Repeat(Media, each));

        AssertTruncatedOnce(report, (2 * each) - Cap + DuplicateRecords(each));
        Assert.Equal(GedcomDiagnosticCode.MisplacedMediaValue, report.Diagnostics[0].Code);
    }

    // The mapping also reports each record that repeats an xref.
    private static int DuplicateRecords(int records) => records - 1;

    [Fact]
    public void TheInternalWriteSharesTheCap()
    {
        var report = Convert(Repeat(RepeatedHeader, Cap - 4) + "0 @F1@ FAM\n" + Repeat("1 CHIL @I9@\n", 10));

        Assert.Equal(GedcomDiagnosticCode.RepeatedHeaderOrTrailer, report.Diagnostics[0].Code);
        Assert.Contains(report.Diagnostics, d => d.Code == GedcomDiagnosticCode.DanglingPointer);
        AssertTruncatedOnce(report, 6);
    }

    // What the report leaves out on purpose neither takes room in it nor counts as suppressed.
    [Fact]
    public void LinesTheInternalWriteCannotFoldTakeNoRoom()
    {
        // A value is never cut beside a space.
        var value = "a" + new string(' ', 300) + "b";

        var report = Convert("0 @F1@ FAM\n1 CHIL @I9@\n" + Repeat("1 _LONG " + value + "\n", Cap + 1));

        Assert.Equal([GedcomDiagnosticCode.DanglingPointer], report.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void ReadingTheDiagnosticsWhileTheyGrowLeavesOneEntry()
    {
        var report = new ConversionReport(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70);
        var view = report.Diagnostics;
        for (var i = 0; i < Cap + 3; i++)
        {
            report.DiagnosticBag.Add(GedcomDiagnosticCode.InvalidPayload);
            _ = report.Diagnostics.Count;
        }

        Assert.Same(view, report.Diagnostics);
        Assert.False(view is List<GedcomDiagnostic>);
        AssertTruncatedOnce(report, 3);
    }
}
