namespace Gedcom.Vector.Model;

/// <summary>
/// An event of a family: marriage, divorce and the rest (7.0 <c>FAMILY_EVENT_STRUCTURE</c> with the type ids
/// <c>ANUL</c>, <c>FAM-CENS</c>, <c>MARR</c>, <c>FAM-EVEN</c> and so on; 5.5.1 <c>FAMILY_EVENT_STRUCTURE</c>). What it
/// shares with every event and attribute is in <see cref="Detail"/>.
/// </summary>
public sealed class FamilyEvent : GedcomElement, IEventDetailOwner, ISpouseAgeOwner
{
    private EventDetail _detail = new();

    /// <summary>Gets or sets which event it is, from the tag.</summary>
    public FamilyEventKind Kind { get; set; }

    /// <summary>
    /// Gets or sets the payload of the event line, verbatim. In 7.0 every family event but the generic <c>EVEN</c> (whose
    /// payload is a description) has <c>Y</c> or no payload. In 5.5.1 only <c>MARR</c> is defined with
    /// <c>[Y|&lt;NULL&gt;]</c>, <c>EVEN</c> takes a description and the other events take no payload. The reader is
    /// lenient: a payload that is neither <c>Y</c> nor empty on an event other than <c>EVEN</c> raises a warning when
    /// read but is kept here, and a <c>Y</c> on any event is accepted silently.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the event is recorded as having occurred: true exactly when
    /// <see cref="Value"/> is <c>Y</c>. Setting it writes <c>Y</c> or no payload.
    /// </summary>
    public bool Occurred
    {
        get => string.Equals(Value, "Y", StringComparison.Ordinal);
        set => Value = value ? "Y" : null;
    }

    /// <summary>Gets or sets the details of the event; never null.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public EventDetail Detail
    {
        get => _detail;
        set => _detail = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the husband's age at the event (<c>AGE</c> under the event's <c>HUSB</c>), with the 7.0 <c>PHRASE</c>.
    /// A <c>HUSB</c> with anything else under it is kept whole as an extension of the event.
    /// </summary>
    public GedcomAge? HusbandAge { get; set; }

    /// <summary>
    /// Gets or sets the wife's age at the event (<c>AGE</c> under the event's <c>WIFE</c>), with the 7.0 <c>PHRASE</c>.
    /// A <c>WIFE</c> with anything else under it is kept whole as an extension of the event.
    /// </summary>
    public GedcomAge? WifeAge { get; set; }
}
