# 2.1 cutting what a read allocates (#21)

Status: draft for the user's review, 2026-12-20, with the builder check's answers. Follows the 2.1 speed design (`2026-12-16-gv21-performance-design.md`, idea 6, #21) and the Plan 3 result: parallel reading is held back by garbage collection, so allocation is now the cost that matters.

## 1. Intent

The library's users are editing apps: people open a family tree, edit it and save. Opening allocates far more than the file's size, and the open document keeps much of it. Both cost: allocation slows the open (garbage collection took 38% of a read of a real 3.4 MB file), and what the document keeps is memory the app holds for as long as the file is open.

An allocation profile of a read (2026-12-19; a sampled allocation listener plus a walk of the strings a read document holds) found, for a real 3.4 MB file that allocates 28.0 MB per read:

| What | About | Share | Kept by the open document |
|---|---|---|---|
| Extensions (`GedcomStructure`, `GedcomExtension`, their arrays and lists) | 5.1 MB | 18% | yes |
| Duplicate text: equal strings held as separate instances, mostly `SourceCitation.Page` (1.33 MB) and extension values (1.04 MB), then places, dates, name pieces and sex | 3.45 MB | 12% | yes |
| The read's internal queues: pending pointers (1.5 MB), the record index dictionary, pending value checks | 3.3 MB | 12% | no |
| One-item lists for given names and surnames | 0.8 MB | 3% | yes |

55% of the string memory the open document holds is duplicate text. The synthetic benchmark file overstates duplicate names and dates and has no extensions, so it understates the extension share; both files are measured (section 6).

Success: a read allocates markedly less (the two parts below target about 6.7 MB, 24%, on that file), the open document holds less (about 3.4 MB less there), and no read is slower.

## 2. Goals, non-goals, anti-goals

Goals:
1. **Share repeated values within one read.** Equal value texts of the kinds that repeat become one string instance per read, so the document holds each text once.
2. **Cheaper internal queues.** The pending pointers, the record index and the pending value checks allocate less per read.

Non-goals:
- How extensions are stored (`GedcomExtension`, `GedcomStructure`): the largest item, but both are public types, and it is where #20 (flat arrays for the raw tree) would land. A later design.
- The one-item name lists (public `List<string>` properties); left for that later design or a small change of its own.
- Sharing across reads (a process-wide intern table): it would keep text alive after the document is gone.
- Writing.

Anti-goals:
- Any change to what a read gives: the document, every value (by `string.Equals`), diagnostics, exceptions, written bytes. Only instance identity may change: equal texts may now be the same instance.
- A read that is slower beyond the keep rule's 2%. Plan 8 measured pooling every short value in the structure reader at 13% to 24% slower on the raw read and dropped it; this design must not repeat that.
- Unbounded memory: any table that shares values is bounded per read and dropped with the read.
- No new package, no reflection, nothing that breaks Native AOT or trimming; no diagnostic or exception carries a value from the file.

## 3. Constraints

- `net10.0`, C# 14, `TreatWarningsAsErrors`, PublicAPI analyzers. No public API change.
- The keep rule (2.1 speed design, section 3), widened for this work by the user (2026-12-20): each part on its own, a same-session A/B, two runs each side, lower means. A part passes when its target row is at least 2% faster, or allocates at least 3% less, or the open document holds at least 3% less memory (measured after a full garbage collection, section 6); and in every case no gated row is more than 2% slower.
- Benchmarks on a quiet machine, same session. The private file is measured locally by the controller only and its figures stay out of the repo.
- No em-dash (U+2014) in any file the work writes.

## 4. Approaches considered

For sharing values (goal 1):
1. **Pool by tag in the structure reader (chosen).** Only lines whose tag is on a short list of tags that repeat (`PAGE`, `PLAC`, `DATE`, `SEX`, `GIVN`, `SURN`, `TYPE`, and values of extension tags, the underscore tags) are looked up in a bounded per-read pool, keyed on the value span, so a repeat allocates nothing. Other lines pay one tag comparison. It is the only option that saves allocation, not just memory held, and it avoids most of the per-line cost that sank Plan 8's attempt.
2. **Pool every short value.** Tried in Plan 8: 13% to 24% slower. Rejected.
3. **Share in the mapper after the string exists.** No allocation saved, only memory held; and it touches every mapping rule. Rejected.

For the queues (goal 2), the builder chooses per queue between smaller entries (keep only what is needed to raise the diagnostic, rebuild the rest when it is raised) and right-sizing from what is already known (for example, the record count when the index is built). Reusing arrays from a pool across reads is allowed only where it does not keep large arrays alive between reads.

The user chose to cover goals 1 and 2 and leave extension storage for later (2026-12-20). The approach for goal 1 is the author's call from the profile and the Plan 8 result.

## 5. How it works

### Sharing values

- The pool lives in the structure reader for one read, beside today's pointer pool (`GedcomStringPool`), and is dropped with it. It may be the same class with a second instance or a variant; the builder decides.
- A line is pooled when its tag is on the list and its value is at most a length limit (long enough for citation pages; the profile's average page is about 85 characters). The list and the limit are constants, chosen from measurement on both files.
- The pool is bounded (a maximum number of entries, like the date parse cache's 16,384). When it is full, values are created as today.
- Values are decoded as today (version escapes, ANSEL) before pooling, so the pooled text is exactly the text a read gives now.
- Pooling is switched on per caller, as the node pool is today: on for the typed document read (`MapModel`), off for raw reads (`MapModel = false`, raw structure reading, the converter's read), which gain little from shared strings and are where Plan 8 measured its slowdown (author's call, 2026-12-20).
- The parallel read (Plan 3) has one pool per worker; equal texts in different chunks may be different instances, which no contract promises otherwise.

### The queues

- Pending pointers are the largest: today each entry holds the xref, the expected kind, the line, the tag, the record xref and the path, though only dangling or mismatched pointers raise a diagnostic. Diagnostics keep their exact order, so pointers are still checked after mapping, never early; and raw nodes are recycled after mapping, so nothing can be rebuilt from them later. What remains is packing each entry (for example an id into the read's interned paths and tags in place of references). That saving may be small; if it does not pass the keep rule it is dropped and the release notes say so (author's call, 2026-12-20).
- The record index dictionary and the indexed-record list are built at a size known only at the end; the builder may size them from the record count where the reader knows it.
- Pending value checks (`OnAccess`) are kept until `Diagnostics` is first read, so their size is also memory the document holds until then.

## 6. Measurement

- Each part has its own A/B under the keep rule: `MeasureReadingDocument` and `MeasureReadingLargeDocument` are the target rows, allocation and time both, and every gated row must not get more than 2% slower.
- A new measurement of memory held: the bytes a read document keeps alive after a full garbage collection, for the benchmark file and, locally, the private file. It is a new column of the benchmark project's `--gc-report` mode (reported, not gated by `Run-Benchmarks.ps1`), and it decides the keep rule's third condition. It goes in the stage baseline and the release notes beside the allocation figures.
- The allocation profile becomes a checked-in report mode of the benchmark project (`--alloc-report`: a sampled allocation listener with a breakdown by type, and a walk of the strings a read document holds with total and duplicate bytes by field), so it can be rerun after each part on both files; it prints only type names, field names, counts and sizes. The private file's figures go to the user in chat only (author's call, 2026-12-20).

## 7. Decided

- Cover goals 1 and 2; extension storage and the one-item lists are later work (user, 2026-12-20).
- Pool by tag in the structure reader, bounded and per read, on for typed document reads only (author's call, 2026-12-20, from the profile and Plan 8's measurement).
- Memory held by the open document counts toward the keep rule, at 3% (user, 2026-12-20).
- Diagnostics keep their exact order; pending pointers are packed, not checked early (author's call, 2026-12-20).
- No public API change; no change in behaviour except instance identity of equal strings.

## 8. Left to the builder

- The tag list and the length limit, from measurement.
- The pool's bound and its data structure (Plan 8 found a `Dictionary` span lookup slower than `GedcomStringPool`'s own table).
- For each queue: smaller entries, right-sizing, or both.
- Whether the two parts are one plan with two A/Bs or two plans.
