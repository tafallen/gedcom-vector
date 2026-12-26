using System.Collections.ObjectModel;
using System.Reflection;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>The shape of the public adapters and results (Plan 6b Ruling 7), and the refusal of undefined versions.</summary>
public class ApiShapeTests
{
    private const GedcomSpecVersion Undefined = (GedcomSpecVersion)99;

    [Theory]
    [InlineData(typeof(GedcomImportAdapter))]
    [InlineData(typeof(GedcomExportWriter))]
    [InlineData(typeof(GedcomWriteResult))]
    [InlineData(typeof(ConversionResult))]
    [InlineData(typeof(ConversionEntry))]
    public void AdaptersAndResultsAreSealedClasses(Type type)
    {
        Assert.True(type.IsClass, type.Name);
        Assert.True(type.IsSealed, type.Name);

        // A record has a compiler-made clone method and equality contract.
        Assert.Null(type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));
        Assert.Null(type.GetProperty("EqualityContract", BindingFlags.NonPublic | BindingFlags.Instance));
    }

    [Theory]
    [InlineData(typeof(GedcomWriteResult))]
    [InlineData(typeof(ConversionResult))]
    [InlineData(typeof(ConversionEntry))]
    public void ResultsHaveGetOnlyProperties(Type type)
    {
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);

        Assert.NotEmpty(properties);
        Assert.All(properties, p => Assert.Null(p.SetMethod));
    }

    [Fact]
    public void OnlyTheWriteResultCanBeCreatedOutsideTheLibrary()
    {
        var constructor = Assert.Single(typeof(GedcomWriteResult).GetConstructors());
        Assert.Equal(
            [typeof(IReadOnlyList<GedcomDiagnostic>), typeof(ConversionReport)],
            constructor.GetParameters().Select(p => p.ParameterType));
        Assert.Empty(typeof(ConversionResult).GetConstructors());
        Assert.Empty(typeof(ConversionEntry).GetConstructors());
    }

    [Fact]
    public void TheImportOptionsStayOpen()
    {
        Assert.False(typeof(GedcomImportOptions).IsSealed);
    }

    [Fact]
    public void TheImportOptionsHaveTheirSettableMembers()
    {
        var properties = typeof(GedcomImportOptions).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        Assert.Equal(
            ["EncodingName", "MaxDegreeOfParallelism", "MaxDiagnostics", "MaxFileSizeBytes", "ValueChecks"],
            properties.Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.All(properties, p => Assert.NotNull(p.SetMethod));
        Assert.Equal(typeof(GedcomValueChecks), typeof(GedcomImportOptions).GetProperty("ValueChecks")!.PropertyType);
    }

    [Fact]
    public void TheValueChecksHaveTheirValues()
    {
        Assert.Equal(
            [("OnAccess", 0), ("Full", 1), ("None", 2)],
            Enum.GetValues<GedcomValueChecks>().Select(v => (v.ToString(), (int)v)));
    }

    [Fact]
    public void AWriteResultKeepsACopyOfItsDiagnostics()
    {
        var diagnostic = new GedcomDiagnostic(GedcomDiagnosticCode.ContentNotWritable, GedcomDiagnosticSeverity.Warning, "m");
        var diagnostics = new List<GedcomDiagnostic> { diagnostic };

        var result = new GedcomWriteResult(diagnostics);
        diagnostics.Clear();

        Assert.Same(diagnostic, Assert.Single(result.Diagnostics));
        Assert.Null(result.Conversion);
        Assert.False(result.Diagnostics is List<GedcomDiagnostic>);
        Assert.True(((ICollection<GedcomDiagnostic>)result.Diagnostics).IsReadOnly);
        Assert.Throws<ArgumentNullException>(() => new GedcomWriteResult(null!));
    }

    [Fact]
    public void AWriteResultRefusesANullDiagnostic()
    {
        var diagnostic = new GedcomDiagnostic(GedcomDiagnosticCode.ContentNotWritable, GedcomDiagnosticSeverity.Warning, "m");

        var exception = Assert.Throws<ArgumentException>(() => new GedcomWriteResult([diagnostic, null!]));

        Assert.Equal("diagnostics", exception.ParamName);
    }

    [Fact]
    public void AConversionReportCannotBeChangedThroughItsLists()
    {
        // A 5.5.1 file whose conversion to 7.0 gives entries and a diagnostic.
        var document = Writing.WriterTestHelper.Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @i-1@ INDI\n1 _X y\n0 TRLR\n");
        var options = new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70 };

        new GedcomExportWriter().WriteToString(document, options, out var result);
        var report = Assert.IsType<ConversionReport>(result.Conversion);
        var converted = GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom70).Report;

        foreach (var each in new[] { report, converted })
        {
            Assert.NotEmpty(each.Entries);
            Assert.IsType<ReadOnlyCollection<ConversionEntry>>(each.Entries);
            Assert.IsType<ReadOnlyCollection<GedcomDiagnostic>>(each.Diagnostics);
            Assert.True(((ICollection<ConversionEntry>)each.Entries).IsReadOnly);
            Assert.True(((ICollection<GedcomDiagnostic>)each.Diagnostics).IsReadOnly);
            Assert.Throws<NotSupportedException>(() => ((ICollection<ConversionEntry>)each.Entries).Clear());

            // One wrapper per report, not one per read.
            Assert.Same(each.Entries, each.Entries);
            Assert.Same(each.Diagnostics, each.Diagnostics);
        }
    }

    [Fact]
    public void AWriteResultFromTheWriterCannotBeChanged()
    {
        var document = new GedcomDocument();
        document.Individuals.Add(new Individual { Xref = "@I1@" });
        document.Individuals[0].Events.Add(new IndividualEvent { Kind = (IndividualEventKind)999 });

        new GedcomExportWriter().WriteToString(document, null, out var result);

        Assert.Contains(result.Diagnostics, d => d.Code == GedcomDiagnosticCode.ContentNotWritable);
        Assert.True(((ICollection<GedcomDiagnostic>)result.Diagnostics).IsReadOnly);
        Assert.IsType<ReadOnlyCollection<GedcomDiagnostic>>(result.Diagnostics);
    }

    [Fact]
    public void AnUndefinedSourceVersionThrows()
    {
        var document = new GedcomDocument { SourceVersion = Undefined };
        document.Individuals.Add(new Individual { Xref = "@I1@" });
        var writer = new GedcomExportWriter();
        var to70 = new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70 };
        using var output = new MemoryStream();

        AssertRefused(() => writer.Write(document, output));
        AssertRefused(() => writer.Write(document, output, to70));
        AssertRefused(() => writer.WriteAsync(document, output).GetAwaiter().GetResult());
        AssertRefused(() => writer.WriteToString(document));
        AssertRefused(() => writer.WriteToString(document, to70));
        AssertRefused(() => GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom70));
        AssertRefused(() => GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom551));
        AssertRefused(() => GedzipAdapter.CreateGedzip(document, new GedcomExportWriter(), output));
        AssertRefused(() => GedzipAdapter.CreateGedzip(document, new FakeWriter(), output));

        Assert.Equal(0, output.Length);
    }

    [Fact]
    public void EveryOtherEntryThatTakesAVersionRefusesAnUndefinedOne()
    {
        var structure = GedcomStructure.ParseGedcomText("0 NOTE text");

        AssertRefused(() => structure.ToGedcomText(Undefined));
        AssertRefused(() => GedcomStructure.ParseGedcomText("0 NOTE text", Undefined));
        AssertRefused(() => new global::Gedcom.Vector.Builder.GedcomBuilder(Undefined));
        AssertRefused(() => new GedcomDate("1900").IsValidIn(Undefined));
        AssertRefused(() => new GedcomAge("10y").IsValidIn(Undefined));
        AssertRefused(() => new GedcomTime("10:00").IsValidIn(Undefined));
        AssertRefused(() => new GedcomExportWriter().WriteToString(new GedcomDocument(), new GedcomWriteOptions { TargetVersion = Undefined }));
        AssertRefused(() => GedcomVersionConverter.Convert(new GedcomDocument(), Undefined));
    }

    private static void AssertRefused(Action call) => Assert.ThrowsAny<ArgumentException>(call);

    private static void AssertRefused(Func<object?> call) => Assert.ThrowsAny<ArgumentException>(call);

    // A writer that writes something whatever it is given, so the Gedzip check cannot rely on the writer's own.
    private sealed class FakeWriter : IGedcomExportWriter
    {
        public GedcomWriteResult Write(GedcomDocument document, Stream output, GedcomWriteOptions? options = null)
        {
            output.WriteByte((byte)'0');
            return new GedcomWriteResult([]);
        }

        public Task<GedcomWriteResult> WriteAsync(GedcomDocument document, Stream output, GedcomWriteOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Write(document, output, options));

        public string WriteToString(GedcomDocument document) => "0";

        public string WriteToString(GedcomDocument document, GedcomWriteOptions? options) => "0";

        public string WriteToString(GedcomDocument document, GedcomWriteOptions? options, out GedcomWriteResult result)
        {
            result = new GedcomWriteResult([]);
            return "0";
        }
    }
}
