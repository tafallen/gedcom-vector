using System.Collections.Generic;
using Gedcom.Vector.Model;

namespace Gedcom.Vector;

/// <summary>Removes every citation of one source from a document. Pointers in extensions stay.</summary>
/// <param name="xref">The xref of the source.</param>
internal sealed class SourceLinkRemover(string xref) : ModelWalker
{
    /// <inheritdoc/>
    protected override void VisitCitations(List<SourceCitation> citations) =>
        citations.RemoveAll(citation => citation?.SourceXref == xref);
}

/// <summary>Removes every citation of one repository from a document. Pointers in extensions stay.</summary>
/// <param name="xref">The xref of the repository.</param>
internal sealed class RepositoryLinkRemover(string xref) : ModelWalker
{
    /// <inheritdoc/>
    protected override void VisitRepositoryCitations(List<RepositoryCitation> citations) =>
        citations.RemoveAll(citation => citation?.RepositoryXref == xref);
}

/// <summary>Removes every link to one shared note from a document. Pointers in extensions stay.</summary>
/// <param name="xref">The xref of the shared note.</param>
internal sealed class NoteLinkRemover(string xref) : ModelWalker
{
    /// <summary>Removes the links, the header's note included.</summary>
    public void Remove(GedcomDocument document)
    {
        if (document.Header is { Note: { } note } header && note.SharedNoteXref == xref)
        {
            header.Note = null;
        }

        Walk(document);
    }

    /// <inheritdoc/>
    protected override void VisitNotes(List<NoteStructure> notes) =>
        notes.RemoveAll(note => note?.SharedNoteXref == xref);
}

/// <summary>Removes every pointer to one submitter from a document. Pointers in extensions stay.</summary>
/// <param name="xref">The xref of the submitter.</param>
internal sealed class SubmitterLinkRemover(string xref) : ModelWalker
{
    /// <summary>Removes the pointers, those of the header and the submission included.</summary>
    public void Remove(GedcomDocument document)
    {
        if (document.Header is { } header && header.SubmitterXref == xref)
        {
            header.SubmitterXref = null;
        }

        if (document.Submission is { } submission && submission.SubmitterXref == xref)
        {
            submission.SubmitterXref = null;
        }

        Walk(document);
    }

    /// <inheritdoc/>
    protected override void VisitSubmitters(List<string> xrefs) => xrefs.RemoveAll(pointer => pointer == xref);
}
