# Sources, repositories, shared notes and submitters on the tree context: design

Date: 2026-12-26. Status: waiting for the maintainer's approval. Issue: [#23](https://github.com/tafallen/gedcom-vector/issues/23). Follows `2026-12-24-gv21-multimedia-context-design.md`.

## Why

Users of applications built on this library attach documents to the people they edit, and cite those documents through sources. The context can add, find and delete individuals, families and multimedia records, but not the records that a citation needs. An application must edit the lists of `GedcomDocument` and call `Refresh`. When it removes a source that way, the citations stay and point to nothing in the written file.

## Goals

- One call each to find, add and delete a source, a repository, a shared note and a submitter.
- A delete leaves no pointer to the record in the typed model.
- An application can ask how much a delete would take away before it deletes.
- Only additions to the public API, so that it fits 2.2.

Non-goals: the submission record and extension records; a list of the places that cite a source; linking a record to its owner; merging two sources; deleting records that nothing links to.

Anti-goal: a delete that takes away something other than the record and the links to it.

## Approaches

A citation differs from a media link: it can hold a page, quoted text, a quality, notes and media, and a repository citation holds call numbers. The approaches differ in what a delete does with that.

1. **Remove the links with what is on them, and give a count to ask with** (chosen by the maintainer). Works like `DeleteMultimedia`. The cost: an application that does not ask for the count can lose research without a warning.
2. Refuse while the record is in use. Nothing is lost by accident, but the application must find every link itself, which is the problem to solve.
3. A choice on each delete (`onlyIfUnused`). Safe in one call, but it adds an option to four methods that the count mostly covers.

Turning a citation into an inline one to keep its content was ruled out: 7.0 has no citation without a source record, so the content would be lost on writing.

## API

```csharp
public SourceRecord? GetSource(string xref);
public RepositoryRecord? GetRepository(string xref);
public SharedNoteRecord? GetSharedNote(string xref);
public SubmitterRecord? GetSubmitter(string xref);

public void AddSource(SourceRecord source);
public void AddRepository(RepositoryRecord repository);
public void AddSharedNote(SharedNoteRecord sharedNote);
public void AddSubmitter(SubmitterRecord submitter);

public bool DeleteSource(string xref);
public bool DeleteRepository(string xref);
public bool DeleteSharedNote(string xref);
public bool DeleteSubmitter(string xref);

public int CountLinksTo(string xref);
```

### Get and add

As `GetMultimedia` and `AddMultimedia`: an indexed lookup; the record goes to the end of its list and is found at once; no link is added; its pointers count for `NewXref`. The errors are the same, and come before anything is changed: `ArgumentNullException`, and `ArgumentException` when the xref is empty or `@VOID@` or when a record of any type has it.

There are no `Update` methods. A record is edited in place, as long as its xref stays the same.

### Delete

Each removes the record and the links to it, wherever they are:

| Method | Removed |
|---|---|
| `DeleteSource` | Every `SourceCitation` that names it, with its page, texts, notes and media |
| `DeleteRepository` | Every `RepositoryCitation` that names it, with its call numbers and notes |
| `DeleteSharedNote` | Every `NoteStructure` that names it, and `Header.Note` when that names it |
| `DeleteSubmitter` | Its xref in `SubmitterXrefs` of individuals and families, and in `AncestorInterestXrefs` and `DescendantInterestXrefs`; `Header.SubmitterXref` and `SubmissionRecord.SubmitterXref` become null when they name it |

The rest is as in `DeleteMultimedia`:

- Other records stay, including those that only a removed citation pointed to.
- Pointers inside extensions stay.
- False, with nothing changed, when no record of that type has the xref.
- When another record of that type has the same xref, it takes the deleted one's place in lookups, without links.
- `NewXref` never gives the xref away afterwards.
- The deleted record itself is not changed. Adding it again does not bring its links back.
- The call looks at the whole document.

GEDCOM 5.5.1 requires a submitter in the header. After deleting the one it names, the application should set `Header.SubmitterXref` to another. The delete does not choose one. The documentation says so.

### `CountLinksTo`

Gives the number of pointers in the document that name the xref, for a record of any type. For a source, a repository, a shared note, a submitter or a multimedia record, that is how many links its delete takes away or clears.

- Pointers inside extensions are not counted, because a delete leaves them.
- For an individual or a family it also counts pointers that their delete leaves in place, such as associations. The documentation says so.
- It counts pointers by xref only, so links to an xref that no record has are counted too. `@VOID@` gives 0.
- A citation inside another removed citation counts as one of its own.
- It looks at the whole document at each call, and changes nothing.
- Error: `ArgumentNullException`.

## Constraints

- No file content in exception messages; an xref goes through `Describe`.
- Works under trimming and Native AOT, so no reflection in the library.
- No change to the read or write path. `NewXref`, `Refresh` and `DeleteMultimedia` do not get slower in a way that can be measured.
- A document that is not complete, with null entries in its lists, does not make a delete or the count throw where `NewXref` does not.
- A delete or a count does not create lists that were never used.

## Tests that decide

- Reflection finds every place in the model that can hold a link to each of the four types. The test puts a link in each one, and fails when the delete leaves one behind or the count misses one, so a place added to the model later cannot be missed.
- Links to other records, and their order, stay as they were.
- The count before a delete equals the number of links that the delete removed, also with citations inside notes inside citations.
- A tree with each record added, and one with each deleted, are written and read back in 5.5.1 and 7.0 without a new diagnostic. The case of the 5.5.1 header submitter sets another one.
- `MediaFor` gives the media of an added source and submitter.

## Left to the builder

How the walk is shared. `ModelWalker` already visits every pointer, so the deletes and the count should extend it rather than walk the model a second time.

A `NoteStructure` built in code with both a pointer and a text, or a `SourceCitation` with both a pointer and an inline description, is written as a pointer only, so it counts as a link and is removed.

The README sample, `docs/architecture.md`, `CHANGELOG.md`, the 2.2.0 release notes and the AOT self check are extended in the same change.
