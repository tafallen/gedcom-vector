namespace Gedcom.Vector.Model;

/// <summary>
/// What a source record covers, the <c>DATA</c> structure under <c>SOUR</c> (7.0 <c>DATA</c>, 5.5.1
/// <c>SOURCE_RECORD_DATA</c>): the events it records, the agency and notes.
/// </summary>
public sealed class SourceData : GedcomElement, INoteOwner
{
    private List<SourceDataEvent>? _events;
    private List<NoteStructure>? _notes;

    /// <summary>Gets the events the source records (<c>EVEN</c>, 7.0 <c>DATA-EVEN</c>), in file order. The list is created on first access.</summary>
    public List<SourceDataEvent> Events => _events ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceDataEvent>? EventsOrNull => _events;

    /// <summary>Gets or sets the agency responsible for the data (<c>AGNC</c>, 7.0 <c>AGNC</c>, 5.5.1 <c>RESPONSIBLE_AGENCY</c>).</summary>
    public string? Agency { get; set; }

    /// <summary>Gets the notes on the data (<c>NOTE</c> and the 7.0 <c>SNOTE</c>). The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;
}
