# Gedcom.Vector Architecture Guide

This document describes the design principles, the reading and writing pipelines, and the performance-oriented implementation details of `Gedcom.Vector` 2.2. The full design is in [the 2.0 design spec](superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md). The 1.x pipeline is gone; [the release notes](release-notes/2.0.0.md#moving-from-1x-to-20) map its types to the new ones.

---

## 1. High-Level Architecture

`Gedcom.Vector` turns GEDCOM 5.5.1 and 7.0 streams into a typed, mutable `GedcomDocument`, and back. It is lossless: every structure of the input is kept, either in a typed model member or verbatim as an extension, and written back. Two limits apply: a line over 1,048,576 characters is cut and reported, and a write can reorder lines (see [the writer](#4-the-export-pipeline)).

It depends only on the `Microsoft.Extensions.*` abstractions for configuration, dependency injection, logging and options. It targets .NET 10 and is Native AOT and trimming compatible.

```mermaid
graph TD
    Stream[Stream Input] --> Adapter[GedcomImportAdapter]
    Adapter --> Detector[GedcomEncodingDetector]
    Detector --> Lines[GedcomLineReader]
    Lines --> Tokenizer[GedcomLineTokenizer]
    Tokenizer --> Structures[GedcomStructureReader]
    Structures -->|one record tree at a time| Reader[GedcomDocumentReader]
    Reader --> Mapper[GedcomModelMapper + StructureMap rules]
    Mapper --> Document[GedcomDocument]
    Builder[GedcomBuilder] --> Document
    Document <--> Context[GedcomTreeContext]
    Document --> Export[GedcomExportWriter]
    Export -->|another version| Converter[GedcomVersionConverter]
    Converter --> Writer[GedcomDocumentWriter]
    Export -->|same version| Writer
    Writer --> LineWriter[GedcomLineWriter]
    LineWriter --> Output[Stream / String Output]
```

---

## 2. The Import Pipeline

**`GedcomImportAdapter`** is the public entry point. `Parse` reads a seekable stream from its start. `ParseAsync` copies the stream into memory asynchronously, then parses it. `ParseParallelAsync` parses several streams across CPU cores. `MaxFileSizeBytes` is enforced on the stream's length and on the bytes read, so a stream that grows or misreports its length cannot pass it; a file over the limit gives a document with only a `FileTooLarge` diagnostic.

### Step A: Encoding Detection
* **`GedcomEncodingDetector`** reads the first 4 KB, and up to 64 KB while the header goes on. A byte order mark (UTF-8 or UTF-16) decides; then UTF-16 without one, recognised by its first two characters (`0` and a space); then the encoding that `GedcomImportOptions.EncodingName` names, which the adapter resolves once (`TryResolve`) and passes to every read in `GedcomReadOptions.NamedEncoding`; then the header's own level-1 `CHAR` line, found with `GedcomLineTokenizer`, so it is exactly the line the parser reads. UTF-8 is the fallback. The names it knows are listed in the README.
* **`GedcomTextReaderFactory`** wraps the stream in a reader for that encoding. Bytes that are not valid UTF-8 are read as Windows-1252, and invalid UTF-16 as U+FFFD, by `CountingDecoderFallback`, which counts them; a sequence split across two reads decodes as in one. ANSEL is read as Latin-1 characters and decoded later.
* **`AnselDecoder`** maps ANSEL (all of Z39.47) to Unicode with flat `char[256]` tables, and puts each mark after its letter. **`AnselComposition`** then composes letters and marks with its own table, which gives what `Normalize(FormC)` does with culture data; under `InvariantGlobalization` that method changes nothing. Undefined bytes become U+FFFD; `GedcomStructureReader` counts them in values. Pointers are not decoded, like the xrefs they name.
* Anything not decoded gives one `UndecodableText` (2007) warning per file, with the first line and the number of places.

### Step B: Lines and Tokens
* **`GedcomLineReader`** decodes the stream into a pooled character buffer and yields one line at a time with its line number; an over-long line is cut and flagged rather than read without limit.
* **`GedcomLineTokenizer`** splits a line span into level, xref, tag and value without allocating, and records the lenient repairs it made (leading whitespace, extra delimiters, malformed xrefs, invalid tags). An xref ends at the first space, except one with spaces in it (5.5.1 allows them) on a record line: at most 22 characters, with a tag after it and no tag after its first space. The tag after it must be a standard or an extension tag, or have at least three characters and no lower-case letter (`CanFollowSpacedXref`); any other word is taken for one of a text. A plain line (one digit, a space, a valid tag, then the end or a space and the value) takes a short path, `TryTokenizePlain`; it may only take a line that `TokenizeFull` reads the same way, and tests compare the two.

### Step C: Structure Reader
* **`GedcomStructureReader`** keeps a level stack and builds one level-0 record tree of `GedcomStructure` nodes at a time, so memory for the raw tree stays proportional to the largest record, not the file.
* `CONC` and `CONT` lines are folded into their parent's value (`CONT` as a line break), and each physical line's `@@` escape is decoded once, by the 5.5.1 or 7.0 rule.
* Malformed lines become diagnostics plus placeholder structures, so no line is lost; skipped levels, misplaced continuations and stray text are repaired leniently.
* Tags are pooled in a small per-read pool, and pointer values share the string instance of the record xref they name. Each is a **`GedcomStringPool`**, which starts with a cheap hash that is the same in every process. A crafted file could make its keys collide, so a lookup that walks more than 100 entries changes the pool, once and for good, to the randomized `string.GetHashCode`. Each parent's children are stored as one exact-size array; the public `Children` list is created only when used.

### Step D: Document Reader
* **`GedcomDocumentReader`** detects the version from `HEAD`, decodes ANSEL on folded values (an all-ASCII value is not copied), resolves 7.0 `SCHMA` extension URIs, and hands each record to the mapper as soon as it is read.
* A 5.5.1 file in which a record has an xref with spaces is read twice: such a value is a pointer only when a record has that xref, and the record can come after it. The first read collects the xrefs and is thrown away, its diagnostics included.

### Step E: Model Mapper
* **`GedcomModelMapper`** and **`MapContext`** map each record tree into the typed model through data-driven **`StructureMap<T>`** tables. Each rule names a child tag, its structure type id, the versions it applies to, its cardinality, its payload shape and pointer target, and carries both the delegate that maps it and the delegate that writes it, so reading and writing cannot drift.
* A map can name a hook that runs before its rules: `MoveMisplaced` lets the media maps (`MisplacedMedia`) move a `FORM` or `TITL` that stands beside the only `FILE` of an `OBJE` under that file, with a `MisplacedMediaValue` (3016) note.
* Structures are modelled down to `MapContext.MaxModelledLevel` (100). `StructureMap.MapChildren` keeps a deeper child whole as an extension, with one `NestingTooDeep` (3017) warning; the parts of a scalar at level 100 (a date's `TIME` and `PHRASE`) are still mapped with it (`MappingRegistry.MapsChildrenAsElements`). So the recursion of the mapper and the writer is bounded, and the walks of extensions use explicit stacks (`WriteContext.CollectUris`, `GedcomLineWriter.WriteStructure`, `StructurePathFinder`, `XrefRows`). A file nested to level 999 reads, writes and converts on a 256 KB stack.
* A child with no rule at its position is kept whole in the parent's `Extensions` with its `SourceOrder`; a standard tag kept this way, a repeat beyond the spec's cardinality, or a payload of the wrong shape raises a diagnostic. Nothing is overwritten.
* Dates, times and ages are parsed as they are mapped, so invalid ones are reported with their line; each distinct date text is parsed once per read.
* After the last record, every queued pointer is checked against the record index: dangling and mistyped pointers raise diagnostics and are kept as written. The index and queue hold values, not nodes, so each record's raw tree can be collected once it is mapped.

---

## 3. The Typed Model (`Gedcom.Vector.Model`)

* **`GedcomDocument`** holds the header, the record lists (individuals, families, sources, repositories, shared notes, multimedia, submitters), the 5.5.1 submission, extension records and diagnostics.
* Every element derives from **`GedcomElement`** (`SourceOrder`, `Extensions`); records derive from **`GedcomRecord`** (xref, identifiers, change and creation dates, notes).
* Enumerations are **`GedcomEnumValue<TEnum>`**, so an extension or unknown value round-trips as its raw text.
* **`GedcomDate`** keeps its exact text and parses on first use into a kind, start and end **`DateValue`** and a **`DateSortRange`** in Julian Day Numbers (Gregorian, Julian, Hebrew and French Republican calendars), so dates in different calendars sort together. **`GedcomTime`** and **`GedcomAge`** work the same way.
* **`GedcomStructure`** is the verbatim node used for extensions; `ToGedcomText` and `ParseGedcomText` convert it to and from GEDCOM text exactly.

---

## 4. The Export Pipeline

**`GedcomExportWriter`** is the public entry point. It writes a document in its `SourceVersion`, or converts it first when `GedcomWriteOptions.TargetVersion` is the other version. `WriteAsync` writes into memory, then copies the result asynchronously.

* **`GedcomDocumentWriter`** walks the same `StructureMap<T>` rules in reverse, through a write plan cached per structure type and version. It writes a parent's single values first (such as `SEX`), then its other children and extensions sorted by `SourceOrder`, then those without a `SourceOrder`, in the specification's order. So the first write of a file can reorder lines; writing the result again gives the same bytes.
* Each list is written in its own order. `SourceOrder` places the list's elements among the parent's other children: in a list that was not reordered, an element without one goes directly before the next element that has one, or last. In a reordered list only the order within the list is kept. `Extensions` and `ExtensionRecords` are sorted by `SourceOrder`. `WriteQueue` sorts each level by `long` keys, so each 64-byte item moves once.
* `GedcomBuilder` numbers the names and events of individuals, which keeps them before the family links.
* `WriteContext.WriteQueued` refuses a model element below level 100 with `InvalidOperationException`; only code can build one.
* `WriteContext.Entry` refuses a null entry in a list of model objects with `InvalidOperationException`, which names the list, the index and the record. Every loop of the writer over such a list must read its entries with it, or run after a check that did (`CheckKinds`, for the events and attributes that one rule per tag goes through); `NullEntryTests` finds the lists by reflection and fails for one that does not. `GedcomLineWriter.WriteStructure` does the same for `GedcomStructure.Children`. A null in a list of strings is no value, and is skipped.
* **`GedcomLineWriter`** formats lines into pooled character chunks, escapes leading `@`, and folds long 5.5.1 values onto `CONC` lines at the configured maximum length. A 5.5.1 file is written header first and streamed to the target through one pooled chunk; a 7.0 file is buffered so the header can declare every extension tag in `SCHMA`.
* Output is UTF-8, or UTF-16 for 5.5.1, with a configurable line ending (CRLF by default).

### Version Conversion
**`GedcomVersionConverter`** writes the document in its own version, reads it back as raw structures, converts each one by its row of the conversion table, sweeps up what the target version cannot hold, and maps the result into a new document. `DowngradeStrategy` decides whether such structures are dropped or kept as `_` extensions; `UID`, `EXID` and `RESN` (except one of only commas) are kept in 5.5.1 whatever the strategy, and so are, where a row calls `ConversionScope.KeepAsExtension`, some values that neither version allows (`_SEX male`) and an exact date that the target can hold only as text. A `LANG` outside the language table follows the strategy. The rows' walk marks a structure that the source version's rules do not cover (`ConversionSession.MarkSourceExtension`) and does not enter it. A record that they reject only for its value (`0 @S1@ SOUR text`) is converted there as that record, and its value is added as a `NOTE` afterwards (`RecordTextRule`). The loss sweep, which knows the structure's place in the result, converts a marked one with a tag of its own by the rows when the target's rules cover it, and otherwise keeps it as a `_` extension, whatever the strategy. The rules know a structure by its type and not by its place, so the sweep has its own check (`LossSweep.IsUnderPlainParent`) for the places where 5.5.1 allows nothing under a `PLAC`, an exact date or a link to a multimedia record; what stands there follows the strategy. The `ConversionReport` has one entry per converted or lost structure. When everything is converted, the entries of structures kept below one that was dropped are taken out (`ConversionSession.RemoveUntrueEntries`). Its one `DiagnosticBag` collects the diagnostics of the write, the read, the rows and the mapping, so the cap and the `DiagnosticsTruncated` entry are for the whole conversion. The source document is not changed. What a row removes or adds among siblings is collected, and made in one pass once all of them are visited (`ConversionSession.ApplyEdits`), so many removals take linear time. Before the rows run, `MisplacedMedia.MoveRaw` moves a misplaced media `FORM` that either version can hold, and for 7.0 `XrefRows.Find` reserves the xrefs in use; after the loss sweep, `XrefRows.Run` renames the xrefs that 7.0 does not allow, with every pointer to them, and reports each with `XrefRenamed` (5010). Text shaped like a pointer, under a tag that takes none, is not renamed: the walk takes its pointer flag away (`XrefRows.TakeAsText`), so the 7.0 writer escapes it. Structures below level 100 are copied unconverted (`ConversionScope.MarkTooDeep`, reported once with 3017), apart from the renaming. The conversions are listed in the [release notes](release-notes/2.0.0.md#version-conversion-plan-5b-after-preview1).

### GEDZIP
**`GedzipAdapter`** reads `gedcom.ged` from the root of an archive (or the only root-level `.ged`, for archives made by 1.x) through a seekable stream over the zip entry, so `MaxFileSizeBytes` also bounds unpacking. It writes `gedcom.ged` in 7.0, and builds the text in memory first, so a write that fails leaves the output untouched.

`CreateGedzipWithMedia` converts to 7.0 first, so the files that 5.5.1 embeds are in multimedia records too. `GedzipPath` turns each payload into a plain local path and decides whether it can be an entry's name on every system. `GedzipMediaPacker` names all files before it opens the first, so a new name is never the path of a missing file, and copies them into the archive. `gedcom.ged` comes last, from a copy of the document (`GedcomDocument.WithMultimedia`) that shares all but the records with new paths. `ExtractMedia` goes from the document's paths to the entries: an entry's own name never reaches the disk, and a path does only when `GedzipPath.IsEntryName` accepts it.

---

## 5. The Fluent API Layer

### Fluent Builder API (`GedcomBuilder`)
* `AddIndividual`, `AddFamily` and `AddMultimedia` register a record at once and return its builder (`IndividualBuilder`, `FamilyBuilder`, `MultimediaBuilder`), so calls need not be chained.
* Xrefs are checked by the call that receives them, against the rules of the document's version (7.0 by default).
* `Build()` creates a new document each time, links family members both ways, and sets the header lines the version requires.

### Fluent Query & Mutation Context (`GedcomTreeContext`)
* **Index**: one node per individual and family, found by xref. Relationships come from the families' `HUSB`, `WIFE` and `CHIL`; a pointer to a missing individual is skipped. Most individuals are in one family per role, which is held without a list.
* **Queries**: `ChildrenOf`, `SpousesOf` and `ParentsOf` cover every family, give each person once, and return lists that later edits do not change. A query takes about 16 ns, over 600 times faster than a LINQ scan of the benchmark tree (9.6 µs).
* **Edits**: the add, update and delete methods change the document and the index together, without indexing the tree again. Updates and deletes search the document's record list. Family edits also keep the members' `FAMS` and `FAMC` links up to date, and `AddIndividual` adds the links to families that already name the individual. `DeleteIndividual` removes the deleted record's own links to the families it was in. `AddChild` adds one child and its link, and `RemoveChild` removes them, without looking at the other individuals. `AddMultimedia` adds a record and no link. `DeleteMultimedia` walks the whole model and removes every link to the record; a 5.5.1 link with files of its own only loses its pointer. Sources, repositories, shared notes and submitters are added and deleted in the same way; their delete removes a citation or note link with everything on it. `CountLinksTo` counts the pointers to a record of any type, outside extensions.
* **New xrefs**: `NewXref<TRecord>()` counts up from the highest number of the type's letter in the xrefs and pointers of the whole typed model, extensions included. The scan runs on the first call and on the first call after `Refresh()`.
* **Model walk**: `ModelWalker` visits every xref, pointer and list of links (media, source citations, repository citations, notes, submitters). `XrefNumbers` (new xrefs), `LinkCounter` (`CountLinksTo`), `MediaLinkRemover` and the removers in `RecordLinkRemovers.cs` (deleted records) derive from it. Tests walk the model by reflection and fail when it misses a pointer property or a place for a link.
* **Snapshot**: a change made directly to the document is not seen until the context is told. `UpdateFamily` takes in a change to a family's members and updates their links. `Refresh()` takes in a change to the document's lists; it does not repair links. The model exposes plain `List<T>`s, so the context cannot watch them.
* **Cost**: indexing a 4,000-person tree takes 1.05 ms and 0.71 MB, and pays off after about 110 queries.

### Dependency Injection
`AddGedcomImport` registers `IGedcomImportAdapter` and `IGedcomExportWriter` as singletons and validates `GedcomImportOptions`. Options binding is source-generated, so it works under Native AOT. Logging is optional.

---

## 6. Diagnostics

`GedcomDiagnostic` records a code, a severity, the line, the record xref and the tag path. Messages never contain values from the file, so diagnostics of private trees can be logged. They are kept in the order raised. `GedcomImportOptions.MaxDiagnostics` caps the Info and Warning entries of a read; errors and the one `UndecodableText` warning are always kept, and a final `DiagnosticsTruncated` entry gives the number left out. A write and a conversion each have a cap of 10,000 that works the same way.

---

## 7. Checks

* **Accounting**: the reader can record where each line went (`GedcomReadOptions.RecordLineAccounting`), and the mapper what became of each raw structure. The tests use both to show that every line of a corpus file reaches a structure or a diagnostic, and every structure a model member or an extension.
* **Round trips**: a file is written and read back in its own version, and converted to the other version and back. A test comparer finds every difference; after the conversions only those that a report entry names are allowed.
* **Corpus**: these checks run over the smoke corpus and 136 pinned public files, the round trips over the spec fixtures too. Only the accounting leaves out the two public GEDZIP archives. `expected-failures.json` lists the accepted failures with their causes, and an entry that no longer fails makes its check fail.
* **Validation**: `tools/Test-GedValidate.ps1` has an independent validator judge the 7.0 and the 5.5.1 output of the corpus. The results are in the release notes of [2.0.0](release-notes/2.0.0.md#corpus-and-validation-plan-7-after-preview1) for 7.0 and of [2.2.0](release-notes/2.2.0.md#conversion-to-551) for 5.5.1.
* **Native AOT**: `tools/Compare-AotJit.ps1` runs a Native AOT and a JIT build of the smoke app over the smoke corpus and the committed public files, and fails on any difference in output.

---

## 8. Cost

On the 4,000-individual benchmark file (2026-12-16, commit `0c4b42b`), reading the raw structures takes 4.6 ms and the full parse to the typed model 8.6 ms (9.25 MB allocated, of which the finished model is about 8.2 MB). Writing to a string takes 4.3 ms. In the same session the 1.x code at `3c0ff61` took 3.0 ms and 1.4 ms. That is about three times as long as 1.x, which read and wrote a few fields of each individual, family and media record, and other records only as raw lines. A profile on 2026-12-05 put about 45% of a full read in garbage-collection pauses, driven by the raw tree and the model; Plan 8 reuses the raw nodes once a record is mapped, which took 29% off the allocation. See the [performance roadmap](performance_roadmap.md).
