using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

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
/// value.
/// </summary>
/// <param name="RecordXref">The enclosing level-0 record's xref, as it was before any renaming, filtered for diagnostics; null when it has none or it is unsafe.</param>
/// <param name="TagPath">The dot path of tags from the level-0 record to the structure (<c>?</c> for an unsafe tag).</param>
/// <param name="Code">What happened, one of the 5xxx codes.</param>
/// <param name="Message">The code's message, naming tags only, or tags and the new xref.</param>
/// <param name="Action">What was done with the structure.</param>
public sealed record ConversionEntry(string? RecordXref, string TagPath, GedcomDiagnosticCode Code, string Message, ConversionAction Action);

/// <summary>
/// The outcome of one version conversion (<see cref="GedcomVersionConverter.Convert"/>, or a write with
/// <see cref="Writing.GedcomWriteOptions.TargetVersion"/> set): its entries and its diagnostics.
/// </summary>
public sealed class ConversionReport
{
    private readonly List<ConversionEntry> _entries = [];
    private readonly List<GedcomDiagnostic> _diagnostics = [];

    /// <summary>Creates an empty report for a conversion from <paramref name="from"/> to <paramref name="to"/>.</summary>
    internal ConversionReport(GedcomSpecVersion from, GedcomSpecVersion to)
    {
        From = from;
        To = to;
    }

    /// <summary>Gets the version converted from: the source document's <see cref="GedcomDocument.SourceVersion"/>.</summary>
    public GedcomSpecVersion From { get; }

    /// <summary>Gets the version converted to.</summary>
    public GedcomSpecVersion To { get; }

    /// <summary>Gets one entry per converted or lost structure, in the order met.</summary>
    public IReadOnlyList<ConversionEntry> Entries => _entries;

    /// <summary>
    /// Gets the diagnostics raised by the conversion's internal write and read of the source, by moving misplaced media
    /// values (<see cref="GedcomDiagnosticCode.MisplacedMediaValue"/>) and by the mapping of the converted structures, in
    /// that order; the internal write's <see cref="GedcomDiagnosticCode.HeaderValueRewritten"/>
    /// is left out, since it is not a conversion.
    /// </summary>
    public IReadOnlyList<GedcomDiagnostic> Diagnostics => _diagnostics;

    internal void Add(ConversionEntry entry) => _entries.Add(entry);

    internal void AddDiagnostics(IEnumerable<GedcomDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Code != GedcomDiagnosticCode.HeaderValueRewritten)
            {
                _diagnostics.Add(diagnostic);
            }
        }
    }
}

/// <summary>The converted document and the report of the conversion.</summary>
/// <param name="Document">A new document in the target version; the source document is not changed.</param>
/// <param name="Report">What the conversion did.</param>
public sealed record ConversionResult(GedcomDocument Document, ConversionReport Report);
