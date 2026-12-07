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
    /// of individuals. Elements are written in this order, and those without one after the others.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A write follows these numbers, not the order of a list. So in a document that was read, reordering a list, or
    /// inserting a new element anywhere but at its end, is undone by a write, without a diagnostic. New events and attributes
    /// are also written grouped by kind. To keep the order of a list, number its elements after the change:
    /// </para>
    /// <code>
    /// for (int i = 0; i &lt; family.Children.Count; i++)
    /// {
    ///     family.Children[i].SourceOrder = i;
    /// }
    /// </code>
    /// <para>
    /// The numbers only have to rise within the list. They may repeat those of the parent's other children; then only the
    /// place of the list's elements among those children can change. Lists of strings are written in list order.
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
