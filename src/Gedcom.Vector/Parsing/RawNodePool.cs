using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// The raw structures and children arrays of one document read, handed out again once the record they belonged to is
/// mapped. The reader rents every structure and children array from it; the document reader returns each record's
/// tree once the mapper is done with it. A structure the model holds (an extension or an extension record) is marked
/// with <see cref="Keep"/>, and <see cref="ReturnTree"/> never takes back a kept structure or anything below it.
/// </summary>
/// <remarks>
/// One pool serves one read on one thread: it has no locks and no static state. It is used only when nothing else holds
/// raw structures past their record's mapping: not with line or model accounting, and not for a read that keeps every
/// record raw.
/// </remarks>
internal sealed class RawNodePool
{
    // Children arrays are exact-size, so they are pooled by length; longer ones are rare and not pooled.
    private const int MaxPooledArrayLength = 16;

    private readonly Stack<GedcomStructure> _nodes = new(256);
    private readonly Stack<GedcomStructure[]>?[] _arrays = new Stack<GedcomStructure[]>?[MaxPooledArrayLength + 1];
    private readonly Stack<GedcomStructure> _work = new(64);

    /// <summary>Gets or sets what is called with each structure as it is kept (a test hook).</summary>
    internal Action<GedcomStructure>? Kept { get; init; }

    /// <summary>Returns a structure with every member cleared: one taken back earlier, or a new one.</summary>
    public GedcomStructure Rent() => _nodes.TryPop(out var node) ? node : new GedcomStructure();

    /// <summary>Returns an array of exactly <paramref name="length"/> elements, which the caller fills completely.</summary>
    public GedcomStructure[] RentArray(int length) =>
        length <= MaxPooledArrayLength && _arrays[length] is { } stack && stack.TryPop(out var array) ? array : new GedcomStructure[length];

    /// <summary>
    /// Marks <paramref name="node"/> as held by the model: neither it nor any of its descendants is taken back.
    /// </summary>
    public void Keep(GedcomStructure node)
    {
        node.IsKept = true;
        Kept?.Invoke(node);
    }

    /// <summary>
    /// Takes back <paramref name="root"/> and every structure below it, with their children arrays, except kept
    /// structures and everything below them. The caller holds no reference into the tree afterwards.
    /// </summary>
    public void ReturnTree(GedcomStructure root)
    {
        if (root.IsKept)
        {
            return;
        }

        _work.Push(root);
        while (_work.TryPop(out var node))
        {
            foreach (var child in node.ChildSpan)
            {
                if (!child.IsKept)
                {
                    _work.Push(child);
                }
            }

            if (node.Reset() is { Length: > 0 and <= MaxPooledArrayLength } array)
            {
                (_arrays[array.Length] ??= new Stack<GedcomStructure[]>()).Push(array);
            }

            _nodes.Push(node);
        }
    }
}
