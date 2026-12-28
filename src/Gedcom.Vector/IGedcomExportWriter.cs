using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector;

/// <summary>
/// Writes <see cref="GedcomDocument"/>s as GEDCOM 5.5.1 or 7.0. What a write could not keep as it was is reported in its
/// <see cref="GedcomWriteResult"/>.
/// </summary>
public interface IGedcomExportWriter
{
    /// <summary>
    /// Writes a document to a stream. In 5.5.1 the output is written as the document is, so a write that throws can leave
    /// part of the file in it; in 7.0 the text is held in memory and nothing is written when a structure cannot be.
    /// </summary>
    /// <remarks>
    /// The elements of a list are written in list order. Their <see cref="GedcomElement.SourceOrder"/> places them among the
    /// other children of their parent.
    /// </remarks>
    /// <param name="document">The document; it is not changed, even when the write converts it.</param>
    /// <param name="output">The target, written from its current position. It need not be seekable, and is neither flushed nor disposed.</param>
    /// <param name="options">The options, or null for the defaults, which write the document in its <see cref="GedcomDocument.SourceVersion"/>.</param>
    /// <returns>
    /// The diagnostics of the write and, when <see cref="GedcomWriteOptions.TargetVersion"/> asked for another version, the
    /// conversion report.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> or <paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> asks for UTF-16 with GEDCOM 7.0, or the <see cref="GedcomDocument.SourceVersion"/> of <paramref name="document"/> is not a defined version; nothing is written.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> holds a value that <see cref="GedcomWriteOptions"/> does not allow.</exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text, for example because its tag or xref is malformed, a model element built in code is nested below level 100, or a list of the document has a null entry (lists of strings may have them).</exception>
    GedcomWriteResult Write(GedcomDocument document, Stream output, GedcomWriteOptions? options = null);

    /// <summary>
    /// Writes a document into memory, then copies it to a stream with asynchronous writes only. The bytes and the result are
    /// those of <see cref="Write"/>. The write into memory is synchronous work on the calling thread.
    /// </summary>
    /// <remarks>
    /// The whole output is held in memory until it is copied, and takes up to about three times its size for 5.5.1 and five
    /// times for 7.0 while the buffers grow; <see cref="Write"/> needs far less for 5.5.1. Output over 64 MB is split over several buffers, so one too
    /// large for a <see cref="MemoryStream"/> (about 2 GB) is written the same way, given enough memory.
    /// </remarks>
    /// <param name="document">The document; it is not changed, even when the write converts it.</param>
    /// <param name="output">The target, written from its current position. It need not be seekable, and is neither flushed nor disposed.</param>
    /// <param name="options">The options, or null for the defaults, which write the document in its <see cref="GedcomDocument.SourceVersion"/>.</param>
    /// <param name="cancellationToken">
    /// Cancels the write. It is checked before the write into memory, which then runs to its end, and from before the copy
    /// onwards. Cancelled before the copy, nothing is written to <paramref name="output"/>; during it, part of the file can be.
    /// </param>
    /// <returns>
    /// The diagnostics of the write and, when <see cref="GedcomWriteOptions.TargetVersion"/> asked for another version, the
    /// conversion report.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> or <paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> asks for UTF-16 with GEDCOM 7.0, or the <see cref="GedcomDocument.SourceVersion"/> of <paramref name="document"/> is not a defined version; nothing is written.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> holds a value that <see cref="GedcomWriteOptions"/> does not allow.</exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text, for example because its tag or xref is malformed, a model element built in code is nested below level 100, or a list of the document has a null entry (lists of strings may have them).</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    Task<GedcomWriteResult> WriteAsync(GedcomDocument document, Stream output, GedcomWriteOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes a document to a string in its <see cref="GedcomDocument.SourceVersion"/>, with the default options.
    /// </summary>
    /// <param name="document">The document; it is not changed.</param>
    /// <returns>The GEDCOM text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentException">The <see cref="GedcomDocument.SourceVersion"/> of <paramref name="document"/> is not a defined version.</exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text, for example because its tag or xref is malformed, a model element built in code is nested below level 100, or a list of the document has a null entry (lists of strings may have them).</exception>
    string WriteToString(GedcomDocument document);

    /// <summary>
    /// Writes a document to a string. <see cref="GedcomWriteOptions.Encoding"/> only decides what the header says.
    /// </summary>
    /// <param name="document">The document; it is not changed, even when the write converts it.</param>
    /// <param name="options">The options, or null for the defaults, which write the document in its <see cref="GedcomDocument.SourceVersion"/>.</param>
    /// <returns>The GEDCOM text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> asks for UTF-16 with GEDCOM 7.0, or the <see cref="GedcomDocument.SourceVersion"/> of <paramref name="document"/> is not a defined version; nothing is written.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> holds a value that <see cref="GedcomWriteOptions"/> does not allow.</exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text, for example because its tag or xref is malformed, a model element built in code is nested below level 100, or a list of the document has a null entry (lists of strings may have them).</exception>
    string WriteToString(GedcomDocument document, GedcomWriteOptions? options);

    /// <summary>
    /// Writes a document to a string and gives the result of the write. <see cref="GedcomWriteOptions.Encoding"/> only
    /// decides what the header says.
    /// </summary>
    /// <param name="document">The document; it is not changed, even when the write converts it.</param>
    /// <param name="options">The options, or null for the defaults, which write the document in its <see cref="GedcomDocument.SourceVersion"/>.</param>
    /// <param name="result">
    /// The diagnostics of the write and, when <see cref="GedcomWriteOptions.TargetVersion"/> asked for another version, the
    /// conversion report.
    /// </param>
    /// <returns>The GEDCOM text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> asks for UTF-16 with GEDCOM 7.0, or the <see cref="GedcomDocument.SourceVersion"/> of <paramref name="document"/> is not a defined version; nothing is written.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> holds a value that <see cref="GedcomWriteOptions"/> does not allow.</exception>
    /// <exception cref="InvalidOperationException">A structure cannot be written as GEDCOM text, for example because its tag or xref is malformed, a model element built in code is nested below level 100, or a list of the document has a null entry (lists of strings may have them).</exception>
    string WriteToString(GedcomDocument document, GedcomWriteOptions? options, out GedcomWriteResult result);
}
