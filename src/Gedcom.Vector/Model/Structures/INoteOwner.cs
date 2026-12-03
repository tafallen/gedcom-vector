namespace Gedcom.Vector.Model;

/// <summary>
/// A model element that holds notes (<c>NOTE</c> and the 7.0 <c>SNOTE</c>), so the owners share one set of mapping
/// rules. Internal: it exists for the mapper, not as public API.
/// </summary>
internal interface INoteOwner
{
    /// <summary>Gets the notes, inline and shared, in file order.</summary>
    List<NoteStructure> Notes { get; }

    /// <summary>Gets the notes, or null when none was ever added: writing reads this so it creates no empty list.</summary>
    List<NoteStructure>? NotesOrNull { get; }
}
