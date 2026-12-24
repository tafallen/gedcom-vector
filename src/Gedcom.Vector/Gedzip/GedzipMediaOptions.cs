namespace Gedcom.Vector.Gedzip;

/// <summary>Where the media files for a GEDZIP archive come from.</summary>
public sealed class GedzipMediaOptions
{
    /// <summary>
    /// Gets the function that opens a file. It gets the plain local path of the file, without <c>file:</c> and
    /// percent-escapes, such as <c>media/gran 1.jpg</c> or <c>C:\Pictures\gran.jpg</c>, and returns its content from the
    /// current position on, or null when there is no such file. It is called once for each distinct path, and the stream is
    /// disposed. An exception it throws ends the write.
    /// </summary>
    /// <remarks>
    /// The path is whatever the document says. For a document from someone else, a function that opens any path puts private
    /// files into the archive: open only what belongs to the tree.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public required Func<string, Stream?> Open
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    }
}
