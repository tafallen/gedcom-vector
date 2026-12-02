using Gedcom.Vector.Diagnostics;

namespace Gedcom.Vector.Writing;

/// <summary>The outcome of a <see cref="GedcomDocumentWriter"/> write.</summary>
/// <param name="Diagnostics">
/// The diagnostics the write raised, in the order raised. Each carries the record xref and tag path and no line.
/// </param>
internal sealed record GedcomWriteResult(IReadOnlyList<GedcomDiagnostic> Diagnostics);
