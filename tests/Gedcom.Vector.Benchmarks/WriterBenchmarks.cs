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
        // The same 4,000-individual / 2,000-family text as ParserBenchmarks.
        var sb = new StringBuilder();
        sb.AppendLine("0 HEAD");
        sb.AppendLine("1 SOUR FAMTree");
        sb.AppendLine("1 GEDC");
        sb.AppendLine("2 VERS 5.5.1");
        sb.AppendLine("2 FORM LINEAGE-LINKED");
        sb.AppendLine("1 CHAR UTF-8");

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
            if (i <= 2000)
            {
                sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"1 FAMS @F{(i + 1) / 2}@");
            }
            else
            {
                sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"1 FAMC @F{i - 2000}@");
            }
        }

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

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(sb.ToString()));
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
