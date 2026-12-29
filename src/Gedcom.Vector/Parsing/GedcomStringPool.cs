using System;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// A fast span-based string pool that gives one instance for equal strings without allocating on a hit. The reader has one
/// for tags and one for xrefs and pointers; values have a <see cref="GedcomValuePool"/>.
/// The hash is a cheap one at first, which short keys favour. It is the same in every process, so a file can be made whose
/// keys all collide: a lookup that walks more than <see cref="MaxSteps"/> entries therefore changes the pool, once and for
/// good, to the randomized hash of <see cref="string.GetHashCode(ReadOnlySpan{char})"/>.
/// </summary>
internal sealed class GedcomStringPool
{
    /// <summary>The most entries a lookup walks with the cheap hash.</summary>
    internal const int MaxSteps = 100;

    private struct Entry
    {
        public int HashCode;
        public int Next;
        public string Value;
    }

    private int[] _buckets;
    private Entry[] _entries;
    private int _count;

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

    /// <summary>Gets a value indicating whether colliding keys have changed the pool to the randomized hash (a test counter).</summary>
    internal bool UsesRandomizedHash { get; private set; }

    /// <summary>The hash the pool starts with: FNV-1a over every character, its high bits folded into the low ones.</summary>
    internal static int CheapHash(ReadOnlySpan<char> key)
    {
        var hash = 2166136261;
        foreach (var c in key)
        {
            hash = (hash ^ c) * 16777619;
        }

        return (int)(hash ^ (hash >> 15));
    }

    /// <summary>
    /// Gets an interned string for the provided character span.
    /// </summary>
    public string GetOrAdd(ReadOnlySpan<char> span)
    {
        if (span.IsEmpty)
        {
            return string.Empty;
        }

        // Not _entries[Find(...)]: that reads the array before Find may replace it.
        int index = Find(span);
        return _entries[index].Value;
    }

    /// <summary>
    /// Gets an interned string for the provided character span, and whether the mark of a pool constructed with one
    /// holds for it (false for an empty span, or without a mark).
    /// </summary>
    public string GetOrAdd(ReadOnlySpan<char> span, out bool marked)
    {
        if (span.IsEmpty)
        {
            marked = false;
            return string.Empty;
        }

        int index = Find(span);
        marked = _marks is { } marks && marks[index];
        return _entries[index].Value;
    }

    // Returns the entry of a string, adding it when it is not in the pool.
    private int Find(ReadOnlySpan<char> span)
    {
        int hashCode = Hash(span);
        int bucket = (int)((uint)hashCode % (uint)_buckets.Length);
        int steps = 0;
        for (int i = _buckets[bucket]; i >= 0; i = _entries[i].Next)
        {
            if (_entries[i].HashCode == hashCode && span.Equals(_entries[i].Value.AsSpan(), StringComparison.Ordinal))
            {
                return i;
            }

            if (++steps > MaxSteps && !UsesRandomizedHash)
            {
                UseRandomizedHash();
                return Find(span);
            }
        }

        return Add(span, hashCode);
    }

    private int Hash(ReadOnlySpan<char> span) =>
        UsesRandomizedHash ? string.GetHashCode(span, StringComparison.Ordinal) : CheapHash(span);

    // Entries keep their index, so the strings given out and their marks stay as they are.
    private void UseRandomizedHash()
    {
        UsesRandomizedHash = true;
        for (int i = 0; i < _count; i++)
        {
            _entries[i].HashCode = Hash(_entries[i].Value);
        }

        Array.Fill(_buckets, -1);
        Link(_entries, _buckets);
    }

    // Adds a string not in the pool and returns its entry.
    private int Add(ReadOnlySpan<char> span, int hashCode)
    {
        string s = span.ToString();
        if (_count == _entries.Length)
        {
            Resize();
        }

        int bucket = (int)((uint)hashCode % (uint)_buckets.Length);
        int index = _count++;
        _entries[index].HashCode = hashCode;
        _entries[index].Next = _buckets[bucket];
        _entries[index].Value = s;
        _buckets[bucket] = index;
        if (_marks is { } marks)
        {
            marks[index] = _mark!(s);
        }

        return index;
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

        Link(newEntries, newBuckets);
        _buckets = newBuckets;
        _entries = newEntries;
    }

    // Puts every entry in its bucket; the buckets are empty.
    private void Link(Entry[] entries, int[] buckets)
    {
        for (int i = 0; i < _count; i++)
        {
            int bucket = (int)((uint)entries[i].HashCode % (uint)buckets.Length);
            entries[i].Next = buckets[bucket];
            buckets[bucket] = i;
        }
    }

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
