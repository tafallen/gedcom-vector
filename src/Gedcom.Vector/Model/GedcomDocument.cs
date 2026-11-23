using Gedcom.Vector.Diagnostics;

namespace Gedcom.Vector.Model;

/// <summary>A parsed GEDCOM file: the root of the 2.0 model.</summary>
public sealed class GedcomDocument
{
    /// <summary>Gets or sets the GEDCOM specification version the file declared (<c>HEAD.GEDC.VERS</c>).</summary>
    public GedcomSpecVersion SourceVersion { get; set; }

    /// <summary>Gets or sets the file header (<c>HEAD</c>).</summary>
    public Header Header { get; set; } = new();

    /// <summary>Gets the individual records (<c>INDI</c>).</summary>
    public List<Individual> Individuals { get; } = [];

    /// <summary>Gets the family records (<c>FAM</c>).</summary>
    public List<Family> Families { get; } = [];

    /// <summary>Gets the source records (<c>SOUR</c>).</summary>
    public List<SourceRecord> Sources { get; } = [];

    /// <summary>Gets the repository records (<c>REPO</c>).</summary>
    public List<RepositoryRecord> Repositories { get; } = [];

    /// <summary>Gets the shared note records (7.0 <c>SNOTE</c>, 5.5.1 <c>NOTE</c> record).</summary>
    public List<SharedNoteRecord> SharedNotes { get; } = [];

    /// <summary>Gets the multimedia records (<c>OBJE</c>).</summary>
    public List<MultimediaRecord> Multimedia { get; } = [];

    /// <summary>Gets the submitter records (<c>SUBM</c>).</summary>
    public List<SubmitterRecord> Submitters { get; } = [];

    /// <summary>Gets or sets the submission record (5.5.1 <c>SUBN</c>).</summary>
    public SubmissionRecord? Submission { get; set; }

    /// <summary>Gets the unknown and extension (underscore-tagged) level-0 records, and the records not yet modelled, verbatim.</summary>
    public List<ExtensionRecord> ExtensionRecords { get; } = [];

    /// <summary>Gets the diagnostics raised while reading the file.</summary>
    public List<GedcomDiagnostic> Diagnostics { get; } = [];
}
