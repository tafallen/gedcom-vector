using System.Runtime.CompilerServices;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

public class WriteQueueTests
{
    // More than the initial capacity of 16, so the queue grows at least twice.
    private const int ItemCount = 40;

    private static WriteItem Item(int order) =>
        WriteItem.ForExtension(new GedcomStructure { Tag = "_X" + order }, order);

    [Fact]
    public void GrowingKeepsItemOrderAndSequence()
    {
        using var queue = new WriteQueue();
        for (var i = 0; i < ItemCount; i++)
        {
            queue.Add(Item(i));
        }

        Assert.Equal(ItemCount, queue.Count);
        Assert.Equal(ItemCount, queue.Items.Length);
        for (var i = 0; i < ItemCount; i++)
        {
            Assert.Equal(i, queue[i].Sequence);
            Assert.Equal(i, queue[i].Order);
            Assert.Equal("_X" + i, queue[i].Structure!.Tag);
        }
    }

    [Fact]
    public void ClearAfterGrowingEmptiesTheQueueAndRestartsTheSequence()
    {
        using var queue = new WriteQueue();
        for (var i = 0; i < ItemCount; i++)
        {
            queue.Add(Item(i));
        }

        queue.Clear();

        Assert.Equal(0, queue.Count);
        Assert.True(queue.Items.IsEmpty);
        queue.Add(Item(7));
        Assert.Equal(1, queue.Count);
        Assert.Equal(0, queue[0].Sequence);
        Assert.Equal("_X7", queue[0].Structure!.Tag);
    }

    [Fact]
    public void SortOrdersBySourceOrderAndKeepsQueueOrderForTies()
    {
        using var queue = new WriteQueue();
        for (var i = ItemCount - 1; i >= 0; i--)
        {
            queue.Add(Item(i / 2));
        }

        queue.Sort();

        Assert.True(WriteItem.IsSorted(queue.Items));
        for (var i = 1; i < queue.Count; i++)
        {
            Assert.True(queue[i - 1].Order < queue[i].Order || queue[i - 1].Sequence < queue[i].Sequence);
        }
    }

    // Sort uses the stack for up to 32 items and a pooled array above that.
    [Fact]
    public void SortMatchesAStableSortForEveryKindOfOrder()
    {
        int?[] orders = [null, int.MinValue, -1, 0, 1, 2, int.MaxValue];
        var random = new Random(1);
        using var queue = new WriteQueue();
        for (var count = 0; count <= 100; count++)
        {
            queue.Clear();
            var plain = new List<(int? Order, GedcomStructure Structure)>();
            for (var i = 0; i < count; i++)
            {
                var order = orders[random.Next(orders.Length)];
                var structure = new GedcomStructure { Tag = "_X" };
                plain.Add((order, structure));
                queue.Add(WriteItem.ForExtension(structure, order));
            }

            queue.Sort();

            var expected = plain.OrderBy(p => p.Order is null).ThenBy(p => p.Order).Select(p => p.Structure);
            Assert.Equal(expected, queue.Items.ToArray().Select(i => i.Structure!), ReferenceEqualityComparer.Instance);
        }
    }

    // The level-0 queue holds every record of a document, so a larger item costs every write.
    [Fact]
    public void AnItemTakes64Bytes() => Assert.Equal(64, Unsafe.SizeOf<WriteItem>());

    [Fact]
    public void ArrangeMatchesThePlainAlgorithm()
    {
        var random = new Random(1);
        var map = RecordMaps.RepositoryMap;
        var rules = map.Rules;
        using var queue = new WriteQueue();
        for (var round = 0; round < 3_000; round++)
        {
            queue.Clear();
            var plain = new List<(int List, int Index, int? Order, int Sequence)>();
            for (var list = 0; list < 3; list++)
            {
                var elements = new RepositoryRecord[random.Next(6)];
                var kinds = new int[elements.Length];
                var kindCount = random.Next(1, 4);
                for (var i = 0; i < elements.Length; i++)
                {
                    // The last kind is not written.
                    elements[i] = new RepositoryRecord { SourceOrder = random.Next(3) == 0 ? null : (round % 2 * i * 4) + random.Next(5) };
                    kinds[i] = random.Next(kindCount);
                }

                int? next = null;
                var orders = new int?[elements.Length];
                for (var i = elements.Length - 1; i >= 0; i--)
                {
                    if (kinds[i] < 2)
                    {
                        orders[i] = next = elements[i].SourceOrder ?? next;
                    }
                }

                for (var kind = 0; kind < 2; kind++)
                {
                    for (var i = 0; i < elements.Length; i++)
                    {
                        if (kinds[i] == kind)
                        {
                            plain.Add((list, i, orders[i], queue.Count));
                            var id = queue.Enter(elements, elements, oneRule: kindCount == 1);
                            queue.Add(WriteItem.ForElement(elements[i], map, rules[0], list + ":" + i, false, null, id, i));
                        }
                    }
                }
            }

            var sorted = plain.OrderBy(p => p.Order is null).ThenBy(p => p.Order).ThenBy(p => p.Sequence).ToList();
            var inListOrder = plain.GroupBy(p => p.List).ToDictionary(g => g.Key, g => new Queue<int>(g.Select(p => p.Index).Order()));
            var expected = sorted.Select(p => p.List + ":" + inListOrder[p.List].Dequeue()).ToArray();

            queue.Arrange();

            Assert.Equal(expected, queue.Items.ToArray().Select(i => i.Value));
        }
    }

    [Fact]
    public void DisposingTwiceIsHarmless()
    {
        var queue = new WriteQueue();
        for (var i = 0; i < ItemCount; i++)
        {
            queue.Add(Item(i));
        }

        queue.Dispose();
        queue.Dispose();

        Assert.Equal(0, queue.Count);
        Assert.True(queue.Items.IsEmpty);
    }

    [Fact]
    public void DisposingAnUnusedQueueIsHarmless()
    {
        var queue = new WriteQueue();

        queue.Dispose();
        queue.Dispose();

        Assert.Equal(0, queue.Count);
    }
}
