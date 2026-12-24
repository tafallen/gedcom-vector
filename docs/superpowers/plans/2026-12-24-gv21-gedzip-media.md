# GEDZIP Media Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add `GedzipAdapter.CreateGedzipWithMedia` and `GedzipAdapter.ExtractMedia`, so that a saved GEDZIP holds the files of the tree and can be unpacked safely.

**Architecture:** An internal `GedzipPath` decides what a payload means, whether a name can stand in an archive, and what a file is called otherwise. Packing converts to 7.0 first, gives every file its name, copies the files into the archive, then writes `gedcom.ged` from a shallow copy of the document whose changed multimedia records are copies too. Unpacking goes from the document's payloads to the entries, never the other way round.

**Tech Stack:** .NET 10, C# 14, `System.IO.Compression`, xUnit, PublicAPI analyzers.

**Spec:** `docs/superpowers/specs/2026-12-24-gv21-gedzip-media-design.md`

## Global Constraints

- Work in the worktree `C:\repos\gedcom-vector-gedzip` on the branch `feature/gedzip-media`. Do not push.
- Release build with 0 warnings and the full test suite passing before every commit.
- Conventional commits, ending with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.
- No reflection in `src`. `CreateGedzip` and `ParseGedzip` keep their output and signatures.
- No path or entry name in an exception message of the library's own, or in a log.
- Every public member has XML docs and a line in `PublicAPI.Unshipped.txt`.
- Tests use temporary folders of their own and run on Windows and Linux.
- Never put the path or the content of a private file in the repository.

## Review Focus

1. A 7.0 document built in code has `Path = @"C:\Pictures\gran 1.jpg"`, which is not a URL: it is packed like a `file:` URL, not taken for a relative name (Task 1, `LocalPathReadsWhatPeopleWrite`).
2. Two records name the same file: one entry when packing, and both items say `Extracted` when unpacking, not `AlreadyExists` for the second (Tasks 2 and 4).
3. A file that is not found keeps a path such as `media/gran.jpg`, and another file would be renamed to that name: it gets a number, so that the first path never shows the wrong photo (Task 2, `ARenamedFileNeverTakesAPathInUse`).
4. A file is a folder's name in another path (`media/a` and `media/a/b.jpg`): the unpack reports one of them and goes on (Task 4, `AFileInTheWayOfAFolderIsReported`).
5. A save of the document after packing, to `.ged`, still has the original paths (Task 2, `PackingDoesNotChangeTheDocument`).

---

### Task 1: What a path means

**Files:**
- Create: `src/Gedcom.Vector/Gedzip/GedzipPath.cs`
- Modify: `src/Gedcom.Vector/Conversion/FilePathConversion.cs` (only to make what `GedzipPath` needs internal)
- Test: `tests/Gedcom.Vector.Tests/Gedzip/GedzipPathTests.cs`

**Interfaces:**
- Consumes: `FilePathConversion.To70`, `To551` and its private `AbsoluteTo70`, `AddressStart`, `Unescape`.
- Produces (all `internal static` on `GedzipPath`):
  - `string? LocalPath(string? payload, GedcomSpecVersion version)`: the plain local path, or null for an address with another scheme, an empty payload, or a `file:` URL that is no path (one with a fragment)
  - `bool IsEntryName(string path)`: whether it can be an entry's name and a file on every system
  - `string NewName(string path, HashSet<string> taken)`: a name under `media/`, added to `taken`, whose comparer is `OrdinalIgnoreCase`
  - `string ToPayload(string entryName)`

- [ ] **Step 1: Write the failing tests**

`LocalPathReadsWhatPeopleWrite`, a theory:

| Payload | Version | Result |
|---|---|---|
| `media/gran%201.jpg` | 7.0 | `media/gran 1.jpg` |
| `media/gran 1.jpg` | 7.0 | `media/gran 1.jpg` |
| `media\gran.jpg` | 7.0 and 5.5.1 | `media/gran.jpg` |
| `media/100%25.jpg` | 7.0 | `media/100%.jpg` |
| `media/100%25.jpg` | 5.5.1 | `media/100%25.jpg` |
| `./media/gran.jpg` | 7.0 | `media/gran.jpg` |
| `C:\Pictures\gran 1.jpg` | 7.0 and 5.5.1 | the same |
| `file:///C:/Pictures/gran%201.jpg` | 7.0 | `C:\Pictures\gran 1.jpg` |
| `file:///home/me/gran.jpg` | 7.0 | `/home/me/gran.jpg` |
| `file://server/share/gran.jpg` | 7.0 | `\\server\share\gran.jpg` |
| `https://example.com/gran.jpg`, `ftp://example.com/a`, `data:,x`, empty, null | both | null |

`IsEntryNameAcceptsPlainRelativePaths`: `media/gran 1.jpg`, `gran.jpg`, `media/Größe.jpg`, `a/b/c.d.jpg`.

`IsEntryNameRefusesTheRest`: empty, `/a`, `../a`, `a/../b`, `./a`, `a//b`, `a/`, `a\b`, `C:/a`, `a:b`, `a?b`, `a*b`, `a|b`, `a<b`, `a>b`, `a"b`, a control character, `CON`, `media/con.jpg`, `LPT1`, `COM9.txt`, `NUL`, `a.`, `a `, `media./a`, a segment of more than 255 UTF-8 bytes, `gedcom.ged`, `GEDCOM.GED`, `MANIFEST.MF`, `META-INF/a`.

`NewNameUsesTheFileName`: `C:\Pictures\gran.jpg` gives `media/gran.jpg`; `/home/me/gran.jpg` the same; with that taken, `media/gran-2.jpg`, then `media/gran-3.jpg`; `GRAN.JPG` counts as taken; `/x/a:b?.jpg` gives `media/a_b_.jpg`; `/x/CON.jpg` gives `media/_CON.jpg`; `../..` gives `media/file`; a name of 300 characters is shortened and keeps its extension.

`EveryNewNameIsAnEntryNameAndComesBack`: for each path of all the tables above, and `/x/a%2Fb.jpg`, `NewName` passes `IsEntryName`, and `LocalPath(ToPayload(name), 7.0)` is the name.

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedzipPathTests`
Expected: the build fails because `GedzipPath` does not exist.

- [ ] **Step 3: Implement `GedzipPath`**

A 7.0 payload that is absolute in any form, or that has a backslash, goes through `To70` first; any other 7.0 payload is taken as the URL it is. A 5.5.1 payload always goes through `To70`. `To551` then gives the plain path; a leading `./` goes. In `NewName`, a `%` becomes `_` when the name would not come back from its payload.

- [ ] **Step 4: Run the tests, then the whole suite**

Expected: PASS, 0 warnings.

- [ ] **Step 5: Commit** `feat: add the path rules of GEDZIP media`

---

### Task 2: `CreateGedzipWithMedia`

**Files:**
- Create in `src/Gedcom.Vector/Gedzip/`: `GedzipMediaOptions.cs`, `GedzipMediaItem.cs`, `GedzipMediaStatus.cs`, `GedzipWriteResult.cs`, `GedzipMediaPacker.cs` (internal)
- Modify: `GedzipAdapter.cs`, `Model/GedcomDocument.cs`, `Model/Records/MultimediaRecord.cs`, `Model/Structures/MultimediaFile.cs`, `Model/Structures/MultimediaFileTranslation.cs`, `PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/Gedzip/GedzipPackingTests.cs`

**Interfaces:**
- Consumes: `GedzipPath` of Task 1; `GedcomVersionConverter.Convert`.
- Produces:

```csharp
public static GedzipWriteResult CreateGedzipWithMedia(
    GedcomDocument document, IGedcomExportWriter exportWriter, Stream outputStream,
    GedzipMediaOptions media, DowngradeStrategy strategy = DowngradeStrategy.ReportAndDrop);

public sealed class GedzipMediaOptions { public required Func<string, Stream?> Open { get; init; } }

public sealed class GedzipWriteResult   // internal constructor
{
    public GedcomWriteResult Write { get; }
    public IReadOnlyList<GedzipMediaItem> Media { get; }
}

public sealed class GedzipMediaItem     // internal constructor
{
    public string? RecordXref { get; }
    public string Path { get; }         // what Open got: the plain local path
    public string? EntryName { get; }   // null when the file is not in the archive
    public GedzipMediaStatus Status { get; }
}

public enum GedzipMediaStatus { Packed, Renamed, NotFound, Extracted, AlreadyExists, NameNotAllowed, LimitExceeded }
```

  - internal, with `MemberwiseClone`, so that no member can be forgotten: `GedcomDocument.WithMultimedia(List<MultimediaRecord>)`, which drops the diagnostics and the deferred checks of the copy, `MultimediaRecord.WithFiles(List<MultimediaFile>)`, `MultimediaFile.With(string? path, List<MultimediaFileTranslation>? translations)`, `MultimediaFileTranslation.WithPath(string?)`

- [ ] **Step 1: Write the failing tests**

`Open` is a dictionary lookup in these tests.

| Test | Asserts |
|---|---|
| `PacksAFileUnderItsPath` | `media/gran%201.jpg` in 7.0: the entry `media/gran 1.jpg` has the bytes, the payload is the same, the status is `Packed` |
| `RenamesAFileThatAnArchiveCannotHold` | theory: `C:\Pictures\gran.jpg`, `file:///home/me/gran.jpg`, `../gran.jpg`, `gedcom.ged`: the entry is under `media/`, `gedcom.ged` names it, the status is `Renamed`, and `Path` is what `Open` got |
| `EscapesAPayloadThatIsNoUrl` | `media/gran 1.jpg` in 7.0: status `Packed`, and the archive's payload is `media/gran%201.jpg` |
| `PacksEmbeddedFilesOf551` | a 5.5.1 `OBJE` with a `FILE` under `INDI`: packed, and `Write.Conversion` is the conversion report |
| `PacksTranslations` | the `TRAN` of a `FILE` is packed and renamed like a file |
| `LeavesWebLinksAlone` | an `https` file: `Open` is not called, there is no item, the payload stays |
| `ReportsAFileThatIsNotFound` | `Open` gives null: `NotFound`, no entry name, no entry, the payload stays |
| `OneFileOfTwoRecordsIsPackedOnce` | one entry, `Open` called once, two items |
| `TwoFilesWithOneNameBothArrive` | from two folders: `media/gran.jpg` and `media/gran-2.jpg`, each with its own bytes |
| `PathsThatDifferOnlyInCaseGetTwoNames` | `media/a.jpg` and `media/A.jpg`: the second is `Renamed` |
| `ARenamedFileNeverTakesAPathInUse` | first record `C:\x\gran.jpg`, second `media/gran.jpg`, not found: the first is `media/gran-2.jpg` |
| `PackingDoesNotChangeTheDocument` | the document written to 7.0 and 5.5.1 text before and after is the same, and its `Multimedia` holds the same objects |
| `EveryLocalPayloadNamesAnEntry` | the archive of a document with all the forms above, read again: each local path is an entry |
| `TheStreamsAreDisposed` | every stream from `Open`, also when a later `Open` throws; the exception passes through and `outputStream` stays open |
| `PackingIsDeterministic` | two calls give the same bytes; entry times are 1980-01-01 |
| `JpegIsStoredAndTextIsCompressed` | compressed length equals length for `.jpg`, and is smaller for a repetitive `.txt` |
| `PacksToANonSeekableStream` | the archive opens and holds the file |
| `NullEntriesDoNotThrow` | null records, files, translations and paths |
| `WithoutMediaTheGedcomGedIsThatOfCreateGedzip` | the bytes of `gedcom.ged` are equal, for 5.5.1 and 7.0 |
| `NullArgumentsThrow` | `ArgumentNullException` with each parameter name, and for a null `Open` |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedzipPackingTests`
Expected: the build fails because the types do not exist.

- [ ] **Step 3: Implement it**

Check the arguments and the strategy, and convert a 5.5.1 document, before the archive exists. Then:

1. Collect every `FILE` and `TRAN` of the multimedia records with a `LocalPath`, in document order. Equal local paths (ordinal) are one file.
2. Reserve the names of all files for which `IsEntryName` holds and whose name is not taken. Then give each of the others a `NewName`, in document order.
3. For each file, call `Open` and copy the stream into its entry.
4. Write `gedcom.ged` last, from the document or, when a found file has another payload now, from `WithMultimedia` with copies of the records that change.

Stored without compression: `.jpg .jpeg .png .gif .webp .heic .avif .mp3 .m4a .aac .ogg .flac .mp4 .m4v .mov .webm .zip .docx .xlsx .pptx`. The writer gets a document that is 7.0 already, so the conversion report goes into the `GedcomWriteResult` here. The XML docs say that a save that throws can leave part of an archive, that the items hold personal data, and that an `Open` for documents from strangers must not open just any path.

- [ ] **Step 4: Run the tests, then the whole suite**

Expected: PASS, 0 warnings.

- [ ] **Step 5: Commit** `feat: pack media files into GEDZIP archives`

---

### Task 3: `GedzipMediaOptions.FromFolder`

**Files:**
- Modify: `src/Gedcom.Vector/Gedzip/GedzipMediaOptions.cs`, `PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/Gedzip/GedzipFolderTests.cs`

**Interfaces:**
- Produces: `public static GedzipMediaOptions FromFolder(string folder, params string[] otherFolders)`

- [ ] **Step 1: Write the failing tests**

| Test | Asserts |
|---|---|
| `OpensARelativePathInTheFirstFolder` | also in a subfolder; a file that is only in the second folder by relative path is null |
| `OpensAFullPathInsideAnyFolder` | in the first and in another folder |
| `OpensNothingOutsideTheFolders` | theory: `../secret.txt`, `a/../../secret.txt`, the full path of a file beside the folder, a file in `media-private` when the folder is `media`: null, though each file exists |
| `DoesNotTouchAServer` | `\\server.invalid\share\x` gives null |
| `AMissingFileOrAFolderIsNull` | no exception |
| `AFolderWithATrailingSeparatorWorks` | the same results |
| `FromFolderChecksItsArguments` | `ArgumentNullException` for null, `ArgumentException` for an empty folder and for a null or empty other folder |
| `PacksFromAFolder` | through `CreateGedzipWithMedia`: a file inside is packed, a file outside is `NotFound` |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedzipFolderTests`
Expected: the build fails because `FromFolder` does not exist.

- [ ] **Step 3: Implement it**

The folders become full paths when it is called. A path is made full against the first folder, then must start with a folder and a separator (`OrdinalIgnoreCase` on Windows, `Ordinal` elsewhere) before any `File` call. A path that `Path.GetFullPath` rejects is null. The docs say that links inside a folder are followed.

- [ ] **Step 4: Run the tests, then the whole suite**

Expected: PASS, 0 warnings.

- [ ] **Step 5: Commit** `feat: add a safe folder source for GEDZIP media`

---

### Task 4: `ExtractMedia`

**Files:**
- Create in `src/Gedcom.Vector/Gedzip/`: `GedzipExtractOptions.cs`, `GedzipExtractResult.cs`, `GedzipMediaExtractor.cs` (internal)
- Modify: `GedzipAdapter.cs`, `PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/Gedzip/GedzipExtractTests.cs`

**Interfaces:**
- Consumes: `GedzipPath`, `GedzipMediaItem`, `GedzipMediaStatus`.
- Produces:

```csharp
public static GedzipExtractResult ExtractMedia(
    Stream gedzipStream, GedcomDocument document, string targetFolder, GedzipExtractOptions? options = null);

public sealed class GedzipExtractOptions
{
    public long MaxFileBytes { get; init; } = 1L << 30;
    public long MaxTotalBytes { get; init; } = 4L << 30;
    public int MaxFiles { get; init; } = 10_000;
}

public sealed class GedzipExtractResult { public IReadOnlyList<GedzipMediaItem> Media { get; } }   // internal constructor
```

- [ ] **Step 1: Write the failing tests**

| Test | Asserts |
|---|---|
| `WritesTheFilesTheDocumentNames` | bytes and subfolders are right, `Extracted`; an entry that nothing names, and `gedcom.ged`, are not written |
| `PackedFilesComeBack` | the document of `EveryLocalPayloadNamesAnEntry` packed, parsed and extracted: every file has its bytes at its path under the folder |
| `OneFileOfTwoRecordsIsWrittenOnce` | two items, both `Extracted` |
| `NeverWritesOutsideTheFolder` | theory: `../x`, `a/../../x`, `/x`, `C:\x`, `file:///x`, `a:b`, `CON`, each both as payload and as entry name: `NameNotAllowed`, and nothing is written anywhere in the folder or its parent |
| `NeverReplacesAFile` | the file keeps its content, `AlreadyExists` |
| `AFileInTheWayOfAFolderIsReported` | `media/a` and `media/a/b.jpg`: one `Extracted`, one `AlreadyExists`, no exception |
| `ReportsAFileThatIsNotInTheArchive` | `NotFound` |
| `FindsAnEntryInAnotherCase` | `media/Gran.jpg` for the payload `media/gran.jpg`; the exact name wins when both are there |
| `StopsAtTheLimits` | each of the three limits: `LimitExceeded`, no partial file is left, and smaller files after it are still written while the total allows |
| `CountsTheBytesUnpacked` | an entry that declares less than it holds never writes more than the limit |
| `WebLinksHaveNoItem` | |
| `CreatesTheFolder` | the target does not exist before; it is not created when there is nothing to write |
| `ACorruptArchiveThrows` | `InvalidDataException`; the stream stays open |
| `ExtractChecksItsArguments` | `ArgumentNullException`, `ArgumentException` for an empty folder, `ArgumentOutOfRangeException` for a negative limit |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter GedzipExtractTests`
Expected: the build fails because `ExtractMedia` does not exist.

- [ ] **Step 3: Implement it**

Only names that pass `IsEntryName` reach the disk. A file is created with `FileMode.CreateNew`, and one that is not finished, for any reason, is deleted again before the item is reported or the exception leaves. `MaxTotalBytes` counts only files that stay. The docs say that the default limits are for trees of one's own and should be lower for uploads, that links already in the target folder are followed, and that only multimedia records are looked at, because a GEDZIP is always 7.0.

- [ ] **Step 4: Run the tests, then the whole suite**

Expected: PASS, 0 warnings.

- [ ] **Step 5: Commit** `feat: unpack media files from GEDZIP archives`

---

### Task 5: Documentation and the AOT self check

**Files:**
- Modify: `README.md`, `docs/architecture.md` (GEDZIP), `CHANGELOG.md`, `docs/release-notes/2.1.0.md`, the class summary of `GedzipAdapter`, `tests/Gedcom.Vector.Tests/ReadmeSamples/Gedzip.cs`, `tests/Gedcom.Vector.Tests/ReadmeSamplesTests.cs`, `tests/Gedcom.Vector.AotSmoke/Program.cs`

- [ ] **Step 1:** Extend the README sample and its test: pack with `FromFolder`, list what was not found, unpack with `ExtractMedia`. Run `dotnet test tests/Gedcom.Vector.Tests -c Release --filter ReadmeSamplesTests`. Expected: PASS.
- [ ] **Step 2:** Add a self check to the smoke app, beside `AddsPeople`: pack two files from memory, one of them renamed, parse, extract to a temporary folder, compare the bytes, delete the folder. It prints only `ok` or `failed`.
- [ ] **Step 3:** Update the documents. They say: `CreateGedzip` still packs no media; what is renamed and when; a missing file keeps its path, which can show a folder name; save to a new file, then rename it; the limits, and lower ones for uploads.
- [ ] **Step 4:** Run the Release build, the full suite and `pwsh tools/Compare-AotJit.ps1 -Rid win-x64`. Expected: 0 warnings, all pass, exit 0 with no IL warnings.
- [ ] **Step 5: Commit** `docs: describe packing and unpacking GEDZIP media`
