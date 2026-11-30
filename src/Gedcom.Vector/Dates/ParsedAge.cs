using Gedcom.Vector.Model;

namespace Gedcom.Vector.Dates;

/// <summary>The parsed form of a <see cref="GedcomAge"/>, built once and then shared read-only.</summary>
internal sealed class ParsedAge(
    GedcomAgeKind kind,
    AgeBound bound,
    int? years,
    int? months,
    int? weeks,
    int? days,
    bool validIn551,
    bool validIn70)
{
    /// <summary>The value for text that does not match the grammar.</summary>
    public static ParsedAge Unparsed { get; } = new(GedcomAgeKind.Unparsed, AgeBound.None, null, null, null, null, false, false);

    public GedcomAgeKind Kind { get; } = kind;

    public AgeBound Bound { get; } = bound;

    public int? Years { get; } = years;

    public int? Months { get; } = months;

    public int? Weeks { get; } = weeks;

    public int? Days { get; } = days;

    public bool ValidIn551 { get; } = validIn551;

    public bool ValidIn70 { get; } = validIn70;
}
