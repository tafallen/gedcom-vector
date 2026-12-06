using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;

namespace Gedcom.Vector.Writing;

/// <summary>The outcome of writing a <see cref="Model.GedcomDocument"/> as GEDCOM text.</summary>
/// <param name="Diagnostics">
/// The diagnostics the write raised, in the order raised. Each carries the record xref and tag path and no line. When
/// the document was converted, the conversion's own diagnostics are not here but in
/// <see cref="ConversionReport.Diagnostics"/> of <paramref name="Conversion"/>.
/// </param>
/// <param name="Conversion">
/// The report of the version conversion the write made, or null when the document was written in its own version.
/// </param>
public sealed record GedcomWriteResult(IReadOnlyList<GedcomDiagnostic> Diagnostics, ConversionReport? Conversion = null);
