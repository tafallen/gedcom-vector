using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Writing.WriterTestHelper;

namespace Gedcom.Vector.Tests.Writing;

public class IndividualFamilyWriterTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";

    private static GedcomDiagnostic Single(IReadOnlyList<GedcomDiagnostic> diagnostics, GedcomDiagnosticCode code) =>
        Assert.Single(diagnostics, d => d.Code == code);

    [Fact]
    public void NamesWithPiecesAndVariantsRoundTripPerVersion()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @I1@ INDI\n1 NAME Dr. John /Smith/ Jr.\n2 TYPE OTHER\n3 PHRASE Pen name\n2 NPFX Dr.\n2 GIVN John\n2 NICK Jack\n"
            + "2 SPFX de\n2 SURN Smith\n2 NSFX Jr.\n2 TRAN Jon /Smyth/\n3 LANG de\n3 NPFX Hr.\n3 GIVN Jon\n3 SURN Smyth\n0 TRLR\n");
        var name70 = r70.Individuals[0].Names[0];
        Assert.Equal("Pen name", name70.TypePhrase);
        Assert.Equal(["Jon"], name70.Translations[0].Pieces.Givens);

        var r551 = AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 NAME John /Smith/\n2 TYPE birth\n2 GIVN John\n2 SURN Smith\n2 FONE Jon /Smyth/\n3 TYPE kana\n3 GIVN Jon\n3 SURN Smyth\n"
            + "2 ROMN Jon /Smith/\n3 TYPE romaji\n3 NSFX Jr.\n0 TRLR\n");
        var name551 = r551.Individuals[0].Names[0];
        Assert.Equal(2, name551.Translations.Count);
        Assert.Equal(NameVariantKind.Phonetic, name551.Translations[0].Kind);
        Assert.Equal(NameVariantKind.Romanised, name551.Translations[1].Kind);
        Assert.Equal("romaji", name551.Translations[1].Method);
    }

    [Fact]
    public void RepeatedFiveFiveOnePiecesAreAllWritten()
    {
        var reread = AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 NAME A B /C D/\n2 GIVN A\n2 GIVN B\n2 SURN C\n2 SURN D\n0 TRLR\n");
        var pieces = reread.Individuals[0].Names[0].Pieces;
        Assert.Equal(["A", "B"], pieces.Givens);
        Assert.Equal(["C", "D"], pieces.Surnames);

        var prefixed = AssertRoundTrip(Head551 + "0 @I1@ INDI\n1 NAME X\n2 NPFX P1\n2 NPFX P2\n2 NSFX S1\n2 NSFX S2\n0 TRLR\n");
        Assert.Equal(["P1", "P2"], prefixed.Individuals[0].Names[0].Pieces.Prefixes);
    }

    [Fact]
    public void ChildFamilyLinkWithPedigreeAndPhraseRoundTrips()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI ADOPTED\n3 PHRASE by choice\n2 STAT CHALLENGED\n3 PHRASE doubted\n1 FAMS @F2@\n0 @F1@ FAM\n0 @F2@ FAM\n0 TRLR\n");
        var link = r70.Individuals[0].ChildOfFamilies[0];
        Assert.Equal("by choice", link.PedigreePhrase);
        Assert.Equal("doubted", link.StatusPhrase);

        AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI birth\n2 STAT proven\n1 FAMS @F2@\n0 @F1@ FAM\n0 @F2@ FAM\n0 TRLR\n");
    }

    [Fact]
    public void PhraseNotHeldByFiveFiveOneIsReported()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI birth\n0 @F1@ FAM\n0 TRLR\n");
        document.Individuals[0].ChildOfFamilies[0].PedigreePhrase = "p";

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("PHRASE", text, StringComparison.Ordinal);
        Assert.Equal("INDI.FAMC.PEDI.PHRASE", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void AssociationRoleAndRelationshipRoundTripPerVersion()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @I1@ INDI\n1 ASSO @I2@\n2 PHRASE a friend\n2 ROLE OTHER\n3 PHRASE neighbour\n0 @I2@ INDI\n0 TRLR\n");
        var association = r70.Individuals[0].Associations[0];
        Assert.Equal("a friend", association.IndividualPhrase);
        Assert.Equal("neighbour", association.RolePhrase);

        var r551 = AssertRoundTrip(Head551 + "0 @I1@ INDI\n1 ASSO @I2@\n2 RELA godfather\n0 @I2@ INDI\n0 TRLR\n");
        Assert.Equal("godfather", r551.Individuals[0].Associations[0].Relationship);
    }

    [Fact]
    public void AssociationMembersOfTheOtherVersionAreReported()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n1 ASSO @I2@\n2 RELA godfather\n0 @I2@ INDI\n0 TRLR\n");
        document.Individuals[0].Associations[0].IndividualPhrase = "x";
        document.Individuals[0].Associations[0].Role = GedcomEnumValue.Parse<AssociationRole>("FRIEND");

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("ROLE", text, StringComparison.Ordinal);
        var paths = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).Select(d => d.TagPath).Order().ToList();
        Assert.Equal(["INDI.ASSO.PHRASE", "INDI.ASSO.ROLE"], paths);
    }

    [Fact]
    public void EventsAttributesAndNonEventsRoundTrip()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @I1@ INDI\n1 RESN PRIVACY\n1 SEX M\n"
            + "1 BIRT Y\n2 TYPE t\n2 DATE 1 JAN 1900\n3 TIME 12:00:00\n3 PHRASE noon\n2 SDATE 1900\n2 PHON 1\n2 EMAIL e@x\n2 AGNC reg\n2 RELI r\n2 CAUS c\n2 RESN LOCKED\n2 UID 11111111-1111-1111-1111-111111111111\n"
            + "2 AGE 5y\n3 PHRASE five\n2 FAMC @F1@\n2 PLAC Town, Land\n2 ADDR\n3 CITY Town\n2 ASSO @I2@\n3 ROLE FRIEND\n"
            + "1 ADOP\n2 FAMC @F1@\n3 ADOP HUSB\n4 PHRASE dad\n1 OCCU Smith\n2 DATE FROM 1920 TO 1930\n2 AGE 30y\n1 EVEN Something\n2 TYPE Custom\n"
            + "1 NCHI 2\n1 NO MARR\n2 DATE FROM 1900 TO 1910\n3 PHRASE long\n1 DEAT\n2 DATE 1950\n0 @F1@ FAM\n0 @I2@ INDI\n0 TRLR\n");
        var individual = r70.Individuals[0];
        Assert.Equal(4, individual.Events.Count);
        Assert.Equal(2, individual.Attributes.Count);
        Assert.Single(individual.NonEvents);
        Assert.Equal("dad", individual.Events[1].AdoptedByPhrase);
        Assert.Equal("five", individual.Events[0].Age?.Phrase);

        var r551 = AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 RESN confidential\n1 SEX F\n"
            + "1 BIRT Y\n2 TYPE t\n2 DATE 1 JAN 1900\n2 PHON 1\n2 AGNC reg\n2 RELI r\n2 CAUS c\n2 RESN locked\n2 AGE 5y\n2 FAMC @F1@\n2 PLAC Town, Land\n2 ADDR a\n3 CITY Town\n"
            + "1 CHR\n2 FAMC @F1@\n1 ADOP\n2 FAMC @F1@\n3 ADOP HUSB\n1 OCCU Smith\n2 DATE FROM 1920 TO 1930\n1 RESI\n2 ADDR x\n1 EVEN Something\n2 TYPE Custom\n"
            + "1 DEAT Y\n2 DATE 1950\n0 @F1@ FAM\n0 TRLR\n");
        Assert.Equal(5, r551.Individuals[0].Events.Count);
        Assert.Equal(2, r551.Individuals[0].Attributes.Count);
    }

    [Fact]
    public void EventMembersOfTheOtherVersionAreReported()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n1 BIRT\n2 DATE 1900\n1 DEAT\n0 TRLR\n");
        var birth = document.Individuals[0].Events[0];
        birth.Detail.SortDate = new GedcomDate("1901");
        birth.Detail.Uids.Add("u");
        birth.Detail.Date = new GedcomDate("1900") { Phrase = "p", Time = new GedcomTime("12:00") };
        document.Individuals[0].NonEvents.Add(new NonEvent { Kind = GedcomEnumValue.Parse<EventAttributeType>("DEAT") });
        document.Individuals[0].LdsOrdinances.Add(new LdsOrdinance { Kind = LdsOrdinanceKind.Inil });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("SDATE", text, StringComparison.Ordinal);
        Assert.DoesNotContain("UID", text, StringComparison.Ordinal);
        Assert.DoesNotContain("TIME", text, StringComparison.Ordinal);
        Assert.DoesNotContain("INIL", text, StringComparison.Ordinal);
        var paths = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).Select(d => d.TagPath).Order().ToList();
        Assert.Equal(["INDI.BIRT.DATE.PHRASE", "INDI.BIRT.DATE.TIME", "INDI.BIRT.SDATE", "INDI.BIRT.UID", "INDI.INIL", "INDI.NO"], paths);
    }

    [Fact]
    public void InterleavedEventsAndExtensionsKeepOrder()
    {
        const string input =
            Head70 + "0 @I1@ INDI\n1 _UID u\n1 SEX M\n1 NAME A /B/\n1 BIRT\n2 DATE 1900\n1 OCCU Miner\n1 _MILT\n2 DATE 1918\n1 DEAT\n2 DATE 1950\n0 TRLR\n";
        const string expected =
            Head70 + "0 @I1@ INDI\n1 SEX M\n1 _UID u\n1 NAME A /B/\n1 BIRT\n2 DATE 1900\n1 OCCU Miner\n1 _MILT\n2 DATE 1918\n1 DEAT\n2 DATE 1950\n0 TRLR\n";

        var (text, diagnostics, _) = WriteAndReread(Read(input));

        Assert.Equal(expected, text);
        Assert.Empty(diagnostics);

        var reread = Read(text);
        var individual = reread.Individuals[0];
        Assert.Equal(["BIRT", "DEAT"], individual.Events.Select(e => e.Kind == IndividualEventKind.Birth ? "BIRT" : "DEAT"));
        Assert.Equal(2, individual.Extensions.Count);
    }

    [Fact]
    public void FamilySpouseAgesWithPhraseRoundTrip()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @F1@ FAM\n1 MARR\n2 DATE 1920\n2 HUSB\n3 AGE 25y\n4 PHRASE twenty five\n2 WIFE\n3 AGE 23y\n0 TRLR\n");
        var marriage = r70.Families[0].Events[0];
        Assert.Equal("twenty five", marriage.HusbandAge?.Phrase);
        Assert.Equal("23y", marriage.WifeAge?.Raw);

        AssertRoundTrip(Head551 + "0 @F1@ FAM\n1 MARR Y\n2 DATE 1920\n2 HUSB\n3 AGE 25y\n2 WIFE\n3 AGE 23y\n0 TRLR\n");
    }

    [Fact]
    public void SpouseAgePhraseIsReportedIn551()
    {
        var document = Read(Head551 + "0 @F1@ FAM\n1 MARR\n2 HUSB\n3 AGE 25y\n0 TRLR\n");
        document.Families[0].Events[0].HusbandAge = new GedcomAge("25y") { Phrase = "p" };

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("PHRASE", text, StringComparison.Ordinal);
        Assert.Equal("FAM.MARR.HUSB.AGE.PHRASE", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void FamilyAttributesRoundTrip()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @F1@ FAM\n1 RESN PRIVACY\n1 SUBM @U1@\n1 RESI home\n2 DATE 1930\n2 HUSB\n3 AGE 30y\n1 FACT value\n2 TYPE kind\n1 NCHI 3\n2 DATE 1935\n"
            + "1 NO DIV\n1 HUSB @I1@\n2 PHRASE him\n1 WIFE @I2@\n1 CHIL @I3@\n2 PHRASE kid\n1 CHIL @I4@\n1 ASSO @I5@\n2 ROLE WITN\n"
            + "1 SLGS\n2 DATE 1940\n2 TEMP SLAKE\n0 TRLR\n");
        Assert.Equal(3, r70.Families[0].Attributes.Count);
        Assert.Equal(2, r70.Families[0].Children.Count);
        Assert.Equal("him", r70.Families[0].Husband?.Phrase);

        var r551 = AssertRoundTrip(
            Head551 + "0 @F1@ FAM\n1 RESN locked\n1 SUBM @U1@\n1 RESI home\n2 DATE 1930\n2 HUSB\n3 AGE 30y\n1 NCHI 3\n1 HUSB @I1@\n1 WIFE @I2@\n1 CHIL @I3@\n1 SLGS\n2 DATE 1940\n0 TRLR\n");
        Assert.Equal(2, r551.Families[0].Attributes.Count);
    }

    [Fact]
    public void RepeatedFiveFiveOneChildCountsAreAllWritten()
    {
        var reread = AssertRoundTrip(Head551 + "0 @F1@ FAM\n1 NCHI 3\n1 NCHI 4\n0 TRLR\n");
        Assert.Equal(2, reread.Families[0].Attributes.Count);
    }

    [Fact]
    public void FamilyAttributeOfSevenPointZeroIsReportedIn551()
    {
        var document = Read(Head551 + "0 @F1@ FAM\n1 NCHI 3\n0 TRLR\n");
        document.Families[0].Attributes.Add(new FamilyAttributeStructure { Kind = FamilyAttributeKind.Fact, Value = "v" });
        document.Families[0].Attributes[0].Detail.Date = new GedcomDate("1900");

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("FACT", text, StringComparison.Ordinal);
        var paths = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).Select(d => d.TagPath).Order().ToList();
        Assert.Equal(["FAM.FACT", "FAM.NCHI.DATE"], paths);
    }

    [Fact]
    public void TranslationKindWithoutA551RuleRaisesNotWrittenInVersion()
    {
        var document551 = Read(Head551 + "0 @I1@ INDI\n1 NAME A /B/\n0 TRLR\n");
        document551.Individuals[0].Names[0].Translations.Add(new NameVariant { Kind = NameVariantKind.Translation, Value = "t" });

        var text551 = GedcomDocumentWriter.WriteToString(document551, Lf, out var result551);

        Assert.DoesNotContain("TRAN", text551, StringComparison.Ordinal);
        Assert.Equal("INDI.NAME.TRAN", Single(result551.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);

        var document70 = Read(Head70 + "0 @I1@ INDI\n1 NAME A /B/\n0 TRLR\n");
        document70.Individuals[0].Names[0].Translations.Add(new NameVariant { Kind = NameVariantKind.Phonetic, Value = "p" });
        document70.Individuals[0].Names[0].Translations.Add(new NameVariant { Kind = NameVariantKind.Translation, Value = "t" });

        var text70 = GedcomDocumentWriter.WriteToString(document70, Lf, out var result70);

        Assert.Contains("2 TRAN t", text70, StringComparison.Ordinal);
        Assert.DoesNotContain("FONE", text70, StringComparison.Ordinal);
        Assert.Equal("INDI.NAME.FONE", Single(result70.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void DiagnosticsNameNoPayloadValues()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI birth\n0 TRLR\n");
        document.Individuals[0].ChildOfFamilies[0].PedigreePhrase = "PRIVATE-SENTINEL-6d1";

        GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.All(result.Diagnostics, d => Assert.DoesNotContain("PRIVATE-SENTINEL", d.Message, StringComparison.Ordinal));
    }
}
