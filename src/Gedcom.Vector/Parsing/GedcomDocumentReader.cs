using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Parsing;

/// <summary>The outcome of <see cref="GedcomDocumentReader.Read"/>.</summary>
/// <param name="Document">The document read, with its diagnostics in the order raised.</param>
/// <param name="Accounting">The disposition of every input line, when <see cref="GedcomReadOptions.RecordLineAccounting"/> was set.</param>
/// <param name="ModelAccounting">
/// What the model mapper did with every structure, when <see cref="GedcomReadOptions.RecordLineAccounting"/> and
/// <see cref="GedcomReadOptions.MapModel"/> were both set.
/// </param>
internal sealed record GedcomReadResult(GedcomDocument Document, LineAccounting? Accounting, MappingAccounting? ModelAccounting);

/// <summary>
/// Reads a whole GEDCOM stream into a <see cref="GedcomDocument"/>: detects the encoding and the version, decodes
/// every value (escapes and pointer flags per line in the structure reader, then ANSEL on the folded value), for
/// GEDCOM 7.0 resolves <c>HEAD.SCHMA</c> extension URIs, and then hands each record to the
/// <see cref="GedcomModelMapper"/> (or, with <see cref="GedcomReadOptions.MapModel"/> off, keeps it as an
/// <see cref="ExtensionRecord"/>), record by record as each is read, starting with HEAD itself. Version, encoding and
/// SCHMA come from the first record with a tag, which must be HEAD; placeholder records for stray text before it are
/// skipped for that purpose and kept as extension records.
/// </summary>
internal static class GedcomDocumentReader
{
    internal const string NonSeekableMessage =
        "The provided stream must be seekable. For network or compressed streams, please buffer the content into a MemoryStream first.";

    // About one xref or pointer target per this many bytes of input. The benchmark shape has one record per 120 bytes;
    // sizing the pool up front avoids growing it, which on a large file allocates large-object-heap arrays repeatedly.
    private const int BytesPerPooledXref = 96;
    private const int MaxInitialXrefPool = 131_101;

    private static int XrefPoolCapacity(Stream stream)
    {
        var remaining = Math.Max(0, stream.Length - stream.Position);
        return (int)Math.Clamp(remaining / BytesPerPooledXref, 256, MaxInitialXrefPool);
    }

    /// <summary>
    /// Reads <paramref name="stream"/>, which must be seekable, from its start. The diagnostics go to
    /// <paramref name="collector"/> when given, and otherwise to the document, up to
    /// <see cref="GedcomReadOptions.MaxDiagnostics"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The stream is not seekable.</exception>
    public static GedcomReadResult Read(Stream stream, GedcomReadOptions? options = null, DiagnosticBag? collector = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek)
        {
            throw new ArgumentException(NonSeekableMessage, nameof(stream));
        }

        options ??= new GedcomReadOptions();
        var encoding = GedcomEncodingDetector.Detect(stream);
        var diagnostics = collector ?? new DiagnosticBag(options.MaxDiagnostics);
        var accounting = options.RecordLineAccounting ? new LineAccounting() : null;
        var modelAccounting = options.RecordLineAccounting && options.MapModel ? new MappingAccounting() : null;
        var document = new GedcomDocument();
        var work = new List<GedcomStructure>();
        var version = GedcomSpecVersion.Gedcom551;
        var context = options.MapModel ? new MapContext(version, diagnostics, modelAccounting) : null;
        var mapper = context is null ? null : new GedcomModelMapper(document, context);
        Dictionary<string, string>? schema = null;
        var trailerSeen = false;
        var recordAfterTrailerReported = false;
        var headerChecked = false;

        // Each record's index among all level-0 records: its source order, whether it is modelled or kept.
        var index = 0;
        using (var lines = new GedcomLineReader(stream, encoding, GedcomLineReader.DefaultBufferSize, options.MaxLineLength))
        {
            var reader = new GedcomStructureReader(lines, new GedcomStringPool(XrefPoolCapacity(stream)), diagnostics, accounting) { IsAnsel = encoding.IsAnsel };
            for (; reader.ReadRecord() is { } record; index++)
            {
                // The header is the first record with a tag: placeholder records made from stray text before it do
                // not take its place. They are decoded with the default version, which decodes like any other.
                var isHeaderSlot = !headerChecked && record.Tag.Length > 0;
                var beforeHeader = !headerChecked && !isHeaderSlot;
                if (isHeaderSlot)
                {
                    headerChecked = true;
                    version = DetectVersion(record, encoding, diagnostics);
                    reader.UseVersion(version);
                    if (context is not null)
                    {
                        context.Version = version;
                    }
                }

                if (encoding.IsAnsel)
                {
                    DecodeAnsel(record, work);
                }

                if (isHeaderSlot && version == GedcomSpecVersion.Gedcom70 && options.ResolveExtensionUris && record.Tag == "HEAD")
                {
                    schema = ReadSchema(record);
                }

                if (schema is { Count: > 0 })
                {
                    ApplySchema(record, schema, work);
                }

                if (trailerSeen && !recordAfterTrailerReported)
                {
                    diagnostics.Add(GedcomDiagnosticCode.RecordAfterTrailer, record.SourceLine, DiagnosticArguments.SafeXref(record.Xref));
                    recordAfterTrailerReported = true;
                }

                if (record.Tag == "TRLR")
                {
                    trailerSeen = true;
                }

                if (mapper is null)
                {
                    document.ExtensionRecords.Add(new ExtensionRecord { Structure = record, SourceOrder = index });
                }
                else if (beforeHeader)
                {
                    mapper.KeepRecord(record, index);
                }
                else
                {
                    mapper.MapRecord(record, index);
                }
            }

            // Raised at the end because the message gives the final count.
            var undecodable = encoding.IsAnsel ? reader.UndefinedAnselCount : lines.UndecodableCount;
            if (undecodable > 0)
            {
                var line = encoding.IsAnsel ? reader.FirstUndefinedAnselLine : lines.FirstUndecodableLine;
                diagnostics.Add(GedcomDiagnosticCode.UndecodableText, line, tag: DiagnosticArguments.Count(undecodable));
            }
        }

        mapper?.Complete();

        if (!headerChecked)
        {
            diagnostics.Add(GedcomDiagnosticCode.MissingHeader);
        }

        if (!trailerSeen)
        {
            diagnostics.Add(GedcomDiagnosticCode.MissingTrailer);
        }

        document.SourceVersion = version;
        if (collector is null)
        {
            document.Diagnostics.AddRange(diagnostics.Items);
        }

        return new GedcomReadResult(document, accounting, modelAccounting);
    }

    // Reads HEAD.GEDC.VERS from the raw first record. The VERS value is ASCII, so it needs no decoding first.
    private static GedcomSpecVersion DetectVersion(GedcomStructure first, GedcomEncodingResult encoding, DiagnosticBag diagnostics)
    {
        if (first.Tag != "HEAD")
        {
            diagnostics.Add(GedcomDiagnosticCode.MissingHeader, first.SourceLine, DiagnosticArguments.SafeXref(first.Xref));
            return GedcomSpecVersion.Gedcom551;
        }

        var vers = FindChild(FindChild(first, "GEDC"), "VERS");
        var value = (vers?.Value ?? "").AsSpan().Trim();
        if (value.StartsWith("7.", StringComparison.Ordinal))
        {
            if (encoding.IsAnsel || encoding.DeclaredNonUtf8 || encoding.Encoding is not UTF8Encoding)
            {
                diagnostics.Add(GedcomDiagnosticCode.NonUtf8Encoding, vers!.SourceLine, null, "HEAD.GEDC.VERS");
            }

            return GedcomSpecVersion.Gedcom70;
        }

        if (!value.StartsWith("5.", StringComparison.Ordinal))
        {
            diagnostics.Add(
                GedcomDiagnosticCode.UnknownVersion,
                vers?.SourceLine ?? first.SourceLine,
                null,
                vers is null ? "HEAD" : "HEAD.GEDC.VERS");
        }

        return GedcomSpecVersion.Gedcom551;
    }

    private static GedcomStructure? FindChild(GedcomStructure? parent, string tag)
    {
        if (parent is null)
        {
            return null;
        }

        foreach (var child in parent.ChildSpan)
        {
            if (child.Tag == tag)
            {
                return child;
            }
        }

        return null;
    }

    // ANSEL values are converted after CONC folding, so a diacritic split across lines composes. A pointer stays as it
    // is, like the xref it names, so the two still match. Escapes and pointer flags are not handled here: the
    // structure reader already did both, line by line, on the raw text.
    private static void DecodeAnsel(GedcomStructure record, List<GedcomStructure> work)
    {
        work.Clear();
        work.Add(record);
        while (work.Count > 0)
        {
            var structure = work[^1];
            work.RemoveAt(work.Count - 1);
            if (!structure.ValueIsPointer && structure.Value is { } value)
            {
                structure.Value = AnselDecoder.Decode(value);
            }

            work.AddRange(structure.ChildSpan);
        }
    }

    // HEAD.SCHMA.TAG values "_TAG uri", split at the first space; entries without a space, without a URI, or whose
    // tag does not start with "_" are ignored. The first mapping of a tag wins.
    private static Dictionary<string, string> ReadSchema(GedcomStructure head)
    {
        var schema = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var schma in head.ChildSpan)
        {
            if (schma.Tag != "SCHMA")
            {
                continue;
            }

            foreach (var entry in schma.ChildSpan)
            {
                // The first definition of a tag wins here; Header.Schema keeps every well-formed one.
                if (entry.Tag == "TAG" && SchemaTagParser.TryParse(entry.Value, out var tag, out var uri))
                {
                    schema.TryAdd(tag, uri);
                }
            }
        }

        return schema;
    }

    // Applied to each record as it is completed (HEAD included, once its SCHMA is read), so no second pass is needed.
    private static void ApplySchema(GedcomStructure record, Dictionary<string, string> schema, List<GedcomStructure> work)
    {
        work.Clear();
        work.Add(record);
        while (work.Count > 0)
        {
            var structure = work[^1];
            work.RemoveAt(work.Count - 1);
            if (structure.Tag.StartsWith('_') && schema.TryGetValue(structure.Tag, out var uri))
            {
                structure.ExtensionUri = uri;
            }

            work.AddRange(structure.ChildSpan);
        }
    }
}
