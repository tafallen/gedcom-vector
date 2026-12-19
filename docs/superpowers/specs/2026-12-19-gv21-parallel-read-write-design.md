# 2.1 parallel reading and writing (#22)

Status: approved by the user, 2026-12-19. Reading shipped in 2.1 Plan 3 as opt-in (`MaxDegreeOfParallelism` defaults to 1), not on by default as section 2 says: on the large benchmark file it was 10.8% faster with 27% more allocation and 77% more peak heap, and garbage collection limited the gain on files of a few MB, so the maintainer kept 2.0.0 behaviour as the default (2026-12-19). Writing (Plan B) is on hold until allocation comes down (#21, #20). Follows the 2.1 speed design (`2026-12-16-gv21-performance-design.md`, idea 7 and section 9) and replaces idea 1 (#6, mapping on first use) as the next large lever; #6 stays parked.

## 1. Intent

The library's users are editing apps: people open a family tree file, add people, edit records, attach documents and images, and save. The waits they feel are opening and saving. Mapping on first use (#6) does not help them: the first screen needs the people and the families, which in a real file are 85% of the lines (a 6,600-record private file: `INDI` 77%, `OBJE` 13%, `FAM` 8%, the rest 2%).

What does help: records are independent. Pointers are xref strings, checked after mapping against an index of xrefs and record kinds, so no record's mapping needs another record. A large file can therefore be read and written record by record on several cores and the results joined in file order.

Files the size of the user's real one are in scope: the private file reads in about 65 ms, roughly seven times the benchmark file, so it is a "large file" here and small-file overhead (worker start-up, chunk sizing, merging) is a main concern, not an afterthought.

Success: a large file opens and saves markedly faster on a multi-core machine (the expectation is 2 to 3 times on 16 cores; an estimate, to be measured), while the document, its diagnostics and the written bytes are exactly what a single-threaded run gives.

## 2. Goals, non-goals, anti-goals

Goals:
- Read (lines, raw structures, typed model) of a large file in parallel, record by record.
- Write a large document in parallel, record by record.
- On by default in 2.1 for files above a size threshold, with an option to turn it off (section 9 of the 2.1 speed design: faster defaults ship in 2.1, each named in the release notes with the option that restores 2.0.0 behaviour).

Non-goals:
- Mapping on first use (#6), pass-through writes (#18), change tracking.
- Parallel version conversion (`GedcomVersionConverter`); it stays single-threaded before the write, and can be a later change.
- Parallel building of `GedcomTreeContext`.
- Speeding up small files. Below the threshold the code path is today's.

Anti-goals (a failure even if it is faster):
- Any difference from a single-threaded run in the document (records, their order, `SourceOrder`, every value), in `Diagnostics` (codes, order, lines, paths, the cap and its truncation entry), in exceptions (type and which record raises it), or in written bytes.
- A deadlock, a lost exception, or a thread left running after `Read` or `Write` returns.
- Unbounded memory: the parallel path may hold the whole file in memory once, never more than one extra copy.
- Breaking Native AOT or trimming, adding a package, or using reflection.
- A diagnostic or exception that carries a value from the file.

## 3. Constraints

- `net10.0`, C# 14, `TreatWarningsAsErrors`, PublicAPI analyzers; every new public member in `PublicAPI.Unshipped.txt` and `ApiShapeTests`.
- The public API keeps its 2.0.0 signatures; new options only.
- The keep rule (2.1 speed design, section 3): a same-session A/B, two runs each side, lower means. Its target rows here are new large-file rows (section 6). No existing gated row may be more than 2% slower. If the measured threshold falls below the benchmark file's size, the existing rows take the parallel path too; that is allowed, and any row that gets faster has its gate reference lowered (author's call, 2026-12-19: the thresholds follow the measurement, not the benchmark file).
- Benchmarks on a quiet machine, same session. The private file is measured locally by the controller only and its figures stay out of the repo.
- No em-dash (U+2014) in any file the work writes.

## 4. Approaches considered

1. **Parallel reading and writing, record by record (chosen).** Behaviour unchanged, large gain for large files on several cores. Costs: thread-pool use inside a library, per-read tables per worker, the file held in memory on the parallel path.
2. **Mapping on first use plus pass-through writes (#6, #18).** About 15% off an open for an editor, which touches people and families first; a save gains only for record types never opened. Needs change tracking behind every setter and list, and moves when diagnostics appear. Too much risk for this gain.
3. **Cheaper single-threaded work (#21 shared values, #20 flat arrays).** Safe, 5 to 10% each. A complement after this change, not a replacement.

The user chose 1 on 2026-12-19.

## 5. How it works

### Reading

1. **Gate.** The parallel path runs only when all hold: the option allows it, there is no collector (the converter's reads stay single-threaded), line accounting is off, the model is mapped (`MapModel`), the encoding is a byte-oriented one where a level-0 line can be found by bytes (UTF-8, ASCII, ANSEL, the ANSI code pages; not UTF-16), and the input is at least the threshold in size. Otherwise today's path runs unchanged.
2. **Buffer.** The input is read into one byte array (it is already bounded by `MaxFileSizeBytes` in the adapter; the reader's own limits apply as today).
3. **Header first, single-threaded.** Everything up to and including `HEAD` is read as today: version detection, the 7.0 schema (`SCHMA`), stray text before the header. This fixes the state every record needs.
4. **Split.** One vectorised scan of the rest finds level-0 line starts (a line terminator followed by `0` and a delimiter) and counts lines and records before each split point, so every chunk knows its first line number and its first record index. Chunks are runs of whole records of roughly equal byte size, a few per core.
5. **Map in parallel.** Each worker turns its chunk into lines, raw structures and typed records with its own line reader, structure reader, string pool, node pool, date parse cache, diagnostic bag and pointer queue, into its own partial record lists.
6. **Join in file order.** Partial lists are appended chunk by chunk, so every list and `SourceOrder` is as a single-threaded read leaves it. Diagnostic bags are merged in chunk order under the cap, with the same rule `DeferredValueChecks` uses (2.1 Plan 2): each item re-added to one bag of the configured maximum, suppressed counts added, so the list, the truncation entry and its count equal the single-threaded list. Deferred value checks (`OnAccess`) are merged the same way, positions offset per chunk.
7. **Finish, single-threaded.** Records after `TRLR`, the trailer checks, the undecodable-text count (summed over chunks, first line the lowest), pointer resolution against one index built from all chunks, and the 5.5.1 spaced-xref second read (the found sets of all chunks united, then the parallel read run again as today's code reads twice).
8. **Exceptions.** If any worker throws, the exception of the lowest-numbered chunk is rethrown as is (not wrapped in `AggregateException`), after all workers have stopped. A single-threaded read would have thrown that same exception first, since chunks are in file order and a later chunk's exception cannot precede it.

### Writing

1. **Gate.** The option allows it and the document has at least a threshold number of records. Otherwise today's path.
2. **Header and conversion as today.** Validation and `ConvertIfNeeded` run first, single-threaded.
3. **Write records in parallel.** Records are split into chunks in output order; each worker writes its chunk with its own write context into its own buffer, collecting its diagnostics and whatever document-level state the writer gathers today (for example the extension tags that a 7.0 `HEAD.SCHMA` lists, written after the body when the header is not first).
4. **Join.** Buffers are written to the stream in order after the header; state and diagnostics merged in order. The bytes equal a single-threaded write.
5. **Memory and failures (author's call, 2026-12-19).** A 5.5.1 write streams today with memory that does not grow with the document, and that stays true: the parallel write is a bounded, ordered pipeline, with workers at most a fixed number of chunks ahead of the one thread that writes to the stream, which waits for the next chunk in order. A 7.0 write already holds the body when the header comes last and may keep doing so. If a chunk throws, the chunks before it are written, nothing after it, and its exception is rethrown as is once the workers have stopped, so the stream holds the same prefix of records a single-threaded write leaves.

## 6. Measurement

- New benchmark rows: a large synthetic file (the benchmark file's generator scaled up, at least ten times its records), read and written, parallel default against `MaxDegreeOfParallelism = 1`. These are the keep rule's target rows and join the gated set.
- Speed and memory both (user, 2026-12-19). Every new row reports time and allocated bytes (BenchmarkDotNet's memory diagnoser) and the garbage collection columns. Because the parallel path holds the file in memory and runs several workers at once, allocation alone does not show its cost: the `--gc-report` mode also gains, for the large file both ways, the peak managed heap during one read and one write (the highest `GC.GetGCMemoryInfo` heap size seen), so the extra copy of the file and the workers' tables are visible. Both go in the history and the release notes.
- The existing gated rows must not move more than 2%.
- The private file: read and write, both ways, locally by the controller, figures to the user in chat only.
- A stress test of equality: every public corpus file and a large generated file read and written both ways, documents compared by their written bytes and diagnostic lists compared item by item, run with the threshold forced to zero so every file takes the parallel path.

## 7. Decided

- Approach 1 (user, 2026-12-19).
- On by default in 2.1 above the threshold, with a way to restore 2.0.0 behaviour (user decision of 2026-12-16, section 9 of the 2.1 speed design).
- #6 stays parked; #22 is this design.
- Author's call, 2026-12-19: the option limits parallelism within one file only. `GedcomImportAdapter.ParseParallelAsync`, which already reads several files at once, reads each of them single-threaded, so the two never stack up on the thread pool; its 2.0.0 behaviour across files is unchanged.

## 8. Left to the builder

- The option's name and shape. Suggested: `MaxDegreeOfParallelism` on `GedcomImportOptions`, `GedcomReadOptions` and `GedcomWriteOptions`, an `int` where 0 means "use the processor count above the threshold" (the default) and 1 means single-threaded as in 2.0.0.
- The thresholds (bytes for reading, records for writing), from measurement: the lowest size where the parallel path is not slower.
- Chunk count and size, and whether workers use `Parallel.For` with a bounded degree or a partitioner.
- Whether the string pool is per worker (equal strings may then be distinct instances across chunks, which no public contract promises) or shared.
- The order of delivery: reading first, writing second, each under its own keep rule, may be two plans.
