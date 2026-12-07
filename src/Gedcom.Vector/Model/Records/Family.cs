namespace Gedcom.Vector.Model;

/// <summary>
/// A family, the <c>FAM</c> record (7.0 <c>record-FAM</c>, 5.5.1 <c>FAM_RECORD</c>): the spouses, the children, the
/// family's events and attributes, and the LDS spouse sealings. Each list is created on first access, so a family read
/// without one of them allocates none.
/// </summary>
public sealed class Family : GedcomRecord, ICitationOwner, IMediaOwner
{
    private List<FamilyEvent>? _events;
    private List<FamilyAttributeStructure>? _attributes;
    private List<NonEvent>? _nonEvents;
    private List<IndividualReference>? _children;
    private List<Association>? _associations;
    private List<string>? _submitterXrefs;
    private List<LdsOrdinance>? _ldsSpouseSealings;
    private List<SourceCitation>? _citations;
    private List<MultimediaLink>? _media;

    /// <summary>Gets or sets the access restriction (<c>RESN</c>, 7.0 <c>RESN</c>, 5.5.1 <c>RESTRICTION_NOTICE</c>).</summary>
    public GedcomEnumValue<Restriction>? Restriction { get; set; }

    /// <summary>
    /// Gets the family's events (7.0 <c>FAMILY_EVENT_STRUCTURE</c>: <c>ANUL</c>, <c>FAM-CENS</c>, <c>DIV</c>, <c>DIVF</c>,
    /// <c>ENGA</c>, <c>MARB</c>, <c>MARC</c>, <c>MARL</c>, <c>MARR</c>, <c>MARS</c>, <c>FAM-EVEN</c>), in file order. The
    /// list is created on first access.
    /// </summary>
    public List<FamilyEvent> Events => _events ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<FamilyEvent>? EventsOrNull => _events;

    /// <summary>
    /// Gets the family's attributes (7.0 <c>FAMILY_ATTRIBUTE_STRUCTURE</c>: <c>FAM-NCHI</c>, <c>FAM-RESI</c>,
    /// <c>FAM-FACT</c>; 5.5.1 <c>NCHI</c> and <c>RESI</c>), in file order. The list is created on first access.
    /// </summary>
    public List<FamilyAttributeStructure> Attributes => _attributes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<FamilyAttributeStructure>? AttributesOrNull => _attributes;

    /// <summary>
    /// Gets the events the family is stated not to have had (7.0 <c>NO</c>), in file order; empty in 5.5.1. The list is
    /// created on first access.
    /// </summary>
    public List<NonEvent> NonEvents => _nonEvents ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NonEvent>? NonEventsOrNull => _nonEvents;

    /// <summary>Gets or sets the husband or first partner (<c>HUSB</c>, 7.0 <c>FAM-HUSB</c>, 5.5.1 <c>HUSB</c>), with its 7.0 <c>PHRASE</c>.</summary>
    public IndividualReference? Husband { get; set; }

    /// <summary>Gets or sets the wife or second partner (<c>WIFE</c>, 7.0 <c>FAM-WIFE</c>, 5.5.1 <c>WIFE</c>), with its 7.0 <c>PHRASE</c>.</summary>
    public IndividualReference? Wife { get; set; }

    /// <summary>Gets the children (<c>CHIL</c>, 7.0 <c>CHIL</c>), in file order, each with its 7.0 <c>PHRASE</c>. The list is created on first access.</summary>
    /// <remarks>After a reorder or an insert, number the elements (see <see cref="GedcomElement.SourceOrder"/>), or a write undoes it.</remarks>
    public List<IndividualReference> Children => _children ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<IndividualReference>? ChildrenOrNull => _children;

    /// <summary>Gets the associations with individuals (7.0 <c>ASSO</c>); empty in 5.5.1. The list is created on first access.</summary>
    public List<Association> Associations => _associations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<Association>? AssociationsOrNull => _associations;

    /// <summary>
    /// Gets the submitters interested in the family (<c>SUBM</c>, 7.0 <c>SUBM</c>), as <c>SUBM</c> record pointers
    /// verbatim including the <c>@</c> delimiters. The list is created on first access.
    /// </summary>
    public List<string> SubmitterXrefs => _submitterXrefs ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? SubmitterXrefsOrNull => _submitterXrefs;

    /// <summary>
    /// Gets the LDS spouse sealings (<c>SLGS</c>, 7.0 <c>SLGS</c>, 5.5.1 <c>LDS_SPOUSE_SEALING</c>). Every entry is written
    /// as <c>SLGS</c>, whatever its <see cref="LdsOrdinance.Kind"/>. The list is created on first access.
    /// </summary>
    public List<LdsOrdinance> LdsSpouseSealings => _ldsSpouseSealings ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<LdsOrdinance>? LdsSpouseSealingsOrNull => _ldsSpouseSealings;

    /// <summary>
    /// Gets the citations of the family (<c>SOUR</c>, 7.0 <c>SOUR</c>, 5.5.1 <c>SOURCE_CITATION</c>). The list is created
    /// on first access.
    /// </summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    /// <summary>
    /// Gets the multimedia linked to the family (<c>OBJE</c>, 7.0 <c>OBJE</c>, 5.5.1 <c>MULTIMEDIA_LINK</c>). The list is
    /// created on first access.
    /// </summary>
    public List<MultimediaLink> Media => _media ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaLink>? MediaOrNull => _media;

    List<SourceCitation>? ICitationOwner.CitationsOrNull => CitationsOrNull;

    List<MultimediaLink>? IMediaOwner.MediaOrNull => MediaOrNull;
}
