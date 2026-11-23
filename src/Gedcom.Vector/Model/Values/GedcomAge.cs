namespace Gedcom.Vector.Model;

/// <summary>A GEDCOM age value (the <c>AGE</c> payload and its <c>PHRASE</c> substructure), kept as text.</summary>
/// <param name="Raw">The age text exactly as read.</param>
public sealed record GedcomAge(string Raw)
{
    /// <summary>Gets the age text exactly as read.</summary>
    public string Raw { get; } = Raw ?? throw new ArgumentNullException(nameof(Raw));

    /// <summary>Gets the 7.0 <c>PHRASE</c> substructure, free text describing the age.</summary>
    public string? Phrase { get; init; }
}
