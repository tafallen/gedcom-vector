using System.Text;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// Decodes for one <see cref="StreamReader"/> and records in an <see cref="UndecodableText"/> how often, and where first,
/// the bytes did not fit the encoding. The framework's own decoder does the decoding, a buffer at a time, so a clean file
/// costs one extra call per buffer. It supports only what a <see cref="StreamReader"/> uses: <see cref="GetDecoder"/>,
/// <see cref="GetMaxCharCount"/> and the preamble.
/// </summary>
internal sealed class CountingEncoding : Encoding
{
    private readonly Encoding _inner;
    private readonly UndecodableText _undecodable;
    private readonly CountingDecoderFallback? _fallback;

    private CountingEncoding(Encoding inner, UndecodableText undecodable, CountingDecoderFallback? fallback)
    {
        _inner = inner;
        _undecodable = undecodable;
        _fallback = fallback;
    }

    private bool IsUtf8 => _inner is UTF8Encoding;

    /// <summary>Reads UTF-8, with invalid bytes read as Windows-1252, or UTF-16, with each invalid unit read as U+FFFD.</summary>
    public static CountingEncoding ForUnicode(Encoding encoding, UndecodableText undecodable)
    {
        var fallback = new CountingDecoderFallback(undecodable, asWindows1252: encoding is UTF8Encoding);
        var inner = (Encoding)encoding.Clone();
        inner.DecoderFallback = fallback;
        return new CountingEncoding(inner, undecodable, fallback);
    }

    /// <summary>Reads ANSEL bytes as Latin-1 characters, for <see cref="AnselDecoder"/> to decode later, and counts the undefined ones.</summary>
    public static CountingEncoding ForAnsel(UndecodableText undecodable) => new(Latin1, undecodable, null);

    public override ReadOnlySpan<byte> Preamble => _inner.Preamble;

    public override byte[] GetPreamble() => _inner.GetPreamble();

    public override Decoder GetDecoder() => new CountingDecoder(this);

    // Every UTF-8 byte gives at most one character, as each invalid byte does, and up to three bytes may be left over
    // from the call before. The framework's own bound would triple the reader's buffer.
    public override int GetMaxCharCount(int byteCount) => IsUtf8 ? checked(byteCount + 3) : _inner.GetMaxCharCount(byteCount);

    public override int GetMaxByteCount(int charCount) => throw new NotSupportedException();

    public override int GetByteCount(char[] chars, int index, int count) => throw new NotSupportedException();

    public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex) => throw new NotSupportedException();

    public override int GetCharCount(byte[] bytes, int index, int count) => throw new NotSupportedException();

    public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex) => throw new NotSupportedException();

    private sealed class CountingDecoder(CountingEncoding encoding) : Decoder
    {
        private readonly Decoder _decoder = encoding._inner.GetDecoder();
        private readonly UndecodableText _undecodable = encoding._undecodable;

        // The bytes and characters of all earlier calls.
        private long _bytes;
        private long _characters;

        public override int GetCharCount(byte[] bytes, int index, int count) => throw new NotSupportedException();

        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex) =>
            GetChars(bytes.AsSpan(byteIndex, byteCount), chars.AsSpan(charIndex), flush: false);

        public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex, bool flush) =>
            GetChars(bytes.AsSpan(byteIndex, byteCount), chars.AsSpan(charIndex), flush);

        public override int GetChars(ReadOnlySpan<byte> bytes, Span<char> chars, bool flush)
        {
            var wasClean = _undecodable.Count == 0;
            var written = _decoder.GetChars(bytes, chars, flush);
            if (encoding._fallback is not { } fallback)
            {
                CountUndefinedAnsel(chars[..written]);
            }
            else if (wasClean && _undecodable.Count > 0)
            {
                // Every two UTF-16 bytes give one character, valid or not.
                _undecodable.FirstOffset = encoding.IsUtf8
                    ? _characters + SameLineOffset(bytes[..Math.Clamp(fallback.FirstIndex, 0, bytes.Length)], chars[..written])
                    : (_bytes + fallback.FirstIndex) / 2;
            }

            _bytes += bytes.Length;
            _characters += written;
            return written;
        }

        // The bytes before the sequence have as many line break characters as the text before it, so skipping that many
        // in the text leads to its line.
        private static int SameLineOffset(ReadOnlySpan<byte> before, ReadOnlySpan<char> text)
        {
            var offset = 0;
            for (var breaks = before.Count((byte)'\n') + before.Count((byte)'\r'); breaks > 0; breaks--)
            {
                offset += text[offset..].IndexOfAny('\r', '\n') + 1;
            }

            return offset;
        }

        private void CountUndefinedAnsel(ReadOnlySpan<char> text)
        {
            for (var i = text.IndexOfAnyExceptInRange('\0', '\u007F'); i >= 0 && i < text.Length; i++)
            {
                if (AnselDecoder.IsUndefined(text[i]) && _undecodable.Count++ == 0)
                {
                    _undecodable.FirstOffset = _characters + i;
                }

                var next = text[(i + 1)..].IndexOfAnyExceptInRange('\0', '\u007F');
                if (next < 0)
                {
                    break;
                }

                i += next;
            }
        }
    }
}
