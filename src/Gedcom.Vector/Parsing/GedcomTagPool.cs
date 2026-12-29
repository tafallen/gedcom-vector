namespace Gedcom.Vector.Parsing;

/// <summary>
/// The pool of a structure reader's tags: one instance for equal tags, each with a mark given once, as it is added. A file
/// has a few dozen distinct tags, so a small table with one tag per slot answers nearly every lookup with one comparison. A
/// tag whose slot holds another comes from the <see cref="GedcomStringPool"/> behind the table and takes the slot.
/// </summary>
/// <param name="mark">Whether a tag is marked.</param>
internal sealed class GedcomTagPool(Func<string, bool> mark)
{
    /// <summary>The slots of the table, a power of two. Few, because a reader is also made for a single piece of text.</summary>
    internal const int Slots = 128;

    private readonly (string? Tag, bool Marked)[] _slots = new (string?, bool)[Slots];
    private readonly GedcomStringPool _tags = new(64, mark);

    /// <summary>Gets the pooled string equal to <paramref name="tag"/>, and whether it is marked (false for an empty tag).</summary>
    public string GetOrAdd(ReadOnlySpan<char> tag, out bool marked)
    {
        if (tag.IsEmpty)
        {
            marked = false;
            return string.Empty;
        }

        ref var slot = ref _slots[Slot(tag)];
        if (slot.Tag is not { } pooled || !tag.SequenceEqual(pooled))
        {
            pooled = _tags.GetOrAdd(tag, out marked);
            slot = (pooled, marked);
            return pooled;
        }

        marked = slot.Marked;
        return pooled;
    }

    /// <summary>The slot of a tag that is not empty, from its length and its first, second and last characters.</summary>
    internal static int Slot(ReadOnlySpan<char> tag)
    {
        var second = tag.Length > 1 ? tag[1] : 0;
        return ((((tag[0] * 31) + second) * 31) + (tag[^1] * 7) + tag.Length) & (Slots - 1);
    }
}
