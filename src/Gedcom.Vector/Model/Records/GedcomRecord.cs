namespace Gedcom.Vector.Model;

/// <summary>
/// Base class of every level-0 record with a cross-reference identifier (7.0 <c>record-*</c> structures, 5.5.1
/// <c>*_RECORD</c>): the members every record type shares.
/// </summary>
public abstract class GedcomRecord : GedcomElement, INoteOwner
{
    private List<Identifier>? _identifiers;
    private List<NoteStructure>? _notes;

    /// <summary>Gets or sets the record's cross-reference identifier, verbatim including the <c>@</c> delimiters; empty when the record has none.</summary>
    public string Xref { get; set; } = "";

    /// <summary>
    /// Gets the record's identifiers: <c>REFN</c>, <c>UID</c>, <c>EXID</c> and the 5.5.1 <c>RIN</c>, <c>AFN</c> and
    /// <c>RFN</c>. The list is created on first access.
    /// </summary>
    public List<Identifier> Identifiers => _identifiers ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<Identifier>? IdentifiersOrNull => _identifiers;

    /// <summary>Gets or sets the date the record was last changed (<c>CHAN</c>).</summary>
    public ChangeDate? Change { get; set; }

    /// <summary>Gets or sets the date the record was created (7.0 <c>CREA</c>).</summary>
    public CreationDate? Creation { get; set; }

    /// <summary>
    /// Gets the notes attached to the record (<c>NOTE</c> and the 7.0 <c>SNOTE</c>), in file order. A record type whose
    /// tables have no record-level note (7.0 <c>SNOTE</c>, 5.5.1 <c>NOTE</c> records) leaves it empty. The list is
    /// created on first access.
    /// </summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;
}
