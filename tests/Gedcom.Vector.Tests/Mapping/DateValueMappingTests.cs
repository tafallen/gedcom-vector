using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>The mapper forces the parse of every date, time and age it maps and reports the ones it cannot read or place.</summary>
public class DateValueMappingTests
{
    private const GedcomSpecVersion V551 = GedcomSpecVersion.Gedcom551;
    private const GedcomSpecVersion V70 = GedcomSpecVersion.Gedcom70;

    // A payload placed in one position of a minimal document. Offset is the payload's line after the header.
    private static (string Body, int Offset) Place(string slot, string payload) => slot switch
    {
        "birt" => ("0 @I1@ INDI\n1 BIRT\n2 DATE " + payload + "\n", 3),
        "chan" => ("0 @I1@ INDI\n1 CHAN\n2 DATE " + payload + "\n", 3),
        "nodate" => ("0 @I1@ INDI\n1 NO MARR\n2 DATE " + payload + "\n", 3),
        "evendate" => ("0 @S1@ SOUR\n1 DATA\n2 EVEN BIRT\n3 DATE " + payload + "\n", 4),
        "time" => ("0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2000\n3 TIME " + payload + "\n", 4),
        "age" => ("0 @I1@ INDI\n1 BIRT\n2 AGE " + payload + "\n", 3),
        "husb" => ("0 @F1@ FAM\n1 MARR\n2 HUSB\n3 AGE " + payload + "\n", 4),
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };

    private static GedcomDocument Read(string slot, string payload, GedcomSpecVersion version, out int line)
    {
        if (slot == "head")
        {
            var gedc = version == V70 ? "1 GEDC\n2 VERS 7.0\n" : "1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
            var text = "0 HEAD\n" + gedc + "1 DATE " + payload + "\n0 TRLR\n";
            line = version == V70 ? 4 : 6;
            using var stream = new MemoryStream(new UTF8Encoding(false).GetBytes(text), writable: false);
            return GedcomDocumentReader.Read(stream, new GedcomReadOptions()).Document;
        }

        var (body, offset) = Place(slot, payload);
        line = MappingTestReader.HeaderLines(version) + offset;
        return MappingTestReader.Read(body, version).Document;
    }

    private static string RawOf(GedcomDocument document, string slot) => slot switch
    {
        "birt" => document.Individuals[0].Events[0].Detail.Date!.Raw,
        "chan" => document.Individuals[0].Change!.Date!.Raw,
        "nodate" => document.Individuals[0].NonEvents[0].Date!.Raw,
        "evendate" => document.Sources[0].Data!.Events[0].Date!.Raw,
        "time" => document.Individuals[0].Change!.Date!.Time!.Raw,
        "age" => document.Individuals[0].Events[0].Age!.Raw,
        "husb" => document.Families[0].Events[0].HusbandAge!.Raw,
        "head" => document.Header!.TransmissionDate!.Raw,
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };

    private static List<GedcomDiagnostic> ValueDiagnostics(GedcomDocument document) =>
        [.. document.Diagnostics.Where(d => d.Code >= GedcomDiagnosticCode.UnparsedDate && d.Code <= GedcomDiagnosticCode.DateNotSortable)];

    public static TheoryData<GedcomSpecVersion, string, string, GedcomDiagnosticCode?> Rows() => new()
    {
        { V551, "birt", "1900?", GedcomDiagnosticCode.UnparsedDate },
        { V551, "birt", "abt 1900", GedcomDiagnosticCode.ValueNotValidHere },
        { V70, "birt", "abt 1900", GedcomDiagnosticCode.ValueNotValidHere },
        { V70, "birt", "@#DJULIAN@ 1700", GedcomDiagnosticCode.ValueNotValidHere },
        { V551, "birt", "JULIAN 1700", GedcomDiagnosticCode.ValueNotValidHere },
        { V551, "birt", "44 B.C.", null },
        { V551, "chan", "ABT 2000", GedcomDiagnosticCode.ValueNotValidHere },
        { V551, "chan", "1 JAN 2000", null },
        { V70, "chan", "ABT 2000", GedcomDiagnosticCode.ValueNotValidHere },
        { V70, "chan", "1 JAN 2000", null },
        { V551, "head", "JAN 2000", GedcomDiagnosticCode.ValueNotValidHere },
        { V70, "head", "JAN 2000", GedcomDiagnosticCode.ValueNotValidHere },
        { V70, "head", "1 JAN 2000", null },
        { V70, "nodate", "BEF 1900", GedcomDiagnosticCode.ValueNotValidHere },
        { V70, "nodate", "FROM 1900 TO 1910", null },
        { V551, "evendate", "(x)", GedcomDiagnosticCode.ValueNotValidHere },
        { V551, "evendate", "FROM 1900 TO 1910", null },
        { V551, "evendate", "1900", GedcomDiagnosticCode.ValueNotValidHere },
        { V551, "chan", "@#DUNKNOWN@ 1 JAN 2000", GedcomDiagnosticCode.ValueNotValidHere },
        { V551, "birt", "@#DUNKNOWN@ 1900", GedcomDiagnosticCode.DateNotSortable },
        { V70, "birt", "GREGORIAN 1900 _AE", GedcomDiagnosticCode.DateNotSortable },
        { V70, "birt", "_MARTIAN 12 _AE", GedcomDiagnosticCode.DateNotSortable },
        { V551, "birt", "GREGORIAN 1900 _AE", GedcomDiagnosticCode.ValueNotValidHere },
        { V70, "chan", "1 JAN 2000 _AE", GedcomDiagnosticCode.ValueNotValidHere },
        { V551, "birt", "1 JAN 44 B.C.", GedcomDiagnosticCode.ValueNotValidHere },
        { V70, "birt", "1 JAN 44 BCE", null },
        { V551, "time", "25:00", GedcomDiagnosticCode.UnparsedTime },
        { V551, "time", "12:00Z", GedcomDiagnosticCode.ValueNotValidHere },
        { V70, "time", "12:00Z", null },
        { V551, "age", "abc", GedcomDiagnosticCode.UnparsedAge },
        { V70, "age", "CHILD", GedcomDiagnosticCode.ValueNotValidHere },
        { V551, "age", "3w", GedcomDiagnosticCode.ValueNotValidHere },
        { V551, "age", "3y", null },
        { V551, "husb", "abc", GedcomDiagnosticCode.UnparsedAge },
        { V70, "husb", "3w", null },
        { V551, "husb", "3w", GedcomDiagnosticCode.ValueNotValidHere },
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public void ValuesRaiseTheirCodeAtTheirLine(GedcomSpecVersion version, string slot, string payload, GedcomDiagnosticCode? expected)
    {
        var document = Read(slot, payload, version, out var line);

        Assert.Equal(payload, RawOf(document, slot));
        var diagnostics = ValueDiagnostics(document);
        if (expected is null)
        {
            Assert.Empty(diagnostics);
            return;
        }

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(expected, diagnostic.Code);
        Assert.Equal(line, diagnostic.Line);
        Assert.DoesNotContain(payload, diagnostic.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(payload, diagnostic.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(V551)]
    [InlineData(V70)]
    public void LowercaseDateIsReadAsAboutButNotValid(GedcomSpecVersion version)
    {
        var document = Read("birt", "abt 1900", version, out _);

        Assert.Equal(GedcomDateKind.About, document.Individuals[0].Events[0].Detail.Date!.Kind);
        Assert.Equal(GedcomDiagnosticCode.ValueNotValidHere, Assert.Single(ValueDiagnostics(document)).Code);
    }

    [Fact]
    public void EmptySevenDateWithPhraseIsQuiet()
    {
        var document = MappingTestReader.Read("0 @I1@ INDI\n1 BIRT\n2 DATE\n3 PHRASE unknown\n", V70).Document;

        Assert.Equal(GedcomDateKind.PhraseOnly, document.Individuals[0].Events[0].Detail.Date!.Kind);
        Assert.Empty(ValueDiagnostics(document));
    }

    [Fact]
    public void RepeatedDateTextsShareOneParseAndEachIsStillChecked()
    {
        var document = MappingTestReader.Read(
            "0 @I1@ INDI\n1 BIRT\n2 DATE 1 JAN 1900\n1 DEAT\n2 DATE 1 JAN 1900\n1 BURI\n2 DATE\n1 CHR\n2 DATE\n3 PHRASE unknown\n"
            + "1 BAPM\n2 DATE not a date\n1 CONF\n2 DATE not a date\n",
            V70,
            valueChecks: GedcomValueChecks.Full).Document;

        var dates = document.Individuals[0].Events.Select(e => e.Detail.Date!).ToList();
        Assert.Same(dates[0].CachedParse, dates[1].CachedParse);
        Assert.Equal(GedcomDateKind.Exact, dates[1].Kind);

        // The phrase changes the kind of an empty date, so the two empty dates do not share a parse.
        Assert.Equal(GedcomDateKind.Empty, dates[2].Kind);
        Assert.Equal(GedcomDateKind.PhraseOnly, dates[3].Kind);

        Assert.Same(dates[4].CachedParse, dates[5].CachedParse);
        Assert.Equal([15, 17], ValueDiagnostics(document).Where(d => d.Code == GedcomDiagnosticCode.UnparsedDate).Select(d => d.Line ?? 0));
    }

    [Fact]
    public void EmptyPeriodWithPhraseIsQuiet()
    {
        var document = MappingTestReader.Read("0 @I1@ INDI\n1 NO MARR\n2 DATE\n3 PHRASE unknown\n", V70).Document;

        Assert.Equal(GedcomDateKind.PhraseOnly, document.Individuals[0].NonEvents[0].Date!.Kind);
        Assert.Empty(ValueDiagnostics(document));
    }

    [Fact]
    public void DateAndItsTimeEachRaiseOneCode()
    {
        var document = MappingTestReader.Read("0 @I1@ INDI\n1 CHAN\n2 DATE ABT 2000\n3 TIME 25:00\n", V551).Document;

        var codes = ValueDiagnostics(document).Select(d => d.Code).Order().ToList();
        Assert.Equal([GedcomDiagnosticCode.UnparsedTime, GedcomDiagnosticCode.ValueNotValidHere], codes);
    }

    [Fact]
    public void ExactPositionRejectsAnEpochAndAnExtensionCalendar()
    {
        var epoch = MappingTestReader.Read("0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 44 B.C.\n", V551).Document;
        var julian = MappingTestReader.Read("0 @I1@ INDI\n1 CHAN\n2 DATE @#DJULIAN@ 1 JAN 1700\n", V551).Document;

        Assert.Equal(GedcomDiagnosticCode.ValueNotValidHere, Assert.Single(ValueDiagnostics(epoch)).Code);
        Assert.Equal(GedcomDiagnosticCode.ValueNotValidHere, Assert.Single(ValueDiagnostics(julian)).Code);
    }
}
