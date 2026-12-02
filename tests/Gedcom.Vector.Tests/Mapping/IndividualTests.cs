using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

public class IndividualTests
{
    private static IEnumerable<GedcomDiagnosticCode> Codes(GedcomDocument document) => document.Diagnostics.Select(d => d.Code);

    // The pointers one record queues, in order, mapped through the real document map.
    private static List<(string Xref, RecordKind Kind)> QueuedPointers(string record, GedcomSpecVersion version)
    {
        var context = new MapContext(version, new DiagnosticBag(100), null);
        var mapper = new GedcomModelMapper(new GedcomDocument(), context);
        mapper.MapRecord(GedcomStructure.ParseGedcomText(record, version), 0);
        return context.Pointers.Select(p => (p.Xref, p.Expected)).ToList();
    }

    private static Individual ReadIndividual(string body, GedcomSpecVersion version, out GedcomDocument document)
    {
        document = MappingTestReader.Read(body, version).Document;
        return Assert.Single(document.Individuals);
    }

    [Fact]
    public void MapsNameWithPiecesTypeAndTranslation70()
    {
        const string record =
            "0 @I1@ INDI\n"
            + "1 NAME Dr John James /de la Cruz/ Jr\n"
            + "2 TYPE birth\n"
            + "3 PHRASE Born with it\n"
            + "2 NPFX Dr\n"
            + "2 GIVN John\n"
            + "2 GIVN James\n"
            + "2 NICK Johnny\n"
            + "2 SPFX de la\n"
            + "2 SURN Cruz\n"
            + "2 NSFX Jr\n"
            + "2 TRAN Jean /Cruz/\n"
            + "3 LANG fr\n"
            + "3 GIVN Jean\n"
            + "3 SURN Cruz\n"
            + "3 _Y z\n"
            + "2 NOTE name note\n"
            + "2 SNOTE @N1@\n"
            + "2 SOUR @S1@\n"
            + "3 PAGE 4\n"
            + "2 _X y\n";
        var individual = ReadIndividual(record, GedcomSpecVersion.Gedcom70, out var document);

        Assert.Equal("@I1@", individual.Xref);
        Assert.Equal(1, individual.SourceOrder);
        var name = Assert.Single(individual.Names);
        Assert.Equal(0, name.SourceOrder);
        Assert.Equal("Dr John James /de la Cruz/ Jr", name.Value);
        Assert.Equal(NameType.Birth, name.Type?.Known);
        Assert.Equal("birth", name.Type?.Raw);
        Assert.Equal("Born with it", name.TypePhrase);
        Assert.Equal(["Dr"], name.Pieces.Prefixes);
        Assert.Equal(["John", "James"], name.Pieces.Givens);
        Assert.Equal(["Johnny"], name.Pieces.Nicknames);
        Assert.Equal(["de la"], name.Pieces.SurnamePrefixes);
        Assert.Equal(["Cruz"], name.Pieces.Surnames);
        Assert.Equal(["Jr"], name.Pieces.Suffixes);
        Assert.Equal("John James", name.GivenName);
        Assert.Equal("Cruz", name.Surname);

        var translation = Assert.Single(name.Translations);
        Assert.Equal(NameVariantKind.Translation, translation.Kind);
        Assert.Equal("Jean /Cruz/", translation.Value);
        Assert.Equal("fr", translation.Language);
        Assert.Null(translation.Method);
        Assert.Equal(["Jean"], translation.Pieces.Givens);
        Assert.Equal(["Cruz"], translation.Pieces.Surnames);
        Assert.Equal(8, translation.SourceOrder);
        Assert.Equal("_Y", Assert.Single(translation.Extensions).Structure.Tag);

        Assert.Equal(2, name.Notes.Count);
        Assert.Equal("name note", name.Notes[0].Text);
        Assert.Equal("@N1@", name.Notes[1].SharedNoteXref);
        var citation = Assert.Single(name.Citations);
        Assert.Equal("@S1@", citation.SourceXref);
        var extension = Assert.Single(name.Extensions);
        Assert.Equal("_X", extension.Structure.Tag);
        Assert.Equal(12, extension.SourceOrder);

        // The shared note and source records are not in the file: the only diagnostics are the two dangling pointers.
        Assert.Equal([GedcomDiagnosticCode.DanglingPointer, GedcomDiagnosticCode.DanglingPointer], Codes(document));
    }

    [Fact]
    public void SevenNamePiecesRepeatAndFiveFiveOneRepeatsAreMappedWithAWarning()
    {
        // 7.0 allows each piece more than once. 5.5.1 allows one, but the model holds a list, so a repeat is still mapped
        // (spec 6.2 step 4), with RepeatedBeyondCardinality.
        var individual70 = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 GIVN a\n2 GIVN b\n2 SURN c\n2 SURN d\n", GedcomSpecVersion.Gedcom70, out var document70);
        Assert.Equal(["a", "b"], individual70.Names[0].Pieces.Givens);
        Assert.Equal(["c", "d"], individual70.Names[0].Pieces.Surnames);
        Assert.Empty(document70.Diagnostics);

        var individual551 = ReadIndividual(
            "0 @I1@ INDI\n1 NAME A\n2 GIVN a\n2 GIVN b\n2 NPFX Dr\n2 NPFX Sir\n2 NICK n1\n2 NICK n2\n2 SPFX s1\n2 SPFX s2\n"
            + "2 SURN c\n2 SURN d\n2 NSFX Jr\n2 NSFX III\n",
            GedcomSpecVersion.Gedcom551,
            out var document551);
        var name = Assert.Single(individual551.Names);
        Assert.Equal(["a", "b"], name.Pieces.Givens);
        Assert.Equal(["Dr", "Sir"], name.Pieces.Prefixes);
        Assert.Equal(["n1", "n2"], name.Pieces.Nicknames);
        Assert.Equal(["s1", "s2"], name.Pieces.SurnamePrefixes);
        Assert.Equal(["c", "d"], name.Pieces.Surnames);
        Assert.Equal(["Jr", "III"], name.Pieces.Suffixes);
        Assert.Empty(name.Extensions);
        Assert.Equal(Enumerable.Repeat(GedcomDiagnosticCode.RepeatedBeyondCardinality, 6), Codes(document551));
        Assert.Equal(["INDI.NAME.GIVN", "INDI.NAME.NPFX", "INDI.NAME.NICK", "INDI.NAME.SPFX", "INDI.NAME.SURN", "INDI.NAME.NSFX"], document551.Diagnostics.Select(d => d.TagPath));
        var diagnostic = document551.Diagnostics[0];
        Assert.Equal(GedcomDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(MappingTestReader.HeaderLines(GedcomSpecVersion.Gedcom551) + 4, diagnostic.Line);
        Assert.Equal("GIVN appeared more often than this GEDCOM version allows here; the extra occurrence was mapped.", diagnostic.Message);
        Assert.All(document551.Diagnostics, d => Assert.DoesNotContain("III", d.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void NameWithoutPiecesReadsItsPayloadAndStillHasPieces()
    {
        var individual = ReadIndividual("0 @I1@ INDI\n1 NAME John /Smith/\n", GedcomSpecVersion.Gedcom70, out _);
        var name = Assert.Single(individual.Names);

        // GivenName and Surname read the payload; the Pieces property never returns null (it is created on first use).
        Assert.Equal("John", name.GivenName);
        Assert.Equal("Smith", name.Surname);
        Assert.NotNull(name.Pieces);
        Assert.Empty(name.Pieces.Givens);
        Assert.Empty(name.Translations);
    }

    [Fact]
    public void MapsPhoneticAndRomanisedNames551()
    {
        const string record =
            "0 @I1@ INDI\n"
            + "1 NAME Taro /Yamada/\n"
            + "2 TYPE aka\n"
            + "2 GIVN Taro\n"
            + "2 SURN Yamada\n"
            + "2 FONE Tarou /Yamada/\n"
            + "3 TYPE kana\n"
            + "3 GIVN Tarou\n"
            + "3 SURN Yamada\n"
            + "3 NOTE phonetic note\n"
            + "3 SOUR @S1@\n"
            + "3 _X y\n"
            + "2 ROMN Taro /Yamada/\n"
            + "3 TYPE pinyin\n"
            + "3 NPFX Mr\n"
            + "3 NSFX Jr\n";
        var individual = ReadIndividual(record, GedcomSpecVersion.Gedcom551, out var document);

        var name = Assert.Single(individual.Names);
        Assert.Equal(NameType.Aka, name.Type?.Known);
        Assert.Equal(["Taro"], name.Pieces.Givens);
        Assert.Equal(2, name.Translations.Count);

        var phonetic = name.Translations[0];
        Assert.Equal(NameVariantKind.Phonetic, phonetic.Kind);
        Assert.Equal("Tarou /Yamada/", phonetic.Value);
        Assert.Equal("kana", phonetic.Method);
        Assert.Null(phonetic.Language);
        Assert.Equal(["Tarou"], phonetic.Pieces.Givens);
        Assert.Equal(["Yamada"], phonetic.Pieces.Surnames);
        Assert.Equal("phonetic note", Assert.Single(phonetic.Notes).Text);
        Assert.Equal("@S1@", Assert.Single(phonetic.Citations).SourceXref);
        Assert.Equal("_X", Assert.Single(phonetic.Extensions).Structure.Tag);
        Assert.Equal(3, phonetic.SourceOrder);

        var romanised = name.Translations[1];
        Assert.Equal(NameVariantKind.Romanised, romanised.Kind);
        Assert.Equal("pinyin", romanised.Method);
        Assert.Equal(["Mr"], romanised.Pieces.Prefixes);
        Assert.Equal(["Jr"], romanised.Pieces.Suffixes);
        Assert.Equal(4, romanised.SourceOrder);

        Assert.Equal([GedcomDiagnosticCode.DanglingPointer], Codes(document));
    }

    [Fact]
    public void SecondPieceUnderANameVariantIsMappedWithAWarning551()
    {
        var individual = ReadIndividual(
            "0 @I1@ INDI\n1 NAME A\n2 FONE a\n3 GIVN x\n3 GIVN y\n2 ROMN b\n3 SURN p\n3 SURN q\n",
            GedcomSpecVersion.Gedcom551,
            out var document);

        var variants = Assert.Single(individual.Names).Translations;
        Assert.Equal(["x", "y"], variants[0].Pieces.Givens);
        Assert.Equal(["p", "q"], variants[1].Pieces.Surnames);
        Assert.Empty(variants[0].Extensions);
        Assert.Equal(["INDI.NAME.FONE.GIVN", "INDI.NAME.ROMN.SURN"], document.Diagnostics.Select(d => d.TagPath));
        Assert.All(document.Diagnostics, d => Assert.Equal(GedcomDiagnosticCode.RepeatedBeyondCardinality, d.Code));
    }

    [Fact]
    public void RepeatedPieceKeptWholeRaisesOnlyUnexpectedSubstructure()
    {
        // The repeat has a substructure, so it is kept whole on the name. It was not mapped into the list, so 3010 does
        // not apply: only 3003 is raised.
        var individual = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 GIVN x\n2 GIVN y\n3 _X z\n", GedcomSpecVersion.Gedcom551, out var document);

        var name = Assert.Single(individual.Names);
        Assert.Equal(["x"], name.Pieces.Givens);
        Assert.Equal("GIVN", Assert.Single(name.Extensions).Structure.Tag);
        Assert.Equal([GedcomDiagnosticCode.UnexpectedSubstructure], Codes(document));
    }

    [Fact]
    public void RepeatedPieceMappedRaisesRepeatedBeyondCardinality()
    {
        var individual = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 GIVN x\n2 GIVN y\n", GedcomSpecVersion.Gedcom551, out var document);

        var name = Assert.Single(individual.Names);
        Assert.Equal(["x", "y"], name.Pieces.Givens);
        Assert.Empty(name.Extensions);
        Assert.Equal([GedcomDiagnosticCode.RepeatedBeyondCardinality], Codes(document));
        Assert.Equal(["INDI.NAME.GIVN"], document.Diagnostics.Select(d => d.TagPath));
    }

    [Fact]
    public void VersionOtherStructuresUnderANameAreExtensions()
    {
        // 7.0 has no FONE or ROMN, and 5.5.1 has no TRAN or SNOTE: each is an extension with UnmodelledStandardTag.
        var individual70 = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 FONE a\n2 ROMN b\n", GedcomSpecVersion.Gedcom70, out var document70);
        Assert.Empty(individual70.Names[0].Translations);
        Assert.Equal(2, individual70.Names[0].Extensions.Count);
        Assert.Equal([GedcomDiagnosticCode.UnmodelledStandardTag, GedcomDiagnosticCode.UnmodelledStandardTag], Codes(document70));

        var individual551 = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 TRAN a\n3 LANG fr\n", GedcomSpecVersion.Gedcom551, out var document551);
        Assert.Empty(individual551.Names[0].Translations);
        Assert.Equal("TRAN", Assert.Single(individual551.Names[0].Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, Assert.Single(document551.Diagnostics).Code);
    }

    [Fact]
    public void NamePiecesAreKeptWholeWhenTheyHaveSubstructuresOrNoText()
    {
        // A piece is a plain list entry with no extensions of its own: one with a substructure goes to the name, whole.
        var individual = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 GIVN a\n3 _X y\n2 SURN\n", GedcomSpecVersion.Gedcom70, out var document);

        var name = Assert.Single(individual.Names);
        Assert.Empty(name.Pieces.Givens);
        Assert.Equal([""], name.Pieces.Surnames);
        var kept = Assert.Single(name.Extensions);
        Assert.Equal("GIVN", kept.Structure.Tag);
        Assert.Equal(0, kept.SourceOrder);
        Assert.Equal(GedcomDiagnosticCode.UnexpectedSubstructure, Assert.Single(document.Diagnostics).Code);

        // A name payload must not be a pointer.
        var pointer = ReadIndividual("0 @I1@ INDI\n1 NAME @I1@\n", GedcomSpecVersion.Gedcom551, out var pointerDocument);
        Assert.Empty(pointer.Names);
        Assert.Equal("NAME", Assert.Single(pointer.Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, Assert.Single(pointerDocument.Diagnostics).Code);
    }

    [Fact]
    public void NameTypeFollowsEachVersionsTable()
    {
        // 5.5.1 NAME_TYPE allows user-defined text: Raw is kept with Known null and no diagnostic.
        var individual = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 TYPE nickname\n", GedcomSpecVersion.Gedcom551, out var document);
        var type = individual.Names[0].Type.GetValueOrDefault();
        Assert.Null(type.Known);
        Assert.Equal("nickname", type.Raw);
        Assert.Empty(document.Diagnostics);

        // 7.0 allows only the enumerated values and _ extension values: other text is a Warning, Raw kept.
        var individual70 = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 TYPE nickname\n", GedcomSpecVersion.Gedcom70, out var document70);
        Assert.Equal("nickname", individual70.Names[0].Type?.Raw);
        var diagnostic = Assert.Single(document70.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnknownEnumValue, diagnostic.Code);
        Assert.Equal("INDI.NAME.TYPE", diagnostic.TagPath);

        // An extension value raises nothing.
        var extension = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 TYPE _CUSTOM\n", GedcomSpecVersion.Gedcom70, out var extensionDocument);
        Assert.Null(extension.Names[0].Type?.Known);
        Assert.Empty(extensionDocument.Diagnostics);

        // PHRASE is 7.0 only: under a 5.5.1 TYPE it keeps the whole TYPE as an extension of the name.
        var phrase551 = ReadIndividual("0 @I1@ INDI\n1 NAME A\n2 TYPE birth\n3 PHRASE x\n", GedcomSpecVersion.Gedcom551, out var phraseDocument);
        Assert.Null(phrase551.Names[0].Type);
        Assert.Equal("TYPE", Assert.Single(phrase551.Names[0].Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.UnexpectedSubstructure, Assert.Single(phraseDocument.Diagnostics).Code);
    }

    [Fact]
    public void GivenNameAndSurnameDeriveFromValueWithoutPieces()
    {
        Assert.Equal("John James", new PersonalName { Value = "John James /Smith/ Jr" }.GivenName);
        Assert.Equal("Smith", new PersonalName { Value = "John James /Smith/ Jr" }.Surname);
        Assert.Equal("John", new PersonalName { Value = " John /Smith" }.GivenName);
        Assert.Equal("John", new PersonalName { Value = "/Smith/ John" }.GivenName);
        Assert.Equal("Smith", new PersonalName { Value = "/Smith/ John" }.Surname);
        Assert.Equal("John", new PersonalName { Value = "John /Smith/" }.GivenName);
        Assert.Equal("Smith", new PersonalName { Value = "John /Smith" }.Surname);
        Assert.Equal("Smith", new PersonalName { Value = " John / Smith " }.Surname);
        Assert.Null(new PersonalName { Value = "/Smith/" }.GivenName);
        Assert.Equal("Smith", new PersonalName { Value = "/Smith/" }.Surname);
        Assert.Equal("Prince", new PersonalName { Value = "Prince" }.GivenName);
        Assert.Null(new PersonalName { Value = "Prince" }.Surname);
        Assert.Null(new PersonalName { Value = "John //" }.Surname);
        Assert.Null(new PersonalName { Value = "   " }.GivenName);
        Assert.Null(new PersonalName().GivenName);
        Assert.Null(new PersonalName().Surname);

        // Pieces win when present; an empty list falls back to the payload, per member.
        var name = new PersonalName { Value = "Ignored /Also/" };
        name.Pieces.Givens.Add(" A ");
        name.Pieces.Givens.Add("B");
        Assert.Equal("A B", name.GivenName);
        Assert.Equal("Also", name.Surname);
        name.Pieces.Surnames.Add("Z");
        Assert.Equal("Z", name.Surname);

        // Read from a file the same way.
        var individual = ReadIndividual("0 @I1@ INDI\n1 NAME Ann /Lee/\n", GedcomSpecVersion.Gedcom70, out _);
        Assert.Equal("Ann", individual.Names[0].GivenName);
        Assert.Equal("Lee", individual.Names[0].Surname);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void SecondSexIsExtension(GedcomSpecVersion version)
    {
        var individual = ReadIndividual("0 @I1@ INDI\n1 SEX M\n1 SEX F\n", version, out var document);

        Assert.Equal(Sex.Male, individual.Sex?.Known);
        Assert.Equal("M", individual.Sex?.Raw);
        var extension = Assert.Single(individual.Extensions);
        Assert.Equal("SEX", extension.Structure.Tag);
        Assert.Equal("F", extension.Structure.Value);
        Assert.Equal(1, extension.SourceOrder);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.CardinalityExceeded, diagnostic.Code);
        Assert.Equal("@I1@", diagnostic.RecordXref);
    }

    [Fact]
    public void SexAndRestrictionParseTheirEnumerations()
    {
        var individual = ReadIndividual("0 @I1@ INDI\n1 SEX x\n1 RESN confidential, privacy\n", GedcomSpecVersion.Gedcom70, out var document);
        Assert.Equal(Sex.Other, individual.Sex?.Known);
        Assert.Equal("x", individual.Sex?.Raw);
        Assert.Equal(Restriction.Confidential | Restriction.Privacy, individual.Restriction?.Known);
        Assert.Empty(document.Diagnostics);

        var unknown = ReadIndividual("0 @I1@ INDI\n1 SEX Q\n1 RESN _KEEP\n", GedcomSpecVersion.Gedcom551, out var unknownDocument);
        Assert.Null(unknown.Sex?.Known);
        Assert.Equal("Q", unknown.Sex?.Raw);
        Assert.Equal("_KEEP", unknown.Restriction?.Raw);
        Assert.Equal(GedcomDiagnosticCode.UnknownEnumValue, Assert.Single(unknownDocument.Diagnostics).Code);

        // SEX and RESN have no substructures in either version: one that has any is kept whole.
        var withChild = ReadIndividual("0 @I1@ INDI\n1 SEX M\n2 _X y\n", GedcomSpecVersion.Gedcom70, out var childDocument);
        Assert.Null(withChild.Sex);
        Assert.Equal("SEX", Assert.Single(withChild.Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.UnexpectedSubstructure, Assert.Single(childDocument.Diagnostics).Code);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void FamcWithTextPayloadIsExtension(GedcomSpecVersion version)
    {
        const string record = "0 @I1@ INDI\n1 FAMC Smith family\n2 PEDI birth\n1 FAMS also text\n1 ALIA John Smith\n";
        var individual = ReadIndividual(record, version, out var document);

        Assert.Empty(individual.ChildOfFamilies);
        Assert.Empty(individual.SpouseOfFamilies);
        Assert.Empty(individual.Aliases);
        Assert.Equal(["FAMC", "FAMS", "ALIA"], individual.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(Enumerable.Repeat(GedcomDiagnosticCode.InvalidPayload, 3), Codes(document));
        Assert.Empty(QueuedPointers(record, version));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void DanglingFamilyPointersNameTheirFullTagPath(GedcomSpecVersion version)
    {
        // @F9@ names no record, so each pointer gives DanglingPointer whatever record types are mapped.
        const string record = "0 @I1@ INDI\n1 FAMS @F9@\n1 BIRT\n2 FAMC @F9@\n";
        ReadIndividual(record, version, out var document);

        var dangling = document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.DanglingPointer).ToArray();
        Assert.Equal(2, dangling.Length);
        Assert.Equal(["INDI.FAMS", "INDI.BIRT.FAMC"], dangling.Select(d => d.TagPath));
        Assert.All(dangling, d => Assert.Equal("@I1@", d.RecordXref));
    }

    [Fact]
    public void MapsFamilyLinksWithPedigreeAndStatus()
    {
        const string record70 =
            "0 @I1@ INDI\n"
            + "1 FAMC @F1@\n"
            + "2 PEDI adopted\n"
            + "3 PHRASE by the vicar\n"
            + "2 STAT proven\n"
            + "3 PHRASE checked\n"
            + "2 NOTE link note\n"
            + "2 SNOTE @N1@\n"
            + "2 _X y\n"
            + "1 FAMC @F2@\n"
            + "1 FAMS @F3@\n"
            + "2 NOTE spouse note\n"
            + "2 SNOTE @VOID@\n";
        var individual70 = ReadIndividual(record70, GedcomSpecVersion.Gedcom70, out var document70);

        Assert.Equal(2, individual70.ChildOfFamilies.Count);
        var child = individual70.ChildOfFamilies[0];
        Assert.Equal("@F1@", child.FamilyXref);
        Assert.Equal(0, child.SourceOrder);
        Assert.Equal(Pedigree.Adopted, child.Pedigree?.Known);
        Assert.Equal("by the vicar", child.PedigreePhrase);
        Assert.Equal(ChildLinkStatus.Proven, child.Status?.Known);
        Assert.Equal("checked", child.StatusPhrase);
        Assert.Equal(2, child.Notes.Count);
        Assert.Equal("_X", Assert.Single(child.Extensions).Structure.Tag);
        Assert.Null(individual70.ChildOfFamilies[1].Pedigree);
        Assert.Equal(1, individual70.ChildOfFamilies[1].SourceOrder);

        var spouse = Assert.Single(individual70.SpouseOfFamilies);
        Assert.Equal("@F3@", spouse.FamilyXref);
        Assert.Equal(2, spouse.Notes.Count);
        Assert.Equal("@VOID@", spouse.Notes[1].SharedNoteXref);

        // Family records are not mapped before Task 12, so the only diagnostics are the dangling pointers.
        Assert.All(Codes(document70), code => Assert.Equal(GedcomDiagnosticCode.DanglingPointer, code));

        const string record551 =
            "0 @I1@ INDI\n"
            + "1 FAMC @F1@\n"
            + "2 PEDI foster\n"
            + "2 STAT challenged\n"
            + "2 NOTE @N1@\n"
            + "1 FAMC @F2@\n"
            + "2 PEDI weird\n"
            + "2 STAT disproven\n"
            + "3 PHRASE x\n"
            + "1 FAMS @F3@\n"
            + "2 NOTE spouse note\n";
        var individual551 = ReadIndividual(record551, GedcomSpecVersion.Gedcom551, out var document551);

        var first = individual551.ChildOfFamilies[0];
        Assert.Equal(Pedigree.Foster, first.Pedigree?.Known);
        Assert.Equal(ChildLinkStatus.Challenged, first.Status?.Known);
        Assert.Null(first.PedigreePhrase);
        Assert.Equal("@N1@", Assert.Single(first.Notes).SharedNoteXref);

        // An unknown pedigree keeps its text (Ruling 4), and a 5.5.1 STAT with a PHRASE is kept whole.
        var second = individual551.ChildOfFamilies[1];
        Assert.Null(second.Pedigree?.Known);
        Assert.Equal("weird", second.Pedigree?.Raw);
        Assert.Null(second.Status);
        Assert.Equal("STAT", Assert.Single(second.Extensions).Structure.Tag);
        Assert.Equal("spouse note", Assert.Single(Assert.Single(individual551.SpouseOfFamilies).Notes).Text);
        Assert.Contains(GedcomDiagnosticCode.UnknownEnumValue, Codes(document551));
        Assert.Contains(GedcomDiagnosticCode.UnexpectedSubstructure, Codes(document551));
    }

    [Fact]
    public void MapsAssociation551And70()
    {
        const string record70 =
            "0 @I1@ INDI\n"
            + "1 ASSO @I2@\n"
            + "2 PHRASE my godfather\n"
            + "2 ROLE GODP\n"
            + "3 PHRASE at the font\n"
            + "2 NOTE note\n"
            + "2 SNOTE @N1@\n"
            + "2 SOUR @S1@\n"
            + "3 PAGE 9\n"
            + "2 _X y\n"
            + "2 RELA ignored\n"
            + "0 @I2@ INDI\n";
        var individual70 = ReadIndividual70And2(record70, GedcomSpecVersion.Gedcom70, out var document70);

        var association = Assert.Single(individual70.Associations);
        Assert.Equal("@I2@", association.IndividualXref);
        Assert.Equal("my godfather", association.IndividualPhrase);
        Assert.Equal(AssociationRole.Godparent, association.Role?.Known);
        Assert.Equal("at the font", association.RolePhrase);
        Assert.Null(association.Relationship);
        Assert.Equal(2, association.Notes.Count);
        Assert.Equal("9", Assert.Single(association.Citations).Page);
        Assert.Equal(["_X", "RELA"], association.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(0, association.SourceOrder);

        // The pointer between two INDI records resolves; RELA is not a 7.0 child (3001); the rest are dangling.
        Assert.DoesNotContain(GedcomDiagnosticCode.PointerTargetMismatch, Codes(document70));
        Assert.Equal(1, Codes(document70).Count(code => code == GedcomDiagnosticCode.UnmodelledStandardTag));

        const string record551 =
            "0 @I1@ INDI\n"
            + "1 ASSO @I2@\n"
            + "2 RELA Godfather\n"
            + "2 NOTE note\n"
            + "2 SOUR @S1@\n"
            + "3 PAGE 9\n"
            + "2 ROLE GODP\n"
            + "2 PHRASE x\n"
            + "0 @I2@ INDI\n";
        var individual551 = ReadIndividual70And2(record551, GedcomSpecVersion.Gedcom551, out var document551);

        var association551 = Assert.Single(individual551.Associations);
        Assert.Equal("@I2@", association551.IndividualXref);
        Assert.Equal("Godfather", association551.Relationship);
        Assert.Null(association551.Role);
        Assert.Null(association551.IndividualPhrase);
        Assert.Equal("note", Assert.Single(association551.Notes).Text);
        Assert.Equal("9", Assert.Single(association551.Citations).Page);
        Assert.Equal(["ROLE", "PHRASE"], association551.Extensions.Select(e => e.Structure.Tag));
        Assert.DoesNotContain(GedcomDiagnosticCode.PointerTargetMismatch, Codes(document551));
        Assert.Equal(2, Codes(document551).Count(code => code == GedcomDiagnosticCode.UnmodelledStandardTag));
    }

    // Reads a body with two INDI records and returns the first.
    private static Individual ReadIndividual70And2(string body, GedcomSpecVersion version, out GedcomDocument document)
    {
        document = MappingTestReader.Read(body, version).Document;
        Assert.Equal(2, document.Individuals.Count);
        return document.Individuals[0];
    }

    [Fact]
    public void MapsAliasesAndSubmitterPointers()
    {
        const string record =
            "0 @I1@ INDI\n"
            + "1 ALIA @I2@\n"
            + "2 PHRASE Bob\n"
            + "2 _X y\n"
            + "1 ALIA @VOID@\n"
            + "1 SUBM @U1@\n"
            + "1 ANCI @U2@\n"
            + "1 DESI @U3@\n"
            + "1 SUBM @U1@\n"
            + "2 _KEPT y\n"
            + "0 @I2@ INDI\n"
            + "0 @U1@ SUBM\n"
            + "0 @U2@ SUBM\n"
            + "0 @U3@ SUBM\n";
        var document = MappingTestReader.Read(record, GedcomSpecVersion.Gedcom70).Document;
        var individual = document.Individuals[0];

        Assert.Equal(2, individual.Aliases.Count);
        Assert.Equal("@I2@", individual.Aliases[0].Xref);
        Assert.Equal("Bob", individual.Aliases[0].Phrase);
        Assert.Equal("_X", Assert.Single(individual.Aliases[0].Extensions).Structure.Tag);
        Assert.Equal("@VOID@", individual.Aliases[1].Xref);
        Assert.Null(individual.Aliases[1].Phrase);
        Assert.Equal(["@U1@"], individual.SubmitterXrefs);
        Assert.Equal(["@U2@"], individual.AncestorInterestXrefs);
        Assert.Equal(["@U3@"], individual.DescendantInterestXrefs);

        // A submitter pointer with a substructure has nowhere to keep it, so the whole pointer is an extension.
        var kept = Assert.Single(individual.Extensions);
        Assert.Equal("SUBM", kept.Structure.Tag);
        Assert.Equal(5, kept.SourceOrder);
        Assert.Equal([GedcomDiagnosticCode.UnexpectedSubstructure], Codes(document));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70, "SNOTE")]
    [InlineData(GedcomSpecVersion.Gedcom551, "NOTE")]
    public void PointersQueuedWithKinds(GedcomSpecVersion version, string noteTag)
    {
        var record =
            "0 @I1@ INDI\n"
            + "1 FAMC @F1@\n"
            + "1 FAMS @F2@\n"
            + "1 SUBM @U1@\n"
            + "1 ASSO @I2@\n"
            + "1 ALIA @I3@\n"
            + "1 ANCI @U2@\n"
            + "1 DESI @U3@\n"
            + "1 " + noteTag + " @N1@\n"
            + "1 SOUR @S1@\n"
            + "1 OBJE @M1@\n";

        // FAMC and FAMS name FAM records; that they resolve against real FAM records is FamilyLdsTests.FamilyPointersResolve.
        var expected = new[]
        {
            ("@F1@", RecordKind.Family),
            ("@F2@", RecordKind.Family),
            ("@U1@", RecordKind.Submitter),
            ("@I2@", RecordKind.Individual),
            ("@I3@", RecordKind.Individual),
            ("@U2@", RecordKind.Submitter),
            ("@U3@", RecordKind.Submitter),
            ("@N1@", RecordKind.SharedNote),
            ("@S1@", RecordKind.Source),
            ("@M1@", RecordKind.Multimedia),
        };
        Assert.Equal(expected, QueuedPointers(record, version));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void IndividualPointersResolveWithoutMismatch(GedcomSpecVersion version)
    {
        // The Task 4 carry for record-INDI: ASSO and ALIA point at INDI records, SUBM, ANCI and DESI at SUBM records.
        const string body =
            "0 @I1@ INDI\n"
            + "1 ASSO @I2@\n"
            + "1 ALIA @I2@\n"
            + "1 SUBM @U1@\n"
            + "1 ANCI @U1@\n"
            + "1 DESI @U1@\n"
            + "0 @I2@ INDI\n"
            + "0 @U1@ SUBM\n";
        var document = MappingTestReader.Read(body, version).Document;

        Assert.Empty(document.Diagnostics);
        Assert.Equal(2, document.Individuals.Count);
    }

    [Fact]
    public void PointerToTheWrongKindIsAMismatch()
    {
        // An association must name an individual, not a submitter; the submitter record proves INDI is indexed as typed.
        var document = MappingTestReader.Read("0 @I1@ INDI\n1 ASSO @U1@\n0 @U1@ SUBM\n", GedcomSpecVersion.Gedcom70).Document;

        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.PointerTargetMismatch, diagnostic.Code);
        Assert.Equal("INDI.ASSO", diagnostic.TagPath);

        var toIndividual = MappingTestReader.Read("0 @I1@ INDI\n1 SUBM @I1@\n", GedcomSpecVersion.Gedcom70).Document;
        Assert.Equal(GedcomDiagnosticCode.PointerTargetMismatch, Assert.Single(toIndividual.Diagnostics).Code);
    }

    [Fact]
    public void MapsRecordBaseRules70()
    {
        const string record =
            "0 @I1@ INDI\n"
            + "1 RESN privacy\n"
            + "1 UID 4d5e\n"
            + "1 REFN 123\n"
            + "2 TYPE user\n"
            + "1 EXID x1\n"
            + "2 TYPE https://example.com/\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "1 CREA\n"
            + "2 DATE 2 JAN 1999\n"
            + "1 NOTE a note\n"
            + "1 SNOTE @N1@\n"
            + "1 SOUR @S1@\n"
            + "2 PAGE 3\n"
            + "1 OBJE @M1@\n"
            + "2 TITL pic\n"
            + "1 _X y\n";
        var individual = ReadIndividual(record, GedcomSpecVersion.Gedcom70, out var document);

        Assert.Equal(Restriction.Privacy, individual.Restriction?.Known);
        Assert.Equal([IdentifierKind.Uid, IdentifierKind.Refn, IdentifierKind.Exid], individual.Identifiers.Select(i => i.Kind));
        Assert.NotNull(individual.Change);
        Assert.NotNull(individual.Creation);
        Assert.Equal(2, individual.Notes.Count);
        Assert.Equal("3", Assert.Single(individual.Citations).Page);
        Assert.Equal("pic", Assert.Single(individual.Media).Title);
        Assert.Equal("_X", Assert.Single(individual.Extensions).Structure.Tag);
        Assert.Equal(10, individual.Extensions[0].SourceOrder);
        Assert.All(Codes(document), code => Assert.Equal(GedcomDiagnosticCode.DanglingPointer, code));
    }

    [Fact]
    public void MapsRecordBaseRules551()
    {
        const string record =
            "0 @I1@ INDI\n"
            + "1 RESN locked\n"
            + "1 RFN rf1\n"
            + "1 AFN af1\n"
            + "1 REFN 123\n"
            + "1 RIN 77\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "1 NOTE a note\n"
            + "1 SOUR inline source\n"
            + "1 OBJE\n"
            + "2 FILE a.jpg\n"
            + "3 FORM jpg\n"
            + "1 UID nope\n";
        var individual = ReadIndividual(record, GedcomSpecVersion.Gedcom551, out var document);

        Assert.Equal(Restriction.Locked, individual.Restriction?.Known);
        Assert.Equal(
            [IdentifierKind.Rfn, IdentifierKind.Afn, IdentifierKind.Refn, IdentifierKind.Rin],
            individual.Identifiers.Select(i => i.Kind));
        Assert.NotNull(individual.Change);
        Assert.Equal("a note", Assert.Single(individual.Notes).Text);
        Assert.Equal("inline source", Assert.Single(individual.Citations).InlineDescription);
        Assert.Equal("a.jpg", Assert.Single(Assert.Single(individual.Media).Embedded!.Files).Path);

        // 7.0-only UID is not a 5.5.1 tag here.
        Assert.Equal("UID", Assert.Single(individual.Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void RecordWithoutXrefWarns()
    {
        var document = MappingTestReader.Read("0 INDI\n1 NAME A\n", GedcomSpecVersion.Gedcom70).Document;

        var individual = Assert.Single(document.Individuals);
        Assert.Equal("", individual.Xref);
        Assert.Equal(GedcomDiagnosticCode.MissingRecordXref, Assert.Single(document.Diagnostics).Code);
    }
}
