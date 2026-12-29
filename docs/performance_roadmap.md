# Gedcom.Vector Performance Optimization Roadmap & Benchmark Report

This document outlines the completed performance optimizations, the measured benchmark results and the remaining opportunities for `Gedcom.Vector`. Every benchmark checkpoint is recorded with its commit in [the benchmark history](benchmarks/history.md); the gate references are in `benchmarks/baseline.json`.

---

## Executive Summary

### Reading and writing (`GedcomDocument`)

1. **Lossless line pipeline**: tokenizer, structure reader and mapper keep every line while holding one record's raw tree at a time. `[COMPLETED, Plan 2 and 3]`
2. **Data-driven mapping and writing**: one `StructureMap<T>` rule table per structure drives both directions; the writer caches its plan per type and version. `[COMPLETED, Plan 3 and 5]`
3. **Lazy, cached dates**: dates, times and ages parse on first use; each distinct date text is parsed once per read. `[COMPLETED, Plan 4 and review fixes]`
4. **Streaming writer**: pooled character chunks; a 5.5.1 write streams through one chunk (about 1 KB allocated). `[COMPLETED, Plan 5 and review fixes]`
5. **Allocation pass**: record index and pointer queue hold values, not nodes; pointer values share the record xref strings; tags pooled apart; children stored as exact arrays; 64-byte nodes. `[COMPLETED, review fixes, 2026-12-05]`
6. **Compact context index**: `GedcomTreeContext` queries in **23 ns**, over **500x faster** than a LINQ scan, with 30% less allocation than in 1.x. `[COMPLETED, Plan 6]`
7. **Raw node recycling**: the reader reuses the raw tree's nodes once a record is mapped, except those a model object keeps. The typed read took 14% less time and 29% less allocation. `[COMPLETED, Plan 8]`
8. **Parse and export time**: about three times that of 1.x (2.9x for a parse, 3.0x for an export on 2026-12-16) since Plan 6 moved the public API to this pipeline. Plan 8 took what it could (the raw node pool made the typed read 14% faster, 10.18 to 8.74 ms, in its same-session A/B) and the rest is the cost of the full model, so 2.0.0 ships with it. `[CLOSED, Plan 8]`
9. **Release gate**: `benchmarks/baseline.json` holds the 2.0.0 figures, and `Run-Benchmarks.ps1` exits with code 3 when a gated row is more than 10% above them. `[COMPLETED, Plan 8]`
10. **Parallel reading**: opt-in with `MaxDegreeOfParallelism = 0` (the default is 1): a file of at least 3,000,000 bytes is read on all cores, 10.8% faster on a 7.4 MB file at the cost of 27% more allocation and a 77% larger peak heap. It stays opt-in by maintainer decision because garbage collection limits the gain. `[COMPLETED, 2.1 Plan 3]`
11. **Read allocation**: a typed read shares repeated values (not dates), so a read holds 6.4% less memory (8.50 to 7.96 MB) and allocates 5.3% less on the benchmark file, and the large read is 4.1% faster. The small typed read is 2.6% slower (8.269 to 8.482 ms), over the 2% keep rule; the maintainer kept it by decision. Packed queues for pending pointers and value checks were dropped: 1.4% slower on the benchmark file, 0.6% slower on the large file, 0.6% less memory held, and under 1 MB saved per read where the design estimated 3 MB. `[COMPLETED, 2.1 Plan 4]`
12. **Line stage shortcuts**: a short path for plain lines and a cheap hash for tags and xrefs make a typed read 8.9% faster (9.00 to 8.19 ms) and a raw read 16.5% faster; the parallel read of the large file and the allocation do not change. `[COMPLETED, 2.3]`

The 1.x pipeline (`GedcomParseResult`, `StreamingGedcomParser`, the direct UTF-8 writer) was removed in Plan 6.

Speed of 2.0.0 against 1.x, with the changes of Plan 8, is in the [first section of the measured report](#the-200-numbers-2026-12-16-commit-0c4b42b).

---

## Measured Benchmark Report (4,000 Individuals, 2,000 Families)

Allocation is in decimal megabytes (1 MB = 1,000,000 bytes). This machine's speed differs between days, so compare figures only within one table.

### The 2.0.0 numbers (2026-12-16, commit `0c4b42b`)

One session on 2026-12-16 (.NET 10.0.15, 4,000 individuals and 2,000 families, about 48,000 lines): `Run-Benchmarks.ps1 -All` twice at the 2.0.0 code (`0c4b42b`) and twice at the 1.x code (`3c0ff61`); each figure is the lower mean of its pair. Allocation is in decimal megabytes. The gate references in `benchmarks/baseline.json` are the `0c4b42b` figures.

| Operation | 1.x (`3c0ff61`) | 2.0.0 (`0c4b42b`) | 2.0.0 against 1.x |
| :--- | ---: | ---: | :--- |
| Parse (`GedcomImportAdapter.Parse`) | 2.95 ms, 2.68 MB | 8.64 ms, 9.25 MB | 2.9x the time, 3.4x the allocation |
| Export to a string | 1.45 ms, 4.79 MB | 4.32 ms, 1.45 MB | 3.0x the time, 70% less allocation |
| Export from a context | 1.48 ms, 4.79 MB | 4.29 ms, 1.45 MB | 2.9x the time, 70% less allocation |
| Index the tree (`CreateTreeContext`) | 1.21 ms, 1.04 MB | 1.05 ms, 0.71 MB | 13% faster, 32% less allocation |
| Children of one person (`QueryChildrenFluent`) | 22.6 ns, 64 B | 15.6 ns, 64 B | 31% faster |
| Children by a LINQ scan (`QueryChildrenLinq`) | 7.41 µs, 600 B | 9.63 µs, 600 B | 30% slower (a scan over the larger model) |
| Convert 5.5.1 to 7.0 | no 1.x equivalent | 24.4 ms, 17.5 MB | new in 2.0 |

At `3c0ff61` the first six rows ran the 1.x classes (`GedcomImportAdapter` to `GedcomParseResult`, `GedcomExportWriter`, the 1.x context). The reading, writing and converting rows already ran the 2.0 pipeline of 2026-12-06, so for those the `3c0ff61` figure is an earlier 2.0 state, not 1.x, and they are in the next table.

| 2.0 pipeline row | Earlier 2.0 (`3c0ff61`, 2026-12-06) | 2.0.0 (`0c4b42b`) | Change |
| :--- | ---: | ---: | :--- |
| Read to the typed model (`MeasureReadingDocument`) | 13.69 ms, 13.03 MB | 8.60 ms, 9.25 MB | 37% faster, 29% less allocation |
| Read to raw structures (`MeasureReadingStructures`) | 5.23 ms, 5.63 MB | 4.57 ms, 5.63 MB | 13% faster |
| Write, same version (`MeasureWritingDocument`) | 4.42 ms, 1.45 MB | 4.38 ms, 1.45 MB | flat |
| Convert 5.5.1 to 7.0 (`MeasureConvertingDocument`) | 24.32 ms, 18.64 MB | 24.45 ms, 17.46 MB | flat in time, 6% less allocation |

Other .NET libraries reading the same file, in the same session:

| Library (parse of the same file) | Mean | Allocated | Gedcom.Vector 2.0.0 is |
| :--- | ---: | ---: | :--- |
| **Gedcom.Vector 2.0.0** (full typed model) | **8.64 ms** | **9.25 MB** | |
| Gedcom.Vector 1.x | 2.95 ms | 2.68 MB | 2.9x slower |
| GeneGenie | 24.9 ms | 2.82 MB | 2.9x faster (allocates 3.3x more) |
| FamilyTreeProject | 166 ms | 97.0 MB | 19x faster |
| GedcomNetSDK | 2.07 s | 2.59 GB | 240x faster |

2.0 costs about three times the time of 1.x to parse and to export because it does more. 1.x kept a few fields of each individual, family and media record, dropped their other lines and the header (in the benchmark file every `GIVN` and `SURN`), and kept other records, such as sources, only as raw lines without their `CONC` and `CONT` lines. 2.0 keeps every structure, builds the full typed model of both specifications, checks every date and pointer, and writes all of it back. The export allocates 70% less than 1.x; the parse allocates more because it keeps all of the model.

**What Plan 8 changed**

- **Hebrew new year once per conversion.** A Hebrew date's day number no longer recomputes the new year about 100 times: 1,000 Hebrew dates parse in 151.8 µs instead of 183.0 µs (-17%, `ParseHebrewDates`).
- **Reader diagnostic path only when kept.** A tag path is built only for a diagnostic that is stored, not for one past the cap: a file with 10,000 Info diagnostics and a cap of 100 reads in 0.71 ms and 1.31 MB instead of 1.03 ms and 2.74 MB (-31% time, -52% allocation, `ReadInfoDiagnostics`).
- **Raw node pool.** The reader reuses its raw nodes once a record is mapped, except those a model object keeps: the typed read went from 10.18 to 8.74 ms and from 12.43 to 8.82 MB (-14% time, -29% allocation) in its A/B, and the parse row fell 18%. Raw-structure reading and the converter, which map without the pool, did not change.
- **Writer queue arrays over 1 MiB** are left to the garbage collector instead of the shared pool, so a very large write no longer leaves arrays of about 8 MB held until the pool is trimmed. Time is flat; the benchmark's arrays are under 512 KB and do not change.
- **Fold fix.** A 5.5.1 value that starts with `@#` and is folded now fills its first line to the line limit; it ended one column short before. This is a correctness fix, not a speed change.
- **Tried and dropped, no speed gain.** Two write-speed changes from an EventPipe profile (a sorted order of positions instead of moving the 64-byte queue items: 2.0% slower on `MeasureWritingDocument`; reserving a record list's room at once: 0.1% faster, `MeasureConvertingDocument` 2.8% slower). The write stays at 4.4 ms.
- **Not needed.** Lazy tag paths for queued pointers: the mapper already skips the path when the diagnostic bag is full and interns each path once.

Plan 8 did not close the gap to 1.x: parse and export are still about three times the 1.x time, for the reason above.

The sections below are the earlier checkpoints, kept for the record; their figures come from other sessions and are not comparable with the table above.

### 1. The 2.0 code before Plan 8 (2026-12-07, commit `673ef08`, "Plan 6 Task 9" in the history)

| Method | Mean | Allocated | What it measures |
| :--- | ---: | ---: | :--- |
| **MeasureParsingGedcomVector** | 14.9 ms | 13.0 MB | `GedcomImportAdapter.Parse` to the typed model |
| **MeasureReadingStructures** | 6.7 ms | 5.63 MB | The raw structures only |
| **MeasureExporting** | 6.5 ms | 1.45 MB | `GedcomExportWriter.WriteToString` |
| **MeasureConvertingDocument** | 33.0 ms | 18.6 MB | 5.5.1 to 7.0 |
| **QueryChildrenLinq** | 13.2 µs | 600 B | A LINQ scan over the document |
| **QueryChildrenFluent** | 22.6 ns | 64 B | The same query through `GedcomTreeContext` |
| **CreateTreeContext** | 1.19 ms | 0.72 MB | Indexing; pays off after about 90 queries |

### 2. 1.x against 2.0 (one session, both on .NET 10)

| Operation | 1.x code (`3c0ff61`) | 2.0 (`673ef08`) |
| :--- | ---: | ---: |
| Parse | 4.9 ms, 2.7 MB | 14.8 ms, 13.0 MB |
| Export to a string | 2.1 ms, 4.8 MB | 6.5 ms, 1.5 MB |
| `QueryChildrenFluent` | 34 ns | 22 ns |
| `CreateTreeContext` | 1.26 ms, 1.04 MB | 1.20 ms, 0.72 MB |

A later session, on 2026-12-09 during Plan 6b, gave the same picture:

| Operation | 1.x code (`3c0ff61`) | 2.0 (`f19f2bb`) |
| :--- | ---: | ---: |
| Parse | 5.2 ms | 15.4 ms |
| Export to a string | 2.26 ms, 4.8 MB | 6.2 ms, 1.5 MB |
| `QueryChildrenFluent` | 36 ns | 23 ns (`QueryChildrenLinq` 13 µs) |
| `CreateTreeContext` | 1.27 ms | 1.24 ms |

In that session GeneGenie read the same file in 35 ms, FamilyTreeProject in 250 ms and GedcomNetSDK in 3.0 s.

**Parsing and exporting took about three times as long as in 1.x.** The benchmark rows kept their names and their 1.x gates until Plan 8, so the history shows this as it is. 1.x read and wrote a few fields of each individual, family and media record, and other records only as raw lines; 2.0 keeps every structure, builds the full typed model, checks every date and pointer, and writes all of it back. Plan 8 worked on these times; its result is in the first section above.

### 3. The performance passes before preview.1 (2026-12-05)

| Method | Plan 5 close (2bac787) | After review fixes (2745fa1) | 2.0.0-preview.1 (1f9a0a9) |
| :--- | ---: | ---: | ---: |
| **MeasureReadingStructures** | 5.55 ms | 5.63 ms, 6.76 MB | **5.24 ms, 5.63 MB** |
| **MeasureReadingDocument** | 21.8 ms, 15.3 MB | 15.6 ms, 14.16 MB | **14.2 ms, 13.0 MB** |
| **MeasureWritingDocument** | 6.34 ms | 4.45 ms | **4.6 ms, 1.45 MB** |

`MeasureReadingDocument` and `MeasureWritingDocument` call the internal reader and writer that `Parse` and `WriteToString` use.

---

## Where the 2.0 Read Time Goes

A CPU profile of `MeasureReadingDocument` and a stopwatch harness on 2026-12-05 (before the raw node pool of Plan 8) show:

* **About 45% is garbage-collection pause** (about 6 ms beside 7.7 ms of CPU work). Allocation is about 5.6 MB of raw tree, which is garbage once each record is mapped, plus the finished model, about 8.2 MB live. Most garbage collections promote the growing model, so their cost tracks allocation.
* **The raw tree** is the larger reducible part: about 48,000 `GedcomStructure` nodes for 48,000 lines, plus one children array per parent.
* **CPU work** is spread thinly: the structure reader, tokenizer and line reader, the mapping rules, string pooling, and pointer and index work, none above about a fifth of the read.

### Measuring by stage (2.1)

Since 2.1 Plan 1 (GitHub issue #16), each stage of a read and a write has an ungated row, run with `./tools/Run-Benchmarks.ps1 -Stages`:

* **Reads:** `ReadStageLines`, `ReadStageStructures`, `ReadStageMapped` and `ReadStageResolved` each go one step further, so lines, raw structures, mapping and pointer resolution are differences between rows. `ParseDistinctDates` gives the uncached cost of date parsing, which the benchmark file's two distinct dates hide.
* **Writes:** `WriteStageFill` fills the line buffers; `MeasureWritingDocument` minus it is the cost of making the string, and `WriteStageToStream` (the same fill, then the buffers encoded) minus it is the cost of encoding to UTF-8.
* **Round trip:** `MeasureRoundTrip` (read and write back unchanged) is gated, the workload of design idea 3.
* **Garbage collection:** the history has a column of collections per 1,000 operations by generation, and `dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --gc-report` gives pause time and bytes promoted per operation, which BenchmarkDotNet has no column for.

The first figures are in [`docs/benchmarks/2026-12-16-stage-baseline.md`](benchmarks/2026-12-16-stage-baseline.md): of an 8.8 ms typed read, 0.5 ms is lines, 2.9 ms raw structures, 4.6 ms mapping (7.6 MB of the 9.2 MB allocated) and 0.7 ms pointer resolution, and about 30% of it is garbage collection pause.

### Deferred value checks (2.1 Plan 2)

2.1 Plan 2 added `GedcomImportOptions.ValueChecks` (`Full`, `OnAccess`, `None`) to move the date, time and age checks, which parse every value of a file, out of the read and to the first read of `GedcomDocument.Diagnostics`. Its same-session A/B (two runs each side, lower means, `OnAccess` as the default against `Full`) did not meet the public-file keep rule, and the maintainer kept `OnAccess` as the default by decision all the same (restore 2.0.0 behaviour with `ValueChecks = GedcomValueChecks.Full`): `MeasureReadingDocument` was 0.9% faster (8.652 to 8.576 ms), under the 2% needed, and allocated 3.7% more (9.245 to 9.590 MB, the queue of deferred checks), where 3% less was needed; `MeasureRoundTrip` was 3.7% slower and `MeasureExporting` 6.3% slower, over the 2% limit (the rows are noisy by several percent in this session). The figures are in the [stage baseline](benchmarks/2026-12-16-stage-baseline.md#21-plan-2-deferred-value-checks).

### Parallel reading (2.1 Plan 3)

2.1 Plan 3 added `GedcomImportOptions.MaxDegreeOfParallelism` (1 one thread, the default; 0 the processor count; n at most n): a file of at least 3,000,000 bytes is split at level-0 records and read on workers, with a document and diagnostics identical to a single-threaded read. The threshold comes from a sweep of file sizes: parallel was slower up to 2.1 MB and 3.3% faster at 2.9 MB. Its same-session A/B (two runs each side, lower means) met the keep rule: `MeasureReadingLargeDocument` (7.4 MB, 40,000 individuals) fell 10.8% (197.346 to 176.092 ms) and no other gated row read in parallel, so none moved beyond the session's noise (`MeasureExporting` read +2.3% in the A/B and +0.9% in a repeat; it runs code the plan did not touch). The memory cost: 27.2% more allocation (96.9 to 123.3 MB) and a peak heap 77% larger (137.4 to 243.5 MB), with garbage collection pause up from 32% to 56% of the read; the collector limits the gain. Under server garbage collection one look gave 86.4 ms against 119.1 ms (27% faster). It stays opt-in (default 1) by maintainer decision, because garbage collection limits the gain; set 0 to use it. The figures are in the [stage baseline](benchmarks/2026-12-16-stage-baseline.md#21-plan-3-parallel-reading).

### Read allocation (2.1 Plan 4)

2.1 Plan 4 cut what a typed read allocates and holds. Sharing repeated values within one read (`PAGE`, `PLAC`, `SEX`, `GIVN`, `SURN`, `TYPE`, extension tags; up to 256 characters; 4096 slots per read, per part of a parallel read). Its same-session A/B (two runs each side, lower means) did not meet the keep rule on time, and the maintainer kept it by decision: `MeasureReadingDocument` was 2.6% slower (8.269 to 8.482 ms), over the 2% limit; it met the memory condition (7.96 MB held against 8.50, 6.4% less; 83.0 MB against 88.4 on the large file, 6.1% less) and `MeasureReadingLargeDocument` was 4.1% faster (174.0 to 166.8 ms, allocation 117.61 to 114.46 MB). Dates are not shared, since sharing them cost about 4.5% on the typed read. Packed queues (`d8e9247`) were dropped and reverted at `6c89c8f`: it was 1.4% slower on the benchmark file and 0.6% slower on the large file with 0.9% less allocation and 0.6% less memory held, and saved under 1 MB per read, not the 3 MB estimated. The figures are in the [stage baseline](benchmarks/2026-12-16-stage-baseline.md#after-plan-4-commit-6c89c8f).

### Line stage shortcuts (2.3)

Issue [#19](https://github.com/tafallen/gedcom-vector/issues/19) proposed to read lines as UTF-8 bytes. A test showed that nearly all of its gain comes from two shortcuts that work as well on characters, so those were built instead: `GedcomLineTokenizer` reads a plain line with a short path, and `GedcomStringPool` starts with a cheap hash and changes to the randomized one when keys collide. In a same-session A/B (two runs each side, lower means) `MeasureReadingDocument` went from 8.996 to 8.193 ms, `MeasureReadingStructures` from 4.922 to 4.111 ms and `MeasureRoundTrip` from 16.478 to 15.709 ms. The figures are in [the stage baseline notes](benchmarks/2026-12-16-stage-baseline.md#23-line-stage-shortcuts).

## Remaining Opportunities

| Opportunity | Expected effect | Risk |
| :--- | :--- | :--- |
| Small CPU items: record index and pointer resolution | Under 0.5 ms each | Low |
| Writer items from the Plan 8 profile: clearing each 16 KB character chunk on return (2.2% of samples; a deliberate privacy clear), the key sort (1.5%), copying the chunks into the result string (1.0%) | Under 0.1 ms each | Low; the EventPipe profile samples only at safe points and ranked the moving of queue items far above its measured cost, so an unbiased profile (ETW or PerfView) should pick the next write-speed work |

Done in Plan 8: raw node recycling, as described in the first section: `MeasureReadingDocument` 10.18 to 8.74 ms and 12.43 to 8.82 MB in its A/B.

Done in Plan 6b: the writer sorts each level by `long` keys and moves each 64-byte queue item once, where each comparison used to copy two items through a delegate.

Not needed (Plan 8): tag paths built per queued pointer. `MapContext` already skips the path when the diagnostic bag is full and interns each path once, so a queued pointer costs one dictionary lookup; building the path lazily from the parent chain would add per-structure work. Since 2.2.0 the check asks whether the bag is full for the two pointer codes, so one that is always kept would have its path.

Tried and dropped (measured, no gain): pooling every short value in the reader (raw read 13% to 24% slower); a `Dictionary` span lookup in `GedcomStringPool`; caching each map's rule candidates by tag reference (no change in CPU time, more allocation).

Tried and dropped in 2.3 (2026-12-29): a table of 128 slots in front of the tag pool. `ReadStageStructures` went from 2.826 to 2.717 ms, but a whole read was no faster: `MeasureReadingDocument` was 8.433 ms with the table and 8.193 ms without it ([figures](benchmarks/2026-12-16-stage-baseline.md#23-line-stage-shortcuts)).

Tried and dropped in Plan 8 (2026-12-16, two interleaved runs each side, lower means):

| Change | MeasureWritingDocument before / after | Other gated rows | Allocation |
| :--- | ---: | :--- | ---: |
| Write each level in a sorted order of positions instead of moving the 64-byte queue items | 4.311 ms / 4.397 ms (2.0% slower) | MeasureExporting 4.365 / 4.235 ms, MeasureExportingContext 4.562 / 4.539 ms, MeasureConvertingDocument 24.068 / 23.889 ms | 1.39 MB both |
| Reserve a record list's room in the queue at once, and clear only the used part of a returned queue array | 4.408 ms / 4.403 ms (0.1% faster) | MeasureExporting 4.303 / 4.338 ms, MeasureExportingContext 4.538 / 4.573 ms, MeasureConvertingDocument 23.514 / 24.175 ms (2.8% slower) | 1.39 MB both |

An EventPipe profile of `MeasureWritingDocument` put most samples in `WriteQueue.Sort` moving items, but the first row shows the moves cost nothing measurable: EventPipe samples a thread only where it can be stopped, and a bulk copy with write barriers is such a place.
