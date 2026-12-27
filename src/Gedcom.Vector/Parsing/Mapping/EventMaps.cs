using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>The children of the <c>FAMC</c> of an <c>ADOP</c> event while it is read: which parent adopted, and its phrase.</summary>
internal sealed class AdoptionParts
{
    /// <summary>Gets or sets the <c>ADOP</c> payload.</summary>
    public GedcomEnumValue<AdoptingParent>? AdoptedBy { get; set; }

    /// <summary>Gets or sets the 7.0 <c>ADOP.PHRASE</c> payload.</summary>
    public string? Phrase { get; set; }
}

/// <summary>
/// The maps of events and attributes, and the rules every event type shares. An event or attribute type has one type id
/// per tag (<c>BIRT</c>, <c>INDI-CENS</c>, <c>INDI-FACT</c>); a map serves every type id of its owner class, and each id
/// has the same substructures except where a rule says otherwise with <c>under</c> (<c>FAMC</c>).
/// </summary>
/// <remarks>
/// Reuse for family events and attributes (Task 12): the owner class derives from <see cref="GedcomElement"/>, implements
/// <see cref="IEventDetailOwner"/> (supplying only <c>Detail</c>) and its map ends the shared part with
/// <see cref="AddEventDetail{T}"/> (the detail rules apply under every id the map serves, or under the ids passed).
/// Everything specific to the owner (<c>AGE</c> for individuals, <c>HUSB</c> and <c>WIFE</c> for family events) is added
/// beside it with its own <c>under</c>.
/// </remarks>
internal static class EventMaps
{
    // Maps are declared after the maps their rules' delegates name, so each field is set before a delegate reads it.
    private static readonly string[] IndividualEventIds =
    [
        "ADOP", "BAPM", "BARM", "BASM", "BIRT", "BLES", "BURI", "INDI-CENS", "CHR", "CHRA", "CONF", "CREM", "DEAT", "EMIG", "INDI-EVEN",
        "FCOM", "GRAD", "IMMI", "NATU", "ORDN", "PROB", "RETI", "WILL",
    ];

    private static readonly string[] IndividualAttributeIds =
    [
        "CAST", "DSCR", "EDUC", "IDNO", "NATI", "INDI-NCHI", "NMR", "OCCU", "PROP", "INDI-RELI", "INDI-RESI", "SSN", "INDI-TITL", "INDI-FACT",
    ];

    /// <summary>
    /// The children of the <c>FAMC</c> of an <c>ADOP</c> event (7.0 <c>ADOP-FAMC</c>): <c>ADOP</c>, the parent who adopted
    /// (7.0 <c>FAMC-ADOP</c>), with its 7.0 <c>PHRASE</c>. Read through <see cref="MapContext.Scalar{TParts}"/>, since the
    /// model holds the family pointer and the adopter on the event.
    /// </summary>
    internal static readonly StructureMap<AdoptionParts> AdoptionFamilyMap = new StructureMap<AdoptionParts>("ADOP-FAMC", "FAMC-ADOP")
        .AddPart("ADOP", "FAMC-ADOP", GedcomVersions.Both, static (parts, child, scope) => parts.AdoptedBy = scope.Context.Enum<AdoptingParent>(child), single: true, under: ["ADOP-FAMC"])
        .AddPart("PHRASE", "PHRASE", GedcomVersions.V70, static (parts, child, _) => parts.Phrase = child.Value ?? "", single: true, under: ["FAMC-ADOP"]);

    /// <summary>
    /// The children of an individual event, for the 23 event type ids: the shared detail rules, <c>AGE</c>, and <c>FAMC</c>
    /// (a plain family pointer under <c>BIRT</c> and <c>CHR</c>, the adoption form under <c>ADOP</c>).
    /// </summary>
    internal static readonly StructureMap<IndividualEvent> IndividualEventMap = new StructureMap<IndividualEvent>(IndividualEventIds)
        .AddEventDetail()
        .AddAge()
        .Add("FAMC", "FAMC", GedcomVersions.Both, MapBirthFamily, single: true, pointer: PointerShape.Required, target: RecordKind.Family, under: ["BIRT", "CHR"],
            write: static (individualEvent, scope) => scope.Pointer(individualEvent.FamilyXref))
        .Add("FAMC", "ADOP-FAMC", GedcomVersions.Both, MapAdoptionFamily, single: true, pointer: PointerShape.Required, target: RecordKind.Family, under: ["ADOP"],
            write: WriteAdoptionFamily)
        .CheckWrite(CheckFamily);

    /// <summary>The children of an individual attribute, for the 14 attribute type ids: the shared detail rules and <c>AGE</c>.</summary>
    internal static readonly StructureMap<IndividualAttributeStructure> IndividualAttributeMap = new StructureMap<IndividualAttributeStructure>(IndividualAttributeIds)
        .AddEventDetail()
        .AddAge();

    /// <summary>The children of the 7.0 <c>NO</c>: its period (<c>NO-DATE</c>), notes and citations.</summary>
    internal static readonly StructureMap<NonEvent> NonEventMap = new StructureMap<NonEvent>("NO")
        .Add("DATE", "NO-DATE", GedcomVersions.V70, static (nonEvent, child, scope) => nonEvent.Date = CommonMaps.MapDate(child, nonEvent, scope), single: true,
            write: static (nonEvent, scope) => CommonMaps.WriteDate(scope, nonEvent.Date, 0, GedcomVersions.V70))
        .AddNotes(GedcomVersions.V70)
        .AddCitations(GedcomVersions.V70);

    /// <summary>
    /// Adds the rules for the 23 individual events, the 14 individual attributes and the 7.0 <c>NO</c> to the individual
    /// record's map, and the record's write check (<see cref="CheckKinds"/>).
    /// </summary>
    internal static StructureMap<Individual> AddEventsAndAttributes(this StructureMap<Individual> map) =>
        map.Add("ADOP", "ADOP", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Adoption), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Adoption))
            .Add("BAPM", "BAPM", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Baptism), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Baptism))
            .Add("BARM", "BARM", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.BarMitzvah), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.BarMitzvah))
            .Add("BASM", "BASM", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.BasMitzvah), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.BasMitzvah))
            .Add("BIRT", "BIRT", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Birth), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Birth))
            .Add("BLES", "BLES", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Blessing), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Blessing))
            .Add("BURI", "BURI", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Burial), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Burial))
            .Add("CENS", "INDI-CENS", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Census), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Census))
            .Add("CHR", "CHR", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Christening), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Christening))
            .Add("CHRA", "CHRA", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.AdultChristening), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.AdultChristening))
            .Add("CONF", "CONF", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Confirmation), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Confirmation))
            .Add("CREM", "CREM", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Cremation), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Cremation))
            .Add("DEAT", "DEAT", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Death), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Death))
            .Add("EMIG", "EMIG", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Emigration), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Emigration))
            .Add("EVEN", "INDI-EVEN", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Event), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Event))
            .Add("FCOM", "FCOM", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.FirstCommunion), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.FirstCommunion))
            .Add("GRAD", "GRAD", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Graduation), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Graduation))
            .Add("IMMI", "IMMI", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Immigration), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Immigration))
            .Add("NATU", "NATU", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Naturalization), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Naturalization))
            .Add("ORDN", "ORDN", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Ordination), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Ordination))
            .Add("PROB", "PROB", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Probate), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Probate))
            .Add("RETI", "RETI", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Retirement), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Retirement))
            .Add("WILL", "WILL", GedcomVersions.Both, static (i, c, s) => MapEvent(i, c, s, IndividualEventKind.Will), write: static (i, s) => WriteEvents(i, s, IndividualEventKind.Will))
            .Add("CAST", "CAST", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.Caste), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.Caste))
            .Add("DSCR", "DSCR", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.PhysicalDescription), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.PhysicalDescription))
            .Add("EDUC", "EDUC", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.Education), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.Education))
            .Add("IDNO", "IDNO", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.IdNumber), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.IdNumber))
            .Add("NATI", "NATI", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.Nationality), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.Nationality))
            .Add("NCHI", "INDI-NCHI", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.ChildCount), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.ChildCount))
            .Add("NMR", "NMR", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.MarriageCount), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.MarriageCount))
            .Add("OCCU", "OCCU", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.Occupation), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.Occupation))
            .Add("PROP", "PROP", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.Property), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.Property))
            .Add("RELI", "INDI-RELI", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.Religion), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.Religion))
            .Add("RESI", "INDI-RESI", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.Residence), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.Residence))
            .Add("SSN", "SSN", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.SocialSecurityNumber), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.SocialSecurityNumber))
            .Add("TITL", "INDI-TITL", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.Title), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.Title))
            .Add("FACT", "INDI-FACT", GedcomVersions.Both, static (i, c, s) => MapAttribute(i, c, s, IndividualAttributeKind.Fact), write: static (i, s) => WriteAttributes(i, s, IndividualAttributeKind.Fact))
            .Add("NO", "NO", GedcomVersions.V70, static (individual, child, scope) =>
                individual.NonEvents.Add(scope.Context.Element(
                    child, scope, new NonEvent { Kind = scope.Context.Enum<EventAttributeType>(child) }, NonEventMap)),
                write: static (individual, scope) => scope.Elements(individual.NonEventsOrNull, individual, nameof(individual.NonEvents), NonEventMap, static nonEvent => nonEvent.Kind.Raw))
            .CheckWrite(CheckKinds);

    /// <summary>
    /// Adds the rules every event and attribute shares to <paramref name="map"/>: <c>TYPE</c>, <c>DATE</c>, the 7.0
    /// <c>SDATE</c>, <c>PLAC</c>, <c>ADDR</c> with its contact details, <c>AGNC</c>, <c>RELI</c>, <c>CAUS</c>, <c>RESN</c>,
    /// the 7.0 <c>ASSO</c> and <c>UID</c>, and notes, citations and multimedia. They fill the owner's
    /// <see cref="IEventDetailOwner.Detail"/>. The owner's own substructures (<c>AGE</c>, <c>FAMC</c>) are added by the
    /// caller.
    /// </summary>
    /// <param name="map">The owner's map.</param>
    /// <param name="under">The event type ids the rules apply under, or null for every id the map serves. Prefer null: a
    /// rule with an <c>under</c> list costs a scan of the list on every lookup.</param>
    /// <param name="versions">The versions whose tables give these type ids the detail rules (the 7.0-only rules are
    /// added only when 7.0 is included). Call twice, once per version with its own <paramref name="under"/>, when the
    /// tables differ (the family attributes).</param>
    /// <returns><paramref name="map"/>.</returns>
    internal static StructureMap<T> AddEventDetail<T>(this StructureMap<T> map, string[]? under = null, GedcomVersions versions = GedcomVersions.Both)
        where T : GedcomElement, IEventDetailOwner
    {
        var v70 = versions & GedcomVersions.V70;
        map.Add("TYPE", "TYPE", versions, DetailRules<T>.MapType, single: true, under: under, write: DetailRules<T>.WriteType)
            .Add("DATE", "DATE", versions, DetailRules<T>.MapDate, single: true, under: under, write: DetailRules<T>.WriteDate);
        if (v70 != 0)
        {
            map.Add("SDATE", "SDATE", v70, DetailRules<T>.MapSortDate, single: true, under: under, write: DetailRules<T>.WriteSortDate);
        }

        map.Add("PLAC", "PLAC", versions, DetailRules<T>.MapPlace, single: true, under: under, write: DetailRules<T>.WritePlace)
            .AddAddressAndContact(under, versions)
            .Add("AGNC", "AGNC", versions, DetailRules<T>.MapAgency, single: true, under: under, write: DetailRules<T>.WriteAgency)
            .Add("RELI", "RELI", versions, DetailRules<T>.MapReligion, single: true, under: under, write: DetailRules<T>.WriteReligion)
            .Add("CAUS", "CAUS", versions, DetailRules<T>.MapCause, single: true, under: under, write: DetailRules<T>.WriteCause)
            .Add("RESN", "RESN", versions, DetailRules<T>.MapRestriction, single: true, under: under, write: DetailRules<T>.WriteRestriction);
        if (v70 != 0)
        {
            map.Add("ASSO", "ASSO", v70, DetailRules<T>.MapAssociation, pointer: PointerShape.Required, target: RecordKind.Individual, under: under, write: DetailRules<T>.WriteAssociations)
                .Add("UID", "UID", v70, DetailRules<T>.MapUid, under: under, write: DetailRules<T>.WriteUids);
        }

        return map.AddNotes(versions, under)
            .AddCitations(versions, under)
            .AddMediaLinks(versions, under);
    }

    /// <summary>
    /// Adds the <c>AGE</c> rule (a value with a 7.0 <c>PHRASE</c>) to <paramref name="map"/>, filling
    /// <see cref="IAgeOwner.Age"/>. Individual events and attributes have it; family events do not.
    /// </summary>
    internal static StructureMap<T> AddAge<T>(this StructureMap<T> map, string[]? under = null)
        where T : GedcomElement, IAgeOwner =>
        map.Add("AGE", "AGE", GedcomVersions.Both, AgeRules<T>.MapAge, single: true, under: under, write: AgeRules<T>.WriteAge);

    // The payload of every individual event but the generic EVEN is Y or nothing (7.0 and 5.5.1); anything else is still
    // kept as written (Ruling 5), with a warning.
    private static void MapEvent(Individual individual, GedcomStructure child, MapScope scope, IndividualEventKind kind)
    {
        if (kind != IndividualEventKind.Event && child.Value is { Length: > 0 } value && !string.Equals(value, "Y", StringComparison.Ordinal))
        {
            scope.Context.Report(GedcomDiagnosticCode.InvalidPayload, child);
        }

        individual.Events.Add(scope.Context.Element(child, scope, new IndividualEvent { Kind = kind, Value = child.Value }, IndividualEventMap));
    }

    private static void MapAttribute(Individual individual, GedcomStructure child, MapScope scope, IndividualAttributeKind kind) =>
        individual.Attributes.Add(scope.Context.Element(child, scope, new IndividualAttributeStructure { Kind = kind, Value = child.Value }, IndividualAttributeMap));

    // Each defined event and attribute kind has a rule of the individual record in both versions, so the only event or
    // attribute no rule writes is one whose kind is not a member of its enumeration (the model cannot put a family kind
    // on an individual's event): it is reported, not lost silently. The kinds are numbered from 0 with no gaps, and
    // the last member is the generic one (EVEN, FACT). The LDS ordinances have their own check (LdsMaps).
    private static void CheckKinds(Individual individual, string typeId, WriteContext context)
    {
        if (individual.EventsOrNull is { } events)
        {
            for (var i = 0; i < events.Count; i++)
            {
                var individualEvent = context.Entry(events, i, individual, nameof(individual.Events));
                if ((uint)individualEvent.Kind > (uint)IndividualEventKind.Event)
                {
                    context.ReportNotWritable("IndividualEvent.Kind");
                }
            }
        }

        if (individual.AttributesOrNull is { } attributes)
        {
            for (var i = 0; i < attributes.Count; i++)
            {
                var attribute = context.Entry(attributes, i, individual, nameof(individual.Attributes));
                if ((uint)attribute.Kind > (uint)IndividualAttributeKind.Fact)
                {
                    context.ReportNotWritable("IndividualAttributeStructure.Kind");
                }
            }
        }

        LdsMaps.CheckIndividualKinds(individual, context);
    }

    // The individual's events share one list; each tag's rule writes the events of its kind, in list order. CheckKinds has
    // refused a null entry by then, and these loops run once per tag, so they do not check again (WriteContext.Entry).
    private static void WriteEvents(Individual individual, WriteScope scope, IndividualEventKind kind)
    {
        if (individual.EventsOrNull is not { } events)
        {
            return;
        }

        for (var i = 0; i < events.Count; i++)
        {
            var individualEvent = events[i];
            if (individualEvent.Kind == kind)
            {
                scope.ListElement(events, i, individualEvent.Value, IndividualEventMap);
            }
        }
    }

    // The same for the attributes.
    private static void WriteAttributes(Individual individual, WriteScope scope, IndividualAttributeKind kind)
    {
        if (individual.AttributesOrNull is not { } attributes)
        {
            return;
        }

        for (var i = 0; i < attributes.Count; i++)
        {
            var attribute = attributes[i];
            if (attribute.Kind == kind)
            {
                scope.ListElement(attributes, i, attribute.Value, IndividualAttributeMap);
            }
        }
    }

    // FAMC under ADOP: the family pointer, with the parent who adopted (ADOP) and its 7.0 PHRASE as nested leaves. No
    // pointer, no line: the adopter alone has nowhere to go (CheckFamily reports it).
    private static void WriteAdoptionFamily(IndividualEvent individualEvent, WriteScope scope)
    {
        var line = scope.Line(individualEvent.FamilyXref, isPointer: true);
        if (!line.IsWritten || individualEvent.AdoptedBy is not { } adopter)
        {
            return;
        }

        var adopterLine = line.Leaf("ADOP", adopter.Raw);
        CommonMaps.WritePhrase(scope, adopterLine, individualEvent.AdoptedByPhrase);
    }

    // The family pointer is written only where a FAMC rule applies (BIRT, CHR, ADOP), and the adopter and its phrase only
    // under the ADOP event's FAMC line, so set anywhere else they have no form.
    private static void CheckFamily(IndividualEvent individualEvent, string typeId, WriteContext context)
    {
        var familyRule = individualEvent.FamilyXref is null ? null : IndividualEventMap.FindRule("FAMC", context.Versions, typeId);
        if (individualEvent.FamilyXref is not null && familyRule is null)
        {
            context.ReportNotWritable("IndividualEvent.FamilyXref");
        }

        var adopterLine = familyRule is not null && string.Equals(familyRule.TypeId, "ADOP-FAMC", StringComparison.Ordinal);
        if (individualEvent.AdoptedBy is not null && !adopterLine)
        {
            context.ReportNotWritable("IndividualEvent.AdoptedBy");
        }

        if (individualEvent.AdoptedByPhrase is not null && !(adopterLine && individualEvent.AdoptedBy is not null))
        {
            context.ReportNotWritable("IndividualEvent.AdoptedByPhrase");
        }
    }

    // FAMC under BIRT and CHR: a family pointer with no standard substructures, so one with any is kept whole.
    private static void MapBirthFamily(IndividualEvent individualEvent, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Leaf(child, individualEvent, scope))
        {
            scope.Context.Pointer(child, scope);
            individualEvent.FamilyXref = child.Value;
        }
    }

    // FAMC under ADOP: a family pointer with the parent who adopted (ADOP, with a 7.0 PHRASE). One with any other
    // substructure is kept whole, since the event holds the pointer and the adopter, not a link element.
    private static void MapAdoptionFamily(IndividualEvent individualEvent, GedcomStructure child, MapScope scope)
    {
        if (!scope.Context.Scalar(child, individualEvent, scope, AdoptionFamilyMap, out var parts))
        {
            return;
        }

        individualEvent.AdoptedBy = parts?.AdoptedBy;
        individualEvent.AdoptedByPhrase = parts?.Phrase;
        scope.Context.Pointer(child, scope);
        individualEvent.FamilyXref = child.Value;
    }

    // Generic so that each owner type gets its own cached static delegates, with no casts and no closures.
    private static class DetailRules<T>
        where T : GedcomElement, IEventDetailOwner
    {
        internal static readonly ChildWriter<T> WriteType = static (owner, scope) => scope.Text(owner.Detail.Type);

        internal static readonly ChildWriter<T> WriteDate = static (owner, scope) => CommonMaps.WriteDate(scope, owner.Detail.Date, GedcomVersions.V70, GedcomVersions.V70);

        internal static readonly ChildWriter<T> WriteSortDate = static (owner, scope) => CommonMaps.WriteDate(scope, owner.Detail.SortDate, GedcomVersions.V70, GedcomVersions.V70);

        internal static readonly ChildWriter<T> WritePlace = static (owner, scope) => scope.Element(owner.Detail.Place, owner.Detail.Place?.Name, PlaceMaps.PlaceMap);

        internal static readonly ChildWriter<T> WriteAgency = static (owner, scope) => scope.Text(owner.Detail.Agency);

        internal static readonly ChildWriter<T> WriteReligion = static (owner, scope) => scope.Text(owner.Detail.ReligiousAffiliation);

        internal static readonly ChildWriter<T> WriteCause = static (owner, scope) => scope.Text(owner.Detail.Cause);

        internal static readonly ChildWriter<T> WriteRestriction = static (owner, scope) => scope.Enum(owner.Detail.Restriction);

        internal static readonly ChildWriter<T> WriteAssociations = static (owner, scope) =>
            scope.Elements(owner.Detail.AssociationsOrNull, owner.Detail, nameof(owner.Detail.Associations), IndividualMaps.AssociationMap, static association => association.IndividualXref, isPointer: true);

        internal static readonly ChildWriter<T> WriteUids = static (owner, scope) => scope.Texts(owner.Detail.UidsOrNull);

        internal static readonly ChildMapper<T> MapType = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Detail.Type = child.Value ?? "";
            }
        };

        internal static readonly ChildMapper<T> MapDate = static (owner, child, scope) => owner.Detail.Date = CommonMaps.MapDate(child, owner, scope);

        internal static readonly ChildMapper<T> MapSortDate = static (owner, child, scope) => owner.Detail.SortDate = CommonMaps.MapDate(child, owner, scope);

        internal static readonly ChildMapper<T> MapPlace = static (owner, child, scope) =>
            owner.Detail.Place = scope.Context.Element(child, scope, new Place { Name = child.Value }, PlaceMaps.PlaceMap);

        internal static readonly ChildMapper<T> MapAgency = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Detail.Agency = child.Value ?? "";
            }
        };

        internal static readonly ChildMapper<T> MapReligion = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Detail.ReligiousAffiliation = child.Value ?? "";
            }
        };

        internal static readonly ChildMapper<T> MapCause = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Detail.Cause = child.Value ?? "";
            }
        };

        internal static readonly ChildMapper<T> MapRestriction = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Detail.Restriction = scope.Context.Enum<Restriction>(child);
            }
        };

        internal static readonly ChildMapper<T> MapAssociation = static (owner, child, scope) =>
        {
            scope.Context.Pointer(child, scope);
            owner.Detail.Associations.Add(scope.Context.Element(child, scope, new Association { IndividualXref = child.Value }, IndividualMaps.AssociationMap));
        };

        internal static readonly ChildMapper<T> MapUid = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                owner.Detail.Uids.Add(child.Value ?? "");
            }
        };
    }

    private static class AgeRules<T>
        where T : GedcomElement, IAgeOwner
    {
        internal static readonly ChildWriter<T> WriteAge = static (owner, scope) => CommonMaps.WritePhrased(scope, owner.Age?.Raw, owner.Age?.Phrase, "GedcomAge.Phrase");

        internal static readonly ChildMapper<T> MapAge = static (owner, child, scope) =>
        {
            if (NoteCitationMediaMaps.ReadPhraseScalar(child, owner, scope, out var phrase))
            {
                var age = new GedcomAge(child.Value ?? "") { Phrase = phrase };
                scope.Context.CheckAge(age, child);
                owner.Age = age;
            }
        };
    }
}
