namespace Gedcom.Vector.Parsing;

/// <summary>
/// Reads a seekable stream from its start, up to a number of bytes. A stream that goes on past the limit ends there for
/// the reader, and <see cref="LimitExceeded"/> is set; at most one byte past the limit is read to find out. The limit
/// applies to the position, so bytes read again after seeking back do not count twice. The inner stream is not disposed.
/// </summary>
internal sealed class SizeLimitedStream : Stream
{
    private readonly Stream _inner;
    private readonly long _limit;
    private long _position;

    internal SizeLimitedStream(Stream inner, long limit)
    {
        _inner = inner;
        _limit = limit;
        Position = 0;
    }

    /// <summary>Gets a value indicating whether the stream went on past the limit. Once set, every read returns 0.</summary>
    internal bool LimitExceeded { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => _inner.Length;

    public override long Position
    {
        get => _position;
        set
        {
            _inner.Position = value;
            _position = value;
        }
    }

    public override int Read(Span<byte> buffer) =>
        LimitExceeded ? 0 : Count(_inner.Read(buffer[..Allowed(buffer.Length)]));

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        LimitExceeded ? 0 : Count(await _inner.ReadAsync(buffer[..Allowed(buffer.Length)], cancellationToken).ConfigureAwait(false));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Flush()
    {
    }

    // Up to the limit; at the limit, one byte, to see whether the stream goes on.
    private int Allowed(int requested) => (int)Math.Min(requested, Math.Max(1, _limit - _position));

    private int Count(int read)
    {
        if (read > 0 && _position >= _limit)
        {
            LimitExceeded = true;
            return 0;
        }

        _position += read;
        return read;
    }
}
