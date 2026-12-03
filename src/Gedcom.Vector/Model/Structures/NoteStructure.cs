namespace Gedcom.Vector.Model;

/// <summary>
/// A note attached to a structure: an inline <c>NOTE</c> (7.0 <c>NOTE</c>, 5.5.1 <c>NOTE_STRUCTURE</c>) or a shared
/// note pointer (7.0 <c>SNOTE</c>, 5.5.1 <c>NOTE @xref@</c>).
/// </summary>
public sealed class NoteStructure : GedcomElement, ICitationOwner
{
    private List<NoteTranslation>? _translations;
    private List<SourceCitation>? _citations;

    /// <summary>
    /// Gets or sets the note's text, the <c>NOTE</c> payload with its <c>CONC</c> and <c>CONT</c> lines folded in; null
    /// for a shared note pointer and for a 5.5.1 <c>NOTE</c> line with no payload.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// Gets or sets the shared note this structure points to, verbatim including the <c>@</c> delimiters: the 7.0
    /// <c>SNOTE</c> payload (<c>@VOID@</c> allowed) or the 5.5.1 <c>NOTE @xref@</c> pointer; null for an inline note.
    /// </summary>
    public string? SharedNoteXref { get; set; }

    /// <summary>Gets or sets the media type of <see cref="Text"/> (7.0 <c>MIME</c>).</summary>
    public string? MimeType { get; set; }

    /// <summary>Gets or sets the language of <see cref="Text"/> (7.0 <c>LANG</c>).</summary>
    public string? Language { get; set; }

    /// <summary>Gets the translations of the note (7.0 <c>TRAN</c>, structure <c>NOTE-TRAN</c>). The list is created on first access.</summary>
    public List<NoteTranslation> Translations => _translations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteTranslation>? TranslationsOrNull => _translations;

    /// <summary>Gets the sources the note cites (7.0 <c>SOUR</c>, structure <c>SOUR</c>). The list is created on first access.</summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    /// <summary>Gets a value indicating whether the structure points to a shared note (<see cref="SharedNoteXref"/> is set).</summary>
    public bool IsShared => SharedNoteXref is not null;

    List<SourceCitation>? ICitationOwner.CitationsOrNull => CitationsOrNull;
}
