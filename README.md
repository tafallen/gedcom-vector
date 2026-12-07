# Gedcom.Vector

A fast, lossless, Native AOT ready .NET 10 C# library for parsing, building, mutating, converting, and exporting GEDCOM 5.5.1 and 7.0 genealogy files.

Gedcom.Vector keeps every structure of a file, maps it into a full typed model of both specifications, and tells you exactly what it found wrong. [Benchmark it](#-performance--benchmarks) on your own files and see for yourself!

[![CI](https://github.com/tafallen/gedcom-vector/actions/workflows/ci.yml/badge.svg)](https://github.com/tafallen/gedcom-vector/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/Gedcom.Vector.svg)](https://www.nuget.org/packages/Gedcom.Vector)
[![License: PolyForm Noncommercial](https://img.shields.io/badge/License-PolyForm%20Noncommercial-blue.svg)](LICENSE)
![Target: .NET 10.0](https://img.shields.io/badge/.NET-10.0-purple.svg)
![Native AOT: compatible](https://img.shields.io/badge/Native%20AOT-compatible-success.svg)

---

## 🧪 2.0 Status

This README describes the 2.0 code in this repository, which is **not released yet**. Its only API is the `GedcomDocument` API; the 1.x types are gone. NuGet has the stable **`1.3.2`** and the first preview, **`2.0.0-preview.1`**. Both still have the 1.x reading, writing, context, builder and GEDZIP API, so most samples below need the code in this repository.

| | 1.3.2 (stable) | 2.0.0-preview.1 | 2.0 (this repository) |
| :--- | :--- | :--- | :--- |
| **Runtime** | .NET 8 | .NET 10, Native AOT and trimming compatible | .NET 10, Native AOT and trimming compatible |
| **Import, export, `GedcomTreeContext`, `GedcomBuilder`, GEDZIP** | 1.x records (`GedcomParseResult`) | 1.x records (`GedcomParseResult`) | ✅ `GedcomDocument` |
| **Typed model** (`Gedcom.Vector.Model`: `Individual`, `Family`, sources, repositories, notes, media, submitters, LDS ordinances, 7.0 `NO`, ...) | ❌ | Build in code only | ✅ read, edit and write |
| **5.5.1 ↔ 7.0 conversion** with a report of every change and loss | ❌ | ❌ | ✅ |
| **Dates** (four calendars, Julian Day sort ranges), times and ages | ❌ | ✅ | ✅ |
| **Diagnostics** (line, record and tag path, never the value) | ❌ | Types only (38 codes) | ✅ 50 codes |
| **Raw structures** (`GedcomStructure` with an exact text round trip) | ❌ | ✅ | ✅ |

**Upgrading from 1.x?** The [release notes](docs/release-notes/2.0.0.md#moving-from-1x-to-20) map the 1.x API to its 2.0 replacements, and list what was removed and what behaves differently.

The road to 2.0.0: the corpus and validator work, then a final performance pass.

---

## 🚀 Key Capabilities

| Core Engine | Fluent Relationship Context | Specification & Formats |
| :--- | :--- | :--- |
| **Vectorised Line Reader**: splits lines and tokens without allocating per line. | **$O(1)$ Relationship Traversal**: about 600x faster than LINQ scans. | **Dual Spec Support**: GEDCOM 5.5.1 and 7.0 / 7.0.x, and conversion between them. |
| **Lossless Reader**: every structure is kept, vendor (`_TAG`) and unknown ones verbatim. | **Incremental Mutability**: add, update, and delete without re-indexing the tree. | **GEDZIP (.gdz) Support**: read and write the GEDCOM file of an archive. |
| **Streaming 5.5.1 Writer**: about 1 KB allocated when writing the 4,000-person benchmark tree to a stream. | **Consistent Links**: adding records and editing families keep `FAMS` and `FAMC` in step. | **Encoding Auto-Detect**: UTF-8, UTF-16, ANSEL, ANSI (Windows-1252). |

**New in 2.0:** a typed model with every GEDCOM 5.5.1 and 7.0 structure, calendar-aware dates that sort across calendars, structured diagnostics that are safe to log, and conversion between 5.5.1 and 7.0 that reports every change and loss.

---

## 📦 Getting Started

### 1. Installation

```bash
# Stable (1.3.2, .NET 8, 1.x API)
dotnet add package Gedcom.Vector

# Preview (2.0.0-preview.1, .NET 10, 1.x API plus the typed model)
dotnet add package Gedcom.Vector --prerelease
```

To use the API below before the next preview, reference `src/Gedcom.Vector/Gedcom.Vector.csproj` from a clone of this repository.

The package depends only on the `Microsoft.Extensions.*` abstractions (configuration, dependency injection, logging and options); there are no third-party dependencies.

---

### 2. Stream Import & Export

Read a GEDCOM file into a typed `GedcomDocument`, and write it back in either version:

```csharp
using Gedcom.Vector;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

// --- IMPORT (the version, 5.5.1 or 7.0, and the encoding are detected) ---
using var input = File.OpenRead("family.ged");
GedcomDocument document = new GedcomImportAdapter().Parse(input);

Console.WriteLine($"Specification version: {document.SourceVersion}"); // Gedcom551 or Gedcom70
Console.WriteLine($"Read {document.Individuals.Count} individuals and {document.Families.Count} families.");

foreach (var diagnostic in document.Diagnostics)
{
    Console.WriteLine(diagnostic); // problems are reported here, not thrown
}

// --- EXPORT in the version the document was read in ---
var writer = new GedcomExportWriter();
using var sameVersion = File.Create("output.ged");
writer.Write(document, sameVersion);

// --- EXPORT as GEDCOM 7.0, with a report of every change and loss ---
using var output7 = File.Create("output_7_0.ged");
GedcomWriteResult result = writer.Write(
    document, output7, new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70 });

foreach (var entry in result.Conversion?.Entries ?? [])
{
    Console.WriteLine($"{entry.RecordXref} {entry.TagPath}: {entry.Action}");
}
```

* The input stream must be seekable. Copy a network or compressed stream into a `MemoryStream` first.
* A same-version write keeps all the content, but can reorder lines: single values such as `SEX` come before repeatable structures such as `NAME`. Writing the result again gives the same bytes.
* Elements are written by their `SourceOrder`, not by their place in a list. So in a document that was read, reordering a list, or inserting anywhere but at its end, **is undone by a write, without a diagnostic**. Examples are `family.Children.Reverse()` and a new name at `Names[0]`. To keep your order, number the list after the change: `for (int i = 0; i < names.Count; i++) names[i].SourceOrder = i;`. Do the same when you add several events or attributes, which are otherwise written grouped by kind.
* Lines end with CRLF by default. `GedcomWriteOptions` sets the line ending, encoding, 5.5.1 line length and what happens to structures the target version cannot hold.
* `ParseAsync`, `ParseParallelAsync` and `WriteAsync` are the asynchronous and multi-file forms. `GedcomVersionConverter.Convert` converts a document without writing it.

With dependency injection, register the importer and the writer with `AddGedcomImport`. It also takes an `IConfiguration`, and then reads its `GedcomImport` section:

```csharp
using Gedcom.Vector;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddGedcomImport(options => options.MaxFileSizeBytes = 20_000_000);

using var provider = services.BuildServiceProvider();
var importer = provider.GetRequiredService<IGedcomImportAdapter>();
var exporter = provider.GetRequiredService<IGedcomExportWriter>();

using var upload = File.OpenRead("family.ged");
Console.WriteLine(exporter.WriteToString(importer.Parse(upload)));
```

---

### 3. GEDZIP Container Support (`.gdz`)

`GedzipAdapter` reads and writes the GEDCOM file of **GEDZIP (`.gdz`)** archives. It does not pack or unpack the media files; use `ZipArchive` for those.

```csharp
using Gedcom.Vector;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;

// 1. Read the GEDCOM file inside a GEDZIP archive
using var gdzInput = File.OpenRead("family_tree.gdz");
GedcomDocument document = GedzipAdapter.ParseGedzip(gdzInput, new GedcomImportAdapter());

// 2. Write a GEDZIP archive. Its gedcom.ged is always GEDCOM 7.0; a 5.5.1 document is converted.
using var gdzOutput = File.Create("exported_tree.gdz");
GedzipAdapter.CreateGedzip(document, new GedcomExportWriter(), gdzOutput);
```

Archives written by 1.x, which hold `tree.ged` instead of `gedcom.ged`, still open. An archive without a usable `.ged` file throws `InvalidDataException`. `CreateGedzip` returns the same result as a write, with the conversion report. The `gedcom.ged` inside is deterministic; the archive bytes only within one environment.

**Untrusted uploads:** an archive of under 1 MB can unpack to 100 MB of GEDCOM text, within the default `MaxFileSizeBytes`, and need over 3 GB of memory. Set a [lower limit](#configuration-options).

---

### 4. $O(1)$ Relationship Navigation & Tree Mutation (`GedcomTreeContext`)

Navigating raw GEDCOM collections usually requires writing slow $O(N)$ LINQ queries. Wrapping the document in `GedcomTreeContext` indexes the tree once, enabling **$O(1)$ constant-time relationship lookups** (about 22 ns each) and **edits that do not re-index the tree**:

```csharp
using Gedcom.Vector;
using Gedcom.Vector.Model;

using var input = File.OpenRead("family.ged");
GedcomTreeContext tree = new GedcomImportAdapter().Parse(input).ToContext();

// 1. O(1) relationship queries
if (tree.GetIndividual("@I1@") is { } father)
{
    foreach (Individual child in tree.ChildrenOf(father))
    {
        Console.WriteLine($"Child: {child.Names.FirstOrDefault()?.GivenName}");
    }

    foreach (Individual spouse in tree.SpousesOf(father))
    {
        Console.WriteLine($"Spouse: {spouse.Names.FirstOrDefault()?.GivenName}");
    }
}

// 2. Edits that keep the index and the document in step
tree.AddIndividual(new Individual { Xref = "@I4@", Names = { new PersonalName { Value = "Alice /Doe/" } } });
if (tree.GetFamily("@F1@") is { } family)
{
    family.Children.Add(new IndividualReference { Xref = "@I4@" });
    tree.UpdateFamily(family); // also links Alice back to the family
}

tree.DeleteIndividual("@I1@"); // the family stays, without its husband

// 3. The edited document, ready to write
Console.WriteLine(new GedcomExportWriter().WriteToString(tree.Document));
```

Relationships cover every family, so an adopted child can have two sets of parents. Individuals and families can be added in either order: `AddIndividual` and `AddFamily` add the missing `FAMS` and `FAMC` links.

The index is a snapshot, so queries return the old results after a direct change to the document until you tell the context:

* After changing a family's members, call `UpdateFamily`. It also updates the members' `FAMS` and `FAMC` links.
* After adding records to the document's lists or removing them, call `Refresh()`. It indexes the document again but does not repair links, so prefer the context's add and delete methods.

---

### 5. Programmatic Tree Construction (`GedcomBuilder`)

Construct GEDCOM trees programmatically without creating collections or managing the links between records:

```csharp
using Gedcom.Vector;
using Gedcom.Vector.Builder;
using Gedcom.Vector.Model;

GedcomDocument document = new GedcomBuilder()
    .AddIndividual("@I1@", "John", "Doe", Sex.Male)
        .WithBirth("1 JAN 1900", "New York, USA")
        .WithDeath("1 JAN 1980", "Boston, USA")
    .AddIndividual("@I2@", "Jane", "Smith", Sex.Female)
        .WithBirth("1 JUN 1905")
    .AddFamily("@F1@", "@I1@", "@I2@")
        .WithMarriage("1 JUN 1925", "Chicago, USA")
        .WithChild("@I3@")
    .AddIndividual("@I3@", "Bobby", "Doe", Sex.Male)
    .AddMultimedia("@M1@", title: "Wedding", filePath: "wedding.jpg", format: "jpg")
        .LinkTo("@F1@")
    .Build();

Console.WriteLine(new GedcomExportWriter().WriteToString(document));
```

The builder makes a GEDCOM 7.0 document; use `new GedcomBuilder(GedcomSpecVersion.Gedcom551)` for 5.5.1. A malformed or repeated xref throws `ArgumentException`. In 7.0 the part between the `@` signs may hold only `A` to `Z`, digits and `_`.

---

### 6. Dates That Sort Across Calendars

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

### 7. Raw Structures and Extensions as Text

Anything the typed model does not hold (vendor `_TAG` structures, unknown records) is kept verbatim as a `GedcomStructure`: in the `Extensions` of the element it was under, or in `GedcomDocument.ExtensionRecords`. A structure converts to and from GEDCOM text exactly, so an application can store extensions as text and rebuild them later:

```csharp
using Gedcom.Vector;
using Gedcom.Vector.Model;

var custom = GedcomStructure.ParseGedcomText(
    "1 _MYTAG Some text\n2 CONT second line\n2 _SUB @I1@\n", GedcomSpecVersion.Gedcom551);

Console.WriteLine(custom.Value);                        // "Some text\nsecond line" (CONT folded)
Console.WriteLine(custom.Children[0].ValueIsPointer);   // True

Console.WriteLine(custom.ToGedcomText(GedcomSpecVersion.Gedcom70, baseLevel: 1));
// 1 _MYTAG Some text
// 2 CONT second line
// 2 _SUB @I1@
```

---

## ⚡ Performance & Benchmarks

BenchmarkDotNet results for the 2.0 code (commit `673ef08`) on .NET 10, measured on 2026-12-07, on a dataset of **4,000 individuals** (`INDI`) and **2,000 families** (`FAM`), about 48,000 lines. Each checkpoint is recorded with its commit in the [benchmark history](docs/benchmarks/history.md); absolute times vary by machine and load. Allocation is in decimal megabytes (1 MB = 1,000,000 bytes).

### 1. Import, Export & Conversion (`GedcomDocument`)

| Method | Mean | Allocated | What it does |
| :--- | ---: | ---: | :--- |
| **MeasureParsingGedcomVector** | **14.9 ms** | **13.0 MB** | `GedcomImportAdapter.Parse`: bytes to the validated typed model (~400K records/sec) |
| **MeasureExporting** | **6.5 ms** | **1.45 MB** | `GedcomExportWriter.WriteToString`: typed model to a string (~920K records/sec) |
| **MeasureConvertingDocument** | **33.0 ms** | **18.6 MB** | 5.5.1 document to a new 7.0 document, with the report |

### 2. Compared with 1.x

**Parsing and exporting take about three times as long as in 1.x.** Both versions were measured on .NET 10 in one session:

| Operation | 1.x code | 2.0 |
| :--- | ---: | ---: |
| Parse | 4.9 ms, 2.7 MB | 14.8 ms, 13.0 MB |
| Export | 2.1 ms, 4.8 MB | 6.5 ms, 1.5 MB |
| Children of one person (`QueryChildrenFluent`) | 34 ns | 22 ns |
| Index the tree (`CreateTreeContext`) | 1.26 ms, 1.04 MB | 1.20 ms, 0.72 MB |

The time buys completeness. 1.x kept a few fields of each individual, family and media record and dropped their other lines, and the header: from the benchmark file, every `GIVN` and `SURN` line. It kept other records, such as sources, only as raw lines, without their `CONC` and `CONT` lines. 2.0 keeps every structure, builds the full typed model, checks every date and pointer, and writes all of it back. The final performance pass before 2.0.0 (Plan 8 of the [roadmap](docs/superpowers/plans/2026-11-21-gv2-roadmap.md)) works on the parse and export times.

### 3. Relationship Query Interface (`LINQ` vs `GedcomTreeContext`)

| Query Interface Method | Mean | Allocated | Speedup vs LINQ |
| :--- | ---: | ---: | ---: |
| **QueryChildrenLinq** *(Raw LINQ Scan)* | **13.2 µs** | 600 B | 1.0x *(Baseline)* |
| **QueryChildrenFluent** *(`GedcomTreeContext`)* | **22.6 ns** | 64 B | **~600x Faster** |
| **CreateTreeContext** *(One-Time Indexing)* | **1.19 ms** | 0.72 MB | *(Pays off after about 90 queries)* |

> [!TIP]
> **Context Indexing Pay-Off Math**: Building `GedcomTreeContext` takes **1.19 ms** for a 4,000-person tree. Because fluent queries execute in **22.6 ns** (vs **13.2 µs** for LINQ), indexing pays off its CPU cost after about **90 relationship queries**.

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

`GedcomEncodingDetector` looks at the first 4 KB of the file. A byte order mark (BOM) decides, whatever `CHAR` says: UTF-8, UTF-16 LE or UTF-16 BE. Without one, the first `CHAR` line does:

| Declared `CHAR` value, in any case | Decoder Used | Notes |
| :--- | :--- | :--- |
| `UTF-8`, `UTF8` | UTF-8 | |
| `ASCII` | UTF-8 | ASCII text is also UTF-8 |
| `ANSEL` | Custom `AnselDecoder` | Combining diacritics decoded with flat lookup tables; all-ASCII values are not copied |
| `ANSI` | Windows-1252 | Names such as `WINDOWS-1252` are not recognised |
| `LATIN-1`, `ISO-8859-1` | ISO-8859-1 (Latin-1) | |
| `UNICODE` | UTF-16 LE | A UTF-16 file needs a BOM to be read: without one its `CHAR` line is not found, and an 8-bit file that declares `UNICODE` is decoded wrongly |
| *(absent or any other value)* | UTF-8 | Fallback default |

### Configuration Options

Set on `GedcomImportOptions`, in code or in the `GedcomImport` configuration section. Both must be positive.

| Option | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| `MaxFileSizeBytes` | `long` | `104857600` (100 MB) | The largest GEDCOM file that is read, in bytes. A larger one gives a document with no records and one `FileTooLarge` (2006) diagnostic. |
| `MaxDiagnostics` | `int` | `10000` | The most Info and Warning diagnostics kept per read. Errors are always kept. A `DiagnosticsTruncated` (9001) entry gives the number left out. |

`MaxFileSizeBytes` limits the text, not the memory. A file of very short lines can take 30 times its size or more as a document, so 100 MB of them needs over 3 GB. For files from untrusted sources, and above all for `.gdz` archives, set a limit not far above the largest file you expect, such as `10_000_000`.

### Native AOT

The library is trimming and Native AOT compatible, including `AddGedcomImport(configuration)`. CI publishes `tests/Gedcom.Vector.AotSmoke` with Native AOT and with the JIT, on Linux and Windows, and fails on an IL warning or on any difference in output. To run the same check locally:

```bash
pwsh tools/Compare-AotJit.ps1 -Rid win-x64
```

On Windows, a local AOT publish needs the Visual Studio C++ build tools and `vswhere.exe` on `PATH`. It is in `C:\Program Files (x86)\Microsoft Visual Studio\Installer`.

### Diagnostics

Each `GedcomDiagnostic` has a `Code`, a `Severity` (`Info`, `Warning`, `Error`), the source `Line`, the `RecordXref` and the `TagPath`. A read puts them in `GedcomDocument.Diagnostics`, a write in `GedcomWriteResult.Diagnostics`. Messages never include a value from the file, so diagnostics of private trees are safe to log. Codes are grouped by stage: 1xxx line syntax, 2xxx file structure, 3xxx model mapping (unmodelled tags, cardinality, dangling or mistyped pointers, unparsed or misplaced dates, times and ages), 4xxx writing, 5xxx version conversion, 9xxx limits.

---

## 📂 Project Structure & Documentation

```
gedcom-vector/
├── src/
│   └── Gedcom.Vector/
│       ├── Builder/           # GedcomBuilder, IndividualBuilder, FamilyBuilder, MultimediaBuilder
│       ├── Conversion/        # GedcomVersionConverter, conversion report and tables
│       ├── Dates/             # Date, time and age parsers; Gregorian, Julian, Hebrew, French Republican to JDN
│       ├── Diagnostics/       # GedcomDiagnostic, codes and severities
│       ├── Gedzip/            # GedzipAdapter
│       ├── Model/             # Typed model: GedcomDocument, records, structures, values
│       ├── Parsing/           # Line reader and tokenizer, structure reader, model mapper, AnselDecoder
│       ├── Writing/           # Document writer, line writer, write options and result
│       ├── GedcomImportAdapter.cs
│       ├── GedcomExportWriter.cs
│       ├── GedcomEncodingDetector.cs
│       ├── GedcomTreeContext.cs
│       └── ...
├── tests/
│   ├── Gedcom.Vector.Tests/       # xUnit tests (about 1,900), spec coverage and round-trip tests
│   ├── Gedcom.Vector.Benchmarks/  # BenchmarkDotNet suite
│   ├── Gedcom.Vector.AotSmoke/    # Native AOT smoke app, run in CI
│   ├── corpus/                    # Public test files
│   └── spec/                      # GEDCOM 5.5.1 and 7.0 specification material
├── samples/                   # A console app that builds, writes, reads, queries, converts and edits a tree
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
