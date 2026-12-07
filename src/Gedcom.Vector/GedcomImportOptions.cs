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
    public long MaxFileSizeBytes { get; set; } = 100 * 1024 * 1024; // 100 MB

    /// <summary>
    /// Gets or sets the most Info and Warning diagnostics kept for one read; it must be positive. Error diagnostics are
    /// never suppressed. When anything is suppressed, the last diagnostic is a <see cref="Diagnostics.GedcomDiagnosticCode.DiagnosticsTruncated"/>
    /// entry whose message gives the suppressed count.
    /// </summary>
    public int MaxDiagnostics { get; set; } = 10_000;
}
