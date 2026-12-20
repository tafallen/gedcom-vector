using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Gedcom.Vector.Tests.Parsing;
using Xunit;
using Expected = (Gedcom.Vector.Diagnostics.GedcomDiagnosticCode Code, Gedcom.Vector.Diagnostics.GedcomDiagnosticSeverity Severity, string Message, int? Line, string? RecordXref, string? TagPath);

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>
/// The pending pointer and value check queues (2.1 Plan 4) are packed: each entry keeps an id into a per-read table of
/// diagnostic contexts in place of the tag, record xref and path. The diagnostics they raise are unchanged: the same
/// items, in the same order, with the same line, record xref and path, at and past the cap.
/// </summary>
public class PackedQueueTests
{
    private const string Head551 = "0 HEAD\n1 SOUR TEST\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";

    // Dangling and mismatched pointers in several records, consecutive ones sharing a tag and path, between warnings
    // raised while mapping, so the cap is reached both before and after pointers are queued.
    private const string Pointers =
        Head551
        + "0 @I1@ INDI\n1 NAME A /B/\n1 SEX Q\n1 FAMC @F9@\n1 FAMS @F1@\n1 FAMS @I2@\n1 SOUR @S9@\n1 BIRT\n2 DATE 1 JAN 1900\n2 SOUR @S8@\n"
        + "0 @I2@ INDI\n1 SEX Q\n1 FAMC @F1@\n1 FAMC @X1@\n1 ASSO @F1@\n2 RELA Friend\n1 NOTE @N9@\n"
        + "0 @F1@ FAM\n1 HUSB @I1@\n1 WIFE @F1@\n1 CHIL @I3@\n1 CHIL @I4@\n1 CHIL @I5@\n"
        + "0 @S1@ SOUR\n1 REPO @R9@\n1 FOO x\n"
        + "0 @I3X@ INDI\n1 FAMC @F1@\n1 FAMS @S1@\n"
        + "0 TRLR\n";

    // Unparsed dates, times and ages, and dates against their position rules, between other warnings.
    private const string Values551 =
        Head551 + "1 DATE 1 JAN 2000\n2 TIME 25:99\n"
        + "0 @I1@ INDI\n1 BIRT\n2 DATE not a date\n2 AGE xyz\n1 SEX Q\n1 DEAT\n2 DATE 1 FOO 1900\n"
        + "0 @I2@ INDI\n1 FOO x\n1 BIRT\n2 DATE ABT\n1 DEAT\n2 DATE 1900?\n2 AGE >\n"
        + "0 @F1@ FAM\n1 MARR\n2 DATE 31 FEB 1900 x\n2 HUSB\n3 AGE old\n"
        + "0 TRLR\n";

    private const string Values70 =
        "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 DATE ABT 2000\n2 TIME 9 o'clock\n"
        + "0 @I1@ INDI\n1 NO MARR\n2 DATE 1 JAN 1900\n1 BIRT\n2 DATE bad\n2 AGE 3q\n1 SEX Q\n"
        + "0 @I2@ INDI\n1 CHAN\n2 DATE ABT 1900\n1 DEAT\n2 DATE 1 JAN 1900\n3 TIME 99:00\n"
        + "0 @S1@ SOUR\n1 DATA\n2 EVEN BIRT\n3 DATE 1 JAN 1900\n1 FOO x\n"
        + "0 TRLR\n";

    // The expectations below were taken from the code before the queues were packed. Full and OnAccess give the same.
    private static readonly Expected[] PointersAtTwo =
    [
        (GedcomDiagnosticCode.UnknownEnumValue, GedcomDiagnosticSeverity.Warning, "SEX has a value outside its enumeration; the value was kept as written.", 9, "@I1@", "INDI.SEX"),
        (GedcomDiagnosticCode.UnknownEnumValue, GedcomDiagnosticSeverity.Warning, "SEX has a value outside its enumeration; the value was kept as written.", 18, "@I2@", "INDI.SEX"),
        (GedcomDiagnosticCode.DiagnosticsTruncated, GedcomDiagnosticSeverity.Warning, "The configured maximum number of diagnostics was reached; 14 further Info or Warning diagnostics were suppressed.", null, null, null),
    ];

    private static readonly Expected[] PointersAtFive =
    [
        (GedcomDiagnosticCode.UnknownEnumValue, GedcomDiagnosticSeverity.Warning, "SEX has a value outside its enumeration; the value was kept as written.", 9, "@I1@", "INDI.SEX"),
        (GedcomDiagnosticCode.UnknownEnumValue, GedcomDiagnosticSeverity.Warning, "SEX has a value outside its enumeration; the value was kept as written.", 18, "@I2@", "INDI.SEX"),
        (GedcomDiagnosticCode.UnmodelledStandardTag, GedcomDiagnosticSeverity.Info, "A standard tag FOO is not defined at this position in this GEDCOM version; it was kept as an extension.", 32, "@S1@", "SOUR.FOO"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in FAMC names no record; it was kept as written.", 10, "@I1@", "INDI.FAMC"),
        (GedcomDiagnosticCode.PointerTargetMismatch, GedcomDiagnosticSeverity.Warning, "A pointer in FAMS names a record of the wrong type; it was kept as written.", 12, "@I1@", "INDI.FAMS"),
        (GedcomDiagnosticCode.DiagnosticsTruncated, GedcomDiagnosticSeverity.Warning, "The configured maximum number of diagnostics was reached; 11 further Info or Warning diagnostics were suppressed.", null, null, null),
    ];

    private static readonly Expected[] PointersUnbounded =
    [
        (GedcomDiagnosticCode.UnknownEnumValue, GedcomDiagnosticSeverity.Warning, "SEX has a value outside its enumeration; the value was kept as written.", 9, "@I1@", "INDI.SEX"),
        (GedcomDiagnosticCode.UnknownEnumValue, GedcomDiagnosticSeverity.Warning, "SEX has a value outside its enumeration; the value was kept as written.", 18, "@I2@", "INDI.SEX"),
        (GedcomDiagnosticCode.UnmodelledStandardTag, GedcomDiagnosticSeverity.Info, "A standard tag FOO is not defined at this position in this GEDCOM version; it was kept as an extension.", 32, "@S1@", "SOUR.FOO"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in FAMC names no record; it was kept as written.", 10, "@I1@", "INDI.FAMC"),
        (GedcomDiagnosticCode.PointerTargetMismatch, GedcomDiagnosticSeverity.Warning, "A pointer in FAMS names a record of the wrong type; it was kept as written.", 12, "@I1@", "INDI.FAMS"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in SOUR names no record; it was kept as written.", 13, "@I1@", "INDI.SOUR"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in SOUR names no record; it was kept as written.", 16, "@I1@", "INDI.BIRT.SOUR"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in FAMC names no record; it was kept as written.", 20, "@I2@", "INDI.FAMC"),
        (GedcomDiagnosticCode.PointerTargetMismatch, GedcomDiagnosticSeverity.Warning, "A pointer in ASSO names a record of the wrong type; it was kept as written.", 21, "@I2@", "INDI.ASSO"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in NOTE names no record; it was kept as written.", 23, "@I2@", "INDI.NOTE"),
        (GedcomDiagnosticCode.PointerTargetMismatch, GedcomDiagnosticSeverity.Warning, "A pointer in WIFE names a record of the wrong type; it was kept as written.", 26, "@F1@", "FAM.WIFE"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in CHIL names no record; it was kept as written.", 27, "@F1@", "FAM.CHIL"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in CHIL names no record; it was kept as written.", 28, "@F1@", "FAM.CHIL"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in CHIL names no record; it was kept as written.", 29, "@F1@", "FAM.CHIL"),
        (GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticSeverity.Warning, "A pointer in REPO names no record; it was kept as written.", 31, "@S1@", "SOUR.REPO"),
        (GedcomDiagnosticCode.PointerTargetMismatch, GedcomDiagnosticSeverity.Warning, "A pointer in FAMS names a record of the wrong type; it was kept as written.", 35, "@I3X@", "INDI.FAMS"),
    ];

    private static readonly Expected[] Values551AtTwo =
    [
        (GedcomDiagnosticCode.UnparsedTime, GedcomDiagnosticSeverity.Warning, "TIME is not a time this library can read; it was kept as written.", 8, null, "HEAD.DATE.TIME"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 11, "@I1@", "INDI.BIRT.DATE"),
        (GedcomDiagnosticCode.DiagnosticsTruncated, GedcomDiagnosticSeverity.Warning, "The configured maximum number of diagnostics was reached; 9 further Info or Warning diagnostics were suppressed.", null, null, null),
    ];

    private static readonly Expected[] Values551AtFive =
    [
        (GedcomDiagnosticCode.UnparsedTime, GedcomDiagnosticSeverity.Warning, "TIME is not a time this library can read; it was kept as written.", 8, null, "HEAD.DATE.TIME"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 11, "@I1@", "INDI.BIRT.DATE"),
        (GedcomDiagnosticCode.UnparsedAge, GedcomDiagnosticSeverity.Warning, "AGE is not an age this library can read; it was kept as written.", 12, "@I1@", "INDI.BIRT.AGE"),
        (GedcomDiagnosticCode.UnknownEnumValue, GedcomDiagnosticSeverity.Warning, "SEX has a value outside its enumeration; the value was kept as written.", 13, "@I1@", "INDI.SEX"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 15, "@I1@", "INDI.DEAT.DATE"),
        (GedcomDiagnosticCode.DiagnosticsTruncated, GedcomDiagnosticSeverity.Warning, "The configured maximum number of diagnostics was reached; 6 further Info or Warning diagnostics were suppressed.", null, null, null),
    ];

    private static readonly Expected[] Values551Unbounded =
    [
        (GedcomDiagnosticCode.UnparsedTime, GedcomDiagnosticSeverity.Warning, "TIME is not a time this library can read; it was kept as written.", 8, null, "HEAD.DATE.TIME"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 11, "@I1@", "INDI.BIRT.DATE"),
        (GedcomDiagnosticCode.UnparsedAge, GedcomDiagnosticSeverity.Warning, "AGE is not an age this library can read; it was kept as written.", 12, "@I1@", "INDI.BIRT.AGE"),
        (GedcomDiagnosticCode.UnknownEnumValue, GedcomDiagnosticSeverity.Warning, "SEX has a value outside its enumeration; the value was kept as written.", 13, "@I1@", "INDI.SEX"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 15, "@I1@", "INDI.DEAT.DATE"),
        (GedcomDiagnosticCode.UnmodelledStandardTag, GedcomDiagnosticSeverity.Info, "A standard tag FOO is not defined at this position in this GEDCOM version; it was kept as an extension.", 17, "@I2@", "INDI.FOO"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 19, "@I2@", "INDI.BIRT.DATE"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 21, "@I2@", "INDI.DEAT.DATE"),
        (GedcomDiagnosticCode.UnparsedAge, GedcomDiagnosticSeverity.Warning, "AGE is not an age this library can read; it was kept as written.", 22, "@I2@", "INDI.DEAT.AGE"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 25, "@F1@", "FAM.MARR.DATE"),
        (GedcomDiagnosticCode.UnparsedAge, GedcomDiagnosticSeverity.Warning, "AGE is not an age this library can read; it was kept as written.", 27, "@F1@", "FAM.MARR.HUSB.AGE"),
    ];

    private static readonly Expected[] Values70AtTwo =
    [
        (GedcomDiagnosticCode.ValueNotValidHere, GedcomDiagnosticSeverity.Warning, "DATE is not valid in this GEDCOM version or at this position; it was kept as written.", 4, null, "HEAD.DATE"),
        (GedcomDiagnosticCode.UnparsedTime, GedcomDiagnosticSeverity.Warning, "TIME is not a time this library can read; it was kept as written.", 5, null, "HEAD.DATE.TIME"),
        (GedcomDiagnosticCode.DiagnosticsTruncated, GedcomDiagnosticSeverity.Warning, "The configured maximum number of diagnostics was reached; 8 further Info or Warning diagnostics were suppressed.", null, null, null),
    ];

    private static readonly Expected[] Values70AtFive =
    [
        (GedcomDiagnosticCode.ValueNotValidHere, GedcomDiagnosticSeverity.Warning, "DATE is not valid in this GEDCOM version or at this position; it was kept as written.", 4, null, "HEAD.DATE"),
        (GedcomDiagnosticCode.UnparsedTime, GedcomDiagnosticSeverity.Warning, "TIME is not a time this library can read; it was kept as written.", 5, null, "HEAD.DATE.TIME"),
        (GedcomDiagnosticCode.ValueNotValidHere, GedcomDiagnosticSeverity.Warning, "DATE is not valid in this GEDCOM version or at this position; it was kept as written.", 8, "@I1@", "INDI.NO.DATE"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 10, "@I1@", "INDI.BIRT.DATE"),
        (GedcomDiagnosticCode.UnparsedAge, GedcomDiagnosticSeverity.Warning, "AGE is not an age this library can read; it was kept as written.", 11, "@I1@", "INDI.BIRT.AGE"),
        (GedcomDiagnosticCode.DiagnosticsTruncated, GedcomDiagnosticSeverity.Warning, "The configured maximum number of diagnostics was reached; 5 further Info or Warning diagnostics were suppressed.", null, null, null),
    ];

    private static readonly Expected[] Values70Unbounded =
    [
        (GedcomDiagnosticCode.ValueNotValidHere, GedcomDiagnosticSeverity.Warning, "DATE is not valid in this GEDCOM version or at this position; it was kept as written.", 4, null, "HEAD.DATE"),
        (GedcomDiagnosticCode.UnparsedTime, GedcomDiagnosticSeverity.Warning, "TIME is not a time this library can read; it was kept as written.", 5, null, "HEAD.DATE.TIME"),
        (GedcomDiagnosticCode.ValueNotValidHere, GedcomDiagnosticSeverity.Warning, "DATE is not valid in this GEDCOM version or at this position; it was kept as written.", 8, "@I1@", "INDI.NO.DATE"),
        (GedcomDiagnosticCode.UnparsedDate, GedcomDiagnosticSeverity.Warning, "DATE is not a date this library can read; it was kept as written.", 10, "@I1@", "INDI.BIRT.DATE"),
        (GedcomDiagnosticCode.UnparsedAge, GedcomDiagnosticSeverity.Warning, "AGE is not an age this library can read; it was kept as written.", 11, "@I1@", "INDI.BIRT.AGE"),
        (GedcomDiagnosticCode.UnknownEnumValue, GedcomDiagnosticSeverity.Warning, "SEX has a value outside its enumeration; the value was kept as written.", 12, "@I1@", "INDI.SEX"),
        (GedcomDiagnosticCode.ValueNotValidHere, GedcomDiagnosticSeverity.Warning, "DATE is not valid in this GEDCOM version or at this position; it was kept as written.", 15, "@I2@", "INDI.CHAN.DATE"),
        (GedcomDiagnosticCode.UnparsedTime, GedcomDiagnosticSeverity.Warning, "TIME is not a time this library can read; it was kept as written.", 18, "@I2@", "INDI.DEAT.DATE.TIME"),
        (GedcomDiagnosticCode.ValueNotValidHere, GedcomDiagnosticSeverity.Warning, "DATE is not valid in this GEDCOM version or at this position; it was kept as written.", 22, "@S1@", "SOUR.DATA.EVEN.DATE"),
        (GedcomDiagnosticCode.UnmodelledStandardTag, GedcomDiagnosticSeverity.Info, "A standard tag FOO is not defined at this position in this GEDCOM version; it was kept as an extension.", 23, "@S1@", "SOUR.FOO"),
    ];

    private static List<Expected> Shape(string text, GedcomValueChecks checks, int maxDiagnostics)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text), writable: false);
        var options = new GedcomReadOptions { ValueChecks = checks, MaxDiagnostics = maxDiagnostics, MaxDegreeOfParallelism = 1 };
        var document = GedcomDocumentReader.Read(stream, options).Document;
        return [.. document.Diagnostics.Select(d => (d.Code, d.Severity, d.Message, d.Line, d.RecordXref, d.TagPath))];
    }

    [Fact]
    public void PendingPointerIsSmall()
    {
        Assert.InRange(Unsafe.SizeOf<PendingPointer>(), 1, 24);
    }

    [Fact]
    public void PendingValueCheckIsSmall()
    {
        Assert.InRange(Unsafe.SizeOf<PendingValueCheck>(), 1, 32);
    }

    [Fact]
    public void ConsecutiveSameContextsShareAnId()
    {
        var contexts = new DiagnosticContexts();
        var path = "FAM.CHIL";
        var copy = new string(path.AsSpan());

        var first = contexts.ContextId("CHIL", "@F1@", path);
        Assert.Equal(first, contexts.ContextId("CHIL", "@F1@", path));
        var other = contexts.ContextId("CHIL", "@F1@", copy);
        Assert.NotEqual(first, other);
        Assert.NotEqual(other, contexts.ContextId("CHIL", "@F1@", null));
        Assert.Equal(3, contexts.Count);

        var later = new DiagnosticContexts();
        var id = later.ContextId("WIFE", "@F2@", "FAM.WIFE");
        var offset = contexts.Append(later);
        Assert.Equal(3, offset);
        Assert.Equal(("WIFE", "@F2@", "FAM.WIFE"), contexts.At(id + offset));
    }

    [Theory]
    [InlineData(GedcomValueChecks.Full, 2)]
    [InlineData(GedcomValueChecks.Full, 5)]
    [InlineData(GedcomValueChecks.Full, int.MaxValue)]
    [InlineData(GedcomValueChecks.OnAccess, 2)]
    [InlineData(GedcomValueChecks.OnAccess, 5)]
    [InlineData(GedcomValueChecks.OnAccess, int.MaxValue)]
    public void DanglingPointerDiagnosticsUnchanged(GedcomValueChecks checks, int maxDiagnostics)
    {
        var expected = maxDiagnostics switch
        {
            2 => PointersAtTwo,
            5 => PointersAtFive,
            _ => PointersUnbounded,
        };

        Assert.Equal(expected, Shape(Pointers, checks, maxDiagnostics));
    }

    [Theory]
    [InlineData(GedcomValueChecks.Full, 2)]
    [InlineData(GedcomValueChecks.Full, 5)]
    [InlineData(GedcomValueChecks.Full, int.MaxValue)]
    [InlineData(GedcomValueChecks.OnAccess, 2)]
    [InlineData(GedcomValueChecks.OnAccess, 5)]
    [InlineData(GedcomValueChecks.OnAccess, int.MaxValue)]
    public void DeferredChecksUnchanged(GedcomValueChecks checks, int maxDiagnostics)
    {
        var (in551, in70) = maxDiagnostics switch
        {
            2 => (Values551AtTwo, Values70AtTwo),
            5 => (Values551AtFive, Values70AtFive),
            _ => (Values551Unbounded, Values70Unbounded),
        };

        Assert.Equal(in551, Shape(Values551, checks, maxDiagnostics));
        Assert.Equal(in70, Shape(Values70, checks, maxDiagnostics));
    }

    [Theory]
    [InlineData(GedcomValueChecks.Full, 10_000)]
    [InlineData(GedcomValueChecks.OnAccess, 10_000)]
    [InlineData(GedcomValueChecks.Full, 40)]
    [InlineData(GedcomValueChecks.OnAccess, 40)]
    public void ParallelPackedQueuesEqual(GedcomValueChecks checks, int maxDiagnostics)
    {
        // A dangling pointer, a mismatched one and a bad date in every individual, so in every chunk.
        var text = ParallelReadTests.Generate(800, n => string.Create(
            CultureInfo.InvariantCulture,
            $"1 FAMS @F{n + 100_000}@\n1 FAMS @I{n}@\n1 DEAT\n2 DATE {n} FOO 1900\n2 SOUR @S{n}@\n"));

        ParallelReadTests.AssertParallelEqualsSingle(Encoding.UTF8.GetBytes(text), checks, maxDiagnostics);
    }
}
