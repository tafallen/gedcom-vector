using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>The payload of <c>FILE</c>: a 5.5.1 file reference is a path or an address as the system writes it, a 7.0 one a URL.</summary>
public class FilePathConversionTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";

    [Theory]
    [InlineData("/unix/absolute", "file:///unix/absolute")]
    [InlineData(@"c:\windows\absolute", "file:///c:/windows/absolute")]
    [InlineData("D:/photos/my cat.jpg", "file:///D:/photos/my%20cat.jpg")]
    [InlineData(@"\\windows\server", "file://windows/server")]
    [InlineData(@"\\?\C:\long.jpg", "file:////%3F/C:/long.jpg")]
    [InlineData(@"a\relative\path", "a/relative/path")]
    [InlineData("most/paths?get#escaped[like]this", "most/paths%3Fget%23escaped%5Blike%5Dthis")]
    [InlineData("spaces are fine/even with slashes ? and so on", "spaces%20are%20fine/even%20with%20slashes%20%3F%20and%20so%20on")]
    [InlineData("https:/not.a.url/even-though-similar", "https%3A/not.a.url/even-though-similar")]
    [InlineData("100%.jpg", "100%25.jpg")]
    [InlineData("50%20off.jpg", "50%2520off.jpg")]
    [InlineData("photos/a:b.jpg", "photos/a:b.jpg")]
    [InlineData("Bront\u00EB 2.jpg", "Bront\u00EB%202.jpg")]
    [InlineData(@"http:\\host.example.com\a b.jpg", "http://host.example.com/a%20b.jpg")]
    [InlineData("http://host.example.com/a b.jpg?q=x y#z#", "http://host.example.com/a%20b.jpg?q=x%20y#z%23")]
    [InlineData("http://host.example.com/50%.jpg", "http://host.example.com/50%25.jpg")]
    [InlineData(@"file:///C:\my photos\a.jpg", "file:///C:/my%20photos/a.jpg")]
    [InlineData("file:/home/a.jpg", "file:///home/a.jpg")]
    [InlineData("file:/home/my%20cat 2.jpg", "file:///home/my%20cat%202.jpg")]
    [InlineData("file:/C:/a.jpg", "file:///C:/a.jpg")]
    [InlineData("FILE:/C:/a.jpg", "FILE:///C:/a.jpg")]
    [InlineData(@"\\localhost\share\a.jpg", "file:////localhost/share/a.jpg")]
    [InlineData("file:notes/a.jpg", "file%3Anotes/a.jpg")]
    public void APathBecomesAUrl(string path, string url)
    {
        var (output, report) = Convert(Head551 + "0 @O1@ OBJE\n1 FILE " + path + "\n2 FORM image/bmp\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + "0 @O1@ OBJE\n1 FILE " + url + "\n2 FORM image/bmp\n0 TRLR\n", output);
        if (path == url)
        {
            Assert.Empty(report.Entries);
            return;
        }

        var entry = Assert.Single(report.Entries);
        Assert.Equal(("@O1@", "OBJE.FILE", GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed), (entry.RecordXref, entry.TagPath, entry.Code, entry.Action));
    }

    [Theory]
    [InlineData("a/relative/path.jpg")]
    [InlineData("https://leave.alone?with=args#and-frags")]
    [InlineData("https://host.example.com/Bront%C3%AB_2.jpg")]
    [InlineData("FTP://host.example.com/a.jpg")]
    [InlineData("http://[::1]/a.jpg")]
    [InlineData("file:///unix/a%20b.jpg")]
    [InlineData("file://localhost/home/a.jpg")]
    public void AUrlOrAPlainPathStaysAsWritten(string value)
    {
        var (output, report) = Convert(Head551 + "0 @O1@ OBJE\n1 FILE " + value + "\n2 FORM image/bmp\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Contains("\n1 FILE " + value + "\n", output, StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

    [Theory]
    [InlineData("media/my%20cat.jpg", "media/my cat.jpg")]
    [InlineData("file:///unix/absolute", "/unix/absolute")]
    [InlineData("file:///c:/windows/my%20cat.jpg", @"c:\windows\my cat.jpg")]
    [InlineData("file://host/share/a.jpg", @"\\host\share\a.jpg")]
    public void AUrlOfALocalFileBecomesAPath(string url, string path)
    {
        var (output, report) = Convert(Head70 + "0 @O1@ OBJE\n1 FILE " + url + "\n2 FORM image/x\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 FILE " + path + "\n", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Equal(("OBJE.FILE", GedcomDiagnosticCode.ValueRewritten), (entry.TagPath, entry.Code));

        var (back, _) = Convert(output, GedcomSpecVersion.Gedcom70);
        Assert.Contains("\n1 FILE " + url + "\n", back, StringComparison.Ordinal);
    }

    // RFC 8089: one slash is enough when there is no host, and localhost is the local machine.
    [Theory]
    [InlineData("file:/home/a.jpg", "/home/a.jpg", "file:///home/a.jpg")]
    [InlineData("file:/C:/my%20cat.jpg", @"C:\my cat.jpg", "file:///C:/my%20cat.jpg")]
    [InlineData("file://localhost/home/a.jpg", "/home/a.jpg", "file:///home/a.jpg")]
    [InlineData("file://localhost/C:/a.jpg", @"C:\a.jpg", "file:///C:/a.jpg")]
    [InlineData("File://LocalHost/C:/a.jpg", @"C:\a.jpg", "file:///C:/a.jpg")]
    [InlineData("FILE:///home/a.jpg", "/home/a.jpg", "file:///home/a.jpg")]
    [InlineData("FILE://Host/share/a.jpg", @"\\Host\share\a.jpg", "file://Host/share/a.jpg")]
    public void EachFormOfAFileUrlBecomesTheSamePath(string url, string path, string back)
    {
        var (output, report) = Convert(Head70 + "0 @O1@ OBJE\n1 FILE " + url + "\n2 FORM image/x\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 FILE " + path + "\n", output, StringComparison.Ordinal);
        Assert.Equal(("OBJE.FILE", GedcomDiagnosticCode.ValueRewritten), (Assert.Single(report.Entries).TagPath, report.Entries[0].Code));
        Assert.Contains("\n1 FILE " + back + "\n", Convert(output, GedcomSpecVersion.Gedcom70).Output, StringComparison.Ordinal);
    }

    // A path that would not come back as the same URL is no better than the URL.
    [Theory]
    [InlineData("media/a.jpg")]
    [InlineData("https://host.example.com/a%20b.jpg")]
    [InlineData("media/Bront%C3%AB.jpg")]
    [InlineData("media/a%2Fb.jpg")]
    [InlineData("media/%FF.jpg")]
    [InlineData("media/%0A.jpg")]
    [InlineData("media/a.jpg#top")]
    [InlineData("file:/home/a.jpg#top")]
    [InlineData("file://localhost/home/a%2Fb.jpg")]
    [InlineData("file://localhost")]
    [InlineData("file%3A/home/a.jpg")]
    public void AUrlWithoutAnExactPathStaysAsWritten(string url)
    {
        var (output, report) = Convert(Head70 + "0 @O1@ OBJE\n1 FILE " + url + "\n2 FORM image/x\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 FILE " + url + "\n", output, StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

    [Fact]
    public void TheFileOfAnEmbeddedObjectIsConvertedToo()
    {
        var (output, _) = Convert(Head551 + "0 @I1@ INDI\n1 OBJE\n2 FILE my cat.jpg\n3 FORM jpg\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @O1@ OBJE\n1 FILE my%20cat.jpg\n", output, StringComparison.Ordinal);
    }
}
