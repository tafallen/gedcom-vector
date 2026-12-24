using System.Globalization;
using System.Text;
using Gedcom.Vector.Conversion;

namespace Gedcom.Vector.Gedzip;

/// <summary>
/// What the payload of a <c>FILE</c> means for a GEDZIP archive: the local path it stands for, whether that can be the name
/// of an entry, and the name the file gets otherwise.
/// </summary>
internal static class GedzipPath
{
    /// <summary>The folder of the files that get a new name.</summary>
    public const string MediaFolder = "media/";

    private const string ThisFolder = "./";
    private const string DefaultFileName = "file";

    // A file name of most file systems has at most 255 bytes or characters. New names stay below it, with room for a number.
    private const int MaxSegmentBytes = 255;
    private const int MaxNewNameBytes = 200;
    private const int MaxExtensionBytes = 20;

    /// <summary>
    /// Returns the plain path of a payload that names a local file, without a scheme and percent-escapes, or null for an
    /// address with another scheme and an empty payload. In 7.0 a path as Windows or
    /// Unix writes it is no valid payload, but it is read as the path it is.
    /// </summary>
    public static string? LocalPath(string? payload, GedcomSpecVersion version)
    {
        if (string.IsNullOrEmpty(payload))
        {
            return null;
        }

        var isUrl = version == GedcomSpecVersion.Gedcom70
            && !FilePathConversion.IsAbsolute(payload)
            && !payload.Contains('\\', StringComparison.Ordinal);
        var url = isUrl ? payload : FilePathConversion.To70(payload);
        var path = FilePathConversion.To551(url);
        if (FilePathConversion.IsAddress(path))
        {
            return FilePathConversion.FilePath(path);
        }

        while (path.StartsWith(ThisFolder, StringComparison.Ordinal) && !FilePathConversion.IsAbsolute(path[ThisFolder.Length..]))
        {
            path = path[ThisFolder.Length..];
        }

        return path.Length == 0 ? null : path;
    }

    /// <summary>
    /// Returns whether a path can be the name of an entry with a media file, and of a file in a folder on every system. It
    /// is a relative path with <c>/</c> that stays in its folder, and none of the names that GEDZIP uses or advises against.
    /// </summary>
    public static bool IsEntryName(string path)
    {
        if (path.Equals("gedcom.ged", StringComparison.OrdinalIgnoreCase)
            || path.Equals("MANIFEST.MF", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("META-INF/", StringComparison.OrdinalIgnoreCase)
            || !ComesBack(path))
        {
            return false;
        }

        foreach (var segment in path.Split('/'))
        {
            if (segment.Length == 0
                || segment[^1] is '.' or ' '
                || IsDevice(segment)
                || Encoding.UTF8.GetByteCount(segment) > MaxSegmentBytes
                || Sanitize(segment) != segment)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns a name under <c>media/</c> for a file, made from its file name, and adds it to <paramref name="taken"/>. A
    /// name that is taken gets a number.
    /// </summary>
    /// <param name="path">The local path of the file.</param>
    /// <param name="taken">The names in use, with a comparer that ignores case.</param>
    /// <param name="numbers">
    /// The next number to try for each name, with a comparer that ignores case. It keeps many files with one name from
    /// taking quadratic time.
    /// </param>
    public static string NewName(string path, HashSet<string> taken, Dictionary<string, int> numbers)
    {
        var fileName = Sanitize(path[(path.AsSpan().LastIndexOfAny('/', '\\') + 1)..]).TrimEnd('.', ' ');
        if (!ComesBack(fileName))
        {
            fileName = fileName.Replace('%', '_');
        }

        var extension = Path.GetExtension(fileName);
        if (Encoding.UTF8.GetByteCount(extension) > MaxExtensionBytes)
        {
            extension = "";
        }

        var stem = Shorten(fileName[..^extension.Length], MaxNewNameBytes - MaxExtensionBytes);
        if (extension.Length == 0)
        {
            stem = stem.TrimEnd('.', ' ');
            stem = stem.Length == 0 ? DefaultFileName : stem;
        }

        if (IsDevice(stem + extension))
        {
            stem = "_" + stem;
        }

        var first = MediaFolder + stem + extension;
        var name = first;
        while (!taken.Add(name))
        {
            var number = numbers.GetValueOrDefault(first, 2);
            numbers[first] = number + 1;
            name = string.Create(CultureInfo.InvariantCulture, $"{MediaFolder}{stem}-{number}{extension}");
        }

        return name;
    }

    /// <summary>Returns the folders of an entry name, such as <c>a</c> and <c>a/b</c> of <c>a/b/c.jpg</c>.</summary>
    public static IEnumerable<string> FoldersOf(string entryName)
    {
        for (var slash = entryName.IndexOf('/', StringComparison.Ordinal); slash >= 0; slash = entryName.IndexOf('/', slash + 1))
        {
            yield return entryName[..slash];
        }
    }

    /// <summary>Returns the 7.0 payload that names an entry.</summary>
    public static string ToPayload(string entryName) => FilePathConversion.To70(entryName);

    /// <summary>Returns whether a 7.0 payload is a URL that names the entry as it stands.</summary>
    public static bool IsPayloadOf(string payload, string entryName) =>
        !FilePathConversion.HasForbidden(payload) && FilePathConversion.UnescapeAll(payload) == entryName;

    // Whether other programs, which replace every escape of the payload, find the name. An escaped slash stays escaped in
    // To70, so a name with the text "%2F" does not come back.
    private static bool ComesBack(string name) => FilePathConversion.UnescapeAll(ToPayload(name)) == name;

    // Replaces what Windows does not allow in a file name, and half surrogate pairs, which UTF-8 cannot hold.
    private static string Sanitize(string fileName)
    {
        var result = new StringBuilder(fileName.Length);
        foreach (var rune in fileName.EnumerateRunes())
        {
            var forbidden = Rune.IsControl(rune)
                || rune.Value is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*'
                || rune == Rune.ReplacementChar;
            result.Append(forbidden ? "_" : rune.ToString());
        }

        return result.ToString();
    }

    private static string Shorten(string text, int maxBytes)
    {
        var bytes = 0;
        var length = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            bytes += rune.Utf8SequenceLength;
            if (bytes > maxBytes)
            {
                return text[..length];
            }

            length += rune.Utf16SequenceLength;
        }

        return text;
    }

    // The names Windows keeps for devices, with any extension.
    private static bool IsDevice(string segment)
    {
        var dot = segment.IndexOf('.', StringComparison.Ordinal);
        var stem = (dot < 0 ? segment : segment[..dot]).TrimEnd(' ').ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"
            || (stem.Length == 4
                && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal))
                && stem[3] is (>= '0' and <= '9') or '\u00B9' or '\u00B2' or '\u00B3');
    }
}
