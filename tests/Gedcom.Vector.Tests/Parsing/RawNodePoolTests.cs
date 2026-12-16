using System.Globalization;
using System.Text;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Tests.Corpus;
using Gedcom.Vector.Tests.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

public class RawNodePoolTests
{
    private const string SmokePrefix = "smoke/";

    /// <summary>The smoke files (always) and the public corpus text files on disk, the downloaded ones when present.</summary>
    public static TheoryData<string> Files()
    {
        var data = new TheoryData<string>();
        foreach (var file in CorpusPaths.SmokeFiles())
        {
            data.Add(SmokePrefix + Path.GetFileName(file));
        }

        foreach (var file in PublicCorpus.Present.Where(f => !PublicCorpus.IsGedzip(f.Path)))
        {
            data.Add(file.Path);
        }

        return data;
    }

    // Every raw structure the model keeps reads the same after the read as when it was kept, so the pool never hands
    // out a kept structure or one below it again; and every structure the model holds was kept.
    [Theory]
    [MemberData(nameof(Files))]
    public void EveryKeptStructureIsUnchangedAfterTheRead(string file)
    {
        var path = file.StartsWith(SmokePrefix, StringComparison.Ordinal)
            ? CorpusPaths.SmokeFile(file[SmokePrefix.Length..])
            : PublicCorpus.Present.Single(f => f.Path == file).FullPath;
        var snapshots = new Dictionary<GedcomStructure, string>(ReferenceEqualityComparer.Instance);
        GedcomDocument document;
        using (var stream = new MemoryStream(File.ReadAllBytes(path), writable: false))
        {
            document = GedcomDocumentReader.Read(stream, new GedcomReadOptions(), kept: node => snapshots.TryAdd(node, Text(node))).Document;
        }

        var problems = new List<string>();
        foreach (var (node, before) in snapshots)
        {
            if (Text(node) != before)
            {
                problems.Add("the kept structure first read at line " + Line(node, before) + " changed");
            }
        }

        foreach (var held in ModelAssert.HeldStructures(document))
        {
            if (!snapshots.ContainsKey(held))
            {
                problems.Add("the model holds the structure at line " + Line(held, null) + " but it was never kept");
            }
        }

        Assert.True(problems.Count == 0, problems.Count + " problem(s): " + string.Join("; ", problems.Take(10)));
    }

    [Fact]
    public void ReturnTreeHandsTheNodesAndTheirArraysOutAgain()
    {
        var pool = new RawNodePool();
        var root = pool.Rent();
        root.Tag = "INDI";
        root.Xref = "@I1@";
        root.ExtensionUri = "https://example.com/x";
        root.SourceLine = 3;
        var child = pool.Rent();
        child.Tag = "NAME";
        child.Value = "x";
        child.ValueIsPointer = true;
        var array = pool.RentArray(1);
        array[0] = child;
        root.SetChildren(array);

        pool.ReturnTree(root);

        var first = pool.Rent();
        var second = pool.Rent();
        Assert.Equal(2, new HashSet<GedcomStructure>([first, second, root, child], ReferenceEqualityComparer.Instance).Count);
        Assert.Same(array, pool.RentArray(1));
        foreach (var node in new[] { first, second })
        {
            Assert.Equal("", node.Tag);
            Assert.Null(node.Xref);
            Assert.Null(node.Value);
            Assert.False(node.ValueIsPointer);
            Assert.Null(node.ExtensionUri);
            Assert.Null(node.SourceLine);
            Assert.Equal(0, node.ChildCount);
            Assert.False(node.IsKept);
        }
    }

    [Fact]
    public void ReturnTreeSkipsAKeptStructureAndEverythingBelowIt()
    {
        var pool = new RawNodePool();
        var root = Node(pool, "INDI");
        var kept = Node(pool, "_X");
        var below = Node(pool, "_Y");
        Attach(pool, kept, below);
        Attach(pool, root, kept);
        pool.Keep(kept);

        pool.ReturnTree(root);

        Assert.Same(root, pool.Rent());
        Assert.NotSame(kept, pool.Rent());
        Assert.Equal("_X", kept.Tag);
        Assert.Same(below, Assert.Single(kept.Children));
        Assert.Equal("_Y", below.Tag);
    }

    [Fact]
    public void ReturnTreeTakesNothingBackFromAKeptRecord()
    {
        var pool = new RawNodePool();
        var record = Node(pool, "_REC");
        pool.Keep(record);

        pool.ReturnTree(record);

        Assert.NotSame(record, pool.Rent());
        Assert.Equal("_REC", record.Tag);
    }

    private static GedcomStructure Node(RawNodePool pool, string tag)
    {
        var node = pool.Rent();
        node.Tag = tag;
        return node;
    }

    private static void Attach(RawNodePool pool, GedcomStructure parent, GedcomStructure child)
    {
        var array = pool.RentArray(1);
        array[0] = child;
        parent.SetChildren(array);
    }

    // The structure's text as the writer writes it (when it is writable), and every member the text leaves out.
    private static string Text(GedcomStructure node)
    {
        var text = new StringBuilder();
        try
        {
            text.Append(node.ToGedcomText(GedcomSpecVersion.Gedcom70));
        }
        catch (InvalidOperationException)
        {
            text.Append("(not writable)\n");
        }

        Members(node, 0, text);
        return text.ToString();
    }

    private static void Members(GedcomStructure node, int depth, StringBuilder text)
    {
        text.Append(depth.ToString(CultureInfo.InvariantCulture)).Append('|').Append(node.Tag).Append('|').Append(node.Xref)
            .Append('|').Append(node.Value).Append('|').Append(node.ValueIsPointer).Append('|').Append(node.ExtensionUri)
            .Append('|').Append(node.SourceLine?.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var child in node.ChildSpan)
        {
            Members(child, depth + 1, text);
        }
    }

    // The line from the snapshot when there is one, since the node itself may have been reused.
    private static string Line(GedcomStructure node, string? snapshot)
    {
        if (snapshot is not null)
        {
            var members = snapshot.Split('\n').First(l => l.StartsWith("0|", StringComparison.Ordinal)).Split('|');
            return members[^1].Length == 0 ? "?" : members[^1];
        }

        return node.SourceLine?.ToString(CultureInfo.InvariantCulture) ?? "?";
    }
}
