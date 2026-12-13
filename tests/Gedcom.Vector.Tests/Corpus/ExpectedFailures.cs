using System.Text.Json;
using Xunit;

namespace Gedcom.Vector.Tests.Corpus;

/// <summary>One entry of <c>tests/corpus/public/expected-failures.json</c>.</summary>
/// <param name="File">The manifest path of the public corpus file.</param>
/// <param name="Check">The check that fails: one of <see cref="ExpectedFailures.TestChecks"/>, or <c>validate</c>.</param>
/// <param name="Message">The validator's message, line numbers removed (<c>validate</c> only).</param>
/// <param name="Count">How often the validator gives <paramref name="Message"/> (<c>validate</c> only).</param>
/// <param name="Reason">What causes the failure and why it is accepted.</param>
internal sealed record ExpectedFailure(string File, string Check, string? Message, int? Count, string Reason);

/// <summary>
/// The failures of the public corpus checks that are known and accepted. An entry that no longer fails makes its check
/// fail, so the list cannot go stale; one for a file that is not on disk is not looked at.
/// </summary>
internal static class ExpectedFailures
{
    /// <summary>Every physical line reaches a raw structure or a diagnostic, and every raw structure the model.</summary>
    internal const string Accounting = "accounting";

    /// <summary>Every standard record is mapped, without a mapping error.</summary>
    internal const string Mapping = "mapping";

    /// <summary>Write, read back and compare, in the file's own version.</summary>
    internal const string RoundTrip = "roundTrip";

    /// <summary>Convert to the other version and back, in both directions.</summary>
    internal const string CrossVersion = "crossVersion";

    /// <summary>The external 7.0 validator. Its script reads these entries, no test does.</summary>
    internal const string Validate = "validate";

    /// <summary>The checks that the tests run.</summary>
    internal static readonly string[] TestChecks = [Accounting, Mapping, RoundTrip, CrossVersion];

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Gets every entry, in file order.</summary>
    internal static IReadOnlyList<ExpectedFailure> Entries { get; } = Load();

    /// <summary>
    /// Passes when there is neither a failure nor an entry for this file and check, or both. Otherwise it fails with a
    /// message that holds the file, the check and <paramref name="failure"/>, which must be free of values.
    /// </summary>
    internal static void Check(string file, string check, string? failure)
    {
        var problem = Problem(Entries, file, check, failure);
        Assert.True(problem is null, problem);
    }

    /// <summary>
    /// Runs one check and passes its result to <see cref="Check(string, string, string?)"/>. A check that throws always
    /// fails, with or without an entry, and is named by the exception's type only.
    /// </summary>
    internal static void Run(string file, string check, Func<string?> run)
    {
        var problem = RunProblem(Entries, file, check, run);
        Assert.True(problem is null, problem);
    }

    /// <summary>What <see cref="Run"/> fails with for these entries, or null when it passes.</summary>
    internal static string? RunProblem(IReadOnlyList<ExpectedFailure> entries, string file, string check, Func<string?> run)
    {
        string? failure;
        try
        {
            failure = run();
        }
        catch (Exception ex)
        {
            // The message and the stack can hold a value.
            return file + ", " + check + ": threw " + ex.GetType().Name;
        }

        return Problem(entries, file, check, failure);
    }

    /// <summary>What <see cref="Check(string, string, string?)"/> fails with for these entries, or null when it passes.</summary>
    internal static string? Problem(IReadOnlyList<ExpectedFailure> entries, string file, string check, string? failure)
    {
        if (Array.IndexOf(TestChecks, check) < 0)
        {
            throw new ArgumentException("No test runs this check.", nameof(check));
        }

        var isExpected = entries.Any(e => e.File == file && e.Check == check);
        return (failure, isExpected) switch
        {
            ({ } text, false) => file + ", " + check + ": " + text,
            (null, true) => file + ", " + check + ": passes, but expected-failures.json has an entry for it. Remove the entry.",
            _ => null,
        };
    }

    /// <summary>What is wrong with <paramref name="entry"/> by itself, or null.</summary>
    internal static string? EntryProblem(ExpectedFailure entry)
    {
        if (!PublicCorpus.Listed.Any(f => f.Path == entry.File))
        {
            return "names a file that the manifest does not list";
        }

        if (string.IsNullOrWhiteSpace(entry.Reason))
        {
            return "has no reason";
        }

        if (entry.Check == Validate)
        {
            return string.IsNullOrWhiteSpace(entry.Message) || entry.Count is not > 0 ? "has no message or count" : null;
        }

        if (Array.IndexOf(TestChecks, entry.Check) < 0)
        {
            return "names an unknown check";
        }

        if (entry.Check == Accounting && PublicCorpus.IsGedzip(entry.File))
        {
            return "names a check that does not run on a GEDZIP archive";
        }

        return entry.Message is null && entry.Count is null ? null : "has a message or count, which only validate uses";
    }

    private static List<ExpectedFailure> Load()
    {
        var json = File.ReadAllText(Path.Combine(CorpusPaths.Public, "expected-failures.json"));
        return JsonSerializer.Deserialize<List<ExpectedFailure>>(json, JsonOptions)
            ?? throw new InvalidDataException("expected-failures.json is empty.");
    }
}
