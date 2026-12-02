using System.Buffers;
using System.Text;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;

namespace Gedcom.Vector.Writing;

/// <summary>
/// Writes GEDCOM lines into pooled character chunks: the line, its <c>CONT</c> lines for line breaks, each line value
/// escaped on its own, and (for 5.5.1) <c>CONC</c> folding at a maximum line length. The text is then copied to a
/// string or encoded to a stream chunk by chunk, so no large buffer is allocated. Dispose returns the chunks.
/// </summary>
internal sealed class GedcomLineWriter : IDisposable
{
    private const int MinFoldLength = 32;
    private const int ByteBufferChars = 4096;

    private readonly GedcomSpecVersion _version;
    private readonly string _terminator;
    private readonly int _maxLineLength;
    private readonly ILineWriterObserver? _observer;
    private readonly List<char[]> _chunks = [];
    private Stack<(GedcomStructure Structure, int Level)>? _stack;
    private char[]? _current;
    private int _position;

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
    /// A structure cannot be written (a level above 999, a bad tag or xref), or, without an observer, has its pointer
    /// flag on a value that is not a pointer. The message names the tag path, never a value.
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
                    "The structure at " + GedcomStructure.FindPath(structure, node) + " cannot be written as GEDCOM text: its level is above 999, its xref is empty or does not start with @, its tag starts with @ without an xref, or its tag or xref has a space or a line break.");
            }

            var isPointer = node.ValueIsPointer;
            if (isPointer && node.Value is { Length: > 0 } value && !GedcomValueCodec.IsPointer(value))
            {
                if (_observer is null)
                {
                    throw new InvalidOperationException(
                        "The structure at " + GedcomStructure.FindPath(structure, node) + " has its pointer flag set, but its value is not a pointer.");
                }

                _observer.PointerFlagOnText(node);
                isPointer = false;
            }

            WriteLine(nodeLevel, node.Xref, node.Tag, node.Value.AsSpan(), isPointer);
            var children = node.ChildrenOrNull;
            if (children is not null)
            {
                for (var i = children.Count - 1; i >= 0; i--)
                {
                    stack.Push((children[i], nodeLevel + 1));
                }
            }
        }

        stack.Clear();
    }

    /// <summary>Copies everything written to <paramref name="destination"/>, which must be at least <see cref="Length"/> long.</summary>
    /// <param name="destination">The target.</param>
    public void CopyTo(Span<char> destination)
    {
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
        var encoder = encoding.GetEncoder();
        var buffer = ArrayPool<byte>.Shared.Rent(encoding.GetMaxByteCount(ByteBufferChars));
        try
        {
            for (var i = 0; i < _chunks.Count; i++)
            {
                var count = i == _chunks.Count - 1 ? _position : CharChunkPool.ChunkSize;
                for (var start = 0; start < count; start += ByteBufferChars)
                {
                    var part = _chunks[i].AsSpan(start, Math.Min(ByteBufferChars, count - start));
                    var bytes = encoder.GetBytes(part, buffer, flush: false);
                    stream.Write(buffer, 0, bytes);
                }
            }

            var tail = encoder.GetBytes(default, buffer, flush: true);
            if (tail > 0)
            {
                stream.Write(buffer, 0, tail);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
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
    }

    // Writes one line value (the first line or a CONT segment), escaped, folded with CONC lines where needed.
    private void WriteText(ReadOnlySpan<char> text, int used, bool isPointer, int continuationLevel)
    {
        var fold = _maxLineLength > 0 && !isPointer;
        while (true)
        {
            var take = text.Length;
            if (fold)
            {
                var wholeEscape = GedcomValueCodec.NeedsEscape(text, isPointer, _version);
                if (text.Length + (wholeEscape ? 1 : 0) > _maxLineLength - used)
                {
                    // The escape depends on the piece actually taken (a cut inside "@@#" changes it), so a text that
                    // starts with "@" reserves a character for it.
                    var budget = _maxLineLength - used - (text[0] == '@' ? 1 : 0);
                    var at = FindFold(text, budget);
                    if (at < 0 || at > budget)
                    {
                        _observer?.LineLengthExceeded();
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
        var chunk = CharChunkPool.Rent();
        _chunks.Add(chunk);
        _current = chunk;
        _position = 0;
        return chunk;
    }
}
