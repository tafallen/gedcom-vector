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
    /// Writes <paramref name="original"/>, reads the output back, normalises a copy of the original's header wherever the
    /// write raised <see cref="GedcomDiagnosticCode.HeaderValueRewritten"/> (Ruling 7; <paramref name="original"/> is not
    /// changed), compares the two models and writes the re-read document again for the byte check.
    /// </summary>
    internal static RoundTripOutcome RoundTrip(GedcomDocument original, GedcomWriteOptions options)
    {
        var output = WriteBytes(original, options, out var result);
        var reread = ReadBytes(output);
        var expected = WriterTestHelper.NormaliseRewrittenHeader(original, reread, result.Diagnostics);
        var differences = GedcomDocumentComparer.Compare(expected, reread);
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
    public void ComparerLabelsRecordsWithoutXrefByIndex()
    {
        static GedcomDocument Build(int firstOrder, int secondOrder, string secondSex)
        {
            var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom70 };
            document.Individuals.Add(new Individual { SourceOrder = firstOrder, Sex = GedcomEnumValue.Parse<Sex>("M") });
            document.Individuals.Add(new Individual { SourceOrder = secondOrder, Sex = GedcomEnumValue.Parse<Sex>(secondSex) });
            return document;
        }

        var differences = GedcomDocumentComparer.Compare(Build(1, 2, "F"), Build(2, 1, "U"));

        Assert.Equal(["Individuals[1].Sex", "(child order) Individuals[1] is where Individuals[0] was"], differences);
    }

    [Fact]
    public void ComparerTellsRecordsWithOneXrefApart()
    {
        const string text = "0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @S1@ SOUR\n0 @R1@ REPO\n0 @S1@ SOUR\n0 TRLR\n";

        Assert.Empty(GedcomDocumentComparer.Compare(WriterTestHelper.Read(text), WriterTestHelper.Read(text)));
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

        // Every pair reached a typed member: nothing was kept unmodelled, and the fixture has no underscore tags.
        var unmodelled = document.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).ToList();
        Assert.True(unmodelled.Count == 0, string.Join(Environment.NewLine, unmodelled.Select(Describe)));
        var extensions = GedcomDocumentComparer.ExtensionPaths(document);
        Assert.True(extensions.Count == 0, string.Join(Environment.NewLine, extensions));
    }

    [Fact]
    public void ExtensionPathsFindsNestedExtensions()
    {
        var document = WriterTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 BIRT\n2 PLAC p\n3 _X x\n0 _REC\n0 TRLR\n");

        Assert.Equal(["INDI @I1@ .Events[0].Detail.Place.Extensions", "ExtensionRecords"], GedcomDocumentComparer.ExtensionPaths(document));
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

            // The fixture header is canonical: a UTF-8 write rewrites nothing, and a UTF-16 write only CHAR (Ruling 7).
            var expected = options.Encoding == GedcomOutputEncoding.Utf16 ? new[] { "4001 HEAD.CHAR" } : [];
            var raised = outcome.WriteDiagnostics.Select(d => ((int)d.Code).ToString(CultureInfo.InvariantCulture) + " " + d.TagPath).ToArray();
            Assert.Equal(expected, raised);
        }
    }

    [Theory]
    [InlineData("0 HEAD\n1 CHAR UTF-8\n0 @I1@ INDI\n0 TRLR\n")]
    [InlineData("0 HEAD\n1 GEDC\n2 VERS 5.5\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @I1@ INDI\n0 TRLR\n")]
    public void RoundTripNormalisesACopyAndLeavesTheOriginalHeader(string input)
    {
        // A UTF-16 write rewrites CHAR, and GEDC.VERS (added, or 5.5 made 5.5.1), with 4001: normalised on a copy.
        var original = WriterTestHelper.Read(input);
        var header = original.Header;
        var format = header.Format;
        var (version, form) = (format?.Version, format?.Form);

        var outcome = RoundTrip(original, Utf16);

        AssertHeld(outcome, "UTF-16");
        Assert.Contains(outcome.WriteDiagnostics, d => d.Code == GedcomDiagnosticCode.HeaderValueRewritten && d.TagPath == "HEAD.CHAR");
        Assert.Contains(outcome.WriteDiagnostics, d => d.Code == GedcomDiagnosticCode.HeaderValueRewritten && d.TagPath == "HEAD.GEDC.VERS");
        Assert.Same(header, original.Header);
        Assert.Equal("UTF-8", header.CharacterSet);
        Assert.Same(format, header.Format);
        Assert.Equal(version, format?.Version);
        Assert.Same(form, format?.Form);
        Assert.Equal("UNICODE", outcome.Reread.Header.CharacterSet);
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

    [Fact]
    public void AnXrefWithSpacesIsARecordsXrefAndKeepsItsPointers()
    {
        // 5.5.1 allows a space between the @ signs. The NOTE pointer names the record, so nothing is dangling or unmodelled.
        const string Input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @I1@ INDI\n1 NOTE @my note@\n0 @my note@ NOTE Text\n0 TRLR\n";
        var document = WriterTestHelper.AssertRoundTrip(Input);

        Assert.Empty(document.Diagnostics);
        Assert.Equal("@my note@", Assert.Single(document.SharedNotes).Xref);
        Assert.Equal("@my note@", Assert.Single(document.Individuals[0].Notes).SharedNoteXref);

        // Such an xref is not valid 7.0, but is read and written back there too, with the warning every invalid one gets.
        var seven = WriterTestHelper.WriteAndReread(WriterTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @my note@ SNOTE Text\n0 TRLR\n"));
        Assert.Contains("0 @my note@ SNOTE Text\n", seven.Text, StringComparison.Ordinal);
        Assert.Equal(GedcomDiagnosticCode.InvalidXref, Assert.Single(seven.Diagnostics).Code);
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

    [Theory]
    [MemberData(nameof(PublicCorpus.PresentFiles), MemberType = typeof(PublicCorpus))]
    public void PublicCorpusRoundTrips(string path) =>
        ExpectedFailures.Run(path, ExpectedFailures.RoundTrip, () => RoundTripFile(() => PublicCorpus.ReadDocument(path)));

    [SkippableFact]
    public void PrivateCorpusRoundTrips()
    {
        var files = PrivateCorpus.Files();
        var failures = new List<string>();
        for (var i = 0; i < files.Count; i++)
        {
            var path = files[i];
            var index = i;
            if (FileFailure(i, () => RoundTripFile(() => ReadBytes(PrivateCorpus.ReadBytes(path, index)))) is { } failure)
            {
                failures.Add(failure);
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void FileFailureNamesOnlyTheFileAndTheExceptionType()
    {
        var failure = FileFailure(2, () => throw new KeyNotFoundException("Secretvalue at a private path"));

        Assert.Equal("file #3: threw KeyNotFoundException", failure);
        Assert.DoesNotContain("Secretvalue", failure, StringComparison.Ordinal);
        Assert.Null(FileFailure(0, () => null));
        Assert.Equal("file #1: CrLf: 2 difference(s)", FileFailure(0, () => "CrLf: 2 difference(s)"));
    }

    /// <summary>
    /// Runs one private corpus file's round trip and returns its failure as <c>file #N</c> plus the value-free failure
    /// text, or null when it held. Any exception, from reading, parsing, comparing or writing, is reported by its type
    /// name only: its message and stack can hold a path or a value.
    /// </summary>
    internal static string? FileFailure(int index, Func<string?> roundTrip)
    {
        ArgumentNullException.ThrowIfNull(roundTrip);
        var label = "file #" + (index + 1).ToString(CultureInfo.InvariantCulture);
        try
        {
            return roundTrip() is { } failure ? label + ": " + failure : null;
        }
        catch (Exception ex)
        {
            return label + ": threw " + ex.GetType().Name;
        }
    }

    // Round-trips one file, read anew each time, with CRLF and LF; null when both held, else the failures by line ending.
    private static string? RoundTripFile(Func<GedcomDocument> read)
    {
        var failures = new List<string>();
        foreach (var options in new[] { CrLf, Lf })
        {
            if (RoundTrip(read(), options).Failure is { } failure)
            {
                failures.Add(options.LineEnding + ": " + failure);
            }
        }

        return failures.Count == 0 ? null : string.Join(Environment.NewLine, failures);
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
