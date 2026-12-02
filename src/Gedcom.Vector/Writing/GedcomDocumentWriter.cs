using System.Text;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Writing;

/// <summary>
/// Writes a <see cref="GedcomDocument"/> as GEDCOM text in its own version, with the mapping rules' write delegates.
/// The whole document is buffered in pooled chunks first, so an unwritable structure throws before any byte reaches
/// the stream. Level 0 is <c>HEAD</c> first, then the records and extension records in their order, then <c>0 TRLR</c>
/// (Ruling 6); a <c>HEAD</c> or <c>TRLR</c> the reader kept as an extension record takes the header's or trailer's place
/// instead of being written in its own, and a repeat of either is reported and not written. <c>HEAD</c> is written last, into its own buffer, after a collect-only dry run of it, so that
/// <c>HEAD.SCHMA</c> can declare the extension URIs used anywhere.
/// </summary>
internal static class GedcomDocumentWriter
{
    private static readonly GedcomWriteOptions DefaultOptions = new();
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly UnicodeEncoding Utf16LittleEndian = new(bigEndian: false, byteOrderMark: false);
    private static readonly byte[] Utf16ByteOrderMark = [0xFF, 0xFE];

    /// <summary>Writes <paramref name="document"/> to <paramref name="stream"/>.</summary>
    /// <param name="document">The document.</param>
    /// <param name="stream">The target; nothing is written to it when the write throws.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The diagnostics of the write.</returns>
    /// <exception cref="NotSupportedException">The target version differs from <see cref="GedcomDocument.SourceVersion"/> (Ruling 1).</exception>
    /// <exception cref="ArgumentException">UTF-16 is asked for with GEDCOM 7.0.</exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text (Ruling 9).</exception>
    public static GedcomWriteResult Write(GedcomDocument document, Stream stream, GedcomWriteOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(stream);
        options ??= DefaultOptions;
        using var context = Build(document, options);
        var encoding = options.Encoding == GedcomOutputEncoding.Utf16 ? (Encoding)Utf16LittleEndian : Utf8;
        if (options.Encoding == GedcomOutputEncoding.Utf16)
        {
            stream.Write(Utf16ByteOrderMark);
        }

        context.Head.WriteTo(stream, encoding);
        context.Body.WriteTo(stream, encoding);
        return new GedcomWriteResult(context.Diagnostics);
    }

    /// <summary>Writes <paramref name="document"/> to a string; <see cref="GedcomWriteOptions.Encoding"/> only shapes the header.</summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <param name="result">The diagnostics of the write.</param>
    /// <returns>The GEDCOM text.</returns>
    /// <exception cref="NotSupportedException">The target version differs from <see cref="GedcomDocument.SourceVersion"/> (Ruling 1).</exception>
    /// <exception cref="ArgumentException">UTF-16 is asked for with GEDCOM 7.0.</exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text (Ruling 9).</exception>
    public static string WriteToString(GedcomDocument document, GedcomWriteOptions? options, out GedcomWriteResult result)
    {
        ArgumentNullException.ThrowIfNull(document);
        using var context = Build(document, options ?? DefaultOptions);
        var text = string.Create(context.Head.Length + context.Body.Length, context, static (span, c) =>
        {
            c.Head.CopyTo(span);
            c.Body.CopyTo(span[c.Head.Length..]);
        });
        result = new GedcomWriteResult(context.Diagnostics);
        return text;
    }

    // A HEAD or TRLR the reader kept as an extension record (a HEAD with an xref or payload, a TRLR with substructures,
    // or a repeat of either) is never written in place, so the file keeps one header first and one trailer last. The
    // first kept HEAD stands in for a header that was never read (no SourceOrder: the reader rejected the file's HEAD,
    // or the model was not mapped); the first kept TRLR stands in for the bare trailer. Any other is reported with
    // NotWrittenInVersion and not written.
    private static (GedcomStructure? Header, GedcomStructure? Trailer) FindKeptHeaderAndTrailer(GedcomDocument document, WriteContext context)
    {
        var records = document.ExtensionRecordsOrNull;
        if (records is null)
        {
            return (null, null);
        }

        var headerWasRead = document.Header.SourceOrder is not null;
        GedcomStructure? header = null;
        GedcomStructure? trailer = null;
        foreach (var record in records)
        {
            var structure = record.Structure;
            if (!WriteContext.IsHeaderOrTrailer(structure))
            {
                continue;
            }

            if (structure.Tag == "HEAD" && header is null && !headerWasRead)
            {
                header = structure;
            }
            else if (structure.Tag == "TRLR" && trailer is null)
            {
                trailer = structure;
            }
            else
            {
                context.ReportNotWritten(structure);
            }
        }

        return (header, trailer);
    }

    private static WriteContext Build(GedcomDocument document, GedcomWriteOptions options)
    {
        var version = options.TargetVersion ?? document.SourceVersion;
        if (version != document.SourceVersion)
        {
            throw new NotSupportedException(
                "Writing a document in a GEDCOM version other than its SourceVersion needs version conversion, which is not supported yet.");
        }

        if (options.Encoding == GedcomOutputEncoding.Utf16 && version == GedcomSpecVersion.Gedcom70)
        {
            throw new ArgumentException("GEDCOM 7.0 is written as UTF-8 only; UTF-16 is a GEDCOM 5.5.1 encoding.", nameof(options));
        }

        if (options.Encoding is not (GedcomOutputEncoding.Utf8 or GedcomOutputEncoding.Utf16))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Encoding, "Unknown output encoding.");
        }

        var context = new WriteContext(version, options);
        try
        {
            var header = document.Header;
            var (keptHeader, keptTrailer) = FindKeptHeaderAndTrailer(document, context);
            context.WriteHeader(header, HeaderMaps.HeaderMap, keptHeader, dryRun: true);
            RecordMaps.DocumentMap.WriteChildren(document, "", context, 0);
            context.WriteHeader(header, HeaderMaps.HeaderMap, keptHeader, dryRun: false);
            context.WriteTrailer(keptTrailer);
            return context;
        }
        catch
        {
            context.Dispose();
            throw;
        }
    }
}
