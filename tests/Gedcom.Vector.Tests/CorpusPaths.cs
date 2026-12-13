using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>Locates the corpus folders by walking up from the test output directory to the repository root.</summary>
internal static class CorpusPaths
{
    /// <summary>Gets the repository root, the folder that holds <c>Gedcom.Vector.sln</c>. It does not rely on <c>.git</c>.</summary>
    internal static string Root { get; } = FindRoot();

    /// <summary>Gets the smoke corpus directory (<c>tests/corpus/smoke</c>).</summary>
    internal static string Smoke { get; } = Path.Combine(Root, "tests", "corpus", "smoke");

    /// <summary>Gets the directory of the committed public corpus files (<c>tests/corpus/public</c>).</summary>
    internal static string Public { get; } = Path.Combine(Root, "tests", "corpus", "public");

    /// <summary>Gets the directory of the downloaded, git-ignored public corpus files (<c>tests/corpus/downloaded</c>).</summary>
    internal static string Downloaded { get; } = Path.Combine(Root, "tests", "corpus", "downloaded");

    /// <summary>Returns the path of one smoke corpus file.</summary>
    internal static string SmokeFile(string fileName) => Path.Combine(Smoke, fileName);

    /// <summary>Returns the smoke corpus files matching <paramref name="pattern"/>, sorted by name.</summary>
    internal static IReadOnlyList<string> SmokeFiles(string pattern = "*.ged")
    {
        var files = Directory.GetFiles(Smoke, pattern);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        return files;
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Gedcom.Vector.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir.FullName;
    }
}
