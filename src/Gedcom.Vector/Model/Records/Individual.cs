namespace Gedcom.Vector.Model;

/// <summary>
/// An individual, the <c>INDI</c> record (7.0 <c>record-INDI</c>, 5.5.1 <c>INDIVIDUAL_RECORD</c>). Its LDS ordinances are
/// not modelled yet and are kept as extensions.
/// </summary>
public sealed class Individual : GedcomRecord, ICitationOwner, IMediaOwner
{
    /// <summary>Gets or sets the access restriction (<c>RESN</c>, 7.0 <c>RESN</c>, 5.5.1 <c>RESTRICTION_NOTICE</c>).</summary>
    public GedcomEnumValue<Restriction>? Restriction { get; set; }

    /// <summary>Gets the individual's names (<c>NAME</c>, 7.0 <c>INDI-NAME</c>), in file order.</summary>
    public List<PersonalName> Names { get; } = [];

    /// <summary>Gets or sets the individual's sex (<c>SEX</c>, 7.0 <c>SEX</c>, 5.5.1 <c>SEX_VALUE</c>).</summary>
    public GedcomEnumValue<Sex>? Sex { get; set; }

    /// <summary>Gets the families the individual is a child of (<c>FAMC</c>, 7.0 <c>INDI-FAMC</c>).</summary>
    public List<ChildFamilyLink> ChildOfFamilies { get; } = [];

    /// <summary>Gets the families the individual is a spouse in (<c>FAMS</c>, 7.0 <c>FAMS</c>).</summary>
    public List<SpouseFamilyLink> SpouseOfFamilies { get; } = [];

    /// <summary>Gets the submitters interested in the individual (<c>SUBM</c>, 7.0 <c>SUBM</c>), as <c>SUBM</c> record pointers verbatim including the <c>@</c> delimiters.</summary>
    public List<string> SubmitterXrefs { get; } = [];

    /// <summary>Gets the associations with other individuals (<c>ASSO</c>, 7.0 <c>ASSO</c>).</summary>
    public List<Association> Associations { get; } = [];

    /// <summary>Gets the other records for the same person (<c>ALIA</c>, 7.0 <c>ALIA</c>).</summary>
    public List<IndividualReference> Aliases { get; } = [];

    /// <summary>Gets the submitters interested in the individual's ancestors (<c>ANCI</c>, 7.0 <c>ANCI</c>), as <c>SUBM</c> record pointers.</summary>
    public List<string> AncestorInterestXrefs { get; } = [];

    /// <summary>Gets the submitters interested in the individual's descendants (<c>DESI</c>, 7.0 <c>DESI</c>), as <c>SUBM</c> record pointers.</summary>
    public List<string> DescendantInterestXrefs { get; } = [];

    /// <summary>
    /// Gets the individual's events (7.0 <c>INDIVIDUAL_EVENT_STRUCTURE</c>: <c>BIRT</c>, <c>CHR</c>, <c>DEAT</c>,
    /// <c>INDI-CENS</c>, <c>INDI-EVEN</c> and the rest), in file order.
    /// </summary>
    public List<IndividualEvent> Events { get; } = [];

    /// <summary>
    /// Gets the individual's attributes (7.0 <c>INDIVIDUAL_ATTRIBUTE_STRUCTURE</c>: <c>OCCU</c>, <c>INDI-RESI</c>,
    /// <c>INDI-FACT</c> and the rest), in file order.
    /// </summary>
    public List<IndividualAttributeStructure> Attributes { get; } = [];

    /// <summary>Gets the events the individual is stated not to have had (7.0 <c>NO</c>), in file order; empty in 5.5.1.</summary>
    public List<NonEvent> NonEvents { get; } = [];

    /// <summary>Gets the citations of the individual (<c>SOUR</c>, 7.0 <c>SOUR</c>, 5.5.1 <c>SOURCE_CITATION</c>).</summary>
    public List<SourceCitation> Citations { get; } = [];

    /// <summary>Gets the multimedia linked to the individual (<c>OBJE</c>, 7.0 <c>OBJE</c>, 5.5.1 <c>MULTIMEDIA_LINK</c>).</summary>
    public List<MultimediaLink> Media { get; } = [];
}
