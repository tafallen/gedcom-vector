namespace Gedcom.Vector.Model;

/// <summary>
/// An event of an individual: birth, death, burial and the rest (7.0 <c>INDIVIDUAL_EVENT_STRUCTURE</c> with the type
/// ids <c>BIRT</c>, <c>CHR</c>, <c>INDI-CENS</c>, <c>INDI-EVEN</c> and so on; 5.5.1 <c>INDIVIDUAL_EVENT_STRUCTURE</c>).
/// What it shares with every event and attribute is in <see cref="Detail"/>.
/// </summary>
public sealed class IndividualEvent : GedcomElement, IEventDetailOwner, IAgeOwner
{
    private EventDetail _detail = new();

    /// <summary>Gets or sets which event it is, from the tag.</summary>
    public IndividualEventKind Kind { get; set; }

    /// <summary>
    /// Gets or sets the payload of the event line, verbatim. In 7.0 every event but the generic <c>EVEN</c> (whose
    /// payload is a description) has <c>Y</c> or no payload. In 5.5.1 only <c>BIRT</c>, <c>CHR</c> and <c>DEAT</c> are
    /// defined with <c>[Y|&lt;NULL&gt;]</c> and the other events take no payload. The reader is lenient: a payload that is
    /// neither <c>Y</c> nor empty on an event other than <c>EVEN</c> raises a warning when read but is kept here, and a
    /// <c>Y</c> on any event is accepted silently.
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

    /// <summary>Gets or sets the age of the individual at the event (<c>AGE</c>, 7.0 <c>AGE</c>, 5.5.1 <c>AGE_AT_EVENT</c>), with the 7.0 <c>PHRASE</c>.</summary>
    public GedcomAge? Age { get; set; }

    /// <summary>
    /// Gets or sets the family the individual was born or christened into, or adopted into (<c>FAMC</c> under <c>BIRT</c>,
    /// <c>CHR</c> and <c>ADOP</c>, 7.0 <c>FAMC</c> and <c>ADOP-FAMC</c>), verbatim including the <c>@</c> delimiters
    /// (<c>@VOID@</c> allowed).
    /// </summary>
    public string? FamilyXref { get; set; }

    /// <summary>Gets or sets which parent adopted (<c>ADOP</c> under the <c>FAMC</c> of an <c>ADOP</c> event, 7.0 <c>FAMC-ADOP</c>).</summary>
    public GedcomEnumValue<AdoptingParent>? AdoptedBy { get; set; }

    /// <summary>Gets or sets the free-text form of <see cref="AdoptedBy"/> (7.0 <c>FAMC-ADOP.PHRASE</c>).</summary>
    public string? AdoptedByPhrase { get; set; }
}
