using System;
using System.IO;

using Gedcom.Vector;
using Gedcom.Vector.Legacy;

using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>
/// Pins the expected parse outcome of every smoke corpus file so the AOT and JIT builds cannot both be
/// wrong in the same way without a test noticing.
/// </summary>
public class SmokeCorpusTests
{
    [Theory]
    [InlineData("ansel-551.ged", GedcomSpecVersion.Gedcom551, 4, 1)]
    [InlineData("ansi-551.ged", GedcomSpecVersion.Gedcom551, 4, 1)]
    [InlineData("utf16le-551.ged", GedcomSpecVersion.Gedcom551, 4, 1)]
    [InlineData("utf8bom-551.ged", GedcomSpecVersion.Gedcom551, 3, 1)]
    [InlineData("utf8-70.ged", GedcomSpecVersion.Gedcom70, 3, 1)]
    public void ParseSmokeFileHasExpectedSummary(string fileName, GedcomSpecVersion spec, int persons, int families)
    {
        using var stream = File.OpenRead(CorpusPaths.SmokeFile(fileName));

        var result = new LegacyGedcomImportAdapter().Parse(stream);

        Assert.Equal(spec, result.SpecVersion);
        Assert.Equal(persons, result.Persons.Count);
        Assert.Equal(families, result.Families.Count);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void ParseSmokeGedzipHasExpectedSummary()
    {
        using var stream = File.OpenRead(CorpusPaths.SmokeFile("sample-70.gdz"));

        var result = LegacyGedzipAdapter.ParseGedzip(stream, new LegacyGedcomImportAdapter());

        Assert.Equal(GedcomSpecVersion.Gedcom70, result.SpecVersion);
        Assert.Equal(3, result.Persons.Count);
        Assert.Single(result.Families);
        Assert.Empty(result.Errors);
    }
}
