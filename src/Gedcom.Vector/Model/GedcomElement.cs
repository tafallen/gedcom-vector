namespace Gedcom.Vector.Model;

/// <summary>Base class of every modelled GEDCOM element; carries its original position and any unmodelled substructures.</summary>
/// <remarks>
/// A string member read from a leaf substructure (such as <c>PAGE</c>, <c>AUTH</c>, <c>TITL</c>, <c>TYPE</c>,
/// <c>CAUS</c> or <c>PHRASE</c>) is null when the substructure is absent and an empty string when it is present with an
/// empty payload, so a blank <c>2 PAGE</c> reads apart from no <c>PAGE</c>. The same holds for the strings of a list
/// (<c>Contact.Phones</c>, the name pieces) and for <see cref="GedcomDate.Raw"/>. An element's own payload (an
/// <c>ADDR</c>'s text, a <c>PLAC</c>'s name, an event's value) is null when the element has none.
/// </remarks>
public abstract class GedcomElement
{
    private List<GedcomExtension>? _extensions;

    /// <summary>
    /// Gets or sets the position among the parent's children, set when read; null when the element has none. An element
    /// created in code has none unless the code sets it, as <see cref="Builder.GedcomBuilder"/> does for the names and events
    /// of individuals. It places the element among the parent's other children; within a list, the order of the list counts.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A write sorts the children of a parent by this number, with those that have none at the end. The places that the
    /// elements of one list then hold are filled in list order. So a list is always written in its own order, also after a
    /// reorder or an insert, without setting any number. A write never changes the numbers.
    /// </para>
    /// <para>
    /// In a list that was read and not reordered, a new element without a number is written directly before the numbered
    /// element that follows it, or after all numbered children when none follows. In a reordered list, other children of the
    /// parent can stand between the two.
    /// </para>
    /// <para>
    /// <see cref="Extensions"/>, <see cref="LdsOrdinance.StatusExtensions"/> and
    /// <see cref="GedcomDocument.ExtensionRecords"/> are the exception: they are written by their numbers,
    /// not in list order. Text values and lists of strings have no number and are written before the other children, the
    /// strings in list order.
    /// </para>
    /// </remarks>
    public int? SourceOrder { get; set; }

    /// <summary>
    /// Gets the unmodelled substructures (extension tags such as <c>_TAG</c>) of this element, verbatim. The list is
    /// created on first access.
    /// </summary>
    public List<GedcomExtension> Extensions => _extensions ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<GedcomExtension>? ExtensionsOrNull => _extensions;

    /// <summary>Gets how many extensions the element has, without creating the list.</summary>
    internal int ExtensionCount => _extensions?.Count ?? 0;
}
