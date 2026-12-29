using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Gedcom.Vector.Model;

namespace Gedcom.Vector;

/// <summary>
/// Walks the typed model of a document and shows a derived class every record xref, every pointer and every list of links
/// in it, extensions included.
/// </summary>
/// <remarks>
/// It walks the model rather than the written file, so that it also works for a document that cannot be written yet. A
/// pointer or a list of links added to the model has to be added here; tests find one that is missing.
/// </remarks>
internal abstract class ModelWalker
{
    private readonly Stack<GedcomStructure> _pending = new();

    /// <summary>Called for every record xref and every pointer, resolved or not; it can be null.</summary>
    protected virtual void VisitXref(string? xref)
    {
    }

    /// <summary>
    /// Called for every pointer of the typed model, so not for a record's own xref or for anything in an extension. It
    /// calls <see cref="VisitXref"/>.
    /// </summary>
    protected virtual void VisitPointer(string? pointer) => VisitXref(pointer);

    /// <summary>Called for every list of media links that exists, before its links are walked. It may change the list.</summary>
    protected virtual void VisitMedia(List<MultimediaLink> links)
    {
    }

    /// <summary>Called for every list of source citations that exists, before the walk looks at its items. It can remove some.</summary>
    protected virtual void VisitCitations(List<SourceCitation> citations)
    {
    }

    /// <summary>Called for every list of repository citations that exists, before the walk looks at its items. It can remove some.</summary>
    protected virtual void VisitRepositoryCitations(List<RepositoryCitation> citations)
    {
    }

    /// <summary>Called for every list of notes that exists, before the walk looks at its items. It can remove some.</summary>
    protected virtual void VisitNotes(List<NoteStructure> notes)
    {
    }

    /// <summary>
    /// Called for every list of pointers to submitters that exists, those of ancestor and descendant interest included,
    /// before the walk looks at its items. It can remove some.
    /// </summary>
    protected virtual void VisitSubmitters(List<string> xrefs)
    {
    }

    /// <summary>Walks the whole document.</summary>
    public void Walk(GedcomDocument document)
    {
        WalkHeader(document.Header);
        foreach (var individual in Items(document.IndividualsOrNull))
        {
            WalkIndividual(individual);
        }

        foreach (var family in Items(document.FamiliesOrNull))
        {
            WalkFamily(family);
        }

        foreach (var source in Items(document.SourcesOrNull))
        {
            WalkSource(source);
        }

        foreach (var repository in Items(document.RepositoriesOrNull))
        {
            WalkRepository(repository);
        }

        foreach (var note in Items(document.SharedNotesOrNull))
        {
            WalkSharedNote(note);
        }

        foreach (var multimedia in Items(document.MultimediaOrNull))
        {
            WalkMultimedia(multimedia);
        }

        foreach (var submitter in Items(document.SubmittersOrNull))
        {
            WalkSubmitter(submitter);
        }

        WalkRecord(document.Submission);
        VisitPointer(document.Submission?.SubmitterXref);
        foreach (var extension in Items(document.ExtensionRecordsOrNull))
        {
            WalkElement(extension);
            WalkStructure(extension?.Structure);
        }
    }

    // The items of a list that may not exist. In a document built in code an item can be null, so every method below
    // takes null.
    private static ReadOnlySpan<T?> Items<T>(List<T>? list)
        where T : class => CollectionsMarshal.AsSpan(list)!;

    private void WalkHeader(Header? header)
    {
        WalkElement(header);
        VisitPointer(header?.SubmitterXref);
        VisitPointer(header?.SubmissionXref);
        WalkNote(header?.Note);
        WalkElement(header?.Format);
        WalkElement(header?.Format?.Form);
        WalkElement(header?.SourceSystem);
        WalkElement(header?.SourceSystem?.Data);
        WalkElement(header?.SourceSystem?.Corporation);
        WalkElement(header?.SourceSystem?.Corporation?.Address);
    }

    /// <summary>Walks one individual.</summary>
    public void WalkIndividual(Individual? individual)
    {
        if (individual is null)
        {
            return;
        }

        WalkRecord(individual);
        WalkCitations(individual);
        WalkMedia(individual);
        WalkSubmitters(individual.SubmitterXrefsOrNull);
        WalkSubmitters(individual.AncestorInterestXrefsOrNull);
        WalkSubmitters(individual.DescendantInterestXrefsOrNull);
        WalkAssociations(individual.AssociationsOrNull);
        WalkOrdinances(individual.LdsOrdinancesOrNull);
        WalkNonEvents(individual.NonEventsOrNull);
        WalkFamilyLinks(individual.ChildOfFamiliesOrNull);
        WalkFamilyLinks(individual.SpouseOfFamiliesOrNull);
        WalkEvents(individual.AttributesOrNull);
        WalkEvents(individual.EventsOrNull);
        foreach (var item in Items(individual.EventsOrNull))
        {
            VisitPointer(item?.FamilyXref);
        }

        foreach (var alias in Items(individual.AliasesOrNull))
        {
            WalkReference(alias);
        }

        foreach (var name in Items(individual.NamesOrNull))
        {
            WalkElement(name);
            WalkNotes(name);
            WalkCitations(name);
            foreach (var translation in Items(name?.TranslationsOrNull))
            {
                WalkElement(translation);
                WalkNotes(translation);
                WalkCitations(translation);
            }
        }
    }

    /// <summary>Walks one family.</summary>
    public void WalkFamily(Family? family)
    {
        if (family is null)
        {
            return;
        }

        WalkRecord(family);
        WalkCitations(family);
        WalkMedia(family);
        WalkReference(family.Husband);
        WalkReference(family.Wife);
        foreach (var child in Items(family.ChildrenOrNull))
        {
            WalkReference(child);
        }

        WalkSubmitters(family.SubmitterXrefsOrNull);
        WalkAssociations(family.AssociationsOrNull);
        WalkOrdinances(family.LdsSpouseSealingsOrNull);
        WalkNonEvents(family.NonEventsOrNull);
        WalkEvents(family.AttributesOrNull);
        WalkEvents(family.EventsOrNull);
    }

    /// <summary>Walks one multimedia record.</summary>
    public void WalkMultimedia(MultimediaRecord? multimedia)
    {
        WalkRecord(multimedia);
        WalkFiles(multimedia?.FilesOrNull);
        WalkCitations(multimedia);
    }

    /// <summary>Walks one source.</summary>
    public void WalkSource(SourceRecord? source)
    {
        WalkRecord(source);
        WalkMedia(source);
        WalkElement(source?.Text);
        WalkElement(source?.Data);
        WalkNotes(source?.Data);
        foreach (var item in Items(source?.Data?.EventsOrNull))
        {
            WalkElement(item);
            WalkPlace(item?.Place);
        }

        var citations = source?.RepositoryCitationsOrNull;
        if (citations is not null)
        {
            VisitRepositoryCitations(citations);
        }

        foreach (var citation in Items(citations))
        {
            WalkElement(citation);
            VisitPointer(citation?.RepositoryXref);
            WalkElements(citation?.CallNumbersOrNull);
            WalkNotes(citation);
        }
    }

    /// <summary>Walks one repository.</summary>
    public void WalkRepository(RepositoryRecord? repository)
    {
        WalkRecord(repository);
        WalkElement(repository?.Address);
    }

    /// <summary>Walks one shared note.</summary>
    public void WalkSharedNote(SharedNoteRecord? note)
    {
        WalkRecord(note);
        WalkElements(note?.TranslationsOrNull);
        WalkCitations(note);
    }

    /// <summary>Walks one submitter.</summary>
    public void WalkSubmitter(SubmitterRecord? submitter)
    {
        WalkRecord(submitter);
        WalkElement(submitter?.Address);
        WalkMedia(submitter);
    }

    // What every record has.
    private void WalkRecord(GedcomRecord? record)
    {
        WalkElement(record);
        VisitXref(record?.Xref);
        WalkElements(record?.IdentifiersOrNull);
        WalkElement(record?.Change);
        WalkNotes(record?.Change);
        WalkElement(record?.Creation);
        WalkNotes(record);
    }

    private void WalkEvents<T>(List<T>? events)
        where T : GedcomElement, IEventDetailOwner
    {
        foreach (var item in Items(events))
        {
            if (item is null)
            {
                continue;
            }

            WalkElement(item);
            WalkPlace(item.Detail.Place);
            WalkElement(item.Detail.Address);
            WalkAssociations(item.Detail.AssociationsOrNull);
            WalkNotes(item);
            WalkCitations(item);
            WalkMedia(item);
        }
    }

    private void WalkNonEvents(List<NonEvent>? events)
    {
        foreach (var item in Items(events))
        {
            WalkElement(item);
            WalkNotes(item);
            WalkCitations(item);
        }
    }

    private void WalkOrdinances(List<LdsOrdinance>? ordinances)
    {
        foreach (var ordinance in Items(ordinances))
        {
            WalkElement(ordinance);
            WalkExtensions(ordinance?.StatusExtensionsOrNull);
            VisitPointer(ordinance?.FamilyXref);
            WalkPlace(ordinance?.Place);
            WalkNotes(ordinance);
            WalkCitations(ordinance);
        }
    }

    private void WalkAssociations(List<Association>? associations)
    {
        foreach (var association in Items(associations))
        {
            WalkElement(association);
            VisitPointer(association?.IndividualXref);
            WalkNotes(association);
            WalkCitations(association);
        }
    }

    private void WalkFamilyLinks<T>(List<T>? links)
        where T : GedcomElement, IFamilyLink, INoteOwner
    {
        foreach (var link in Items(links))
        {
            WalkElement(link);
            VisitPointer(link?.FamilyXref);
            WalkNotes(link);
        }
    }

    private void WalkReference(IndividualReference? reference)
    {
        WalkElement(reference);
        VisitPointer(reference?.Xref);
    }

    private void WalkPlace(Place? place)
    {
        WalkElement(place);
        WalkElement(place?.Coordinates);
        WalkElements(place?.TranslationsOrNull);
        WalkElements(place?.ExternalIdsOrNull);
        WalkNotes(place);
    }

    private void WalkNotes(INoteOwner? owner)
    {
        var notes = owner?.NotesOrNull;
        if (notes is not null)
        {
            VisitNotes(notes);
        }

        foreach (var note in Items(notes))
        {
            WalkNote(note);
        }
    }

    private void WalkNote(NoteStructure? note)
    {
        WalkElement(note);
        VisitPointer(note?.SharedNoteXref);
        WalkElements(note?.TranslationsOrNull);
        WalkCitations(note);
    }

    private void WalkCitations(ICitationOwner? owner)
    {
        var citations = owner?.CitationsOrNull;
        if (citations is not null)
        {
            VisitCitations(citations);
        }

        foreach (var citation in Items(citations))
        {
            WalkElement(citation);
            VisitPointer(citation?.SourceXref);
            WalkElements(citation?.InlineTextsOrNull);
            WalkElement(citation?.EventCited);
            WalkElement(citation?.Data);
            WalkElements(citation?.Data?.TextsOrNull);
            WalkNotes(citation);
            WalkMedia(citation);
        }
    }

    private void WalkMedia(IMediaOwner? owner)
    {
        if (owner?.MediaOrNull is not { } links)
        {
            return;
        }

        // Before the span is taken, because the visit can remove links.
        VisitMedia(links);
        foreach (var link in Items(links))
        {
            WalkElement(link);
            VisitPointer(link?.MultimediaXref);
            WalkElement(link?.Crop);
            WalkFiles(link?.Embedded?.FilesOrNull);
        }
    }

    private void WalkFiles(List<MultimediaFile>? files)
    {
        foreach (var file in Items(files))
        {
            WalkElement(file);
            WalkElements(file?.TranslationsOrNull);
        }
    }

    private void WalkSubmitters(List<string>? xrefs)
    {
        if (xrefs is not null)
        {
            VisitSubmitters(xrefs);
        }

        foreach (var xref in Items(xrefs))
        {
            VisitPointer(xref);
        }
    }

    // Elements that have nothing but extensions to look at.
    private void WalkElements<T>(List<T>? elements)
        where T : GedcomElement
    {
        foreach (var element in Items(elements))
        {
            WalkElement(element);
        }
    }

    private void WalkElement(GedcomElement? element) => WalkExtensions(element?.ExtensionsOrNull);

    private void WalkExtensions(List<GedcomExtension>? extensions)
    {
        foreach (var extension in Items(extensions))
        {
            WalkStructure(extension?.Structure);
        }
    }

    // With a stack of its own, because an extension can be nested to any depth.
    private void WalkStructure(GedcomStructure? root)
    {
        while (root is not null)
        {
            VisitXref(root.Xref);
            if (root.ValueIsPointer)
            {
                VisitXref(root.Value);
            }

            foreach (var child in root.ChildSpan)
            {
                _pending.Push(child);
            }

            // A null child, in a structure built in code, is passed over.
            root = null;
            while (root is null && _pending.TryPop(out var next))
            {
                root = next;
            }
        }
    }
}
