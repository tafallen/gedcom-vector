# Changelog

All notable changes to Gedcom.Vector are recorded here. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/). The release notes of [2.3.0](docs/release-notes/2.3.0.md), [2.2.0](docs/release-notes/2.2.0.md), [2.1.0](docs/release-notes/2.1.0.md) and [2.0.0](docs/release-notes/2.0.0.md) have the detail.

## [2.3.0] - 2026-12-30

Changes since 2.2.0. Nothing was removed from the public API.

### Added

- `LdsOrdinance.StatusExtensions`: what stands under an ordinance's `STAT` besides its date, such as an extension tag (#2). See [The status of an ordinance](docs/release-notes/2.3.0.md#the-status-of-an-ordinance).

### Changed

- Reading a typical file is about 9% faster: a short path for plain lines, and a cheaper hash for tags and xrefs (#19). See [Faster reading](docs/release-notes/2.3.0.md#faster-reading).
- An ordinance's `STAT` with an extension under it, or with a date that `StatusDate` cannot hold, has its typed `Status`, and a valid date its `StatusDate` (#2). The whole `STAT` was in `Extensions` before, and `Status` was null, also after a conversion that made its date `_DATE`. Code that looked for such a `STAT` in `Extensions` finds what is under it in `StatusExtensions`. The diagnostics now name the structure under the `STAT`, and an extension tag there raises none. See [The status of an ordinance](docs/release-notes/2.3.0.md#the-status-of-an-ordinance).

### Fixed

- `GedcomTreeContext` skips a null in a list of records, such as `document.Individuals.Add(null!)`. Creating the context, `Refresh`, `UpdateIndividual`, `DeleteIndividual`, `UpdateFamily` and `DeleteFamily` threw `NullReferenceException`. A save still refuses such an entry and says where it is. See [Null records in the tree context](docs/release-notes/2.3.0.md#null-records-in-the-tree-context).

## [2.2.0] - 2026-12-28

Changes since 2.1.0. Nothing was removed from the public API.

### Added

- `GedcomImportOptions.EncodingName`: names the encoding of a file whose header declares the wrong one, such as Windows-1250 text under `ANSI` or `ANSEL` (#1). See [Naming the encoding of a file](docs/release-notes/2.2.0.md#naming-the-encoding-of-a-file).
- `GedcomTreeContext.GetSource`, `GetRepository`, `GetSharedNote`, `GetSubmitter`, and `AddSource`, `AddRepository`, `AddSharedNote`, `AddSubmitter`: find and add these records without `Refresh` (#23). See [Sources, repositories, notes and submitters](docs/release-notes/2.2.0.md#sources-repositories-notes-and-submitters).
- `GedcomTreeContext.DeleteSource`, `DeleteRepository`, `DeleteSharedNote`, `DeleteSubmitter`: remove the record and every link to it (#23). See [Sources, repositories, notes and submitters](docs/release-notes/2.2.0.md#sources-repositories-notes-and-submitters).
- `GedcomTreeContext.CountLinksTo`: the number of links to a record, to ask a user before a delete (#23). See [Sources, repositories, notes and submitters](docs/release-notes/2.2.0.md#sources-repositories-notes-and-submitters).
- `GedcomTreeContext.RemoveChild`: takes a child out of a family with the links in both directions, the reverse of `AddChild` (#24). See [Removing a child from a family](docs/release-notes/2.2.0.md#removing-a-child-from-a-family).

### Changed

- A save of a document with a null entry in a list throws `InvalidOperationException` with the list, the index and the record, where it threw `NullReferenceException` (#25). A null in `Individuals`, `Families`, `Sources`, `Repositories`, `Multimedia` or `Submitters`, which was left out without a word, now throws too. Lists of strings may still have them. See [Null entries in lists](docs/release-notes/2.2.0.md#null-entries-in-lists).
- `GedcomWriteOptions.MaxLineLength` defaults to 253, not 255: 5.5.1 counts the line end in its limit of 255 (#11). See [Smaller changes](docs/release-notes/2.2.0.md#smaller-changes).
- A conversion to 5.5.1 no longer writes structures at places where 5.5.1 does not allow them, such as a `MAP` under the place of an ordinance. They follow the `DowngradeStrategy` (#9). See [Conversion to 5.5.1](docs/release-notes/2.2.0.md#conversion-to-551).
- The messages of the diagnostics 2006 and 4005 say what happened to the data (#10, #11).

### Fixed

- `ParseAsync` reads a stream that does not report its length in larger pieces (#10).
- A write to a stream passes a large document on in pieces of at most 1 MB (#11).
- An xref with a space ends the line's xref only before what can be a tag, so words of a text are no longer taken for one (#14). See [Smaller changes](docs/release-notes/2.2.0.md#smaller-changes).
- A misplaced `TYPE` beside a `MEDI` in a 7.0 file is written as `_TYPE` in a conversion to 5.5.1, where the two tags mean the same (#14).

## [2.1.0] - 2026-12-25

Changes since 2.0.0. Nothing was removed from the public API.

### Added

- `GedcomImportOptions.ValueChecks` and `GedcomValueChecks` (`Full`, `OnAccess`, `None`): when the date, time and age checks run. `OnAccess` defers them to the first read of `GedcomDocument.Diagnostics`; `Full` is the 2.0.0 behaviour. See [Deferred value checks](docs/release-notes/2.1.0.md#deferred-value-checks).
- A gated benchmark of a read that also reads its diagnostics (`MeasureReadingWithDiagnostics`) and the stage row `ReadStageResolvedNoChecks`.
- `GedcomImportOptions.MaxDegreeOfParallelism`, opt-in (the default is 1, one thread): 0 reads a file of at least 3,000,000 bytes on all processors, n on at most n, with the same records, order and diagnostics as a single-threaded read. See [Parallel reading](docs/release-notes/2.1.0.md#parallel-reading).
- `GedcomTreeContext.NewXref<TRecord>()`: an xref for a new record that no record has and no pointer names (#4). See [Adding people](docs/release-notes/2.1.0.md#adding-people).
- `GedcomTreeContext.AddChild`: adds a child to a family with the links in both directions, and returns the `FAMC` link (#3). See [Adding people](docs/release-notes/2.1.0.md#adding-people).
- `GedcomTreeContext.AddMultimedia`: adds a multimedia record that queries see at once, without `Refresh`. See [Attaching photos and documents](docs/release-notes/2.1.0.md#attaching-photos-and-documents).
- `GedcomTreeContext.DeleteMultimedia`: removes a multimedia record and every link to it, on records, events and citations. See [Attaching photos and documents](docs/release-notes/2.1.0.md#attaching-photos-and-documents).
- `GedzipAdapter.CreateGedzipWithMedia`: writes a GEDZIP archive with the photos and documents the tree names, from folders (`GedzipMediaOptions.FromFolder`) or any other source, and reports each file (#5). See [Media files in GEDZIP archives](docs/release-notes/2.1.0.md#media-files-in-gedzip-archives).
- `GedzipAdapter.ExtractMedia`: unpacks those files into a folder, safely also for archives from someone else (#5). See [Media files in GEDZIP archives](docs/release-notes/2.1.0.md#media-files-in-gedzip-archives).

### Changed

- `GedcomImportOptions.ValueChecks` defaults to `OnAccess`: the date, time and age diagnostics are added when `GedcomDocument.Diagnostics` is first read, not during the read. Set `ValueChecks = GedcomValueChecks.Full` to restore the 2.0.0 behaviour. See [Deferred value checks](docs/release-notes/2.1.0.md#deferred-value-checks).
- A typed read shares repeated values (`PAGE`, `PLAC`, `SEX`, `GIVN`, `SURN`, `TYPE` and extension tags), so equal value texts may be one string instance: 6% less memory held and 5% less allocated on the benchmark file, with the small typed read 2.6% slower (kept by decision). See [Memory](docs/release-notes/2.1.0.md#memory).
- `GedcomTreeContext` remembers which families the links of an individual with many `FAMS` or `FAMC` links name: after changing those links directly, call `UpdateIndividual` or `Refresh` before the next edit through the context. See [Tree context fixes](docs/release-notes/2.1.0.md#tree-context-fixes).

### Fixed

- `GedcomTreeContext.UpdateFamily` no longer leaves `FAMS` and `FAMC` links on individuals who left a family that was edited in place and then indexed by `Refresh`, and adding many families to one person is linear (20,000 took 2.2 seconds, now about 30 ms).

## [2.0.0] - 2026-12-16

Changes since 1.3.2.

### Added

- A typed model of GEDCOM 5.5.1 and 7.0 (`Gedcom.Vector.Model`, `GedcomDocument`) that keeps every structure of a file, unmodelled ones as extensions. See [The typed model](docs/release-notes/2.0.0.md#the-typed-model).
- Dates, times and ages that keep their text and parse it into calendar-aware values, with sort ranges across the Gregorian, Julian, Hebrew and French Republican calendars. See [Dates, times and ages](docs/release-notes/2.0.0.md#dates-times-and-ages).
- Structured diagnostics with a code, a severity, a line and a tag path, never a value from the file, and `GedcomImportOptions.MaxDiagnostics`. See [Diagnostic codes](docs/release-notes/2.0.0.md#diagnostic-codes).
- Writing in either version with `GedcomWriteOptions`, and `GedcomVersionConverter`, whose report names every change and loss. See [Writing](docs/release-notes/2.0.0.md#writing) and [Conversion between 5.5.1 and 7.0](docs/release-notes/2.0.0.md#conversion-between-551-and-70).
- `GedcomStructure`, with an exact text round trip. See [Raw structures](docs/release-notes/2.0.0.md#raw-structures).
- `ParseAsync`, and `UpdateFamily`, `GetMultimedia` and `Refresh` on the context. See [Context, builder and GEDZIP](docs/release-notes/2.0.0.md#context-builder-and-gedzip).
- Native AOT and trimming compatibility. See [Behaviour changes in preview.1](docs/release-notes/2.0.0.md#behaviour-changes-in-preview1-plan-1).

### Changed

- Targets .NET 10 only. See [Breaking changes](docs/release-notes/2.0.0.md#breaking-changes).
- Reading, writing, `GedcomTreeContext`, `GedcomBuilder` and GEDZIP work on `GedcomDocument`; signatures and parameter names changed, and the main classes are sealed. See [Moving from 1.x to 2.0](docs/release-notes/2.0.0.md#moving-from-1x-to-20).
- What the same calls do: no error for a file that is not GEDCOM, the first of repeated names and events, CRLF line endings, a 7.0 builder by default, `gedcom.ged` in GEDZIP archives. See [Behaviour changes](docs/release-notes/2.0.0.md#behaviour-changes).
- Parsing and exporting take about three times as long as in 1.x, for the full model; 2.0.0 still parses faster than the other .NET GEDCOM libraries measured. See [Speed in 2.0.0](docs/release-notes/2.0.0.md#speed-in-200).

### Removed

- `GedcomParseResult`, `PersonRecord`, `FamilyRecord`, `EventRecord`, `MediaReferenceRecord`, `UnparsedRecord`, `PersonSex`, `FamTreeEventType`, `PersonBuilder`, `MediaBuilder` and `Utf8GedcomParser`; `GedcomStringPool` is internal. See [Moving from 1.x to 2.0](docs/release-notes/2.0.0.md#moving-from-1x-to-20).

### Fixed

- `AddGedcomImport` without logging ignored the configured options. See [Behaviour changes](docs/release-notes/2.0.0.md#behaviour-changes).
- A UTF-8 GEDCOM 7.0 file got a false encoding error, and a UTF-8 byte order mark hid the header. See [Behaviour changes in preview.1](docs/release-notes/2.0.0.md#behaviour-changes-in-preview1-plan-1).
- Encoding detection: short reads, bytes that are not valid UTF-8, UTF-16 without a byte order mark, `CHAR UNICODE`, and all of ANSEL. See [Encoding](docs/release-notes/2.0.0.md#encoding).
- `MaxFileSizeBytes` applies to the bytes read, also while a `.gdz` archive is unpacked. See [Behaviour changes](docs/release-notes/2.0.0.md#behaviour-changes).
- A folded 5.5.1 value that starts with `@#` fills its line to the limit. See [Writing](docs/release-notes/2.0.0.md#writing).

## [2.0.0-preview.1] - 2026-12-05

The first preview: the typed model, dates, diagnostics and `GedcomStructure` beside the 1.x API, on .NET 10. See [2.0.0-preview.1](docs/release-notes/2.0.0.md#200-preview1-2026-12-05-commit-1f9a0a9).

## 1.x

The 1.x releases (1.0.0 to 1.3.2) have no entries here; see the git tags `v1.0.0` to `v1.3.2` on [GitHub](https://github.com/tafallen/gedcom-vector/tags).

[2.3.0]: https://github.com/tafallen/gedcom-vector/compare/v2.2.0...v2.3.0
[2.2.0]: https://github.com/tafallen/gedcom-vector/compare/v2.1.0...v2.2.0
[2.1.0]: https://github.com/tafallen/gedcom-vector/compare/v2.0.0...v2.1.0
[2.0.0]: https://github.com/tafallen/gedcom-vector/compare/v2.0.0-preview.1...v2.0.0
[2.0.0-preview.1]: https://github.com/tafallen/gedcom-vector/releases/tag/v2.0.0-preview.1
