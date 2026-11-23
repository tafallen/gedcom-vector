namespace Gedcom.Vector.Model;

/// <summary>A GEDCOM time value (the <c>TIME</c> payload), kept as text.</summary>
/// <param name="Raw">The time text exactly as read.</param>
public sealed record GedcomTime(string Raw)
{
    /// <summary>Gets the time text exactly as read.</summary>
    public string Raw { get; } = Raw ?? throw new ArgumentNullException(nameof(Raw));
}
