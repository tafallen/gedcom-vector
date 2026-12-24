namespace Gedcom.Vector.Gedzip;

/// <summary>
/// What became of one file that a multimedia record names, as its <c>FILE</c> or as a <c>TRAN</c> of it. The paths can be
/// personal data, so take care where they are logged.
/// </summary>
public sealed class GedzipMediaItem
{
    internal GedzipMediaItem(string? recordXref, string path, string? entryName, GedzipMediaStatus status)
    {
        RecordXref = recordXref;
        Path = path;
        EntryName = entryName;
        Status = status;
    }

    /// <summary>
    /// Gets the xref of the multimedia record. For a file that a 5.5.1 document embeds in another record, it is that of the
    /// record made for it in the archive.
    /// </summary>
    public string? RecordXref { get; }

    /// <summary>
    /// Gets the file's path in the document as a plain local path, without <c>file:</c> and percent-escapes, such as
    /// <c>media/gran 1.jpg</c> or <c>C:\Pictures\gran.jpg</c>.
    /// </summary>
    public string Path { get; }

    /// <summary>Gets the name of the file in the archive, or null when the archive does not have it or its path is not allowed.</summary>
    public string? EntryName { get; }

    /// <summary>Gets what became of the file.</summary>
    public GedzipMediaStatus Status { get; }
}
