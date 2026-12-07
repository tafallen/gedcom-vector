using System.IO.Compression;

namespace Gedcom.Vector.Gedzip;

/// <summary>
/// Reads a zip entry as a seekable stream without holding its content in memory. <see cref="Length"/> is the size the
/// entry declares, which its content need not match. Setting the position does no work; the next read skips forward to
/// it, and a read before the point already reached opens the entry again.
/// </summary>
/// <param name="entry">An entry of an archive opened for reading; the archive must stay open.</param>
internal sealed class ZipEntryStream(ZipArchiveEntry entry) : Stream
{
    private const int SkipBufferLength = 4096;

    private Stream? _content;
    private long _contentPosition;
    private long _position;
    private bool _disposed;

    public override bool CanRead => !_disposed;

    public override bool CanSeek => !_disposed;

    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return entry.Length;
        }
    }

    public override long Position
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _position;
        }

        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _position = value;
        }
    }

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (buffer.IsEmpty || ContentAtPosition() is not { } content)
        {
            return 0;
        }

        var read = content.Read(buffer);
        _contentPosition += read;
        _position = _contentPosition;
        return read;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        var target = offset + origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => Position,
            SeekOrigin.End => Length,
            _ => throw new ArgumentException("Unknown seek origin.", nameof(origin)),
        };
        if (target < 0)
        {
            throw new IOException("Cannot seek to before the start of the stream.");
        }

        Position = target;
        return target;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _disposed = true;
            CloseContent();
        }

        base.Dispose(disposing);
    }

    // Returns the unpacked content at _position, or null when it ends before that.
    private Stream? ContentAtPosition()
    {
        if (_position < _contentPosition)
        {
            CloseContent();
        }

        _content ??= entry.Open();
        if (_position == _contentPosition)
        {
            return _content;
        }

        Span<byte> skipped = stackalloc byte[SkipBufferLength];
        while (_contentPosition < _position)
        {
            var read = _content.Read(skipped[..(int)Math.Min(SkipBufferLength, _position - _contentPosition)]);
            if (read == 0)
            {
                return null;
            }

            _contentPosition += read;
        }

        return _content;
    }

    private void CloseContent()
    {
        _content?.Dispose();
        _content = null;
        _contentPosition = 0;
    }
}
