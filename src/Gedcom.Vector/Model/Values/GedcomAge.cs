using System.Text;
using Gedcom.Vector.Dates;

namespace Gedcom.Vector.Model;

/// <summary>
/// A GEDCOM age value (the <c>AGE</c> payload and its <c>PHRASE</c> substructure: 7.0 <c>Age</c>, 5.5.1
/// <c>AGE_AT_EVENT</c>). The text is kept exactly as read; its parsed members are computed on first access and cached.
/// </summary>
/// <param name="Raw">The age text exactly as read.</param>
public sealed record GedcomAge(string Raw)
{
    // Set by a plain reference write. Two threads may both parse; they produce equal results, so either may win.
    private ParsedAge? _parsed;

    // Used by `with`: copies the text and substructure, never the parse cache.
    private GedcomAge(GedcomAge original)
    {
        Raw = original.Raw;
        Phrase = original.Phrase;
    }

    /// <summary>Gets the age text exactly as read.</summary>
    public string Raw { get; } = Raw ?? throw new ArgumentNullException(nameof(Raw));

    /// <summary>Gets the 7.0 <c>PHRASE</c> substructure, free text describing the age.</summary>
    public string? Phrase { get; init; }

    /// <summary>Gets the form of the age. Text that does not match the age grammar is <see cref="GedcomAgeKind.Unparsed"/>.</summary>
    public GedcomAgeKind Kind => Parsed.Kind;

    /// <summary>Gets the bound (<c>&lt;</c> or <c>&gt;</c>) on a <see cref="GedcomAgeKind.Duration"/>, otherwise <see cref="AgeBound.None"/>.</summary>
    public AgeBound Bound => Parsed.Bound;

    /// <summary>Gets the years of a <see cref="GedcomAgeKind.Duration"/>, or <see langword="null"/> when it has none.</summary>
    public int? Years => Parsed.Years;

    /// <summary>Gets the months of a <see cref="GedcomAgeKind.Duration"/>, or <see langword="null"/> when it has none.</summary>
    public int? Months => Parsed.Months;

    /// <summary>Gets the weeks of a <see cref="GedcomAgeKind.Duration"/> (7.0 only), or <see langword="null"/> when it has none.</summary>
    public int? Weeks => Parsed.Weeks;

    /// <summary>Gets the days of a <see cref="GedcomAgeKind.Duration"/>, or <see langword="null"/> when it has none.</summary>
    public int? Days => Parsed.Days;

    /// <summary>Gets the parsed form, parsing on first access.</summary>
    // A reference store publishes the immutable parsed object safely, so the race between two first readers is benign.
    internal ParsedAge Parsed => _parsed ??= GedcomAgeParser.Parse(Raw);

    /// <summary>Gets the cached parsed form without parsing. For tests.</summary>
    internal ParsedAge? CachedParse => _parsed;

    /// <summary>
    /// Returns whether <see cref="Raw"/> is an age value in the strict form of a GEDCOM version: lower-case units, single
    /// spaces and no leading or trailing space. Weeks and the empty age are valid in 7.0 only; the upper-case keywords
    /// <c>CHILD</c>, <c>INFANT</c> and <c>STILLBORN</c> are valid in 5.5.1 only.
    /// </summary>
    /// <param name="version">The GEDCOM version.</param>
    /// <returns><see langword="true"/> when the text conforms to that version's age grammar.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
    public bool IsValidIn(GedcomSpecVersion version) => version switch
    {
        GedcomSpecVersion.Gedcom551 => Parsed.ValidIn551,
        GedcomSpecVersion.Gedcom70 => Parsed.ValidIn70,
        _ => throw new ArgumentOutOfRangeException(nameof(version)),
    };

    /// <summary>Compares <see cref="Raw"/> (ordinal) and <see cref="Phrase"/>. The parse cache is ignored.</summary>
    /// <param name="other">The age to compare with.</param>
    /// <returns><see langword="true"/> when the values are equal.</returns>
    public bool Equals(GedcomAge? other) =>
        other is not null
        && string.Equals(Raw, other.Raw, StringComparison.Ordinal)
        && string.Equals(Phrase, other.Phrase, StringComparison.Ordinal);

    // Prints the stored members only, so ToString neither forces a parse nor shows derived members.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Raw = ").Append(Raw).Append(", Phrase = ").Append(Phrase);
        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Raw, Phrase);
}
