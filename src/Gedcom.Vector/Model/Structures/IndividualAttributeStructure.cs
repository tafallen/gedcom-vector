namespace Gedcom.Vector.Model;

/// <summary>
/// An attribute of an individual: occupation, residence, title and the rest (7.0 <c>INDIVIDUAL_ATTRIBUTE_STRUCTURE</c>
/// with the type ids <c>OCCU</c>, <c>INDI-RESI</c>, <c>INDI-FACT</c> and so on; 5.5.1
/// <c>INDIVIDUAL_ATTRIBUTE_STRUCTURE</c>). What it shares with every event and attribute is in <see cref="Detail"/>.
/// </summary>
/// <remarks>
/// Named <c>IndividualAttributeStructure</c>, not <c>IndividualAttribute</c>, because the code analysis rule CA1711 reserves
/// the suffix <c>Attribute</c> for classes derived from <see cref="System.Attribute"/>.
/// </remarks>
public sealed class IndividualAttributeStructure : GedcomElement, IEventDetailOwner, IAgeOwner
{
    private EventDetail _detail = new();

    /// <summary>Gets or sets which attribute it is, from the tag.</summary>
    public IndividualAttributeKind Kind { get; set; }

    /// <summary>Gets or sets the payload of the attribute line, verbatim (the occupation, the number of children, and so on).</summary>
    public string? Value { get; set; }

    /// <summary>Gets or sets the details of the attribute; never null.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public EventDetail Detail
    {
        get => _detail;
        set => _detail = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets or sets the age of the individual when the attribute held (<c>AGE</c>, 7.0 <c>AGE</c>, 5.5.1 <c>AGE_AT_EVENT</c>), with the 7.0 <c>PHRASE</c>.</summary>
    public GedcomAge? Age { get; set; }
}
