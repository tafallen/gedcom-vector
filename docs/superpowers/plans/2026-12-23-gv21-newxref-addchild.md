# NewXref and AddChild Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add `NewXref<TRecord>()` and `AddChild(Family, Individual)` to `GedcomTreeContext`.

**Architecture:** An internal `XrefNumbers` holds the highest number per letter and walks the typed model to find it. The context owns one, scans on the first `NewXref` after construction or `Refresh`, and passes over xrefs its index knows. `AddChild` changes the one family node and person node involved, not the whole index.

**Tech Stack:** .NET 10, C# 14, xUnit, PublicAPI analyzers.

**Spec:** `docs/superpowers/specs/2026-12-23-gv21-newxref-addchild-design.md` (issues #3 and #4)

## Global Constraints

- Work in a worktree on the branch `feature/newxref-addchild`, cut from `main`. Do not push.
- Release build with 0 warnings and the full test suite passing before every commit.
- Conventional commits, ending with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.
- No reflection in `src`. No change under `Parsing` or `Writing`.
- No record data in messages; xrefs go through `Describe`.
- Every public member has XML docs and a line in `PublicAPI.Unshipped.txt`.
- Never put the path or the content of a private file in the repository.

## Review Focus

1. A person is deleted while an association still points to them, and the file is saved and read again: the new person must not get that xref (Task 1, `NewXrefPassesOverALeftoverPointer`).
2. A document that cannot be written yet, such as one with a record without an xref: `NewXref` must not throw (Task 1, `NewXrefWorksOnAHalfBuiltDocument`).
3. Vendor xrefs such as `@I0005@`, `@i7@`, `@I312345678901@` or 20 digits: no exception and no collision (Task 1, the theory).
4. A family edited in place before `AddChild`: the child is not listed twice (Task 2, `AddChildDoesNotRepeatAReferenceAddedDirectly`).
5. A failed `AddChild` leaves the document as it was (Task 2, the error tests).

---

### Task 1: `NewXref`

**Files:**
- Create: `src/Gedcom.Vector/XrefNumbers.cs`
- Modify: `src/Gedcom.Vector/GedcomTreeContext.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/XrefNumbersTests.cs`, `tests/Gedcom.Vector.Tests/GedcomNewXrefTests.cs`

**Interfaces:**
- Consumes: `FindRecord(string)`, `FindPerson(string?)` and `Refresh()` of the context; the `XOrNull` members of the model, so that the scan creates no lists.
- Produces:
  - `internal sealed class XrefNumbers` with `void Scan(GedcomDocument document)`, `void Note(string? xref)`, `long Highest(char letter)` and `string Next(char letter)`
  - `public string GedcomTreeContext.NewXref<TRecord>() where TRecord : GedcomRecord, new()`

- [ ] **Step 1: Write the failing tests for `XrefNumbers`**

```csharp
[Theory]
[InlineData("@I7@", 7)]
[InlineData("@I0005@", 5)]
[InlineData("@I312345678901@", 312345678901)]
[InlineData("@I999999999999999999@", 999999999999999999)]
[InlineData("@I9999999999999999999@", 0)] // 19 digits: does not count
[InlineData("@i7@", 0)]
[InlineData("@I@", 0)]
[InlineData("@I7A@", 0)]
[InlineData("@I 7@", 0)]
[InlineData("@VOID@", 0)]
[InlineData("I7", 0)]
[InlineData("", 0)]
[InlineData(null, 0)]
public void NoteCountsOnlyALetterAndDigits(string? xref, long expected)
{
    var numbers = new XrefNumbers();
    numbers.Note(xref);
    Assert.Equal(expected, numbers.Highest('I'));
}
```

`ScanFindsEveryPointerOfTheModel`: a reflection walk in the test, starting at `typeof(GedcomDocument)`. It follows the public instance properties whose type, or `List<T>` element type, is a class in `Gedcom.Vector.Model`, and skips `Diagnostics`. A type already on the current path is entered once more and then not again, so `Notes` under `Citations` under `Notes` is reached. At every `string` property named `Xref` or ending in `Xref`, and every `List<string>` ending in `Xrefs`, it builds a fresh document with only the objects on that path, sets the property to `@I77@`, scans, and asserts `Highest('I') == 77` with the property path as the failure message. `GedcomStructure` is not entered by reflection. It gets these cases by hand, each in `ExtensionRecords` and in the `Extensions` of an individual: its `Xref`; a `Value` with `ValueIsPointer`; the same two on a child; a `Value` of `@I77@` without `ValueIsPointer`, which does not count. Assert that the walk visited more than 40 property paths, so that it cannot pass by visiting none.

`ScanWalksADeepExtension`: 200,000 nested `GedcomStructure`s with `Xref = "@I77@"` on the last one; no stack overflow and `Highest('I') == 77`.

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter XrefNumbersTests`
Expected: does not compile, `XrefNumbers` not found.

- [ ] **Step 3: Implement `XrefNumbers`**

A `long[26]` of the highest number per letter. `Note` raises the entry and never lowers it, so a second `Scan` keeps what was handed out. `Next` returns `@{letter}{++highest}@` with the invariant culture. `Scan` walks the typed model with one method per element type that has a pointer or an owner of one below it, shared helpers for `INoteOwner`, `ICitationOwner`, `IMediaOwner` and `IEventDetailOwner`, and the `Extensions` of every `GedcomElement` it meets. That includes elements with no pointer of their own, such as `Address` and `Crop`. `GedcomStructure` trees are walked with an explicit stack. A null element in a list is skipped. Add extension cases for such leaf elements to the reflection test: at every `GedcomElement` path, one extension with `Xref = "@I77@"`.

- [ ] **Step 4: Run the tests and see them pass**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter XrefNumbersTests`
Expected: all pass.

- [ ] **Step 5: Write the failing tests for `NewXref`** in `GedcomNewXrefTests.cs`

| Test | Asserts |
|---|---|
| `NewXrefIsOneAboveTheHighest` | individuals `@I1@`, `@I2@`, `@I9@`: `@I10@`, then `@I11@` |
| `NewXrefStartsAtOneInAnEmptyDocument` | one theory row per record type: `@I1@`, `@F1@`, `@O1@`, `@S1@`, `@R1@`, `@N1@`, `@U1@`, and `@S1@` for `SubmissionRecord`; `@X1@` for a subclass in the test |
| `NewXrefIsValidInBothVersions` | every value above passes `GedcomValueCodec.IsRecordXref70` and `GedcomBuilder(Gedcom551).AddIndividual` |
| `NewXrefPassesOverALeftoverPointer` | `@I1@` has an association to `@I2@`, the highest; `DeleteIndividual("@I2@")`; write, read again, new context: `@I3@` |
| `NewXrefIsNotGivenTwiceAfterRefresh` | `NewXref`, `Refresh`, `NewXref`: `@I1@`, `@I2@`, with nothing added |
| `NewXrefPassesOverARecordAddedThroughTheContext` | `NewXref` gives `@I1@`; `AddIndividual("@I2@")`; `NewXref` gives `@I3@` |
| `NewXrefPassesOverAMemberAFamilyNames` | `NewXref` gives `@I1@`; `AddFamily` with the child `@I2@`, not in the document; `NewXref` gives `@I3@` |
| `NewXrefSeesDirectAddsAfterRefresh` | after a first call, `Document.Multimedia.Add` with `@O5@` and `Refresh`: `@O6@` |
| `NewXrefWorksOnAHalfBuiltDocument` | an individual with an empty xref and a null entry in a family's `Children`: `@I1@`, no exception |
| `NewXrefStaysLinear` | 60,000 times `AddIndividual(new Individual { Xref = tree.NewXref<Individual>() })` in under 3000 ms, all xrefs distinct |

- [ ] **Step 6: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedcomNewXrefTests`
Expected: does not compile, `NewXref` not found.

- [ ] **Step 7: Implement `NewXref<TRecord>()` in `GedcomTreeContext`**

A field for the `XrefNumbers` and a flag that `Refresh` clears; scan when the flag is clear. Take `Next(letter)` until neither `FindRecord` nor `_people` knows the xref. `FindRecord` alone misses a member that only a family names. The letter comes from `typeof(TRecord)` comparisons. The XML docs state the rule for the number, that an xref is never given twice, that the first call after `Refresh` scans the document, and that direct changes need `Refresh`. Add "or with `NewXref`" to the threading sentence of the class remarks, and the line to `PublicAPI.Unshipped.txt`.

- [ ] **Step 8: Build, run the whole suite, commit**

Run: `dotnet build -c Release` then `dotnet test -c Release --no-build`
Expected: 0 warnings, 0 failed.

```bash
git add src tests
git commit -m "feat: add NewXref to the tree context"
```

### Task 2: `AddChild`, and the documentation of both

**Files:**
- Modify: `src/Gedcom.Vector/GedcomTreeContext.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`
- Modify: `README.md` (the context sample and the text below it), the matching file in `tests/Gedcom.Vector.Tests/ReadmeSamples`, `docs/architecture.md` (the context's Edits item), `CHANGELOG.md`, `docs/release-notes/2.1.0.md`, `tests/Gedcom.Vector.AotSmoke/Program.cs`
- Test: `tests/Gedcom.Vector.Tests/GedcomAddChildTests.cs`

**Interfaces:**
- Consumes: `NewXref<TRecord>()` from Task 1; `HasLink`, `AddMissingChildLink`, `FamilyNode.ChildNodes` and `PersonNode.AsChild`.
- Produces: `public ChildFamilyLink GedcomTreeContext.AddChild(Family family, Individual child)`

- [ ] **Step 1: Write the failing tests**

| Test | Asserts |
|---|---|
| `AddChildLinksBothWays` | `Children` ends with the child; one `FAMC` link, which is the returned object; `ChildrenOf` of both parents and `ParentsOf` show it |
| `AddChildKeepsTheOrderOfTheChildren` | three calls: `ChildrenOf` and `Children` both in call order |
| `AddChildTwiceAddsNothing` | the second call returns the same link object; one reference, one link |
| `AddChildKeepsAnExistingLink` | the child has a `FAMC` link with `Pedigree` set, and the family does not name it: that object is returned, and the reference is added |
| `AddChildDoesNotRepeatAReferenceAddedDirectly` | `family.Children.Add` without `UpdateFamily`, then `AddChild`: one reference, and `ChildrenOf` shows it |
| `AddChildRestoresAMissingLink` | the family names the child and the `FAMC` link was removed, then `UpdateIndividual`: a new link is added and returned, one reference |
| `AddChildToASecondFamily` | `ParentsOf` gives the parents of both families, in family order |
| `AddChildUsesTheRecordsInTheDocument` | other objects with the same xrefs are passed: the document's records change, the passed ones do not |
| `AddChildWorksForAPersonWithManyFamilies` | 40 families, one at a time, for one child: 40 links, no duplicates |
| `AListReturnedBeforeAddChildDoesNotChange` | the earlier `ChildrenOf` result keeps its count |
| `AddChildRoundTrips` | write and read again in 5.5.1 and in 7.0, with `Pedigree` set on the returned link: both links and the pedigree are there |
| `AddChildThrowsWhenAFamilyOrPersonIsMissing` | `KeyNotFoundException` for each, also for a child that only a family names; the document's written text is unchanged |
| `AddChildThrowsForASpouseOfTheFamily` | `ArgumentException` for the husband, for the wife, and for a husband set directly without `UpdateFamily`; the written text is unchanged |
| `AddChildThrowsForNull` | `ArgumentNullException` with the parameter names `family` and `child` |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedcomAddChildTests`
Expected: does not compile, `AddChild` not found.

- [ ] **Step 3: Implement `AddChild`**

Check everything first, the spouses from both the index node and the record's current `Husband` and `Wife`. Then: append the reference when no entry of `Children` names the child; when `AsChild.Add(node)` is true, set `node.ChildNodes` to a new array with the child last; call `AddMissingChildLink`; return the first link that names the family. Do not call `UpdateFamily` or `IndexFamily`. The XML docs say that only this child is taken in, that the call may be repeated, and that `Pedigree` is set on the result.

- [ ] **Step 4: Run the tests and see them pass**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedcomAddChildTests`
Expected: all pass.

- [ ] **Step 5: Documentation and the AOT smoke test**

- README sample 2: create Alice with `tree.NewXref<Individual>()`, then `AddIndividual` and `AddChild`. Below it, one sentence on each method, and how to give a child another place (`Children` and `UpdateFamily`). Update the copy in `ReadmeSamples` to match.
- `docs/architecture.md`, Edits: one sentence on each method.
- `CHANGELOG.md`, `[Unreleased]`, Added: one item for each, with the issue number.
- `docs/release-notes/2.1.0.md`: a section "Adding people (issues #3 and #4)" with a short sample, the rule for the number, and the `Refresh` rule.
- AOT smoke: read, `NewXref<Individual>`, `AddIndividual`, `AddChild`, and fail when `ChildrenOf` does not show the child.

- [ ] **Step 6: Measure the scan**

On the benchmark file and a quiet machine, time the first `NewXref` against one write of the same document, median of 20, in a scratch program outside the repository. Put the figure in the release notes section. If the scan takes longer than the write, report it before merging.

- [ ] **Step 7: Build, run the whole suite, commit**

Run: `dotnet build -c Release` then `dotnet test -c Release --no-build`
Expected: 0 warnings, 0 failed.

```bash
git add src tests README.md CHANGELOG.md docs
git commit -m "feat: add AddChild to the tree context"
```
