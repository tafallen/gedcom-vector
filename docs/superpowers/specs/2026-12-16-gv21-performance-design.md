# Gedcom.Vector 2.1: Speed and Efficiency Design

Status: approved with the user's decisions of 2026-12-16 (section 9). Follows the 2.0 design (`2026-11-21-gedcom-vector-2-0-design.md`, section 8) and the Plan 8 results in `docs/performance_roadmap.md`.

## 1. Intent

2.0.0 reads and writes the full GEDCOM model, losslessly, and pays for it: parsing takes 2.9x and exporting 3.0x the 1.x time, and a parse allocates 3.4x as much. Plan 8 took the known small levers. This design names the larger ones, says which change behaviour and which do not, and puts them in an order that buys the most for the least risk.

Figures (4,000-individual benchmark file, same session, 2026-12-16, commit `0c4b42b`, lower mean of two runs):

| Operation | 1.x | 2.0.0 |
| :--- | ---: | ---: |
| Parse to the typed model | 2.95 ms, 2.68 MB | 8.64 ms, 9.25 MB |
| Read raw structures only (`MapModel = false`) | | 4.57 ms, 5.63 MB |
| Read the typed document | | 8.60 ms, 9.25 MB |
| Write the document | | 4.38 ms, 1.45 MB |
| Export to a string | 1.45 ms, 4.79 MB | 4.32 ms, 1.45 MB |
| Convert 5.5.1 to 7.0 | | 24.4 ms, 16.7 MB |

So a typed read is about 4.6 ms of line reading and raw tree building plus 4.0 ms of mapping, checking and pointer resolution. Almost every object a typed read allocates survives into the model (Gen1 collections nearly equal Gen0 in the benchmark), so garbage collection cost now comes from promoting live objects, not from short-lived garbage.

## 2. Goals, non-goals, anti-goals

**Goals**
- The default typed read is at least 30% faster than 2.0.0 (target: 6 ms or less on the benchmark file).
- A round trip of an unchanged document (read, then write in the same version) approaches the 1.x export time.
- Lower allocation per typed read, measured in bytes and in objects promoted.
- Every change is measured stage by stage, so a gain or a loss is attributed to the stage that caused it.

**Non-goals**
- Matching the 1.x parse time with the full model and every check on. 1.x read a fraction of the file.
- Multi-targeting or older runtimes.

**Anti-goals (a failure even if faster)**
- Any loss of data: lossless round trip stays a hard requirement.
- A diagnostic that 2.0.0 reports and 2.1 never reports. A diagnostic may move from the read to the first access of the structure it concerns, but it is always reported, and a call (for example `EnsureMapped` or `Validate`) gives every diagnostic of the document at once.
- A diagnostic or exception that carries a value from the file.
- Thread-unsafe reads of a document that 2.0.0 allowed to be shared.
- New package dependencies, reflection, or anything that breaks Native AOT and trimming.

## 3. Constraints

- `net10.0`, `TreatWarningsAsErrors`, PublicAPI analyzers; every new public member is listed and reviewed.
- Written output is byte-identical to 2.0.0 for the same document and write options.
- Defaults may change in 2.1 (user decision, section 9). Each changed default is listed in the 2.1 release notes with the option that restores the 2.0.0 behaviour.
- The Plan 8 keep rule: a change stays only if a same-session A/B (two runs each side, lower means) shows at least 2% off its target or 3% off its allocation, and no gated row more than 2% slower. The 2.0.0 gate in `docs/benchmarks/baseline.json` stays; a kept change lowers its reference.
- The private file is measured locally only and never named in the repo.

## 4. Approaches considered

**A. Deferring or skipping work (behaviour changes).** Read-time checks off or deferred (idea 2), typed records mapped on first use (idea 1). Largest gains, but each adds an option and a second code path whose results must match the first.

**B. Internal changes with identical output.** Byte-level reading (4), flat raw tree (5), shared values (6), parallel mapping (7), byte-level writing (8), pre-sizing (9). Safe for callers, each a few percent, cumulative.

**C. Writer pass-through for unchanged records (idea 3).** A new mechanism (change tracking) whose gain is large for read-edit-write workloads and nil for build-from-scratch workloads.

**Chosen:** measurement first, then deferred checks (A) together with byte-level reading (B), then mapping on first use (A) and pass-through writes (C), each with its own design pass. By the user's decisions, the A items become the defaults in 2.1, each with an option that restores the 2.0.0 behaviour. B's remaining items follow when the stage benchmarks show their stage is the cost.

## 5. The ideas

Each has a GitHub issue. Expected gains are estimates from the 2.0.0 figures and Plan 4 and Plan 8 measurements, not measurements.

1. **Typed records mapped on first use** ([#6](https://github.com/tafallen/gedcom-vector/issues/6)). Keep each record's raw tree after the read and map it when the caller first touches it. A read costs about what `MapModel = false` costs (4.6 ms); callers that use only some record types never pay for the rest. Needs: thread-safe one-time mapping per record, a defined point at which mapping diagnostics appear, the raw trees kept alive (the Plan 8 node pool cannot recycle them), and pointer resolution that maps on demand. The default in 2.1 (section 9), with an option for an eager read as in 2.0.0.
2. **Read-time checks optional or deferred** ([#17](https://github.com/tafallen/gedcom-vector/issues/17)). The mapper parses and checks every date, time, age and pointer so it can report diagnostics; in Plan 4 forcing those parses took `MeasureReadingDocument` from 19.6 to 24.4 ms (+25%). An option (for example `GedcomReadOptions.Checks`: `OnAccess`, `Full` or `None`) defers or skips them. Expected 1 to 2 ms. The 2.1 default is `OnAccess`: each check runs, and its diagnostic is reported, when the value is first used or when the caller asks for every diagnostic. `Full` restores the 2.0.0 behaviour; `None` never reports them and is never the default.
3. **Unchanged records written from their original lines** ([#18](https://github.com/tafallen/gedcom-vector/issues/18)). If a record has not been edited since the read and the target version is the source version, the writer copies its original lines. Needs change tracking on every model object, including list edits, and a rule for records whose referenced xrefs changed. Expected: an unchanged round trip near the 1.x export time.
4. **Byte-level UTF-8 reading** ([#19](https://github.com/tafallen/gedcom-vector/issues/19)). Find line ends, levels, xrefs and tags in UTF-8 bytes (`SearchValues<byte>`, `IndexOfAny`), and decode only values to strings. Other encodings keep the character path. Expected: a share of the 4.6 ms line and structure stage and of its string allocation. Replaced on 2026-12-29 by [shortcuts on the character path](2026-12-29-gv23-line-stage-shortcuts-design.md), which measured about the same gain.
5. **The raw tree in flat arrays** ([#20](https://github.com/tafallen/gedcom-vector/issues/20)). Hold the raw tree in parallel arrays (level, tag, value, parent, first child) and create `GedcomStructure` objects only for the structures the model keeps (extensions, extension records). Extends the Plan 8 node pool; removes most raw-tree objects rather than recycling them.
6. **Shared values per read** ([#21](https://github.com/tafallen/gedcom-vector/issues/21)). Intern repeated values (sex codes, `TYPE` text, frequent places, date texts) in a per-read table, so the model holds one string per distinct value. Lowers bytes and objects promoted.
7. **Records mapped in parallel** ([#22](https://github.com/tafallen/gedcom-vector/issues/22)). Map independent records on several cores, then resolve pointers. Helps large files only; diagnostics must keep file order and the per-read tables must be safe under it.
8. **Byte-level writing.** Write UTF-8 straight to an `IBufferWriter<byte>` or `PipeWriter` instead of character chunks encoded afterwards. Removes a copy and the chunk clear on return (2.2% of the Plan 8 profile). Overlaps [#7](https://github.com/tafallen/gedcom-vector/issues/7).
9. **Pre-sized collections and frozen lookups.** Size record lists and dictionaries from a header count or a first cheap pass; use `FrozenDictionary` for fixed tag lookups. Overlaps [#8](https://github.com/tafallen/gedcom-vector/issues/8).

## 6. Measurement

- **Stage benchmarks** ([#16](https://github.com/tafallen/gedcom-vector/issues/16)). Split the read into line reading, raw tree building, mapping, pointer resolution and checks, and the write into planning, formatting and encoding, each its own ungated BenchmarkDotNet row, so each idea is judged on its stage.
- **Garbage collection.** Record Gen0, Gen1 and Gen2 counts and promoted bytes beside time and allocation for every typed read row.
- **Unbiased profiles.** ETW or PerfView CPU sampling before choosing writer or mapper work; the Plan 8 EventPipe profile misled.
- **A large file.** The private file (about eight times the benchmark file) is measured locally for every kept change, to catch costs that grow with size. Its figures stay out of the repo.
- **A round-trip row.** A new gated row reads the benchmark file and writes it back unchanged, the workload idea 3 targets.

## 7. Order of work

1. Stage benchmarks, garbage collection columns and the round-trip row (no library change).
2. Idea 2 (checks option) and idea 4 (byte-level reading), each under the keep rule.
3. Idea 1 (mapping on first use): its own design pass first; it decides the fate of idea 5.
4. Idea 3 (pass-through writes): its own design pass first.
5. Ideas 5 to 9 when the stage benchmarks show their stage is the cost.

## 8. Left to the builder

- Option names and shapes, within the rule that defaults keep 2.0.0 behaviour.
- Which stage boundaries the benchmarks use, provided each idea maps to one stage.
- Whether ideas 8 and 9 ship inside #7 and #8 or as their own changes.

## 9. Decisions (user, 2026-12-16)

1. **Mapping on first use may become the default.** Mapping diagnostics then appear on first access of a record, or all at once when the caller asks for them, instead of during the read.
2. **Faster defaults ship in 2.1, not 3.0.** 2.1 may change defaults where the speed gain is measured. Each changed default is named in the release notes with the option that restores the 2.0.0 behaviour. The public API keeps its 2.0.0 signatures; only behaviour behind them changes.
