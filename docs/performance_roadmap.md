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
7. **Raw node recycling**: reuse the raw tree's nodes once a record is mapped. `[OPEN, the largest remaining lever]`
8. **Parse and export time**: about three times that of 1.x since Plan 6 moved the public API to this pipeline. `[OPEN, Plan 8]`

The 1.x pipeline (`GedcomParseResult`, `StreamingGedcomParser`, the direct UTF-8 writer) was removed in Plan 6.

---

## Measured Benchmark Report (4,000 Individuals, 2,000 Families)

Allocation is in decimal megabytes (1 MB = 1,000,000 bytes). This machine's speed differs between days, so compare figures only within one table.

### 1. The 2.0 code (2026-12-07, commit `673ef08`, "Plan 6 Task 9" in the history)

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

**Parsing and exporting take about three times as long as in 1.x.** The benchmark rows keep their names and their 1.x gates, so the history shows this as it is. 1.x read and wrote a few fields of each individual, family and media record, and other records only as raw lines; 2.0 keeps every structure, builds the full typed model, checks every date and pointer, and writes all of it back. Plan 8 works on these times.

### 3. The performance passes before preview.1 (2026-12-05)

| Method | Plan 5 close (2bac787) | After review fixes (2745fa1) | 2.0.0-preview.1 (1f9a0a9) |
| :--- | ---: | ---: | ---: |
| **MeasureReadingStructures** | 5.55 ms | 5.63 ms, 6.76 MB | **5.24 ms, 5.63 MB** |
| **MeasureReadingDocument** | 21.8 ms, 15.3 MB | 15.6 ms, 14.16 MB | **14.2 ms, 13.0 MB** |
| **MeasureWritingDocument** | 6.34 ms | 4.45 ms | **4.6 ms, 1.45 MB** |

`MeasureReadingDocument` and `MeasureWritingDocument` call the internal reader and writer that `Parse` and `WriteToString` use.

---

## Where the 2.0 Read Time Goes

A CPU profile of `MeasureReadingDocument` and a stopwatch harness on 2026-12-05 show:

* **About 45% is garbage-collection pause** (about 6 ms beside 7.7 ms of CPU work). Allocation is about 5.6 MB of raw tree, which is garbage once each record is mapped, plus the finished model, about 8.2 MB live. Most garbage collections promote the growing model, so their cost tracks allocation.
* **The raw tree** is the larger reducible part: about 48,000 `GedcomStructure` nodes for 48,000 lines, plus one children array per parent.
* **CPU work** is spread thinly: the structure reader, tokenizer and line reader, the mapping rules, string pooling, and pointer and index work, none above about a fifth of the read.

## Remaining Opportunities

| Opportunity | Expected effect | Risk |
| :--- | :--- | :--- |
| Recycle raw nodes once a record is mapped, except those kept as extensions, kept records or line accounting | 1.5 to 3 ms off a full read (fewer and cheaper GCs) | A missed reference silently corrupts data; needs every keeper to mark its nodes |
| Small CPU items: tag paths built per queued pointer, record index and pointer resolution | Under 0.5 ms each | Low |

Done in Plan 6b: the writer sorts each level by `long` keys and moves each 64-byte queue item once, where each comparison used to copy two items through a delegate.

Not needed (Plan 8): tag paths built per queued pointer. `MapContext` already skips the path when the diagnostic bag is full and interns each path once, so a queued pointer costs one dictionary lookup; building the path lazily from the parent chain would add per-structure work. Deferred: `MapContext.cs` line 420 checks `IsFull` rather than `IsFullFor`, so an always-kept Error raised for a queued pointer after the bag fills gets a null path.

Tried and dropped (measured, no gain): pooling every short value in the reader (raw read 13% to 24% slower); a `Dictionary` span lookup in `GedcomStringPool`; caching each map's rule candidates by tag reference (no change in CPU time, more allocation).

Tried and dropped in Plan 8 (2026-12-16, two interleaved runs each side, lower means):

| Change | MeasureWritingDocument before / after | Other gated rows | Allocation |
| :--- | ---: | :--- | ---: |
| Write each level in a sorted order of positions instead of moving the 64-byte queue items | 4.311 ms / 4.397 ms (2.0% slower) | MeasureExporting 4.365 / 4.235 ms, MeasureExportingContext 4.562 / 4.539 ms, MeasureConvertingDocument 24.068 / 23.889 ms | 1.39 MB both |
| Reserve a record list's room in the queue at once, and clear only the used part of a returned queue array | 4.408 ms / 4.403 ms (0.1% faster) | MeasureExporting 4.303 / 4.338 ms, MeasureExportingContext 4.538 / 4.573 ms, MeasureConvertingDocument 23.514 / 24.175 ms (2.8% slower) | 1.39 MB both |

An EventPipe profile of `MeasureWritingDocument` put most samples in `WriteQueue.Sort` moving items, but the first row shows the moves cost nothing measurable: EventPipe samples a thread only where it can be stopped, and a bulk copy with write barriers is such a place.
