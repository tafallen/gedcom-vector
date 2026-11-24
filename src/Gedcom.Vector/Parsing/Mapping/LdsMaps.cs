using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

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
    /// which checks the status has no other child.
    /// </summary>
    internal static readonly StructureMap<LdsOrdinance> OrdinanceStatusMap = new StructureMap<LdsOrdinance>("ord-STAT")
        .Add("DATE", "DATE-exact", GedcomVersions.Both, static (ordinance, child, scope) =>
            ordinance.StatusDate = CommonMaps.MapDate(child, ordinance, scope), single: true);

    /// <summary>
    /// The children of <c>BAPL</c>, <c>CONL</c>, <c>ENDL</c>, <c>SLGC</c> and <c>SLGS</c>: the date, temple, place and
    /// status, notes and citations, and under <c>SLGC</c> the family the child was sealed to.
    /// </summary>
    internal static readonly StructureMap<LdsOrdinance> OrdinanceMap = new StructureMap<LdsOrdinance>("BAPL", "CONL", "ENDL", "SLGC", "SLGS")
        .AddOrdinanceDetail(GedcomVersions.Both)
        .Add("FAMC", "FAMC", GedcomVersions.Both, MapSealingFamily, single: true, pointer: PointerShape.Required, target: RecordKind.Family, under: ["SLGC"]);

    /// <summary>The children of the 7.0 <c>INIL</c>: the same as <see cref="OrdinanceMap"/> without a family. It is a map of its own because 5.5.1 has no <c>INIL</c>.</summary>
    internal static readonly StructureMap<LdsOrdinance> InitiatoryMap = new StructureMap<LdsOrdinance>("INIL")
        .AddOrdinanceDetail(GedcomVersions.V70);

    /// <summary>Adds the rules for the individual's ordinances (<c>BAPL</c>, <c>CONL</c>, <c>ENDL</c>, the 7.0 <c>INIL</c> and <c>SLGC</c>) to the individual record's map.</summary>
    internal static StructureMap<Individual> AddLdsOrdinances(this StructureMap<Individual> map) =>
        map.Add("BAPL", "BAPL", GedcomVersions.Both, static (i, c, s) => MapOrdinance(i.LdsOrdinances, i, c, s, LdsOrdinanceKind.Bapl))
            .Add("CONL", "CONL", GedcomVersions.Both, static (i, c, s) => MapOrdinance(i.LdsOrdinances, i, c, s, LdsOrdinanceKind.Conl))
            .Add("ENDL", "ENDL", GedcomVersions.Both, static (i, c, s) => MapOrdinance(i.LdsOrdinances, i, c, s, LdsOrdinanceKind.Endl))
            .Add("INIL", "INIL", GedcomVersions.V70, static (i, c, s) => MapOrdinance(i.LdsOrdinances, i, c, s, LdsOrdinanceKind.Inil))
            .Add("SLGC", "SLGC", GedcomVersions.Both, static (i, c, s) => MapOrdinance(i.LdsOrdinances, i, c, s, LdsOrdinanceKind.Slgc));

    /// <summary>
    /// Maps an ordinance structure into a new <see cref="LdsOrdinance"/> added to <paramref name="list"/>. An ordinance
    /// takes no payload: one with text is kept whole as an extension of <paramref name="owner"/>, with
    /// <see cref="GedcomDiagnosticCode.InvalidPayload"/> (a pointer is rejected earlier, by the rule's shape).
    /// </summary>
    internal static void MapOrdinance(List<LdsOrdinance> list, GedcomElement owner, GedcomStructure child, MapScope scope, LdsOrdinanceKind kind)
    {
        if (child.Value is not null)
        {
            scope.Context.KeepExtension(child, owner, scope.Index);
            scope.Context.Report(GedcomDiagnosticCode.InvalidPayload, child);
            return;
        }

        list.Add(scope.Context.Element(child, scope, new LdsOrdinance { Kind = kind }, kind == LdsOrdinanceKind.Inil ? InitiatoryMap : OrdinanceMap));
    }

    private static StructureMap<LdsOrdinance> AddOrdinanceDetail(this StructureMap<LdsOrdinance> map, GedcomVersions versions) =>
        map.Add("DATE", "DATE", versions, static (ordinance, child, scope) => ordinance.Date = CommonMaps.MapDate(child, ordinance, scope), single: true)
            .Add("TEMP", "TEMP", versions, static (ordinance, child, scope) =>
            {
                if (scope.Context.Leaf(child, ordinance, scope, []))
                {
                    ordinance.Temple = child.Value;
                }
            }, single: true)
            .Add("PLAC", "PLAC", versions, static (ordinance, child, scope) =>
                ordinance.Place = scope.Context.Element(child, scope, new Place { Name = child.Value }, PlaceMaps.PlaceMap), single: true)
            .Add("STAT", "ord-STAT", versions, MapStatus, single: true)
            .AddNotes(versions)
            .AddCitations(versions);

    // The family a child was sealed to: a pointer with no standard substructures, so one with any is kept whole.
    private static void MapSealingFamily(LdsOrdinance ordinance, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Leaf(child, ordinance, scope, []))
        {
            scope.Context.Pointer(child, scope);
            ordinance.FamilyXref = child.Value;
        }
    }

    // STAT is the status value, with at most one DATE (and its TIME) under it. The model holds the status and the date on
    // the ordinance, so a STAT with anything else, or a DATE the date reader would reject, is kept whole.
    private static void MapStatus(LdsOrdinance ordinance, GedcomStructure child, MapScope scope)
    {
        var context = scope.Context;
        var subs = child.ChildSpan;
        if (subs.IsEmpty)
        {
            // With no children Leaf cannot reject the structure; it only records it.
            context.Leaf(child, ordinance, scope, []);
            ordinance.Status = context.Enum<OrdinanceStatus>(child);
            return;
        }

        if (subs.Length != 1
            || !string.Equals(subs[0].Tag, "DATE", StringComparison.Ordinal)
            || subs[0].ValueIsPointer
            || !CommonMaps.DatePartsMap.AcceptsAsLeaves(subs[0], "DATE-exact", context.Versions))
        {
            context.KeepExtension(child, ordinance, scope.Index);
            context.Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
            return;
        }

        context.Accounting?.Record(child, MappingDisposition.Modelled);
        ordinance.Status = context.Enum<OrdinanceStatus>(child);
        context.PushPath(child.Tag);
        OrdinanceStatusMap.MapChildren(ordinance, child, scope.TypeId, context, static (target, extension) => target.Extensions.Add(extension));
        context.PopPath();
    }
}
