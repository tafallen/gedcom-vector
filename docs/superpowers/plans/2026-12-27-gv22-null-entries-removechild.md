# Null Entries in a Save, and RemoveChild Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A null entry in a list of model objects makes a save throw an exception that says where it is, and `GedcomTreeContext.RemoveChild` undoes `AddChild`.

**Architecture:** One helper, `WriteContext.Entry`, reads an entry of a list or throws. Every loop of the writer that goes through a list of the model uses it, and gives it the object that holds the list and `nameof` the property; the name is put together only when it throws. `RemoveChild` uses the nodes and the lookups of `AddChild`.

**Tech Stack:** .NET 10, C# 14, xUnit, BenchmarkDotNet, PublicAPI analyzers.

**Spec:** `docs/superpowers/specs/2026-12-27-gv22-null-entries-removechild-design.md`

## Global Constraints

- Work in the worktree `C:\repos\gedcom-vector-nulls` on the branch `feature/null-entries`, cut from local `main`. Do not push.
- Release build with 0 warnings and the full test suite passing before every commit.
- Conventional commits, ending with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.
- No reflection in `src` beyond `GetType().Name`, which the writer uses already.
- No file content in messages beyond an xref through `DiagnosticArguments.SafeXref` or `Describe`, and tags through `SafeTag`.
- A null in a list of strings is still skipped: `Texts` and `Pointers` do not change.
- The only addition to the public API is `RemoveChild`.
- No gated benchmark row more than 2% slower.
- Never put the path or the content of a private file in the repository.

## Review Focus

1. A null in a list that only the other version has, such as `Header.Schema` in a 5.5.1 save: the probe reaches it, so it throws the new exception too, not a `NullReferenceException` (Task 1, `EveryListNamesItsNullEntry`).
2. A kept `HEAD` with an xref, and a null in `Individuals`: the message must not name the header's xref as the record (Task 1, `ANullRecordNamesNoRecord`).
3. A null child in an extension that also has a `PointerFlagOnText` line before it: the path finder walks past the null (Task 1, `ANullInAnExtensionNamesItsPath`).
4. A `FAMC` link added directly to a person with many families, after the context made its set of link xrefs: `RemoveChild` still removes it, because it looks at the list and not at the set (Task 2, `RemoveChildFindsALinkAddedDirectly`).
5. The reference and the link were both removed directly, and the index still has the child: `RemoveChild` takes it out of the index and returns true. False always means that nothing changed (Task 2, `RemoveChildClearsAStaleIndex`).

---

### Task 1: Null entries throw with their place

**Files:**
- Modify: `src/Gedcom.Vector/Writing/WriteContext.cs`, `WriteScope.cs`, `GedcomDocumentWriter.cs`, `GedcomLineWriter.cs` (all in `Writing`); `src/Gedcom.Vector/Model/StructurePathFinder.cs`; in `src/Gedcom.Vector/Parsing/Mapping/`: `StructureMap.cs`, `EventMaps.cs`, `FamilyMaps.cs`, `IndividualMaps.cs`, `LdsMaps.cs`, `MultimediaMaps.cs`, `NoteCitationMediaMaps.cs`, `PlaceMaps.cs`, `RecordMaps.cs`, `SharedNoteMaps.cs`, `SourceMaps.cs`, `HeaderMaps.cs`
- Test: create `tests/Gedcom.Vector.Tests/Writing/NullEntryTests.cs`; modify `Writing/ListOrderTests.cs`, `Writing/WriteOrderTests.cs`, `Gedzip/GedzipPackingTests.cs`

**Interfaces:**
- Consumes: `BuildPath`, `_recordXref`, `_path` of `WriteContext`; `StructurePathFinder`; `ModelReflection.Build`, `ElementType`, `IsModelClass` of the tests.
- Produces:
  - `internal T WriteContext.Entry<T>(List<T> list, int index, object owner, string member) where T : class`
  - `WriteScope.Elements<TElement>(List<TElement>? elements, object owner, string member, StructureMap<TElement> map)`, the overload with `value` and `isPointer` after `map`, and `Records<TRecord>(List<TRecord>? records, object owner, string member, StructureMap<TRecord> map, Func<TRecord, string?>? value = null)`
  - `internal void WriteContext.EnqueueExtensions(GedcomElement element, int level)` and `EnqueueExtensionRecords(GedcomDocument document)`, in place of the lists they take today

- [ ] **Step 1: Write the failing tests**

`EveryListNamesItsNullEntry` walks the model as `GedcomLinkCountTests.CountFindsEveryPointerOfTheModel` does (at most two of one type on a path, `Diagnostics` left out). For each `List<T>` property whose `T` is a class other than `string`, `GedcomExtension` and `ExtensionRecord` included, each path and each version, it builds the document three times with `Build(path)` and `SourceVersion` set:

1. as it is: the text and the diagnostics;
2. with `null` in the list;
3. with a valid entry and then `null`.

The rules it asserts, collecting the failures by path name:

- Saves 2 and 3 either succeed or throw `InvalidOperationException` with a message that starts with `{owner.GetType().Name}.{property.Name} has a null entry at index {0 or 1}`. Nothing else.
- When a save succeeds, the list was not reached: the same document with only the valid entry gives the text and the diagnostics of save 1.
- Every property throws on at least one path in at least one version. The set of properties found has at least 71 members, which is every such list but `GedcomStructure.Children` (it has its own test).

The valid entry is `Activator.CreateInstance`; for `Header.Schema` it is `new SchemaTag("_X", "https://example.com/x")`, and an extension or extension record gets a `GedcomStructure { Tag = "_X" }` as its `Structure`.

The other tests:

| Test | Asserts |
|---|---|
| `TheMessageNamesTheRecord` | the whole message: `MultimediaRecord.Files has a null entry at index 1, in record @O1@.` |
| `TheMessageNamesThePathOfADeepElement` | a null note on a citation of a birth of `@I1@`: `SourceCitation.Notes has a null entry at index 0, under INDI.BIRT.SOUR in record @I1@.` |
| `ANullRecordNamesNoRecord` | for each of the seven record lists and `ExtensionRecords`: `GedcomDocument.Individuals has a null entry at index 1.` and so on, also with a `HEAD` with the xref `@H1@` in `ExtensionRecords` |
| `ANullInAnExtensionNamesItsPath` | both versions, `_X` with a child `_Y` that has a null child at index 1, and a pointer flag on text in a line before it: the message starts with `An extension under INDI in record @I1@ cannot be written.` and holds `GedcomStructure.Children has a null entry at index 1, at _X._Y.` Also for an extension record at level 0, and `GedcomStructure.ToGedcomText` with the second half alone |
| `ANullStringIsSkipped` | reflection over every `List<string>` property and path: the text with a null equals the text without, in both versions |
| `AConversionThrowsBeforeItWrites` | each direction, to a `MemoryStream`: the same exception, `Length` is 0; the same from `GedcomVersionConverter.Convert` |
| `A70WriteLeavesTheStreamEmpty` | a null in 7.0: the stream's `Length` is 0 |
| `GedzipThrowsToo` | `CreateGedzip` and `CreateGedzipWithMedia` with the real writer, a null in `MultimediaRecord.Files` |

Change the existing tests: `ListOrderTests.ANullRecordIsSkipped` becomes `ANullRecordThrows` (index 1 of `GedcomDocument.Individuals`); the comment in `GedzipPackingTests.NullEntriesDoNotThrow` says that the real writer throws for null entries. `WriteOrderTests` gets the new arguments in Step 3.

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter "FullyQualifiedName~NullEntryTests|FullyQualifiedName~ListOrderTests"`
Expected: FAIL with `NullReferenceException` where the new exception is expected, and `ANullRecordThrows` with "No exception was thrown". `ANullStringIsSkipped` passes: it holds behaviour that must not change.

- [ ] **Step 3: Write the helper and use it**

In `WriteContext`:

```csharp
internal T Entry<T>(List<T> list, int index, object owner, string member)
    where T : class => list[index] ?? throw NullEntry(owner, member, index);
```

`NullEntry` is a private method that is not inlined and returns the exception. It builds the message:

- **The type** is `owner.GetType().Name`. When the owner is an `IEventDetailOwner` and the member is not `Extensions`, the list is on its `Detail`, so the type is `EventDetail`.
- **The place** is left out when the owner is the document. Otherwise ` under {BuildPath(null)}` when the path has more than one tag, and ` in record {_recordXref}` when there is one, with a comma before the first of them.

Then the callers:

- `Elements` and `Records` call `Entry` once per entry, before the `value` lambda. Their call sites pass the object that has the property and `nameof`, such as `scope.Elements(multimedia.FilesOrNull, multimedia, nameof(MultimediaRecord.Files), ...)`. For embedded files the owner is `link.Embedded`; pass `(object?)link.Embedded ?? link`, since the list is null when there is none.
- Each loop that ends in `ListElement` reads its entry with `scope.Context.Entry(...)`. These are the ones in `EventMaps`, `FamilyMaps`, `IndividualMaps`, `LdsMaps`, `NoteCitationMediaMaps`, `PlaceMaps`, `RecordMaps` and `SourceMaps`. `ListElement` itself does not change.
- `EventMaps.CheckKinds`, `FamilyMaps.CheckKinds` and the two checks in `LdsMaps` run before the rules, so their loops become `for` loops with `Entry`. The checks in `LdsMaps` take the owner instead of the list.
- `HeaderMaps.WriteSchema` checks every entry of `Schema` first, before `IsDeclared` reads them.
- `EnqueueExtensions`, `EnqueueExtensionRecords` and `GedcomDocumentWriter.FindKeptHeaderAndTrailer` read through `Entry`.
- `GedcomLineWriter.WriteStructure` throws where it pushes the children: `"GedcomStructure.Children has a null entry at index " + i + ", at " + path + "."`, with the path from a new `StructurePathFinder`. `WriteExtension` puts the place before it, as it does today.
- `WriteContext.PushChildren` and `StructurePathFinder.Find` pass over null children, so that the line writer is the one that reports them.

After this, `git grep -nE "foreach|\[i\]" src/Gedcom.Vector/Writing src/Gedcom.Vector/Parsing/Mapping` shows no loop of a write over model objects without `Entry`.

- [ ] **Step 4: Run the tests to see them pass**

Run: as in Step 2.
Expected: PASS, with the hashes in `ListOrderTests` unchanged: they pin the output of the corpus in both versions. Then take `Entry` out of one loop (`PlaceMaps.WriteVariants`), see `EveryListNamesItsNullEntry` fail, and put it back.

- [ ] **Step 5: Exception documentation**

Add to each `InvalidOperationException` text of `IGedcomExportWriter` (5), `GedzipAdapter` (2), `GedcomVersionConverter.Convert` and `GedcomDocumentWriter` (2): `or a list of the document has a null entry (lists of strings may have them)`. Add to that of `GedcomStructure.ToGedcomText`: `or <see cref="Children"/> has a null entry`.

- [ ] **Step 6: Build, run the whole suite, commit**

Run: `dotnet build -c Release`, then the four parts of the suite side by side (`.Corpus.|.Conversion.`, `.Writing.|.Mapping.`, `.Parsing.|.Gedzip.`, and the rest).
Expected: 0 warnings, 0 failed.

```bash
git add src tests
git commit -m "fix: say which list has a null entry when a save cannot write it"
```

- [ ] **Step 7: Measure**

On a quiet machine, one session, two runs of each side in turn, `main` against this commit, lower means:

Run: `pwsh -Command "& ./tools/Run-Benchmarks.ps1 -Filter '*MeasureWritingDocument','*MeasureConvertingDocument','*MeasureRoundTrip','*WriteStage*' -NoHistory"`
Expected: no row more than 2% slower, and the same allocation. When one is slower, find the cause before going on. When the machine is not quiet, say that it was not measured.

### Task 2: `RemoveChild`

**Files:**
- Modify: `src/Gedcom.Vector/GedcomTreeContext.cs` (after `AddChild`), `src/Gedcom.Vector/PublicAPI.Unshipped.txt`
- Test: create `tests/Gedcom.Vector.Tests/GedcomRemoveChildTests.cs`

**Interfaces:**
- Consumes: `IsUsable`, `FindPerson`, `Describe`, `_families`, `FamilyNode.ChildNodes`, `PersonNode.AsChild`, `PersonNode.ChildLinks` of the context; `TreeDocuments` of the tests; nothing from Task 1.
- Produces: `public bool RemoveChild(Family family, Individual child)`

- [ ] **Step 1: Write the failing tests**

The document is that of `GedcomAddChildTests.Couple()`: `@I1@` and `@I2@` with the family `@F1@`, and `@I3@` to `@I5@` with no family.

| Test | Asserts |
|---|---|
| `RemoveChildUndoesAddChild` | 5.5.1 and 7.0: the text after `AddChild` and `RemoveChild` equals the text from before; returns true |
| `RemoveChildIsSeenAtOnce` | `ChildrenOf` both parents and `ParentsOf` the child are empty, before and after `Refresh`; the other children keep their order |
| `RemoveChildTwiceReturnsFalse` | the second call returns false and the text is the same |
| `RemoveChildOfAStrangerCreatesNoList` | false; `ChildrenOrNull` and `ChildOfFamiliesOrNull` are still null |
| `RemoveChildRemovesAOneSidedLink` | theory: only the reference, or only the `FAMC` link; true, and it is gone |
| `RemoveChildRemovesEveryRepeat` | two references and two links to `@F1@`, null entries between them: no link is left, the null entries stay |
| `RemoveChildTakesWhatIsOnTheLinks` | a phrase on the reference, a pedigree, status and note on the link: the text holds none of them |
| `RemoveChildFindsAReferenceAddedDirectly` | a reference added to `Children` without `UpdateFamily` is removed |
| `RemoveChildFindsALinkAddedDirectly` | a person with 20 families, `AddChild` to one so that the set of links exists, then a link to `@F1@` put in the list directly: removed |
| `RemoveChildClearsAStaleIndex` | the reference and the link removed directly: returns true, `ChildrenOf` is empty, the next call returns false |
| `RemoveChildKeepsTheOtherFamilies` | a child of 40 families: 39 are left in `ParentsOf` and in the list, in order; `AddChild` afterwards gives one link |
| `RemoveChildLeavesOtherPointers` | the `FAMC` of a birth, an adoption and an LDS child sealing, and a `FAMS` link to the same family, stay |
| `RemoveChildUsesTheRecordsInTheDocument` | called with new objects that have only the xrefs |
| `AListReturnedBeforeRemoveChildDoesNotChange` | the list from `ChildrenOf` still has the child |
| `RemoveChildThrowsWhenAFamilyOrPersonIsMissing` | `KeyNotFoundException` for an unknown family, an unknown individual, an empty xref, and an individual that only a family names; nothing changes |
| `RemoveChildThrowsForNull` | `ArgumentNullException` with the parameter's name |

- [ ] **Step 2: Run them to see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter "FullyQualifiedName~GedcomRemoveChildTests"`
Expected: the build fails because `RemoveChild` does not exist.

- [ ] **Step 3: Implement `RemoveChild`**

The lookups and their exceptions are those of `AddChild`, without the check for a spouse: a malformed file can name a spouse as a child as well, and this takes that out. Then, each step counting towards the result:

1. `RemoveAll` on `record.ChildrenOrNull` for the child's xref.
2. `RemoveAll` on `individual.ChildOfFamiliesOrNull` for the family's xref, and the xref out of `person.ChildLinks`. Do not use `RemoveLinks`: it trusts the set, which does not know a link added directly.
3. When `person.AsChild` contains the node: take it out, and give `node.ChildNodes` a new array without the person.

The XML documentation says what is removed with the links, that both records stay, which pointers stay, when it returns false, and that other direct changes to the family still need `UpdateFamily`. Add the line to `PublicAPI.Unshipped.txt`.

- [ ] **Step 4: Run the tests to see them pass**

Run: as in Step 2, with `|FullyQualifiedName~GedcomAddChildTests|FullyQualifiedName~GedcomMutableContextTests` added to the filter.
Expected: PASS.

- [ ] **Step 5: Build, run the whole suite, commit**

Run: as in Task 1, Step 6.

```bash
git add src tests
git commit -m "feat: add GedcomTreeContext.RemoveChild"
```

### Task 3: Documentation, AOT and the last checks

**Files:**
- Modify: `README.md` (the text below the tree context sample), `docs/architecture.md`, `CHANGELOG.md`, `docs/release-notes/2.2.0.md`, `tests/Gedcom.Vector.AotSmoke/Program.cs`

- [ ] **Step 1: Write the documentation**

- `README.md`: `RemoveChild` after `AddChild`: it takes the links on both sides, with the pedigree and notes on them, and both people stay.
- `docs/architecture.md`: `RemoveChild` under Edits; in the writer section, next to the level 100 rule, that `WriteContext.Entry` refuses a null entry and that a new loop over a list of the model must use it.
- `CHANGELOG.md`, `[Unreleased]`: under Added, `RemoveChild` (#24). A new heading Changed: a save with a null entry in a list throws `InvalidOperationException` with its place (#25), and one in the six record lists, which was left out silently, throws too.
- `docs/release-notes/2.2.0.md`: a section "Removing a child from a family" with a two-line sample, what goes and what stays; and a section "Null entries in lists" with an example message, **the six record lists that saved before**, that lists of strings still skip a null, and that a 5.5.1 write to a stream can leave part of the file.

- [ ] **Step 2: AOT smoke test**

In `AddsPeople`, after the check of `AddChild`: `RemoveChild` returns true, `ChildrenOf(parent)` is empty, and a second call returns false; then `AddChild` again, so that the rest of the method is unchanged. A new `static bool NamesANullEntry()`, reported in the same way as `AddsPeople`: a `MultimediaRecord` `@O1@` with a null in `Files` gives the exact message of Task 1. This proves that the type name survives trimming.

- [ ] **Step 3: Check everything, commit**

Run: the build and the suite as in Task 1, Step 6, then `pwsh tools/Compare-AotJit.ps1 -Rid win-x64`
Expected: 0 warnings, 0 failed, all comparisons match, no IL warnings.

```bash
git add README.md CHANGELOG.md docs tests
git commit -m "docs: describe RemoveChild and null entries in a save"
```
