using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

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
            recorded.Date = CommonMaps.MapDate(child, recorded, scope), single: true,
            write: static (recorded, scope) => CommonMaps.WriteDate(scope, recorded.Date, 0, GedcomVersions.V70))
        .Add("PLAC", "PLAC", GedcomVersions.Both, static (recorded, child, scope) =>
            recorded.Place = scope.Context.Element(child, scope, new Place { Name = child.Value }, PlaceMaps.PlaceMap), single: true,
            write: static (recorded, scope) => scope.Element(recorded.Place, recorded.Place?.Name, PlaceMaps.PlaceMap));

    // The line value of a DATA.EVEN: the event types, as read, joined with ", " (Plan 3 Ruling 10). None is the bare tag.
    // One type is its own text. Several are copied into the one string the line needs, sized first, so there is no
    // intermediate buffer, builder or array.
    private static string? JoinTypes(SourceDataEvent recorded)
    {
        var types = recorded.TypesOrNull;
        if (types is null || types.Count == 0)
        {
            return null;
        }

        if (types.Count == 1)
        {
            return types[0].Raw;
        }

        var length = (types.Count - 1) * 2;
        foreach (var type in types)
        {
            length += type.Raw.Length;
        }

        return string.Create(length, types, static (span, list) =>
        {
            var position = 0;
            for (var i = 0; i < list.Count; i++)
            {
                if (i > 0)
                {
                    span[position++] = ',';
                    span[position++] = ' ';
                }

                list[i].Raw.CopyTo(span[position..]);
                position += list[i].Raw.Length;
            }
        });
    }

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
        }, write: static (data, scope) => scope.Elements(data.EventsOrNull, DataEventMap, JoinTypes))
        .AddText("AGNC", "AGNC", GedcomVersions.Both, static data => data.Agency, static (data, value) => data.Agency = value)
        .AddNotes();

    /// <summary>The children of a call number, <c>CALN</c>: its <c>MEDI</c>.</summary>
    internal static readonly StructureMap<CallNumber> CallNumberMap = new StructureMap<CallNumber>("CALN")
        .Add("MEDI", "MEDI", GedcomVersions.Both, MapCallNumberMedium, single: true,
            write: static (callNumber, scope) => CommonMaps.WritePhrased(scope, callNumber.Medium?.Raw, callNumber.MediumPhrase, "CallNumber.MediumPhrase"));

    /// <summary>The children of a repository citation, <c>REPO</c>: the call numbers <c>CALN</c> and notes.</summary>
    internal static readonly StructureMap<RepositoryCitation> RepositoryCitationMap = new StructureMap<RepositoryCitation>("REPO")
        .Add("CALN", "CALN", GedcomVersions.Both, static (citation, child, scope) =>
            citation.CallNumbers.Add(scope.Context.Element(child, scope, new CallNumber { Value = child.Value }, CallNumberMap)),
            write: static (citation, scope) => scope.Elements(citation.CallNumbersOrNull, CallNumberMap, static callNumber => callNumber.Value))
        .AddNotes();

    /// <summary>
    /// The children of <c>SOUR</c>: <c>DATA</c>, <c>AUTH</c>, <c>TITL</c>, <c>ABBR</c>, <c>PUBL</c>, <c>TEXT</c>, the
    /// repository citations <c>REPO</c>, multimedia links, then the shared record rules (notes, identifiers, change
    /// dates).
    /// </summary>
    internal static readonly StructureMap<SourceRecord> SourceRecordMap = new StructureMap<SourceRecord>("record-SOUR")
        .Add("DATA", "DATA", GedcomVersions.Both, static (source, child, scope) =>
            source.Data = scope.Context.Element(child, scope, new SourceData(), SourceDataMap), single: true, pointer: PointerShape.Empty,
            write: static (source, scope) => scope.Element(source.Data, null, SourceDataMap))
        .AddText("AUTH", "AUTH", GedcomVersions.Both, static source => source.Author, static (source, value) => source.Author = value)
        .AddText("TITL", "TITL", GedcomVersions.Both, static source => source.Title, static (source, value) => source.Title = value)
        .AddText("ABBR", "ABBR", GedcomVersions.Both, static source => source.Abbreviation, static (source, value) => source.Abbreviation = value)
        .AddText("PUBL", "PUBL", GedcomVersions.Both, static source => source.Publication, static (source, value) => source.Publication = value)
        .Add("TEXT", "TEXT", GedcomVersions.Both, static (source, child, scope) =>
            source.Text = scope.Context.Element(child, scope, new SourceText { Text = child.Value }, NoteCitationMediaMaps.SourceTextMap), single: true,
            write: static (source, scope) => scope.Element(source.Text, source.Text?.Text, NoteCitationMediaMaps.SourceTextMap))
        .Add("REPO", "REPO", GedcomVersions.V70, MapRepositoryCitation, pointer: PointerShape.Required, target: RecordKind.Repository,
            write: WriteRepositoryCitationsIn70)
        .Add("REPO", "REPO", GedcomVersions.V551, MapRepositoryCitation, pointer: PointerShape.Optional, target: RecordKind.Repository,
            write: WriteRepositoryCitationsIn551)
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

    // 7.0: pointers only. A citation with no xref (the 5.5.1 inline form) has no 7.0 form, so it is reported (Ruling 5).
    private static void WriteRepositoryCitationsIn70(SourceRecord source, WriteScope scope)
    {
        if (source.RepositoryCitationsOrNull is not { } citations)
        {
            return;
        }

        for (var i = 0; i < citations.Count; i++)
        {
            var citation = citations[i];
            if (citation.RepositoryXref is { } xref)
            {
                scope.ListElement(citations, i, xref, RepositoryCitationMap, isPointer: true, oneRule: true);
            }
            else
            {
                scope.Report(GedcomDiagnosticCode.NotWrittenInVersion);
            }
        }
    }

    // 5.5.1: a pointer, or a bare REPO that carries its call numbers and notes.
    private static void WriteRepositoryCitationsIn551(SourceRecord source, WriteScope scope)
    {
        if (source.RepositoryCitationsOrNull is not { } citations)
        {
            return;
        }

        for (var i = 0; i < citations.Count; i++)
        {
            var citation = citations[i];
            scope.ListElement(citations, i, citation.RepositoryXref, RepositoryCitationMap, isPointer: citation.RepositoryXref is not null, oneRule: true);
        }
    }

    // MEDI is one scalar (the medium and its 7.0 PHRASE) read through MediumPartsMap, which owns the MEDI type id. A MEDI
    // with any other substructure (a 5.5.1 PHRASE, an extension) is kept whole on the call number with 3003.
    private static void MapCallNumberMedium(CallNumber callNumber, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Scalar(child, callNumber, scope, NoteCitationMediaMaps.MediumPartsMap, out var parts))
        {
            callNumber.Medium = scope.Context.Enum<Medium>(child);
            callNumber.MediumPhrase = parts?.MediumPhrase;
        }
    }
}
