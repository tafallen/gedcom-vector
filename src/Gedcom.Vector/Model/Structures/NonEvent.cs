namespace Gedcom.Vector.Model;

/// <summary>
/// A statement that an event never happened (7.0 <c>NO</c>, 7.0 <c>NON_EVENT_STRUCTURE</c>); not in 5.5.1. For example
/// <c>1 NO MARR</c> says the individual never married.
/// </summary>
public sealed class NonEvent : GedcomElement, INoteOwner, ICitationOwner
{
    private List<NoteStructure>? _notes;
    private List<SourceCitation>? _citations;

    /// <summary>Gets or sets the kind of event that did not happen (the <c>NO</c> payload, an event or attribute tag).</summary>
    public GedcomEnumValue<EventAttributeType> Kind { get; set; } = GedcomEnumValue.Parse<EventAttributeType>("");

    /// <summary>Gets or sets the period the event did not happen in (<c>DATE</c>, 7.0 <c>NO-DATE</c>), with its <c>PHRASE</c>.</summary>
    public GedcomDate? Date { get; set; }

    /// <summary>Gets the notes (<c>NOTE</c> and <c>SNOTE</c>). The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    /// <summary>Gets the source citations (<c>SOUR</c>). The list is created on first access.</summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;

    List<SourceCitation>? ICitationOwner.CitationsOrNull => CitationsOrNull;
}
