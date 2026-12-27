using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The maps of the <c>INDI</c> record and its own substructures: names with their pieces and translations, family
/// links, associations and aliases, with its events, attributes and non-events (<see cref="EventMaps"/>) and its LDS
/// ordinances (<see cref="LdsMaps"/>).
/// </summary>
internal static class IndividualMaps
{
    // Maps are declared after the maps their rules' delegates name, so each field is set before a delegate reads it.

    /// <summary>
    /// The children of a name variant: the 7.0 <c>NAME-TRAN</c> (<c>LANG</c> and repeatable pieces) and the 5.5.1
    /// <c>FONE</c> and <c>ROMN</c> (<c>TYPE</c>, single pieces, <c>NOTE</c> and <c>SOUR</c>).
    /// </summary>
    internal static readonly StructureMap<NameVariant> NameVariantMap = new StructureMap<NameVariant>("NAME-TRAN", "g551-FONE", "g551-ROMN")
        .AddText("LANG", "LANG", GedcomVersions.V70, static variant => variant.Language, static (variant, value) => variant.Language = value, under: ["NAME-TRAN"])
        .AddText("TYPE", "g551-FONE-TYPE", GedcomVersions.V551, static variant => variant.Method, static (variant, value) => variant.Method = value, under: ["g551-FONE"])
        .AddText("TYPE", "g551-ROMN-TYPE", GedcomVersions.V551, static variant => variant.Method, static (variant, value) => variant.Method = value, under: ["g551-ROMN"])
        .AddNamePieces(["NAME-TRAN"], ["g551-FONE", "g551-ROMN"])
        .AddNotes(GedcomVersions.V551, ["g551-FONE", "g551-ROMN"])
        .AddCitations(GedcomVersions.V551, ["g551-FONE", "g551-ROMN"]);

    /// <summary>
    /// The children of a personal name, <c>NAME</c>: <c>TYPE</c> (with its 7.0 <c>PHRASE</c>), the pieces (single in
    /// 5.5.1, repeatable in 7.0), the 7.0 <c>TRAN</c>, the 5.5.1 <c>FONE</c> and <c>ROMN</c>, notes and citations.
    /// </summary>
    internal static readonly StructureMap<PersonalName> NameMap = new StructureMap<PersonalName>("INDI-NAME")
        .Add("TYPE", "NAME-TYPE", GedcomVersions.Both, static (name, child, scope) =>
        {
            if (NoteCitationMediaMaps.ReadPhraseScalar(child, name, scope, out var phrase))
            {
                name.Type = scope.Context.Enum<NameType>(child);
                name.TypePhrase = phrase;
            }
        }, single: true, write: static (name, scope) => CommonMaps.WritePhrased(scope, name.Type?.Raw, name.TypePhrase, "PersonalName.TypePhrase"))
        .AddNamePieces(["INDI-NAME"], ["INDI-NAME"])
        .AddNotes()
        .AddCitations()
        .Add("TRAN", "NAME-TRAN", GedcomVersions.V70, static (name, child, scope) =>
            name.Translations.Add(scope.Context.Element(
                child, scope, new NameVariant { Kind = NameVariantKind.Translation, Value = child.Value }, NameVariantMap)),
            write: static (name, scope) => WriteVariants(name, scope, NameVariantKind.Translation))
        .Add("FONE", "g551-FONE", GedcomVersions.V551, static (name, child, scope) =>
            name.Translations.Add(scope.Context.Element(
                child, scope, new NameVariant { Kind = NameVariantKind.Phonetic, Value = child.Value }, NameVariantMap)),
            write: static (name, scope) => WriteVariants(name, scope, NameVariantKind.Phonetic))
        .Add("ROMN", "g551-ROMN", GedcomVersions.V551, static (name, child, scope) =>
            name.Translations.Add(scope.Context.Element(
                child, scope, new NameVariant { Kind = NameVariantKind.Romanised, Value = child.Value }, NameVariantMap)),
            write: static (name, scope) => WriteVariants(name, scope, NameVariantKind.Romanised));

    /// <summary>The children of the <c>FAMC</c> link of an individual (7.0 <c>INDI-FAMC</c>): <c>PEDI</c>, <c>STAT</c> and notes.</summary>
    internal static readonly StructureMap<ChildFamilyLink> ChildFamilyLinkMap = new StructureMap<ChildFamilyLink>("INDI-FAMC")
        .Add("PEDI", "PEDI", GedcomVersions.Both, static (link, child, scope) =>
        {
            if (NoteCitationMediaMaps.ReadPhraseScalar(child, link, scope, out var phrase))
            {
                link.Pedigree = scope.Context.Enum<Pedigree>(child);
                link.PedigreePhrase = phrase;
            }
        }, single: true, write: static (link, scope) => CommonMaps.WritePhrased(scope, link.Pedigree?.Raw, link.PedigreePhrase, "ChildFamilyLink.PedigreePhrase"))
        .Add("STAT", "FAMC-STAT", GedcomVersions.Both, static (link, child, scope) =>
        {
            if (NoteCitationMediaMaps.ReadPhraseScalar(child, link, scope, out var phrase))
            {
                link.Status = scope.Context.Enum<ChildLinkStatus>(child);
                link.StatusPhrase = phrase;
            }
        }, single: true, write: static (link, scope) => CommonMaps.WritePhrased(scope, link.Status?.Raw, link.StatusPhrase, "ChildFamilyLink.StatusPhrase"))
        .AddNotes();

    /// <summary>The children of the <c>FAMS</c> link of an individual: notes.</summary>
    internal static readonly StructureMap<SpouseFamilyLink> SpouseFamilyLinkMap = new StructureMap<SpouseFamilyLink>("FAMS")
        .AddNotes();

    /// <summary>
    /// The children of a pointer to an individual that has only a 7.0 <c>PHRASE</c>: <c>ALIA</c> and a family's
    /// <c>FAM-HUSB</c>, <c>FAM-WIFE</c> and <c>CHIL</c>.
    /// </summary>
    internal static readonly StructureMap<IndividualReference> IndividualReferenceMap = new StructureMap<IndividualReference>("ALIA", "FAM-HUSB", "FAM-WIFE", "CHIL")
        .AddText("PHRASE", "PHRASE", GedcomVersions.V70, static reference => reference.Phrase, static (reference, value) => reference.Phrase = value);

    /// <summary>
    /// The children of <c>ASSO</c>: the 7.0 <c>PHRASE</c> and <c>ROLE</c> (with its own <c>PHRASE</c>), the 5.5.1
    /// <c>RELA</c>, citations and notes.
    /// </summary>
    internal static readonly StructureMap<Association> AssociationMap = new StructureMap<Association>("ASSO")
        .AddText("PHRASE", "PHRASE", GedcomVersions.V70, static association => association.IndividualPhrase, static (association, value) => association.IndividualPhrase = value)
        .Add("ROLE", "ROLE", GedcomVersions.V70, static (association, child, scope) =>
        {
            if (NoteCitationMediaMaps.ReadPhraseScalar(child, association, scope, out var phrase))
            {
                association.Role = scope.Context.Enum<AssociationRole>(child);
                association.RolePhrase = phrase;
            }
        }, single: true, write: static (association, scope) => CommonMaps.WritePhrased(scope, association.Role?.Raw, association.RolePhrase, "Association.RolePhrase"))
        .AddText("RELA", "g551-RELA", GedcomVersions.V551, static association => association.Relationship, static (association, value) => association.Relationship = value)
        .AddCitations()
        .AddNotes();

    /// <summary>
    /// The children of <c>INDI</c>: the restriction, names, sex, family links, submitters, associations, aliases,
    /// interests, events, attributes and the 7.0 non-events (<c>EventMaps.AddEventsAndAttributes</c>), the LDS ordinances
    /// (<c>LdsMaps.AddLdsOrdinances</c>), citations and media, then the shared record rules
    /// (<c>RecordMaps.AddRecordRules</c>).
    /// </summary>
    internal static readonly StructureMap<Individual> IndividualMap = new StructureMap<Individual>("record-INDI")
        .Add("RESN", "RESN", GedcomVersions.Both, static (individual, child, scope) =>
        {
            if (scope.Context.Leaf(child, individual, scope))
            {
                individual.Restriction = scope.Context.Enum<Restriction>(child);
            }
        }, single: true, write: static (individual, scope) => scope.Enum(individual.Restriction))
        .Add("NAME", "INDI-NAME", GedcomVersions.Both, static (individual, child, scope) =>
            individual.Names.Add(scope.Context.Element(child, scope, new PersonalName { Value = child.Value }, NameMap)),
            write: static (individual, scope) => scope.Elements(individual.NamesOrNull, individual, nameof(individual.Names), NameMap, static name => name.Value))
        .Add("SEX", "SEX", GedcomVersions.Both, static (individual, child, scope) =>
        {
            if (scope.Context.Leaf(child, individual, scope))
            {
                individual.Sex = scope.Context.Enum<Sex>(child);
            }
        }, single: true, write: static (individual, scope) => scope.Enum(individual.Sex))
        .Add("FAMC", "INDI-FAMC", GedcomVersions.Both, static (individual, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            individual.ChildOfFamilies.Add(scope.Context.Element(child, scope, new ChildFamilyLink { FamilyXref = child.Value }, ChildFamilyLinkMap));
        }, pointer: PointerShape.Required, target: RecordKind.Family,
            write: static (individual, scope) => scope.Elements(individual.ChildOfFamiliesOrNull, individual, nameof(individual.ChildOfFamilies), ChildFamilyLinkMap, static link => link.FamilyXref, isPointer: true))
        .Add("FAMS", "FAMS", GedcomVersions.Both, static (individual, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            individual.SpouseOfFamilies.Add(scope.Context.Element(child, scope, new SpouseFamilyLink { FamilyXref = child.Value }, SpouseFamilyLinkMap));
        }, pointer: PointerShape.Required, target: RecordKind.Family,
            write: static (individual, scope) => scope.Elements(individual.SpouseOfFamiliesOrNull, individual, nameof(individual.SpouseOfFamilies), SpouseFamilyLinkMap, static link => link.FamilyXref, isPointer: true))
        .Add("SUBM", "SUBM", GedcomVersions.Both, static (individual, child, scope) =>
            MapSubmitterPointer(individual.SubmitterXrefs, individual, child, scope), pointer: PointerShape.Required, target: RecordKind.Submitter,
            write: static (individual, scope) => scope.Pointers(individual.SubmitterXrefsOrNull))
        .Add("ASSO", "ASSO", GedcomVersions.Both, static (individual, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            individual.Associations.Add(scope.Context.Element(child, scope, new Association { IndividualXref = child.Value }, AssociationMap));
        }, pointer: PointerShape.Required, target: RecordKind.Individual,
            write: static (individual, scope) => scope.Elements(individual.AssociationsOrNull, individual, nameof(individual.Associations), AssociationMap, static association => association.IndividualXref, isPointer: true))
        .Add("ALIA", "ALIA", GedcomVersions.Both, static (individual, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            individual.Aliases.Add(scope.Context.Element(child, scope, new IndividualReference { Xref = child.Value }, IndividualReferenceMap));
        }, pointer: PointerShape.Required, target: RecordKind.Individual,
            write: static (individual, scope) => scope.Elements(individual.AliasesOrNull, individual, nameof(individual.Aliases), IndividualReferenceMap, static alias => alias.Xref, isPointer: true))
        .Add("ANCI", "ANCI", GedcomVersions.Both, static (individual, child, scope) =>
            MapSubmitterPointer(individual.AncestorInterestXrefs, individual, child, scope), pointer: PointerShape.Required, target: RecordKind.Submitter,
            write: static (individual, scope) => scope.Pointers(individual.AncestorInterestXrefsOrNull))
        .Add("DESI", "DESI", GedcomVersions.Both, static (individual, child, scope) =>
            MapSubmitterPointer(individual.DescendantInterestXrefs, individual, child, scope), pointer: PointerShape.Required, target: RecordKind.Submitter,
            write: static (individual, scope) => scope.Pointers(individual.DescendantInterestXrefsOrNull))
        .AddEventsAndAttributes()
        .AddLdsOrdinances()
        .AddCitations()
        .AddMediaLinks()
        .AddRecordRules("record-INDI");

    /// <summary>
    /// Adds the six name piece rules to <paramref name="map"/>: repeatable under <paramref name="under70"/> (7.0) and
    /// single under <paramref name="under551"/> (5.5.1). A 5.5.1 repeat is still mapped, since the pieces are lists,
    /// with <see cref="Diagnostics.GedcomDiagnosticCode.RepeatedBeyondCardinality"/>. Each occurrence is one entry of
    /// <see cref="INamePiecesOwner.Pieces"/>; a piece with a substructure is kept whole on the owner.
    /// </summary>
    private static StructureMap<T> AddNamePieces<T>(this StructureMap<T> map, string[] under70, string[] under551)
        where T : GedcomElement, INamePiecesOwner =>
        map.Add("NPFX", "NPFX", GedcomVersions.V70, PieceRules<T>.Prefix, under: under70, write: PieceRules<T>.WritePrefix)
            .Add("NPFX", "NPFX", GedcomVersions.V551, PieceRules<T>.Prefix, single: true, under: under551, overflowsToList: true, write: PieceRules<T>.WritePrefix)
            .Add("GIVN", "GIVN", GedcomVersions.V70, PieceRules<T>.Given, under: under70, write: PieceRules<T>.WriteGiven)
            .Add("GIVN", "GIVN", GedcomVersions.V551, PieceRules<T>.Given, single: true, under: under551, overflowsToList: true, write: PieceRules<T>.WriteGiven)
            .Add("NICK", "NICK", GedcomVersions.V70, PieceRules<T>.Nickname, under: under70, write: PieceRules<T>.WriteNickname)
            .Add("NICK", "NICK", GedcomVersions.V551, PieceRules<T>.Nickname, single: true, under: under551, overflowsToList: true, write: PieceRules<T>.WriteNickname)
            .Add("SPFX", "SPFX", GedcomVersions.V70, PieceRules<T>.SurnamePrefix, under: under70, write: PieceRules<T>.WriteSurnamePrefix)
            .Add("SPFX", "SPFX", GedcomVersions.V551, PieceRules<T>.SurnamePrefix, single: true, under: under551, overflowsToList: true, write: PieceRules<T>.WriteSurnamePrefix)
            .Add("SURN", "SURN", GedcomVersions.V70, PieceRules<T>.Surname, under: under70, write: PieceRules<T>.WriteSurname)
            .Add("SURN", "SURN", GedcomVersions.V551, PieceRules<T>.Surname, single: true, under: under551, overflowsToList: true, write: PieceRules<T>.WriteSurname)
            .Add("NSFX", "NSFX", GedcomVersions.V70, PieceRules<T>.Suffix, under: under70, write: PieceRules<T>.WriteSuffix)
            .Add("NSFX", "NSFX", GedcomVersions.V551, PieceRules<T>.Suffix, single: true, under: under551, overflowsToList: true, write: PieceRules<T>.WriteSuffix);

    // The name's variants share one list; each tag's rule writes the variants of its kind, in list order. A kind with no
    // rule in the version written is found by that rule's probe (Ruling 5).
    private static void WriteVariants(PersonalName name, WriteScope scope, NameVariantKind kind)
    {
        if (name.TranslationsOrNull is not { } variants)
        {
            return;
        }

        for (var i = 0; i < variants.Count; i++)
        {
            var variant = scope.Context.Entry(variants, i, name, nameof(name.Translations));
            if (variant.Kind == kind)
            {
                scope.ListElement(variants, i, variant.Value, NameVariantMap);
            }
        }
    }

    // A pointer to a submitter with nothing to keep it in but a list of xrefs: a pointer with substructures is kept whole.
    // Also used by the family's SUBM.
    internal static void MapSubmitterPointer(List<string> xrefs, GedcomElement owner, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Leaf(child, owner, scope))
        {
            scope.Context.Pointer(child, scope);
            xrefs.Add(child.Value!);
        }
    }

    // Generic so that each owner type gets its own cached static delegates, with no casts and no closures.
    private static class PieceRules<T>
        where T : GedcomElement, INamePiecesOwner
    {
        internal static readonly ChildWriter<T> WritePrefix = static (owner, scope) => scope.Texts(owner.PiecesOrNull?.PrefixesOrNull);

        internal static readonly ChildMapper<T> Prefix = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.Prefixes.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

        internal static readonly ChildWriter<T> WriteGiven = static (owner, scope) => scope.Texts(owner.PiecesOrNull?.GivensOrNull);

        internal static readonly ChildMapper<T> Given = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.Givens.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

        internal static readonly ChildWriter<T> WriteNickname = static (owner, scope) => scope.Texts(owner.PiecesOrNull?.NicknamesOrNull);

        internal static readonly ChildMapper<T> Nickname = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.Nicknames.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

        internal static readonly ChildWriter<T> WriteSurnamePrefix = static (owner, scope) => scope.Texts(owner.PiecesOrNull?.SurnamePrefixesOrNull);

        internal static readonly ChildMapper<T> SurnamePrefix = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.SurnamePrefixes.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

        internal static readonly ChildWriter<T> WriteSurname = static (owner, scope) => scope.Texts(owner.PiecesOrNull?.SurnamesOrNull);

        internal static readonly ChildMapper<T> Surname = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.Surnames.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

        internal static readonly ChildWriter<T> WriteSuffix = static (owner, scope) => scope.Texts(owner.PiecesOrNull?.SuffixesOrNull);

        internal static readonly ChildMapper<T> Suffix = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.Suffixes.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };
    }
}
