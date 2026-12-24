using System.Diagnostics;
using System.IO.Compression;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Gedzip;

public sealed class GedzipFolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gedzip-folder-").FullName;
    private readonly string _media;
    private readonly string _other;

    public GedzipFolderTests()
    {
        _media = Path.Combine(_root, "media");
        _other = Path.Combine(_root, "other");
        Save("media", "gran.jpg");
        Save("media", "a", "b 1.jpg");
        Save("other", "only-other.jpg");
        Save("media-private", "secret.txt");
        Save("secret.txt");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void OpensARelativePathInTheFirstFolder()
    {
        var options = GedzipMediaOptions.FromFolder(_media, _other);

        Assert.Equal("gran.jpg", Content(options, "gran.jpg"));
        Assert.Equal("b 1.jpg", Content(options, "a/b 1.jpg"));
        Assert.Equal("gran.jpg", Content(options, "a/../gran.jpg"));
        Assert.Null(Content(options, "only-other.jpg"));
    }

    [Fact]
    public void OpensAFullPathInsideAnyFolder()
    {
        var options = GedzipMediaOptions.FromFolder(_media, _other);

        Assert.Equal("gran.jpg", Content(options, Path.Combine(_media, "gran.jpg")));
        Assert.Equal("only-other.jpg", Content(options, Path.Combine(_other, "only-other.jpg")));
    }

    [Fact]
    public void OpensNothingOutsideTheFolders()
    {
        var options = GedzipMediaOptions.FromFolder(_media, _other);
        string[] paths =
        [
            "../secret.txt", "a/../../secret.txt", "../media-private/secret.txt", Path.Combine(_root, "secret.txt"),
            Path.Combine(_root, "media-private", "secret.txt"), Path.Combine(_media, "..", "secret.txt"),
        ];

        Assert.All(paths, path =>
        {
            Assert.True(File.Exists(Path.Combine(_media, path)));
            Assert.Null(options.Open(path));
        });
    }

    [Theory]
    [InlineData(@"\\server.invalid\share\x")]
    [InlineData(@"\\.\NUL")]
    [InlineData(@"\\?\C:\x")]
    [InlineData("a\0b")]
    [InlineData("none.jpg")]
    [InlineData("none/none.jpg")]
    [InlineData("a")]
    [InlineData(".")]
    [InlineData("..")]
    public void WhatIsNoFileInTheFolderIsNull(string path) => Assert.Null(GedzipMediaOptions.FromFolder(_media).Open(path));

    // Windows looks up a name with "~" on the disk or the server to make the path full. No machine has these addresses,
    // so that takes many seconds.
    [Theory]
    [InlineData(@"\\192.0.2.1\share\x~1.jpg")]
    [InlineData("//192.0.2.1/share/x~1.jpg")]
    [InlineData(@"\\?\UNC\192.0.2.1\share\x~1.jpg")]
    [InlineData(@"\\.\UNC\192.0.2.1\share\x~1.jpg")]
    public void NeverAsksAServer(string path)
    {
        var watch = Stopwatch.StartNew();

        Assert.Null(GedzipMediaOptions.FromFolder(_media, _other).Open(path));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void AVeryLongPathIsNull() => Assert.Null(GedzipMediaOptions.FromFolder(_media).Open(new string('a', 40_000)));

    [Fact]
    public void AFolderWithATrailingSeparatorWorks()
    {
        var options = GedzipMediaOptions.FromFolder(_media + Path.DirectorySeparatorChar);

        Assert.Equal("gran.jpg", Content(options, "gran.jpg"));
        Assert.Null(options.Open("../media-private/secret.txt"));
    }

    [Fact]
    public void ARootFolderWorks() =>
        Assert.Equal("gran.jpg", Content(GedzipMediaOptions.FromFolder(Path.GetPathRoot(_media)!), Path.Combine(_media, "gran.jpg")));

    [Fact]
    public void FromFolderChecksItsArguments()
    {
        Assert.Equal("folder", Assert.Throws<ArgumentNullException>(() => GedzipMediaOptions.FromFolder(null!)).ParamName);
        Assert.Equal("folder", Assert.Throws<ArgumentException>(() => GedzipMediaOptions.FromFolder("")).ParamName);
        Assert.Equal("otherFolders", Assert.Throws<ArgumentNullException>(() => GedzipMediaOptions.FromFolder(_media, null!)).ParamName);
        Assert.Equal("otherFolders", Assert.Throws<ArgumentException>(() => GedzipMediaOptions.FromFolder(_media, _other, "")).ParamName);
        Assert.Equal("otherFolders", Assert.Throws<ArgumentException>(() => GedzipMediaOptions.FromFolder(_media, _other, null!)).ParamName);
    }

    [Fact]
    public void PacksFromAFolder()
    {
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom70 };
        foreach (var path in new[] { "a/b%201.jpg", Path.Combine(_other, "only-other.jpg"), Path.Combine(_root, "secret.txt") })
        {
            document.Multimedia.Add(new MultimediaRecord
            {
                Xref = $"@M{document.Multimedia.Count + 1}@",
                Files = { new MultimediaFile { Path = path, Format = "image/jpeg" } },
            });
        }

        using var output = new MemoryStream();
        var result = GedzipAdapter.CreateGedzipWithMedia(document, new GedcomExportWriter(), output, GedzipMediaOptions.FromFolder(_media, _other));

        Assert.Equal([GedzipMediaStatus.Packed, GedzipMediaStatus.Renamed, GedzipMediaStatus.NotFound], result.Media.Select(item => item.Status));
        using var archive = new ZipArchive(new MemoryStream(output.ToArray()), ZipArchiveMode.Read);
        Assert.Equal(["a/b 1.jpg", "media/only-other.jpg", "gedcom.ged"], archive.Entries.Select(entry => entry.FullName));
    }

    // Each file holds its own name.
    private void Save(params string[] path)
    {
        var file = Path.Combine([_root, .. path]);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, path[^1]);
    }

    private static string? Content(GedzipMediaOptions options, string path)
    {
        using var stream = options.Open(path);
        return stream is null ? null : new StreamReader(stream).ReadToEnd();
    }
}
