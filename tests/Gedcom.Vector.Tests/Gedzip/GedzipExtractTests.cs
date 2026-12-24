using System.IO.Compression;
using System.Text;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Gedzip;

public sealed class GedzipExtractTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gedzip-extract-").FullName;
    private readonly string _target;

    public GedzipExtractTests() => _target = Path.Combine(_root, "target");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void WritesTheFilesTheDocumentNames()
    {
        var result = Extract(["media/a/gran%201.jpg", "b.txt"], [("gedcom.ged", "x"), ("media/a/gran 1.jpg", "gran"), ("b.txt", "b"), ("other.txt", "o")]);

        Assert.Equal(["b.txt=b", "media/a/gran 1.jpg=gran"], Files());
        Assert.All(result.Media, item => Assert.Equal(GedzipMediaStatus.Extracted, item.Status));
        Assert.Equal(["@M1@", "@M2@"], result.Media.Select(item => item.RecordXref));
        Assert.Equal(["media/a/gran 1.jpg", "b.txt"], result.Media.Select(item => item.EntryName));
    }

    [Fact]
    public void PackedFilesComeBack()
    {
        string[] payloads = ["media/gran%201.jpg", "media/a b.jpg", @"C:\x\gran.jpg", "file:///x/gran.jpg", "media/Größe.jpg", "/x/100%dead.jpg", "/x/a%2Fb.jpg", "CON.jpg", @"\\server\share\c#.jpg", "https://example.com/a.jpg"];
        using var archive = new MemoryStream();
        var options = new GedzipMediaOptions { Open = path => new MemoryStream(Encoding.UTF8.GetBytes(path)) };
        GedzipAdapter.CreateGedzipWithMedia(Tree(payloads), new GedcomExportWriter(), archive, options);
        var document = GedzipAdapter.ParseGedzip(archive, new GedcomImportAdapter());

        var result = GedzipAdapter.ExtractMedia(archive, document, _target);

        var expected = payloads.Select(payload => GedzipPath.LocalPath(payload, GedcomSpecVersion.Gedcom70)).Where(path => path is not null);
        Assert.Equal(expected, result.Media.Select(item => File.ReadAllText(Path.Combine(_target, item.Path))));
        Assert.All(result.Media, item => Assert.Equal(GedzipMediaStatus.Extracted, item.Status));
        Assert.True(archive.CanRead);
    }

    [Fact]
    public void OneFileOfTwoRecordsIsWrittenOnce()
    {
        var result = Extract(["a.jpg", "a.jpg"], [("a.jpg", "a")]);

        Assert.Equal([GedzipMediaStatus.Extracted, GedzipMediaStatus.Extracted], result.Media.Select(item => item.Status));
        Assert.Equal(["a.jpg=a"], Files());
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("a/../../x")]
    [InlineData("/x")]
    [InlineData(@"..\x")]
    [InlineData(@"C:\x")]
    [InlineData("C:/x")]
    [InlineData("file:///x")]
    [InlineData("a:b")]
    [InlineData("CON")]
    [InlineData("..%2Fx")]
    [InlineData("gedcom.ged")]
    public void NeverWritesOutsideTheFolder(string name)
    {
        Directory.CreateDirectory(_target);

        var result = Extract([name], [(name, "hostile"), ("x", "x"), ("../x", "x")]);

        Assert.Equal(GedzipMediaStatus.NameNotAllowed, Assert.Single(result.Media).Status);
        Assert.Null(result.Media[0].EntryName);
        Assert.Equal([_target], Directory.GetFileSystemEntries(_root, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void NeverReplacesAFile()
    {
        Directory.CreateDirectory(Path.Combine(_target, "folder.jpg"));
        File.WriteAllText(Path.Combine(_target, "a.jpg"), "mine");

        var result = Extract(["a.jpg", "folder.jpg"], [("a.jpg", "theirs"), ("folder.jpg", "theirs")]);

        Assert.All(result.Media, item => Assert.Equal(GedzipMediaStatus.AlreadyExists, item.Status));
        Assert.Equal(["a.jpg=mine"], Files());
    }

    [Fact]
    public void AFileInTheWayOfAFolderIsReported()
    {
        var result = Extract(["media/a", "media/a/b/c.jpg", "d.jpg"], [("media/a", "a"), ("media/a/b/c.jpg", "c"), ("d.jpg", "d")]);

        Assert.Equal([GedzipMediaStatus.Extracted, GedzipMediaStatus.AlreadyExists, GedzipMediaStatus.Extracted], result.Media.Select(item => item.Status));
        Assert.Equal(["d.jpg=d", "media/a=a"], Files());
    }

    [Fact]
    public void ReportsAFileThatIsNotInTheArchive()
    {
        var item = Assert.Single(Extract(["media/a.jpg"], [("a.jpg", "a")]).Media);

        Assert.Equal(("media/a.jpg", null, GedzipMediaStatus.NotFound), (item.Path, item.EntryName, item.Status));
        Assert.False(Directory.Exists(_target));
    }

    [Fact]
    public void FindsAnEntryInAnotherCase()
    {
        var result = Extract(["media/gran.jpg", "b.jpg", "c/d.jpg"], [("media/Gran.jpg", "gran"), ("B.jpg", "large"), ("b.jpg", "small"), (@"c\d.jpg", "d")]);

        Assert.Equal(["b.jpg=small", "c/d.jpg=d", "media/gran.jpg=gran"], Files());
        Assert.Equal(["media/Gran.jpg", "b.jpg", @"c\d.jpg"], result.Media.Select(item => item.EntryName));
    }

    [Fact]
    public void StopsAtTheLimits()
    {
        (string, string)[] entries = [("a", "12345"), ("b", "123456"), ("c", "123"), ("d", "1")];

        AssertLimit(new GedzipExtractOptions { MaxFileBytes = 5 }, "a", "c", "d");
        AssertLimit(new GedzipExtractOptions { MaxTotalBytes = 6 }, "a", "d");
        AssertLimit(new GedzipExtractOptions { MaxFiles = 2 }, "a", "b");
        AssertLimit(new GedzipExtractOptions { MaxFiles = 0 });
        AssertLimit(new GedzipExtractOptions { MaxFileBytes = 6, MaxTotalBytes = 15, MaxFiles = 4 }, "a", "b", "c", "d");

        void AssertLimit(GedzipExtractOptions options, params string[] written)
        {
            var result = Extract(["a", "b", "c", "d"], entries, options);
            Assert.Equal(written, Files().Select(file => file[..1]));
            Assert.All(result.Media, item => Assert.Equal(written.Contains(item.Path) ? GedzipMediaStatus.Extracted : GedzipMediaStatus.LimitExceeded, item.Status));
            if (Directory.Exists(_target))
            {
                Directory.Delete(_target, recursive: true);
            }
        }
    }

    // The runtimes differ in whether they read on after the declared size.
    [Theory]
    [InlineData(CompressionLevel.NoCompression)]
    [InlineData(CompressionLevel.Optimal)]
    public void CountsTheBytesUnpacked(CompressionLevel level)
    {
        var zip = GedzipAdapterTests.DeclareSize(GedzipAdapterTests.Zip(level, ("a", new byte[100_000])), 10);
        using var input = new MemoryStream(zip);

        GedzipAdapter.ExtractMedia(input, Tree("a"), _target, new GedzipExtractOptions { MaxFileBytes = 1000 });

        Assert.All(Files(), file => Assert.True(file.Length < 100));
    }

    [Fact]
    public void WebLinksHaveNoItem() => Assert.Empty(Extract(["https://example.com/a.jpg", ""], [("a.jpg", "a")]).Media);

    [Fact]
    public void ACorruptArchiveThrows()
    {
        using var text = new MemoryStream(Encoding.UTF8.GetBytes("0 HEAD"));
        Assert.Throws<InvalidDataException>(() => GedzipAdapter.ExtractMedia(text, Tree("a"), _target));
        Assert.True(text.CanRead);
    }

    [Fact]
    public void ACorruptEntryIsReportedAndTheOthersAreUnpacked()
    {
        var zip = GedzipAdapterTests.Zip(CompressionLevel.Optimal, ("a", new byte[1000]), ("b", "b"u8.ToArray()));
        zip[GedzipAdapterTests.DataOffset(zip)] = 0xFF;
        using var input = new MemoryStream(zip);

        var result = GedzipAdapter.ExtractMedia(input, Tree("a", "b"), _target);

        Assert.Equal([GedzipMediaStatus.Corrupt, GedzipMediaStatus.Extracted], result.Media.Select(item => item.Status));
        Assert.Equal(["b=b"], Files());
    }

    // Else the second record would show the picture of the first.
    [Fact]
    public void AnEntryOfAnotherFileIsNotTakenInAnotherCase()
    {
        var result = Extract(["media/a.jpg", "media/A.jpg"], [("media/a.jpg", "a")]);

        Assert.Equal([GedzipMediaStatus.Extracted, GedzipMediaStatus.NotFound], result.Media.Select(item => item.Status));
    }

    [Fact]
    public void APathTooLongForTheSystemIsReported()
    {
        var path = string.Join('/', Enumerable.Repeat(new string('a', 200), 170));

        var result = Extract([path, "b"], [(path, "a"), ("b", "b")]);

        Assert.Equal([GedzipMediaStatus.NameNotAllowed, GedzipMediaStatus.Extracted], result.Media.Select(item => item.Status));
    }

    [Fact]
    public void NullEntriesDoNotThrow()
    {
        var document = Tree("a");
        document.Multimedia.Insert(0, null!);
        document.Multimedia[1].Files.Insert(0, null!);
        document.Multimedia[1].Files[1].Translations.Add(null!);
        using var input = new MemoryStream(Zip([("a", "a")]));

        Assert.Single(GedzipAdapter.ExtractMedia(input, document, _target).Media);
    }

    [Fact]
    public void ExtractChecksItsArguments()
    {
        var document = Tree("a");
        Assert.Equal("gedzipStream", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.ExtractMedia(null!, document, _target)).ParamName);
        Assert.Equal("document", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.ExtractMedia(Stream.Null, null!, _target)).ParamName);
        Assert.Equal("targetFolder", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.ExtractMedia(Stream.Null, document, null!)).ParamName);
        Assert.Equal("targetFolder", Assert.Throws<ArgumentException>(() => GedzipAdapter.ExtractMedia(Stream.Null, document, "")).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => new GedzipExtractOptions { MaxFileBytes = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new GedzipExtractOptions { MaxTotalBytes = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new GedzipExtractOptions { MaxFiles = -1 });
    }

    private static GedcomDocument Tree(params string[] payloads)
    {
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom70 };
        foreach (var payload in payloads)
        {
            document.Multimedia.Add(new MultimediaRecord
            {
                Xref = $"@M{document.Multimedia.Count + 1}@",
                Files = { new MultimediaFile { Path = payload, Format = "image/jpeg" } },
            });
        }

        return document;
    }

    private GedzipExtractResult Extract(string[] payloads, (string Name, string Text)[] entries, GedzipExtractOptions? options = null)
    {
        using var input = new MemoryStream(Zip(entries));
        return GedzipAdapter.ExtractMedia(input, Tree(payloads), _target, options);
    }

    private static byte[] Zip((string Name, string Text)[] entries) =>
        GedzipAdapterTests.Zip(CompressionLevel.Optimal, [.. entries.Select(entry => (entry.Name, Encoding.UTF8.GetBytes(entry.Text)))]);

    // "path=content" of each file under the target, sorted.
    private IEnumerable<string> Files() => !Directory.Exists(_target)
        ? []
        : Directory.GetFiles(_target, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(_target, file).Replace('\\', '/') + "=" + File.ReadAllText(file))
            .Order(StringComparer.Ordinal);
}
