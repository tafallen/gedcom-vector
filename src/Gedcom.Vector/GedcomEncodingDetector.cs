using System.Text;

namespace Gedcom.Vector;

// DeclaredNonUtf8: the text is decoded as UTF-8, but the header declares something else (a CHAR value the detector does
// not know, or UNICODE in 8-bit text), so version rules that require UTF-8 must still treat it as non-UTF-8.
internal readonly record struct GedcomEncodingResult(Encoding? Encoding, bool IsAnsel, int PreambleLength, bool DeclaredNonUtf8 = false);

/// <summary>
/// Chooses the encoding of a GEDCOM file from its first 4 KB: a byte order mark decides, then UTF-16 text without one
/// (a file starts with <c>0</c> and a space), then the first <c>CHAR</c> line; UTF-8 is the fallback.
/// </summary>
internal static class GedcomEncodingDetector
{
    // The header is at the start of the file and, unless the file is UTF-16, its lines up to CHAR can be read as ASCII
    // whatever encoding CHAR goes on to declare.
    private const int HeaderScanLength = 4096;

    static GedcomEncodingDetector()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static GedcomEncodingResult Detect(Stream stream)
    {
        var buffer = new byte[HeaderScanLength];
        // One Read may return less than the window, which would hide the byte order mark or the CHAR line.
        var readLength = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        stream.Position = 0;
        ReadOnlySpan<byte> header = buffer.AsSpan(0, readLength);

        if (header.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            // Emit-BOM encoding so StreamReader consumes the 3-byte preamble instead of leaving U+FEFF on the first line.
            return new GedcomEncodingResult(new UTF8Encoding(true), false, 3);
        }

        if (header.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return new GedcomEncodingResult(Encoding.Unicode, false, 2);
        }

        if (header.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return new GedcomEncodingResult(Encoding.BigEndianUnicode, false, 2);
        }

        if (header.StartsWith("0\0 \0"u8))
        {
            return new GedcomEncodingResult(Encoding.Unicode, false, 0);
        }

        if (header.StartsWith("\00\0 "u8))
        {
            return new GedcomEncodingResult(Encoding.BigEndianUnicode, false, 0);
        }

        return DeclaredCharacterSet(header) switch
        {
            null or "UTF-8" or "UTF8" or "ASCII" => Utf8(),
            "ANSI" or "WINDOWS-1252" or "WINDOWS1252" or "CP1252" or "CP-1252" => new GedcomEncodingResult(Encoding.GetEncoding(1252), false, 0),
            "LATIN-1" or "LATIN1" or "ISO-8859-1" or "ISO8859-1" => new GedcomEncodingResult(Encoding.Latin1, false, 0),
            "IBMPC" or "CP437" or "IBM DOS" or "MSDOS" => new GedcomEncodingResult(Encoding.GetEncoding(437), false, 0),
            "ANSEL" => new GedcomEncodingResult(null, true, 0),

            // UNICODE ends up here as well: its CHAR line was found in 8-bit text, so the text is not UTF-16.
            _ => Utf8() with { DeclaredNonUtf8 = true },
        };
    }

    private static GedcomEncodingResult Utf8() => new(new UTF8Encoding(false), false, 0);

    // The value of the first line "<digits> CHAR <value>", trimmed and in upper case, or null. Lines end with CR, LF or
    // CRLF; the empty line this scan sees inside a CRLF never matches.
    private static string? DeclaredCharacterSet(ReadOnlySpan<byte> header)
    {
        while (!header.IsEmpty)
        {
            var end = header.IndexOfAny((byte)'\r', (byte)'\n');
            var line = end < 0 ? header : header[..end];
            header = end < 0 ? default : header[(end + 1)..];

            var level = line.IndexOfAnyExceptInRange((byte)'0', (byte)'9');
            if (level > 0 && line[level..].StartsWith(" CHAR "u8) && line.Length > level + " CHAR "u8.Length)
            {
                return Encoding.Latin1.GetString(line[(level + " CHAR "u8.Length)..]).Trim().ToUpperInvariant();
            }
        }

        return null;
    }
}
