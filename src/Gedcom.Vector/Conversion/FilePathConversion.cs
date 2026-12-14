using System.Text;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The payload of <c>FILE</c> between the versions. A 5.5.1 file reference is a path or an address as the system writes
/// it; a 7.0 one is a URL string: a web address, a <c>file:</c> URL (RFC 8089) or the path of a local file with no
/// leading <c>/</c>, no <c>\</c> and no query or fragment.
/// </summary>
internal static class FilePathConversion
{
    private const string FileScheme = "file://";

    // The schemes of the URLs that 7.0 supports.
    private static readonly string[] Schemes = ["http:", "https:", "ftp:", "file:"];

    /// <summary>
    /// Returns the 7.0 URL of a 5.5.1 file reference, which is <paramref name="value"/> itself when it is one already. A
    /// Windows path with a drive, a <c>\\server\share</c> path and a path from the root become <c>file:</c> URLs; any
    /// other path stays relative. A path is taken literally, so its <c>%</c> is escaped too; in a web address or a
    /// <c>file:</c> URL an existing escape stays.
    /// </summary>
    public static string To70(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        if (AddressStart(value) is var start && start > 0)
        {
            return value[..(start - 2)] + "//" + EscapeAddress(value.AsSpan(start));
        }

        var path = value.Replace('\\', '/');
        if (HasDrive(path))
        {
            return FileScheme + "/" + EscapePath(path, escapeColons: false);
        }

        if (value.StartsWith(@"\\", StringComparison.Ordinal) && HasServer(path))
        {
            return FileScheme + EscapePath(path[2..], escapeColons: false);
        }

        return path[0] == '/' ? FileScheme + EscapePath(path, escapeColons: false) : EscapePath(path, escapeColons: true);
    }

    /// <summary>
    /// Returns the path of a 7.0 URL that names a local file, for 5.5.1, or <paramref name="value"/> itself for a web
    /// address and for a URL that the path would not give back (<see cref="To70"/>).
    /// </summary>
    public static string To551(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        string path;
        if (value.StartsWith(FileScheme, StringComparison.Ordinal))
        {
            path = Uri.UnescapeDataString(value[FileScheme.Length..]);
            if (path.StartsWith('/'))
            {
                path = HasDrive(path.AsSpan(1)) ? path[1..].Replace('/', '\\') : path;
            }
            else
            {
                path = @"\\" + path.Replace('/', '\\');
            }
        }
        else if (AddressStart(value) > 0)
        {
            return value;
        }
        else
        {
            path = Uri.UnescapeDataString(value);
        }

        return !path.Any(char.IsControl) && string.Equals(To70(path), value, StringComparison.Ordinal) ? path : value;
    }

    // The index after a known scheme and its two slashes, which a careless writer makes backslashes, or 0.
    private static int AddressStart(string value)
    {
        foreach (var scheme in Schemes)
        {
            if (value.Length > scheme.Length + 2
                && value.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)
                && value[scheme.Length] is '/' or '\\'
                && value[scheme.Length + 1] is '/' or '\\')
            {
                return scheme.Length + 2;
            }
        }

        return 0;
    }

    private static bool HasDrive(ReadOnlySpan<char> path) =>
        path.Length > 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '/';

    // Whether the path after "//" starts with a server name that can be the host of a URL.
    private static bool HasServer(string path)
    {
        var end = path.IndexOf('/', 2);
        var server = path.AsSpan(2, (end < 0 ? path.Length : end) - 2);
        foreach (var c in server)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('-' or '.' or '_'))
            {
                return false;
            }
        }

        return server.Length > 0;
    }

    // Escapes what cannot stand in a URL path. A colon in the first segment of a relative path would end a scheme.
    private static string EscapePath(string path, bool escapeColons)
    {
        var result = new StringBuilder(path.Length + 8);
        foreach (var c in path)
        {
            escapeColons &= c != '/';
            if (IsForbidden(c) || c is '%' or '?' or '#' or '[' or ']' || (c == ':' && escapeColons))
            {
                AppendEscaped(result, c);
            }
            else
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }

    // Escapes what cannot stand in the part of a URL after its scheme: existing escapes, the query and the fragment stay.
    private static string EscapeAddress(ReadOnlySpan<char> text)
    {
        var result = new StringBuilder(text.Length + 8);
        var inPath = true;
        var inHost = true;
        var inFragment = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inPath && c == '\\')
            {
                c = '/';
            }

            var escape = IsForbidden(c)
                || (c is '[' or ']' && !inHost)
                || (c == '#' && inFragment)
                || (c == '%' && !(i + 2 < text.Length && char.IsAsciiHexDigit(text[i + 1]) && char.IsAsciiHexDigit(text[i + 2])));
            inHost &= c is not ('/' or '?' or '#');
            inPath &= c is not ('?' or '#');
            inFragment |= c == '#';
            if (escape)
            {
                AppendEscaped(result, c);
            }
            else
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }

    private static bool IsForbidden(char c) => c is <= ' ' or (>= '\u007F' and <= '\u009F') or '"' or '<' or '>' or '\\' or '^' or '`' or '{' or '|' or '}';

    private static void AppendEscaped(StringBuilder result, char c) => result.Append(Uri.EscapeDataString(c.ToString()));
}
