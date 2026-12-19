# 2.1 Plan 3: Parallel Reading Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Read a large GEDCOM file record by record on several cores, giving exactly the document, diagnostics and exceptions a single-threaded read gives, on by default above a size threshold.

**Architecture:** The reader buffers the file, reads the header single-threaded, splits the rest at level-0 lines into chunks of whole records, and maps each chunk on a worker with its own readers, pools, caches, diagnostic bag and pointer queue. Results join in file order; the record index, pointer checks, trailer checks and spaced-xref re-read run once at the end. Unusual files fall back to today's path.

**Tech Stack:** .NET 10, C# 14, xUnit, BenchmarkDotNet, PowerShell 7.

**Spec:** `docs/superpowers/specs/2026-12-19-gv21-parallel-read-write-design.md` (writing is a later plan). Parent: `docs/superpowers/specs/2026-12-16-gv21-performance-design.md`.

## Global Constraints

- `net10.0`, `TreatWarningsAsErrors`, PublicAPI analyzers; every new public member in `src/Gedcom.Vector/PublicAPI.Unshipped.txt` and in `tests/Gedcom.Vector.Tests/ApiShapeTests.cs` where it lists the type's members. CA1707: no underscores in test names.
- The public API keeps its 2.0.0 signatures; new options only.
- Anti-goal: any difference from a single-threaded run in the document (records, their order, `SourceOrder`, every value), in `Diagnostics` (codes, order, lines, paths, the cap and its truncation entry), in exceptions (type and which record raises it).
- Anti-goal: a deadlock, a lost exception, or a thread left running after `Read` returns.
- Anti-goal: the parallel path may hold the whole file in memory once, never more than one extra copy.
- Anti-goal: no new package, no reflection, nothing that breaks Native AOT or trimming; no diagnostic or exception carries a value from the file.
- The keep rule: a same-session A/B (two runs each side, lower means). Target rows: the new large-file rows. No existing gated row more than 2% slower. If the threshold falls below the benchmark file's size the existing rows may take the parallel path; any row that gets faster has its gate reference lowered.
- Speed and memory both: every new row reports time, allocated bytes and the garbage collection columns; `--gc-report` reports peak managed heap for the large file both ways.
- `GedcomImportAdapter.ParseParallelAsync` reads each of its files single-threaded; the option limits parallelism within one file only.
- Benchmarks on a quiet machine, same session. The private file is measured and tested by the controller only, never named in the repo, a commit or a dispatch prompt; its figures stay out of the repo.
- No em-dash (U+2014) in any file this plan writes.

## Review Focus

1. A file at the threshold with records of very uneven size (one huge `INDI` with thousands of lines among small ones): chunks still hold whole records and the result equals a single-threaded read.
2. Line endings: CR, LF and CRLF files, and a file mixing them; every `SourceLine` and diagnostic line equals the single-threaded read.
3. The diagnostics cap reached inside one chunk, across a chunk boundary, and with `OnAccess` queued checks after the cap: the list equals the single-threaded list, truncation entry and count included.
4. Shared mutable state reached from workers: any `static` cache, pool or lazily built table the mapper or structure reader touches must be safe under concurrent use (or per worker).
5. A worker that throws while others are still running: `Read` waits for all of them, rethrows the lowest chunk's exception unwrapped, and leaves no work running.

---

### Task 1: Large-file benchmarks, speed and memory

**Files:**
- Modify: `tests/Gedcom.Vector.Benchmarks/BenchmarkData.cs`, `tests/Gedcom.Vector.Benchmarks/GcReport.cs`, `tools/Run-Benchmarks.ps1`, `docs/benchmarks/baseline.json`
- Create: `tests/Gedcom.Vector.Benchmarks/LargeFileBenchmarks.cs`

**Interfaces:**
- Produces: `BenchmarkData.CreateGedcom(int scale)` (scale 1 gives today's bytes exactly; scale n gives n times the individuals and families with distinct xrefs, one header and one trailer), `BenchmarkData.LargeScale = 10`; `LargeFileBenchmarks.MeasureReadingLargeDocument()` returning the `GedcomDocument`, read with `new GedcomReadOptions()`; the `--gc-report` workload `ReadLargeDocument` and a `Peak heap` column.

- [ ] **Step 1:** Add `CreateGedcom(int scale)`; keep `CreateGedcom()` as `CreateGedcom(1)`. A test in the benchmark project's self-check (or a unit test if the project has none) asserts `CreateGedcom(1)` equals the old bytes (`LineCount` 48,007, `RecordCount` 6,002) and `CreateGedcom(10)` has 60,002 records.
- [ ] **Step 2:** Add `LargeFileBenchmarks` with `[MemoryDiagnoser]` and the GC columns the other classes use; `[GlobalSetup]` builds `CreateGedcom(LargeScale)` once.
- [ ] **Step 3:** In `GcReport`, add `ReadLargeDocument` and a `Peak heap` column: the largest of `GC.GetGCMemoryInfo(GCKind.Any).HeapSizeBytes` and `GC.GetTotalMemory(false)` sampled after every operation of the workload. Every workload gets the column.
- [ ] **Step 4:** Add `'*MeasureReadingLargeDocument'` to the second `$gatedFilters +=` line of `tools/Run-Benchmarks.ps1`; update any self-test case that counts gated filters. Run `pwsh ./tools/Run-Benchmarks.ps1 -SelfTest`. Expected: passes.
- [ ] **Step 5:** Two runs of `-Filter '*MeasureReadingLargeDocument' -NoHistory` on a quiet machine; add the baseline entry with `meanNs = gateReferenceNs` = the lower mean, its `allocatedBytes`, and a description naming the commit it was measured at.
- [ ] **Step 6:** `dotnet build -c Release` (0 warnings), `dotnet test -c Release` (all pass). Commit: `test: add large-file read benchmarks for speed and memory`.

### Task 2: The option and the record splitter

**Files:**
- Modify: `src/Gedcom.Vector/GedcomImportOptions.cs`, `src/Gedcom.Vector/Parsing/GedcomReadOptions.cs`, `src/Gedcom.Vector/GedcomImportAdapter.cs`, `src/Gedcom.Vector/GedcomServiceCollectionExtensions.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`
- Create: `src/Gedcom.Vector/Parsing/GedcomRecordSplitter.cs`
- Test: `tests/Gedcom.Vector.Tests/Parsing/GedcomRecordSplitterTests.cs`, `tests/Gedcom.Vector.Tests/ParallelReadOptionTests.cs`, `ApiShapeTests.cs`

**Interfaces:**
- Produces:
  - Public `int GedcomImportOptions.MaxDegreeOfParallelism { get; set; } = 0`: 0 uses the processor count for a file at or above the threshold, 1 reads single-threaded as in 2.0.0, n uses at most n workers. Validation: `>= 0`, message `"GedcomImport:MaxDegreeOfParallelism must be zero or a positive number."`.
  - Internal `GedcomReadOptions.MaxDegreeOfParallelism { get; init; } = 0` and `GedcomReadOptions.ParallelThresholdBytes { get; init; } = GedcomRecordSplitter.DefaultThresholdBytes`; the adapter passes `MaxDegreeOfParallelism` through. `ParseParallelAsync` passes 1.
  - `internal readonly record struct RecordChunk(int Offset, int Length, int FirstLine, int FirstRecordIndex, int RecordCount)`.
  - `internal static class GedcomRecordSplitter` with `const int DefaultThresholdBytes = 1_048_576` (placeholder; Task 4 sets it from measurement) and `static SplitResult Split(ReadOnlySpan<byte> bytes, int start, int firstLine, int firstRecordIndex, int chunkCount)`, where `SplitResult` holds `List<RecordChunk> Chunks` and `bool Unsplittable`.
  - `Split` finds level-0 line starts in `bytes[start..]` (a line start whose first byte is `0` followed by a space), counts lines exactly as `GedcomLineReader` does (CR, LF and CRLF each end one line), and groups whole records into about `chunkCount` chunks of similar byte size. `Unsplittable` is true when a record whose document rule is not repeatable appears after `start` other than once (today `HEAD`, `SUBN` and `TRLR`; confirm against `RecordMaps.DocumentMap`), or when `TRLR` is not the last record: the caller then reads single-threaded.

- [ ] **Step 1: Write the failing tests.**
  - `SplitterKeepsWholeRecords`: for a generated file, every chunk starts at a level-0 line, chunks are contiguous, and their `RecordCount`s sum to the record count after `start`.
  - `SplitterLineNumbersMatchTheReader` (theory over `"\n"`, `"\r"`, `"\r\n"` and a mixed file): each chunk's `FirstLine` equals the `SourceLine` a single-threaded read gives its first record (Review Focus 2).
  - `SplitterRecordIndexMatchesSourceOrder`: each chunk's `FirstRecordIndex` equals the `SourceOrder` index of its first record in a single-threaded read.
  - `SplitterHandlesOneHugeRecord`: a file with one 5,000-line `INDI` among small records splits into chunks that each hold whole records (Review Focus 1).
  - `SplitterFlagsRepeatedSubmission`, `SplitterFlagsRecordAfterTrailer`, `SplitterFlagsSecondHeader`: `Unsplittable` is true.
  - `MaxDegreeOfParallelismDefaultsToZero`, `MaxDegreeOfParallelismNegativeFailsValidation`, `AdapterPassesMaxDegreeOfParallelism`; `ApiShapeTests` gains the member.
- [ ] **Step 2:** `dotnet test -c Release --filter "FullyQualifiedName~GedcomRecordSplitter|FullyQualifiedName~ParallelReadOption"`. Expected: build fails on the missing types.
- [ ] **Step 3:** Implement to the Interfaces block. The scan uses `IndexOfAny` over the line terminators (vectorised); no allocation per line.
- [ ] **Step 4:** Same filter: PASS. Then the full suite: PASS; Release build: 0 warnings.
- [ ] **Step 5:** Commit: `feat: add GedcomImportOptions.MaxDegreeOfParallelism and a record splitter`.

### Task 3: The parallel read

**Files:**
- Create: `src/Gedcom.Vector/Parsing/GedcomParallelReader.cs`
- Modify: `src/Gedcom.Vector/Parsing/GedcomDocumentReader.cs`, `src/Gedcom.Vector/Parsing/GedcomLineReader.cs`, `src/Gedcom.Vector/Parsing/Mapping/MapContext.cs`, `src/Gedcom.Vector/Parsing/Mapping/GedcomModelMapper.cs`, `src/Gedcom.Vector/Diagnostics/DiagnosticBag.cs` as needed
- Modify: `tests/Gedcom.Vector.Benchmarks/LargeFileBenchmarks.cs`
- Test: `tests/Gedcom.Vector.Tests/Parsing/ParallelReadTests.cs`

**Interfaces:**
- Consumes: Task 2's options, `GedcomRecordSplitter.Split`, `RecordChunk`.
- Produces:
  - `GedcomLineReader` gains an internal `int FirstLineNumber { get; init; } = 1`; a chunk's reader is built over its bytes with the encoding's `PreambleLength` set to 0.
  - `MapContext.Append(MapContext chunk)` (internal): appends the chunk's indexed records and queued pointers in order, so one `ResolvePointers` on the main context sees them in file order.
  - `GedcomParallelReader.TryRead(...)` (internal), called by `GedcomDocumentReader.ReadOnce` when the gate holds; returns false to fall back.
  - `LargeFileBenchmarks.MeasureReadingLargeDocumentSingleThreaded()` (read with `MaxDegreeOfParallelism = 1`), not gated.

**The gate.** Parallel only when all hold: `MaxDegreeOfParallelism != 1` and the effective worker count (`0` means `Environment.ProcessorCount`) is at least 2; no collector; `RecordLineAccounting` off; `MapModel` on; the encoding is not UTF-16 (`Encoding.Unicode` or `BigEndianUnicode`); `stream.Length - preamble >= ParallelThresholdBytes`; the splitter does not return `Unsplittable`. Otherwise today's code runs unchanged.

**The read.** Buffer the stream into one `byte[]` (`stream.Length` bytes). Run today's per-record logic single-threaded up to and including the header record and any stray text before it (refactor the loop body of `ReadOnce` into one method both paths call, so header handling, ANSEL decoding and schema application are not duplicated). Split the rest into `4 * workers` chunks. Map chunks with `Parallel.For` bounded by the worker count; each worker builds its own `GedcomLineReader`, `GedcomStructureReader` (same `IsAnsel`, `PointersByForm`, `SpacedXrefs`, version), `GedcomStringPool`, `RawNodePool`, `MapContext` (same version, value checks and schema state), `GedcomModelMapper` into its own partial `GedcomDocument`, and `DiagnosticBag` with the main bag's maximum, left-out codes and `AlwaysKeep`. Then, single-threaded and in chunk order: append each partial document's lists to the result; merge diagnostics; `MapContext.Append`; unite `FoundSpacedXrefs`; sum undecodable counts (first line the lowest). Then today's tail: `UndecodableText`, `mapper.Complete()` (pointer resolution), `MissingHeader`, `MissingTrailer`. The spaced-xref second read runs the parallel read again with the united set.

**The merge.** Fixed here because the signatures do not determine it:

```text
for each chunk c in order:
    mark[c] = []
    for i in 0..c.bag.StoredItems.Count:
        mark[c][i] = main.Position          // where pending checks before item i go
        main.AddExisting(c.bag.StoredItems[i])
    mark[c][count] = main.Position
    main.AddSuppressed(c.bag.SuppressedCount)
    for each pending check q of c, in order: append q with Position = mark[c][q.Position]
```

Items a chunk suppressed had at least `Max` counted items before them in the chunk, so a single-threaded read suppressed them too; `AddExisting` applies the cap again for what precedes them in earlier chunks. A pending check placed after the cap point raises nothing a single-threaded read would keep, so the clamped position is exact.

**Exceptions.** Each worker catches its exception and stores it by chunk; after `Parallel.For` returns (all workers stopped), the lowest chunk's exception is rethrown with `ExceptionDispatchInfo.Throw`.

- [ ] **Step 1: Write the failing tests** in `ParallelReadTests`. A helper reads bytes twice, with `MaxDegreeOfParallelism = 1` and with `MaxDegreeOfParallelism = 4, ParallelThresholdBytes = 0`, and asserts equal written bytes (`GedcomDocumentWriter.WriteToString`), equal diagnostic lists by `(Code, Severity, Message, Line, RecordXref, TagPath)`, equal record counts per list and equal `ExtensionRecord.SourceOrder` sequences.
  - `ParallelEqualsSingleThreadedLargeFile`: `BenchmarkData`-style generated file (copy the generator into the test project's helpers or share it), both `Full` and `OnAccess`.
  - `ParallelEqualsSingleThreadedPublicCorpus`: every `PublicCorpus.PresentFiles` file.
  - `ParallelEqualsSingleThreadedLineEndings`: theory over CR, LF, CRLF and mixed (Review Focus 2).
  - `ParallelEqualsSingleThreadedAtTheCap`: a generated file with a warning in every record, `MaxDiagnostics` 3, 50 and one that falls inside the second chunk; both value-check modes (Review Focus 3).
  - `ParallelEqualsSingleThreadedSpacedXrefs`: a 5.5.1 file with `@I 1@` xrefs in several chunks.
  - `ParallelEqualsSingleThreadedAnsel`: an ANSEL file with an undefined byte in two chunks (one `UndecodableText`, lowest line).
  - `ParallelEqualsSingleThreadedDuplicateAndDanglingXrefs`: a duplicate xref and a dangling pointer in different chunks.
  - `ParallelFallsBackForUnsplittable`: a file with two `SUBN` records reads equal both ways.
  - `ParallelRethrowsLowestChunkException`: the internal `kept` hook throws an `InvalidOperationException` carrying the line for structures in two different chunks; `Read` throws the lower line's exception, not an `AggregateException`, and afterwards no hook call is still running (a counter of entered minus left calls is 0) (Review Focus 5).
  - `ParseParallelAsyncReadsEachFileSingleThreaded`: through a test seam or by asserting the options the adapter passes.
- [ ] **Step 2:** `dotnet test -c Release --filter "FullyQualifiedName~ParallelRead"`. Expected: the equality tests fail or do not build (no parallel path, `FirstLineNumber` missing).
- [ ] **Step 3: Implement** to the Interfaces block, the gate, the read, the merge and the exception rule. Audit every `static` mutable member the line reader, structure reader, string pool, node pool, mapper rules and `MapContext` touch, and make each per worker or safe (Review Focus 4); list them in the commit message body.
- [ ] **Step 4:** Same filter: PASS. Full suite: PASS. Release build: 0 warnings. Then the controller runs the private corpus tests locally.
- [ ] **Step 5:** Add `MeasureReadingLargeDocumentSingleThreaded`. Commit: `feat: read large files in parallel, record by record`.

### Task 4: Threshold, keep rule, figures and docs

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/GedcomRecordSplitter.cs` (`DefaultThresholdBytes`), `docs/benchmarks/baseline.json`, `docs/benchmarks/history.md`, `README.md` (Configuration Options table), `CHANGELOG.md` (`[Unreleased]`), `docs/release-notes/2.1.0.md`, `docs/performance_roadmap.md`

- [ ] **Step 1: Threshold.** Measure the read single-threaded and parallel for generated files of 0.25, 0.5, 1, 2 and 4 MB (scales of the generator), two runs each. Set `DefaultThresholdBytes` to the smallest measured size where the parallel lower mean is not slower; record the table in the ledger and in `docs/benchmarks/2026-12-16-stage-baseline.md` under a "2.1 Plan 3" section.
- [ ] **Step 2: A/B.** Same session, two runs each side: Task 1's commit against this one, gated set plus the large-file rows. Keep rule: `MeasureReadingLargeDocument` at least 2% faster or 3% lower in allocation; no gated row more than 2% slower. If it fails, change the `MaxDegreeOfParallelism` default to 1 in both options (one commit, tests and docs follow), keep the parallel path available with 0 or n, and report. Otherwise lower the `gateReferenceNs` of each improved gated row.
- [ ] **Step 3: Memory.** `--gc-report` both sides; record `ReadLargeDocument` time, allocation and peak heap in the stage baseline document and the release notes.
- [ ] **Step 4: Private file,** controller only: `MeasureReadingPrivateFile` and `--gc-report` both sides; figures to the user in chat only.
- [ ] **Step 5: Record.** Gated set once more with history on, label "2.1 Plan 3 (parallel reading)".
- [ ] **Step 6: Docs.** README: a `MaxDegreeOfParallelism` row (`int`, `0`, what 0, 1 and n mean, the threshold, that `ParseParallelAsync` reads each file single-threaded). Release notes: "Changed defaults" names parallel reading above the threshold and `MaxDegreeOfParallelism = 1` as the restore, with the measured speed and memory. CHANGELOG `[Unreleased]`: Added (the option), Changed (the default). Roadmap: Plan 3 row.
- [ ] **Step 7:** Build, test, commit: `docs: record parallel reading, its figures and the changed default`.
