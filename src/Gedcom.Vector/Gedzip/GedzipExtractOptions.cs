namespace Gedcom.Vector.Gedzip;

/// <summary>
/// The limits for unpacking the media files of a GEDZIP archive. They count the bytes unpacked, whatever the archive
/// declares. The defaults suit a family tree of one's own; set lower ones for archives from untrusted sources.
/// </summary>
public sealed class GedzipExtractOptions
{
    /// <summary>Gets the most bytes of one file; 1 GB by default. A larger file is not kept.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long MaxFileBytes
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    }
    = 1L << 30;

    /// <summary>
    /// Gets the most bytes of all files together; 4 GB by default. A file that would pass it is not kept, and a smaller one
    /// after it can still fit.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long MaxTotalBytes
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    }
    = 4L << 30;

    /// <summary>Gets the most files to unpack; 10,000 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int MaxFiles
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    }
    = 10_000;
}
