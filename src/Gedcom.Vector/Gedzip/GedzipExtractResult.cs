namespace Gedcom.Vector.Gedzip;

/// <summary>The outcome of unpacking the media files of a GEDZIP archive.</summary>
public sealed class GedzipExtractResult
{
    internal GedzipExtractResult(IReadOnlyList<GedzipMediaItem> media) => Media = media;

    /// <summary>
    /// Gets one item for each file that the multimedia records name, in document order; the list cannot be changed. Web
    /// links have none.
    /// </summary>
    public IReadOnlyList<GedzipMediaItem> Media { get; }
}
