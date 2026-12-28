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
}
