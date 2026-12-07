using Gedcom.Vector.Model;

namespace Gedcom.Vector;

/// <summary>
/// Reads GEDCOM 5.5.1 and 7.0 streams into <see cref="GedcomDocument"/>s. Problems in a file are reported in
/// <see cref="GedcomDocument.Diagnostics"/>, not thrown.
/// </summary>
public interface IGedcomImportAdapter
{
    /// <summary>
    /// Reads a GEDCOM stream into a typed document.
    /// </summary>
    /// <param name="gedcomFile">
    /// The GEDCOM data. The stream must be seekable; it is read from its start, wherever its position is, and is not disposed.
    /// </param>
    /// <returns>
    /// The document. For a stream longer than <see cref="GedcomImportOptions.MaxFileSizeBytes"/> it holds no records, only a
    /// <see cref="Diagnostics.GedcomDiagnosticCode.FileTooLarge"/> diagnostic. The same goes for a
    /// stream that grows past the limit while it is read; the read stops there.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="gedcomFile"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="gedcomFile"/> is not seekable.</exception>
    GedcomDocument Parse(Stream gedcomFile);

    /// <summary>
    /// Copies a GEDCOM stream into memory asynchronously, then reads it as <see cref="Parse"/> does. The parse itself
    /// is synchronous work on the thread that completes the copy. A stream too long for one memory buffer (about 2 GB) is
    /// read directly, without asynchronous I/O.
    /// </summary>
    /// <param name="gedcomFile">
    /// The GEDCOM data. The stream must be seekable; it is read from its start, wherever its position is, and is not disposed.
    /// </param>
    /// <param name="cancellationToken">Cancels the copy; once the parse has started it runs to its end.</param>
    /// <returns>
    /// The document. For a stream longer than <see cref="GedcomImportOptions.MaxFileSizeBytes"/> it holds no records, only a
    /// <see cref="Diagnostics.GedcomDiagnosticCode.FileTooLarge"/> diagnostic, and nothing is copied.
    /// The same goes for a stream that grows past the limit while it is read; the read stops there.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="gedcomFile"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="gedcomFile"/> is not seekable.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    Task<GedcomDocument> ParseAsync(Stream gedcomFile, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads several GEDCOM streams concurrently across CPU cores, each as <see cref="Parse"/> does. When one fails, no
    /// further stream is started, and the task fails once the reads already running have ended.
    /// </summary>
    /// <param name="gedcomFiles">The GEDCOM streams; each must be a separate, seekable stream.</param>
    /// <param name="cancellationToken">Stops further streams from being started; a read already running ends first.</param>
    /// <returns>The documents, in the order of <paramref name="gedcomFiles"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="gedcomFiles"/> or one of its streams is null.</exception>
    /// <exception cref="ArgumentException">One of the streams is not seekable.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    Task<GedcomDocument[]> ParseParallelAsync(IEnumerable<Stream> gedcomFiles, CancellationToken cancellationToken = default);
}
