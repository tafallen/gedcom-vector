using System.Globalization;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

public class EventPlaceTests
{
    private static readonly (string Tag, IndividualEventKind Kind)[] EventTags =
    [
        ("ADOP", IndividualEventKind.Adoption),
        ("BAPM", IndividualEventKind.Baptism),
        ("BARM", IndividualEventKind.BarMitzvah),
        ("BASM", IndividualEventKind.BasMitzvah),
        ("BIRT", IndividualEventKind.Birth),
        ("BLES", IndividualEventKind.Blessing),
        ("BURI", IndividualEventKind.Burial),
        ("CENS", IndividualEventKind.Census),
        ("CHR", IndividualEventKind.Christening),
        ("CHRA", IndividualEventKind.AdultChristening),
        ("CONF", IndividualEventKind.Confirmation),
        ("CREM", IndividualEventKind.Cremation),
        ("DEAT", IndividualEventKind.Death),
        ("EMIG", IndividualEventKind.Emigration),
        ("EVEN", IndividualEventKind.Event),
        ("FCOM", IndividualEventKind.FirstCommunion),
        ("GRAD", IndividualEventKind.Graduation),
        ("IMMI", IndividualEventKind.Immigration),
        ("NATU", IndividualEventKind.Naturalization),
        ("ORDN", IndividualEventKind.Ordination),
        ("PROB", IndividualEventKind.Probate),
        ("RETI", IndividualEventKind.Retirement),
        ("WILL", IndividualEventKind.Will),
    ];

    private static readonly (string Tag, IndividualAttributeKind Kind)[] AttributeTags =
    [
        ("CAST", IndividualAttributeKind.Caste),
        ("DSCR", IndividualAttributeKind.PhysicalDescription),
        ("EDUC", IndividualAttributeKind.Education),
        ("IDNO", IndividualAttributeKind.IdNumber),
        ("NATI", IndividualAttributeKind.Nationality),
        ("NCHI", IndividualAttributeKind.ChildCount),
        ("NMR", IndividualAttributeKind.MarriageCount),
        ("OCCU", IndividualAttributeKind.Occupation),
        ("PROP", IndividualAttributeKind.Property),
        ("RELI", IndividualAttributeKind.Religion),
        ("RESI", IndividualAttributeKind.Residence),
        ("SSN", IndividualAttributeKind.SocialSecurityNumber),
        ("TITL", IndividualAttributeKind.Title),
        ("FACT", IndividualAttributeKind.Fact),
    ];

    private static readonly GedcomSpecVersion[] Versions = [GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom551];

    public static IEnumerable<object[]> EventRows()
    {
        foreach (var version in Versions)
        {
            foreach (var (tag, kind) in EventTags)
            {
                yield return [version, tag, kind];
            }
        }
    }

    public static IEnumerable<object[]> AttributeRows()
    {
        foreach (var version in Versions)
        {
            foreach (var (tag, kind) in AttributeTags)
            {
                yield return [version, tag, kind];
            }
        }
    }

    private static Individual ReadIndividual(string body, GedcomSpecVersion version, out GedcomDocument document)
    {
        document = MappingTestReader.Read(body, version).Document;
        return Assert.Single(document.Individuals);
    }

    // The pointers one record queues, in order, mapped through the real document map.
    private static List<(string Xref, RecordKind Kind)> QueuedPointers(string record, GedcomSpecVersion version)
    {
        var context = new MapContext(version, new DiagnosticBag(100), null);
        var mapper = new GedcomModelMapper(new GedcomDocument(), context);
        mapper.MapRecord(GedcomStructure.ParseGedcomText(record, version), 0);
        return context.Pointers.Select(p => (p.Xref, p.Expected)).ToList();
    }

    private static GedcomDiagnostic Single(GedcomDocument document, GedcomDiagnosticCode code) =>
        Assert.Single(document.Diagnostics, d => d.Code == code);

    [Theory]
    [MemberData(nameof(EventRows))]
    public void MapsEveryIndividualEventKind(GedcomSpecVersion version, string tag, IndividualEventKind kind)
    {
        var payload = kind == IndividualEventKind.Event ? "a description" : "Y";
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 " + tag + " " + payload + "\n2 TYPE t\n2 DATE 1 JAN 1900\n2 PLAC Paris, France\n2 AGE 30y\n2 NOTE n\n",
            version,
            out var document);

        var mapped = Assert.Single(individual.Events);
        Assert.Empty(individual.Attributes);
        Assert.Empty(individual.Extensions);
        Assert.Equal(kind, mapped.Kind);
        Assert.Equal(payload, mapped.Value);
        Assert.Equal(kind != IndividualEventKind.Event, mapped.Occurred);
        Assert.Equal(0, mapped.SourceOrder);
        Assert.Equal("t", mapped.Detail.Type);
        Assert.Equal("1 JAN 1900", mapped.Detail.Date?.Raw);
        Assert.Equal("Paris, France", mapped.Detail.Place?.Name);
        Assert.Equal("30y", mapped.Age?.Raw);
        Assert.Equal("n", Assert.Single(mapped.Detail.Notes).Text);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [MemberData(nameof(AttributeRows))]
    public void MapsEveryIndividualAttributeKind(GedcomSpecVersion version, string tag, IndividualAttributeKind kind)
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 " + tag + " the value\n2 TYPE t\n2 DATE 1 JAN 1900\n2 PLAC Paris, France\n2 AGE 30y\n2 SOUR @S1@\n",
            version,
            out var document);

        var mapped = Assert.Single(individual.Attributes);
        Assert.Empty(individual.Events);
        Assert.Empty(individual.Extensions);
        Assert.Equal(kind, mapped.Kind);
        Assert.Equal("the value", mapped.Value);
        Assert.Equal("t", mapped.Detail.Type);
        Assert.Equal("1 JAN 1900", mapped.Detail.Date?.Raw);
        Assert.Equal("Paris, France", mapped.Detail.Place?.Name);
        Assert.Equal("30y", mapped.Age?.Raw);
        Assert.Equal("@S1@", Assert.Single(mapped.Detail.Citations).SourceXref);

        // An attribute's payload is text: nothing to warn about. Only the dangling @S1@ is reported.
        Assert.Equal(GedcomDiagnosticCode.DanglingPointer, Assert.Single(document.Diagnostics).Code);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void EventsAndExtensionsKeepFileOrder(GedcomSpecVersion version)
    {
        // Review Focus 5: every element's and extension's SourceOrder equals its index among its parent's children.
        const string body =
            "0 @I1@ INDI\n"
            + "1 BIRT Y\n"
            + "2 _SRC a\n"
            + "2 DATE 1900\n"
            + "2 _QUAL b\n"
            + "2 PLAC Here\n"
            + "1 _MILT x\n"
            + "1 OCCU Smith\n"
            + "2 _Z z\n"
            + "1 DEAT Y\n";
        var individual = ReadIndividual(body, version, out var document);

        Assert.Equal([0, 3], individual.Events.Select(e => e.SourceOrder!.Value));
        Assert.Equal([IndividualEventKind.Birth, IndividualEventKind.Death], individual.Events.Select(e => e.Kind));
        Assert.Equal(2, Assert.Single(individual.Attributes).SourceOrder);
        var milt = Assert.Single(individual.Extensions);
        Assert.Equal("_MILT", milt.Structure.Tag);
        Assert.Equal(1, milt.SourceOrder);

        var birth = individual.Events[0];
        Assert.Equal(["_SRC", "_QUAL"], birth.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal([0, 2], birth.Extensions.Select(e => e.SourceOrder!.Value));
        Assert.Equal(3, birth.Detail.Place?.SourceOrder);
        Assert.Equal(0, Assert.Single(individual.Attributes[0].Extensions).SourceOrder);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void NonYEventPayloadIsKeptWithWarning(GedcomSpecVersion version)
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BIRT born at home\n2 DATE 1900\n1 DEAT Y\n1 BURI\n1 EVEN some text\n2 TYPE t\n1 OCCU Smith\n",
            version,
            out var document);

        Assert.Equal(4, individual.Events.Count);
        var birth = individual.Events[0];
        Assert.Equal("born at home", birth.Value);
        Assert.False(birth.Occurred);
        Assert.Equal("1900", birth.Detail.Date?.Raw);
        Assert.True(individual.Events[1].Occurred);
        Assert.Null(individual.Events[2].Value);
        Assert.False(individual.Events[2].Occurred);
        Assert.Equal("some text", individual.Events[3].Value);
        Assert.Empty(individual.Extensions);

        // Only the BIRT warns: Y and nothing are right, EVEN carries a description and OCCU is an attribute.
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, diagnostic.Code);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("INDI.BIRT", diagnostic.TagPath);
        Assert.DoesNotContain("born", diagnostic.Message, StringComparison.Ordinal);

        birth.Occurred = true;
        Assert.Equal("Y", birth.Value);
        birth.Occurred = false;
        Assert.Null(birth.Value);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void PointerPayloadOnAnEventIsAnExtension(GedcomSpecVersion version)
    {
        var individual = ReadIndividual("0 @I1@ INDI\n1 BIRT @X1@\n1 OCCU @X2@\n", version, out var document);

        Assert.Empty(individual.Events);
        Assert.Empty(individual.Attributes);
        Assert.Equal(["BIRT", "OCCU"], individual.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(2, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.InvalidPayload));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void DateWithExtensionChildIsKeptWhole(GedcomSpecVersion version)
    {
        // Review Focus 2: the whole DATE stays on the event as an extension, with every line accounted for.
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BIRT\n2 DATE 1900\n3 _QUAL x\n2 PLAC Here\n",
            version,
            out var document);

        var birth = Assert.Single(individual.Events);
        Assert.Null(birth.Detail.Date);
        Assert.Equal("Here", birth.Detail.Place?.Name);
        var extension = Assert.Single(birth.Extensions);
        Assert.Equal("DATE", extension.Structure.Tag);
        Assert.Equal(0, extension.SourceOrder);
        Assert.Equal("_QUAL", Assert.Single(extension.Structure.Children).Tag);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnexpectedSubstructure, diagnostic.Code);
        Assert.Equal("INDI.BIRT.DATE", diagnostic.TagPath);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void SecondDateUnderEventIsExtension(GedcomSpecVersion version)
    {
        var individual = ReadIndividual("0 @I1@ INDI\n1 DEAT Y\n2 DATE 1900\n2 DATE 1901\n", version, out var document);

        var death = Assert.Single(individual.Events);
        Assert.Equal("1900", death.Detail.Date?.Raw);
        var extension = Assert.Single(death.Extensions);
        Assert.Equal("DATE", extension.Structure.Tag);
        Assert.Equal("1901", extension.Structure.Value);
        Assert.Equal(1, extension.SourceOrder);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.CardinalityExceeded, diagnostic.Code);
        Assert.Equal("INDI.DEAT.DATE", diagnostic.TagPath);
    }

    [Fact]
    public void MapsEventDatesWithTimeAndPhrase70()
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n"
            + "1 BIRT Y\n"
            + "2 DATE ABT 1900\n"
            + "3 TIME 12:00:00\n"
            + "3 PHRASE around the turn\n"
            + "2 SDATE 1901\n"
            + "3 TIME 01:02\n"
            + "3 PHRASE sort me\n",
            GedcomSpecVersion.Gedcom70,
            out var document);

        var detail = Assert.Single(individual.Events).Detail;
        Assert.Equal("ABT 1900", detail.Date?.Raw);
        Assert.Equal("12:00:00", detail.Date?.Time?.Raw);
        Assert.Equal("around the turn", detail.Date?.Phrase);
        Assert.Equal("1901", detail.SortDate?.Raw);
        Assert.Equal("01:02", detail.SortDate?.Time?.Raw);
        Assert.Equal("sort me", detail.SortDate?.Phrase);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void SevenOnlyDatePartsAreKeptWholeIn551()
    {
        // A 5.5.1 DATE has no PHRASE or TIME (3003 for the whole DATE), and SDATE is not a 5.5.1 tag (3001).
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BIRT Y\n2 DATE ABT 1900\n3 PHRASE x\n2 SDATE 1901\n",
            GedcomSpecVersion.Gedcom551,
            out var document);

        var birth = Assert.Single(individual.Events);
        Assert.Null(birth.Detail.Date);
        Assert.Null(birth.Detail.SortDate);
        Assert.Equal(["DATE", "SDATE"], birth.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(GedcomDiagnosticCode.UnexpectedSubstructure, Single(document, GedcomDiagnosticCode.UnexpectedSubstructure).Code);
        Assert.Equal("INDI.BIRT.SDATE", Single(document, GedcomDiagnosticCode.UnmodelledStandardTag).TagPath);
    }

    [Fact]
    public void MapsEventDetailRules70()
    {
        const string body =
            "0 @I1@ INDI\n"
            + "1 BIRT Y\n"
            + "2 TYPE home birth\n"
            + "2 PLAC p\n"
            + "2 ADDR line\n"
            + "3 CITY Town\n"
            + "2 PHON 555\n"
            + "2 EMAIL a@b.c\n"
            + "2 AGNC agency\n"
            + "2 RELI Quaker\n"
            + "2 CAUS storm\n"
            + "2 RESN privacy\n"
            + "2 ASSO @I2@\n"
            + "3 ROLE WITN\n"
            + "2 UID u1\n"
            + "2 UID u2\n"
            + "2 AGE 0y\n"
            + "3 PHRASE newborn\n"
            + "2 NOTE n\n"
            + "2 SNOTE @N1@\n"
            + "2 SOUR @S1@\n"
            + "2 OBJE @M1@\n"
            + "0 @I2@ INDI\n";
        var document = MappingTestReader.Read(body, GedcomSpecVersion.Gedcom70).Document;

        var birth = Assert.Single(document.Individuals[0].Events);
        var detail = birth.Detail;
        Assert.Equal("home birth", detail.Type);
        Assert.Equal("line", detail.Address?.Text);
        Assert.Equal("Town", detail.Address?.City);
        Assert.Equal(["555"], detail.Contact?.Phones);
        Assert.Equal(["a@b.c"], detail.Contact?.Emails);
        Assert.Equal("agency", detail.Agency);
        Assert.Equal("Quaker", detail.ReligiousAffiliation);
        Assert.Equal("storm", detail.Cause);
        Assert.Equal(Restriction.Privacy, detail.Restriction?.Known);
        var association = Assert.Single(detail.Associations);
        Assert.Equal("@I2@", association.IndividualXref);
        Assert.Equal(AssociationRole.Witness, association.Role?.Known);
        Assert.Equal(["u1", "u2"], detail.Uids);
        Assert.Equal("0y", birth.Age?.Raw);
        Assert.Equal("newborn", birth.Age?.Phrase);
        Assert.Equal(2, detail.Notes.Count);
        Assert.Equal("@N1@", detail.Notes[1].SharedNoteXref);
        Assert.Equal("@S1@", Assert.Single(detail.Citations).SourceXref);
        Assert.Equal("@M1@", Assert.Single(detail.Media).MultimediaXref);

        // The ASSO resolves to the second INDI; the other pointers name records this document does not have.
        Assert.DoesNotContain(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.PointerTargetMismatch);
        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.DanglingPointer));
        Assert.Equal(3, document.Diagnostics.Count);
    }

    [Fact]
    public void SevenOnlyEventDetailIsExtensionIn551()
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BIRT Y\n2 ASSO @I2@\n2 UID u1\n2 AGE 0y\n3 PHRASE newborn\n2 SNOTE @N1@\n2 TYPE t\n",
            GedcomSpecVersion.Gedcom551,
            out var document);

        var birth = Assert.Single(individual.Events);
        Assert.Equal("t", birth.Detail.Type);
        Assert.Empty(birth.Detail.Associations);
        Assert.Empty(birth.Detail.Uids);
        Assert.Null(birth.Age);
        Assert.Equal(["ASSO", "UID", "AGE", "SNOTE"], birth.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag));
        Assert.Equal("INDI.BIRT.AGE", Single(document, GedcomDiagnosticCode.UnexpectedSubstructure).TagPath);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void RepeatedSingleDetailTagsAreExtensions(GedcomSpecVersion version)
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 RESI\n2 PLAC a\n2 PLAC b\n2 ADDR x\n2 ADDR y\n2 AGNC p\n2 AGNC q\n2 TYPE m\n2 TYPE n\n2 AGE 1y\n2 AGE 2y\n",
            version,
            out var document);

        var residence = Assert.Single(individual.Attributes);
        Assert.Equal("a", residence.Detail.Place?.Name);
        Assert.Equal("x", residence.Detail.Address?.Text);
        Assert.Equal("p", residence.Detail.Agency);
        Assert.Equal("m", residence.Detail.Type);
        Assert.Equal("1y", residence.Age?.Raw);
        Assert.Equal(["PLAC", "ADDR", "AGNC", "TYPE", "AGE"], residence.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(5, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded));
    }

    [Fact]
    public void MapsAdoptionFamilyAndAdopter()
    {
        const string record =
            "0 @I1@ INDI\n"
            + "1 ADOP Y\n"
            + "2 FAMC @F1@\n"
            + "3 ADOP BOTH\n"
            + "4 PHRASE both of them\n"
            + "1 BIRT\n"
            + "2 FAMC @F2@\n"
            + "1 CHR\n"
            + "2 FAMC @F3@\n"
            + "3 _X y\n";
        var individual = ReadIndividual(record, GedcomSpecVersion.Gedcom70, out var document);

        var adoption = individual.Events[0];
        Assert.Equal("@F1@", adoption.FamilyXref);
        Assert.Equal(AdoptingParent.Both, adoption.AdoptedBy?.Known);
        Assert.Equal("BOTH", adoption.AdoptedBy?.Raw);
        Assert.Equal("both of them", adoption.AdoptedByPhrase);
        Assert.Equal("@F2@", individual.Events[1].FamilyXref);

        // A pointer with a substructure of its own is kept whole on the event: nothing to hold the extension.
        var christening = individual.Events[2];
        Assert.Null(christening.FamilyXref);
        Assert.Equal("FAMC", Assert.Single(christening.Extensions).Structure.Tag);
        Assert.Equal("INDI.CHR.FAMC", Single(document, GedcomDiagnosticCode.UnexpectedSubstructure).TagPath);

        // FAM records are mapped by Task 12, so today only the queued kinds are checked (not the 3007 resolve result).
        Assert.Equal(
            [("@F1@", RecordKind.Family), ("@F2@", RecordKind.Family)],
            QueuedPointers(record, GedcomSpecVersion.Gedcom70));
    }

    [Fact]
    public void MapsAdoptionFamilyAndAdopter551()
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 ADOP\n2 FAMC @F1@\n3 ADOP HUSB\n1 ADOP Y\n2 FAMC @F2@\n1 CHR\n2 FAMC @F3@\n",
            GedcomSpecVersion.Gedcom551,
            out var document);

        Assert.Equal("@F1@", individual.Events[0].FamilyXref);
        Assert.Equal(AdoptingParent.Husband, individual.Events[0].AdoptedBy?.Known);
        Assert.Null(individual.Events[0].AdoptedByPhrase);
        Assert.Equal("@F2@", individual.Events[1].FamilyXref);
        Assert.Null(individual.Events[1].AdoptedBy);
        Assert.Equal("@F3@", individual.Events[2].FamilyXref);
        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.DanglingPointer));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void AdoptionFamilyFollowsEachVersionsTable(GedcomSpecVersion version)
    {
        // The unknown adopter keeps its text with a warning; a PHRASE is 7.0 only (in 5.5.1 the whole FAMC is kept).
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 ADOP Y\n2 FAMC @F1@\n3 ADOP SPOUSE\n1 ADOP Y\n2 FAMC @F2@\n3 ADOP WIFE\n4 PHRASE x\n1 ADOP Y\n2 FAMC @F3@\n3 ADOP HUSB\n3 ADOP WIFE\n",
            version,
            out var document);

        Assert.Equal("@F1@", individual.Events[0].FamilyXref);
        Assert.Null(individual.Events[0].AdoptedBy?.Known);
        Assert.Equal("SPOUSE", individual.Events[0].AdoptedBy?.Raw);
        Assert.Equal("INDI.ADOP.FAMC.ADOP", Single(document, GedcomDiagnosticCode.UnknownEnumValue).TagPath);

        if (version == GedcomSpecVersion.Gedcom70)
        {
            Assert.Equal("x", individual.Events[1].AdoptedByPhrase);
            Assert.Equal("@F2@", individual.Events[1].FamilyXref);
        }
        else
        {
            Assert.Null(individual.Events[1].FamilyXref);
            Assert.Equal("FAMC", Assert.Single(individual.Events[1].Extensions).Structure.Tag);
        }

        // Two adopters make the FAMC unreadable as one pointer and one adopter: kept whole in both versions.
        Assert.Null(individual.Events[2].FamilyXref);
        Assert.Equal("FAMC", Assert.Single(individual.Events[2].Extensions).Structure.Tag);
        Assert.Equal(
            version == GedcomSpecVersion.Gedcom70 ? 1 : 2,
            document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnexpectedSubstructure));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void FamilyPointerBelongsOnlyToBirthChristeningAndAdoption(GedcomSpecVersion version)
    {
        // FAMC is scoped per type id: only BIRT, CHR and ADOP have it. Everywhere else it is an extension (3001).
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 DEAT Y\n2 FAMC @F1@\n1 EVEN x\n2 FAMC @F1@\n1 OCCU y\n2 FAMC @F1@\n1 BIRT\n2 FAMC @F1@\n2 FAMC @F2@\n1 BIRT\n2 FAMC text\n",
            version,
            out var document);

        Assert.All(individual.Events.Take(2), e => Assert.Equal("FAMC", Assert.Single(e.Extensions).Structure.Tag));
        Assert.Equal("FAMC", Assert.Single(individual.Attributes[0].Extensions).Structure.Tag);
        Assert.Equal("@F1@", individual.Events[2].FamilyXref);
        Assert.Equal("@F2@", Assert.Single(individual.Events[2].Extensions).Structure.Value);
        Assert.Null(individual.Events[3].FamilyXref);
        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag));
        Assert.Equal("INDI.BIRT.FAMC", Single(document, GedcomDiagnosticCode.CardinalityExceeded).TagPath);

        // Review Focus 4: a FAMC whose payload is text is an extension with InvalidPayload.
        Assert.Equal("INDI.BIRT.FAMC", Single(document, GedcomDiagnosticCode.InvalidPayload).TagPath);
    }

    [Fact]
    public void MapsPlaceWithFormMapAndTranslations()
    {
        const string body =
            "0 @I1@ INDI\n"
            + "1 BIRT Y\n"
            + "2 PLAC Paris, Texas, USA\n"
            + "3 FORM City, State, Country\n"
            + "3 LANG en\n"
            + "3 TRAN Parigi, Texas, USA\n"
            + "4 LANG it\n"
            + "4 _V 1\n"
            + "3 MAP\n"
            + "4 LATI N33.6609\n"
            + "4 LONG W95.5555\n"
            + "4 _GEO g\n"
            + "3 EXID 12345\n"
            + "4 TYPE https://example.com/gazetteer\n"
            + "3 NOTE place note\n"
            + "3 SNOTE @N1@\n"
            + "3 _Z z\n";
        var individual = ReadIndividual(body, GedcomSpecVersion.Gedcom70, out var document);

        var place = Assert.IsType<Place>(individual.Events[0].Detail.Place);
        Assert.Equal(0, place.SourceOrder);
        Assert.Equal("Paris, Texas, USA", place.Name);
        Assert.Equal("City, State, Country", place.Form);
        Assert.Equal("en", place.Language);
        var translation = Assert.Single(place.Translations);
        Assert.Equal(NameVariantKind.Translation, translation.Kind);
        Assert.Equal("Parigi, Texas, USA", translation.Name);
        Assert.Equal("it", translation.Language);
        Assert.Null(translation.Method);
        Assert.Equal(2, translation.SourceOrder);
        Assert.Equal("_V", Assert.Single(translation.Extensions).Structure.Tag);

        var map = Assert.IsType<PlaceCoordinates>(place.Coordinates);
        Assert.Equal(3, map.SourceOrder);
        Assert.Equal("N33.6609", map.Latitude);
        Assert.Equal("W95.5555", map.Longitude);
        Assert.Equal(33.6609, map.LatitudeDegrees);
        Assert.Equal(-95.5555, map.LongitudeDegrees);
        Assert.Equal("_GEO", Assert.Single(map.Extensions).Structure.Tag);

        var external = Assert.Single(place.ExternalIds);
        Assert.Equal(IdentifierKind.Exid, external.Kind);
        Assert.Equal("12345", external.Value);
        Assert.Equal("https://example.com/gazetteer", external.Type);
        Assert.Equal(4, external.SourceOrder);
        Assert.Equal([5, 6], place.Notes.Select(n => n.SourceOrder!.Value));
        Assert.Equal("@N1@", place.Notes[1].SharedNoteXref);
        var extension = Assert.Single(place.Extensions);
        Assert.Equal("_Z", extension.Structure.Tag);
        Assert.Equal(7, extension.SourceOrder);

        // Only the dangling @N1@ is reported.
        Assert.Equal(GedcomDiagnosticCode.DanglingPointer, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void MapsPlaceWithFormMapAndVariants551()
    {
        const string body =
            "0 @I1@ INDI\n"
            + "1 BIRT Y\n"
            + "2 PLAC Paris, Texas, USA\n"
            + "3 FORM City, State, Country\n"
            + "3 FONE Pari\n"
            + "4 TYPE kana\n"
            + "3 ROMN Paris\n"
            + "4 TYPE pinyin\n"
            + "3 MAP\n"
            + "4 LATI N33.6609\n"
            + "4 LONG W95.5555\n"
            + "3 NOTE place note\n"
            + "3 LANG en\n"
            + "3 TRAN x\n"
            + "3 EXID 1\n";
        var individual = ReadIndividual(body, GedcomSpecVersion.Gedcom551, out var document);

        var place = Assert.IsType<Place>(individual.Events[0].Detail.Place);
        Assert.Equal("City, State, Country", place.Form);
        Assert.Equal([NameVariantKind.Phonetic, NameVariantKind.Romanised], place.Translations.Select(t => t.Kind));
        Assert.Equal(["Pari", "Paris"], place.Translations.Select(t => t.Name));
        Assert.Equal(["kana", "pinyin"], place.Translations.Select(t => t.Method));
        Assert.All(place.Translations, t => Assert.Null(t.Language));
        Assert.Equal(33.6609, place.Coordinates?.LatitudeDegrees);
        Assert.Equal("place note", Assert.Single(place.Notes).Text);

        // 7.0-only children of PLAC are unmodelled standard tags in 5.5.1.
        Assert.Null(place.Language);
        Assert.Empty(place.ExternalIds);
        Assert.Equal(["LANG", "TRAN", "EXID"], place.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag));
        Assert.Equal("INDI.BIRT.PLAC.EXID", document.Diagnostics[^1].TagPath);
    }

    [Fact]
    public void FiveFiveOneVariantsAreUnmodelledIn70()
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BIRT Y\n2 PLAC x\n3 FONE y\n4 TYPE kana\n3 ROMN z\n",
            GedcomSpecVersion.Gedcom70,
            out var document);

        var place = individual.Events[0].Detail.Place!;
        Assert.Empty(place.Translations);
        Assert.Equal(["FONE", "ROMN"], place.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(2, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void PlaceWithAPointerOrRepeatedChildrenKeepsEverything(GedcomSpecVersion version)
    {
        // Review Focus 4: `2 PLAC @P1@` has the wrong payload kind. Single children repeated are extensions.
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BIRT Y\n2 PLAC @P1@\n3 FORM a\n1 DEAT Y\n2 PLAC x\n3 FORM a\n3 FORM b\n3 MAP\n4 LATI N1\n4 LATI N2\n4 LONG E3\n3 MAP\n",
            version,
            out var document);

        Assert.Null(individual.Events[0].Detail.Place);
        Assert.Equal("PLAC", Assert.Single(individual.Events[0].Extensions).Structure.Tag);
        var place = individual.Events[1].Detail.Place!;
        Assert.Equal("a", place.Form);
        Assert.Equal("N1", place.Coordinates?.Latitude);
        Assert.Equal("E3", place.Coordinates?.Longitude);
        Assert.Equal(["FORM", "MAP"], place.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal("LATI", Assert.Single(place.Coordinates!.Extensions).Structure.Tag);
        Assert.Equal("INDI.BIRT.PLAC", Single(document, GedcomDiagnosticCode.InvalidPayload).TagPath);
        Assert.Equal(
            ["INDI.DEAT.PLAC.FORM", "INDI.DEAT.PLAC.MAP.LATI", "INDI.DEAT.PLAC.MAP"],
            document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded).Select(d => d.TagPath));
    }

    [Fact]
    public void JurisdictionsSplitLazily()
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BIRT Y\n2 PLAC Paris,  Texas ,USA\n1 DEAT Y\n2 PLAC , , Texas\n1 BURI Y\n2 PLAC Nowhere\n1 CHR Y\n2 PLAC\n1 EVEN x\n",
            GedcomSpecVersion.Gedcom70,
            out _);

        var place = individual.Events[0].Detail.Place!;
        var first = place.Jurisdictions;
        Assert.Equal(["Paris", "Texas", "USA"], first);
        Assert.Same(first, place.Jurisdictions);

        // An empty jurisdiction keeps its position; no name or a single name give short lists.
        Assert.Equal(["", "", "Texas"], individual.Events[1].Detail.Place!.Jurisdictions);
        Assert.Equal(["Nowhere"], individual.Events[2].Detail.Place!.Jurisdictions);
        var empty = individual.Events[3].Detail.Place!;
        Assert.Null(empty.Name);
        Assert.Empty(empty.Jurisdictions);
        Assert.Null(individual.Events[4].Detail.Place);

        // Changing the name discards the cached list; the earlier snapshot is untouched.
        place.Name = "A, B";
        Assert.Equal(["A", "B"], place.Jurisdictions);
        Assert.Equal(["Paris", "Texas", "USA"], first);
        place.Name = null;
        Assert.Empty(place.Jurisdictions);
    }

    [Theory]
    [InlineData("N18.150944", 18.150944)]
    [InlineData("S12.5", -12.5)]
    [InlineData("N0", 0.0)]
    [InlineData("s45", -45.0)]
    [InlineData("N90", 90.0)]
    [InlineData(" N5 ", 5.0)]
    [InlineData("N7", 7.0)]
    public void CoordinatesParseHemispheres(string latitude, double degrees)
    {
        var coordinates = new PlaceCoordinates { Latitude = latitude };
        Assert.Equal(degrees, coordinates.LatitudeDegrees);
        Assert.Null(coordinates.LongitudeDegrees);
    }

    [Theory]
    [InlineData("E18.5", 18.5)]
    [InlineData("W95.5555", -95.5555)]
    [InlineData("W180", -180.0)]
    [InlineData("w1", -1.0)]
    public void CoordinatesParseLongitudeHemispheres(string longitude, double degrees)
    {
        var coordinates = new PlaceCoordinates { Longitude = longitude };
        Assert.Equal(degrees, coordinates.LongitudeDegrees);
        Assert.Null(coordinates.LatitudeDegrees);
    }

    [Fact]
    public void SouthAndWestZeroAreZeroNotNegativeZero()
    {
        var coordinates = new PlaceCoordinates { Latitude = "S0", Longitude = "W0.0" };

        Assert.False(double.IsNegative(coordinates.LatitudeDegrees!.Value));
        Assert.False(double.IsNegative(coordinates.LongitudeDegrees!.Value));
        Assert.Equal(0.0, coordinates.LatitudeDegrees);
    }

    [Fact]
    public void JurisdictionsCannotBeMutatedThroughTheCachedList()
    {
        var place = new Place { Name = "A, B" };
        var list = place.Jurisdictions;

        Assert.False(list is string[]);
        Assert.False(list is IList<string> { IsReadOnly: false });
        Assert.Equal(["A", "B"], place.Jurisdictions);
        Assert.Same(list, place.Jurisdictions);

        var none = new Place().Jurisdictions;
        Assert.Empty(none);
        Assert.False(none is IList<string> { IsReadOnly: false });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("N")]
    [InlineData("18.15")]
    [InlineData("E10")]
    [InlineData("N-5")]
    [InlineData("N+5")]
    [InlineData("N90.1")]
    [InlineData("N1e1")]
    [InlineData("NNaN")]
    [InlineData("NInfinity")]
    [InlineData("N1,5")]
    [InlineData("N1.2.3")]
    [InlineData("N 5")]

    // A long s: its upper case is S only where the platform has culture data.
    [InlineData("\u017F5")]
    public void MalformedLatitudeHasNoDegrees(string? latitude)
    {
        var coordinates = new PlaceCoordinates { Latitude = latitude };
        Assert.Equal(latitude, coordinates.Latitude);
        Assert.Null(coordinates.LatitudeDegrees);
    }

    [Theory]
    [InlineData("N5")]
    [InlineData("E180.5")]
    [InlineData("W")]
    [InlineData("5")]
    public void MalformedLongitudeHasNoDegrees(string longitude) =>
        Assert.Null(new PlaceCoordinates { Longitude = longitude }.LongitudeDegrees);

    [Fact]
    public void CoordinateDegreesUseTheInvariantCultureAndFollowTheText()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var coordinates = new PlaceCoordinates { Latitude = "N18.5", Longitude = "E1.25" };
            Assert.Equal(18.5, coordinates.LatitudeDegrees);
            Assert.Equal(1.25, coordinates.LongitudeDegrees);

            // The cache follows the text: a new value is parsed again.
            coordinates.Latitude = "S1";
            coordinates.Longitude = "garbage";
            Assert.Equal(-1.0, coordinates.LatitudeDegrees);
            Assert.Null(coordinates.LongitudeDegrees);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public void MapsCoordinatesFromAFileAndKeepsMalformedText()
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BIRT Y\n2 PLAC x\n3 MAP\n4 LATI 51.5\n4 LONG E0.12\n",
            GedcomSpecVersion.Gedcom551,
            out var document);

        var map = individual.Events[0].Detail.Place!.Coordinates!;
        Assert.Equal("51.5", map.Latitude);
        Assert.Null(map.LatitudeDegrees);
        Assert.Equal(0.12, map.LongitudeDegrees);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void NoMapsKindDateAndPhrase70()
    {
        const string record =
            "0 @I1@ INDI\n"
            + "1 NO MARR\n"
            + "2 DATE FROM 1900 TO 1950\n"
            + "3 PHRASE in those years\n"
            + "2 NOTE n\n"
            + "2 SNOTE @N1@\n"
            + "2 SOUR @S1@\n"
            + "3 PAGE 1\n"
            + "2 _X y\n"
            + "1 NO CHR\n"
            + "1 NO _MYEVENT\n"
            + "1 NO BOGUS\n";
        var individual = ReadIndividual(record, GedcomSpecVersion.Gedcom70, out var document);

        Assert.Equal(4, individual.NonEvents.Count);
        var none = individual.NonEvents[0];
        Assert.Equal(0, none.SourceOrder);
        Assert.Equal(EventAttributeType.Marriage, none.Kind.Known);
        Assert.Equal("MARR", none.Kind.Raw);
        Assert.Equal("FROM 1900 TO 1950", none.Date?.Raw);
        Assert.Equal("in those years", none.Date?.Phrase);
        Assert.Equal(2, none.Notes.Count);
        Assert.Equal("@N1@", none.Notes[1].SharedNoteXref);
        Assert.Equal("1", Assert.Single(none.Citations).Page);
        Assert.Equal("_X", Assert.Single(none.Extensions).Structure.Tag);
        Assert.Equal(4, none.Extensions[0].SourceOrder);
        Assert.Equal(EventAttributeType.Christening, individual.NonEvents[1].Kind.Known);
        Assert.Null(individual.NonEvents[2].Kind.Known);
        Assert.Equal("_MYEVENT", individual.NonEvents[2].Kind.Raw);
        Assert.Null(individual.NonEvents[3].Kind.Known);
        Assert.Equal("INDI.NO", Single(document, GedcomDiagnosticCode.UnknownEnumValue).TagPath);
        Assert.Equal(
            [("@N1@", RecordKind.SharedNote), ("@S1@", RecordKind.Source)],
            QueuedPointers(record, GedcomSpecVersion.Gedcom70));
    }

    [Fact]
    public void NoDateAcceptsOnlyAPhrase()
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 NO MARR\n2 DATE FROM 1900\n3 TIME 12:00\n2 DATE 1901\n1 NO DIV\n2 DATE 1902\n2 DATE 1903\n",
            GedcomSpecVersion.Gedcom70,
            out var document);

        // TIME is not a NO-DATE substructure: the whole DATE is kept; the second DATE is then a repeat.
        var first = individual.NonEvents[0];
        Assert.Null(first.Date);
        Assert.Equal(["DATE", "DATE"], first.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal("INDI.NO.DATE", Single(document, GedcomDiagnosticCode.UnexpectedSubstructure).TagPath);
        var second = individual.NonEvents[1];
        Assert.Equal("1902", second.Date?.Raw);
        Assert.Equal("1903", Assert.Single(second.Extensions).Structure.Value);
        Assert.Equal(2, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded));
    }

    [Fact]
    public void NoIsNotAGedcom551Tag()
    {
        var individual = ReadIndividual("0 @I1@ INDI\n1 NO MARR\n2 DATE 1900\n", GedcomSpecVersion.Gedcom551, out var document);

        Assert.Empty(individual.NonEvents);
        var extension = Assert.Single(individual.Extensions);
        Assert.Equal("NO", extension.Structure.Tag);
        Assert.Equal(0, extension.SourceOrder);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void DetailIsNeverNullAndLazyListsStartEmpty()
    {
        var individual = ReadIndividual("0 @I1@ INDI\n1 BIRT\n1 OCCU x\n", GedcomSpecVersion.Gedcom70, out var document);

        foreach (var detail in new[] { individual.Events[0].Detail, individual.Attributes[0].Detail })
        {
            Assert.NotNull(detail);
            Assert.Null(detail.Place);
            Assert.Null(detail.Address);
            Assert.Null(detail.Contact);
            Assert.Empty(detail.Associations);
            Assert.Empty(detail.Notes);
            Assert.Empty(detail.Citations);
            Assert.Empty(detail.Media);
            Assert.Empty(detail.Uids);
        }

        Assert.Same(individual.Events[0].Detail, individual.Events[0].Detail);
        Assert.Throws<ArgumentNullException>(() => individual.Events[0].Detail = null!);
        Assert.Throws<ArgumentNullException>(() => individual.Attributes[0].Detail = null!);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void EventAssociationsPointAtIndividuals()
    {
        // Pointer-resolution check: ASSO under an event names an INDI record (no mismatch), and a SUBM record is a mismatch.
        var document = MappingTestReader.Read(
            "0 @I1@ INDI\n1 BIRT Y\n2 ASSO @I2@\n1 OCCU x\n2 ASSO @U1@\n0 @I2@ INDI\n0 @U1@ SUBM\n1 NAME n\n",
            GedcomSpecVersion.Gedcom70).Document;

        Assert.Equal(GedcomDiagnosticCode.PointerTargetMismatch, Assert.Single(document.Diagnostics).Code);
        Assert.Equal("INDI.OCCU.ASSO", document.Diagnostics[0].TagPath);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void EveryEventTypeIdSharesTheDetailRules(GedcomSpecVersion version)
    {
        // Every one of the 37 type ids serves the detail rules: the same child list under each tag gives the same shape.
        var body = new System.Text.StringBuilder("0 @I1@ INDI\n");
        foreach (var (tag, _) in EventTags)
        {
            body.Append("1 ").Append(tag).Append(tag == "EVEN" ? " d\n" : " Y\n").Append("2 AGNC a\n2 CAUS c\n2 RELI r\n2 RESN locked\n2 PHON 1\n2 WWW w\n");
        }

        foreach (var (tag, _) in AttributeTags)
        {
            body.Append("1 ").Append(tag).Append(" v\n").Append("2 AGNC a\n2 CAUS c\n2 RELI r\n2 RESN locked\n2 PHON 1\n2 WWW w\n");
        }

        var individual = ReadIndividual(body.ToString(), version, out var document);

        Assert.Equal(EventTags.Length, individual.Events.Count);
        Assert.Equal(AttributeTags.Length, individual.Attributes.Count);
        Assert.Empty(document.Diagnostics);
        foreach (var detail in individual.Events.Select(e => e.Detail).Concat(individual.Attributes.Select(a => a.Detail)))
        {
            Assert.Equal("a", detail.Agency);
            Assert.Equal("c", detail.Cause);
            Assert.Equal("r", detail.ReligiousAffiliation);
            Assert.Equal(Restriction.Locked, detail.Restriction?.Known);
            Assert.Equal(["1"], detail.Contact?.Phones);
            Assert.Equal(["w"], detail.Contact?.WebPages);
        }
    }
}
