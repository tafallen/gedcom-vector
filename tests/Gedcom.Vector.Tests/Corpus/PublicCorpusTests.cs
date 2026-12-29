using System.Security.Cryptography;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Tests.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Corpus;

public class PublicCorpusTests
{
    [Fact]
    public void EveryCommittedFileMatchesItsHash()
    {
        var committed = PublicCorpus.Listed.Where(f => f.IsCommitted).ToList();
        Assert.NotEmpty(committed);
        var problems = HashProblems(committed);

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>
    /// Every downloaded entry exists and matches its hash. Skipped on a machine that has none of the downloaded files,
    /// unless <c>GEDCOM_VECTOR_REQUIRE_CORPUS</c> is <c>1</c> (the corpus CI job), where a missing file is a failure.
    /// The message names manifest paths only.
    /// </summary>
    [SkippableFact]
    public void DownloadedCorpusIsComplete()
    {
        var downloaded = PublicCorpus.Listed.Where(f => !f.IsCommitted).ToList();
        Assert.NotEmpty(downloaded);
        var required = Environment.GetEnvironmentVariable("GEDCOM_VECTOR_REQUIRE_CORPUS") == "1";
        var anyPresent = downloaded.Exists(f => File.Exists(f.FullPath));
        Skip.If(!anyPresent && !required, "No downloaded corpus file is present. Run tools/Get-Corpus.ps1.");

        var problems = HashProblems(downloaded);

        Assert.True(problems.Count == 0, problems.Count + " downloaded file(s) wrong. Run tools/Get-Corpus.ps1."
            + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    /// <summary>The tokenizer reads every line of the corpus as its full path does.</summary>
    [Theory]
    [MemberData(nameof(PublicCorpus.PresentTextFiles), MemberType = typeof(PublicCorpus))]
    public void ShortAndFullPathsAgreeOnTheCorpus(string path)
    {
        using var stream = new MemoryStream(PublicCorpus.ReadBytes(path), writable: false);
        using var lines = new GedcomLineReader(stream, GedcomEncodingDetector.Detect(stream));
        var wrong = new List<int>();
        while (lines.TryReadLine(out var line, out var lineNumber))
        {
            if (!TokenizerShortPathTests.Same(GedcomLineTokenizer.Tokenize(line), GedcomLineTokenizer.TokenizeFull(line)))
            {
                wrong.Add(lineNumber);
            }
        }

        Assert.True(wrong.Count == 0, "Lines read differently: " + string.Join(", ", wrong.Take(10)));
    }

    [Fact]
    public void ManifestEntriesAreComplete()
    {
        var entries = PublicCorpus.Entries;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var problems = new List<string>();
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            var label = "entry " + i + " (" + e.Path + ")";
            if (string.IsNullOrWhiteSpace(e.Path) || string.IsNullOrWhiteSpace(e.Repository)
                || string.IsNullOrWhiteSpace(e.SourcePath) || string.IsNullOrWhiteSpace(e.License)
                || string.IsNullOrWhiteSpace(e.Origin))
            {
                problems.Add(label + " has an empty field.");
            }

            if (!IsHex(e.Commit, 40))
            {
                problems.Add(label + " has no 40-digit commit.");
            }

            if (!IsHex(e.Sha256, 64))
            {
                problems.Add(label + " has no 64-digit lower-case hash.");
            }

            if (e.Stored is not ("committed" or "downloaded"))
            {
                problems.Add(label + " is neither committed nor downloaded.");
            }

            if (e.Path.Contains("..", StringComparison.Ordinal) || e.Path.StartsWith('/') || e.Path.Contains('\\')
                || e.SourcePath.Contains("..", StringComparison.Ordinal))
            {
                problems.Add(label + " has an unsafe path.");
            }

            if (!seen.Add(e.Path))
            {
                problems.Add(label + " repeats a path.");
            }
        }

        Assert.Equal(55, entries.Count(e => e.Stored == "committed"));
        Assert.Equal(81, entries.Count(e => e.Stored == "downloaded"));
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EveryCommittedCorpusFileIsListed()
    {
        var listed = new HashSet<string>(
            PublicCorpus.Entries.Where(e => e.Stored == "committed").Select(e => e.Path), StringComparer.Ordinal);
        var message = PublicCorpus.FindUnlistedCorpusFiles(CorpusPaths.Root, listed);
        Assert.True(message is null, message);
    }

    [Fact]
    public void NoGedcomFileOutsideTheCorpus()
    {
        var message = PublicCorpus.FindStrayGedcomFiles(CorpusPaths.Root);
        Assert.True(message is null, message);
    }

    [Fact]
    public void GuardMessagesNameTheFolderOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), "gv-guard-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "docs"));
            File.WriteAllText(Path.Combine(root, "docs", "Secret Name.ged"), "0 HEAD");
            Directory.CreateDirectory(Path.Combine(root, "tests", "corpus", "public"));
            File.WriteAllText(Path.Combine(root, "tests", "corpus", "public", "inside.ged"), "0 HEAD");
            Directory.CreateDirectory(Path.Combine(root, "bin"));
            File.WriteAllText(Path.Combine(root, "bin", "skipped.GED"), "0 HEAD");

            var message = PublicCorpus.FindStrayGedcomFiles(root);

            Assert.NotNull(message);
            Assert.Contains("docs", message, StringComparison.Ordinal);
            Assert.Contains("1", message, StringComparison.Ordinal);
            Assert.DoesNotContain("Secret", message, StringComparison.Ordinal);
            Assert.DoesNotContain("inside", message, StringComparison.Ordinal);
            Assert.DoesNotContain("skipped", message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void GuardAcceptsATreeWithoutStrayFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "gv-guard-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "docs"));
            File.WriteAllText(Path.Combine(root, "docs", "notes.md"), "text");
            Assert.Null(PublicCorpus.FindStrayGedcomFiles(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void GuardReportsNestedAndMisspeltCorpusFolders()
    {
        var root = NewRoot();
        try
        {
            var corpus = Path.Combine(root, "tests", "corpus");
            Directory.CreateDirectory(Path.Combine(corpus, "smoke", "Hidden Smoke Tree"));
            File.WriteAllText(Path.Combine(corpus, "smoke", "README.md"), "none");
            File.WriteAllText(Path.Combine(corpus, "smoke", "Hidden Smoke Tree", "Smoke Person.ged"), "0 HEAD");
            Directory.CreateDirectory(Path.Combine(corpus, "public", "Nested Public Name"));
            File.WriteAllText(Path.Combine(corpus, "public", "Nested Public Name", "Public Person.ged"), "0 HEAD");
            Directory.CreateDirectory(Path.Combine(root, "docs", "Family Name"));
            File.WriteAllText(Path.Combine(root, "docs", "Family Name", "Docs Person.GED"), "0 HEAD");

            var unlisted = PublicCorpus.FindUnlistedCorpusFiles(root, new HashSet<string>());
            Assert.NotNull(unlisted);
            Assert.Contains("tests/corpus/smoke (1)", unlisted, StringComparison.Ordinal);
            Assert.Contains("tests/corpus/public (1)", unlisted, StringComparison.Ordinal);

            var stray = PublicCorpus.FindStrayGedcomFiles(root);
            Assert.NotNull(stray);
            Assert.Contains("docs (1)", stray, StringComparison.Ordinal);

            foreach (var message in new[] { unlisted, stray })
            {
                foreach (var forbidden in new[] { "Hidden", "Smoke Person", "Nested", "Public Person", "Family", "Docs Person" })
                {
                    Assert.DoesNotContain(forbidden, message, StringComparison.Ordinal);
                }
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void GuardComparesCorpusFolderNamesByExactCase()
    {
        var root = NewRoot();
        try
        {
            var upper = Path.Combine(root, "tests", "corpus", "PUBLIC");
            Directory.CreateDirectory(upper);
            File.WriteAllText(Path.Combine(upper, "Upper Person.ged"), "0 HEAD");

            var message = PublicCorpus.FindStrayGedcomFiles(root);

            Assert.NotNull(message);
            Assert.Contains("tests (1)", message, StringComparison.Ordinal);
            Assert.DoesNotContain("PUBLIC", message, StringComparison.Ordinal);
            Assert.DoesNotContain("Upper", message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // The files that are missing or whose bytes do not have the pinned hash, by manifest path.
    private static List<string> HashProblems(List<PublicCorpusFile> files)
    {
        var problems = new List<string>();
        foreach (var file in files)
        {
            if (!File.Exists(file.FullPath))
            {
                problems.Add(file.Path + " is missing.");
                continue;
            }

            var actual = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file.FullPath)));
            if (actual != file.Sha256)
            {
                problems.Add(file.Path + " has hash " + actual + ", the manifest says " + file.Sha256 + ".");
            }
        }

        return problems;
    }

    private static string NewRoot() => Path.Combine(Path.GetTempPath(), "gv-guard-" + Guid.NewGuid().ToString("N"));

    private static bool IsHex(string value, int length) =>
        value.Length == length && value.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));
}
