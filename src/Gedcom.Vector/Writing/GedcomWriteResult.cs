using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;

namespace Gedcom.Vector.Writing;

/// <summary>The outcome of a <see cref="GedcomDocumentWriter"/> write.</summary>
/// <param name="Diagnostics">
/// The diagnostics the write raised, in the order raised. Each carries the record xref and tag path and no line.
/// </param>
/// <param name="Conversion">The report of the version conversion the write made, or null when the document was written in its own version.</param>
internal sealed record GedcomWriteResult(IReadOnlyList<GedcomDiagnostic> Diagnostics, ConversionReport? Conversion = null);
