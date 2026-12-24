using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Model;

/// <summary>
/// A parsed GEDCOM file: the root of the 2.0 model. Model objects are not thread-safe, and their lists are created on
/// first access.
/// </summary>
public sealed class GedcomDocument
{
    private List<Individual>? _individuals;
    private List<Family>? _families;
    private List<SourceRecord>? _sources;
    private List<RepositoryRecord>? _repositories;
    private List<SharedNoteRecord>? _sharedNotes;
    private List<MultimediaRecord>? _multimedia;
    private List<SubmitterRecord>? _submitters;
    private List<ExtensionRecord>? _extensionRecords;
    private List<GedcomDiagnostic>? _diagnostics;

    // The value checks a read deferred (GedcomValueChecks.OnAccess), run on the first read of Diagnostics; null once
    // run, and for a document that was not read with deferred checks.
    private DeferredValueChecks? _deferred;

    /// <summary>Gets or sets the GEDCOM specification version the file declared (<c>HEAD.GEDC.VERS</c>).</summary>
    public GedcomSpecVersion SourceVersion { get; set; }

    /// <summary>Gets or sets the file header (<c>HEAD</c>).</summary>
    public Header Header { get; set; } = new();

    /// <summary>Gets the individual records (<c>INDI</c>). The list is created on first access.</summary>
    public List<Individual> Individuals => _individuals ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<Individual>? IndividualsOrNull => _individuals;

    /// <summary>Gets the family records (<c>FAM</c>). The list is created on first access.</summary>
    public List<Family> Families => _families ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<Family>? FamiliesOrNull => _families;

    /// <summary>Gets the source records (<c>SOUR</c>). The list is created on first access.</summary>
    public List<SourceRecord> Sources => _sources ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceRecord>? SourcesOrNull => _sources;

    /// <summary>Gets the repository records (<c>REPO</c>). The list is created on first access.</summary>
    public List<RepositoryRecord> Repositories => _repositories ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<RepositoryRecord>? RepositoriesOrNull => _repositories;

    /// <summary>Gets the shared note records (7.0 <c>SNOTE</c>, 5.5.1 <c>NOTE</c> record). The list is created on first access.</summary>
    public List<SharedNoteRecord> SharedNotes => _sharedNotes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SharedNoteRecord>? SharedNotesOrNull => _sharedNotes;

    /// <summary>Gets the multimedia records (<c>OBJE</c>). The list is created on first access.</summary>
    public List<MultimediaRecord> Multimedia => _multimedia ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaRecord>? MultimediaOrNull => _multimedia;

    /// <summary>Gets the submitter records (<c>SUBM</c>). The list is created on first access.</summary>
    public List<SubmitterRecord> Submitters => _submitters ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SubmitterRecord>? SubmittersOrNull => _submitters;

    /// <summary>Gets or sets the submission record (5.5.1 <c>SUBN</c>).</summary>
    public SubmissionRecord? Submission { get; set; }

    /// <summary>
    /// Gets the unknown and extension (underscore-tagged) level-0 records, and the records not yet modelled, verbatim.
    /// The list is created on first access.
    /// </summary>
    public List<ExtensionRecord> ExtensionRecords => _extensionRecords ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<ExtensionRecord>? ExtensionRecordsOrNull => _extensionRecords;

    /// <summary>
    /// Gets the diagnostics raised while reading the file, in the order raised (the reader, then the mapper record by
    /// record); they are not sorted by line. Error diagnostics and <see cref="GedcomDiagnosticCode.UndecodableText"/>
    /// are never suppressed. When other Info or Warning diagnostics were suppressed at the configured maximum, the
    /// last entry is <see cref="GedcomDiagnosticCode.DiagnosticsTruncated"/>
    /// with the suppressed count. The list is created on first access.
    /// <para>
    /// A document read with <see cref="GedcomValueChecks.OnAccess"/> runs its date, time and age checks on the first
    /// read of this property and adds their diagnostics where a read with <see cref="GedcomValueChecks.Full"/> would
    /// have raised them, so the list is the same. They describe the values as read, not any set since. That first read
    /// is safe from several threads at once: the checks run once and every caller gets the same list.
    /// </para>
    /// </summary>
    public List<GedcomDiagnostic> Diagnostics =>
        Volatile.Read(ref _deferred) is { } deferred ? ApplyDeferred(deferred) : _diagnostics ??= [];

    /// <summary>Gets the list, or null when it has not been created; runs the deferred value checks first, if any.</summary>
    internal List<GedcomDiagnostic>? DiagnosticsOrNull =>
        Volatile.Read(ref _deferred) is { } deferred ? ApplyDeferred(deferred) : _diagnostics;

    /// <summary>
    /// Defers the read's diagnostics, with the value checks it queued, to the first read of <see cref="Diagnostics"/>.
    /// The reader calls it once, before the document is returned.
    /// </summary>
    internal void DeferDiagnostics(DeferredValueChecks deferred)
    {
        ArgumentNullException.ThrowIfNull(deferred);
        _deferred = deferred;
    }

    /// <summary>
    /// Returns a document with other multimedia records, for a write. It shares everything else with this one but the
    /// diagnostics, which it does not have.
    /// </summary>
    internal GedcomDocument WithMultimedia(List<MultimediaRecord> multimedia)
    {
        var copy = (GedcomDocument)MemberwiseClone();
        copy._multimedia = multimedia;
        copy._diagnostics = null;
        copy._deferred = null;
        return copy;
    }

    // One caller runs the checks; any other waits for it on the lock and then finds them run.
    private List<GedcomDiagnostic> ApplyDeferred(DeferredValueChecks deferred)
    {
        lock (deferred)
        {
            if (_deferred is not null)
            {
                _diagnostics = deferred.Apply();
                Volatile.Write(ref _deferred, null);
            }
        }

        return _diagnostics!;
    }
}
