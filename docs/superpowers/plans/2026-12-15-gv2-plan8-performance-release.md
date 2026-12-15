# Gedcom.Vector 2.0 Plan 8: Performance and Release Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make reading and writing as fast as the known levers allow, set a new benchmark gate on the 2.0 figures, and make the repository ready to tag `v2.0.0`.

**Architecture:** First the benchmark tooling learns to fail on a gated row and to record a 2.0 gate. Then the reader and the writer get measured, one change at a time: a change stays only if a same-session A/B shows the gain the task names. The resulting figures become the new `baseline.json`. Last, version, release notes, changelog, README and CI are brought to 2.0.0. Tagging, and so publishing to NuGet, stays with the user.

**Tech Stack:** .NET 10, BenchmarkDotNet, xUnit, PowerShell 7, GitHub Actions.

**Spec:** `docs/superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md`, section 8 and section 9 step 10. Roadmap: `2026-11-21-gv2-roadmap.md`, row 8 and every item marked "Plan 8". Section 8's target (every benchmark within 10% of the 1.3.2 baseline) is replaced by the user's decision of 2026-12-15 below.

## User decision (2026-12-15)

The 10% gate against 1.3.2 is out of reach without making the typed model optional (parse 15 ms against 3.3 ms, export 6.5 ms against 1.5 ms). Plan 8 does the known speed-ups, measures the result and makes it the new gate: from then on, a gated benchmark more than 10% over its 2.0 reference fails `tools/Run-Benchmarks.ps1`. The release notes state the cost against 1.x. The writer allocation gate (section 8) stays as it is.

## Global Constraints

- **Platform and analyzers:** `net10.0` only, `TreatWarningsAsErrors=true`. A warning is a bug, never suppressed. Library code stays free of reflection and IL warnings.
- **Dependencies:** no new package in the library. `Microsoft.Extensions.*` abstractions only.
- **Public API:** no change is planned. One that a task needs goes into `PublicAPI.Unshipped.txt` and gets a ruling. Task 7 moves the whole surface to `PublicAPI.Shipped.txt`.
- **Behaviour:** a speed change changes no output. Every test passes unchanged; a test may be added, never weakened.
- **Benchmarks:** only on a quiet machine (no agents or builds running), and only as same-session comparisons: the laptop drifts by up to 30% between sessions. A gain is claimed only from a same-session A/B of the task's start and end commits, two runs each, and stated as the lower mean of each side.
- **Private corpus:** only the controller runs the private tests and the private benchmark, locally, and prints only counts and times. No name or path of a private file in the repo, a commit or a dispatch prompt. Benchmark output must not hold a payload value.
- **Publishing:** no tag is pushed. A `v*.*.*` tag publishes to NuGet; the user does that.
- **Text and commits:** no em-dashes. Conventional prefixes. Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Before every commit:** `dotnet build` warning-free and `dotnet test` green. Test names are PascalCase without underscores.

## Keep rule (Tasks 2 to 4)

Each listed change is made on its own, A/B-measured against the commit before it, and kept only if it meets its threshold; otherwise it is reverted and gets a "Tried and dropped" row in `docs/performance_roadmap.md` with the figures. A correctness fix is kept whatever its speed. The thresholds are lower means, same session: a speed change must take at least 2% off the benchmark it targets, or at least 3% off its allocation, and must not make another gated row more than 2% slower.

## Review Focus

- A gated row over +10% of its 2.0 reference: the script exits non-zero and still writes the history row, so the evidence is kept. Task 1.
- A recycled raw node that something still holds (an extension, a kept record, line accounting): its content changes after mapping. Task 3 pins it with a test that compares every kept extension's text before and after the rest of the read.
- A write that throws after renting pooled arrays: the arrays go back to the pool, and the next write is not slower or larger. Task 4.
- A date in the Hebrew calendar near a year boundary: the cached new year gives the same day numbers as before. Task 2.
- The 2.0.0 package: its Description, version and README match what NuGet will show, and the PublicAPI files build clean with everything shipped. Task 7.

---

### Task 1: Benchmark tooling and the 2.0 gate

**Files:**
- Modify: `tools/Run-Benchmarks.ps1`, `docs/benchmarks/baseline.json`, `docs/benchmarks/history.md` (header text only)
- Create: `tests/Gedcom.Vector.Benchmarks/PrivateFileBenchmarks.cs`
- Modify: `docs/benchmarks/2026-11-22-export-gc-investigation.md` (third table row: -6.6% is rounded to -7%, not -6%)

**Interfaces:**
- Produces: `baseline.json` schema 2, used by Task 5:
  `{ "schema": 2, "description": ..., "commit": "<sha>", "benchmarks": { "<name>": { "meanNs": <double>, "gateReferenceNs": <double|null>, "allocatedBytes": <long> } }, "start1x": { "commit": "08070d2", "benchmarks": { ...the present entries... } } }`.
  `start1x` keeps today's 1.3.2 references for the record; the script never gates on it.
- Produces: exit codes of `Run-Benchmarks.ps1`: 0 ok, 1 a run or parse failure (as today), 3 one or more gated rows over +10%. The history row is written before the exit.
- Produces: `MeasureReadingPrivateFile` and `MeasureWritingPrivateFile` in `PrivateFileBenchmarks`, read from `GEDCOM_VECTOR_PRIVATE_CORPUS` (first path of the list). Without the variable the class reports no benchmarks (BenchmarkDotNet `[GlobalSetup]` throws nothing; use a filter-time check so `--filter *` still runs clean). Never in `$gatedFilters`, never in CI.

- [ ] **Step 1:** Add `-SelfTest` cases to the script, or a small Pester-free test mode, that feed a canned BenchmarkDotNet JSON report: one row at +11% gives exit 3 and one warning, a row at +9% gives exit 0, an ungated row is never gated, a `start1x` entry is never read. Run them; they fail.
- [ ] **Step 2:** Implement exit code 3 and schema 2 (reading schema 1 files still works, for old checkouts). Do the roadmap's clarity items: rename the local `$commit` to `$commitLabel`; take the commit stamp before the run, not after; a run that appends rows to `history.md` marks `-dirty` only from tracked changes made before the run; capture the BenchmarkDotNet console output to a log file beside the results instead of losing it on failure.
- [ ] **Step 3:** Move `MeasureWritingDocument` and `MeasureConvertingDocument` from `$ungated` into the gated set; their 2.0 references come in Task 5. Until then they have `gateReferenceNs: null` and print `n/a`.
- [ ] **Step 4:** Add `PrivateFileBenchmarks`. It prints nothing but BenchmarkDotNet's own table. The controller runs it once to check it works and that no output line holds file text.
- [ ] **Step 5:** Update the history header to say rows over +10% fail the script since Plan 8. Fix the rounding in the investigation doc. Run the self-test cases: pass. Commit: `build: gate benchmarks on 2.0 references and add a private-file benchmark`.
- [ ] **Step 6 (controller):** On a quiet machine, record the Plan 8 start row: `pwsh tools/Run-Benchmarks.ps1 -Label "Plan 8 start"` at the Task 1 commit, and the same at `3c0ff61` (1.x code on .NET 10) in the same session, for Task 5's table.

### Task 2: Small read and date costs

**Files:**
- Modify: `src/Gedcom.Vector/Dates/HebrewCalendarMath.cs`, `src/Gedcom.Vector/Parsing/GedcomStructureReader.cs`, `src/Gedcom.Vector/Model/GedcomStructure.cs`, `src/Gedcom.Vector/Parsing/Mapping/MapContext.cs` (and whatever file builds a tag path per queued pointer)
- Test: `tests/Gedcom.Vector.Tests/Dates/HebrewCalendarTests.cs`, `tests/Gedcom.Vector.Tests/Parsing/` (existing files of each area)

Each item is one commit, under the keep rule, except the two correctness items, which are kept anyway.

- [ ] **Hebrew new year.** `ToJdn` recomputes `NewYear` about 100 times per conversion. Compute `NewYear(year)` and `NewYear(year + 1)` once per call and pass them down, with no static or thread-static state. Test first: `HebrewDayNumbersMatchTheOldFormulaAcrossYearBoundaries` runs every day of the Hebrew years 1, 2 and 5759 to 5762 through `CalendarMath` and through the present formula, copied into the test as an oracle, and asserts equal day numbers. Benchmark: a new micro benchmark `ParseHebrewDates` (1,000 distinct Hebrew dates) in `ParserBenchmarks`, ungated.
- [ ] **Tag path after the cap.** `GedcomStructureReader.BuildPath` and the writer's `BuildPath` build a path even when the diagnostic is then suppressed. Build it only when `DiagnosticBag.IsFullFor(code)` is false, as `WriteContext.cs:515` already does. Test: `NoPathIsBuiltForASuppressedDiagnostic`, with a bag of capacity 1, asserts the suppressed count and that a counting path builder hook (internal, test-only `PathsBuilt`) did not grow. Keep rule: allocation on a file with 10,000 Info diagnostics.
- [ ] **Tag paths per queued pointer and on Info diagnostics.** Build the path lazily from the parent chain when the diagnostic is raised, not when the pointer is queued. Test: the existing pointer diagnostics tests pass with the same paths.
- [ ] **`ParseGedcomText` (correctness).** It uses an unbounded diagnostic bag and parses a whole second record before it rejects the text. Give it a bag with the default `MaxDiagnostics`, and reject as soon as a second level-0 line is read. Tests: `ParseGedcomTextRejectsASecondRecordAtItsFirstLine` (on a 10,000-line text, the exception message names line 2, and an internal test-only counter `LinesRead` is 2), and `ParseGedcomTextCapsItsDiagnostics`.
- [ ] **Diagnostic order under the cap.** 3008 duplicates are raised last and so dropped first. Rule: keep raise order (Plan 6 Ruling 5) and document it on `GedcomImportOptions.MaxDiagnostics`. No code change unless the doc comment already says otherwise.
- [ ] Commit each item: `perf: ...` or `fix: ...`. Ledger: the A/B figures for each.

### Task 3: Recycle raw nodes once a record is mapped

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/GedcomStructureReader.cs`, `src/Gedcom.Vector/Parsing/Mapping/MapContext.cs`, the mappers that keep a raw node (extensions, `ExtensionRecord`, line accounting)
- Create: `src/Gedcom.Vector/Parsing/RawNodePool.cs`
- Test: `tests/Gedcom.Vector.Tests/Parsing/RawNodePoolTests.cs`

**Interfaces:**
- Produces: `internal sealed class RawNodePool` with `GedcomStructure Rent()`, `void ReturnTree(GedcomStructure root)` and `void Keep(GedcomStructure node)`. A kept node and all its descendants are never returned. `ReturnTree` skips kept subtrees.

The roadmap estimates 1.5 to 3 ms off `MeasureReadingDocument` (about 45% of a read is GC pause). Threshold for this task: at least 1 ms or 7% off `MeasureReadingDocument`, else drop it whole and record why.

- [ ] **Step 1:** Write `EveryKeptStructureIsUnchangedAfterTheRead`: read each smoke file and each committed public corpus file with the pool on, write every extension, `ExtensionRecord` and kept raw structure to text with `ToGedcomText` at the moment it is kept and again after the read; the two texts are equal. Run it with a pool that returns everything (no `Keep` calls): it fails.
- [ ] **Step 2:** Find every place that holds a raw node past its record's mapping (grep for every field, list and model member of type `GedcomStructure`, and every `Children` reference taken by the mapper). Each calls `Keep`. List them in the task report.
- [ ] **Step 3:** Pool the nodes and their children arrays per read (one pool per `Parse` call, no static state; `ParseParallelAsync` gets one per file). Run the full suite with `GEDCOM_VECTOR_REQUIRE_CORPUS=1`, and the controller runs the private tests.
- [ ] **Step 4:** A/B against the Task 2 end. Keep or drop by the threshold. Commit: `perf: reuse raw nodes once a record is mapped`, or revert and commit the roadmap row: `docs: record the raw node pool as tried and dropped`.

### Task 4: Write speed

**Files:**
- Modify: `src/Gedcom.Vector/Writing/WriteQueue.cs`, `src/Gedcom.Vector/Writing/GedcomLineWriter.cs`, `src/Gedcom.Vector/Writing/WriteContext.cs`, others the profile names
- Test: `tests/Gedcom.Vector.Tests/Writing/` (existing files)

- [ ] **Step 1 (profile):** Profile `MeasureWritingDocument` with `dotnet-trace` or BenchmarkDotNet's `EventPipeProfiler` (both local tools, no package added to the library). Put the top five costs, with their share, in the task report. Pick the changes from that list; each is one commit under the keep rule.
- [ ] **Step 2 (pooled `WriteItem` arrays):** a huge document leaves about 8 MB in `ArrayPool.Shared`. Return arrays over 1 MiB to nobody (let them be collected) and pool only smaller ones. Test: `AHugeWriteLeavesNoLargeArrayInThePool` writes a 200,000-individual document and asserts that an internal test-only counter `LargeArraysNotReturned` grew and that no array over 1 MiB was returned to the pool. Test: `AWriteThatThrowsReturnsItsArrays`: a stream that throws on the third write; the next write of the same document allocates no more than the first one did, within 1%.
- [ ] **Step 3 (fold budget, correctness):** the `@` fold-budget reservation also applies to unescaped `@#` text, so 4004 can fire for a line exactly at the limit. Test first: `ALineOfExactlyTheLimitWithAnEscapeIsNotReported`, for 5.5.1 at `MaxLineLength` 255 with a value that ends at column 255 and holds `@#DJULIAN@`: no 4004, and the written line has 255 characters. Fix in `GedcomLineWriter.cs`.
- [ ] **Step 4:** Run the writer allocation budget tests (`ExportAllocationBudgetTests`): unchanged or lower. Commit each change.

### Task 5: The 2.0 gate and the speed documents

**Files:**
- Modify: `docs/benchmarks/baseline.json`, `docs/benchmarks/history.md`, `docs/performance_roadmap.md`, `README.md` (Performance section), `docs/release-notes/2.0.0.md` (a "Speed in 2.0.0" section), `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`

**Interfaces:**
- Consumes: Task 1's schema 2 and exit code 3.

- [ ] **Step 1 (controller, quiet machine):** in one session, run `Run-Benchmarks.ps1 -All` twice at the Task 4 end commit and twice at `3c0ff61`. Take the lower mean of each pair.
- [ ] **Step 2:** Write `baseline.json` schema 2: `commit` is the Task 4 end commit; each gated 2.0 benchmark gets `meanNs` and `gateReferenceNs` equal to its lower mean, and its allocated bytes; `start1x` keeps the old entries. The export rows' special rule (lower of .NET 8 start and .NET 10 baseline) moves into `start1x` with them and its text in `description` says so.
- [ ] **Step 3:** Run the script once more in the same session: exit 0, every gated row within 10%.
- [ ] **Step 4:** Write the speed table (1.x against 2.0.0, same session: parse, export, convert, context, children query, and allocation) into the release notes, README and `performance_roadmap.md`, with a sentence on why 2.0 costs more (the full model, every structure kept, every date and pointer checked) and what Plan 8 changed, in figures from Tasks 2 to 4. The roadmap row 8 and the Plan 8 items get their outcome.
- [ ] **Step 5:** Commit: `docs: set the 2.0 benchmark gate and record the speed of 2.0.0`.

### Task 6: CI actions on Node.js 24

**Files:**
- Modify: `.github/workflows/ci.yml`, `.github/workflows/publish.yml`

- [ ] **Step 1:** For each action used (`actions/checkout`, `actions/setup-dotnet`, `actions/upload-artifact`, `actions/cache`, `NuGet/login`), find the newest major whose `action.yml` has `runs.using: node24` (`gh api repos/<owner>/<action>/contents/action.yml?ref=<tag>`). Pin that major tag, as today (`@v5`, not a SHA). An action with no such major stays and is named in the report.
- [ ] **Step 2:** Read each new major's release notes for breaking changes that touch our inputs (for example `upload-artifact` names, `cache` keys, `checkout` credentials: keep `persist-credentials: false` in the corpus job). Adjust inputs where needed.
- [ ] **Step 3:** No local run can prove a workflow. The controller pushes only when the user asks; until then the report says the jobs are unverified. Commit: `ci: move the actions to their Node.js 24 majors`.

### Task 7: Release 2.0.0 (everything but the tag)

**Files:**
- Modify: `src/Gedcom.Vector/Gedcom.Vector.csproj` (`Version` 2.0.0, `Description`), `src/Gedcom.Vector/PublicAPI.Shipped.txt`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`, `README.md`, `docs/release-notes/2.0.0.md`, `docs/architecture.md`
- Create: `CHANGELOG.md`

- [ ] **Step 1 (API list first):** before moving anything, derive the public API change list from `git diff v1.3.2 -- src/Gedcom.Vector/PublicAPI.*.txt` and today's `Unshipped` (its `*REMOVED*` lines are the removals). Check that every removed 1.x type and member appears in the release notes' migration table or in a removal list, and every added type in a section; add what is missing. Check the roadmap's "Plan 8 release notes" items one by one (`GedcomEnumValue<TEnum>` and its factories; `Header.Format` with `GedcomFormat` and `GedcomForm`; `IndividualAttributeStructure` and `FamilyAttributeStructure`; no `Family.ChildCount`; codes 3001 to 3015; `LineWithoutLevelUnplaced` a Warning; the `GedcomDate` members `Kind`, `Start`, `End`, `TextPhrase`, `SortRange`, `IsSortable`, `IsValidIn`; `GedcomDateKind.Empty`; the calendar as `GedcomEnumValue<GedcomCalendar>`; French Republican leap years III, VII and XI; parsed members of `GedcomTime` and `GedcomAge`; records' `ToString`; the validity rules for extension epochs, `B.C.` and age bounds). Each goes in once, under the topic it belongs to.
- [ ] **Step 2:** Restructure `docs/release-notes/2.0.0.md` for a reader of 2.0.0, not of the plans: a top section "2.0.0" with what 2.0 is, the breaking changes, the migration table, new features, the diagnostic codes (one table of every code 1xxx to 9001 with name, severity and when), speed (from Task 5) and known limits (Windows-1250 under `ANSI`/`ANSEL`, no validator for 5.5.1 output, the 2.1 candidates). The per-plan sections move below a heading "Development history" unchanged, so nothing is lost. No em-dashes.
- [ ] **Step 3:** `CHANGELOG.md` in Keep a Changelog form: `## [2.0.0] - unreleased` with Added, Changed, Removed and Fixed, each a short list linking into the release notes; `## [2.0.0-preview.1] - 2026-12-05`; and one line pointing to the git tags for 1.x.
- [ ] **Step 4:** `Description`: drop "no third-party dependencies" (the package depends on `Microsoft.Extensions.*` abstractions); say "depends only on Microsoft.Extensions abstractions". Keep the rest true to 2.0: lossless typed model, 5.5.1 and 7.0, conversion with a report, GEDZIP, Native AOT. No speed claim ("fast, low-allocation" goes unless Task 5's figures support it against the other .NET libraries, which they do: then say "faster than the other .NET GEDCOM libraries measured").
- [ ] **Step 5:** README: the status section says 2.0.0 is the current release once tagged (write it so, with the install line `dotnet add package Gedcom.Vector --version 2.0.0`); remove the "reference the csproj" note; the corpus paragraph no longer mentions an open point of the library (the `TYPE` point is done). `docs/architecture.md`: check that it names nothing removed.
- [ ] **Step 6:** Set `Version` 2.0.0. Move every line of `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt` (applying the `*REMOVED*` lines: each removes its line from `Shipped`), leaving `Unshipped` with `#nullable enable` only. Build: warning-free. Pack: `dotnet pack src/Gedcom.Vector -c Release -o <scratch>` and check the `.nuspec` inside shows version 2.0.0, the new Description and the README.
- [ ] **Step 7:** Commit: `chore: prepare release 2.0.0` (or one commit per step if the reviewer prefers).

### Task 8: Release checks (controller)

- [ ] Full suite with `GEDCOM_VECTOR_REQUIRE_CORPUS=1`, Release: green, no warnings.
- [ ] Private tests: all pass (only the `Passed!` line printed).
- [ ] `pwsh tools/Compare-AotJit.ps1` on win-x64: every output equal.
- [ ] `pwsh tools/Test-GedValidate.ps1 -SelfTest` and the corpus run: no unexpected error.
- [ ] `Run-Benchmarks.ps1` once on a quiet machine: exit 0.
- [ ] Report to the user: ready to tag. A green CI run on Linux (`build-and-test`, `aot` on both systems, `corpus`) is needed first, so pushing `main` comes before the tag. Both are the user's call: `git tag v2.0.0 && git push origin v2.0.0` publishes to NuGet.

## Out of scope

The deferred minors of Plans 6 and 7 (reader, writer, context, diagnostics and cleanup items, the cross-version check false alarms, `@I8 Ann x@`, `FORM` with `MEDI`, the `subst` drive), the 2.1 candidates (an encoding option, a typed place under an ordinance `STAT`), splitting `WriteContext` and `MapContext`, and the possible features (`AddChild`, an xref generator, GEDZIP media packing). They stay in the roadmap.

## Rulings made while writing this plan (for the user to check)

1. **A gated row over +10% fails the script (exit 3), but it still runs only locally, not in CI.** CI machines vary too much for a time gate. Cost if wrong: a regression is caught only when someone runs the script.
2. **`MeasureWritingDocument` and `MeasureConvertingDocument` become gated.** They were run-only because 1.x had no equivalent; 2.0 now has its own references. Cost if wrong: a noisy row can fail the script; the same-session rerun rule applies.
3. **The raw node pool is all or nothing, at 1 ms or 7%.** It touches every keeper of a raw node, so a small gain is not worth its risk. Cost if wrong: up to 1 ms left on the table.
4. **The release notes are reorganised, not rewritten.** The per-plan sections stay as history below a reader-facing top section. Cost if wrong: a long document.
5. **The package Description drops "fast, low-allocation" unless the figures back it**, and then compares with the other .NET libraries only, not with 1.x.
6. **No preview.2.** The spec names 2.0.0. Cost if wrong: if you want a preview first, Task 7 sets `2.0.0-preview.2` and the CHANGELOG heading changes; nothing else does.
