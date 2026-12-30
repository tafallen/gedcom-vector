# Stage baseline for 2.1 (2026-12-16)

The first run of the stage rows of 2.1 Plan 1 (GitHub issue #16), after the final review's two fixes to the rows (the structures row reuses raw nodes as a real read does; the to-stream row encodes the same filled buffers as the fill row), on the 4,000-individual, 2,000-family benchmark file, one session on a quiet machine. Stage rows are ungated; run them with `./tools/Run-Benchmarks.ps1 -Stages`. Each read stage row goes one step further than the one before, so a stage's cost is the difference between two rows.

## Rows

| Row | Mean | Allocated | GCs/1k ops (0/1/2) |
| :--- | ---: | ---: | :--- |
| `ReadStageLines` | 0.502 ms | 16,152 B | 0.98/0/0 |
| `ReadStageStructures` | 3.448 ms | 1,474,186 B | 164.06/62.5/39.06 |
| `ReadStageMapped` | 8.035 ms | 9,048,470 B | 1062.5/984.38/234.38 |
| `ReadStageResolved` | 8.767 ms | 9,244,977 B | 1078.13/1015.63/250 |
| `MeasureReadingDocument` (gated) | 8.832 ms | 9,245,115 B | 1078.13/1015.63/312.5 |
| `ParseDistinctDates` | 0.446 ms | 1,200,000 B | 143.07/0/0 |
| `WriteStageFill` | 3.920 ms | 3,096 B | 0/0/0 |
| `WriteStageToStream` | 4.085 ms | 3,144 B | 0/0/0 |
| `MeasureWritingDocument` (gated) | 4.422 ms | 1,452,871 B | 140.63/140.63/140.63 |

## What each stage costs

| Stage | Time | Allocated | From |
| :--- | ---: | ---: | :--- |
| Reading and decoding lines | 0.50 ms | 16 KB | `ReadStageLines` |
| Building the raw structures, reusing nodes | 2.95 ms | 1.46 MB | `ReadStageStructures` minus `ReadStageLines` |
| Mapping the typed model, with date parsing and checks | 4.59 ms | 7.57 MB | `ReadStageMapped` minus `ReadStageStructures` |
| Resolving pointers | 0.73 ms | 0.20 MB | `ReadStageResolved` minus `ReadStageMapped` |
| The rest of a real read (header, version) | 0.07 ms | 0 | `MeasureReadingDocument` minus `ReadStageResolved`, within noise |
| Filling the write's line buffers | 3.92 ms | 3 KB | `WriteStageFill` |
| Making the string | 0.50 ms | 1.45 MB | `MeasureWritingDocument` minus `WriteStageFill` |
| Encoding the filled buffers to UTF-8 | 0.17 ms | 0 | `WriteStageToStream` minus `WriteStageFill` |

Mapping is the largest stage of a read in both time and allocation: the typed model and the raw structures it keeps are allocated there. A real 5.5.1 write to a stream encodes each chunk as it fills instead of encoding filled buffers; the rows do not split that path.

The benchmark file has two distinct date texts, so the mapping stage hardly pays for date parsing. `ParseDistinctDates` gives the uncached cost: 6,000 distinct dates in 0.45 ms, about 74 ns and 200 B each. A file with one distinct date per event would add about that much to its read.

The gated round trip, `MeasureRoundTrip` (read the file and write it back in its own version), has its reference at 14.05 ms and 10.70 MB, about 1 ms more than a read and a write measured apart (8.83 ms and 4.42 ms in the rerun; 8.64 ms and 4.33 ms in the gated run of the same day). The cause is not measured here; the round trip has 1,560 collections per 1,000 operations against 1,080 for a read alone.

## Garbage collection

At commit `f782f4e`, from `dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --gc-report` (200 operations after 20 warm-up operations, one process, no statistics):

| Workload | Time/op | Alloc/op | GCs/1k ops (0/1/2) | Pause/op | Pause share | Promoted/op |
| :--- | ---: | ---: | :--- | ---: | ---: | ---: |
| ReadDocument | 9.552 ms | 9,245,004 B | 1080/1045/340 | 2.860 ms | 29.9% | 5,122,521 B |
| ParseAdapter | 8.914 ms | 9,244,968 B | 1075/1035/335 | 2.778 ms | 31.2% | 5,047,768 B |
| RoundTrip | 14.615 ms | 10,696,907 B | 1560/1505/490 | 2.709 ms | 18.5% | 7,471,270 B |

About 30% of a typed read is garbage collection pause. Promoted/op sums the bytes promoted out of gen 0 and out of gen 1, so an object promoted twice counts twice: about 5 MB per read is promotion work, not a count of distinct surviving bytes. Nearly every gen 0 collection is also a gen 1 collection. The listener is on during the timed loop, so Time/op is not comparable with BenchmarkDotNet's means.

## 2.1 Plan 2 (deferred value checks)

One session on 2026-12-17 on the same file. The A/B compared `OnAccess` as the default (commit `bff3934`, side B) against `Full` (commit `13f4f7c`, side A): `Run-Benchmarks.ps1 -Stages -NoHistory`, two runs each side, interleaved A, B, A, B. Lower mean of each side:

| Row | Side A (`Full`) | Side B (`OnAccess`) | Change | Allocated A | Allocated B |
| :--- | ---: | ---: | ---: | ---: | ---: |
| `MeasureReadingDocument` (target) | 8.652 ms | 8.576 ms | -0.9% | 9,245,155 B | 9,589,540 B (+3.7%) |
| `MeasureReadingWithDiagnostics` | 8.861 ms | 8.771 ms | -1.0% | 9,245,155 B | 9,590,404 B (+3.7%) |
| `MeasureParsingGedcomVector` | 8.872 ms | 8.609 ms | -3.0% | 9,245,179 B | 9,589,604 B (+3.7%) |
| `MeasureRoundTrip` | 14.109 ms | 14.624 ms | +3.7% | 10,698,286 B | 11,042,494 B (+3.2%) |
| `MeasureExporting` | 4.505 ms | 4.788 ms | +6.3% | 1,452,669 B | 1,452,789 B |
| `MeasureExportingContext` | 4.567 ms | 4.312 ms | -5.6% | 1,452,823 B | 1,452,709 B |
| `MeasureReadingStructures` | 4.707 ms | 4.501 ms | -4.4% | 5,634,468 B | 5,634,476 B |
| `MeasureWritingDocument` | 4.522 ms | 4.276 ms | -5.4% | 1,452,865 B | 1,452,860 B |
| `MeasureConvertingDocument` | 24.862 ms | 23.177 ms | -6.8% | 17,455,988 B | 17,456,054 B |
| `CreateTreeContext` | 1.062 ms | 1.044 ms | -1.8% | 707,263 B | 707,263 B |
| `QueryChildrenLinq` | 9.517 us | 9.525 us | +0.1% | 600 B | 600 B |
| `QueryChildrenFluent` | 15.66 ns | 15.56 ns | -0.7% | 64 B | 64 B |
| `ReadStageResolved` | 8.793 ms | 8.290 ms | -5.7% | 9,244,977 B | 9,589,414 B |
| `ReadStageResolvedNoChecks` | 8.642 ms | 8.428 ms | -2.5% | 9,244,537 B | 9,244,673 B |

The keep rule (at least 2% off `MeasureReadingDocument` or 3% off its allocation, and no gated row more than 2% slower) failed: 0.9% faster, 3.7% more allocation, and `MeasureRoundTrip` and `MeasureExporting` over the limit. Rows that no change touches (the writer, the context queries) moved by up to 6% between sides, so the session's noise is of the same size as the effect. `OnAccess` allocates about 344 KB more per read for the queue of pending checks, which the unchecked read it replaces does not recover. The maintainer kept `OnAccess` as the default by decision despite this result; no `gateReferenceNs` changed.

The recorded run at the final code (`Full` set explicitly by the then default, commit `da09d0c`, label "2.1 Plan 2 (deferred value checks)"):

| Row | Mean | Allocated | GCs/1k ops (0/1/2) |
| :--- | ---: | ---: | :--- |
| `ReadStageResolved` | 8.620 ms | 9,245,113 B | 1078.13/1015.63/250 |
| `ReadStageResolvedNoChecks` | 8.253 ms | 9,244,673 B | 1078.13/1015.63/250 |
| `MeasureReadingDocument` (gated) | 8.554 ms | 9,245,218 B | 1078.13/1015.63/312.5 |
| `MeasureReadingWithDiagnostics` (gated) | 8.474 ms | 9,245,258 B | 1078.13/1015.63/312.5 |

`ReadStageResolved` minus `ReadStageResolvedNoChecks` is 0.37 ms and 440 B in this single recorded run. Over the two A/B runs the gap was smaller (lower means 8.793 against 8.642 ms on side A, about 2%), so the cost of the checks on this file, with its two distinct dates, is about 2% of a read, and that is the ceiling for what a deferral can save here.

## 2.1 Plan 3 (parallel reading)

One day, 2026-12-19, on a 16-core machine, workstation garbage collection (the default) unless a row says server, BenchmarkDotNet's default job, one benchmark at a time with nothing else running. Time is the mean; the benchmark file is 724,342 bytes (CRLF) and the large file, the same generator at scale 10 (40,000 individuals, 20,000 families), is 7,448,347 bytes. Side A is commit `d30269c` (the large-file benchmarks, no parallel read); side B is `612af66`, parallel reading with `MaxDegreeOfParallelism` 0.

### Threshold

Single-threaded (`MaxDegreeOfParallelism = 1`) against parallel (`0` with `ParallelThresholdBytes = 0`, so every size takes the parallel path) on side B, files of the benchmark file's layout (records of the same shape, individuals and families in the same 2:1 ratio, no diagnostics) at the sizes below; two runs of each, the table gives the lower mean. A temporary benchmark class produced it and is not in the repository. Two sweeps ran: the first at 0.18 to 2.9 MB, the second at sizes of about 0.25, 0.5, 1, 2 and 4 MiB (the generator's scales only give 0.7 MB and multiples of it).

| File size (bytes) | Single-threaded | Parallel | Parallel against single | Allocated, single | Allocated, parallel |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 177,339 | 1.500 ms | 3.413 ms | +127.5% | 2,406,088 B | 7,963,320 B |
| 258,147 | 2.366 ms | 4.082 ms | +72.5% | 3,550,440 B | 9,255,498 B |
| 359,340 | 3.440 ms | 5.268 ms | +53.1% | 4,799,656 B | 10,775,904 B |
| 521,400 | 5.863 ms | 16.289 ms | +177.8% | 7,023,738 B | 13,255,414 B |
| 724,342 | 8.687 ms | 26.301 ms | +202.8% | 9,590,093 B | 16,349,556 B |
| 1,049,350 | 15.119 ms | 35.853 ms | +137.1% | 13,974,983 B | 21,919,553 B |
| 1,456,342 | 31.230 ms | 44.506 ms | +42.5% | 19,109,932 B | 28,196,501 B |
| 2,112,944 | 52.576 ms | 60.521 ms | +15.1% | 27,835,839 B | 37,856,889 B |
| 2,944,346 | 79.992 ms | 77.322 ms | -3.3% | 38,161,332 B | 50,985,961 B |
| 4,275,097 | 108.222 ms | 106.224 ms | -1.8% | 55,665,250 B | 71,163,406 B |
| 7,448,347 (large file) | 196.122 ms | 176.092 ms | -10.2% | 96,924,248 B | 123,328,152 B |

The last row is from the A/B below. The runs of the two sweeps ran minutes apart, and the single-threaded time per byte rises with size (8.7 ms at 0.7 MB, 52.6 ms at 2.1 MB), so read the "against single" column, not the times across rows. Parallel reading is slower than single-threaded up to 2.1 MB, and not slower from 2.9 MB. Parallel reading stays opt-in by maintainer decision, because garbage collection limits the gain (10.8% on the large file against 27% more allocation and a 77% larger peak heap). `DefaultThresholdBytes` is 3,000,000: the smallest measured size at which parallel is not slower is 2,944,346 bytes, rounded up to a round figure. The benchmark file (724,342 bytes) is below it, so every existing gated row reads on one thread, as before. The gain is small near the threshold (3.3% at 2.9 MB, 1.8% at 4.3 MB) and grows with size (10.8% at 7.4 MB).

### A/B

`Run-Benchmarks.ps1 -NoHistory`, two runs each side, interleaved A, B, A, B (side B with the single-threaded row added to the filter). Lower mean of each side:

| Row | Side A | Side B | Change | Allocated A | Allocated B |
| :--- | ---: | ---: | ---: | ---: | ---: |
| `MeasureReadingLargeDocument` (target, gated) | 197.346 ms | 176.092 ms | -10.8% | 96,923,189 B | 123,322,891 B (+27.2%) |
| `MeasureReadingLargeDocumentSingleThreaded` (not gated) | not in side A | 196.122 ms | | | 96,924,248 B |
| `MeasureParsingGedcomVector` | 8.348 ms | 8.269 ms | -0.9% | 9,589,604 B | 9,589,900 B |
| `MeasureExporting` | 4.217 ms | 4.315 ms | +2.3% | 1,452,811 B | 1,452,700 B |
| `MeasureExportingContext` | 4.349 ms | 4.244 ms | -2.4% | 1,452,576 B | 1,452,658 B |
| `QueryChildrenLinq` | 9.413 us | 9.433 us | +0.2% | 600 B | 600 B |
| `QueryChildrenFluent` | 15.38 ns | 15.39 ns | +0.1% | 64 B | 64 B |
| `CreateTreeContext` | 1.040 ms | 1.038 ms | -0.2% | 707,263 B | 707,263 B |
| `MeasureReadingStructures` | 4.466 ms | 4.482 ms | +0.4% | 5,634,476 B | 5,634,820 B |
| `MeasureReadingDocument` | 8.303 ms | 8.229 ms | -0.9% | 9,589,531 B | 9,589,884 B |
| `MeasureReadingWithDiagnostics` | 8.373 ms | 8.344 ms | -0.4% | 9,590,404 B | 9,590,708 B |
| `MeasureRoundTrip` | 14.209 ms | 13.936 ms | -1.9% | 11,042,437 B | 11,043,073 B |
| `MeasureWritingDocument` | 4.342 ms | 4.218 ms | -2.8% | 1,452,745 B | 1,452,758 B |
| `MeasureConvertingDocument` | 23.085 ms | 23.105 ms | +0.1% | 17,456,052 B | 17,456,079 B |

The single runs were A 197.398 and 197.346 ms, B 176.201 and 176.092 ms for the target row. Keep rule: `MeasureReadingLargeDocument` needs at least 2% less time or 3% less allocation. It is 10.8% faster (176.092 / 197.346 = 0.892), so the rule is met on time; allocation is 27.2% higher, which the rule does not weigh. No gated row may be more than 2% slower: `MeasureExporting` read +2.3% in this A/B, but it runs code that 2.1 Plan 3 does not touch (the writer; its document comes from a read below the threshold), and side A's own two runs differed by 5.6% (4.452 and 4.217 ms). A second A/B of that row alone, A, B, A, B, gave A 4.438 and 4.255 ms, B 4.294 and 4.318 ms: lower means 4.255 against 4.294 ms, +0.9%, and over all four runs of each side 4.217 against 4.294 ms, +1.8%. The rows below the threshold are unchanged within the noise of the session (between -2.8% and +2.3%), as expected, since they read on one thread. The rule is met.

`gateReferenceNs` of `MeasureReadingLargeDocument` is lowered from 197,573,000 to 176,092,400 ns (123,328,152 B). No other reference changed: no other gated row reads in parallel.

### Memory

`--gc-report`, 200 operations after 20 warm-up operations, two runs each side (the report counts the allocation of every thread since this plan; it counted only the calling thread before, which showed 26.8 MB for the parallel read). Peak heap is the largest heap size sampled after an operation.

| Side | Workload | Time/op | Alloc/op | GCs/1k ops (0/1/2) | Pause/op | Pause share | Promoted/op | Peak heap |
| :--- | :--- | ---: | ---: | :--- | ---: | ---: | ---: | ---: |
| A, run 1 | ReadLargeDocument | 210.672 ms | 97,024,117 B | 13380/13375/2460 | 68.297 ms | 32.4% | 222,821,610 B | 138,215,136 B |
| A, run 2 | ReadLargeDocument | 212.352 ms | 97,023,955 B | 13380/13375/2460 | 68.769 ms | 32.4% | 222,756,416 B | 137,372,384 B |
| B, run 1 | ReadLargeDocument | 202.934 ms | 123,430,961 B | 14675/13875/1000 | 112.919 ms | 55.6% | 227,375,888 B | 243,544,816 B |
| B, run 2 | ReadLargeDocument | 205.943 ms | 123,433,407 B | 14675/13915/1000 | 115.375 ms | 56.0% | 227,884,520 B | 245,023,544 B |

Reading the large file in parallel allocates 26.4 MB (27.2%) more and holds a heap 106 MB (77%) larger at its peak (137.4 to 243.5 MB), and the collector pauses longer in total (68 to 113 ms per read, from 32% to 56% of the read), though it runs fewer gen 2 collections (2.5 against 1.0 per read). The gain in time is smaller than the sum of the work moved to other threads because the collector limits it. The `ReadDocument`, `ParseAdapter` and `RoundTrip` rows (the 0.7 MB file) are the same on both sides within the noise.

### Server garbage collection

One look, informational, not part of the keep rule: `DOTNET_gcServer=1` in the environment, side B, `Run-Benchmarks.ps1 -NoHistory -Filter` for the two large rows, two runs each.

| Row | Run 1 | Run 2 | Lower mean | Allocated |
| :--- | ---: | ---: | ---: | ---: |
| `MeasureReadingLargeDocument` (parallel) | 86.397 ms | 88.143 ms | 86.397 ms | 123,318,700 B |
| `MeasureReadingLargeDocumentSingleThreaded` | 124.070 ms | 119.057 ms | 119.057 ms | 96,921,990 B |

Under server garbage collection the parallel read is 27.4% faster than the single-threaded read (86.4 against 119.1 ms), against 10.2% under workstation collection (176.1 against 196.1 ms), and both reads are faster than their workstation figures. Peak heap was not measured under server collection.

### Record

The recorded run of the gated set at commit `6620a01`, label "2.1 Plan 3 (parallel reading)", is in [history.md](history.md); `MeasureReadingLargeDocument` was 175.162 ms, 123,321,200 B, 1000 gen 2 collections per 1,000 operations, against 197.573 ms before.

## 2.1 Plan 4 baseline (cutting what a read allocates)

Taken at the commit that adds `--alloc-report` and the `Held` column (before any change of Plan 4), on a machine that may have been busy, so times are a first record and the byte figures are the ones to compare. Public files only. `Held` is `GC.GetTotalMemory(true)` with a read document alive minus the same without it.

### `--gc-report` (200 operations)

| Workload | Time/op | Alloc/op | Pause share | Peak heap | Held |
| :--- | ---: | ---: | ---: | ---: | ---: |
| ReadDocument | 12.326 ms | 9,600,144 B | 26.3% | 42,760,136 B | 8,504,976 B |
| ParseAdapter | 12.045 ms | 9,600,195 B | 26.8% | 42,767,752 B | 8,513,368 B |
| ReadLargeDocument (parallel) | 210.410 ms | 123,431,600 B | 56.8% | 243,513,688 B | 88,387,112 B |

### `--alloc-report` (200 reads through `GedcomImportAdapter().Parse`)

Allocated per read: 9,652,051 B (benchmark file, 724,342 B) and 97,528,059 B (large file, 7,448,347 B). The largest types by sampled share, the same order on both files: `System.String` 13.6%, `Individual` 9.4%, `EventDetail` 8.8%, `PendingPointer[]` 6.0%, `PendingValueCheck[]` 4.4% (2.9% on the large file), `IndividualEvent` 4.4%, `System.String[]` 4.4%, `PersonalName` 4.2%, `Place` 4.0%, `Family` 3.5%, `GedcomDate` 3.0%.

Strings a read document holds: 32,004 and 1,286,584 B (benchmark file), 320,004 and 12,950,584 B (large file); duplicate text is 64.6% and 64.2% of those bytes (831,768 and 8,319,768 B). The fields with the most duplicate bytes, large file: `GedcomDate.Raw` 2,879,904 B, `Place._name` 1,919,952 B, `NamePieces._surnames[]` and `NamePieces._givens[]` 1,279,968 B each, `Individual.Sex.Raw` 959,976 B. These files are synthetic, with few distinct values, so the duplicate share is higher than a real file's; the private file's figures are kept out of the repository.

### After Plan 4 (commit `6c89c8f`)

Taken after the kept part (sharing repeated values within one typed read, `71c0c22` and `854f922`) and after the dropped part was reverted. Same files and same two reports as the baseline above; the times come from a machine that may have been busy, so the byte figures are the ones to compare. The A/B that decided each part is in the [release notes](../release-notes/2.1.0.md#memory).

#### `--gc-report` (200 operations)

| Workload | Time/op | Alloc/op | Pause share | Peak heap | Held |
| :--- | ---: | ---: | ---: | ---: | ---: |
| ReadDocument | 11.092 ms | 9,088,597 B | 25.3% | 42,202,448 B | 7,961,176 B |
| RoundTrip | 14.126 ms | 10,540,190 B | 19.3% | 37,818,440 B | n/a |
| ReadLargeDocument (parallel) | 200.992 ms | 120,136,839 B | 56.9% | 237,435,600 B | 82,953,776 B |

Against the baseline: allocation per read 5.3% less on the benchmark file (9,600,144 to 9,088,597 B) and 2.7% less on the large file (123,431,600 to 120,136,839 B); memory held 6.4% less (8,504,976 to 7,961,176 B) and 6.1% less (88,387,112 to 82,953,776 B).

#### `--alloc-report` (200 reads through `GedcomImportAdapter().Parse`)

Allocated per read: 9,137,893 B (benchmark file) and 92,087,291 B (large file), 5.3% and 5.6% less than 9,652,051 and 97,528,059 B. `System.String` fell from 13.6% to 8.7% of the sampled allocation on the benchmark file (793,941 B per read).

Strings a read document holds: 16,008 and 742,720 B (benchmark file), against 32,004 and 1,286,584 B. Duplicate text fell from 64.6% to 38.8% of those bytes (831,768 to 287,904 B). What remains is `GedcomDate.Raw` (287,904 B on the benchmark file, 5,998 duplicates), because dates are not shared: sharing them cost about 4.5% on the typed read.

### Record

The recorded run of the gated set at commit `6c89c8f`, label "2.1 Plan 4 (read allocation)", is in [history.md](history.md). No gated row was more than 10% over its reference; `MeasureReadingDocument` was 8.436 ms and `MeasureReadingLargeDocument` 171.778 ms (2.5% under the old reference of 176.092 ms; the new reference is 166.8 ms).

## 2.3 line stage shortcuts

Measured on 2026-12-29 for [issue 19](https://github.com/tafallen/gedcom-vector/issues/19), after the [design](../superpowers/specs/2026-12-29-gv23-line-stage-shortcuts-design.md). Every figure is the lower of two same-session means, except where it says otherwise. Public files only. The machine was slower that day than when the gate references were taken (`main` itself read the large file 11.4% over its reference in the gated comparison), so compare the columns, not the days.

### Each step

`Run-Benchmarks.ps1 -Stages -NoHistory`, in the order `main`, 1, 2, 3, twice. Each step includes the ones before it.

| Row | `main` (`919d244`) | 1: short path (`b68f21f`) | 2: cheap hash (`3fa93c4`) | 3: tag table (`1686145`) |
| :--- | ---: | ---: | ---: | ---: |
| `ReadStageStructures` | 3.457 ms | 2.950 ms | 2.826 ms | 2.717 ms |
| `MeasureReadingDocument` | 9.176 ms | 8.604 ms | 8.398 ms | 8.464 ms |
| `MeasureReadingLargeDocument` (parallel) | 186.461 ms | 184.991 ms | 184.901 ms | 187.826 ms |

Each step made the stage faster by more than its two rounds differ, so by that rule all three could stay. The tag table did not make a whole read faster, so the gated comparison measured the branch with and without it.

### All gated rows

`Run-Benchmarks.ps1 -NoHistory`, in the order `main`, with the table, without it, twice.

| Row | `main` | With the tag table | Without it (kept) | Allocated, `main` | Allocated, kept |
| :--- | ---: | ---: | ---: | ---: | ---: |
| `MeasureReadingLargeDocument` | 185.878 ms | 186.131 ms (+0.1%) | 185.175 ms (-0.4%) | 120,018,256 B | 120,022,008 B |
| `MeasureParsingGedcomVector` | 9.018 ms | 8.392 ms (-6.9%) | 8.327 ms (-7.7%) | 9,078,978 B | 9,078,978 B |
| `MeasureExporting` | 5.090 ms | 5.210 ms (+2.4%) | 5.061 ms (-0.6%) | 1,452,742 B | 1,452,715 B |
| `MeasureExportingContext` | 5.128 ms | 5.124 ms (-0.1%) | 5.115 ms (-0.3%) | 1,452,745 B | 1,452,574 B |
| `QueryChildrenLinq` | 9.443 us | 9.452 us (+0.1%) | 9.577 us (+1.4%) | 600 B | 600 B |
| `QueryChildrenFluent` | 15.65 ns | 15.77 ns (+0.8%) | 15.62 ns (-0.2%) | 64 B | 64 B |
| `CreateTreeContext` | 1.146 ms | 1.142 ms (-0.3%) | 1.135 ms (-1.0%) | 772,049 B | 772,048 B |
| `MeasureReadingStructures` | 4.922 ms | 4.079 ms (-17.1%) | 4.111 ms (-16.5%) | 5,634,972 B | 5,634,972 B |
| `MeasureReadingDocument` | 8.996 ms | 8.433 ms (-6.3%) | 8.193 ms (-8.9%) | 9,078,986 B | 9,079,002 B |
| `MeasureReadingWithDiagnostics` | 9.278 ms | 8.623 ms (-7.1%) | 8.448 ms (-8.9%) | 9,079,730 B | 9,079,730 B |
| `MeasureRoundTrip` | 16.478 ms | 15.781 ms (-4.2%) | 15.709 ms (-4.7%) | 10,532,326 B | 10,532,262 B |
| `MeasureWritingDocument` | 5.121 ms | 5.280 ms (+3.1%) | 5.224 ms (+2.0%) | 1,452,780 B | 1,452,739 B |
| `MeasureConvertingDocument` | 27.156 ms | 26.185 ms (-3.6%) | 26.463 ms (-2.6%) | 17,456,271 B | 17,456,473 B |

`MeasureWritingDocument` was 2.01% slower on the kept side and runs none of the changed code, so it was measured again on its own, three rounds a side: 5.309 ms on `main` and 5.071 ms on the kept side (-4.5%, lowest of three). The difference in the table is noise.

### Result

The rule asked for `MeasureReadingDocument` at least 2% faster and no gated row more than 2% slower. It is 8.9% faster, and no row is slower by more than 2% that the second measurement confirmed. Kept: the short path and the cheap hash. Taken out: the tag table, because a whole read is no faster with it. The parallel read of the large file does not change (-0.4%). Allocation does not change either; it was not a goal.

The gate references of the four reading rows whose new mean is under them were lowered in `baseline.json`. `QueryChildrenLinq` was also 0.6% under its reference, but it runs none of the changed code, so its reference stays.

After these measurements the limit at which the string pool changes its hash was lowered from 100 entries to 32, so that a crafted file which stays just under it costs less. Ordinary xrefs never walked more than 9, so the figures above still hold; they were not measured again.

### Release check

The recorded run at `4090393`, label "2.3.0 release check", is in [history.md](history.md). Six rows were more than 10% over their references, so they were measured against 2.2.0 (`a097b48`) in one session on 2026-12-30, three alternating rounds a side. Each figure is the mean of the three rounds.

| Row | 2.2.0 | 2.3.0 | Change |
| :--- | ---: | ---: | ---: |
| `MeasureExporting` | 5.399 ms | 5.370 ms | -0.5% |
| `MeasureExportingContext` | 5.443 ms | 5.206 ms | -4.4% |
| `MeasureWritingDocument` | 5.359 ms | 5.360 ms | 0.0% |
| `CreateTreeContext` | 1.196 ms | 1.198 ms | +0.2% |
| `MeasureRoundTrip` | 16.908 ms | 16.373 ms | -3.2% |
| `MeasureReadingLargeDocument` | 189.2 ms | 191.0 ms | +1.0% |

2.2.0 is as far over the references, so the cause is the machine, not the code. The references stay.
