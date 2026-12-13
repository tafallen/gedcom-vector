using System.Security.Cryptography;
using Xunit;

namespace Gedcom.Vector.Tests.Corpus;

public class PublicCorpusTests
{
    private static readonly string[] NonCorpusNames = ["manifest.json", "expected-failures.json", "README.md", "LICENSE"];

    [Fact]
    public void EveryCommittedFileMatchesItsHash()
    {
        var committed = PublicCorpus.Entries.Where(e => e.Stored == "committed").ToList();
        Assert.NotEmpty(committed);
        var problems = new List<string>();
        foreach (var entry in committed)
        {
            var full = Path.Combine(CorpusPaths.Public, entry.Path);
            if (!File.Exists(full))
            {
                problems.Add(entry.Path + " is missing.");
                continue;
            }

            var actual = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(full)));
            if (actual != entry.Sha256)
            {
                problems.Add(entry.Path + " has hash " + actual + ", the manifest says " + entry.Sha256 + ".");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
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
        var unlisted = new List<string>();
        foreach (var file in Directory.EnumerateFiles(CorpusPaths.Public, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(CorpusPaths.Public, file).Replace('\\', '/');
            if (NonCorpusNames.Contains(Path.GetFileName(file), StringComparer.Ordinal) || listed.Contains(relative))
            {
                continue;
            }

            unlisted.Add(Path.GetDirectoryName(relative)?.Replace('\\', '/') ?? string.Empty);
        }

        var readme = File.ReadAllText(Path.Combine(CorpusPaths.Smoke, "README.md"));
        foreach (var file in Directory.EnumerateFiles(CorpusPaths.Smoke))
        {
            var name = Path.GetFileName(file);
            if (name != "README.md" && !readme.Contains(name, StringComparison.Ordinal))
            {
                unlisted.Add("smoke");
            }
        }

        Assert.True(unlisted.Count == 0, "Corpus files that are not listed: " + Summarise(unlisted));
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

    private static bool IsHex(string value, int length) =>
        value.Length == length && value.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    private static string Summarise(IEnumerable<string> folders) =>
        string.Join(", ", folders.GroupBy(f => f, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key.Length == 0 ? "(root)" : g.Key) + " (" + g.Count() + ")"));
}
