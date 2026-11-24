namespace Gedcom.Vector.Model;

/// <summary>
/// The event a citation's source records, the <c>EVEN</c> structure under <c>SOUR</c> (7.0 <c>SOUR-EVEN</c>, 5.5.1
/// <c>EVENT_TYPE_CITED_FROM</c>).
/// </summary>
public sealed class CitedEvent : GedcomElement
{
    /// <summary>Gets or sets the event or attribute type, the <c>EVEN</c> payload.</summary>
    public GedcomEnumValue<EventAttributeType>? Type { get; set; }

    /// <summary>Gets or sets the free-text form of <see cref="Type"/> (7.0 <c>PHRASE</c>).</summary>
    public string? TypePhrase { get; set; }

    /// <summary>Gets or sets the role of the cited person in the event (<c>ROLE</c>, 7.0 <c>ROLE</c>, 5.5.1 <c>ROLE_IN_EVENT</c>).</summary>
    public GedcomEnumValue<AssociationRole>? Role { get; set; }

    /// <summary>Gets or sets the free-text form of <see cref="Role"/> (7.0 <c>ROLE.PHRASE</c>).</summary>
    public string? RolePhrase { get; set; }
}
