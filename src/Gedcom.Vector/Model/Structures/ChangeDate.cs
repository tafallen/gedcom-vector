namespace Gedcom.Vector.Model;

/// <summary>The date a record was last changed, the <c>CHAN</c> structure (7.0 <c>CHAN</c>, 5.5.1 <c>CHANGE_DATE</c>).</summary>
public sealed class ChangeDate : GedcomElement, INoteOwner
{
    private List<NoteStructure>? _notes;

    /// <summary>
    /// Gets or sets the date of the change (<c>DATE</c>, 7.0 <c>DATE-exact</c>), with its <c>TIME</c>. A <c>DATE</c>
    /// line with no payload is read as <see cref="GedcomDate.Raw"/> <c>""</c>, written back as the tag alone.
    /// </summary>
    public GedcomDate? Date { get; set; }

    /// <summary>Gets the notes on the change (<c>NOTE</c> and the 7.0 <c>SNOTE</c>), in file order. The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;
}
