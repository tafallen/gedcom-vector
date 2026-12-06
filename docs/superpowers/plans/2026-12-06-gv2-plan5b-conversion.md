# Gedcom.Vector 2.0 Plan 5b: Version Conversion Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Convert a `GedcomDocument` between GEDCOM 5.5.1 and 7.0, report every change and loss in a `ConversionReport`, and let the writer write any document in either version.

**Architecture:**
- **Structure-level conversion.** The converter writes the source document in its own version, reads the text back as raw `GedcomStructure` trees (`MapModel = false`), rewrites the trees with the conversion table, removes what the target version cannot hold (the loss sweep), and maps the trees with the target version's mapper into a new document. The write and read reuse Plan 5's lossless round trip, so the converter needs no hand-written deep copy of the model.
- **The table is data.** Each row is keyed by the structure type id it converts, in the source version (the `ChildRule.TypeId` the mapping registry gives, for example `g551-RELA` or `record-SNOTE`). A row rewrites its structure in place and reports what it did. One test case per row, and a completeness test: every structure type id that exists in only one version has a row or is listed as a plain drop.
- **The loss sweep** walks the rewritten trees against the target version's rules (`MappingRegistry.Covers`). A standard tag with no rule there is dropped, or kept as a `_` extension under `DowngradeStrategy.ReportAndKeepAsExtension`, and reported either way.
- **Writer.** `GedcomDocumentWriter` calls the converter when `TargetVersion` differs from `SourceVersion`, writes the converted document, and returns the report in `GedcomWriteResult.Conversion`.

**Tech Stack:** .NET 10, C# latest, xUnit 2.9, `Xunit.SkippableFact`, BenchmarkDotNet 0.15.8, PowerShell 7.

**Spec:** `docs/superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md`:
- 6.4: `Raw` is written unchanged when the target version accepts it;
- 6.5: writing, `TargetVersion`;
- 6.6: version conversion, the example table, `ConversionReport`, `DowngradeStrategy`;
- 7: round-trip test 3 (cross-version) and the privacy rules.

Roadmap: `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`, the Plan 5b row, the Plan 4 items moved to 5b (non-conforming values, phrases, extension epochs) and the "Plan 5b validation candidates" under "Carried from Plan 5".

## Global Constraints

- **Platform and analyzers:** `net10.0` only, `TreatWarningsAsErrors=true`. A warning is a bug, never suppressed (`NoWarn`, `#pragma`, `SuppressMessage`, `.editorconfig` severity).
- **AOT:** `IsAotCompatible=true`, zero `IL2xxx`/`IL3xxx`. Library code uses no reflection, no `Enum.Parse`/`Enum.GetName`, no `Regex`. Tests may use reflection.
- **Dependencies:** library dependencies stay the existing `Microsoft.Extensions.*` 10.0.x packages.
- **Public API:** additions go into `src/Gedcom.Vector/PublicAPI.Unshipped.txt`; `PublicAPI.Shipped.txt` is never edited.
- **Code location:** `src/Gedcom.Vector/Conversion/`, `namespace Gedcom.Vector.Conversion`, all `internal` (Ruling 1). Tests in `tests/Gedcom.Vector.Tests/Conversion/`.
- **Values:** a date, time or age is rewritten only when its `Raw` is not valid in the target version (`IsValidIn(target)` false). Every other payload is copied unchanged unless a row says otherwise. Every rewrite is reported.
- **Privacy:** report entries, diagnostics and test failure messages never contain payload values. They carry record xrefs, tag paths, codes and counts only. Messages come from `DiagnosticMessages` and take tags through `DiagnosticArguments.SafeTag`.
- **1.3.2 untouched:** `GedcomImportAdapter`, `StreamingGedcomParser`, `GedcomExportWriter` and their tests do not change.
- **Private file:**
  - The list is one file (user, 2026-12-02). Its path lives in the controller's session memory, never in the repo, a commit or a dispatch prompt.
  - Only the controller runs a private test, locally, with `GEDCOM_VECTOR_PRIVATE_CORPUS` set to exactly that path.
  - Never copy, print or commit its content. Report pass and fail counts, xrefs, tag paths and line numbers only.
- **Text and commits:** no em-dashes anywhere. Conventional prefixes. Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Before every commit:** `dotnet build` warning-free and `dotnet test` green. Every regression gets a test. Test names are PascalCase without underscores (CA1707).
- **Benchmarks:** the controller runs `tools/Run-Benchmarks.ps1 -Label "Plan 5b Task N"` after Tasks 2, 9 and 10, with a same-session rerun at the base commit before calling any row over +10% a regression (drift rule, roadmap).

## Rulings made while writing this plan (for the user to check)

1. **The converter is internal until Plan 6,** like the reader and writer (Plan 5 Ruling 2). Only the new diagnostic codes (public enum members) enter the public API now. Cost: consumers cannot call `Convert` before Plan 6.
2. **Conversion works on raw structures, not on the model.** Source document, then its own-version text, then raw trees, then rewritten trees, then the target mapper. Why: the spec's table is tag-level, rows test as text in and text out, extensions need no special handling, and the model needs no deep copy. Cost: a conversion costs about one write plus one read (about 20 ms on the benchmark document); it is not on any read or write hot path.
3. **`DowngradeStrategy` applies to every loss, in both directions** (5.5.1-only content written as 7.0 too). The default is `ReportAndDrop`. `ReportAndKeepAsExtension` renames the lost structure's root tag to `_` plus its tag and keeps its subtree unchanged.
4. **`UID` and `EXID` written as 5.5.1 always become `_UID` and `_EXID`** (spec table), whatever the strategy, because `_UID` is the common 5.5.1 practice. An `EXID` whose `TYPE` is one of the three URIs in Ruling 5 becomes `AFN`, `RFN` or `RIN` again instead.
5. **`AFN`, `RFN` and `RIN` become `EXID` with `TYPE` `https://gedcom.io/terms/v7/AFN`, `https://gedcom.io/terms/v7/RFN` and `https://gedcom.io/terms/v7/RIN`.** Check these against the 7.0 spec text; if it names other URIs, use the spec's and record the change in the ledger.
6. **An inline 5.5.1 source citation becomes a new `SOUR` record and a pointer.** The description becomes the record's `TITL`. Each inline `TEXT` becomes a record `TEXT` (joined with a newline when there are several). The citation's own notes, media and `QUAY` stay on the citation. Downgrade does not re-inline (spec 7).
7. **An embedded 5.5.1 `OBJE` becomes a new `OBJE` record and a pointer.** Its `FILE`s with their `FORM`/`TYPE` move to the record. Its `TITL` becomes each file's `TITL` where that file has none.
8. **New record xrefs** are the smallest unused `@S<n>@` (sources), `@O<n>@` (multimedia) and `@U<n>@` (submitter), n from 1, checked against every xref in the document.
9. **A 5.5.1 write of a document without a submitter** adds `@U<n>@ SUBM` with `NAME Unknown`, because 5.5.1 requires `HEAD.SUBM`. Reported as `RecordCreated`.
10. **Dates.** Rows rewrite only dates whose `Raw` is not valid in the target:
    - 5.5.1 `INT <date> (<text>)` becomes `<date>` with `PHRASE <text>`; `(<text>)` and `@#DUNKNOWN@ <text>` become an empty `DATE` with `PHRASE`.
    - Calendar escapes become 7.0 keywords: `@#DGREGORIAN@` to `GREGORIAN`, `@#DJULIAN@` to `JULIAN`, `@#DHEBREW@` to `HEBREW`, `@#DFRENCH R@` to `FRENCH_R`. `B.C.` and `BC` become `BCE`. Month names are upper-cased.
    - A dual year (`1699/00`) becomes the later, Gregorian year (`1700`, as `SortRange` reads it), with the original text as `PHRASE` (merged with any existing phrase as `<phrase>; <original>`).
    - 7.0 to 5.5.1: `DATE` with `PHRASE` becomes `INT <date> (<phrase>)` when the date is a single exact date, `(<phrase>)` when the date is empty; otherwise the `PHRASE` is dropped and reported. 7.0 keywords become the 5.5.1 escapes (`GREGORIAN` is written without an escape); `BCE` becomes `B.C.`.
    - A date the target cannot express (an extension calendar or epoch going to 5.5.1, an unparsed date going to 7.0) is kept as its phrase form: 5.5.1 `(<raw>)`, 7.0 empty `DATE` with `PHRASE <raw>`.
11. **Ages and times.** 5.5.1 `CHILD`, `INFANT` and `STILLBORN` become `< 8y`, `< 1y` and `0y` with `PHRASE` `Child`, `Infant`, `Stillborn` (7.0 spec). An age bound without the space (`<10y`) gains it. 7.0 weeks (`3w`) become days added to any day count for 5.5.1; an age `PHRASE` is dropped for 5.5.1, and so is an empty `AGE` that only had a phrase. A 7.0 time's `Z` is dropped for 5.5.1 and reported.
12. **Enumerations.** Values are written in the target's spelling (5.5.1 lowercase `aka`, `birth`, `photo` and so on, 7.0 uppercase). 5.5.1 user-defined `NAME.TYPE` text becomes `OTHER` with `PHRASE <text>`; 7.0 `OTHER` with a phrase becomes the phrase text in 5.5.1 where 5.5.1 accepts free text (`NAME.TYPE`, event `ROLE` as `(<text>)`), and is dropped and reported where it does not (`PEDI`, `MEDI`). 5.5.1 `FORM` words become media types (`bmp` `image/bmp`, `gif` `image/gif`, `jpg`/`jpeg` `image/jpeg`, `tif`/`tiff` `image/tiff`, `wav` `audio/wav`, `pcx` `image/vnd.zbrush.pcx`, `ole` `application/x-ole`, any other word `w` becomes `application/x-w`, and a value already containing `/` is kept); the reverse uses the same table, and an unknown media type is kept as written.
13. **Name and place variants.** `ROMN` becomes `TRAN` with `LANG und-Latn`; `FONE` with `TYPE kana` becomes `LANG ja-Kana`, `TYPE hangul` `ko-Hang`, any other `FONE` `LANG und`. The `TYPE` text is lost and reported. 7.0 `TRAN` becomes `ROMN` when its `LANG` has the script subtag `Latn`, else `FONE`, with `TYPE` set to the `LANG` value.
14. **Languages.** `HEAD.LANG` and `SUBM.LANG` use the 5.5.1 language names (5.5.1 spec, `LANGUAGE_ID`) and 7.0 BCP 47 tags, converted through one table (`English` `en`, `German` `de`, `French` `fr`, `Spanish` `es`, `Japanese` `ja`, `Mandrin` `cmn`, and so on for every 5.5.1 name that has an ISO 639-1 or 639-3 code). Five 7.0 tags with no exact name map one way to the nearest 5.5.1 name and are reported with `ValueRewritten`, the original tag in the message: `zh` to `Mandrin`, `nb` and `nn` to `Norwegian`, `hr` and `bs` to `Serbo_Croa`. Any other name or tag outside the table is dropped and reported.
15. **Notes.** 5.5.1 `NOTE` records and pointers become 7.0 `SNOTE` records and pointers, and back. A 7.0 note's `MIME`, `LANG` and `TRAN` are dropped for 5.5.1 (sweep); `text/html` text is kept as written, markup included. Cost: HTML tags appear in 5.5.1 note text.
16. **`@VOID@` pointers** are dropped with their subtree for 5.5.1 and reported (`VoidPointerDropped`).
17. **Report granularity:** one entry per converted or lost structure (not per line), with the structure's record xref and tag path. Diagnostics raised by the converter's own internal write and read (expected none for a document that was read from a file) go into `ConversionReport.Diagnostics`.

## Review Focus

1. **A document with a record that is referenced by a converted pointer** (`NOTE @N1@` under an individual, the `@N1@` record converted to `SNOTE`): after conversion the pointer still resolves, with no 3xxx diagnostic. Pinned in Task 5.
2. **A 5.5.1 file with an inline source inside an inline note inside an event** (nested inline forms): every new record is created once, xrefs do not collide with existing `@S1@`. Pinned in Task 5.
3. **Keep-as-extension output read back**: the `_` extensions land in place and a 7.0 write declares no `SCHMA` for them (no URI known). Pinned in Task 1.
4. **Converting twice** (5.5.1 to 7.0, then the result to 7.0 again) changes nothing and reports nothing. Pinned in Task 2.
5. **A code-built document** (no `SourceOrder`, empty header) converts without exceptions, and the new `SUBM` of Ruling 9 is pointed to by `HEAD.SUBM`. Pinned in Task 3.

---

### Task 1: Converter pipeline, report and loss sweep

**Files:**
- Create: `src/Gedcom.Vector/Conversion/GedcomVersionConverter.cs`, `ConversionReport.cs` (with `ConversionEntry`, `ConversionAction`, `ConversionResult`), `DowngradeStrategy.cs`, `ConversionTable.cs` (rows, empty except Task 1's header version row), `ConversionScope.cs`, `LossSweep.cs`
- Modify: `src/Gedcom.Vector/Diagnostics/GedcomDiagnosticCode.cs`, `DiagnosticMessages.cs`, `src/Gedcom.Vector/PublicAPI.Unshipped.txt`, the diagnostic severity table test
- Test: `tests/Gedcom.Vector.Tests/Conversion/ConversionTestHelper.cs`, `ConverterPipelineTests.cs`, `ConversionTableTests.cs`

**Interfaces:**
- Produces:
  - `internal enum ConversionAction { Transformed, Dropped, KeptAsExtension }`
  - `internal enum DowngradeStrategy { ReportAndDrop, ReportAndKeepAsExtension }`
  - `internal sealed record ConversionEntry(string? RecordXref, string TagPath, GedcomDiagnosticCode Code, string Message, ConversionAction Action)`
  - `internal sealed class ConversionReport { GedcomSpecVersion From; GedcomSpecVersion To; IReadOnlyList<ConversionEntry> Entries; IReadOnlyList<GedcomDiagnostic> Diagnostics; }`
  - `internal sealed record ConversionResult(GedcomDocument Document, ConversionReport Report)`
  - `internal static class GedcomVersionConverter { public static ConversionResult Convert(GedcomDocument document, GedcomSpecVersion target, DowngradeStrategy strategy = DowngradeStrategy.ReportAndDrop); }`
  - `internal delegate void ConversionRowAction(ConversionScope scope, GedcomStructure node)`; `internal sealed record ConversionRow(string Id, string SourceTypeId, GedcomSpecVersion Target, ConversionRowAction Apply)`; `ConversionTable.Rows` (`IReadOnlyList<ConversionRow>`), looked up by `(SourceTypeId, Target)`.
  - `ConversionScope`: the current record list (to add records), the node's parent, its record xref and tag path, `Report(GedcomDiagnosticCode code, ConversionAction action, params string[] safeArguments)`, `Remove()` (drop the node), `NewXref(char prefix)` (Ruling 8), `AddRecord(GedcomStructure record)`, `Strategy`.
  - Codes (public, `GedcomDiagnosticCode`), severities: `NotInTargetVersion = 5001` (Warning, Dropped), `KeptAsExtension = 5002` (Info), `RecordCreated = 5003` (Info), `IdentifierConverted = 5004` (Info), `ValueRewritten = 5005` (Info), `PhraseMerged = 5006` (Info), `TagRenamed = 5007` (Info), `ValueNotConvertible = 5008` (Warning, Dropped), `VoidPointerDropped = 5009` (Warning, Dropped).
  - Test helper: `ConversionTestHelper.Convert(string text, GedcomSpecVersion target, DowngradeStrategy strategy = default)` returns `(string Output, ConversionReport Report)`, where `Output` is the converted document written in the target version with LF endings.

- [ ] **Step 1: Write the failing tests** in `ConverterPipelineTests`:
  - `ConvertingToTheSameVersionReturnsAnEqualDocumentAndAnEmptyReport`: a 7.0 and a 5.5.1 spec fixture (`SpecFixture.Build`) each convert to their own version; `GedcomDocumentComparer.Compare` gives no differences; `Report.Entries` is empty; the result is a different `GedcomDocument` instance.
  - `ASeventyOnlyStructureIsDroppedAndReportedForFiveFiveOne`: 7.0 `0 @O1@ OBJE / 1 FILE a.jpg / 2 FORM image/jpeg` plus `1 OBJE @O1@ / 2 CROP / 3 TOP 1` under `@I1@`; to 5.5.1 the output has no `CROP`; one entry `(@I1@, "INDI.OBJE.CROP", NotInTargetVersion, Dropped)`.
  - `KeepAsExtensionRenamesTheLostStructureAndKeepsItsChildren`: the same input with `ReportAndKeepAsExtension`; the output has `2 _CROP` with `3 TOP 1`; one entry with `KeptAsExtension`; reading the output back gives a `GedcomExtension` on the link.
  - `TheHeaderVersionIsTheTargetVersion`: a 5.5.1 fixture to 7.0 gives `Header.Format.Version == "7.0"` and `SourceVersion == Gedcom70`; and back gives `"5.5.1"`.
  - `ReportMessagesHoldNoValues`: convert a fixture whose every value contains `Secretvalue`; no entry's `Message` or `TagPath` contains it.
  - In `ConversionTableTests`: `EveryRowHasACase` (the set of row ids equals the set of case ids) and the `[Theory] RowConvertsItsCase(string rowId)` over a `Cases` table of `(rowId, input text, target, expected output text, expected codes)`. Task 1 adds the case for its one row, `header-version` (`HEAD.GEDC.VERS` set to the target).
  - `KeptExtensionsGetNoSchemaEntry`: 5.5.1 `HEAD.FILE` kept as `_FILE` and written as 7.0: no `SCHMA` line for `_FILE`.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~Conversion"`; expect compile failures.
- [ ] **Step 3: Implement.**
  - `Convert`: if `target == document.SourceVersion`, still run the pipeline (it is the copy). Write with `GedcomDocumentWriter.WriteToString(document, new() { TargetVersion = source, LineEnding = Lf, MaxLineLength = 0 }, out var written)`; read the UTF-8 bytes with `GedcomDocumentReader.Read(stream, new() { MapModel = false })`; take each `ExtensionRecord.Structure` in order. Diagnostics of both steps except `HeaderValueRewritten` go into `Report.Diagnostics`.
  - Walk each record tree depth first. Each node's source type id comes from `MappingRegistry.Covers(parentTypeId, tag, sourceVersions, out rule)` (the root's parent type id is `""`, the `DocumentMap`); a node with no rule (an extension or unknown tag) is not walked into. Apply the row for `(typeId, target)` if any; a row may rename, rewrite, remove or add nodes.
  - `LossSweep` then walks the rewritten trees with the target version: a node whose tag does not start with `_` and has no rule (or the wrong pointer shape for `rule.Pointer`) is removed (`NotInTargetVersion`, Dropped) or renamed `_` plus tag (`KeptAsExtension`). Its subtree is not walked.
  - Map: `new GedcomModelMapper(result, new MapContext(target, bag, null))`, `MapRecord` each record with its index, `Complete()`; `result.SourceVersion = target`. Mapper diagnostics go into `Report.Diagnostics`.
- [ ] **Step 4: Run** the Conversion tests and the full suite; expect PASS.
- [ ] **Step 5: Commit** `feat: add the version converter pipeline, report and loss sweep`.

### Task 2: The writer converts

**Files:**
- Modify: `src/Gedcom.Vector/Writing/GedcomDocumentWriter.cs`, `GedcomWriteOptions.cs`, `GedcomWriteResult.cs`
- Test: `tests/Gedcom.Vector.Tests/Conversion/WriterConversionTests.cs`; update any test that expects `NotSupportedException`

**Interfaces:**
- Consumes: `GedcomVersionConverter.Convert` (Task 1).
- Produces: `GedcomWriteOptions.DowngradeStrategy` (`DowngradeStrategy`, default `ReportAndDrop`); `GedcomWriteResult(IReadOnlyList<GedcomDiagnostic> Diagnostics, ConversionReport? Conversion = null)`.

- [ ] **Step 1: Write the failing tests:**
  - `WritingInTheOtherVersionConvertsAndReturnsTheReport`: a 5.5.1 fixture written with `TargetVersion = Gedcom70`; the output reads back as 7.0 with no 3xxx diagnostics; `result.Conversion` is not null and `Conversion.To == Gedcom70`.
  - `WritingInTheSameVersionHasNoConversion`: `result.Conversion` is null, and the output equals the Plan 5 output byte for byte.
  - `ConvertingTwiceChangesNothing` (Review Focus 4): 5.5.1 fixture to 7.0, the result converted to 7.0 again: comparer equal, second report has no entries.
  - `TheStrategyOptionReachesTheConverter`: a 7.0 `CROP` written as 5.5.1 with `ReportAndKeepAsExtension` writes `_CROP`.
- [ ] **Step 2: Run;** expect failures (`NotSupportedException`).
- [ ] **Step 3: Implement:** replace the throw with `Convert(document, version, options.DowngradeStrategy)` and write the converted document; update the two XML doc comments and the `TargetVersion` doc.
- [ ] **Step 4: Run** the full suite; expect PASS. Controller: benchmarks (`-Label "Plan 5b Task 2"`).
- [ ] **Step 5: Commit** `feat: write a document in the other GEDCOM version through the converter`.

### Task 3: Header, submission and submitter rows

**Files:** Modify `ConversionTable.cs` (or a `HeaderRows.cs` beside it); create `LanguageTable.cs`. Test: cases in `ConversionTableTests`, plus `HeaderConversionTests.cs`.

**Interfaces:** Consumes the row API of Task 1. Produces `LanguageTable.TryToBcp47(string name, out string tag)` and `LanguageTable.TryTo551(string tag, out string name)`.

- [ ] **Step 1: Write the failing cases**, one per row id:
  - `head-char-551`: `HEAD.CHAR` (and `CHAR.VERS`) to 7.0 removed, reported `NotInTargetVersion` Dropped (the sweep does it; the case pins it).
  - `head-file-551`, `gedc-form-551`, `head-subn-551`, `record-subn-551`: removed for 7.0 and reported; with keep strategy `_FILE`, `_FORM`, `_SUBN`.
  - `head-lang` both directions: `1 LANG English` to `1 LANG en` and back, `ValueRewritten`; `1 LANG Klingon` to 7.0 dropped with `ValueNotConvertible`.
  - `subm-lang` both directions, same table.
  - `subm-missing-551` (Ruling 9): a 7.0 document with no `SUBM` to 5.5.1 gets `0 @U1@ SUBM / 1 NAME Unknown` and `HEAD.SUBM @U1@`, `RecordCreated`; with an existing `@U1@` record of another kind the new one is `@U2@`.
  - `schma-70`: `HEAD.SCHMA` to 5.5.1 dropped and reported.
  - In `HeaderConversionTests`: `ACodeBuiltDocumentConverts` (Review Focus 5): `new GedcomDocument { SourceVersion = Gedcom70 }` with one individual converts to 5.5.1 without exception, `HEAD.SUBM` points to the new submitter.
- [ ] **Step 2: Run;** expect failures.
- [ ] **Step 3: Implement** the rows and `LanguageTable` (every 5.5.1 `LANGUAGE_ID` name with its ISO 639 code; the lookup is case-insensitive on names, case-insensitive on the BCP 47 primary subtag only, so `en-GB` becomes `English`).
- [ ] **Step 4: Run** the full suite; expect PASS.
- [ ] **Step 5: Commit** `feat: convert header, submission and submitter structures between versions`.

### Task 4: Identifier rows

**Files:** Modify the table; test cases in `ConversionTableTests`.

- [ ] **Step 1: Write the failing cases:**
  - `afn-551`, `rfn-551`, `rin-551`: `1 AFN X` becomes `1 EXID X / 2 TYPE https://gedcom.io/terms/v7/AFN` (Ruling 5), `IdentifierConverted`. The same for `RFN`, `RIN`.
  - `exid-70`: `EXID` with one of those `TYPE`s becomes `AFN`/`RFN`/`RIN` for 5.5.1 (`IdentifierConverted`); any other `EXID` becomes `_EXID` with its `TYPE` child (`KeptAsExtension`, Ruling 4) whatever the strategy.
  - `uid-70`: `UID` becomes `_UID`, `KeptAsExtension`.
  - `refn` needs no row: pin with a case that `REFN` with `TYPE` is unchanged both ways and unreported.
  - Round trip: `AfnSurvivesAnUpgradeAndDowngrade` in `ConverterPipelineTests`.
- [ ] **Step 2 to 4:** run (fail), implement, run the suite (pass).
- [ ] **Step 5: Commit** `feat: convert AFN, RFN, RIN, EXID and UID between versions`.

### Task 5: Notes, sources and media rows

**Files:** Modify the table; test cases plus `RecordCreationTests.cs`.

- [ ] **Step 1: Write the failing cases:**
  - `record-note-551` / `record-snote-70`: `0 @N1@ NOTE text` with `CONT` lines becomes `0 @N1@ SNOTE text` and back, `TagRenamed`.
  - `note-pointer-551` / `snote-pointer-70`: `1 NOTE @N1@` becomes `1 SNOTE @N1@` and back (Review Focus 1: the converted document has no 3xxx diagnostic and the individual's note has `SharedNoteXref == "@N1@"`).
  - `inline-sour-551` (Ruling 6): `1 SOUR Parish register / 2 CONT page 2 / 2 TEXT Baptism of Ann / 2 QUAY 2` under `@I1@` becomes `1 SOUR @S1@ / 2 QUAY 2` plus `0 @S1@ SOUR / 1 TITL Parish register\npage 2 / 1 TEXT Baptism of Ann`, `RecordCreated` with the new xref in the message arguments.
  - `embedded-obje-551` (Ruling 7): `1 OBJE / 2 FILE a.jpg / 3 FORM jpg / 2 TITL Portrait` becomes `1 OBJE @O1@` plus `0 @O1@ OBJE / 1 FILE a.jpg / 2 FORM jpg / 2 TITL Portrait`, `RecordCreated`. The case checks the record shape only; Task 7 updates its expected output to `FORM image/jpeg` when it adds the format row.
  - `void-pointer-70` (Ruling 16): `1 FAMC @VOID@ / 2 PHRASE x` to 5.5.1 removed with its subtree, `VoidPointerDropped`; likewise `ASSO @VOID@`, `SOUR @VOID@`, `OBJE @VOID@`, `SNOTE @VOID@` through the same row registered for each pointer type id.
  - In `RecordCreationTests`: `NestedInlineFormsCreateEachRecordOnce` (Review Focus 2): an inline `SOUR` inside an inline `NOTE` inside a `BIRT`, with an existing `@S1@` record: the new source is `@S2@`, one `RecordCreated` per inline form, no xref collisions.
- [ ] **Step 2 to 4:** run (fail), implement, run the suite (pass).
- [ ] **Step 5: Commit** `feat: convert shared notes, inline sources, embedded media and void pointers`.

### Task 6: Individual rows: associations and name and place variants

**Files:** Modify the table; test cases.

- [ ] **Step 1: Write the failing cases:**
  - `rela-551`: `1 ASSO @I2@ / 2 RELA Godfather` becomes `2 ROLE OTHER / 3 PHRASE Godfather`, `TagRenamed`.
  - `role-70`: `2 ROLE GODP` becomes `2 RELA GODP`; `2 ROLE OTHER / 3 PHRASE Godfather` becomes `2 RELA Godfather`; `TagRenamed`. An `ASSO` `PHRASE` (on the pointer) is dropped by the sweep, reported.
  - `romn-551`, `fone-551` (Ruling 13): `2 ROMN Nihon / 3 TYPE romaji` becomes `2 TRAN Nihon / 3 LANG und-Latn`; `2 FONE x / 3 TYPE kana` becomes `3 LANG ja-Kana`; `hangul` `ko-Hang`; other `und`; each `TagRenamed` plus `ValueNotConvertible` for the lost `TYPE` text. Same rows for `g551-PLAC-ROMN` and `g551-PLAC-FONE`.
  - `name-tran-70`, `plac-tran-70`: `TRAN` with `LANG ja-Latn` becomes `ROMN` with `TYPE ja-Latn`; with `LANG ja-Kana`, `FONE` with `TYPE ja-Kana`.
- [ ] **Step 2 to 4:** run (fail), implement, run the suite (pass).
- [ ] **Step 5: Commit** `feat: convert associations and name and place variants between versions`.

### Task 7: Enumeration and media format rows

**Files:** Modify the table; create `EnumSpellingTable.cs`, `MediaTypeTable.cs`. Test cases.

- [ ] **Step 1: Write the failing cases** (Ruling 12), each `ValueRewritten` unless stated:
  - `name-type`: `2 TYPE aka` to `AKA` and back; `2 TYPE Stage name` to `2 TYPE OTHER / 3 PHRASE Stage name` (`PhraseMerged`) and back; 7.0 `PROFESSIONAL` to 5.5.1 `professional`.
  - `pedi`: `birth` to `BIRTH` and back; 7.0 `OTHER` to 5.5.1 dropped with `ValueNotConvertible`.
  - `medi` / `g551-form-type`: 5.5.1 `3 TYPE photo` under `FORM` becomes `3 MEDI PHOTO`; back; 7.0 `OTHER` dropped with `ValueNotConvertible`.
  - `form-551` and `form-70`: `jpg` to `image/jpeg`, `ole` to `application/x-ole`, `mp4` to `application/x-mp4`, `image/png` unchanged; back: `image/jpeg` to `jpg`, `application/x-mp4` to `mp4`, `image/png` unchanged and unreported.
  - `resn`: `confidential` to `CONFIDENTIAL` and back (7.0 lists keep their commas).
  - `even-role`: citation `EVEN.ROLE` `(Witness)` to `OTHER` with `PHRASE Witness` and back.
  - Update the `embedded-obje-551` case (Task 5) to expect `FORM image/jpeg`.
  - A value already in the target spelling is not reported.
- [ ] **Step 2 to 4:** run (fail), implement, run the suite (pass).
- [ ] **Step 5: Commit** `feat: convert enumeration spellings and media formats between versions`.

### Task 8: Date, time and age rows

**Files:** Create `src/Gedcom.Vector/Conversion/DateConversion.cs` (a formatter over `GedcomDate`'s parsed parts for each version); modify the table. Test: `DateConversionTests.cs` plus cases.

**Interfaces:** Produces `internal static class DateConversion { public static (string Value, string? Phrase, bool Lossy) ToVersion(GedcomDate date, GedcomSpecVersion target); }` and the same shape for `GedcomTime` and `GedcomAge`. Parse the source text exactly as `CommonMaps.MapDate` does for the source version.

- [ ] **Step 1: Write the failing tests** (Ruling 10 and 11), a `[Theory]` per direction with these rows (input `DATE`, input `PHRASE`, expected `DATE`, expected `PHRASE`, code):
  - 5.5.1 to 7.0: `INT 1 JAN 1900 (about then)` to `1 JAN 1900` + `about then` (5006); `(sometime)` to `` + `sometime` (5006); `@#DUNKNOWN@ 5 MAR 1900` to `` + `5 MAR 1900` (5006); `@#DJULIAN@ 12 MAR 1700` to `JULIAN 12 MAR 1700` (5005); `ABT @#DHEBREW@ 5 TSH 5600` to `ABT HEBREW 5 TSH 5600` (5005); `44 B.C.` to `44 BCE` (5005); `1 jan 1900` to `1 JAN 1900` (5005); `11 FEB 1699/00` to `11 FEB 1700` + `11 FEB 1699/00` (5005); `1 JAN 1900` unchanged and unreported; an unparsed `next Tuesday` to `` + `next Tuesday` (5005).
  - 7.0 to 5.5.1: `1 JAN 1900` + `New Year` to `INT 1 JAN 1900 (New Year)` (5006); `` + `unknown` to `(unknown)` (5006); `BET 1900 AND 1910` + `census` to `BET 1900 AND 1910`, phrase dropped (5008); `JULIAN 12 MAR 1700` to `@#DJULIAN@ 12 MAR 1700` (5005); `GREGORIAN 1 JAN 1900` to `1 JAN 1900` (5005); `44 BCE` to `44 B.C.` (5005); `_SHIRE 3 1420` to `(_SHIRE 3 1420)` (5005); `1900 _AE` (extension epoch) to `(1900 _AE)` (5005).
  - Time: 7.0 `10:30:00Z` to 5.5.1 `10:30:00` (5005, the UTC flag lost); `10:30` unchanged both ways.
  - Age: `CHILD` to `< 8y` + `Child`, `INFANT` to `< 1y` + `Infant`, `STILLBORN` to `0y` + `Stillborn` (5005); `<10y` to `< 10y` (5005); 7.0 `3w` to `21d`, `1y 2w 3d` to `1y 17d` (5005); `> 10y` + `PHRASE` to `> 10y`, phrase dropped (5008); empty `AGE` with only a `PHRASE` removed (5008).
- [ ] **Step 2 to 4:** run (fail), implement `DateConversion` and the rows for every type id that carries a date, time or age (`DATE`, `DATE-exact`, `NO-DATE`, `SDATE`, `TIME`, `AGE`, the `HUSB`/`WIFE` ages), run the suite (pass).
- [ ] **Step 5: Commit** `feat: convert dates, times and ages that the target version cannot hold`.

### Task 9: Completeness of the table and writer validation of code-built content

**Files:** Test `ConversionCompletenessTests.cs`; modify `src/Gedcom.Vector/Parsing/Mapping/StructureMap.cs` (`IsProbed`), the writer files and map write delegates named below; `GedcomDiagnosticCode.cs` and messages.

**Interfaces:** Produces `GedcomDiagnosticCode.ContentNotWritable = 4005` (Warning): content set in code that no rule of the target version can write as it stands.

- [ ] **Step 1: Write the failing tests:**
  - `EveryVersionOnlyStructureHasARowOrIsAPlainDrop`: for each direction, every `ChildRule` whose `Versions` is the source version only and that has no rule with the same tag under the same parent type id in the target version must have a row for its type id, or appear in an explicit `PlainDrops` list in the test (each entry a type id and the reason in a few words). The test fails listing the missing type ids.
  - Writer validation (roadmap, "Plan 5b validation candidates"), one test each, each expecting 4005 at the element's path and nothing silently lost: `AdoptedBy` without `FamilyXref`; `FamilyXref` on an event other than `BIRT`/`CHR`/`ADOP`; a status date without a status; a medium without a format and a `MediumPhrase` without a medium; a note with both `SharedNoteXref` and `Text`; a 7.0 `SNOTE` pointer with `MimeType`, `Language` or `Translations` (fix `StructureMap.IsProbed` so a member only the other version's rule writes under a shared tag is probed; expect 4002 for these, not 4005).
  - `APopulatedHeaderWinsOverAKeptHeadExtension`: a code-built populated `Header` with null `SourceOrder` plus an `ExtensionRecord` whose structure tag is `HEAD`: the model header is written and the extension `HEAD` is reported with 4002.
  - `ARepeatedHeadOrTrailerHasItsOwnCode`: new `RepeatedHeaderOrTrailer = 4006` (Warning) replaces 4002 for that case.
- [ ] **Step 2 to 4:** run (fail), implement, run the suite (pass). Controller: benchmarks (`-Label "Plan 5b Task 9"`), the writer rows must stay level.
- [ ] **Step 5: Commit** `feat: report code-built content the writer cannot write, and prove the conversion table complete`.

### Task 10: Cross-version round trip, benchmark and docs

**Files:** Test `tests/Gedcom.Vector.Tests/Conversion/CrossVersionRoundTripTests.cs`; modify `tests/Gedcom.Vector.Benchmarks/` (add `MeasureConvertingDocument`), `tools/Run-Benchmarks.ps1` (run-only row), `docs/release-notes/2.0.0.md`, `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`.

- [ ] **Step 1: Write the tests** (spec 7, test 3):
  - Helper `InlineCreatedRecords(GedcomDocument document, ConversionReport upgrade)`: for every `RecordCreated` entry of the upgrade whose record is referenced exactly once, turn that reference back into its inline form and remove the record (test-only normalisation, as spec 7 says).
  - `FiveFiveOneToSevenAndBackKeepsTheModel` over the 5.5.1 spec fixture variants and every 5.5.1 smoke-corpus file: convert to 7.0 (report R1), convert to 5.5.1 (report R2), normalise, compare with `GedcomDocumentComparer`. Every difference must belong to a record (comparer label xref) that has an entry in R1 or R2; the failure lists unexplained record labels and paths only.
  - `SevenToFiveFiveOneAndBackKeepsTheModel` likewise over the 7.0 fixtures and 7.0 smoke files.
  - `ConvertedOutputReadsBackWithoutErrors`: every converted output reads back with no Error-level diagnostic.
  - `PrivateCorpusConvertsBothWays` (`[SkippableFact]`, `GEDCOM_VECTOR_PRIVATE_CORPUS`): both directions, round trip as above; failures name `file #N`, xrefs and paths only. The controller runs it.
- [ ] **Step 2: Run;** fix any converter defect found with a test case for it.
- [ ] **Step 3: Benchmark:** `MeasureConvertingDocument` converts the benchmark document to the other version; run-only (no gate) in `Run-Benchmarks.ps1`. Controller runs `-Label "Plan 5b Task 10"`.
- [ ] **Step 4: Docs:** release notes gain the conversion section (report, strategy, codes 4005, 4006, 5001 to 5009, Rulings 4 to 16 in one line each); the roadmap marks 5b done and carries open items.
- [ ] **Step 5: Commit** `test: prove cross-version round trips and document version conversion`.
