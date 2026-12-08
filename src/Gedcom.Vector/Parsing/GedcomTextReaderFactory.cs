using System.Text;

namespace Gedcom.Vector.Parsing;

/// <summary>Creates the character reader that the line reader reads from.</summary>
internal static class GedcomTextReaderFactory
{
    /// <summary>
    /// Wraps <paramref name="stream"/> in a reader for the detected encoding. ANSEL is read as Latin-1 characters and
    /// decoded later. Bytes that are not valid UTF-8 are read as Windows-1252, and invalid UTF-16 as U+FFFD; both, and
    /// undefined ANSEL bytes, are recorded in <paramref name="undecodable"/>. The other encodings define every byte.
    /// The stream is left open when the reader is disposed.
    /// </summary>
    public static StreamReader Create(Stream stream, GedcomEncodingResult encoding, UndecodableText? undecodable = null)
    {
        undecodable ??= new UndecodableText();
        var decoder = encoding.IsAnsel ? CountingEncoding.ForAnsel(undecodable) : encoding.Encoding ?? Encoding.UTF8;
        if (decoder is UTF8Encoding or UnicodeEncoding)
        {
            decoder = CountingEncoding.ForUnicode(decoder, undecodable);
        }

        return new StreamReader(stream, decoder, detectEncodingFromByteOrderMarks: false, bufferSize: -1, leaveOpen: true);
    }
}
