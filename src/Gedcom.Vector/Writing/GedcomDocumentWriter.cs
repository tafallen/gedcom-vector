using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Writing;

/// <summary>
/// Writes a <see cref="GedcomDocument"/> as GEDCOM text in its own version, or in the other one through
/// <see cref="GedcomVersionConverter"/> when <see cref="GedcomWriteOptions.TargetVersion"/> differs, with the mapping rules' write delegates.
/// Level 0 is <c>HEAD</c> first, then the records and extension records in their order, then <c>0 TRLR</c>
/// (Ruling 6); a <c>HEAD</c> or <c>TRLR</c> the reader kept as an extension record takes the place of an empty header or
/// of the bare trailer instead of being written in its own, and a repeat of either is reported and not written. In 7.0 the body is buffered
/// in pooled chunks and <c>HEAD</c> is written last, into its own buffer, after a collect-only dry run of it, so that
/// <c>HEAD.SCHMA</c> can declare the extension URIs used anywhere. 5.5.1 has no <c>SCHMA</c>: its header is written
/// first and, when writing to a stream, the text is streamed through one pooled chunk, so memory does not grow with the
/// document.
/// </summary>
internal static class GedcomDocumentWriter
{
    private static readonly GedcomWriteOptions DefaultOptions = new();
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly UnicodeEncoding Utf16LittleEndian = new(bigEndian: false, byteOrderMark: false);
    private static readonly byte[] Utf16ByteOrderMark = [0xFF, 0xFE];

    /// <summary>Writes <paramref name="document"/> to <paramref name="stream"/>.</summary>
    /// <param name="document">The document.</param>
    /// <param name="stream">
    /// The target. In 7.0 nothing is written to it when the write throws; in 5.5.1 it is written as the document is, so
    /// a throw can leave part of the file in it.
    /// </param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>
    /// The diagnostics of the write and, when the target version differs from <see cref="GedcomDocument.SourceVersion"/>
    /// and the document was converted, the conversion's report.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// UTF-16 is asked for with GEDCOM 7.0 (parameter <c>options</c>), or the document's <see cref="GedcomDocument.SourceVersion"/>
    /// is not a defined version (parameter <c>document</c>). Either throws before anything is written.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The options name an unknown <see cref="GedcomWriteOptions.TargetVersion"/>,
    /// <see cref="GedcomWriteOptions.DowngradeStrategy"/>, <see cref="GedcomWriteOptions.LineEnding"/> or
    /// <see cref="GedcomWriteOptions.Encoding"/>, or a 5.5.1
    /// <see cref="GedcomWriteOptions.MaxLineLength"/> that is neither 0 nor at least 32 (parameter <c>options</c>).
    /// </exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text (Ruling 9), a model element is nested below level 100 (Plan 6b Ruling 6), or a list of the document has a null entry (lists of strings may have them).</exception>
    public static GedcomWriteResult Write(GedcomDocument document, Stream stream, GedcomWriteOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(stream);
        options ??= DefaultOptions;
        var version = Validate(document, options);
        var report = ConvertIfNeeded(ref document, options);
        var encoding = options.Encoding == GedcomOutputEncoding.Utf16 ? (Encoding)Utf16LittleEndian : Utf8;
        using var context = new WriteContext(version, options);
        if (HeaderFirst(version))
        {
            WriteBom(stream, options);
            context.Body.StreamTo(stream, encoding);
            Fill(document, context, headerFirst: true);
            context.Body.Flush();
        }
        else
        {
            Fill(document, context, headerFirst: false);
            WriteBom(stream, options);
            context.Head.WriteTo(stream, encoding);
            context.Body.WriteTo(stream, encoding);
        }

        return GedcomWriteResult.Owning(context.Diagnostics, report);
    }

    /// <summary>Writes <paramref name="document"/> to a string; <see cref="GedcomWriteOptions.Encoding"/> only shapes the header.</summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <param name="result">The diagnostics of the write and the conversion's report when the document was converted.</param>
    /// <param name="checkXrefs">Whether a 7.0 write reports xrefs that 7.0 does not allow (<see cref="Diagnostics.GedcomDiagnosticCode.InvalidXref"/>).</param>
    /// <param name="collector">What collects the diagnostics of the write, or null for a collector of its own.</param>
    /// <returns>The GEDCOM text.</returns>
    /// <exception cref="ArgumentException">
    /// UTF-16 is asked for with GEDCOM 7.0 (parameter <c>options</c>), or the document's <see cref="GedcomDocument.SourceVersion"/>
    /// is not a defined version (parameter <c>document</c>). Either throws before anything is written.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The options name an unknown <see cref="GedcomWriteOptions.TargetVersion"/>,
    /// <see cref="GedcomWriteOptions.DowngradeStrategy"/>, <see cref="GedcomWriteOptions.LineEnding"/> or
    /// <see cref="GedcomWriteOptions.Encoding"/>, or a 5.5.1
    /// <see cref="GedcomWriteOptions.MaxLineLength"/> that is neither 0 nor at least 32 (parameter <c>options</c>).
    /// </exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text (Ruling 9), a model element is nested below level 100 (Plan 6b Ruling 6), or a list of the document has a null entry (lists of strings may have them).</exception>
    public static string WriteToString(GedcomDocument document, GedcomWriteOptions? options, out GedcomWriteResult result, bool checkXrefs = true, DiagnosticBag? collector = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= DefaultOptions;
        var version = Validate(document, options);
        var report = ConvertIfNeeded(ref document, options);
        using var context = new WriteContext(version, options, checkXrefs, collector);
        var headerFirst = HeaderFirst(version);
        Fill(document, context, headerFirst);
        var text = headerFirst
            ? context.GetText()
            : string.Create(context.Head.Length + context.Body.Length, context, static (span, c) =>
            {
                c.Head.CopyTo(span);
                c.Body.CopyTo(span[c.Head.Length..]);
            });
        result = GedcomWriteResult.Owning(context.Diagnostics, report);
        return text;
    }

    // A HEAD or TRLR the reader kept as an extension record (a HEAD with an xref or payload, a TRLR with substructures,
    // or a repeat of either) is never written in place, so the file keeps one header first and one trailer last. The
    // first kept HEAD stands in for a header that is empty (the reader rejected the file's HEAD, or the model was not
    // mapped, or the document was built in code without one); the first kept TRLR stands in for the bare trailer. A HEAD
    // that gives way to a populated header built in code (no SourceOrder) is reported with NotWrittenInVersion; a HEAD
    // beside a header that was read, and any further HEAD or TRLR, is a repeat, reported with RepeatedHeaderOrTrailer.
    // Neither is written.
    private static (GedcomStructure? Header, GedcomStructure? Trailer) FindKeptHeaderAndTrailer(GedcomDocument document, WriteContext context)
    {
        var records = document.ExtensionRecordsOrNull;
        if (records is null)
        {
            return (null, null);
        }

        var headerWasRead = document.Header.SourceOrder is not null;
        var headerIsPopulated = IsPopulated(document.Header);
        var headerSeen = false;
        GedcomStructure? header = null;
        GedcomStructure? trailer = null;
        for (var i = 0; i < records.Count; i++)
        {
            var structure = context.Entry(records, i, document, nameof(document.ExtensionRecords)).Structure;
            if (!WriteContext.IsHeaderOrTrailer(structure))
            {
                continue;
            }

            if (structure.Tag == "HEAD" && !headerSeen && !headerWasRead)
            {
                headerSeen = true;
                if (headerIsPopulated)
                {
                    context.ReportNotWritten(structure);
                }
                else
                {
                    header = structure;
                }
            }
            else if (structure.Tag == "TRLR" && trailer is null)
            {
                trailer = structure;
            }
            else
            {
                context.ReportRepeated(structure);
            }
        }

        return (header, trailer);
    }

    /// <summary>
    /// Returns whether <paramref name="header"/> differs from a new <see cref="Header"/> in any member: one that was read
    /// (it has a <see cref="GedcomElement.SourceOrder"/>) or one built in code with content. Such a header is written
    /// rather than a <c>HEAD</c> kept as an extension record.
    /// </summary>
    internal static bool IsPopulated(Header header) =>
        header.SourceOrder is not null
        || header.SourceSystem is not null
        || header.Destination is not null
        || header.TransmissionDate is not null
        || header.SubmitterXref is not null
        || header.SubmissionXref is not null
        || header.FileName is not null
        || header.Copyright is not null
        || header.Format is not null
        || header.CharacterSet is not null
        || header.CharacterSetVersion is not null
        || header.Language is not null
        || header.PlaceForm is not null
        || header.Note is not null
        || header.SchemaOrNull is { Count: > 0 }
        || header.ExtensionCount > 0;

    // Only 7.0 has SCHMA, the one header part that depends on the records, so a 5.5.1 header is written first.
    private static bool HeaderFirst(GedcomSpecVersion version) => version == GedcomSpecVersion.Gedcom551;

    private static void WriteBom(Stream stream, GedcomWriteOptions options)
    {
        if (options.Encoding == GedcomOutputEncoding.Utf16)
        {
            stream.Write(Utf16ByteOrderMark);
        }
    }

    // Converts the document when the target version differs from its own; the converted document is in the target
    // version, so the write that follows takes the same-version path. Returns the report, or null with no conversion.
    private static ConversionReport? ConvertIfNeeded(ref GedcomDocument document, GedcomWriteOptions options)
    {
        if (options.TargetVersion is not { } target || target == document.SourceVersion)
        {
            return null;
        }

        var converted = GedcomVersionConverter.Convert(document, target, options.DowngradeStrategy);
        document = converted.Document;
        return converted.Report;
    }

    // Checks the options against the document and returns the version to write. It runs before any conversion, so a
    // bad option throws before the conversion's work; the version written is the same before and after it.
    private static GedcomSpecVersion Validate(GedcomDocument document, GedcomWriteOptions options)
    {
        GedcomSpecVersionCheck.ThrowIfUndefinedSource(document, nameof(document));
        if (options.TargetVersion is not (null or GedcomSpecVersion.Gedcom551 or GedcomSpecVersion.Gedcom70))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.TargetVersion, "Unknown target version.");
        }

        if (options.DowngradeStrategy is not (DowngradeStrategy.ReportAndDrop or DowngradeStrategy.ReportAndKeepAsExtension))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.DowngradeStrategy, "Unknown downgrade strategy.");
        }

        if (options.LineEnding is not (GedcomLineEnding.CrLf or GedcomLineEnding.Lf))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.LineEnding, "Unknown line ending.");
        }

        var version = options.TargetVersion ?? document.SourceVersion;
        if (options.Encoding == GedcomOutputEncoding.Utf16 && version == GedcomSpecVersion.Gedcom70)
        {
            throw new ArgumentException("GEDCOM 7.0 is written as UTF-8 only; UTF-16 is a GEDCOM 5.5.1 encoding.", nameof(options));
        }

        if (options.Encoding is not (GedcomOutputEncoding.Utf8 or GedcomOutputEncoding.Utf16))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Encoding, "Unknown output encoding.");
        }

        if (version == GedcomSpecVersion.Gedcom551 && options.MaxLineLength != 0 && options.MaxLineLength < GedcomLineWriter.MinFoldLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), options.MaxLineLength, "A 5.5.1 MaxLineLength is 0 (no folding) or at least 32.");
        }

        return version;
    }

    // Writes the header, the records and the trailer: the header first into the body, or last into its own buffer after
    // a dry run that collects the extension URIs for SCHMA.
    internal static void Fill(GedcomDocument document, WriteContext context, bool headerFirst)
    {
        var header = document.Header;
        var (keptHeader, keptTrailer) = FindKeptHeaderAndTrailer(document, context);
        if (headerFirst)
        {
            context.WriteHeader(header, HeaderMaps.HeaderMap, keptHeader, dryRun: false, first: true);
            RecordMaps.DocumentMap.WriteChildren(document, "", context, 0);
        }
        else
        {
            context.WriteHeader(header, HeaderMaps.HeaderMap, keptHeader, dryRun: true);
            RecordMaps.DocumentMap.WriteChildren(document, "", context, 0);
            context.WriteHeader(header, HeaderMaps.HeaderMap, keptHeader, dryRun: false);
        }

        context.WriteTrailer(keptTrailer);
    }
}
