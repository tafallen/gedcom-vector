using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector;

/// <summary>
/// An index over a <see cref="GedcomDocument"/> for looking up records and relatives, for adding, replacing and
/// deleting individuals and families while the links between them stay consistent, and for adding and
/// deleting multimedia records, sources, repositories, shared notes and submitters.
/// </summary>
/// <remarks>
/// <para>
/// Relationships come from the families (<c>HUSB</c>, <c>WIFE</c> and <c>CHIL</c>). A <c>FAMS</c> or <c>FAMC</c> link to a
/// family that does not name the individual is not a relationship. A pointer to an individual that is not in the document
/// is skipped.
/// </para>
/// <para>
/// The index is a snapshot. A change made directly to the document (a record added to or removed from its lists, a changed
/// <see cref="GedcomRecord.Xref"/>, or a changed <see cref="Family.Husband"/>, <see cref="Family.Wife"/> or
/// <see cref="Family.Children"/>) leaves the query results as they were, without an exception, until
/// <see cref="Refresh"/> is called; <see cref="UpdateFamily"/> also takes in the changes made to that one family. Other
/// content, including a record's own <c>Media</c> links, is read from the record at each call.
/// </para>
/// <para>
/// The context keeps the <c>FAMS</c> and <c>FAMC</c> links of an individual consistent with its families, and for an
/// individual with many links it remembers which families they name. After changing an indexed individual's
/// <see cref="Individual.SpouseOfFamilies"/> or <see cref="Individual.ChildOfFamilies"/> directly, call
/// <see cref="UpdateIndividual"/> with it, or <see cref="Refresh"/>, before the next edit through the context; otherwise
/// that edit can add a link that is already there or miss one.
/// </para>
/// <para>
/// Of several records of one type with the same xref, the first in the document's list is used, as when pointers are
/// resolved on reading; the others are ignored. A record whose xref is empty or <c>@VOID@</c> cannot be pointed to and is
/// ignored. So is a null in a list of records, which a save does not accept.
/// </para>
/// <para>
/// A list returned by a query is never changed by a later edit through the context. Queries may run concurrently with each
/// other, but not with an edit, with <see cref="NewXref{TRecord}"/>, with <see cref="Refresh"/> or with a direct change
/// to the document.
/// </para>
/// </remarks>
public sealed class GedcomTreeContext
{
    private const string VoidPointer = "@VOID@";

    // The number of FAMS or FAMC links on one record from which they are looked up in a set rather than a list.
    private const int LinkSetThreshold = 16;

    // Every xref of an individual, and every xref a family names as a member (its Record is null while there is none).
    private Dictionary<string, PersonNode> _people;
    private Dictionary<string, FamilyNode> _families;
    private Dictionary<string, MultimediaRecord> _multimedia;

    private Dictionary<string, SourceRecord> _sources;
    private Dictionary<string, RepositoryRecord> _repositories;
    private Dictionary<string, SharedNoteRecord> _sharedNotes;
    private Dictionary<string, SubmitterRecord> _submitters;

    // The submission and extension records.
    private Dictionary<string, GedcomElement> _others;
    private int _nextOrder;

    // The numbers NewXref counts from. They are never lowered, so that no xref is given twice.
    private readonly XrefNumbers _xrefNumbers = new();
    private bool _xrefsScanned;

    /// <summary>Creates a context over <paramref name="document"/> and indexes it.</summary>
    /// <param name="document">The document to index. The context keeps it and edits it in place.</param>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    public GedcomTreeContext(GedcomDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        Document = document;
        Refresh();
    }

    /// <summary>Gets the document the context indexes and edits.</summary>
    public GedcomDocument Document { get; }

    /// <summary>
    /// Indexes the whole document again, so that queries see the changes made directly to it. It does not change the
    /// document: links that a direct change left inconsistent stay so.
    /// </summary>
    [MemberNotNull(nameof(_people), nameof(_families), nameof(_multimedia), nameof(_sources), nameof(_repositories))]
    [MemberNotNull(nameof(_sharedNotes), nameof(_submitters), nameof(_others))]
    public void Refresh()
    {
        _xrefsScanned = false;
        var individuals = Document.IndividualsOrNull ?? [];
        _people = new Dictionary<string, PersonNode>(individuals.Count, StringComparer.Ordinal);
        foreach (var individual in individuals)
        {
            if (IsUsable(individual?.Xref))
            {
                GetOrAddPerson(individual.Xref).Record ??= individual;
            }
        }

        var families = Document.FamiliesOrNull ?? [];
        _families = new Dictionary<string, FamilyNode>(families.Count, StringComparer.Ordinal);
        _nextOrder = 0;
        foreach (var family in families)
        {
            if (IsUsable(family?.Xref) && !_families.ContainsKey(family.Xref))
            {
                IndexFamily(family, _nextOrder++);
            }
        }

        _multimedia = Index(Document.MultimediaOrNull);
        _sources = Index(Document.SourcesOrNull);
        _repositories = Index(Document.RepositoriesOrNull);
        _sharedNotes = Index(Document.SharedNotesOrNull);
        _submitters = Index(Document.SubmittersOrNull);
        _others = new Dictionary<string, GedcomElement>(StringComparer.Ordinal);
        IndexOther(Document.Submission?.Xref, Document.Submission);
        foreach (var extension in Document.ExtensionRecordsOrNull ?? [])
        {
            IndexOther(extension?.Structure.Xref, extension);
        }
    }

    /// <summary>Gets the individual with the given xref, or null when there is none.</summary>
    /// <param name="xref">The xref, including the <c>@</c> delimiters (for example <c>@I1@</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public Individual? GetIndividual(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        return FindPerson(xref)?.Record;
    }

    /// <summary>Gets the family with the given xref, or null when there is none.</summary>
    /// <param name="xref">The xref, including the <c>@</c> delimiters (for example <c>@F1@</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public Family? GetFamily(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        return _families.GetValueOrDefault(xref)?.Record;
    }

    /// <summary>Gets the multimedia record with the given xref, or null when there is none.</summary>
    /// <param name="xref">The xref, including the <c>@</c> delimiters (for example <c>@O1@</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public MultimediaRecord? GetMultimedia(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        return _multimedia.GetValueOrDefault(xref);
    }

    /// <summary>Gets the source with the given xref, or null when there is none.</summary>
    /// <param name="xref">The xref, including the <c>@</c> delimiters (for example <c>@S1@</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public SourceRecord? GetSource(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        return _sources.GetValueOrDefault(xref);
    }

    /// <summary>Gets the repository with the given xref, or null when there is none.</summary>
    /// <param name="xref">The xref, including the <c>@</c> delimiters (for example <c>@R1@</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public RepositoryRecord? GetRepository(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        return _repositories.GetValueOrDefault(xref);
    }

    /// <summary>Gets the shared note with the given xref, or null when there is none.</summary>
    /// <param name="xref">The xref, including the <c>@</c> delimiters (for example <c>@N1@</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public SharedNoteRecord? GetSharedNote(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        return _sharedNotes.GetValueOrDefault(xref);
    }

    /// <summary>Gets the submitter with the given xref, or null when there is none.</summary>
    /// <param name="xref">The xref, including the <c>@</c> delimiters (for example <c>@U1@</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public SubmitterRecord? GetSubmitter(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        return _submitters.GetValueOrDefault(xref);
    }

    /// <summary>
    /// Gets the children of every family the individual is a spouse in, each child once: the families in document order,
    /// and the children in each family's order.
    /// </summary>
    /// <param name="individual">The individual, looked up by its <see cref="GedcomRecord.Xref"/>.</param>
    /// <returns>The children; empty when there are none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="individual"/> is null.</exception>
    public IReadOnlyList<Individual> ChildrenOf(Individual individual)
    {
        ArgumentNullException.ThrowIfNull(individual);
        if (FindPerson(individual.Xref) is not { } person)
        {
            return [];
        }

        if (person.AsSpouse.Count == 1)
        {
            return person.AsSpouse[0].Children;
        }

        var children = new DistinctList<Individual>();
        for (var i = 0; i < person.AsSpouse.Count; i++)
        {
            foreach (var child in person.AsSpouse[i].ChildNodes)
            {
                children.Add(child.Record);
            }
        }

        return children.Items;
    }

    /// <summary>
    /// Gets the other spouse of every family the individual is a spouse in, each spouse once, the families in document
    /// order.
    /// </summary>
    /// <param name="individual">The individual, looked up by its <see cref="GedcomRecord.Xref"/>.</param>
    /// <returns>The spouses; empty when there are none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="individual"/> is null.</exception>
    public IReadOnlyList<Individual> SpousesOf(Individual individual)
    {
        ArgumentNullException.ThrowIfNull(individual);
        if (FindPerson(individual.Xref) is not { } person)
        {
            return [];
        }

        var spouses = new DistinctList<Individual>();
        for (var i = 0; i < person.AsSpouse.Count; i++)
        {
            // A malformed family can name one individual as both husband and wife: nobody is their own spouse.
            var family = person.AsSpouse[i];
            var spouse = family.Husband == person ? family.Wife : family.Husband;
            spouses.Add(spouse == person ? null : spouse?.Record);
        }

        return spouses.Items;
    }

    /// <summary>
    /// Gets the parents in every family the individual is a child of (an adopted child can have two), each parent once:
    /// the families in document order, and the husband before the wife.
    /// </summary>
    /// <param name="individual">The individual, looked up by its <see cref="GedcomRecord.Xref"/>.</param>
    /// <returns>The parents; empty when there are none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="individual"/> is null.</exception>
    public IReadOnlyList<Individual> ParentsOf(Individual individual)
    {
        ArgumentNullException.ThrowIfNull(individual);
        if (FindPerson(individual.Xref) is not { } person)
        {
            return [];
        }

        var parents = new DistinctList<Individual>();
        for (var i = 0; i < person.AsChild.Count; i++)
        {
            parents.Add(person.AsChild[i].Husband?.Record);
            parents.Add(person.AsChild[i].Wife?.Record);
        }

        return parents.Items;
    }

    /// <summary>
    /// Gets the multimedia records that the record-level <c>Media</c> links of an individual, family, source or submitter
    /// point to, each once, in link order. Embedded files, links on events and citations, and links to no record are not
    /// included. The links are read from the record at each call; the records are found in the index.
    /// </summary>
    /// <param name="xref">
    /// The xref of the record that has the links, including the <c>@</c> delimiters. When records of different types share
    /// it, the one first in the file is used.
    /// </param>
    /// <returns>The multimedia records; empty when there are none or no such record.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public IReadOnlyList<MultimediaRecord> MediaFor(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        if ((FindRecord(xref) as IMediaOwner)?.MediaOrNull is not { } links)
        {
            return [];
        }

        var media = new DistinctList<MultimediaRecord>();
        foreach (var link in links)
        {
            media.Add(link.MultimediaXref is { } target ? _multimedia.GetValueOrDefault(target) : null);
        }

        return media.Items;
    }

    /// <summary>
    /// Counts the pointers in the document to the record with the given xref, of any type. For a source, a repository, a
    /// shared note, a submitter or a multimedia record, that is how many links deleting it takes away or clears, so that
    /// an application can ask its user first.
    /// </summary>
    /// <remarks>
    /// <para>
    /// For an individual or a family it also counts the pointers that deleting it leaves in place, such as associations.
    /// Pointers in extensions are not counted, because no delete removes them. A link inside another counts too, such as a
    /// citation in a note on a citation.
    /// </para>
    /// <para>
    /// Pointers are counted by xref only. So those to an xref that no record has count as well, and when records of
    /// different types share an xref, in a malformed file, the pointers to all of them do. The call looks at the whole document and changes
    /// nothing. It sees links changed directly without <see cref="Refresh"/>.
    /// </para>
    /// </remarks>
    /// <param name="xref">The xref, including the <c>@</c> delimiters.</param>
    /// <returns>The number of pointers; 0 for <c>@VOID@</c>, which points to no record.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public int CountLinksTo(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        if (!IsUsable(xref))
        {
            return 0;
        }

        var counter = new LinkCounter(xref);
        counter.Walk(Document);
        return counter.Count;
    }

    /// <summary>
    /// Gives an xref for a new record: a letter for the type and a number, such as <c>@I12@</c>. It is valid in GEDCOM
    /// 5.5.1 and 7.0, no record has it and no pointer names it, and this context never gives it again, whether it is used
    /// or not.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The number is one above the highest that the letter has in the document, in the xrefs of records and in every
    /// pointer, including a pointer to a record that was deleted. A record deleted through this
    /// context still counts. Only an xref of a capital letter and up to 18 digits
    /// counts. The letters are <c>I</c> for <see cref="Individual"/>, <c>F</c> for <see cref="Family"/>, <c>O</c> for
    /// <see cref="MultimediaRecord"/>, <c>S</c> for <see cref="SourceRecord"/> and <see cref="SubmissionRecord"/>, <c>R</c>
    /// for <see cref="RepositoryRecord"/>, <c>N</c> for <see cref="SharedNoteRecord"/>, <c>U</c> for
    /// <see cref="SubmitterRecord"/> and <c>X</c> for any other type.
    /// </para>
    /// <para>
    /// The first call, and the first after <see cref="Refresh"/>, looks at the whole document. A record or pointer that is
    /// put directly into the document after that is not seen until <see cref="Refresh"/> is called.
    /// </para>
    /// </remarks>
    /// <typeparam name="TRecord">The type of the new record.</typeparam>
    /// <returns>The xref, including the <c>@</c> delimiters.</returns>
    public string NewXref<TRecord>()
        where TRecord : GedcomRecord, new()
    {
        if (!_xrefsScanned)
        {
            _xrefNumbers.Scan(Document);
            _xrefsScanned = true;
        }

        var letter = XrefLetter(typeof(TRecord));
        string xref;
        do
        {
            xref = _xrefNumbers.Next(letter);
        }
        while (_people.ContainsKey(xref) || FindRecord(xref) is not null);

        return xref;
    }

    /// <summary>
    /// Adds an individual to the end of the document's list. Families that already name its xref become visible in its
    /// queries, and the individual gets the <c>FAMS</c> and <c>FAMC</c> links to them that it misses, so individuals and
    /// families can be added in either order. A link that exists is kept as it is, and no family is changed.
    /// </summary>
    /// <param name="individual">The individual to add. Missing links are added to this object.</param>
    /// <exception cref="ArgumentNullException"><paramref name="individual"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The xref is empty or <c>@VOID@</c>, or a record of any type already has it.
    /// </exception>
    public void AddIndividual(Individual individual)
    {
        ArgumentNullException.ThrowIfNull(individual);
        ThrowIfCannotAdd(individual.Xref, nameof(individual));

        CountXrefs(individual);
        Document.Individuals.Add(individual);
        var person = GetOrAddPerson(individual.Xref);
        SetRecord(person, individual);
        for (var i = 0; i < person.AsSpouse.Count; i++)
        {
            AddMissingSpouseLink(person, person.AsSpouse[i].Record.Xref);
        }

        for (var i = 0; i < person.AsChild.Count; i++)
        {
            AddMissingChildLink(person, person.AsChild[i].Record.Xref);
        }
    }

    /// <summary>
    /// Replaces the individual that has the same xref, in the document's list and in every query result from now on.
    /// Families are not changed. The new record's own links are the caller's job: copy the <c>FAMS</c> and <c>FAMC</c>
    /// links (<see cref="Individual.SpouseOfFamilies"/>, <see cref="Individual.ChildOfFamilies"/>) that should stay, and
    /// the <see cref="GedcomElement.SourceOrder"/> to keep the record's place among records of other types in a written file.
    /// </summary>
    /// <param name="individual">The new record. It may be the existing one, edited in place.</param>
    /// <exception cref="ArgumentNullException"><paramref name="individual"/> is null.</exception>
    /// <exception cref="KeyNotFoundException">No individual has the xref.</exception>
    public void UpdateIndividual(Individual individual)
    {
        ArgumentNullException.ThrowIfNull(individual);
        if (FindPerson(individual.Xref) is not { Record: not null } person || !Replace(Document.Individuals, individual))
        {
            throw new KeyNotFoundException($"There is no individual with the xref {Describe(individual.Xref)}.");
        }

        CountXrefs(individual);
        SetRecord(person, individual);
    }

    /// <summary>
    /// Removes an individual, and its references from every family (<see cref="Family.Husband"/>, <see cref="Family.Wife"/>
    /// and <see cref="Family.Children"/>). The families stay, even when empty. Associations, aliases and any other pointers
    /// to the individual also stay, and then point to no record. When another individual has the same xref, it takes the
    /// deleted one's place in lookups, without family relationships.
    /// </summary>
    /// <remarks>
    /// The removed record loses its <c>FAMS</c> and <c>FAMC</c> links to the families the context had indexed it in, as
    /// those no longer name it; so it can be added again, here or elsewhere, without a link to a family that does not name
    /// it. Its links to other families, such as one that is not in the document, stay.
    /// </remarks>
    /// <param name="xref">The individual's xref, including the <c>@</c> delimiters.</param>
    /// <returns>True when the individual was removed; false when there is none with that xref.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public bool DeleteIndividual(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        if (FindPerson(xref) is not { Record: not null } person)
        {
            return false;
        }

        // Pointers to the record can stay, and the record can be added again, so NewXref must not give its xref away.
        _xrefNumbers.Note(xref);
        var deleted = person.Record;
        person.Record = Remove(Document.Individuals, xref);
        RemoveFamilyLinks(deleted, person);

        // Every family in the document, not only the indexed ones, so that no reference is left behind.
        foreach (var family in Document.Families)
        {
            if (family is null)
            {
                continue;
            }

            if (family.Husband?.Xref == xref)
            {
                family.Husband = null;
            }

            if (family.Wife?.Xref == xref)
            {
                family.Wife = null;
            }

            family.ChildrenOrNull?.RemoveAll(child => child?.Xref == xref);
        }

        for (var i = 0; i < person.AsSpouse.Count; i++)
        {
            var family = person.AsSpouse[i];
            family.Husband = family.Husband == person ? null : family.Husband;
            family.Wife = family.Wife == person ? null : family.Wife;
        }

        for (var i = 0; i < person.AsChild.Count; i++)
        {
            var family = person.AsChild[i];
            family.ChildNodes = Array.FindAll(family.ChildNodes, child => child != person);
        }

        person.AsSpouse = default;
        person.AsChild = default;
        return true;
    }

    /// <summary>
    /// Adds a family to the end of the document's list, and adds the missing <c>FAMS</c> and <c>FAMC</c> links to its
    /// members that are in the document. A link that exists is kept as it is.
    /// </summary>
    /// <param name="family">The family to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="family"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The xref is empty or <c>@VOID@</c>, or a record of any type already has it.
    /// </exception>
    public void AddFamily(Family family)
    {
        ArgumentNullException.ThrowIfNull(family);
        ThrowIfCannotAdd(family.Xref, nameof(family));

        CountXrefs(family);
        Document.Families.Add(family);
        AddMissingLinks(IndexFamily(family, _nextOrder++));
    }

    /// <summary>
    /// Replaces the family that has the same xref, in the document's list and the index. Members in the document get the
    /// <c>FAMS</c> and <c>FAMC</c> links they miss, and every individual in the document that the family does not name in
    /// that role loses its links to it; a link that still applies is kept as it is. Call this after editing a family in
    /// place, before or after <see cref="Refresh"/>. Copy the <see cref="GedcomElement.SourceOrder"/> to a new record to
    /// keep its place among records of other types in a written file.
    /// </summary>
    /// <param name="family">The new record. It may be the existing one, edited in place.</param>
    /// <exception cref="ArgumentNullException"><paramref name="family"/> is null.</exception>
    /// <exception cref="KeyNotFoundException">No family has the xref.</exception>
    public void UpdateFamily(Family family)
    {
        ArgumentNullException.ThrowIfNull(family);
        if (!IsUsable(family.Xref) || !_families.TryGetValue(family.Xref, out var old) || !Replace(Document.Families, family))
        {
            throw new KeyNotFoundException($"There is no family with the xref {Describe(family.Xref)}.");
        }

        CountXrefs(family);
        Unindex(old);
        var updated = IndexFamily(family, old.Order);

        // Every individual in the document, not only the members last indexed: the family can have been edited in place
        // and indexed again by Refresh, and a link can name a family that never named the individual.
        foreach (var individual in Document.Individuals)
        {
            if (individual is null)
            {
                continue;
            }

            var person = FindPerson(individual.Xref);
            var owner = ReferenceEquals(person?.Record, individual) ? person : null;
            if (person is null || !person.AsSpouse.Contains(updated))
            {
                RemoveLinks(individual.SpouseOfFamiliesOrNull, owner?.SpouseLinks, family.Xref);
            }

            if (person is null || !person.AsChild.Contains(updated))
            {
                RemoveLinks(individual.ChildOfFamiliesOrNull, owner?.ChildLinks, family.Xref);
            }
        }

        AddMissingLinks(updated);
    }

    /// <summary>
    /// Adds a child to a family: a reference at the end of <see cref="Family.Children"/> and a <c>FAMC</c> link in
    /// <see cref="Individual.ChildOfFamilies"/>. What is there already is kept as it is, so the call can be repeated.
    /// </summary>
    /// <remarks>
    /// Only this child is taken in: after any other direct change to the family's members, call
    /// <see cref="UpdateFamily"/>. To give the child another place, move its reference in <see cref="Family.Children"/>
    /// and then call <see cref="UpdateFamily"/>.
    /// </remarks>
    /// <param name="family">The family, looked up by its <see cref="GedcomRecord.Xref"/>. The record in the document is changed.</param>
    /// <param name="child">The child, looked up by its <see cref="GedcomRecord.Xref"/>. The record in the document is changed.</param>
    /// <returns>
    /// The child's link to the family, new or existing, on which <see cref="ChildFamilyLink.Pedigree"/> and
    /// <see cref="ChildFamilyLink.Status"/> can be set.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="family"/> or <paramref name="child"/> is null.</exception>
    /// <exception cref="KeyNotFoundException">The document has no family or no individual with the xref.</exception>
    /// <exception cref="ArgumentException">
    /// The individual is the husband or wife of the family. One who was removed directly from <see cref="Family.Husband"/> or
    /// <see cref="Family.Wife"/> still is, until <see cref="UpdateFamily"/> is called.
    /// </exception>
    public ChildFamilyLink AddChild(Family family, Individual child)
    {
        ArgumentNullException.ThrowIfNull(family);
        ArgumentNullException.ThrowIfNull(child);
        var (node, person, individual) = FindFamilyAndChild(family, child);

        // The record too, because its spouses can have been changed directly.
        var record = node.Record;
        var xref = child.Xref;
        if (node.Husband == person || node.Wife == person || record.Husband?.Xref == xref || record.Wife?.Xref == xref)
        {
            throw new ArgumentException(
                $"The individual {Describe(xref)} is a spouse of the family {Describe(family.Xref)}.", nameof(child));
        }

        if (!record.Children.Exists(reference => reference?.Xref == xref))
        {
            record.Children.Add(new IndividualReference { Xref = xref });
        }

        if (person.AsChild.Add(node))
        {
            node.ChildNodes = [.. node.ChildNodes, person];
        }

        // The link is returned, so it is looked for in the record's list and not in the set of xrefs.
        var link = individual.ChildOfFamilies.Find(candidate => candidate?.FamilyXref == family.Xref);
        if (link is null)
        {
            link = new ChildFamilyLink { FamilyXref = family.Xref };
            individual.ChildOfFamilies.Add(link);
            person.ChildLinks?.Add(family.Xref);
        }

        return link;
    }

    /// <summary>
    /// Takes a child out of a family, the reverse of <see cref="AddChild"/>: every reference to the individual in
    /// <see cref="Family.Children"/> and every <c>FAMC</c> link to the family in <see cref="Individual.ChildOfFamilies"/>,
    /// also when only one side has one. What is on them goes too: the phrase of the reference, and the pedigree, status
    /// and notes of the link.
    /// </summary>
    /// <remarks>
    /// Both records stay, and so do other pointers from the individual to the family: a <c>FAMS</c> link, and the
    /// <c>FAMC</c> of a birth, an adoption or an LDS sealing. Only this child is taken out: after any other direct change
    /// to the family's members, call <see cref="UpdateFamily"/>.
    /// </remarks>
    /// <param name="family">The family, looked up by its <see cref="GedcomRecord.Xref"/>. The record in the document is changed.</param>
    /// <param name="child">The child, looked up by its <see cref="GedcomRecord.Xref"/>. The record in the document is changed.</param>
    /// <returns>True when the child was removed; false, with nothing changed, when the individual was no child of the family.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="family"/> or <paramref name="child"/> is null.</exception>
    /// <exception cref="KeyNotFoundException">The document has no family or no individual with the xref.</exception>
    public bool RemoveChild(Family family, Individual child)
    {
        ArgumentNullException.ThrowIfNull(family);
        ArgumentNullException.ThrowIfNull(child);
        var (node, person, individual) = FindFamilyAndChild(family, child);
        var familyXref = family.Xref;
        var childXref = child.Xref;
        var removed = node.Record.ChildrenOrNull?.RemoveAll(reference => reference?.Xref == childXref) > 0;

        // Not RemoveLinks: the set of xrefs that it looks in does not have a link that was added directly.
        removed |= individual.ChildOfFamiliesOrNull?.RemoveAll(link => link?.FamilyXref == familyXref) > 0;
        person.ChildLinks?.Remove(familyXref);
        if (person.AsChild.Contains(node))
        {
            person.AsChild.Remove(node);
            node.ChildNodes = Array.FindAll(node.ChildNodes, other => other != person);
            removed = true;
        }

        return removed;
    }

    /// <summary>
    /// Removes a family, and every <c>FAMS</c> and <c>FAMC</c> link to it (<see cref="Individual.SpouseOfFamilies"/>,
    /// <see cref="Individual.ChildOfFamilies"/>). The individuals stay. Other pointers to the family, such as the
    /// <c>FAMC</c> of a birth, an adoption or an LDS sealing, also stay, and then point to no record. When other
    /// families have the same xref, the next one moves to the deleted one's place in <see cref="GedcomDocument.Families"/>,
    /// and its members get new links.
    /// </summary>
    /// <param name="xref">The family's xref, including the <c>@</c> delimiters.</param>
    /// <returns>True when the family was removed; false when there is none with that xref.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public bool DeleteFamily(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        if (!_families.TryGetValue(xref, out var node))
        {
            return false;
        }

        _xrefNumbers.Note(xref); // as in DeleteIndividual
        var families = Document.Families;
        var place = families.FindIndex(family => family?.Xref == xref);
        var successor = Remove(families, xref);
        if (successor is not null)
        {
            // It takes over the deleted family's order in the index, so it must also have its place in the list.
            families.Remove(successor);
            families.Insert(place, successor);
        }

        // Every individual in the document, because a link can name a family that does not name the individual.
        foreach (var individual in Document.Individuals)
        {
            if (individual is null)
            {
                continue;
            }

            var owner = Owner(individual);
            RemoveLinks(individual.SpouseOfFamiliesOrNull, owner?.SpouseLinks, xref);
            RemoveLinks(individual.ChildOfFamiliesOrNull, owner?.ChildLinks, xref);
        }

        Unindex(node);
        _families.Remove(xref);
        if (successor is not null)
        {
            AddMissingLinks(IndexFamily(successor, node.Order));
        }

        return true;
    }

    /// <summary>
    /// Adds a multimedia record, such as a photo or a scanned document, to the end of the document's list. Links that
    /// already name its xref become visible in <see cref="MediaFor"/>, so the record and its links can be added in either
    /// order.
    /// </summary>
    /// <remarks>
    /// No link is added. To show the record on an individual, a family, a source, a submitter, an event or a citation, add a
    /// <see cref="MultimediaLink"/> with its xref to the <c>Media</c> list there, such as <see cref="Individual.Media"/>. A
    /// multimedia record in the document can be edited in place, without a call to the context, as long as its xref stays
    /// the same.
    /// </remarks>
    /// <param name="multimedia">The record to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="multimedia"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The xref is empty or <c>@VOID@</c>, or a record of any type already has it.
    /// </exception>
    public void AddMultimedia(MultimediaRecord multimedia)
    {
        ArgumentNullException.ThrowIfNull(multimedia);
        ThrowIfCannotAdd(multimedia.Xref, nameof(multimedia));

        if (_xrefsScanned)
        {
            _xrefNumbers.WalkMultimedia(multimedia);
        }

        Document.Multimedia.Add(multimedia);
        _multimedia.Add(multimedia.Xref, multimedia);
    }

    /// <summary>
    /// Removes a multimedia record, and every <see cref="MultimediaLink"/> to it: on individuals, families, sources and
    /// submitters, on their events and attributes, and on source citations anywhere in the document. When another
    /// multimedia record has the same xref, it takes the deleted one's place in lookups, without links.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A 5.5.1 link that also has files of its own (<see cref="MultimediaLink.Embedded"/>) stays, and only loses its
    /// pointer. Pointers in extensions stay too, and then point to no record. The removed record is not changed; adding it
    /// again does not bring the links back.
    /// </para>
    /// <para>The call looks at the whole document. The media file itself is not touched.</para>
    /// </remarks>
    /// <param name="xref">The multimedia record's xref, including the <c>@</c> delimiters.</param>
    /// <returns>
    /// True when the record was removed; false, with nothing changed, when there is no multimedia record with that xref.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public bool DeleteMultimedia(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        if (!Delete(xref, Document.MultimediaOrNull, _multimedia))
        {
            return false;
        }

        new MediaLinkRemover(xref).Walk(Document);
        return true;
    }

    /// <summary>Adds a source to the end of the document's list. Links that already name its xref then point to it.</summary>
    /// <remarks>
    /// No link is added. To cite the source, add a <see cref="SourceCitation"/> with its xref to a <c>Citations</c> list, such as
    /// <see cref="Individual.Citations"/>, or that of a name, an event or a family.
    /// The record can be edited in place, without a call to the context, as long as its xref stays the same.
    /// </remarks>
    /// <param name="source">The record to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The xref is empty or <c>@VOID@</c>, or a record of any type already has it.
    /// </exception>
    public void AddSource(SourceRecord source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ThrowIfCannotAdd(source.Xref, nameof(source));

        if (_xrefsScanned)
        {
            _xrefNumbers.WalkSource(source);
        }

        Document.Sources.Add(source);
        _sources.Add(source.Xref, source);
    }

    /// <summary>Adds a repository, such as an archive or a library, to the end of the document's list. Links that already name its xref then point to it.</summary>
    /// <remarks>
    /// No link is added. To say that the repository holds a source, add a <see cref="RepositoryCitation"/> with its xref to
    /// <see cref="SourceRecord.RepositoryCitations"/>.
    /// The record can be edited in place, without a call to the context, as long as its xref stays the same.
    /// </remarks>
    /// <param name="repository">The record to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="repository"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The xref is empty or <c>@VOID@</c>, or a record of any type already has it.
    /// </exception>
    public void AddRepository(RepositoryRecord repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ThrowIfCannotAdd(repository.Xref, nameof(repository));

        if (_xrefsScanned)
        {
            _xrefNumbers.WalkRepository(repository);
        }

        Document.Repositories.Add(repository);
        _repositories.Add(repository.Xref, repository);
    }

    /// <summary>Adds a shared note to the end of the document's list. Links that already name its xref then point to it.</summary>
    /// <remarks>
    /// No link is added. To show the note on a record, an event or a citation, add a <see cref="NoteStructure"/> with its xref
    /// in <see cref="NoteStructure.SharedNoteXref"/> to the <c>Notes</c> list there, such as <see cref="GedcomRecord.Notes"/>.
    /// The record can be edited in place, without a call to the context, as long as its xref stays the same.
    /// </remarks>
    /// <param name="sharedNote">The record to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sharedNote"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The xref is empty or <c>@VOID@</c>, or a record of any type already has it.
    /// </exception>
    public void AddSharedNote(SharedNoteRecord sharedNote)
    {
        ArgumentNullException.ThrowIfNull(sharedNote);
        ThrowIfCannotAdd(sharedNote.Xref, nameof(sharedNote));

        if (_xrefsScanned)
        {
            _xrefNumbers.WalkSharedNote(sharedNote);
        }

        Document.SharedNotes.Add(sharedNote);
        _sharedNotes.Add(sharedNote.Xref, sharedNote);
    }

    /// <summary>Adds a submitter to the end of the document's list. Links that already name its xref then point to it.</summary>
    /// <remarks>
    /// No link is added. To name the submitter, set <see cref="Header.SubmitterXref"/>, or add its xref to
    /// <see cref="Individual.SubmitterXrefs"/> or <see cref="Family.SubmitterXrefs"/>.
    /// The record can be edited in place, without a call to the context, as long as its xref stays the same.
    /// </remarks>
    /// <param name="submitter">The record to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="submitter"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The xref is empty or <c>@VOID@</c>, or a record of any type already has it.
    /// </exception>
    public void AddSubmitter(SubmitterRecord submitter)
    {
        ArgumentNullException.ThrowIfNull(submitter);
        ThrowIfCannotAdd(submitter.Xref, nameof(submitter));

        if (_xrefsScanned)
        {
            _xrefNumbers.WalkSubmitter(submitter);
        }

        Document.Submitters.Add(submitter);
        _submitters.Add(submitter.Xref, submitter);
    }

    /// <summary>
    /// Removes a source, and every <see cref="SourceCitation"/> of it, wherever it is in the document. What is on a citation
    /// goes with it: the page, the quoted text, the notes and the media links. Use <see cref="CountLinksTo"/> first to know
    /// how many there are. When another source has the same xref, it takes the deleted one's place in lookups, without
    /// citations.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Other records stay, also those that only a removed link pointed to. Pointers in extensions stay too, and then point
    /// to no record. The removed record is not changed; adding it again does not bring the links back.
    /// </para>
    /// <para>The call looks at the whole document.</para>
    /// </remarks>
    /// <param name="xref">The source's xref, including the <c>@</c> delimiters.</param>
    /// <returns>
    /// True when the record was removed; false, with nothing changed, when there is no source with that xref.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public bool DeleteSource(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        if (!Delete(xref, Document.SourcesOrNull, _sources))
        {
            return false;
        }

        new SourceLinkRemover(xref).Walk(Document);
        return true;
    }

    /// <summary>
    /// Removes a repository, and every <see cref="RepositoryCitation"/> of it on the sources, with its call numbers and
    /// notes. The sources stay. Use <see cref="CountLinksTo"/> first to know how many there are. When another repository
    /// has the same xref, it takes the deleted one's place in lookups, without citations.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Other records stay, also those that only a removed link pointed to. Pointers in extensions stay too, and then point
    /// to no record. The removed record is not changed; adding it again does not bring the links back.
    /// </para>
    /// <para>The call looks at the whole document.</para>
    /// </remarks>
    /// <param name="xref">The repository's xref, including the <c>@</c> delimiters.</param>
    /// <returns>
    /// True when the record was removed; false, with nothing changed, when there is no repository with that xref.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public bool DeleteRepository(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        if (!Delete(xref, Document.RepositoriesOrNull, _repositories))
        {
            return false;
        }

        new RepositoryLinkRemover(xref).Walk(Document);
        return true;
    }

    /// <summary>
    /// Removes a shared note, and every <see cref="NoteStructure"/> that points to it, wherever it is in the document,
    /// <see cref="Header.Note"/> included. Use <see cref="CountLinksTo"/> first to know how many there are. When another
    /// shared note has the same xref, it takes the deleted one's place in lookups, without links.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Other records stay, also those that only a removed link pointed to. Pointers in extensions stay too, and then point
    /// to no record. The removed record is not changed; adding it again does not bring the links back.
    /// </para>
    /// <para>The call looks at the whole document.</para>
    /// </remarks>
    /// <param name="xref">The shared note's xref, including the <c>@</c> delimiters.</param>
    /// <returns>
    /// True when the record was removed; false, with nothing changed, when there is no shared note with that xref.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public bool DeleteSharedNote(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        if (!Delete(xref, Document.SharedNotesOrNull, _sharedNotes))
        {
            return false;
        }

        new NoteLinkRemover(xref).Remove(Document);
        return true;
    }

    /// <summary>
    /// Removes a submitter, and every pointer to it: in <see cref="Individual.SubmitterXrefs"/>,
    /// <see cref="Individual.AncestorInterestXrefs"/>, <see cref="Individual.DescendantInterestXrefs"/> and
    /// <see cref="Family.SubmitterXrefs"/>. <see cref="Header.SubmitterXref"/> and
    /// <see cref="SubmissionRecord.SubmitterXref"/> become null when they name it. When another submitter has the same xref,
    /// it takes the deleted one's place in lookups, without links.
    /// </summary>
    /// <remarks>
    /// <para>
    /// GEDCOM 5.5.1 requires a submitter in the header. After deleting that one, set <see cref="Header.SubmitterXref"/> to
    /// another before writing a 5.5.1 file.
    /// </para>
    /// <para>
    /// Other records stay, also those that only a removed link pointed to. Pointers in extensions stay too, and then point
    /// to no record. The removed record is not changed; adding it again does not bring the links back.
    /// </para>
    /// <para>The call looks at the whole document.</para>
    /// </remarks>
    /// <param name="xref">The submitter's xref, including the <c>@</c> delimiters.</param>
    /// <returns>
    /// True when the record was removed; false, with nothing changed, when there is no submitter with that xref.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="xref"/> is null.</exception>
    public bool DeleteSubmitter(string xref)
    {
        ArgumentNullException.ThrowIfNull(xref);
        if (!Delete(xref, Document.SubmittersOrNull, _submitters))
        {
            return false;
        }

        new SubmitterLinkRemover(xref).Remove(Document);
        return true;
    }

    private static bool IsUsable([NotNullWhen(true)] string? xref) => !string.IsNullOrEmpty(xref) && xref != VoidPointer;

    // Names an xref in a message only when it is one: anything else could be record data.
    private static string Describe(string? xref) => DiagnosticArguments.SafeXref(xref) ?? "(not a valid xref)";

    private static char XrefLetter(Type record)
    {
        if (record == typeof(Individual))
        {
            return 'I';
        }

        if (record == typeof(Family))
        {
            return 'F';
        }

        if (record == typeof(MultimediaRecord))
        {
            return 'O';
        }

        if (record == typeof(SourceRecord) || record == typeof(SubmissionRecord))
        {
            return 'S';
        }

        if (record == typeof(RepositoryRecord))
        {
            return 'R';
        }

        if (record == typeof(SharedNoteRecord))
        {
            return 'N';
        }

        return record == typeof(SubmitterRecord) ? 'U' : 'X';
    }

    // Counts what a record given to the context points to. Before the scan there is nothing to do: the scan counts it.
    private void CountXrefs(Individual individual)
    {
        if (_xrefsScanned)
        {
            _xrefNumbers.WalkIndividual(individual);
        }
    }

    private void CountXrefs(Family family)
    {
        if (_xrefsScanned)
        {
            _xrefNumbers.WalkFamily(family);
        }
    }

    private void ThrowIfCannotAdd(string xref, string parameterName)
    {
        if (!IsUsable(xref))
        {
            throw new ArgumentException("The record needs an xref that is not empty or @VOID@.", parameterName);
        }

        if (FindRecord(xref) is not null)
        {
            throw new ArgumentException($"A record with the xref {Describe(xref)} already exists.", parameterName);
        }
    }

    // What AddChild and RemoveChild change, by the xrefs.
    private (FamilyNode Node, PersonNode Person, Individual Individual) FindFamilyAndChild(Family family, Individual child)
    {
        if (!IsUsable(family.Xref) || !_families.TryGetValue(family.Xref, out var node))
        {
            throw new KeyNotFoundException($"There is no family with the xref {Describe(family.Xref)}.");
        }

        if (FindPerson(child.Xref) is not { Record: { } individual } person)
        {
            throw new KeyNotFoundException($"There is no individual with the xref {Describe(child.Xref)}.");
        }

        return (node, person, individual);
    }

    private PersonNode? FindPerson(string? xref) =>
        xref is not null && _people.TryGetValue(xref, out var person) ? person : null;

    // The record of any type with the xref: the first in the file, then those created in code.
    private GedcomElement? FindRecord(string xref)
    {
        var record = Earlier(FindPerson(xref)?.Record, _families.GetValueOrDefault(xref)?.Record);
        record = Earlier(record, _multimedia.GetValueOrDefault(xref));
        record = Earlier(record, _sources.GetValueOrDefault(xref));
        record = Earlier(record, _repositories.GetValueOrDefault(xref));
        record = Earlier(record, _sharedNotes.GetValueOrDefault(xref));
        record = Earlier(record, _submitters.GetValueOrDefault(xref));
        return Earlier(record, _others.GetValueOrDefault(xref));
    }

    private static GedcomElement? Earlier(GedcomElement? first, GedcomElement? second)
    {
        if (first is null || second is null)
        {
            return first ?? second;
        }

        return (second.SourceOrder ?? int.MaxValue) < (first.SourceOrder ?? int.MaxValue) ? second : first;
    }

    // The records by xref; of several with the same xref, the first.
    private static Dictionary<string, T> Index<T>(List<T>? records)
        where T : GedcomRecord
    {
        var index = new Dictionary<string, T>(records?.Count ?? 0, StringComparer.Ordinal);
        foreach (var record in records ?? [])
        {
            if (IsUsable(record?.Xref))
            {
                index.TryAdd(record.Xref, record);
            }
        }

        return index;
    }

    private void IndexOther(string? xref, GedcomElement? record)
    {
        if (IsUsable(xref) && record is not null)
        {
            ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(_others, xref, out _);
            slot = Earlier(slot, record);
        }
    }

    private PersonNode GetOrAddPerson(string xref)
    {
        ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(_people, xref, out _);
        return slot ??= new PersonNode();
    }

    private static void SetRecord(PersonNode person, Individual individual)
    {
        person.Record = individual;
        for (var i = 0; i < person.AsChild.Count; i++)
        {
            person.AsChild[i].ForgetChildren();
        }
    }

    // Captures the family's members, so that later in-place edits do not show until the family is indexed again.
    private FamilyNode IndexFamily(Family family, int order)
    {
        var node = new FamilyNode(family, order);
        node.Husband = IndexSpouse(family.Husband?.Xref, node);
        node.Wife = IndexSpouse(family.Wife?.Xref, node);
        if (family.ChildrenOrNull is { Count: > 0 } references)
        {
            var children = new PersonNode[references.Count];
            var count = 0;
            foreach (var reference in references)
            {
                var xref = reference?.Xref;
                if (IsUsable(xref))
                {
                    var child = GetOrAddPerson(xref);
                    if (child.AsChild.Add(node))
                    {
                        children[count++] = child;
                    }
                }
            }

            Array.Resize(ref children, count);
            node.ChildNodes = children;
            node.BuildChildren();
        }

        _families[family.Xref] = node;
        return node;
    }

    private PersonNode? IndexSpouse(string? xref, FamilyNode family)
    {
        if (!IsUsable(xref))
        {
            return null;
        }

        var person = GetOrAddPerson(xref);
        person.AsSpouse.Add(family);
        return person;
    }

    // Takes the family out of its members' entries. The node keeps its members, for UpdateFamily to compare with.
    private static void Unindex(FamilyNode family)
    {
        family.Husband?.AsSpouse.Remove(family);
        family.Wife?.AsSpouse.Remove(family);
        foreach (var child in family.ChildNodes)
        {
            child.AsChild.Remove(family);
        }
    }

    // The record the person's lookups use, when that is this object, and not a later record with its xref.
    private PersonNode? Owner(Individual individual) =>
        FindPerson(individual.Xref) is { } person && ReferenceEquals(person.Record, individual) ? person : null;

    // Whether the links name the family. Once there are many, the answer comes from a set of the xrefs they name, built
    // here on first use and kept up to date by the context's own edits, so that adding many families to one person stays
    // linear. That is why a direct edit to an indexed record's links needs Refresh or UpdateIndividual.
    private static bool HasLink<TLink>(List<TLink>? links, ref HashSet<string>? names, string familyXref)
        where TLink : class, IFamilyLink
    {
        if (links is null)
        {
            return false;
        }

        if (names is null && links.Count >= LinkSetThreshold)
        {
            names = new HashSet<string>(links.Count, StringComparer.Ordinal);
            foreach (var link in links)
            {
                if (link?.FamilyXref is { } xref)
                {
                    names.Add(xref);
                }
            }
        }

        return names?.Contains(familyXref) ?? ContainsLink(links, familyXref);
    }

    // A loop rather than Exists, so that checking every individual allocates nothing.
    private static bool ContainsLink<TLink>(List<TLink> links, string familyXref)
        where TLink : class, IFamilyLink
    {
        foreach (var link in links)
        {
            if (link?.FamilyXref == familyXref)
            {
                return true;
            }
        }

        return false;
    }

    // Removes the links to the family, and the family from the set of their xrefs when there is one.
    private static void RemoveLinks<TLink>(List<TLink>? links, HashSet<string>? names, string familyXref)
        where TLink : class, IFamilyLink
    {
        if (links is not null && (names?.Remove(familyXref) ?? ContainsLink(links, familyXref)))
        {
            links.RemoveAll(link => link?.FamilyXref == familyXref);
        }
    }

    // Takes from a deleted record its FAMS and FAMC links to the families the person was indexed in, which stop naming it,
    // so that the record added again has no link to a family that does not name it. Other links stay.
    private static void RemoveFamilyLinks(Individual record, PersonNode person)
    {
        for (var i = 0; i < person.AsSpouse.Count; i++)
        {
            RemoveLinksTo(record, person.AsSpouse[i].Record.Xref);
        }

        for (var i = 0; i < person.AsChild.Count; i++)
        {
            RemoveLinksTo(record, person.AsChild[i].Record.Xref);
        }

        // The record is no longer the person's, so it has no set of link xrefs.
        static void RemoveLinksTo(Individual record, string familyXref)
        {
            RemoveLinks(record.SpouseOfFamiliesOrNull, null, familyXref);
            RemoveLinks(record.ChildOfFamiliesOrNull, null, familyXref);
        }
    }

    private static void AddMissingLinks(FamilyNode family)
    {
        var xref = family.Record.Xref;
        AddMissingSpouseLink(family.Husband, xref);
        AddMissingSpouseLink(family.Wife, xref);
        foreach (var child in family.ChildNodes)
        {
            AddMissingChildLink(child, xref);
        }
    }

    private static void AddMissingChildLink(PersonNode? person, string xref)
    {
        if (person?.Record is { } individual && !HasLink(individual.ChildOfFamiliesOrNull, ref person.ChildLinks, xref))
        {
            individual.ChildOfFamilies.Add(new ChildFamilyLink { FamilyXref = xref });
            person.ChildLinks?.Add(xref);
        }
    }

    private static void AddMissingSpouseLink(PersonNode? person, string xref)
    {
        if (person?.Record is { } individual && !HasLink(individual.SpouseOfFamiliesOrNull, ref person.SpouseLinks, xref))
        {
            individual.SpouseOfFamilies.Add(new SpouseFamilyLink { FamilyXref = xref });
            person.SpouseLinks?.Add(xref);
        }
    }

    // Puts the record in the place of the first one with its xref. False, with nothing changed, when there is none.
    private static bool Replace<T>(List<T> records, T record)
        where T : GedcomRecord
    {
        var index = records.FindIndex(candidate => candidate?.Xref == record.Xref);
        if (index < 0)
        {
            return false;
        }

        records[index] = record;

        // The record can be a later duplicate that is already in the list: it moves, so that it is not written twice.
        var duplicate = records.FindIndex(index + 1, candidate => ReferenceEquals(candidate, record));
        if (duplicate >= 0)
        {
            records.RemoveAt(duplicate);
        }

        return true;
    }

    // Removes the first record with the xref from the list and the index, where the next one with it takes its place.
    // False, with nothing changed, when the index has none. The links to it are the caller's job.
    private bool Delete<T>(string xref, List<T>? records, Dictionary<string, T> index)
        where T : GedcomRecord
    {
        if (records is null || !index.ContainsKey(xref))
        {
            return false;
        }

        _xrefNumbers.Note(xref); // as in DeleteIndividual
        if (Remove(records, xref) is { } successor)
        {
            index[xref] = successor;
        }
        else
        {
            index.Remove(xref);
        }

        return true;
    }

    // Removes the first record with the xref and returns the next one with it, if any. In a document built in code an
    // item can be null.
    private static T? Remove<T>(List<T> records, string xref)
        where T : GedcomRecord
    {
        var index = records.FindIndex(candidate => candidate?.Xref == xref);
        if (index < 0)
        {
            return null;
        }

        records.RemoveAt(index);
        var next = records.FindIndex(index, candidate => candidate?.Xref == xref);
        return next < 0 ? null : records[next];
    }

    private sealed class PersonNode
    {
        private Individual? _record;

        // The families that name the xref, as indexed.
        public FamilySet AsSpouse;
        public FamilySet AsChild;

        // The family xrefs that the record's FAMS and FAMC links name, once it has many (see HasLink). A new record drops
        // them.
        public HashSet<string>? SpouseLinks;
        public HashSet<string>? ChildLinks;

        public Individual? Record
        {
            get => _record;
            set
            {
                _record = value;
                SpouseLinks = null;
                ChildLinks = null;
            }
        }
    }

    private sealed class FamilyNode(Family record, int order)
    {
        private PersonNode[] _childNodes = [];
        private IReadOnlyList<Individual>? _children;

        public Family Record { get; } = record;

        // The family's place in document order, for sorting a member's families.
        public int Order { get; } = order;

        public PersonNode? Husband { get; set; }

        public PersonNode? Wife { get; set; }

        // The distinct children named, in the document or not. Never changed in place.
        public PersonNode[] ChildNodes
        {
            get => _childNodes;
            set
            {
                _childNodes = value;
                _children = null;
            }
        }

        // The children in the document. The list is handed out, so it is read-only and an edit drops it. After an edit it
        // is built on the next query, so that adding the children of a large family one by one stays linear.
        public IReadOnlyList<Individual> Children => _children ?? BuildChildren();

        public void ForgetChildren() => _children = null;

        public IReadOnlyList<Individual> BuildChildren()
        {
            if (_childNodes.Length == 0)
            {
                return _children = [];
            }

            var children = new Individual[_childNodes.Length];
            var count = 0;
            foreach (var child in _childNodes)
            {
                if (child.Record is { } individual)
                {
                    children[count++] = individual;
                }
            }

            Array.Resize(ref children, count);
            return _children = new ReadOnlyCollection<Individual>(children);
        }
    }

    // Distinct families in document order. Most individuals have at most one, which is held without a list.
    private struct FamilySet
    {
        private FamilyNode? _first;
        private List<FamilyNode>? _rest;

        public readonly int Count => _first is null ? 0 : 1 + (_rest?.Count ?? 0);

        public readonly FamilyNode this[int index] => index == 0 ? _first! : _rest![index - 1];

        public readonly bool Contains(FamilyNode family) => _first == family || (_rest?.Contains(family) ?? false);

        // Adds the family at its place; false when it is already there. Adding the last family is O(1).
        public bool Add(FamilyNode family)
        {
            if (_first is null)
            {
                _first = family;
                return true;
            }

            var index = Count;
            while (index > 0 && this[index - 1].Order > family.Order)
            {
                index--;
            }

            if (index > 0 && this[index - 1] == family)
            {
                return false;
            }

            _rest ??= new List<FamilyNode>(1);
            if (index == 0)
            {
                _rest.Insert(0, _first);
                _first = family;
            }
            else
            {
                _rest.Insert(index - 1, family);
            }

            return true;
        }

        public void Remove(FamilyNode family)
        {
            if (_first != family)
            {
                _rest?.Remove(family);
            }
            else if (_rest is { Count: > 0 })
            {
                _first = _rest[0];
                _rest.RemoveAt(0);
            }
            else
            {
                _first = null;
            }
        }
    }

    // Collects records in order, each once. Null is skipped. The set starts once a linear search would be slow.
    private struct DistinctList<T>
        where T : GedcomRecord
    {
        private const int LinearLimit = 16;
        private List<T>? _items;
        private HashSet<T>? _seen;

        public readonly IReadOnlyList<T> Items => _items ?? (IReadOnlyList<T>)[];

        public void Add(T? item)
        {
            if (item is null)
            {
                return;
            }

            _items ??= new List<T>(2);
            if (_items.Count >= LinearLimit)
            {
                _seen ??= [.. _items];
            }

            if (_seen?.Add(item) ?? !_items.Contains(item))
            {
                _items.Add(item);
            }
        }
    }
}
