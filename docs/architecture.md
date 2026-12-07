# Gedcom.Vector Architecture Guide

This document describes the design principles, the reading and writing pipelines, and the performance-oriented implementation details of `Gedcom.Vector` 2.0. The full design is in [the 2.0 design spec](superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md). The 1.x pipeline is gone; [the release notes](release-notes/2.0.0.md#moving-from-1x-to-20) map its types to the new ones.

---

## 1. High-Level Architecture

`Gedcom.Vector` turns GEDCOM 5.5.1 and 7.0 streams into a typed, mutable `GedcomDocument`, and back. It is lossless: every structure of the input is kept, either in a typed model member or verbatim as an extension, and written back. Two limits apply: a line over 1,048,576 characters is cut and reported, and a write can reorder lines (see [the writer](#4-the-export-pipeline)).

It has no third-party dependencies; it uses only the `Microsoft.Extensions.*` abstractions for configuration, dependency injection, logging and options. It targets .NET 10 and is Native AOT and trimming compatible.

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
* **`GedcomEncodingDetector`** looks at the first 4 KB. A byte order mark (UTF-8 or UTF-16) decides; without one, the header's `CHAR` line does, and UTF-8 is the fallback.
* **`AnselDecoder`** maps ANSEL to Unicode with flat `char[256]` tables and a stack-allocated buffer for combining marks.

### Step B: Lines and Tokens
* **`GedcomLineReader`** decodes the stream into a pooled character buffer and yields one line at a time with its line number; an over-long line is cut and flagged rather than read without limit.
* **`GedcomLineTokenizer`** splits a line span into level, xref, tag and value without allocating, and records the lenient repairs it made (leading whitespace, extra delimiters, malformed xrefs, invalid tags).

### Step C: Structure Reader
* **`GedcomStructureReader`** keeps a level stack and builds one level-0 record tree of `GedcomStructure` nodes at a time, so memory for the raw tree stays proportional to the largest record, not the file.
* `CONC` and `CONT` lines are folded into their parent's value (`CONT` as a line break), and each physical line's `@@` escape is decoded once, by the 5.5.1 or 7.0 rule.
* Malformed lines become diagnostics plus placeholder structures, so no line is lost; skipped levels, misplaced continuations and stray text are repaired leniently.
* Tags are pooled in a small per-read table, and pointer values share the string instance of the record xref they name. Each parent's children are stored as one exact-size array; the public `Children` list is created only when used.

### Step D: Document Reader
* **`GedcomDocumentReader`** detects the version from `HEAD`, decodes ANSEL on folded values (an all-ASCII value is not copied), resolves 7.0 `SCHMA` extension URIs, and hands each record to the mapper as soon as it is read.

### Step E: Model Mapper
* **`GedcomModelMapper`** and **`MapContext`** map each record tree into the typed model through data-driven **`StructureMap<T>`** tables. Each rule names a child tag, its structure type id, the versions it applies to, its cardinality, its payload shape and pointer target, and carries both the delegate that maps it and the delegate that writes it, so reading and writing cannot drift.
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
* Elements created in code have no `SourceOrder`, so they come last, unless the code sets one. `GedcomBuilder` sets it on the names and events of individuals, which keeps them in call order.
* The order of a list does not count, so a list that was reordered or inserted into must be numbered again (`list[i].SourceOrder = i`), or the write undoes the change.
* **`GedcomLineWriter`** formats lines into pooled character chunks, escapes leading `@`, and folds long 5.5.1 values onto `CONC` lines at the configured maximum length. A 5.5.1 file is written header first and streamed to the target through one pooled chunk; a 7.0 file is buffered so the header can declare every extension tag in `SCHMA`.
* Output is UTF-8, or UTF-16 for 5.5.1, with a configurable line ending (CRLF by default).

### Version Conversion
**`GedcomVersionConverter`** writes the document in its own version, reads it back as raw structures, converts each one by its row of the conversion table, sweeps up what the target version cannot hold, and maps the result into a new document. `DowngradeStrategy` decides whether such structures are dropped or kept as `_` extensions. The `ConversionReport` has one entry per converted or lost structure. The source document is not changed. The conversions are listed in the [release notes](release-notes/2.0.0.md#version-conversion-plan-5b-after-preview1).

### GEDZIP
**`GedzipAdapter`** reads `gedcom.ged` from the root of an archive (or the only root-level `.ged`, for archives made by 1.x) through a seekable stream over the zip entry, so `MaxFileSizeBytes` also bounds unpacking. It writes `gedcom.ged` in 7.0, and builds the text in memory first, so a write that fails leaves the output untouched. Media files are neither packed nor unpacked.

---

## 5. The Fluent API Layer

### Fluent Builder API (`GedcomBuilder`)
* `AddIndividual`, `AddFamily` and `AddMultimedia` register a record at once and return its builder (`IndividualBuilder`, `FamilyBuilder`, `MultimediaBuilder`), so calls need not be chained.
* Xrefs are checked by the call that receives them, against the rules of the document's version (7.0 by default).
* `Build()` creates a new document each time, links family members both ways, and sets the header lines the version requires.

### Fluent Query & Mutation Context (`GedcomTreeContext`)
* **Index**: one node per individual and family, found by xref. Relationships come from the families' `HUSB`, `WIFE` and `CHIL`; a pointer to a missing individual is skipped. Most individuals are in one family per role, which is held without a list.
* **Queries**: `ChildrenOf`, `SpousesOf` and `ParentsOf` cover every family, give each person once, and return lists that later edits do not change. A query takes about 22 ns, about 600 times faster than a LINQ scan of the benchmark tree (13.2 µs).
* **Edits**: the add, update and delete methods change the document and the index together, without indexing the tree again. Updates and deletes search the document's record list. Family edits also keep the members' `FAMS` and `FAMC` links up to date, and `AddIndividual` adds the links to families that already name the individual.
* **Snapshot**: a change made directly to the document is not seen until the context is told. `UpdateFamily` takes in a change to a family's members and updates their links. `Refresh()` takes in a change to the document's lists; it does not repair links. The model exposes plain `List<T>`s, so the context cannot watch them.
* **Cost**: indexing a 4,000-person tree takes 1.19 ms and 0.72 MB, and pays off after about 90 queries.

### Dependency Injection
`AddGedcomImport` registers `IGedcomImportAdapter` and `IGedcomExportWriter` as singletons and validates `GedcomImportOptions`. Options binding is source-generated, so it works under Native AOT. Logging is optional.

---

## 6. Diagnostics

`GedcomDiagnostic` records a code, a severity, the line, the record xref and the tag path. Messages never contain values from the file, so diagnostics of private trees can be logged. They are kept in the order raised. `GedcomImportOptions.MaxDiagnostics` caps the Info and Warning entries of a read; errors are always kept, and a final `DiagnosticsTruncated` entry gives the number left out.

---

## 7. Cost

On the 4,000-individual benchmark file (2026-12-07, commit `673ef08`), reading the raw structures takes 6.7 ms and the full parse to the typed model 14.9 ms (13.0 MB allocated, of which the finished model is about 8.2 MB). Writing to a string takes 6.5 ms. That is about three times as long as 1.x, which read and wrote a few fields of each individual, family and media record, and other records only as raw lines. A profile on 2026-12-05 put about 45% of a full read in garbage-collection pauses, driven by the raw tree and the model, so allocation is the main lever left; see the [performance roadmap](performance_roadmap.md).
