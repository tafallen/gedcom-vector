using System.IO;
using System.Text;
using BenchmarkDotNet.Attributes;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Benchmarks;

/// <summary>
/// The Plan 5 writer and the Plan 5b version converter, which both start from a mapped document. They have their own
/// class so that the document they hold (about 15 MB live) does not enlarge the heap the <see cref="ParserBenchmarks"/>
/// run with, which doubled MeasureExporting's time.
/// </summary>
[MemoryDiagnoser]
public class WriterBenchmarks
{
    private GedcomDocument _document = null!;
    private GedcomSpecVersion _otherVersion;

    [GlobalSetup]
    public void Setup()
    {
        // The same 4,000-individual / 2,000-family file as ParserBenchmarks.
        using var stream = new MemoryStream(BenchmarkData.CreateGedcom());
        _document = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
        _otherVersion = _document.SourceVersion == GedcomSpecVersion.Gedcom70 ? GedcomSpecVersion.Gedcom551 : GedcomSpecVersion.Gedcom70;
    }

    [Benchmark]
    public string MeasureWritingDocument()
    {
        // The document read once in setup, written in its own version with the default options.
        return GedcomDocumentWriter.WriteToString(_document, null, out _);
    }

    [Benchmark]
    public GedcomDocument MeasureConvertingDocument()
    {
        // The document read once in setup (5.5.1), converted to the other version with the default strategy: its
        // own-version write, the raw read, the rows, the loss sweep and the target mapping (Ruling 2).
        return GedcomVersionConverter.Convert(_document, _otherVersion).Document;
    }
}
