using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;

namespace Gedcom.Vector.Conversion;

/// <summary>What a conversion did with one structure.</summary>
public enum ConversionAction
{
    /// <summary>The structure was rewritten in the target version's form.</summary>
    Transformed,

    /// <summary>The structure (or its payload) was dropped.</summary>
    Dropped,

    /// <summary>The structure was kept as an extension with a leading underscore on its tag.</summary>
    KeptAsExtension,
}

/// <summary>
/// One converted or lost structure. It carries the enclosing record's xref, the tag path, the code and a
/// message built from tags only (<see cref="GedcomDiagnosticCode.XrefRenamed"/> also gives the new xref): never a payload
/// value. It is a class without value equality: compare its properties.
/// </summary>
public sealed class ConversionEntry
{
    internal ConversionEntry(string? recordXref, string tagPath, GedcomDiagnosticCode code, string message, ConversionAction action)
    {
        RecordXref = recordXref;
        TagPath = tagPath;
        Code = code;
        Message = message;
        Action = action;
    }

    /// <summary>Gets the enclosing level-0 record's xref, as it was before any renaming, filtered for diagnostics; null when it has none or it is unsafe.</summary>
    public string? RecordXref { get; }

    /// <summary>Gets the dot path of tags from the level-0 record to the structure (<c>?</c> for an unsafe tag).</summary>
    public string TagPath { get; }

    /// <summary>
    /// Gets what happened: one of the 5xxx codes, or <see cref="GedcomDiagnosticCode.HeaderValueRewritten"/> for a
    /// <c>HEAD.SUBM</c> that 5.5.1 requires and the conversion added.
    /// </summary>
    public GedcomDiagnosticCode Code { get; }

    /// <summary>Gets the code's message, naming tags only, or tags and the new xref.</summary>
    public string Message { get; }

    /// <summary>Gets what was done with the structure.</summary>
    public ConversionAction Action { get; }
}

/// <summary>
/// The outcome of one version conversion (<see cref="GedcomVersionConverter.Convert"/>, or a write with
/// <see cref="Writing.GedcomWriteOptions.TargetVersion"/> set): its entries and its diagnostics.
/// </summary>
public sealed class ConversionReport
{
    private readonly List<ConversionEntry> _entries = [];
    private readonly IReadOnlyList<GedcomDiagnostic> _diagnostics;

    /// <summary>Creates an empty report for a conversion from <paramref name="from"/> to <paramref name="to"/>.</summary>
    internal ConversionReport(GedcomSpecVersion from, GedcomSpecVersion to)
    {
        From = from;
        To = to;

        // One read-only view of each list for the report's life: a caller cannot cast it back and change the report.
        Entries = _entries.AsReadOnly();
        _diagnostics = DiagnosticBag.AsReadOnly();
    }

    /// <summary>Gets the version converted from: the source document's <see cref="GedcomDocument.SourceVersion"/>.</summary>
    public GedcomSpecVersion From { get; }

    /// <summary>Gets the version converted to.</summary>
    public GedcomSpecVersion To { get; }

    /// <summary>Gets one entry per converted or lost structure, in the order met. The list cannot be changed.</summary>
    public IReadOnlyList<ConversionEntry> Entries { get; }

    /// <summary>
    /// Gets the diagnostics raised by the conversion's internal write and read of the source, by moving misplaced media
    /// values (<see cref="GedcomDiagnosticCode.MisplacedMediaValue"/>) and by the mapping of the converted structures, in
    /// that order; the internal write's <see cref="GedcomDiagnosticCode.HeaderValueRewritten"/>
    /// is left out, since it is not a conversion (the conversion's own is one of the <see cref="Entries"/>). At most 10,000 Info and Warning diagnostics are kept for the whole
    /// conversion; Errors are always kept. When any were left out, the last one is the only
    /// <see cref="GedcomDiagnosticCode.DiagnosticsTruncated"/> and gives their number. The list cannot be changed.
    /// </summary>
    public IReadOnlyList<GedcomDiagnostic> Diagnostics
    {
        get
        {
            // Reading the items brings the truncation entry at their end up to date.
            _ = DiagnosticBag.Items;
            return _diagnostics;
        }
    }

    /// <summary>
    /// Gets the one collector of every step of the conversion, so that its cap and its truncation entry are the report's.
    /// The internal write's <see cref="GedcomDiagnosticCode.LineLengthExceeded"/> is left out too: the line is read back
    /// whole, so nothing reaches the caller longer than it was.
    /// </summary>
    internal DiagnosticBag DiagnosticBag { get; } = new(
        new GedcomReadOptions().MaxDiagnostics,
        GedcomDiagnosticCode.HeaderValueRewritten,
        GedcomDiagnosticCode.LineLengthExceeded);

    internal void Add(ConversionEntry entry) => _entries.Add(entry);

    internal void Remove(HashSet<ConversionEntry> entries) => _entries.RemoveAll(entries.Contains);
}

/// <summary>The converted document and the report of the conversion.</summary>
/// <remarks>It is a class without value equality: two results are equal only when they are the same object.</remarks>
public sealed class ConversionResult
{
    internal ConversionResult(GedcomDocument document, ConversionReport report)
    {
        Document = document;
        Report = report;
    }

    /// <summary>Gets a new document in the target version; the source document is not changed.</summary>
    public GedcomDocument Document { get; }

    /// <summary>Gets what the conversion did.</summary>
    public ConversionReport Report { get; }
}
