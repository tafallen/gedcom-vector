using Gedcom.Vector.Model;

namespace Gedcom.Vector.Builder;

/// <summary>Sets the details of a family added with <see cref="GedcomBuilder.AddFamily"/>.</summary>
public sealed class FamilyBuilder
{
    private readonly GedcomBuilder _root;
    private readonly string _xref;
    private readonly string? _husbandXref;
    private readonly string? _wifeXref;
    private readonly List<string> _children = [];
    private readonly HashSet<string> _knownChildren = new(StringComparer.Ordinal);
    private EventValues? _marriage;

    internal FamilyBuilder(GedcomBuilder root, string xref, string? husbandXref, string? wifeXref)
    {
        _root = root;
        _xref = xref;
        _husbandXref = husbandXref;
        _wifeXref = wifeXref;
    }

    /// <summary>Gets the xrefs of the spouses and children, added to the builder or not.</summary>
    internal IEnumerable<string> MemberXrefs => [_husbandXref ?? "", _wifeXref ?? "", .. _children];

    /// <summary>
    /// Sets the marriage. Called again, it updates the same event: the date is replaced, and a null place keeps the earlier
    /// one. With neither a date nor a place it is built as one that occurred (<c>Y</c>).
    /// </summary>
    /// <param name="date">The date in GEDCOM form, such as <c>1 JUN 1925</c>, or null for none.</param>
    /// <param name="place">The place, or null.</param>
    /// <returns>This builder.</returns>
    public FamilyBuilder WithMarriage(string? date, string? place = null)
    {
        (_marriage ??= new EventValues()).Set(date, place);
        return this;
    }

    /// <summary>
    /// Adds a child. The individual may be added later, or not at all. Null, and a child the family already has, are
    /// ignored: a null call adds nothing and returns this builder. In GEDCOM 7.0 each <c>@VOID@</c> is kept: it stands for
    /// a child without a record.
    /// </summary>
    /// <param name="childXref">The xref of the child, or null for none.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentException"><paramref name="childXref"/> is malformed, or <c>@VOID@</c> in a 5.5.1 builder.</exception>
    public FamilyBuilder WithChild(string? childXref)
    {
        _root.ThrowIfBadMember(childXref, nameof(childXref));
        if (childXref is not null && (GedcomBuilder.IsVoid(childXref) || _knownChildren.Add(childXref)))
        {
            _children.Add(childXref);
        }

        return this;
    }

    /// <summary>Adds several children, each as <see cref="WithChild"/> does.</summary>
    /// <param name="childXrefs">The xrefs of the children; null adds none.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentException">
    /// One of <paramref name="childXrefs"/> is malformed, or <c>@VOID@</c> in a 5.5.1 builder; no child is added.
    /// </exception>
    public FamilyBuilder WithChildren(params string[] childXrefs)
    {
        childXrefs ??= [];
        foreach (var childXref in childXrefs)
        {
            _root.ThrowIfBadMember(childXref, nameof(childXrefs));
        }

        foreach (var childXref in childXrefs)
        {
            WithChild(childXref);
        }

        return this;
    }

    /// <inheritdoc cref="GedcomBuilder.AddIndividual"/>
    public IndividualBuilder AddIndividual(string xref, string? givenName = null, string? surname = null, Sex? sex = null) =>
        _root.AddIndividual(xref, givenName, surname, sex);

    /// <inheritdoc cref="GedcomBuilder.AddFamily"/>
    public FamilyBuilder AddFamily(string xref, string? husbandXref = null, string? wifeXref = null) =>
        _root.AddFamily(xref, husbandXref, wifeXref);

    /// <inheritdoc cref="GedcomBuilder.AddMultimedia"/>
    public MultimediaBuilder AddMultimedia(string xref, string? title = null, string? filePath = null, string? format = null) =>
        _root.AddMultimedia(xref, title, filePath, format);

    /// <inheritdoc cref="GedcomBuilder.Build"/>
    public GedcomDocument Build() => _root.Build();

    /// <summary>Builds a new record, without its multimedia links.</summary>
    internal Family BuildRecord()
    {
        var family = new Family { Xref = _xref, Husband = Refer(_husbandXref), Wife = Refer(_wifeXref) };
        foreach (var child in _children)
        {
            family.Children.Add(new IndividualReference { Xref = child });
        }

        if (_marriage is not null)
        {
            var marriage = new FamilyEvent { Kind = FamilyEventKind.Marriage };
            marriage.Occurred = !_marriage.Fill(marriage.Detail);
            family.Events.Add(marriage);
        }

        return family;
    }

    private static IndividualReference? Refer(string? xref) =>
        xref is null ? null : new IndividualReference { Xref = xref };
}
