# Gedcom.Vector Performance Optimization Roadmap & Benchmark Report

This document outlines the completed performance optimizations, the measured benchmark results and the remaining opportunities for `Gedcom.Vector`. Every benchmark checkpoint is recorded with its commit in [the benchmark history](benchmarks/history.md); the gate references are in `benchmarks/baseline.json`.

---

## Executive Summary

### 1.x pipeline (`GedcomParseResult`, `GedcomTreeContext`)

1. **Zero-Allocation UTF-8 Reader**: Replaced `StreamReader.ReadLine()` with span-based buffer reading. `[COMPLETED]`
2. **SIMD Acceleration**: `SearchValues<char>` and SIMD vectors for line and delimiter scanning. `[COMPLETED]`
3. **Single-Pass Direct Parser**: Bypassed intermediate `GedcomLine` and `GedcomNode` heap allocations for standard records. `[COMPLETED]`
4. **Value & String Pooling**: Interned places, dates, and surnames using `GedcomStringPool`. `[COMPLETED]`
5. **Direct UTF-8 `Utf8StreamWriter` Export**: Formatted tokens directly to UTF-8 byte spans. `[COMPLETED]`
6. **Fluent Query Acceleration**: `GedcomTreeContext` relationship lookups in **33 ns** (about **310x faster** than LINQ). `[COMPLETED]`

### 2.0 pipeline (`GedcomDocument`, preview)

7. **Lossless line pipeline**: tokenizer, structure reader and mapper keep every line while holding one record's raw tree at a time. `[COMPLETED, Plan 2 and 3]`
8. **Data-driven mapping and writing**: one `StructureMap<T>` rule table per structure drives both directions; the writer caches its plan per type and version. `[COMPLETED, Plan 3 and 5]`
9. **Lazy, cached dates**: dates, times and ages parse on first use; each distinct date text is parsed once per read. `[COMPLETED, Plan 4 and review fixes]`
10. **Streaming writer**: pooled character chunks; a 5.5.1 write streams through one chunk (about 1 KB allocated). `[COMPLETED, Plan 5 and review fixes]`
11. **Allocation pass**: record index and pointer queue hold values, not nodes; pointer values share the record xref strings; tags pooled apart; children stored as exact arrays; 64-byte nodes. `[COMPLETED, review fixes, 2026-12-05]`
12. **Raw node recycling**: reuse the raw tree's nodes once a record is mapped. `[OPEN, the largest remaining lever]`

---

## Measured Benchmark Report (4,000 Individuals, 2,000 Families)

Same-session BenchmarkDotNet runs on 2026-12-05 (.NET 10, the `2.0.0-preview.1` code). 1.3.2 figures are 1.3.2 on .NET 8 in the same session. Allocation is in decimal megabytes (1 MB = 1,000,000 bytes), from the byte counts in the history.

### 1. 1.x Streaming Import & Export (`GedcomParseResult`)

| Method | 1.3.2 on .NET 8 | 2.0.0-preview.1 | Allocated | Throughput |
| :--- | ---: | ---: | ---: | ---: |
| **MeasureParsingGedcomVector** | 3.06 ms | **3.10 ms** | **2.68 MB** | ~1.9M records/sec |
| **MeasureExporting** | 1.64 ms | **1.54 ms** | **4.79 MB** | **~3.9M records/sec** |

### 2. 2.0 Lossless Read & Write (`GedcomDocument`, internal in preview.1)

| Method | Plan 5 close (2bac787) | After review fixes (2745fa1) | 2.0.0-preview.1 (1f9a0a9) |
| :--- | ---: | ---: | ---: |
| **MeasureReadingStructures** | 5.55 ms | 5.63 ms, 6.76 MB | **5.24 ms, 5.63 MB** |
| **MeasureReadingDocument** | 21.8 ms, 15.3 MB | 15.6 ms, 14.16 MB | **14.2 ms, 13.0 MB** |
| **MeasureWritingDocument** | 6.34 ms | 4.45 ms | **4.6 ms, 1.45 MB** |

The 2.0 read keeps every line, builds the full typed model and validates it; the 1.x parse keeps a flat subset. The write reproduces the input byte for byte; to a stream it allocates about 1 KB.

### 3. Relationship Query Interface (`LINQ` vs `GedcomTreeContext`)

| Query Interface Method | Mean | Allocated | Speedup vs LINQ |
| :--- | ---: | ---: | ---: |
| **QueryChildrenLinq** *(Raw LINQ Scan)* | 10.3 µs | 600 B | 1.0x (Baseline) |
| **QueryChildrenFluent** *(`GedcomTreeContext`)* | **33 ns** | 64 B | **~310x Faster** |
| **CreateTreeContext** *(One-Time Indexing)* | 1.24 ms | 1.04 MB | *(Pays off in about 120 queries)* |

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
| A real `ParseAsync` / `WriteAsync` (async buffering, also lifting the seekable-stream requirement) | Throughput under I/O, not CPU | Medium |
| Small CPU items: tag paths built per queued pointer, record index and pointer resolution, the writer's sort of 64-byte queue items through a delegate | Under 0.5 ms each | Low |

Tried and dropped (measured, no gain): pooling every short value in the reader (raw read 13% to 24% slower); a `Dictionary` span lookup in `GedcomStringPool`; caching each map's rule candidates by tag reference (no change in CPU time, more allocation).
