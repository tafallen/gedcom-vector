using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

public class GedcomTagPoolTests
{
    [Fact]
    public void TagsInOneSlotTakeTurns()
    {
        var plain = (from a in Enumerable.Range('A', 26) from b in Enumerable.Range('A', 26) from c in Enumerable.Range('A', 26)
                     select new string([(char)a, (char)b, (char)c])).ToLookup(tag => GedcomTagPool.Slot(tag));
        var (marked, unmarked) = (from a in Enumerable.Range('A', 26) from digit in Enumerable.Range('0', 10)
                                  let tag = new string(['_', (char)a, (char)digit])
                                  let other = plain[GedcomTagPool.Slot(tag)].FirstOrDefault(t => t != "SEX")
                                  where other is not null
                                  select (tag, other)).First();
        var pool = NewPool();
        var first = pool.GetOrAdd(marked, out _);
        var second = pool.GetOrAdd(unmarked, out _);

        for (var i = 0; i < 3; i++)
        {
            Assert.Same(first, pool.GetOrAdd(new string(marked.AsSpan()), out var mark));
            Assert.True(mark);
            Assert.Same(second, pool.GetOrAdd(new string(unmarked.AsSpan()), out mark));
            Assert.False(mark);
        }

        Assert.Equal((marked, unmarked), (first, second));
    }

    [Fact]
    public void MoreTagsThanSlots()
    {
        var pool = NewPool();
        var given = new Dictionary<string, string>();
        for (var round = 0; round < 2; round++)
        {
            for (var i = 0; i < 1000; i++)
            {
                foreach (var tag in new[] { "_T" + i, "T" + i })
                {
                    var pooled = pool.GetOrAdd(tag, out var marked);

                    Assert.Equal(tag, pooled);
                    Assert.Equal(tag[0] == '_', marked);
                    if (!given.TryAdd(tag, pooled))
                    {
                        Assert.Same(given[tag], pooled);
                    }
                }
            }
        }
    }

    [Fact]
    public void AnEmptyTagIsNotLookedUp()
    {
        Assert.Same(string.Empty, NewPool().GetOrAdd(default, out var marked));
        Assert.False(marked);
    }

    [Fact]
    public void AHitDoesNotAllocate()
    {
        var pool = NewPool();
        pool.GetOrAdd("BIRT", out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            pool.GetOrAdd("BIRT", out _);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static GedcomTagPool NewPool() => new(GedcomStructureReader.IsPooledTag);
}
