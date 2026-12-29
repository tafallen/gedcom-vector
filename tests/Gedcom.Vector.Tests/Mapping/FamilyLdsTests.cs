using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

public class FamilyLdsTests
{
    private static readonly (string Tag, FamilyEventKind Kind)[] EventTags =
    [
        ("ANUL", FamilyEventKind.Annulment),
        ("CENS", FamilyEventKind.Census),
        ("DIV", FamilyEventKind.Divorce),
        ("DIVF", FamilyEventKind.DivorceFiled),
        ("ENGA", FamilyEventKind.Engagement),
        ("MARB", FamilyEventKind.MarriageBanns),
        ("MARC", FamilyEventKind.MarriageContract),
        ("MARL", FamilyEventKind.MarriageLicense),
        ("MARR", FamilyEventKind.Marriage),
        ("MARS", FamilyEventKind.MarriageSettlement),
        ("EVEN", FamilyEventKind.Event),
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

    private static Family ReadFamily(string body, GedcomSpecVersion version, out GedcomDocument document)
    {
        document = MappingTestReader.Read(body, version).Document;
        return Assert.Single(document.Families);
    }

    private static Individual ReadIndividual(string body, GedcomSpecVersion version, out GedcomDocument document)
    {
        document = MappingTestReader.Read(body, version).Document;
        return Assert.Single(document.Individuals);
    }

    private static GedcomDiagnostic Single(GedcomDocument document, GedcomDiagnosticCode code) =>
        Assert.Single(document.Diagnostics, d => d.Code == code);

    [Fact]
    public void MapsSpousesAndChildrenWithPhrases()
    {
        const string body =
            "0 @F1@ FAM\n"
            + "1 HUSB @I1@\n"
            + "2 PHRASE the groom\n"
            + "1 WIFE @I2@\n"
            + "1 CHIL @I3@\n"
            + "2 PHRASE eldest\n"
            + "1 CHIL @I4@\n"
            + "0 @I1@ INDI\n0 @I2@ INDI\n0 @I3@ INDI\n0 @I4@ INDI\n";
        var family = ReadFamily(body, GedcomSpecVersion.Gedcom70, out var document);

        Assert.Equal("@F1@", family.Xref);
        Assert.Equal(1, family.SourceOrder);
        Assert.Equal("@I1@", family.Husband?.Xref);
        Assert.Equal("the groom", family.Husband?.Phrase);
        Assert.Equal(0, family.Husband?.SourceOrder);
        Assert.Equal("@I2@", family.Wife?.Xref);
        Assert.Null(family.Wife?.Phrase);
        Assert.Equal(["@I3@", "@I4@"], family.Children.Select(c => c.Xref));
        Assert.Equal(["eldest", null], family.Children.Select(c => c.Phrase));
        Assert.Equal([2, 3], family.Children.Select(c => c.SourceOrder));
        Assert.Empty(family.Extensions);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsSpousesAndChildren551AndPhraseIsAnExtension()
    {
        const string body =
            "0 @F1@ FAM\n"
            + "1 HUSB @I1@\n"
            + "2 PHRASE the groom\n"
            + "1 WIFE @I2@\n"
            + "1 CHIL @I3@\n"
            + "0 @I1@ INDI\n0 @I2@ INDI\n0 @I3@ INDI\n";
        var family = ReadFamily(body, GedcomSpecVersion.Gedcom551, out var document);

        Assert.Equal("@I1@", family.Husband?.Xref);
        Assert.Null(family.Husband?.Phrase);
        Assert.Equal("PHRASE", Assert.Single(family.Husband!.Extensions).Structure.Tag);
        Assert.Equal("@I2@", family.Wife?.Xref);
        Assert.Equal("@I3@", Assert.Single(family.Children).Xref);
        var diagnostic = Single(document, GedcomDiagnosticCode.UnmodelledStandardTag);
        Assert.Equal("FAM.HUSB.PHRASE", diagnostic.TagPath);
        Assert.Single(document.Diagnostics);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void HusbWithoutPointerIsExtension(GedcomSpecVersion version)
    {
        // Review Focus 4: a payload of the wrong kind is an extension plus InvalidPayload, never mapped then dropped.
        const string body =
            "0 @F1@ FAM\n"
            + "1 HUSB\n"
            + "1 WIFE Jane\n"
            + "1 CHIL\n"
            + "1 HUSB @I1@\n"
            + "0 @I1@ INDI\n";
        var family = ReadFamily(body, version, out var document);

        Assert.Equal(["HUSB", "WIFE", "CHIL"], family.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal([0, 1, 2], family.Extensions.Select(e => e.SourceOrder));
        Assert.Null(family.Wife);
        Assert.Empty(family.Children);
        Assert.Equal("@I1@", family.Husband?.Xref);
        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.InvalidPayload));
        Assert.Equal(["FAM.HUSB", "FAM.WIFE", "FAM.CHIL"], document.Diagnostics.Select(d => d.TagPath));
        Assert.Equal(3, document.Diagnostics.Count);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void SecondSpouseIsCardinalityExceeded(GedcomSpecVersion version)
    {
        var family = ReadFamily("0 @F1@ FAM\n1 HUSB @I1@\n1 HUSB @I2@\n1 WIFE @I2@\n1 WIFE @I1@\n0 @I1@ INDI\n0 @I2@ INDI\n", version, out var document);

        Assert.Equal("@I1@", family.Husband?.Xref);
        Assert.Equal("@I2@", family.Wife?.Xref);
        Assert.Equal(["HUSB", "WIFE"], family.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(2, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded));
        Assert.Equal(2, document.Diagnostics.Count);
    }

    [Theory]
    [MemberData(nameof(EventRows))]
    public void MapsEveryFamilyEventKind(GedcomSpecVersion version, string tag, FamilyEventKind kind)
    {
        var payload = kind == FamilyEventKind.Event ? "a description" : "Y";
        var family = ReadFamily(
            "0 @F1@ FAM\n1 " + tag + " " + payload + "\n2 TYPE t\n2 DATE 1 JAN 1900\n2 PLAC Paris, France\n2 HUSB\n3 AGE 30y\n2 WIFE\n3 AGE 25y\n2 NOTE n\n",
            version,
            out var document);

        var mapped = Assert.Single(family.Events);
        Assert.Empty(family.Attributes);
        Assert.Empty(family.Extensions);
        Assert.Equal(kind, mapped.Kind);
        Assert.Equal(payload, mapped.Value);
        Assert.Equal(kind != FamilyEventKind.Event, mapped.Occurred);
        Assert.Equal(0, mapped.SourceOrder);
        Assert.Equal("t", mapped.Detail.Type);
        Assert.Equal("1 JAN 1900", mapped.Detail.Date?.Raw);
        Assert.Equal("Paris, France", mapped.Detail.Place?.Name);
        Assert.Equal("30y", mapped.HusbandAge?.Raw);
        Assert.Equal("25y", mapped.WifeAge?.Raw);
        Assert.Equal("n", Assert.Single(mapped.Detail.Notes).Text);
        Assert.Empty(mapped.Extensions);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void FamilyEventsWithoutPayloadAreNotOccurred()
    {
        var family = ReadFamily("0 @F1@ FAM\n1 MARR\n2 DATE 1900\n1 DIV Y\n", GedcomSpecVersion.Gedcom551, out var document);

        Assert.Equal([false, true], family.Events.Select(e => e.Occurred));
        Assert.Null(family.Events[0].Value);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void NonYFamilyEventPayloadIsKeptWithWarning(GedcomSpecVersion version)
    {
        var family = ReadFamily("0 @F1@ FAM\n1 MARR secret text\n1 EVEN described\n1 DIV @I1@\n0 @I1@ INDI\n", version, out var document);

        Assert.Equal([FamilyEventKind.Marriage, FamilyEventKind.Event], family.Events.Select(e => e.Kind));
        Assert.Equal(["secret text", "described"], family.Events.Select(e => e.Value));
        Assert.False(family.Events[0].Occurred);
        Assert.Equal("DIV", Assert.Single(family.Extensions).Structure.Tag);
        Assert.Equal(["FAM.MARR", "FAM.DIV"], document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.InvalidPayload).Select(d => d.TagPath));
        Assert.Equal(2, document.Diagnostics.Count);
        Assert.DoesNotContain(document.Diagnostics, d => d.ToString().Contains("secret", StringComparison.Ordinal));
    }

    [Fact]
    public void FamilyEventsAndExtensionsKeepFileOrder()
    {
        // Review Focus 5: interleaved extensions keep their place among the parent's children.
        var family = ReadFamily("0 @F1@ FAM\n1 MARR\n1 _MILT x\n1 DIV\n1 RESI here\n1 _UID y\n", GedcomSpecVersion.Gedcom70, out var document);

        Assert.Equal([0, 2], family.Events.Select(e => e.SourceOrder));
        Assert.Equal(3, Assert.Single(family.Attributes).SourceOrder);
        Assert.Equal(["_MILT", "_UID"], family.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal([1, 4], family.Extensions.Select(e => e.SourceOrder));
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsHusbandAndWifeAges70()
    {
        const string body =
            "0 @F1@ FAM\n"
            + "1 MARR\n"
            + "2 HUSB\n"
            + "3 AGE 25y\n"
            + "4 PHRASE about twenty five\n"
            + "2 WIFE\n"
            + "3 AGE 22y\n"
            + "1 RESI home\n"
            + "2 HUSB\n"
            + "3 AGE 40y\n";
        var family = ReadFamily(body, GedcomSpecVersion.Gedcom70, out var document);

        var marriage = Assert.Single(family.Events);
        Assert.Equal("25y", marriage.HusbandAge?.Raw);
        Assert.Equal("about twenty five", marriage.HusbandAge?.Phrase);
        Assert.Equal("22y", marriage.WifeAge?.Raw);
        Assert.Null(marriage.WifeAge?.Phrase);
        Assert.Empty(marriage.Extensions);
        var residence = Assert.Single(family.Attributes);
        Assert.Equal("40y", residence.HusbandAge?.Raw);
        Assert.Null(residence.WifeAge);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsHusbandAndWifeAges551()
    {
        var family = ReadFamily("0 @F1@ FAM\n1 ENGA\n2 HUSB\n3 AGE 25y\n2 WIFE\n3 AGE 22y\n1 RESI\n2 WIFE\n3 AGE 41y\n", GedcomSpecVersion.Gedcom551, out var document);

        var engagement = Assert.Single(family.Events);
        Assert.Equal("25y", engagement.HusbandAge?.Raw);
        Assert.Equal("22y", engagement.WifeAge?.Raw);
        Assert.Equal("41y", Assert.Single(family.Attributes).WifeAge?.Raw);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70, "2 HUSB\n3 AGE 25y\n3 _X z\n")]
    [InlineData(GedcomSpecVersion.Gedcom70, "2 HUSB\n3 AGE 25y\n4 _Y z\n")]
    [InlineData(GedcomSpecVersion.Gedcom70, "2 HUSB\n3 AGE 25y\n3 AGE 26y\n")]
    [InlineData(GedcomSpecVersion.Gedcom70, "2 HUSB\n3 NOTE n\n")]
    [InlineData(GedcomSpecVersion.Gedcom551, "2 HUSB\n3 AGE 25y\n4 PHRASE about\n")]
    [InlineData(GedcomSpecVersion.Gedcom551, "2 HUSB\n3 AGE 25y\n3 NOTE n\n")]
    public void HusbandWithAnotherChildIsKeptWhole(GedcomSpecVersion version, string husband)
    {
        var family = ReadFamily("0 @F1@ FAM\n1 MARR\n" + husband + "2 WIFE\n3 AGE 22y\n", version, out var document);

        var marriage = Assert.Single(family.Events);
        Assert.Null(marriage.HusbandAge);
        Assert.Equal("22y", marriage.WifeAge?.Raw);
        var kept = Assert.Single(marriage.Extensions);
        Assert.Equal("HUSB", kept.Structure.Tag);
        Assert.Equal(0, kept.SourceOrder);
        var diagnostic = Single(document, GedcomDiagnosticCode.UnexpectedSubstructure);
        Assert.Equal("FAM.MARR.HUSB", diagnostic.TagPath);
        Assert.Single(document.Diagnostics);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void SpouseOfAnEventWithAPayloadOrNoAgeIsAnExtension(GedcomSpecVersion version)
    {
        var family = ReadFamily("0 @F1@ FAM\n1 MARR\n2 HUSB 25y\n3 AGE 25y\n2 WIFE\n2 WIFE @I1@\n0 @I1@ INDI\n", version, out var document);

        var marriage = Assert.Single(family.Events);
        Assert.Null(marriage.HusbandAge);
        Assert.Null(marriage.WifeAge);
        Assert.Equal(["HUSB", "WIFE", "WIFE"], marriage.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(["FAM.MARR.HUSB", "FAM.MARR.WIFE", "FAM.MARR.WIFE"], document.Diagnostics.Select(d => d.TagPath));

        // The second WIFE is a repeat of a single child, whether or not the first was readable.
        Assert.Equal(
            [GedcomDiagnosticCode.InvalidPayload, GedcomDiagnosticCode.InvalidPayload, GedcomDiagnosticCode.CardinalityExceeded],
            document.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void SecondSpouseAgeIsCardinalityExceeded()
    {
        var family = ReadFamily("0 @F1@ FAM\n1 MARR\n2 HUSB\n3 AGE 25y\n2 HUSB\n3 AGE 26y\n", GedcomSpecVersion.Gedcom70, out var document);

        var marriage = Assert.Single(family.Events);
        Assert.Equal("25y", marriage.HusbandAge?.Raw);
        Assert.Equal("HUSB", Assert.Single(marriage.Extensions).Structure.Tag);
        Single(document, GedcomDiagnosticCode.CardinalityExceeded);
    }

    [Fact]
    public void Nchi551IsFamilyAttribute()
    {
        const string body =
            "0 @F1@ FAM\n"
            + "1 NCHI 3\n"
            + "2 DATE 1900\n"
            + "2 _X y\n"
            + "0 @F2@ FAM\n"
            + "1 NCHI 2\n"
            + "1 NCHI 4\n"
            + "1 RESI\n"
            + "2 DATE 1901\n"
            + "1 FACT old\n";
        var document = MappingTestReader.Read(body, GedcomSpecVersion.Gedcom551).Document;

        var first = document.Families[0];
        var count = Assert.Single(first.Attributes);
        Assert.Equal(FamilyAttributeKind.ChildCount, count.Kind);
        Assert.Equal("3", count.Value);
        Assert.Equal(0, count.SourceOrder);
        Assert.Null(count.Detail.Date);
        Assert.Equal(["DATE", "_X"], count.Extensions.Select(e => e.Structure.Tag));
        Assert.Empty(first.Events);

        // 5.5.1 allows one NCHI, but Attributes is a list, so the second is mapped with RepeatedBeyondCardinality.
        var second = document.Families[1];
        Assert.Equal(
            [FamilyAttributeKind.ChildCount, FamilyAttributeKind.ChildCount, FamilyAttributeKind.Residence],
            second.Attributes.Select(a => a.Kind));
        Assert.Equal("2", second.Attributes[0].Value);
        Assert.Equal("4", second.Attributes[1].Value);
        Assert.Equal(1, second.Attributes[1].SourceOrder);
        Assert.Equal("1901", second.Attributes[2].Detail.Date?.Raw);
        Assert.Equal(["FACT"], second.Extensions.Select(e => e.Structure.Tag));

        Assert.Equal(
            [GedcomDiagnosticCode.UnmodelledStandardTag, GedcomDiagnosticCode.RepeatedBeyondCardinality, GedcomDiagnosticCode.UnmodelledStandardTag],
            document.Diagnostics.Select(d => d.Code));
        Assert.Equal(["FAM.NCHI.DATE", "FAM.NCHI", "FAM.FACT"], document.Diagnostics.Select(d => d.TagPath));
    }

    [Fact]
    public void RepeatedNchiMappedRaisesRepeatedBeyondCardinality()
    {
        // The repeat is mapped with its own substructures (an extension is kept inside it), so only 3010 is raised for it.
        var family = ReadFamily("0 @F1@ FAM\n1 NCHI 2\n1 NCHI 4\n2 _X y\n", GedcomSpecVersion.Gedcom551, out var document);

        Assert.Equal(["2", "4"], family.Attributes.Select(a => a.Value));
        Assert.Empty(family.Extensions);
        Assert.Equal([GedcomDiagnosticCode.RepeatedBeyondCardinality], document.Diagnostics.Select(d => d.Code));
        Assert.Equal(["FAM.NCHI"], document.Diagnostics.Select(d => d.TagPath));
    }

    [Fact]
    public void RepeatedNchiKeptWholeRaisesOnlyInvalidPayload()
    {
        // A pointer payload is the wrong shape, so the repeat is kept whole on the family and 3010 does not apply.
        var family = ReadFamily("0 @F1@ FAM\n1 NCHI 2\n1 NCHI @X1@\n", GedcomSpecVersion.Gedcom551, out var document);

        Assert.Equal(["2"], family.Attributes.Select(a => a.Value));
        Assert.Equal("NCHI", Assert.Single(family.Extensions).Structure.Tag);
        Assert.Equal([GedcomDiagnosticCode.InvalidPayload], document.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void Nchi70IsARepeatableFamilyAttributeWithDetail()
    {
        const string body =
            "0 @F1@ FAM\n"
            + "1 NCHI 3\n"
            + "2 DATE 1900\n"
            + "2 HUSB\n"
            + "3 AGE 30y\n"
            + "2 SNOTE @VOID@\n"
            + "1 NCHI 4\n"
            + "1 RESI here\n"
            + "2 ADDR\n"
            + "3 CITY Leeds\n"
            + "1 FACT a fact\n"
            + "2 TYPE Pet\n"
            + "2 UID 5f1e3ba8-6e33-4d2f-84f6-7d1b0d0c0a77\n";
        var family = ReadFamily(body, GedcomSpecVersion.Gedcom70, out var document);

        Assert.Equal(
            [FamilyAttributeKind.ChildCount, FamilyAttributeKind.ChildCount, FamilyAttributeKind.Residence, FamilyAttributeKind.Fact],
            family.Attributes.Select(a => a.Kind));
        Assert.Equal(["3", "4", "here", "a fact"], family.Attributes.Select(a => a.Value));
        Assert.Equal("1900", family.Attributes[0].Detail.Date?.Raw);
        Assert.Equal("30y", family.Attributes[0].HusbandAge?.Raw);
        Assert.Single(family.Attributes[0].Detail.Notes);
        Assert.Equal("Leeds", family.Attributes[2].Detail.Address?.City);
        Assert.Equal("Pet", family.Attributes[3].Detail.Type);
        Assert.Single(family.Attributes[3].Detail.Uids);
        Assert.Empty(family.Extensions);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void SevenOnlyFamilyStructuresAreExtensionsIn551()
    {
        const string body =
            "0 @F1@ FAM\n"
            + "1 FACT x\n"
            + "1 NO DIV\n"
            + "1 ASSO @I1@\n"
            + "1 MARR\n"
            + "2 ASSO @I1@\n"
            + "2 SDATE 1900\n"
            + "2 UID u\n"
            + "0 @I1@ INDI\n";
        var family = ReadFamily(body, GedcomSpecVersion.Gedcom551, out var document);

        Assert.Equal(["FACT", "NO", "ASSO"], family.Extensions.Select(e => e.Structure.Tag));
        Assert.Empty(family.NonEvents);
        Assert.Empty(family.Associations);
        var marriage = Assert.Single(family.Events);
        Assert.Equal(["ASSO", "SDATE", "UID"], marriage.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(6, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag));
        Assert.Equal(6, document.Diagnostics.Count);
    }

    [Fact]
    public void MapsFamilyRecordSubstructures70()
    {
        const string body =
            "0 @F1@ FAM\n"
            + "1 RESN LOCKED\n"
            + "1 NO DIV\n"
            + "2 DATE FROM 1900 TO 1910\n"
            + "3 PHRASE decade\n"
            + "2 NOTE not divorced\n"
            + "1 ASSO @I1@\n"
            + "2 ROLE WITN\n"
            + "1 SUBM @U1@\n"
            + "1 SUBM @U1@\n"
            + "1 SOUR @VOID@\n"
            + "1 OBJE @VOID@\n"
            + "1 NOTE family note\n"
            + "1 SNOTE @VOID@\n"
            + "1 REFN ref1\n"
            + "1 UID 5f1e3ba8-6e33-4d2f-84f6-7d1b0d0c0a77\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "1 CREA\n"
            + "2 DATE 1 JAN 1999\n"
            + "1 _X ext\n"
            + "0 @I1@ INDI\n"
            + "0 @U1@ SUBM\n";
        var family = ReadFamily(body, GedcomSpecVersion.Gedcom70, out var document);

        Assert.Equal(Restriction.Locked, family.Restriction?.Known);
        var none = Assert.Single(family.NonEvents);
        Assert.Equal(EventAttributeType.Divorce, none.Kind.Known);
        Assert.Equal("FROM 1900 TO 1910", none.Date?.Raw);
        Assert.Equal("decade", none.Date?.Phrase);
        Assert.Single(none.Notes);
        var association = Assert.Single(family.Associations);
        Assert.Equal("@I1@", association.IndividualXref);
        Assert.Equal(AssociationRole.Witness, association.Role?.Known);
        Assert.Equal(["@U1@", "@U1@"], family.SubmitterXrefs);
        Assert.Single(family.Citations);
        Assert.Single(family.Media);
        Assert.Equal(2, family.Notes.Count);
        Assert.Equal(2, family.Identifiers.Count);
        Assert.Equal("1 JAN 2000", family.Change?.Date?.Raw);
        Assert.Equal("1 JAN 1999", family.Creation?.Date?.Raw);
        Assert.Equal("_X", Assert.Single(family.Extensions).Structure.Tag);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsFamilyRecordSubstructures551()
    {
        const string body =
            "0 @F1@ FAM\n"
            + "1 RESN privacy\n"
            + "1 SUBM @U1@\n"
            + "1 SOUR @VOID@\n"
            + "1 OBJE @VOID@\n"
            + "1 NOTE family note\n"
            + "1 REFN ref1\n"
            + "2 TYPE kind\n"
            + "1 RIN 77\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "0 @U1@ SUBM\n";
        var family = ReadFamily(body, GedcomSpecVersion.Gedcom551, out var document);

        Assert.Equal(Restriction.Privacy, family.Restriction?.Known);
        Assert.Equal("@U1@", Assert.Single(family.SubmitterXrefs));
        Assert.Single(family.Citations);
        Assert.Single(family.Media);
        Assert.Equal("family note", Assert.Single(family.Notes).Text);
        Assert.Equal([IdentifierKind.Refn, IdentifierKind.Rin], family.Identifiers.Select(i => i.Kind));
        Assert.Equal("1 JAN 2000", family.Change?.Date?.Raw);
        Assert.Empty(family.Extensions);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void SecondRestrictionIsExtension(GedcomSpecVersion version)
    {
        var family = ReadFamily("0 @F1@ FAM\n1 RESN LOCKED\n1 RESN PRIVACY\n", version, out var document);

        Assert.Equal(Restriction.Locked, family.Restriction?.Known);
        Assert.Equal("RESN", Assert.Single(family.Extensions).Structure.Tag);
        Single(document, GedcomDiagnosticCode.CardinalityExceeded);
    }

    [Fact]
    public void RecordWithoutXrefWarns()
    {
        var document = MappingTestReader.Read("0 FAM\n1 MARR\n", GedcomSpecVersion.Gedcom70).Document;

        var family = Assert.Single(document.Families);
        Assert.Equal("", family.Xref);
        Assert.Equal(GedcomDiagnosticCode.MissingRecordXref, Assert.Single(document.Diagnostics).Code);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void FamilyPointersResolve(GedcomSpecVersion version)
    {
        // The carry from Tasks 10 and 11: a pointer to a FAM record names a typed family, so there is no 3007.
        var body =
            "0 @I1@ INDI\n"
            + "1 FAMC @F1@\n"
            + "2 PEDI birth\n"
            + "1 FAMS @F1@\n"
            + "1 ADOP\n"
            + "2 FAMC @F1@\n"
            + "3 ADOP BOTH\n"
            + "1 BIRT\n"
            + "2 FAMC @F1@\n"
            + "1 SLGC\n"
            + "2 FAMC @F1@\n"
            + "0 @F1@ FAM\n"
            + "1 HUSB @I1@\n"
            + "1 WIFE @I1@\n"
            + "1 CHIL @I1@\n"
            + "1 SUBM @U1@\n"
            + (version == GedcomSpecVersion.Gedcom70 ? "1 ASSO @I1@\n" : string.Empty)
            + "0 @U1@ SUBM\n";
        var document = MappingTestReader.Read(body, version).Document;

        Assert.Empty(document.Diagnostics);
        Assert.Single(document.Families);
    }

    [Fact]
    public void FamilyPointersToTheWrongKindAreMismatches()
    {
        var document = MappingTestReader.Read(
            "0 @I1@ INDI\n1 FAMC @I1@\n1 FAMS @U1@\n0 @F1@ FAM\n1 HUSB @F1@\n1 CHIL @U1@\n1 SUBM @I1@\n0 @U1@ SUBM\n",
            GedcomSpecVersion.Gedcom70).Document;

        Assert.Equal(5, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.PointerTargetMismatch));
        Assert.Equal(["INDI.FAMC", "INDI.FAMS", "FAM.HUSB", "FAM.CHIL", "FAM.SUBM"], document.Diagnostics.Select(d => d.TagPath));
        Assert.Equal(5, document.Diagnostics.Count);
    }

    [Fact]
    public void MapsIndividualOrdinances70()
    {
        const string body =
            "0 @I1@ INDI\n"
            + "1 BAPL\n"
            + "2 DATE 1 JAN 1900\n"
            + "2 TEMP SLAKE\n"
            + "2 PLAC Salt Lake City, Utah\n"
            + "2 STAT COMPLETED\n"
            + "3 DATE 2 JAN 1900\n"
            + "4 TIME 12:00:00\n"
            + "2 NOTE a note\n"
            + "2 SNOTE @VOID@\n"
            + "2 SOUR @VOID@\n"
            + "2 _X y\n"
            + "1 CONL\n"
            + "2 STAT PRE_1970\n"
            + "1 ENDL\n"
            + "2 DATE 1900\n"
            + "1 INIL\n"
            + "2 TEMP LOGAN\n"
            + "2 STAT DNS_CAN\n"
            + "1 SLGC\n"
            + "2 FAMC @F1@\n"
            + "2 STAT CHILD\n"
            + "0 @F1@ FAM\n";
        var individual = ReadIndividual(body, GedcomSpecVersion.Gedcom70, out var document);

        Assert.Equal(
            [LdsOrdinanceKind.Bapl, LdsOrdinanceKind.Conl, LdsOrdinanceKind.Endl, LdsOrdinanceKind.Inil, LdsOrdinanceKind.Slgc],
            individual.LdsOrdinances.Select(o => o.Kind));
        Assert.Equal([0, 1, 2, 3, 4], individual.LdsOrdinances.Select(o => o.SourceOrder));
        Assert.Empty(individual.Extensions);

        var baptism = individual.LdsOrdinances[0];
        Assert.Equal("1 JAN 1900", baptism.Date?.Raw);
        Assert.Equal("SLAKE", baptism.Temple);
        Assert.Equal("Salt Lake City, Utah", baptism.Place?.Name);
        Assert.Equal(OrdinanceStatus.Completed, baptism.Status?.Known);
        Assert.Equal("2 JAN 1900", baptism.StatusDate?.Raw);
        Assert.Equal("12:00:00", baptism.StatusDate?.Time?.Raw);
        Assert.Equal(2, baptism.Notes.Count);
        Assert.Single(baptism.Citations);
        Assert.Null(baptism.FamilyXref);
        Assert.Equal("_X", Assert.Single(baptism.Extensions).Structure.Tag);

        Assert.Equal(OrdinanceStatus.Pre1970, individual.LdsOrdinances[1].Status?.Known);
        Assert.Null(individual.LdsOrdinances[1].StatusDate);
        Assert.Equal("1900", individual.LdsOrdinances[2].Date?.Raw);
        Assert.Equal("LOGAN", individual.LdsOrdinances[3].Temple);
        Assert.Equal(OrdinanceStatus.DnsCan, individual.LdsOrdinances[3].Status?.Known);
        Assert.Equal("@F1@", individual.LdsOrdinances[4].FamilyXref);
        Assert.Equal(OrdinanceStatus.Child, individual.LdsOrdinances[4].Status?.Known);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsIndividualOrdinances551()
    {
        const string body =
            "0 @I1@ INDI\n"
            + "1 BAPL\n"
            + "2 DATE 1 JAN 1900\n"
            + "2 TEMP SLAKE\n"
            + "2 PLAC Salt Lake City, Utah\n"
            + "2 STAT BIC\n"
            + "3 DATE 2 JAN 1900\n"
            + "2 NOTE a note\n"
            + "2 SOUR @S1@\n"
            + "1 CONL\n"
            + "2 STAT PRE-1970\n"
            + "1 ENDL\n"
            + "2 STAT DNS/CAN\n"
            + "1 INIL\n"
            + "2 TEMP LOGAN\n"
            + "1 SLGC\n"
            + "2 FAMC @F1@\n"
            + "2 SNOTE @N1@\n"
            + "0 @F1@ FAM\n";
        var individual = ReadIndividual(body, GedcomSpecVersion.Gedcom551, out var document);

        Assert.Equal([LdsOrdinanceKind.Bapl, LdsOrdinanceKind.Conl, LdsOrdinanceKind.Endl, LdsOrdinanceKind.Slgc], individual.LdsOrdinances.Select(o => o.Kind));
        Assert.Equal([0, 1, 2, 4], individual.LdsOrdinances.Select(o => o.SourceOrder));
        var baptism = individual.LdsOrdinances[0];
        Assert.Equal("SLAKE", baptism.Temple);
        Assert.Equal(OrdinanceStatus.Bic, baptism.Status?.Known);
        Assert.Equal("2 JAN 1900", baptism.StatusDate?.Raw);
        Assert.Equal("a note", Assert.Single(baptism.Notes).Text);
        Assert.Equal("@S1@", Assert.Single(baptism.Citations).SourceXref);
        Assert.Equal(OrdinanceStatus.Pre1970, individual.LdsOrdinances[1].Status?.Known);
        Assert.Equal("PRE-1970", individual.LdsOrdinances[1].Status?.Raw);
        Assert.Equal(OrdinanceStatus.DnsCan, individual.LdsOrdinances[2].Status?.Known);
        Assert.Equal("@F1@", individual.LdsOrdinances[3].FamilyXref);

        // INIL is 7.0 only, and SNOTE under an ordinance is too.
        Assert.Equal("INIL", Assert.Single(individual.Extensions).Structure.Tag);
        Assert.Equal(3, individual.Extensions[0].SourceOrder);
        Assert.Equal("SNOTE", Assert.Single(individual.LdsOrdinances[3].Extensions).Structure.Tag);
        Assert.Equal(["INDI.INIL", "INDI.SLGC.SNOTE"], document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).Select(d => d.TagPath));
        Assert.Equal(2, document.Diagnostics.Count(d => d.Code != GedcomDiagnosticCode.DanglingPointer));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70, "COMPLETED", OrdinanceStatus.Completed)]
    [InlineData(GedcomSpecVersion.Gedcom551, "DNS/CAN", OrdinanceStatus.DnsCan)]
    public void MapsSpouseSealing(GedcomSpecVersion version, string status, OrdinanceStatus expected)
    {
        var body =
            "0 @F1@ FAM\n"
            + "1 SLGS\n"
            + "2 DATE 5 MAY 1950\n"
            + "2 TEMP LOGAN\n"
            + "2 PLAC Logan, Utah\n"
            + "2 STAT " + status + "\n"
            + "3 DATE 6 MAY 1950\n"
            + "2 NOTE sealed\n"
            + "2 FAMC @F1@\n"
            + "1 SLGS\n"
            + "2 STAT CANCELED\n";
        var family = ReadFamily(body, version, out var document);

        Assert.Equal(2, family.LdsSpouseSealings.Count);
        var sealing = family.LdsSpouseSealings[0];
        Assert.Equal(LdsOrdinanceKind.Slgs, sealing.Kind);
        Assert.Equal(0, sealing.SourceOrder);
        Assert.Equal("5 MAY 1950", sealing.Date?.Raw);
        Assert.Equal("LOGAN", sealing.Temple);
        Assert.Equal("Logan, Utah", sealing.Place?.Name);
        Assert.Equal(expected, sealing.Status?.Known);
        Assert.Equal(status, sealing.Status?.Raw);
        Assert.Equal("6 MAY 1950", sealing.StatusDate?.Raw);
        Assert.Equal("sealed", Assert.Single(sealing.Notes).Text);
        Assert.Null(sealing.FamilyXref);

        // FAMC belongs to SLGC only.
        Assert.Equal("FAMC", Assert.Single(sealing.Extensions).Structure.Tag);
        Assert.Equal(OrdinanceStatus.Canceled, family.LdsSpouseSealings[1].Status?.Known);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, diagnostic.Code);
        Assert.Equal("FAM.SLGS.FAMC", diagnostic.TagPath);
        Assert.Empty(family.Extensions);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void UnknownOrdinanceStatusWarns(GedcomSpecVersion version)
    {
        var individual = ReadIndividual("0 @I1@ INDI\n1 BAPL\n2 STAT MAYBE\n1 CONL\n2 STAT _CUSTOM\n1 ENDL\n2 STAT\n", version, out var document);

        var maybe = individual.LdsOrdinances[0].Status;
        Assert.Equal("MAYBE", maybe?.Raw);
        Assert.Null(maybe?.Known);
        var custom = individual.LdsOrdinances[1].Status;
        Assert.Equal("_CUSTOM", custom?.Raw);
        Assert.Null(custom?.Known);
        Assert.Equal("", individual.LdsOrdinances[2].Status?.Raw);

        var warnings = document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnknownEnumValue).ToArray();
        Assert.Equal("INDI.BAPL.STAT", warnings[0].TagPath);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, warnings[0].Severity);
        Assert.DoesNotContain(document.Diagnostics, d => d.ToString().Contains("MAYBE", StringComparison.Ordinal));
        Assert.DoesNotContain(warnings, d => d.TagPath == "INDI.CONL.STAT");
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void StatusKeepsWhatIsUnderItAsStatusExtensions(GedcomSpecVersion version)
    {
        const string body =
            "0 @I1@ INDI\n"
            + "1 BAPL\n"
            + "2 STAT COMPLETED\n"
            + "3 DATE 2 JAN 1900\n"
            + "3 _X y\n"
            + "4 _Z w\n"
            + "1 CONL\n"
            + "2 STAT COMPLETED\n"
            + "3 DATE 3 JAN 1900\n"
            + "3 DATE 4 JAN 1900\n"
            + "1 ENDL\n"
            + "2 STAT COMPLETED\n"
            + "3 DATE 3 JAN 1900\n"
            + "4 _Y z\n"
            + "1 SLGC\n"
            + "2 STAT COMPLETED\n"
            + "3 TEMP LOGAN\n";
        var individual = ReadIndividual(body, version, out var document);

        var ordinances = individual.LdsOrdinances;
        Assert.All(ordinances, o => Assert.Equal(OrdinanceStatus.Completed, o.Status?.Known));
        Assert.All(ordinances, o => Assert.Empty(o.Extensions));
        Assert.Equal(["2 JAN 1900", "3 JAN 1900", null, null], ordinances.Select(o => o.StatusDate?.Raw));
        Assert.Equal(["_X", "DATE", "DATE", "TEMP"], ordinances.Select(o => Assert.Single(o.StatusExtensions).Structure.Tag));
        Assert.Equal([1, 1, 0, 0], ordinances.Select(o => o.StatusExtensions[0].SourceOrder));
        Assert.Equal(
            [
                (GedcomDiagnosticCode.CardinalityExceeded, "INDI.CONL.STAT.DATE"),
                (GedcomDiagnosticCode.UnexpectedSubstructure, "INDI.ENDL.STAT.DATE"),
                (GedcomDiagnosticCode.UnmodelledStandardTag, "INDI.SLGC.STAT.TEMP"),
            ],
            document.Diagnostics.Select(d => (d.Code, d.TagPath)));

        var text = GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { TargetVersion = version }, out _);
        Assert.Contains(body, text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void StatusDateWithAPhraseIsAStatusExtension()
    {
        // The status date is DATE-exact: it has TIME but no PHRASE.
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BAPL\n2 STAT COMPLETED\n3 DATE 1900\n4 PHRASE early\n",
            GedcomSpecVersion.Gedcom70,
            out var document);

        var baptism = Assert.Single(individual.LdsOrdinances);
        Assert.Equal(OrdinanceStatus.Completed, baptism.Status?.Known);
        Assert.Null(baptism.StatusDate);
        Assert.Empty(baptism.Extensions);
        Assert.Equal("DATE", Assert.Single(baptism.StatusExtensions).Structure.Tag);
        Single(document, GedcomDiagnosticCode.UnexpectedSubstructure);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void OrdinanceStructuresFollowTheirOwnCardinality(GedcomSpecVersion version)
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 BAPL\n2 DATE 1900\n2 DATE 1901\n2 TEMP A\n2 TEMP B\n2 STAT BIC\n2 STAT DNS\n2 PLAC x\n2 PLAC y\n",
            version,
            out var document);

        var baptism = Assert.Single(individual.LdsOrdinances);
        Assert.Equal("1900", baptism.Date?.Raw);
        Assert.Equal("A", baptism.Temple);
        Assert.Equal(OrdinanceStatus.Bic, baptism.Status?.Known);
        Assert.Equal("x", baptism.Place?.Name);
        Assert.Equal(["DATE", "TEMP", "STAT", "PLAC"], baptism.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(4, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded));
        Assert.Equal(4, document.Diagnostics.Count);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void OrdinanceWithAPayloadIsAnExtensionOfItsOwner(GedcomSpecVersion version)
    {
        var body = "0 @I1@ INDI\n1 BAPL yes\n2 DATE 1900\n1 SLGC @F1@\n0 @F1@ FAM\n1 SLGS maybe\n";
        var document = MappingTestReader.Read(body, version).Document;

        var individual = Assert.Single(document.Individuals);
        Assert.Empty(individual.LdsOrdinances);
        Assert.Equal(["BAPL", "SLGC"], individual.Extensions.Select(e => e.Structure.Tag));
        var family = Assert.Single(document.Families);
        Assert.Empty(family.LdsSpouseSealings);
        Assert.Equal("SLGS", Assert.Single(family.Extensions).Structure.Tag);
        Assert.Equal(["INDI.BAPL", "INDI.SLGC", "FAM.SLGS"], document.Diagnostics.Select(d => d.TagPath));
        Assert.All(document.Diagnostics, d => Assert.Equal(GedcomDiagnosticCode.InvalidPayload, d.Code));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void SealingFamilyIsAPointerWithoutChildren(GedcomSpecVersion version)
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 SLGC\n2 FAMC @F1@\n3 _X y\n1 SLGC\n2 FAMC Smith\n1 SLGC\n2 FAMC @VOID@\n0 @F1@ FAM\n",
            version,
            out var document);

        Assert.Equal(3, individual.LdsOrdinances.Count);
        Assert.Null(individual.LdsOrdinances[0].FamilyXref);
        Assert.Equal("FAMC", Assert.Single(individual.LdsOrdinances[0].Extensions).Structure.Tag);
        Assert.Null(individual.LdsOrdinances[1].FamilyXref);
        Assert.Equal("@VOID@", individual.LdsOrdinances[2].FamilyXref);
        Assert.Equal(
            [GedcomDiagnosticCode.UnexpectedSubstructure, GedcomDiagnosticCode.InvalidPayload],
            document.Diagnostics.Select(d => d.Code));
    }
}
