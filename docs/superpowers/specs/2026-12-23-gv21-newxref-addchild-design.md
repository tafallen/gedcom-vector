# NewXref and AddChild on the tree context: design

Date: 2026-12-23. Status: approved by the maintainer. Issues: #4 (an xref generator) and #3 (`AddChild`).

## Why

Users of applications built on this library add people, edit their records and attach documents and images. Today an application must make up a unique xref for each new record. To add a child it edits `Family.Children` and must remember `UpdateFamily`, which looks at every individual in the document.

## Goals

- One call returns an xref for a new record: unique in the document, valid in 5.5.1 and 7.0, and not one that a leftover pointer names.
- One call adds a child to a family, with both links and the index, without looking at every individual.
- Only additions to the public API, so that it fits 2.1.

Non-goals: `AddMultimedia` on the context (the likely next step), a place in birth order, xrefs in `GedcomBuilder`, a check for cycles in the tree.

Anti-goal: a new record that silently takes over the pointers of a deleted one.

## Approaches

1. **Both on `GedcomTreeContext`** (chosen). The context already indexes every xref and sees its own edits.
2. A separate generator class over a document. It works without a context, but does not see the context's edits.
3. `AddIndividual` and `AddFamily` fill in an empty xref. Shorter to call, but it hides mistakes that throw today.

## `NewXref`

```csharp
public string NewXref<TRecord>() where TRecord : GedcomRecord, new();
```

- The form is `@`, a letter, a number, `@`. Letters: `Individual` I, `Family` F, `MultimediaRecord` O, `SourceRecord` S, `RepositoryRecord` R, `SharedNoteRecord` N, `SubmitterRecord` U, `SubmissionRecord` S, a caller's own subclass X.
- The number is one above the highest that the letter has in the document, so the gaps that deleted records left are not refilled. It counts the xrefs of records and every pointer to a record, resolved or not, in the typed model and in extensions.
- A context never returns the same xref twice, whether or not the caller used it. `Refresh` does not change that.
- An xref counts only when it is exactly a capital letter and digits (leading zeros allowed). A number of more than 18 digits does not count, so a stray one cannot use up the range. Only a file that already has a number of eighteen nines, or one close to it, can lead to a longer one.
- A candidate that the index knows, as a record or as a member a family names, is passed over. A record given to `AddIndividual`, `AddFamily`, `UpdateIndividual` or `UpdateFamily` after the scan is counted with its pointers, and a deleted record keeps counting.
- The first call scans the document. `Refresh` makes the next call scan again. A record or pointer put directly into the document after the scan is not seen until `Refresh`, as for every other member of the context.
- It is an edit for the threading rule: not concurrent with queries or other edits.

The scan walks the typed model. The version converter has a scan of its own, but that one writes the document and reads it back, and it throws for a document that cannot be written yet. `NewXref` must work on a half-built document.

## `AddChild`

```csharp
public ChildFamilyLink AddChild(Family family, Individual child);
```

- Both records are looked up by xref, as in the queries, and the records in the document are the ones changed.
- It adds a reference at the end of `Family.Children`, a `FAMC` link to the individual, and the child to the index. It returns the `FAMC` link, so that the caller can set `Pedigree` or `Status`.
- What is there already is kept: a repeated call adds only what is missing and returns the first existing link.
- It takes in only this child. Other direct edits to the family still need `UpdateFamily`.
- Errors, all before anything is changed: `ArgumentNullException`; `KeyNotFoundException` when the family or the individual is not in the document; `ArgumentException` when the individual is the husband or wife of that family.

Two typed parameters rather than two xref strings, because swapped strings would compile.

## Constraints

- No file content in exception messages; an xref goes through `Describe`.
- Works under trimming and Native AOT, so no reflection in the library.
- No change to the read or write path.

## Left to the builder

The names of the internal types, and how the walk is split up. A test must fail when a pointer property is added to the model and the scan does not cover it.
