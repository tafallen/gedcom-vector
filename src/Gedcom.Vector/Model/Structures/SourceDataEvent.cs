namespace Gedcom.Vector.Model;

/// <summary>
/// The events a source records, the <c>EVEN</c> structure under a source's <c>DATA</c> (7.0 <c>DATA-EVEN</c>, 5.5.1
/// <c>EVENTS_RECORDED</c>), with the period and place they cover.
/// </summary>
public sealed class SourceDataEvent : GedcomElement
{
    private List<GedcomEnumValue<EventAttributeType>>? _types;

    /// <summary>
    /// Gets the event types recorded: the <c>EVEN</c> payload, a comma separated list, split at the commas and trimmed,
    /// each token keeping the text it was written as in <see cref="GedcomEnumValue{TEnum}.Raw"/>. Empty tokens (for
    /// example after a trailing comma) are skipped, so the list is written back without them. The list is created on
    /// first access.
    /// </summary>
    public List<GedcomEnumValue<EventAttributeType>> Types => _types ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<GedcomEnumValue<EventAttributeType>>? TypesOrNull => _types;

    /// <summary>Gets or sets the period the events were recorded in (<c>DATE</c>, 7.0 <c>DATA-EVEN-DATE</c>, 5.5.1 <c>DATE_PERIOD</c>), with its 7.0 <c>PHRASE</c>.</summary>
    public GedcomDate? Date { get; set; }

    /// <summary>Gets or sets the place the events were recorded in (<c>PLAC</c>, 7.0 <c>PLAC</c>, 5.5.1 <c>SOURCE_JURISDICTION_PLACE</c>).</summary>
    public Place? Place { get; set; }
}
