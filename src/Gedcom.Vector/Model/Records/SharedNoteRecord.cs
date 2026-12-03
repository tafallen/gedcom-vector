namespace Gedcom.Vector.Model;

/// <summary>
/// A shared note, the 7.0 <c>SNOTE</c> record (<c>record-SNOTE</c>) and the 5.5.1 <c>NOTE</c> record
/// (<c>NOTE_RECORD</c>), whose payload is the text in both. Its identifiers and change dates are the
/// <see cref="GedcomRecord"/> members; neither version gives a shared note notes of its own.
/// </summary>
public sealed class SharedNoteRecord : GedcomRecord, ICitationOwner
{
    private List<NoteTranslation>? _translations;
    private List<SourceCitation>? _citations;

    /// <summary>Gets or sets the note's text, the record's payload with its <c>CONC</c> and <c>CONT</c> lines folded in.</summary>
    public string? Text { get; set; }

    /// <summary>Gets or sets the media type of <see cref="Text"/> (7.0 <c>MIME</c>).</summary>
    public string? MimeType { get; set; }

    /// <summary>Gets or sets the language of <see cref="Text"/> (7.0 <c>LANG</c>).</summary>
    public string? Language { get; set; }

    /// <summary>Gets the translations of the note (7.0 <c>TRAN</c>, structure <c>NOTE-TRAN</c>). The list is created on first access.</summary>
    public List<NoteTranslation> Translations => _translations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteTranslation>? TranslationsOrNull => _translations;

    /// <summary>
    /// Gets the sources the note cites (<c>SOUR</c>, 7.0 <c>SOUR</c>, 5.5.1 <c>SOURCE_CITATION</c>). The list is created
    /// on first access.
    /// </summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    List<SourceCitation>? ICitationOwner.CitationsOrNull => CitationsOrNull;
}
