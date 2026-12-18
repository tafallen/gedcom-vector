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
