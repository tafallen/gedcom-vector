using System.Buffers;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Writing;

/// <summary>
/// The children queued at one level of a write, in an array rented from the shared pool. The level-0 queue holds every
/// record of the document, so a list grown per write would allocate several times the size of the queue on each write,
/// much of it on the large object heap; a rented array is reused from one write to the next. Dispose returns it,
/// cleared, since the items reference the model. An array over 1 MiB is left to the collector instead: the pool would
/// keep it, and every smaller array the queue grew through, after one huge write.
/// </summary>
internal sealed class WriteQueue : IDisposable
{
    private const int InitialCapacity = 16;
    private const int MaxStackKeys = 32;
    private const int MaxPooledBytes = 1024 * 1024;

    private WriteItem[] _items = [];

    // The lists that the sort alone would not write in their own order: the list with id n is at n - 1.
    private List<EditedList>? _editedLists;

    // The list entered last and its id: a list written by many rules (the events, one per kind) is checked only once.
    private object? _lastList;
    private ushort _lastListId;

    private static int _largeArraysNotReturned;

    /// <summary>Gets how many arrays over 1 MiB were left to the collector rather than returned to the pool (a test check).</summary>
    internal static int LargeArraysNotReturned => Volatile.Read(ref _largeArraysNotReturned);

    /// <summary>Gets the number of items queued.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the queued items, in queue order until <see cref="Arrange"/>.</summary>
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

    /// <summary>
    /// Returns the <see cref="WriteItem.ListId"/> for the elements of <paramref name="list"/>: 0 when <see cref="Sort"/>
    /// alone puts them in list order, as it does for every list as it was read.
    /// </summary>
    /// <param name="list">The list, which identifies itself: an element can be in several lists.</param>
    /// <param name="elements">The elements of <paramref name="list"/>.</param>
    /// <param name="oneRule">
    /// Whether one rule queues the whole list. Its elements are then queued in list order, which the sort keeps for equal
    /// orders and for none.
    /// </param>
    public ushort Enter(object list, ReadOnlySpan<GedcomElement?> elements, bool oneRule)
    {
        if (!ReferenceEquals(list, _lastList))
        {
            _lastListId = SortsInListOrder(elements, oneRule) ? (ushort)0 : Register(list, elements.Length);
            _lastList = list;
        }

        return _lastListId;
    }

    /// <summary>
    /// Puts the queued items in the order they are written in:
    /// <list type="number">
    /// <item>An element without an order takes that of the next element of its list that has one.</item>
    /// <item>The items are sorted with <see cref="WriteItem.Compare"/>.</item>
    /// <item>The places that the elements of a list then hold are filled again in list order.</item>
    /// </list>
    /// Only the items change, never the model. Lists with id 0 need neither the first nor the last step.
    /// </summary>
    public void Arrange()
    {
        if (_editedLists is { Count: > 0 })
        {
            ArrangeLists(_editedLists);
        }
        else if (!WriteItem.IsSorted(Items))
        {
            Sort();
        }
    }

    /// <summary>
    /// Sorts the queued items, which must still be in queue order, by <see cref="WriteItem.Compare"/>. An item is large to
    /// copy and many queues need a sort (the rules queue families before individuals, and an individual's family links before
    /// the events), so small keys are sorted and each item is then moved once.
    /// </summary>
    public void Sort()
    {
        var items = _items.AsSpan(0, Count);
        long[]? rented = null;
        var keys = items.Length <= MaxStackKeys
            ? stackalloc long[MaxStackKeys]
            : rented = ArrayPool<long>.Shared.Rent(items.Length);
        keys = keys[..items.Length];

        // A key is the order and, below it, the queue position. The items without an order go last, as they are.
        var ordered = 0;
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].HasOrder)
            {
                keys[ordered++] = ((long)items[i].Order << 32) | (uint)i;
            }
        }

        keys[..ordered].Sort();
        for (int i = 0, last = ordered; last < keys.Length; i++)
        {
            if (!items[i].HasOrder)
            {
                keys[last++] = i;
            }
        }

        // The low half of keys[i] is now the position of the item that belongs at i. Each cycle of moves is followed to its
        // end; a place that is done gets its own position.
        for (var i = 0; i < items.Length; i++)
        {
            if ((int)keys[i] == i)
            {
                continue;
            }

            var first = items[i];
            var to = i;
            for (var from = (int)keys[i]; from != i; from = (int)keys[to])
            {
                items[to] = items[from];
                keys[to] = to;
                to = from;
            }

            items[to] = first;
            keys[to] = to;
        }

        if (rented is not null)
        {
            ReturnToPool(rented, clearArray: false);
        }
    }

    /// <summary>Empties the queue, keeping its array.</summary>
    public void Clear()
    {
        _items.AsSpan(0, Count).Clear();
        Count = 0;
        _lastList = null;
        _editedLists?.Clear();
    }

    /// <summary>Returns the array to the pool and empties the queue.</summary>
    public void Dispose()
    {
        var items = _items;
        _items = [];
        Count = 0;
        _lastList = null;
        _editedLists = null;
        if (items.Length > 0)
        {
            ReturnToPool(items, clearArray: true);
        }
    }

    private static bool SortsInListOrder(ReadOnlySpan<GedcomElement?> elements, bool oneRule)
    {
        // A null element is never written, so it has no say.
        var first = true;
        int? previous = null;
        foreach (var element in elements)
        {
            if (element is null)
            {
                continue;
            }

            var order = element.SourceOrder;
            if (!first)
            {
                var rises = previous is { } before && (order is not { } after || after > before);
                if (!rises && !(oneRule && order == previous))
                {
                    return false;
                }
            }

            first = false;
            previous = order;
        }

        return true;
    }

    private ushort Register(object list, int length)
    {
        // Another list can have been entered since this one was.
        var lists = _editedLists ??= [];
        var index = 0;
        while (index < lists.Count && !ReferenceEquals(lists[index].List, list))
        {
            index++;
        }

        if (index == lists.Count)
        {
            lists.Add(new EditedList(list, index == 0 ? 0 : lists[^1].Start + lists[^1].Length, length));
        }

        return checked((ushort)(index + 1));
    }

    // Linear but for the sort. The items of each list are found by their queue position (Sequence), which the sort keeps.
    private void ArrangeLists(List<EditedList> lists)
    {
        var items = _items.AsSpan(0, Count);
        var slotCount = lists[^1].Start + lists[^1].Length;
        var rented = ArrayPool<int>.Shared.Rent(slotCount + Count);

        // For each list, one slot per element with the Sequence of its item, or -1 for an element that is not written.
        var slots = rented.AsSpan(0, slotCount);
        slots.Fill(-1);
        foreach (ref readonly var item in items)
        {
            if (item.ListId != 0)
            {
                slots[lists[item.ListId - 1].Start + item.ListIndex] = item.Sequence;
            }
        }

        foreach (var list in lists)
        {
            TakeNextOrders(items, slots.Slice(list.Start, list.Length));
        }

        if (!WriteItem.IsSorted(items))
        {
            Sort();
        }

        // Where each item is now, by Sequence.
        var places = rented.AsSpan(slotCount, Count);
        for (var i = 0; i < items.Length; i++)
        {
            places[items[i].Sequence] = i;
        }

        // Going through the places in order, each place of a list gets the list's next item, in exchange for the one it
        // has. The places before it are final, so the next item is here or further on.
        Span<EditedList> cursors = CollectionsMarshal.AsSpan(lists);
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i].ListId == 0)
            {
                continue;
            }

            ref var cursor = ref cursors[items[i].ListId - 1];
            while (slots[cursor.Start] < 0)
            {
                cursor.Start++;
            }

            var from = places[slots[cursor.Start++]];
            if (from != i)
            {
                (items[i], items[from]) = (items[from], items[i]);
                places[items[from].Sequence] = from;
            }
        }

        ReturnToPool(rented, clearArray: false);
    }

    private static void TakeNextOrders(Span<WriteItem> items, ReadOnlySpan<int> slots)
    {
        int? next = null;
        for (var i = slots.Length - 1; i >= 0; i--)
        {
            if (slots[i] < 0)
            {
                continue;
            }

            ref var item = ref items[slots[i]];
            if (item.HasOrder)
            {
                next = item.Order;
            }
            else if (next is { } order)
            {
                item = item with { HasOrder = true, Order = order };
            }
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
            ReturnToPool(old, clearArray: true);
        }
    }

    // Returns an array of at most 1 MiB to the shared pool; a larger one is left to the collector, which takes the model
    // references with it, so it is not cleared.
    private static void ReturnToPool<T>(T[] array, bool clearArray)
    {
        if ((long)array.Length * Unsafe.SizeOf<T>() > MaxPooledBytes)
        {
            Interlocked.Increment(ref _largeArraysNotReturned);
            return;
        }

        ArrayPool<T>.Shared.Return(array, clearArray);
    }

    // A list and the part of the slots that holds its elements; Start moves forward as its places are filled.
    private record struct EditedList(object List, int Start, int Length);
}
