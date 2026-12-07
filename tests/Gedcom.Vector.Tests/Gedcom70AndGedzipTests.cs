using System;
using System.IO;
using System.Text;

using Gedcom.Vector;
using Gedcom.Vector.Legacy;
using Gedcom.Vector.Parsing;

using Xunit;

namespace Gedcom.Vector.Tests;

public class Gedcom70AndGedzipTests
{
    [Fact]
    public void ParseGedcom70HeaderSetsSpecVersionToGedcom70()
    {
        string gedContent =
            "0 HEAD\n" +
            "1 GEDC\n" +
            "2 VERS 7.0.0\n" +
            "1 CHAR UTF-8\n" +
            "0 @I1@ INDI\n" +
            "1 NAME John /Doe/\n" +
            "0 TRLR\n";

        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(gedContent));
        var result = StreamingGedcomParser.Parse(ms, new GedcomEncodingResult(Encoding.UTF8, false, 0));

        Assert.Equal(GedcomSpecVersion.Gedcom70, result.SpecVersion);
        Assert.Empty(result.Errors);
        Assert.Single(result.Persons);
    }

    [Fact]
    public void ParseGedcom70NonUtf8AddsError()
    {
        string gedContent =
            "0 HEAD\n" +
            "1 GEDC\n" +
            "2 VERS 7.0.0\n" +
            "0 @I1@ INDI\n" +
            "1 NAME John /Doe/\n" +
            "0 TRLR\n";

        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(gedContent));
        // Simulate ANSEL encoding result
        var result = StreamingGedcomParser.Parse(ms, new GedcomEncodingResult(Encoding.Latin1, true, 0));

        Assert.Equal(GedcomSpecVersion.Gedcom70, result.SpecVersion);
        Assert.Contains(result.Errors, e => e.Contains("GEDCOM 7.0 requires UTF-8"));
    }

    [Fact]
    public void ExportGedcom70Writes70Header()
    {
        var result = new GedcomParseResult
        {
            SpecVersion = GedcomSpecVersion.Gedcom70
        };
        result.Persons.Add(new PersonRecord("@I1@", "Jane", "Doe", PersonSex.Female, null, null, null, null));

        var writer = new LegacyGedcomExportWriter();
        string exported = writer.Write(result);

        Assert.Contains("2 VERS 7.0.0", exported);
        Assert.DoesNotContain("LINEAGE-LINKED", exported);
    }

    private const string MinimalGedcom70 =
        "0 HEAD\n" +
        "1 GEDC\n" +
        "2 VERS 7.0\n" +
        "0 @I1@ INDI\n" +
        "1 NAME Zo\u00EB /Baker/\n" +
        "0 TRLR\n";

    [Fact]
    public void ParseUtf8Gedcom70ReportsNoEncodingError()
    {
        using var ms = new MemoryStream(new UTF8Encoding(false).GetBytes(MinimalGedcom70));
        var result = new LegacyGedcomImportAdapter().Parse(ms);

        Assert.Equal(GedcomSpecVersion.Gedcom70, result.SpecVersion);
        Assert.Empty(result.Errors);
        Assert.Single(result.Persons);
    }

    [Fact]
    public void ParseUtf8BomGedcom70ReportsNoEncodingError()
    {
        byte[] bytes = [.. Encoding.UTF8.GetPreamble(), .. new UTF8Encoding(false).GetBytes(MinimalGedcom70)];
        using var ms = new MemoryStream(bytes);
        var result = new LegacyGedcomImportAdapter().Parse(ms);

        Assert.Equal(GedcomSpecVersion.Gedcom70, result.SpecVersion);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void ParseAnsiGedcom70StillReportsEncodingError()
    {
        string content = MinimalGedcom70.Replace("2 VERS 7.0\n", "2 VERS 7.0\n1 CHAR ANSI\n", StringComparison.Ordinal);
        using var ms = new MemoryStream(Encoding.Latin1.GetBytes(content));
        var result = new LegacyGedcomImportAdapter().Parse(ms);

        Assert.Contains(result.Errors, e => e.Contains("GEDCOM 7.0 requires UTF-8", StringComparison.Ordinal));
    }

    // An unrecognised CHAR value falls back to UTF-8 decoding, but the declaration itself is not UTF-8,
    // so a 7.0 file carrying it must still be reported (found by the push security review, 2026-11-22).
    [Fact]
    public void ParseUnrecognisedCharGedcom70ReportsEncodingError()
    {
        string content = MinimalGedcom70.Replace("2 VERS 7.0\n", "2 VERS 7.0\n1 CHAR MACINTOSH\n", StringComparison.Ordinal);
        using var ms = new MemoryStream(Encoding.Latin1.GetBytes(content));
        var result = new LegacyGedcomImportAdapter().Parse(ms);

        Assert.Contains(result.Errors, e => e.Contains("GEDCOM 7.0 requires UTF-8", StringComparison.Ordinal));
    }
}
