# Gedcom.Vector

A lightning fast, .NET 10, Native AOT ready, low-allocation C# library for parsing, building, mutating, and exporting GEDCOM 5.5.1 and 7.0 genealogy files. Probably the fastest and best GEDCOM library out there!

Gedcom.Vector is the fastest, most efficient GEDCOM library for .NET available today. Anywhere. Benchmark it against its competitors and see for yourself!

[![CI](https://github.com/tafallen/gedcom-vector/actions/workflows/ci.yml/badge.svg)](https://github.com/tafallen/gedcom-vector/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/Gedcom.Vector.svg)](https://www.nuget.org/packages/Gedcom.Vector)
[![License: PolyForm Noncommercial](https://img.shields.io/badge/License-PolyForm%20Noncommercial-blue.svg)](LICENSE)
![Target: .NET 10.0](https://img.shields.io/badge/.NET-10.0-purple.svg)
![Native AOT: compatible](https://img.shields.io/badge/Native%20AOT-compatible-success.svg)

---

## 🧪 2.0 Preview

**`2.0.0-preview.1`** is on NuGet. It is the first preview of Gedcom.Vector 2.0, a lossless GEDCOM engine that keeps every line of a file and maps it into a full typed model of both specifications.

| | 1.3.2 (stable) | 2.0.0-preview.1 |
| :--- | :--- | :--- |
| **Runtime** | .NET 8 | .NET 10, Native AOT and trimming compatible |
| **1.x API** (`GedcomImportAdapter`, `GedcomExportWriter`, `GedcomTreeContext`, `GedcomBuilder`, GEDZIP) | ✅ | ✅ unchanged, apart from the fixes in the [release notes](docs/release-notes/2.0.0.md) |
| **Typed model** (`Gedcom.Vector.Model`: `GedcomDocument`, `Individual`, `Family`, sources, repositories, notes, media, submitters, LDS ordinances, 7.0 `NO`, ...) | ❌ | ✅ public |
| **Dates** (four calendars, Julian Day sort ranges), times and ages | ❌ | ✅ public |
| **Diagnostics** (38 codes in preview.1, 49 with conversion; line, record and tag path, never the value) | ❌ | ✅ public |
| **Raw structures** (`GedcomStructure` with an exact text round trip) | ❌ | ✅ public |
| **Lossless reader and same-version writer** for the typed model | ❌ | ⏳ built and tested; internal until a later preview |
| **5.5.1 ↔ 7.0 conversion** of the typed model, with a report of every change and loss | ❌ | ⏳ built and tested after preview.1; internal until a later preview |

Install the preview with:

```bash
dotnet add package Gedcom.Vector --prerelease
```

The road to 2.0.0: version conversion (built, in the next preview), then porting `GedcomTreeContext`, the builder and GEDZIP onto the new model and making the new reader and writer public (this is where the breaking changes land), then the corpus and validator work, and a final performance pass. The [release notes](docs/release-notes/2.0.0.md) track every change.

---

## 🚀 Key Capabilities

| Core Engine | Fluent Relationship Context | Specification & Formats |
| :--- | :--- | :--- |
| **SIMD Tokenizer**: `SearchValues<char>` line splitting. | **$O(1)$ Relationship Traversal**: about 310x faster than LINQ scans. | **Dual Spec Support**: GEDCOM 5.5.1 and 7.0 / 7.0.x. |
| **Single-Pass Parser**: Low-allocation level-0 streaming reader. | **$O(1)$ Incremental Mutability**: Instant add, update, and delete. | **GEDZIP (.gdz) Support**: Read and write zip container archives. |
| **Direct UTF-8 Exporter**: Formats byte spans directly (about 3.9M records/sec). | **Span String Pooling**: Deduplicates dates, places, and names. | **Encoding Auto-Detect**: UTF-8, UTF-16, ANSEL, ANSI (Windows-1252). |

**New in 2.0:** a lossless typed model with every GEDCOM 5.5.1 and 7.0 structure, unknown and vendor (`_TAG`) structures kept verbatim in their original position, calendar-aware dates that sort across calendars, structured diagnostics that are safe to log, and conversion between 5.5.1 and 7.0 that reports every change and loss.

---

## 📦 Getting Started

### 1. Installation

```bash
# Stable (1.3.2, .NET 8)
dotnet add package Gedcom.Vector

# Preview (2.0.0-preview.1, .NET 10)
dotnet add package Gedcom.Vector --prerelease
```

The package depends only on the `Microsoft.Extensions.*` abstractions (configuration, dependency injection, logging and options); there are no third-party dependencies.

---

### 2. High-Performance Stream Import & Export

Import GEDCOM files directly into memory-optimized record structures (`GedcomParseResult`), or serialize records directly to streams:

```csharp
using Gedcom.Vector;

// --- IMPORT (Automatic 5.5.1 & 7.0 Specification Detection) ---
using var inputStream = File.OpenRead("family.ged");
var importAdapter = new GedcomImportAdapter();
GedcomParseResult result = importAdapter.Parse(inputStream);

Console.WriteLine($"Specification Version: {result.SpecVersion}"); // Gedcom551 or Gedcom70
Console.WriteLine($"Parsed {result.Persons.Count} individuals and {result.Families.Count} families.");

// --- EXPORT (Specify Target Specification) ---
var exportWriter = new GedcomExportWriter();

// Export as GEDCOM 7.0 (Mandatory UTF-8, no CONC/CONT tags)
result.SpecVersion = GedcomSpecVersion.Gedcom70;
using var outputStream7 = File.Create("output_7_0.ged");
exportWriter.Write(result, outputStream7);

// Export as GEDCOM 5.5.1
result.SpecVersion = GedcomSpecVersion.Gedcom551;
using var outputStream5 = File.Create("output_5_5_1.ged");
exportWriter.Write(result, outputStream5);
```

With dependency injection, register the importer with `services.AddGedcomImport(configuration)` or `services.AddGedcomImport(options => options.MaxFileSizeBytes = ...)`.

---

### 3. GEDZIP Container Support (`.gdz`)

`Gedcom.Vector` provides full native support for **GEDZIP (`.gdz`)** packages (zipped containers storing a `.ged` manifest along with bundled media files):

```csharp
using Gedcom.Vector.Gedzip;

// 1. Parse a GEDZIP (.gdz) package
using var gdzInput = File.OpenRead("family_tree.gdz");
GedcomParseResult gdzResult = GedzipAdapter.ParseGedzip(gdzInput, importAdapter);

// 2. Export to a GEDZIP (.gdz) package (the .ged inside is deterministic; the archive bytes only within one environment)
using var gdzOutput = File.Create("exported_tree.gdz");
GedzipAdapter.CreateGedzip(gdzResult, exportWriter, gdzOutput);
```

---

### 4. $O(1)$ Relationship Navigation & Tree Mutation (`GedcomTreeContext`)

Navigating raw GEDCOM collections usually requires writing slow $O(N)$ LINQ queries. Wrapping the result in `GedcomTreeContext` indexes the tree upon instantiation, enabling **$O(1)$ constant-time relationship lookups** and **$O(1)$ incremental updates**:

```csharp
// Wrap result in an indexed context
GedcomTreeContext tree = result.ToContext();

// 1. O(1) Traversal Queries (about 33 ns each)
PersonRecord? father = tree.GetPerson("@I1@");
foreach (var child in tree.ChildrenOf(father))
{
    Console.WriteLine($"Child: {child.FirstName} {child.LastName}");
}

foreach (var spouse in tree.SpousesOf(father))
{
    Console.WriteLine($"Spouse: {spouse.FirstName} {spouse.LastName}");
}

// 2. O(1) Incremental Tree Mutations (Backing collections automatically kept in sync)
tree.AddPerson(new PersonRecord("@I4@", "Alice", "Doe", PersonSex.Female, null, null, null, null));
tree.DeletePerson("@I1@"); // Father is deleted and unlinked from spouses, children, and media
```

---

### 5. Programmatic Tree Construction (`GedcomBuilder`)

Construct syntactically valid GEDCOM trees programmatically without manually creating collections or managing cross-references:

```csharp
using Gedcom.Vector.Builder;

GedcomParseResult result = new GedcomBuilder()
    .AddPerson("@I1@", "John", "Doe", PersonSex.Male)
        .WithBirth("1 JAN 1900", "New York, USA")
        .WithDeath("1 JAN 1980", "Boston, USA")
    .AddPerson("@I2@", "Jane", "Smith", PersonSex.Female)
        .WithBirth("1 JUN 1905")
    .AddFamily("@F1@", "@I1@", "@I2@")
        .WithMarriage("1 JUN 1925", "Chicago, USA")
        .WithChild("@I3@")
    .AddPerson("@I3@", "Bobby", "Doe", PersonSex.Male)
    .Build();
```

---

### 6. Dates That Sort Across Calendars (2.0 preview)

`GedcomDate` keeps the exact text it was given and parses it on first use: the kind (exact, about, before, between, from/to, phrase, unparsed, ...), the start and end values, and a sort range in Julian Day Numbers, so Gregorian, Julian, Hebrew and French Republican dates sort together. Text it cannot read is kept as written with `Kind == Unparsed`.

```csharp
using Gedcom.Vector.Model;

var range = new GedcomDate("BET 1 JAN 1900 AND 1905");
Console.WriteLine(range.Kind);       // Between
Console.WriteLine(range.SortRange);  // EarliestJdn = 2415021 (1 Jan 1900), LatestJdn = 2417211 (31 Dec 1905)

// The same day in two calendars has the same sort range.
var julian = new GedcomDate("@#DJULIAN@ 12 MAR 1700");
var gregorian = new GedcomDate("23 MAR 1700");
Console.WriteLine(julian.SortRange == gregorian.SortRange); // True

var free = new GedcomDate("sometime in spring");
Console.WriteLine($"{free.Kind} {free.IsSortable}");      // Unparsed False
```

---

### 7. Raw Structures and Extensions as Text (2.0 preview)

Anything the typed model does not hold (vendor `_TAG` structures, unknown records) is kept verbatim as a `GedcomStructure`, in its original position. A structure converts to and from GEDCOM text exactly, so an application can store extensions as text and rebuild them later:

```csharp
using Gedcom.Vector;
using Gedcom.Vector.Model;

var custom = GedcomStructure.ParseGedcomText(
    "1 _MYTAG Some text\n2 CONT second line\n2 _SUB @I1@\n", GedcomSpecVersion.Gedcom551);

Console.WriteLine(custom.Value);                        // "Some text\nsecond line" (CONT folded)
Console.WriteLine(custom.Children[0].ValueIsPointer);   // True

string text = custom.ToGedcomText(GedcomSpecVersion.Gedcom70, baseLevel: 1);
// 1 _MYTAG Some text
// 2 CONT second line
// 2 _SUB @I1@
```

---

## ⚡ Performance & Benchmarks

BenchmarkDotNet results for the `2.0.0-preview.1` code on .NET 10, measured in back-to-back runs on 2026-12-05, on a dataset of **4,000 individuals** (`INDI`) and **2,000 families** (`FAM`). Each checkpoint is recorded with its commit in the [benchmark history](docs/benchmarks/history.md); absolute times vary by machine and load. Allocation is in decimal megabytes (1 MB = 1,000,000 bytes).

### 1. 1.x API: Streaming Import & Export (`GedcomParseResult`)

| Method | Mean | Allocated | Throughput |
| :--- | ---: | ---: | ---: |
| **MeasureParsingGedcomVector** | **3.10 ms** | **2.68 MB** | ~1.9M records/sec |
| **MeasureExporting** | **1.54 ms** | **4.79 MB** | **~3.9M records/sec** |

The 1.x parser keeps a flat subset of the file (individuals, families, events and media); a parse and export of the benchmark file drops the `GIVN`, `SURN` and header `SOUR` lines.

### 2. 2.0 Pipeline: Lossless Read and Write (`GedcomDocument`)

The new pipeline keeps every line, builds the full typed model, checks every date and pointer, and reports diagnostics. Its writer reproduces the input byte for byte. It is internal in preview.1 and measured through the benchmark project.

| Method | Mean | Allocated | What it does |
| :--- | ---: | ---: | :--- |
| **MeasureReadingStructures** | **5.24 ms** | **5.63 MB** | Bytes to the lossless raw structure tree |
| **MeasureReadingDocument** | **14.2 ms** | **13.0 MB** | Bytes to the validated typed model (8.2 MB of it is the model) |
| **MeasureWritingDocument** | **4.6 ms** | **1.45 MB** | Typed model to a string, byte-identical to the input; about 1 KB when writing to a stream |

Reading the full model does about five times the work of the 1.x parse; writing allocates about 70% less than the 1.x export.

### 3. Relationship Query Interface (`LINQ` vs `GedcomTreeContext`)

| Query Interface Method | Mean | Allocated | Speedup vs LINQ |
| :--- | ---: | ---: | ---: |
| **QueryChildrenLinq** *(Raw LINQ Scan)* | **10.3 µs** | 600 B | 1.0x *(Baseline)* |
| **QueryChildrenFluent** *(`GedcomTreeContext`)* | **33 ns** | 64 B | **~310x Faster** |
| **CreateTreeContext** *(One-Time Indexing)* | **1.24 ms** | 1.04 MB | *(Pays off after about 120 queries)* |

> [!TIP]
> **Context Indexing Pay-Off Math**: Building `GedcomTreeContext` takes **1.24 ms** for a 4,000-person tree. Because fluent queries execute in **33 ns** (vs **10.3 µs** for LINQ), indexing pays off its CPU cost after about **120 relationship queries**.

To run the benchmarks locally (the script appends to the history and compares against the gate baseline):

```powershell
./tools/Run-Benchmarks.ps1 -NoHistory
```

or directly:

```bash
dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --filter *
```

---

## 🛠️ Technical Reference

### Character Encoding Detection

`GedcomEncodingDetector` automatically selects the target decoder:

| Declared `CHAR` Tag | Decoder Used | Notes |
| :--- | :--- | :--- |
| `UTF-8` | UTF-8 | Standard default; a UTF-8 BOM is consumed |
| `UNICODE` | UTF-16 LE/BE | Identified via Byte Order Mark (BOM) |
| `ANSEL` | Custom `AnselDecoder` | Combining diacritics decoded with flat lookup tables; all-ASCII values are not copied |
| `ANSI` | Windows-1252 | Extended Windows Latin-1 |
| *(absent)* | UTF-8 | Fallback default |

### Configuration Options

| Option | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| `MaxFileSizeBytes` | `long` | `52428800` (50 MB) | Maximum allowed GEDCOM file size limit in bytes |

### Native AOT

The library is trimming and Native AOT compatible, including `AddGedcomImport(configuration)`. CI publishes `tests/Gedcom.Vector.AotSmoke` with Native AOT and with the JIT, on Linux and Windows, and fails on an IL warning or on any difference in output. To run the same check locally:

```bash
pwsh tools/Compare-AotJit.ps1 -Rid win-x64
```

On Windows, a local AOT publish needs the Visual Studio C++ build tools and `vswhere.exe` on `PATH`. It is in `C:\Program Files (x86)\Microsoft Visual Studio\Installer`.

### Diagnostics (2.0 preview)

Each `GedcomDiagnostic` has a `Code`, a `Severity` (`Info`, `Warning`, `Error`), the source `Line`, the `RecordXref` and the `TagPath`. Messages never include a value from the file, so diagnostics of private trees are safe to log. Codes are grouped by stage: 1xxx line syntax, 2xxx file structure, 3xxx model mapping (unmodelled tags, cardinality, dangling or mistyped pointers, unparsed or misplaced dates, times and ages), 4xxx writing, 9xxx limits.

---

## 📂 Project Structure & Documentation

```
gedcom-vector/
├── src/
│   └── Gedcom.Vector/
│       ├── Builder/           # GedcomBuilder, PersonBuilder, FamilyBuilder, MediaBuilder
│       ├── Dates/             # Date, time and age parsers; Gregorian, Julian, Hebrew, French Republican to JDN
│       ├── Diagnostics/       # GedcomDiagnostic, codes and severities
│       ├── Model/             # 2.0 typed model: GedcomDocument, records, structures, values
│       ├── Parsing/           # Line reader and tokenizer, structure reader, model mapper, 1.x parsers, AnselDecoder
│       ├── Writing/           # 2.0 writer: document writer, line writer, CONC folding
│       ├── GedcomImportAdapter.cs
│       ├── GedcomExportWriter.cs
│       ├── GedcomEncodingDetector.cs
│       ├── GedcomTreeContext.cs
│       └── ...
├── tests/
│   ├── Gedcom.Vector.Tests/       # xUnit tests (about 1,400), spec coverage and round-trip tests
│   ├── Gedcom.Vector.Benchmarks/  # BenchmarkDotNet suite
│   ├── Gedcom.Vector.AotSmoke/    # Native AOT smoke app, run in CI
│   ├── corpus/                    # Public test files
│   └── spec/                      # GEDCOM 5.5.1 and 7.0 specification material
├── tools/                     # Run-Benchmarks.ps1, Compare-AotJit.ps1
├── docs/
│   ├── architecture.md        # Pipelines, model and design
│   ├── performance_roadmap.md # Optimisation history and benchmarks
│   ├── benchmarks/            # Benchmark history and investigations
│   └── release-notes/         # 2.0.0 release notes
├── LICENSE
└── README.md
```

For pipeline diagrams and deep-dive technical specs, see the **[Architecture Guide](docs/architecture.md)** and **[Performance Roadmap](docs/performance_roadmap.md)**.

---

## 📜 License & Support

**Free for non-commercial use** under the [PolyForm Noncommercial License 1.0.0](LICENSE).

* **Allowed**: Personal projects, research, open-source software, non-profit organizations.
* **Commercial Use**: Requires a commercial license. Please [open an issue](https://github.com/tafallen/gedcom-vector/issues) to discuss commercial terms.
