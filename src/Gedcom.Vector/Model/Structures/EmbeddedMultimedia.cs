namespace Gedcom.Vector.Model;

/// <summary>
/// The embedded form of a 5.5.1 multimedia link (5.5.1 <c>MULTIMEDIA_LINK</c>, inline form): its files and title.
/// </summary>
/// <remarks>
/// It is a grouping of members of the <see cref="MultimediaLink"/>'s own <c>OBJE</c> structure, not a structure of its
/// own, so it has no source order and no extensions: the link carries both. It is set for an <c>OBJE</c> with no
/// pointer, and for a pointer link with <c>FILE</c> children (which the 5.5.1 table allows under <c>OBJE</c>).
/// </remarks>
public sealed class EmbeddedMultimedia
{
    private List<MultimediaFile>? _files;

    /// <summary>Gets the files (<c>FILE</c>, 5.5.1 <c>MULTIMEDIA_FILE_REFN</c>). The list is created on first access.</summary>
    public List<MultimediaFile> Files => _files ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaFile>? FilesOrNull => _files;

    /// <summary>
    /// Gets or sets the title (<c>TITL</c>, 5.5.1 <c>DESCRIPTIVE_TITLE</c>): the <c>TITL</c> of a link in the embedded
    /// form, wherever it appears among the link's lines.
    /// </summary>
    public string? Title { get; set; }
}
