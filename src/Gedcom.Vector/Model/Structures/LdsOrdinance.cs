namespace Gedcom.Vector.Model;

/// <summary>
/// An LDS ordinance: <c>BAPL</c>, <c>CONL</c>, <c>ENDL</c>, the 7.0 <c>INIL</c> and <c>SLGC</c> of an individual, or the
/// <c>SLGS</c> sealing of a family (7.0 <c>BAPL</c>, <c>CONL</c>, <c>ENDL</c>, <c>INIL</c>, <c>SLGC</c>, <c>SLGS</c>; 5.5.1
/// <c>LDS_INDIVIDUAL_ORDINANCE</c> and <c>LDS_SPOUSE_SEALING</c>).
/// </summary>
public sealed class LdsOrdinance : GedcomElement, INoteOwner, ICitationOwner
{
    private List<NoteStructure>? _notes;
    private List<SourceCitation>? _citations;
    private List<GedcomExtension>? _statusExtensions;

    /// <summary>Gets or sets which ordinance it is, from the tag.</summary>
    public LdsOrdinanceKind Kind { get; set; }

    /// <summary>Gets or sets the date the ordinance was performed (<c>DATE</c>).</summary>
    public GedcomDate? Date { get; set; }

    /// <summary>Gets or sets the temple code (<c>TEMP</c>, 7.0 <c>TEMP</c>, 5.5.1 <c>TEMPLE_CODE</c>).</summary>
    public string? Temple { get; set; }

    /// <summary>Gets or sets the place the ordinance was performed (<c>PLAC</c>).</summary>
    public Place? Place { get; set; }

    /// <summary>
    /// Gets or sets the status of the ordinance (<c>STAT</c>, 7.0 <c>ord-STAT</c>, 5.5.1 <c>LDS_*_DATE_STATUS</c>). An
    /// unknown status keeps its text with a warning.
    /// </summary>
    public GedcomEnumValue<OrdinanceStatus>? Status { get; set; }

    /// <summary>Gets or sets the date the status was set (<c>DATE</c> under <c>STAT</c>, 7.0 <c>DATE-exact</c>).</summary>
    public GedcomDate? StatusDate { get; set; }

    /// <summary>
    /// Gets the unmodelled substructures of the status (under <c>STAT</c>), verbatim: extension tags, and a <c>DATE</c> that
    /// <see cref="StatusDate"/> cannot hold, such as the <c>_DATE</c> a conversion makes of a date the target version does
    /// not allow. They are written after the status date, by their <see cref="GedcomExtension.SourceOrder"/>, and only
    /// with a <see cref="Status"/>. The list is created on first access.
    /// </summary>
    public List<GedcomExtension> StatusExtensions => _statusExtensions ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<GedcomExtension>? StatusExtensionsOrNull => _statusExtensions;

    /// <summary>
    /// Gets or sets the family a child was sealed to (<c>FAMC</c> under <c>SLGC</c>), verbatim including the <c>@</c>
    /// delimiters (<c>@VOID@</c> allowed); null for the other ordinances.
    /// </summary>
    public string? FamilyXref { get; set; }

    /// <summary>Gets the notes on the ordinance (<c>NOTE</c> and the 7.0 <c>SNOTE</c>). The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    /// <summary>Gets the citations of the ordinance (<c>SOUR</c>). The list is created on first access.</summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;

    List<SourceCitation>? ICitationOwner.CitationsOrNull => CitationsOrNull;
}
