namespace Gedcom.Vector.Model;

/// <summary>
/// A statement that an event never happened (7.0 <c>NO</c>, 7.0 <c>NON_EVENT_STRUCTURE</c>); not in 5.5.1. For example
/// <c>1 NO MARR</c> says the individual never married.
/// </summary>
public sealed class NonEvent : GedcomElement, INoteOwner, ICitationOwner
{
    /// <summary>Gets or sets the kind of event that did not happen (the <c>NO</c> payload, an event or attribute tag).</summary>
    public GedcomEnumValue<EventAttributeType> Kind { get; set; } = GedcomEnumValue.Parse<EventAttributeType>("");

    /// <summary>Gets or sets the period the event did not happen in (<c>DATE</c>, 7.0 <c>NO-DATE</c>), with its <c>PHRASE</c>.</summary>
    public GedcomDate? Date { get; set; }

    /// <summary>Gets the notes (<c>NOTE</c> and <c>SNOTE</c>).</summary>
    public List<NoteStructure> Notes { get; } = [];

    /// <summary>Gets the source citations (<c>SOUR</c>).</summary>
    public List<SourceCitation> Citations { get; } = [];
}
