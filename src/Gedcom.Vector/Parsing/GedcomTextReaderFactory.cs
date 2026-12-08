using System.Text;

namespace Gedcom.Vector.Parsing;

/// <summary>Creates the character reader that the line reader reads from.</summary>
internal static class GedcomTextReaderFactory
{
    /// <summary>
    /// Wraps <paramref name="stream"/> in a reader for the detected encoding. ANSEL is read as Latin-1 characters and
    /// decoded later. Bytes that are not valid UTF-8 are read as Windows-1252, and invalid UTF-16 as U+FFFD; both are
    /// recorded in <paramref name="undecodable"/>. The other encodings have a character for every byte. The stream is
    /// left open when the reader is disposed.
    /// </summary>
    public static StreamReader Create(Stream stream, GedcomEncodingResult encoding, UndecodableText? undecodable = null)
    {
        var decoder = encoding.IsAnsel ? Encoding.Latin1 : encoding.Encoding ?? Encoding.UTF8;
        if (decoder is UTF8Encoding or UnicodeEncoding)
        {
            decoder = new CountingEncoding(decoder, undecodable ?? new UndecodableText());
        }

        return new StreamReader(stream, decoder, detectEncodingFromByteOrderMarks: false, bufferSize: -1, leaveOpen: true);
    }
}
