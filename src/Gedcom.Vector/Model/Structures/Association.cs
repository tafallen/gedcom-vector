namespace Gedcom.Vector.Model;

/// <summary>An association of an individual with another, the <c>ASSO</c> structure (7.0 <c>ASSO</c>, 5.5.1 <c>ASSOCIATION_STRUCTURE</c>).</summary>
public sealed class Association : GedcomElement, INoteOwner, ICitationOwner
{
    private List<NoteStructure>? _notes;
    private List<SourceCitation>? _citations;

    /// <summary>Gets or sets the associated individual record, verbatim including the <c>@</c> delimiters (the <c>ASSO</c> payload; <c>@VOID@</c> allowed).</summary>
    public string? IndividualXref { get; set; }

    /// <summary>Gets or sets the free-text description of the associated individual (7.0 <c>ASSO.PHRASE</c>).</summary>
    public string? IndividualPhrase { get; set; }

    /// <summary>Gets or sets the role the associated individual plays (7.0 <c>ROLE</c>); null in 5.5.1, which has <see cref="Relationship"/>.</summary>
    public GedcomEnumValue<AssociationRole>? Role { get; set; }

    /// <summary>Gets or sets the free-text form of <see cref="Role"/> (7.0 <c>ROLE.PHRASE</c>).</summary>
    public string? RolePhrase { get; set; }

    /// <summary>Gets or sets the relationship text of a 5.5.1 association (<c>RELA</c>, 5.5.1 <c>RELATION_IS_DESCRIPTOR</c>); null in 7.0.</summary>
    public string? Relationship { get; set; }

    /// <summary>Gets the notes on the association (<c>NOTE</c> and the 7.0 <c>SNOTE</c>). The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    /// <summary>Gets the citations of the association (<c>SOUR</c>). The list is created on first access.</summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;

    List<SourceCitation>? ICitationOwner.CitationsOrNull => CitationsOrNull;
}
