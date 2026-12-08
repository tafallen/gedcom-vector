using Gedcom.Vector.Diagnostics;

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
    /// </summary>
    public List<GedcomDiagnostic> Diagnostics => _diagnostics ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<GedcomDiagnostic>? DiagnosticsOrNull => _diagnostics;
}
