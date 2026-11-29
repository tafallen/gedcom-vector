namespace Gedcom.Vector.Model;

/// <summary>
/// A link to multimedia, the <c>OBJE</c> substructure (7.0 <c>OBJE</c>, 5.5.1 <c>MULTIMEDIA_LINK</c>): a pointer to a
/// multimedia record or, in 5.5.1 only, an embedded description of the files.
/// </summary>
public sealed class MultimediaLink : GedcomElement
{
    /// <summary>
    /// Gets or sets the linked multimedia record, verbatim including the <c>@</c> delimiters (<c>@VOID@</c> allowed in
    /// 7.0); null for a 5.5.1 embedded link.
    /// </summary>
    public string? MultimediaXref { get; set; }

    /// <summary>
    /// Gets or sets the files of a 5.5.1 embedded link (an <c>OBJE</c> with no pointer, holding <c>FILE</c> and
    /// <c>TITL</c>). It is also set when a 5.5.1 pointer link has <c>FILE</c> children, which the table allows under
    /// <c>OBJE</c>, so they are kept beside <see cref="MultimediaXref"/>. Null for a 7.0 link and for a pointer link
    /// without <c>FILE</c>.
    /// </summary>
    public EmbeddedMultimedia? Embedded { get; set; }

    /// <summary>Gets or sets the part of the image the link shows (7.0 <c>CROP</c>).</summary>
    public Crop? Crop { get; set; }

    /// <summary>
    /// Gets or sets the title of the linked multimedia (<c>TITL</c>, 7.0 <c>TITL</c>). In 5.5.1 the <c>TITL</c> of a
    /// link in the embedded form (no pointer, or <c>FILE</c> children) is <see cref="EmbeddedMultimedia.Title"/>
    /// instead, whatever the line order.
    /// </summary>
    public string? Title { get; set; }
}
