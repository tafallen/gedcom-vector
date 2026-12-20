namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// A per-read table of the diagnostic contexts queued entries raise their diagnostics with: the tag, the record xref
/// and the tag path, each already filtered for diagnostics. A queued entry keeps an id into it in place of the three
/// references; consecutive entries with the same three references (the pointers of one record under one tag) share an id.
/// </summary>
internal sealed class DiagnosticContexts
{
    private readonly ChunkedList<(string? Tag, string? RecordXref, string? Path)> _items = new();

    /// <summary>Gets how many contexts the table holds.</summary>
    public int Count => _items.Count;

    /// <summary>
    /// Returns the id of the context (<paramref name="tag"/>, <paramref name="recordXref"/>, <paramref name="path"/>):
    /// the last id when the previous call gave the same three references, else a new one.
    /// </summary>
    public int ContextId(string? tag, string? recordXref, string? path)
    {
        var last = _items.Count - 1;
        if (last >= 0)
        {
            ref readonly var previous = ref _items.ItemAt(last);
            if (ReferenceEquals(previous.Tag, tag) && ReferenceEquals(previous.RecordXref, recordXref) && ReferenceEquals(previous.Path, path))
            {
                return last;
            }
        }

        _items.Add((tag, recordXref, path));
        return last + 1;
    }

    /// <summary>Returns a read-only reference to the context with <paramref name="id"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is not an id of this table.</exception>
    public ref readonly (string? Tag, string? RecordXref, string? Path) At(int id) => ref _items.ItemAt(id);

    /// <summary>
    /// Appends every context of <paramref name="other"/>, a later part of the same read, after this table's.
    /// </summary>
    /// <returns>What to add to an id of <paramref name="other"/> to make it an id of this table: the count before.</returns>
    public int Append(DiagnosticContexts other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var offset = _items.Count;
        for (var i = 0; i < other._items.Count; i++)
        {
            _items.Add(other._items.ItemAt(i));
        }

        return offset;
    }
}
