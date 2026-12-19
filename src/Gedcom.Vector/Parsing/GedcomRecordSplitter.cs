namespace Gedcom.Vector.Parsing;

/// <summary>
/// A run of whole level-0 records of a file: <see cref="Length"/> bytes from <see cref="Offset"/>, whose first line is
/// line <see cref="FirstLine"/> (1-based) and whose first record is record <see cref="FirstRecordIndex"/> among the
/// level-0 records of the file.
/// </summary>
internal readonly record struct RecordChunk(int Offset, int Length, int FirstLine, int FirstRecordIndex, int RecordCount);

/// <summary>The chunks <see cref="GedcomRecordSplitter.Split"/> found, and whether the file must be read single-threaded.</summary>
internal sealed class SplitResult
{
    public List<RecordChunk> Chunks { get; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether a record that may appear once (<c>HEAD</c>, <c>SUBN</c>, <c>TRLR</c>) appears
    /// again, or a record follows <c>TRLR</c>. The reader's handling of these depends on the whole file, so the caller
    /// reads it single-threaded.
    /// </summary>
    public bool Unsplittable { get; set; }
}

/// <summary>
/// Splits the bytes of a GEDCOM file into chunks of whole level-0 records, for reading in parallel. It looks at bytes
/// only: a record starts at a line whose first byte is <c>0</c> followed by a space. A record the reader would take
/// from a line with leading whitespace or another delimiter is not a split point, which only makes a chunk larger.
/// </summary>
internal static class GedcomRecordSplitter
{
    /// <summary>The size in bytes from which a file is read in parallel; a placeholder until it is set from measurement.</summary>
    internal const int DefaultThresholdBytes = 1_048_576;

    private static ReadOnlySpan<byte> LineBreaks => "\r\n"u8;

    /// <summary>
    /// Splits <c>bytes[start..]</c>, which must begin at a line start whose line number is <paramref name="firstLine"/>, into
    /// about <paramref name="chunkCount"/> chunks of similar size. Lines end at CR, LF or CRLF, as in
    /// <see cref="GedcomLineReader"/>. Bytes before the first level-0 record are not part of a chunk. A <c>HEAD</c> after a
    /// <paramref name="start"/> above zero counts as a second header.
    /// </summary>
    /// <param name="bytes">The file's bytes.</param>
    /// <param name="start">The offset to start at.</param>
    /// <param name="firstLine">The 1-based number of the line at <paramref name="start"/>.</param>
    /// <param name="firstRecordIndex">The index among the level-0 records of the first record found.</param>
    /// <param name="chunkCount">The number of chunks wanted, at least 1.</param>
    /// <returns>The chunks and whether the file is unsplittable.</returns>
    internal static SplitResult Split(ReadOnlySpan<byte> bytes, int start, int firstLine, int firstRecordIndex, int chunkCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkCount, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, bytes.Length);

        var result = new SplitResult();
        long target = Math.Max(1, (bytes.Length - start) / (long)chunkCount);

        int position = start;
        int line = firstLine;
        int recordIndex = firstRecordIndex;
        int headers = 0;
        int submissions = 0;
        int trailers = 0;

        int chunkOffset = -1;
        int chunkLine = 0;
        int chunkFirstRecord = 0;
        int chunkRecords = 0;

        while (position < bytes.Length)
        {
            if (bytes[position] == (byte)'0' && position + 1 < bytes.Length && bytes[position + 1] == (byte)' ')
            {
                if (trailers > 0)
                {
                    result.Unsplittable = true;
                }

                switch (Classify(bytes, position))
                {
                    case RecordTag.Head: headers++; break;
                    case RecordTag.Submission: submissions++; break;
                    case RecordTag.Trailer: trailers++; break;
                }

                if (chunkOffset >= 0 && result.Chunks.Count < chunkCount - 1 && position - chunkOffset >= target)
                {
                    result.Chunks.Add(new RecordChunk(chunkOffset, position - chunkOffset, chunkLine, chunkFirstRecord, chunkRecords));
                    chunkOffset = -1;
                }

                if (chunkOffset < 0)
                {
                    chunkOffset = position;
                    chunkLine = line;
                    chunkFirstRecord = recordIndex;
                    chunkRecords = 0;
                }

                chunkRecords++;
                recordIndex++;
            }

            // To the start of the next line.
            int index = bytes[position..].IndexOfAny(LineBreaks);
            if (index < 0)
            {
                position = bytes.Length;
                break;
            }

            position += index;
            position += bytes[position] == (byte)'\r' && position + 1 < bytes.Length && bytes[position + 1] == (byte)'\n' ? 2 : 1;
            line++;
        }

        if (chunkOffset >= 0)
        {
            result.Chunks.Add(new RecordChunk(chunkOffset, bytes.Length - chunkOffset, chunkLine, chunkFirstRecord, chunkRecords));
        }

        if (headers > (start == 0 ? 1 : 0) || submissions > 1 || trailers > 1)
        {
            result.Unsplittable = true;
        }

        return result;
    }

    private enum RecordTag
    {
        Other,
        Head,
        Submission,
        Trailer,
    }

    // The tag of the level-0 line at position: after "0 ", an xref "@...@" and spaces when there is one.
    private static RecordTag Classify(ReadOnlySpan<byte> bytes, int position)
    {
        var rest = bytes[(position + 2)..];
        if (!rest.IsEmpty && rest[0] == (byte)'@')
        {
            int close = rest[1..].IndexOfAny((byte)'@', (byte)'\r', (byte)'\n');
            if (close < 0 || rest[1 + close] != (byte)'@')
            {
                return RecordTag.Other;
            }

            rest = rest[(close + 2)..].TrimStart((byte)' ');
        }

        int end = rest.IndexOfAny((byte)' ', (byte)'\r', (byte)'\n');
        var tag = end < 0 ? rest : rest[..end];
        if (tag.SequenceEqual("HEAD"u8))
        {
            return RecordTag.Head;
        }

        if (tag.SequenceEqual("SUBN"u8))
        {
            return RecordTag.Submission;
        }

        return tag.SequenceEqual("TRLR"u8) ? RecordTag.Trailer : RecordTag.Other;
    }
}
