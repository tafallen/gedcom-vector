# Deferred Value Checks (2.1 Plan 2, issue #17) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A typed read no longer parses and checks every date, time and age; the checks run when the caller first reads `GedcomDocument.Diagnostics`, which then holds exactly the list 2.0.0 gave.

**Architecture:** A new public option `GedcomImportOptions.ValueChecks` (`OnAccess`, the 2.1 default; `Full`, the 2.0.0 behaviour; `None`). Under `OnAccess` the mapper queues one `PendingValueCheck` per date, time and age instead of parsing it, with the line, record xref, tag path and the position in the diagnostic list where its diagnostic would have gone. The first read of `GedcomDocument.Diagnostics` runs the queued checks and merges their diagnostics into the read's list at those positions, applying the `MaxDiagnostics` cap again, so the result equals the `Full` list item for item. Task 2 measures the ceiling (`None` against `Full`) before Task 3 builds `OnAccess`; if the ceiling misses the keep rule the plan stops there.

**Tech Stack:** .NET 10, C# 14, xUnit, BenchmarkDotNet, PowerShell 7.

**Spec:** `docs/superpowers/specs/2026-12-16-gv21-performance-design.md` (idea 2, sections 2, 3, 5 and 9). Issue: https://github.com/tafallen/gedcom-vector/issues/17.

## Global Constraints

- `net10.0`, `TreatWarningsAsErrors`, PublicAPI analyzers; every new public member goes in `src/Gedcom.Vector/PublicAPI.Unshipped.txt` and in `tests/Gedcom.Vector.Tests/ApiShapeTests.cs` where that file lists the type's members.
- Anti-goal: no diagnostic that 2.0.0 reports may go unreported. Under `OnAccess`, reading `GedcomDocument.Diagnostics` gives every diagnostic of the document at once.
- Anti-goal: no diagnostic or exception carries a value from the file.
- Anti-goal: a document that 2.0.0 allowed to be shared between threads stays safe to read from several threads, `Diagnostics` included.
- Anti-goal: no new package, no reflection, nothing that breaks Native AOT or trimming.
- Written output is byte-identical to 2.0.0 for the same document and write options.
- Each changed default is named in the 2.1 release notes with the option that restores 2.0.0 behaviour (`ValueChecks = GedcomValueChecks.Full`).
- The keep rule: a change stays only if a same-session A/B (two runs each side, lower means) shows at least 2% off its target row (`MeasureReadingDocument`) or 3% off its allocation, and no gated row more than 2% slower.
- Benchmarks run only on a quiet machine, as same-session comparisons.
- The private file is measured and tested locally only, by the controller, and never named in the repo, a commit or a dispatch prompt. Its figures stay out of the repo.
- No em-dash (U+2014) in any file this plan writes.
- Commits are conventional (`feat:`, `fix:`, `test:`, `docs:`, `chore:`) and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. A clean Release build and `dotnet test -c Release` pass before every commit.

## Rulings made while planning

1. **"On access" means the first read of `GedcomDocument.Diagnostics`, not the first read of each value.** Reporting from inside `GedcomDate.Kind` would mutate a public `List` from a getter on any thread, add a field to every value, and leave `Diagnostics` incomplete for a caller who looks at it first. The design allows "all at once when the caller asks"; reading `Diagnostics` is that request. Values still parse on first use, as in 2.0.0. Cost if wrong: a later plan adds per-value reporting; the option and its default stay.
2. **Only date, time and age checks are deferred.** Pointer checks run in pointer resolution, which the model needs anyway; enum, cardinality and structure checks cost no parse. Cost if wrong: a small further gain left for a later plan.
3. **The merged list equals the `Full` list exactly**, cap included: same items, same order, same truncation count. Equality, not just "nothing lost", is what the tests can pin.
4. **A read with a collector bag (the converter) always runs `Full`**, since its diagnostics go to a report, not a document.
5. **`GedcomImportAdapter` no longer forces the checks to log a count.** It reads `document.Diagnostics.Count` for its log line only when Information logging is enabled. With logging on, a read pays for the checks at once, as in 2.0.0.

## Review Focus

1. A file whose diagnostics reach `MaxDiagnostics`: the `OnAccess` list must equal the `Full` list, truncation entry and its count included.
2. Two threads reading `Diagnostics` of a fresh document at once: one merge, one list instance, no exception.
3. A caller who replaces an event's date before reading `Diagnostics`: the diagnostics describe the file as read, as in 2.0.0.
4. A 5.5.1 file with xrefs containing spaces (the reader reads twice): the queued checks of the first read are discarded with it.
5. A document from `GedcomBuilder` or `new GedcomDocument()`: no deferred checks, `Diagnostics` behaves exactly as in 2.0.0.

---

### Task 1: Read-with-diagnostics benchmark row and its reference

No library change. The row that a caller who always reads diagnostics pays for, gated from the start so `OnAccess` cannot quietly make that workload slower.

**Files:**
- Modify: `tests/Gedcom.Vector.Benchmarks/ParserBenchmarks.cs`
- Modify: `tools/Run-Benchmarks.ps1`
- Modify: `docs/benchmarks/baseline.json`, `docs/benchmarks/history.md`

**Interfaces:**
- Produces: benchmark row `MeasureReadingWithDiagnostics` returning `int`, gated filter `'*MeasureReadingWithDiagnostics'`.

- [ ] **Step 1: Add the row** to `ParserBenchmarks`, beside `MeasureReadingDocument`: read `_gedcomBytes` with `GedcomDocumentReader.Read(stream, new GedcomReadOptions())` and return `document.Diagnostics.Count`.
- [ ] **Step 2: Gate it.** Append `'*MeasureReadingWithDiagnostics'` to the second `$gatedFilters +=` line of `tools/Run-Benchmarks.ps1`. Run `pwsh tools/Run-Benchmarks.ps1 -SelfTest`. Expected: every case passes (15 of 15).
- [ ] **Step 3: Measure the reference** on a quiet machine, two runs at this task's base commit: `pwsh -Command "& ./tools/Run-Benchmarks.ps1 -Filter '*MeasureReadingWithDiagnostics','*MeasureReadingDocument' -NoHistory"`. Expected: both rows present; `MeasureReadingWithDiagnostics` within 3% of `MeasureReadingDocument` (today both run every check).
- [ ] **Step 4: Record it.** Add `"MeasureReadingWithDiagnostics": {"meanNs": <lower mean>, "gateReferenceNs": <lower mean>, "allocatedBytes": <its bytes>}` to `docs/benchmarks/baseline.json`, and extend its description with "added in 2.1 Plan 2, reference measured at <base7>".
- [ ] **Step 5: Build, test, commit.** `dotnet build -c Release` (0 warnings), `dotnet test -c Release` (all pass).

```bash
git add tests/Gedcom.Vector.Benchmarks/ParserBenchmarks.cs tools/Run-Benchmarks.ps1 docs/benchmarks/baseline.json
git commit -m "test: add a gated benchmark of a read that also reads its diagnostics"
```

### Task 2: The option, `Full` and `None`, and the ceiling

**Files:**
- Create: `src/Gedcom.Vector/GedcomValueChecks.cs`
- Modify: `src/Gedcom.Vector/GedcomImportOptions.cs`, `src/Gedcom.Vector/GedcomImportAdapter.cs`, `src/Gedcom.Vector/Parsing/GedcomReadOptions.cs`, `src/Gedcom.Vector/Parsing/GedcomDocumentReader.cs`, `src/Gedcom.Vector/Parsing/Mapping/MapContext.cs`, `src/Gedcom.Vector/Parsing/Mapping/ValueChecks.cs`, `src/Gedcom.Vector/Parsing/Mapping/CommonMaps.cs` (`MapDate`), `EventMaps.cs:415`, `FamilyMaps.cs:242`, `PublicAPI.Unshipped.txt`
- Modify: `tests/Gedcom.Vector.Benchmarks/ReadStageBenchmarks.cs`, `tools/Run-Benchmarks.ps1`
- Test: `tests/Gedcom.Vector.Tests/Mapping/ValueChecksOptionTests.cs` (new), `tests/Gedcom.Vector.Tests/ApiShapeTests.cs`

**Interfaces:**
- Produces (public): `namespace Gedcom.Vector; public enum GedcomValueChecks { OnAccess = 0, Full = 1, None = 2 }`; `GedcomImportOptions.ValueChecks { get; set; }`, default `GedcomValueChecks.Full` in this task (Task 3 changes it to `OnAccess`).
- Produces (internal): `GedcomReadOptions.ValueChecks { get; init; }` (default `Full` in this task); `MapContext.ValueChecks { get; init; } = GedcomValueChecks.Full`; pure functions `ValueChecks.DateCode(GedcomDate date, string typeId, GedcomSpecVersion version) -> GedcomDiagnosticCode?`, `TimeCode(GedcomTime, GedcomSpecVersion) -> GedcomDiagnosticCode?`, `AgeCode(GedcomAge, GedcomSpecVersion) -> GedcomDiagnosticCode?`, which return what `CheckDate`, `CheckTime` and `CheckAge` report today, in the same order of precedence. Every call site goes through `MapContext.CheckDate(GedcomDate, GedcomStructure at, string typeId)`, `CheckTime(GedcomTime, GedcomStructure at)`, `CheckAge(GedcomAge, GedcomStructure at)`, which switch on `ValueChecks`.

- [ ] **Step 1: Write the failing tests** in `ValueChecksOptionTests` (each reads a small 5.5.1 text through `GedcomImportAdapter` with `Options.Create(new GedcomImportOptions { ValueChecks = ... })` and the `NullLogger`):
  - `Full_ReportsUnparsedDate`: `1 BIRT` / `2 DATE not a date` gives one `UnparsedDate` with the `DATE` line, the record xref and tag path `INDI.BIRT.DATE`.
  - `None_ReportsNoValueDiagnostic`: same text gives no 3011 to 3015 code, and the date's `Raw` is `"not a date"` and its `Kind` is `Unparsed`.
  - `None_LeavesDatesUnparsed`: after the read, `date.CachedParse` is null.
  - `None_KeepsOtherDiagnostics`: an unknown standard tag in the same file still gives its 3001 diagnostic.
  - `DefaultIsFull_ForNow` asserts `new GedcomImportOptions().ValueChecks == GedcomValueChecks.Full` (Task 3 flips this assertion).
  - In `ApiShapeTests`, the import options members include `ValueChecks`.
- [ ] **Step 2: Run them.** `dotnet test -c Release --filter "FullyQualifiedName~ValueChecksOptionTests|FullyQualifiedName~ApiShapeTests"`. Expected: build fails, `GedcomValueChecks` not found.
- [ ] **Step 3: Implement.** Enum with XML docs (OnAccess: checks run when `Diagnostics` is first read; Full: during the read, as in 2.0.0; None: never, values still parse on first use). `GedcomImportAdapter` passes the option into its `GedcomReadOptions`. `GedcomDocumentReader.Read` gives the `MapContext` `options.ValueChecks`, or `Full` when `collector` is not null (Ruling 4). Under `Full` the `MapContext.Check*` methods call `ParseDate` (dates only) and report the code at `at`, exactly as today; under `None` they do neither. `ValueChecks.Check*` become the pure `*Code` functions.
- [ ] **Step 4: Run the tests.** Same command. Expected: PASS. Then `dotnet test -c Release`. Expected: all pass.
- [ ] **Step 5: Add the ceiling row.** In `ReadStageBenchmarks`, give `Map` a `GedcomValueChecks checks` parameter passed to the `MapContext`, keep `ReadStageResolved` on `Full`, and add `ReadStageResolvedNoChecks` (`None`). Its GlobalSetup self-check: the individual and family counts equal those of `ReadStageResolved`. Add `'ReadStageResolvedNoChecks'` to `$stageRows`; `-SelfTest` passes.
- [ ] **Step 6: Commit.**

```bash
git add src tests tools
git commit -m "feat: add GedcomImportOptions.ValueChecks with Full and None"
```

- [ ] **Step 7: The ceiling gate.** On a quiet machine, two runs: `pwsh -Command "& ./tools/Run-Benchmarks.ps1 -Filter '*ReadStageResolved*' -NoHistory"`. Ledger both means. **If `ReadStageResolvedNoChecks` is not at least 2% faster than `ReadStageResolved` (lower means), and not at least 3% lower in allocation, stop the plan here** and report to the user: Tasks 1 and 2 stand (the option ships with `Full` as default, `None` available), Task 3 and 4 are not worth building. Otherwise continue.

### Task 3: `OnAccess`

**Files:**
- Create: `src/Gedcom.Vector/Parsing/Mapping/PendingValueCheck.cs`, `src/Gedcom.Vector/Parsing/Mapping/DeferredValueChecks.cs`, `src/Gedcom.Vector/Parsing/Mapping/DateParseCache.cs`
- Modify: `MapContext.cs` (the date cache moves to `DateParseCache`; `OnAccess` branch of `Check*`), `Diagnostics/DiagnosticBag.cs`, `Model/GedcomDocument.cs`, `Parsing/GedcomDocumentReader.cs`, `GedcomImportAdapter.cs`, `GedcomImportOptions.cs`, `GedcomReadOptions.cs`
- Modify: `tests/Gedcom.Vector.Benchmarks/ReadStageBenchmarks.cs`
- Test: `tests/Gedcom.Vector.Tests/Mapping/DeferredValueChecksTests.cs` (new), `ValueChecksOptionTests.cs`, `Mapping/DateValueMappingTests.cs:150`, `GedcomImportAdapterLoggingTests.cs`

**Interfaces:**
- Consumes: Task 2's `GedcomValueChecks`, `ValueChecks.*Code`, `MapContext.Check*`.
- Produces:
  - `internal readonly record struct PendingValueCheck(object Value, string TypeId, GedcomSpecVersion Version, int? Line, string? RecordXref, string? Path, string? Tag, int Position)`: `Value` is the `GedcomDate`, `GedcomTime` or `GedcomAge` as mapped; `Path` from `InternPath(at.Tag)`, or null when `Diagnostics.IsFull` then; `Tag` from `DiagnosticArguments.SafeTag`; `Position` is `DiagnosticBag.Position` when queued.
  - `MapContext.PendingValueChecks` (`ChunkedList<PendingValueCheck>`, empty unless `OnAccess`).
  - `DiagnosticBag.Position` (items stored, the truncation entry not counted), `DiagnosticBag.Max`, `DiagnosticBag.AddExisting(GedcomDiagnostic diagnostic)` (stores or suppresses it under the same cap rules as `Add`), `DiagnosticBag.AddSuppressed(int count)`.
  - `internal sealed class DeferredValueChecks(DiagnosticBag readBag, ChunkedList<PendingValueCheck> pending)` with `List<GedcomDiagnostic> Apply()`.
  - `DateParseCache` with `void Parse(GedcomDate date)`: the current `MapContext.ParseDate` body and its 16,384 limit, used by `Full` mapping and by `Apply`.
  - `GedcomDocument.DeferDiagnostics(DeferredValueChecks deferred)` (internal).

**The merge (`Apply`).** Not determined by the signature, so fixed here:

```text
bag = new DiagnosticBag(readBag.Max)
read = readBag stored items without the truncation entry; p = 0
for i in 0..read.Count:
    while p < pending.Count and pending[p].Position == i: run check p; if it gives a code,
        bag.Add(code, line, recordXref, path, tag); p++
    if i < read.Count: bag.AddExisting(read[i])
bag.AddSuppressed(readBag.SuppressedCount)
return new List(bag.Items)
```

Checks run in queue order (queue order is mapping order, and positions never decrease). Read-time suppressed items would have been suppressed under `Full` too, since at least `Max` counted items precede each of them.

- [ ] **Step 1: Write the failing tests** in `DeferredValueChecksTests`. A helper reads a text twice, with `Full` and with `OnAccess`, and compares the diagnostic lists by `(Code, Severity, Message, Line, RecordXref, TagPath)`:
  - `OnAccess_EqualsFull_SmallFile`: a 5.5.1 file with an unparsed date, a 7.0-only date form, a bad time, a bad age, a non-sortable date and an unknown tag interleaved across three records.
  - `OnAccess_EqualsFull_AtTheCap`: the same file with `MaxDiagnostics = 3`, and with 4 and 5 (Review Focus 1).
  - `OnAccess_EqualsFull_PublicCorpus`: every file the corpus round-trip tests enumerate, read both ways, lists equal.
  - `OnAccess_ParsesNothingDuringRead`: right after the read, every date's `CachedParse` is null; after reading `Diagnostics`, equal date texts share one parse (`Assert.Same`).
  - `OnAccess_ConcurrentFirstReads`: 8 tasks read `Diagnostics` of one fresh document behind a `Barrier`; all get the same `List` instance, equal to the `Full` list (Review Focus 2).
  - `OnAccess_DiagnosticsDescribeTheFileAsRead`: replace the first event's `Date` with `new GedcomDate("1 JAN 1900")` before reading `Diagnostics`; the unparsed-date diagnostic is still there (Review Focus 3).
  - `OnAccess_SpacedXrefsReadTwice`: a 5.5.1 file with `@I 1@` xrefs and an unparsed date; the list equals `Full` and holds one `UnparsedDate` (Review Focus 4).
  - `BuiltDocument_HasNoDeferredChecks`: `new GedcomDocument().Diagnostics` is empty, and a `GedcomBuilder` document's `Diagnostics` behaves as before (Review Focus 5).
  - In `ValueChecksOptionTests`, `DefaultIsFull_ForNow` becomes `DefaultIsOnAccess` for both `GedcomImportOptions` and `GedcomReadOptions`.
  - `DateValueMappingTests:150` (shared parse right after a read) sets `ValueChecks = GedcomValueChecks.Full`.
  - In `GedcomImportAdapterLoggingTests`: with a logger whose Information level is off, a parse leaves every date's `CachedParse` null; with it on, the log line's count equals the `Full` count.
- [ ] **Step 2: Run them.** `dotnet test -c Release --filter "FullyQualifiedName~DeferredValueChecks|FullyQualifiedName~ValueChecksOption|FullyQualifiedName~DateValueMapping|FullyQualifiedName~ImportAdapterLogging"`. Expected: build fails on the missing types.
- [ ] **Step 3: Implement** to the Interfaces block. `GedcomDocument.Diagnostics`: when no checks are deferred, exactly today's `_diagnostics ??= []`; otherwise lock on the `DeferredValueChecks`, re-check, set `_diagnostics = deferred.Apply()`, then clear the deferred field with `Volatile.Write`. `DiagnosticsOrNull` applies pending checks first. `GedcomDocumentReader.Read`, when `collector` is null: if the final read's context queued checks, `DeferDiagnostics(new DeferredValueChecks(diagnostics, context.PendingValueChecks))`, else today's `AddRange`. `GedcomImportAdapter.Parsed` logs only inside `if (_logger.IsEnabled(LogLevel.Information))` (Ruling 5). Defaults become `OnAccess`. `ReadStageBenchmarks.Map` uses `new GedcomReadOptions().ValueChecks` for `ReadStageMapped` and `ReadStageResolved` and defers like the reader; its self-check compares `document.Diagnostics.Count` with the real read's.
- [ ] **Step 4: Run the tests.** Same filter: PASS. Then `dotnet test -c Release`: all pass. Then the controller alone runs the private corpus tests locally (env var set, output to a scratch file, env var removed, only the Passed!/Failed! line printed).
- [ ] **Step 5: Commit.**

```bash
git add src tests
git commit -m "feat: run date, time and age checks when Diagnostics is first read, the new default"
```

### Task 4: The keep rule, figures and docs

**Files:**
- Modify: `docs/benchmarks/baseline.json`, `docs/benchmarks/history.md`, `docs/benchmarks/2026-12-16-stage-baseline.md` (a "2.1 Plan 2" section), `README.md` (Configuration Options table, Diagnostics paragraph), `CHANGELOG.md` (an `## [Unreleased]` section), `docs/performance_roadmap.md`
- Create: `docs/release-notes/2.1.0.md`

- [ ] **Step 1: A/B.** Quiet machine, same session, two runs each side: Task 2's commit (`Full` default) against Task 3's, gated set plus `-Stages`. Expected under the keep rule: `MeasureReadingDocument` at least 2% faster or 3% lower in allocation; no gated row more than 2% slower, `MeasureReadingWithDiagnostics` included. Ledger both sides' means.
- [ ] **Step 2: If the rule fails,** set the default back to `Full` in both options (one commit, tests flipped), keep `OnAccess` available, and report the figures. Otherwise lower the `gateReferenceNs` of each improved gated row to its new lower mean.
- [ ] **Step 3: The private file**, controller only, locally: `--gc-report` and `MeasureReadingPrivateFile` both sides. Figures go to the user in chat, never into the repo.
- [ ] **Step 4: Record.** Run the gated set once more with history on, label "2.1 Plan 2 (deferred value checks)". Add the stage figures to the stage baseline document.
- [ ] **Step 5: Docs.** README: a `ValueChecks` row (`GedcomValueChecks`, `OnAccess`, what each value does) and one sentence in Diagnostics that date, time and age diagnostics are added on the first read of `Diagnostics`. `docs/release-notes/2.1.0.md`: a "Changed defaults" section naming `ValueChecks` and `ValueChecks = GedcomValueChecks.Full` as the restore, the logging behaviour of Ruling 5, and the measured gain. `CHANGELOG.md` `[Unreleased]`: Added (`ValueChecks`), Changed (the default). Roadmap: Plan 2 row.
- [ ] **Step 6: Build, test, commit.**

```bash
git add docs README.md CHANGELOG.md
git commit -m "docs: record deferred value checks, their figures and the changed default"
```
