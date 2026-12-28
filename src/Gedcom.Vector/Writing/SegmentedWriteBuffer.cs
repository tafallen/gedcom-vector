namespace Gedcom.Vector.Writing;

/// <summary>
/// A write-only stream that keeps its bytes in a row of <see cref="MemoryStream"/>s, so that it can hold more than one
/// <see cref="MemoryStream"/> can (about 2 GB). <see cref="WriteTo"/> and
/// <see cref="WriteToAsync"/> copy them out.
/// </summary>
/// <param name="maxSegmentLength">The most bytes in one segment; at least 1.</param>
internal sealed class SegmentedWriteBuffer(int maxSegmentLength) : Stream
{
    /// <summary>The usual segment length, 64 MB.</summary>
    internal const int DefaultSegmentLength = 64 * 1024 * 1024;

    /// <summary>The most bytes handed to the output in one write, 1 MB.</summary>
    internal const int MaxWriteLength = 1024 * 1024;

    private readonly List<MemoryStream> _segments = [];

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Copies everything written to <paramref name="output"/>.</summary>
    /// <param name="output">The target; it is neither flushed nor disposed.</param>
    internal void WriteTo(Stream output)
    {
        foreach (var segment in _segments)
        {
            var bytes = segment.GetBuffer().AsSpan(0, (int)segment.Length);
            while (!bytes.IsEmpty)
            {
                var count = Math.Min(bytes.Length, MaxWriteLength);
                output.Write(bytes[..count]);
                bytes = bytes[count..];
            }
        }
    }

    /// <summary>Copies everything written to <paramref name="output"/> asynchronously; nothing when the token is already cancelled.</summary>
    /// <param name="output">The target; it is neither flushed nor disposed.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    internal async Task WriteToAsync(Stream output, CancellationToken cancellationToken)
    {
        foreach (var segment in _segments)
        {
            var bytes = segment.GetBuffer().AsMemory(0, (int)segment.Length);
            while (!bytes.IsEmpty)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(bytes.Length, MaxWriteLength);
                await output.WriteAsync(bytes[..count], cancellationToken).ConfigureAwait(false);
                bytes = bytes[count..];
            }
        }
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        while (!buffer.IsEmpty)
        {
            if (_segments.Count == 0 || _segments[^1].Length >= maxSegmentLength)
            {
                _segments.Add(new MemoryStream());
            }

            var segment = _segments[^1];
            var count = (int)Math.Min(buffer.Length, maxSegmentLength - segment.Length);
            segment.Write(buffer[..count]);
            buffer = buffer[count..];
        }
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
