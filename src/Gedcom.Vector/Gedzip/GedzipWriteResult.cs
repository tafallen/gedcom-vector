using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Gedzip;

/// <summary>The outcome of writing a GEDZIP archive with media files.</summary>
public sealed class GedzipWriteResult
{
    internal GedzipWriteResult(GedcomWriteResult write, IReadOnlyList<GedzipMediaItem> media)
    {
        Write = write;
        Media = media;
    }

    /// <summary>
    /// Gets the result of writing <c>gedcom.ged</c>: its diagnostics and, when the document was converted, the conversion
    /// report. It does not mention files that were renamed or not found.
    /// </summary>
    public GedcomWriteResult Write { get; }

    /// <summary>
    /// Gets one item for each file that the multimedia records name, in document order; the list cannot be changed. Web
    /// links have none.
    /// </summary>
    public IReadOnlyList<GedzipMediaItem> Media { get; }
}
