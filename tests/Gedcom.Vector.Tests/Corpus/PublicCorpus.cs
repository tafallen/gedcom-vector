using System.Text.Json;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Corpus;

/// <summary>One line of <c>tests/corpus/public/manifest.json</c>.</summary>
/// <param name="Path">Relative to <c>tests/corpus/public/</c> for a committed file, to <c>tests/corpus/downloaded/</c> otherwise.</param>
/// <param name="Repository">The upstream GitHub repository.</param>
/// <param name="Commit">The full upstream commit the file is pinned to.</param>
/// <param name="SourcePath">The file's path in the upstream repository.</param>
/// <param name="Sha256">The lower-case hexadecimal SHA-256 of the file's bytes.</param>
/// <param name="License">An SPDX identifier, or <c>none stated</c>.</param>
/// <param name="Origin">The program that wrote the file, or <c>hand-written</c>, or <c>unknown</c>.</param>
/// <param name="Stored"><c>committed</c> or <c>downloaded</c>.</param>
internal sealed record ManifestEntry(
    string Path,
    string Repository,
    string Commit,
    string SourcePath,
    string Sha256,
    string License,
    string Origin,
    string Stored);

/// <summary>A public corpus file: its manifest path, its pinned hash and where it lives on disk.</summary>
internal sealed record PublicCorpusFile(string Path, string Sha256, bool IsCommitted, string FullPath);

/// <summary>
/// The pinned public corpus. Committed files live under <c>tests/corpus/public/</c>; the others are fetched into the
/// git-ignored <c>tests/corpus/downloaded/</c> and may be absent.
/// </summary>
internal static class PublicCorpus
{
    private static readonly string[] NonCorpusNames = ["manifest.json", "expected-failures.json", "README.md", "LICENSE"];
    private static readonly string[] SkippedAtAnyDepth = ["bin", "obj"];
    private static readonly string[] SkippedAtRoot = [".git", ".superpowers", "artifacts"];
    private static readonly string[] CorpusFolders = ["public", "smoke", "downloaded", "private"];
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Gets every manifest entry, in manifest order.</summary>
    internal static IReadOnlyList<ManifestEntry> Entries { get; } = LoadEntries();

    /// <summary>Gets every file the manifest lists, whether or not it is on disk.</summary>
    internal static IReadOnlyList<PublicCorpusFile> Listed { get; } = Entries
        .Select(e => new PublicCorpusFile(
            e.Path,
            e.Sha256,
            e.Stored == "committed",
            System.IO.Path.Combine(e.Stored == "committed" ? CorpusPaths.Public : CorpusPaths.Downloaded, e.Path)))
        .ToList();

    /// <summary>Gets all committed files and the downloaded files found on disk, sorted by path.</summary>
    internal static IReadOnlyList<PublicCorpusFile> Present { get; } = Listed
        .Where(f => f.IsCommitted || File.Exists(f.FullPath))
        .OrderBy(f => f.Path, StringComparer.Ordinal)
        .ToList();

    /// <summary>Reads the bytes of a listed file, named by its manifest path.</summary>
    internal static byte[] ReadBytes(string path)
    {
        var file = Listed.FirstOrDefault(f => f.Path == path)
            ?? throw new ArgumentException("The manifest does not list this path.", nameof(path));
        return File.ReadAllBytes(file.FullPath);
    }

    /// <summary>Whether the file is a GEDZIP archive (<c>.gdz</c>), which has no lines of its own to account for.</summary>
    internal static bool IsGedzip(string path) => path.EndsWith(".gdz", StringComparison.Ordinal);

    /// <summary>Reads a listed file, named by its manifest path, as a document; an archive through <see cref="GedzipAdapter"/>.</summary>
    internal static GedcomDocument ReadDocument(string path)
    {
        var bytes = ReadBytes(path);
        if (!IsGedzip(path))
        {
            return RoundTripTests.ReadBytes(bytes);
        }

        using var stream = new MemoryStream(bytes, writable: false);
        return GedzipAdapter.ParseGedzip(stream, new GedcomImportAdapter());
    }

    /// <summary>The paths of all files in <see cref="Present"/>, for a theory.</summary>
    public static TheoryData<string> PresentFiles() => new(Present.Select(f => f.Path));

    /// <summary>The paths of the files in <see cref="Present"/> that are GEDCOM text, not archives.</summary>
    public static TheoryData<string> PresentTextFiles() => new(Present.Where(f => !IsGedzip(f.Path)).Select(f => f.Path));

    /// <summary>
    /// Looks for <c>.ged</c> and <c>.gdz</c> files (any case) under <paramref name="root"/>, outside the corpus folders
    /// and the build and tool folders. Returns null when there are none, otherwise a message with folder names and counts
    /// only. It never names a file, because a stray file could be somebody's private tree.
    /// </summary>
    internal static string? FindStrayGedcomFiles(string root)
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        Walk(new DirectoryInfo(root), string.Empty, counts);
        if (counts.Count == 0)
        {
            return null;
        }

        var total = counts.Values.Sum();
        var folders = string.Join(", ", counts.Select(c => c.Key + " (" + c.Value + ")"));
        return total + " GEDCOM file(s) found outside the corpus folders. Folders: " + folders
            + ". Move them to tests/corpus/private/ or delete them.";
    }

    /// <summary>
    /// Looks under <paramref name="root"/> for files in <c>tests/corpus/public</c> that are not in
    /// <paramref name="listedCommitted"/> (manifest paths, forward slashes), and for files in <c>tests/corpus/smoke</c>
    /// that are in a subfolder or that the folder's README does not name. Returns null when all are listed, otherwise a
    /// message with the two corpus folders and counts only, never a file or nested folder name.
    /// </summary>
    internal static string? FindUnlistedCorpusFiles(string root, IReadOnlySet<string> listedCommitted)
    {
        var publicDir = System.IO.Path.Combine(root, "tests", "corpus", "public");
        var smokeDir = System.IO.Path.Combine(root, "tests", "corpus", "smoke");
        var publicCount = 0;
        if (Directory.Exists(publicDir))
        {
            foreach (var file in Directory.EnumerateFiles(publicDir, "*", SearchOption.AllDirectories))
            {
                var relative = System.IO.Path.GetRelativePath(publicDir, file).Replace('\\', '/');
                if (!NonCorpusNames.Contains(System.IO.Path.GetFileName(file), StringComparer.Ordinal)
                    && !listedCommitted.Contains(relative))
                {
                    publicCount++;
                }
            }
        }

        var smokeCount = 0;
        if (Directory.Exists(smokeDir))
        {
            var readmePath = System.IO.Path.Combine(smokeDir, "README.md");
            var readme = File.Exists(readmePath) ? File.ReadAllText(readmePath) : string.Empty;
            foreach (var file in Directory.EnumerateFiles(smokeDir, "*", SearchOption.AllDirectories))
            {
                var nested = !string.Equals(System.IO.Path.GetDirectoryName(file), smokeDir.TrimEnd('\\', '/'), StringComparison.Ordinal);
                var name = System.IO.Path.GetFileName(file);
                if (nested || (name != "README.md" && !readme.Contains(name, StringComparison.Ordinal)))
                {
                    smokeCount++;
                }
            }
        }

        if (publicCount + smokeCount == 0)
        {
            return null;
        }

        var parts = new List<string>();
        if (publicCount > 0)
        {
            parts.Add("tests/corpus/public (" + publicCount + ")");
        }

        if (smokeCount > 0)
        {
            parts.Add("tests/corpus/smoke (" + smokeCount + ")");
        }

        return "Corpus files that are not listed: " + string.Join(", ", parts) + ".";
    }

    private static void Walk(DirectoryInfo dir, string relative, SortedDictionary<string, int> counts)
    {
        var stray = 0;
        foreach (var file in dir.EnumerateFiles())
        {
            var ext = file.Extension;
            if (ext.Equals(".ged", StringComparison.OrdinalIgnoreCase) || ext.Equals(".gdz", StringComparison.OrdinalIgnoreCase))
            {
                stray++;
            }
        }

        if (stray > 0)
        {
            var top = relative.Length == 0 ? "(root)" : relative.Split('/')[0];
            counts[top] = counts.GetValueOrDefault(top) + stray;
        }

        foreach (var child in dir.EnumerateDirectories())
        {
            if (child.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            var childRelative = relative.Length == 0 ? child.Name : relative + "/" + child.Name;
            if (SkippedAtAnyDepth.Contains(child.Name, StringComparer.OrdinalIgnoreCase)
                || (relative.Length == 0 && SkippedAtRoot.Contains(child.Name, StringComparer.OrdinalIgnoreCase))
                || (relative == "tests/corpus" && CorpusFolders.Contains(child.Name, StringComparer.Ordinal)))
            {
                continue;
            }

            Walk(child, childRelative, counts);
        }
    }

    private static List<ManifestEntry> LoadEntries()
    {
        var json = File.ReadAllText(System.IO.Path.Combine(CorpusPaths.Public, "manifest.json"));
        return JsonSerializer.Deserialize<List<ManifestEntry>>(json, JsonOptions)
            ?? throw new InvalidDataException("manifest.json is empty.");
    }
}
