namespace Gedcom.Vector.Writing;

/// <summary>The character encoding of written GEDCOM bytes.</summary>
public enum GedcomOutputEncoding
{
    /// <summary>UTF-8 without a byte-order mark: the default, and the only encoding GEDCOM 7.0 allows.</summary>
    Utf8,

    /// <summary>UTF-16 little-endian with a byte-order mark (5.5.1 <c>CHAR UNICODE</c>); GEDCOM 5.5.1 only.</summary>
    Utf16,
}

/// <summary>How a <see cref="Model.GedcomDocument"/> is written as GEDCOM text.</summary>
public sealed class GedcomWriteOptions
{
    /// <summary>
    /// Gets the GEDCOM version to write, or null for the document's <see cref="Model.GedcomDocument.SourceVersion"/>.
    /// A different version converts the document first (see <see cref="Conversion.GedcomVersionConverter"/>) and the
    /// result carries the conversion report in <see cref="GedcomWriteResult.Conversion"/>. A value that is not a
    /// member throws <see cref="ArgumentOutOfRangeException"/> when the document is written.
    /// </summary>
    public GedcomSpecVersion? TargetVersion { get; init; }

    /// <summary>
    /// Gets what to do with structures the target version cannot hold when the document is converted;
    /// <see cref="Conversion.DowngradeStrategy.ReportAndDrop"/> by default. It has no effect without a conversion.
    /// A value that is not a member throws <see cref="ArgumentOutOfRangeException"/> when the document is written.
    /// </summary>
    public Conversion.DowngradeStrategy DowngradeStrategy { get; init; } = Conversion.DowngradeStrategy.ReportAndDrop;

    /// <summary>
    /// Gets the line terminator; CRLF by default. A value that is not a member throws
    /// <see cref="ArgumentOutOfRangeException"/> when the document is written.
    /// </summary>
    public GedcomLineEnding LineEnding { get; init; } = GedcomLineEnding.CrLf;

    /// <summary>
    /// Gets the longest 5.5.1 line, terminator excluded, before a value is folded with <c>CONC</c>; at least 32, or 0 for
    /// no folding. The default, 253, is the most that 5.5.1 allows with CRLF: its limit of 255 characters counts the
    /// terminator. A 5.5.1 write with any other value throws
    /// <see cref="ArgumentOutOfRangeException"/>. GEDCOM 7.0 is never folded, so a 7.0 write ignores it.
    /// </summary>
    public int MaxLineLength { get; init; } = 253;

    /// <summary>
    /// Gets the output encoding; UTF-8 without a byte-order mark by default. UTF-16 with GEDCOM 7.0 throws
    /// <see cref="ArgumentException"/>, and a value that is not a member throws <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public GedcomOutputEncoding Encoding { get; init; } = GedcomOutputEncoding.Utf8;
}
