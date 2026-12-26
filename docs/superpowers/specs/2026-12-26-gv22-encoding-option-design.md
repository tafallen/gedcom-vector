# Naming the encoding of a file (2.2)

Issue: https://github.com/tafallen/gedcom-vector/issues/1. Status: awaiting approval.

## Why

A file can declare the wrong character set, and nothing in it says so. The common case is Windows-1250 (Central European) text under `CHAR ANSI` or `CHAR ANSEL`. Read with 2.1.0, `Živa /Černič Šuštar/` becomes:

| Declared `CHAR` | Name read | Diagnostic |
| :--- | :--- | :--- |
| `ANSI` | `Živa /Èerniè Šuštar/` | none |
| `UTF-8` | `Živa /Èerniè Šuštar/` | 2007 |
| `ANSEL` | mostly lost | 2007 |

The user of an application can see that the names are wrong. The application needs a way to read the file again with the right encoding.

Five files of the public corpus have this fault: four declare `ANSI`, one `ANSEL`. Decoded as Windows-1250, all five give the expected Slovenian and Croatian letters (`č`, `š`, `ž`).

## Goals

- An application can name the encoding of a file, and that name wins over the header's `CHAR`.
- It works for every way of reading: `Parse`, `ParseAsync`, `ParseParallelAsync`, a parallel read of one file, and the GEDCOM text in a GEDZIP archive.
- Saving the document afterwards gives a correct UTF-8 file, with no further step.
- A wrong name fails when the adapter is made, not in the middle of a read.

Not goals: guessing the encoding; warning that a file looks misread; a different meaning of `ANSI` for all files; writing in a legacy encoding.

## Approaches

- **A. Name the file's encoding (picked).** Overrides `CHAR`, so it corrects any wrong label. It is for one file at a time: left on for every file, it would misread UTF-8 files that have no byte order mark.
- **B. Say what `ANSI` means.** Safe for every file, but it cannot correct a file that declares `ANSEL`. It can be added later beside A.
- **C. Guess from the text.** A wrong guess would silently damage files that are read correctly today.

## Design

### The option

```csharp
public class GedcomImportOptions
{
    /// The encoding to read a file with, whatever its header declares; null, the default, to detect it.
    public string? EncodingName { get; set; }
}
```

A string, not an `Encoding`, so that it binds from the `GedcomImport` configuration section and the caller need not register the code pages.

To read one file again, an application makes a second adapter:

```csharp
var options = Options.Create(new GedcomImportOptions { EncodingName = "windows-1250" });
var adapter = new GedcomImportAdapter(logger, options);
var document = adapter.Parse(stream);
```

`IGedcomImportAdapter` does not change: a new member would break the applications that implement it.

### Which names are accepted

Case and surrounding spaces do not matter. Null, empty and blank mean "not set", so a configuration layer can clear the value.

| Name | Read as |
| :--- | :--- |
| `ANSEL` | ANSEL, with the library's own decoder |
| `UTF-8` | UTF-8. Invalid bytes are read as Windows-1252 with one 2007 warning, as today |
| A .NET encoding name, such as `windows-1250`, `iso-8859-2`, `ibm852` or `x-mac-ce` | That encoding, if it has one byte per character, its first 128 characters are ASCII, and every byte gives a character |

Every other name is refused:

- UTF-16 and UTF-32. UTF-16 files are recognised from their first bytes.
- Multi-byte encodings such as `shift_jis` and `gb18030`. They would need their own handling of invalid bytes; they can be added if someone has such a file.
- EBCDIC encodings, whose structure is not readable as ASCII.
- `us-ascii`, which would silently lose every accented letter. UTF-8 reads ASCII files.
- Names .NET does not know, among them `1250`, `cp1250` and `ANSI`.

### When a name is refused

- The `GedcomImportAdapter` constructor throws `ArgumentException`. The message has the name given and an example of a valid one.
- With `AddGedcomImport`, options validation fails at startup with the same kind of message, like the other options.

The name is resolved once, in the constructor. A later change to the options object has no effect, as with `MaxDiagnostics`.

### What wins

1. A byte order mark, or UTF-16 recognised from the first bytes. This is evidence in the file, so it wins over the name, without a diagnostic.
2. `EncodingName`.
3. The header's `CHAR`, as today.

### What the document says

- `Header.CharacterSet` keeps the value the file declared. The writer already ignores it and writes `UTF-8`.
- No new diagnostic. The caller chose the encoding.
- A 7.0 file read under any name but `UTF-8` still gets `NonUtf8Encoding`, since 7.0 requires UTF-8.

### Inside

- `GedcomReadOptions` gets the resolved encoding (internal). The adapter sets it on both of its read options.
- `GedcomEncodingDetector.Detect` takes it as an optional argument and applies the order above. One new function there turns a name into an encoding or a refusal; the constructor and the options validation both use it.
- The converter re-reads text that it wrote itself in UTF-8, through its own read options, so the name cannot reach it.
- The parallel reader needs no change: every accepted encoding has one byte per ASCII character.

With no name set, nothing changes, in results or in speed.

## Limits

- The library cannot tell that a name is wrong. Windows-1251 read as Windows-1250 gives wrong letters and no warning. An application should show some names before it saves.
- A few code pages, such as Windows-1253 and Windows-1255, leave some bytes undefined. .NET gives private-use characters for them, without a diagnostic.
- `ParseParallelAsync` uses the one name for all its files.

## Tests

- The name in the table above, saved as Windows-1250 and read with `EncodingName`, under each of `ANSI`, `UTF-8`, `ANSEL` and no `CHAR`: right name, no 2007.
- A UTF-8 file that declares `ANSI`, read with `UTF-8`; an ANSEL file that declares `ANSI`, read with `ANSEL`.
- A UTF-8 byte order mark, and UTF-16 with and without one, win over the name.
- Each accepted and refused group of names, through the constructor and through `AddGedcomImport`, in code and from configuration. Blank means not set.
- The same document from `Parse`, `ParseAsync`, `ParseParallelAsync`, a parallel read of one file above the threshold, and a GEDZIP archive.
- Read with the name, save, read again without it: the same names.
- A conversion to 7.0 and to 5.5.1 of a document read with the name.
- The 7.0 diagnostic, with `windows-1250` and with `UTF-8`.
- The five corpus files read as `windows-1250`: `č` is present and `è` is absent. They run where the downloaded corpus is present, as in CI.
- The native AOT smoke test reads a Windows-1250 file by name.

## Documentation

README ("Character Encoding Detection", "Configuration Options", and a short example of reading a file again), the changelog, `PublicAPI.Unshipped.txt`, and the 2.2.0 release notes. Closing the issue follows the merge.
