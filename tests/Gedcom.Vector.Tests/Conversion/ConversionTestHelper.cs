using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>Reads GEDCOM text, converts it to a target version and writes the result in that version with LF ends.</summary>
internal static class ConversionTestHelper
{
    internal static (string Output, ConversionReport Report) Convert(string text, GedcomSpecVersion target, DowngradeStrategy strategy = default)
    {
        var (output, result, _) = ConvertAndWrite(text, target, strategy);
        return (output, result.Report);
    }

    /// <summary>As <see cref="Convert"/>, also returning the conversion result and the diagnostics of the target write.</summary>
    internal static (string Output, ConversionResult Result, IReadOnlyList<GedcomDiagnostic> WriteDiagnostics) ConvertAndWrite(
        string text, GedcomSpecVersion target, DowngradeStrategy strategy = default)
    {
        var result = GedcomVersionConverter.Convert(Read(text), target, strategy);
        var output = Write(result.Document, target, out var diagnostics);
        return (output, result, diagnostics);
    }

    internal static GedcomDocument Read(string text)
    {
        using var stream = new MemoryStream(new UTF8Encoding(false).GetBytes(text));
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions()).Document;
    }

    internal static string Write(GedcomDocument document, GedcomSpecVersion version, out IReadOnlyList<GedcomDiagnostic> diagnostics)
    {
        var text = GedcomDocumentWriter.WriteToString(
            document,
            new GedcomWriteOptions { TargetVersion = version, LineEnding = GedcomLineEnding.Lf },
            out var result);
        diagnostics = result.Diagnostics;
        return text;
    }

    /// <summary>Gets every property of each entry, for comparing entries by value: <see cref="ConversionEntry"/> has no value equality.</summary>
    internal static (string? RecordXref, string TagPath, GedcomDiagnosticCode Code, string Message, ConversionAction Action)[]? Fields(IEnumerable<ConversionEntry>? entries) =>
        entries?.Select(e => (e.RecordXref, e.TagPath, e.Code, e.Message, e.Action)).ToArray();

    /// <summary>Describes report entries by xref, path, code and action only (no values).</summary>
    internal static string Describe(IEnumerable<ConversionEntry> entries) =>
        string.Join(Environment.NewLine, entries.Select(e => e.RecordXref + " " + e.TagPath + " " + e.Code + " " + e.Action));
}
