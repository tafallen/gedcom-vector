using Gedcom.Vector.Model;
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
