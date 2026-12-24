# AddMultimedia and DeleteMultimedia Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add `AddMultimedia(MultimediaRecord)` and `DeleteMultimedia(string)` to `GedcomTreeContext`.

**Architecture:** `AddMultimedia` follows `AddIndividual`: check, count the pointers, add to the list and the index. The model walk inside `XrefNumbers` moves to an abstract base class, `ModelWalker`, with one hook for an xref and one for a list of media links. `XrefNumbers` uses the first and a new `MediaLinkRemover` the second, so both see the same places.

**Tech Stack:** .NET 10, C# 14, xUnit, PublicAPI analyzers.

**Spec:** `docs/superpowers/specs/2026-12-24-gv21-multimedia-context-design.md`

## Global Constraints

- Work in a worktree on the branch `feature/multimedia-context`, cut from `main`. Do not push.
- Release build with 0 warnings and the full test suite passing before every commit.
- Conventional commits, ending with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.
- No reflection in `src`. No change under `Parsing` or `Writing`.
- No record data in messages; xrefs go through `Describe`.
- Every public member has XML docs and a line in `PublicAPI.Unshipped.txt`.
- Never put the path or the content of a private file in the repository.

## Review Focus

1. The photo is linked from a citation under a name, a note or another photo, not only from a person: no link is left (Task 2, `DeleteRemovesTheLinkFromEveryPlaceInTheModel`).
2. A person has several photos and one is deleted: the other links stay, in order, with their titles and crops (Task 2, `DeleteKeepsTheOtherLinks`).
3. A 5.5.1 link with a pointer and files of its own: the files are still there after the delete and after a save (Task 2, `DeleteKeepsTheFilesOfALink`).
4. Deleting with the xref of a person, or one that no record has: nothing changes, including links that dangle already (Task 2, `DeleteOfNoMultimediaRecordChangesNothing`).
5. A new photo after a delete must not get the old xref, also when the delete came before the first `NewXref` (Task 2, `NewXrefDoesNotReuseADeletedXref`).

---

### Task 1: `AddMultimedia`

**Files:**
- Modify: `src/Gedcom.Vector/GedcomTreeContext.cs`, `src/Gedcom.Vector/XrefNumbers.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/GedcomMultimediaContextTests.cs`

**Interfaces:**
- Consumes: `ThrowIfCannotAdd`, `_multimedia`, `_xrefsScanned` of the context; `TreeDocuments` of the tests.
- Produces:
  - `public void GedcomTreeContext.AddMultimedia(MultimediaRecord multimedia)`
  - `public void XrefNumbers.ScanMultimedia(MultimediaRecord? multimedia)`, the loop body that `Scan` has for multimedia records today

- [ ] **Step 1: Write the failing tests**

| Test | Asserts |
|---|---|
| `AddMultimediaIsFoundAtOnce` | the record is last in `Document.Multimedia`, and `GetMultimedia` returns the same object, without `Refresh` |
| `AddMultimediaServesLinksInEitherOrder` | a link added to a person before the record, and one to a family after it: `MediaFor` of both gives the record |
| `AddMultimediaChangesNoOtherRecord` | the individuals and families have no media links after it |
| `AddMultimediaCountsItsPointers` | after a first `NewXref<SourceRecord>()` gives `@S1@`, add a record with a citation of `@S5@`: the next is `@S6@` |
| `AddMultimediaThrowsForAnXrefInUse` | `ArgumentException` for the xref of an individual, a family, a source and a multimedia record; `Document.Multimedia` keeps its count |
| `AddMultimediaThrowsForAnUnusableXref` | `ArgumentException` for an empty xref and `@VOID@` |
| `AddMultimediaThrowsForNull` | `ArgumentNullException` with the parameter name `multimedia` |
| `AddMultimediaRoundTrips` | a theory over 5.5.1 and 7.0: a record with path and format (`jpg` in 5.5.1, `image/jpeg` in 7.0), linked from a person and from a birth; written and read again, both links and the file are there, and the read has no diagnostics |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedcomMultimediaContextTests`
Expected: does not compile, `AddMultimedia` not found.

- [ ] **Step 3: Implement `AddMultimedia`**

Null check, `ThrowIfCannotAdd`, count the pointers when the scan has run, add to `Document.Multimedia` and to `_multimedia`. The XML docs say that no link is added and how to add one, and that a record in the document can be edited in place without a call. Extend the class summary, which names only individuals and families. Add the line to `PublicAPI.Unshipped.txt`.

- [ ] **Step 4: Build, run the whole suite, commit**

Run: `dotnet build -c Release` then `dotnet test -c Release --no-build`
Expected: 0 warnings, 0 failed.

```bash
git add src tests
git commit -m "feat: add AddMultimedia to the tree context"
```

### Task 2: `DeleteMultimedia`, and the documentation of both

**Files:**
- Create: `src/Gedcom.Vector/ModelWalker.cs`, `src/Gedcom.Vector/MediaLinkRemover.cs`
- Modify: `src/Gedcom.Vector/XrefNumbers.cs`, `src/Gedcom.Vector/GedcomTreeContext.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`
- Modify: `README.md` (sample 2 and the text below it), `tests/Gedcom.Vector.Tests/ReadmeSamples/TreeContext.cs`, `docs/architecture.md`, `CHANGELOG.md`, `docs/release-notes/2.1.0.md`, `tests/Gedcom.Vector.AotSmoke/Program.cs`
- Test: `tests/Gedcom.Vector.Tests/GedcomMultimediaContextTests.cs`; `XrefNumbersTests.cs` stays as it is, and its reflection helpers move to a shared internal test class if both files need them

**Interfaces:**
- Consumes: `AddMultimedia` from Task 1; the static `Remove<T>(List<T>, string)` of the context, which returns the next record with the xref.
- Produces:
  - `internal abstract class ModelWalker` with `public void Walk(GedcomDocument document)`, `protected virtual void VisitXref(string? xref)` and `protected virtual void VisitMedia(List<MultimediaLink> links)`
  - `XrefNumbers : ModelWalker`, with its members as they are; `VisitXref` calls `Note`
  - `internal sealed class MediaLinkRemover(string xref) : ModelWalker`
  - `public bool GedcomTreeContext.DeleteMultimedia(string xref)`

- [ ] **Step 1: Move the walk to `ModelWalker`, with no change in behaviour**

`VisitMedia` is called with each list that exists, before its links are walked, and the walk takes its span after that call, because the visit can shorten the list.

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter "XrefNumbersTests|GedcomNewXrefTests"`
Expected: all pass, with no edit to those tests other than a moved helper.

- [ ] **Step 2: Write the failing tests**

| Test | Asserts |
|---|---|
| `DeleteRemovesTheRecordAndItsLinks` | true; `GetMultimedia` is null; not in `Document.Multimedia`; `MediaFor` of a person and a family is empty |
| `DeleteRemovesTheLinkFromEveryPlaceInTheModel` | a reflection walk like the one in `XrefNumbersTests`: at every `List<MultimediaLink>` property path it builds a document with the record and one link there, deletes, and asserts an empty list, with the path as the failure message. The walk must reach at least the four record types, the events and attributes of both individuals and families, and citations under a name, a note, an association, an ordinance and a multimedia record; assert these paths by name |
| `DeleteKeepsTheOtherLinks` | links to `@O1@`, `@O2@`, `@O1@`, `@O3@` on one person, with a title and a crop on the others: the objects for `@O2@` and `@O3@` stay, in that order |
| `DeleteKeepsTheFilesOfALink` | a 5.5.1 link with `MultimediaXref` and `Embedded`: the link stays with a null `MultimediaXref` and its files; written and read again as 5.5.1, the file path is there |
| `DeleteOfNoMultimediaRecordChangesNothing` | false for an unknown xref that a link names, and for the xref of an individual; the written text is unchanged |
| `DeleteLeavesPointersInExtensions` | an extension with a pointer to the record keeps its value |
| `DeleteWithADuplicateXref` | two records with `@O1@`: the first goes, `GetMultimedia` gives the second, and the links are gone |
| `DeletedRecordCanBeAddedAgain` | `AddMultimedia` with the same object works, and `MediaFor` of the person stays empty |
| `NewXrefDoesNotReuseADeletedXref` | a theory, `NewXref` called before the delete or not: `@O2@` deleted as the highest, then `NewXref<MultimediaRecord>()` gives `@O3@` or higher |
| `DeleteWorksOnAHalfBuiltDocument` | a null entry in a `Media` list, in `Events` and in a person's `Citations`: true, no exception |
| `DeleteCreatesNoLists` | `MediaOrNull`, `EventsOrNull` and `CitationsOrNull` of an empty individual stay null |
| `DeleteThrowsForNull` | `ArgumentNullException` with the parameter name `xref` |
| `DeleteRoundTrips` | a theory over 5.5.1 and 7.0: written and read again after the delete, no `OBJE` in the text and no diagnostics |

- [ ] **Step 3: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedcomMultimediaContextTests`
Expected: does not compile, `DeleteMultimedia` not found.

- [ ] **Step 4: Implement `MediaLinkRemover` and `DeleteMultimedia`**

The remover takes out of each list every link that names the xref. A link whose `Embedded` is not null stays and gets a null `MultimediaXref`. `DeleteMultimedia`: null check; false when `_multimedia` does not have the xref; `_xrefNumbers.Note(xref)` as in `DeleteIndividual`; remove the record; put the next one with the xref in the index, or take the xref out; walk the document. The XML docs state each rule of the design's `DeleteMultimedia` section.

- [ ] **Step 5: Run the tests and see them pass**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedcomMultimediaContextTests`
Expected: all pass. Then take the `VisitMedia` call for citations out of the walker, see the reflection test fail, and put it back.

- [ ] **Step 6: Documentation and the AOT smoke test**

- README sample 2: a photo with `NewXref<MultimediaRecord>()`, `AddMultimedia`, and a link on Alice. Below it, one sentence on linking an event in the same way, and one on `DeleteMultimedia`. Update the copy in `ReadmeSamples` to match.
- `docs/architecture.md`: both methods in Edits; `ModelWalker` in place of `XrefNumbers` as the class that walks the model.
- `CHANGELOG.md`, `[Unreleased]`, Added: one item for each.
- `docs/release-notes/2.1.0.md`: a section "Attaching photos and documents" with a short sample, what a delete removes and what it keeps, and that the library stores the path and not the file.
- AOT smoke: in `AddsPeople`, add a photo, link it, check `MediaFor`, delete it, and check that `Media` is empty.

- [ ] **Step 7: Measure**

On a quiet machine, in a scratch program outside the repository, median of 20, in one session: the first `NewXref` on `main` against this branch, and one `DeleteMultimedia` on this branch, for the benchmark file. If `NewXref` is more than 5% slower beyond the noise between two runs of the same code, report it before merging. Put the delete figure in the release notes section.

- [ ] **Step 8: Build, run the whole suite and the AOT comparison, commit**

Run: `dotnet build -c Release`, then `dotnet test -c Release --no-build`, then the repository's `Compare-AotJit.ps1` with `-Rid win-x64`
Expected: 0 warnings, 0 failed, all comparisons match.

```bash
git add src tests README.md CHANGELOG.md docs
git commit -m "feat: add DeleteMultimedia to the tree context"
```
