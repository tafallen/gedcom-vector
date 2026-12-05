# Gedcom.Vector Architecture Guide

This document describes the design principles, parsing/exporting pipelines, and performance-oriented implementation details of the `Gedcom.Vector` library.

Version 2.0 (preview) carries two pipelines side by side. Sections 1 to 4 describe the 1.x pipeline behind the public `GedcomImportAdapter`, `GedcomExportWriter`, `GedcomTreeContext` and `GedcomBuilder` API, unchanged in 2.0.0-preview.1. Section 5 describes the lossless 2.0 pipeline and typed model, which replaces the 1.x pipeline in 2.0.0. The full design is in [the 2.0 design spec](superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md).

---

## 1. High-Level Architecture

`Gedcom.Vector` acts as a high-performance streaming pipeline that transforms raw binary streams into highly structured, queryable C# record models, and vice-versa. 

The library adheres to a **low-allocation, span-based tokenizing** philosophy, making it extremely fast and memory-efficient. It has no third-party dependencies; it uses only the `Microsoft.Extensions.*` abstractions for configuration, dependency injection, logging and options. It targets .NET 10 and is Native AOT and trimming compatible.

### Data Flow Diagram

```mermaid
graph TD
    Stream[Stream Input] --> Detector[GedcomEncodingDetector]
    Detector --> Parser[StreamingGedcomParser]
    Parser --> SIMD[SearchValues SIMD Line Reader]
    SIMD --> SpanParser[Zero-Alloc Span Parser]
    SpanParser --> StringPool[GedcomStringPool]
    StringPool --> ParseResult[GedcomParseResult]
```

---

## 2. The Import (Parsing) Pipeline

The parsing pipeline processes files in a streaming, single-pass zero-allocation fashion:

### Step A: Encoding Detection
* **Component**: `GedcomEncodingDetector`
* **Behavior**: Scans the first 4KB of the input stream. It prioritizes Byte Order Marks (BOM) for `UTF-8` and `UTF-16` encodings. If no BOM is present, it uses a fast span-based regex search for the `CHAR` tag header.
* **Encodings Supported**: `UTF-8`, `UTF-16 (Unicode)`, `ANSEL`, `ANSI (Windows-1252)`.

### Step B: Zero-Alloc SIMD Line Reader & Tokenizer
* **Component**: `StreamingGedcomParser`
* **Behavior**: Reads text directly from stream buffers into a 64KB rented `char[]` buffer (`ArrayPool<char>`).
* **SIMD Acceleration**: Uses `SearchValues<char>` containing line breaks (`\r`, `\n`) to locate line boundaries across 16–32 byte vectors in single CPU instructions.
* **Span Slicing**: Slices line levels, cross-references (`XrefId`), tags, and values using C# character spans (`ReadOnlySpan<char>`) without allocating intermediate line strings.

### Step C: Single-Pass Streaming Record Parser
* **Component**: `StreamingGedcomParser`
* **Behavior**: Maintains a level-0 state machine (`INDI`, `FAM`, `OBJE`). Recognized entities are populated directly from line spans into `PersonRecord`, `FamilyRecord`, and `MediaReferenceRecord` as lines stream by.
* **Memory Optimization**: Completely bypasses intermediate `GedcomLine`, `GedcomNode`, and child `List<GedcomNode>` AST heap allocations, cutting transient memory allocations by >77%.

### Step D: Ansel Decoder
* **Component**: `AnselDecoder`
* **Behavior**: Maps ANSEL combining diacritics and spacing characters to their respective Unicode points.
* **Memory Optimization**:
  * Employs flat `char[256]` arrays for $O(1)$ constant time lookups instead of hashing dictionaries.
  * Uses a stack-allocated struct `PendingMarks` to buffer combining marks before they are attached to base characters, allocating **zero memory** in standard cases.

### Step E: Span-Based String Pooling
* **Component**: `GedcomStringPool`
* **Behavior**: Deduplicates tags, `XrefId` strings, surnames, given names, dates, and places across the parsed result.
* **Memory Optimization**: Employs a custom span-hashed lookup table over `ReadOnlySpan<char>`, guaranteeing **zero allocations on pool hits**.

---

## 3. The Export (Serialization) Pipeline

The export pipeline is designed to serialize structured data with minimal memory usage, supporting high-concurrency environments.

```mermaid
graph LR
    ParseResult[GedcomParseResult] --> LookupPhase[LINQ-Free Lookup Map]
    LookupPhase --> Utf8Writer[Utf8StreamWriter]
    Utf8Writer --> Output[Stream / String Output]
```

### Step A: LINQ-Free Lookup Phase
Before serialization, relationships (such as events grouped by person, or media linked to entities) are mapped using single-pass loops to populate lookup dictionaries, avoiding the overhead of `GroupBy`, `SelectMany`, and lambda delegates.

### Step B: Direct UTF-8 `Utf8StreamWriter` Output
* **Direct UTF-8 Formatting**: Formats constant tokens (`"0 "u8`, `" INDI\n"u8`, `"1 NAME "u8`) directly as static UTF-8 byte spans without text encoder overhead or string formatting allocations.
* **Buffered Streaming**: Writes directly to target streams via a 64KB rented buffer (`ArrayPool<byte>`), reaching serialization speeds over **2.5 million individuals per second** (1.54 ms for 4,000 individuals and 2,000 families on .NET 10).

---

## 4. The Fluent API Layer

The Fluent API layer provides a strongly-typed developer interface for building trees and querying/mutating relationships.

```mermaid
graph TD
    Builder[GedcomBuilder] --> BuildOp[Build]
    BuildOp --> ParseResult[GedcomParseResult]
    ParseResult --> ToCtx[ToContext]
    ToCtx --> TreeCtx[GedcomTreeContext]
    TreeCtx --> Getters[O(1) Relationship Queries]
    TreeCtx --> Mutators[O(1) Incremental Updates]
```

### Fluent Builder API (`GedcomBuilder`)
* **How It Works**: Orchestrated by `GedcomBuilder`, it delegates record-specific building to sub-builders (`PersonBuilder`, `FamilyBuilder`, `MediaBuilder`). Sub-builders maintain state properties and automatically commit their built records back to the root lists when transitioning (e.g., `.AddPerson()` or `.AddFamily()` calls) or when `.Build()` is invoked.
* **Benefits**: Extremely readable syntax; prevents manual record instantiation and list grouping errors. Ensures consistent reference links.
* **Costs**: Modest transient memory allocations for builder class instantiations, which are garbage-collected immediately upon calling `.Build()`.

### Fluent Query & Mutation Context (`GedcomTreeContext`)
* **How It Works**: Wraps raw `GedcomParseResult` and builds indexed lookup dictionaries mapping cross-reference IDs (`XrefId`) to entities and relationships.
* **Benefits**: 
  * **High Performance**: Traverses parent, child, and spouse relations in $O(1)$ constant time, bypassing $O(N)$ list-scanning LINQ operations.
  * **Incremental Mutability**: Exposes mutator methods (`AddPerson`, `UpdatePerson`, `DeletePerson`, `AddFamily`, `DeleteFamily`) that update lookup dictionaries and backing collections in $O(1)$ time, completely avoiding full $O(N)$ tree indexing recomputations.
* **Costs**:
  * **Initialization**: Indices are built during instantiation, taking **1.24 ms** and allocating **1.04 MB** of memory for a 4,000-person tree (scales linearly $O(N)$).
  * **Query Speed**: Traversal queries execute in **33 ns** (about **310x faster** than a LINQ scan at 10.3 µs).
  * **Break-Even Point (CPU)**: In a 4,000-person tree, context indexing pays off after about **120 queries**.

---

## 5. The 2.0 Pipeline and Typed Model (preview)

The 2.0 pipeline is lossless: every line of the input is kept, either in a typed model member or verbatim as an extension in its original position, so a same-version write reproduces the input byte for byte. In 2.0.0-preview.1 the model types are public and the reader and writer are internal; they become public when the 1.x API moves onto the new model.

```mermaid
graph TD
    Stream[Stream Input] --> Detector[GedcomEncodingDetector]
    Detector --> Lines[GedcomLineReader]
    Lines --> Tokenizer[GedcomLineTokenizer]
    Tokenizer --> Structures[GedcomStructureReader]
    Structures -->|one record tree at a time| Reader[GedcomDocumentReader]
    Reader --> Mapper[GedcomModelMapper + StructureMap rules]
    Mapper --> Document[GedcomDocument]
    Structures --> Diagnostics[Diagnostics]
    Mapper --> Diagnostics
    Document --> Writer[GedcomDocumentWriter]
    Writer --> LineWriter[GedcomLineWriter]
    LineWriter --> Output[Stream / String Output]
```

### Step A: Lines and Tokens
* **`GedcomLineReader`** decodes the stream into a pooled character buffer and yields one line at a time with its line number; an over-long line is cut and flagged rather than read without limit.
* **`GedcomLineTokenizer`** splits a line span into level, xref, tag and value without allocating, and records the lenient repairs it made (leading whitespace, extra delimiters, malformed xrefs, invalid tags).

### Step B: Structure Reader
* **`GedcomStructureReader`** keeps a level stack and builds one level-0 record tree of `GedcomStructure` nodes at a time, so memory for the raw tree stays proportional to the largest record, not the file.
* `CONC` and `CONT` lines are folded into their parent's value (`CONT` as a line break), and each physical line's `@@` escape is decoded once, by the 5.5.1 or 7.0 rule.
* Malformed lines become diagnostics plus placeholder structures, so no line is lost; skipped levels, misplaced continuations and stray text are repaired leniently.
* Tags are pooled in a small per-read table, and pointer values share the string instance of the record xref they name. Each parent's children are stored as one exact-size array; the public `Children` list is created only when used.

### Step C: Document Reader
* **`GedcomDocumentReader`** detects the version from `HEAD`, decodes ANSEL on folded values (an all-ASCII value is not copied), resolves 7.0 `SCHMA` extension URIs, and hands each record to the mapper as soon as it is read.

### Step D: Model Mapper
* **`GedcomModelMapper`** and **`MapContext`** map each record tree into the typed model through data-driven **`StructureMap<T>`** tables. Each rule names a child tag, its structure type id, the versions it applies to, its cardinality, its payload shape and pointer target, and carries both the delegate that maps it and the delegate that writes it, so reading and writing cannot drift.
* A child with no rule at its position is kept whole in the parent's `Extensions` with its `SourceOrder`; a standard tag kept this way, a repeat beyond the spec's cardinality, or a payload of the wrong shape raises a diagnostic. Nothing is overwritten.
* Dates, times and ages are parsed as they are mapped, so invalid ones are reported with their line; each distinct date text is parsed once per read.
* After the last record, every queued pointer is checked against the record index: dangling and mistyped pointers raise diagnostics and are kept as written. The index and queue hold values, not nodes, so each record's raw tree can be collected once it is mapped.

### The Typed Model (`Gedcom.Vector.Model`)
* **`GedcomDocument`** holds the header, the record lists (individuals, families, sources, repositories, shared notes, multimedia, submitters), the 5.5.1 submission, extension records and diagnostics.
* Every element derives from **`GedcomElement`** (`SourceOrder`, `Extensions`); records derive from **`GedcomRecord`** (xref, identifiers, change and creation dates, notes).
* Enumerations are **`GedcomEnumValue<TEnum>`**, so an extension or unknown value round-trips as its raw text.
* **`GedcomDate`** keeps its exact text and parses on first use into a kind, start and end **`DateValue`** and a **`DateSortRange`** in Julian Day Numbers (Gregorian, Julian, Hebrew and French Republican calendars), so dates in different calendars sort together. **`GedcomTime`** and **`GedcomAge`** work the same way.
* **`GedcomStructure`** is the verbatim node used for extensions; `ToGedcomText` and `ParseGedcomText` convert it to and from GEDCOM text exactly.

### Step E: Writer
* **`GedcomDocumentWriter`** walks the same `StructureMap<T>` rules in reverse, through a write plan cached per structure type and version. Each parent's modelled children and extensions are queued and sorted by `SourceOrder`; elements created in code follow in the specification's order.
* **`GedcomLineWriter`** formats lines into pooled character chunks, escapes leading `@`, and folds long 5.5.1 values onto `CONC` lines at the configured maximum length. A 5.5.1 file is written header first and streamed to the target through one pooled chunk; a 7.0 file is buffered so the header can declare every extension tag in `SCHMA`.
* Output is UTF-8 or UTF-16, with a configurable line ending. Writing to a different version is the version converter's job (planned).

### Diagnostics
`GedcomDiagnostic` records a code, a severity, the line, the record xref and the tag path. Messages never contain values from the file, so diagnostics of private trees can be logged. The number kept per read is capped; reaching the cap raises one `DiagnosticsTruncated`.

### Cost
On the 4,000-individual benchmark file the 2.0 read to raw structures takes 5.2 ms and to the typed model 14.2 ms (13.0 MB allocated, of which the finished model is about 8.2 MB); the write takes 4.6 ms. About 45% of a full read is garbage-collection pause driven by the raw tree and the model, so allocation is the main lever left; see the [performance roadmap](performance_roadmap.md).

