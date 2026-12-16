using System;
using System.Globalization;
using System.IO;
using System.Text;
using BenchmarkDotNet.Attributes;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Benchmarks;

/// <summary>
/// The stages of a same-version write of <see cref="BenchmarkData"/>, ungated (2.1 Plan 1). <see cref="WriteStageFill"/>
/// fills the write's line buffers and stops; <c>MeasureWritingDocument</c> (in <see cref="WriterBenchmarks"/>) minus it
/// is the cost of making the string, and <see cref="WriteStageToStream"/> (the same fill, then the filled buffers
/// encoded to UTF-8) minus it is the cost of encoding. A real 5.5.1 write to a stream encodes each chunk as it fills
/// instead (Write's streaming path), which these rows do not split. Planning and formatting are interleaved in the fill,
/// record by record, and are not split. A class of its own,
/// as <see cref="WriterBenchmarks"/>, so the document it holds does not enlarge the heap of other rows.
/// </summary>
[MemoryDiagnoser]
public class WriteStageBenchmarks : IDisposable
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private readonly GedcomWriteOptions _options = new();
    private readonly MemoryStream _stream = new();
    private GedcomDocument _document = null!;

    [GlobalSetup]
    public void Setup()
    {
        using var stream = new MemoryStream(BenchmarkData.CreateGedcom());
        _document = GedcomDocumentReader.Read(stream, new GedcomReadOptions()).Document;

        // The rows stand for the real write only while they write what it writes.
        var text = GedcomDocumentWriter.WriteToString(_document, null, out _);
        Check(nameof(WriteStageFill), text.Length, WriteStageFill());
        Check(nameof(WriteStageToStream), Encoding.UTF8.GetByteCount(text), WriteStageToStream());
    }

    // Not sealed: BenchmarkDotNet derives from the class.
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _stream.Dispose();
        }
    }

    [Benchmark]
    public int WriteStageFill()
    {
        var version = _document.SourceVersion;
        var headerFirst = version == GedcomSpecVersion.Gedcom551;
        using var context = new WriteContext(version, _options);
        GedcomDocumentWriter.Fill(_document, context, headerFirst);
        return context.Body.Length + (headerFirst ? 0 : context.Head.Length);
    }

    [Benchmark]
    public long WriteStageToStream()
    {
        _stream.SetLength(0);
        var version = _document.SourceVersion;
        var headerFirst = version == GedcomSpecVersion.Gedcom551;
        using var context = new WriteContext(version, _options);
        GedcomDocumentWriter.Fill(_document, context, headerFirst);
        if (!headerFirst)
        {
            context.Head.WriteTo(_stream, Utf8);
        }

        context.Body.WriteTo(_stream, Utf8);
        return _stream.Length;
    }

    private static void Check(string row, long expected, long actual)
    {
        if (expected != actual)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"{row}: expected {expected}, measured {actual}."));
        }
    }
}
