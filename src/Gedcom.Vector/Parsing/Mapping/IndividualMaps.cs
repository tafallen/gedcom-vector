using Gedcom.Vector.Model;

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
        .Add("LANG", "LANG", GedcomVersions.V70, static (variant, child, scope) =>
        {
            if (scope.Context.Leaf(child, variant, scope))
            {
                variant.Language = child.Value ?? "";
            }
        }, single: true, under: ["NAME-TRAN"])
        .AddNamePieces(["NAME-TRAN"], ["g551-FONE", "g551-ROMN"])
        .Add("TYPE", "g551-FONE-TYPE", GedcomVersions.V551, MapMethod, single: true, under: ["g551-FONE"])
        .Add("TYPE", "g551-ROMN-TYPE", GedcomVersions.V551, MapMethod, single: true, under: ["g551-ROMN"])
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
        }, single: true)
        .AddNamePieces(["INDI-NAME"], ["INDI-NAME"])
        .AddNotes()
        .AddCitations()
        .Add("TRAN", "NAME-TRAN", GedcomVersions.V70, static (name, child, scope) =>
            name.Translations.Add(scope.Context.Element(
                child, scope, new NameVariant { Kind = NameVariantKind.Translation, Value = child.Value }, NameVariantMap)))
        .Add("FONE", "g551-FONE", GedcomVersions.V551, static (name, child, scope) =>
            name.Translations.Add(scope.Context.Element(
                child, scope, new NameVariant { Kind = NameVariantKind.Phonetic, Value = child.Value }, NameVariantMap)))
        .Add("ROMN", "g551-ROMN", GedcomVersions.V551, static (name, child, scope) =>
            name.Translations.Add(scope.Context.Element(
                child, scope, new NameVariant { Kind = NameVariantKind.Romanised, Value = child.Value }, NameVariantMap)));

    /// <summary>The children of the <c>FAMC</c> link of an individual (7.0 <c>INDI-FAMC</c>): <c>PEDI</c>, <c>STAT</c> and notes.</summary>
    internal static readonly StructureMap<ChildFamilyLink> ChildFamilyLinkMap = new StructureMap<ChildFamilyLink>("INDI-FAMC")
        .Add("PEDI", "PEDI", GedcomVersions.Both, static (link, child, scope) =>
        {
            if (NoteCitationMediaMaps.ReadPhraseScalar(child, link, scope, out var phrase))
            {
                link.Pedigree = scope.Context.Enum<Pedigree>(child);
                link.PedigreePhrase = phrase;
            }
        }, single: true)
        .Add("STAT", "FAMC-STAT", GedcomVersions.Both, static (link, child, scope) =>
        {
            if (NoteCitationMediaMaps.ReadPhraseScalar(child, link, scope, out var phrase))
            {
                link.Status = scope.Context.Enum<ChildLinkStatus>(child);
                link.StatusPhrase = phrase;
            }
        }, single: true)
        .AddNotes();

    /// <summary>The children of the <c>FAMS</c> link of an individual: notes.</summary>
    internal static readonly StructureMap<SpouseFamilyLink> SpouseFamilyLinkMap = new StructureMap<SpouseFamilyLink>("FAMS")
        .AddNotes();

    /// <summary>
    /// The children of a pointer to an individual that has only a 7.0 <c>PHRASE</c>: <c>ALIA</c> and a family's
    /// <c>FAM-HUSB</c>, <c>FAM-WIFE</c> and <c>CHIL</c>.
    /// </summary>
    internal static readonly StructureMap<IndividualReference> IndividualReferenceMap = new StructureMap<IndividualReference>("ALIA", "FAM-HUSB", "FAM-WIFE", "CHIL")
        .Add("PHRASE", "PHRASE", GedcomVersions.V70, static (reference, child, scope) =>
        {
            if (scope.Context.Leaf(child, reference, scope))
            {
                reference.Phrase = child.Value ?? "";
            }
        }, single: true);

    /// <summary>
    /// The children of <c>ASSO</c>: the 7.0 <c>PHRASE</c> and <c>ROLE</c> (with its own <c>PHRASE</c>), the 5.5.1
    /// <c>RELA</c>, citations and notes.
    /// </summary>
    internal static readonly StructureMap<Association> AssociationMap = new StructureMap<Association>("ASSO")
        .Add("PHRASE", "PHRASE", GedcomVersions.V70, static (association, child, scope) =>
        {
            if (scope.Context.Leaf(child, association, scope))
            {
                association.IndividualPhrase = child.Value ?? "";
            }
        }, single: true)
        .Add("ROLE", "ROLE", GedcomVersions.V70, static (association, child, scope) =>
        {
            if (NoteCitationMediaMaps.ReadPhraseScalar(child, association, scope, out var phrase))
            {
                association.Role = scope.Context.Enum<AssociationRole>(child);
                association.RolePhrase = phrase;
            }
        }, single: true)
        .Add("RELA", "g551-RELA", GedcomVersions.V551, static (association, child, scope) =>
        {
            if (scope.Context.Leaf(child, association, scope))
            {
                association.Relationship = child.Value ?? "";
            }
        }, single: true)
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
        }, single: true)
        .Add("NAME", "INDI-NAME", GedcomVersions.Both, static (individual, child, scope) =>
            individual.Names.Add(scope.Context.Element(child, scope, new PersonalName { Value = child.Value }, NameMap)))
        .Add("SEX", "SEX", GedcomVersions.Both, static (individual, child, scope) =>
        {
            if (scope.Context.Leaf(child, individual, scope))
            {
                individual.Sex = scope.Context.Enum<Sex>(child);
            }
        }, single: true)
        .Add("FAMC", "INDI-FAMC", GedcomVersions.Both, static (individual, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            individual.ChildOfFamilies.Add(scope.Context.Element(child, scope, new ChildFamilyLink { FamilyXref = child.Value }, ChildFamilyLinkMap));
        }, pointer: PointerShape.Required, target: RecordKind.Family)
        .Add("FAMS", "FAMS", GedcomVersions.Both, static (individual, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            individual.SpouseOfFamilies.Add(scope.Context.Element(child, scope, new SpouseFamilyLink { FamilyXref = child.Value }, SpouseFamilyLinkMap));
        }, pointer: PointerShape.Required, target: RecordKind.Family)
        .Add("SUBM", "SUBM", GedcomVersions.Both, static (individual, child, scope) =>
            MapSubmitterPointer(individual.SubmitterXrefs, individual, child, scope), pointer: PointerShape.Required, target: RecordKind.Submitter)
        .Add("ASSO", "ASSO", GedcomVersions.Both, static (individual, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            individual.Associations.Add(scope.Context.Element(child, scope, new Association { IndividualXref = child.Value }, AssociationMap));
        }, pointer: PointerShape.Required, target: RecordKind.Individual)
        .Add("ALIA", "ALIA", GedcomVersions.Both, static (individual, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            individual.Aliases.Add(scope.Context.Element(child, scope, new IndividualReference { Xref = child.Value }, IndividualReferenceMap));
        }, pointer: PointerShape.Required, target: RecordKind.Individual)
        .Add("ANCI", "ANCI", GedcomVersions.Both, static (individual, child, scope) =>
            MapSubmitterPointer(individual.AncestorInterestXrefs, individual, child, scope), pointer: PointerShape.Required, target: RecordKind.Submitter)
        .Add("DESI", "DESI", GedcomVersions.Both, static (individual, child, scope) =>
            MapSubmitterPointer(individual.DescendantInterestXrefs, individual, child, scope), pointer: PointerShape.Required, target: RecordKind.Submitter)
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
        map.Add("NPFX", "NPFX", GedcomVersions.V70, PieceRules<T>.Prefix, under: under70)
            .Add("NPFX", "NPFX", GedcomVersions.V551, PieceRules<T>.Prefix, single: true, under: under551, overflowsToList: true)
            .Add("GIVN", "GIVN", GedcomVersions.V70, PieceRules<T>.Given, under: under70)
            .Add("GIVN", "GIVN", GedcomVersions.V551, PieceRules<T>.Given, single: true, under: under551, overflowsToList: true)
            .Add("NICK", "NICK", GedcomVersions.V70, PieceRules<T>.Nickname, under: under70)
            .Add("NICK", "NICK", GedcomVersions.V551, PieceRules<T>.Nickname, single: true, under: under551, overflowsToList: true)
            .Add("SPFX", "SPFX", GedcomVersions.V70, PieceRules<T>.SurnamePrefix, under: under70)
            .Add("SPFX", "SPFX", GedcomVersions.V551, PieceRules<T>.SurnamePrefix, single: true, under: under551, overflowsToList: true)
            .Add("SURN", "SURN", GedcomVersions.V70, PieceRules<T>.Surname, under: under70)
            .Add("SURN", "SURN", GedcomVersions.V551, PieceRules<T>.Surname, single: true, under: under551, overflowsToList: true)
            .Add("NSFX", "NSFX", GedcomVersions.V70, PieceRules<T>.Suffix, under: under70)
            .Add("NSFX", "NSFX", GedcomVersions.V551, PieceRules<T>.Suffix, single: true, under: under551, overflowsToList: true);

    private static void MapMethod(NameVariant variant, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Leaf(child, variant, scope))
        {
            variant.Method = child.Value ?? "";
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
        internal static readonly ChildMapper<T> Prefix = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.Prefixes.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

        internal static readonly ChildMapper<T> Given = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.Givens.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

        internal static readonly ChildMapper<T> Nickname = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.Nicknames.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

        internal static readonly ChildMapper<T> SurnamePrefix = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.SurnamePrefixes.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

        internal static readonly ChildMapper<T> Surname = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Pieces.Surnames.Add(child.Value ?? "");
                scope.Context.ReportRepeated(child, scope);
            }
        };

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
