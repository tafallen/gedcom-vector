namespace Gedcom.Vector.Model;

/// <summary>
/// A verbatim extract of a source, the <c>TEXT</c> structure (7.0 <c>TEXT</c>, 5.5.1 <c>TEXT_FROM_SOURCE</c>), under a
/// citation's <c>DATA</c> or, in 5.5.1, directly under an inline <c>SOUR</c> citation.
/// </summary>
public sealed class SourceText : GedcomElement
{
    /// <summary>Gets or sets the text, the <c>TEXT</c> payload with its <c>CONC</c> and <c>CONT</c> lines folded in.</summary>
    public string? Text { get; set; }

    /// <summary>Gets or sets the media type of <see cref="Text"/> (7.0 <c>MIME</c>).</summary>
    public string? MimeType { get; set; }

    /// <summary>Gets or sets the language of <see cref="Text"/> (7.0 <c>LANG</c>).</summary>
    public string? Language { get; set; }
}
