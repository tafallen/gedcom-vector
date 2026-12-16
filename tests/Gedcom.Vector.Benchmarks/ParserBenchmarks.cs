using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BenchmarkDotNet.Attributes;
using Gedcom.Vector;
using Gedcom.Vector.Dates;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gedcom.Vector.Benchmarks;

[MemoryDiagnoser]
public class ParserBenchmarks
{
    private byte[] _gedcomBytes = null!;
    private GedcomImportAdapter _importAdapter = null!;
    private GedcomExportWriter _exportWriter = null!;
    private GedcomDocument _document = null!;
    private Individual _targetIndividual = null!;
    private GedcomTreeContext _context = null!;
    private string[] _hebrewDates = null!;
    private byte[] _infoDiagnosticBytes = null!;

    // Each setup keeps only what its rows use: a tree held in memory changes the garbage collections of every row.
    [GlobalSetup]
    public void Setup()
    {
        _gedcomBytes = CreateGedcom();
        _importAdapter = new GedcomImportAdapter(
            NullLogger<GedcomImportAdapter>.Instance,
            Options.Create(new GedcomImportOptions { MaxFileSizeBytes = 10_000_000 })
        );
    }

    [GlobalSetup(Target = nameof(MeasureExporting))]
    public void SetupExport()
    {
        _document = ReadDocument();
        _exportWriter = new GedcomExportWriter();
    }

    [GlobalSetup(Target = nameof(MeasureExportingContext))]
    public void SetupExportContext()
    {
        _context = ReadDocument().ToContext();
        _exportWriter = new GedcomExportWriter();
    }

    [GlobalSetup(Targets = [nameof(QueryChildrenLinq), nameof(QueryChildrenFluent), nameof(CreateTreeContext)])]
    public void SetupDocument()
    {
        _document = ReadDocument();
        _targetIndividual = _document.Individuals.First(i => i.Xref == "@I50@");
        _context = _document.ToContext();
    }

    private static GedcomDocument ReadDocument()
    {
        using var stream = new MemoryStream(CreateGedcom());
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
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
            sb.AppendLine(CultureInfo.InvariantCulture, $"0 @I{i}@ INDI");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 NAME John{i} /Doe/");
            sb.AppendLine("2 GIVN John");
            sb.AppendLine("2 SURN Doe");
            sb.AppendLine("1 SEX M");
            sb.AppendLine("1 BIRT");
            sb.AppendLine("2 DATE 1 JAN 1900");
            sb.AppendLine("2 PLAC New York, USA");
            
            // Individuals 1 to 2000 are spouses in families 1 to 1000
            if (i <= 2000)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"1 FAMS @F{(i + 1) / 2}@");
            }
            // Individuals 2001 to 4000 are children in families 1 to 2000
            else
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"1 FAMC @F{i - 2000}@");
            }
        }

        // Generate 2000 families
        for (int i = 1; i <= 2000; i++)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"0 @F{i}@ FAM");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 HUSB @I{i * 2 - 1}@");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 WIFE @I{i * 2}@");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 CHIL @I{i + 2000}@");
            sb.AppendLine("1 MARR");
            sb.AppendLine("2 DATE 1 JUN 1925");
        }

        sb.AppendLine("0 TRLR");

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    [Benchmark(Baseline = true)]
    public GedcomDocument MeasureParsingGedcomVector()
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
        return _exportWriter.WriteToString(_document);
    }

    [Benchmark]
    public string MeasureExportingContext()
    {
        return _exportWriter.WriteToString(_context.Document);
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

    // Ungated micro benchmark: 1,000 distinct Hebrew dates, each parsed (which checks the day) and given its day range.
    [GlobalSetup(Target = nameof(ParseHebrewDates))]
    public void SetupHebrewDates()
    {
        string[] months = ["TSH", "CSH", "KSL", "TVT", "SHV", "ADR", "NSN", "IYR", "SVN", "TMZ", "AAV", "ELL"];
        _hebrewDates = new string[1000];
        for (var i = 0; i < _hebrewDates.Length; i++)
        {
            var year = 5700 + (i % 100);
            var month = months[i % 12];
            _hebrewDates[i] = string.Create(CultureInfo.InvariantCulture, $"@#DHEBREW@ {1 + (i % 29)} {month} {year}");
        }
    }

    [Benchmark]
    public long ParseHebrewDates()
    {
        long total = 0;
        foreach (var text in _hebrewDates)
        {
            var parsed = GedcomDateParser.Parse(text, hasPhrase: false);
            if (parsed.SortRange is { } range)
            {
                total += range.EarliestJdn;
            }
        }

        return total;
    }

    // Ungated micro benchmark: a file with 10,000 Info diagnostics (extra delimiters), all but 100 of them past the cap.
    [GlobalSetup(Target = nameof(ReadInfoDiagnostics))]
    public void SetupInfoDiagnostics()
    {
        var sb = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n1 NAME A /B/\n");
        for (var i = 0; i < 10_000; i++)
        {
            sb.Append("1  NOTE x\n");
        }

        sb.Append("0 TRLR\n");
        _infoDiagnosticBytes = Encoding.UTF8.GetBytes(sb.ToString());
    }

    [Benchmark]
    public GedcomDocument ReadInfoDiagnostics()
    {
        using var stream = new MemoryStream(_infoDiagnosticBytes);
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = false, MaxDiagnostics = 100 }).Document;
    }
}
