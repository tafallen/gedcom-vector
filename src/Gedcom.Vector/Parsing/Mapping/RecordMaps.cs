using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The level-0 dispatch (<see cref="DocumentMap"/>), the rules every record shares (<see cref="AddRecordRules{TRecord}"/>)
/// and the submitter and repository record maps.
/// </summary>
internal static class RecordMaps
{
    /// <summary>The children of <c>SUBM</c>.</summary>
    internal static readonly StructureMap<SubmitterRecord> SubmitterMap = new StructureMap<SubmitterRecord>("record-SUBM")
        .AddText("NAME", "NAME", GedcomVersions.Both, static submitter => submitter.Name, static (submitter, value) => submitter.Name = value)
        .AddAddressAndContact()
        .Add("LANG", "SUBM-LANG", GedcomVersions.Both, static (submitter, child, scope) =>
        {
            if (scope.Context.Leaf(child, submitter, scope))
            {
                submitter.Languages.Add(child.Value ?? "");
            }
        }, write: static (submitter, scope) => scope.Texts(submitter.LanguagesOrNull))
        .AddMediaLinks()
        .AddRecordRules("record-SUBM");

    /// <summary>The children of <c>REPO</c>.</summary>
    internal static readonly StructureMap<RepositoryRecord> RepositoryMap = new StructureMap<RepositoryRecord>("record-REPO")
        .AddText("NAME", "NAME", GedcomVersions.Both, static repository => repository.Name, static (repository, value) => repository.Name = value)
        .AddAddressAndContact()
        .AddRecordRules("record-REPO");

    /// <summary>
    /// The level-0 rules, in the 7.0 grammar's order (header, the records, trailer) with the 5.5.1-only records after.
    /// A record rule maps its record with <see cref="MapContext.MapRecord{TRecord}"/> and its <see cref="RecordKind"/>.
    /// A record with no rule (a 7.0 <c>NOTE</c>, a 5.5.1 <c>SNOTE</c>, an extension record) is kept as an
    /// <see cref="ExtensionRecord"/>; so is one its rule rejects: a payload where the spec gives none (every record but
    /// the shared notes, and <c>HEAD</c> and <c>TRLR</c>), or an xref on <c>HEAD</c> or <c>TRLR</c>.
    /// </summary>
    /// <remarks>
    /// On write, each record rule queues its list's records with their xrefs, and the shared-note records carry their
    /// text on the record line. <c>HEAD</c> and <c>TRLR</c> have empty writers: the document writer places them first
    /// and last (Ruling 6). The 7.0 <c>SNOTE</c> and 5.5.1 <c>NOTE</c> record rules name each other, since both write
    /// <see cref="GedcomDocument.SharedNotes"/>.
    /// </remarks>
    internal static readonly StructureMap<GedcomDocument> DocumentMap = new StructureMap<GedcomDocument>("")
        .Add("HEAD", "HEAD", GedcomVersions.Both, static (document, header, scope) =>
            document.Header = scope.Context.Element(header, scope, new Header(), HeaderMaps.HeaderMap), single: true, pointer: PointerShape.Empty,
            write: PlacedByDocumentWriter)
        .Add("FAM", "record-FAM", GedcomVersions.Both, static (document, record, scope) =>
            document.Families.Add(scope.Context.MapRecord(record, scope, new Family(), FamilyMaps.FamilyMap, RecordKind.Family)),
            pointer: PointerShape.Empty, takesXref: true,
            write: static (document, scope) => scope.Records(document.FamiliesOrNull, document, nameof(document.Families), FamilyMaps.FamilyMap))
        .Add("INDI", "record-INDI", GedcomVersions.Both, static (document, record, scope) =>
            document.Individuals.Add(scope.Context.MapRecord(record, scope, new Individual(), IndividualMaps.IndividualMap, RecordKind.Individual)),
            pointer: PointerShape.Empty, takesXref: true,
            write: static (document, scope) => scope.Records(document.IndividualsOrNull, document, nameof(document.Individuals), IndividualMaps.IndividualMap))
        .Add("OBJE", "record-OBJE", GedcomVersions.Both, static (document, record, scope) =>
            document.Multimedia.Add(scope.Context.MapRecord(record, scope, new MultimediaRecord(), MultimediaMaps.MultimediaMap, RecordKind.Multimedia)),
            pointer: PointerShape.Empty, takesXref: true,
            write: static (document, scope) => scope.Records(document.MultimediaOrNull, document, nameof(document.Multimedia), MultimediaMaps.MultimediaMap))
        .Add("REPO", "record-REPO", GedcomVersions.Both, static (document, record, scope) =>
            document.Repositories.Add(scope.Context.MapRecord(record, scope, new RepositoryRecord(), RepositoryMap, RecordKind.Repository)),
            pointer: PointerShape.Empty, takesXref: true,
            write: static (document, scope) => scope.Records(document.RepositoriesOrNull, document, nameof(document.Repositories), RepositoryMap))
        .Add("SNOTE", "record-SNOTE", GedcomVersions.V70, static (document, record, scope) =>
            document.SharedNotes.Add(scope.Context.MapRecord(record, scope, new SharedNoteRecord { Text = record.Value }, SharedNoteMaps.SharedNoteMap, RecordKind.SharedNote)),
            takesXref: true,
            write: WriteSharedNotes, writtenInOtherVersionAs: "NOTE")
        .Add("SOUR", "record-SOUR", GedcomVersions.Both, static (document, record, scope) =>
            document.Sources.Add(scope.Context.MapRecord(record, scope, new SourceRecord(), SourceMaps.SourceRecordMap, RecordKind.Source)),
            pointer: PointerShape.Empty, takesXref: true,
            write: static (document, scope) => scope.Records(document.SourcesOrNull, document, nameof(document.Sources), SourceMaps.SourceRecordMap))
        .Add("SUBM", "record-SUBM", GedcomVersions.Both, static (document, record, scope) =>
            document.Submitters.Add(scope.Context.MapRecord(record, scope, new SubmitterRecord(), SubmitterMap, RecordKind.Submitter)),
            pointer: PointerShape.Empty, takesXref: true,
            write: static (document, scope) => scope.Records(document.SubmittersOrNull, document, nameof(document.Submitters), SubmitterMap))
        .Add("TRLR", "TRLR", GedcomVersions.Both, MapTrailer, single: true, pointer: PointerShape.Empty, write: PlacedByDocumentWriter)
        .Add("NOTE", "g551-record-NOTE", GedcomVersions.V551, static (document, record, scope) =>
            document.SharedNotes.Add(scope.Context.MapRecord(record, scope, new SharedNoteRecord { Text = record.Value }, SharedNoteMaps.SharedNoteMap, RecordKind.SharedNote)),
            takesXref: true,
            write: WriteSharedNotes, writtenInOtherVersionAs: "SNOTE")
        .Add("SUBN", "g551-record-SUBN", GedcomVersions.V551, static (document, record, scope) =>
            document.Submission = scope.Context.MapRecord(record, scope, new SubmissionRecord(), HeaderMaps.SubmissionMap, RecordKind.Submission),
            single: true, pointer: PointerShape.Empty, takesXref: true,
            write: static (document, scope) => scope.Record(document.Submission, HeaderMaps.SubmissionMap));

    // The 5.5.1 identifier tags a record allows; 7.0 allows REFN, UID and EXID in every record.
    [Flags]
    private enum Identifiers551
    {
        None = 0,
        Refn = 1,
        Rin = 2,
        Afn = 4,
        Rfn = 8,
    }

    /// <summary>
    /// Adds the rules every record shares to <paramref name="map"/>, under <paramref name="recordTypeId"/>: the notes
    /// (<c>NOTE</c>, 7.0 <c>SNOTE</c>) into <see cref="GedcomRecord.Notes"/>, the
    /// identifiers (<c>REFN</c>, <c>UID</c>, <c>EXID</c>, <c>RIN</c>, <c>AFN</c>, <c>RFN</c>) into
    /// <see cref="GedcomRecord.Identifiers"/>, <c>CHAN</c> and the 7.0 <c>CREA</c>. Each record gets exactly the tags its
    /// spec tables define in each version (Ruling 2), from one table here, so a record map never lists them itself.
    /// </summary>
    /// <param name="map">The record's map.</param>
    /// <param name="recordTypeId">The record's structure type id, one <paramref name="map"/> serves.</param>
    /// <returns><paramref name="map"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="recordTypeId"/> is not a record type id.</exception>
    internal static StructureMap<TRecord> AddRecordRules<TRecord>(this StructureMap<TRecord> map, string recordTypeId)
        where TRecord : GedcomRecord
    {
        var (versions, identifiers551, notes) = RecordTags(recordTypeId);
        var in70 = versions & GedcomVersions.V70;

        var under = new[] { recordTypeId };
        if (notes != 0)
        {
            map.AddNotes(notes, under);
        }

        AddIf(map, "REFN", "REFN", in70 | In551(versions, identifiers551, Identifiers551.Refn), MapRefn, WriteRefn, single: false, under);
        AddIf(map, "UID", "UID", in70, MapUid, WriteUid, single: false, under);
        AddIf(map, "EXID", "EXID", in70, MapExid, WriteExid, single: false, under);
        AddIf(map, "RIN", "g551-RIN", In551(versions, identifiers551, Identifiers551.Rin), MapRin, WriteRin, single: true, under);
        AddIf(map, "AFN", "g551-AFN", In551(versions, identifiers551, Identifiers551.Afn), MapAfn, WriteAfn, single: true, under);
        AddIf(map, "RFN", "g551-RFN", In551(versions, identifiers551, Identifiers551.Rfn), MapRfn, WriteRfn, single: true, under);
        AddIf(map, "CHAN", "CHAN", versions, MapChange, WriteChange, single: true, under, PointerShape.Empty);
        AddIf(map, "CREA", "CREA", in70, MapCreation, WriteCreation, single: true, under, PointerShape.Empty);
        return map;
    }

    // Per the 7.0 and 5.5.1 substructure tables: the record's versions, its 5.5.1 identifiers, and the versions in which
    // it has record-level notes (7.0 NOTE and SNOTE, 5.5.1 NOTE). Neither shared-note record has notes of its own.
    private static (GedcomVersions Versions, Identifiers551 Identifiers, GedcomVersions Notes) RecordTags(string recordTypeId) => recordTypeId switch
    {
        "record-INDI" => (GedcomVersions.Both, Identifiers551.Refn | Identifiers551.Rin | Identifiers551.Afn | Identifiers551.Rfn, GedcomVersions.Both),
        "record-FAM" or "record-OBJE" or "record-REPO" or "record-SOUR" => (GedcomVersions.Both, Identifiers551.Refn | Identifiers551.Rin, GedcomVersions.Both),
        "record-SUBM" => (GedcomVersions.Both, Identifiers551.Rin | Identifiers551.Rfn, GedcomVersions.Both),
        "record-SNOTE" => (GedcomVersions.V70, Identifiers551.None, 0),
        "g551-record-NOTE" => (GedcomVersions.V551, Identifiers551.Refn | Identifiers551.Rin, 0),
        "g551-record-SUBN" => (GedcomVersions.V551, Identifiers551.Rin, GedcomVersions.V551),
        _ => throw new ArgumentOutOfRangeException(nameof(recordTypeId), recordTypeId, "Not a record structure type id."),
    };

    private static GedcomVersions In551(GedcomVersions versions, Identifiers551 allowed, Identifiers551 tag) =>
        (allowed & tag) != 0 ? versions & GedcomVersions.V551 : 0;

    private static void AddIf<TRecord>(
        StructureMap<TRecord> map,
        string tag,
        string typeId,
        GedcomVersions versions,
        ChildMapper<TRecord> rule,
        ChildWriter<TRecord> write,
        bool single,
        string[] under,
        PointerShape pointer = PointerShape.None)
        where TRecord : GedcomRecord
    {
        if (versions != 0)
        {
            map.Add(tag, typeId, versions, rule, single: single, pointer: pointer, under: under, write: write);
        }
    }

    private static void MapRefn(GedcomRecord record, GedcomStructure child, MapScope scope) => AddIdentifier(record, child, scope, IdentifierKind.Refn);

    private static void MapUid(GedcomRecord record, GedcomStructure child, MapScope scope) => AddIdentifier(record, child, scope, IdentifierKind.Uid);

    private static void MapExid(GedcomRecord record, GedcomStructure child, MapScope scope) => AddIdentifier(record, child, scope, IdentifierKind.Exid);

    private static void MapRin(GedcomRecord record, GedcomStructure child, MapScope scope) => AddIdentifier(record, child, scope, IdentifierKind.Rin);

    private static void MapAfn(GedcomRecord record, GedcomStructure child, MapScope scope) => AddIdentifier(record, child, scope, IdentifierKind.Afn);

    private static void MapRfn(GedcomRecord record, GedcomStructure child, MapScope scope) => AddIdentifier(record, child, scope, IdentifierKind.Rfn);

    private static void AddIdentifier(GedcomRecord record, GedcomStructure child, MapScope scope, IdentifierKind kind) =>
        record.Identifiers.Add(scope.Context.Element(child, scope, new Identifier { Kind = kind, Value = child.Value }, CommonMaps.IdentifierMap));

    private static void MapChange(GedcomRecord record, GedcomStructure child, MapScope scope) =>
        record.Change = scope.Context.Element(child, scope, new ChangeDate(), CommonMaps.ChangeDateMap);

    private static void MapCreation(GedcomRecord record, GedcomStructure child, MapScope scope) =>
        record.Creation = scope.Context.Element(child, scope, new CreationDate(), CommonMaps.CreationDateMap);

    private static void WriteRefn(GedcomRecord record, WriteScope scope) => WriteIdentifiers(record, scope, IdentifierKind.Refn);

    private static void WriteUid(GedcomRecord record, WriteScope scope) => WriteIdentifiers(record, scope, IdentifierKind.Uid);

    private static void WriteExid(GedcomRecord record, WriteScope scope) => WriteIdentifiers(record, scope, IdentifierKind.Exid);

    private static void WriteRin(GedcomRecord record, WriteScope scope) => WriteIdentifiers(record, scope, IdentifierKind.Rin);

    private static void WriteAfn(GedcomRecord record, WriteScope scope) => WriteIdentifiers(record, scope, IdentifierKind.Afn);

    private static void WriteRfn(GedcomRecord record, WriteScope scope) => WriteIdentifiers(record, scope, IdentifierKind.Rfn);

    // The record's identifiers share one list; each tag's rule writes those of its kind, in list order.
    private static void WriteIdentifiers(GedcomRecord record, WriteScope scope, IdentifierKind kind)
    {
        if (record.IdentifiersOrNull is not { } identifiers)
        {
            return;
        }

        for (var i = 0; i < identifiers.Count; i++)
        {
            var identifier = scope.Context.Entry(identifiers, i, record, nameof(record.Identifiers));
            if (identifier.Kind == kind)
            {
                scope.ListElement(identifiers, i, identifier.Value, CommonMaps.IdentifierMap);
            }
        }
    }

    private static void WriteChange(GedcomRecord record, WriteScope scope) => scope.Element(record.Change, null, CommonMaps.ChangeDateMap);

    private static void WriteCreation(GedcomRecord record, WriteScope scope) => scope.Element(record.Creation, null, CommonMaps.CreationDateMap);

    // HEAD and TRLR are written by GedcomDocumentWriter, first and last (Ruling 6), so their rules write nothing here.
    private static void PlacedByDocumentWriter(GedcomDocument document, WriteScope scope)
    {
    }

    // The shared notes carry their text on the record line; the version's rule (7.0 SNOTE, 5.5.1 NOTE) writes them.
    private static void WriteSharedNotes(GedcomDocument document, WriteScope scope) =>
        scope.Records(document.SharedNotesOrNull, document, nameof(document.SharedNotes), SharedNoteMaps.SharedNoteMap, static note => note.Text);

    // TRLR holds nothing. A payload or an xref is rejected by its rule; one with substructures is kept whole here, so
    // nothing is lost.
    private static void MapTrailer(GedcomDocument document, GedcomStructure trailer, MapScope scope)
    {
        if (trailer.ChildCount > 0)
        {
            scope.Context.Accounting?.Record(trailer, MappingDisposition.Extension);
            scope.Context.IndexRecord(trailer, RecordKind.Extension);
            scope.Context.Keep(trailer);
            document.ExtensionRecords.Add(new ExtensionRecord { Structure = trailer, SourceOrder = scope.Index });
            scope.Context.Report(GedcomDiagnosticCode.UnexpectedSubstructure, trailer);
        }
        else
        {
            scope.Context.Accounting?.Record(trailer, MappingDisposition.Modelled);
        }
    }
}
