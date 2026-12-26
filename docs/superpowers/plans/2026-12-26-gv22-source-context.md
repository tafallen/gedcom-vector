# Sources, Repositories, Shared Notes and Submitters on the Tree Context Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add get, add and delete for four record types, and `CountLinksTo`, to `GedcomTreeContext`.

**Architecture:** Each type gets an index of its own, like `_multimedia`; `_others` keeps only the submission and the extension records. `ModelWalker` gets a hook for a typed pointer and one for each kind of link list. The count and four small removers derive from it, as `MediaLinkRemover` does.

**Tech Stack:** .NET 10, C# 14, xUnit, PublicAPI analyzers.

**Spec:** `docs/superpowers/specs/2026-12-26-gv22-source-context-design.md`

## Global Constraints

- Work in the worktree `C:\repos\gedcom-vector-sources` on the branch `feature/source-context`, cut from `main`. Do not push.
- Release build with 0 warnings and the full test suite passing before every commit.
- Conventional commits, ending with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.
- No reflection in `src`. No change under `Parsing` or `Writing`.
- No record data in messages; xrefs go through `Describe`.
- Every public member has XML docs and a line in `PublicAPI.Unshipped.txt`.
- A delete or a count creates no list that was never used, and takes null entries where `NewXref` does.
- Never put the path or the content of a private file in the repository.

## Review Focus

1. A source is cited from a note on a citation of another source, or on a citation of itself: no link is left, and the count is right (Tasks 2 and 3, the reflection tests and `CountEqualsWhatDeleteRemoves`).
2. One person cites three sources and one is deleted: the other citations stay, in order, as the same objects (Task 3, `DeleteKeepsTheOtherLinks`).
3. A person and a source share an xref in a malformed file: `DeleteSource` removes the source and its citations, and the person and the family links stay (Task 3, `DeleteLeavesARecordOfAnotherTypeWithTheXref`).
4. The deleted submitter is the header's: the header pointer is null, and the 5.5.1 file has no `SUBM` line that points to nothing (Task 3, `DeleteSubmitterClearsTheHeaderAndTheSubmission`).
5. A new source after a delete must not get the old xref (Task 3, `NewXrefDoesNotReuseADeletedXref`).

---

### Task 1: Get and add

**Files:**
- Modify: `src/Gedcom.Vector/GedcomTreeContext.cs`, `src/Gedcom.Vector/ModelWalker.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/GedcomSourceContextTests.cs`

**Interfaces:**
- Consumes: `ThrowIfCannotAdd`, `_xrefsScanned`, `FindRecord`, `Earlier` of the context; `TreeDocuments` of the tests.
- Produces:
  - `GetSource`, `GetRepository`, `GetSharedNote`, `GetSubmitter` and `AddSource`, `AddRepository`, `AddSharedNote`, `AddSubmitter`, with the signatures in the spec
  - `Dictionary<string, SourceRecord> _sources`, and `_repositories`, `_sharedNotes`, `_submitters` in the same way
  - `public void ModelWalker.WalkSource(SourceRecord?)`, `WalkRepository(RepositoryRecord?)`, `WalkSharedNote(SharedNoteRecord?)`, `WalkSubmitter(SubmitterRecord?)`: the loop bodies that `Walk` has today

- [ ] **Step 1: Write the failing tests**

One nested set of cases for the four types: a private `Kind` record in the test class holds the delegates (create, get, add, list in the document, `NewXref`), and each test is a theory over the kind's name.

| Test | Asserts |
|---|---|
| `AddIsFoundAtOnce` | last in the document's list; get returns the same object, without `Refresh` |
| `GetFindsTheRecordsOfADocument` | two records with one xref in the list: the first; null for an unknown xref and for the xref of another type |
| `RefreshSeesADirectChange` | a record put in the list directly is found only after `Refresh` |
| `AddCountsItsPointers` | after a first `NewXref<MultimediaRecord>()`, a source or submitter with a media link to `@O5@`, a shared note with a citation of `@S5@`, a repository with a note `@N5@`: the next xref of that letter ends in 6 |
| `AddThrowsForAnXrefInUse` | `ArgumentException` with the parameter's name, for the xref of each of the seven record types, the submission and an extension record; the list keeps its count |
| `AddThrowsForAnUnusableXref` | the same for an empty xref and `@VOID@` |
| `AddAndGetThrowForNull` | `ArgumentNullException` with the parameter's name |
| `MediaForServesAnAddedSourceAndSubmitter` | the record of the link on each |

The parameter names are `source`, `repository`, `sharedNote`, `submitter`.

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedcomSourceContextTests`
Expected: does not compile, `GetSource` not found.

- [ ] **Step 3: Implement**

Index in `Refresh` with `TryAdd`, as for multimedia. `FindRecord` compares all indexes with `Earlier`, so `MediaFor` and `ThrowIfCannotAdd` work as before. The XML docs of each add method say that no link is added, which type and property link to the record, and that the record can be edited in place. Extend the class summary. Add the lines to `PublicAPI.Unshipped.txt`.

- [ ] **Step 4: Build, run the whole suite, commit**

Run: `dotnet build -c Release`, then `dotnet test -c Release --no-build`
Expected: 0 warnings, 0 failed.

```bash
git add src tests
git commit -m "feat: add and find sources, repositories, notes and submitters on the tree context"
```

### Task 2: `CountLinksTo`

**Files:**
- Create: `src/Gedcom.Vector/LinkCounter.cs`
- Modify: `src/Gedcom.Vector/ModelWalker.cs`, `src/Gedcom.Vector/GedcomTreeContext.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/GedcomLinkCountTests.cs`

**Interfaces:**
- Produces:
  - `protected virtual void ModelWalker.VisitPointer(string? xref)`, which calls `VisitXref`. The walker calls it for every pointer property of the typed model, and `VisitXref` directly only for a record's own xref and inside extensions
  - `internal sealed class LinkCounter(string xref) : ModelWalker` with `public int Count { get; }`
  - `public int GedcomTreeContext.CountLinksTo(string xref)`

- [ ] **Step 1: Write the failing tests**

| Test | Asserts |
|---|---|
| `CountFindsEveryPointerOfTheModel` | a reflection walk as in `XrefNumbersTests.ScanFindsEveryPointerOfTheModel`: one pointer at each `*Xref` and `*Xrefs` property gives 1; at least 41 places |
| `CountAddsUpLinksOfDifferentKinds` | a source cited by a person, twice by a birth, and by a note on a citation: 4 |
| `CountLeavesOutTheRecordItself` | an added record that nothing names: 0 |
| `CountLeavesOutExtensions` | a pointer in an extension and in an extension record: 0 |
| `CountOfAnIndividual` | a husband with an association that names him: 2 |
| `CountOfAnXrefWithoutARecord` | a dangling citation: 1; `@VOID@` and an empty xref: 0, also when pointers name `@VOID@` |
| `CountWorksOnAHalfBuiltDocument` | null entries in `Events`, `Citations`, `Notes` and `Media`: no exception |
| `CountChangesNothing` | `NotesOrNull`, `CitationsOrNull` and `EventsOrNull` of an empty person stay null |
| `CountThrowsForNull` | `ArgumentNullException`, `xref` |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedcomLinkCountTests`
Expected: does not compile, `CountLinksTo` not found.

- [ ] **Step 3: Implement**

`CountLinksTo` returns 0 for an xref that is not `IsUsable`. The XML docs state the rules of the spec's `CountLinksTo` section.

- [ ] **Step 4: Build, run the whole suite, commit**

Run: as in Task 1, Step 4. `XrefNumbersTests` passes with no edit.

```bash
git add src tests
git commit -m "feat: add CountLinksTo to the tree context"
```

### Task 3: Delete

**Files:**
- Create: `src/Gedcom.Vector/RecordLinkRemovers.cs`
- Modify: `src/Gedcom.Vector/ModelWalker.cs`, `src/Gedcom.Vector/GedcomTreeContext.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/GedcomSourceContextTests.cs`

**Interfaces:**
- Consumes: the indexes of Task 1, `CountLinksTo` of Task 2, the static `Remove<T>(List<T>, string)` of the context.
- Produces:
  - `protected virtual void ModelWalker.VisitCitations(List<SourceCitation>)`, `VisitRepositoryCitations(List<RepositoryCitation>)`, `VisitNotes(List<NoteStructure>)`, `VisitSubmitters(List<string>)`. Each is called with a list that exists, before the walker takes its span, as `VisitMedia` is. `VisitSubmitters` gets the submitter, ancestor interest and descendant interest lists
  - `internal sealed` classes `SourceLinkRemover(string xref)`, `RepositoryLinkRemover(string xref)`, `NoteLinkRemover(string xref)`, `SubmitterLinkRemover(string xref)`, each a `ModelWalker` with `public void Remove(GedcomDocument document)`, which walks and also clears `Header.Note`, `Header.SubmitterXref` and `SubmissionRecord.SubmitterXref` where they name the record
  - `DeleteSource`, `DeleteRepository`, `DeleteSharedNote`, `DeleteSubmitter`, with the signatures in the spec

- [ ] **Step 1: Write the failing tests**

Theories over the four kinds, except where one is named.

| Test | Asserts |
|---|---|
| `DeleteRemovesTheRecordAndItsLinks` | true; get is null; not in the list; a second delete gives false |
| `DeleteRemovesTheLinkFromEveryPlaceInTheModel` | a reflection walk: at every place for a link to the type it builds a document with the record and one link there, and asserts that the count is 1, the delete gives true, and then the count is 0 and the list is empty (or the property null), with the path in the failure message. Assert by name that it reaches: for a source, citations of individuals, families, names, name translations, notes, associations, ordinances, non-events, events, attributes, shared notes and multimedia; for a note, `Header.Note`, `Individuals.Change.Notes`, `Individuals.Events.Detail.Place.Notes`, `Individuals.Citations.Notes`, `Sources.Data.Notes`, `Sources.RepositoryCitations.Notes`; for a submitter, `Header.SubmitterXref`, `Submission.SubmitterXref`, `Individuals.SubmitterXrefs`, `Individuals.AncestorInterestXrefs`, `Individuals.DescendantInterestXrefs`, `Families.SubmitterXrefs` |
| `DeleteKeepsTheOtherLinks` | links to 1, 2, 1, 3 in one list: those to 2 and 3 stay, the same objects in order |
| `CountEqualsWhatDeleteRemoves` | source: a citation of `@S2@` with a note that cites `@S1@` twice, and a citation of `@S1@` with a note that cites `@S1@`: the count is 4, and 0 after the delete; the citation of `@S2@` stays |
| `DeleteKeepsOtherRecords` | a source whose citation is the only link to a photo and to a shared note: both records stay |
| `DeleteSubmitterClearsTheHeaderAndTheSubmission` | both null; the written 5.5.1 text has no `SUBM @U1@` |
| `DeleteOfNoRecordChangesNothing` | false for an unknown xref that a link names, for the xref of another type and for an empty one; the written text is unchanged |
| `DeleteLeavesARecordOfAnotherTypeWithTheXref` | an individual and the record share `@X1@`: the individual and its family's reference stay, `GetIndividual` finds it |
| `DeleteLeavesPointersInExtensions` | the value is kept |
| `DeleteWithADuplicateXref` | get gives the second record, and the links are gone |
| `DeletedRecordCanBeAddedAgain` | add works with the same object; the count is 0 |
| `NewXrefDoesNotReuseADeletedXref` | a further case for `NewXref` called before the delete or not, as in `GedcomMultimediaContextTests` |
| `DeleteWorksOnAHalfBuiltDocument` | null entries in the record list and in every list of the links: true, the null entries stay |
| `DeleteCreatesNoLists` | the lists of an empty individual stay null |
| `DeleteThrowsForNull` | `ArgumentNullException`, `xref` |
| `AddAndDeleteRoundTrip` | 5.5.1 and 7.0: with the record and a link, written and read again, both are there; after the delete the text is the text of the start; no new write or read diagnostic in either. The start document has a header submitter `@U9@` that stays |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedcomSourceContextTests`
Expected: does not compile, `DeleteSource` not found.

- [ ] **Step 3: Implement**

`DeleteMultimedia` and the four deletes share one private method for the steps they have in common: false when the index does not have the xref, `_xrefNumbers.Note`, `Remove`, and the next record with the xref into the index or the xref out of it. A list that does not name the record is only read. The XML docs state the rules of the spec's delete section; `DeleteSource` says that the text on a citation goes too and names `CountLinksTo`; `DeleteSubmitter` says that 5.5.1 needs another header submitter.

- [ ] **Step 4: Run the tests and see them pass**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter "GedcomSourceContextTests|GedcomMultimediaContextTests"`
Expected: all pass. Then take the `VisitNotes` call out of the walker, see the reflection test fail, and put it back.

- [ ] **Step 5: Build, run the whole suite, commit**

Run: as in Task 1, Step 4.

```bash
git add src tests
git commit -m "feat: delete sources, repositories, notes and submitters with their links"
```

### Task 4: Documentation, AOT and measurement

**Files:**
- Modify: `README.md` (the tree context sample and the text below it), `tests/Gedcom.Vector.Tests/ReadmeSamples/TreeContext.cs`, `tests/Gedcom.Vector.Tests/ReadmeSamplesTests.cs`, `docs/architecture.md`, `CHANGELOG.md`, `docs/release-notes/2.2.0.md`, `tests/Gedcom.Vector.AotSmoke/Program.cs`

- [ ] **Step 1: Write the documentation**

- README sample: a source with `NewXref<SourceRecord>()` and `AddSource`, cited on Alice with a page. Below it: the same methods exist for the other three types; `CountLinksTo` before a delete, because a delete takes the text on the citations with it.
- `docs/architecture.md`: Edits, and Model walk with the new classes.
- `CHANGELOG.md`, `[Unreleased]`, Added: one item for get and add, one for delete, one for `CountLinksTo`, each with (#23).
- `docs/release-notes/2.2.0.md`: a section "Sources, repositories, notes and submitters" with a short sample, the table of what each delete removes, what stays, and the 5.5.1 header submitter.
- `ReadmeSamplesTests`: the citation is in the saved sample.
- AOT smoke: next to the photo check, add a source, cite it, count 1, delete it, count 0.

- [ ] **Step 2: Measure**

In a scratch program outside the repository, median of 20, one session, on the benchmark file, `main` against this branch: `Refresh`, the first `NewXref` and one `DeleteMultimedia`; and on this branch one `CountLinksTo` and one `DeleteSource`. More than 5% slower beyond the noise between two runs of the same code is reported before merging. Only run it when no other heavy process is running; otherwise say that it was not measured. The figures for the count and the delete go in the release notes.

- [ ] **Step 3: Check everything, commit**

Run: `dotnet build -c Release`, the two halves of the suite side by side, then `pwsh tools/Compare-AotJit.ps1 -Rid win-x64`
Expected: 0 warnings, 0 failed, all comparisons match, no IL warnings.

```bash
git add README.md CHANGELOG.md docs tests
git commit -m "docs: describe sources, repositories, notes and submitters on the tree context"
```
