using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>Locates the committed smoke corpus by walking up from the test output directory to the repository root.</summary>
internal static class CorpusPaths
{
    /// <summary>Gets the smoke corpus directory (<c>tests/corpus/smoke</c>).</summary>
    internal static string Smoke { get; } = FindSmoke();

    /// <summary>Returns the path of one smoke corpus file.</summary>
    internal static string SmokeFile(string fileName) => Path.Combine(Smoke, fileName);

    /// <summary>Returns the smoke corpus files matching <paramref name="pattern"/>, sorted by name.</summary>
    internal static IReadOnlyList<string> SmokeFiles(string pattern = "*.ged")
    {
        var files = Directory.GetFiles(Smoke, pattern);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        return files;
    }

    private static string FindSmoke()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Gedcom.Vector.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "tests", "corpus", "smoke");
    }
}
