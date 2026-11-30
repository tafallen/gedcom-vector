namespace Gedcom.Vector.Model;

/// <summary>
/// The span of days a <see cref="GedcomDate"/> may mean, as inclusive Julian Day Numbers. An open end is
/// <see cref="long.MinValue"/> (<c>BEF</c>, <c>TO</c>) or <see cref="long.MaxValue"/> (<c>AFT</c>, <c>FROM</c>).
/// </summary>
/// <param name="EarliestJdn">The first day, as a Julian Day Number.</param>
/// <param name="LatestJdn">The last day, as a Julian Day Number.</param>
public readonly record struct DateSortRange(long EarliestJdn, long LatestJdn);
