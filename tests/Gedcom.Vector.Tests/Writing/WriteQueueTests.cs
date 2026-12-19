using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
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

/// <summary>
/// What a write leaves in the shared pools. These tests count this thread's allocations and look into a shared pool,
/// so they run with no other test running.
/// </summary>
[Collection(AllocationBudgetGroup.Name)]
public class WriteQueuePoolTests
{
    // The largest array the pool keeps, in bytes.
    private const int MaxPooledBytes = 1024 * 1024;

    [Fact]
    public void AHugeWriteLeavesNoLargeArrayInThePool()
    {
        const int Individuals = 200_000;
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom551 };
        for (var i = 1; i <= Individuals; i++)
        {
            document.Individuals.Add(new Individual { Xref = "@I" + i + "@" });
        }

        var notReturned = WriteQueue.LargeArraysNotReturned;
        GedcomDocumentWriter.Write(document, Stream.Null);

        Assert.True(WriteQueue.LargeArraysNotReturned > notReturned);

        // The level-0 queue grew through every array length from the initial 16 to the one that holds every record. Each
        // length over 1 MiB must be absent from the pool: renting it allocates a new array.
        var itemSize = Unsafe.SizeOf<WriteItem>();
        for (var length = 16; length < Individuals * 2; length *= 2)
        {
            if ((long)length * itemSize <= MaxPooledBytes)
            {
                continue;
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            var rented = ArrayPool<WriteItem>.Shared.Rent(length);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.True(allocated >= (long)rented.Length * itemSize, $"An array of {length:N0} items was in the pool.");
        }
    }

    [Fact]
    public void AWriteThatThrowsReturnsItsArrays()
    {
        var text = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n");
        for (var i = 1; i <= 2000; i++)
        {
            text.Append(CultureInfo.InvariantCulture, $"0 @I{i}@ INDI\n1 NAME John{i} /Doe/\n1 SEX M\n1 BIRT\n2 DATE 1 JAN 1900\n1 FAMS @F{i}@\n");
        }

        var document = WriterTestHelper.Read(text.Append("0 TRLR\n").ToString());
        var first = AllocationBudgetGroup.MeasureSmallest(() => GedcomDocumentWriter.Write(document, Stream.Null));

        // A garbage collection can trim the shared pools between two writes, and the next write then allocates its
        // arrays again whatever the throw did; other tests running at the same time make that likely. A throw that
        // keeps its arrays makes every attempt allocate them, so one attempt within the budget is enough.
        const int Attempts = 5;
        var next = long.MaxValue;
        for (var attempt = 0; attempt < Attempts && next > first + (first / 100); attempt++)
        {
            Assert.Throws<IOException>(() => GedcomDocumentWriter.Write(document, new ThrowingStream(3)));

            var before = GC.GetAllocatedBytesForCurrentThread();
            GedcomDocumentWriter.Write(document, Stream.Null);
            next = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.True(next <= first + (first / 100), $"The write after a throw allocated {next:N0} bytes; the smallest write before it {first:N0}.");
    }

    // A stream that throws on its nth write.
    private sealed class ThrowingStream(int failingWrite) : Stream
    {
        private int _writes;

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (++_writes == failingWrite)
            {
                throw new IOException("The disk is full.");
            }
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
