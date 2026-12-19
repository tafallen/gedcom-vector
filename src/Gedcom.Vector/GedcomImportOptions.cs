namespace Gedcom.Vector;

/// <summary>
/// Options for configuring the GEDCOM import process.
/// </summary>
public class GedcomImportOptions
{
    /// <summary>
    /// The default configuration section name for these options.
    /// </summary>
    public const string SectionName = "GedcomImport";

    /// <summary>
    /// Gets or sets the maximum allowed size of a GEDCOM file in bytes.
    /// A larger file is not read: the result is a document with no records and one
    /// <see cref="Diagnostics.GedcomDiagnosticCode.FileTooLarge"/> diagnostic.
    /// A file that grows past this size while it is read gives the same result; the read stops at the limit.
    /// </summary>
    /// <remarks>
    /// This limits the GEDCOM text, not the memory its document takes. A file of very short lines can take 30 times its
    /// size or more: 100 MB of them, the default limit, needs over 3 GB. Set a much lower limit for files from
    /// untrusted sources, above all for GEDZIP archives, where an upload of under 1 MB can unpack to that much text.
    /// </remarks>
    public long MaxFileSizeBytes { get; set; } = 100 * 1024 * 1024; // 100 MB

    /// <summary>
    /// Gets or sets the most Info and Warning diagnostics kept for one read; it must be positive. Error diagnostics
    /// and <see cref="Diagnostics.GedcomDiagnosticCode.UndecodableText"/> are never suppressed and do not count.
    /// When anything is suppressed, the last diagnostic is a <see cref="Diagnostics.GedcomDiagnosticCode.DiagnosticsTruncated"/>
    /// entry whose message gives the suppressed count.
    /// </summary>
    /// <remarks>
    /// The cap keeps diagnostics in the order they are raised, so it drops the last ones. Diagnostics found after the
    /// lines are read, such as a duplicate xref, are raised after the diagnostics of the lines and are the first to be
    /// dropped; raise the cap to see them on a file that has many.
    /// </remarks>
    public int MaxDiagnostics { get; set; } = 10_000;

    /// <summary>
    /// Gets or sets when the date, time and age values are checked and their diagnostics raised;
    /// <see cref="GedcomValueChecks.OnAccess"/> by default.
    /// </summary>
    /// <remarks>
    /// Under <see cref="GedcomValueChecks.OnAccess"/> a read parses no date, time or age; the checks run on the first
    /// read of <see cref="Model.GedcomDocument.Diagnostics"/>, which then holds the same list as under
    /// <see cref="GedcomValueChecks.Full"/>, the 2.0.0 behaviour. With Information logging on, the adapter reads that
    /// list for its log line, so the checks run during the parse.
    /// </remarks>
    public GedcomValueChecks ValueChecks { get; set; } = GedcomValueChecks.OnAccess;

    /// <summary>
    /// Gets or sets how many threads read one file; it must be zero or positive. One, the default, reads on the calling
    /// thread only, as 2.0.0 did. Zero uses the processor count for a file of at least the parallel read threshold
    /// (3,000,000 bytes), and a larger number uses at most that many workers for such a file; a smaller file is read on
    /// the calling thread either way. The document is the same whatever the setting.
    /// </summary>
    /// <remarks>
    /// <see cref="IGedcomImportAdapter.ParseParallelAsync"/> reads each of its files with one thread, whatever this is.
    /// </remarks>
    public int MaxDegreeOfParallelism { get; set; } = 1;
}
