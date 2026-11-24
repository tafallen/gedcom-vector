using System.Collections;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// An append-only list kept in fixed-size chunks, so that growing never copies what is already stored and no chunk is
/// large enough for the large object heap (for a struct of up to 160 bytes).
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
internal sealed class ChunkedList<T> : IReadOnlyList<T>
{
    private const int ChunkSize = 512;

    private readonly List<T[]> _chunks = [];

    /// <inheritdoc/>
    public int Count { get; private set; }

    /// <inheritdoc/>
    T IReadOnlyList<T>.this[int index] => ItemAt(index);

    /// <summary>Appends <paramref name="item"/>.</summary>
    public void Add(in T item)
    {
        var slot = Count % ChunkSize;
        if (slot == 0)
        {
            _chunks.Add(new T[ChunkSize]);
        }

        _chunks[^1][slot] = item;
        Count++;
    }

    /// <summary>Returns a read-only reference to the item at <paramref name="index"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or not below <see cref="Count"/>.</exception>
    public ref readonly T ItemAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        return ref _chunks[index / ChunkSize][index % ChunkSize];
    }

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator()
    {
        for (var i = 0; i < Count; i++)
        {
            yield return ItemAt(i);
        }
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
