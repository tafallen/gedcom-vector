namespace Gedcom.Vector.Model;

/// <summary>The family an individual is a child of, the <c>FAMC</c> substructure of an individual (7.0 <c>INDI-FAMC</c>, 5.5.1 <c>CHILD_TO_FAMILY_LINK</c>).</summary>
public sealed class ChildFamilyLink : GedcomElement, INoteOwner, IFamilyLink
{
    private List<NoteStructure>? _notes;

    /// <summary>Gets or sets the family record, verbatim including the <c>@</c> delimiters (the <c>FAMC</c> payload; <c>@VOID@</c> allowed).</summary>
    public string? FamilyXref { get; set; }

    /// <summary>Gets or sets the relationship of the child to the family (<c>PEDI</c>, 7.0 <c>PEDI</c>, 5.5.1 <c>PEDIGREE_LINKAGE_TYPE</c>).</summary>
    public GedcomEnumValue<Pedigree>? Pedigree { get; set; }

    /// <summary>Gets or sets the free-text form of <see cref="Pedigree"/> (7.0 <c>PEDI.PHRASE</c>).</summary>
    public string? PedigreePhrase { get; set; }

    /// <summary>Gets or sets the status of the link (<c>STAT</c>, 7.0 <c>FAMC-STAT</c>, 5.5.1 <c>CHILD_LINKAGE_STATUS</c>).</summary>
    public GedcomEnumValue<ChildLinkStatus>? Status { get; set; }

    /// <summary>Gets or sets the free-text form of <see cref="Status"/> (7.0 <c>FAMC-STAT.PHRASE</c>).</summary>
    public string? StatusPhrase { get; set; }

    /// <summary>Gets the notes on the link (<c>NOTE</c> and the 7.0 <c>SNOTE</c>). The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;
}
