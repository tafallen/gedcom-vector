using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// The pool of one typed read's line values (2.1 Plan 4): equal values of the tags the structure reader pools share one
/// instance. A fixed table of slots, one string each, chosen by a hash of the value: a hit costs one hash, one load and
/// one comparison, and a value whose slot holds another replaces it, so the table bounds the pool and a value seen
/// often stays shared. The hash is a cheap one of the length and the first and last characters, not randomized like
/// <see cref="string.GetHashCode(ReadOnlySpan{char})"/>: values made to collide only replace each other, which costs
/// what a read without the pool costs.
/// </summary>
internal sealed class GedcomValuePool
{
    private readonly string?[] _slots;
    private readonly int _mask;

    /// <summary>Initializes a new instance of the <see cref="GedcomValuePool"/> class.</summary>
    /// <param name="size">The number of slots, rounded up to a power of two: the most values the pool holds.</param>
    public GedcomValuePool(int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        _slots = new string?[(int)BitOperations.RoundUpToPowerOf2((uint)size)];
        _mask = _slots.Length - 1;
    }

    /// <summary>Gets the number of values in the pool (a test counter).</summary>
    public int Count { get; private set; }

    /// <summary>Gets the pooled string equal to <paramref name="span"/>, putting it in its slot when that holds another.</summary>
    public string GetOrAdd(ReadOnlySpan<char> span)
    {
        if (span.IsEmpty)
        {
            return string.Empty;
        }

        ref var slot = ref _slots[Hash(span) & _mask];
        var pooled = slot;
        if (pooled is not null && span.SequenceEqual(pooled))
        {
            return pooled;
        }

        if (pooled is null)
        {
            Count++;
        }

        return slot = span.ToString();
    }

    // The length and the first and last four characters (fewer for a shorter value), mixed so the low bits the slot mask
    // keeps depend on all of them.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Hash(ReadOnlySpan<char> span)
    {
        ref var start = ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(span));
        ulong first;
        ulong last;
        if (span.Length >= 4)
        {
            first = Unsafe.ReadUnaligned<ulong>(ref start);
            last = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref start, (span.Length - 4) * 2));
        }
        else
        {
            first = span[0];
            last = ((ulong)span[^1] << 16) | span[span.Length >> 1];
        }

        var hash = (first * 0x9E3779B97F4A7C15ul) ^ BitOperations.RotateLeft(last * 0xC2B2AE3D27D4EB4Ful, 31) ^ (uint)span.Length;
        hash *= 0x9E3779B97F4A7C15ul;
        return (int)(hash >> 32);
    }
}
