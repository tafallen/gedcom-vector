# Gedcom.Vector

A fast, lossless, Native AOT ready .NET 10 C# library for parsing, building, mutating, converting, and exporting GEDCOM 5.5.1 and 7.0 genealogy files.

Gedcom.Vector keeps every structure of a file, maps it into a full typed model of both specifications, and tells you exactly what it found wrong. [Benchmark it](#-performance--benchmarks) on your own files and see for yourself!

[![CI](https://github.com/tafallen/gedcom-vector/actions/workflows/ci.yml/badge.svg)](https://github.com/tafallen/gedcom-vector/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/Gedcom.Vector.svg)](https://www.nuget.org/packages/Gedcom.Vector)
[![License: PolyForm Noncommercial](https://img.shields.io/badge/License-PolyForm%20Noncommercial-blue.svg)](LICENSE)
![Target: .NET 10.0](https://img.shields.io/badge/.NET-10.0-purple.svg)
![Native AOT: compatible](https://img.shields.io/badge/Native%20AOT-compatible-success.svg)

---

## 🧪 Status

**2.3.0 is the current release.** Since 2.0.0 the only API is the `GedcomDocument` API; the 1.x types are gone. The last 1.x release, **`1.3.2`**, is still on NuGet for .NET 8, and so is the preview **`2.0.0-preview.1`**, which still had the 1.x reading, writing, context, builder and GEDZIP API.

| | 1.3.2 | 2.0.0-preview.1 | 2.0.0 and later |
| :--- | :--- | :--- | :--- |
| **Runtime** | .NET 8 | .NET 10, Native AOT and trimming compatible | .NET 10, Native AOT and trimming compatible |
| **Import, export, `GedcomTreeContext`, `GedcomBuilder`, GEDZIP** | 1.x records (`GedcomParseResult`) | 1.x records (`GedcomParseResult`) | ✅ `GedcomDocument` |
| **Typed model** (`Gedcom.Vector.Model`: `Individual`, `Family`, sources, repositories, notes, media, submitters, LDS ordinances, 7.0 `NO`, ...) | ❌ | Build in code only | ✅ read, edit and write |
| **5.5.1 ↔ 7.0 conversion** with a report of every change and loss | ❌ | ❌ | ✅ |
| **Dates** (four calendars, Julian Day sort ranges), times and ages | ❌ | ✅ | ✅ |
| **Diagnostics** (line, record and tag path, never the value) | ❌ | Types only (38 codes) | ✅ 56 codes |
| **Raw structures** (`GedcomStructure` with an exact text round trip) | ❌ | ✅ | ✅ |

**Upgrading from an earlier 2.x?** Nothing was removed from the API. One thing behaves differently [since 2.2.0](docs/release-notes/2.3.0.md#moving-from-220), three more [since 2.1.0](docs/release-notes/2.2.0.md#moving-from-210), and four more [since 2.0.0](docs/release-notes/2.1.0.md#moving-from-200).

**Upgrading from 1.x?** The [release notes](docs/release-notes/2.0.0.md#moving-from-1x-to-20) map the 1.x API to its 2.0 replacements, and list what was removed and what behaves differently. The [changelog](CHANGELOG.md) sums them up.

---

## 🚀 Key Capabilities

| Core Engine | Fluent Relationship Context | Specification & Formats |
| :--- | :--- | :--- |
| **Vectorised Line Reader**: splits lines and tokens without allocating per line. | **$O(1)$ Relationship Traversal**: over 600x faster than LINQ scans. | **Dual Spec Support**: GEDCOM 5.5.1 and 7.0 / 7.0.x, and conversion between them. |
| **Lossless Reader**: every structure is kept, vendor (`_TAG`) and unknown ones verbatim. | **Incremental Mutability**: add, update, and delete without re-indexing the tree. | **GEDZIP (.gdz) Support**: read and write archives with their photos and documents. |
| **Streaming 5.5.1 Writer**: about 1 KB allocated when writing the 4,000-person benchmark tree to a stream. | **Consistent Links**: adding records and editing families keep `FAMS` and `FAMC` in step. | **Encoding Auto-Detect**: UTF-8, UTF-16, ANSEL, Windows-1252, Latin-1, code page 437. |

**New in 2.3:** reading a typical file is about 9% faster, and an LDS ordinance keeps its typed status when something unusual stands under it. See the [2.3.0 release notes](docs/release-notes/2.3.0.md).

**New in 2.2:** find, add and delete sources, repositories, notes and submitters, count the links to a record before you delete it, take a child out of a family, and read a file that declares the wrong character set. See the [2.2.0 release notes](docs/release-notes/2.2.0.md).

**New in 2.1:** add people and attach photos in one call each, pack those files into a GEDZIP archive and unpack them safely, hold about 6% less memory, and read large files on several threads if you choose to. See the [2.1.0 release notes](docs/release-notes/2.1.0.md).

**New in 2.0:** a typed model with every GEDCOM 5.5.1 and 7.0 structure, calendar-aware dates that sort across calendars, structured diagnostics that are safe to log, and conversion between 5.5.1 and 7.0 that reports every change and loss.

---

## 📦 Getting Started

### 1. Installation

```bash
dotnet add package Gedcom.Vector --version 2.3.0
```

2.3.0 needs .NET 10. For .NET 8 and the 1.x API, use `1.3.2`.

The package depends only on the `Microsoft.Extensions.*` abstractions (configuration, dependency injection, logging and options).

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
* Each list is written in its own order, so `family.Children.Reverse()` or a new name at `Names[0]` is kept. `SourceOrder` places a list's elements among the other children of their parent: in a list that was not reordered, a new element goes directly before the next element that has a `SourceOrder`, or last. In a reordered list only the order within the list is promised. Events and attributes added in code are written in list order, not grouped by kind. Extensions are still written by their `SourceOrder`.
* A conversion to 7.0, GEDZIP included, renames xrefs that 7.0 does not allow, such as `@i-1@`: upper case, then `_` for every other character, and `_2`, `_3` and so on for a name already taken. An xref that no record has becomes a generated `@X1@`, `@X2@` and so on. Valid xrefs never change, and neither does text such as `1 NAME @smith@`, under a tag that takes no pointer. Each rename is an `XrefRenamed` (5010) entry in the report, whose message names the new xref, so follow these entries if you track records by xref.
* A tag the file has where its GEDCOM version does not define it, such as `RIN` under a birth, is converted where the target version defines it. Elsewhere a conversion keeps it, with its value and substructures, as `_RIN`, whatever the `DowngradeStrategy`, with a `KeptAsExtension` (5002) entry. A conversion to 7.0 keeps some values that neither version allows in the same way, such as `SEX male` as `_SEX male`. An unknown language in `HEAD.LANG` is not one of them: it follows the `DowngradeStrategy`. Vendor `_TAG` structures do not change.
* 7.0 requires a `TYPE` under `EVEN`, `FACT` and `IDNO`, and 5.5.1 does not. A conversion to 7.0 adds one where it is missing, with a `TypeAdded` (5011) entry: the text of an `EVEN`, such as `1 EVEN Census`, moves to the `TYPE`, and otherwise it is `Event`, `Fact` or `Identifier`. A conversion back to 5.5.1 keeps it.
* 5.5.1 holds one `RESN` word. A conversion to it keeps the strongest (`confidential`, then `privacy`, then `locked`) and keeps the others, and a `RESN` where 5.5.1 has none, as `_RESN`, whatever the `DowngradeStrategy` (one of only commas follows it). Software that reads 5.5.1 files may ignore `_RESN`, so check the `KeptAsExtension` (5002) entries before you share such a file.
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

**Names look wrong?** Some files declare the wrong character set, such as Windows-1250 text (Central European) under `ANSI`, where `Černič` is read as `Èerniè`. Nothing in the file says so. When a user sees it, read the file again with its encoding named (from 2.2):

```csharp
using Gedcom.Vector;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// An adapter for this one file, not for every file
var options = Options.Create(new GedcomImportOptions { EncodingName = "windows-1250" });
var importer = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, options);

using var input = File.OpenRead("central_european.ged");
var document = importer.Parse(input);
Console.WriteLine(document.Individuals[0].Names[0].Surname); // show some names before you save

using var repaired = File.Create("repaired.ged"); // written in UTF-8, and declared as UTF-8
new GedcomExportWriter().Write(document, repaired);
```

---

### 3. GEDZIP Container Support (`.gdz`)

`GedzipAdapter` reads and writes **GEDZIP (`.gdz`)** archives: a GEDCOM file with the photos and documents it names.

```csharp
using Gedcom.Vector;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;

// 1. Read the GEDCOM file inside a GEDZIP archive
using var gdzInput = File.OpenRead("family_tree.gdz");
GedcomDocument document = GedzipAdapter.ParseGedzip(gdzInput, new GedcomImportAdapter());

// 2. Unpack the photos and documents that the document names into a folder
GedzipAdapter.ExtractMedia(gdzInput, document, "family_tree");

// 3. Write a GEDZIP archive with them. Its gedcom.ged is always GEDCOM 7.0; a 5.5.1 document is converted.
using var gdzOutput = File.Create("exported_tree.gdz");
GedzipWriteResult result = GedzipAdapter.CreateGedzipWithMedia(
    document, new GedcomExportWriter(), gdzOutput, GedzipMediaOptions.FromFolder("family_tree"));
foreach (GedzipMediaItem item in result.Media)
{
    if (item.Status == GedzipMediaStatus.NotFound)
    {
        Console.WriteLine($"Not in the archive: {item.Path}");
    }
}

// 4. Or write one that holds only the GEDCOM file
using var gedcomOnly = File.Create("gedcom_only.gdz");
GedzipAdapter.CreateGedzip(document, new GedcomExportWriter(), gedcomOnly);
```

**Packing:** `CreateGedzipWithMedia` packs every local file that a multimedia record names; web links stay links.
- A file whose path an archive cannot hold, such as `C:\Pictures\gran.jpg`, becomes `media/gran.jpg`, with a number when that is taken, and the archive's `gedcom.ged` names it there. Your document is not changed.
- A file that is not found is reported and the save goes on. Its path stays in `gedcom.ged`, so a full path shows its folder names to whoever opens the archive.
- `FromFolder` reads nothing outside the folders you give it, except through links that are inside them. For files in a database or in the cloud, set `GedzipMediaOptions.Open` to a function that opens a path; do not let it open just any path of a tree from someone else.
- Files are copied straight into the archive, so a save that throws can leave part of one. Save to a new file, then rename it.

**Unpacking:** `ExtractMedia` never writes outside the folder and never replaces a file. A file that is damaged in the archive is reported and the others are still unpacked. It stops at 1 GB for one file, 4 GB in total and 10,000 files, which `GedzipExtractOptions` changes. Each result has one item per file with what became of it. The items hold paths, which can be personal data.

In 7.0 a `FILE` value is a URL, so a converted document has it percent-encoded: `FILE my photos\a.jpg` of a 5.5.1 file is `my%20photos/a.jpg` in `gedcom.ged`. The items and `Open` have the plain path, `my photos/a.jpg`.

Archives written by 1.x, which hold `tree.ged` instead of `gedcom.ged`, still open. 1.x wrote a media record's format and title beside its `FILE` instead of under it; when the record has one file, they are moved to it with a `MisplacedMediaValue` (3016) note, and a format such as `jpg` becomes its 7.0 media type, `image/jpeg`. An archive without a usable `.ged` file throws `InvalidDataException`. `CreateGedzip` returns the same result as a write, with the conversion report. The `gedcom.ged` inside is deterministic; the archive bytes only within one environment.

**Untrusted uploads:** an archive of under 1 MB can unpack to 100 MB of GEDCOM text, within the default `MaxFileSizeBytes`, and need over 3 GB of memory. Set a [lower limit](#configuration-options), and lower ones in `GedzipExtractOptions` for the media files.

---

### 4. $O(1)$ Relationship Navigation & Tree Mutation (`GedcomTreeContext`)

Navigating raw GEDCOM collections usually requires writing slow $O(N)$ LINQ queries. Wrapping the document in `GedcomTreeContext` indexes the tree once, enabling **$O(1)$ constant-time relationship lookups** (about 16 ns each) and **edits that do not re-index the tree**:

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
var alice = new Individual { Xref = tree.NewXref<Individual>(), Names = { new PersonalName { Value = "Alice /Doe/" } } };
tree.AddIndividual(alice);
if (tree.GetFamily("@F1@") is { } family)
{
    tree.AddChild(family, alice); // also links Alice back to the family
}

var photo = new MultimediaRecord { Xref = tree.NewXref<MultimediaRecord>() };
photo.Files.Add(new MultimediaFile { Path = "alice.jpg", Format = "image/jpeg" }); // "jpg" in a 5.5.1 document
tree.AddMultimedia(photo);
alice.Media.Add(new MultimediaLink { MultimediaXref = photo.Xref });

var register = new SourceRecord { Xref = tree.NewXref<SourceRecord>(), Title = "Parish register" };
tree.AddSource(register);
alice.Citations.Add(new SourceCitation { SourceXref = register.Xref, Page = "12" });

tree.DeleteIndividual("@I1@"); // the family stays, without its husband

// 3. The edited document, ready to write
Console.WriteLine(new GedcomExportWriter().WriteToString(tree.Document));
```

Relationships cover every family, so an adopted child can have two sets of parents. Individuals and families can be added in either order: `AddIndividual` and `AddFamily` add the missing `FAMS` and `FAMC` links. `DeleteIndividual` also removes the deleted record's own `FAMS` and `FAMC` links to the families it was in, so the same object can be added again.

`NewXref<TRecord>()` gives an xref that no record has and no pointer names, not even one left over from a deleted record. `AddChild` adds the child at the end of the family and returns its `FAMC` link, on which you can set `Pedigree`. To give the child another place, move its reference in `family.Children` and call `UpdateFamily`. `RemoveChild` takes a child out of the family again: the links on both sides go, with the pedigree and notes on them, and both records stay.

`AddMultimedia` adds a photo or document that queries see at once. Link it with a `MultimediaLink` in the `Media` list of an individual, family, source, submitter or citation, or of an event (`birth.Detail.Media`). `DeleteMultimedia` removes the record and every link to it in the document; pointers in extensions stay. The document holds the path of the file, not the file; [GEDZIP archives](#3-gedzip-container-support-gdz) hold both.

`AddSource`, `AddRepository`, `AddSharedNote` and `AddSubmitter` work in the same way, with `GetSource` and `DeleteSource` and so on for each. A delete also removes every link to the record, and what is on it: `DeleteSource` takes the citations with their pages, quoted texts, notes and media links. Ask first with `CountLinksTo(xref)`, which gives the number of links. Pointers in extensions stay. After deleting the submitter that the header names, set `Header.SubmitterXref` to another before writing 5.5.1, which requires one.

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

The builder makes a GEDCOM 7.0 document; use `new GedcomBuilder(GedcomSpecVersion.Gedcom551)` for 5.5.1. A malformed or repeated xref throws `ArgumentException`. In 7.0 the part between the `@` signs may hold only `A` to `Z`, digits and `_`. A 5.5.1 builder also refuses `@VOID@` as a husband, wife or child, which only 7.0 allows. Names, dates and formats are trimmed, and slashes around a surname are removed from its `SURN` piece.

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

BenchmarkDotNet results for the 2.0 code on .NET 10, on a dataset of **4,000 individuals** (`INDI`) and **2,000 families** (`FAM`), about 48,000 lines. Each checkpoint is recorded with its commit in the [benchmark history](docs/benchmarks/history.md); absolute times vary by machine and load, so each section names the commit and the day it was measured. Allocation is in decimal megabytes (1 MB = 1,000,000 bytes).

### 1. Import, Export & Conversion (`GedcomDocument`)

Commit `0c4b42b`, measured on 2026-12-16 (the lower mean of two runs; see [the 2.0.0 numbers](docs/performance_roadmap.md#the-200-numbers-2026-12-16-commit-0c4b42b)).

| Method | Mean | Allocated | What it does |
| :--- | ---: | ---: | :--- |
| **MeasureParsingGedcomVector** | **8.64 ms** | **9.25 MB** | `GedcomImportAdapter.Parse`: bytes to the validated typed model (~700K records/sec) |
| **MeasureReadingStructures** | **4.57 ms** | **5.63 MB** | `GedcomDocumentReader` with `MapModel = false`: bytes to raw `GedcomStructure` records, no typed model |
| **MeasureReadingDocument** | **8.60 ms** | **9.25 MB** | `GedcomDocumentReader`: bytes to the typed `GedcomDocument` |
| **MeasureExporting** | **4.32 ms** | **1.45 MB** | `GedcomExportWriter.WriteToString`: typed model to a string (~1.4M records/sec) |
| **MeasureWritingDocument** | **4.38 ms** | **1.45 MB** | `GedcomDocumentWriter.WriteToString`: typed document to a string, in its own version |
| **MeasureConvertingDocument** | **24.4 ms** | **17.5 MB** | 5.5.1 document to a new 7.0 document, with the report |

2.3 made reading faster: in a same-session comparison on 2026-12-29, `MeasureReadingDocument` went from 9.00 to 8.19 ms and `MeasureReadingStructures` from 4.92 to 4.11 ms ([figures](docs/release-notes/2.3.0.md#faster-reading)). The machine was slower that day, so do not compare these with the table.

Writing to a string allocates at most 1.5 times the size of its output; a test gates this.

### 2. Compared with 1.x

Both versions were measured on .NET 10 in one session on 2026-12-16, the 2.0 code at `0c4b42b` and the 1.x code at `3c0ff61`:

| Operation | 1.x code | 2.0.0 | Change |
| :--- | ---: | ---: | :--- |
| Parse | 2.95 ms, 2.68 MB | 8.64 ms, 9.25 MB | 2.9x slower, 3.4x more allocation |
| Export to a string | 1.45 ms, 4.79 MB | 4.32 ms, 1.45 MB | 3.0x slower, 70% less allocation |
| Export from the context | 1.48 ms, 4.79 MB | 4.29 ms, 1.45 MB | 2.9x slower, 70% less allocation |
| Index the tree (`CreateTreeContext`) | 1.21 ms, 1.04 MB | 1.05 ms, 0.71 MB | 13% faster, 32% less allocation |
| Children of one person (`QueryChildrenFluent`) | 22.6 ns | 15.6 ns | 31% faster |
| Children by a LINQ scan (`QueryChildrenLinq`) | 7.41 µs | 9.63 µs | 30% slower |

**Parsing and exporting take about three times as long as in 1.x** (2.9x and 3.0x), and the export allocates 70% less. The time buys completeness. 1.x kept a few fields of each individual, family and media record and dropped their other lines, and the header (from the benchmark file, every `GIVN` and `SURN` line). It kept other records, such as sources, only as raw lines, without their `CONC` and `CONT` lines. 2.0 keeps every structure, builds the full typed model, checks every date and pointer, and writes all of it back.

The final performance pass before 2.0.0 (Plan 8 of the [roadmap](docs/superpowers/plans/2026-11-21-gv2-roadmap.md)) made these changes: the Hebrew new year is computed once per conversion (-17% on a run of Hebrew dates), a reader diagnostic builds its tag path only when it is kept (-31% time and -52% allocation on a file full of diagnostics), and the reader reuses its raw nodes once a record is mapped, which took the typed read from 10.18 to 8.74 ms (-14%) and from 12.43 to 8.82 MB (-29%) in its same-session A/B. Two write-speed changes were measured and dropped. The gate for later releases is in [`docs/benchmarks/baseline.json`](docs/benchmarks/baseline.json): `tools/Run-Benchmarks.ps1` exits with code 3 when a gated row is more than 10% above it.

In the same session, three other .NET libraries read the same file into their own models:

| Library (parse of the same file) | Mean | Allocated | Gedcom.Vector 2.0.0 is |
| :--- | ---: | ---: | :--- |
| **Gedcom.Vector 2.0.0** (full typed model) | **8.64 ms** | **9.25 MB** | |
| Gedcom.Vector 1.x | 2.95 ms | 2.68 MB | 2.9x slower |
| GeneGenie | 24.9 ms | 2.82 MB | 2.9x faster (allocates 3.3x more) |
| FamilyTreeProject | 166 ms | 97.0 MB | 19x faster |
| GedcomNetSDK | 2.07 s | 2.59 GB | 240x faster |

### 3. Relationship Query Interface (`LINQ` vs `GedcomTreeContext`)

Commit `0c4b42b`, measured on 2026-12-16.

| Query Interface Method | Mean | Allocated | Speedup vs LINQ |
| :--- | ---: | ---: | :--- |
| **QueryChildrenLinq** *(Raw LINQ Scan)* | **9.6 µs** | 600 B | 1.0x *(Baseline)* |
| **QueryChildrenFluent** *(`GedcomTreeContext`)* | **15.6 ns** | 64 B | **Over 600x Faster** |
| **CreateTreeContext** *(One-Time Indexing)* | **1.05 ms** | 0.71 MB | *(Pays off after about 110 queries)* |

> [!TIP]
> **Context Indexing Pay-Off Math**: Building `GedcomTreeContext` takes **1.05 ms** for a 4,000-person tree. Because fluent queries execute in **16 ns** (vs **9.6 µs** for LINQ), indexing pays off its CPU cost after about **110 relationship queries**.

To run the benchmarks locally (the script appends to the history and compares against the gate baseline):

```powershell
./tools/Run-Benchmarks.ps1 -NoHistory
```

or directly:

```bash
dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --filter *
```

To time each stage of a read and a write (ungated rows), and to see garbage collection pause time and promoted bytes per operation:

```powershell
./tools/Run-Benchmarks.ps1 -Stages -NoHistory
```

```powershell
dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --gc-report
```

The same report adds a `Held` column: the bytes a read document keeps alive. To see what a read allocates by type, and what the strings of a read document cost (count, bytes, duplicate text, the fields with the most duplicate bytes):

```powershell
dotnet run -c Release --project tests/Gedcom.Vector.Benchmarks -- --alloc-report
```

---

## 🛠️ Technical Reference

### Character Encoding Detection

`GedcomEncodingDetector` reads the first 4 KB of the file, and up to 64 KB when the header is longer. A byte order mark (BOM) decides, whatever `CHAR` says: UTF-8, UTF-16 LE or UTF-16 BE. Without one, a file that starts with `0` and a space in UTF-16 is read as UTF-16 LE or BE. Then the encoding that [`EncodingName`](#configuration-options) names, if it is set, decides. Otherwise the header's own `CHAR` line does; header lines may end in CR, LF or both:

| Declared `CHAR` value, in any case | Decoder Used | Notes |
| :--- | :--- | :--- |
| `UTF-8`, `UTF8` | UTF-8 | Bytes that are not valid UTF-8 are read as Windows-1252, which they nearly always are |
| `ASCII` | UTF-8 | ASCII text is also UTF-8 |
| `ANSEL` | Custom `AnselDecoder` | All of ANSEL (Z39.47); combining diacritics decoded with flat lookup tables and composed (`é` is one character) without the platform's culture data, so also with `InvariantGlobalization`; all-ASCII values are not copied. Trusted even when the bytes are also valid UTF-8 |
| `ANSI`, `WINDOWS-1252`, `WINDOWS1252`, `CP1252`, `CP-1252` | Windows-1252 | `ANSI` is trusted even when the bytes are also valid UTF-8 |
| `LATIN-1`, `LATIN1`, `ISO-8859-1`, `ISO8859-1` | ISO-8859-1 (Latin-1) | |
| `IBMPC`, `CP437`, `IBM DOS`, `MSDOS` | Code page 437 | Shares its common accented letters with code page 850; some 850 letters are misread, without a diagnostic |
| `UNICODE` | UTF-8 | A UTF-16 file is recognised before its `CHAR` line, so a `CHAR UNICODE` line that is read here is in 8-bit text |
| *(absent or any other value)* | UTF-8 | Fallback default |

Text that cannot be decoded gives one `UndecodableText` (2007) warning per file, with the first line and the number of places. Invalid UTF-16 and undefined ANSEL bytes become U+FFFD.

### Configuration Options

Set on `GedcomImportOptions`, in code or in the `GedcomImport` configuration section. `MaxFileSizeBytes` and `MaxDiagnostics` must be positive, `MaxDegreeOfParallelism` zero or positive, and `EncodingName` a supported name or blank.

| Option | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| `MaxFileSizeBytes` | `long` | `104857600` (100 MB) | The largest GEDCOM file that is read, in bytes. A larger one gives a document with no records and one `FileTooLarge` (2006) diagnostic. |
| `MaxDiagnostics` | `int` | `10000` | The most Info and Warning diagnostics kept per read. Errors and the `UndecodableText` (2007) warning are always kept. A `DiagnosticsTruncated` (9001) entry gives the number left out. |
| `ValueChecks` | `GedcomValueChecks` | `OnAccess` | When the date, time and age checks run. `OnAccess` queues them during the read and runs them on the first read of `GedcomDocument.Diagnostics`, which then holds the same list as under `Full`; a read that never looks at the diagnostics parses no date, time or age, and the queued checks stay in memory until then. `Full` runs them during the read, as in 2.0.0. `None` never runs them and raises no diagnostics for those values (a value is still parsed on its first use). Reading the diagnostics for an Information log line runs the checks during the parse. |
| `MaxDegreeOfParallelism` | `int` | `1` | How many threads read one file; it must be zero or positive. Reading in parallel is opt-in. `1` (the default) reads on the calling thread, as 2.0.0 did. `0` uses the processor count for a file of at least 3,000,000 bytes and reads a smaller file on the calling thread, which is faster for it. `n` uses at most `n` workers above the same size. The document and its diagnostics are the same whatever the setting. It mainly helps the first file a program reads (21 to 51% faster in our tests with the default garbage collection), so consider `0` for an application that opens one file after it starts. Later reads in the same program gain only under server garbage collection, most on files of 30 MB and more; with the default garbage collection they are no faster, and slower on files of a few MB ([figures](docs/benchmarks/2026-12-30-parallel-reading.md)). It costs more allocation (about 27% more) and a larger peak heap (about 77% on the 7.4 MB benchmark file); see [the 2.1.0 release notes](docs/release-notes/2.1.0.md#parallel-reading). `ParseParallelAsync` reads each of its files on one thread whatever this is, since its files are the parallelism. |
| `EncodingName` | `string?` | `null` | The encoding to read a file with, whatever its `CHAR` line declares: `ANSEL`, `UTF-8`, or the .NET name of an encoding with one byte per character that includes ASCII, such as `windows-1250`, `iso-8859-2` or `ibm852`. Null or blank detects it. A file with a byte order mark, or in UTF-16, is still read as what it is. Set it for one file, not for all: other UTF-8 files would be misread. A wrong name gives wrong letters, usually without a diagnostic. See [the 2.2.0 release notes](docs/release-notes/2.2.0.md#naming-the-encoding-of-a-file). |

`MaxFileSizeBytes` limits the text, not the memory. A file of very short lines can take 30 times its size or more as a document, so 100 MB of them needs over 3 GB. For files from untrusted sources, and above all for `.gdz` archives, set a limit not far above the largest file you expect, such as `10_000_000`.

### Public corpus

The reading, round-trip and conversion checks run over 136 public GEDCOM files, with files from 15 genealogy programs among them. Only the two line-accounting checks leave out the two GEDZIP archives. An independent validator, GedValidate, judges their 7.0 and 5.5.1 output. Most of it is valid. Where it is not, the fault is nearly always in the input file, and a conversion keeps it; the release notes give the results for [7.0](docs/release-notes/2.0.0.md#corpus-and-validation-plan-7-after-preview1) and for [5.5.1](docs/release-notes/2.2.0.md#conversion-to-551). `pwsh tools/Test-GedValidate.ps1` runs the validator.

`tests/corpus/public` pins the files to upstream commits. The ones whose licence allows it are committed; the others are not, and a machine without them runs the committed files only. To fetch them into the git-ignored `tests/corpus/downloaded`, check each against its SHA-256 and enable the rest of the corpus tests:

```bash
pwsh tools/Get-Corpus.ps1
```

A second run downloads nothing. CI does this in its `corpus` job and sets `GEDCOM_VECTOR_REQUIRE_CORPUS=1`, so a missing file fails there instead of being skipped. See `tests/corpus/public/README.md`.

### Native AOT

The library is trimming and Native AOT compatible, including `AddGedcomImport(configuration)`. CI publishes `tests/Gedcom.Vector.AotSmoke` with Native AOT and with the JIT, on Linux and Windows, and fails on an IL warning or on any difference in output. To run the same check locally:

```bash
pwsh tools/Compare-AotJit.ps1 -Rid win-x64
```

On Windows, a local AOT publish needs the Visual Studio C++ build tools and `vswhere.exe` on `PATH`. It is in `C:\Program Files (x86)\Microsoft Visual Studio\Installer`.

### Diagnostics

Each `GedcomDiagnostic` has a `Code`, a `Severity` (`Info`, `Warning`, `Error`), the source `Line`, the `RecordXref` and the `TagPath`. A read puts them in `GedcomDocument.Diagnostics` (under `ValueChecks = GedcomValueChecks.OnAccess`, the date, time and age diagnostics are added on the first read of `Diagnostics`), a write in `GedcomWriteResult.Diagnostics`. Messages never include a value from the file, so diagnostics of private trees are safe to log. Codes are grouped by stage: 1xxx line syntax, 2xxx file structure, 3xxx model mapping (unmodelled tags, cardinality, dangling or mistyped pointers, unparsed or misplaced dates, times and ages), 4xxx writing, 5xxx version conversion, 9xxx limits.

The model holds structures down to level 100; real files stay below level 15. A deeper structure is kept whole as an extension, with one `NestingTooDeep` (3017) warning, and written back as it was read, so files nested to level 999, the deepest GEDCOM allows, read, write and convert on a 256 KB stack. A model built in code deeper than level 100 makes a write or a conversion throw `InvalidOperationException`.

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
│   ├── Gedcom.Vector.Tests/       # xUnit tests, with spec coverage, round-trip and corpus tests
│   ├── Gedcom.Vector.Benchmarks/  # BenchmarkDotNet suite
│   ├── Gedcom.Vector.AotSmoke/    # Native AOT smoke app, run in CI
│   ├── corpus/                    # Public test files
│   └── spec/                      # GEDCOM 5.5.1 and 7.0 specification material
├── samples/                   # A console app that builds, writes, reads, queries, converts and edits a tree
├── tools/                     # Run-Benchmarks.ps1, Compare-AotJit.ps1, Get-Corpus.ps1, Test-GedValidate.ps1
├── docs/
│   ├── architecture.md        # Pipelines, model and design
│   ├── performance_roadmap.md # Optimisation history and benchmarks
│   ├── benchmarks/            # Benchmark history and investigations
│   └── release-notes/         # Release notes of each 2.x release
├── LICENSE
└── README.md
```

For pipeline diagrams and deep-dive technical specs, see the **[Architecture Guide](docs/architecture.md)** and **[Performance Roadmap](docs/performance_roadmap.md)**.

---

## 📜 License & Support

**Free for non-commercial use** under the [PolyForm Noncommercial License 1.0.0](LICENSE).

* **Allowed**: Personal projects, research, open-source software, non-profit organizations.
* **Commercial Use**: Requires a commercial license. Please [open an issue](https://github.com/tafallen/gedcom-vector/issues) to discuss commercial terms.
