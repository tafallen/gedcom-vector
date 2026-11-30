using System.Text;
using Gedcom.Vector.Dates;

namespace Gedcom.Vector.Model;

/// <summary>
/// A GEDCOM time value (the <c>TIME</c> payload: 7.0 <c>Time</c>, 5.5.1 <c>TIME_VALUE</c>). The text is kept exactly as
/// read; its parsed members are computed on first access and cached.
/// </summary>
/// <param name="Raw">The time text exactly as read.</param>
public sealed record GedcomTime(string Raw)
{
    // Set by a plain reference write. Two threads may both parse; they produce equal results, so either may win.
    private ParsedTime? _parsed;

    // Used by `with`: copies the text, never the parse cache.
    private GedcomTime(GedcomTime original)
    {
        Raw = original.Raw;
    }

    /// <summary>
    /// Gets the time text exactly as read. <c>""</c> means the <c>TIME</c> line had no payload; a writer emits the tag
    /// with no payload.
    /// </summary>
    public string Raw { get; } = Raw ?? throw new ArgumentNullException(nameof(Raw));

    /// <summary>
    /// Gets whether <see cref="Raw"/> matches <c>hour:minute[:second[.fraction]][Z]</c> with an hour of 0 to 23 and a
    /// minute and second of 0 to 59. When <see langword="false"/>, every other member is empty and
    /// <see cref="IsValidIn"/> is <see langword="false"/>.
    /// </summary>
    public bool IsParsed => Parsed.IsParsed;

    /// <summary>Gets the hour (0 to 23), or <see langword="null"/> when the text is not parsed.</summary>
    public int? Hour => Parsed.Hour;

    /// <summary>Gets the minute (0 to 59), or <see langword="null"/> when the text is not parsed.</summary>
    public int? Minute => Parsed.Minute;

    /// <summary>Gets the second (0 to 59), or <see langword="null"/> when the text has none.</summary>
    public int? Second => Parsed.Second;

    /// <summary>
    /// Gets the digits after the decimal point, exactly as written (so <c>.05</c> and <c>.5</c> stay distinct), or
    /// <see langword="null"/> when the text has none.
    /// </summary>
    public string? Fraction => Parsed.Fraction;

    /// <summary>Gets whether the time ends in <c>Z</c> (or <c>z</c>), meaning Coordinated Universal Time.</summary>
    public bool IsUtc => Parsed.IsUtc;

    /// <summary>Gets the parsed form, parsing on first access.</summary>
    // A reference store publishes the immutable parsed object safely, so the race between two first readers is benign.
    internal ParsedTime Parsed => _parsed ??= GedcomTimeParser.Parse(Raw);

    /// <summary>Gets the cached parsed form without parsing. For tests.</summary>
    internal ParsedTime? CachedParse => _parsed;

    /// <summary>
    /// Returns whether <see cref="Raw"/> is a time value in the strict form of a GEDCOM version. The <c>Z</c> suffix is
    /// valid in 7.0 only, and only in upper case; a lower-case <c>z</c> is valid in neither.
    /// </summary>
    /// <param name="version">The GEDCOM version.</param>
    /// <returns><see langword="true"/> when the text conforms to that version's time grammar.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
    public bool IsValidIn(GedcomSpecVersion version) => version switch
    {
        GedcomSpecVersion.Gedcom551 => Parsed.ValidIn551,
        GedcomSpecVersion.Gedcom70 => Parsed.ValidIn70,
        _ => throw new ArgumentOutOfRangeException(nameof(version)),
    };

    /// <summary>Compares <see cref="Raw"/> (ordinal). The parse cache is ignored.</summary>
    /// <param name="other">The time to compare with.</param>
    /// <returns><see langword="true"/> when the values are equal.</returns>
    public bool Equals(GedcomTime? other) =>
        other is not null && string.Equals(Raw, other.Raw, StringComparison.Ordinal);

    // Prints the stored members only, so ToString neither forces a parse nor shows derived members.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Raw = ").Append(Raw);
        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode() => Raw.GetHashCode(StringComparison.Ordinal);
}
