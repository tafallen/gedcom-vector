using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The maps of the <c>FAM</c> record and its own substructures: the spouses and children, and the family events and
/// attributes, which reuse the shared event detail rules of <see cref="EventMaps"/>. LDS spouse sealings come from
/// <see cref="LdsMaps"/>.
/// </summary>
internal static class FamilyMaps
{
    // Maps are declared after the maps their rules' delegates name, so each field is set before a delegate reads it.
    private static readonly string[] FamilyEventIds =
    [
        "ANUL", "FAM-CENS", "DIV", "DIVF", "ENGA", "MARB", "MARC", "MARL", "MARR", "MARS", "FAM-EVEN",
    ];

    /// <summary>The children of a family event, for the 11 event type ids: the shared detail rules and the spouses' ages (<c>HUSB</c>, <c>WIFE</c>).</summary>
    internal static readonly StructureMap<FamilyEvent> FamilyEventMap = new StructureMap<FamilyEvent>(FamilyEventIds)
        .AddEventDetail()
        .AddSpouseAges();

    /// <summary>
    /// The children of a family attribute, for the type ids <c>FAM-NCHI</c>, <c>FAM-RESI</c> and <c>FAM-FACT</c>. In 7.0 all
    /// three have the shared detail rules and the spouses' ages. In 5.5.1 only <c>RESI</c> has them: the 5.5.1
    /// <c>NCHI</c> has no substructures, and <c>FACT</c> is 7.0 only.
    /// </summary>
    internal static readonly StructureMap<FamilyAttributeStructure> FamilyAttributeMap = new StructureMap<FamilyAttributeStructure>("FAM-NCHI", "FAM-RESI", "FAM-FACT")
        .AddEventDetail(null, GedcomVersions.V70)
        .AddSpouseAges(null, GedcomVersions.V70)
        .AddEventDetail(["FAM-RESI"], GedcomVersions.V551)
        .AddSpouseAges(["FAM-RESI"], GedcomVersions.V551);

    /// <summary>
    /// The children of <c>FAM</c>: the restriction, the events, attributes and 7.0 non-events, the spouses and children
    /// (pointers to individuals, each with a 7.0 <c>PHRASE</c>), the 7.0 associations, submitters, LDS spouse sealings,
    /// citations and media, then the shared record rules (<c>RecordMaps.AddRecordRules</c>).
    /// </summary>
    internal static readonly StructureMap<Family> FamilyMap = new StructureMap<Family>("record-FAM")
        .Add("RESN", "RESN", GedcomVersions.Both, static (family, child, scope) =>
        {
            if (scope.Context.Leaf(child, family, scope))
            {
                family.Restriction = scope.Context.Enum<Restriction>(child);
            }
        }, single: true)
        .Add("ANUL", "ANUL", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.Annulment))
        .Add("CENS", "FAM-CENS", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.Census))
        .Add("DIV", "DIV", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.Divorce))
        .Add("DIVF", "DIVF", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.DivorceFiled))
        .Add("ENGA", "ENGA", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.Engagement))
        .Add("MARB", "MARB", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.MarriageBanns))
        .Add("MARC", "MARC", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.MarriageContract))
        .Add("MARL", "MARL", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.MarriageLicense))
        .Add("MARR", "MARR", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.Marriage))
        .Add("MARS", "MARS", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.MarriageSettlement))
        .Add("EVEN", "FAM-EVEN", GedcomVersions.Both, static (f, c, s) => MapEvent(f, c, s, FamilyEventKind.Event))
        .Add("RESI", "FAM-RESI", GedcomVersions.Both, static (f, c, s) => MapAttribute(f, c, s, FamilyAttributeKind.Residence))
        .Add("FACT", "FAM-FACT", GedcomVersions.V70, static (f, c, s) => MapAttribute(f, c, s, FamilyAttributeKind.Fact))

        // NCHI is a single child count in 5.5.1 and a repeatable attribute with full detail in 7.0 (Ruling 7). Attributes is
        // a list, so a 5.5.1 repeat is still mapped, with RepeatedBeyondCardinality.
        .Add("NCHI", "FAM-NCHI", GedcomVersions.V551, static (f, c, s) =>
        {
            MapAttribute(f, c, s, FamilyAttributeKind.ChildCount);
            s.Context.ReportRepeated(c, s);
        }, single: true, overflowsToList: true)
        .Add("NCHI", "FAM-NCHI", GedcomVersions.V70, static (f, c, s) => MapAttribute(f, c, s, FamilyAttributeKind.ChildCount))
        .Add("NO", "NO", GedcomVersions.V70, static (family, child, scope) =>
            family.NonEvents.Add(scope.Context.Element(
                child, scope, new NonEvent { Kind = scope.Context.Enum<EventAttributeType>(child) }, EventMaps.NonEventMap)))
        .Add("HUSB", "FAM-HUSB", GedcomVersions.Both, static (family, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            family.Husband = scope.Context.Element(child, scope, new IndividualReference { Xref = child.Value }, IndividualMaps.IndividualReferenceMap);
        }, single: true, pointer: PointerShape.Required, target: RecordKind.Individual)
        .Add("WIFE", "FAM-WIFE", GedcomVersions.Both, static (family, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            family.Wife = scope.Context.Element(child, scope, new IndividualReference { Xref = child.Value }, IndividualMaps.IndividualReferenceMap);
        }, single: true, pointer: PointerShape.Required, target: RecordKind.Individual)
        .Add("CHIL", "CHIL", GedcomVersions.Both, static (family, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            family.Children.Add(scope.Context.Element(child, scope, new IndividualReference { Xref = child.Value }, IndividualMaps.IndividualReferenceMap));
        }, pointer: PointerShape.Required, target: RecordKind.Individual)
        .Add("ASSO", "ASSO", GedcomVersions.V70, static (family, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            family.Associations.Add(scope.Context.Element(child, scope, new Association { IndividualXref = child.Value }, IndividualMaps.AssociationMap));
        }, pointer: PointerShape.Required, target: RecordKind.Individual)
        .Add("SUBM", "SUBM", GedcomVersions.Both, static (family, child, scope) =>
            IndividualMaps.MapSubmitterPointer(family.SubmitterXrefs, family, child, scope), pointer: PointerShape.Required, target: RecordKind.Submitter)
        .Add("SLGS", "SLGS", GedcomVersions.Both, static (family, child, scope) =>
            LdsMaps.MapOrdinance(family.LdsSpouseSealings, child, scope, LdsOrdinanceKind.Slgs), pointer: PointerShape.Empty)
        .AddCitations()
        .AddMediaLinks()
        .AddRecordRules("record-FAM");

    /// <summary>
    /// Adds the <c>HUSB</c> and <c>WIFE</c> rules of an event or attribute of a family to <paramref name="map"/>: each has
    /// no payload and one <c>AGE</c> (with a 7.0 <c>PHRASE</c>), which fill <see cref="ISpouseAgeOwner.HusbandAge"/> and
    /// <see cref="ISpouseAgeOwner.WifeAge"/>. A <c>HUSB</c> or <c>WIFE</c> with anything else under it is kept whole.
    /// </summary>
    /// <param name="map">The owner's map.</param>
    /// <param name="under">The type ids the rules apply under, or null for every id the map serves.</param>
    /// <param name="versions">The versions whose tables give the owner the spouses.</param>
    /// <returns><paramref name="map"/>.</returns>
    internal static StructureMap<T> AddSpouseAges<T>(this StructureMap<T> map, string[]? under = null, GedcomVersions versions = GedcomVersions.Both)
        where T : GedcomElement, ISpouseAgeOwner =>
        map.Add("HUSB", "HUSB", versions, SpouseRules<T>.MapHusband, single: true, pointer: PointerShape.Empty, under: under)
            .Add("WIFE", "WIFE", versions, SpouseRules<T>.MapWife, single: true, pointer: PointerShape.Empty, under: under);

    // Every family event but the generic EVEN accepts Y or nothing, in both versions (the 5.5.1 grammar gives the Y to
    // MARR only, but a Y on another event is accepted without a warning). Any other payload is still kept as written
    // (Ruling 5), with InvalidPayload.
    private static void MapEvent(Family family, GedcomStructure child, MapScope scope, FamilyEventKind kind)
    {
        if (kind != FamilyEventKind.Event && child.Value is { Length: > 0 } value && !string.Equals(value, "Y", StringComparison.Ordinal))
        {
            scope.Context.Report(GedcomDiagnosticCode.InvalidPayload, child);
        }

        family.Events.Add(scope.Context.Element(child, scope, new FamilyEvent { Kind = kind, Value = child.Value }, FamilyEventMap));
    }

    private static void MapAttribute(Family family, GedcomStructure child, MapScope scope, FamilyAttributeKind kind) =>
        family.Attributes.Add(scope.Context.Element(child, scope, new FamilyAttributeStructure { Kind = kind, Value = child.Value }, FamilyAttributeMap));

    // A HUSB or WIFE of an event: no payload (the rule's Empty shape rejects one), and one AGE as its only child. Anything
    // else keeps the whole structure: no AGE at all (missing required content) is InvalidPayload (3005); another child
    // is 3003 via Scalar.
    private static GedcomAge? ReadSpouseAge(GedcomStructure child, GedcomElement owner, MapScope scope)
    {
        if (child.ChildCount == 0)
        {
            scope.Context.KeepExtension(child, owner, scope.Index);
            scope.Context.Report(GedcomDiagnosticCode.InvalidPayload, child);
            return null;
        }

        if (!scope.Context.Scalar(child, owner, scope, NoteCitationMediaMaps.PhrasePartsMap, out var parts))
        {
            return null;
        }

        var age = new GedcomAge(parts?.Age ?? "") { Phrase = parts?.Phrase };
        if (parts?.AgeAt is { } ageAt)
        {
            scope.Context.PushPath(child.Tag);
            ValueChecks.CheckAge(age, ageAt, scope.Context);
            scope.Context.PopPath();
        }

        return age;
    }

    // Generic so that each owner type gets its own cached static delegates, with no casts and no closures.
    private static class SpouseRules<T>
        where T : GedcomElement, ISpouseAgeOwner
    {
        internal static readonly ChildMapper<T> MapHusband = static (owner, child, scope) => owner.HusbandAge = ReadSpouseAge(child, owner, scope);

        internal static readonly ChildMapper<T> MapWife = static (owner, child, scope) => owner.WifeAge = ReadSpouseAge(child, owner, scope);
    }
}
