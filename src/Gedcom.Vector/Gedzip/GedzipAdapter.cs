using System.IO.Compression;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Gedzip;

/// <summary>
/// Reads and writes the GEDCOM file of GEDZIP (<c>.gdz</c>) archives. Media files are neither packed nor unpacked: use
/// <see cref="ZipArchive"/> for them.
/// </summary>
public static class GedzipAdapter
{
    private const string ManifestName = "gedcom.ged";

    /// <summary>
    /// Reads the GEDCOM file of a GEDZIP archive: <c>gedcom.ged</c> at the root of the archive, in any case but preferring
    /// that one. Without it, the only root-level <c>.ged</c> file is read, such as the <c>tree.ged</c> that version 1.x
    /// wrote. Files in subfolders are not considered, and media files are not read.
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
    /// is converted. Media files are not added.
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
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text, for example because its tag or xref is malformed, or a model element built in code is nested below level 100.</exception>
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
        var entry = archive.CreateEntry(ManifestName, CompressionLevel.Optimal);

        // The earliest time a zip can hold.
        entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using var content = entry.Open();
        buffer.WriteTo(content);
        return result;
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
