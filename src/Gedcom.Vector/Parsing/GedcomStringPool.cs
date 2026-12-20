using System;
using System.Runtime.CompilerServices;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// A fast span-based string pool for deduplicating repeated string instances
/// (tags, xrefs, dates, places, surnames, given names) without allocating on pool hits.
/// </summary>
internal sealed class GedcomStringPool
{
    private struct Entry
    {
        public int HashCode;
        public int Next;
        public string Value;
    }

    private int[] _buckets;
    private Entry[] _entries;
    private int _count;
    private readonly int _maxCount = int.MaxValue;

    // Per entry, what _mark said of its string when it was added; null without a mark.
    private readonly Func<string, bool>? _mark;
    private bool[]? _marks;

    /// <summary>
    /// Initializes a new instance of the <see cref="GedcomStringPool"/> class.
    /// </summary>
    /// <param name="capacity">Initial pool capacity.</param>
    public GedcomStringPool(int capacity = 256)
    {
        int size = GetPrime(capacity);
        _buckets = new int[size];
        Array.Fill(_buckets, -1);
        _entries = new Entry[size];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GedcomStringPool"/> class that holds at most
    /// <paramref name="maxCount"/> strings: once full, <see cref="GetOrAdd(ReadOnlySpan{char})"/> returns a new string
    /// without adding it.
    /// </summary>
    /// <param name="capacity">Initial pool capacity.</param>
    /// <param name="maxCount">The most strings the pool holds.</param>
    public GedcomStringPool(int capacity, int maxCount)
        : this(capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);
        _maxCount = maxCount;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GedcomStringPool"/> class that marks each string once, as it is
    /// added, with what <paramref name="mark"/> says of it, and gives the mark back from
    /// <see cref="GetOrAdd(ReadOnlySpan{char}, out bool)"/> without calling it again.
    /// </summary>
    /// <param name="capacity">Initial pool capacity.</param>
    /// <param name="mark">Whether a string is marked.</param>
    public GedcomStringPool(int capacity, Func<string, bool> mark)
        : this(capacity)
    {
        ArgumentNullException.ThrowIfNull(mark);
        _mark = mark;
        _marks = new bool[_entries.Length];
    }

    /// <summary>
    /// Gets an interned string for the provided character span.
    /// </summary>
    public string GetOrAdd(ReadOnlySpan<char> span) => GetOrAdd(span, out int _);

    /// <summary>
    /// Gets an interned string for the provided character span, and whether the mark of a pool constructed with one
    /// holds for it (false for an empty span, or without a mark).
    /// </summary>
    public string GetOrAdd(ReadOnlySpan<char> span, out bool marked)
    {
        var s = GetOrAdd(span, out int index);
        marked = index >= 0 ? _marks is { } marks && marks[index] : s.Length > 0 && _mark is { } mark && mark(s);
        return s;
    }

    // The string and its entry, or -1 when it has none: an empty span, or a string the full pool did not add.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private string GetOrAdd(ReadOnlySpan<char> span, out int index)
    {
        index = -1;
        if (span.IsEmpty)
        {
            return string.Empty;
        }

        int hashCode = string.GetHashCode(span, StringComparison.Ordinal);
        uint uHashCode = (uint)hashCode;
        int bucket = (int)(uHashCode % (uint)_buckets.Length);

        for (int i = _buckets[bucket]; i >= 0; i = _entries[i].Next)
        {
            if (_entries[i].HashCode == hashCode && span.Equals(_entries[i].Value.AsSpan(), StringComparison.Ordinal))
            {
                index = i;
                return _entries[i].Value;
            }
        }

        string s = span.ToString();
        if (_count == _maxCount)
        {
            return s;
        }

        if (_count == _entries.Length)
        {
            Resize();
            bucket = (int)(uHashCode % (uint)_buckets.Length);
        }

        index = _count++;
        _entries[index].HashCode = hashCode;
        _entries[index].Next = _buckets[bucket];
        _entries[index].Value = s;
        _buckets[bucket] = index;
        if (_marks is { } marks)
        {
            marks[index] = _mark!(s);
        }

        return s;
    }

    private void Resize()
    {
        int newSize = GetPrime(_entries.Length * 2);
        int[] newBuckets = new int[newSize];
        Array.Fill(newBuckets, -1);
        Entry[] newEntries = new Entry[newSize];

        Array.Copy(_entries, newEntries, _count);
        if (_marks is { } marks)
        {
            Array.Resize(ref marks, newSize);
            _marks = marks;
        }

        for (int i = 0; i < _count; i++)
        {
            int bucket = (int)((uint)newEntries[i].HashCode % (uint)newSize);
            newEntries[i].Next = newBuckets[bucket];
            newBuckets[bucket] = i;
        }

        _buckets = newBuckets;
        _entries = newEntries;
    }

    /// <summary>
    /// Resets and clears all interned strings from the pool, allowing memory recycling.
    /// </summary>
    public void Clear()
    {
        if (_count > 0)
        {
            Array.Fill(_buckets, -1);
            Array.Clear(_entries, 0, _count);
            _count = 0;
        }
    }

    /// <summary>
    /// Gets the current number of unique strings stored in the pool.
    /// </summary>
    public int Count => _count;

    private static int GetPrime(int min)
    {
        int[] primes = { 37, 67, 131, 257, 521, 1031, 2053, 4099, 8209, 16411, 32771, 65537, 131101, 262147 };
        foreach (int prime in primes)
        {
            if (prime >= min) return prime;
        }
        return min | 1;
    }
}
