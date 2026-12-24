using System.IO.Compression;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Gedzip;

/// <summary>
/// Copies the media files of a 7.0 document into an archive. Every file gets its name before the first one is opened, so
/// the names do not depend on which files are found, and a new name is never the path of a missing file.
/// </summary>
internal sealed class GedzipMediaPacker
{
    // Formats that are compressed already.
    private static readonly HashSet<string> Stored = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".heic", ".avif", ".mp3", ".m4a", ".aac", ".ogg", ".flac", ".mp4", ".m4v",
        ".mov", ".webm", ".zip", ".docx", ".xlsx", ".pptx",
    };

    private readonly GedcomDocument _document;
    private readonly List<(string? Xref, MediaFile File)> _references = [];
    private readonly Dictionary<string, MediaFile> _files = new(StringComparer.Ordinal);

    public GedzipMediaPacker(GedcomDocument document)
    {
        _document = document;
        foreach (var (xref, payload) in GedzipMediaReferences.Of(document))
        {
            if (GedzipPath.LocalPath(payload, GedcomSpecVersion.Gedcom70) is not { } path)
            {
                continue;
            }

            if (!_files.TryGetValue(path, out var file))
            {
                file = new MediaFile(path);
                _files.Add(path, file);
            }

            _references.Add((xref, file));
        }

        NameFiles();
    }

    /// <summary>Opens each file and copies those that are found into the archive.</summary>
    public void CopyTo(ZipArchive archive, Func<string, Stream?> open)
    {
        foreach (var (_, file) in _references)
        {
            if (file.IsTried)
            {
                continue;
            }

            file.IsTried = true;
            using var content = open(file.Path);
            if (content is null)
            {
                continue;
            }

            var level = Stored.Contains(Path.GetExtension(file.Name)) ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
            using var entry = GedzipAdapter.CreateEntry(archive, file.Name, level).Open();
            content.CopyTo(entry);
            file.IsFound = true;
        }
    }

    /// <summary>Returns what became of each file, in document order.</summary>
    public IReadOnlyList<GedzipMediaItem> Items() => Array.AsReadOnly(_references.Select(reference =>
    {
        var file = reference.File;
        var status = !file.IsFound ? GedzipMediaStatus.NotFound : file.IsRenamed ? GedzipMediaStatus.Renamed : GedzipMediaStatus.Packed;
        return new GedzipMediaItem(reference.Xref, file.Path, file.IsFound ? file.Name : null, status);
    }).ToArray());

    /// <summary>
    /// Returns the document for the archive: the same one, or a copy in which the paths of the files found are their names
    /// in the archive. It shares with the original all that does not change.
    /// </summary>
    public GedcomDocument DocumentForArchive()
    {
        List<MultimediaRecord>? records = null;
        for (var i = 0; i < (_document.MultimediaOrNull?.Count ?? 0); i++)
        {
            var record = _document.Multimedia[i];
            if (record?.FilesOrNull is { } files && Changed(files, WithNewPaths) is { } changed)
            {
                records ??= [.. _document.Multimedia];
                records[i] = record.WithFiles(changed);
            }
        }

        return records is null ? _document : _document.WithMultimedia(records);
    }

    private void NameFiles()
    {
        // A file with the name of a folder could not be unpacked beside that folder, so the names of folders are taken.
        var canStay = _files.Values.Where(file => GedzipPath.IsEntryName(file.Path)).ToHashSet();
        var taken = new HashSet<string>(canStay.SelectMany(file => GedzipPath.FoldersOf(file.Path)), StringComparer.OrdinalIgnoreCase)
        {
            GedzipPath.MediaFolder.TrimEnd('/'),
        };
        foreach (var (_, file) in _references)
        {
            if (file.Name.Length == 0 && canStay.Contains(file) && taken.Add(file.Path))
            {
                file.Name = file.Path;
            }
        }

        var numbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, file) in _references)
        {
            if (file.Name.Length == 0)
            {
                file.Name = GedzipPath.NewName(file.Path, taken, numbers);
                file.IsRenamed = true;
            }
        }
    }

    private MultimediaFile? WithNewPaths(MultimediaFile file)
    {
        var path = NewPayload(file.Path);
        var translations = file.TranslationsOrNull is { } list
            ? Changed(list, translation => NewPayload(translation.Path) is { } payload ? translation.WithPath(payload) : null)
            : null;
        return path is null && translations is null ? null : file.With(path ?? file.Path, translations ?? file.TranslationsOrNull);
    }

    // The payload that names the entry of the file, or null when the payload can stay.
    private string? NewPayload(string? payload) =>
        GedzipPath.LocalPath(payload, GedcomSpecVersion.Gedcom70) is { } path
        && _files[path] is { IsFound: true } file
        && !GedzipPath.IsPayloadOf(payload!, file.Name)
            ? GedzipPath.ToPayload(file.Name)
            : null;

    // A copy of the list with the items that change replaced, or null when none does.
    private static List<T>? Changed<T>(List<T> items, Func<T, T?> change)
        where T : class
    {
        List<T>? result = null;
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i] is { } item && change(item) is { } changed)
            {
                result ??= [.. items];
                result[i] = changed;
            }
        }

        return result;
    }

    private sealed class MediaFile(string path)
    {
        public string Path { get; } = path;

        public string Name { get; set; } = "";

        public bool IsRenamed { get; set; }

        public bool IsTried { get; set; }

        public bool IsFound { get; set; }
    }
}
