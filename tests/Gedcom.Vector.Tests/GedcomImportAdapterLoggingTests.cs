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

    [Fact]
    public void ParseOfATooLargeFileDoesNotLogASummary()
    {
        var logger = new CapturingLogger<GedcomImportAdapter>();
        var adapter = new GedcomImportAdapter(logger, Options.Create(new GedcomImportOptions { MaxFileSizeBytes = 10 }));

        adapter.Parse(GedcomTestData.ToStream("0 @I1@ INDI\n"));

        Assert.Empty(logger.Messages);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<LogLevel> Levels { get; } = new();

        public List<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Levels.Add(logLevel);
            Messages.Add(formatter(state, exception));
        }
    }
}
