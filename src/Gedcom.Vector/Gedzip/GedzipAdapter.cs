using System.IO.Compression;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Gedzip;

/// <summary>
/// Reads and writes GEDZIP (<c>.gdz</c>) archives: a GEDCOM file, and the media files it names.
/// </summary>
public static class GedzipAdapter
{
    private const string ManifestName = "gedcom.ged";

    /// <summary>
    /// Reads the GEDCOM file of a GEDZIP archive: <c>gedcom.ged</c> at the root of the archive, in any case but preferring
    /// that one. Without it, the only root-level <c>.ged</c> file is read, such as the <c>tree.ged</c> that version 1.x
    /// wrote. Files in subfolders are not considered, and media files are not read: <see cref="ExtractMedia"/> unpacks them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The file is unpacked as <paramref name="importAdapter"/> reads it, not into memory first. For
    /// <see cref="GedcomImportAdapter"/>, one that declares or unpacks to more than
    /// <see cref="GedcomImportOptions.MaxFileSizeBytes"/> gives a document with only a
    /// <see cref="Diagnostics.GedcomDiagnosticCode.FileTooLarge"/> diagnostic. A compressed file is read up to the size the
    /// archive declares for it, even if there is more.
    /// </para>
    /// <para>
    /// That limit counts the unpacked text, and is no tight limit on memory: an archive of under 1 MB can unpack to 100 MB of
    /// very short lines, which is within the default limit and needs over 3 GB as a document. Set a much lower
    /// <see cref="GedcomImportOptions.MaxFileSizeBytes"/> for archives from untrusted sources.
    /// </para>
    /// </remarks>
    /// <param name="gedzipStream">
    /// The archive. It is not disposed. If it is not seekable, <see cref="ZipArchive"/> first copies the whole archive,
    /// still compressed and with its media files, into memory, and no size limit applies to that copy.
    /// </param>
    /// <param name="importAdapter">
    /// The adapter that reads the file, with <see cref="IGedcomImportAdapter.Parse"/>. It gets a seekable, read-only stream
    /// that is valid during the call only. Moving back in it unpacks the file again from its start.
    /// </param>
    /// <returns>The document.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="gedzipStream"/> or <paramref name="importAdapter"/> is null.</exception>
    /// <exception cref="InvalidDataException">
    /// The stream is not a zip archive or is corrupt, or the archive has no root-level <c>.ged</c> file, or several and none
    /// of them is <c>gedcom.ged</c>.
    /// </exception>
    public static GedcomDocument ParseGedzip(Stream gedzipStream, IGedcomImportAdapter importAdapter)
    {
        ArgumentNullException.ThrowIfNull(gedzipStream);
        ArgumentNullException.ThrowIfNull(importAdapter);

        using var archive = new ZipArchive(gedzipStream, ZipArchiveMode.Read, leaveOpen: true);
        using var content = new ZipEntryStream(FindManifest(archive));
        return importAdapter.Parse(content);
    }

    /// <summary>
    /// Writes a document as a GEDZIP archive that holds one file, <c>gedcom.ged</c>, always in GEDCOM 7.0: a 5.5.1 document
    /// is converted. Media files are not added: <see cref="CreateGedzipWithMedia"/> does that.
    /// </summary>
    /// <remarks>
    /// <para>The GEDCOM text is held in memory until it is complete, so nothing is written to the output when it cannot be.</para>
    /// <para>
    /// With <see cref="GedcomExportWriter"/>, the same document and <paramref name="strategy"/> give the same
    /// <c>gedcom.ged</c> everywhere. The bytes of the archive around it, whose timestamp is fixed at 1980-01-01, are the same
    /// only for the same operating system, .NET version, processor architecture and kind of output stream (seekable or not).
    /// To compare archives from different machines, compare the <c>gedcom.ged</c> inside them.
    /// </para>
    /// </remarks>
    /// <param name="document">The document; it is not changed, even when the write converts it.</param>
    /// <param name="exportWriter">The writer of the file, called with <see cref="IGedcomExportWriter.Write"/>.</param>
    /// <param name="outputStream">The target. It need not be seekable, and is not disposed.</param>
    /// <param name="strategy">What to do with 5.5.1 structures that GEDCOM 7.0 cannot hold.</param>
    /// <returns>The diagnostics of the write and, when the document was converted, the conversion report.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="document"/>, <paramref name="exportWriter"/> or <paramref name="outputStream"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">The <see cref="GedcomDocument.SourceVersion"/> of <paramref name="document"/> is not a defined version; nothing is written.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="strategy"/> is not a member of <see cref="DowngradeStrategy"/>.</exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text, for example because its tag or xref is malformed, a model element built in code is nested below level 100, or a list of the document has a null entry (lists of strings may have them).</exception>
    public static GedcomWriteResult CreateGedzip(
        GedcomDocument document,
        IGedcomExportWriter exportWriter,
        Stream outputStream,
        DowngradeStrategy strategy = DowngradeStrategy.ReportAndDrop)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(exportWriter);
        ArgumentNullException.ThrowIfNull(outputStream);
        GedcomSpecVersionCheck.ThrowIfUndefinedSource(document, nameof(document));

        // Before the archive exists: disposing one writes to the output, even after an exception.
        using var buffer = new SegmentedWriteBuffer(SegmentedWriteBuffer.DefaultSegmentLength);
        var options = new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70, DowngradeStrategy = strategy };
        var result = exportWriter.Write(document, buffer, options);

        using var archive = new ZipArchive(outputStream, ZipArchiveMode.Create, leaveOpen: true);
        WriteManifest(archive, buffer);
        return result;
    }

    /// <summary>
    /// Writes a document as a GEDZIP archive with the media files that its multimedia records name. The <c>gedcom.ged</c> is
    /// always in GEDCOM 7.0: a 5.5.1 document is converted, and the files it embeds in other records are packed too.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A file keeps its path when an archive can hold it. Any other file, such as <c>C:\Pictures\gran.jpg</c>, one outside
    /// the folder of the tree or one with a name that some systems do not allow, becomes <c>media/</c> and its file name,
    /// with a number when that is taken, and the <c>gedcom.ged</c> of the archive has the new path. The names do not depend
    /// on the machine. Web links are neither fetched nor changed.
    /// </para>
    /// <para>
    /// A file that is not found is reported and the write goes on. Its path stays in <c>gedcom.ged</c> as it is, so a full
    /// path then shows its folders to whoever opens the archive.
    /// </para>
    /// <para>
    /// Files are copied straight into the archive and not held in memory. A write that throws can therefore leave part of an
    /// archive in the output, unlike <see cref="CreateGedzip"/>. Write to a new file, and give it its final name afterwards.
    /// </para>
    /// </remarks>
    /// <param name="document">The document; it is not changed, even when files are renamed in the archive.</param>
    /// <param name="exportWriter">
    /// The writer of <c>gedcom.ged</c>, called with <see cref="IGedcomExportWriter.Write"/>. It gets a 7.0 document with the
    /// paths for the archive.
    /// </param>
    /// <param name="outputStream">The target. It need not be seekable, and is not disposed.</param>
    /// <param name="media">Where the files come from.</param>
    /// <param name="strategy">What to do with 5.5.1 structures that GEDCOM 7.0 cannot hold.</param>
    /// <returns>The result of writing <c>gedcom.ged</c>, and what became of each file.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="document"/>, <paramref name="exportWriter"/>, <paramref name="outputStream"/> or <paramref name="media"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">The <see cref="GedcomDocument.SourceVersion"/> of <paramref name="document"/> is not a defined version; nothing is written.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="strategy"/> is not a member of <see cref="DowngradeStrategy"/>; nothing is written.</exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text, for example because its tag or xref is malformed, a model element built in code is nested below level 100, or a list of the document has a null entry (lists of strings may have them).</exception>
    public static GedzipWriteResult CreateGedzipWithMedia(
        GedcomDocument document,
        IGedcomExportWriter exportWriter,
        Stream outputStream,
        GedzipMediaOptions media,
        DowngradeStrategy strategy = DowngradeStrategy.ReportAndDrop)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(exportWriter);
        ArgumentNullException.ThrowIfNull(outputStream);
        ArgumentNullException.ThrowIfNull(media);
        GedcomSpecVersionCheck.ThrowIfUndefinedSource(document, nameof(document));
        if (strategy is not (DowngradeStrategy.ReportAndDrop or DowngradeStrategy.ReportAndKeepAsExtension))
        {
            throw new ArgumentOutOfRangeException(nameof(strategy), strategy, "Unknown downgrade strategy.");
        }

        ConversionReport? conversion = null;
        if (document.SourceVersion != GedcomSpecVersion.Gedcom70)
        {
            var converted = GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom70, strategy);
            (document, conversion) = (converted.Document, converted.Report);
        }

        var packer = new GedzipMediaPacker(document);
        using var archive = new ZipArchive(outputStream, ZipArchiveMode.Create, leaveOpen: true);
        packer.CopyTo(archive, media.Open);

        // Last, because its paths depend on which files were found.
        using var buffer = new SegmentedWriteBuffer(SegmentedWriteBuffer.DefaultSegmentLength);
        var options = new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70, DowngradeStrategy = strategy };
        var result = exportWriter.Write(packer.DocumentForArchive(), buffer, options);
        WriteManifest(archive, buffer);
        return new GedzipWriteResult(conversion is null ? result : new GedcomWriteResult(result.Diagnostics, conversion), packer.Items());
    }

    /// <summary>
    /// Unpacks the media files of a GEDZIP archive that the multimedia records of its document name, each to its path under
    /// a folder. The relative paths of the document then work from that folder. Other files in the archive are left alone.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is safe for an archive from someone else. Nothing is written outside the folder: a path that leaves it, or that is
    /// no file name on every system, is reported as <see cref="GedzipMediaStatus.NameNotAllowed"/>. No file is replaced, and
    /// the limits of <paramref name="options"/> hold for what is really unpacked. Set low ones for untrusted archives. A
    /// link that is in the target folder already is followed.
    /// </para>
    /// <para>
    /// Only files of multimedia records are unpacked, since a GEDZIP is always in GEDCOM 7.0, where nothing else names a
    /// file. One that is damaged in the archive is reported, and the others are still unpacked. An exception, such as for a
    /// full disk, leaves the files that were complete by then.
    /// </para>
    /// </remarks>
    /// <param name="gedzipStream">
    /// The archive. It is not disposed. If it is not seekable, <see cref="ZipArchive"/> first copies the whole archive into
    /// memory. After <see cref="ParseGedzip"/>, a seekable stream can be passed as it is.
    /// </param>
    /// <param name="document">The document that <see cref="ParseGedzip"/> read from the archive; it is not changed.</param>
    /// <param name="targetFolder">The folder; it is created when there is something to write and it does not exist.</param>
    /// <param name="options">The limits, or null for the defaults.</param>
    /// <returns>What became of each file.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="gedzipStream"/>, <paramref name="document"/> or <paramref name="targetFolder"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="targetFolder"/> is empty.</exception>
    /// <exception cref="InvalidDataException">The stream is not a zip archive, or its list of files is corrupt.</exception>
    /// <exception cref="IOException">A file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the folder is denied.</exception>
    public static GedzipExtractResult ExtractMedia(
        Stream gedzipStream,
        GedcomDocument document,
        string targetFolder,
        GedzipExtractOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(gedzipStream);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrEmpty(targetFolder);

        var files = new List<(string? Xref, string Path)>();
        foreach (var (xref, payload) in GedzipMediaReferences.Of(document))
        {
            if (GedzipPath.LocalPath(payload, document.SourceVersion) is { } path)
            {
                files.Add((xref, path));
            }
        }

        using var archive = new ZipArchive(gedzipStream, ZipArchiveMode.Read, leaveOpen: true);
        var paths = files.Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        var extractor = new GedzipMediaExtractor(archive, paths, targetFolder, options ?? new GedzipExtractOptions());
        var done = new Dictionary<string, (string? EntryName, GedzipMediaStatus Status)>(StringComparer.Ordinal);
        var items = new List<GedzipMediaItem>();
        foreach (var (xref, path) in files)
        {
            if (!done.TryGetValue(path, out var outcome))
            {
                outcome = extractor.Extract(path);
                done.Add(path, outcome);
            }

            items.Add(new GedzipMediaItem(xref, path, outcome.EntryName, outcome.Status));
        }

        return new GedzipExtractResult(items.AsReadOnly());
    }

    /// <summary>Creates an entry whose time does not depend on when the archive is made.</summary>
    internal static ZipArchiveEntry CreateEntry(ZipArchive archive, string name, CompressionLevel level)
    {
        var entry = archive.CreateEntry(name, level);

        // The earliest time a zip can hold.
        entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return entry;
    }

    private static void WriteManifest(ZipArchive archive, SegmentedWriteBuffer text)
    {
        using var content = CreateEntry(archive, ManifestName, CompressionLevel.Optimal).Open();
        text.WriteTo(content);
    }

    private static ZipArchiveEntry FindManifest(ZipArchive archive)
    {
        ZipArchiveEntry? anyCase = null;
        ZipArchiveEntry? other = null;
        var count = 0;
        foreach (var entry in archive.Entries)
        {
            // Some Windows tools separate folders with a backslash.
            var name = entry.FullName;
            if (!name.EndsWith(".ged", StringComparison.OrdinalIgnoreCase) || name.AsSpan().ContainsAny('/', '\\'))
            {
                continue;
            }

            if (name == ManifestName)
            {
                return entry;
            }

            if (name.Equals(ManifestName, StringComparison.OrdinalIgnoreCase))
            {
                anyCase ??= entry;
            }

            other = entry;
            count++;
        }

        // Entry names can be personal data, so the messages leave them out.
        return anyCase ?? (count, other) switch
        {
            (1, { } only) => only,
            (0, _) => throw new InvalidDataException("The GEDZIP archive has no .ged file at its root."),
            _ => throw new InvalidDataException($"The GEDZIP archive has {count} .ged files at its root and none is named gedcom.ged."),
        };
    }
}
