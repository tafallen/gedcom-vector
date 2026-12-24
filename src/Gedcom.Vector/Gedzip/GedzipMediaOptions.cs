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

    /// <summary>
    /// Returns options that read files from folders and nothing outside them. A relative path is looked up in
    /// <paramref name="folder"/>, and a full path is read when it is inside one of the folders. Any other file counts as
    /// not found, without a look at the disk or the network.
    /// </summary>
    /// <remarks>
    /// Links inside a folder are followed, wherever they lead. A file that is there but cannot be read throws, and so ends
    /// the write.
    /// </remarks>
    /// <param name="folder">The folder that the relative paths of the document start from, usually that of its file.</param>
    /// <param name="otherFolders">Other folders that full paths may name.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="folder"/> or <paramref name="otherFolders"/> is null.</exception>
    /// <exception cref="ArgumentException">A folder is empty, or one of <paramref name="otherFolders"/> is null.</exception>
    public static GedzipMediaOptions FromFolder(string folder, params string[] otherFolders)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentNullException.ThrowIfNull(otherFolders);
        if (otherFolders.Any(string.IsNullOrEmpty))
        {
            throw new ArgumentException("A folder is null or empty.", nameof(otherFolders));
        }

        var main = Path.GetFullPath(folder);

        // With the separator at the end, "media" does not hold "media-private".
        string[] prefixes = [.. otherFolders.Select(Path.GetFullPath).Prepend(main).Select(WithSeparator)];
        return new GedzipMediaOptions { Open = path => OpenInside(main, prefixes, path) };
    }

    private static string WithSeparator(string path) => Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;

    private static FileStream? OpenInside(string folder, string[] prefixes, string path)
    {
        if (path.Contains('\0', StringComparison.Ordinal))
        {
            return null;
        }

        var file = Path.GetFullPath(path, folder);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return prefixes.Any(prefix => file.StartsWith(prefix, comparison)) && File.Exists(file) ? File.OpenRead(file) : null;
    }
}
