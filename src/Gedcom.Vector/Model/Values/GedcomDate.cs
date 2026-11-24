namespace Gedcom.Vector.Model;

/// <summary>A GEDCOM date value (7.0 <c>DATE</c> payload and its <c>TIME</c> and <c>PHRASE</c> substructures), kept as text.</summary>
/// <param name="Raw">The date text exactly as read.</param>
public sealed record GedcomDate(string Raw)
{
    /// <summary>
    /// Gets the date text exactly as read. <c>""</c> means the <c>DATE</c> line had no payload; a writer emits the tag
    /// with no payload.
    /// </summary>
    public string Raw { get; } = Raw ?? throw new ArgumentNullException(nameof(Raw));

    /// <summary>Gets the 7.0 <c>PHRASE</c> substructure, free text describing the date.</summary>
    public string? Phrase { get; init; }

    /// <summary>Gets the 7.0 <c>TIME</c> substructure.</summary>
    public GedcomTime? Time { get; init; }
}
