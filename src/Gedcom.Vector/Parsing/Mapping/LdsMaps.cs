using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The maps of the LDS ordinances: <c>BAPL</c>, <c>CONL</c>, <c>ENDL</c>, <c>SLGC</c> and <c>SLGS</c> (<see cref="OrdinanceMap"/>)
/// and the 7.0 <c>INIL</c> (<see cref="InitiatoryMap"/>), with their <c>STAT</c> and its date. The individual's rules are
/// added by <see cref="AddLdsOrdinances"/>, the family's <c>SLGS</c> by <see cref="MapOrdinance"/>.
/// </summary>
internal static class LdsMaps
{
    // Maps are declared after the maps their rules' delegates name, so each field is set before a delegate reads it.

    /// <summary>
    /// The children of an ordinance's <c>STAT</c> (7.0 <c>ord-STAT</c>): the date the status was set (<c>DATE</c>, 7.0
    /// <c>DATE-exact</c>), mapped into <see cref="LdsOrdinance.StatusDate"/>. Reached only through <see cref="MapStatus"/>,
    /// which puts every other child in <see cref="LdsOrdinance.StatusExtensions"/>.
    /// </summary>
    internal static readonly StructureMap<LdsOrdinance> OrdinanceStatusMap = new StructureMap<LdsOrdinance>("ord-STAT")
        .Add("DATE", "DATE-exact", GedcomVersions.Both, MapStatusDate, single: true,
            write: static (ordinance, scope) => CommonMaps.WriteDate(scope, ordinance.StatusDate, GedcomVersions.Both, 0));

    /// <summary>
    /// The children of <c>BAPL</c>, <c>CONL</c>, <c>ENDL</c>, <c>SLGC</c> and <c>SLGS</c>: the date, temple, place and
    /// status, notes and citations, and under <c>SLGC</c> the family the child was sealed to.
    /// </summary>
    internal static readonly StructureMap<LdsOrdinance> OrdinanceMap = new StructureMap<LdsOrdinance>("BAPL", "CONL", "ENDL", "SLGC", "SLGS")
        .AddOrdinanceDetail(GedcomVersions.Both)
        .Add("FAMC", "FAMC", GedcomVersions.Both, MapSealingFamily, single: true, pointer: PointerShape.Required, target: RecordKind.Family, under: ["SLGC"],
            write: static (ordinance, scope) => scope.Pointer(ordinance.FamilyXref));

    /// <summary>The children of the 7.0 <c>INIL</c>: the same as <see cref="OrdinanceMap"/> without a family. It is a map of its own because 5.5.1 has no <c>INIL</c>.</summary>
    internal static readonly StructureMap<LdsOrdinance> InitiatoryMap = new StructureMap<LdsOrdinance>("INIL")
        .AddOrdinanceDetail(GedcomVersions.V70);

    /// <summary>Adds the rules for the individual's ordinances (<c>BAPL</c>, <c>CONL</c>, <c>ENDL</c>, the 7.0 <c>INIL</c> and <c>SLGC</c>) to the individual record's map.</summary>
    internal static StructureMap<Individual> AddLdsOrdinances(this StructureMap<Individual> map) =>
        map.Add("BAPL", "BAPL", GedcomVersions.Both, static (i, c, s) => MapOrdinance(i.LdsOrdinances, c, s, LdsOrdinanceKind.Bapl), pointer: PointerShape.Empty,
                write: static (i, s) => WriteOrdinances(i, s, LdsOrdinanceKind.Bapl))
            .Add("CONL", "CONL", GedcomVersions.Both, static (i, c, s) => MapOrdinance(i.LdsOrdinances, c, s, LdsOrdinanceKind.Conl), pointer: PointerShape.Empty,
                write: static (i, s) => WriteOrdinances(i, s, LdsOrdinanceKind.Conl))
            .Add("ENDL", "ENDL", GedcomVersions.Both, static (i, c, s) => MapOrdinance(i.LdsOrdinances, c, s, LdsOrdinanceKind.Endl), pointer: PointerShape.Empty,
                write: static (i, s) => WriteOrdinances(i, s, LdsOrdinanceKind.Endl))
            .Add("INIL", "INIL", GedcomVersions.V70, static (i, c, s) => MapOrdinance(i.LdsOrdinances, c, s, LdsOrdinanceKind.Inil), pointer: PointerShape.Empty,
                write: static (i, s) => WriteOrdinances(i, s, LdsOrdinanceKind.Inil))
            .Add("SLGC", "SLGC", GedcomVersions.Both, static (i, c, s) => MapOrdinance(i.LdsOrdinances, c, s, LdsOrdinanceKind.Slgc), pointer: PointerShape.Empty,
                write: static (i, s) => WriteOrdinances(i, s, LdsOrdinanceKind.Slgc));

    /// <summary>
    /// Maps an ordinance structure into a new <see cref="LdsOrdinance"/> added to <paramref name="list"/>. An ordinance
    /// takes no payload: its rule's <see cref="PointerShape.Empty"/> keeps one with a payload whole as an extension of
    /// the owner, with <see cref="GedcomDiagnosticCode.InvalidPayload"/>, before this runs.
    /// </summary>
    internal static void MapOrdinance(List<LdsOrdinance> list, GedcomStructure child, MapScope scope, LdsOrdinanceKind kind) =>
        list.Add(scope.Context.Element(child, scope, new LdsOrdinance { Kind = kind }, kind == LdsOrdinanceKind.Inil ? InitiatoryMap : OrdinanceMap));

    private static StructureMap<LdsOrdinance> AddOrdinanceDetail(this StructureMap<LdsOrdinance> map, GedcomVersions versions) =>
        map.Add("DATE", "DATE", versions, static (ordinance, child, scope) => ordinance.Date = CommonMaps.MapDate(child, ordinance, scope), single: true,
                write: static (ordinance, scope) => CommonMaps.WriteDate(scope, ordinance.Date, GedcomVersions.V70, GedcomVersions.V70))
            .AddText("TEMP", "TEMP", versions, static ordinance => ordinance.Temple, static (ordinance, value) => ordinance.Temple = value)
            .Add("PLAC", "PLAC", versions, static (ordinance, child, scope) =>
                ordinance.Place = scope.Context.Element(child, scope, new Place { Name = child.Value }, PlaceMaps.PlaceMap), single: true,
                write: static (ordinance, scope) => scope.Element(ordinance.Place, ordinance.Place?.Name, PlaceMaps.PlaceMap))
            .Add("STAT", "ord-STAT", versions, MapStatus, single: true, write: WriteStatus)
            .AddNotes(versions)
            .AddCitations(versions);

    /// <summary>
    /// Reports each ordinance of <paramref name="individual"/> that no individual rule writes: the family's
    /// <c>SLGS</c>, and a kind that is not a member of the enumeration. A 7.0 <c>INIL</c> in a 5.5.1 write is not reported
    /// here: its rule is probed, which raises <see cref="GedcomDiagnosticCode.NotWrittenInVersion"/>.
    /// </summary>
    internal static void CheckIndividualKinds(Individual individual, WriteContext context)
    {
        if (individual.LdsOrdinancesOrNull is not { } ordinances)
        {
            return;
        }

        for (var i = 0; i < ordinances.Count; i++)
        {
            var ordinance = context.Entry(ordinances, i, individual, nameof(individual.LdsOrdinances));
            if (ordinance.Kind is not (LdsOrdinanceKind.Bapl or LdsOrdinanceKind.Conl or LdsOrdinanceKind.Endl or LdsOrdinanceKind.Inil or LdsOrdinanceKind.Slgc))
            {
                context.ReportNotWritable("LdsOrdinance.Kind");
            }
        }
    }

    /// <summary>
    /// Reports each spouse sealing of <paramref name="family"/> whose kind is lost, since every one is written as
    /// <c>SLGS</c>. The default kind (<c>BAPL</c>) cannot be told apart from one that was not set, so it is not reported.
    /// </summary>
    internal static void CheckSpouseSealingKinds(Family family, WriteContext context)
    {
        if (family.LdsSpouseSealingsOrNull is not { } sealings)
        {
            return;
        }

        for (var i = 0; i < sealings.Count; i++)
        {
            var sealing = context.Entry(sealings, i, family, nameof(family.LdsSpouseSealings));
            if (sealing.Kind is not (LdsOrdinanceKind.Slgs or default(LdsOrdinanceKind)))
            {
                context.ReportNotWritable("LdsOrdinance.Kind");
            }
        }
    }

    // The individual's ordinances share one list; each tag's rule writes the ordinances of its kind, in list order. The
    // 7.0 INIL has a map of its own. CheckIndividualKinds has refused a null entry by then.
    private static void WriteOrdinances(Individual individual, WriteScope scope, LdsOrdinanceKind kind)
    {
        if (individual.LdsOrdinancesOrNull is not { } ordinances)
        {
            return;
        }

        for (var i = 0; i < ordinances.Count; i++)
        {
            var ordinance = ordinances[i];
            if (ordinance.Kind == kind)
            {
                scope.ListElement(ordinances, i, null, kind == LdsOrdinanceKind.Inil ? InitiatoryMap : OrdinanceMap);
            }
        }
    }

    // STAT is the status value with the date it was set under it (DATE-exact: a TIME, never a PHRASE), then its extensions.
    // The ordinance is one element for all of them, so this writes them; the rule of OrdinanceStatusMap names the same date
    // for the map's completeness. A bare STAT is valid in neither version (7.0 ord-STAT takes an Enum payload, 5.5.1 an
    // LDS date status word), so a status date or an extension without a status has no form: reported, not written.
    private static void WriteStatus(LdsOrdinance ordinance, WriteScope scope)
    {
        if (ordinance.Status is not { } status)
        {
            if (ordinance.StatusDate is not null)
            {
                scope.NotWritable("LdsOrdinance.StatusDate");
            }

            if (scope.HasEntries(ordinance.StatusExtensionsOrNull, ordinance, nameof(ordinance.StatusExtensions)))
            {
                scope.NotWritable("LdsOrdinance.StatusExtensions");
            }

            return;
        }

        var line = scope.Line(status.Raw);
        if (line.IsWritten && ordinance.StatusDate is { } date)
        {
            CommonMaps.WriteDateLeaves(scope, line.Leaf("DATE", date.Raw), date, GedcomVersions.Both, 0);
        }

        line.Extensions(ordinance.StatusExtensionsOrNull, ordinance, nameof(ordinance.StatusExtensions));
    }

    // The family a child was sealed to: a pointer with no standard substructures, so one with any is kept whole.
    private static void MapSealingFamily(LdsOrdinance ordinance, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Leaf(child, ordinance, scope))
        {
            scope.Context.Pointer(child, scope);
            ordinance.FamilyXref = child.Value;
        }
    }

    // STAT is the status value, with its date and any extensions under it. The model holds all of them on the ordinance.
    private static void MapStatus(LdsOrdinance ordinance, GedcomStructure child, MapScope scope)
    {
        var context = scope.Context;
        context.Accounting?.Record(child, MappingDisposition.Modelled);
        ordinance.Status = context.Enum<OrdinanceStatus>(child);
        if (child.ChildCount > 0)
        {
            context.PushPath(child.Tag);
            OrdinanceStatusMap.MapChildren(ordinance, child, scope.TypeId, context, static (target, extension) => target.StatusExtensions.Add(extension));
            context.PopPath();
        }
    }

    // A DATE that MapDate would keep whole goes under the status, not under the ordinance, where another DATE belongs.
    private static void MapStatusDate(LdsOrdinance ordinance, GedcomStructure child, MapScope scope)
    {
        if (!CommonMaps.DatePartsMap.AcceptsAsLeaves(child, scope.TypeId, scope.Context.Versions))
        {
            scope.Context.KeepExtension(child, ordinance.StatusExtensions, scope.Index);
            scope.Context.Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
            return;
        }

        ordinance.StatusDate = CommonMaps.MapDate(child, ordinance, scope);
    }
}
