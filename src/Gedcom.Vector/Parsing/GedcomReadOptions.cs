namespace Gedcom.Vector.Parsing;

/// <summary>Options for <see cref="GedcomDocumentReader"/>.</summary>
internal sealed class GedcomReadOptions
{
    /// <summary>Gets the maximum number of diagnostics kept before a single truncation entry replaces the rest.</summary>
    public int MaxDiagnostics { get; init; } = 10_000;

    /// <summary>
    /// Gets a value indicating whether the disposition of every input line is recorded, and, when
    /// <see cref="MapModel"/> is set, what the model mapper did with every structure.
    /// </summary>
    public bool RecordLineAccounting { get; init; }

    /// <summary>
    /// Gets a value indicating whether records are mapped into the typed model (the default). When false every level-0
    /// record is kept verbatim as an extension record, as Plan 2's reader did.
    /// </summary>
    public bool MapModel { get; init; } = true;
}
