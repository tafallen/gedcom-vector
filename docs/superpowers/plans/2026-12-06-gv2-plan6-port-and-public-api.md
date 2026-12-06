# Gedcom.Vector 2.0 Plan 6: Port to the New Model and Make It Public Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the 2.0 reader, writer and converter the library's public API, port `GedcomTreeContext`, the builder and GEDZIP onto `GedcomDocument`, and remove the 1.x model and both 1.x parsers.

**Architecture:**
- **Public entry points stay the DI-friendly classes.** `IGedcomImportAdapter`/`GedcomImportAdapter` and `IGedcomExportWriter`/`GedcomExportWriter` keep their names and take and return `GedcomDocument` (spec 6.7). They wrap the internal `GedcomDocumentReader` and `GedcomDocumentWriter`, which stay internal. `GedcomVersionConverter` becomes public as a static class.
- **Incremental replacement.** Each 1.x component is replaced in its own task, and every commit builds and passes. While a component is being replaced, the 1.x class it depends on is renamed to an internal `Legacy*` class (for example `LegacyGedcomExportWriter`), so the remaining 1.x code and its tests keep compiling. Task 9 deletes everything `Legacy*` with the 1.x records and parsers.
- **The context indexes family records.** `GedcomTreeContext` indexes `Family.Husband`, `Family.Wife` and `Family.Children` (the family is the source of truth, as in 1.x). Its add, update and delete methods keep the individuals' `FAMS`/`FAMC` links consistent with the families. Edits made directly to the document's lists are seen after `Refresh()`.

**Tech Stack:** .NET 10, C# latest, xUnit 2.9, `Xunit.SkippableFact`, BenchmarkDotNet 0.15.8, PowerShell 7, Microsoft.Extensions 10.0.x.

**Spec:** `docs/superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md`:
- 6.7: public API and DI, ported operations, removed types;
- 6.8: AOT smoke app;
- 8: benchmarks keep their workload and names; a regression is never hidden by changing a benchmark (anti-goal, section 2).

Roadmap: `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`, the Plan 6 row and every item marked Plan 6 under "Carried from Plan 1", "Carried from Plan 2", "Carried from Plan 5", "Review fixes" and "Carried from Plan 5b".

## Global Constraints

- **Platform and analyzers:** `net10.0` only, `TreatWarningsAsErrors=true`. A warning is a bug, never suppressed (`NoWarn`, `#pragma`, `SuppressMessage`, `.editorconfig` severity).
- **AOT:** `IsAotCompatible=true`, zero `IL2xxx`/`IL3xxx`. Library code uses no reflection, no `Enum.Parse`/`Enum.GetName`, no `Regex`. Tests may use reflection.
- **Dependencies:** library dependencies stay the existing `Microsoft.Extensions.*` 10.0.x packages.
- **Public API:** every public addition goes into `src/Gedcom.Vector/PublicAPI.Unshipped.txt`. A removed shipped member is recorded as a `*REMOVED*` line in `PublicAPI.Unshipped.txt`; `PublicAPI.Shipped.txt` is never edited.
- **Privacy:** diagnostics, report entries, log messages, exceptions and test failure messages never contain payload values. They carry xrefs, tag paths, codes and counts only.
- **Private file:**
  - The list is one file (user, 2026-12-02). Its path lives in the controller's session memory, never in the repo, a commit or a dispatch prompt.
  - Only the controller runs a private test, locally, with `GEDCOM_VECTOR_PRIVATE_CORPUS` set to exactly that path.
  - Never copy, print or commit its content. Report pass and fail counts, xrefs, tag paths and line numbers only.
- **Text and commits:** no em-dashes anywhere. Conventional prefixes. Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Before every commit:** `dotnet build` warning-free and `dotnet test` green. Every regression gets a test. Test names are PascalCase without underscores (CA1707).
- **Tests of removed code:** a 1.x test is deleted only when the behaviour it pins belongs to removed code, or a test of the new code pins the same behaviour. The task report lists every deleted test class with its reason.
- **Benchmarks:** the controller runs `tools/Run-Benchmarks.ps1 -Label "Plan 6 Task N"` after Tasks 3, 4, 5 and 9, with a same-session A/B against the base commit before calling any row over +10% a regression (drift rule, roadmap).

## Rulings made while writing this plan (for the user to check)

1. **Benchmarks keep their names and gates.** After Task 9, `MeasureParsingGedcomVector` measures `GedcomImportAdapter.Parse` (the full typed model), and `MeasureExporting` and `MeasureExportingContext` measure `GedcomExportWriter.Write` on the same document. Expect about +330% and +200% against their gates, because the 2.0 pipeline keeps every line, builds the full model and validates it, where 1.x kept a flat subset. The rows are recorded honestly and flagged, and Plan 8 owns them. Renaming them would hide a regression (spec anti-goal). Cost: the history shows large over-gate rows until Plan 8.
2. **Write signatures.** `IGedcomExportWriter`:
   - `GedcomWriteResult Write(GedcomDocument document, Stream output, GedcomWriteOptions? options = null)`
   - `Task<GedcomWriteResult> WriteAsync(GedcomDocument document, Stream output, GedcomWriteOptions? options = null, CancellationToken cancellationToken = default)`
   - `string WriteToString(GedcomDocument document, GedcomWriteOptions? options = null)`
   - `string WriteToString(GedcomDocument document, GedcomWriteOptions? options, out GedcomWriteResult result)`

   The 1.x `Write(GedcomTreeContext ...)` overloads are removed: write `context.Document`, which needs no re-indexing in 2.0. `WriteAsync` writes to a pooled buffer and copies it with `CopyToAsync`. Without `TargetVersion`, a document is written in its `SourceVersion`.
3. **Read signatures.** `IGedcomImportAdapter`:
   - `GedcomDocument Parse(Stream gedcomFile)`
   - `Task<GedcomDocument> ParseAsync(Stream gedcomFile, CancellationToken cancellationToken = default)`
   - `Task<GedcomDocument[]> ParseParallelAsync(IEnumerable<Stream> gedcomFiles, CancellationToken cancellationToken = default)`

   Both parse methods require a seekable stream (spec 6.7). `ParseAsync` copies the stream into memory with `CopyToAsync` (honouring the token), then parses. A file over `MaxFileSizeBytes` returns a document holding only a new Error diagnostic `2006 FileTooLarge`. The 1.x "no individuals or families" error is dropped, because an empty valid file is valid.
4. **Diagnostic cap.** `GedcomImportOptions.MaxDiagnostics` defaults to 10,000 and must be positive (DI validation).
   - Error-level diagnostics are never suppressed; the cap counts Info and Warning only.
   - Once anything is suppressed, the read ends with one `9001 DiagnosticsTruncated` entry whose message gives the suppressed count.
   - Diagnostics stay in the order raised (reader, then mapper, record by record). They are not sorted by line, and the XML docs say so.
5. **Closed without change** (roadmap Plan 6 items):
   - **A total value-length cap:** `MaxFileSizeBytes` already bounds memory, and a cap would truncate data.
   - **A tab as a delimiter:** GEDCOM grammar allows only a space, so a tab stays a level-less line with its diagnostic.
   - **The `HEAD` diagnostics order in 7.0 writes:** raise order, documented.
6. **The context API** uses 7.0 vocabulary on `GedcomDocument`:
   - `GetIndividual`, `GetFamily` and `GetMultimedia`;
   - `ChildrenOf`, `SpousesOf` and `ParentsOf`, each returning `IReadOnlyList<Individual>`;
   - `MediaFor(string xref)`, returning `IReadOnlyList<MultimediaRecord>`;
   - `AddIndividual`, `UpdateIndividual`, `DeleteIndividual`, `AddFamily`, `UpdateFamily`, `DeleteFamily` and `Refresh`.

   `ParentsOf` and `ChildrenOf` cover every family (an adopted child has two), distinct, in document order. `MediaFor` returns the records that a record's own record-level `Media` links point to. Embedded and event-level links are not included.
7. **Builder names** follow the model: `AddIndividual`/`IndividualBuilder`, `AddMultimedia`/`MultimediaBuilder`, `AddFamily`/`FamilyBuilder`, and `Build()` returns `GedcomDocument`.
8. **GEDZIP** keeps `ParseGedzip` and `CreateGedzip`.
   - `CreateGedzip` writes the manifest as `gedcom.ged` (7.0 rule; 1.3.2 wrote `tree.ged`), always in 7.0 through the converter, and returns the `GedcomWriteResult`.
   - `ParseGedzip` reads `gedcom.ged`. Failing that, it reads the only root-level `.ged` entry, so 1.3.2 archives still open. No `.ged`, or several without `gedcom.ged`, throws `InvalidDataException`.
9. **`GedcomStringPool` becomes internal**, and `InternalsVisibleTo FAMTree.Api.Tests` is removed (spec 6.7).
10. **Converter items parked at the Plan 5b review:**
    - `zh-yue` and `yue` map to `Cantonese` exactly.
    - The converter's internal read takes an internal `GedcomReadOptions.MaxLineLength`, set high enough that no single-line 7.0 value is cut.

---

### Task 1: Public writer and converter types

**Files:** Modify `src/Gedcom.Vector/Writing/GedcomWriteOptions.cs`, `GedcomWriteResult.cs`, `GedcomLineEnding.cs`, `GedcomDocumentWriter.cs`, `WriteScope.cs`, the mapping write rules for events (`Parsing/Mapping/EventMaps.cs`), `src/Gedcom.Vector/Conversion/` (`GedcomVersionConverter.cs`, `ConversionReport.cs`, `DowngradeStrategy.cs`, `LanguageTable.cs`), `Parsing/GedcomReadOptions.cs`, `PublicAPI.Unshipped.txt`. Tests in `tests/Gedcom.Vector.Tests/Writing/` and `Conversion/`.

**Interfaces:**
- Produces, as public:
  - `GedcomWriteOptions`, `GedcomOutputEncoding` and `GedcomLineEnding` in `namespace Gedcom.Vector.Writing`;
  - `GedcomWriteResult(IReadOnlyList<GedcomDiagnostic> Diagnostics, ConversionReport? Conversion = null)`;
  - `GedcomVersionConverter.Convert(GedcomDocument document, GedcomSpecVersion target, DowngradeStrategy strategy = DowngradeStrategy.ReportAndDrop)`, returning `ConversionResult`;
  - `ConversionResult`, `ConversionReport`, `ConversionEntry`, `ConversionAction` and `DowngradeStrategy` in `namespace Gedcom.Vector.Conversion`.

  Members stay as they are, so every Plan 5b test still compiles.
- Produces, internal: `GedcomReadOptions.MaxLineLength` (default `GedcomLineReader.DefaultMaxLineLength`).

- [ ] **Step 1: Write the failing tests:**
  - `PublicApiExposesTheWriterAndConverter`: reflection test, `typeof(GedcomVersionConverter).IsPublic` and so on for each type above.
  - `OptionsValidationNamesTheOptionsParameter`: a 5.5.1 `MaxLineLength` of 20 throws `ArgumentOutOfRangeException` with `ParamName == "options"`.
  - `AnEventOfTheWrongOwnerKindIsReportedNotWritable`: an `IndividualEvent` whose `Kind` has no individual rule in the target version gives 4005 and no output line. The implementer finds the concrete kinds from the event rules; this is the owner-kind mismatch carried from Plan 5.
  - `LineLengthInsideAnExtensionNamesTheDeepestPath`: a 4004 raised three levels into an extension names the full tag path, not the extension root.
  - `ValidationRunsBeforeConversion`: a UTF-16 7.0 write throws before any conversion work (`ConvertIfNeeded` runs after `Validate`; Plan 5b Task 2 minor).
  - `CantoneseTagsMapToCantonese`: `zh-yue` and `yue` give `Cantonese` with no 5005 note.
  - `ALongSevenSingleLineValueConvertsInFull`: a code-built 7.0 note of 1,200,000 characters on one line converts to 5.5.1 with its full length and no `LineTooLong`.
- [ ] **Step 2: Run them;** they fail.
- [ ] **Step 3: Implement:**
  - Make the types public and add their XML docs, including `ArgumentOutOfRangeException` on `Write` and `WriteToString` (an unknown `Encoding`; a 5.5.1 `MaxLineLength` of 1 to 31) and where converter diagnostics go (`Conversion.Diagnostics`).
  - Move validation ahead of conversion.
  - Raise 4005 for an owner-kind mismatch.
  - Build the full nested path in `LineScope`.
  - Add the two Cantonese rows.
  - Add the read option, and have the converter's internal read use `int.MaxValue / 2`.
  - Fix `RoundTripTests`' 4001 normalisation so that it works on a copy of the header and does not mutate the original.
- [ ] **Step 4: Run** the Writing and Conversion tests, then the full suite.
- [ ] **Step 5: Commit** `feat: make the writer options and the version converter public`.

### Task 2: Reader options, diagnostic cap and line hardening

**Files:** Modify `src/Gedcom.Vector/GedcomImportOptions.cs`, `Diagnostics/DiagnosticBag.cs`, `Diagnostics/GedcomDiagnosticCode.cs`, `Diagnostics/DiagnosticMessages.cs`, `Parsing/GedcomLineReader.cs`, `Parsing/GedcomReadOptions.cs`, `PublicAPI.Unshipped.txt`. Tests in `tests/Gedcom.Vector.Tests/Diagnostics/` and `Parsing/`.

**Interfaces:**
- Produces:
  - `GedcomImportOptions.MaxDiagnostics` (`int`, default `10_000`);
  - `GedcomDiagnosticCode.FileTooLarge = 2006` (Error);
  - `DiagnosticBag` keeps every Error and caps the rest (Ruling 4).

- [ ] **Step 1: Write the failing tests:**
  - `ErrorsAreNeverSuppressedByTheCap`: cap 2, three warnings, then one error, gives two warnings, the error and one 9001.
  - `TruncationEntryGivesTheSuppressedCount`: the 9001 message contains `1` for one suppressed warning.
  - `TruncationEntryIsLast`.
  - `FileTooLargeIsAnError`: the severity table.
  - `TruncationNeverSplitsASurrogatePair`: a line of 1,048,575 `a` followed by an emoji keeps no lone high surrogate.
- [ ] **Step 2: Run;** they fail.
- [ ] **Step 3: Implement** Ruling 4 in `DiagnosticBag` (the count goes into the 9001 message through `DiagnosticArguments`, digits only). Back off one character in `GedcomLineReader` when the cut falls after a high surrogate. Add the option and the code with its message. Document raise order on `GedcomDocument.Diagnostics`.
- [ ] **Step 4: Run** the Diagnostics and Parsing tests, then the full suite.
- [ ] **Step 5: Commit** `feat: cap diagnostics without dropping errors and harden line truncation`.

### Task 3: The import adapter reads `GedcomDocument`

**Files:** Modify `src/Gedcom.Vector/IGedcomImportAdapter.cs`, `GedcomImportAdapter.cs`, `GedcomServiceCollectionExtensions.cs`. Rename the 1.x adapter to an internal `LegacyGedcomImportAdapter` (new file `src/Gedcom.Vector/Legacy/LegacyGedcomImportAdapter.cs`, with no interface) and repoint its 1.x callers and tests: `GedzipAdapter`, the 1.x tests and `ParserBenchmarks`. Tests: `GedcomImportAdapterStreamTests`, `GedcomImportAdapterSizeLimitTests`, `GedcomImportAdapterLoggingTests`, `GedcomImportAdapterEncodingTests` and `GedcomServiceCollectionExtensionsTests`, ported to the new adapter. Keep the 1.x assertions that still mean something (encodings, logging, size limit, non-seekable stream).

**Interfaces:**
- Consumes: Task 2's options and code.
- Produces: Ruling 3's signatures on `IGedcomImportAdapter` and `GedcomImportAdapter`. `GedcomImportAdapter` keeps its two constructors and maps `GedcomImportOptions.MaxDiagnostics` into `GedcomReadOptions`. It logs `Parsed GEDCOM input: {IndividualCount} individuals, {FamilyCount} families, {DiagnosticCount} diagnostics` (counts only).

- [ ] **Step 1: Write the failing tests:**
  - `ParseReturnsTheTypedDocument`: individuals and families of `GedcomTestData`.
  - `ParseAsyncMatchesParse`: same document by `GedcomDocumentComparer`.
  - `ParseAsyncHonoursCancellation`: a cancelled token throws `OperationCanceledException`.
  - `ATooLargeFileGivesFileTooLarge`: one 2006 Error, no records.
  - `NonSeekableStreamThrows`.
  - `ParseParallelAsyncKeepsInputOrder`.
  - `MaxDiagnosticsIsBoundAndValidated`: configuration value `0` fails `ValidateOnStart` with a message naming `GedcomImport:MaxDiagnostics`.
- [ ] **Step 2: Run;** they fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the full suite; the controller runs benchmarks (`MeasureParsingGedcomVector` still measures the legacy parser until Task 9).
- [ ] **Step 5: Commit** `feat!: read GedcomDocument through IGedcomImportAdapter`.

### Task 4: The export writer writes `GedcomDocument`

**Files:** Modify `src/Gedcom.Vector/IGedcomExportWriter.cs`, `GedcomExportWriter.cs`. Move the 1.x writer to an internal `Legacy/LegacyGedcomExportWriter.cs`, with its context overloads kept on the legacy class. Repoint the 1.x callers: builder tests, `GedzipAdapter`, `ParserBenchmarks` and the 1.x tests. Test `tests/Gedcom.Vector.Tests/GedcomExportWriterTests.cs`: its 1.x content moves with the legacy class, and new tests go in `Writing/GedcomExportWriterTests.cs`.

**Interfaces:**
- Consumes: Task 1's public writer types.
- Produces: Ruling 2's signatures on `IGedcomExportWriter` and `GedcomExportWriter` (a parameterless constructor and an `ILogger<GedcomExportWriter>` constructor, as DI registers it).

- [ ] **Step 1: Write the failing tests:**
  - `WriteToStringMatchesTheInternalWriter`: byte-equal to `GedcomDocumentWriter.WriteToString` with the same options.
  - `WriteReturnsTheDiagnostics`.
  - `WriteWithAnotherTargetReturnsTheConversionReport`.
  - `WriteAsyncMatchesWrite`.
  - `WriteAsyncHonoursCancellation`.
  - `WriteDefaultsToTheSourceVersion`.
- [ ] **Step 2: Run;** they fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the full suite; the controller runs benchmarks.
- [ ] **Step 5: Commit** `feat!: write GedcomDocument through IGedcomExportWriter`.

### Task 5: `GedcomTreeContext` on `GedcomDocument`

**Files:** Rewrite `src/Gedcom.Vector/GedcomTreeContext.cs` and `GedcomTreeContextExtensions.cs` (`ToContext(this GedcomDocument document)`). Move the 1.x context to an internal `Legacy/LegacyGedcomTreeContext.cs` for its remaining 1.x callers (`LegacyGedcomExportWriter`). Port `GedcomFluentTests`, `GedcomFluentEdgeCaseTests` and `GedcomMutableContextTests` to the new context. In `ParserBenchmarks`, port `QueryChildrenLinq`, `QueryChildrenFluent` and `CreateTreeContext` to the new model: the same query (children of the same individual), with LINQ over `Families`/`Children` against the context.

**Interfaces:**
- Consumes: `GedcomDocument`, `Individual`, `Family`, `IndividualReference`, `ChildFamilyLink`, `SpouseFamilyLink` and `MultimediaLink`.
- Produces: `public sealed class GedcomTreeContext` with the members of Ruling 6, plus `GedcomDocument Document { get; }`.
  - `AddIndividual` and `AddFamily` throw `ArgumentException` on a duplicate xref.
  - `UpdateIndividual` and `UpdateFamily` replace the record with the same xref, in the document list and the indexes, and throw `KeyNotFoundException` when there is none.
  - `DeleteIndividual` removes the individual and its references from every family (`Husband`, `Wife`, `Children`), and leaves the families. `DeleteFamily` removes the family and every `FAMS`/`FAMC` link to it.
  - `AddFamily` adds the missing `FAMS`/`FAMC` links on individuals already in the document.
  - Both deletes return `bool` (false when absent).

- [ ] **Step 1: Write the failing tests:** one per member and rule above. Also:
  - `ParentsOfCoversEveryFamilyOfAnAdoptedChild`;
  - `ChildrenOfIsDistinctAcrossFamilies`;
  - `RefreshSeesDirectListEdits`;
  - `DeleteIndividualKeepsLinksConsistent` (no `FAMS`/`FAMC` or family reference left pointing at it);
  - `ContextQueriesAllocateNothingOnASingleFamily`: `ChildrenOf` on a one-family parent returns the cached list.
- [ ] **Step 2: Run;** they fail.
- [ ] **Step 3: Implement** with the same pre-sized dictionaries as 1.x, keyed by ordinal xref.
- [ ] **Step 4: Run** the full suite; the controller runs benchmarks (`QueryChildrenFluent`, `CreateTreeContext`).
- [ ] **Step 5: Commit** `feat!: port GedcomTreeContext to GedcomDocument`.

### Task 6: Builder on `GedcomDocument`

**Files:** Rewrite `src/Gedcom.Vector/Builder/` (`GedcomBuilder.cs`, `IndividualBuilder.cs`, `FamilyBuilder.cs`, `MultimediaBuilder.cs`; delete `PersonBuilder.cs` and `MediaBuilder.cs`). Port the builder tests (`GedcomBranchCoverageTests` and the builder parts of `GedcomFluentTests`) into `tests/Gedcom.Vector.Tests/Builder/GedcomBuilderTests.cs`.

**Interfaces:**
- Produces:
  - `GedcomBuilder(GedcomSpecVersion version = GedcomSpecVersion.Gedcom70)`;
  - `IndividualBuilder AddIndividual(string xref, string? givenName = null, string? surname = null, Sex? sex = null)`;
  - `FamilyBuilder AddFamily(string xref, string? husbandXref = null, string? wifeXref = null)`;
  - `MultimediaBuilder AddMultimedia(string xref, string? title = null, string? filePath = null, string? format = null)`;
  - `GedcomDocument Build()`.

  The builders chain as in 1.x:
  - `IndividualBuilder`: `WithBirth(string? date, string? place = null)`, `WithDeath(...)`, `WithSex(Sex)`, `WithEvent(IndividualEventKind kind, string? date, string? place = null)`;
  - `FamilyBuilder`: `WithMarriage(...)`, `WithChild(string)`, `WithChildren(params string[])`;
  - `MultimediaBuilder`: `WithFilePath`, `WithTitle`, `WithFormat`, `LinkTo(string xref)`;
  - each one also has `AddIndividual`, `AddFamily`, `AddMultimedia` and `Build`.
- How values are built:
  - A name becomes a `PersonalName` with `Value` in GEDCOM form (`Given /Surname/`, either part optional) and `GIVN`/`SURN` pieces.
  - A date becomes `new GedcomDate(date)` and a place `new Place { Name = place }`.
  - `Build()` adds the `FAMS`/`FAMC` links for every family member it holds, and a record-level `MultimediaLink` for each `LinkTo`.
  - A `LinkTo` xref that is no individual or family, or a duplicate xref, throws `ArgumentException`.

- [ ] **Step 1: Write the failing tests:**
  - `BuiltDocumentWritesAndReadsBackEqual` in both versions, by `GedcomDocumentComparer`, with no Error diagnostics;
  - one test per builder member;
  - `LinkToAnUnknownXrefThrows`;
  - `DuplicateXrefThrows`;
  - `BuildSetsTheSourceVersion`.
- [ ] **Step 2: Run;** they fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the full suite.
- [ ] **Step 5: Commit** `feat!: port the builder to GedcomDocument`.

### Task 7: GEDZIP on `GedcomDocument`

**Files:** Modify `src/Gedcom.Vector/Gedzip/GedzipAdapter.cs`. Port `Gedcom70AndGedzipTests` (the GEDZIP part) to `tests/Gedcom.Vector.Tests/Gedzip/GedzipAdapterTests.cs`.

**Interfaces:**
- Produces:
  - `GedcomDocument ParseGedzip(Stream gedzipStream, IGedcomImportAdapter importAdapter)`;
  - `GedcomWriteResult CreateGedzip(GedcomDocument document, IGedcomExportWriter exportWriter, Stream outputStream, DowngradeStrategy strategy = DowngradeStrategy.ReportAndDrop)` (Ruling 8).

- [ ] **Step 1: Write the failing tests:**
  - `CreateGedzipWritesGedcomGed`;
  - `CreateGedzipAlwaysWritesSevenAndReportsTheConversion` (a 5.5.1 document);
  - `CreateGedzipIsDeterministic`: two calls give identical bytes;
  - `ParseGedzipReadsGedcomGed`;
  - `ParseGedzipOpensAOneDotThreeArchive`: a `tree.ged` only;
  - `ParseGedzipPrefersGedcomGed`;
  - `ParseGedzipWithoutAGedThrows`;
  - `ParseGedzipWithSeveralGedsAndNoGedcomGedThrows`;
  - `GedzipRoundTripKeepsTheModel`.
- [ ] **Step 2: Run;** they fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the full suite.
- [ ] **Step 5: Commit** `feat!: port GEDZIP to GedcomDocument and name the manifest gedcom.ged`.

### Task 8: Sample app on the new API

**Files:** Modify `samples/Gedcom.Vector.Sample/Program.cs`. It parses, queries through the context, builds, converts and writes, all through public API.

- [ ] **Step 1:** Port the sample.
- [ ] **Step 2:** Check that `dotnet run --project samples/Gedcom.Vector.Sample` exits 0 and that its output names counts only.
- [ ] **Step 3: Commit** `docs: port the sample app to the 2.0 API`.

### Task 9: Remove 1.x

**Files:**
- Delete:
  - `PersonRecord.cs`, `FamilyRecord.cs`, `EventRecord.cs`, `FamTreeEventType.cs`, `MediaReferenceRecord.cs`, `UnparsedRecord.cs`, `PersonSex.cs`, `GedcomParseResult.cs`;
  - `Parsing/StreamingGedcomParser.cs`, `Parsing/Utf8GedcomParser.cs`;
  - `src/Gedcom.Vector/Legacy/`;
  - their tests (`AdvancedPerformanceTests`, `BirtDeatBapmFixTests`, `MicroOptimizationTests`, `TechnicalDebtFixesTests`, the 1.x parts of `SmokeCorpusTests`, `Mapping/FamilyLdsTests` and `Gedcom70AndGedzipTests`, and the legacy writer tests), under the tests-of-removed-code rule.
- Modify:
  - `ParserBenchmarks.cs`: `MeasureParsingGedcomVector`, `MeasureExporting` and `MeasureExportingContext` on the public adapter and writer, same names (Ruling 1). Drop the repeated `CultureInfo.InvariantCulture` qualification (Plan 1 item).
  - `Parsing/GedcomStringPool.cs` becomes internal.
  - `Gedcom.Vector.csproj`: remove `InternalsVisibleTo FAMTree.Api.Tests`.
  - `PublicAPI.Unshipped.txt`: `*REMOVED*` lines.

- [ ] **Step 1:** Before deleting a 1.x test class, list each of its behaviours that is not 1.x-specific, with the new test that covers it, or write that test (for example an ANSEL or UTF-16 input read through `GedcomImportAdapter`).
- [ ] **Step 2:** Delete and port. `dotnet build` stays warning-free, with no RS0016/RS0017.
- [ ] **Step 3:** Add `NoLegacyTypeRemains`: reflection over the assembly finds no type named in spec 6.7's removed list, and no `Legacy` namespace.
- [ ] **Step 4: Run** the full suite. The controller runs benchmarks, with an A/B against the plan's base commit, and runs the private-corpus tests.
- [ ] **Step 5: Commit** `feat!: remove the 1.x model and parsers`.

### Task 10: AOT smoke app and AOT comparison

**Files:** Modify `tests/Gedcom.Vector.AotSmoke/Program.cs`, `tools/Compare-AotJit.ps1`, `.github/workflows/ci.yml` (only if the arguments change), `README.md` (AOT section).

**Interfaces:**
- Produces, per spec 6.8, args `<in> <out> [--target 5.5.1|7.0 | --structures | --model | --config <file>]`:
  - `.ged` or `.gdz` input through `GedcomImportAdapter` and `GedzipAdapter`;
  - output through `GedcomExportWriter`;
  - a summary on stdout of record counts, diagnostic codes and conversion entry codes, with no values.
- Exit codes: `0` ok, `1` usage, `2` input read failure, `3` output write failure.
- Errors: `--structures` catches every exception from parsing, printing the exception type only, as `--model` does.
- `--config <file>` runs `AddGedcomImport` over a JSON configuration under AOT and prints the bound `MaxFileSizeBytes` and `MaxDiagnostics`.
- `Compare-AotJit.ps1` publishes AOT and JIT into separate `obj/` and `bin/` folders.
- README notes that a local Windows AOT publish needs `vswhere.exe` on PATH.

- [ ] **Step 1:** Port the app and add the modes and exit codes.
- [ ] **Step 2:** Run `tools/Compare-AotJit.ps1 -Rid win-x64`. Expected: every output and summary is identical between AOT and JIT, and the publish has no IL warnings.
- [ ] **Step 3: Commit** `feat: move the AOT smoke app to the 2.0 API`.

### Task 11: Docs

**Files:**
- Modify:
  - `README.md` (Getting Started, the context, builder, GEDZIP and DI sections, the 2.0 status table);
  - `docs/architecture.md`;
  - `docs/release-notes/2.0.0.md`: a "Plan 6" section with the public API changes, the removed types, and a 1.x-to-2.0 mapping table with the spec 9 step 10 examples (`PersonRecord.FirstName` to `Individual.Names[0].GivenName`, `EventRecord` with `FamTreeEventType` to `Individual.Events[i].Kind`, `UnparsedRecord` to `ExtensionRecord`, `Errors` to `Diagnostics`, `PersonSex` to `GedcomEnumValue<Sex>`, the builder and context renames);
  - `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`: Plan 6 done, carry the open items.
- Test: `tests/Gedcom.Vector.Tests/ReadmeSamplesTests.cs`. Every C# block in README "Getting Started" compiles as a test and runs on `GedcomTestData`.

- [ ] **Step 1:** Write `ReadmeSamplesTests`. It fails on the 1.x samples.
- [ ] **Step 2:** Update the docs.
- [ ] **Step 3: Run** the full suite.
- [ ] **Step 4: Commit** `docs: document the 2.0 public API and the 1.x migration`.

## Review Focus

1. **A consumer edits `context.Document.Individuals` directly and queries the context without `Refresh()`.** They expect the old results, documented, with no exception. Pinned in Task 5 (`RefreshSeesDirectListEdits`, plus a stale-read test).
2. **A family whose husband is not in the document** (dangling pointer). `SpousesOf` and `ParentsOf` skip the missing individual, and nothing throws. Pinned in Task 5 (`ADanglingSpouseIsSkipped`).
3. **The DI registration in a consumer app published with AOT.** It binds `GedcomImport` with no reflection warnings. Pinned in Task 10 (`--config`).
4. **A GEDZIP made by 1.3.2** (`tree.ged`). It opens. Pinned in Task 7.
5. **`ParseParallelAsync` with one failing stream** (non-seekable). It throws `ArgumentException` for that stream, and the others are not left half-read. Pinned in Task 3 (`ParseParallelAsyncPropagatesAFailingStream`).
