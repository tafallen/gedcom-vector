# Encoding Option Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** An application can name the encoding of a file with `GedcomImportOptions.EncodingName`, and that name wins over the header's `CHAR`.

**Architecture:** `GedcomEncodingDetector` gets a function that turns a name into a `GedcomEncodingResult` or refuses it, and `Detect` takes that result as an optional argument, applied after the checks of the first bytes. The adapter resolves the name once and passes it to every read in its two `GedcomReadOptions`. The options validation uses the same function.

**Tech Stack:** .NET 10, C# 14, xUnit, PublicAPI analyzers, Native AOT.

**Spec:** `docs/superpowers/specs/2026-12-26-gv22-encoding-option-design.md`

## Global Constraints

- Work in a new worktree on branch `feature/encoding-option`, cut from `main`.
- `IGedcomImportAdapter` does not change. With no name set, no result changes.
- No new diagnostic, and no message may hold text from a file. The refused encoding name may be shown: it comes from the caller.
- Accepted: `ANSEL`; UTF-8; a .NET encoding with one byte per character, whose first 128 characters are ASCII, in which every byte gives a character. Case and surrounding spaces do not matter. Null, empty and blank mean "not set".
- A Release build with 0 warnings and a green suite before every commit. Every commit ends with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.
- Tests that build Windows-1250 bytes register `CodePagesEncodingProvider` themselves, as `GedcomImportAdapterEncodingTests` does.

## Review Focus

- A 5.5.1 file whose xrefs have spaces is read twice: the second read must use the named encoding too. (Task 1)
- An xref with an accented letter: its pointers must still find the record. (Task 1)
- An empty stream, and a file without a `HEAD`, read with a name: the same result as without one, no exception. (Task 1)
- The options object is changed after the adapter was made: reads keep the first name. (Task 2)
- One adapter with a name used by several threads at once: every document is right. (Task 2, through `ParseParallelAsync`)

---

### Task 1: Resolve a name and read with it

**Files:**
- Modify: `src/Gedcom.Vector/GedcomEncodingDetector.cs`, `src/Gedcom.Vector/Parsing/GedcomReadOptions.cs`, `src/Gedcom.Vector/Parsing/GedcomDocumentReader.cs:72`
- Test: `tests/Gedcom.Vector.Tests/NamedEncodingTests.cs` (new)

**Interfaces:**
- Produces:

```csharp
// GedcomEncodingDetector
/// False when the name is refused. named is null when the name is null or blank, which is not a refusal.
public static bool TryResolve(string? name, out GedcomEncodingResult? named);
public static GedcomEncodingResult Detect(Stream stream, GedcomEncodingResult? named = null);

// GedcomReadOptions
public GedcomEncodingResult? NamedEncoding { get; init; }   // null: detect
```

- [ ] **Step 1: Write the failing tests**

The sample is `0 HEAD`, `1 GEDC`, `2 VERS 5.5.1`, `1 CHAR <value>`, `0 @I1@ INDI`, `1 NAME Živa /Černič Šuštar/`, `0 TRLR`, encoded as the test says. "Right name" means `GivenName` is `Živa` and `Surname` is `Černič Šuštar`. These tests read with `GedcomDocumentReader.Read` and `GedcomReadOptions.NamedEncoding`.

| Test | Asserts |
|---|---|
| `AcceptsTheName` | theory: `windows-1250`, `WINDOWS-1250`, ` windows-1250 `, `x-cp1250`, `iso-8859-2`, `ibm852`, `x-mac-ce`, `windows-1252`, `windows-1253`: true, `Encoding.IsSingleByte`, not ANSEL. `utf-8`, `UTF-8`: true, `UTF8Encoding`. `ANSEL`, `ansel`: true, `IsAnsel` |
| `RefusesTheName` | theory: `utf-16`, `utf-32`, `utf-7`, `shift_jis`, `gb18030`, `ibm037`, `us-ascii`, `1250`, `cp1250`, `ANSI`, `nonsense`: false, `named` null |
| `ABlankNameIsNotSet` | theory: null, empty, spaces: true, `named` null |
| `TheNameWinsOverTheHeader` | theory: Windows-1250 bytes under `CHAR` `ANSI`, `UTF-8`, `ANSEL`, `UNICODE` and with no `CHAR` line, read as `windows-1250`: right name, no `UndecodableText`, and `Header.CharacterSet` is what the file declared |
| `Utf8NamedForAFileThatDeclaresAnsi` | UTF-8 bytes, `CHAR ANSI`, read as `UTF-8`: right name |
| `AnselNamedForAFileThatDeclaresAnsi` | the ANSEL bytes of `ParseDeclaredAnselDecodesCombiningDiacriticsCorrectly` under `CHAR ANSI`, read as `ANSEL`: `Muñoz` and `García` |
| `UnicodeFilesWinOverTheName` | theory: UTF-8 with a byte order mark; UTF-16 LE and BE, each with and without one; read as `windows-1250`: right name |
| `TheNameDecidesTheVersion7Warning` | `VERS 7.0`: `NonUtf8Encoding` with `windows-1250`, none with `UTF-8` |
| `SpacedXrefsAreReadWithTheName` | a 5.5.1 file with `0 @N 1@ NOTE Černič` and a pointer to it: right text, the pointer resolves |
| `AccentedXrefsResolve` | a family whose `HUSB` is `@Č1@`: it finds the individual with that xref |
| `AnEmptyOrHeadlessFileReadsAsBefore` | no bytes, and a file that starts at `0 @I1@ INDI`: the same diagnostics as without a name |
| `ReadsInParallelWithTheName` | 800 individuals with that name, `MaxDegreeOfParallelism = 4`, `ParallelThresholdBytes = 0`: `ReadInParallel` is true, every name is right, and the written text equals that of a read on one thread |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter NamedEncodingTests`
Expected: the build fails because `TryResolve` and `NamedEncoding` do not exist.

- [ ] **Step 3: Implement it**

`TryResolve` trims the name, takes `ANSEL` itself, and asks `Encoding.GetEncoding` for the rest; `ArgumentException` and `NotSupportedException` mean refused. Code page 65001 gives the existing `Utf8()`. Any other must be single-byte, and decoding the bytes 0 to 255 with `DecoderFallback.ExceptionFallback` must give 256 characters, the first 128 equal to their byte and none U+FFFD.

`Detect` returns `named` after the two checks for UTF-16 without a byte order mark and before `DeclaredCharacterSet`. `GedcomDocumentReader.Read` passes `options.NamedEncoding`. Update the class summary of the detector with the new order.

- [ ] **Step 4: Run the tests, then the whole suite**

Run: `dotnet test -c Release`
Expected: PASS, 0 warnings.

- [ ] **Step 5: Commit** `feat: read a file with a named encoding`

---

### Task 2: The public option

**Files:**
- Modify: `src/Gedcom.Vector/GedcomImportOptions.cs`, `src/Gedcom.Vector/GedcomImportAdapter.cs`, `src/Gedcom.Vector/GedcomServiceCollectionExtensions.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`, `tests/Gedcom.Vector.Tests/ApiShapeTests.cs:68`
- Test: `tests/Gedcom.Vector.Tests/EncodingNameOptionTests.cs` (new), `tests/Gedcom.Vector.Tests/Corpus/NamedEncodingCorpusTests.cs` (new)

**Interfaces:**
- Consumes: `GedcomEncodingDetector.TryResolve`, `GedcomReadOptions.NamedEncoding`.
- Produces: `public string? EncodingName { get; set; }` on `GedcomImportOptions`, null by default.

- [ ] **Step 1: Write the failing tests**

`EncodingNameOptionTests`, with the sample of Task 1 under `CHAR ANSI`:

| Test | Asserts |
|---|---|
| `EncodingNameDefaultsToNull` | |
| `EveryWayOfReadingUsesTheName` | `Parse`; `ParseAsync`, also with `MaxBufferLength = 1` (the direct read); `ParseParallelAsync` over 16 streams; `GedzipAdapter.ParseGedzip` over an archive built by hand whose `gedcom.ged` is Windows-1250: right name each time |
| `TheAdapterRefusesAName` | `shift_jis`, `cp1250`: `ArgumentException`, `ParamName` is `options`, the message holds the name and `windows-1250` |
| `StartupRefusesAName` | `AddGedcomImport` in code and from the configuration key `GedcomImport:EncodingName`: `OptionsValidationException` with the message below |
| `TheNameBindsFromConfiguration` | `windows-1250` in the configuration: the adapter from the container gives the right name |
| `ABlankNameIsNotSet` | the adapter is made, and the name is misread as it is today (`Èerniè Šuštar`) |
| `LaterChangesToTheOptionsHaveNoEffect` | `EncodingName` set to null, then to `nonsense`, after the constructor: right name |
| `SavingRepairsTheFile` | read with the name, write, read again with a default adapter: right name, and the written text declares `1 CHAR UTF-8` |
| `ConversionKeepsTheText` | the document converted to 7.0 and to 5.5.1: right name |

`NamedEncodingCorpusTests`: a `SkippableTheory` over the five `anonymised/*-w1250.ged` files of the manifest, skipped when the file is not present. Read with `windows-1250` and written again, the text contains `č`, contains no U+FFFD, and the document has no `UndecodableText`. A failure names the manifest path only.

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter "EncodingNameOptionTests|NamedEncodingCorpusTests"`
Expected: the build fails because `EncodingName` does not exist.

- [ ] **Step 3: Implement it**

The constructor resolves the name after the other checks and sets `NamedEncoding` on both read options. Messages:

- Constructor: `GedcomImportOptions.EncodingName '<name>' is not an encoding this library reads. Use ANSEL, UTF-8 or the .NET name of an encoding with one byte per character, such as windows-1250.`
- Validation: `GedcomImport:EncodingName must be ANSEL, UTF-8 or the .NET name of an encoding with one byte per character, such as windows-1250.`

The XML documentation of the option says: it wins over `CHAR`; a file recognised as Unicode from its first bytes ignores it; it is meant for one file whose names are misread, since every UTF-8 file without a byte order mark would be misread under another name; a wrong name gives wrong letters without a diagnostic; the document is written as UTF-8. The constructor documents the `ArgumentException`. Add `EncodingName` to the list in `ApiShapeTests`, and its getter and setter to `PublicAPI.Unshipped.txt`.

- [ ] **Step 4: Run the tests with the corpus present**

Run: `pwsh tools/Get-Corpus.ps1`, then `dotnet test -c Release`
Expected: PASS, 0 warnings, and the five corpus cases ran, not skipped.

- [ ] **Step 5: Commit** `feat: add the EncodingName import option (#1)`

---

### Task 3: Documentation and the AOT self check

**Files:**
- Create: `docs/release-notes/2.2.0.md`, `tests/Gedcom.Vector.Tests/ReadmeSamples/NamedEncoding.cs`
- Modify: `README.md`, `docs/architecture.md:39-41`, `CHANGELOG.md`, `tests/Gedcom.Vector.Tests/ReadmeSamplesTests.cs`, `tests/Gedcom.Vector.AotSmoke/Program.cs`

- [ ] **Step 1:** Write the README sample "Reading a file whose names look wrong", under Getting Started after importing: make a second adapter with `EncodingName = "windows-1250"`, parse, print a name, save. Add its file and a test `NamedEncodingRuns` that writes a Windows-1250 file, runs the sample and checks the printed name. Run `dotnet test tests/Gedcom.Vector.Tests -c Release --filter ReadmeSamplesTests`. Expected: PASS.
- [ ] **Step 2:** Add a self check to the smoke app beside `PacksMedia`: Windows-1250 bytes under `CHAR ANSI`, read by an adapter with the name, give the right name. It prints only `ok` or `failed`, and a failure gives `ExitSelfCheck`.
- [ ] **Step 3:** Update the documents. README: the order of the checks and the option in "Character Encoding Detection", a row and the rule in "Configuration Options". Architecture: Step A. Changelog: one entry under `[Unreleased]`, Added. Release notes 2.2.0, marked unreleased: what the option is for, the accepted names, the limits of the spec, and that the five corpus files read correctly with it.
- [ ] **Step 4:** Run the Release build, the full suite and `pwsh tools/Compare-AotJit.ps1 -Rid win-x64`. Expected: 0 warnings, all pass, exit 0 with no IL warnings.
- [ ] **Step 5: Commit** `docs: describe the EncodingName option`

No benchmark run: a read without a name gains one null check per file. The version in the project file changes when 2.2.0 is released, not here. Issue 1 is closed after the merge to `main`.
