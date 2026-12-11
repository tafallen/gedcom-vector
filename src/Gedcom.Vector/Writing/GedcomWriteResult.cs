using System.Collections.ObjectModel;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;

namespace Gedcom.Vector.Writing;

/// <summary>The outcome of writing a <see cref="Model.GedcomDocument"/> as GEDCOM text.</summary>
/// <remarks>
/// It is a class without value equality: two results are equal only when they are the same object. The public constructor
/// lets a test fake <see cref="IGedcomExportWriter"/>.
/// </remarks>
public sealed class GedcomWriteResult
{
    /// <summary>Creates a result with a read-only copy of <paramref name="diagnostics"/>.</summary>
    /// <param name="diagnostics">The diagnostics of the write, in the order raised. Later changes to the list are not seen.</param>
    /// <param name="conversion">The report of the conversion the write made, or null for none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="diagnostics"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="diagnostics"/> holds a null item.</exception>
    public GedcomWriteResult(IReadOnlyList<GedcomDiagnostic> diagnostics, ConversionReport? conversion = null)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        Diagnostics = diagnostics.Count == 0 ? [] : new ReadOnlyCollection<GedcomDiagnostic>(Copy(diagnostics));
        Conversion = conversion;
    }

    // Takes over a list that nothing else holds, without copying it.
    private GedcomWriteResult(List<GedcomDiagnostic> owned, ConversionReport? conversion)
    {
        Diagnostics = owned.AsReadOnly();
        Conversion = conversion;
    }

    /// <summary>
    /// Gets the diagnostics the write raised, in the order raised; the list cannot be changed. Each carries the record xref
    /// and tag path and no line. When the document was converted, the conversion's own diagnostics are not here but in
    /// <see cref="ConversionReport.Diagnostics"/> of <see cref="Conversion"/>.
    /// </summary>
    public IReadOnlyList<GedcomDiagnostic> Diagnostics { get; }

    /// <summary>
    /// Gets the report of the version conversion the write made, or null when the document was written in its own version.
    /// </summary>
    public ConversionReport? Conversion { get; }

    private static GedcomDiagnostic[] Copy(IReadOnlyList<GedcomDiagnostic> diagnostics)
    {
        var copy = new GedcomDiagnostic[diagnostics.Count];
        for (var i = 0; i < copy.Length; i++)
        {
            copy[i] = diagnostics[i] ?? throw new ArgumentException("The diagnostics cannot hold a null item.", nameof(diagnostics));
        }

        return copy;
    }

    /// <summary>Creates a result over the writer's own list of diagnostics, which nothing else may change afterwards.</summary>
    internal static GedcomWriteResult Owning(IReadOnlyList<GedcomDiagnostic> diagnostics, ConversionReport? conversion) =>
        diagnostics is List<GedcomDiagnostic> list ? new GedcomWriteResult(list, conversion) : new GedcomWriteResult(diagnostics, conversion);
}
