using System.Text;

namespace Gedcom.Vector.Parsing;

/// <summary>What one read found undecodable. Each read has its own instance, so parallel reads share nothing.</summary>
internal sealed class UndecodableText
{
    /// <summary>Gets or sets the number of undecodable sequences so far.</summary>
    public int Count { get; set; }

    /// <summary>
    /// Gets or sets the offset, in the decoded text, of a character on the line of the first undecodable sequence, at or
    /// before that sequence. It is set only when <see cref="Count"/> is above 0.
    /// </summary>
    public long FirstOffset { get; set; }
}

/// <summary>
/// Counts the sequences a decoder cannot decode, and replaces each: byte for byte with its Windows-1252 characters, or
/// as a whole with one U+FFFD. One instance serves one decoder.
/// </summary>
internal sealed class CountingDecoderFallback(UndecodableText undecodable, bool asWindows1252) : DecoderFallback
{
    // An undecodable UTF-8 sequence has at most three bytes.
    public override int MaxCharCount => asWindows1252 ? 3 : 1;

    /// <summary>Gets the index of the first undecodable byte, in the bytes of the decoder call that found it.</summary>
    public int FirstIndex { get; private set; }

    public override DecoderFallbackBuffer CreateFallbackBuffer() => new Buffer(this);

    private void Record(int index)
    {
        if (undecodable.Count++ == 0)
        {
            FirstIndex = index;
        }
    }

    // Created on first use, so a clean read does not load the code page. The five bytes that Windows-1252 leaves
    // undefined become the control characters with their values.
    private static class Windows1252
    {
        internal static readonly char[] Characters = CodePagesEncodingProvider.Instance.GetEncoding(1252)!
            .GetChars([.. Enumerable.Range(0, 256).Select(i => (byte)i)]);
    }

    private sealed class Buffer(CountingDecoderFallback fallback) : DecoderFallbackBuffer
    {
        private readonly char[] _characters = new char[fallback.MaxCharCount];
        private int _length;
        private int _next;

        public override int Remaining => _length - _next;

        private bool AsWindows1252 => _characters.Length > 1;

        public override bool Fallback(byte[] bytesUnknown, int index)
        {
            fallback.Record(index);
            _next = 0;
            if (!AsWindows1252)
            {
                _characters[0] = '�';
                _length = 1;
                return true;
            }

            _length = bytesUnknown.Length;
            for (var i = 0; i < bytesUnknown.Length; i++)
            {
                _characters[i] = Windows1252.Characters[bytesUnknown[i]];
            }

            return true;
        }

        // The decoder takes U+0000 as the end; no replacement character is U+0000.
        public override char GetNextChar() => _next < _length ? _characters[_next++] : '\0';

        public override bool MovePrevious()
        {
            if (_next == 0)
            {
                return false;
            }

            _next--;
            return true;
        }

        public override void Reset()
        {
            _length = 0;
            _next = 0;
        }
    }
}
