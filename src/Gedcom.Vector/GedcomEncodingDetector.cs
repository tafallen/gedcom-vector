using System.Text;
using Gedcom.Vector.Parsing;

namespace Gedcom.Vector;

// DeclaredNonUtf8: the text is decoded as UTF-8, but the header declares something else (a CHAR value the detector does
// not know, or UNICODE in 8-bit text), so version rules that require UTF-8 must still treat it as non-UTF-8.
internal readonly record struct GedcomEncodingResult(Encoding? Encoding, bool IsAnsel, int PreambleLength, bool DeclaredNonUtf8 = false);

/// <summary>
/// Chooses the encoding of a GEDCOM file from its start: a byte order mark decides, then UTF-16 text without one (a file
/// starts with <c>0</c> and a space), then the encoding the caller named, if any, then the header's <c>CHAR</c> line;
/// UTF-8 is the fallback. The first 4 KB are read, and up to 64 KB when the header is longer.
/// </summary>
internal static class GedcomEncodingDetector
{
    /// <summary>What <see cref="TryResolve"/> accepts, as the end of an error message.</summary>
    public const string AcceptedNames = "ANSEL, UTF-8 or the .NET name of an encoding with one byte per character, such as windows-1250.";

    // The header is at the start of the file and, unless the file is UTF-16, its lines up to CHAR can be read as ASCII
    // whatever encoding CHAR goes on to declare.
    private const int HeaderScanLength = 4096;
    private const int MaxHeaderScanLength = 65536;
    private const int HeaderScanGrowth = 4;

    static GedcomEncodingDetector()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>
    /// Finds the encoding a caller names: <c>ANSEL</c>, UTF-8 or the .NET name of an encoding with one byte per character
    /// that includes ASCII and has a character for every byte. Case and surrounding spaces do not matter.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="named">The encoding, or null when the name is refused or, being null or blank, names none.</param>
    /// <returns>False when the name is refused.</returns>
    public static bool TryResolve(string? name, out GedcomEncodingResult? named)
    {
        named = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return true;
        }

        name = name.Trim();
        if (name.Equals("ANSEL", StringComparison.OrdinalIgnoreCase))
        {
            named = new GedcomEncodingResult(null, true, 0);
            return true;
        }

        try
        {
            var encoding = Encoding.GetEncoding(name);
            if (encoding is UTF8Encoding)
            {
                named = Utf8();
            }
            else if (encoding.IsSingleByte && HasACharacterForEveryByte(name))
            {
                named = new GedcomEncodingResult(encoding, false, 0);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            // Not a name .NET knows, or one it no longer supports (UTF-7).
        }

        return named is not null;
    }

    // Whether every byte decodes to one character, the first 128 to ASCII. EBCDIC fails this, and US-ASCII, which would
    // lose every accented letter without a diagnostic. An encoding that throws for a byte throws ArgumentException.
    private static bool HasACharacterForEveryByte(string name)
    {
        var bytes = new byte[256];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)i;
        }

        var text = Encoding.GetEncoding(name, EncoderFallback.ReplacementFallback, DecoderFallback.ExceptionFallback).GetString(bytes);
        if (text.Length != bytes.Length || text.Contains('\uFFFD'))
        {
            return false;
        }

        for (var i = 0; i < 128; i++)
        {
            if (text[i] != i)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reads the start of <paramref name="stream"/>, which must be at its start, and sets it back there.</summary>
    public static GedcomEncodingResult Detect(Stream stream) => Detect(stream, null);

    /// <summary>
    /// Reads the start of <paramref name="stream"/>, which must be at its start, and sets it back there.
    /// <paramref name="named"/> wins over the header, but not over a byte order mark or UTF-16 text.
    /// </summary>
    public static GedcomEncodingResult Detect(Stream stream, GedcomEncodingResult? named)
    {
        var result = DetectFromStart(stream, named);
        stream.Position = 0;
        return result;
    }

    private static GedcomEncodingResult DetectFromStart(Stream stream, GedcomEncodingResult? named)
    {
        var buffer = new byte[HeaderScanLength];
        // One Read may return less than the window, which would hide the byte order mark or the CHAR line.
        var readLength = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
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

        return named ?? DeclaredCharacterSet(stream, buffer, readLength) switch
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

    // The value of the header's CHAR line, trimmed and in upper case, or null. The scan starts again with a larger buffer
    // while the buffer is full and the header goes on.
    private static string? DeclaredCharacterSet(Stream stream, byte[] buffer, int readLength)
    {
        while (true)
        {
            var endOfFile = readLength < buffer.Length;
            if (TryScanHeader(buffer.AsSpan(0, readLength), endOfFile, out var value) || endOfFile || buffer.Length >= MaxHeaderScanLength)
            {
                return value;
            }

            Array.Resize(ref buffer, buffer.Length * HeaderScanGrowth);
            readLength += stream.ReadAtLeast(buffer.AsSpan(readLength), buffer.Length - readLength, throwOnEndOfStream: false);
        }
    }

    // Looks for the first level-1 CHAR line with a value and no xref. It must be in HEAD, which must be the first record
    // with a tag, or before any level-0 line, in a file that lost its "0 HEAD". Returns true when the answer is final: the
    // line was found (value is set) or the header ended. Lines end with CR, LF or CRLF; the empty line this scan sees
    // inside a CRLF is blank. A last line without an end may be cut, so it counts only at the end of the file.
    private static bool TryScanHeader(ReadOnlySpan<byte> bytes, bool endOfFile, out string? value)
    {
        value = null;
        var inHeader = false;
        var inTaglessRecord = false;
        var rest = Encoding.Latin1.GetString(bytes).AsSpan();
        while (!rest.IsEmpty)
        {
            var end = rest.IndexOfAny('\r', '\n');
            if (end < 0 && !endOfFile)
            {
                return false;
            }

            var line = GedcomLineTokenizer.Tokenize(end < 0 ? rest : rest[..end]);
            rest = end < 0 ? default : rest[(end + 1)..];
            if (line.Kind is GedcomLineKind.Blank or GedcomLineKind.NoLevel)
            {
                continue;
            }

            if (line.Level == 0)
            {
                inTaglessRecord = line.Kind == GedcomLineKind.NoTag;
                if (inHeader || !(inTaglessRecord || line.Tag.SequenceEqual("HEAD")))
                {
                    return true;
                }

                inHeader = !inTaglessRecord;
            }
            else if (line.Level == 1 && !inTaglessRecord && line.HasValue && line.Xref.IsEmpty && line.Tag.SequenceEqual("CHAR"))
            {
                value = line.Value.Trim().ToString().ToUpperInvariant();
                return true;
            }
        }

        return false;
    }
}
