# 2.1 Plan 4: Cutting What a Read Allocates Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A typed document read allocates less and the open document holds less, by sharing repeated values within one read and packing the read's internal queues, with no change in what a read gives except the instance identity of equal strings.

**Architecture:** Measurement first: an `--alloc-report` mode and a held-memory column in `--gc-report`. Then a bounded, per-read value pool in the structure reader for a short list of tags, on for typed reads only. Then smaller entries in the pending-pointer and pending-check queues and a right-sized xref pool. Each part faces the widened keep rule on its own.

**Tech Stack:** .NET 10, C# 14, xUnit, BenchmarkDotNet, PowerShell 7.

**Spec:** `docs/superpowers/specs/2026-12-20-gv21-read-allocation-design.md`. Parent: `docs/superpowers/specs/2026-12-16-gv21-performance-design.md`.

## Global Constraints

- `net10.0`, `TreatWarningsAsErrors`, PublicAPI analyzers. No public API change. CA1707: no underscores in test names.
- Anti-goal: any change to what a read gives: the document, every value (by `string.Equals`), diagnostics (codes, order, lines, paths, the cap), exceptions, written bytes. Only instance identity may change: equal texts may now be the same instance.
- Anti-goal: a read slower beyond the keep rule's 2%. Plan 8 measured pooling every short value in the structure reader at 13% to 24% slower on the raw read.
- Anti-goal: unbounded memory: any table that shares values is bounded per read and dropped with the read.
- Anti-goal: no new package, no reflection in the library, nothing that breaks Native AOT or trimming; no diagnostic or exception carries a value from the file.
- The keep rule, widened by the user (2026-12-20): each part on its own, a same-session A/B, two runs each side, lower means. A part passes when its target row is at least 2% faster, or allocates at least 3% less, or the open document holds at least 3% less memory (after a full garbage collection); and in every case no gated row is more than 2% slower. Target rows: `MeasureReadingDocument` and `MeasureReadingLargeDocument`.
- Pooling is on for the typed document read (`MapModel`), off for raw reads (`MapModel = false`, `GedcomStructure.Parse`-style raw structure reading, the converter's read).
- Benchmarks on a quiet machine, same session. The private file is measured and tested by the controller only, never named in the repo, a commit or a dispatch prompt; its figures stay out of the repo.
- No em-dash (U+2014) in any file this plan writes.

## Review Focus

1. A value whose decoded text differs from its raw text (a 7.0 `@@` escape, an ANSEL value, a CONT/CONC join): the pooled string equals what the read gives today, and two lines with the same raw text but different decoding never share a wrong instance.
2. The pool at its bound: once full, later values are created as today and still equal; a file with more distinct `PAGE` texts than the bound reads identically.
3. A model edit after the read (setting one individual's place name): only that object changes; no other object that shared the old instance sees a change (strings are immutable, so this must hold by construction; a test pins it).
4. The parallel read (`MaxDegreeOfParallelism = 0`): one pool per worker, results equal the single-threaded read.
5. Diagnostics raised from packed queue entries (dangling pointer, mismatched pointer, unparsed date under `OnAccess`) carry the same line, record xref, tag and path as before, in the same order, at and past the cap.

---

### Task 1: Measure allocation by type and memory held

**Files:**
- Create: `tests/Gedcom.Vector.Benchmarks/AllocReport.cs`
- Modify: `tests/Gedcom.Vector.Benchmarks/Program.cs`, `tests/Gedcom.Vector.Benchmarks/GcReport.cs`, `docs/benchmarks/2026-12-16-stage-baseline.md`, `README.md` (the benchmarks section that lists `--gc-report`)

**Interfaces:**
- Produces: `--alloc-report [--ops N]`: for the benchmark file, the large file and, when `GEDCOM_VECTOR_PRIVATE_CORPUS` is set, the private file: allocated bytes per read; a table of the 25 largest allocated types by sampled share and estimated bytes per read (an `EventListener` on `Microsoft-Windows-DotNETRuntime`, GC keyword, `GCAllocationTick` events); and, from one read document, the strings it holds: count, bytes, duplicate-text count and bytes, and the 20 fields with the most duplicate bytes. It prints only type names, field names, counts and sizes. `--gc-report` gains a `Held` column for each read workload: the bytes a read document keeps alive, measured as `GC.GetTotalMemory(true)` with the document alive minus the same without it.

- [ ] **Step 1:** Implement `AllocReport` and wire `--alloc-report` in `Program`. Reflection is allowed here (benchmark project only). The string walk counts a string as a duplicate when an earlier reached string has equal text.
- [ ] **Step 2:** Add the `Held` column to `GcReport`.
- [ ] **Step 3:** Run both modes on the public files; add a "2.1 Plan 4 baseline" section to the stage baseline document with the figures. README: one line each for the two modes.
- [ ] **Step 4:** Build (0 warnings), test (all pass). Commit: `test: report allocation by type and the memory a read document holds`.
- [ ] **Step 5:** The controller runs both modes on the private file locally; figures to the user in chat only.

### Task 2: Share repeated values within one read

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/GedcomStringPool.cs`, `src/Gedcom.Vector/Parsing/GedcomStructureReader.cs`, `src/Gedcom.Vector/Parsing/GedcomDocumentReader.cs`, `src/Gedcom.Vector/Parsing/GedcomParallelReader.cs`
- Test: `tests/Gedcom.Vector.Tests/Parsing/ValuePoolTests.cs`

**Interfaces:**
- Produces:
  - `GedcomStringPool` gains an optional bound: `GedcomStringPool(int capacity, int maxCount)`; once `maxCount` strings are pooled, `GetOrAdd` returns a new string without adding it. The existing constructor keeps its behaviour (no bound).
  - `GedcomStructureReader.ValuePool { get; init; }` (`GedcomStringPool?`, null by default): when set, a line's decoded value is taken from it when the line's tag is on the pooled list and the decoded value is at most `PooledValueMaxLength` characters. `internal const int PooledValueMaxLength` and the list live in the reader; initial list `PAGE`, `PLAC`, `DATE`, `SEX`, `GIVN`, `SURN`, `TYPE` and every tag starting with `_`; initial `PooledValueMaxLength = 256` and bound `16_384`, both tuned in Step 6.
  - `GedcomDocumentReader` and `GedcomParallelReader` (each worker) set `ValuePool` when `options.MapModel` is on; `GedcomStructure`'s raw parse and the converter's read do not.

- [ ] **Step 1: Write the failing tests** in `ValuePoolTests`:
  - `EqualPlacesShareOneInstance`: two individuals with `2 PLAC New York, USA`; after a typed read, `Assert.Same` on the two `Place.Name`s.
  - `EqualPagesShareOneInstance`, `EqualDatesShareOneInstance` (the `GedcomDate.Raw` texts), `EqualExtensionValuesShareOneInstance` (`_APID` values).
  - `UnlistedTagsDoNotShare`: two equal `NOTE` texts are `Assert.NotSame`.
  - `RawReadDoesNotPool`: with `MapModel = false`, two equal `PLAC` structure values are `Assert.NotSame`.
  - `DecodedValuePooledAsDecoded`: a 7.0 file with `@@` in a `PAGE` value and another `PAGE` whose raw text equals the decoded one; both values equal today's decoded text (Review Focus 1).
  - `PoolBoundStillReadsEqual`: a file with more distinct `PAGE` values than a test-sized bound (construct the reader with a small bound through an internal seam) reads values equal to an unpooled read (Review Focus 2).
  - `EditAfterReadChangesOneObject`: set one individual's first event's place name; the other individual's place name is unchanged (Review Focus 3).
  - `ParallelReadStillEqual`: `ParallelReadTests`' equality helper over a generated file with repeated places and pages, `MaxDegreeOfParallelism = 4` and threshold 0 (Review Focus 4).
- [ ] **Step 2:** `dotnet test -c Release --filter "FullyQualifiedName~ValuePool"`. Expected: the sharing tests fail (`NotSame`), others may pass.
- [ ] **Step 3:** Implement to the Interfaces block. The tag test is one comparison per line on the already-pooled tag string (no allocation, no hashing for unlisted tags).
- [ ] **Step 4:** Same filter: PASS. Full suite: PASS. Release build: 0 warnings. The controller runs the private corpus tests.
- [ ] **Step 5:** Commit: `feat: share repeated values within one typed read`.
- [ ] **Step 6: Tune and A/B.** Measure `MeasureReadingStructures`, `MeasureReadingDocument` and `MeasureReadingLargeDocument` for the list with and without `_` tags and `TYPE`, and for limits 128 and 256; keep the best setting that passes. Then the A/B of this task's commit against Task 1's under the widened keep rule (time, allocation, `Held`). If it fails, revert this task's commits and record why. Ledger both sides' figures.

### Task 3: Smaller internal queues

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/Mapping/MapContext.cs`, `src/Gedcom.Vector/Parsing/Mapping/PendingValueCheck.cs`, `src/Gedcom.Vector/Parsing/Mapping/DeferredValueChecks.cs`, `src/Gedcom.Vector/Parsing/GedcomDocumentReader.cs` (`XrefPoolCapacity`), `src/Gedcom.Vector/Parsing/GedcomParallelReader.cs` (`MapContext.Append` users)
- Test: `tests/Gedcom.Vector.Tests/Mapping/PackedQueueTests.cs (the existing `Mapping` test folder)`

**Interfaces:**
- Produces:
  - A per-read table of diagnostic contexts in `MapContext`: `int ContextId(string? tag, string? recordXref, string? path)` returning an index into a `ChunkedList<(string? Tag, string? RecordXref, string? Path)>`, reusing the last id when the triple is the same references as the previous call (consecutive pointers of one record share it).
  - `PendingPointer` becomes `(string Xref, RecordKind Expected, int Line, int Context)` (`Line` 0 for none); `PendingValueCheck` keeps `Value`, `Position` and its version, and replaces `TypeId`, `Line`, `RecordXref`, `Path`, `Tag` with a type code, a line and a context id. Reporting reads the triple back by id. `MapContext.Append` remaps a chunk's context ids by the main table's count.
  - `XrefPoolCapacity` sizes the xref pool from the input with a ratio that fits real files (measured), still clamped to `[256, 131_101]`.

- [ ] **Step 1: Write the failing tests** in `PackedQueueTests`:
  - `PendingPointerIsSmall`: `Unsafe.SizeOf<PendingPointer>()` is at most 24.
  - `PendingValueCheckIsSmall`: at most 32.
  - `DanglingPointerDiagnosticsUnchanged`: a file with dangling and mismatched pointers in several records; the diagnostics' `(Code, Severity, Message, Line, RecordXref, TagPath)` list equals a recorded expectation taken from the current code (write the expectation before the change), at `MaxDiagnostics` 2, 5 and unbounded (Review Focus 5).
  - `DeferredChecksUnchanged`: same for unparsed dates, times and ages under `OnAccess` and `Full`.
  - `ParallelPackedQueuesEqual`: the parallel equality helper over a generated file with dangling pointers and bad dates in every chunk.
- [ ] **Step 2:** `dotnet test -c Release --filter "FullyQualifiedName~PackedQueue"`. Expected: the size tests fail.
- [ ] **Step 3:** Implement to the Interfaces block. Choose the new `BytesPerPooledXref` ratio from the public corpus's bytes per xref (report the distribution in the commit body).
- [ ] **Step 4:** Same filter: PASS. Full suite: PASS (the existing deferred-check, cap and parallel-read suites cover order). Release build: 0 warnings. The controller runs the private corpus tests.
- [ ] **Step 5:** Commit: `perf: pack the pending pointer and check queues, and size the xref pool for real files`.
- [ ] **Step 6: A/B,** this task's commit against Task 2's final commit (or Task 1's, if Task 2 was reverted), under the widened keep rule. If it fails, try the xref-pool sizing alone (one commit) and keep whichever passes; revert what does not. Ledger both sides' figures.

### Task 4: Figures and docs

**Files:**
- Modify: `docs/benchmarks/baseline.json`, `docs/benchmarks/history.md`, `docs/benchmarks/2026-12-16-stage-baseline.md`, `CHANGELOG.md` (`[Unreleased]`), `docs/release-notes/2.1.0.md`, `docs/performance_roadmap.md`

- [ ] **Step 1:** Lower the `gateReferenceNs` of each gated row a kept part made faster.
- [ ] **Step 2:** Rerun `--alloc-report` and `--gc-report` on the public files; add the after figures beside Task 1's in the stage baseline document. The controller reruns them on the private file; figures to the user in chat only.
- [ ] **Step 3:** Gated set once more with history on, label "2.1 Plan 4 (read allocation)".
- [ ] **Step 4:** Release notes: a section on read allocation with the public before and after figures (time, allocation, memory held) for each kept part, and the note that equal value texts of a read may now be one instance. CHANGELOG `[Unreleased]` Changed: the same in one line. Roadmap: Plan 4 row, with any part dropped and why.
- [ ] **Step 5:** Build, test, commit: `docs: record what a read allocates and holds after 2.1 Plan 4`.
