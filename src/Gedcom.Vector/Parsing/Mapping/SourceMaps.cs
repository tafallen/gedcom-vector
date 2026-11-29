using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The maps of the <c>SOUR</c> record and its own substructures: <c>DATA</c> with the events it records, and the
/// repository citation <c>REPO</c> with its call numbers. Its notes, media links and the shared record rules reuse the
/// helpers of <see cref="NoteCitationMediaMaps"/> and <see cref="RecordMaps"/>.
/// </summary>
internal static class SourceMaps
{
    // Maps are declared after the maps their rules' delegates name, so each field is set before a delegate reads it.

    /// <summary>The children of <c>DATA.EVEN</c> (7.0 <c>DATA-EVEN</c>): its period <c>DATE</c> and <c>PLAC</c>.</summary>
    internal static readonly StructureMap<SourceDataEvent> DataEventMap = new StructureMap<SourceDataEvent>("DATA-EVEN")
        .Add("DATE", "DATA-EVEN-DATE", GedcomVersions.Both, static (recorded, child, scope) =>
            recorded.Date = CommonMaps.MapDate(child, recorded, scope), single: true)
        .Add("PLAC", "PLAC", GedcomVersions.Both, static (recorded, child, scope) =>
            recorded.Place = scope.Context.Element(child, scope, new Place { Name = child.Value }, PlaceMaps.PlaceMap), single: true);

    /// <summary>The children of the record's <c>DATA</c>: <c>EVEN</c>, <c>AGNC</c> and notes.</summary>
    internal static readonly StructureMap<SourceData> SourceDataMap = new StructureMap<SourceData>("DATA")
        .Add("EVEN", "DATA-EVEN", GedcomVersions.Both, static (data, child, scope) =>
        {
            var recorded = new SourceDataEvent();
            if (child.Value is not null)
            {
                scope.Context.EnumList(child, recorded.Types);
            }

            data.Events.Add(scope.Context.Element(child, scope, recorded, DataEventMap));
        })
        .Add("AGNC", "AGNC", GedcomVersions.Both, static (data, child, scope) =>
        {
            if (scope.Context.Leaf(child, data, scope, []))
            {
                data.Agency = child.Value;
            }
        }, single: true)
        .AddNotes();

    /// <summary>The children of a call number, <c>CALN</c>: its <c>MEDI</c>.</summary>
    internal static readonly StructureMap<CallNumber> CallNumberMap = new StructureMap<CallNumber>("CALN")
        .Add("MEDI", "MEDI", GedcomVersions.Both, MapCallNumberMedium, single: true);

    /// <summary>The children of a repository citation, <c>REPO</c>: the call numbers <c>CALN</c> and notes.</summary>
    internal static readonly StructureMap<RepositoryCitation> RepositoryCitationMap = new StructureMap<RepositoryCitation>("REPO")
        .Add("CALN", "CALN", GedcomVersions.Both, static (citation, child, scope) =>
            citation.CallNumbers.Add(scope.Context.Element(child, scope, new CallNumber { Value = child.Value }, CallNumberMap)))
        .AddNotes();

    /// <summary>
    /// The children of <c>SOUR</c>: <c>DATA</c>, <c>AUTH</c>, <c>TITL</c>, <c>ABBR</c>, <c>PUBL</c>, <c>TEXT</c>, the
    /// repository citations <c>REPO</c>, multimedia links, then the shared record rules (notes, identifiers, change
    /// dates).
    /// </summary>
    internal static readonly StructureMap<SourceRecord> SourceRecordMap = new StructureMap<SourceRecord>("record-SOUR")
        .Add("DATA", "DATA", GedcomVersions.Both, static (source, child, scope) =>
            source.Data = scope.Context.Element(child, scope, new SourceData(), SourceDataMap), single: true, pointer: PointerShape.Empty)
        .Add("AUTH", "AUTH", GedcomVersions.Both, static (source, child, scope) =>
        {
            if (scope.Context.Leaf(child, source, scope, []))
            {
                source.Author = child.Value;
            }
        }, single: true)
        .Add("TITL", "TITL", GedcomVersions.Both, static (source, child, scope) =>
        {
            if (scope.Context.Leaf(child, source, scope, []))
            {
                source.Title = child.Value;
            }
        }, single: true)
        .Add("ABBR", "ABBR", GedcomVersions.Both, static (source, child, scope) =>
        {
            if (scope.Context.Leaf(child, source, scope, []))
            {
                source.Abbreviation = child.Value;
            }
        }, single: true)
        .Add("PUBL", "PUBL", GedcomVersions.Both, static (source, child, scope) =>
        {
            if (scope.Context.Leaf(child, source, scope, []))
            {
                source.Publication = child.Value;
            }
        }, single: true)
        .Add("TEXT", "TEXT", GedcomVersions.Both, static (source, child, scope) =>
            source.Text = scope.Context.Element(child, scope, new SourceText { Text = child.Value }, NoteCitationMediaMaps.SourceTextMap), single: true)
        .Add("REPO", "REPO", GedcomVersions.V70, MapRepositoryCitation, pointer: PointerShape.Required, target: RecordKind.Repository)
        .Add("REPO", "REPO", GedcomVersions.V551, MapRepositoryCitation, pointer: PointerShape.Optional, target: RecordKind.Repository)
        .AddMediaLinks()
        .AddRecordRules("record-SOUR");

    // A pointer, or in 5.5.1 no payload at all. A 5.5.1 REPO with text is neither, so it is kept whole (like an OBJE).
    private static void MapRepositoryCitation(SourceRecord source, GedcomStructure child, MapScope scope)
    {
        var citation = new RepositoryCitation();
        if (child.ValueIsPointer)
        {
            citation.RepositoryXref = child.Value;
            scope.Context.Pointer(child, scope);
        }
        else if (!string.IsNullOrEmpty(child.Value))
        {
            scope.Context.KeepExtension(child, source, scope.Index);
            scope.Context.Report(GedcomDiagnosticCode.InvalidPayload, child);
            return;
        }

        source.RepositoryCitations.Add(scope.Context.Element(child, scope, citation, RepositoryCitationMap));
    }

    // MEDI is one scalar (the medium and its 7.0 PHRASE) read through MediumPartsMap, which owns the MEDI type id. A MEDI
    // with any other substructure (a 5.5.1 PHRASE, an extension) is kept whole on the call number with 3003.
    private static void MapCallNumberMedium(CallNumber callNumber, GedcomStructure child, MapScope scope)
    {
        var parts = new MediumParts();
        if (child.ChildCount == 0)
        {
            // With no children Leaf cannot reject the structure; it only records it.
            scope.Context.Leaf(child, callNumber, scope, []);
        }
        else if (!scope.Context.Scalar(child, callNumber, scope, NoteCitationMediaMaps.MediumPartsMap, parts))
        {
            return;
        }

        callNumber.Medium = scope.Context.Enum<Medium>(child);
        callNumber.MediumPhrase = parts.MediumPhrase;
    }
}
