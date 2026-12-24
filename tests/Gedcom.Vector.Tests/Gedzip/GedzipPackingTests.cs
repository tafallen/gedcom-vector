using System.IO.Compression;
using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Gedzip;

public class GedzipPackingTests
{
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";

    private readonly GedcomExportWriter _writer = new();

    [Fact]
    public void PacksAFileUnderItsPath()
    {
        var packed = Pack(Tree("media/gran%201.jpg"), ("media/gran 1.jpg", "gran"));

        Assert.Equal("gran", packed.Entries["media/gran 1.jpg"]);
        Assert.Equal("media/gran%201.jpg", Assert.Single(packed.Payloads));
        AssertItem(packed, "@M1@", "media/gran 1.jpg", "media/gran 1.jpg", GedzipMediaStatus.Packed);
        Assert.Null(packed.Result.Write.Conversion);
    }

    [Theory]
    [InlineData(@"C:\Pictures\gran.jpg", @"C:\Pictures\gran.jpg", "media/gran.jpg")]
    [InlineData("file:///home/me/gran.jpg", "/home/me/gran.jpg", "media/gran.jpg")]
    [InlineData("../gran.jpg", "../gran.jpg", "media/gran.jpg")]
    [InlineData("gedcom.ged", "gedcom.ged", "media/gedcom.ged")]
    public void RenamesAFileThatAnArchiveCannotHold(string payload, string path, string entry)
    {
        var packed = Pack(Tree(payload), (path, "gran"));

        Assert.Equal("gran", packed.Entries[entry]);
        Assert.Equal(entry, Assert.Single(packed.Payloads));
        AssertItem(packed, "@M1@", path, entry, GedzipMediaStatus.Renamed);
    }

    [Fact]
    public void EscapesAPayloadThatIsNoUrl()
    {
        var packed = Pack(Tree("media/gran 1.jpg"), ("media/gran 1.jpg", "gran"));

        Assert.Equal("media/gran%201.jpg", Assert.Single(packed.Payloads));
        AssertItem(packed, "@M1@", "media/gran 1.jpg", "media/gran 1.jpg", GedzipMediaStatus.Packed);
    }

    [Fact]
    public void PacksEmbeddedFilesOf551()
    {
        var document = WriterTestHelper.Read(Head551 + "0 @I1@ INDI\n1 OBJE\n2 FILE C:\\Pictures\\gran.jpg\n3 FORM jpg\n0 TRLR\n");

        var packed = Pack(document, (@"C:\Pictures\gran.jpg", "gran"));

        Assert.Equal("gran", packed.Entries["media/gran.jpg"]);
        Assert.Equal("media/gran.jpg", Assert.Single(packed.Payloads));
        _writer.WriteToString(document, new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70 }, out var expected);
        Assert.NotEmpty(packed.Result.Write.Conversion!.Entries);
        Assert.Equal(expected.Conversion!.Entries.Count, packed.Result.Write.Conversion.Entries.Count);
    }

    [Fact]
    public void PacksTranslations()
    {
        var document = Tree("media/gran.wav");
        document.Multimedia[0].Files[0].Translations.Add(new MultimediaFileTranslation { Path = @"C:\x\gran.mp3", Format = "audio/mpeg" });

        var packed = Pack(document, ("media/gran.wav", "wav"), (@"C:\x\gran.mp3", "mp3"));

        Assert.Equal(("wav", "mp3"), (packed.Entries["media/gran.wav"], packed.Entries["media/gran.mp3"]));
        Assert.Equal(["media/gran.wav", "media/gran.mp3"], packed.Payloads);
        Assert.Equal([GedzipMediaStatus.Packed, GedzipMediaStatus.Renamed], packed.Result.Media.Select(item => item.Status));
    }

    [Fact]
    public void LeavesWebLinksAlone()
    {
        var packed = Pack(Tree("https://example.com/gran.jpg"));

        Assert.Empty(packed.Opened);
        Assert.Empty(packed.Result.Media);
        Assert.Equal("https://example.com/gran.jpg", Assert.Single(packed.Payloads));
    }

    [Theory]
    [InlineData("media/gran.jpg", "media/gran.jpg")]
    [InlineData("file:///home/me/gran.jpg", "/home/me/gran.jpg")]
    public void ReportsAFileThatIsNotFound(string payload, string path)
    {
        var packed = Pack(Tree(payload));

        Assert.Equal("gedcom.ged", Assert.Single(packed.Entries).Key);
        Assert.Equal(payload, Assert.Single(packed.Payloads));
        AssertItem(packed, "@M1@", path, null, GedzipMediaStatus.NotFound);
    }

    [Fact]
    public void OneFileOfTwoRecordsIsPackedOnce()
    {
        var packed = Pack(Tree("file:///x/gran.jpg", "/x/gran.jpg"), ("/x/gran.jpg", "gran"));

        Assert.Equal(["gedcom.ged", "media/gran.jpg"], packed.Entries.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("/x/gran.jpg", Assert.Single(packed.Opened));
        Assert.Equal(["@M1@", "@M2@"], packed.Result.Media.Select(item => item.RecordXref));
        Assert.Equal(["media/gran.jpg", "media/gran.jpg"], packed.Payloads);
    }

    [Fact]
    public void TwoFilesWithOneNameBothArrive()
    {
        var packed = Pack(Tree("/x/gran.jpg", "/y/gran.jpg"), ("/x/gran.jpg", "x"), ("/y/gran.jpg", "y"));

        Assert.Equal(("x", "y"), (packed.Entries["media/gran.jpg"], packed.Entries["media/gran-2.jpg"]));
        Assert.Equal(["media/gran.jpg", "media/gran-2.jpg"], packed.Payloads);
    }

    [Fact]
    public void PathsThatDifferOnlyInCaseGetTwoNames()
    {
        var packed = Pack(Tree("media/a.jpg", "media/A.jpg"), ("media/a.jpg", "small"), ("media/A.jpg", "large"));

        Assert.Equal(("small", "large"), (packed.Entries["media/a.jpg"], packed.Entries["media/A-2.jpg"]));
        Assert.Equal([GedzipMediaStatus.Packed, GedzipMediaStatus.Renamed], packed.Result.Media.Select(item => item.Status));
    }

    [Fact]
    public void ARenamedFileNeverTakesAPathInUse()
    {
        var packed = Pack(Tree(@"C:\x\gran.jpg", "media/gran.jpg"), (@"C:\x\gran.jpg", "x"));

        Assert.Equal("x", packed.Entries["media/gran-2.jpg"]);
        Assert.False(packed.Entries.ContainsKey("media/gran.jpg"));
        Assert.Equal(["media/gran-2.jpg", "media/gran.jpg"], packed.Payloads);
    }

    // No folder could hold both when the archive is unpacked.
    [Fact]
    public void AFileNeverHasTheNameOfAFolder()
    {
        var packed = Pack(
            Tree("media", "a/B", "a/b/c.jpg", "/x/gran.jpg", "media/gran.jpg/d.jpg"),
            ("media", "1"), ("a/B", "2"), ("a/b/c.jpg", "3"), ("/x/gran.jpg", "4"), ("media/gran.jpg/d.jpg", "5"));

        Assert.Equal(["media/media", "media/B", "a/b/c.jpg", "media/gran-2.jpg", "media/gran.jpg/d.jpg"], packed.Payloads);
        Assert.Equal(6, packed.Entries.Count);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void PackingDoesNotChangeTheDocument(GedcomSpecVersion version)
    {
        var document = Tree(@"C:\x\gran.jpg", "media/a.jpg");
        document.Multimedia[0].Files[0].Translations.Add(new MultimediaFileTranslation { Path = "/x/b.png", Format = "image/png" });
        document.SourceVersion = version;
        var records = document.Multimedia.ToArray();
        var files = records.Select(record => record.Files[0]).ToArray();
        var before = (Text(GedcomSpecVersion.Gedcom70), Text(GedcomSpecVersion.Gedcom551));

        var packed = Pack(document, (@"C:\x\gran.jpg", "x"), ("/x/b.png", "b"));

        Assert.True(packed.Entries.Count > 1);
        Assert.Equal(before, (Text(GedcomSpecVersion.Gedcom70), Text(GedcomSpecVersion.Gedcom551)));
        Assert.Equal(records, document.Multimedia);
        Assert.Equal(files, document.Multimedia.Select(record => record.Files[0]));

        string Text(GedcomSpecVersion target) => _writer.WriteToString(document, new GedcomWriteOptions { TargetVersion = target });
    }

    // The renamed record keeps everything else it has.
    [Fact]
    public void ARenamedRecordKeepsItsContent()
    {
        const string Record = "0 @M1@ OBJE\n1 RESN LOCKED\n1 FILE {0}\n2 FORM image/jpeg\n3 MEDI PHOTO\n2 TITL Gran\n2 _X y\n1 NOTE n\n1 _Y z\n0 TRLR\n";
        var document = WriterTestHelper.Read(Head70 + Record.Replace("{0}", "file:///x/gran.jpg", StringComparison.Ordinal));
        var expected = WriterTestHelper.Read(Head70 + Record.Replace("{0}", "media/gran.jpg", StringComparison.Ordinal));

        var packed = Pack(document, ("/x/gran.jpg", "x"));

        Assert.Equal(_writer.WriteToString(expected), packed.Entries["gedcom.ged"]);
    }

    [Fact]
    public void EveryLocalPayloadNamesAnEntry()
    {
        string[] payloads = ["media/gran%201.jpg", "media/a b.jpg", @"C:\x\gran.jpg", "file:///x/gran.jpg", "media/Größe.jpg", "/x/100%dead.jpg", "/x/a%2Fb.jpg", "CON.jpg", @"\\server\share\c#.jpg", "media/Smith#1.jpg", "media/100%.jpg", "media/a[1].jpg", "file:///x/Smith#2.jpg"];
        var document = Tree(payloads);
        var files = payloads.Select(payload => (GedzipPath.LocalPath(payload, GedcomSpecVersion.Gedcom70)!, payload)).ToArray();

        var packed = Pack(document, files);

        Assert.Equal(payloads, packed.Payloads.Select(payload => packed.Entries[Uri.UnescapeDataString(payload)]));
        Assert.All(packed.Payloads, payload => Assert.Matches(@"^([^ %\\:#?[\]]|%[0-9A-F]{2})*$", payload));
    }

    [Fact]
    public void TheStreamsAreDisposed()
    {
        var first = new MemoryStream([1]);
        var thrown = new IOException("test");
        var options = new GedzipMediaOptions { Open = path => path == "a.jpg" ? first : throw thrown };
        using var output = new MemoryStream();

        Assert.Same(thrown, Assert.Throws<IOException>(() => GedzipAdapter.CreateGedzipWithMedia(Tree("a.jpg", "b.jpg"), _writer, output, options)));

        Assert.False(first.CanRead);
        Assert.True(output.CanWrite);
    }

    [Fact]
    public void PackingIsDeterministic()
    {
        var document = Tree("a.jpg", "/x/b.txt");
        var first = Pack(document, ("a.jpg", "a"), ("/x/b.txt", "b"));
        var second = Pack(document, ("a.jpg", "a"), ("/x/b.txt", "b"));

        Assert.Equal(first.Zip, second.Zip);
        using var archive = new ZipArchive(new MemoryStream(first.Zip), ZipArchiveMode.Read);
        Assert.All(archive.Entries, entry => Assert.Equal(new DateTime(1980, 1, 1), entry.LastWriteTime.DateTime));
    }

    [Fact]
    public void JpegIsStoredAndTextIsCompressed()
    {
        var content = new string('a', 10_000);
        var packed = Pack(Tree("a.JPG", "b.txt"), ("a.JPG", content), ("b.txt", content));

        using var archive = new ZipArchive(new MemoryStream(packed.Zip), ZipArchiveMode.Read);
        Assert.True(archive.GetEntry("a.JPG")!.CompressedLength >= content.Length);
        Assert.True(archive.GetEntry("b.txt")!.CompressedLength < 1000);
    }

    [Fact]
    public void PacksToANonSeekableStream()
    {
        using var output = new NonSeekableOutput();
        GedzipAdapter.CreateGedzipWithMedia(Tree("a.jpg"), _writer, output, Source([("a.jpg", "a")], []));

        using var archive = new ZipArchive(new MemoryStream(output.ToArray()), ZipArchiveMode.Read);
        Assert.Equal(["a.jpg", "gedcom.ged"], archive.Entries.Select(entry => entry.FullName));
    }

    [Fact]
    public void NullEntriesDoNotThrow()
    {
        var document = Tree("a.jpg", "/x/b.jpg");
        document.Multimedia[0].Files.Add(new MultimediaFile());
        document.Multimedia[1].Files[0].Translations.Add(new MultimediaFileTranslation());
        var stub = new RecordingWriter();
        document.Multimedia.Insert(0, null!);
        document.Multimedia[2].Files.Insert(0, null!);
        document.Multimedia[2].Files[1].Translations.Insert(0, null!);

        // The real writer does not take null entries, so another one stands in.
        var result = GedzipAdapter.CreateGedzipWithMedia(document, stub, new MemoryStream(), Source([("a.jpg", "a"), ("/x/b.jpg", "b")], []));

        Assert.Equal([GedzipMediaStatus.Packed, GedzipMediaStatus.Renamed], result.Media.Select(item => item.Status));
        Assert.Equal("media/b.jpg", stub.Document!.Multimedia[2].Files[1].Path);
    }

    [Theory]
    [InlineData(Head551)]
    [InlineData(Head70)]
    public void WithoutMediaTheGedcomGedIsThatOfCreateGedzip(string head)
    {
        var document = WriterTestHelper.Read(head + "0 @I1@ INDI\n1 NAME Zoë /Baker/\n1 OBJE @M1@\n0 @M1@ OBJE\n1 FILE media/a.jpg\n2 FORM image/jpeg\n0 TRLR\n");
        using var plain = new MemoryStream();
        GedzipAdapter.CreateGedzip(document, _writer, plain);

        Assert.Equal(Entries(plain.ToArray())["gedcom.ged"], Pack(document).Entries["gedcom.ged"]);
    }

    [Fact]
    public void WrongArgumentsThrowBeforeAnythingIsWritten()
    {
        var document = Tree("a.jpg");
        var options = Source([], []);
        using var output = new MemoryStream();

        Assert.Equal("document", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.CreateGedzipWithMedia(null!, _writer, output, options)).ParamName);
        Assert.Equal("exportWriter", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.CreateGedzipWithMedia(document, null!, output, options)).ParamName);
        Assert.Equal("outputStream", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.CreateGedzipWithMedia(document, _writer, null!, options)).ParamName);
        Assert.Equal("media", Assert.Throws<ArgumentNullException>(() => GedzipAdapter.CreateGedzipWithMedia(document, _writer, output, null!)).ParamName);
        Assert.Throws<ArgumentNullException>(() => new GedzipMediaOptions { Open = null! });
        Assert.Equal("strategy", Assert.Throws<ArgumentOutOfRangeException>(() => GedzipAdapter.CreateGedzipWithMedia(document, _writer, output, options, (DowngradeStrategy)9)).ParamName);
        document.SourceVersion = (GedcomSpecVersion)9;
        Assert.Equal("document", Assert.Throws<ArgumentException>(() => GedzipAdapter.CreateGedzipWithMedia(document, _writer, output, options)).ParamName);
        Assert.Equal(0, output.Length);
    }

    private static GedcomDocument Tree(params string[] payloads)
    {
        var document = WriterTestHelper.Read(Head70 + "0 TRLR\n");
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

    private Packed Pack(GedcomDocument document, params (string Path, string Content)[] files)
    {
        var opened = new List<string>();
        using var output = new MemoryStream();
        var result = GedzipAdapter.CreateGedzipWithMedia(document, _writer, output, Source(files, opened));
        var zip = output.ToArray();
        var entries = Entries(zip);
        var written = WriterTestHelper.Read(entries["gedcom.ged"]);
        string[] payloads = [.. written.Multimedia.SelectMany(record => record.Files).SelectMany(file => file.Translations.Select(t => t.Path!).Prepend(file.Path!))];
        return new Packed(result, zip, entries, payloads, opened);
    }

    private static GedzipMediaOptions Source((string Path, string Content)[] files, List<string> opened) => new()
    {
        Open = path =>
        {
            opened.Add(path);
            var file = files.FirstOrDefault(file => file.Path == path);
            return file.Content is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(file.Content));
        },
    };

    private static Dictionary<string, string> Entries(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        return archive.Entries.ToDictionary(entry => entry.FullName, entry =>
        {
            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            return reader.ReadToEnd();
        });
    }

    private static void AssertItem(Packed packed, string xref, string path, string? entry, GedzipMediaStatus status)
    {
        var item = Assert.Single(packed.Result.Media);
        Assert.Equal((xref, path, entry, status), (item.RecordXref, item.Path, item.EntryName, item.Status));
    }

    private sealed record Packed(GedzipWriteResult Result, byte[] Zip, Dictionary<string, string> Entries, string[] Payloads, List<string> Opened);

    private sealed class NonSeekableOutput : MemoryStream
    {
        public override bool CanSeek => false;
    }

    private sealed class RecordingWriter : IGedcomExportWriter
    {
        public GedcomDocument? Document { get; private set; }

        public GedcomWriteResult Write(GedcomDocument document, Stream output, GedcomWriteOptions? options = null)
        {
            Document = document;
            return new GedcomWriteResult([]);
        }

        public Task<GedcomWriteResult> WriteAsync(GedcomDocument document, Stream output, GedcomWriteOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public string WriteToString(GedcomDocument document) => throw new NotSupportedException();

        public string WriteToString(GedcomDocument document, GedcomWriteOptions? options) => throw new NotSupportedException();

        public string WriteToString(GedcomDocument document, GedcomWriteOptions? options, out GedcomWriteResult result) => throw new NotSupportedException();
    }
}
