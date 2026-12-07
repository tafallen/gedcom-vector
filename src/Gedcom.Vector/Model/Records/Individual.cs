namespace Gedcom.Vector.Model;

/// <summary>
/// An individual, the <c>INDI</c> record (7.0 <c>record-INDI</c>, 5.5.1 <c>INDIVIDUAL_RECORD</c>). Each list is created on
/// first access, so an individual read without one of them allocates none.
/// </summary>
public sealed class Individual : GedcomRecord, ICitationOwner, IMediaOwner
{
    private List<PersonalName>? _names;
    private List<ChildFamilyLink>? _childOfFamilies;
    private List<SpouseFamilyLink>? _spouseOfFamilies;
    private List<string>? _submitterXrefs;
    private List<Association>? _associations;
    private List<IndividualReference>? _aliases;
    private List<string>? _ancestorInterestXrefs;
    private List<string>? _descendantInterestXrefs;
    private List<IndividualEvent>? _events;
    private List<IndividualAttributeStructure>? _attributes;
    private List<NonEvent>? _nonEvents;
    private List<LdsOrdinance>? _ldsOrdinances;
    private List<SourceCitation>? _citations;
    private List<MultimediaLink>? _media;

    /// <summary>Gets or sets the access restriction (<c>RESN</c>, 7.0 <c>RESN</c>, 5.5.1 <c>RESTRICTION_NOTICE</c>).</summary>
    public GedcomEnumValue<Restriction>? Restriction { get; set; }

    /// <summary>Gets the individual's names (<c>NAME</c>, 7.0 <c>INDI-NAME</c>), in file order. The list is created on first access.</summary>
    /// <remarks>After a reorder or an insert, number the elements (see <see cref="GedcomElement.SourceOrder"/>), or a write undoes it.</remarks>
    public List<PersonalName> Names => _names ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<PersonalName>? NamesOrNull => _names;

    /// <summary>Gets or sets the individual's sex (<c>SEX</c>, 7.0 <c>SEX</c>, 5.5.1 <c>SEX_VALUE</c>).</summary>
    public GedcomEnumValue<Sex>? Sex { get; set; }

    /// <summary>Gets the families the individual is a child of (<c>FAMC</c>, 7.0 <c>INDI-FAMC</c>). The list is created on first access.</summary>
    public List<ChildFamilyLink> ChildOfFamilies => _childOfFamilies ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<ChildFamilyLink>? ChildOfFamiliesOrNull => _childOfFamilies;

    /// <summary>Gets the families the individual is a spouse in (<c>FAMS</c>, 7.0 <c>FAMS</c>). The list is created on first access.</summary>
    public List<SpouseFamilyLink> SpouseOfFamilies => _spouseOfFamilies ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SpouseFamilyLink>? SpouseOfFamiliesOrNull => _spouseOfFamilies;

    /// <summary>
    /// Gets the submitters interested in the individual (<c>SUBM</c>, 7.0 <c>SUBM</c>), as <c>SUBM</c> record pointers
    /// verbatim including the <c>@</c> delimiters. The list is created on first access.
    /// </summary>
    public List<string> SubmitterXrefs => _submitterXrefs ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? SubmitterXrefsOrNull => _submitterXrefs;

    /// <summary>Gets the associations with other individuals (<c>ASSO</c>, 7.0 <c>ASSO</c>). The list is created on first access.</summary>
    public List<Association> Associations => _associations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<Association>? AssociationsOrNull => _associations;

    /// <summary>Gets the other records for the same person (<c>ALIA</c>, 7.0 <c>ALIA</c>). The list is created on first access.</summary>
    public List<IndividualReference> Aliases => _aliases ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<IndividualReference>? AliasesOrNull => _aliases;

    /// <summary>
    /// Gets the submitters interested in the individual's ancestors (<c>ANCI</c>, 7.0 <c>ANCI</c>), as <c>SUBM</c> record
    /// pointers. The list is created on first access.
    /// </summary>
    public List<string> AncestorInterestXrefs => _ancestorInterestXrefs ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? AncestorInterestXrefsOrNull => _ancestorInterestXrefs;

    /// <summary>
    /// Gets the submitters interested in the individual's descendants (<c>DESI</c>, 7.0 <c>DESI</c>), as <c>SUBM</c>
    /// record pointers. The list is created on first access.
    /// </summary>
    public List<string> DescendantInterestXrefs => _descendantInterestXrefs ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? DescendantInterestXrefsOrNull => _descendantInterestXrefs;

    /// <summary>
    /// Gets the individual's events (7.0 <c>INDIVIDUAL_EVENT_STRUCTURE</c>: <c>BIRT</c>, <c>CHR</c>, <c>DEAT</c>,
    /// <c>INDI-CENS</c>, <c>INDI-EVEN</c> and the rest), in file order. The list is created on first access.
    /// </summary>
    /// <remarks>After a reorder or an insert, number the elements (see <see cref="GedcomElement.SourceOrder"/>), or a write undoes it.</remarks>
    public List<IndividualEvent> Events => _events ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<IndividualEvent>? EventsOrNull => _events;

    /// <summary>
    /// Gets the individual's attributes (7.0 <c>INDIVIDUAL_ATTRIBUTE_STRUCTURE</c>: <c>OCCU</c>, <c>INDI-RESI</c>,
    /// <c>INDI-FACT</c> and the rest), in file order. The list is created on first access.
    /// </summary>
    public List<IndividualAttributeStructure> Attributes => _attributes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<IndividualAttributeStructure>? AttributesOrNull => _attributes;

    /// <summary>
    /// Gets the events the individual is stated not to have had (7.0 <c>NO</c>), in file order; empty in 5.5.1. The list
    /// is created on first access.
    /// </summary>
    public List<NonEvent> NonEvents => _nonEvents ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NonEvent>? NonEventsOrNull => _nonEvents;

    /// <summary>
    /// Gets the individual's LDS ordinances (<c>BAPL</c>, <c>CONL</c>, <c>ENDL</c>, the 7.0 <c>INIL</c> and <c>SLGC</c>;
    /// 5.5.1 <c>LDS_INDIVIDUAL_ORDINANCE</c>), in file order. The list is created on first access.
    /// </summary>
    public List<LdsOrdinance> LdsOrdinances => _ldsOrdinances ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<LdsOrdinance>? LdsOrdinancesOrNull => _ldsOrdinances;

    /// <summary>
    /// Gets the citations of the individual (<c>SOUR</c>, 7.0 <c>SOUR</c>, 5.5.1 <c>SOURCE_CITATION</c>). The list is
    /// created on first access.
    /// </summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    /// <summary>
    /// Gets the multimedia linked to the individual (<c>OBJE</c>, 7.0 <c>OBJE</c>, 5.5.1 <c>MULTIMEDIA_LINK</c>). The list
    /// is created on first access.
    /// </summary>
    public List<MultimediaLink> Media => _media ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaLink>? MediaOrNull => _media;

    List<SourceCitation>? ICitationOwner.CitationsOrNull => CitationsOrNull;

    List<MultimediaLink>? IMediaOwner.MediaOrNull => MediaOrNull;
}
