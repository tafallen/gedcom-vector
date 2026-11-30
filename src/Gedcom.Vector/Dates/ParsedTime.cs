using Gedcom.Vector.Model;

namespace Gedcom.Vector.Dates;

/// <summary>The parsed form of a <see cref="GedcomTime"/>, built once and then shared read-only.</summary>
internal sealed class ParsedTime(
    bool isParsed,
    int? hour,
    int? minute,
    int? second,
    string? fraction,
    bool isUtc,
    bool validIn551,
    bool validIn70)
{
    /// <summary>The value for text that does not match the grammar.</summary>
    public static ParsedTime Unparsed { get; } = new(false, null, null, null, null, false, false, false);

    public bool IsParsed { get; } = isParsed;

    public int? Hour { get; } = hour;

    public int? Minute { get; } = minute;

    public int? Second { get; } = second;

    public string? Fraction { get; } = fraction;

    public bool IsUtc { get; } = isUtc;

    public bool ValidIn551 { get; } = validIn551;

    public bool ValidIn70 { get; } = validIn70;
}
