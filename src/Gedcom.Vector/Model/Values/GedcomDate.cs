using System.Text;
using Gedcom.Vector.Dates;

namespace Gedcom.Vector.Model;

/// <summary>
/// A GEDCOM date value (7.0 <c>DATE</c> payload and its <c>TIME</c> and <c>PHRASE</c> substructures). The text is kept
/// exactly as read; its parsed form (<see cref="Kind"/>, <see cref="Start"/>, <see cref="End"/>,
/// <see cref="TextPhrase"/>) is computed on first access and cached.
/// </summary>
/// <param name="Raw">The date text exactly as read.</param>
public sealed record GedcomDate(string Raw)
{
    // Set by a plain reference write. Two threads may both parse; they produce equal results, so either may win.
    private ParsedDate? _parsed;

    // Used by `with`: copies the text and substructures, never the parse cache, which depends on Phrase.
    private GedcomDate(GedcomDate original)
    {
        Raw = original.Raw;
        Phrase = original.Phrase;
        Time = original.Time;
    }

    /// <summary>
    /// Gets the date text exactly as read. <c>""</c> means the <c>DATE</c> line had no payload; a writer emits the tag
    /// with no payload.
    /// </summary>
    public string Raw { get; } = Raw ?? throw new ArgumentNullException(nameof(Raw));

    /// <summary>Gets the 7.0 <c>PHRASE</c> substructure, free text describing the date.</summary>
    public string? Phrase { get; init; }

    /// <summary>Gets the 7.0 <c>TIME</c> substructure.</summary>
    public GedcomTime? Time { get; init; }

    /// <summary>
    /// Gets the form of the date. An empty <see cref="Raw"/> is <see cref="GedcomDateKind.Empty"/>, or
    /// <see cref="GedcomDateKind.PhraseOnly"/> when <see cref="Phrase"/> is set.
    /// </summary>
    public GedcomDateKind Kind => Parsed.Kind;

    /// <summary>
    /// Gets the first or only date, or <see langword="null"/> for <see cref="GedcomDateKind.Empty"/>,
    /// <see cref="GedcomDateKind.PhraseOnly"/> and <see cref="GedcomDateKind.Unparsed"/>.
    /// </summary>
    public DateValue? Start => Parsed.Start;

    /// <summary>
    /// Gets the second date of <see cref="GedcomDateKind.Between"/> (<c>AND</c>) and <see cref="GedcomDateKind.FromTo"/>
    /// (<c>TO</c>), otherwise <see langword="null"/>.
    /// </summary>
    public DateValue? End => Parsed.End;

    /// <summary>
    /// Gets the phrase written inside <see cref="Raw"/> by the 5.5.1 <c>INT date (phrase)</c> and <c>(phrase)</c> forms,
    /// without the parentheses, otherwise <see langword="null"/>. This is separate from the <see cref="Phrase"/> substructure.
    /// </summary>
    public string? TextPhrase => Parsed.TextPhrase;

    /// <summary>
    /// Gets the range of days the date may mean, as Julian Day Numbers, or <see langword="null"/> when the text is not
    /// sortable (see <see cref="IsSortable"/>). Computed on first access, separately from the parse. Ranges open at one
    /// end use <see cref="long.MinValue"/> or <see cref="long.MaxValue"/>.
    /// </summary>
    public DateSortRange? SortRange => Parsed.SortRange;

    /// <summary>Gets whether <see cref="SortRange"/> is not <see langword="null"/>. This does not compute day numbers.</summary>
    public bool IsSortable => Parsed.IsSortable;

    /// <summary>Gets the parsed form, parsing on first access.</summary>
    // A reference store publishes the immutable parsed object safely, so the race between two first readers is benign.
    internal ParsedDate Parsed => _parsed ??= GedcomDateParser.Parse(Raw, Phrase is not null);

    /// <summary>Gets the cached parsed form without parsing. For tests.</summary>
    internal ParsedDate? CachedParse => _parsed;

    /// <summary>
    /// Sets the parse of <see cref="Raw"/> from a cache of earlier parses of the same text with the same phrase
    /// presence. A parse depends on nothing else and is immutable, so one may be shared by many dates.
    /// </summary>
    /// <param name="parsed">The parse of <see cref="Raw"/>.</param>
    internal void UseParse(ParsedDate parsed) => _parsed = parsed;

    /// <summary>
    /// Returns whether <see cref="Raw"/> is a date value in the strict form of a GEDCOM version: exact case, single
    /// spaces, and only that version's forms. Text the parser accepts leniently (such as <c>abt 1900</c>) is valid in neither.
    /// </summary>
    /// <param name="version">The GEDCOM version.</param>
    /// <returns><see langword="true"/> when the text conforms to that version's date grammar.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
    public bool IsValidIn(GedcomSpecVersion version) => version switch
    {
        GedcomSpecVersion.Gedcom551 => Parsed.ValidIn551,
        GedcomSpecVersion.Gedcom70 => Parsed.ValidIn70,
        _ => throw new ArgumentOutOfRangeException(nameof(version)),
    };

    /// <summary>Compares <see cref="Raw"/> (ordinal), <see cref="Phrase"/> and <see cref="Time"/>. The parse cache is ignored.</summary>
    /// <param name="other">The date to compare with.</param>
    /// <returns><see langword="true"/> when the values are equal.</returns>
    public bool Equals(GedcomDate? other) =>
        other is not null
        && string.Equals(Raw, other.Raw, StringComparison.Ordinal)
        && string.Equals(Phrase, other.Phrase, StringComparison.Ordinal)
        && Time == other.Time;

    // Prints the stored members only, so ToString neither forces a parse nor shows derived members.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Raw = ").Append(Raw).Append(", Phrase = ").Append(Phrase).Append(", Time = ").Append(Time);
        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Raw, Phrase, Time);
}
