using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Writing.WriterTestHelper;

namespace Gedcom.Vector.Tests.Writing;

public class EventPlaceWriterTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";

    private static GedcomDiagnostic Single(IReadOnlyList<GedcomDiagnostic> diagnostics, GedcomDiagnosticCode code) =>
        Assert.Single(diagnostics, d => d.Code == code);

    [Fact]
    public void PlaceWithFormTranslationsAndCoordinatesRoundTrips()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @I1@ INDI\n1 BIRT\n2 PLAC Town, County\n3 FORM City, County\n3 LANG en\n3 TRAN Stadt, Kreis\n4 LANG de\n"
            + "3 MAP\n4 LATI N18.150944\n4 LONG E168.150944\n3 EXID x-1\n4 TYPE https://example.com/ids\n0 TRLR\n");
        var place = r70.Individuals[0].Events[0].Detail.Place!;
        Assert.Equal("de", place.Translations[0].Language);
        Assert.Equal("N18.150944", place.Coordinates?.Latitude);
        Assert.Single(place.ExternalIds);

        var r551 = AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 BIRT\n2 PLAC Town, County\n3 FORM City, County\n3 FONE Tauno\n4 TYPE kana\n3 ROMN Taun\n4 TYPE romaji\n"
            + "3 MAP\n4 LATI S18.1\n4 LONG W168.1\n0 TRLR\n");
        var place551 = r551.Individuals[0].Events[0].Detail.Place!;
        Assert.Equal(2, place551.Translations.Count);
        Assert.Equal("W168.1", place551.Coordinates?.Longitude);
    }

    [Fact]
    public void PlaceMembersOfTheOtherVersionAreReported()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n1 BIRT\n2 PLAC Town\n0 TRLR\n");
        var place = document.Individuals[0].Events[0].Detail.Place!;
        place.Language = "en";
        place.Translations.Add(new PlaceVariant { Kind = NameVariantKind.Translation, Name = "t" });
        place.ExternalIds.Add(new Identifier { Kind = IdentifierKind.Exid, Value = "x" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("LANG", text, StringComparison.Ordinal);
        Assert.DoesNotContain("TRAN", text, StringComparison.Ordinal);
        Assert.DoesNotContain("EXID", text, StringComparison.Ordinal);
        var paths = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).Select(d => d.TagPath).Order().ToList();
        Assert.Equal(["INDI.BIRT.PLAC.EXID", "INDI.BIRT.PLAC.LANG", "INDI.BIRT.PLAC.TRAN"], paths);
    }

    [Fact]
    public void LdsOrdinancesRoundTrip()
    {
        var r551 = AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 BAPL\n2 DATE 1 JAN 1990\n2 TEMP SLAKE\n2 STAT COMPLETED\n3 DATE 2 JAN 1990\n4 TIME 10:00\n2 PLAC Salt Lake\n"
            + "1 CONL\n2 TEMP LOGAN\n1 ENDL\n2 DATE 1991\n1 SLGC\n2 TEMP PROVO\n2 FAMC @F1@\n0 @F1@ FAM\n1 SLGS\n2 DATE 1992\n2 STAT CANCELED\n0 TRLR\n");
        Assert.Equal(4, r551.Individuals[0].LdsOrdinances.Count);
        Assert.Equal("10:00", r551.Individuals[0].LdsOrdinances[0].StatusDate?.Time?.Raw);
        Assert.Single(r551.Families[0].LdsSpouseSealings);

        var r70 = AssertRoundTrip(
            Head70 + "0 @I1@ INDI\n1 BAPL\n2 DATE 1 JAN 1990\n3 PHRASE new year\n2 TEMP SLAKE\n2 STAT COMPLETED\n3 DATE 2 JAN 1990\n4 TIME 10:00\n2 PLAC Salt Lake\n"
            + "1 INIL\n2 DATE 1991\n2 STAT BIC\n1 SLGC\n2 FAMC @F1@\n0 @F1@ FAM\n0 TRLR\n");
        Assert.Equal("new year", r70.Individuals[0].LdsOrdinances[0].Date?.Phrase);
        Assert.Equal(LdsOrdinanceKind.Inil, r70.Individuals[0].LdsOrdinances[1].Kind);
        Assert.Equal("10:00", r70.Individuals[0].LdsOrdinances[0].StatusDate?.Time?.Raw);
    }

    [Fact]
    public void OrdinanceMembersOfTheOtherVersionAreReported()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n1 BAPL\n2 TEMP SLAKE\n2 STAT COMPLETED\n0 TRLR\n");
        var ordinance = document.Individuals[0].LdsOrdinances[0];
        ordinance.Date = new GedcomDate("1990") { Phrase = "p" };
        ordinance.StatusDate = new GedcomDate("1991") { Phrase = "q" };

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("PHRASE", text, StringComparison.Ordinal);
        var paths = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).Select(d => d.TagPath).Order().ToList();
        Assert.Equal(["INDI.BAPL.DATE.PHRASE", "INDI.BAPL.STAT.DATE.PHRASE"], paths);
        Assert.Contains("2 STAT COMPLETED\n3 DATE 1991", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SourceDataEventsJoinTheirTypesAndWriteTheirDateAndPlace()
    {
        var data = new SourceData();
        data.Events.Add(new SourceDataEvent
        {
            Date = new GedcomDate("FROM 1900 TO 1950") { Phrase = "mid century" },
            Place = new Place { Name = "Town" },
        });
        data.Events[0].Types.Add(GedcomEnumValue.Parse<EventAttributeType>("BIRT"));
        data.Events[0].Types.Add(GedcomEnumValue.Parse<EventAttributeType>("DEAT"));
        data.Events[0].Types.Add(GedcomEnumValue.Parse<EventAttributeType>("MARR"));
        data.Events.Add(new SourceDataEvent());
        data.Events[1].Types.Add(GedcomEnumValue.Parse<EventAttributeType>("CENS"));

        using var context = new WriteContext(GedcomSpecVersion.Gedcom70, new GedcomWriteOptions { LineEnding = GedcomLineEnding.Lf });
        context.WriteElement(data, "DATA", "DATA", SourceMaps.SourceDataMap, 1);

        Assert.Equal(
            "1 DATA\n2 EVEN BIRT, DEAT, MARR\n3 DATE FROM 1900 TO 1950\n4 PHRASE mid century\n3 PLAC Town\n2 EVEN CENS\n",
            context.GetText());

        using var context551 = new WriteContext(GedcomSpecVersion.Gedcom551, new GedcomWriteOptions { LineEnding = GedcomLineEnding.Lf });
        context551.WriteElement(data, "DATA", "DATA", SourceMaps.SourceDataMap, 1);

        Assert.DoesNotContain("PHRASE", context551.GetText(), StringComparison.Ordinal);
        Assert.Equal("DATA.EVEN.DATE.PHRASE", Single([.. context551.Diagnostics], GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void WritingDoesNotCreateEmptyLists()
    {
        var document = Read(Head70 + "0 @I1@ INDI\n1 SEX M\n0 @F1@ FAM\n0 TRLR\n");
        Assert.Null(document.Individuals[0].NamesOrNull);

        GedcomDocumentWriter.WriteToString(document, Lf, out _);

        Assert.Null(document.Individuals[0].NamesOrNull);
        Assert.Null(document.Individuals[0].EventsOrNull);
        Assert.Null(document.Individuals[0].LdsOrdinancesOrNull);
        Assert.Null(document.Families[0].EventsOrNull);

        var named = Read(Head70 + "0 @I1@ INDI\n1 NAME A /B/\n0 TRLR\n");
        var name = named.Individuals[0].Names[0];
        GedcomDocumentWriter.WriteToString(named, Lf, out _);
        Assert.Null(((INamePiecesOwner)name).PiecesOrNull);
        Assert.Null(name.TranslationsOrNull);
        Assert.Null(document.Families[0].ChildrenOrNull);
    }
}
