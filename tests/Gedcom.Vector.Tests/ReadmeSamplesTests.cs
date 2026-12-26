using System.IO.Compression;
using System.Text;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>The README samples change the current directory and the console output, so they run with no other test running.</summary>
[CollectionDefinition(ReadmeSamplesGroup.Name, DisableParallelization = true)]
public sealed class ReadmeSamplesGroup
{
    public const string Name = "README samples";
}

/// <summary>
/// Compiles and runs every C# block under "Getting Started" in README.md. Each block has a file in <c>ReadmeSamples/</c>:
/// the file's using directives, then the body of its <c>Run</c> method, must be the text of the block. The files are in a
/// namespace outside <c>Gedcom.Vector</c>, so a using directive that a reader would miss does not compile here either.
/// </summary>
[Collection(ReadmeSamplesGroup.Name)]
public class ReadmeSamplesTests
{
    // Invented data, in the writer's own order (single values such as SEX first), so that a same-version write gives the same text.
    private const string Family =
        "0 @I1@ INDI\n1 SEX M\n1 NAME John /Doe/\n1 FAMS @F1@\n"
        + "0 @I2@ INDI\n1 SEX F\n1 NAME Jane /Smith/\n1 FAMS @F1@\n"
        + "0 @I3@ INDI\n1 SEX M\n1 NAME Bobby /Doe/\n1 FAMC @F1@\n1 RFN 12\n"
        + "0 @F1@ FAM\n1 HUSB @I1@\n1 WIFE @I2@\n1 CHIL @I3@\n";

    // In README order.
    private static readonly string[] SampleNames =
        ["ImportAndExport", "DependencyInjection", "NamedEncoding", "Gedzip", "TreeContext", "Builder", "Dates", "RawStructures"];

    private static string Root { get; } = Path.GetFullPath(Path.Combine(CorpusPaths.Smoke, "..", "..", ".."));

    [Fact]
    public void EveryGettingStartedBlockIsASample()
    {
        var blocks = GettingStartedBlocks();

        Assert.Equal(SampleNames.Length, blocks.Count);
        Assert.All(SampleNames.Zip(blocks), pair => Assert.Equal(SampleText(pair.First), pair.Second));
    }

    [Fact]
    public void EverySampleFileIsInTheReadme() =>
        Assert.Equal(
            SampleNames.Order(StringComparer.Ordinal),
            Directory.GetFiles(SampleDirectory(), "*.cs").Select(file => Path.GetFileNameWithoutExtension(file)).Order(StringComparer.Ordinal));

    [Fact]
    public void ImportAndExportRuns() => InTemporaryDirectory(() =>
    {
        var output = Capture(ReadmeSamples.ImportAndExport.Run);

        Assert.Equal("Specification version: Gedcom551\nRead 3 individuals and 1 families.\n@I3@ INDI.RFN: Transformed\n", output);
        Assert.Equal(File.ReadAllText("family.ged"), Lines(File.ReadAllText("output.ged")));
        Assert.Equal(GedcomSpecVersion.Gedcom70, Read("output_7_0.ged").SourceVersion);
    });

    [Fact]
    public void DependencyInjectionRuns() => InTemporaryDirectory(() =>
        Assert.Equal(File.ReadAllText("family.ged") + "\n", Capture(ReadmeSamples.DependencyInjection.Run)));

    [Fact]
    public void NamedEncodingRuns() => InTemporaryDirectory(() =>
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        File.WriteAllText(
            "central_european.ged",
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 CHAR ANSI\n0 @I1@ INDI\n1 NAME Živa /Černič/\n0 TRLR\n",
            Encoding.GetEncoding(1250));

        Assert.Equal("Černič\n", Capture(ReadmeSamples.NamedEncoding.Run));

        Assert.Equal("Černič", Read("repaired.ged").Individuals[0].Names[0].Surname);
    });

    [Fact]
    public void GedzipRuns() => InTemporaryDirectory(() =>
    {
        var family = Read("family.ged");
        family.Multimedia.Add(new MultimediaRecord { Xref = "@O1@", Files = { new MultimediaFile { Path = "media/a b.jpg", Format = "jpg" }, new MultimediaFile { Path = "c.jpg", Format = "jpg" } } });
        var media = new GedzipMediaOptions { Open = path => path == "c.jpg" ? null : new MemoryStream([1, 2, 3]) };
        using (var archive = File.Create("family_tree.gdz"))
        {
            GedzipAdapter.CreateGedzipWithMedia(family, new GedcomExportWriter(), archive, media);
        }

        Assert.Equal("Not in the archive: c.jpg\n", Capture(ReadmeSamples.Gedzip.Run));

        Assert.Equal([1, 2, 3], File.ReadAllBytes("family_tree/media/a b.jpg"));
        using (var zip = ZipFile.OpenRead("exported_tree.gdz"))
        {
            Assert.Equal(["media/a b.jpg", "gedcom.ged"], zip.Entries.Select(entry => entry.FullName));
        }

        using (var zip = ZipFile.OpenRead("gedcom_only.gdz"))
        {
            Assert.Equal("gedcom.ged", Assert.Single(zip.Entries).FullName);
        }

        using var exported = File.OpenRead("exported_tree.gdz");
        var document = GedzipAdapter.ParseGedzip(exported, new GedcomImportAdapter());
        Assert.Equal((GedcomSpecVersion.Gedcom70, 3), (document.SourceVersion, document.Individuals.Count));
    });

    [Fact]
    public void TreeContextRuns() => InTemporaryDirectory(() =>
    {
        var output = Capture(ReadmeSamples.TreeContext.Run);

        Assert.StartsWith("Child: Bobby\nSpouse: Jane\n0 HEAD\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain("@I1@", output, StringComparison.Ordinal);
        Assert.Contains("\n0 @F1@ FAM\n1 WIFE @I2@\n1 CHIL @I3@\n1 CHIL @I4@\n", output, StringComparison.Ordinal);
        Assert.Contains("\n0 @I4@ INDI\n1 NAME Alice /Doe/\n1 FAMC @F1@\n", output, StringComparison.Ordinal);
        Assert.Contains("\n1 SOUR @S1@\n2 PAGE 12\n", output, StringComparison.Ordinal);
        Assert.Contains("\n0 @S1@ SOUR\n1 TITL Parish register\n", output, StringComparison.Ordinal);
    });

    [Fact]
    public void BuilderRuns()
    {
        var document = new GedcomImportAdapter().Parse(GedcomTestData.RawToStream(Capture(ReadmeSamples.Builder.Run).TrimEnd()));

        Assert.Empty(document.Diagnostics);
        Assert.Equal((3, 1, 1), (document.Individuals.Count, document.Families.Count, document.Multimedia.Count));
        Assert.Equal("image/jpeg", document.Multimedia[0].Files[0].Format);
    }

    [Fact]
    public void DatesRuns() => Assert.Equal(
        "Between\nDateSortRange { EarliestJdn = 2415021, LatestJdn = 2417211 }\nTrue\nUnparsed False\n",
        Capture(ReadmeSamples.Dates.Run));

    [Fact]
    public void RawStructuresRuns() => Assert.Equal(
        "Some text\nsecond line\nTrue\n1 _MYTAG Some text\n2 CONT second line\n2 _SUB @I1@\n",
        Capture(ReadmeSamples.RawStructures.Run).TrimEnd() + "\n");

    private static GedcomDocument Read(string path)
    {
        using var stream = File.OpenRead(path);
        return new GedcomImportAdapter().Parse(stream);
    }

    private static string SampleDirectory() => Path.Combine(Root, "tests", "Gedcom.Vector.Tests", "ReadmeSamples");

    private static string Lines(string text) => text.ReplaceLineEndings("\n");

    private static List<string> GettingStartedBlocks()
    {
        var readme = Lines(File.ReadAllText(Path.Combine(Root, "README.md")));
        var start = readme.IndexOf(" Getting Started\n", StringComparison.Ordinal);
        Assert.True(start >= 0, "README.md has no Getting Started section.");
        var section = readme[start..readme.IndexOf("\n## ", start, StringComparison.Ordinal)];

        // Only these two languages are allowed, so that a C# block fenced as cs, c# or C# is not skipped.
        List<string> blocks = [];
        string? language = null;
        foreach (var line in section.Split('\n'))
        {
            var text = line.Trim();
            if (text.StartsWith("```", StringComparison.Ordinal) || text.StartsWith("~~~", StringComparison.Ordinal))
            {
                if (language is null)
                {
                    Assert.True(text is "```csharp" or "```bash", $"Use csharp or bash as the fence language, not: {text}");
                    language = text[3..];
                    if (language == "csharp")
                    {
                        blocks.Add("");
                    }
                }
                else
                {
                    language = null;
                }
            }
            else if (language == "csharp")
            {
                blocks[^1] += line + "\n";
            }
        }

        return blocks;
    }

    // The using directives, a blank line, and the body of Run without its indentation.
    private static string SampleText(string name)
    {
        const string open = "    public static void Run()\n    {\n";
        var source = Lines(File.ReadAllText(Path.Combine(SampleDirectory(), name + ".cs")));
        var usings = source[..source.IndexOf("namespace ", StringComparison.Ordinal)];
        var body = source[(source.IndexOf(open, StringComparison.Ordinal) + open.Length)..source.LastIndexOf("    }\n}", StringComparison.Ordinal)];
        return usings + string.Join('\n', body.Split('\n').Select(line => line.Length > 8 ? line[8..] : ""));
    }

    private static string Capture(Action run)
    {
        var original = Console.Out;
        using var output = new StringWriter();
        Console.SetOut(output);
        try
        {
            run();
        }
        finally
        {
            Console.SetOut(original);
        }

        return Lines(output.ToString());
    }

    // Runs a test where the samples' relative paths point to a new directory that holds family.ged.
    private static void InTemporaryDirectory(Action test)
    {
        var original = Environment.CurrentDirectory;
        var directory = Directory.CreateTempSubdirectory("gedcom-vector-readme-").FullName;
        Environment.CurrentDirectory = directory;
        try
        {
            using (var file = File.Create("family.ged"))
            {
                GedcomTestData.ToStream(Family).CopyTo(file);
            }

            test();
        }
        finally
        {
            Environment.CurrentDirectory = original;
            TemporaryDirectory.DeleteBestEffort(directory);
        }
    }
}
