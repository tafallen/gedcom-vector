# AddMultimedia and DeleteMultimedia on the tree context: design

Date: 2026-12-24. Status: approved by the maintainer. Follows `2026-12-23-gv21-newxref-addchild-design.md`, which named this as the likely next step.

## Why

Users of applications built on this library attach documents and images to the people they edit. Today an application adds the record to `Document.Multimedia` and must then call `Refresh`, which indexes the whole tree again. To remove one it must find every link itself, on records, events and citations; a link it misses points to nothing.

## Goals

- One call adds a multimedia record, which queries see at once.
- One call removes a multimedia record and every link to it, wherever it is.
- Only additions to the public API, so that it fits 2.1.

Non-goals: packing media files into GEDZIP (#5), reading or checking the file itself, working out the format from a file name, adding the other record types, deleting records that nothing links to.

Anti-goal: a delete that takes away something other than the record and the links to it.

## Approaches

1. **Follow `AddIndividual` and `DeleteIndividual`** (chosen by the maintainer). Two methods. The caller adds the link itself, in the same way for a person, a family, a source, a submitter, an event and a citation. The cost: a caller can forget the link.
2. One call that adds the record and the link. Shorter for the common case, but it needs an overload or a new public interface for each kind of owner, and another method to link a record that exists. It can be added on top of 1 later.
3. A general method for any record. Wider than the need, and unlike the methods that are there.

Also decided by the maintainer: delete is part of this, not only add.

## `AddMultimedia`

```csharp
public void AddMultimedia(MultimediaRecord multimedia);
```

- Adds the record to the end of `Document.Multimedia` and to the index. `GetMultimedia` finds it at once, and so does `MediaFor` for links that already name it, so the record and its links can be added in either order.
- No link is added and no other record is changed.
- Its pointers count for `NewXref`, as for `AddIndividual`.
- Errors, before anything is changed: `ArgumentNullException`; `ArgumentException` when the xref is empty or `@VOID@`, or when a record of any type has it.

## `DeleteMultimedia`

```csharp
public bool DeleteMultimedia(string xref);
```

- Removes the record and every `MultimediaLink` that names it: on individuals, families, sources and submitters, on their events and attributes, and on every source citation at any depth, including those under names, notes, associations, ordinances and other multimedia records.
- A 5.5.1 link can hold files of its own beside the pointer (`MultimediaLink.Embedded`). Such a link stays and only loses its pointer, because the files are not the record's.
- Pointers inside extensions stay, as they do in the other delete methods, because the library does not know what they mean.
- Returns false, with nothing changed, when no multimedia record has the xref. Links that name it then stay.
- When another multimedia record has the same xref, it takes the deleted one's place in lookups, without links, as in `DeleteIndividual`.
- `NewXref` never gives the xref away afterwards.
- The deleted record itself is not changed. Adding it again does not bring its links back.
- It looks at the whole document, so it costs about as much as the first `NewXref`.
- Error: `ArgumentNullException`.

There is no `UpdateMultimedia`. A record can be edited in place, and nothing in the index depends on its content. The documentation says so.

## Constraints

- No file content in exception messages; an xref goes through `Describe`.
- Works under trimming and Native AOT, so no reflection in the library.
- No change to the read or write path, and `NewXref` does not get slower in a way that can be measured.
- A document that is not complete, with null entries in its lists, does not make the delete throw where `NewXref` does not.
- The delete does not create lists that were never used.

## Tests that decide

- Reflection finds every place in the model that can hold a `MultimediaLink`. The test puts a link in each one and fails when the delete leaves one behind, so a place added to the model later cannot be missed.
- Links to other records, and their order, stay as they were.
- A tree with an added photo, and one with a deleted photo, are written and read back in 5.5.1 and 7.0 without a new diagnostic.

## Left to the builder

How the delete walks the model. `XrefNumbers` already visits every media link, so sharing that walk is better than a second copy that could drift from it.

The README sample, `docs/architecture.md`, `CHANGELOG.md`, the 2.1.0 release notes and the AOT self check are extended in the same change.
