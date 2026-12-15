using Gedcom.Vector.Diagnostics;
using Xunit;

namespace Gedcom.Vector.Tests.Diagnostics;

public class DiagnosticSeverityTableTests
{
    private static readonly Dictionary<GedcomDiagnosticCode, GedcomDiagnosticSeverity> Documented = new()
    {
        [GedcomDiagnosticCode.BlankLinesIgnored] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.LeadingWhitespace] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.LineWithoutLevel] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.LineWithoutLevelUnplaced] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.MissingTag] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.InvalidTag] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.MalformedXref] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.XrefOnSubstructure] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.LevelSkipped] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.ContinuationMisplaced] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.ContinuationAfterChildren] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.LineTooLong] = GedcomDiagnosticSeverity.Error,
        [GedcomDiagnosticCode.ExtraDelimiter] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.MissingHeader] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.UnknownVersion] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.NonUtf8Encoding] = GedcomDiagnosticSeverity.Error,
        [GedcomDiagnosticCode.MissingTrailer] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.RecordAfterTrailer] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.FileTooLarge] = GedcomDiagnosticSeverity.Error,
        [GedcomDiagnosticCode.UndecodableText] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.UnmodelledStandardTag] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.CardinalityExceeded] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.UnexpectedSubstructure] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.UnknownEnumValue] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.InvalidPayload] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.DanglingPointer] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.PointerTargetMismatch] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.DuplicateXref] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.MissingRecordXref] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.RepeatedBeyondCardinality] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.UnparsedDate] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.UnparsedTime] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.UnparsedAge] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.ValueNotValidHere] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.DateNotSortable] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.MisplacedMediaValue] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.NestingTooDeep] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.HeaderValueRewritten] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.NotWrittenInVersion] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.PointerFlagOnText] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.LineLengthExceeded] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.ContentNotWritable] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.RepeatedHeaderOrTrailer] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.InvalidXref] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.NotInTargetVersion] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.KeptAsExtension] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.RecordCreated] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.IdentifierConverted] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.ValueRewritten] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.PhraseMerged] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.TagRenamed] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.ValueNotConvertible] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.VoidPointerDropped] = GedcomDiagnosticSeverity.Warning,
        [GedcomDiagnosticCode.XrefRenamed] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.TypeAdded] = GedcomDiagnosticSeverity.Info,
        [GedcomDiagnosticCode.DiagnosticsTruncated] = GedcomDiagnosticSeverity.Warning,
    };

    [Fact]
    public void FileTooLargeIsAnError()
    {
        Assert.Equal(GedcomDiagnosticSeverity.Error, new DiagnosticBag(1).Add(GedcomDiagnosticCode.FileTooLarge).Severity);
        Assert.Equal(2006, (int)GedcomDiagnosticCode.FileTooLarge);
    }

    [Fact]
    public void EveryCodeHasTheDocumentedSeverity()
    {
        foreach (var code in Enum.GetValues<GedcomDiagnosticCode>())
        {
            Assert.True(Documented.TryGetValue(code, out var expected), "Code missing from the severity table: " + code);
            Assert.Equal(expected, new DiagnosticBag(1).Add(code).Severity);
        }

        Assert.Equal(Enum.GetValues<GedcomDiagnosticCode>().Length, Documented.Count);
    }

    [Fact]
    public void NullTagRendersAsQuestionMark()
    {
        var withTag = new DiagnosticBag(1).Add(GedcomDiagnosticCode.InvalidTag, tag: null);
        var continuation = new DiagnosticBag(1).Add(GedcomDiagnosticCode.ContinuationMisplaced, tag: null);

        Assert.Equal("The tag ? is not a valid GEDCOM tag.", withTag.Message);
        Assert.Contains("continuation tag ? is misplaced", continuation.Message, StringComparison.Ordinal);
    }
}
