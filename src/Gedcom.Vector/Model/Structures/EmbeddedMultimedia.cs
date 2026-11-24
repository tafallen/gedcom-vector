namespace Gedcom.Vector.Model;

/// <summary>
/// The files of a 5.5.1 embedded multimedia link, an <c>OBJE</c> substructure with no pointer (5.5.1
/// <c>MULTIMEDIA_LINK</c>, inline form), or the <c>FILE</c> children of a 5.5.1 pointer link. It describes the same <c>OBJE</c> structure as its
/// <see cref="MultimediaLink"/>, so it has the link's <see cref="GedcomElement.SourceOrder"/>, and the link holds the
/// structure's extensions.
/// </summary>
public sealed class EmbeddedMultimedia : GedcomElement
{
    private List<MultimediaFile>? _files;

    /// <summary>Gets the files (<c>FILE</c>, 5.5.1 <c>MULTIMEDIA_FILE_REFN</c>). The list is created on first access.</summary>
    public List<MultimediaFile> Files => _files ??= [];

    /// <summary>Gets or sets the title (<c>TITL</c>, 5.5.1 <c>DESCRIPTIVE_TITLE</c>).</summary>
    public string? Title { get; set; }
}
