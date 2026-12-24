using System.Buffers;
using System.Globalization;
using System.Text;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The payload of <c>FILE</c> between the versions. A 5.5.1 file reference is a path or an address as the system writes
/// it; a 7.0 one is a URL string: a web address, a <c>file:</c> URL (RFC 8089) or the path of a local file with no
/// leading <c>/</c>, no <c>\</c> and no query or fragment.
/// </summary>
internal static class FilePathConversion
{
    private const string File = "file:";
    private const string FileScheme = File + "//";
    private const string LocalHost = "localhost";
    private const string ThisFolder = "./";
    private const int EscapeLength = 3;

    /// <summary>
    /// Returns the 7.0 URL of a 5.5.1 file reference, which is <paramref name="value"/> itself when it is one already. An
    /// address with a scheme stays, with its escapes. A Windows path with a drive, a <c>\\server\share</c> path and a path
    /// from the root become <c>file:</c> URLs; any other path stays relative. A path is taken literally, so its <c>%</c> is
    /// escaped too, but for the escapes of a separator or a control character (<see cref="IsKeptEscape"/>), which
    /// <see cref="To551"/> leaves in a path. Two digits after a <c>%</c> that stand for no character, as in
    /// <c>100%dead.jpg</c>, are part of the name. A <c>./</c> that only keeps a relative path from looking like an
    /// address or a path with a drive goes, since the escaped colon of a URL does the same.
    /// </summary>
    public static string To70(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        if (AbsoluteTo70(value) is { } url)
        {
            return url;
        }

        var path = value.Replace('\\', '/');
        return EscapePath(NeedsThisFolder(path) ? path[ThisFolder.Length..] : path, escapeColons: true);
    }

    /// <summary>
    /// Returns the path of a 7.0 URL that names a local file, for 5.5.1, or <paramref name="value"/> itself for an address
    /// with another scheme. The escapes of a path become the characters they stand for, but for those of a separator or a
    /// control character (<see cref="IsKeptEscape"/>) and of bytes that are no UTF-8, which stand for none. The latter are
    /// text to <see cref="To70"/>, so a relative path with them comes back with its <c>%</c> escaped. Every form of a
    /// <c>file:</c> URL in RFC 8089 counts as the same: in any case, with no slash before a drive, with one or three, and with the host <c>localhost</c> or none. One that the path
    /// would not give back, such as one with a fragment, stays a URL, which <see cref="To70"/> does not change. A relative
    /// path that would look like an address or a path with a drive gets a <c>./</c>.
    /// </summary>
    public static string To551(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        if (FileAddress(value) is { } address)
        {
            var path = PathOf(address);
            return IsEquivalent(To70(path), FileScheme + address) ? path : value;
        }

        if (AddressStart(value) > 0)
        {
            return value;
        }

        var relative = Unescape(value, StaysIn551);
        return AbsoluteTo70(value) is null && AbsoluteTo70(relative) is not null ? ThisFolder + relative : relative;
    }

    /// <summary>Returns whether a value is an address, a path with a drive or a server, or a path from the root.</summary>
    internal static bool IsAbsolute(string value) => AbsoluteTo70(value) is not null;

    /// <summary>
    /// Returns the path that a <c>file:</c> URL most likely stands for, or null for any other value. Unlike
    /// <see cref="To551"/> it takes what looks like a query or a fragment for a part of the name, and a drive for a drive
    /// also after two slashes, because people put <c>file://</c> before a path as it is.
    /// </summary>
    internal static string? FilePath(string value) =>
        FileAddress(value) is { } address ? PathOf(HasDrive(address) ? "/" + address : address) : null;

    /// <summary>Returns whether a value starts as an address does, <c>file:</c> URLs included.</summary>
    internal static bool IsAddress(string value) => AddressStart(value) > 0 || FileAddress(value) is not null;

    /// <summary>
    /// Returns whether a value has what cannot stand in the URL of a local file: a forbidden character, a query, a
    /// fragment, or a percent sign that starts no escape.
    /// </summary>
    internal static bool HasForbidden(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            if (IsForbidden(value[i])
                || value[i] is '?' or '#' or '[' or ']'
                || (value[i] == '%' && ReadEscape(value.AsSpan(i), out _) == 0))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Replaces every escape by its character, but for bytes that are no UTF-8.</summary>
    internal static string UnescapeAll(string value) => Unescape(value, static character => character is null);

    // The URL of an address, of a path with a drive or a server and of a path from the root, or null for a relative path.
    private static string? AbsoluteTo70(string value)
    {
        if (AddressStart(value) is var start && start > 0)
        {
            return value[start - 1] == ':'
                ? value[..start] + EscapeAddress(value.AsSpan(start), opaque: true)
                : value[..(start - 2)] + "//" + EscapeAddress(value.AsSpan(start), opaque: false);
        }

        var path = value.Replace('\\', '/');
        if (value.StartsWith(File, StringComparison.OrdinalIgnoreCase))
        {
            if (value.Length > File.Length + 1 && path[File.Length] == '/')
            {
                return value[..File.Length] + "//" + EscapeAddress(value.AsSpan(File.Length), opaque: false);
            }

            return HasDrive(path.AsSpan(File.Length)) ? value[..File.Length] + "///" + EscapeAddress(value.AsSpan(File.Length), opaque: false) : null;
        }

        if (HasDrive(path))
        {
            return FileScheme + "/" + EscapePath(path, escapeColons: false);
        }

        if (value.StartsWith(@"\\", StringComparison.Ordinal) && HasServer(path))
        {
            return FileScheme + EscapePath(path[2..], escapeColons: false);
        }

        return path.StartsWith('/') ? FileScheme + EscapePath(path, escapeColons: false) : null;
    }

    private static bool NeedsThisFolder(string path) =>
        path.StartsWith(ThisFolder, StringComparison.Ordinal)
        && path.Length > ThisFolder.Length
        && path[ThisFolder.Length] != '/'
        && AbsoluteTo70(path[ThisFolder.Length..]) is not null;

    // The path of what follows "file://": one with a drive, one from the root, or one on a server.
    private static string PathOf(string address)
    {
        var path = Unescape(address, StaysIn551);
        if (!path.StartsWith('/'))
        {
            return @"\\" + path.Replace('/', '\\');
        }

        return HasDrive(path.AsSpan(1)) ? path[1..].Replace('/', '\\') : path;
    }

    // What follows "file://" in the plainest form of a file: URL, with no host for the local machine, or null for any other value.
    private static string? FileAddress(string value)
    {
        if (!value.StartsWith(File, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (HasDrive(value.AsSpan(File.Length)))
        {
            return "/" + value[File.Length..];
        }

        if (value.Length == File.Length || value[File.Length] != '/')
        {
            return null;
        }

        if (!value.AsSpan(File.Length).StartsWith("//"))
        {
            return value[File.Length..];
        }

        var address = value[FileScheme.Length..];
        return address.StartsWith(LocalHost + "/", StringComparison.OrdinalIgnoreCase) ? address[LocalHost.Length..] : address;
    }

    // The index after the start of an address, or 0: a scheme (RFC 3986) of two characters or more, as one letter is a
    // drive, and two slashes, which a careless writer makes backslashes; or "data:" or "mailto:", which take no slashes.
    private static int AddressStart(string value)
    {
        var colon = value.IndexOf(':', StringComparison.Ordinal);
        if (colon < 2 || !char.IsAsciiLetter(value[0]))
        {
            return 0;
        }

        var scheme = value.AsSpan(0, colon);
        foreach (var c in scheme)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('+' or '-' or '.'))
            {
                return 0;
            }
        }

        if (scheme.Equals("data", StringComparison.OrdinalIgnoreCase) || scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase))
        {
            return colon + 1;
        }

        return value.AsSpan(colon + 1) is ['/' or '\\', '/' or '\\', ..] ? colon + 3 : 0;
    }

    private static bool HasDrive(ReadOnlySpan<char> path) =>
        path.Length > 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '/';

    // Whether the path after "//" starts with a server name that can be the host of a URL. As a host, localhost would make
    // a share of this machine a path from its root.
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

        return server.Length > 0 && !server.Equals(LocalHost, StringComparison.OrdinalIgnoreCase);
    }

    // Escapes what cannot stand in a URL path, and every percent sign but that of a kept escape. A colon in the first
    // segment of a relative path would end a scheme.
    private static string EscapePath(string path, bool escapeColons)
    {
        var result = new StringBuilder(path.Length + 8);
        for (var i = 0; i < path.Length; i++)
        {
            var c = path[i];
            escapeColons &= c != '/';
            if (c == '%')
            {
                // All of the character's escapes at once: one of several stands for nothing.
                var length = Math.Max(1, ReadEscape(path.AsSpan(i), out var character));
                var escapes = path.Substring(i, length);
                result.Append(character is { } known && IsKeptEscape(known) ? escapes : escapes.Replace("%", "%25", StringComparison.Ordinal));
                i += length - 1;
            }
            else if (IsForbidden(c) || c is '?' or '#' or '[' or ']' || (c == ':' && escapeColons))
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
    // What is opaque has no host and no path, so its backslashes are no slashes.
    private static string EscapeAddress(ReadOnlySpan<char> text, bool opaque)
    {
        var result = new StringBuilder(text.Length + 8);
        var inPath = !opaque;
        var inHost = !opaque;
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

    // Whether the two URLs differ only in how they are escaped: in escapes that another form can replace, and in the case
    // of the digits of the others. An escaped '?', '#' or '%' does not mean what the character does.
    private static bool IsEquivalent(string url, string other)
    {
        return string.Equals(Plain(url), Plain(other), StringComparison.Ordinal);

        static string Plain(string url) => Unescape(url, static c => StaysIn551(c) || c is { Value: '?' or '#' or '%' }, upperCase: true);
    }

    /// <summary>
    /// Returns whether an escape stays one in a path, in both directions: that of a slash or a backslash, which would
    /// divide a name, and of a control character, which no line can hold.
    /// </summary>
    private static bool IsKeptEscape(Rune character) => character.Value is '/' or '\\' || Rune.IsControl(character);

    // Whether an escape of a URL stays one in a 5.5.1 path: also that of bytes that are no UTF-8 (null).
    private static bool StaysIn551(Rune? character) => character is not { } known || IsKeptEscape(known);

    // Replaces the escapes by their characters, but for those to keep, which stay as written or get upper-case digits.
    private static string Unescape(string text, Func<Rune?, bool> keep, bool upperCase = false)
    {
        if (!text.Contains('%', StringComparison.Ordinal))
        {
            return text;
        }

        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var length = ReadEscape(text.AsSpan(i), out var character);
            if (length == 0)
            {
                result.Append(text[i]);
                continue;
            }

            if (!keep(character))
            {
                result.Append(character!.Value.ToString());
            }
            else if (upperCase)
            {
                result.Append(text.Substring(i, length).ToUpperInvariant());
            }
            else
            {
                result.Append(text, i, length);
            }

            i += length - 1;
        }

        return result.ToString();
    }

    // The length of the escapes at the start of the text that stand for one character, or that cannot be part of one (the
    // character is null then); 0 when it starts with no escape.
    private static int ReadEscape(ReadOnlySpan<char> text, out Rune? character)
    {
        Span<byte> bytes = stackalloc byte[4];
        var count = 0;
        while (count < bytes.Length
            && text.Length >= (count + 1) * EscapeLength
            && text[count * EscapeLength] == '%'
            && byte.TryParse(text.Slice((count * EscapeLength) + 1, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out bytes[count]))
        {
            count++;
        }

        character = null;
        if (count == 0)
        {
            return 0;
        }

        if (Rune.DecodeFromUtf8(bytes[..count], out var rune, out var consumed) == OperationStatus.Done)
        {
            character = rune;
        }

        return consumed * EscapeLength;
    }

    private static bool IsForbidden(char c) => c is <= ' ' or (>= '\u007F' and <= '\u009F') or '"' or '<' or '>' or '\\' or '^' or '`' or '{' or '|' or '}';

    private static void AppendEscaped(StringBuilder result, char c) => result.Append(Uri.EscapeDataString(c.ToString()));
}
