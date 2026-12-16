using System;
using System.IO;
using BenchmarkDotNet.Attributes;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Benchmarks;

/// <summary>
/// Reads and writes one real file, the first path listed in <c>GEDCOM_VECTOR_PRIVATE_CORPUS</c>. Local runs only: it is
/// in no gated filter and not in CI. Without the variable <see cref="IsConfigured"/> is false and <see cref="Program"/>
/// filters the class out, so a run of every benchmark stays clean. It prints nothing of its own: the file text never
/// reaches the output, only BenchmarkDotNet's table.
/// </summary>
[MemoryDiagnoser]
public class PrivateFileBenchmarks
{
    /// <summary>The environment variable that lists the private corpus files.</summary>
    public const string VariableName = "GEDCOM_VECTOR_PRIVATE_CORPUS";

    private byte[] _bytes = null!;
    private GedcomDocument _document = null!;

    /// <summary>True when the variable names at least one path.</summary>
    public static bool IsConfigured => FirstPath() is not null;

    private static string? FirstPath()
    {
        var value = Environment.GetEnvironmentVariable(VariableName);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var first = value.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return first.Length == 0 ? null : first[0];
    }

    /// <summary>Reads the first file the variable names. A missing file throws without naming it.</summary>
    /// <exception cref="InvalidOperationException">The variable is not set.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    internal static byte[] ReadBytes()
    {
        var path = FirstPath() ?? throw new InvalidOperationException(VariableName + " is not set.");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The first file named by " + VariableName + " does not exist.");
        }

        return File.ReadAllBytes(path);
    }

    [GlobalSetup]
    public void Setup()
    {
        // Reached only when IsConfigured.
        _bytes = ReadBytes();
        using var stream = new MemoryStream(_bytes);
        _document = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
    }

    [Benchmark]
    public GedcomDocument MeasureReadingPrivateFile()
    {
        using var stream = new MemoryStream(_bytes);
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
    }

    [Benchmark]
    public string MeasureWritingPrivateFile()
    {
        return GedcomDocumentWriter.WriteToString(_document, null, out _);
    }
}
