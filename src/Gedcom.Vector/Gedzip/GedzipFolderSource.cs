namespace Gedcom.Vector.Gedzip;

/// <summary>
/// Opens files inside a set of folders. Whether a path is inside is decided from its text alone, because
/// <see cref="Path.GetFullPath(string)"/> is not enough to keep off other places: on Windows it asks the disk, or the
/// server that the path names, about a name with <c>~</c>.
/// </summary>
internal sealed class GedzipFolderSource
{
    private static readonly StringComparison Comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly string _main;
    private readonly List<string> _prefixes = [];

    public GedzipFolderSource(string folder, IEnumerable<string> otherFolders)
    {
        _main = Path.GetFullPath(folder);
        foreach (var path in otherFolders.Prepend(folder))
        {
            // The full path has the long form of a short Windows name such as "RUNNER~1"; a document can have either.
            _prefixes.Add(WithSeparator(Path.GetFullPath(path)));
            if (Normalize(path) is { } asGiven)
            {
                _prefixes.Add(WithSeparator(asGiven));
            }
        }
    }

    /// <summary>Opens a file, or returns null when it is not in the folders or does not exist.</summary>
    public FileStream? Open(string path)
    {
        if (path.Contains('\0', StringComparison.Ordinal)
            || Normalize(Path.IsPathRooted(path) ? path : WithSeparator(_main) + path) is not { } normalized
            || !IsInside(normalized))
        {
            return null;
        }

        string file;
        try
        {
            file = Path.GetFullPath(normalized);
        }
        catch (PathTooLongException)
        {
            return null;
        }

        return IsInside(file) && File.Exists(file) ? File.OpenRead(file) : null;
    }

    private bool IsInside(string path) => _prefixes.Exists(prefix => path.StartsWith(prefix, Comparison));

    // Resolves "." and ".." in the text of a full path, or returns null for one that is not full, such as "C:a".
    private static string? Normalize(string path)
    {
        if (!Path.IsPathFullyQualified(path))
        {
            return null;
        }

        path = path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
        var root = Path.GetPathRoot(path)!;
        var segments = new List<string>();
        foreach (var segment in path[root.Length..].Split(Path.DirectorySeparatorChar))
        {
            if (segment == "..")
            {
                segments.RemoveRange(Math.Max(0, segments.Count - 1), Math.Min(1, segments.Count));
            }
            else if (segment.Length > 0 && segment != ".")
            {
                segments.Add(segment);
            }
        }

        return WithSeparator(root) + string.Join(Path.DirectorySeparatorChar, segments);
    }

    private static string WithSeparator(string path) => Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
}
