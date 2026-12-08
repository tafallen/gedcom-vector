using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>4007: xrefs that GEDCOM 7.0 does not allow, in a document written in its own version.</summary>
public class InvalidXrefTests
{
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";

    [Fact]
    public void AnInvalidXrefInA70DocumentIsReported()
    {
        const string text = Head70
            + "1 SUBM @u1@\n0 @u1@ SUBM\n1 NAME N\n0 @i-1@ INDI\n1 FAMS @F1@\n1 _X\n2 _LINK @i-1@\n"
            + "0 @F1@ FAM\n1 HUSB @i-1@\n1 WIFE @VOID@\n0 @r-1@ _REC\n1 _OF @s-1@\n0 @VOID@ INDI\n0 TRLR\n";

        var output = Write(Read(text), GedcomSpecVersion.Gedcom70, out var diagnostics);

        Assert.Equal(text, output);
        Assert.All(diagnostics, d => Assert.Equal(GedcomDiagnosticCode.InvalidXref, d.Code));
        Assert.All(diagnostics, d => Assert.DoesNotContain("@", d.Message, StringComparison.Ordinal));
        Assert.Equal(
            [
                "@u1@ SUBM", "@i-1@ INDI", "@i-1@ INDI._X._LINK", "@F1@ FAM.HUSB", "@r-1@ _REC", "@r-1@ _REC._OF", "@VOID@ INDI",
                " HEAD.SUBM",
            ],
            diagnostics.Select(d => d.RecordXref + " " + d.TagPath));
    }

    [Fact]
    public void AnXrefThatIsNotPointerShapedIsReportedOnce()
    {
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom70 };
        document.Individuals.Add(new Individual { Xref = "@I1" });
        document.Families.Add(new Family { Xref = "@F1@", Husband = new IndividualReference { Xref = "some text" } });

        Write(document, GedcomSpecVersion.Gedcom70, out var diagnostics);

        Assert.Equal(
            ["FAM.HUSB PointerFlagOnText", "INDI InvalidXref"],
            diagnostics.Where(d => d.Code != GedcomDiagnosticCode.HeaderValueRewritten).Select(d => d.TagPath + " " + d.Code));
    }

    [Fact]
    public void FiveFiveOneAllowsThem()
    {
        const string body = "0 @i-1@ INDI\n1 _LINK @i-1@\n";

        Write(Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n" + body + "0 TRLR\n"), GedcomSpecVersion.Gedcom551, out var written);
        Write(Read(Head70 + body + "0 TRLR\n"), GedcomSpecVersion.Gedcom551, out var converted);

        Assert.DoesNotContain(written.Concat(converted), d => d.Code == GedcomDiagnosticCode.InvalidXref);
    }
}
