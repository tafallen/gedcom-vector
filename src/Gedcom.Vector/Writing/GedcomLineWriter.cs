using System.Buffers;
using System.Globalization;
using System.Text;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;

namespace Gedcom.Vector.Writing;

/// <summary>
/// Writes GEDCOM lines into pooled character chunks: the line, its <c>CONT</c> lines for line breaks, each line value
/// escaped on its own, and (for 5.5.1) <c>CONC</c> folding at a maximum line length. The text is then copied to a
/// string or encoded to a stream chunk by chunk, so no large buffer is allocated; or, after <see cref="StreamTo"/>, each
/// full chunk is encoded to the stream at once and reused. Dispose returns the chunks.
/// </summary>
internal sealed class GedcomLineWriter : IDisposable
{
    internal const int MinFoldLength = 32;

    // The deepest level a line can have; a value at this level cannot be folded, since a CONC line would be below it.
    private const int MaxLevel = 999;
    private const int ByteBufferChars = 4096;

    private readonly GedcomSpecVersion _version;
    private readonly string _terminator;
    private readonly int _maxLineLength;
    private readonly ILineWriterObserver? _observer;
    private readonly List<char[]> _chunks = [];
    private Stack<(GedcomStructure Structure, int Level)>? _stack;
    private char[]? _current;
    private Stream? _sink;
    private Encoder? _encoder;
    private byte[]? _bytes;
    private int _position;

    // The structure WriteStructure is writing a line of, for the observer; null outside it.
    private GedcomStructure? _structure;

    /// <summary>Creates a writer.</summary>
    /// <param name="version">The GEDCOM version whose escaping rules apply.</param>
    /// <param name="ending">The line terminator.</param>
    /// <param name="maxLineLength">The longest line to write by folding with <c>CONC</c>, or 0 for no folding. It is ignored for 7.0.</param>
    /// <param name="observer">Receives tolerated conditions; without one, a pointer flag on text throws.</param>
    public GedcomLineWriter(GedcomSpecVersion version, GedcomLineEnding ending, int maxLineLength, ILineWriterObserver? observer = null)
    {
        if (version == GedcomSpecVersion.Gedcom551 && maxLineLength != 0)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxLineLength, MinFoldLength);
        }

        _version = version;
        _terminator = ending == GedcomLineEnding.CrLf ? "\r\n" : "\n";
        _maxLineLength = version == GedcomSpecVersion.Gedcom551 ? maxLineLength : 0;
        _observer = observer;
    }

    /// <summary>Gets the number of characters written so far.</summary>
    public int Length { get; private set; }

    /// <summary>Gets how many pooled chunks the writer holds (a test check: one while streaming).</summary>
    internal int ChunkCount => _chunks.Count;

    /// <summary>
    /// Writes one line and the continuation lines its value needs. An empty <paramref name="tag"/> writes a placeholder:
    /// <c>level [xref]</c> with the value on unescaped <c>CONC</c> and <c>CONT</c> lines.
    /// </summary>
    /// <param name="level">The line level.</param>
    /// <param name="xref">The cross-reference identifier, or null.</param>
    /// <param name="tag">The tag, or empty for a placeholder.</param>
    /// <param name="value">The value, which may contain line breaks.</param>
    /// <param name="isPointer">True when the value is a pointer, which is neither escaped nor folded.</param>
    public void WriteLine(int level, string? xref, string tag, ReadOnlySpan<char> value, bool isPointer)
    {
        var newline = value.IndexOfAny('\r', '\n');
        var first = newline < 0 ? value : value[..newline];
        var rest = newline < 0 ? default : value[(newline + BreakLength(value, newline))..];
        var placeholder = tag.Length == 0;

        var used = AppendLevel(level);
        if (xref is not null)
        {
            Append(' ');
            Append(xref);
            used += 1 + xref.Length;
        }

        if (!placeholder)
        {
            Append(' ');
            Append(tag);
            used += 1 + tag.Length;
            if (!first.IsEmpty)
            {
                Append(' ');
                WriteText(first, used + 1, isPointer, level + 1);
            }
        }

        EndLine();
        if (placeholder && !first.IsEmpty)
        {
            AppendLevel(level + 1);
            Append(" CONC ");
            Append(first);
            EndLine();
        }

        while (newline >= 0)
        {
            newline = rest.IndexOfAny('\r', '\n');
            var segment = newline < 0 ? rest : rest[..newline];
            var contUsed = AppendLevel(level + 1) + 5;
            Append(" CONT");
            if (!segment.IsEmpty)
            {
                Append(' ');
                if (placeholder)
                {
                    Append(segment);
                }
                else
                {
                    WriteText(segment, contUsed + 1, isPointer: false, level + 1);
                }
            }

            EndLine();
            rest = newline < 0 ? default : rest[(newline + BreakLength(rest, newline))..];
        }
    }

    /// <summary>
    /// Writes <paramref name="structure"/> and its substructures, the first line at <paramref name="level"/>.
    /// </summary>
    /// <param name="structure">The structure.</param>
    /// <param name="level">The level of the first line.</param>
    /// <exception cref="InvalidOperationException">
    /// A structure cannot be written (a level above 999, a line break in a value at level 999, a bad tag or xref), or,
    /// without an observer, has its pointer flag on a value that is not a pointer. The message names the tag path, never
    /// a value.
    /// </exception>
    public void WriteStructure(GedcomStructure structure, int level)
    {
        var stack = _stack ??= new Stack<(GedcomStructure, int)>();
        stack.Clear();
        stack.Push((structure, level));
        while (stack.Count > 0)
        {
            var (node, nodeLevel) = stack.Pop();
            if (!node.IsWritable(nodeLevel))
            {
                throw new InvalidOperationException(
                    "The structure at " + new StructurePathFinder(structure).Find(node) + " cannot be written as GEDCOM text: its level is above 999, it is at level 999 with a line break in its value or with a value but no tag (either needs a line at level 1000), its xref is empty or does not start with @, its tag starts with @ without an xref, its tag has a space or a line break, its xref has a line break or a space where GEDCOM 5.5.1 allows none, or its xref has a space and its tag could be a word of a text.");
            }

            if (node.Xref is { } xref && _version == GedcomSpecVersion.Gedcom70 && !GedcomValueCodec.IsRecordXref70(xref))
            {
                _observer?.InvalidXref(node);
            }

            var isPointer = node.ValueIsPointer;
            if (isPointer && node.Value is { Length: > 0 } value && !GedcomValueCodec.IsXref70(value))
            {
                if (GedcomValueCodec.IsPointer(value, _version))
                {
                    if (_version == GedcomSpecVersion.Gedcom70)
                    {
                        _observer?.InvalidXref(node);
                    }
                }
                else if (_observer is null)
                {
                    throw new InvalidOperationException(
                        "The structure at " + new StructurePathFinder(structure).Find(node) + " has its pointer flag set, but its value is not a pointer.");
                }
                else
                {
                    _observer.PointerFlagOnText(node);
                    isPointer = false;
                }
            }

            _structure = node;
            try
            {
                WriteLine(nodeLevel, node.Xref, node.Tag, node.Value.AsSpan(), isPointer);
            }
            finally
            {
                _structure = null;
            }

            var children = node.ChildSpan;
            for (var i = children.Length - 1; i >= 0; i--)
            {
                if (children[i] is not { } child)
                {
                    throw new InvalidOperationException(
                        "GedcomStructure.Children has a null entry at index " + i.ToString(CultureInfo.InvariantCulture) + ", at " + new StructurePathFinder(structure).Find(node) + ".");
                }

                stack.Push((child, nodeLevel + 1));
            }
        }

        stack.Clear();
    }

    /// <summary>Copies everything written to <paramref name="destination"/>, which must be at least <see cref="Length"/> long.</summary>
    /// <param name="destination">The target.</param>
    public void CopyTo(Span<char> destination)
    {
        ThrowIfStreaming();
        var offset = 0;
        for (var i = 0; i < _chunks.Count; i++)
        {
            var count = i == _chunks.Count - 1 ? _position : CharChunkPool.ChunkSize;
            _chunks[i].AsSpan(0, count).CopyTo(destination[offset..]);
            offset += count;
        }
    }

    /// <summary>
    /// Encodes everything written to <paramref name="stream"/>, chunk by chunk through a pooled byte buffer. No byte-order
    /// mark is written; that is the caller's choice.
    /// </summary>
    /// <param name="stream">The target.</param>
    /// <param name="encoding">The encoding.</param>
    public void WriteTo(Stream stream, Encoding encoding)
    {
        ThrowIfStreaming();
        var encoder = encoding.GetEncoder();
        var buffer = ArrayPool<byte>.Shared.Rent(encoding.GetMaxByteCount(ByteBufferChars));
        try
        {
            for (var i = 0; i < _chunks.Count; i++)
            {
                var count = i == _chunks.Count - 1 ? _position : CharChunkPool.ChunkSize;
                Encode(_chunks[i].AsSpan(0, count), stream, encoder, buffer, flush: false);
            }

            Encode(default, stream, encoder, buffer, flush: true);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// From now on, encodes each chunk to <paramref name="stream"/> as soon as it is full and reuses it, so the writer
    /// holds one chunk however much is written. Call before anything is written, and <see cref="Flush"/> at the end.
    /// <see cref="CopyTo"/> and <see cref="WriteTo"/> are then unavailable. No byte-order mark is written.
    /// </summary>
    /// <param name="stream">The target.</param>
    /// <param name="encoding">The encoding.</param>
    public void StreamTo(Stream stream, Encoding encoding)
    {
        if (Length > 0 || _sink is not null)
        {
            throw new InvalidOperationException("Streaming must be set up once, before anything is written.");
        }

        _sink = stream;
        _encoder = encoding.GetEncoder();
        _bytes = ArrayPool<byte>.Shared.Rent(encoding.GetMaxByteCount(ByteBufferChars));
    }

    /// <summary>Encodes what the current chunk holds to the stream set by <see cref="StreamTo"/> and ends the encoding.</summary>
    public void Flush()
    {
        if (_sink is null)
        {
            throw new InvalidOperationException("Flush is for a writer that streams; call StreamTo first.");
        }

        Encode(_current is null ? default : _current.AsSpan(0, _position), _sink, _encoder!, _bytes!, flush: true);
        _position = 0;
    }

    // Encodes text in parts that fit the byte buffer, writing each part to the stream.
    private static void Encode(ReadOnlySpan<char> text, Stream stream, Encoder encoder, byte[] buffer, bool flush)
    {
        do
        {
            var part = text[..Math.Min(ByteBufferChars, text.Length)];
            text = text[part.Length..];
            var bytes = encoder.GetBytes(part, buffer, flush && text.IsEmpty);
            if (bytes > 0)
            {
                stream.Write(buffer, 0, bytes);
            }
        }
        while (!text.IsEmpty);
    }

    private void ThrowIfStreaming()
    {
        if (_sink is not null)
        {
            throw new InvalidOperationException("A streaming writer has already sent its text to the stream.");
        }
    }

    /// <summary>Returns the chunks to the pool and empties the writer.</summary>
    public void Dispose()
    {
        foreach (var chunk in _chunks)
        {
            CharChunkPool.Return(chunk);
        }

        _chunks.Clear();
        _current = null;
        _position = 0;
        Length = 0;
        if (_bytes is not null)
        {
            ArrayPool<byte>.Shared.Return(_bytes);
            _bytes = null;
        }

        _sink = null;
        _encoder = null;
    }

    // Writes one line value (the first line or a CONT segment), escaped, folded with CONC lines where needed. A line
    // at level 999 is written whole: a CONC line would need level 1000.
    private void WriteText(ReadOnlySpan<char> text, int used, bool isPointer, int continuationLevel)
    {
        var fold = _maxLineLength > 0 && !isPointer;
        if (fold && continuationLevel > MaxLevel)
        {
            fold = false;
            if (text.Length + (GedcomValueCodec.NeedsEscape(text, isPointer, _version) ? 1 : 0) > _maxLineLength - used)
            {
                _observer?.LineLengthExceeded(_structure);
            }
        }

        while (true)
        {
            var take = text.Length;
            if (fold)
            {
                var wholeEscape = GedcomValueCodec.NeedsEscape(text, isPointer, _version);
                if (text.Length + (wholeEscape ? 1 : 0) > _maxLineLength - used)
                {
                    // The escape depends on the piece actually taken (a cut inside "@@#" changes it), so a character is
                    // held back for it only when the piece needs one: a 5.5.1 "@#" piece is written unescaped.
                    var room = _maxLineLength - used;
                    var at = FindFold(text, room);
                    if (at > 0 && GedcomValueCodec.NeedsEscape(text[..at], isPointer, _version))
                    {
                        at = FindFold(text, room - 1);
                    }

                    if (at < 0 || at + (GedcomValueCodec.NeedsEscape(text[..at], isPointer, _version) ? 1 : 0) > room)
                    {
                        _observer?.LineLengthExceeded(_structure);
                    }

                    take = at < 0 ? text.Length : at;
                }
            }

            if (GedcomValueCodec.NeedsEscape(text[..take], isPointer, _version))
            {
                Append('@');
            }

            Append(text[..take]);
            if (take == text.Length)
            {
                return;
            }

            text = text[take..];
            EndLine();
            used = AppendLevel(continuationLevel) + 6;
            Append(" CONC ");
        }
    }

    // The split nearest the limit: a position where both neighbours are non-space and no surrogate pair is cut. Looks
    // back from the limit first, then forward when the line cannot be kept within it. Returns -1 when none exists.
    private static int FindFold(ReadOnlySpan<char> text, int budget)
    {
        for (var i = Math.Min(budget, text.Length - 1); i >= 1; i--)
        {
            if (CanSplit(text, i))
            {
                return i;
            }
        }

        for (var i = Math.Max(budget + 1, 1); i < text.Length; i++)
        {
            if (CanSplit(text, i))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool CanSplit(ReadOnlySpan<char> text, int i) =>
        text[i - 1] != ' ' && text[i] != ' ' && !(char.IsHighSurrogate(text[i - 1]) && char.IsLowSurrogate(text[i]));

    private static int BreakLength(ReadOnlySpan<char> text, int index) =>
        text[index] == '\r' && index + 1 < text.Length && text[index + 1] == '\n' ? 2 : 1;

    // Writes the level digits and returns how many characters that was.
    private int AppendLevel(int level)
    {
        var digits = 1;
        if (level >= 100)
        {
            Append((char)('0' + (level / 100)));
            digits++;
        }

        if (level >= 10)
        {
            Append((char)('0' + (level / 10 % 10)));
            digits++;
        }

        Append((char)('0' + (level % 10)));
        return digits;
    }

    private void EndLine() => Append(_terminator);

    private void Append(char c)
    {
        var chunk = _current;
        if (chunk is null || _position == CharChunkPool.ChunkSize)
        {
            chunk = NextChunk();
        }

        chunk[_position++] = c;
        Length++;
    }

    private void Append(ReadOnlySpan<char> text)
    {
        while (!text.IsEmpty)
        {
            var chunk = _current;
            if (chunk is null || _position == CharChunkPool.ChunkSize)
            {
                chunk = NextChunk();
            }

            var count = Math.Min(text.Length, CharChunkPool.ChunkSize - _position);
            text[..count].CopyTo(chunk.AsSpan(_position));
            _position += count;
            Length += count;
            text = text[count..];
        }
    }

    private char[] NextChunk()
    {
        if (_sink is not null && _current is not null)
        {
            // Streaming: the full chunk goes to the stream and is reused.
            Encode(_current, _sink, _encoder!, _bytes!, flush: false);
            _position = 0;
            return _current;
        }

        var chunk = CharChunkPool.Rent();
        _chunks.Add(chunk);
        _current = chunk;
        _position = 0;
        return chunk;
    }
}
