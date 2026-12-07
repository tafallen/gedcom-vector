using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BenchmarkDotNet.Attributes;
using Gedcom.Vector;
using Gedcom.Vector.Legacy;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gedcom.Vector.Benchmarks;

[MemoryDiagnoser]
public class ParserBenchmarks
{
    private byte[] _gedcomBytes = null!;
    private LegacyGedcomImportAdapter _importAdapter = null!;
    private GedcomParseResult _parsedResult = null!;
    private LegacyGedcomExportWriter _exportWriter = null!;
    private LegacyGedcomTreeContext _legacyContext = null!;
    private GedcomDocument _document = null!;
    private Individual _targetIndividual = null!;
    private GedcomTreeContext _context = null!;

    // Each setup keeps only what its rows use: a second tree held in memory changes the garbage collections of every row.
    [GlobalSetup]
    public void Setup()
    {
        _gedcomBytes = CreateGedcom();

        _importAdapter = new LegacyGedcomImportAdapter(
            NullLogger<LegacyGedcomImportAdapter>.Instance,
            Options.Create(new GedcomImportOptions { MaxFileSizeBytes = 10_000_000 })
        );

        using var stream = new MemoryStream(_gedcomBytes);
        _parsedResult = _importAdapter.Parse(stream);
        _exportWriter = new LegacyGedcomExportWriter();
        _legacyContext = new LegacyGedcomTreeContext(_parsedResult);
    }

    [GlobalSetup(Targets = [nameof(QueryChildrenLinq), nameof(QueryChildrenFluent), nameof(CreateTreeContext)])]
    public void SetupDocument()
    {
        _gedcomBytes = CreateGedcom();

        using var stream = new MemoryStream(_gedcomBytes);
        _document = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
        _targetIndividual = _document.Individuals.First(i => i.Xref == "@I50@");
        _context = _document.ToContext();
    }

    private static byte[] CreateGedcom()
    {
        var sb = new StringBuilder();
        sb.AppendLine("0 HEAD");
        sb.AppendLine("1 SOUR FAMTree");
        sb.AppendLine("1 GEDC");
        sb.AppendLine("2 VERS 5.5.1");
        sb.AppendLine("2 FORM LINEAGE-LINKED");
        sb.AppendLine("1 CHAR UTF-8");

        // Generate 4000 individuals
        for (int i = 1; i <= 4000; i++)
        {
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"0 @I{i}@ INDI");
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"1 NAME John{i} /Doe/");
            sb.AppendLine("2 GIVN John");
            sb.AppendLine("2 SURN Doe");
            sb.AppendLine("1 SEX M");
            sb.AppendLine("1 BIRT");
            sb.AppendLine("2 DATE 1 JAN 1900");
            sb.AppendLine("2 PLAC New York, USA");
            
            // Individuals 1 to 2000 are spouses in families 1 to 1000
            if (i <= 2000)
            {
                sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"1 FAMS @F{(i + 1) / 2}@");
            }
            // Individuals 2001 to 4000 are children in families 1 to 2000
            else
            {
                sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"1 FAMC @F{i - 2000}@");
            }
        }

        // Generate 2000 families
        for (int i = 1; i <= 2000; i++)
        {
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"0 @F{i}@ FAM");
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"1 HUSB @I{i * 2 - 1}@");
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"1 WIFE @I{i * 2}@");
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"1 CHIL @I{i + 2000}@");
            sb.AppendLine("1 MARR");
            sb.AppendLine("2 DATE 1 JUN 1925");
        }

        sb.AppendLine("0 TRLR");

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    [Benchmark(Baseline = true)]
    public GedcomParseResult MeasureParsingGedcomVector()
    {
        using var stream = new MemoryStream(_gedcomBytes);
        return _importAdapter.Parse(stream);
    }

    [Benchmark]
    public object MeasureParsingGedcomNetSDK()
    {
        var tempFile = Path.GetTempFileName();
        File.WriteAllBytes(tempFile, _gedcomBytes);
        try
        {
            using var parser = new Patagames.GedcomNetSdk.Parser(tempFile);
            var trans = new Patagames.GedcomNetSdk.GedcomTransmission();
            trans.Deserialize(parser);
            return trans;
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Benchmark]
    public object MeasureParsingGeneGenie()
    {
        var parser = new GeneGenie.Gedcom.Parser.GedcomParser();
        string text = Encoding.UTF8.GetString(_gedcomBytes);
        parser.GedcomParse(text);
        return parser;
    }

    [Benchmark]
    public object MeasureParsingFamilyTreeProject()
    {
        using var stream = new MemoryStream(_gedcomBytes);
        using var reader = FamilyTreeProject.GEDCOM.IO.GEDCOMReader.Create(stream);
        var doc = new FamilyTreeProject.GEDCOM.GEDCOMDocument();
        doc.Load(reader);
        return doc;
    }

    [Benchmark]
    public string MeasureExporting()
    {
        return _exportWriter.Write(_parsedResult);
    }

    [Benchmark]
    public string MeasureExportingContext()
    {
        return _exportWriter.Write(_legacyContext);
    }

    [Benchmark]
    public List<Individual> QueryChildrenLinq()
    {
        var targetXref = _targetIndividual.Xref;
        return _document.Families
            .Where(f => f.Husband?.Xref == targetXref || f.Wife?.Xref == targetXref)
            .SelectMany(f => f.Children)
            .Select(child => _document.Individuals.FirstOrDefault(i => i.Xref == child.Xref))
            .Where(i => i is not null)
            .ToList()!;
    }

    [Benchmark]
    public List<Individual> QueryChildrenFluent()
    {
        return _context.ChildrenOf(_targetIndividual).ToList();
    }

    [Benchmark]
    public GedcomTreeContext CreateTreeContext()
    {
        return _document.ToContext();
    }

    [Benchmark]
    public GedcomDocument MeasureReadingStructures()
    {
        using var stream = new MemoryStream(_gedcomBytes);
        // The Plan 2 workload: structures only, comparable with earlier rows. Model mapping is measured separately.
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = false }).Document;
    }

    [Benchmark]
    public GedcomDocument MeasureReadingDocument()
    {
        using var stream = new MemoryStream(_gedcomBytes);
        // The same workload as MeasureReadingStructures with the model mapper on.
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
    }
}
