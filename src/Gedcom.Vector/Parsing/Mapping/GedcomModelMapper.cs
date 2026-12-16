using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// Maps each level-0 record of one read into a <see cref="GedcomDocument"/>, record by record as the reader returns
/// them, through <see cref="RecordMaps.DocumentMap"/>. A record without a rule (an extension or unknown record) is kept
/// as an <see cref="ExtensionRecord"/> with its index among all level-0 records as its source order.
/// </summary>
internal sealed class GedcomModelMapper
{
    private readonly GedcomDocument _document;
    private readonly MapContext _context;
    private readonly bool[] _used = new bool[RecordMaps.DocumentMap.Rules.Count];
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
        RecordMaps.DocumentMap.MapChild(_document, record, index, "", _context, _keepExtensionRecord, _used);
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
        _context.Keep(record);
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
        _context.Keep(extension.Structure);
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = extension.Structure, SourceOrder = extension.SourceOrder });
    }

    private void ThrowIfCompleted()
    {
        if (_completed)
        {
            throw new InvalidOperationException("The model mapper has already completed its document.");
        }
    }
}
