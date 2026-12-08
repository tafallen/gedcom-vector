# Gedcom.Vector 2.0 Plan 6b: Fixes Before 2.0.0 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Close the roadmap's "Before 2.0.0" items: no silent text loss, no silently undone edits, valid 7.0 output, no crash on deep input, and a public API that can grow without breaks.

**Architecture:** Each task changes one stage of the existing pipeline (decoder, mapper, writer, converter, API types). No new stage and no new dependency. An unedited file that decodes cleanly, and has none of the inputs named below, still writes the same bytes as at `9e28529`.

**Tech Stack:** .NET 10, C# latest, xUnit 2.9, BenchmarkDotNet 0.15.8, PowerShell 7.

**Spec:** `docs/superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md` (6.2 encoding, 6.3 `SourceOrder`, 6.5 writing, 6.6 conversion). Rulings 1, 2 and 4 below change it; Task 7 notes that in the spec. Roadmap: `2026-11-21-gv2-roadmap.md`, "Before 2.0.0".

## Global Constraints

- **Platform and analyzers:** `net10.0` only, `TreatWarningsAsErrors=true`. A warning is a bug, never suppressed.
- **AOT:** zero `IL2xxx`/`IL3xxx`. Library code uses no reflection, no `Enum.Parse`/`Enum.GetName`, no `Regex`.
- **Dependencies:** the existing `Microsoft.Extensions.*` 10.0.x packages only.
- **Public API:** changes go into `src/Gedcom.Vector/PublicAPI.Unshipped.txt`; `PublicAPI.Shipped.txt` is never edited.
- **Privacy:** diagnostics, report entries, logs, exceptions and test failure messages never contain payload values. They carry xrefs, tag paths, codes, line numbers and counts only.
- **Private corpus:** only the controller runs the private tests, locally. No name or path of a private file in the repo, a commit or a dispatch prompt.
- **Text and commits:** no em-dashes. Conventional prefixes. Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Before every commit:** `dotnet build` warning-free and `dotnet test` green. Test names are PascalCase without underscores.
- **Every new diagnostic code** gets a message, a severity, XML docs and a row wherever the existing codes are listed or counted.
- **Benchmarks:** the controller runs a same-session A/B against `9e28529` after Tasks 1, 3 and 5. Target: parse, export and convert rows within 3%, allocation within 1%.

## Review Focus

- A Windows-1252 file that declares UTF-8 (very common): the names read correctly, with one warning. Task 1.
- An 8-bit sequence split across two reads of the stream: decoded the same as in one read. Task 1.
- An event inserted between events of other kinds, then write and read: it stays where it was put. Task 3.
- `@i1@` and `@I1@` in one 5.5.1 file, converted to 7.0: two records, with every pointer at the right one. Task 4.
- A media record with a level-1 `FORM` and two files: nothing guessed, nothing lost. Task 2.

## Rulings made while writing this plan (for the user to check)

1. **Undecodable bytes are read as Windows-1252, with a warning.** When a file read as UTF-8 has bytes that are not valid UTF-8, those bytes become their Windows-1252 characters instead of U+FFFD, as that is what they nearly always are. Invalid UTF-16 and undefined ANSEL bytes still give U+FFFD. Any of these raises one `2007 UndecodableText` Warning per file, with the first line and the number of places. Cost if wrong: text in another code page shows wrong characters, where today it is destroyed.
2. **Encoding detection:**
   - UTF-16 without a byte order mark is recognised by its first two characters (`0` and a space).
   - `CHAR UNICODE` that is readable as 8-bit text means UTF-8.
   - `WINDOWS-1252`, `WINDOWS1252`, `CP1252` and `CP-1252` mean Windows-1252. `LATIN1` and `ISO8859-1` mean Latin-1.
   - `IBMPC`, `CP437`, `IBM DOS` and `MSDOS` mean code page 437, which shares its common accented letters with 850. Cost if wrong: some code page 850 letters are misread, without a diagnostic.
   - A declared `ANSI` or `ANSEL` is trusted even if the bytes happen to be valid UTF-8.
3. **Misplaced media values move to the file.** When an `OBJE` has exactly one `FILE`, a sibling `FORM` (and, in a record, a sibling `TITL`) fills the file's own missing value, with a `3016 MisplacedMediaValue` Info. This applies to records in both versions (1.x wrote this form in both) and to embedded links in 5.5.1. If there are several files, or the file has its own value, the sibling stays an extension as today. Cost if wrong: such a file is written back in the standard form, not as it was.
4. **List order wins within a list; `SourceOrder` places the list among its siblings.**
   - It applies to lists of elements. `Extensions` and `ExtensionRecords` keep sorting by `SourceOrder`.
   - Events and attributes built in code are written in list order, no longer grouped by kind.
   - The workaround documented in Plan 6 (numbering the list) keeps working.
   - Cost if wrong: an application that fills a list in random order and relies on `SourceOrder` to sort it must sort the list first. **Please check this one against the desktop app.**
5. **Conversion to 7.0 renames xrefs that 7.0 does not allow.** Upper case, then `_` for every character outside `A-Z`, `0-9` and `_`; a name already taken gets `_2`, `_3` and so on. Valid xrefs never change. Each rename gives a `5010 XrefRenamed` entry (Transformed) that names the new xref. A 7.0 document written with such an xref keeps it and raises a `4007 InvalidXref` Warning. Cost if wrong: software that tracks people by xref across a conversion must follow the report.
6. **Modelled nesting stops at level 100.** Deeper structures are kept whole as extensions, with one `3017 NestingTooDeep` Warning for each structure kept. Real files stay below level 15. Cost if wrong: no typed access below level 100.
7. **API shape.** `GedcomImportAdapter` and `GedcomExportWriter` become sealed. `GedcomWriteResult`, `ConversionResult` and `ConversionEntry` become sealed classes with get-only properties. `GedcomWriteResult` keeps a public constructor, so `IGedcomExportWriter` can be faked in tests; the other two get internal ones. `GedcomImportOptions` stays unsealed, as options classes usually are. The value types (`GedcomDate` and others) stay records, because their equality is useful. Cost if wrong: code that subclasses the two adapters must use the interfaces.

---

### Task 1: Encoding without silent loss

**Files:** Modify `src/Gedcom.Vector/GedcomEncodingDetector.cs`, `Parsing/GedcomTextReaderFactory.cs`, `Parsing/GedcomLineReader.cs`, `Parsing/GedcomDocumentReader.cs`, `Parsing/AnselDecoder.cs`, `Diagnostics/GedcomDiagnosticCode.cs`. Create `Parsing/CountingDecoderFallback.cs`. Tests beside the existing detector and reader tests.

**Interfaces:** Produces `GedcomDiagnosticCode.UndecodableText = 2007` (Warning, `Line` = first line affected, count in the message). `GedcomEncodingDetector.Detect(Stream)` keeps its signature.

- [ ] **Step 1: Write the failing tests:**
  - `WindowsTextDeclaredUtf8KeepsItsLetters`: bytes `E9` and `FC` in two names of a file declaring `UTF-8`; the values hold `é` and `ü`; one 2007 with the first line and count 2; no U+FFFD.
  - `UndecodableTextIsTheSameForEveryReadSize`: the same file through a stream that returns 1 byte per read gives an equal document.
  - `ValidUtf8RaisesNoEncodingDiagnostic`: multi-byte text with and without a byte order mark, across the 4 KB boundary.
  - `BrokenSurrogateAndUndefinedAnselByteAreReported`: U+FFFD and one 2007 for each file.
  - `CarriageReturnOnlyHeaderIsScanned`: CR-only files declaring `ANSEL` and `ANSI` decode their accents.
  - `UnicodeDeclaredInAnEightBitFileIsUtf8`, and `WriteToString` with `Encoding = Utf16`, saved as UTF-8, reads back with all its individuals.
  - `Utf16WithoutByteOrderMarkIsRead`: theory over LE and BE.
  - `CharacterSetNamesAreRecognised`: theory over every name in Ruling 2 and the existing ones, in mixed case.
  - A 7.0 file declaring any non-UTF-8 name still raises 2003.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** Replace the regex with a span scan of the 4 KB window that accepts CR, LF or CRLF. The decoder fallback maps invalid bytes through code page 1252 and counts calls. Work out the first line without slowing a clean read (for example, the line reader compares the fallback's count after each buffer fill, then locates the line only when it changed).
- [ ] **Step 4: Run the full suite. Commit** `fix: keep text that does not fit its declared encoding`.

### Task 2: Misplaced media titles and formats

**Files:** Modify `Parsing/Mapping/MultimediaMaps.cs`, `NoteCitationMediaMaps.cs`, `StructureMap.cs` or `MapContext.cs` if a hook is needed, `GedcomDiagnosticCode.cs`. Tests in `Mapping/`, `Conversion/` and `OneDotXRegressionTests.cs`.

**Interfaces:** Produces `GedcomDiagnosticCode.MisplacedMediaValue = 3016` (Info, at the sibling's line and path).

- [ ] **Step 1: Write the failing tests:**
  - `MediaRecordWrittenByOneDotXKeepsTitleAndFormat`: `0 @M1@ OBJE / 1 FORM jpg / 1 TITL Photo / 1 FILE a.jpg` in 5.5.1 and 7.0 gives `Files[0].Format == "jpg"`, `Files[0].Title == "Photo"`, no extension and two 3016. Also with `FILE` first.
  - `EmbeddedLinkTakesItsSiblingFormat`: 5.5.1 `1 OBJE / 2 FORM jpg / 2 FILE a.jpg / 2 TITL Photo` gives the file's format; `TITL` stays the link's title.
  - `SiblingIsKeptWhenAFileHasItsOwnValueOrThereAreSeveralFiles`: unchanged from today (extension and its diagnostic).
  - `MisplacedFormatWithSubstructuresKeepsThem`: `1 FORM jpg / 2 TYPE photo` gives the medium too, or is kept whole if it does not fit; nothing is lost.
  - `ConvertedMediaHasItsRequiredFormat`: both forms converted to 7.0 give `FILE` with `FORM image/jpeg`, and the result reads without diagnostics.
  - The line-accounting tests pass with the new inputs added.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement** Ruling 3. Update the tests that pin the old behaviour as accepted difference 2.
- [ ] **Step 4: Run the full suite. Commit** `feat: read media titles and formats placed beside the file`.

### Task 3: List order on write

**Files:** Modify `Writing/WriteScope.cs`, `WriteContext.cs`, `WriteQueue.cs`, `WriteItem.cs`, `Builder/IndividualBuilder.cs` (only if its numbering is no longer needed), and the XML docs that describe the old limit (`GedcomElement.SourceOrder`, `Names`, `Events`, `Children`, `UpdateFamily`, `Write`). Tests: `Writing/ListOrderTests.cs`.

**Interfaces:** No public signature changes. The order of a parent's queued children becomes:
1. An element without a `SourceOrder` that comes before an ordered element of its own list takes that element's order. Others without one stay after all ordered children.
2. Sort as today.
3. For each list, the places its elements hold after the sort are filled again in list order.

Nothing on the document is changed by a write.

- [ ] **Step 1: Write the failing tests:**
  - `ReversedChildrenAreWrittenReversed` and `ReorderedIndividualsAreWrittenInListOrder`.
  - `ANameInsertedFirstStaysFirst`: also, it is written directly before the old first name.
  - `AnEventInsertedBetweenOtherKindsStaysThere`: a new `EVEN` between `BIRT` and `DEAT`.
  - `EventsBuiltInCodeAreWrittenInListOrder`: death, census, birth, with no `SourceOrder`.
  - `ANumberedListStillWritesInThatOrder`: the Plan 6 workaround.
  - `AppendedElementsComeLast`, and extensions between list elements keep their places when nothing was edited.
  - Each of the first four also through conversion to 7.0 and a re-read.
  - `UneditedFilesWriteTheSameBytes`: for every spec fixture and smoke corpus file, the output equals the output with the list pass switched off (internal test switch), or a stored hash taken at `9e28529`.
  - `ListOrderUsesNoExtraAllocationForUneditedFiles`: the existing writer allocation budget is unchanged.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** Pay only for lists that need it: a list whose `SourceOrder` values all exist and rise is skipped. One list can be written by many rules (events, one rule per kind), so check each list once per parent, not once per rule, and keep the work linear.
- [ ] **Step 4: Run the full suite. Commit** `feat: write list elements in list order`.

### Task 4: Valid xrefs in 7.0

**Files:** Create `Conversion/XrefRows.cs`. Modify `Conversion/GedcomVersionConverter.cs`, `Writing/WriteContext.cs`, `Builder/GedcomBuilder.cs` (share its 7.0 xref check), `GedcomDiagnosticCode.cs`. Tests in `Conversion/` and `Writing/`.

**Interfaces:** Produces `InvalidXref = 4007` (Warning) and `XrefRenamed = 5010` (entry `Action` Transformed, `RecordXref` the old xref, the new one in the message through `DiagnosticArguments.SafeXref`).

- [ ] **Step 1: Write the failing tests:**
  - `LowerCaseAndHyphenatedXrefsAreRenamed`: `@i-1@` becomes `@I_1@`, with every pointer to it, also inside extensions; one 5010 per record.
  - `XrefsThatDifferOnlyInCaseStayApart`: `@I1@` keeps its name and `@i1@` becomes `@I1_2@`; each family points at the right person. Also when `@I1_2@` is already taken.
  - `ARecordNamedVoidIsRenamed`: a 5.5.1 record `@VOID@` and its pointers.
  - `ADanglingPointerIsMadeValidToo`: it must not end up pointing at an existing record.
  - `DuplicateXrefsStayDuplicates`, `ValidXrefsNeverChange`, and text that only looks like an xref is left alone.
  - `RenamesAreTheSameOnEveryRun`, and renaming 100,000 xrefs that all collide stays linear (assert on a probe counter, not on time).
  - `AnInvalidXrefInA70DocumentIsReported`: 4007, text unchanged.
  - A GEDZIP created from such a 5.5.1 document has only valid xrefs.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement** Ruling 5 on the raw records, before the mapping, only when converting 5.5.1 to 7.0.
- [ ] **Step 4: Run the full suite. Commit** `fix: rename xrefs that GEDCOM 7.0 does not allow`.

### Task 5: Deep and damaged input

**Files:** Modify `Parsing/Mapping/MapContext.cs`, `Conversion/GedcomVersionConverter.cs`, `Conversion/LossSweep.cs`, `Parsing/GedcomStructureReader.cs`, `Writing/GedcomLineWriter.cs` (only if the cause lies there), `GedcomDiagnosticCode.cs`. Tests in `Parsing/`, `Mapping/` and `Conversion/`.

**Interfaces:** Produces `NestingTooDeep = 3017` (Warning) and an internal constant for the limit, 100, shared by mapper and converter.

- [ ] **Step 1: Write the failing tests:**
  - `DeepNestingRunsOnASmallStack`: on a thread with 256 KB of stack, parse, write, convert both ways and re-read a file with `SOUR`/`NOTE` nested to level 999. Develop it in a child process or with a smaller depth first, since a stack overflow ends the test run.
  - `StructuresBelowLevelOneHundredAreKept`: level 100 is mapped, level 101 is an extension with one 3017, and the round trip keeps every line.
  - `LevelLessLinesAtTheDeepestLevelCanBeWritten`: the file from the final review (level-less lines below level 999) parses, writes and reads back with all its text.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement** Ruling 6. First reproduce the level-less failure and find which structure ends up above level 999; keep that text at the deepest legal level.
- [ ] **Step 4: Run the full suite. Commit** `fix: read deeply nested files on small stacks` and `fix: keep level-less lines writable`.

### Task 6: API shape, builder and context

**Files:** Modify `GedcomImportAdapter.cs`, `GedcomExportWriter.cs`, `Writing/GedcomWriteResult.cs`, `Conversion/ConversionReport.cs`, `Builder/*.cs`, `GedcomTreeContext.cs`, `Writing/GedcomDocumentWriter.cs`, `PublicAPI.Unshipped.txt`.

**Interfaces:** Produces:
- `public sealed class GedcomImportAdapter`, `public sealed class GedcomExportWriter`;
- `public GedcomWriteResult(IReadOnlyList<GedcomDiagnostic> diagnostics, ConversionReport? conversion = null)`, with get-only `Diagnostics` and `Conversion`;
- `ConversionResult` (`Document`, `Report`) and `ConversionEntry` (`RecordXref`, `TagPath`, `Code`, `Message`, `Action`), sealed classes with internal constructors;
- `WithChild(string?)` and `LinkTo(string?)`.

- [ ] **Step 1: Write the failing tests:**
  - `AdaptersAndResultsAreSealedClasses` (reflection).
  - `VoidMembersAreRefusedInA551Build`: `@VOID@` as husband, wife or child throws `ArgumentException`; a 7.0 build still accepts it.
  - `SurnameSlashesAreRemoved`: `/Smith/` gives `NAME John /Smith/` and `SURN Smith`.
  - `FormatsAndDatesAreTrimmed`.
  - `AnUndefinedSourceVersionThrows`: `Write` and `Convert` throw `ArgumentException` for `(GedcomSpecVersion)99`, before any output.
  - `AReaddedIndividualHasNoOldLinks`: delete, then add the same object; no `FAMS` or `FAMC` to a family that does not name it. Links to families outside the index stay.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement** Ruling 7 and the rest. `DeleteIndividual` removes the record's links to the families it was indexed in.
- [ ] **Step 4: Run the full suite. Commit** the API shape, the builder and the context changes separately.

### Task 7: Docs and close-out

**Files:** `README.md`, `docs/release-notes/2.0.0.md`, `docs/architecture.md`, the roadmap, the spec, `tests/Gedcom.Vector.AotSmoke`, `tools/` (its script, if new inputs need it).

- [ ] **Step 1:** README: the encoding table, the list-order note in section 2 (the limit is gone), media and xref changes. Samples stay in step with their tests.
- [ ] **Step 2:** Release notes: a "Plan 6b" part, with accepted input difference 2 removed, the list-order warning replaced, and the new codes 2007, 3016, 3017, 4007 and 5010.
- [ ] **Step 3:** Spec: one-line notes at 6.2 and 6.3 pointing to Rulings 1, 2 and 4. Roadmap: remove the finished "Before 2.0.0" items, mark 6b done and awaiting merge.
- [ ] **Step 4:** AOT smoke: add a Windows-1252 file declaring UTF-8, a code page 437 file and a conversion that renames an xref. JIT and AOT output match.
- [ ] **Step 5:** Run the full suite and the AOT check. **Commit** `docs: describe the Plan 6b changes` and `test: cover encodings and renamed xrefs in the AOT smoke app`.

After Task 7 the controller runs the private tests, the final A/B and the whole-branch review.
