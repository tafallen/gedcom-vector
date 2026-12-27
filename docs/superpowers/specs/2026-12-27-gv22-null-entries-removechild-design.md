# Null entries in a save, and RemoveChild: design

Date: 2026-12-27. Status: approved 2026-12-27. Issues: [#25](https://github.com/tafallen/gedcom-vector/issues/25) (null entries) and [#24](https://github.com/tafallen/gedcom-vector/issues/24) (`RemoveChild`). Two separate changes for 2.2, in one document because both are small.

## Why

Applications built on this library edit documents in code. Two things get in their way:

- A null in a list of the model makes a save throw a `NullReferenceException` that says nothing about where the null is.
- `AddChild` has no reverse. The application must remove the reference from `Family.Children` and call `UpdateFamily`, which looks at every individual in the document.

## Goals

- A save treats a null entry the same way in every list, and its exception says which list and where.
- One call takes a child out of a family, with both links and the index, without looking at every individual.
- A document without null entries is written exactly as before, and no slower in a way that can be measured.

Non-goals: null entries in `GedcomTreeContext` (its constructor and `Refresh` throw a `NullReferenceException` for a null record; that is a separate change), checks when an entry is added to a list, removing a spouse from a family.

Anti-goal: a save that leaves something out without a word.

## Part 1: null entries (#25)

### What happens today

Measured on 027ad6c, by putting a null into each list of the model and saving in both versions:

- Most lists throw a `NullReferenceException`: at least 94 of the 153 places tried. So does a null in `GedcomStructure.Children`, inside an extension.
- Some lists throw in one version only, because the other one does not write them.
- `Individuals`, `Families`, `Sources`, `Repositories`, `Multimedia` and `Submitters` skip the null and save without a diagnostic. `SharedNotes` and `ExtensionRecords` throw.
- Lists of strings, such as `Contact.Phones`, skip it.

### Approaches

1. **Throw, from the writer as it goes through each list** (recommended; the maintainer chose to throw). Costs one comparison per entry and no second pass.
2. Throw, from a check of the whole model before the write. In 5.5.1 it would leave the output stream untouched, but every save would walk the document twice. A walk takes about 0.5 ms on the benchmark file, against about 4 ms for a write.
3. Skip null entries. No save fails, but a null that stands for a lost record goes unnoticed.

### The rule

- **A null entry in a list of model objects throws `InvalidOperationException`**, the type a write already uses for a structure that cannot be written. The lists are those of records, elements, extensions, extension records, `Header.Schema` tags and `GedcomStructure.Children`.
- **The message** names the list as `Type.Property`, its index, and the record's xref when there is one: `MultimediaRecord.Files has a null entry at index 1, in record @O1@.` For a null deep in an element, it also gives the tag path. It holds no other file content.
- **A null in a list of strings is still skipped.** A null string means "no value" everywhere in the model, and a null scalar writes nothing. An application that adds an empty phone field as null saves today, and keeps doing so.
- **Conversions and GEDZIP** follow the same rule, because they use the same writer. A conversion throws before anything is written.
- **A 5.5.1 write to a stream** can leave part of the file in it, as for any other structure that cannot be written. The documentation already says so.
- A list that the write never reaches is not checked: one in an element that is itself not written.

### What changes for existing code

A document with a null in `Individuals`, `Families`, `Sources`, `Repositories`, `Multimedia` or `Submitters`, which 2.1.0 saves without that entry, no longer saves. The lists are declared without null entries, so this is misuse that went unnoticed. The release notes say so.

### Tests that decide

- Reflection finds every list in the model. With a null in each, a save in each version that writes the list throws the new exception with the name of that list, and never a `NullReferenceException`. A list added to the model later cannot be missed.
- The same for a null after a valid entry, with the right index.
- A null in each list of strings gives the same text as no entry.
- Reading and writing the corpus gives the same bytes as before.
- The writing benchmarks, in the same session against `main`, are within the 2% rule.

## Part 2: `RemoveChild` (#24)

```csharp
public bool RemoveChild(Family family, Individual child);
```

### Approaches

1. **The mirror of `AddChild`: the same parameters and lookups, and a bool** (recommended). True when something was removed, as for the deletes.
2. The same, but throw when the individual is not a child of the family. It makes a repeated call an error, while `AddChild` can be repeated.
3. Two xref strings. Swapped strings would compile, which is why `AddChild` does not take them.

### Behaviour

- Both records are looked up by xref, and the records in the document are the ones changed.
- It removes every reference to the individual in `Family.Children`, every `FAMC` link of the individual to that family, and the child from the index.
- **What is on them goes too:** the `Phrase` of the reference, and the pedigree, status and notes of the link.
- It also removes a link that only one side has, such as a `FAMC` link to a family that does not name the individual.
- It returns false, with nothing changed, when neither side has a link.
- Both records stay in the document. So do the child's links to other families, a `FAMS` link to the same family, and other pointers to the family: the `FAMC` of a birth, an adoption or an LDS sealing. `DeleteFamily` leaves those as well. The documentation says so.
- The order of the other children stays. A list that a query returned earlier does not change.
- Only this child is taken out. Other direct edits to the family still need `UpdateFamily`, as with `AddChild`.
- It creates no list that was never used, and passes over null entries.
- Its time depends on the size of the family and on the child's links, not on the size of the document.
- Errors, before anything is changed: `ArgumentNullException`; `KeyNotFoundException` when the family or the individual is not in the document.

### Tests that decide

- `AddChild` and then `RemoveChild` gives the written text from before, in 5.5.1 and 7.0.
- `ChildrenOf` and `ParentsOf` no longer show the relationship, before and after `Refresh`, and still show those of other families.
- One-sided links, duplicate references and links, a reference added directly without `UpdateFamily`, and a child with 40 families.
- `RemoveChild` and then `AddChild` works, also for a child with many families, whose links the context keeps in a set.

## Constraints

- No file content in exception messages beyond an xref, which goes through the existing checks, and tags.
- Works under trimming and Native AOT, so no reflection in the library.
- Only an addition to the public API: `RemoveChild`.

## Left to the builder

How a list gets its name to the exception without reflection, and where the writer's loops share the check.

The exception documentation of `IGedcomExportWriter`, `GedcomVersionConverter` and `GedzipAdapter`, the README, `CHANGELOG.md`, the 2.2.0 release notes and the AOT self check are extended in the same changes.
