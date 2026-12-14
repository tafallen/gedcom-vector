using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Tests.Corpus;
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
    [InlineData("file:C:/a.jpg", "file:///C:/a.jpg")]
    [InlineData(@"FILE:c:\my%20cat 2.jpg", "FILE:///c:/my%20cat%202.jpg")]
    [InlineData("sftp://h/a b.jpg", "sftp://h/a%20b.jpg")]
    [InlineData(@"data:text/plain,a\b [c]", "data:text/plain,a%5Cb%20%5Bc%5D")]
    [InlineData("a://b.jpg", "file:///a://b.jpg")]
    [InlineData("1a://b.jpg", "1a%3A//b.jpg")]
    [InlineData("a b://c.jpg", "a%20b%3A//c.jpg")]
    [InlineData("notes:a.jpg", "notes%3Aa.jpg")]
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
    [InlineData("sftp://h/a.jpg")]
    [InlineData("git+ssh://h/a%20b.jpg")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("MailTo:x@example.com")]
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
    [InlineData("file:C:/my%20cat.jpg", @"C:\my cat.jpg", "file:///C:/my%20cat.jpg")]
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

    // The escapes of a path become the characters they stand for, in any case of the hexadecimal digits.
    [Theory]
    [InlineData("media/CharlotteBront%C3%AB.jpg", "media/CharlotteBront\u00EB.jpg")]
    [InlineData("media/CharlotteBront%c3%ab.jpg", "media/CharlotteBront\u00EB.jpg")]
    [InlineData("file:///home/Bront%C3%AB.jpg", "/home/Bront\u00EB.jpg")]
    [InlineData("photos/a%2Db.jpg", "photos/a-b.jpg")]
    [InlineData("%E2%82%AC/%F0%9F%93%B7.jpg", "\u20AC/\U0001F4F7.jpg")]
    [InlineData("a%3Fb%23c%5Bd%5D.jpg", "a?b#c[d].jpg")]
    [InlineData("100%25.jpg", "100%.jpg")]
    [InlineData("a%2541.jpg", "a%41.jpg")]
    [InlineData("%20a%20", " a ")]
    [InlineData("a%2Fb%20c.jpg", "a%2Fb c.jpg")]
    [InlineData("file:///home/a%2Fb%20c.jpg", "/home/a%2Fb c.jpg")]
    [InlineData("https%3a/not.a.url/x", "https:/not.a.url/x")]
    [InlineData("https%3a//not.a.url/x", "./https://not.a.url/x")]
    [InlineData("C%3A/a.jpg", "./C:/a.jpg")]
    [InlineData("file%3A/home/a.jpg", "./file:/home/a.jpg")]
    [InlineData("data%3Aa.jpg", "./data:a.jpg")]
    public void AnEscapeBecomesItsCharacterAndComesBack(string url, string path)
    {
        var (output, report) = Convert(Media70(url), GedcomSpecVersion.Gedcom551);

        Assert.Equal(path, FileOf(output));
        Assert.Equal(("OBJE.FILE", GedcomDiagnosticCode.ValueRewritten), (Assert.Single(report.Entries).TagPath, report.Entries[0].Code));
        Assert.Equal(Unescaped(url), Unescaped(FileOf(Convert(output, GedcomSpecVersion.Gedcom70).Output)));
    }

    // An escaped separator or control character has no place in a path as that character.
    [Theory]
    [InlineData("media/a.jpg")]
    [InlineData("media/a%2Fb.jpg")]
    [InlineData("media/a%2fb%5c.jpg")]
    [InlineData("media/%0A%7f%C2%85.jpg")]
    [InlineData("https://host.example.com/a%20b.jpg")]
    [InlineData("sftp://host.example.com/a%20b.jpg")]
    [InlineData("data:image/png;base64,AAAA%3D")]
    [InlineData("file:///home/a.jpg#top")]
    [InlineData("file:///home/a%252Fb.jpg")]
    [InlineData("file:///home/%FF.jpg")]
    [InlineData("file://localhost")]
    public void AUrlThatIsItsOwnPathStaysBothWays(string url)
    {
        var (output, report) = Convert(Media70(url), GedcomSpecVersion.Gedcom551);
        Assert.Equal(url, FileOf(output));
        Assert.Empty(report.Entries);

        var (back, backReport) = Convert(output, GedcomSpecVersion.Gedcom70);
        Assert.Equal(url, FileOf(back));
        Assert.Empty(backReport.Entries);
    }

    // A path is taken literally, but for the escapes that a conversion to 5.5.1 leaves in it.
    [Theory]
    [InlineData("a%41.jpg", "a%2541.jpg")]
    [InlineData("Bront%C3%AB.jpg", "Bront%25C3%25AB.jpg")]
    [InlineData("50%2", "50%252")]
    [InlineData("100%dead.jpg", "100%25dead.jpg")]
    [InlineData("%C3%2F%E2%82%5C", "%25C3%2F%25E2%2582%5C")]
    [InlineData("a%2Fb%5cc%0a%FF%C2%80 d%25", "a%2Fb%5cc%0a%25FF%C2%80%20d%2525")]
    [InlineData("./a.jpg", "./a.jpg")]
    [InlineData("./C:/a.jpg", "C%3A/a.jpg")]
    [InlineData(@".\C:\a b.jpg", "C%3A/a%20b.jpg")]
    [InlineData(@"C:\a%2Fb%.jpg", "file:///C:/a%2Fb%25.jpg")]
    public void APercentSignInAPathIsEscapedOnce(string path, string url) => Assert.Equal(url, FilePathConversion.To70(path));

    // Bytes that are no UTF-8 stand for no character, so their escapes stay in 5.5.1. There they are the text of a name,
    // like the "%de" of "100%dead", so they come back with the percent sign escaped, with an entry, and then stay.
    [Theory]
    [InlineData("media/%FF.jpg", "media/%FF.jpg", "media/%25FF.jpg")]
    [InlineData("media/%E2%82.jpg", "media/%E2%82.jpg", "media/%25E2%2582.jpg")]
    [InlineData("media/%C0%AF.jpg", "media/%C0%AF.jpg", "media/%25C0%25AF.jpg")]
    [InlineData("%C3%20%FF%2d.jpg", "%C3 %FF-.jpg", "%25C3%20%25FF-.jpg")]
    public void AnEscapeThatIsNoUtf8ComesBackAsItsText(string url, string path, string back)
    {
        var there = Convert(Media70(url), GedcomSpecVersion.Gedcom551).Output;
        Assert.Equal(path, FileOf(there));

        var (output, report) = Convert(there, GedcomSpecVersion.Gedcom70);
        Assert.Equal(back, FileOf(output));
        Assert.Equal(GedcomDiagnosticCode.ValueRewritten, Assert.Single(report.Entries).Code);

        var again = Convert(output, GedcomSpecVersion.Gedcom551).Output;
        Assert.Equal(path, FileOf(again));
        Assert.Equal(back, FileOf(Convert(again, GedcomSpecVersion.Gedcom70).Output));
    }

    // A name that holds the text of a kept escape, such as "%2F", is its own path. The way to 7.0 takes it for the escape.
    [Fact]
    public void ANameThatHoldsTheTextOfAKeptEscapeIsReadAsTheEscape()
    {
        Assert.Equal("a%2Fb.jpg", FilePathConversion.To551("a%252Fb.jpg"));
        Assert.Equal("a%2Fb.jpg", FilePathConversion.To70("a%2Fb.jpg"));
    }

    [Theory]
    [MemberData(nameof(Urls))]
    public void AUrlIsEquivalentAndStableFromTheFirstTripOn(string url)
    {
        var path = FileOf(Convert(Media70(url), GedcomSpecVersion.Gedcom551).Output);
        var back = FileOf(Convert(Media551(path), GedcomSpecVersion.Gedcom70).Output);
        Assert.Equal(Unescaped(url), Unescaped(back));

        var again = FileOf(Convert(Media70(back), GedcomSpecVersion.Gedcom551).Output);
        Assert.Equal(path, again);
        Assert.Equal(back, FileOf(Convert(Media551(again), GedcomSpecVersion.Gedcom70).Output));
    }

    public static TheoryData<string> Urls() =>
    [
        "media/a.jpg", "media/CharlotteBront%C3%AB.jpg", "media/CharlotteBront%c3%ab.jpg", "media/CharlotteBront\u00EB.jpg",
        "photos/a%2Db.jpg", "photos/a%2db.jpg", "https%3a//not.a.url/even-though-similar", "https%3A/not.a.url/even-though-similar",
        "C%3A/a.jpg", "c%3a/a%20b.jpg", "file%3A/home/a.jpg", "file%3A//host/a.jpg", "file%3AC:/a.jpg", "mailto%3Ax", "data%3Ax,y", "sftp%3A//h/a.jpg",
        "a%2Fb.jpg", "a%5Cb.jpg", "a%2fb%5cc.jpg", "%09a%0Ab%7F.jpg", "%C2%85.jpg", "100%25dead.jpg", "%25FF.jpg",
        "a%2541.jpg", "100%25.jpg", "100%25%25.jpg", "%20a.jpg", "a.jpg%20", "%20", "a%20%20b.jpg", "a%3Fb%23c.jpg", "a%5B1%5D.jpg", "%40I1%40",
        "%E2%82%AC.jpg", "%F0%9F%93%B7.jpg", "./a.jpg", "./https%3A//h/a.jpg", "a%3Ab.jpg", "dir/a:b.jpg",
        "file:///home/a%20b.jpg", "file:///C:/a%20b.jpg", "file:///C%3A/a.jpg", "file:///c:/Bront%C3%AB.jpg", "file://host/share/a%2Fb.jpg",
        "file:///home/a%252Fb.jpg", "file:///a.jpg?x#y", "file://host:80/a%20b.jpg", "file:////host/share/a.jpg",
        "https://host.example.com/a%20b%2Fc.jpg?q=%41#z", "sftp://h/a%20b.jpg", "git+ssh://h/a.jpg", "mailto:x@example.com", "data:image/png;base64,AAAA",
    ];

    [Theory]
    [MemberData(nameof(Paths))]
    public void APathIsStableFromTheFirstTripOn(string path)
    {
        var url = FileOf(Convert(Media551(path), GedcomSpecVersion.Gedcom70).Output);
        var back = FileOf(Convert(Media70(url), GedcomSpecVersion.Gedcom551).Output);
        Assert.Equal(url, FileOf(Convert(Media551(back), GedcomSpecVersion.Gedcom70).Output));

        // Only the form of the path may change: the direction of its slashes, and "./" that says nothing.
        Assert.Equal(path.Replace('\\', '/'), back.Replace('\\', '/'));
    }

    public static TheoryData<string> Paths() =>
    [
        "a.jpg", @"photos\a.jpg", "photos/a b.jpg", " a.jpg", "a.jpg ", "a%41.jpg", "a%2541.jpg", "100%.jpg", "100%25.jpg", "%", "%%2", "%zz",
        "Bront\u00EB.jpg", "Bront%C3%AB.jpg", "a%2Fb.jpg", "a%5cb.jpg", "a%0Ab.jpg", "a%FFb.jpg", "100%dead.jpg", "a%C3(.jpg", "a%252Fb.jpg",
        @"C:\photos\a b.jpg", "C:/photos/a%20b.jpg", @"c:\a%2Fb.jpg", @"\\host\share\a b.jpg", @"\\localhost\share\a.jpg", @"\\?\C:\a.jpg", "//host/share/a.jpg",
        "/home/a b.jpg", "/home/a%2Fb.jpg", "/", "./a.jpg", "../a.jpg", "./C:/a.jpg", "./https://h/a b.jpg", "./data:x", "https:/one-slash",
        "C:a.jpg", "notes:a.jpg", "file:notes/a.jpg", "a?b#c[d].jpg", "@a@.jpg", "\U0001F4F7.jpg",
        "https://h/a%20b.jpg?x=1#y", "sftp://h/a.jpg", "mailto:x", "data:image/png;base64,AAAA",
    ];

    /// <summary>Every <c>FILE</c> of the committed corpus names the same file after a conversion to 5.5.1 and back.</summary>
    [Fact]
    public void EveryFileOfTheCommittedCorpusHasAnEquivalentUrlAfterTheTrip()
    {
        var checkedValues = 0;
        foreach (var file in PublicCorpus.Present.Where(f => f.IsCommitted))
        {
            var document = PublicCorpus.ReadDocument(file.Path);
            if (document.SourceVersion != GedcomSpecVersion.Gedcom70)
            {
                document = GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom70).Document;
            }

            var back = GedcomVersionConverter.Convert(GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom551).Document, GedcomSpecVersion.Gedcom70).Document;
            var before = document.Multimedia.SelectMany(m => m.Files).Select(f => Unescaped(f.Path ?? "")).ToArray();
            var after = back.Multimedia.SelectMany(m => m.Files).Select(f => Unescaped(f.Path ?? "")).ToArray();

            Assert.True(before.AsSpan().SequenceEqual(after), file.Path);
            checkedValues += before.Length;
        }

        Assert.True(checkedValues >= 10, "The corpus has only " + checkedValues + " FILE values.");
    }

    // The names of a GEDZIP are those of its FILE values, so a conversion there and back must still find them.
    [Fact]
    public void TheNamesOfAGedzipAreStillFoundAfterTheTrip()
    {
        var back = FileOf(Convert(Convert(Media70("media/CharlotteBront%C3%AB%20100%25.jpg"), GedcomSpecVersion.Gedcom551).Output, GedcomSpecVersion.Gedcom70).Output);

        Assert.Equal("media/CharlotteBront\u00EB 100%.jpg", Uri.UnescapeDataString(back));
    }

    private static string Media70(string url) => Head70 + "0 @O1@ OBJE\n1 FILE " + Payload(url) + "\n2 FORM image/x\n0 TRLR\n";

    private static string Media551(string path) => Head551 + "0 @O1@ OBJE\n1 FILE " + Payload(path) + "\n2 FORM x\n0 TRLR\n";

    private static string Payload(string value) => value.StartsWith('@') ? "@" + value : value;

    private static string FileOf(string output) => ConversionTestHelper.Read(output).Multimedia[0].Files[0].Path ?? "";

    // What a URL says, without regard to how: an escape as its character, but for those that mean something else as one.
    private static string Unescaped(string url)
    {
        var plain = url.StartsWith("./", StringComparison.Ordinal) ? url[2..] : url;
        foreach (var character in new[] { "%25", "%2F", "%5C", "%3F", "%23" })
        {
            plain = plain.Replace(character, "\u0001" + character[1..], StringComparison.OrdinalIgnoreCase);
        }

        return Uri.UnescapeDataString(plain);
    }

    [Fact]
    public void TheFileOfAnEmbeddedObjectIsConvertedToo()
    {
        var (output, _) = Convert(Head551 + "0 @I1@ INDI\n1 OBJE\n2 FILE my cat.jpg\n3 FORM jpg\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @O1@ OBJE\n1 FILE my%20cat.jpg\n", output, StringComparison.Ordinal);
    }
}
