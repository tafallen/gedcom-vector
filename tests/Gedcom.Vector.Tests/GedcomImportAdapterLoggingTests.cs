using Gedcom.Vector;
using Gedcom.Vector.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Gedcom;

public class GedcomImportAdapterLoggingTests
{
    [Fact]
    public void ParseSuccessfulParseLogsSummaryAtInformationLevel()
    {
        var logger = new CapturingLogger<GedcomImportAdapter>();
        var adapter = new GedcomImportAdapter(logger, Options.Create(new GedcomImportOptions()));

        adapter.Parse(GedcomTestData.ToStream("0 @I1@ INDI\n1 NAME John /Doe/\n"));

        Assert.Single(logger.Levels, LogLevel.Information);
        Assert.Equal(
            "Parsed GEDCOM input: 1 individuals, 0 families, 0 diagnostics",
            Assert.Single(logger.Messages));
    }

    [Fact]
    public void ParseLogsTheDiagnosticCount()
    {
        var logger = new CapturingLogger<GedcomImportAdapter>();
        var adapter = new GedcomImportAdapter(logger, Options.Create(new GedcomImportOptions()));

        var document = adapter.Parse(GedcomTestData.ToStream("0 @I1@ INDI\n1 SEX Q\n0 @F1@ FAM\n"));

        Assert.Single(document.Diagnostics);
        Assert.Equal("Parsed GEDCOM input: 1 individuals, 1 families, 1 diagnostics", Assert.Single(logger.Messages));
    }

    // 1.x reported "no individuals or families" as an error and logged nothing; an empty valid file is valid in 2.0.
    [Fact]
    public async Task ParseAsyncOfAValidEmptyFileLogsTheSummaryOnce()
    {
        var logger = new CapturingLogger<GedcomImportAdapter>();
        var adapter = new GedcomImportAdapter(logger, Options.Create(new GedcomImportOptions()));

        var document = await adapter.ParseAsync(GedcomTestData.ToStream(""));

        Assert.DoesNotContain(document.Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Error);
        Assert.Single(logger.Messages);
        Assert.StartsWith("Parsed GEDCOM input: 0 individuals, 0 families, ", logger.Messages[0], StringComparison.Ordinal);
    }

    private const string Dated =
        "0 @I1@ INDI\n1 BIRT\n2 DATE 1900?\n1 DEAT\n2 DATE 1 JAN 1950\n2 AGE xyz\n1 FOO x\n";

    [Fact]
    public void ParseWithInformationOffChecksNoValue()
    {
        var logger = new CapturingLogger<GedcomImportAdapter> { MinimumLevel = LogLevel.Warning };
        var adapter = new GedcomImportAdapter(logger, Options.Create(new GedcomImportOptions { ValueChecks = GedcomValueChecks.OnAccess }));

        var document = adapter.Parse(GedcomTestData.ToStream(Dated));

        Assert.Empty(logger.Messages);
        Assert.All(document.Individuals[0].Events, e => Assert.Null(e.Detail.Date!.CachedParse));
    }

    [Fact]
    public void ParseWithInformationOnLogsTheFullCount()
    {
        var full = new GedcomImportAdapter(new CapturingLogger<GedcomImportAdapter>(), Options.Create(new GedcomImportOptions { ValueChecks = GedcomValueChecks.Full }))
            .Parse(GedcomTestData.ToStream(Dated));
        var logger = new CapturingLogger<GedcomImportAdapter>();
        var adapter = new GedcomImportAdapter(logger, Options.Create(new GedcomImportOptions { ValueChecks = GedcomValueChecks.OnAccess }));

        adapter.Parse(GedcomTestData.ToStream(Dated));

        Assert.True(full.Diagnostics.Count >= 3);
        Assert.Equal("Parsed GEDCOM input: 1 individuals, 0 families, " + full.Diagnostics.Count + " diagnostics", Assert.Single(logger.Messages));
    }

    [Fact]
    public void ParseOfATooLargeFileDoesNotLogASummary()
    {
        var logger = new CapturingLogger<GedcomImportAdapter>();
        var adapter = new GedcomImportAdapter(logger, Options.Create(new GedcomImportOptions { MaxFileSizeBytes = 10 }));

        adapter.Parse(GedcomTestData.ToStream("0 @I1@ INDI\n"));

        Assert.Empty(logger.Messages);
    }
}
