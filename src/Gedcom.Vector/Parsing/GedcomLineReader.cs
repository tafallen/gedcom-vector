using System.Buffers;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// Splits GEDCOM text into lines without allocating per line. Terminators are <c>\r\n</c>, <c>\n</c> and a lone
/// <c>\r</c>. The reader does not own the stream it was given. A line longer than the maximum line length is
/// returned truncated to that length and the rest of the physical line is discarded without being buffered.
/// </summary>
internal sealed class GedcomLineReader : IDisposable
{
    internal const int DefaultBufferSize = 65536;
    internal const int DefaultMaxLineLength = 1_048_576;
    private const int TextReaderBufferSize = 4096;
    private static readonly char[] LineBreakChars = ['\r', '\n'];

    private readonly TextReader _reader;
    private readonly UndecodableText? _undecodable;
    private readonly int _maxCapacity;
    private readonly int _maxLineLength;
    private readonly int _firstLineNumber = 1;
    private char[] _buffer;
    private int _capacity;
    private int _start;
    private int _end;
    private int _lineNumber;
    private long _charactersRead;
    private bool _endOfInput;
    private bool _disposed;
    private bool _discarding;
    private bool _skipLeadingLf;

    public GedcomLineReader(Stream stream, GedcomEncodingResult encoding)
        : this(stream, encoding, DefaultBufferSize, DefaultMaxLineLength)
    {
    }

    internal GedcomLineReader(Stream stream, GedcomEncodingResult encoding, int initialBufferSize, int maxLineLength = DefaultMaxLineLength)
        : this(stream, encoding, initialBufferSize, maxLineLength, new UndecodableText())
    {
    }

    private GedcomLineReader(Stream stream, GedcomEncodingResult encoding, int initialBufferSize, int maxLineLength, UndecodableText undecodable)
        : this(CreateValidated(stream, encoding, initialBufferSize, maxLineLength, undecodable), initialBufferSize, maxLineLength, undecodable)
    {
    }

    /// <summary>Reads lines from <paramref name="reader"/>, which this instance takes ownership of and disposes.</summary>
    internal GedcomLineReader(TextReader reader)
        : this(Validated(reader), TextReaderBufferSize, DefaultMaxLineLength, null)
    {
    }

    private static TextReader Validated(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader;
    }

    private GedcomLineReader(TextReader reader, int initialBufferSize, int maxLineLength, UndecodableText? undecodable)
    {
        _reader = reader;
        _undecodable = undecodable;
        _maxLineLength = maxLineLength;
        _maxCapacity = maxLineLength + 1;
        _capacity = initialBufferSize;
        _buffer = ArrayPool<char>.Shared.Rent(_capacity);
    }

    // Validates before the StreamReader exists so a bad argument cannot leak it.
    private static StreamReader CreateValidated(Stream stream, GedcomEncodingResult encoding, int initialBufferSize, int maxLineLength, UndecodableText undecodable)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(initialBufferSize, 2);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxLineLength, initialBufferSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxLineLength, Array.MaxLength - 1);
        return GedcomTextReaderFactory.Create(stream, encoding, undecodable);
    }

    /// <summary>
    /// Gets the number of byte sequences decoded so far that are not valid in the encoding. Text is decoded ahead of the
    /// lines returned, so it is final once <see cref="TryReadLine"/> has returned false. Always 0 for ANSEL,
    /// which is decoded later, and for a text reader.
    /// </summary>
    public int UndecodableCount => _undecodable?.Count ?? 0;

    /// <summary>Gets the 1-based line of the first such sequence, or null when none was read.</summary>
    public int? FirstUndecodableLine { get; private set; }

    /// <summary>
    /// Gets the number the first line read is given; 1 by default. A reader of a chunk of a file, built over the chunk's
    /// bytes, numbers its lines as the whole file does.
    /// </summary>
    internal int FirstLineNumber
    {
        get => _firstLineNumber;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _firstLineNumber = value;
            _lineNumber = value - 1;
        }
    }

    /// <summary>True when the line returned by the last <see cref="TryReadLine"/> call was cut at the maximum line length.</summary>
    public bool LastLineTruncated { get; private set; }

    /// <summary>
    /// Reads the next line. <paramref name="line"/> excludes its terminator and is valid only until the next call
    /// to this method or <see cref="Dispose"/>. <paramref name="lineNumber"/> is 1-based. A line longer than the
    /// maximum is returned cut to that length with <see cref="LastLineTruncated"/> set.
    /// </summary>
    /// <returns>False when no lines remain.</returns>
    public bool TryReadLine(out ReadOnlySpan<char> line, out int lineNumber)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        LastLineTruncated = false;

        if (_skipLeadingLf)
        {
            SkipLeadingLf();
        }

        if (_discarding)
        {
            DiscardRestOfLine();
        }

        int scanFrom = _start;
        while (true)
        {
            int index = _buffer.AsSpan(scanFrom, _end - scanFrom).IndexOfAny(LineBreakChars);
            if (index >= 0)
            {
                int position = scanFrom + index;
                int terminatorLength = 1;
                bool needMore = false;
                if (_buffer[position] == '\r')
                {
                    if (position + 1 < _end)
                    {
                        if (_buffer[position + 1] == '\n') terminatorLength = 2;
                    }
                    else if (!_endOfInput)
                    {
                        if (_end - _start >= _maxCapacity)
                        {
                            // The buffer cannot grow to show the next character: take the \r now and swallow a following \n later.
                            _skipLeadingLf = true;
                        }
                        else
                        {
                            // A trailing \r may be the first half of \r\n; wait for the next character.
                            needMore = true;
                        }
                    }
                }

                if (!needMore)
                {
                    line = _buffer.AsSpan(_start, position - _start);
                    _start = position + terminatorLength;
                    lineNumber = ++_lineNumber;
                    return true;
                }

                scanFrom = position;
            }
            else
            {
                scanFrom = _end;
                if (_end - _start > _maxLineLength)
                {
                    // A cut between the two halves of a surrogate pair would leave a lone high surrogate, so the
                    // cut moves back one; the dropped half is discarded with the rest of the line.
                    var cut = _start + _maxLineLength;
                    var keep = char.IsSurrogatePair(_buffer[cut - 1], _buffer[cut]) ? _maxLineLength - 1 : _maxLineLength;
                    line = _buffer.AsSpan(_start, keep);
                    _start += keep;
                    _discarding = true;
                    LastLineTruncated = true;
                    lineNumber = ++_lineNumber;
                    return true;
                }

                if (_endOfInput)
                {
                    if (_start < _end)
                    {
                        line = _buffer.AsSpan(_start, _end - _start);
                        _start = _end;
                        lineNumber = ++_lineNumber;
                        return true;
                    }

                    line = default;
                    lineNumber = 0;
                    return false;
                }
            }

            scanFrom -= Fill();
        }
    }

    private void SkipLeadingLf()
    {
        if (_start == _end && !_endOfInput)
        {
            Fill();
        }

        if (_start < _end && _buffer[_start] == '\n')
        {
            _start++;
        }

        _skipLeadingLf = false;
    }

    // Drops the remainder of an over-long line up to and including its terminator without keeping it.
    private void DiscardRestOfLine()
    {
        while (true)
        {
            int index = _buffer.AsSpan(_start, _end - _start).IndexOfAny(LineBreakChars);
            if (index < 0)
            {
                _start = _end;
                Fill();
                if (_endOfInput)
                {
                    break;
                }

                continue;
            }

            int position = _start + index;
            if (_buffer[position] == '\r' && position + 1 == _end && !_endOfInput)
            {
                _start = position;
                Fill();
                continue;
            }

            int terminatorLength = _buffer[position] == '\r' && position + 1 < _end && _buffer[position + 1] == '\n' ? 2 : 1;
            _start = position + terminatorLength;
            break;
        }

        _discarding = false;
    }

    // Reads more characters, compacting or growing the buffer first. Returns how far unread data moved left.
    private int Fill()
    {
        int shift = _start;
        if (shift > 0)
        {
            Array.Copy(_buffer, _start, _buffer, 0, _end - _start);
            _end -= shift;
            _start = 0;
        }

        if (_end == _capacity)
        {
            int newCapacity = (int)Math.Min((long)_capacity * 2, _maxCapacity);
            char[] bigger = ArrayPool<char>.Shared.Rent(newCapacity);
            Array.Copy(_buffer, bigger, _end);
            ArrayPool<char>.Shared.Return(_buffer);
            _buffer = bigger;
            _capacity = newCapacity;
        }

        int read = _reader.Read(_buffer, _end, _capacity - _end);
        if (read <= 0)
        {
            _endOfInput = true;
        }
        else
        {
            if (_undecodable is { Count: > 0 } && FirstUndecodableLine is null)
            {
                LocateUndecodable(read);
            }

            _end += read;
            _charactersRead += read;
        }

        return shift;
    }

    // Called with the characters just read still beyond _end, when there is undecodable text that has no line yet. It may
    // not be among these characters: the text reader decodes ahead.
    private void LocateUndecodable(int read)
    {
        long offset = _undecodable!.FirstOffset - _charactersRead;
        if (offset >= read)
        {
            return;
        }

        // _start is where the next line starts, or is inside the last line returned while the rest of that is discarded.
        ReadOnlySpan<char> before = _buffer.AsSpan(_start, _end - _start + (int)offset);
        int line = _discarding ? _lineNumber : _lineNumber + 1;
        if (_skipLeadingLf && before.StartsWith('\n'))
        {
            before = before[1..];
        }

        for (int index = before.IndexOfAny(LineBreakChars); index >= 0; index = before.IndexOfAny(LineBreakChars))
        {
            line++;
            before = before[(before[index..].StartsWith("\r\n", StringComparison.Ordinal) ? index + 2 : index + 1)..];
        }

        FirstUndecodableLine = line;
    }

    /// <summary>Disposes the underlying reader (not the stream) and returns the buffer to the pool.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _reader.Dispose();
        ArrayPool<char>.Shared.Return(_buffer);
        _buffer = [];
    }
}
