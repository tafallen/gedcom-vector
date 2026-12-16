# Stage baseline for 2.1 (2026-12-16)

The first run of the stage rows of 2.1 Plan 1 (GitHub issue #16), at commit `f782f4e`, on the 4,000-individual, 2,000-family benchmark file, one session on a quiet machine. Stage rows are ungated; run them with `./tools/Run-Benchmarks.ps1 -Stages`. Each read stage row goes one step further than the one before, so a stage's cost is the difference between two rows.

## Rows

| Row | Mean | Allocated | GCs/1k ops (0/1/2) |
| :--- | ---: | ---: | :--- |
| `ReadStageLines` | 0.500 ms | 16,152 B | 0.98/0/0 |
| `ReadStageStructures` | 3.633 ms | 5,262,653 B | 613.28/136.72/66.41 |
| `ReadStageMapped` | 7.926 ms | 9,048,470 B | 1062.5/984.38/234.38 |
| `ReadStageResolved` | 8.597 ms | 9,244,977 B | 1078.13/1015.63/250 |
| `MeasureReadingDocument` (gated) | 8.633 ms | 9,245,115 B | 1078.13/1015.63/312.5 |
| `ParseDistinctDates` | 0.459 ms | 1,200,000 B | 143.07/0/0 |
| `WriteStageFill` | 4.003 ms | 3,096 B | 0/0/0 |
| `WriteStageToStream` | 4.105 ms | 1,096 B | 0/0/0 |
| `MeasureWritingDocument` (gated) | 4.491 ms | 1,452,809 B | 140.63/140.63/140.63 |

## What each stage costs

| Stage | Time | Allocated | From |
| :--- | ---: | ---: | :--- |
| Reading and decoding lines | 0.50 ms | 16 KB | `ReadStageLines` |
| Building the raw structures | 3.13 ms | 5.25 MB | `ReadStageStructures` minus `ReadStageLines` |
| Mapping the typed model, with date parsing and checks | 4.29 ms | 3.79 MB | `ReadStageMapped` minus `ReadStageStructures` |
| Resolving pointers | 0.67 ms | 0.20 MB | `ReadStageResolved` minus `ReadStageMapped` |
| The rest of a real read (header, version) | 0.04 ms | 0 | `MeasureReadingDocument` minus `ReadStageResolved`, within noise |
| Filling the write's line buffers | 4.00 ms | 3 KB | `WriteStageFill` |
| Making the string | 0.49 ms | 1.45 MB | `MeasureWritingDocument` minus `WriteStageFill` |
| Encoding to UTF-8 bytes | 0.10 ms | 0 | `WriteStageToStream` minus `WriteStageFill` |

The benchmark file has two distinct date texts, so the mapping stage hardly pays for date parsing. `ParseDistinctDates` gives the uncached cost: 6,000 distinct dates in 0.46 ms, about 77 ns and 200 B each. A file with one distinct date per event would add about that much to its read.

The gated round trip, `MeasureRoundTrip` (read the file and write it back in its own version), has its reference at 14.05 ms and 10.70 MB, about 1 ms more than a read and a write measured apart (8.63 ms and 4.49 ms). The cause is not measured here; the round trip has 1,560 collections per 1,000 operations against 1,080 for a read alone.

## Garbage collection

From `dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --gc-report` (200 operations after 20 warm-up operations, one process, no statistics):

| Workload | Time/op | Alloc/op | GCs/1k ops (0/1/2) | Pause/op | Pause share | Promoted/op |
| :--- | ---: | ---: | :--- | ---: | ---: | ---: |
| ReadDocument | 9.552 ms | 9,245,004 B | 1080/1045/340 | 2.860 ms | 29.9% | 5,122,521 B |
| ParseAdapter | 8.914 ms | 9,244,968 B | 1075/1035/335 | 2.778 ms | 31.2% | 5,047,768 B |
| RoundTrip | 14.615 ms | 10,696,907 B | 1560/1505/490 | 2.709 ms | 18.5% | 7,471,270 B |

About 30% of a typed read is garbage collection pause, and the collector promotes about 5 MB per read: more than half of what a read allocates survives a collection, because the model under construction is live. Nearly every gen 0 collection is also a gen 1 collection. Lowering allocation alone helps less than lowering what survives: the raw structures, which are garbage once a record is mapped, are the part that does not need to be promoted.
