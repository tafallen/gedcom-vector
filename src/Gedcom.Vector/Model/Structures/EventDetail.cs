namespace Gedcom.Vector.Model;

/// <summary>
/// The details every event and attribute shares: when, where, who and why (7.0 event and attribute substructures,
/// 5.5.1 <c>EVENT_DETAIL</c>). A plain grouping, not an element: it has no
/// <see cref="GedcomElement.SourceOrder"/> or extensions of its own, and an extension found among an event's
/// substructures belongs to the owning event or attribute. It is never null on its owner. The lists are created on first
/// access, so an event read with no notes, citations or media allocates none of them.
/// </summary>
public sealed class EventDetail
{
    private List<Association>? _associations;
    private List<NoteStructure>? _notes;
    private List<SourceCitation>? _citations;
    private List<MultimediaLink>? _media;
    private List<string>? _uids;

    /// <summary>Gets or sets the kind of event or attribute (<c>TYPE</c>, 7.0 <c>TYPE</c>, 5.5.1 <c>EVENT_OR_FACT_CLASSIFICATION</c>); required on a 7.0 <c>EVEN</c> or <c>FACT</c>.</summary>
    public string? Type { get; set; }

    /// <summary>Gets or sets when it happened (<c>DATE</c>, 7.0 <c>DATE</c>, 5.5.1 <c>DATE_VALUE</c>), with the 7.0 <c>TIME</c> and <c>PHRASE</c>.</summary>
    public GedcomDate? Date { get; set; }

    /// <summary>Gets or sets where it happened (<c>PLAC</c>, 7.0 <c>PLAC</c>, 5.5.1 <c>PLACE_STRUCTURE</c>).</summary>
    public Place? Place { get; set; }

    /// <summary>Gets or sets the address (<c>ADDR</c>, 7.0 <c>ADDR</c>, 5.5.1 <c>ADDRESS_STRUCTURE</c>).</summary>
    public Address? Address { get; set; }

    /// <summary>Gets or sets the phones, emails, faxes and web pages (<c>PHON</c>, <c>EMAIL</c>, <c>FAX</c>, <c>WWW</c>); created on the first one.</summary>
    public Contact? Contact { get; set; }

    /// <summary>Gets or sets the responsible agency (<c>AGNC</c>, 7.0 <c>AGNC</c>, 5.5.1 <c>RESPONSIBLE_AGENCY</c>).</summary>
    public string? Agency { get; set; }

    /// <summary>Gets or sets the religious affiliation (<c>RELI</c>, 7.0 <c>RELI</c>, 5.5.1 <c>RELIGIOUS_AFFILIATION</c>).</summary>
    public string? ReligiousAffiliation { get; set; }

    /// <summary>Gets or sets the cause (<c>CAUS</c>, 7.0 <c>CAUS</c>, 5.5.1 <c>CAUSE_OF_EVENT</c>).</summary>
    public string? Cause { get; set; }

    /// <summary>Gets or sets the access restriction (<c>RESN</c>, 7.0 <c>RESN</c>, 5.5.1 <c>RESTRICTION_NOTICE</c>).</summary>
    public GedcomEnumValue<Restriction>? Restriction { get; set; }

    /// <summary>Gets or sets the date used to sort the event (7.0 <c>SDATE</c>); null in 5.5.1, which has none.</summary>
    public GedcomDate? SortDate { get; set; }

    /// <summary>Gets the associations with other individuals (7.0 <c>ASSO</c>), in file order; empty in 5.5.1, whose events have none.</summary>
    public List<Association> Associations => _associations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<Association>? AssociationsOrNull => _associations;

    /// <summary>Gets the notes (<c>NOTE</c> and the 7.0 <c>SNOTE</c>), in file order.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    /// <summary>Gets the source citations (<c>SOUR</c>), in file order.</summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    /// <summary>Gets the multimedia links (<c>OBJE</c>), in file order.</summary>
    public List<MultimediaLink> Media => _media ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaLink>? MediaOrNull => _media;

    /// <summary>Gets the globally unique identifiers (7.0 <c>UID</c>), in file order; empty in 5.5.1, whose events have none.</summary>
    public List<string> Uids => _uids ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? UidsOrNull => _uids;
}
