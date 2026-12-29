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

    /// <summary>A file made so that its xrefs collide costs one change of hash; the pool still gives the same strings and marks.</summary>
    [Fact]
    public void CollidingKeysChangeTheHashOnce()
    {
        var marked = new List<string>();
        var pool = new GedcomStringPool(16, key =>
        {
            marked.Add(key);
            return key[0] < 'N';
        });
        var keys = Enumerable.Range(0, 50).Select(i => (char)('A' + (i % 26)) + "I" + i).ToList();
        var given = keys.ConvertAll(key => pool.GetOrAdd(key, out _));
        Assert.False(pool.UsesRandomizedHash);

        foreach (var key in CollidingKeys(8))
        {
            keys.Add(key);
            given.Add(pool.GetOrAdd(key, out var mark));
            Assert.Equal(key[0] < 'N', mark);
        }

        Assert.True(pool.UsesRandomizedHash);
        for (var i = 0; i < keys.Count; i++)
        {
            Assert.Equal(keys[i], given[i]);
            Assert.Same(given[i], pool.GetOrAdd(new string(keys[i].AsSpan()), out var mark));
            Assert.Same(given[i], pool.GetOrAdd(new string(keys[i].AsSpan())));
            Assert.Equal(keys[i][0] < 'N', mark);
        }

        Assert.Equal(keys, marked);
    }

    [Fact]
    public void AFewCollisionsKeepTheCheapHash()
    {
        var pool = new GedcomStringPool();
        var colliding = CollidingKeys(6);
        var keys = colliding.GetRange(0, 33);

        // The last key walks the 32 before it, which is the limit.
        var given = keys.ConvertAll(key => pool.GetOrAdd(key));

        Assert.False(pool.UsesRandomizedHash);
        for (var i = 0; i < keys.Count; i++)
        {
            Assert.Equal(keys[i], given[i]);
            Assert.Same(given[i], pool.GetOrAdd(new string(keys[i].AsSpan())));
        }

        Assert.False(pool.UsesRandomizedHash);
        Assert.Equal(colliding[33], pool.GetOrAdd(colliding[33]));
        Assert.True(pool.UsesRandomizedHash);
        Assert.All(given, key => Assert.Same(key, pool.GetOrAdd(new string(key.AsSpan()))));
    }

    [Fact]
    public void OrdinaryXrefsKeepTheCheapHash()
    {
        var pool = new GedcomStringPool(capacity: 4);
        var random = new Random(19);
        var bytes = new byte[16];
        for (var i = 1; i <= 200_000; i++)
        {
            pool.GetOrAdd($"@I{i}@");
            if (i <= 100_000)
            {
                pool.GetOrAdd($"@F{i}@");
            }

            if (i <= 50_000)
            {
                random.NextBytes(bytes);
                pool.GetOrAdd("@" + Convert.ToHexString(bytes) + "@");
            }
        }

        Assert.False(pool.UsesRandomizedHash);
    }

    // 2^pairs keys with one hash. The hash carries nothing but its 32 bits from character to character, so two strings that
    // collide after a prefix can stand for each other in any longer key.
    private static List<string> CollidingKeys(int pairs)
    {
        var random = new Random(23);
        var keys = new List<string> { "" };
        for (var pair = 0; pair < pairs; pair++)
        {
            var (a, b) = CollidingPair(keys[0], random);
            keys = [.. keys.Select(key => key + a), .. keys.Select(key => key + b)];
        }

        Assert.Single(keys.Select(key => GedcomStringPool.CheapHash(key)).Distinct());
        Assert.Equal(1 << pairs, keys.Distinct().Count());
        return keys;
    }

    // Seven letters: 400,000 strings of five gave no collision.
    private static (string A, string B) CollidingPair(string prefix, Random random)
    {
        var seen = new Dictionary<int, string>();
        while (true)
        {
            var text = string.Create(7, random, static (span, r) =>
            {
                foreach (ref var c in span)
                {
                    c = (char)('A' + r.Next(26));
                }
            });
            var hash = GedcomStringPool.CheapHash(prefix + text);
            if (!seen.TryAdd(hash, text) && seen[hash] != text)
            {
                return (seen[hash], text);
            }
        }
    }
}
