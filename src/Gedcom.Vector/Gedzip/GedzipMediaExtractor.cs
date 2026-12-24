using System.IO.Compression;

namespace Gedcom.Vector.Gedzip;

/// <summary>
/// Unpacks media files from an archive into a folder. It goes from the paths of the document to the entries, and only a
/// path that <see cref="GedzipPath.IsEntryName"/> accepts reaches the disk; the name of an entry never does.
/// </summary>
internal sealed class GedzipMediaExtractor
{
    private const int BufferLength = 81920;

    private readonly string _folder;
    private readonly GedzipExtractOptions _options;
    private readonly Dictionary<string, ZipArchiveEntry> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ZipArchiveEntry> _entriesInAnyCase = new(StringComparer.OrdinalIgnoreCase);
    private readonly byte[] _buffer = new byte[BufferLength];
    private long _totalBytes;
    private int _fileCount;

    public GedzipMediaExtractor(ZipArchive archive, string folder, GedzipExtractOptions options)
    {
        _folder = Path.GetFullPath(folder);
        _options = options;
        foreach (var entry in archive.Entries)
        {
            _entries.TryAdd(entry.FullName, entry);

            // Some Windows tools separate folders with a backslash.
            _entriesInAnyCase.TryAdd(entry.FullName.Replace('\\', '/'), entry);
        }
    }

    /// <summary>Unpacks the file with a local path, and returns the name of its entry, if it has one, and what became of it.</summary>
    public (string? EntryName, GedzipMediaStatus Status) Extract(string path)
    {
        if (!GedzipPath.IsEntryName(path))
        {
            return (null, GedzipMediaStatus.NameNotAllowed);
        }

        if (!_entries.TryGetValue(path, out var entry) && !_entriesInAnyCase.TryGetValue(path, out entry))
        {
            return (null, GedzipMediaStatus.NotFound);
        }

        return (entry.FullName, Extract(entry, path));
    }

    private GedzipMediaStatus Extract(ZipArchiveEntry entry, string path)
    {
        var file = Path.Combine(_folder, path);
        if (Path.Exists(file) || HasFileAsFolder(path))
        {
            return GedzipMediaStatus.AlreadyExists;
        }

        var limit = Math.Min(_options.MaxFileBytes, _options.MaxTotalBytes - _totalBytes);
        if (_fileCount >= _options.MaxFiles || entry.Length > limit)
        {
            return GedzipMediaStatus.LimitExceeded;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var isComplete = false;
        var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                isComplete = Copy(entry, output, limit);
            }
        }
        finally
        {
            if (!isComplete)
            {
                File.Delete(file);
            }
        }

        if (!isComplete)
        {
            return GedzipMediaStatus.LimitExceeded;
        }

        _fileCount++;
        return GedzipMediaStatus.Extracted;
    }

    // Whether a folder that the path needs is a file.
    private bool HasFileAsFolder(string path)
    {
        for (var slash = path.IndexOf('/', StringComparison.Ordinal); slash >= 0; slash = path.IndexOf('/', slash + 1))
        {
            if (File.Exists(Path.Combine(_folder, path[..slash])))
            {
                return true;
            }
        }

        return false;
    }

    // Copies the content and counts it, or returns false when there is more than the limit.
    private bool Copy(ZipArchiveEntry entry, FileStream output, long limit)
    {
        using var content = entry.Open();
        long length = 0;
        while (content.Read(_buffer) is var read && read > 0)
        {
            length += read;
            if (length > limit)
            {
                return false;
            }

            output.Write(_buffer, 0, read);
        }

        _totalBytes += length;
        return true;
    }
}
