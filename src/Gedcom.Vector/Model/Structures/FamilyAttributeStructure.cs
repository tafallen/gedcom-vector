namespace Gedcom.Vector.Model;

/// <summary>
/// An attribute of a family: the count of children, a residence or a fact (7.0 <c>FAMILY_ATTRIBUTE_STRUCTURE</c> with the
/// type ids <c>FAM-NCHI</c>, <c>FAM-RESI</c> and <c>FAM-FACT</c>; 5.5.1 <c>NCHI</c> and <c>RESI</c>, while <c>FACT</c> is
/// 7.0 only). The name ends in <c>Structure</c> because a class named <c>...Attribute</c> that is not an
/// <see cref="System.Attribute"/> breaks rule CA1711. What it shares with every event and attribute is in
/// <see cref="Detail"/>.
/// </summary>
/// <remarks>
/// The 5.5.1 <c>FAM.NCHI</c> has no substructures, so only <see cref="Value"/> is set for it.
/// </remarks>
public sealed class FamilyAttributeStructure : GedcomElement, IEventDetailOwner, ISpouseAgeOwner
{
    private EventDetail _detail = new();

    /// <summary>Gets or sets which attribute it is, from the tag.</summary>
    public FamilyAttributeKind Kind { get; set; }

    /// <summary>Gets or sets the payload of the attribute line, verbatim (a count for <c>NCHI</c>, a description for <c>RESI</c> and <c>FACT</c>).</summary>
    public string? Value { get; set; }

    /// <summary>Gets or sets the details of the attribute; never null.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public EventDetail Detail
    {
        get => _detail;
        set => _detail = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets or sets the husband's age at the time of the attribute (<c>AGE</c> under its <c>HUSB</c>), with the 7.0 <c>PHRASE</c>.</summary>
    public GedcomAge? HusbandAge { get; set; }

    /// <summary>Gets or sets the wife's age at the time of the attribute (<c>AGE</c> under its <c>WIFE</c>), with the 7.0 <c>PHRASE</c>.</summary>
    public GedcomAge? WifeAge { get; set; }
}
