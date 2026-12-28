using Xunit;

namespace Gedcom.Vector.Tests.Corpus;

public class ExpectedFailuresTests
{
    private const string File = "gedcom7code/5/tiny-1.ged";
    private const string Archive = "familysearch70/minimal70.gdz";

    private static readonly ExpectedFailure Entry = new(File, ExpectedFailures.RoundTrip, null, null, "A cause.");

    [Fact]
    public void ExpectedFailuresBiteBothWays()
    {
        ExpectedFailure[] entries = [Entry];

        // Neither, and both.
        Assert.Null(ExpectedFailures.Problem([], File, ExpectedFailures.RoundTrip, null));
        Assert.Null(ExpectedFailures.Problem(entries, File, ExpectedFailures.RoundTrip, "LF: 1 difference(s)"));

        // A failure without an entry, also when another check or another file has one.
        Assert.Equal(File + ", roundTrip: LF: 1 difference(s)", ExpectedFailures.Problem([], File, ExpectedFailures.RoundTrip, "LF: 1 difference(s)"));
        Assert.NotNull(ExpectedFailures.Problem(entries, File, ExpectedFailures.Mapping, "a failure"));
        Assert.NotNull(ExpectedFailures.Problem(entries, "gedcom7code/7/tiny-1.ged", ExpectedFailures.RoundTrip, "a failure"));

        // An entry without a failure.
        Assert.Contains("Remove the entry", ExpectedFailures.Problem(entries, File, ExpectedFailures.RoundTrip, null), StringComparison.Ordinal);
    }

    [Fact]
    public void AnExpectedFailureDoesNotHideACrash()
    {
        ExpectedFailure[] entries = [Entry];

        Assert.Null(ExpectedFailures.RunProblem(entries, File, ExpectedFailures.RoundTrip, () => "a failure"));
        Assert.Equal(
            File + ", roundTrip: threw KeyNotFoundException",
            ExpectedFailures.RunProblem(entries, File, ExpectedFailures.RoundTrip, () => throw new KeyNotFoundException("Secretvalue")));
        Assert.NotNull(ExpectedFailures.RunProblem([], File, ExpectedFailures.RoundTrip, () => throw new KeyNotFoundException("Secretvalue")));
    }

    [Fact]
    public void EveryExpectedFailureNamesAListedFileAndAReason()
    {
        var problems = new List<string>();
        var seen = new HashSet<(string, string, string?)>();
        foreach (var entry in ExpectedFailures.Entries)
        {
            var label = entry.File + ", " + entry.Check;
            if (ExpectedFailures.EntryProblem(entry) is { } problem)
            {
                problems.Add(label + " " + problem + ".");
            }

            if (!seen.Add((entry.File, entry.Check, entry.Message)))
            {
                problems.Add(label + " is listed twice.");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EntryProblemsAreFound()
    {
        var validate = new ExpectedFailure(File, ExpectedFailures.Validate, "A message.", 2, "A cause.");
        Assert.Null(ExpectedFailures.EntryProblem(Entry));
        Assert.Null(ExpectedFailures.EntryProblem(validate));
        Assert.Null(ExpectedFailures.EntryProblem(Entry with { File = Archive }));

        Assert.NotNull(ExpectedFailures.EntryProblem(Entry with { File = "gedcom7code/5/missing.ged" }));
        Assert.NotNull(ExpectedFailures.EntryProblem(Entry with { Reason = " " }));
        Assert.NotNull(ExpectedFailures.EntryProblem(Entry with { Check = "roundtrip" }));
        Assert.NotNull(ExpectedFailures.EntryProblem(Entry with { Count = 1 }));
        Assert.NotNull(ExpectedFailures.EntryProblem(Entry with { File = Archive, Check = ExpectedFailures.Accounting }));
        Assert.NotNull(ExpectedFailures.EntryProblem(validate with { Message = null }));
        Assert.NotNull(ExpectedFailures.EntryProblem(validate with { Count = 0 }));
        Assert.Null(ExpectedFailures.EntryProblem(validate with { Check = ExpectedFailures.Validate551 }));
        Assert.NotNull(ExpectedFailures.EntryProblem(validate with { Check = ExpectedFailures.Validate551, Message = null }));
    }
}
