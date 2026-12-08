using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Writing;

/// <summary>
/// One child queued while an element's rules run: a modelled element (with its rule, line value and map) or an
/// extension kept verbatim. Items are written in <c>SourceOrder</c> order, ties and unordered items in queue
/// order (<see cref="Compare"/>), and the items of one list in list order (<see cref="WriteQueue.Arrange"/>).
/// </summary>
internal readonly struct WriteItem
{
    private WriteItem(GedcomElement? element, StructureMap? map, ChildRule? rule, GedcomStructure? structure, string? value, string? xref, bool isPointer, int? sourceOrder, ushort listId = 0, int listIndex = 0)
    {
        Element = element;
        Map = map;
        Rule = rule;
        Structure = structure;
        Value = value;
        Xref = xref;
        IsPointer = isPointer;
        HasOrder = sourceOrder.HasValue;
        Order = sourceOrder.GetValueOrDefault();
        ListId = listId;
        ListIndex = listIndex;
    }

    /// <summary>Orders items by <c>SourceOrder</c> ascending, then the unordered ones; ties keep queue order.</summary>
    public static Comparison<WriteItem> Compare { get; } = CompareItems;

    /// <summary>Gets the element, or null for an extension.</summary>
    public GedcomElement? Element { get; }

    /// <summary>Gets the map that writes the element's children.</summary>
    public StructureMap? Map { get; }

    /// <summary>Gets the rule the element was queued by: its tag and type id.</summary>
    public ChildRule? Rule { get; }

    /// <summary>Gets the extension structure, or null for an element.</summary>
    public GedcomStructure? Structure { get; }

    /// <summary>Gets the value of the element's line.</summary>
    public string? Value { get; }

    /// <summary>Gets the xref of a level-0 record's line, or null.</summary>
    public string? Xref { get; }

    /// <summary>Gets a value indicating whether <see cref="Value"/> is a pointer.</summary>
    public bool IsPointer { get; }

    /// <summary>Gets a value indicating whether the item has a source order.</summary>
    public bool HasOrder { get; init; }

    /// <summary>Gets the source order, when <see cref="HasOrder"/>.</summary>
    public int Order { get; init; }

    /// <summary>Gets the position in the queue, set when queued.</summary>
    public int Sequence { get; init; }

    /// <summary>
    /// Gets the id that <see cref="WriteQueue.Enter"/> gave the element's list, or 0 when <see cref="Compare"/> alone puts
    /// it in list order.
    /// </summary>
    public ushort ListId { get; }

    /// <summary>Gets the element's index in its list, when <see cref="ListId"/> is not 0.</summary>
    public int ListIndex { get; }

    /// <summary>Creates the item of a modelled element.</summary>
    public static WriteItem ForElement(GedcomElement element, StructureMap map, ChildRule rule, string? value, bool isPointer, string? xref, ushort listId = 0, int listIndex = 0) =>
        new(element, map, rule, null, value, xref, isPointer, element.SourceOrder, listId, listIndex);

    /// <summary>Creates the item of an extension kept verbatim.</summary>
    public static WriteItem ForExtension(GedcomStructure structure, int? sourceOrder) =>
        new(null, null, null, structure, null, null, false, sourceOrder);

    private static int CompareItems(WriteItem x, WriteItem y)
    {
        if (x.HasOrder != y.HasOrder)
        {
            return x.HasOrder ? -1 : 1;
        }

        if (x.HasOrder && x.Order != y.Order)
        {
            return x.Order < y.Order ? -1 : 1;
        }

        return x.Sequence.CompareTo(y.Sequence);
    }

    /// <summary>Returns whether <paramref name="items"/> is already in <see cref="Compare"/> order.</summary>
    public static bool IsSorted(ReadOnlySpan<WriteItem> items)
    {
        for (var i = 1; i < items.Length; i++)
        {
            if (CompareItems(items[i - 1], items[i]) > 0)
            {
                return false;
            }
        }

        return true;
    }
}
