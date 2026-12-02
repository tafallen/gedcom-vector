# Gedcom.Vector 2.0 Plan 5: Same-Version Writer Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Write a `GedcomDocument` back to GEDCOM text in its own version, so that reading a file, writing it and reading it again gives an equal model. Exporting the re-read document must give byte-identical output. The writer also meets the design's writer allocation budget.

**Architecture:**
- **Shared rules.** Every mapping rule gains a write delegate beside its read delegate, in the same `StructureMap<T>` tables, so read and write cannot drift (design 6.2).
- **Per-element order.** For each element the writer runs the rules that apply in the target version. Scalars are written at once, in rule order. Elements are queued, merged with the element's extensions by `SourceOrder` and written after them (Plan 3 Ruling 1).
- **Line layer.** One internal line writer handles levels, escaping, `CONT` and 5.5.1 `CONC` folding. `GedcomStructure.ToGedcomText` is rebuilt on it too.
- **Buffering.** Output goes to pooled character chunks. The records are written first and `HEAD` last into its own buffer, so `HEAD.SCHMA` can declare every extension URI the records use. Chunks reach the stream or the result string only when the whole document is written.

**Tech Stack:** .NET 10, C# latest, xUnit 2.9, `Xunit.SkippableFact`, BenchmarkDotNet 0.15.8, PowerShell 7.

**Spec:** `docs/superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md`:
- 6.2: the mapper's tables are shared by read and write;
- 6.3: `SourceOrder`, the extension placement rule and `GedcomDocumentComparer`;
- 6.4: write `Raw` unchanged;
- 6.5: writing;
- 7: round-trip tests 1 and 2 and the privacy rules;
- 8: the writer allocation budget and benchmarks.

Roadmap: `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`, the Plan 5 row and the Plan 5 items under "Carried from Plan 2/3/4".

## Global Constraints

- **Platform and analyzers:** target `net10.0` only, with `TreatWarningsAsErrors=true`. A warning is a bug. It is never suppressed with `NoWarn`, `#pragma`, `SuppressMessage` or `.editorconfig` severity changes.
- **AOT:** `IsAotCompatible=true`, zero `IL2xxx`/`IL3xxx`. Library code uses no reflection, no `Enum.Parse`/`Enum.GetName`, no `Regex`, and no LINQ on read or write paths. Tests may use reflection.
- **Dependencies:** library dependencies are limited to the existing `Microsoft.Extensions.*` 10.0.x packages.
- **Public API:** every public API addition goes into `src/Gedcom.Vector/PublicAPI.Unshipped.txt`. `PublicAPI.Shipped.txt` is never edited.
- **Writer code location:** `src/Gedcom.Vector/Writing/`, `namespace Gedcom.Vector.Writing`, all `internal` (Ruling 2). Write delegates live beside their read delegates in `src/Gedcom.Vector/Parsing/Mapping/`.
- **Values are never rewritten.** The writer emits stored text exactly:
  - `GedcomDate.Raw`, `GedcomTime.Raw`, `GedcomAge.Raw`;
  - `GedcomEnumValue<T>.Raw`;
  - element payloads, pointers and xrefs verbatim.

  The only exceptions are the header lines of Ruling 7, each reported with 4001.
- **Privacy:** diagnostics and test failure messages never contain payload values. They name tags (through `DiagnosticArguments.SafeTag`), xrefs, tag paths, property paths, line numbers and counts only (spec section 7).
- **1.3.2 untouched:** the 1.3.2 behaviour does not change. `GedcomImportAdapter`, `StreamingGedcomParser`, `GedcomExportWriter` and their tests stay as they are (Plan 6 replaces them). The one exception is `ExportAllocationBudgetTests`, which Task 9 moves to the new writer.
- **Private file:**
  - The user named the list on 2026-12-02: one file. The path is in the controller's session memory, never in the repo, a commit or a dispatch prompt.
  - Only the controller runs a private test, locally, with `GEDCOM_VECTOR_PRIVATE_CORPUS` set to exactly that path.
  - Never copy, print or commit its content. Report pass and fail counts, xrefs, tag paths, property paths and line numbers only.
- **Text and commits:**
  - No em-dashes in any file, comment, commit message or doc.
  - Commits use conventional prefixes and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Before every commit:** tests pass and the build is warning-free. Every regression found gets a test. Test names are PascalCase without underscores (CA1707).
- **Benchmarks:**
  - The controller runs `tools/Run-Benchmarks.ps1 -Label "Plan 5 Task N"` after Tasks 4, 7 and 9.
  - A 1.3.2 row over +10% is raised in that task's review only after a same-session rerun at the baseline commit `08070d2` (drift rule, roadmap).
  - `MeasureWritingDocument` (Task 9) has no time gate. Its allocation is gated by `ExportAllocationBudgetTests`.

## Rulings made while writing this plan (for the user to check)

1. **Plan 5 is the same-version writer. Version conversion becomes Plan 5b**, written once this plan lands.
   - Why: the roadmap row holds both. Conversion is model-to-model work with its own full mapping table and a test per row, so together they would be about 18 tasks.
   - Until Plan 5b, writing to a version other than `SourceVersion` throws `NotSupportedException`.
   - These Plan 4 items move to 5b: the canonical rewrite of dates that are not valid in the target version (Ruling 7 there), and merging `TextPhrase` into `PHRASE`.
   - Cost: no cross-version export until 5b.
2. **The writer is internal until Plan 6.** `GedcomDocumentWriter`, `GedcomWriteOptions` and `GedcomWriteResult` are internal, like `GedcomDocumentReader` today. Plan 6 switches `IGedcomExportWriter` to `GedcomDocument`, makes them public, and adds the design's async and `GedcomTreeContext` overloads. Only the new diagnostic codes (public enum members) enter the public API now. Cost: consumers cannot try the writer before Plan 6.
3. **`GedcomDocumentComparer` is a test helper, not library API.** It lives in the test project and compares models by reflection, so a member added later is compared without anyone remembering to add it. Cost: consumers have no comparer. A library version would need hand-written code per type, and can be added when someone needs it.
4. **Same-version writes never repair values.** A date, time or age whose `Raw` is not valid in its own version is written as read. The reader already raised 3014 for it. Cost: invalid input stays invalid on export, which a same-version round trip requires.
5. **Content the target version cannot hold is reported, not silently dropped.** For each element, a rule that applies only in the other version (no rule for its tag in the target version) is run in probe mode. If it would write anything, the writer raises new Warning 4002 `NotWrittenInVersion` at that tag path and writes nothing. Examples: a 7.0 `CROP` set on a link written as 5.5.1, or a 5.5.1 `CHAR` written as 7.0.
   - A rule whose content the other version writes under another tag declares that tag (`writtenInOtherVersionAs`). For example, the 7.0 `SNOTE` record rule names the 5.5.1 `NOTE` record. Such a rule is not probed while that rule exists.
   - Cost: a write may warn about members set in code for the wrong version. Plan 5b's converter reports them properly.
6. **`HEAD` is always written first and `TRLR` last.** Everything else at level 0 follows the per-element order. Cost: a placeholder record that sat before `HEAD` (stray text at the top of a file) is written after it.
7. **Required header lines.**
   - **`GEDC.VERS`:** always written. The model's `Format.Version` is kept when it names the target version: it starts with `7.` for 7.0, or is exactly `5.5.1` for 5.5.1. Otherwise the writer writes `7.0` or `5.5.1`.
   - **A missing `GEDC`:** a 5.5.1 write adds `GEDC` with `FORM LINEAGE-LINKED`.
   - **5.5.1 `CHAR`:** always written, naming the output encoding (`UTF-8` or `UNICODE`). `CHAR.VERS` is written only when `CHAR` is unchanged.
   - **Diagnostic:** each line added or changed raises new Info 4001 `HeaderValueRewritten` at its path.
   - **Round-trip test:** before comparing, the original's `Header.Format` and `Header.CharacterSet`/`CharacterSetVersion` are normalised wherever the write result has a 4001 at their path.
   - Cost: a `5.5` file is exported as `5.5.1`, and an `ANSEL` file as `UTF-8`, which is what the bytes now are.
8. **Encoding and lines.**
   - **Encoding:** UTF-8 without a byte-order mark by default. A 5.5.1 write may choose UTF-16 little-endian with a BOM. UTF-16 with 7.0 throws `ArgumentException`.
   - **Line endings:** CRLF by default, or LF.
   - **5.5.1 `CONC` folding:** at `MaxLineLength` (default 255 characters per line, terminator excluded). A split falls only between two non-space characters, and never inside a surrogate pair. When no such point fits, the line is written longer, with new Info 4004 `LineLengthExceeded`.
   - **7.0:** no `CONC` folding. `CONC` is not a 7.0 structure.
   - **Pointers and xrefs:** never folded.
9. **The pointer flag is validated.** Carried from Plan 2.
   - `GedcomStructure.ToGedcomText` throws `InvalidOperationException` for a structure whose `ValueIsPointer` is set but whose value is not pointer-shaped (`GedcomValueCodec.IsPointer`).
   - The writer instead writes that value as text and raises new Warning 4003 `PointerFlagOnText`.
   - The writer throws `InvalidOperationException`, naming the tag path, for every other structure `ToGedcomText` rejects: a bad tag or xref. Read documents never contain one, and the whole document is buffered, so nothing reaches the stream first.
10. **The 7.0 `HEAD` decodes with 7.0 rules.** Carried from Plan 4. Today a 7.0 `HEAD` value starting `@@#` keeps both `@`s, because `HEAD` is read before the version is known. The reader now re-applies 7.0 decoding to the lines of `HEAD` where the 5.5.1 exemption fired. So `1 NOTE @@#x` in a 7.0 header reads `@#x`, and the 7.0 writer writes it back as `@@#x`, never `@@@#x`.

## Review Focus

1. **Long 5.5.1 values with spaces and non-BMP characters near column 255.** Example: a 600-character `NOTE` with runs of spaces, and an emoji straddling the fold point. Expected: no space is lost or moved, no surrogate pair is split, every line is at most 255 characters where a split was possible, and the value reads back identical. Tests in Task 3.
2. **Values that start with `@`.**
   - Inputs, in both versions: `@`, `@@x`, `@#DJULIAN@ 1900` as note text, `@I1@`-shaped text with the pointer flag off, and a pointer flag set on `Smith`.
   - Expected: each round-trips exactly or is reported (Ruling 9). The 7.0 `HEAD` case is covered by Ruling 10.
   - Tests in Task 1, Task 3 and Task 4.
3. **Multi-line text with blank lines and a trailing line break.**
   - Inputs: `a\n\nb\n` and `\n` in a `NOTE`, the same in a placeholder record, and a segment with leading spaces.
   - Expected: `CONT` lines that read back to the identical value.
   - Tests in Task 3.
4. **Interleaved extensions.**
   - Inputs: Ancestry-style `_APID` between `PAGE` and `DATA` under a citation, `_MILT` between `BIRT` and `DEAT`, and an extension that sat before a scalar (`_UID` before `SEX`).
   - Expected: elements and extensions keep their relative order. An extension before a scalar moves after the scalars (Plan 3 Ruling 1). A second export is byte-identical.
   - Tests in Task 4 and Task 8.
5. **A document built in code.**
   - Input: no `SourceOrder` anywhere, a header with no `Format`, records added in any list order.
   - Expected: the output reads back with no Error diagnostic. `HEAD` comes first with `GEDC.VERS` (plus `FORM` and `CHAR` in 5.5.1), records follow in rule order, and `TRLR` comes last.
   - Tests in Task 5.

---

### Task 1: Carried read-side fixes

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/Mapping/StructureMap.cs`, `MapContext.cs` (`MapScope`), `IndividualMaps.cs`, `FamilyMaps.cs` (the overflowing rules), `src/Gedcom.Vector/Parsing/GedcomStructureReader.cs`, `GedcomDocumentReader.cs`
- Test: `tests/Gedcom.Vector.Tests/Mapping/IndividualTests.cs`, `FamilyLdsTests.cs`, `tests/Gedcom.Vector.Tests/Parsing/GedcomDocumentReaderTests.cs`, the 5.5.1 table text in `tests/Gedcom.Vector.Tests/Spec/SpecCoverageTests.cs` or `tests/spec/gedcom551/` (roadmap: "wording of `optional:record-SNOTE` and the `DATE-exact` TIME union")

**Interfaces:**
- Produces: `MapScope` gains `bool Repeated` (true when an overflowing single rule maps a repeat). The overflowing delegates raise `RepeatedBeyondCardinality` themselves, after `Leaf` succeeds. `StructureMap<T>.MapChild` no longer raises it.

- [ ] **Step 1: Write the failing tests**:
  - `RepeatedPieceKeptWholeRaisesOnlyUnexpectedSubstructure`: a 5.5.1 `NAME` with two `GIVN`, the second with `3 _X y`. The second is an extension with 3003, and there is no 3010.
  - `RepeatedPieceMappedRaisesRepeatedBeyondCardinality`: the existing behaviour stays.
  - The family `NCHI` equivalents of both.
  - `Gedcom70HeadValueStartingAtAtHashDecodes`: a 7.0 file with `1 NOTE @@#x` under `HEAD` gives `Header.Note.Text == "@#x"`. A CONT segment `@@#y` in the same note gives `"@#x\n@#y"`.
  - `Gedcom551HeadValueStartingAtAtHashStaysVerbatim`: the 5.5.1 rule is unchanged.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~RepeatedPiece|FullyQualifiedName~HeadValueStartingAtAtHash"`. Expected: the new tests fail.
- [ ] **Step 3: Implement.**
  - The flag on `MapScope`.
  - The 7.0 `HEAD` re-decode. `GedcomStructureReader` records which lines of the current record kept `@@#` under the 5.5.1 exemption, the same bookkeeping `UseVersion` already uses for the read-ahead record. `UseVersion(Gedcom70)` then strips one `@` from those values and segments of the record already returned.
  - The two table wording fixes.
- [ ] **Step 4: Run** the full suite. Expected: all pass, with no change to the model-accounting tests.
- [ ] **Step 5: Commit** `fix: raise 3010 only for mapped repeats and decode the 7.0 header with 7.0 rules`.

### Task 2: List accessors that do not allocate

**Files:**
- Modify: every model type with a lazy list (`_x ??= []`), about 90 lists under `src/Gedcom.Vector/Model/`
- Test: `tests/Gedcom.Vector.Tests/Model/LazyListAccessorTests.cs`

**Interfaces:**
- Produces: for every public lazy list property `X` of type `List<T>`, an internal `List<T>? XOrNull => _x;`. The existing `GivensOrNull` and `SurnamesOrNull` stay, and `GedcomElement.ExtensionsOrNull` is added. Write delegates (Tasks 4 to 7) read only these, never the public property.

- [ ] **Step 1: Write the failing test** `EveryLazyListHasAnOrNullAccessor`:
  - By reflection over every type in `Gedcom.Vector.Model` with a private `List<>` field backing a public get-only `List<>` property, an internal `{Name}OrNull` property exists.
  - On a new instance it returns null and leaves the public list uncreated (the field is still null).
  - After the public property is read, it returns that same list.
- [ ] **Step 2: Run** it. Expected: FAIL, listing the missing accessors.
- [ ] **Step 3: Implement** the accessors: one line each, no doc comment needed beyond `/// <summary>Gets the list, or null when it has not been created.</summary>`.
- [ ] **Step 4: Run** the full suite. Expected: PASS.
- [ ] **Step 5: Commit** `refactor: add allocation-free list accessors for the writer`.

### Task 3: The line writer

**Files:**
- Create: `src/Gedcom.Vector/Writing/GedcomLineWriter.cs`, `GedcomLineEnding.cs`, `CharChunkPool.cs`
- Modify: `src/Gedcom.Vector/Model/GedcomStructure.cs` (`ToGedcomText` uses the line writer; pointer-flag check)
- Test: `tests/Gedcom.Vector.Tests/Writing/GedcomLineWriterTests.cs`, `tests/Gedcom.Vector.Tests/Model/GedcomStructureTextTests.cs`

**Interfaces:**
- Produces:
  - `internal enum GedcomLineEnding { CrLf, Lf }`.
  - `internal interface ILineWriterObserver { void LineLengthExceeded(); void PointerFlagOnText(GedcomStructure structure); }`. The document writer implements it to raise 4004 and 4003 at its current path.
  - `internal sealed class GedcomLineWriter : IDisposable`:
    - `GedcomLineWriter(GedcomSpecVersion version, GedcomLineEnding ending, int maxLineLength, ILineWriterObserver? observer = null)`. `maxLineLength` 0 means no `CONC` folding. In 5.5.1 it must otherwise be at least 32 (`ArgumentOutOfRangeException`). It is ignored in 7.0.
    - `void WriteLine(int level, string? xref, string tag, ReadOnlySpan<char> value, bool isPointer)`: the line, its `CONT` lines for line breaks (`\r\n`, `\r`, `\n`), each segment escaped on its own with `GedcomValueCodec.NeedsEscape`, and 5.5.1 `CONC` folding. An empty `tag` writes a placeholder: `level [xref]` with the value on unescaped `CONC`/`CONT` lines, exactly as `ToGedcomText` does today.
    - `void WriteStructure(GedcomStructure structure, int level)`: iterative, with the same validity checks as `ToGedcomText`, which throw `InvalidOperationException` naming the tag path. A pointer flag on a non-pointer value goes to `observer.PointerFlagOnText`, and the value is written as text. With no observer it throws (Ruling 9).
    - A line that cannot be folded within the limit calls `observer?.LineLengthExceeded()` once.
    - `int Length`.
    - `void CopyTo(Span<char> destination)`.
    - `void WriteTo(Stream stream, Encoding encoding)`: encodes chunk by chunk through a pooled byte buffer under 85,000 bytes.
    - `Dispose`: returns the chunks.
  - `internal static class CharChunkPool`: rents and returns 8,192-character chunks from `ArrayPool<char>.Create(8192, 512)`, owned by the writer so that repeated writes reuse their chunks.
  - `ToGedcomText` builds its text with `GedcomLineWriter(version, Lf, 0)`. Its output is byte-identical to today for every input the existing tests use.

- [ ] **Step 1: Write the failing tests**. Each test reads the written text back through `GedcomStructure.ParseGedcomText(text, version)` and asserts the round trip, besides the exact text:
  - `FoldsAtMaxLengthBetweenNonSpaceCharacters`: max 40, a 100-character value of words. Every line is at most 40 characters, no `CONC` line value starts or ends with a space, and the value reads back identical.
  - `NeverSplitsASurrogatePair`: an emoji at the fold point.
  - `RunOfSpacesLongerThanTheLineIsWrittenWhole`: `observer.LineLengthExceeded` is called once.
  - `ContSegmentsAreEscapedOnTheirOwn`: `a\n@b` gives `1 CONT @@b`.
  - `PlaceholderSegmentsKeepLeadingSpaces`: carried from Plan 3. Placeholder text `"  x\n  y"` gives `0` / `1 CONC   x` / `1 CONT   y` verbatim.
  - `TrailingAndBlankLineBreaksRoundTrip`: `a\n\nb\n` and `\n`.
  - `SevenDotZeroNeverFolds`: a 1,000-character 7.0 value is one line.
  - `LineEndingCrLf` and `LineEndingLf`.
  - `PointersAreNeverFolded`.
  - `ToGedcomTextRejectsPointerFlagOnText`: a structure with `Value = "Smith"` and `ValueIsPointer = true` throws `InvalidOperationException` whose message has no `Smith`.
  - `WriteToStreamUsesNoLargeObjectHeapBuffer`: write about 300,000 characters to `Stream.Null`. Allocated bytes on the current thread are under 85,000 after a warm-up.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~GedcomLineWriterTests|FullyQualifiedName~GedcomStructureTextTests"`. Expected: the new tests fail, and the existing `ToGedcomText` tests pass.
- [ ] **Step 3: Implement** the line writer, the pool and the `ToGedcomText` switch. Fold by scanning back from the limit for a position `i` where `value[i-1]` and `value[i]` are both non-space and `i` is not between a high and a low surrogate. The first line's limit counts its level, xref and tag. Each `CONC` line's limit counts `level+1 CONC `.
- [ ] **Step 4: Run** the full suite. Expected: PASS, including every existing `GedcomStructureTextTests` case unchanged.
- [ ] **Step 5: Commit** `feat: add the GEDCOM line writer with CONC folding and use it for ToGedcomText`.

### Task 4: Write rules and the document writer

**Files:**
- Create:
  - `src/Gedcom.Vector/Writing/WriteScope.cs` (`ChildWriter<T>`, `WriteScope`, `LineScope`);
  - `WriteContext.cs`, `WriteItem.cs`, `GedcomDocumentWriter.cs`, `GedcomWriteOptions.cs` (with `GedcomOutputEncoding`), `GedcomWriteResult.cs`;
  - `tests/Gedcom.Vector.Tests/Writing/PendingWriters.txt`.
- Modify:
  - `src/Gedcom.Vector/Parsing/Mapping/StructureMap.cs` (writer on rules, `AddText`, `AddPart`, `WriteChildren`);
  - `RecordMaps.cs` (the level-0 writers only);
  - `src/Gedcom.Vector/Diagnostics/GedcomDiagnosticCode.cs`, `DiagnosticMessages.cs`, `PublicAPI.Unshipped.txt`.
- Test:
  - `tests/Gedcom.Vector.Tests/Writing/WriteOrderTests.cs`, `GedcomDocumentWriterTests.cs`, `PendingWritersTests.cs`;
  - `tests/Gedcom.Vector.Tests/Diagnostics/DiagnosticSeverityTableTests.cs`.

**Interfaces:**
- Consumes: Task 2 accessors and the Task 3 line writer.
- Produces:
  - **Delegate:** `internal delegate void ChildWriter<in T>(T parent, WriteScope scope);`.
  - **`internal readonly struct WriteScope`**, for one rule under one parent:
    - `Text(string? value)`: null writes nothing, and `""` writes the bare tag.
    - `Texts(List<string>? values)`.
    - `Pointer(string? xref)`.
    - `Pointers(List<string>? xrefs)`.
    - `Enum<TEnum>(GedcomEnumValue<TEnum>? value)`: writes `Raw`.
    - `Integer(int? value)`: formatted into a stack buffer, never `ToString()`.
    - `LineScope Line(string? value, bool isPointer = false)`: writes the line now, for a scalar with leaf substructures.
    - `Element<TElement>(TElement? element, string? value, StructureMap<TElement> map, bool isPointer = false) where TElement : GedcomElement`: queues the element with its `SourceOrder`.
    - `Elements<TElement>(...)` overloads as needed.
    - `string Tag`.
    - `GedcomSpecVersion Version`.
  - **`internal readonly struct LineScope`:** `bool IsWritten`, and `LineScope Leaf(string tag, string? value, bool isPointer = false)`, which writes at the next level when this line was written.
  - **`ChildRule<T>`** gains `ChildWriter<T>? Write` and `string? WrittenInOtherVersionAs`. `StructureMap<T>.Add` gains `ChildWriter<T>? write = null` and `string? writtenInOtherVersionAs = null`. The parameter becomes required in Task 7.
  - **`StructureMap<T>.AddText(string tag, string typeId, GedcomVersions versions, Func<T, string?> get, Action<T, string> set, bool single = true, string[]? under = null)`:**
    - Read side: `Leaf`, then `set(parent, child.Value ?? "")`.
    - Write side: `scope.Text(get(parent))`.
    - The roadmap's text-rule helper. Tasks 5 to 7 convert leaf-string rules to it.
  - **`StructureMap<T>.AddPart(...)`:** a rule of a parts map (`DatePartsMap`, `PhrasePartsMap`, `MediumPartsMap`, the header `CharMap`, `PlaceMap`, `FormatMap` where `T` is not a `GedcomElement`). Its substructures are written by the owning scalar's writer through `LineScope.Leaf`, so a parts rule never has a writer.
  - **Non-generic `StructureMap`** gains `internal abstract void WriteElement(GedcomElement element, string typeId, WriteContext context, int level)`.
  - **Writing an element's children at level `L+1`:**
    1. Rules in declaration order. A rule that applies in the target version under `typeId` runs its writer: scalars are written now, elements queued.
    2. A rule that applies only in the other version under `typeId`, whose tag has no rule in the target version, and whose `WrittenInOtherVersionAs` names no rule there, runs in probe mode. If it would emit anything, 4002 is raised (Ruling 5).
    3. The element's extensions are queued.
    4. Queued items with a `SourceOrder` are written in ascending order, ties in queue order, then the items without one in queue order.
  - **`internal sealed class GedcomWriteOptions`:**
    - `GedcomSpecVersion? TargetVersion` (null means the document's `SourceVersion`);
    - `GedcomLineEnding LineEnding = CrLf`;
    - `int MaxLineLength = 255`;
    - `GedcomOutputEncoding Encoding = Utf8`, where `internal enum GedcomOutputEncoding { Utf8, Utf16 }`.
  - **`internal sealed record GedcomWriteResult(IReadOnlyList<GedcomDiagnostic> Diagnostics)`.**
  - **`internal static class GedcomDocumentWriter`:**
    - `GedcomWriteResult Write(GedcomDocument document, Stream stream, GedcomWriteOptions? options = null)`;
    - `string WriteToString(GedcomDocument document, GedcomWriteOptions? options, out GedcomWriteResult result)`;
    - it throws `NotSupportedException` when the target differs from `SourceVersion` (Ruling 1), `ArgumentException` for UTF-16 with 7.0, and `InvalidOperationException` for an unwritable structure (Ruling 9);
    - level 0 goes `HEAD` first (written last into its own buffer, after a collect-only dry run of `HEAD`), then records and extension records in order, then `0 TRLR` (Ruling 6).
  - **New codes:**
    - 4001 `HeaderValueRewritten` (Info);
    - 4002 `NotWrittenInVersion` (Warning);
    - 4003 `PointerFlagOnText` (Warning);
    - 4004 `LineLengthExceeded` (Info).

    Writer diagnostics carry the record xref and tag path, and no line.
  - **`PendingWriters.txt`:** one row per non-part rule without a writer: `first served type id<TAB>tag<TAB>type id<TAB>versions<TAB>under` (under joined with `,`, or `-`). `PendingWritersMatchRulesWithoutWriter` asserts the file equals the registry's rules without a writer, both ways. `PartRulesHaveNoWriter` asserts that no parts rule has one.

- [ ] **Step 1: Write the failing tests**. They use a test-only `StructureMap<Probe>` like `MappingCoreTests`:
  - `ScalarsAreWrittenBeforeElementsAndExtensions`.
  - `ElementsAndExtensionsMergeBySourceOrder`: `_APID` at index 2 between elements at 1 and 3.
  - `ItemsWithoutSourceOrderFollowInRuleOrder`.
  - `OtherVersionRuleWithContentRaisesNotWrittenInVersion`: path named, no value in the message.
  - `WrittenInOtherVersionAsSuppressesTheProbe`.
  - `HeadFirstAndTrailerLast`.
  - `TargetVersionDifferentFromSourceThrows`.
  - `Utf16With70Throws`.
  - `Utf16Writes551WithBom`.
  - `ExtensionPointerFlagOnTextRaises4003AndWritesText`.
  - `InvalidExtensionTagThrowsBeforeAnyByteIsWritten`: the stream length stays 0.
  - `PendingWritersMatchRulesWithoutWriter`.
  - `PartRulesHaveNoWriter`.
  - The severity table rows for 4001 to 4004.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~Writing"`. Expected: FAIL.
- [ ] **Step 3: Implement** the infrastructure, the level-0 writers of `RecordMaps.DocumentMap`, and the pending file.
  - Generate the pending file with a one-off scratchpad script; do not commit the script.
  - Pooling: one `List<WriteItem>` per depth on the `WriteContext`.
  - Sorting: a static comparison.
  - No allocation per line or per element.
- [ ] **Step 4: Run** the full suite. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add write delegates to the mapping rules and the document writer core`.

### Task 5: Writers for records, the header and common structures

**Files:**
- Modify: `RecordMaps.cs` (`AddRecordRules`, `SubmitterMap`, `RepositoryMap`), `HeaderMaps.cs`, `CommonMaps.cs`, `SharedNoteMaps.cs`, `tests/Gedcom.Vector.Tests/Writing/PendingWriters.txt` (delete these maps' rows)
- Test: `tests/Gedcom.Vector.Tests/Writing/HeaderWriterTests.cs`, `CommonWriterTests.cs`

**Interfaces:**
- Consumes: Task 4 (`WriteScope`, `AddText`, `AddPart`).
- Produces:
  - Writers for every rule in these maps. Leaf-string rules become `AddText`.
  - Date writers: `scope.Line(date.Raw)` with `Leaf("TIME", date.Time?.Raw)` and `Leaf("PHRASE", date.Phrase)` in `DatePartsMap` order.
  - `GEDC`, `VERS`, `FORM` and `CHAR` follow Ruling 7 with 4001.
  - `SCHMA` writes `Header.Schema` in order, then one `TAG` per extension tag the document uses with a known `ExtensionUri` that the schema lacks. These are collected by the `WriteContext` while the records and the `HEAD` dry run are written; the first URI seen wins. A `SCHMA` line is written when either list is non-empty.
  - The 7.0 `SNOTE` record rule and the 5.5.1 `NOTE` record rule name each other in `writtenInOtherVersionAs`, and so do the header `NOTE`/`SNOTE` pairs.

- [ ] **Step 1: Write the failing tests**. Each one reads the input, writes it in the same version, and asserts the exact output text (LF) plus a model-equal re-read:
  - `HeaderRoundTrips551` and `HeaderRoundTrips70`: every header member set.
  - `MissingFormatIsWrittenWithVersionAndRaises4001`: 7.0 gives `1 GEDC` / `2 VERS 7.0`. 5.5.1 adds `2 FORM LINEAGE-LINKED`.
  - `VersionOutsideTheTargetFamilyIsRewritten`: `5.5` gives `5.5.1` with 4001 at `HEAD.GEDC.VERS`.
  - `SevenDotZeroPatchVersionIsKept`: `7.0.14` stays.
  - `CharacterSetNamesTheOutputEncoding`: `ANSEL` with `VERS` gives `CHAR UTF-8`, no `VERS`, and 4001. With UTF-16 the line is `CHAR UNICODE`.
  - `SchemaDeclaresUndeclaredExtensionUris`: an extension `_X` with `ExtensionUri` set in code gains `2 TAG _X <uri>` after the existing entries.
  - `CharacterSetIn70RaisesNotWrittenInVersion`.
  - `CodeBuiltDocumentReadsBackWithoutErrors`: Review Focus 5, both versions.
  - `ChangeDateWithTimeRoundTrips`.
  - `AddressAndContactRoundTrip`.
  - `IdentifiersRoundTripPerVersion`.
  - `SharedNoteRecordRoundTripsPerVersion`.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~HeaderWriterTests|FullyQualifiedName~CommonWriterTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** the writers and delete the maps' rows from `PendingWriters.txt`.
- [ ] **Step 4: Run** the full suite. Expected: PASS.
- [ ] **Step 5: Commit** `feat: write records, the header and common structures`.

### Task 6: Writers for individuals, families, events, places and LDS

**Files:**
- Modify: `IndividualMaps.cs`, `FamilyMaps.cs`, `EventMaps.cs`, `PlaceMaps.cs`, `LdsMaps.cs`, `PendingWriters.txt`
- Test: `tests/Gedcom.Vector.Tests/Writing/IndividualFamilyWriterTests.cs`, `EventPlaceWriterTests.cs`

**Interfaces:**
- Consumes: Tasks 4 and 5.
- Produces writers for every rule in these maps:
  - **List members fed by several rules** write only their own items:
    - `TRAN` writes `NameVariantKind.Translation`, `FONE` writes `Phonetic`, `ROMN` writes `Romanised`.
    - The event and attribute rules write the items of their kind.
  - **Name pieces:** written from the piece lists, one line per entry. The 5.5.1 single-with-overflow rules write every entry.
  - **Event payload:** `Value` verbatim. `Occurred` is not written separately.
  - **Spouse ages:** `HUSB`/`WIFE` with `AGE` and `PHRASE` through `LineScope.Leaf`, nested.
  - **`DATA.EVEN`** (Plan 3 Ruling 10): written as the `Raw` texts joined by `", "`.
  - **Coordinates:** `Place.Coordinates` writes `MAP` with `LATI`/`LONG` text.

- [ ] **Step 1: Write the failing tests**, in the same style as Task 5:
  - `NamesWithPiecesAndVariantsRoundTripPerVersion`.
  - `RepeatedFiveFiveOnePiecesAreAllWritten`.
  - `ChildFamilyLinkWithPedigreeAndPhraseRoundTrips`.
  - `AssociationRoleAndRelationshipRoundTripPerVersion`.
  - `EventsAttributesAndNonEventsRoundTrip`.
  - `InterleavedEventsAndExtensionsKeepOrder`: Review Focus 4, `_MILT`.
  - `FamilySpouseAgesWithPhraseRoundTrip`.
  - `FamilyAttributesRoundTrip`.
  - `PlaceWithFormTranslationsAndCoordinatesRoundTrips`.
  - `LdsOrdinancesRoundTrip`.
  - `TranslationKindWithoutA551RuleRaisesNotWrittenInVersion`.
- [ ] **Step 2: Run** the new test classes. Expected: FAIL.
- [ ] **Step 3: Implement** the writers and delete the rows.
- [ ] **Step 4: Run** the full suite. Expected: PASS.
- [ ] **Step 5: Commit** `feat: write individuals, families, events, places and LDS ordinances`.

### Task 7: Writers for notes, citations, media and sources; writers required

**Files:**
- Modify: `NoteCitationMediaMaps.cs`, `SourceMaps.cs`, `MultimediaMaps.cs`, `StructureMap.cs` (the `write` parameter becomes required for non-part rules)
- Delete: `tests/Gedcom.Vector.Tests/Writing/PendingWriters.txt` and `PendingWritersMatchRulesWithoutWriter`
- Test: `tests/Gedcom.Vector.Tests/Writing/NoteCitationMediaWriterTests.cs`, `PendingWritersTests.cs` (becomes `EveryRuleHasAWriter`)

**Interfaces:**
- Produces writers for every remaining rule:
  - **5.5.1 notes:** a 5.5.1 `NOTE` writes either the pointer (`SharedNoteXref`) or the inline text.
  - **7.0 notes:** `NOTE` writes inline notes, and `SNOTE` writes pointers.
  - **Inline 5.5.1 forms:** the `SOUR` citation and `OBJE` link write their inline form when the model holds one.
  - **Media details:** `CROP` and the file `TRAN` are written in 7.0 only, and probing reports them in 5.5.1.
  - **`ChildRule<T>.Write`** is non-null for every rule of an element map, enforced in `AddRule` with `InvalidOperationException`.

- [ ] **Step 1: Write the failing tests**:
  - `InlineAndSharedNotesRoundTripPerVersion`.
  - `MultiLineNoteWithBlankLinesRoundTrips`: Review Focus 3.
  - `CitationWithInterleavedApidKeepsOrder`: Review Focus 4.
  - `InlineSourceAndEmbeddedMediaRoundTripIn551`.
  - `CropAndFileTranslationRoundTripIn70`.
  - `CropIn551RaisesNotWrittenInVersion`.
  - `SourceRecordWithDataRepositoryCitationsAndCallNumbersRoundTrips`.
  - `MultimediaRecordRoundTrips`.
  - `EveryRuleHasAWriter`: by reflection over `MappingRegistry.Maps`, every rule of an element map has a writer, and no parts rule has one.
- [ ] **Step 2: Run** them. Expected: FAIL.
- [ ] **Step 3: Implement**, make the parameter required, and delete the pending file and its test.
- [ ] **Step 4: Run** the full suite. Expected: PASS.
- [ ] **Step 5: Commit** `feat: write notes, citations, media and sources, and require a writer on every rule`.

### Task 8: Comparer, spec fixtures and round-trip tests

**Files:**
- Create:
  - `tests/Gedcom.Vector.Tests/Writing/GedcomDocumentComparer.cs`;
  - `SpecFixture.cs`;
  - `RoundTripTests.cs`;
  - `tests/Gedcom.Vector.Tests/Writing/SpecFixtureExclusions.txt` (only if a row cannot be produced).
- Test: the same files.

**Interfaces:**
- Consumes: the whole writer and `GedcomDocumentReader`.
- Produces:
  - **`internal static class GedcomDocumentComparer`** with `List<string> Compare(GedcomDocument expected, GedcomDocument actual)`, test-only (Ruling 3). It returns differences as property paths with record xrefs (for example `INDI @I1@ .Names[0].Pieces.Givens[1]`), never values. It compares by reflection:
    - every public property with a public setter, and every get-only `List<>` property;
    - `GedcomStructure` deeply: `Tag`, `Xref`, `Value`, `ValueIsPointer`, `ExtensionUri` and `Children`, ignoring `SourceLine`;
    - other values with `Equals`.

    It skips `SourceOrder` and `GedcomDocument.Diagnostics`. Instead of the raw `SourceOrder` numbers, it compares each element's child sequence: elements and extensions in written order, by property name and index (design 6.3).
  - **`internal static class SpecFixture`** with `string Build(GedcomSpecVersion version, int variant = 0)`. It generates a document holding every `superstructure`/`tag` pair of `tests/spec/gedcom70/substructures.tsv` (7.0) or `tests/spec/gedcom551/substructures.tsv` (5.5.1) at least once:
    - Depth-first from the records. A structure type's children are emitted on its first occurrence only, which breaks cycles such as `NOTE` and `SOUR`.
    - Each payload fits its type: from `payloads.tsv` and `enumerationsets.tsv` for 7.0, and for 5.5.1 from the same type id's 7.0 payload, then the 5.5.1 enumeration table, then text.
    - Each pointer names a generated record of the right kind.
    - Pairs that would break a single slot when emitted together (the header `NOTE` and `SNOTE`) go in `variant = 1`.
    - A pair that cannot be generated is listed in `SpecFixtureExclusions.txt` with its reason, and each exclusion row needs its own unit test elsewhere.
  - **Round-trip test helper** with `RoundTrip(GedcomDocument original, GedcomWriteOptions options)`:
    - write;
    - re-read;
    - normalise the header for every 4001 in the result (Ruling 7);
    - compare;
    - write the re-read document and assert byte equality with the first output.

- [ ] **Step 1: Write the tests**:
  - `ComparerReportsAChangedValueByPathWithoutTheValue`.
  - `ComparerReportsMovedExtension`.
  - `ComparerIgnoresSourceLineAndRenumberedSourceOrder`.
  - `SpecFixtureCoversEveryPair` for both versions: walking the generated documents' raw structures with `MappingRegistry` type ids covers every table row, minus the listed exclusions.
  - `SpecFixtureReadsWithoutWarnings` for both versions and both variants: no Warning or Error diagnostic.
  - `SpecFixtureRoundTrips` for both versions and both variants: no differences, byte-stable, and no writer Warning.
  - `SmokeCorpusRoundTrips`: every `.ged` in `tests/corpus/smoke` (the `.gdz` is Plan 6), in its own version, with CRLF and LF.
  - `PrivateCorpusRoundTrips`: `[SkippableFact]`, through `PrivateCorpus.Files()`. Failures name `file #N`, and the differences list holds paths and xrefs only, truncated at 20.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~RoundTripTests|FullyQualifiedName~SpecFixture|FullyQualifiedName~Comparer"`. Each writer defect found gets its own failing test in the owning area's writer test class, then the fix.
- [ ] **Step 3: Run** the full suite. Expected: PASS, with the private test Skipped.
- [ ] **Step 4: Controller only:**
  - Run `PrivateCorpusRoundTrips` once with the named file set in `GEDCOM_VECTOR_PRIVATE_CORPUS`, and record pass/fail and counts only.
  - A failure becomes a synthetic failing test with no private content, then a fix.
- [ ] **Step 5: Commit** `test: add the document comparer, spec fixtures and round-trip tests`.

### Task 9: Allocation budget and benchmark

**Files:**
- Modify: `tests/Gedcom.Vector.Tests/ExportAllocationBudgetTests.cs`, `tests/Gedcom.Vector.Benchmarks/ParserBenchmarks.cs`, `tools/Run-Benchmarks.ps1` (add `*MeasureWritingDocument` to the run list), `docs/benchmarks/history.md`
- Test: `ExportAllocationBudgetTests`

**Interfaces:**
- Consumes: `GedcomDocumentWriter`.
- Produces: the benchmark `MeasureWritingDocument`, which writes the benchmark document (read once in setup with `GedcomDocumentReader`) to a string.

- [ ] **Step 1: Rewrite the tests** on the new writer, with the same 4,000-individual text read by `GedcomDocumentReader`:
  - `WriteToStringAllocatesAtMostOneAndAHalfTimesTheReturnedString`: un-skipped, budget unchanged, after one warm-up write.
  - `WriteToStreamAllocatesNoLargeObject`: after a warm-up, a write to `Stream.Null` allocates under 85,000 bytes in total on the current thread.
- [ ] **Step 2: Run** them. If either fails, profile with `dotnet-counters` or a `GC.GetAllocatedBytesForCurrentThread` bisection, and fix the source of the allocation. The budget does not move.
- [ ] **Step 3: Add** `MeasureWritingDocument`, with `[MemoryDiagnoser]` already on the class.
- [ ] **Step 4: Controller:** run `tools/Run-Benchmarks.ps1 -Label "Plan 5 Task 9"`, apply the drift rule to any 1.3.2 row over +10%, and record the `MeasureWritingDocument` mean and allocation in the review.
- [ ] **Step 5: Commit** `perf: meet the writer allocation budget and add the writing benchmark`.

### Task 10: AOT smoke, docs and close-out

**Files:**
- Modify: `tests/Gedcom.Vector.AotSmoke/Program.cs` (`--model`), `tools/Compare-AotJit.ps1`, `tests/corpus/smoke/README.md` (if it describes the modes), `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`
- Test: `tools/Compare-AotJit.ps1 -Rid win-x64` (local, vswhere on PATH) and the CI `aot` job

**Interfaces:**
- Produces: `--model` writes the same-version export of the read document to `<out>` instead of the record walk (carried from Plan 3). It keeps the Plan 4 `Date` lines on stdout. It re-reads the export, re-exports it, and prints `RoundTrip=ok` when the two exports are byte-identical, or exits 5 otherwise. `Compare-AotJit.ps1` requires `RoundTrip=ok` for `--model` runs, as it already does for `--structures`.

- [ ] **Step 1: Change** the smoke app and the script.
- [ ] **Step 2: Run** `pwsh tools/Compare-AotJit.ps1 -Rid win-x64`. Expected: every comparison matches, the AOT publish logs no IL warnings, and every `--model` run prints `RoundTrip=ok`.
- [ ] **Step 3: Update the roadmap:**
  - Plan 5 row: Done, with the commit, test count and AOT count.
  - New row "5b. Version conversion" (design 6.6): `GedcomVersionConverter`, the full mapping table as data with a test per row, `ConversionReport`, `DowngradeStrategy`, the writer calling the converter when the target differs, and cross-version round-trip test 3.
  - Move the Plan 4 items "Non-conforming values" and "Phrases" to 5b.
  - Mark the Plan 2, 3 and 4 items this plan closed as done.
  - Add any parked items under "Carried from Plan 5".
- [ ] **Step 4: Run** the full suite and the build. Expected: 0 warnings, all pass.
- [ ] **Step 5: Commit** `test: compare exported text in the AOT smoke model mode` and `docs: mark plan 5 complete`.
