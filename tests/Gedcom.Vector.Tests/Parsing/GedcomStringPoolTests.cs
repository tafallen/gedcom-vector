using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

public class GedcomStringPoolTests
{
    [Fact]
    public void GrowingKeepsEveryStringAndEmptyIsNotPooled()
    {
        var pool = new GedcomStringPool(capacity: 4);

        Assert.Equal(string.Empty, pool.GetOrAdd(ReadOnlySpan<char>.Empty));

        var s1 = pool.GetOrAdd("Test1".AsSpan());
        var s2 = pool.GetOrAdd("Test1".AsSpan());
        Assert.Same(s1, s2);

        // Add enough strings to force pool resize
        for (int i = 0; i < 50; i++)
        {
            var str = pool.GetOrAdd($"Item{i}".AsSpan());
            var repeat = pool.GetOrAdd($"Item{i}");
            Assert.Same(str, repeat);
        }
    }

    [Fact]
    public void ClearResetsThePool()
    {
        var pool = new GedcomStringPool();
        string s1 = pool.GetOrAdd("INDI");
        string s2 = pool.GetOrAdd("FAM");

        Assert.Equal(2, pool.Count);
        Assert.Same(s1, pool.GetOrAdd("INDI"));

        // Clear pool
        pool.Clear();
        Assert.Equal(0, pool.Count);

        string s3 = pool.GetOrAdd("INDI");
        Assert.Equal(1, pool.Count);
        Assert.Equal("INDI", s3);
    }
}
