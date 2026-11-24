using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// Maps each level-0 record of one read into a <see cref="GedcomDocument"/>, record by record as the reader returns
/// them, through <see cref="DocumentMap"/>. A record without a rule (an extension or unknown record) is kept as an
/// <see cref="ExtensionRecord"/> with its index among all level-0 records as its source order.
/// </summary>
internal sealed class GedcomModelMapper
{
    /// <summary>
    /// The level-0 rules, in the 7.0 grammar's order (header, the records, trailer) with the 5.5.1-only records after.
    /// The record rules are placeholders that keep the record as an <see cref="ExtensionRecord"/> until their area task
    /// maps them; they already give each record its version and the header and submission their cardinality.
    /// </summary>
    internal static readonly StructureMap<GedcomDocument> DocumentMap = new StructureMap<GedcomDocument>("")
        .AddPlaceholder("HEAD", "HEAD", GedcomVersions.Both, KeepAsExtensionRecord, single: true)
        .AddPlaceholder("FAM", "record-FAM", GedcomVersions.Both, KeepAsExtensionRecord)
        .AddPlaceholder("INDI", "record-INDI", GedcomVersions.Both, KeepAsExtensionRecord)
        .AddPlaceholder("OBJE", "record-OBJE", GedcomVersions.Both, KeepAsExtensionRecord)
        .AddPlaceholder("REPO", "record-REPO", GedcomVersions.Both, KeepAsExtensionRecord)
        .AddPlaceholder("SNOTE", "record-SNOTE", GedcomVersions.V70, KeepAsExtensionRecord)
        .AddPlaceholder("SOUR", "record-SOUR", GedcomVersions.Both, KeepAsExtensionRecord)
        .AddPlaceholder("SUBM", "record-SUBM", GedcomVersions.Both, KeepAsExtensionRecord)
        .Add("TRLR", "TRLR", GedcomVersions.Both, MapTrailer, single: true)
        .AddPlaceholder("NOTE", "g551-record-NOTE", GedcomVersions.V551, KeepAsExtensionRecord)
        .AddPlaceholder("SUBN", "g551-record-SUBN", GedcomVersions.V551, KeepAsExtensionRecord, single: true);

    private readonly GedcomDocument _document;
    private readonly MapContext _context;
    private readonly bool[] _used = new bool[DocumentMap.Rules.Count];
    private readonly Action<GedcomDocument, GedcomExtension> _keepExtensionRecord;
    private bool _completed;

    /// <summary>Creates the mapper for one read into <paramref name="document"/>.</summary>
    public GedcomModelMapper(GedcomDocument document, MapContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        _document = document;
        _context = context;
        _keepExtensionRecord = KeepUnruledRecord;
    }

    /// <summary>Maps one level-0 record, the <paramref name="index"/>th of the file.</summary>
    /// <exception cref="InvalidOperationException"><see cref="Complete"/> has been called.</exception>
    public void MapRecord(GedcomStructure record, int index)
    {
        ArgumentNullException.ThrowIfNull(record);
        ThrowIfCompleted();
        _context.Accounting?.AddRecord(record);
        _context.BeginRecord(record);
        DocumentMap.MapChild(_document, record, index, "", _context, _keepExtensionRecord, _used);
    }

    /// <summary>
    /// Keeps one level-0 record as an <see cref="ExtensionRecord"/> without dispatching it: the placeholder records for
    /// stray text read before the header, while the version is not yet known.
    /// </summary>
    /// <exception cref="InvalidOperationException"><see cref="Complete"/> has been called.</exception>
    public void KeepRecord(GedcomStructure record, int index)
    {
        ArgumentNullException.ThrowIfNull(record);
        ThrowIfCompleted();
        _context.Accounting?.AddRecord(record);
        _context.Accounting?.Record(record, MappingDisposition.Extension);
        _context.IndexRecord(record, RecordKind.Extension);
        _document.ExtensionRecords.Add(new ExtensionRecord { Structure = record, SourceOrder = index });
    }

    /// <summary>
    /// Ends the read: checks every queued pointer against the record index, raising the dangling and mismatched pointer
    /// diagnostics.
    /// </summary>
    /// <exception cref="InvalidOperationException"><see cref="Complete"/> has been called.</exception>
    public void Complete()
    {
        ThrowIfCompleted();
        _completed = true;
        _context.ResolvePointers();
    }

    // A record the document map has no rule for, or rejects: kept as an extension record, and indexed as one.
    private void KeepUnruledRecord(GedcomDocument document, GedcomExtension extension)
    {
        _context.IndexRecord(extension.Structure, RecordKind.Extension);
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = extension.Structure, SourceOrder = extension.SourceOrder });
    }

    private void ThrowIfCompleted()
    {
        if (_completed)
        {
            throw new InvalidOperationException("The model mapper has already completed its document.");
        }
    }

    private static void KeepAsExtensionRecord(GedcomDocument document, GedcomStructure record, MapScope scope)
    {
        scope.Context.Accounting?.Record(record, MappingDisposition.Extension);
        scope.Context.IndexRecord(record, RecordKind.Extension);
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = record, SourceOrder = scope.Index });
    }

    // TRLR holds nothing. One with a payload, an xref or substructures is kept whole, so nothing is lost.
    private static void MapTrailer(GedcomDocument document, GedcomStructure trailer, MapScope scope)
    {
        if (trailer.Value is not null || trailer.Xref is not null)
        {
            KeepAsExtensionRecord(document, trailer, scope);
            scope.Context.Report(GedcomDiagnosticCode.InvalidPayload, trailer);
        }
        else if (trailer.Children.Count > 0)
        {
            KeepAsExtensionRecord(document, trailer, scope);
            scope.Context.Report(GedcomDiagnosticCode.UnexpectedSubstructure, trailer);
        }
        else
        {
            scope.Context.Accounting?.Record(trailer, MappingDisposition.Modelled);
        }
    }
}
