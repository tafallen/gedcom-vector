using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Gedcom.Vector.Model;

namespace Gedcom.Vector;

/// <summary>
/// The highest number that each letter has in the xrefs of the form <c>@I12@</c> seen so far, and the next xref after it.
/// </summary>
/// <remarks>
/// <see cref="Scan"/> walks the typed model rather than the written file, so that it also works for a document that
/// cannot be written yet. A pointer property added to the model has to be added here; a test finds one that is missing.
/// </remarks>
internal sealed class XrefNumbers
{
    // The longest number that counts. It always fits a long, with room for the numbers handed out after it.
    private const int MaxDigits = 18;

    private readonly long[] _highest = new long[26];
    private readonly Stack<GedcomStructure> _pending = new();

    /// <summary>Gets the highest number of the letter, or 0 when there is none.</summary>
    public long Highest(char letter) => _highest[letter - 'A'];

    /// <summary>Returns the xref one above the highest of the letter, which then is the highest.</summary>
    public string Next(char letter) =>
        string.Create(CultureInfo.InvariantCulture, $"@{letter}{++_highest[letter - 'A']}@");

    /// <summary>Counts an xref or a pointer when it is exactly a capital letter and up to 18 digits.</summary>
    public void Note(string? xref)
    {
        if (xref is not { Length: >= 4 and <= MaxDigits + 3 } || xref[0] != '@' || xref[^1] != '@' || !char.IsAsciiLetterUpper(xref[1]))
        {
            return;
        }

        var number = 0L;
        foreach (var c in xref.AsSpan(2, xref.Length - 3))
        {
            if (!char.IsAsciiDigit(c))
            {
                return;
            }

            number = (number * 10) + (c - '0');
        }

        ref var highest = ref _highest[xref[1] - 'A'];
        highest = Math.Max(highest, number);
    }

    /// <summary>
    /// Counts every record xref and every pointer in the document, resolved or not. It never lowers a number.
    /// </summary>
    public void Scan(GedcomDocument document)
    {
        ScanHeader(document.Header);
        foreach (var individual in Items(document.IndividualsOrNull))
        {
            ScanIndividual(individual);
        }

        foreach (var family in Items(document.FamiliesOrNull))
        {
            ScanFamily(family);
        }

        foreach (var source in Items(document.SourcesOrNull))
        {
            ScanSource(source);
        }

        foreach (var repository in Items(document.RepositoriesOrNull))
        {
            ScanRecord(repository);
            ScanElement(repository?.Address);
        }

        foreach (var note in Items(document.SharedNotesOrNull))
        {
            ScanRecord(note);
            ScanElements(note?.TranslationsOrNull);
            ScanCitations(note);
        }

        foreach (var multimedia in Items(document.MultimediaOrNull))
        {
            ScanMultimedia(multimedia);
        }

        foreach (var submitter in Items(document.SubmittersOrNull))
        {
            ScanRecord(submitter);
            ScanElement(submitter?.Address);
            ScanMedia(submitter);
        }

        ScanRecord(document.Submission);
        Note(document.Submission?.SubmitterXref);
        foreach (var extension in Items(document.ExtensionRecordsOrNull))
        {
            ScanElement(extension);
            ScanStructure(extension?.Structure);
        }
    }

    // The items of a list that may not exist. In a document built in code an item can be null, so every method below
    // takes null.
    private static ReadOnlySpan<T?> Items<T>(List<T>? list)
        where T : class => CollectionsMarshal.AsSpan(list)!;

    private void ScanHeader(Header? header)
    {
        ScanElement(header);
        Note(header?.SubmitterXref);
        Note(header?.SubmissionXref);
        ScanNote(header?.Note);
        ScanElement(header?.Format);
        ScanElement(header?.Format?.Form);
        ScanElement(header?.SourceSystem);
        ScanElement(header?.SourceSystem?.Data);
        ScanElement(header?.SourceSystem?.Corporation);
        ScanElement(header?.SourceSystem?.Corporation?.Address);
    }

    /// <summary>Counts the xref and the pointers of one individual.</summary>
    public void ScanIndividual(Individual? individual)
    {
        if (individual is null)
        {
            return;
        }

        ScanRecord(individual);
        ScanCitations(individual);
        ScanMedia(individual);
        ScanPointers(individual.SubmitterXrefsOrNull);
        ScanPointers(individual.AncestorInterestXrefsOrNull);
        ScanPointers(individual.DescendantInterestXrefsOrNull);
        ScanAssociations(individual.AssociationsOrNull);
        ScanOrdinances(individual.LdsOrdinancesOrNull);
        ScanNonEvents(individual.NonEventsOrNull);
        ScanFamilyLinks(individual.ChildOfFamiliesOrNull);
        ScanFamilyLinks(individual.SpouseOfFamiliesOrNull);
        ScanEvents(individual.AttributesOrNull);
        ScanEvents(individual.EventsOrNull);
        foreach (var item in Items(individual.EventsOrNull))
        {
            Note(item?.FamilyXref);
        }

        foreach (var alias in Items(individual.AliasesOrNull))
        {
            ScanReference(alias);
        }

        foreach (var name in Items(individual.NamesOrNull))
        {
            ScanElement(name);
            ScanNotes(name);
            ScanCitations(name);
            foreach (var translation in Items(name?.TranslationsOrNull))
            {
                ScanElement(translation);
                ScanNotes(translation);
                ScanCitations(translation);
            }
        }
    }

    /// <summary>Counts the xref and the pointers of one family.</summary>
    public void ScanFamily(Family? family)
    {
        if (family is null)
        {
            return;
        }

        ScanRecord(family);
        ScanCitations(family);
        ScanMedia(family);
        ScanReference(family.Husband);
        ScanReference(family.Wife);
        foreach (var child in Items(family.ChildrenOrNull))
        {
            ScanReference(child);
        }

        ScanPointers(family.SubmitterXrefsOrNull);
        ScanAssociations(family.AssociationsOrNull);
        ScanOrdinances(family.LdsSpouseSealingsOrNull);
        ScanNonEvents(family.NonEventsOrNull);
        ScanEvents(family.AttributesOrNull);
        ScanEvents(family.EventsOrNull);
    }

    /// <summary>Counts the xref and the pointers of one multimedia record.</summary>
    public void ScanMultimedia(MultimediaRecord? multimedia)
    {
        ScanRecord(multimedia);
        ScanFiles(multimedia?.FilesOrNull);
        ScanCitations(multimedia);
    }

    private void ScanSource(SourceRecord? source)
    {
        ScanRecord(source);
        ScanMedia(source);
        ScanElement(source?.Text);
        ScanElement(source?.Data);
        ScanNotes(source?.Data);
        foreach (var item in Items(source?.Data?.EventsOrNull))
        {
            ScanElement(item);
            ScanPlace(item?.Place);
        }

        foreach (var citation in Items(source?.RepositoryCitationsOrNull))
        {
            ScanElement(citation);
            Note(citation?.RepositoryXref);
            ScanElements(citation?.CallNumbersOrNull);
            ScanNotes(citation);
        }
    }

    // What every record has.
    private void ScanRecord(GedcomRecord? record)
    {
        ScanElement(record);
        Note(record?.Xref);
        ScanElements(record?.IdentifiersOrNull);
        ScanElement(record?.Change);
        ScanNotes(record?.Change);
        ScanElement(record?.Creation);
        ScanNotes(record);
    }

    private void ScanEvents<T>(List<T>? events)
        where T : GedcomElement, IEventDetailOwner
    {
        foreach (var item in Items(events))
        {
            if (item is null)
            {
                continue;
            }

            ScanElement(item);
            ScanPlace(item.Detail.Place);
            ScanElement(item.Detail.Address);
            ScanAssociations(item.Detail.AssociationsOrNull);
            ScanNotes(item);
            ScanCitations(item);
            ScanMedia(item);
        }
    }

    private void ScanNonEvents(List<NonEvent>? events)
    {
        foreach (var item in Items(events))
        {
            ScanElement(item);
            ScanNotes(item);
            ScanCitations(item);
        }
    }

    private void ScanOrdinances(List<LdsOrdinance>? ordinances)
    {
        foreach (var ordinance in Items(ordinances))
        {
            ScanElement(ordinance);
            Note(ordinance?.FamilyXref);
            ScanPlace(ordinance?.Place);
            ScanNotes(ordinance);
            ScanCitations(ordinance);
        }
    }

    private void ScanAssociations(List<Association>? associations)
    {
        foreach (var association in Items(associations))
        {
            ScanElement(association);
            Note(association?.IndividualXref);
            ScanNotes(association);
            ScanCitations(association);
        }
    }

    private void ScanFamilyLinks<T>(List<T>? links)
        where T : GedcomElement, IFamilyLink, INoteOwner
    {
        foreach (var link in Items(links))
        {
            ScanElement(link);
            Note(link?.FamilyXref);
            ScanNotes(link);
        }
    }

    private void ScanReference(IndividualReference? reference)
    {
        ScanElement(reference);
        Note(reference?.Xref);
    }

    private void ScanPlace(Place? place)
    {
        ScanElement(place);
        ScanElement(place?.Coordinates);
        ScanElements(place?.TranslationsOrNull);
        ScanElements(place?.ExternalIdsOrNull);
        ScanNotes(place);
    }

    private void ScanNotes(INoteOwner? owner)
    {
        foreach (var note in Items(owner?.NotesOrNull))
        {
            ScanNote(note);
        }
    }

    private void ScanNote(NoteStructure? note)
    {
        ScanElement(note);
        Note(note?.SharedNoteXref);
        ScanElements(note?.TranslationsOrNull);
        ScanCitations(note);
    }

    private void ScanCitations(ICitationOwner? owner)
    {
        foreach (var citation in Items(owner?.CitationsOrNull))
        {
            ScanElement(citation);
            Note(citation?.SourceXref);
            ScanElements(citation?.InlineTextsOrNull);
            ScanElement(citation?.EventCited);
            ScanElement(citation?.Data);
            ScanElements(citation?.Data?.TextsOrNull);
            ScanNotes(citation);
            ScanMedia(citation);
        }
    }

    private void ScanMedia(IMediaOwner? owner)
    {
        foreach (var link in Items(owner?.MediaOrNull))
        {
            ScanElement(link);
            Note(link?.MultimediaXref);
            ScanElement(link?.Crop);
            ScanFiles(link?.Embedded?.FilesOrNull);
        }
    }

    private void ScanFiles(List<MultimediaFile>? files)
    {
        foreach (var file in Items(files))
        {
            ScanElement(file);
            ScanElements(file?.TranslationsOrNull);
        }
    }

    private void ScanPointers(List<string>? xrefs)
    {
        foreach (var xref in Items(xrefs))
        {
            Note(xref);
        }
    }

    // Elements that have nothing but extensions to look at.
    private void ScanElements<T>(List<T>? elements)
        where T : GedcomElement
    {
        foreach (var element in Items(elements))
        {
            ScanElement(element);
        }
    }

    private void ScanElement(GedcomElement? element)
    {
        foreach (var extension in Items(element?.ExtensionsOrNull))
        {
            ScanStructure(extension?.Structure);
        }
    }

    // With a stack of its own, because an extension can be nested to any depth.
    private void ScanStructure(GedcomStructure? root)
    {
        while (root is not null)
        {
            Note(root.Xref);
            if (root.ValueIsPointer)
            {
                Note(root.Value);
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
