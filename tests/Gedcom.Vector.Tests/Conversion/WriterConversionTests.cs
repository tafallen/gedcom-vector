using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

public class WriterConversionTests
{
    private const string CropInput70 =
        "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n"
        + "0 @I1@ INDI\n1 OBJE @O1@\n2 CROP\n3 TOP 1\n"
        + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n";

    private static bool IsConversionCode(GedcomDiagnostic d) => (int)d.Code >= 3000 && (int)d.Code < 4000;

    [Fact]
    public void WritingInTheOtherVersionConvertsAndReturnsTheReport()
    {
        var source = Read(SpecFixture.Build(GedcomSpecVersion.Gedcom551));

        var text = GedcomDocumentWriter.WriteToString(
            source,
            new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70, LineEnding = GedcomLineEnding.Lf },
            out var result);

        Assert.NotNull(result.Conversion);
        Assert.Equal(GedcomSpecVersion.Gedcom70, result.Conversion.To);
        Assert.Equal(GedcomSpecVersion.Gedcom551, result.Conversion.From);
        var reread = Read(text);
        Assert.Equal(GedcomSpecVersion.Gedcom70, reread.SourceVersion);
        Assert.DoesNotContain(reread.Diagnostics, IsConversionCode);
        Assert.DoesNotContain(result.Diagnostics, IsConversionCode);
        Assert.Equal(GedcomSpecVersion.Gedcom551, source.SourceVersion);

        using var stream = new MemoryStream();
        var streamResult = GedcomDocumentWriter.Write(source, stream, new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70 });
        Assert.Equal(GedcomSpecVersion.Gedcom70, streamResult.Conversion?.To);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void WritingInTheSameVersionHasNoConversion(GedcomSpecVersion version)
    {
        var source = Read(SpecFixture.Build(version));
        var lf = new GedcomWriteOptions { LineEnding = GedcomLineEnding.Lf };
        var explicitSame = new GedcomWriteOptions { TargetVersion = version, LineEnding = GedcomLineEnding.Lf };

        var implicitText = GedcomDocumentWriter.WriteToString(source, lf, out var implicitResult);
        var explicitText = GedcomDocumentWriter.WriteToString(source, explicitSame, out var explicitResult);

        Assert.Null(implicitResult.Conversion);
        Assert.Null(explicitResult.Conversion);
        Assert.Equal(implicitText, explicitText);
        Assert.Equal(implicitText, Write(Read(implicitText), version, out _));
    }

    [Fact]
    public void ConvertingTwiceChangesNothing()
    {
        var source = Read(SpecFixture.Build(GedcomSpecVersion.Gedcom551));

        var first = GedcomVersionConverter.Convert(source, GedcomSpecVersion.Gedcom70);
        var second = GedcomVersionConverter.Convert(first.Document, GedcomSpecVersion.Gedcom70);

        var differences = GedcomDocumentComparer.Compare(first.Document, second.Document);
        Assert.True(differences.Count == 0, GedcomDocumentComparer.Describe(differences));
        Assert.True(second.Report.Entries.Count == 0, Describe(second.Report.Entries));
    }

    [Fact]
    public void TheStrategyOptionReachesTheConverter()
    {
        var source = Read(CropInput70);

        var text = GedcomDocumentWriter.WriteToString(
            source,
            new GedcomWriteOptions
            {
                TargetVersion = GedcomSpecVersion.Gedcom551,
                LineEnding = GedcomLineEnding.Lf,
                DowngradeStrategy = DowngradeStrategy.ReportAndKeepAsExtension,
            },
            out var result);

        Assert.Contains("2 _CROP\n3 TOP 1\n", text, StringComparison.Ordinal);
        Assert.Equal(ConversionAction.KeptAsExtension, Assert.Single(result.Conversion!.Entries).Action);

        var dropped = GedcomDocumentWriter.WriteToString(
            source,
            new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom551, LineEnding = GedcomLineEnding.Lf },
            out var droppedResult);
        Assert.DoesNotContain("CROP", dropped, StringComparison.Ordinal);
        Assert.Equal(ConversionAction.Dropped, Assert.Single(droppedResult.Conversion!.Entries).Action);
    }
}
