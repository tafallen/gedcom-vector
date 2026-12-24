namespace Gedcom.Vector.Gedzip;

/// <summary>What became of a media file when an archive was written or unpacked.</summary>
public enum GedzipMediaStatus
{
    /// <summary>The file is in the archive under its path in the document.</summary>
    Packed,

    /// <summary>The file is in the archive under a new name, which the <c>gedcom.ged</c> of the archive uses.</summary>
    Renamed,

    /// <summary>
    /// The file is missing: when packing, <see cref="GedzipMediaOptions.Open"/> gave none; when unpacking, the archive has
    /// none of that name.
    /// </summary>
    NotFound,

    /// <summary>The file was unpacked.</summary>
    Extracted,

    /// <summary>The file was not unpacked, because something with its name is in the target folder already.</summary>
    AlreadyExists,

    /// <summary>
    /// The file was not unpacked, because its path leaves the target folder, is no file name on every system or is
    /// too long for this one.
    /// </summary>
    NameNotAllowed,

    /// <summary>The file was not unpacked, because it passes a limit of <see cref="GedzipExtractOptions"/>.</summary>
    LimitExceeded,

    /// <summary>The file was not unpacked, because the archive holds it damaged or in a form that cannot be read.</summary>
    Corrupt,
}
