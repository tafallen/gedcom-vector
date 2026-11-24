namespace Gedcom.Vector.Model;

/// <summary>A translation of a note, the <c>TRAN</c> structure under <c>NOTE</c> (7.0 <c>NOTE-TRAN</c>).</summary>
public sealed class NoteTranslation : GedcomElement
{
    /// <summary>Gets or sets the translated text, the <c>TRAN</c> payload with its <c>CONT</c> lines folded in.</summary>
    public string? Text { get; set; }

    /// <summary>Gets or sets the media type of <see cref="Text"/> (<c>MIME</c>, 7.0 <c>MIME</c>).</summary>
    public string? MimeType { get; set; }

    /// <summary>Gets or sets the language of <see cref="Text"/> (<c>LANG</c>, 7.0 <c>LANG</c>).</summary>
    public string? Language { get; set; }
}
