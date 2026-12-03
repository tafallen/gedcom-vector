using System.Buffers;
using System.Diagnostics;

namespace Gedcom.Vector.Writing;

/// <summary>
/// The children queued at one level of a write, in an array rented from the shared pool. The level-0 queue holds every
/// record of the document, so a list grown per write would allocate several times the size of the queue on each write,
/// much of it on the large object heap; a rented array is reused from one write to the next. Dispose returns it,
/// cleared, since the items reference the model.
/// </summary>
internal sealed class WriteQueue : IDisposable
{
    private const int InitialCapacity = 16;

    private WriteItem[] _items = [];

    /// <summary>Gets the number of items queued.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the queued items, in queue order until <see cref="Sort"/>.</summary>
    public ReadOnlySpan<WriteItem> Items => _items.AsSpan(0, Count);

    /// <summary>
    /// Gets the item at <paramref name="index"/>, which must be below <see cref="Count"/>. The reference points into the
    /// pooled array, so it is valid only while nothing is added to this queue: a flush reads its own level's queue while
    /// writing fills deeper levels only.
    /// </summary>
    public ref readonly WriteItem this[int index]
    {
        get
        {
            Debug.Assert((uint)index < (uint)Count, "The index is past the queued items.");
            return ref _items[index];
        }
    }

    /// <summary>Queues <paramref name="item"/> with its <see cref="WriteItem.Sequence"/> set to its queue position.</summary>
    public void Add(in WriteItem item)
    {
        if (Count == _items.Length)
        {
            Grow();
        }

        _items[Count] = item with { Sequence = Count };
        Count++;
    }

    /// <summary>Sorts the queued items with <see cref="WriteItem.Compare"/>.</summary>
    public void Sort() => _items.AsSpan(0, Count).Sort(WriteItem.Compare);

    /// <summary>Empties the queue, keeping its array.</summary>
    public void Clear()
    {
        _items.AsSpan(0, Count).Clear();
        Count = 0;
    }

    /// <summary>Returns the array to the pool and empties the queue.</summary>
    public void Dispose()
    {
        var items = _items;
        _items = [];
        Count = 0;
        if (items.Length > 0)
        {
            ArrayPool<WriteItem>.Shared.Return(items, clearArray: true);
        }
    }

    private void Grow()
    {
        var old = _items;
        var grown = ArrayPool<WriteItem>.Shared.Rent(old.Length == 0 ? InitialCapacity : old.Length * 2);
        old.AsSpan(0, Count).CopyTo(grown);
        _items = grown;
        if (old.Length > 0)
        {
            ArrayPool<WriteItem>.Shared.Return(old, clearArray: true);
        }
    }
}
