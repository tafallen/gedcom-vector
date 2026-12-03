using System.Globalization;
using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Gedcom.Vector.Tests.Corpus;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>
/// The writer's proof: the document comparer, the generated spec fixtures of both versions and round trips of the
/// fixtures, the smoke corpus and the private corpus. A round trip writes, re-reads, normalises the header lines the
/// write rewrote (Ruling 7), compares the models and checks that a second write is byte-identical to the first.
/// </summary>
public class RoundTripTests
{
    private static readonly GedcomWriteOptions CrLf = new();

    private static readonly GedcomWriteOptions Lf = new() { LineEnding = GedcomLineEnding.Lf };

    private static readonly GedcomWriteOptions Utf16 = new() { Encoding = GedcomOutputEncoding.Utf16 };

    /// <summary>The outcome of <see cref="RoundTrip"/>.</summary>
    /// <param name="Output">The bytes of the first write.</param>
    /// <param name="WriteDiagnostics">The diagnostics of the first write.</param>
    /// <param name="Reread">The document read back from <paramref name="Output"/>.</param>
    /// <param name="Differences">The comparer's differences between the (normalised) original and the re-read document.</param>
    /// <param name="Instability">Null when the second write equals the first, else where it first differs (a line number).</param>
    internal sealed record RoundTripOutcome(byte[] Output, IReadOnlyList<GedcomDiagnostic> WriteDiagnostics, GedcomDocument Reread, List<string> Differences, string? Instability)
    {
        /// <summary>Gets a value-free description of what failed, or null when the round trip held.</summary>
        public string? Failure =>
            Differences.Count == 0 && Instability is null
                ? null
                : (Instability ?? "") + (Instability is not null && Differences.Count > 0 ? Environment.NewLine : "")
                    + (Differences.Count > 0 ? GedcomDocumentComparer.Describe(Differences) : "");
    }

    /// <summary>
    /// Writes <paramref name="original"/>, reads the output back, normalises the original's header wherever the write
    /// raised <see cref="GedcomDiagnosticCode.HeaderValueRewritten"/> (Ruling 7; this changes <paramref name="original"/>),
    /// compares the two models and writes the re-read document again for the byte check.
    /// </summary>
    internal static RoundTripOutcome RoundTrip(GedcomDocument original, GedcomWriteOptions options)
    {
        var output = WriteBytes(original, options, out var result);
        var reread = ReadBytes(output);
        NormaliseHeader(original, reread, result.Diagnostics);
        var differences = GedcomDocumentComparer.Compare(original, reread);
        var second = WriteBytes(reread, options, out _);
        return new RoundTripOutcome(output, result.Diagnostics, reread, differences, FirstDifference(output, second));
    }

    /// <summary>Asserts that <paramref name="outcome"/> held, naming <paramref name="label"/> (no values).</summary>
    internal static void AssertHeld(RoundTripOutcome outcome, string label)
    {
        Assert.True(outcome.Failure is null, label + ": " + outcome.Failure);
    }

    internal static GedcomDocument ReadBytes(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions()).Document;
    }

    [Fact]
    public void ComparerReportsAChangedValueByPathWithoutTheValue()
    {
        const string Text = "0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 NAME Ann /Lee/\n2 GIVN Ann\n2 GIVN Secretvalue\n0 TRLR\n";
        var expected = WriterTestHelper.Read(Text);
        var actual = WriterTestHelper.Read(Text.Replace("Secretvalue", "Changedvalue", StringComparison.Ordinal));

        var differences = GedcomDocumentComparer.Compare(expected, actual);

        Assert.Equal(["INDI @I1@ .Names[0].Pieces.Givens[1]"], differences);
        Assert.DoesNotContain(differences, d => d.Contains("Secretvalue", StringComparison.Ordinal) || d.Contains("Changedvalue", StringComparison.Ordinal));
    }

    [Fact]
    public void ComparerReportsMovedExtension()
    {
        const string Before = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n1 BIRT\n1 _MILT Secretvalue\n1 DEAT\n0 TRLR\n";
        const string After = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n1 BIRT\n1 DEAT\n1 _MILT Secretvalue\n0 TRLR\n";

        var differences = GedcomDocumentComparer.Compare(WriterTestHelper.Read(Before), WriterTestHelper.Read(After));

        var difference = Assert.Single(differences);
        Assert.StartsWith("INDI @I1@ .(child order)", difference, StringComparison.Ordinal);
        Assert.Contains("Extensions[0]", difference, StringComparison.Ordinal);
        Assert.DoesNotContain("Secretvalue", difference, StringComparison.Ordinal);
    }

    [Fact]
    public void ComparerReportsAChangedExtensionStructure()
    {
        var expected = WriterTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 _UID a\n2 _SUB b\n0 TRLR\n");
        var actual = WriterTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 _UID a\n2 _SUB c\n0 TRLR\n");

        Assert.Equal(["INDI @I1@ .Extensions[0].Structure (_UID).Children[0] (_SUB).Value"], GedcomDocumentComparer.Compare(expected, actual));
    }

    [Fact]
    public void ComparerIgnoresSourceLineAndRenumberedSourceOrder()
    {
        // The same children in the same order; a folded NOTE moves the extension's line, and the source orders are
        // renumbered (as a write that folds or reorders scalars does).
        var expected = WriterTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n1 SEX M\n1 BIRT\n1 NOTE ab\n1 _MILT x\n1 DEAT\n0 TRLR\n");
        var actual = WriterTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n1 BIRT\n1 SEX M\n1 NOTE a\n2 CONC b\n1 _MILT x\n1 DEAT\n0 TRLR\n");
        var individual = actual.Individuals[0];
        foreach (var element in individual.Events.Concat<GedcomElement>(individual.Notes))
        {
            element.SourceOrder = (element.SourceOrder * 10) + 3;
        }

        individual.Extensions[0].SourceOrder = (individual.Extensions[0].SourceOrder * 10) + 3;
        Assert.NotEqual(expected.Individuals[0].Extensions[0].Structure.SourceLine, individual.Extensions[0].Structure.SourceLine);
        Assert.NotEqual(expected.Individuals[0].Events[1].SourceOrder, individual.Events[1].SourceOrder);

        Assert.Empty(GedcomDocumentComparer.Compare(expected, actual));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void SpecFixtureCoversEveryPair(GedcomSpecVersion version)
    {
        var versions = version == GedcomSpecVersion.Gedcom70 ? GedcomVersions.V70 : GedcomVersions.V551;
        var covered = new HashSet<(string, string)>();
        var failures = new List<string>();
        for (var variant = 0; variant <= 1; variant++)
        {
            foreach (var record in Level0Structures(SpecFixture.Build(version, variant), version))
            {
                Walk(record, "", versions, covered, failures);
            }
        }

        var exclusions = SpecFixtureExclusions(version);
        var rows = 0;
        foreach (var row in SpecFixture.Rows(version))
        {
            rows++;
            var excluded = exclusions.Contains((row.Superstructure, row.Tag));
            if (covered.Contains((row.Superstructure, row.Tag)) == excluded)
            {
                failures.Add((row.Superstructure.Length == 0 ? "(level 0)" : row.Superstructure) + " " + row.Tag
                    + (excluded ? ": listed as an exclusion but generated" : ": not generated"));
            }
        }

        Assert.True(rows > 1000, "The spec table did not load.");
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70, 0)]
    [InlineData(GedcomSpecVersion.Gedcom70, 1)]
    [InlineData(GedcomSpecVersion.Gedcom551, 0)]
    [InlineData(GedcomSpecVersion.Gedcom551, 1)]
    public void SpecFixtureReadsWithoutWarnings(GedcomSpecVersion version, int variant)
    {
        var document = WriterTestHelper.Read(SpecFixture.Build(version, variant));

        Assert.Equal(version, document.SourceVersion);
        var problems = document.Diagnostics.Where(d => d.Severity >= GedcomDiagnosticSeverity.Warning).ToList();
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Select(Describe)));
        Assert.Empty(document.ExtensionRecords);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70, 0)]
    [InlineData(GedcomSpecVersion.Gedcom70, 1)]
    [InlineData(GedcomSpecVersion.Gedcom551, 0)]
    [InlineData(GedcomSpecVersion.Gedcom551, 1)]
    public void SpecFixtureRoundTrips(GedcomSpecVersion version, int variant)
    {
        var allOptions = version == GedcomSpecVersion.Gedcom551 ? new[] { CrLf, Lf, Utf16 } : new[] { CrLf, Lf };
        foreach (var options in allOptions)
        {
            var outcome = RoundTrip(WriterTestHelper.Read(SpecFixture.Build(version, variant)), options);

            AssertHeld(outcome, version + " variant " + variant.ToString(CultureInfo.InvariantCulture) + " " + options.LineEnding + " " + options.Encoding);
            var warnings = outcome.WriteDiagnostics.Where(d => d.Severity >= GedcomDiagnosticSeverity.Warning).ToList();
            Assert.True(warnings.Count == 0, string.Join(Environment.NewLine, warnings.Select(Describe)));
        }
    }

    [Theory]
    [InlineData("7.0")]
    [InlineData("5.5.1")]
    public void InterleavedExtensionsKeepTheirPlaceAndAreStable(string version)
    {
        // Review focus 4: _APID between PAGE and DATA, _MILT between BIRT and DEAT, and _UID before a scalar (SEX), which
        // moves after the scalars on the first write (Plan 3 Ruling 1) and then stays put.
        var input = "0 HEAD\n1 GEDC\n2 VERS " + version + "\n" + (version == "5.5.1" ? "2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n" : "")
            + "0 @I1@ INDI\n1 _UID x\n1 SEX M\n1 BIRT\n2 SOUR @S1@\n3 PAGE p\n3 _APID a\n3 DATA\n4 DATE 1 JAN 2000\n1 _MILT m\n1 DEAT\n"
            + "0 @S1@ SOUR\n1 TITL t\n0 TRLR\n";
        var outcome = RoundTrip(WriterTestHelper.Read(input), Lf);

        AssertHeld(outcome, version);
        Assert.Empty(outcome.WriteDiagnostics);
        var individual = outcome.Reread.Individuals[0];
        Assert.Equal(["_UID", "_MILT"], individual.Extensions.Select(e => e.Structure.Tag));
        Assert.True(individual.Events[0].SourceOrder < individual.Extensions[1].SourceOrder && individual.Extensions[1].SourceOrder < individual.Events[1].SourceOrder);
        var citation = individual.Events[0].Detail.Citations[0];
        Assert.Equal("_APID", Assert.Single(citation.Extensions).Structure.Tag);
        Assert.True(citation.Extensions[0].SourceOrder < citation.Data!.SourceOrder);
    }

    public static TheoryData<string> SmokeFiles()
    {
        var data = new TheoryData<string>();
        foreach (var file in CorpusPaths.SmokeFiles())
        {
            data.Add(Path.GetFileName(file));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SmokeFiles))]
    public void SmokeCorpusRoundTrips(string fileName)
    {
        var bytes = File.ReadAllBytes(CorpusPaths.SmokeFile(fileName));
        foreach (var options in new[] { CrLf, Lf })
        {
            var outcome = RoundTrip(ReadBytes(bytes), options);

            AssertHeld(outcome, fileName + " " + options.LineEnding);
        }
    }

    [SkippableFact]
    public void PrivateCorpusRoundTrips()
    {
        var files = PrivateCorpus.Files();
        var failures = new List<string>();
        for (var i = 0; i < files.Count; i++)
        {
            var bytes = PrivateCorpus.ReadBytes(files[i], i);
            var label = "file #" + (i + 1).ToString(CultureInfo.InvariantCulture);
            foreach (var options in new[] { CrLf, Lf })
            {
                string? failure;
                try
                {
                    failure = RoundTrip(ReadBytes(bytes), options).Failure;
                }
                catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or ArgumentException)
                {
                    // The exception text can hold a path or a value: only its type is named.
                    failure = "the write threw " + ex.GetType().Name;
                }

                if (failure is not null)
                {
                    failures.Add(label + " " + options.LineEnding + ": " + failure);
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // Copies into the original the header lines the write added or changed (Ruling 7): GEDC.VERS, GEDC.FORM and CHAR
    // (with its VERS), from the re-read document.
    private static void NormaliseHeader(GedcomDocument original, GedcomDocument reread, IReadOnlyList<GedcomDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Code != GedcomDiagnosticCode.HeaderValueRewritten)
            {
                continue;
            }

            var header = original.Header;
            switch (diagnostic.TagPath)
            {
                case "HEAD.GEDC.VERS" or "HEAD.GEDC.FORM" when header.Format is null:
                    header.Format = reread.Header.Format;
                    break;
                case "HEAD.GEDC.VERS" when header.Format is { } format:
                    format.Version = reread.Header.Format?.Version;
                    break;
                case "HEAD.GEDC.FORM" when header.Format is { } format:
                    format.Form = reread.Header.Format?.Form;
                    break;
                case "HEAD.CHAR":
                    header.CharacterSet = reread.Header.CharacterSet;
                    header.CharacterSetVersion = reread.Header.CharacterSetVersion;
                    break;
                default:
                    throw new InvalidOperationException("No normalisation for a rewritten header line at " + diagnostic.TagPath + ".");
            }
        }
    }

    private static byte[] WriteBytes(GedcomDocument document, GedcomWriteOptions options, out GedcomWriteResult result)
    {
        using var stream = new MemoryStream();
        result = GedcomDocumentWriter.Write(document, stream, options);
        return stream.ToArray();
    }

    // Null when the two writes are equal, else the 1-based line of the first difference (no bytes are shown).
    private static string? FirstDifference(byte[] first, byte[] second)
    {
        var length = Math.Min(first.Length, second.Length);
        var offset = 0;
        while (offset < length && first[offset] == second[offset])
        {
            offset++;
        }

        if (offset == length && first.Length == second.Length)
        {
            return null;
        }

        var line = 1 + first.AsSpan(0, offset).Count((byte)'\n');
        return "the second write differs from the first at line " + line.ToString(CultureInfo.InvariantCulture);
    }

    private static string Describe(GedcomDiagnostic diagnostic) =>
        ((int)diagnostic.Code).ToString(CultureInfo.InvariantCulture) + " " + diagnostic.Severity + " " + (diagnostic.RecordXref ?? "-") + " " + (diagnostic.TagPath ?? "-")
            + " line " + (diagnostic.Line?.ToString(CultureInfo.InvariantCulture) ?? "-");

    // The level-0 structures of a fixture, each parsed on its own.
    private static IEnumerable<GedcomStructure> Level0Structures(string text, GedcomSpecVersion version)
    {
        var record = new StringBuilder();
        foreach (var line in text.Split('\n'))
        {
            if ((line.StartsWith("0 ", StringComparison.Ordinal) || line.Length == 0) && record.Length > 0)
            {
                yield return GedcomStructure.ParseGedcomText(record.ToString(), version);
                record.Clear();
            }

            if (line.Length > 0)
            {
                record.Append(line).Append('\n');
            }
        }
    }

    private static void Walk(GedcomStructure structure, string superstructure, GedcomVersions version, HashSet<(string, string)> covered, List<string> failures)
    {
        if (!MappingRegistry.Covers(superstructure, structure.Tag, version, out var rule))
        {
            failures.Add((superstructure.Length == 0 ? "(level 0)" : superstructure) + " " + structure.Tag + ": generated but no rule covers it");
            return;
        }

        covered.Add((superstructure, structure.Tag));
        foreach (var child in structure.Children)
        {
            Walk(child, rule.TypeId, version, covered, failures);
        }
    }

    // The pairs SpecFixtureExclusions.txt lists for the version: tab separated version, superstructure, tag, reason.
    private static HashSet<(string, string)> SpecFixtureExclusions(GedcomSpecVersion version)
    {
        var exclusions = new HashSet<(string, string)>();
        var path = Path.Combine(AppContext.BaseDirectory, "Writing", "SpecFixtureExclusions.txt");
        if (!File.Exists(path))
        {
            return exclusions;
        }

        var name = version == GedcomSpecVersion.Gedcom70 ? "7.0" : "5.5.1";
        foreach (var line in File.ReadAllLines(path))
        {
            var columns = line.Split('\t');
            if (columns.Length >= 4 && columns[0] == name)
            {
                exclusions.Add((columns[1], columns[2]));
            }
        }

        return exclusions;
    }
}
