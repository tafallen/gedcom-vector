namespace Gedcom.Vector.Writing;

/// <summary>The character encoding of written GEDCOM bytes.</summary>
internal enum GedcomOutputEncoding
{
    /// <summary>UTF-8 without a byte-order mark: the default, and the only encoding GEDCOM 7.0 allows.</summary>
    Utf8,

    /// <summary>UTF-16 little-endian with a byte-order mark (5.5.1 <c>CHAR UNICODE</c>); GEDCOM 5.5.1 only.</summary>
    Utf16,
}

/// <summary>How <see cref="GedcomDocumentWriter"/> writes a document.</summary>
internal sealed class GedcomWriteOptions
{
    /// <summary>
    /// Gets the GEDCOM version to write, or null for the document's <see cref="Model.GedcomDocument.SourceVersion"/>.
    /// Until version conversion exists, any other version throws <see cref="NotSupportedException"/>.
    /// </summary>
    public GedcomSpecVersion? TargetVersion { get; init; }

    /// <summary>Gets the line terminator; CRLF by default.</summary>
    public GedcomLineEnding LineEnding { get; init; } = GedcomLineEnding.CrLf;

    /// <summary>
    /// Gets the longest 5.5.1 line, terminator excluded, before a value is folded with <c>CONC</c>; 255 by default, at
    /// least 32, or 0 for no folding. GEDCOM 7.0 is never folded.
    /// </summary>
    public int MaxLineLength { get; init; } = 255;

    /// <summary>Gets the output encoding; UTF-8 without a byte-order mark by default.</summary>
    public GedcomOutputEncoding Encoding { get; init; } = GedcomOutputEncoding.Utf8;
}
