using System.Diagnostics;
using System.Text;
using Gedcom.Vector.Gedzip;
using Xunit;

namespace Gedcom.Vector.Tests.Gedzip;

public class GedzipPathTests
{
    private static readonly string[] EntryNames = ["media/gran 1.jpg", "gran.jpg", "media/Größe.jpg", "a/b/c.d.jpg", "media/100%.jpg"];

    private static readonly string[] OtherPaths =
    [
        "", "/a", "../a", "a/../b", "./a", "a//b", "a/", @"a\b", "C:/a", "a:b", "a?b", "a*b", "a|b", "a<b", "a>b", "a\"b", "a\u0001b",
        "CON", "media/con.jpg", "LPT1", "COM9.txt", "NUL", "nul .txt", "a.", "a ", "media./a", "..", "a%2Fb.jpg", "a\uD800b",
        "gedcom.ged", "GEDCOM.GED", "MANIFEST.MF", "META-INF/a", @"C:\Pictures\gran.jpg", @"\\server\share\gran.jpg",
    ];

    [Theory]
    [InlineData("media/gran%201.jpg", "media/gran 1.jpg")]
    [InlineData("media/gran 1.jpg", "media/gran 1.jpg")]
    [InlineData(@"media\gran.jpg", "media/gran.jpg")]
    [InlineData("media/100%25.jpg", "media/100%.jpg")]
    [InlineData("./media/gran.jpg", "media/gran.jpg")]
    [InlineData(@"C:\Pictures\gran 1.jpg", @"C:\Pictures\gran 1.jpg")]
    [InlineData("file:///C:/Pictures/gran%201.jpg", @"C:\Pictures\gran 1.jpg")]
    [InlineData("file:///home/me/gran.jpg", "/home/me/gran.jpg")]
    [InlineData("file://server/share/gran.jpg", @"\\server\share\gran.jpg")]
    [InlineData("file:///home/me/gran.jpg#top", "/home/me/gran.jpg#top")]
    [InlineData("file:///home/a?b.jpg", "/home/a?b.jpg")]
    [InlineData("file:///C:/Pictures/Smith#1.jpg", @"C:\Pictures\Smith#1.jpg")]
    [InlineData("file://C:/Pictures/gran.jpg", @"C:\Pictures\gran.jpg")]
    [InlineData(@"file://C:\Pictures\gran.jpg", @"C:\Pictures\gran.jpg")]
    [InlineData("https://example.com/gran.jpg", null)]
    [InlineData("ftp://example.com/a", null)]
    [InlineData("data:,x", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void LocalPathReadsWhatPeopleWrite(string? payload, string? expected) =>
        Assert.Equal(expected, GedzipPath.LocalPath(payload, GedcomSpecVersion.Gedcom70));

    [Theory]
    [InlineData(@"media\gran.jpg", "media/gran.jpg")]
    [InlineData("media/100%25.jpg", "media/100%25.jpg")]
    [InlineData(@"C:\Pictures\gran 1.jpg", @"C:\Pictures\gran 1.jpg")]
    [InlineData("https://example.com/gran.jpg", null)]
    [InlineData("data:,x", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void LocalPathTakesA551PathLiterally(string? payload, string? expected) =>
        Assert.Equal(expected, GedzipPath.LocalPath(payload, GedcomSpecVersion.Gedcom551));

    // Without its "./", the name would be a full path.
    [Fact]
    public void ARelativeNameThatLooksLikeADriveStaysRelative() =>
        Assert.Equal("./C:/a.jpg", GedzipPath.LocalPath("C%3A/a.jpg", GedcomSpecVersion.Gedcom70));

    [Fact]
    public void IsEntryNameAcceptsPlainRelativePaths() => Assert.All(EntryNames, name => Assert.True(GedzipPath.IsEntryName(name)));

    [Fact]
    public void IsEntryNameRefusesTheRest()
    {
        Assert.All(OtherPaths, path => Assert.False(GedzipPath.IsEntryName(path), path));
        Assert.True(GedzipPath.IsEntryName(new string('ö', 127)));
        Assert.False(GedzipPath.IsEntryName(new string('ö', 128)));
    }

    [Theory]
    [InlineData(@"C:\Pictures\gran.jpg", "media/gran.jpg")]
    [InlineData("/home/me/gran.jpg", "media/gran.jpg")]
    [InlineData("/x/a:b?.jpg", "media/a_b_.jpg")]
    [InlineData("/x/CON.jpg", "media/_CON.jpg")]
    [InlineData("../..", "media/file")]
    [InlineData("gedcom.ged", "media/gedcom.ged")]
    public void NewNameUsesTheFileName(string path, string expected) => Assert.Equal(expected, NewName(path, Taken()));

    [Fact]
    public void NewNameNumbersANameThatIsTaken()
    {
        var taken = Taken("media/GRAN.JPG");

        Assert.Equal("media/gran-2.jpg", NewName("/x/gran.jpg", taken));
        Assert.Equal("media/gran-3.jpg", NewName("/y/gran.jpg", taken));
    }

    // Took over 8 seconds when each file tried every number again.
    [Fact]
    public void ManyFilesWithOneNameAreNumberedQuickly()
    {
        var taken = Taken();
        var numbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var watch = Stopwatch.StartNew();
        var last = "";
        for (var i = 0; i < 20_000; i++)
        {
            last = GedzipPath.NewName("/x/photo.jpg", taken, numbers);
        }

        Assert.Equal(("media/photo-20000.jpg", 20_000), (last, taken.Count));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void NewNameShortensALongName()
    {
        var taken = Taken();
        var first = NewName("/x/" + new string('ö', 300) + ".jpg", taken);
        var second = NewName("/x/" + new string('ö', 300) + ".jpg", taken);

        Assert.EndsWith("ö.jpg", first, StringComparison.Ordinal);
        Assert.EndsWith("ö-2.jpg", second, StringComparison.Ordinal);
        Assert.True(Encoding.UTF8.GetByteCount(first) < 255);
        Assert.True(GedzipPath.IsEntryName(second));
    }

    [Fact]
    public void EveryNewNameIsAnEntryNameAndComesBack() => Assert.All([.. EntryNames, .. OtherPaths, "/x/a%2Fb.jpg", "/x/100%dead.jpg"], path =>
    {
        var name = NewName(path, Taken());
        var payload = GedzipPath.ToPayload(name);

        Assert.True(GedzipPath.IsEntryName(name), name);
        Assert.Equal(name, GedzipPath.LocalPath(payload, GedcomSpecVersion.Gedcom70));
        Assert.True(GedzipPath.IsPayloadOf(payload, name));
    });

    [Theory]
    [InlineData("media/gran%201.jpg", "media/gran 1.jpg", true)]
    [InlineData("media/gran 1.jpg", "media/gran 1.jpg", false)]
    [InlineData(@"media\gran.jpg", "media/gran.jpg", false)]
    [InlineData("./media/gran.jpg", "media/gran.jpg", false)]
    [InlineData("media/Smith#1.jpg", "media/Smith#1.jpg", false)]
    [InlineData("media/a[1].jpg", "media/a[1].jpg", false)]
    [InlineData("media/100%.jpg", "media/100%.jpg", false)]
    [InlineData("media/100%25.jpg", "media/100%.jpg", true)]
    [InlineData("media/Smith%231.jpg", "media/Smith#1.jpg", true)]
    public void IsPayloadOfTellsWhetherAPayloadCanStay(string payload, string name, bool expected) =>
        Assert.Equal(expected, GedzipPath.IsPayloadOf(payload, name));

    private static string NewName(string path, HashSet<string> taken) => GedzipPath.NewName(path, taken, []);

    private static HashSet<string> Taken(params string[] names) => new(names, StringComparer.OrdinalIgnoreCase);
}
