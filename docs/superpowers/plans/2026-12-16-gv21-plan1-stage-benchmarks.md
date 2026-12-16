# 2.1 Plan 1: Stage Benchmarks, GC Figures and a Round-Trip Row Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Measure each stage of a read and a write separately, record garbage collection figures beside time and allocation, and gate a read-then-write round trip, so every later 2.1 speed change is judged on the stage it targets (GitHub issue #16).

**Architecture:** Benchmark-side only. New ungated BenchmarkDotNet rows run the pipeline through its internal seams (the benchmark project already has `InternalsVisibleTo`), each row stopping one stage later than the one before, so stage costs are differences between rows. A gated `MeasureRoundTrip` row joins the 2.0.0 gate. `tools/Run-Benchmarks.ps1` learns the stage rows and a GC column; a `--gc-report` mode of the benchmark program reports pause time and promoted bytes, which BenchmarkDotNet has no column for. The only library changes are two methods' visibility.

**Tech Stack:** .NET 10, C# 14, BenchmarkDotNet, PowerShell 7, `System.Diagnostics.Tracing.EventListener`.

**Spec:** `docs/superpowers/specs/2026-12-16-gv21-performance-design.md`, section 6 and step 1 of section 7.

## Global Constraints

- `net10.0`, `TreatWarningsAsErrors`: a Release build of the solution has 0 warnings before every commit.
- Library behaviour is unchanged. `src/Gedcom.Vector/PublicAPI.Unshipped.txt` and `PublicAPI.Shipped.txt` are unchanged. The only library edits are two visibility changes, `private` to `internal`: `GedcomDocumentReader.XrefPoolCapacity` (Task 1) and `GedcomDocumentWriter.Fill` (Task 2).
- The full test suite passes before every commit: `dotnet test -c Release --nologo` (tests that need the private corpus skip).
- Existing gated rows keep their names, workloads and the bytes of the benchmark file. `docs/benchmarks/baseline.json` keeps its 2.0.0 references; only a `MeasureRoundTrip` entry is added.
- Benchmarks are run only on a quiet machine, as same-session comparisons. Gate references are the lower mean of two same-session runs.
- The private file is measured locally only, never in CI. Its path is never printed, committed or put in a prompt; its figures never enter the repo. Only the controller sets `GEDCOM_VECTOR_PRIVATE_CORPUS`.
- No em-dashes in any file or commit message. Conventional commits ending with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Work on a branch `feature/v21-plan1` in its own worktree; nothing is pushed without the user's say.

## Review Focus

1. **A stage row that drifts from the real read.** The stage rows rebuild `GedcomDocumentReader.ReadOnce` by hand; if they skip a step the real read does on the benchmark file, the stage figures mislead. Pinned by the self-check in Task 1 Step 3 (counts and diagnostics against `GedcomDocumentReader.Read`).
2. **A row whose work the JIT or laziness removes.** A row that discards its result, or a date whose parse is lazy and never forced, measures nothing. Every row returns its result; the date row reads `GedcomDate.Parsed` (Task 1).
3. **Lost GC events.** `EventListener` delivers runtime events on its own thread and may miss some; a promoted-bytes sum over fewer GCs than happened is wrong, not approximate. Task 4 prints `incomplete (n of m GCs)` instead of a figure when the counts differ.
4. **An existing history file.** `docs/benchmarks/history.md` already has rows with seven cells; the script must upgrade the header once, never twice, and never touch old rows. Pinned by the `HistoryHeaderUpgradedOnce` self-test (Task 3).
5. **The private file in the GC report.** Without the variable the report has no private row and says nothing about it; with it, the row shows only numbers. Pinned by Task 4 Step 5.

---

### Task 1: Shared benchmark file and read stage rows

**Files:**
- Create: `tests/Gedcom.Vector.Benchmarks/BenchmarkData.cs`
- Create: `tests/Gedcom.Vector.Benchmarks/ReadStageBenchmarks.cs`
- Modify: `tests/Gedcom.Vector.Benchmarks/ParserBenchmarks.cs` (`CreateGedcom` at about line 67 and its callers)
- Modify: `tests/Gedcom.Vector.Benchmarks/WriterBenchmarks.cs` (the text built in `Setup`, lines 22 to 66)
- Modify: `src/Gedcom.Vector/Parsing/GedcomDocumentReader.cs:42` (`XrefPoolCapacity` to `internal`)

**Interfaces:**
- Produces: `internal static class BenchmarkData` with `public static byte[] CreateGedcom()` (the 4,000-individual, 2,000-family UTF-8 text, byte-identical to today's), `public const int LineCount = 48_007`, `public const int RecordCount = 6_002`.
- Produces: `[MemoryDiagnoser] public class ReadStageBenchmarks` with rows `ReadStageLines`, `ReadStageStructures`, `ReadStageMapped`, `ReadStageResolved`, `ParseDistinctDates`.

- [ ] **Step 1: Move the file text into `BenchmarkData.CreateGedcom()`**

Both classes call it. Before deleting the old copies, check the bytes are equal: in a scratch console or a temporary `Debug.Assert`, `BenchmarkData.CreateGedcom()` must equal the old `ParserBenchmarks.CreateGedcom()` and `Encoding.UTF8.GetBytes` of the old writer text, byte for byte. Remove the scratch check before committing.

- [ ] **Step 2: Write `ReadStageBenchmarks`, one row per stage, each going one step further**

Each row reads `_bytes = BenchmarkData.CreateGedcom()` (set in `[GlobalSetup]`) through a new `MemoryStream`, with `GedcomEncodingDetector.Detect(stream)` first, as the reader does.

| Row | Returns | Work |
|---|---|---|
| `ReadStageLines` | `int` line count | `GedcomLineReader(stream, encoding, GedcomLineReader.DefaultBufferSize, GedcomLineReader.DefaultMaxLineLength)`, `TryReadLine` to the end |
| `ReadStageStructures` | `int` record count | as above, plus `GedcomStructureReader(lines, new GedcomStringPool(capacity), new DiagnosticBag(10_000), null)`, `ReadRecord` to the end; `UseVersion(GedcomSpecVersion.Gedcom551)` after the first record |
| `ReadStageMapped` | `GedcomDocument` | as above, plus `RawNodePool`, `MapContext(GedcomSpecVersion.Gedcom551, bag, null) { NodePool = pool }`, `GedcomModelMapper.MapRecord(record, index)` and `pool.ReturnTree(record)` per record; no `Complete` |
| `ReadStageResolved` | `GedcomDocument` | as `ReadStageMapped`, then `mapper.Complete()` |
| `ParseDistinctDates` | `int` count of non-null parses | for each of 6,000 distinct date texts built in setup, `new GedcomDate(text).Parsed` |

Size the string pool with `GedcomDocumentReader.XrefPoolCapacity(stream)`, made `internal` for this (`src/Gedcom.Vector/Parsing/GedcomDocumentReader.cs:42`; no other edit). The 6,000 date texts are `$"{1 + i % 28} {months[i / 28 % 12]} {1700 + i / 336}"` with `months` the twelve GEDCOM month codes `JAN` to `DEC`, invariant culture: all distinct, all valid.

Give the class an XML summary that says the rows are cumulative (a stage's cost is its row minus the row before), ungated, and that they skip what the benchmark file never needs: ANSEL decoding, the 7.0 schema, the spaced-xref second read and the before-header placeholders. Note that the benchmark file has two distinct date texts, so the mapped rows hardly pay for date parsing; `ParseDistinctDates` measures that cost apart.

- [ ] **Step 3: Self-check in `[GlobalSetup]`**

After setting `_bytes`, run each row once and throw `InvalidOperationException` (message names the row and both numbers, nothing else) unless:

```csharp
ReadStageLines() == BenchmarkData.LineCount                       // 48,007
ReadStageStructures() == BenchmarkData.RecordCount                // 6,002
var real = GedcomDocumentReader.Read(new MemoryStream(_bytes), new GedcomReadOptions()).Document;
var staged = ReadStageResolved();
staged.Individuals.Count == real.Individuals.Count                // 4,000
staged.Families.Count == real.Families.Count                      // 2,000
_lastBag.Items.Count == real.Diagnostics.Count                    // the staged read's bag holds its diagnostics
ParseDistinctDates() == 6_000
```

`_lastBag` is the `DiagnosticBag` the last staged read used, kept in a field for this check, since the staged read never copies its diagnostics into `Document.Diagnostics`.

- [ ] **Step 4: Run the rows in a dry job**

Run: `dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --filter '*ReadStage*' '*ParseDistinctDates' --job Dry`
Expected: five rows, no exception from the setup, exit code 0. Then `--filter '*MeasureReadingStructures' '*MeasureWritingDocument' --job Dry` still runs (the moved file text).

- [ ] **Step 5: Build, test, commit**

Run: `dotnet build -c Release --nologo` (0 warnings), `dotnet test -c Release --nologo` (all pass).

```bash
git add src/Gedcom.Vector/Parsing/GedcomDocumentReader.cs tests/Gedcom.Vector.Benchmarks
git commit -m "test: add read stage benchmarks and share the benchmark file"
```

---

### Task 2: Write stage rows

**Files:**
- Modify: `src/Gedcom.Vector/Writing/GedcomDocumentWriter.cs:257` (`private static void Fill` becomes `internal static void Fill`; no other edit)
- Create: `tests/Gedcom.Vector.Benchmarks/WriteStageBenchmarks.cs`

**Interfaces:**
- Consumes: `BenchmarkData.CreateGedcom()` (Task 1).
- Produces: `[MemoryDiagnoser] public class WriteStageBenchmarks` with rows `WriteStageFill` and `WriteStageToStream`.

- [ ] **Step 1: Write the rows**

Setup reads the document once with `GedcomDocumentReader.Read(..., new GedcomReadOptions())`, as `WriterBenchmarks` does (a class of its own for the same heap reason).

| Row | Returns | Work |
|---|---|---|
| `WriteStageFill` | `int` (`context.Body.Length + context.Head.Length`) | `using var context = new WriteContext(version, options)`; `GedcomDocumentWriter.Fill(document, context, headerFirst: version == GedcomSpecVersion.Gedcom551)` |
| `WriteStageToStream` | `long` stream length | `GedcomDocumentWriter.Write(document, stream)` into a `MemoryStream` kept in a field and reset with `SetLength(0)` each call |

`options` is `new GedcomWriteOptions()`. The XML summary says: `MeasureWritingDocument` minus `WriteStageFill` is the cost of making the string; `WriteStageToStream` minus `WriteStageFill` is the cost of encoding to UTF-8 bytes; planning and formatting are interleaved in `Fill` and are not split (Ruling 1).

- [ ] **Step 2: Self-check in setup**

Throw unless `WriteStageFill()` equals the length of `GedcomDocumentWriter.WriteToString(document, null, out _)`, and `WriteStageToStream()` equals `Encoding.UTF8.GetByteCount` of that string.

- [ ] **Step 3: Dry run, build, test, commit**

Run: `dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --filter '*WriteStage*' --job Dry`
Expected: two rows, exit code 0. Release build 0 warnings; tests pass; `git diff src/Gedcom.Vector/PublicAPI.*` is empty.

```bash
git add src/Gedcom.Vector/Writing/GedcomDocumentWriter.cs tests/Gedcom.Vector.Benchmarks/WriteStageBenchmarks.cs
git commit -m "test: add write stage benchmarks"
```

---

### Task 3: Round-trip row, stage filter and GC column in the gate script

**Files:**
- Modify: `tests/Gedcom.Vector.Benchmarks/ParserBenchmarks.cs` (new row after `MeasureReadingDocument`)
- Modify: `tools/Run-Benchmarks.ps1` (`$gatedFilters` line 56, `Get-BenchmarkFilters` line 72, the self-tests from line 83, the row loop from line 186, the history block from line 216)
- Modify: `docs/benchmarks/baseline.json` (controller step, Step 6)
- Modify: `docs/benchmarks/history.md` (by the script, Step 6)

**Interfaces:**
- Consumes: the row names of Tasks 1 and 2.
- Produces: gated row `MeasureRoundTrip`; script switch `-Stages`; `Get-BenchmarkFilters([string[]]$Explicit, [bool]$IncludeAll, [bool]$IncludeStages)`; history column `GCs/1k ops (0/1/2)`.

- [ ] **Step 1: Write the failing self-tests**

Add to the `-SelfTest` block, in the style of the existing `Assert-Case` and `Assert-Filters`:

- `StagesFilterAddsStageRows`: `Get-BenchmarkFilters @() $false $true` equals the gated filters followed by `'*ReadStage*', '*ParseDistinctDates', '*WriteStage*'`.
- `DefaultFiltersHaveNoStageRows`: the default list contains none of those three.
- `StageRowNeverGated`: a results set with `ReadStageResolved = 1e12` and no baseline entry exits 0 with 0 warnings.
- `GcColumnFormatsPerThousand`: a row with `Gen0Collections = 30, Gen1Collections = 12, Gen2Collections = 0, TotalOperations = 1000` formats as `30/12/0`; one with no `Memory` formats as `n/a`.
- `HistoryHeaderUpgradedOnce`: on a temp copy of a history file with the old seven-column header and two old rows, two appends leave exactly one header with `GCs/1k ops (0/1/2)`, one separator of eight cells, the two old rows unchanged, and two new eight-cell rows.

Run: `pwsh tools/Run-Benchmarks.ps1 -SelfTest`
Expected: the five new cases fail, the nine old ones pass.

- [ ] **Step 2: Implement the script changes**

- `$gatedFilters += '*MeasureRoundTrip'`.
- `$stageRows = @('ReadStageLines', 'ReadStageStructures', 'ReadStageMapped', 'ReadStageResolved', 'ParseDistinctDates', 'WriteStageFill', 'WriteStageToStream')`; their filters as in Step 1, added only with `-Stages` (and covered by `-All`). In the row loop a stage row gets `n/a (stage)` and no warning.
- `Format-GcCounts($b)`: `Gen{0,1,2}Collections * 1000 / TotalOperations`, each with format `0.##` (invariant culture), joined with `/`; `n/a` when `Memory` or `TotalOperations` is missing or 0.
- History: new header `| Date | Commit | Label | Benchmark | Mean | Allocated | GCs/1k ops (0/1/2) | vs gate |`. When the file exists and its header line lacks `GCs/1k ops`, replace that header line and the separator line below it, once, leaving every other line as it is. The intro paragraph of `history.md` gains one sentence saying the GC column starts with 2.1 Plan 1 and older rows have seven cells.

- [ ] **Step 3: Run the self-tests**

Run: `pwsh tools/Run-Benchmarks.ps1 -SelfTest`
Expected: 14 of 14 pass, exit code 0.

- [ ] **Step 4: Add `MeasureRoundTrip` to `ParserBenchmarks`**

```csharp
[Benchmark]
public string MeasureRoundTrip()
```

It reads `_gedcomBytes` with `GedcomDocumentReader.Read(stream, new GedcomReadOptions())` and returns `GedcomDocumentWriter.WriteToString(document, null, out _)`. Comment: the workload of design idea 3 (an unchanged read and write in the same version).

- [ ] **Step 5: Dry run, build, test, commit**

Run: `dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --filter '*MeasureRoundTrip' --job Dry` (exit 0), Release build 0 warnings, tests pass.

```bash
git add tests/Gedcom.Vector.Benchmarks/ParserBenchmarks.cs tools/Run-Benchmarks.ps1 docs/benchmarks/history.md
git commit -m "test: gate a round-trip benchmark, add stage rows and GC counts to the benchmark script"
```

- [ ] **Step 6 (controller, quiet machine): set the round-trip reference**

Run twice in one session: `pwsh tools/Run-Benchmarks.ps1 -Filter '*MeasureRoundTrip' -NoHistory`. Add `MeasureRoundTrip` to `baseline.json` `benchmarks` with `meanNs` and `gateReferenceNs` the lower mean and `allocatedBytes` from that run, and add one sentence to `description`: the row was added in 2.1 Plan 1 and its reference was measured at that plan's commit (name the commit). Then one default run with a label, which appends the history rows with the new column, and one `-Stages -NoHistory` run whose figures go to Task 5.

```bash
git add docs/benchmarks/baseline.json docs/benchmarks/history.md
git commit -m "chore: set the round-trip gate reference"
```

---

### Task 4: GC report mode

**Files:**
- Create: `tests/Gedcom.Vector.Benchmarks/GcReport.cs`
- Modify: `tests/Gedcom.Vector.Benchmarks/Program.cs`

**Interfaces:**
- Consumes: `BenchmarkData.CreateGedcom()`; `PrivateFileBenchmarks.IsConfigured` and its path lookup (reuse it; do not read the variable a second way).
- Produces: `dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --gc-report [--ops N]`, default `N = 200`.

- [ ] **Step 1: Route the mode in `Program.Main`**

If `args` starts with `--gc-report`, call `GcReport.Run(args)` and return its exit code; otherwise run BenchmarkDotNet as today.

- [ ] **Step 2: Implement `internal static class GcReport` with `public static int Run(string[] args)`**

Workloads, in order: `ReadDocument` (as `MeasureReadingDocument`), `ParseAdapter` (as `MeasureParsingGedcomVector`), `RoundTrip` (as `MeasureRoundTrip`), and `ReadPrivateFile` only when `PrivateFileBenchmarks.IsConfigured`. For each: 20 warm-up operations, `GC.Collect()` and `GC.WaitForPendingFinalizers()` once, then N timed operations, measuring the deltas of `GC.GetAllocatedBytesForCurrentThread()`, `GC.CollectionCount(0..2)`, `GC.GetTotalPauseDuration()` and wall time (`Stopwatch`).

Promoted bytes come from an `EventListener` enabled on `Microsoft-Windows-DotNETRuntime` with keyword `0x1` (GC) at `EventLevel.Informational`. Sum `TotalPromotedSize0 + TotalPromotedSize1` from each `GCHeapStats_V2` event raised during the timed loop, and count those events. After the loop, sleep 500 ms before reading the sums so the listener's thread catches up; mark the window closed so later events are ignored.

Print one markdown table:

`| Workload | Ops | Time/op | Alloc/op | GCs/1k ops (0/1/2) | Pause/op | Pause share | Promoted/op |`

`Pause share` is pause time over wall time. `Promoted/op` is the sum over N, or `incomplete (n of m GCs)` when the event count differs from the gen-0 collection delta (every GC counts in gen 0). The private row's label is `ReadPrivateFile`, and nothing about the file other than these numbers is printed.

- [ ] **Step 3: Run it on the public workloads**

Run: `dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --gc-report`
Expected: three rows, exit code 0. `Alloc/op` of `ReadDocument` is within 5% of 9,245,179 B (its BenchmarkDotNet figure); `Promoted/op` is a number, not `incomplete`, for at least `ReadDocument`. If it is `incomplete` on every row, raise the wait to 2 s once and report the result.

- [ ] **Step 4: Build, test, commit**

Release build 0 warnings; tests pass.

```bash
git add tests/Gedcom.Vector.Benchmarks/GcReport.cs tests/Gedcom.Vector.Benchmarks/Program.cs
git commit -m "test: add a GC report with pause time and promoted bytes per operation"
```

- [ ] **Step 5 (controller only): the private row**

Set the variable as in the private-corpus procedure, run `--gc-report`, remove the variable. Check: four rows, the fourth labelled `ReadPrivateFile`, only numbers, and the run without the variable has no fourth row. Keep the figures out of the repo.

---

### Task 5: Documentation and first stage figures

**Files:**
- Create: `docs/benchmarks/2026-12-16-stage-baseline.md` (rename to the date of the run if later)
- Modify: `docs/performance_roadmap.md` (a "Measuring by stage (2.1)" subsection)
- Modify: `README.md` (the run instructions in `## ⚡ Performance & Benchmarks`)

**Interfaces:**
- Consumes: the `-Stages` run and the public `--gc-report` run from Tasks 3 and 4.

- [ ] **Step 1: Write the stage baseline**

One table of the stage rows (mean, allocated, GCs per 1,000 ops), the differences that give each stage's cost (lines; structures; mapping without pointers; pointer resolution; the string; UTF-8 encoding), the public GC report table, the commit and the date. One sentence notes that the benchmark file has two distinct date texts and that `ParseDistinctDates` gives the uncached cost of 6,000 dates. No private figures.

- [ ] **Step 2: Roadmap and README**

The roadmap subsection says which row answers which question, that stage rows are ungated and run with `-Stages`, and where the GC report comes from. The README run instructions gain two commands, each in its own fenced block:

```powershell
pwsh tools/Run-Benchmarks.ps1 -Stages
```

```powershell
dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --gc-report
```

- [ ] **Step 3: Check and commit**

Run: `git diff --check` (clean); `grep -c "—"` on the three files gives 0; Release build 0 warnings.

```bash
git add docs/benchmarks/2026-12-16-stage-baseline.md docs/performance_roadmap.md README.md
git commit -m "docs: record the first stage figures and how to measure by stage"
```

---

## Rulings

1. **Planning and formatting of a write are not split.** `Fill` interleaves them record by record; splitting them needs a library change, which this plan does not make. The write is split into filling, making the string and encoding.
2. **Pause time and promoted bytes come from a report mode, not BenchmarkDotNet columns.** BenchmarkDotNet has no column for either; an in-process listener during a benchmark would distort the timed rows. The gen counts it already collects go in the history.
3. **The date checks are measured as uncached parsing.** The checks after a parse are comparisons; the parse is the cost the spec cites (Plan 4, +25%). The benchmark file's two distinct dates hide it, so it gets its own row.
