namespace Gedcom.Vector.Model;

/// <summary>A GEDCOM time value (the <c>TIME</c> payload), kept as text.</summary>
/// <param name="Raw">The time text exactly as read.</param>
public sealed record GedcomTime(string Raw)
{
    /// <summary>
    /// Gets the time text exactly as read. <c>""</c> means the <c>TIME</c> line had no payload; a writer emits the tag
    /// with no payload.
    /// </summary>
    public string Raw { get; } = Raw ?? throw new ArgumentNullException(nameof(Raw));
}
