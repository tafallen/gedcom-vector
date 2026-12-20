namespace Gedcom.Vector.Model;

/// <summary>The family an individual is a spouse in, the <c>FAMS</c> substructure of an individual (7.0 <c>FAMS</c>, 5.5.1 <c>SPOUSE_TO_FAMILY_LINK</c>).</summary>
public sealed class SpouseFamilyLink : GedcomElement, INoteOwner, IFamilyLink
{
    private List<NoteStructure>? _notes;

    /// <summary>Gets or sets the family record, verbatim including the <c>@</c> delimiters (the <c>FAMS</c> payload; <c>@VOID@</c> allowed).</summary>
    public string? FamilyXref { get; set; }

    /// <summary>Gets the notes on the link (<c>NOTE</c> and the 7.0 <c>SNOTE</c>). The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;
}
