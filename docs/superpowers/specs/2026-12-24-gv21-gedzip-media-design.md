# Packing and unpacking GEDZIP media: design

Date: 2026-12-24. Status: approved by the maintainer. Issue: #5.

## Why

Users of applications built on this library attach photos and documents to a tree. `AddMultimedia` handles the records, but a saved `.gdz` holds only `gedcom.ged`, so whoever opens it gets a tree without its files.

## Goals

- One call saves a tree and its files as a GEDZIP archive that follows the 7.0 rules.
- One call unpacks the files of an archive, safely, also when the archive comes from a stranger.
- Every file that was renamed or left out is reported.
- Only additions to the public API, so that it fits 2.1. `CreateGedzip` and `ParseGedzip` do not change.

Non-goals: fetching web links, checking or changing the content of a file, working out a format from a name, encryption, async versions, unpacking to anything but a folder (an application can read the entries with `ZipArchive`).

Anti-goals: an archive that carries a private file its user did not mean to share; an unpack that writes outside its folder or over a file.

## What the 7.0 specification asks

- Each local file that a `FILE` or its `TRAN` names is in the archive. The entry has the name in the payload, without percent-escapes, in UTF-8.
- A local path has no leading `/`, no `..` segment, no backslash, no query and no fragment. `media/` is the recommended folder. A `file:` URL is not allowed in a GEDZIP.
- `gedcom.ged` is taken, and `MANIFEST.MF` and `META-INF/` are best avoided.
- It says nothing about a file that is missing.

## Approaches

1. **The application opens the files, with a ready-made version for folders** (chosen by the maintainer). Works for a disk, a database and cloud storage. The cost: a larger API.
2. Folders only. The smallest API, but files kept elsewhere must be copied to disk first.
3. An open archive object. The most flexible, but the naming, renaming and reporting fall on the application.

Also decided by the maintainer: a file whose path an archive cannot hold is packed under a new name, and the archive's `gedcom.ged` names it there.

## Packing

```csharp
public static GedzipWriteResult CreateGedzipWithMedia(
    GedcomDocument document, IGedcomExportWriter exportWriter, Stream outputStream,
    GedzipMediaOptions media, DowngradeStrategy strategy = DowngradeStrategy.ReportAndDrop);

public sealed class GedzipMediaOptions
{
    public required Func<string, Stream?> Open { get; init; }
    public static GedzipMediaOptions FromFolder(string folder, params string[] otherFolders);
}
```

It is a method of its own, not an overload of `CreateGedzip`, because it returns more and because the API analyzers do not allow an overload longer than one with an optional parameter.

- **Which files:** every `FILE` and `TRAN` of the multimedia records, after the conversion to 7.0, which also turns 5.5.1 embedded files into records. A web link, or an address with any scheme but `file:`, is left as it is.
- **What `Open` gets:** the plain local path, with no `file:` and no percent-escapes, such as `media/gran 1.jpg` or `C:\Pictures\gran.jpg`. It is called once for each distinct path. The library disposes the stream. `null` means that there is no such file. An exception from `Open` ends the save.
- **Names:** a path that an archive can hold stays as it is. Any other file becomes `media/` and its file name. A name that is taken, compared without case because Windows folders ignore it, gets a number: `media/gran-2.jpg`. Paths that stay are given their names first. The names do not depend on the machine.
- **The document is not changed.** Only the archive's `gedcom.ged` has the new paths.
- **A file that is not found** is reported and keeps its path in `gedcom.ged`, so that nothing is lost. For a file from outside the tree's folder this is a `file:` URL, which 7.0 does not allow in a GEDZIP and which shows a folder name.
- **Memory:** files are copied straight into the archive, never held whole. They are written before `gedcom.ged`, because its paths depend on which files were found. So, unlike `CreateGedzip`, a save that throws can leave part of an archive in the output. The documentation says to save to a new file and then rename it.
- Formats that are compressed already, such as JPEG, are stored without compression. Timestamps are 1980-01-01, as for `gedcom.ged`.

### `FromFolder`

A relative path is looked up in the first folder. A full path is read only when it is inside one of the folders; otherwise the file counts as not found. The check is made on the full, normalised path before the disk or network is touched, so a tree that names `C:\Users\someone\passwords.txt`, `../../secret` or `\\server\share\x` causes no access at all.

## Unpacking

```csharp
public static GedzipExtractResult ExtractMedia(
    Stream gedzipStream, GedcomDocument document, string targetFolder, GedzipExtractOptions? options = null);
```

- Writes the files that the document names, under `targetFolder`, in the subfolders of their paths. The document's relative paths then work from that folder, so it needs no change. Entries that nothing names are not written.
- Never writes outside `targetFolder`. A name that is not a plain relative path on every system (`..`, a drive or colon, a leading slash, a backslash, a Windows device name such as `CON`, a trailing dot or space) is reported and not written.
- Never replaces a file. One that exists is reported and stays.
- `GedzipExtractOptions` has `MaxFileBytes` (1 GB), `MaxTotalBytes` (4 GB) and `MaxFiles` (10,000). They count the bytes unpacked, not the size the archive claims. A file over a limit is removed again and reported.
- An entry is looked up by its exact name, and failing that without case.

## Results

`GedzipWriteResult` has `Write`, the `GedcomWriteResult` of `gedcom.ged`, and `Media`. `GedzipExtractResult` has `Media`. Each `Media` list has one item for each file reference, in document order:

- the xref of the record;
- the plain local path, as `Open` gets it;
- the name in the archive, or null;
- a status. Packing: packed, packed under a new name, not found. Unpacking: written, not in the archive, already there, name not allowed, over a limit, damaged in the archive.

These are items and not `GedcomDiagnostic`s, because diagnostics never contain values from the file, and an application needs the path to tell its user which photo is missing. The documentation says that the items hold personal data.

## Constraints

- Works under trimming and Native AOT.
- No path in an exception message of the library's own or in a log.
- Reading and writing without media do not change, in output or speed.
- Null entries in lists built in code do not make either call throw.

## Tests that decide

- A tree with files from relative paths, spaces, non-ASCII names, `C:\` paths, `file:` URLs, 5.5.1 embedded files and `TRAN` is packed, read and unpacked. Every file comes back with its bytes, and every local path in the archive's `gedcom.ged` names an entry.
- The document is the same after packing.
- Two files with the same name from different folders both arrive; one file named by two records is packed once.
- `FromFolder` opens nothing outside its folders, including a sibling whose name starts the same (`media` and `media-private`).
- Hostile archives write nothing outside the folder, replace nothing and stop at the limits, also when the declared size is false.
- All of it on Windows and Linux, and in the AOT self check.

## Left to the builder

How the new paths reach the writer without changing the document. A copy of only the multimedia records that change is likely the smallest way.

The README, `docs/architecture.md`, `CHANGELOG.md` and the 2.1.0 release notes are extended in the same change.
