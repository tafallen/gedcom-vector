using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

public class CommonStructureTests
{
    private static IEnumerable<GedcomDiagnosticCode> Codes(GedcomDocument document) => document.Diagnostics.Select(d => d.Code);

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void MapsAddressLinesAndContacts(GedcomSpecVersion version)
    {
        var document = MappingTestReader.Read(
            "0 @R1@ REPO\n"
            + "1 NAME Town Archive\n"
            + "1 ADDR 1 High Street\n"
            + "2 CONT Springfield\n"
            + "2 ADR1 1 High Street\n"
            + "2 ADR2 Floor 2\n"
            + "2 ADR3 Room 5\n"
            + "2 CITY Springfield\n"
            + "2 STAE Shire\n"
            + "2 POST AB1 2CD\n"
            + "2 CTRY Freedonia\n"
            + "2 _GEO 1,2\n"
            + "1 PHON 555-0100\n"
            + "1 PHON 555-0101\n"
            + "1 EMAIL archive@example.com\n"
            + "1 FAX 555-0102\n"
            + "1 WWW https://example.com\n",
            version).Document;

        var repository = Assert.Single(document.Repositories);
        var address = Assert.IsType<Address>(repository.Address);
        Assert.Equal("1 High Street\nSpringfield", address.Text);
        Assert.Equal("1 High Street", address.Line1);
        Assert.Equal("Floor 2", address.Line2);
        Assert.Equal("Room 5", address.Line3);
        Assert.Equal("Springfield", address.City);
        Assert.Equal("Shire", address.State);
        Assert.Equal("AB1 2CD", address.PostalCode);
        Assert.Equal("Freedonia", address.Country);
        Assert.Equal(1, address.SourceOrder);
        var extension = Assert.Single(address.Extensions);
        Assert.Equal("_GEO", extension.Structure.Tag);

        var contact = Assert.IsType<Contact>(repository.Contact);
        Assert.Equal(["555-0100", "555-0101"], contact.Phones);
        Assert.Equal(["archive@example.com"], contact.Emails);
        Assert.Equal(["555-0102"], contact.Faxes);
        Assert.Equal(["https://example.com"], contact.WebPages);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void ContactWithASubstructureIsKeptWhole()
    {
        var document = MappingTestReader.Read(
            "0 @R1@ REPO\n1 NAME A\n1 PHON 555-0100\n2 _EXT x\n1 EMAIL a@example.com\n",
            GedcomSpecVersion.Gedcom70).Document;

        var repository = Assert.Single(document.Repositories);
        var kept = Assert.Single(repository.Extensions);
        Assert.Equal("PHON", kept.Structure.Tag);
        Assert.Equal(1, kept.SourceOrder);
        Assert.Equal(["a@example.com"], repository.Contact!.Phones.Concat(repository.Contact.Emails));
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnexpectedSubstructure, diagnostic.Code);
        Assert.Equal("REPO.PHON", diagnostic.TagPath);
    }

    [Fact]
    public void ContactAndAddressAreCreatedOnlyWhenPresent()
    {
        var document = MappingTestReader.Read("0 @R1@ REPO\n1 NAME A\n", GedcomSpecVersion.Gedcom70).Document;

        var repository = Assert.Single(document.Repositories);
        Assert.Null(repository.Address);
        Assert.Null(repository.Contact);
    }

    [Fact]
    public void MapsIdentifiersByVersion()
    {
        var in70 = MappingTestReader.Read(
            "0 @U1@ SUBM\n"
            + "1 NAME A\n"
            + "1 REFN 42\n"
            + "2 TYPE user\n"
            + "1 UID 6f1f3a4e\n"
            + "1 EXID 99\n"
            + "2 TYPE https://example.com/ids\n"
            + "1 AFN 123\n"
            + "1 RIN 7\n",
            GedcomSpecVersion.Gedcom70).Document;

        var submitter = Assert.Single(in70.Submitters);
        Assert.Equal(
            [(IdentifierKind.Refn, "42", "user"), (IdentifierKind.Uid, "6f1f3a4e", null), (IdentifierKind.Exid, "99", "https://example.com/ids")],
            submitter.Identifiers.Select(i => (i.Kind, i.Value, i.Type)));
        Assert.Equal([1, 2, 3], submitter.Identifiers.Select(i => i.SourceOrder ?? -1));
        Assert.Equal(["AFN", "RIN"], submitter.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal([4, 5], submitter.Extensions.Select(e => e.SourceOrder ?? -1));
        Assert.Equal(
            ["SUBM.AFN", "SUBM.RIN"],
            in70.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).Select(d => d.TagPath));
        Assert.Equal(2, in70.Diagnostics.Count);

        // In 5.5.1 a repository has REFN and RIN, a submitter RFN and RIN but no REFN; UID and EXID are 7.0 only.
        var in551 = MappingTestReader.Read(
            "0 @R1@ REPO\n1 NAME A\n1 REFN 42\n2 TYPE user\n1 RIN 7\n1 UID x\n1 EXID y\n"
            + "0 @U1@ SUBM\n1 NAME B\n1 RFN 5\n1 RIN 8\n1 REFN 9\n",
            GedcomSpecVersion.Gedcom551).Document;

        var repository = Assert.Single(in551.Repositories);
        Assert.Equal(
            [(IdentifierKind.Refn, "42", "user"), (IdentifierKind.Rin, "7", null)],
            repository.Identifiers.Select(i => (i.Kind, i.Value, i.Type)));
        Assert.Equal(["UID", "EXID"], repository.Extensions.Select(e => e.Structure.Tag));
        var submitter551 = Assert.Single(in551.Submitters);
        Assert.Equal(
            [(IdentifierKind.Rfn, "5"), (IdentifierKind.Rin, "8")],
            submitter551.Identifiers.Select(i => (i.Kind, i.Value)));
        Assert.Equal(["REFN"], submitter551.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(
            ["REPO.UID", "REPO.EXID", "SUBM.REFN"],
            in551.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).Select(d => d.TagPath));
    }

    [Fact]
    public void IdentifierWithAnExtensionKeepsItOnTheIdentifier()
    {
        var document = MappingTestReader.Read(
            "0 @R1@ REPO\n1 NAME A\n1 REFN 42\n2 _SRC x\n2 TYPE user\n",
            GedcomSpecVersion.Gedcom70).Document;

        var identifier = Assert.Single(Assert.Single(document.Repositories).Identifiers);
        Assert.Equal("user", identifier.Type);
        var extension = Assert.Single(identifier.Extensions);
        Assert.Equal("_SRC", extension.Structure.Tag);
        Assert.Equal(0, extension.SourceOrder);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void ChangeDateCarriesTime(GedcomSpecVersion version)
    {
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n1 NAME A\n1 CHAN\n2 DATE 1 JAN 2020\n3 TIME 12:00:00\n2 _WHO x\n",
            version).Document;

        var change = Assert.IsType<ChangeDate>(Assert.Single(document.Submitters).Change);
        var date = Assert.IsType<GedcomDate>(change.Date);
        Assert.Equal("1 JAN 2020", date.Raw);
        Assert.Equal("12:00:00", date.Time?.Raw);
        Assert.Null(date.Phrase);
        Assert.Equal(1, change.SourceOrder);
        Assert.Equal("_WHO", Assert.Single(change.Extensions).Structure.Tag);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void CreationDateIsSevenOnly()
    {
        var in70 = MappingTestReader.Read(
            "0 @R1@ REPO\n1 NAME A\n1 CREA\n2 DATE 2 FEB 2019\n3 TIME 08:30\n",
            GedcomSpecVersion.Gedcom70).Document;

        var creation = Assert.IsType<CreationDate>(Assert.Single(in70.Repositories).Creation);
        Assert.Equal("2 FEB 2019", creation.Date?.Raw);
        Assert.Equal("08:30", creation.Date?.Time?.Raw);
        Assert.Empty(in70.Diagnostics);

        var in551 = MappingTestReader.Read(
            "0 @R1@ REPO\n1 NAME A\n1 CREA\n2 DATE 2 FEB 2019\n",
            GedcomSpecVersion.Gedcom551).Document;

        var repository = Assert.Single(in551.Repositories);
        Assert.Null(repository.Creation);
        Assert.Equal("CREA", Assert.Single(repository.Extensions).Structure.Tag);
        Assert.Equal([GedcomDiagnosticCode.UnmodelledStandardTag], Codes(in551));
    }

    [Theory]
    [InlineData("3 _QUAL x\n")]
    [InlineData("3 PHRASE about noon\n")]
    [InlineData("3 TIME 12:00\n3 TIME 13:00\n")]
    [InlineData("3 TIME 12:00\n4 _X y\n")]
    public void ChangeDateWithAnUnexpectedSubstructureIsKeptWhole(string substructures)
    {
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n1 NAME A\n1 CHAN\n2 DATE 1 JAN 2020\n" + substructures,
            GedcomSpecVersion.Gedcom70).Document;

        var change = Assert.IsType<ChangeDate>(Assert.Single(document.Submitters).Change);
        Assert.Null(change.Date);
        var kept = Assert.Single(change.Extensions);
        Assert.Equal("DATE", kept.Structure.Tag);
        Assert.Equal(0, kept.SourceOrder);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnexpectedSubstructure, diagnostic.Code);
        Assert.Equal("SUBM.CHAN.DATE", diagnostic.TagPath);
    }

    [Theory]
    [InlineData("2 DATE\n", "", null, new[] { GedcomDiagnosticCode.ValueNotValidHere })]
    [InlineData("2 DATE 1 JAN 2020\n3 TIME\n", "1 JAN 2020", "", new[] { GedcomDiagnosticCode.UnparsedTime })]
    [InlineData("2 DATE\n3 TIME\n", "", "", new[] { GedcomDiagnosticCode.ValueNotValidHere, GedcomDiagnosticCode.UnparsedTime })]
    public void EmptyDateAndTimePayloadsReadAsEmptyText(string date, string raw, string? time, GedcomDiagnosticCode[] codes)
    {
        // MappingTestReader asserts full accounting, so the empty lines are recorded as modelled too.
        var document = MappingTestReader.Read("0 @U1@ SUBM\n1 NAME A\n1 CHAN\n" + date, GedcomSpecVersion.Gedcom70).Document;

        var value = Assert.IsType<GedcomDate>(Assert.Single(document.Submitters).Change?.Date);
        Assert.Equal(raw, value.Raw);
        Assert.Equal(time, value.Time?.Raw);

        // An empty change date is not an exact date, and an empty TIME is unreadable (Plan 4 rulings 11 and 15).
        Assert.Equal(codes, Codes(document));
    }

    [Fact]
    public void VersionWrongSubTagUnderADateKeepsTheWholeDate()
    {
        // PHRASE is a 7.0 tag: under a 5.5.1 DATE the scalar cannot hold it, so the whole DATE is kept (3003, not 3001).
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n1 NAME A\n1 CHAN\n2 DATE 1 JAN 2020\n3 PHRASE New Year\n",
            GedcomSpecVersion.Gedcom551).Document;

        var change = Assert.IsType<ChangeDate>(Assert.Single(document.Submitters).Change);
        Assert.Null(change.Date);
        Assert.Equal("DATE", Assert.Single(change.Extensions).Structure.Tag);
        Assert.Equal([GedcomDiagnosticCode.UnexpectedSubstructure], Codes(document));
    }

    [Fact]
    public void MapsSubmitterRecord()
    {
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n"
            + "1 NAME Jane Doe\n"
            + "1 ADDR 2 Low Road\n"
            + "1 EMAIL jane@example.com\n"
            + "1 LANG en\n"
            + "1 LANG fr\n"
            + "1 _PREF x\n"
            + "1 CHAN\n"
            + "2 DATE 3 MAR 2021\n",
            GedcomSpecVersion.Gedcom70).Document;

        var submitter = Assert.Single(document.Submitters);
        Assert.Equal("@U1@", submitter.Xref);
        Assert.Equal(1, submitter.SourceOrder);
        Assert.Equal("Jane Doe", submitter.Name);
        Assert.Equal("2 Low Road", submitter.Address?.Text);
        Assert.Equal(["jane@example.com"], submitter.Contact?.Emails ?? []);
        Assert.Equal(["en", "fr"], submitter.Languages);
        Assert.Equal("3 MAR 2021", submitter.Change?.Date?.Raw);
        var extension = Assert.Single(submitter.Extensions);
        Assert.Equal("_PREF", extension.Structure.Tag);
        Assert.Equal(5, extension.SourceOrder);
        Assert.DoesNotContain(document.ExtensionRecords, r => r.Structure.Tag == "SUBM");
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsRepositoryRecord()
    {
        var document = MappingTestReader.Read(
            "0 @R1@ REPO\n1 NAME County Archive\n1 ADDR Main Street\n2 CITY Town\n1 PHON 555-0100\n1 REFN A-1\n1 CHAN\n2 DATE 4 APR 2004\n",
            GedcomSpecVersion.Gedcom551).Document;

        var repository = Assert.Single(document.Repositories);
        Assert.Equal("@R1@", repository.Xref);
        Assert.Equal(1, repository.SourceOrder);
        Assert.Equal("County Archive", repository.Name);
        Assert.Equal("Town", repository.Address?.City);
        Assert.Equal(["555-0100"], repository.Contact?.Phones ?? []);
        Assert.Equal("A-1", Assert.Single(repository.Identifiers).Value);
        Assert.Equal("4 APR 2004", repository.Change?.Date?.Raw);
        Assert.Empty(repository.Extensions);
        Assert.DoesNotContain(document.ExtensionRecords, r => r.Structure.Tag == "REPO");
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void SecondNameIsCardinalityExceeded()
    {
        var document = MappingTestReader.Read("0 @R1@ REPO\n1 NAME A\n1 NAME B\n", GedcomSpecVersion.Gedcom70).Document;

        var repository = Assert.Single(document.Repositories);
        Assert.Equal("A", repository.Name);
        Assert.Equal("NAME", Assert.Single(repository.Extensions).Structure.Tag);
        Assert.Equal([GedcomDiagnosticCode.CardinalityExceeded], Codes(document));
    }

    [Theory]
    [InlineData("SUBM")]
    [InlineData("REPO")]
    public void RecordWithoutXrefWarns(string tag)
    {
        var document = MappingTestReader.Read("0 " + tag + "\n1 NAME A\n", GedcomSpecVersion.Gedcom70).Document;

        GedcomRecord record = tag == "SUBM" ? Assert.Single(document.Submitters) : Assert.Single(document.Repositories);
        Assert.Equal("", record.Xref);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.MissingRecordXref, diagnostic.Code);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(tag, diagnostic.TagPath);
    }

    [Theory]
    [InlineData("SUBM")]
    [InlineData("REPO")]
    public void PointerToTheRecordResolves(string tag)
    {
        var record = "0 @U1@ " + tag + "\n1 NAME A\n";
        var kind = tag == "SUBM" ? RecordKind.Submitter : RecordKind.Repository;
        var otherKind = tag == "SUBM" ? RecordKind.Repository : RecordKind.Submitter;

        // Nothing standard points at SUBM or REPO before Tasks 9 (HEAD.SUBM) and 13 (SOUR.REPO), so the pointers are
        // queued by hand, with the kind a rule's target would carry, against a record mapped through the document map.
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(100), null);
        var mapper = new GedcomModelMapper(new GedcomDocument(), context);
        mapper.MapRecord(GedcomStructure.ParseGedcomText(record, GedcomSpecVersion.Gedcom70), 0);
        var pointing = GedcomStructure.ParseGedcomText("0 @P1@ _P\n1 _RIGHT @U1@\n1 _WRONG @U1@\n", GedcomSpecVersion.Gedcom70);
        context.BeginRecord(pointing);

        // A pointer's tag path is the path of its parent plus its tag; MapRecord would put the record's tag on it.
        context.PushPath(pointing.Tag);
        context.Pointer(pointing.Children[0], new MapScope(context, 0, "_RIGHT", kind));
        context.Pointer(pointing.Children[1], new MapScope(context, 1, "_WRONG", otherKind));
        mapper.Complete();

        // The right kind resolves silently; the other kind proves the record was indexed as a typed record.
        var diagnostic = Assert.Single(context.Diagnostics.Items);
        Assert.Equal(GedcomDiagnosticCode.PointerTargetMismatch, diagnostic.Code);
        Assert.Equal("_P._WRONG", diagnostic.TagPath);
    }
}
