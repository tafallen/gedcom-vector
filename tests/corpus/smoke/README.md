# Smoke corpus

These files are hand-authored for this repository. All people, places and sources are fictional, and no third-party data is included. They are small on purpose: they exist to drive the AOT-versus-JIT comparison in `tools/Compare-AotJit.ps1`, not to test parsing in depth.

Every file except the two `dates-` files has a header, three to five individuals, one family with a marriage, one `OBJE` record, one `SOUR` record and one `_CUSTOM` level-0 record. The two `dates-` files have a header, four individuals and one family, and instead carry dates, times and ages.

| File | What it exercises |
| --- | --- |
| `ansel-551.ged` | GEDCOM 5.5.1, `CHAR ANSEL`. ANSEL combining diacritics (`E2` acute, `E8` umlaut) placed before the base letter, and `A2` (O-slash). LF line endings. |
| `ansi-551.ged` | GEDCOM 5.5.1, `CHAR ANSI`. Windows-1252 bytes `E9`, `FC` and `80` (euro sign) in names and places. CRLF line endings. |
| `cp1252-as-utf8-551.ged` | GEDCOM 5.5.1 that declares `CHAR UTF-8` but holds Windows-1252 bytes (`E9`, `E8`, `E7`, `F6`, `80`) in names and places, as many exported files do. The bytes are read as Windows-1252, with one `UndecodableText` (GV2007) warning. LF line endings. |
| `cp437-551.ged` | GEDCOM 5.5.1, `CHAR IBMPC`: code page 437 bytes (`82`, `A4`, `81`, `A0`, `94`) in names and places. CRLF line endings. |
| `utf16le-551.ged` | GEDCOM 5.5.1, UTF-16LE with a byte order mark, `CHAR UNICODE`. A non-BMP character (U+1F333) in a `NOTE`. CRLF line endings. |
| `utf8bom-551.ged` | GEDCOM 5.5.1, `CHAR UTF-8` with a UTF-8 byte order mark (`EF BB BF`), non-ASCII name and place. LF line endings. |
| `utf8-70.ged` | GEDCOM 7.0 (`VERS 7.0`), UTF-8 without a byte order mark, one `SCHMA` `TAG` declaration (`_TAG`) and its use. |
| `dates-551.ged` | GEDCOM 5.5.1, `CHAR UTF-8` without a byte order mark. One event date of every form valid in 5.5.1: all prefixes (`ABT`, `CAL`, `EST`, `BEF`, `AFT`, `BET..AND`, `FROM`, `TO`, `FROM..TO`), the Gregorian, `@#DJULIAN@`, `@#DHEBREW@` and `@#DFRENCH R@` calendars, `B.C.`, a dual year, `INT date (phrase)` and `(phrase)`, and one `@#DUNKNOWN@` date (the deliberate extension calendar that raises the file's single GV3015). `CHAN` dates with `TIME` (with and without a fraction). Ages: durations, `<` and `>` bounds, `CHILD`, `INFANT`, `STILLBORN`, and `HUSB` and `WIFE` ages in a family event. LF line endings. |
| `dates-70.ged` | GEDCOM 7.0, UTF-8 without a byte order mark. One event date of every form valid in 7.0: all prefixes, the Gregorian, `JULIAN`, `HEBREW` and `FRENCH_R` calendars, `BCE`, a `PHRASE` substructure, an empty `DATE` with `PHRASE`, and one `_MARTIAN` date (declared in `SCHMA`; the deliberate extension calendar that raises the file's single GV3015). Header and `CHAN` times with the `Z` suffix and a fraction. Ages: durations with weeks, `<` and `>` bounds, an empty age with `PHRASE`, and `HUSB` and `WIFE` ages in a family event. LF line endings. |
| `xrefs-551.ged` | GEDCOM 5.5.1, `CHAR UTF-8`, with xrefs that 7.0 does not allow: `@i1@` beside `@I1@`, `@i-2@`, `@f-1@`, `@m.1@` and `@s1@`, and a `_CUSTOM` record whose pointer `@x1@` names no record. A conversion to 7.0 renames them (`XrefRenamed`, GV5010) and every pointer to them. Its `OBJE` record has `FORM` and `TITL` beside its `FILE`, as 1.x wrote them, which are moved under the file (`MisplacedMediaValue`, GV3016). LF line endings. |
| `sample-70.gdz` | GEDZIP archive holding `gedcom.ged` (the same content as `utf8-70.ged`) and a tiny placeholder `media/photo.jpg`. Entry timestamps are fixed at 1980-01-01 so the archive is reproducible. |

The files are marked `binary` in `.gitattributes` so line endings and encodings are never normalised by git.