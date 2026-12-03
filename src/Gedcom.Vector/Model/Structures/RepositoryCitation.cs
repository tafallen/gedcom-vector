namespace Gedcom.Vector.Model;

/// <summary>
/// A citation of a repository that holds a source, the <c>REPO</c> structure under a source record (7.0 <c>REPO</c>,
/// 5.5.1 <c>SOURCE_REPOSITORY_CITATION</c>), with the source's call numbers there.
/// </summary>
public sealed class RepositoryCitation : GedcomElement, INoteOwner
{
    private List<CallNumber>? _callNumbers;
    private List<NoteStructure>? _notes;

    /// <summary>
    /// Gets or sets the repository record, verbatim including the <c>@</c> delimiters (<c>@VOID@</c> allowed in 7.0); null
    /// for a 5.5.1 <c>REPO</c> without a pointer.
    /// </summary>
    public string? RepositoryXref { get; set; }

    /// <summary>Gets the source's call numbers in the repository (<c>CALN</c>, 7.0 <c>CALN</c>). The list is created on first access.</summary>
    public List<CallNumber> CallNumbers => _callNumbers ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<CallNumber>? CallNumbersOrNull => _callNumbers;

    /// <summary>Gets the notes on the citation (<c>NOTE</c> and the 7.0 <c>SNOTE</c>). The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;
}
