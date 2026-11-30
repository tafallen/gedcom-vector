# Gedcom.Vector 2.0 Plan 4: Dates, Times and Ages Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn the text-only `GedcomDate`, `GedcomTime` and `GedcomAge` records that Plan 3 created into parsed values: date kind, calendar, start and end, and a Julian Day Number sort range across four calendars, plus parsed times and ages. Every date, time and age the mapper reads is checked, with a diagnostic when it cannot be read or is not valid in the file's version.

**Architecture:** Each record keeps `Raw` as the source of truth and parses it lazily, on first access to a derived member, into an internal cache. The cache is ignored by equality and dropped by `with`. One grammar reads both versions' syntax. A separate validity check (`IsValidIn`) says whether the text conforms to a given version. Calendar arithmetic lives in internal static classes under `src/Gedcom.Vector/Dates/`. The sort range is computed on first access, separately from the parse. The mapper forces the parse of every date, time and age it maps, so it can raise the diagnostics design 6.4 requires.

**Tech Stack:** .NET 10, C# latest, xUnit 2.9, BenchmarkDotNet 0.15.8, PowerShell 7.

**Spec:** `docs/superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md`: section 6.4 (whole), section 6.3 (`GedcomAge`), section 8 (lazy derived values, benchmarks). Roadmap: `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`, the Plan 4 row, "Carried from Plan 2" (the `@@#DJULIAN@` item) and "Carried from Plan 3" (Plan 4 item).

## Global Constraints

- Target `net10.0` only. `TreatWarningsAsErrors=true`. A warning is a bug and is never suppressed with `NoWarn`, `#pragma`, `SuppressMessage` or `.editorconfig` severity changes.
- `IsAotCompatible=true`, zero `IL2xxx`/`IL3xxx`. No reflection, no `Enum.Parse`/`Enum.GetName`, no `Regex`, no LINQ in parsing or calendar code. Library code never uses `System.Globalization` calendars (tests may, as an oracle).
- Library dependencies are limited to the existing `Microsoft.Extensions.*` 10.0.x packages.
- Every public API addition goes into `src/Gedcom.Vector/PublicAPI.Unshipped.txt`. `PublicAPI.Shipped.txt` is never edited.
- Public value types live in `namespace Gedcom.Vector.Model` under `src/Gedcom.Vector/Model/Values/` (enums under `Model/Enumerations/`), with XML docs naming the GEDCOM tag or grammar production. Internal parsing and calendar code lives in `src/Gedcom.Vector/Dates/`, `namespace Gedcom.Vector.Dates`.
- `Raw` is never changed by parsing. Nothing in this plan rewrites date, time or age text.
- Parsing never throws on any input string. Every integer that does not fit `int` makes the value unparsed. All calendar arithmetic is in `long`.
- Diagnostics never contain payload values. Messages name tags only, through `DiagnosticArguments.SafeTag`.
- The 1.3.2 behaviour does not change: `GedcomImportAdapter`, `StreamingGedcomParser`, `GedcomExportWriter` and their tests are untouched.
- Private file: `GEDCOM_VECTOR_PRIVATE_CORPUS` is a list of explicit file paths. **No private-corpus run happens in this plan unless the user has named that list in the session.** Never copy, print or commit its content.
- No em-dashes in any file, comment, commit message or doc.
- Commits use conventional prefixes and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Tests pass and the build is warning-free before every commit. Every regression found gets a test. Test names are PascalCase without underscores (CA1707).
- Benchmarks: after Tasks 6 and 7 the controller runs `tools/Run-Benchmarks.ps1 -Label "Plan 4 Task N"`. A 1.3.2 row over +10% is raised in that task's review only after a same-session rerun at the baseline commit `08070d2` (drift rule, roadmap). `MeasureReadingDocument` has no gate. Its review reports the delta from the Plan 3 close-out row (19.6 ms, 14.3 MB).

## Rulings made while writing this plan (for the user to check)

1. **The mapper forces the parse.** Design 6.4 asks for a warning on unparseable dates. Section 8 asks that a date's parsed form be lazy, so that reading it costs only its raw text. Both cannot hold at read time. Ruling: parsing is lazy for any value built in code; the mapper forces it, so it can raise the diagnostics. The sort range, which holds all the calendar arithmetic, stays lazy everywhere. Cost: the parse cost of every date the mapper reads, reported in Task 6's benchmark row. If it is too high, Plan 8 can move the checks to an opt-in validation pass.
2. **`TextPhrase` beside `Phrase`.** Design 6.4 has one `Phrase` for both the 7.0 `PHRASE` substructure and the 5.5.1 `INT date (phrase)` and `(phrase)` forms. Ruling: `Phrase` stays the substructure exactly as read (Plan 3), and a new read-only `TextPhrase` returns the phrase found inside `Raw`. That way Plan 5's writer never emits a `PHRASE` line that was not in the file. Cost: one extra member. Plan 5's converter merges the two when it upgrades a date.
3. **`GedcomDateKind.Empty`** is added to the design's list. It is a 7.0 `DATE` with no payload and no `PHRASE`. With a `PHRASE`, the kind is `PhraseOnly`. Cost: one enum member beyond the design.
4. **`SortRange` is a named `DateSortRange` struct** (`EarliestJdn`, `LatestJdn`), not a tuple, following .NET public API guidance. It is nullable, as the design says.
5. **The calendar is `GedcomEnumValue<GedcomCalendar>`,** the open-enumeration pattern of Plan 3. This replaces the design's `Extension(string)`. `Known` is null for an extension calendar (7.0 `_X`, 5.5.1 `@#DUNKNOWN@` and `@#DROMAN@`). `Raw` is the calendar text as written, and `""` when the default Gregorian calendar is implied. Under an extension calendar only the year is read, and the month and day are null.
6. **French Republican years 1 to 14 use the historical leap years III, VII and XI.** The design names the Romme rule. That rule makes years IV, VIII and XII the leap years, so dates from year IV onward come out a day off from the published concordance tables the same design requires us to pass (1 Vendemiaire XII is 24 Sep 1803). Years outside 1 to 14 parse but have no sort range, with an Info diagnostic. Cost: a French date after year XIV (only the 1871 Paris Commune used one) does not sort.
7. **Lenient parse, strict validity.** Keywords, months, calendar names, epochs and age units match case-insensitively. Runs of spaces and leading or trailing spaces are accepted. `B.C.`, `BC` and `BCE` all read as before the common era. `IsValidIn(version)` is strict: exact case, single spaces, and only the version's own forms. The mapper raises a Warning when a value parses but is not valid in the file's version. Cost: files from programs that write `abt 1900` get one warning per such date. Plan 5's writer must rewrite a date into canonical form when its `Raw` is not valid in the target version (added to the roadmap).
8. **`Start` holds the first or only date. `End` is set only for `Between` and `FromTo`.** So `TO 1900` has `Start` 1900 with kind `To`.
9. **A date that is impossible in its calendar is unparsed:** `31 FEB 1900`, `ADS` in a Hebrew non-leap year, day or year 0, a 5.5.1 dual year whose two digits are not the next year's, and a dual year outside the Gregorian calendar.
10. **One grammar for both versions.** A date means the same thing whichever file it came from, and code can build one without naming a version. Version conformance is only `IsValidIn`.
11. **Position rules are checked by the mapper, not stored.** `DATE-exact` and `HEAD-DATE` (`CHAN`, `CREA` and header dates) must be `Exact` with day and month, in the implied Gregorian calendar, with no epoch (including an extension epoch) and no dual year. `NO-DATE` and `DATA-EVEN-DATE` must be `From`, `To`, `FromTo` or `Empty`, or a 7.0 empty payload with `PHRASE` (`PhraseOnly` without a `TextPhrase`). Anything else raises the same Warning as a version mismatch.
12. **New diagnostic codes:**
    - 3011 `UnparsedDate` (Warning).
    - 3012 `UnparsedTime` (Warning).
    - 3013 `UnparsedAge` (Warning).
    - 3014 `ValueNotValidHere` (Warning): the value parses but is not valid in the file's version or at this position.
    - 3015 `DateNotSortable` (Info): an extension calendar, a 7.0 extension epoch, or a French Republican year outside 1 to 14.

    Each value raises at most one, in that priority.
13. **The `@@#` codec fix** (carried from Plan 2). In 5.5.1, a value or continuation segment starting `@@#` is not decoded, and a value starting `@#` or `@@#` is not re-encoded. A literal `@@#DJULIAN@` therefore stays distinct from the calendar escape `@#DJULIAN@`. Cost: raw `@@@#x` reads as `@@#x` and is then stable. That is model-equal across round trips, but not byte-equal to the original.
14. **Ages:**
    - Weeks are 7.0 only.
    - `CHILD`, `INFANT` and `STILLBORN` are 5.5.1 only.
    - An empty age is valid in 7.0 only.
    - Units must appear at most once each, in `y m w d` order.
    - A bound (`<`, `>`) followed by one space is valid in both versions. With no space it is valid in 5.5.1 only, since the 7.0 grammar `[[ageBound D] ageDuration]` needs the space (amended by the final review).
15. **Time fraction is kept as a digit string** (`Fraction`), so `.05` and `.5` stay distinct. An empty `TIME` payload is unparsed (valid in neither version).

## Review Focus

1. **Real-world casing and spacing** (`abt 1900`, `Bet 1900 and 1910`, `1  JAN 1900`): each parses to the right kind and sort range, and `IsValidIn` is false for both versions. The mapper raises 3014, not 3011. Tests in Task 3 and Task 6.
2. **Hostile numbers and impossible days**:
   - Inputs: `1 JAN 99999999999`, `1 JAN 2147483647`, `0 JAN 1900`, `31 FEB 1900`, `29 FEB 1900` (not a leap year in the Gregorian calendar) beside `@#DJULIAN@ 29 FEB 1900` (a leap year in the Julian calendar), `HEBREW 1 ADS 5785`.
   - Expected: no exception and no overflow. Each impossible date is unparsed. `2147483647` gives a finite sort range.
   - Tests in Task 2, Task 3 and Task 4.
3. **A date built in code, changed with `with`, or shared across threads**:
   - `new GedcomDate("ABT 1900")` parses on first access.
   - `date with { Phrase = "x" }` on an empty date recomputes its kind as `PhraseOnly`.
   - Two equal dates stay equal after only one has been parsed.
   - Parallel first access from 8 threads gives identical results.
   - Tests in Task 3 and Task 4.
4. **Hebrew Adar**: in leap year 5784, `ADR` is Adar I and `ADS` is Adar II. In non-leap year 5785, `ADR` is Adar and `ADS` is unparsed. A year-only Hebrew date spans `TSH` 1 to the last day of `ELL`. Tests in Task 2 and Task 4.
5. **Ranges with reversed ends or mixed calendars** (`BET 1910 AND 1900`, `BET @#DJULIAN@ 1700 AND 1701`): the sort range runs from the smaller earliest bound to the larger latest bound, with no exception and no diagnostic. Tests in Task 4.

---

### Task 1: 5.5.1 `@@#` codec fix (carried from Plan 2)

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/GedcomValueCodec.cs`, and every caller of `DecodeSegment` (find all with Grep).
- Test: `tests/Gedcom.Vector.Tests/Parsing/GedcomValueCodecTests.cs`.

**Interfaces:**
- Produces: `GedcomValueCodec.DecodeSegment(ReadOnlySpan<char> raw, GedcomSpecVersion version)` (gains the version). `Decode` and `NeedsEscape` keep their signatures.

- [ ] **Step 1: Write the failing tests.** Add rows to `DecodesEscapes` and `EncodeIsInverseOfDecode`:
  - 5.5.1 `Decode("@@#DJULIAN@ 1700")` is `"@@#DJULIAN@ 1700"`.
  - 7.0 `Decode("@@#DJULIAN@ 1700")` is `"@#DJULIAN@ 1700"`.
  - 5.5.1 `Encode("@@#DJULIAN@ 1700", false, Gedcom551)` is `"@@#DJULIAN@ 1700"`.
  - 7.0 `Encode("@#DJULIAN@ 1700", false, Gedcom70)` is `"@@#DJULIAN@ 1700"`.
  - `DecodeSegment` gets the same two decode rows.

  Add a reader test, `LiteralCalendarEscapeTextStaysDistinct`: 5.5.1 `1 NOTE @@#DJULIAN@` reads as Value `@@#DJULIAN@`, and `ToGedcomText` writes `1 NOTE @@#DJULIAN@`.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~GedcomValueCodecTests|FullyQualifiedName~GedcomStructureReaderTests"`. Expected: the new rows fail.
- [ ] **Step 3: Implement.**
  - In 5.5.1, `Decode` and `DecodeSegment` leave a value starting `@@#` unchanged.
  - `NeedsEscape` exempts 5.5.1 values starting `@#` or `@@#`.
  - Update the XML docs to state the rule.
- [ ] **Step 4: Run** the full suite. Expected: PASS, zero warnings.
- [ ] **Step 5: Commit** `fix: keep literal 5.5.1 @@# text distinct from calendar escapes`

---

### Task 2: Calendar arithmetic

**Files:**
- Create in `src/Gedcom.Vector/Dates/`:
  - `GregorianCalendarMath.cs`
  - `JulianCalendarMath.cs`
  - `HebrewCalendarMath.cs`
  - `FrenchRepublicanCalendarMath.cs`
  - `CalendarMath.cs`
- Create in `src/Gedcom.Vector/Model/Enumerations/`: `GedcomCalendar.cs`
- Modify: `PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/Dates/CalendarMathTests.cs`

**Interfaces:**
- Produces:
  - `public enum GedcomCalendar { Gregorian, Julian, Hebrew, FrenchRepublican }`.
  - Each `*CalendarMath` is an `internal static class` with:
    - `int MonthsInYear(long year)`
    - `int DaysInMonth(long year, int month)`
    - `long ToJdn(long year, int month, int day)`
  - Gregorian and Julian take the astronomical year: 1 BCE is 0, 2 BCE is -1.
  - Hebrew months are numbered in GEDCOM order: `TSH`=1, `CSH`, `KSL`, `TVT`, `SHV`, `ADR`=6, `ADS`=7, `NSN`=8, `IYR`, `SVN`, `TMZ`, `AAV`, `ELL`=13. In a non-leap year `MonthsInYear` is 12 and month 7 has 0 days.
  - French months are `VEND`=1 to `FRUC`=12 and `COMP`=13.
  - `internal static class CalendarMath` dispatches on `GedcomCalendar`:
    - `bool IsValidDay(GedcomCalendar calendar, long year, int month, int day)`.
    - `(long First, long Last) YearRange(GedcomCalendar, long year)`.
    - `(long First, long Last) MonthRange(GedcomCalendar, long year, int month)`.
    - `bool IsSortableYear(GedcomCalendar, long year)`: true except French outside 1 to 14 and Hebrew below 1.

- [ ] **Step 1: Write the failing tests.**
  - `GregorianAndJulianMatchTheFrameworkCalendars`: for every day from 1583-01-01 to 2239-09-29 (Gregorian), and every 97th day from 0001-01-03 to 9999-12-31, `ToJdn` equals `DateTime.Ticks / TicksPerDay + 1721426`. Use `GregorianCalendar` and `JulianCalendar.GetYear/GetMonth/GetDayOfMonth` as the oracle.
  - `HebrewMatchesTheFrameworkCalendar`: every day `HebrewCalendar` supports (1583-01-01 to 2239-09-29). Map its month `m` to the GEDCOM month like this: in a leap year, `m` unchanged; in a non-leap year, `m <= 6 ? m : m + 1`.
  - `AnchorDates`, a `[Theory]`. Each row gives a date and its JDN:

    | Calendar | Date | JDN |
    |---|---|---|
    | Gregorian | 2000-01-01 | 2451545 |
    | Gregorian | 1582-10-15 | 2299161 |
    | Julian | 1582-10-04 | 2299160 |
    | Julian | year -4712, Jan 1 | 0 |
    | Gregorian | year 0, Jan 1 | 1721060 |
    | Gregorian | 1792-09-22 | 2375840 |
    | Hebrew | 1 TSH 5785 | 2460587 |
    | Hebrew | 1 ADR 5784 | 2460351 |
    | Hebrew | 1 ADS 5784 | 2460381 |
    | Hebrew | 1 ADR 5785 | 2460736 |
    | Hebrew | 1 NSN 5785 | 2460765 |
  - `FrenchRepublicanMatchesTheHistoricalConcordance`. Each row gives a French date and its JDN:

    | French date | JDN |
    |---|---|
    | 1 VEND I | 2375840 |
    | 6 COMP XI | 2379857 |
    | 1 VEND XII | 2379858 |
    | 11 FRIM XIII | 2380293 (2 Dec 1804) |
    | 1 VEND XIV | 2380588 |
    | 10 NIVO XIV | 2380687 (31 Dec 1805) |

    Also: the year starts for I to XIV are 22 Sep 1792, 1793 and 1794; 23 Sep 1795; 22 Sep 1796, 1797 and 1798; 23 Sep 1799, 1800, 1801 and 1802; 24 Sep 1803; 23 Sep 1804 and 1805. Assert each through `ToJdn(y, 1, 1)` against a Gregorian JDN computed by the Gregorian class.
  - `DaysInMonthRules`:
    - Gregorian Feb 1900 is 28 and Feb 2000 is 29; Julian Feb 1900 is 29.
    - Hebrew 5785 has 355 days, 5784 has 383, `ADS` 5785 has 0, `ADR` 5784 has 30 and `ADR` 5785 has 29.
    - French `COMP` has 6 days in XI and 5 in XII.
  - `HugeYearsDoNotOverflow`: `ToJdn` for year `int.MaxValue` in Gregorian, Julian and Hebrew returns without exception, and day 1 of month 1 is smaller than day 1 of month 2.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~CalendarMathTests"`. Expected: compile failure, then FAIL.
- [ ] **Step 3: Implement.**
  - **Gregorian and Julian** use the standard day-count formulas with floor division. C# `/` truncates toward zero, so use a floor helper, or shift years by a multiple of 400 (Gregorian) or 4 (Julian).
  - **Hebrew** follows Reingold and Dershowitz:
    - Leap year when `(7y + 1) mod 19 < 7`.
    - Elapsed days: `months = (235y - 234) / 19` (floor), `parts = 12084 + 13753 * months`, `day = 29 * months + parts / 25920`. Add 1 if `(3 * (day + 1)) mod 7 < 3`.
    - Year-length correction: 2 if `elapsed(y+1) - elapsed(y) == 356`, else 1 if `elapsed(y) - elapsed(y-1) == 382`, else 0.
    - New year JDN: `347998 + elapsed(y) + correction(y)`.
    - Month lengths:
      - `TSH` 30, `TVT` 29, `SHV` 30, `NSN` 30, `IYR` 29, `SVN` 30, `TMZ` 29, `AAV` 30, `ELL` 29.
      - `CSH` 30 when the year length `mod 10 == 5`, else 29.
      - `KSL` 29 when the year length `mod 10 == 3`, else 30.
      - `ADR` 30 in a leap year, 29 otherwise.
      - `ADS` 29 in a leap year, 0 otherwise.
  - **French**:
    - Year 1 starts at JDN 2375840. Each later year adds 366 after a sextile year (III, VII, XI) and 365 otherwise, up to year 14.
    - Months 1 to 12 have 30 days. `COMP` has 6 days in a sextile year and 5 otherwise.
    - For years outside 1 to 14, `DaysInMonth(y, 13)` is 6 and `ToJdn` is not called (callers check `IsSortableYear`).
- [ ] **Step 4: Run** the filter again, then the full suite. Expected: PASS, zero warnings.
- [ ] **Step 5: Commit** `feat: add Gregorian, Julian, Hebrew and French Republican day numbers`

---

### Task 3: Date grammar and `GedcomDate` members

**Files:**
- Create in `src/Gedcom.Vector/Model/Enumerations/`: `GedcomDateKind.cs`.
- Create in `src/Gedcom.Vector/Model/Values/`: `DateValue.cs`.
- Create in `src/Gedcom.Vector/Dates/`: `GedcomDateParser.cs` and `ParsedDate.cs`.
- Modify: `src/Gedcom.Vector/Model/Values/GedcomDate.cs` and `PublicAPI.Unshipped.txt`.
- Test: `tests/Gedcom.Vector.Tests/Dates/GedcomDateParsingTests.cs`.

**Interfaces:**
- Consumes: `CalendarMath.IsValidDay` and `GedcomCalendar` (Task 2).
- Produces:
  - `public enum GedcomDateKind { Empty, Exact, About, Calculated, Estimated, Before, After, Between, From, To, FromTo, Interpreted, PhraseOnly, Unparsed }`.
  - `public readonly record struct DateValue(GedcomEnumValue<GedcomCalendar> Calendar, int Year, int? Month, int? Day, bool IsBce, int? DualYear)`:
    - `Month` and `Day` follow Task 2's numbering.
    - `DualYear` is the later year in full: `1699/00` gives 1700.
  - New members of `GedcomDate`, all lazily derived:
    - `GedcomDateKind Kind`
    - `DateValue? Start`
    - `DateValue? End`
    - `string? TextPhrase`
    - `bool IsValidIn(GedcomSpecVersion version)`
  - `internal ParsedDate Parsed`, which forces the parse.
  - `internal sealed class ParsedDate` holds:
    - the kind, start, end and text phrase;
    - `bool ValidIn551` and `bool ValidIn70`;
    - `bool IsSortable`, computed from syntax only: kind not `Empty`, `PhraseOnly` or `Unparsed`, every date's calendar `Known`, and `CalendarMath.IsSortableYear` true.
  - `internal static ParsedDate GedcomDateParser.Parse(string raw, bool hasPhrase)`.

- [ ] **Step 1: Write the failing tests.**
  - `ParsesEveryForm`, a `[Theory]`. Each row gives Raw, then the expected Kind, then Start as (calendar Known, calendar Raw, Year, Month, Day, IsBce, DualYear), End, TextPhrase, valid in 5.5.1, and valid in 7.0. Rows:

    | Raw | Kind | Start | End | TextPhrase | Valid 5.5.1 | Valid 7.0 |
    |---|---|---|---|---|---|---|
    | `1 JAN 1900` | Exact | Gregorian, `""`, 1900, 1, 1 | | | yes | yes |
    | `JAN 1900` | Exact | month 1, day null | | | yes | yes |
    | `1900` | Exact | | | | yes | yes |
    | `ABT 1900` | About | | | | yes | yes |
    | `CAL 1900` | Calculated | | | | yes | yes |
    | `EST 1900` | Estimated | | | | yes | yes |
    | `BEF 1900` | Before | | | | yes | yes |
    | `AFT 1900` | After | | | | yes | yes |
    | `BET 1900 AND 1910` | Between | 1900 | 1910 | | yes | yes |
    | `FROM 1900` | From | | | | yes | yes |
    | `TO 1910` | To | 1910 | | | yes | yes |
    | `FROM 1900 TO 1910` | FromTo | | | | yes | yes |
    | `INT 1900 (about then)` | Interpreted | | | `about then` | yes | no |
    | `(unknown date)` | PhraseOnly | | | `unknown date` | yes | no |
    | `""`, no Phrase | Empty | | | | no | yes |
    | `@#DJULIAN@ 1 JAN 1700` | Exact | Julian, `@#DJULIAN@` | | | yes | no |
    | `JULIAN 1 JAN 1700` | Exact | Julian, `JULIAN` | | | no | yes |
    | `@#DHEBREW@ 1 ADR 5784` | Exact | Hebrew, month 6 | | | yes | no |
    | `HEBREW 1 ADS 5784` | Exact | month 7 | | | no | yes |
    | `@#DFRENCH R@ 11 FRIM 13` | Exact | FrenchRepublican, 13, 3, 11 | | | yes | no |
    | `FRENCH_R 11 FRIM 13` | Exact | | | | no | yes |
    | `@#DUNKNOWN@ 1900` | Exact | Known null, Raw `@#DUNKNOWN@`, Year 1900 | | | yes | no |
    | `_MARTIAN 3 _X 12` | Exact | Known null, Year 12, Month null, Day null | | | no | yes |
    | `1 JAN 1699/00` | Exact | DualYear 1700 | | | yes | no |
    | `44 B.C.` | Exact | IsBce | | | yes | no |
    | `44 BCE` | Exact | IsBce | | | no | yes |
    | `44 BC` | Exact | IsBce | | | no | no |
    | `abt 1900` | About | | | | no | no |
    | `Bet 1900 and 1910` | Between | | | | no | no |
    | `1  JAN 1900` | Exact | | | | no | no |
    | `BET @#DJULIAN@ 1700 AND 1701` | Between | Julian | Gregorian | | yes | no |
    | `@#DJULIAN@ 29 FEB 1900` | Exact | | | | yes | no |
  - `EmptyWithPhraseIsPhraseOnly`: `new GedcomDate("") { Phrase = "x" }.Kind` is `PhraseOnly`.
  - `RejectsImpossibleOrMalformedText`, a `[Theory]`: each row has Kind `Unparsed`, Start null, and `IsValidIn` false for both versions. Rows:
    - `1900?`
    - `31 FEB 1900`
    - `29 FEB 1900`
    - `0 JAN 1900`
    - `1 JAN 0`
    - `@#DGREGORIAN@ 1 VEND 12`
    - `HEBREW 1 ADS 5785`
    - `1 JAN 1699/02`
    - `JULIAN 1 JAN 1700/01`
    - `BET 1900`
    - `FROM 1900 AND 1910`
    - `INT 1900`
    - `ABT`
    - `1 JAN`
    - `1 JAN 1900 junk`
    - `1 JAN 99999999999`
    - `GREGORIAN 1 JAN 1900 BCE junk`
  - `ParsingIsLazyAndCachedOnce`: a new date's internal `ParsedDate` field is null until `Kind` is read. Then two reads return the same `ParsedDate` instance. (Internal access through `InternalsVisibleTo`, which the test project already has.)
  - `EqualityIgnoresTheParseCache`: two `GedcomDate("ABT 1900")` instances are `Equals` with the same hash code when only one has been parsed. Dates that differ in `Phrase` or `Time` are not equal.
  - `WithDropsTheCache`: `var d = new GedcomDate(""); _ = d.Kind; var e = d with { Phrase = "x" };`, then `e.Kind` is `PhraseOnly` and `d.Kind` is `Empty`.
  - `ParallelFirstAccessAgrees`: 8 tasks read `Kind`, `Start` and `End` of one fresh `GedcomDate("BET @#DJULIAN@ 1700 AND 1701")` and all results are equal.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~GedcomDateParsingTests"`. Expected: compile failure, then FAIL.
- [ ] **Step 3: Implement.**
  - **`GedcomDate`** gains:
    - `private ParsedDate? _parsed`, set by a plain reference write. The race is benign: two threads may both parse and get equal results.
    - A `private GedcomDate(GedcomDate original)` copy constructor that copies `Raw`, `Phrase` and `Time` only.
    - `public bool Equals(GedcomDate? other)` and `GetHashCode` over `Raw` (ordinal), `Phrase` and `Time`.
  - **The parser** works on a span over `Raw`:
    1. Trim, and split on runs of spaces. A calendar escape `@#D...@` is one token, even `@#DFRENCH R@`.
    2. Match the prefix keyword (`ABT CAL EST BEF AFT BET FROM TO INT`, case-insensitive). Then match the one or two dates: `AND` after `BET`, `TO` after `FROM`. For `INT date (phrase)` and `(phrase)`, the phrase runs from the first `(` to the final character, which must be `)`.
    3. A date is `[calendar] [[day] month] year [epoch]`.
       - Calendar: an escape (`@#DGREGORIAN@`, `@#DJULIAN@`, `@#DHEBREW@`, `@#DFRENCH R@`; `@#DUNKNOWN@` and `@#DROMAN@` as extensions), a keyword (`GREGORIAN JULIAN HEBREW FRENCH_R`), or an extension tag `_X`. The default is Gregorian with Raw `""`.
       - Month: the calendar's month codes. `JAN`..`DEC` for Gregorian and Julian, Task 2's codes for the others.
       - Year: digits that fit in `int`. In the Gregorian calendar, a dual year `NNNN/DD` is allowed, where `DD` must equal `(Year + 1) % 100`.
       - Epoch: `B.C.`, `BC` or `BCE`, Gregorian and Julian only; 5.5.1 `B.C.` is valid only on a bare year. A final 7.0 extension tag (`_X`) is an extension epoch for any calendar: valid in 7.0 only, not sortable (final-review fix).
       - The day must pass `CalendarMath.IsValidDay`, using the astronomical year for an epoch date and the later year for a dual year.
    4. Record the validity flags while parsing:
       - 5.5.1 only: escape, dual year, `B.C.`, `INT`, parenthesised phrase.
       - 7.0 only: calendar keyword, `BCE`, extension tags, empty.
       - Neither: `BC`, any lower-case keyword or month, any run of spaces, leading or trailing space.

     Anything that does not match is `Unparsed`.
- [ ] **Step 4: Run** the filter, then the full suite. Expected: PASS, zero warnings.
- [ ] **Step 5: Commit** `feat: parse GEDCOM 5.5.1 and 7.0 date values`

---

### Task 4: Sort ranges

**Files:**
- Create: `src/Gedcom.Vector/Model/Values/DateSortRange.cs`
- Modify: `src/Gedcom.Vector/Model/Values/GedcomDate.cs`, `src/Gedcom.Vector/Dates/ParsedDate.cs`, `PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/Dates/GedcomDateSortRangeTests.cs`

**Interfaces:**
- Consumes: `CalendarMath` (Task 2), `ParsedDate` (Task 3).
- Produces: `public readonly record struct DateSortRange(long EarliestJdn, long LatestJdn)`, `GedcomDate.DateSortRange? SortRange` (lazy, computed once per parse, separately from the parse), `GedcomDate.IsSortable` (public, true when `SortRange` will be non-null; it reads `ParsedDate.IsSortable` without computing JDNs).

- [ ] **Step 1: Write the failing tests.**
  - `SortRangeRows`, a `[Theory]`. Each row gives Raw, then the expected range (earliest, latest):

    | Raw | Earliest | Latest |
    |---|---|---|
    | `1 JAN 2000` | 2451545 | 2451545 |
    | `1900` | 2415021 | 2415385 |
    | `FEB 1900` | 2415052 | 2415079 |
    | `ABT 1900` | 2415021 | 2415385 |
    | `BEF 1900` | `long.MinValue` | 2415385 |
    | `TO 1900` | `long.MinValue` | 2415385 |
    | `AFT 1900` | 2415021 | `long.MaxValue` |
    | `FROM 1900` | 2415021 | `long.MaxValue` |
    | `BET 1700 AND 1900` | 2341973 | 2415385 |
    | `BET 1900 AND 1700` | 2341973 | 2415385 |
    | `FROM 1700 TO 1900` | 2341973 | 2415385 |
    | `INT 1900 (x)` | 2415021 | 2415385 |
    | `@#DJULIAN@ 4 OCT 1582` | 2299160 | 2299160 |
    | `15 OCT 1582` | 2299161 | 2299161 |
    | `1 JAN 1699/00` | 2341973 | 2341973 |
    | `@#DJULIAN@ 1700` | 2341983 | 2342348 |
    | `BET @#DJULIAN@ 1700 AND 1700` | 2341973 | 2342348 |
    | `@#DHEBREW@ 1 TSH 5785` | 2460587 | 2460587 |
    | `@#DHEBREW@ 5785` | 2460587 | 2460941 |
    | `@#DHEBREW@ ADR 5785` | 2460736 | 2460764 |
    | `@#DFRENCH R@ 11 FRIM 13` | 2380293 | 2380293 |
    | `@#DFRENCH R@ 14` | 2380588 | 2380952 |
    | `1 JAN 1 B.C.` | 1721060 | 1721060 |
    | `@#DJULIAN@ 1 JAN 4713 B.C.` | 0 | 0 |
  - `NoSortRangeRows`: each of these has `SortRange` null and `IsSortable` false: `""`, `(x)`, `@#DUNKNOWN@ 1900`, `_MARTIAN 12`, `@#DFRENCH R@ 15`, `1900?`.
  - `HugeYearHasAFiniteRange`: for `1 JAN 2147483647`, `SortRange` is not null and `EarliestJdn > 0`.
  - `SortRangeIsLazy`: reading `Kind` leaves the internal sort-range cache null; reading `SortRange` fills it.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~GedcomDateSortRangeTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** the range of one date:
  - A day gives its own JDN.
  - A month without a day gives `CalendarMath.MonthRange`.
  - A year alone gives `CalendarMath.YearRange`.
  - The year used is the astronomical one when `IsBce` is set, and `DualYear` when one is present.

  Then combine by kind:
  - `Exact`, `About`, `Calculated`, `Estimated` and `Interpreted` take the date's own range.
  - `Before` and `To` give (`long.MinValue`, latest).
  - `After` and `From` give (earliest, `long.MaxValue`).
  - `Between` and `FromTo` give (min of both earliest, max of both latest).

  Store the result in a separate immutable holder object on `ParsedDate`, published by a reference write.
- [ ] **Step 4: Run** the filter, then the full suite. Expected: PASS, zero warnings.
- [ ] **Step 5: Commit** `feat: compute Julian Day Number sort ranges for dates`

---

### Task 5: `GedcomTime` and `GedcomAge` parsing

**Files:**
- Create in `src/Gedcom.Vector/Model/Enumerations/`: `GedcomAgeKind.cs` and `AgeBound.cs`.
- Create in `src/Gedcom.Vector/Dates/`: `GedcomTimeParser.cs` and `GedcomAgeParser.cs`, each with its internal `Parsed*` class.
- Modify: `src/Gedcom.Vector/Model/Values/GedcomTime.cs`, `GedcomAge.cs` and `PublicAPI.Unshipped.txt`.
- Test: `tests/Gedcom.Vector.Tests/Dates/GedcomTimeTests.cs` and `GedcomAgeTests.cs`.

**Interfaces:**
- Produces:
  - `GedcomTime` gains:
    - `bool IsParsed`
    - `int? Hour`
    - `int? Minute`
    - `int? Second`
    - `string? Fraction` (the digits after the point)
    - `bool IsUtc`
    - `bool IsValidIn(GedcomSpecVersion)`
  - `public enum GedcomAgeKind { Empty, Duration, Child, Infant, Stillborn, Unparsed }`.
  - `public enum AgeBound { None, LessThan, GreaterThan }`.
  - `GedcomAge` gains:
    - `GedcomAgeKind Kind`
    - `AgeBound Bound`
    - `int? Years`
    - `int? Months`
    - `int? Weeks`
    - `int? Days`
    - `bool IsValidIn(GedcomSpecVersion)`
  - Both types are lazy, with value equality over their stored members only and a private copy constructor that drops the cache, the same pattern as Task 3.

- [ ] **Step 1: Write the failing tests.**
  - `TimeRows`, a `[Theory]` of Raw, then Hour, Minute, Second, Fraction, IsUtc, valid in 5.5.1 and valid in 7.0:

    | Raw | Hour | Minute | Second | Fraction | IsUtc | Valid 5.5.1 | Valid 7.0 |
    |---|---|---|---|---|---|---|---|
    | `12:34` | 12 | 34 | | | | yes | yes |
    | `1:02` | 1 | 2 | | | | yes | yes |
    | `12:34:56` | | | 56 | | | yes | yes |
    | `12:34:56.05` | | | | `"05"` | | yes | yes |
    | `12:34:56Z` | | | | | true | no | yes |
    | `12:34:56.789Z` | | | | `"789"` | true | no | yes |
    | `12:34z` | | | | | true | no | no |
  - `UnparsedTimeRows`: each has `IsParsed` false, every member null, and `IsValidIn` false for both versions. Rows: `""`, `24:00`, `12:60`, `12:5`, `12:34:60`, `12:34:56.`, `noon`.
  - `AgeRows`, a `[Theory]` of Raw, then Kind, Bound, Y, M, W, D, valid in 5.5.1 and valid in 7.0:

    | Raw | Kind | Bound | Years | Months | Weeks | Days | Valid 5.5.1 | Valid 7.0 |
    |---|---|---|---|---|---|---|---|---|
    | `10y` | Duration | None | 10 | | | | yes | yes |
    | `> 10y 3m` | Duration | GreaterThan | 10 | 3 | | | yes | yes |
    | `<1y 2m 3w 4d` | Duration | LessThan | 1 | 2 | 3 | 4 | no | yes |
    | `3w` | Duration | | | | 3 | | no | yes |
    | `CHILD` | Child | | | | | | yes | no |
    | `INFANT` | Infant | | | | | | yes | no |
    | `STILLBORN` | Stillborn | | | | | | yes | no |
    | `""` | Empty | | | | | | no | yes |
    | `10Y` | Duration | | 10 | | | | no | no |
    | `10y  3m` | Duration | | | | | | no | no |
  - `UnparsedAgeRows`: Kind `Unparsed`, and invalid in both versions. Rows: `10y 10y`, `3m 10y`, `abc`, `> CHILD`, `99999999999y`, `10`, `y`.
  - `TimeAndAgeEqualityIgnoreTheCache` and `WithDropsTheCache` for `GedcomAge`: `with { Phrase = "x" }` keeps `Raw`, and its cache is null until the next read.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~GedcomTimeTests|FullyQualifiedName~GedcomAgeTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** both parsers over spans with no allocation, except `Fraction`.
  - Time grammar: hour is 1 or 2 digits (0 to 23); minute is 2 digits (0 to 59); then optionally `:` and 2 second digits (0 to 59), optionally `.` and 1 or more digits; then optionally `Z` or `z`.
  - Age grammar: an optional bound, an optional single space, then units in `y m w d` order, separated by single spaces when strict. A keyword stands alone.
- [ ] **Step 4: Run** the filter, then the full suite. Expected: PASS, zero warnings.
- [ ] **Step 5: Commit** `feat: parse GEDCOM time and age values`

---

### Task 6: Mapper diagnostics for dates, times and ages

**Files:**
- Modify:
  - `src/Gedcom.Vector/Diagnostics/GedcomDiagnosticCode.cs` and `DiagnosticMessages.cs`.
  - `src/Gedcom.Vector/Parsing/Mapping/CommonMaps.cs`: in `DateParts`, keep the `TIME` structure (`TimeAt`); add the checks to `MapDate`.
  - `EventMaps.cs` (the `AGE` rule) and `FamilyMaps.cs` (`ReadSpouseAge`).
  - `PublicAPI.Unshipped.txt`.
- Create: `src/Gedcom.Vector/Parsing/Mapping/ValueChecks.cs`
- Test: `tests/Gedcom.Vector.Tests/Mapping/DateValueMappingTests.cs` and `tests/Gedcom.Vector.Tests/Diagnostics/DiagnosticSeverityTableTests.cs`

**Interfaces:**
- Consumes: `GedcomDate.Parsed`, `IsValidIn`, `ParsedDate.IsSortable`, `GedcomTime.IsParsed`/`IsValidIn`, `GedcomAge.Kind`/`IsValidIn`.
- Produces: codes 3011 to 3015 (Ruling 12), with these messages (tag placeholder only):
  - 3011: `"{tag} is not a date this library can read; it was kept as written."`
  - 3012: `"{tag} is not a time this library can read; it was kept as written."`
  - 3013: `"{tag} is not an age this library can read; it was kept as written."`
  - 3014: `"{tag} is not valid in this GEDCOM version or at this position; it was kept as written."`
  - 3015: `"{tag} uses a calendar or year this library cannot place in time; it has no sort range."`
- Also produces `internal static class ValueChecks`, with these methods:
  - `void CheckDate(GedcomDate date, GedcomStructure at, string typeId, MapContext context)`
  - `void CheckTime(GedcomTime time, GedcomStructure at, MapContext context)`
  - `void CheckAge(GedcomAge age, GedcomStructure at, MapContext context)`

  The position rules for `typeId` are in Ruling 11. Each value raises at most one code, in the order 3011/3012/3013, then 3014, then 3015. 3015 is raised only when the kind is not `Empty` or `PhraseOnly`.

- [ ] **Step 1: Write the failing tests.**
  - The severity table gains 3011 to 3015.
  - `DateValueMappingTests`, each building a small document and asserting the diagnostic code, its line number, and that `Raw` equals the payload exactly:
    - `UnparsedDateWarns`: 5.5.1 `2 DATE 1900?` gives 3011.
    - `LowercaseDateWarnsNotValid`: `2 DATE abt 1900` in both versions gives 3014, and Kind is `About`.
    - `VersionMismatchWarns`:
      - 7.0 `2 DATE @#DJULIAN@ 1700` gives 3014.
      - 5.5.1 `2 DATE JULIAN 1700` gives 3014.
      - 5.5.1 `2 DATE 44 B.C.` gives nothing.
    - `ExactPositionRule`:
      - `1 CHAN` / `2 DATE ABT 2000` gives 3014.
      - `2 DATE 1 JAN 2000` gives nothing.
      - `HEAD` `1 DATE JAN 2000` gives 3014.
    - `PeriodPositionRule`:
      - 7.0 `1 NO MARR` / `2 DATE BEF 1900` gives 3014.
      - `2 DATE FROM 1900 TO 1910` gives nothing.
    - `UnknownCalendarIsInfo`: 5.5.1 `2 DATE @#DUNKNOWN@ 1900` gives 3015 (Info) only.
    - `TimeChecks`:
      - `3 TIME 25:00` gives 3012, on the `TIME` line.
      - 5.5.1 `3 TIME 12:00Z` gives 3014.
    - `AgeChecks`:
      - `2 AGE abc` gives 3013.
      - 7.0 `2 AGE CHILD` gives 3014.
      - 5.5.1 `2 AGE 3w` gives 3014.
      - A family event `3 AGE` under `2 HUSB` is checked the same way.
    - `EmptySevenDateWithPhraseIsQuiet`: 7.0 `2 DATE` / `3 PHRASE unknown` gives no diagnostic, and Kind is `PhraseOnly`.
    - `MessagesHoldNoPayload`: for every row above, the message does not contain the payload text.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~DateValueMappingTests|FullyQualifiedName~DiagnosticSeverityTableTests"`. Expected: FAIL.
- [ ] **Step 3: Implement.**
  - `MapDate` calls `ValueChecks.CheckDate(result, date, scope.TypeId, scope.Context)` after it builds the date, and `CheckTime` for its time, at `parts.TimeAt`.
  - The two `AGE` sites call `CheckAge`.
  - Checks run only when the value is mapped. A date kept whole as an extension is not checked.
- [ ] **Step 4: Run** the full suite and `dotnet build -c Release`. Expected: PASS, zero warnings.
- [ ] **Step 5: Benchmarks (controller).** Run `tools/Run-Benchmarks.ps1 -Label "Plan 4 Task 6"` on an idle machine. The review reports `MeasureReadingDocument`'s delta from 19.6 ms / 14.3 MB, and any 1.3.2 row over +10% after a same-session rerun at `08070d2`.
- [ ] **Step 6: Commit** `feat: report unreadable and non-conforming dates, times and ages`, plus `docs: record Plan 4 Task 6 benchmarks` for the history row.

---

### Task 7: Date smoke files, AOT parity and close-out

**Files:**
- Create: `tests/corpus/smoke/dates-551.ged` and `tests/corpus/smoke/dates-70.ged`. Both are hand-written and fictional.
- Modify:
  - `tests/corpus/smoke/README.md`.
  - `tests/Gedcom.Vector.AotSmoke/Program.cs` (`--model` output).
  - `tests/Gedcom.Vector.Tests/Corpus/SmokeCorpusMappingTests.cs`.
  - `docs/benchmarks/history.md`.
  - `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`.

**Interfaces:**
- Consumes: everything above.

- [ ] **Step 1: Write the smoke files.**
  - Each file is a valid document for its version, with a header, a `TRLR` and three or four individuals.
  - Their events carry one date of every kind that is valid in that version:
    - every prefix;
    - all four calendars;
    - an epoch;
    - for 5.5.1 only: a dual year, `INT` and a `(phrase)`;
    - for 7.0 only: `PHRASE` and an empty `DATE` with `PHRASE`;
    - exactly one unknown-calendar date (`@#DUNKNOWN@` in 5.5.1, `_MARTIAN` in 7.0).
  - Each file also has a `CHAN` date with `TIME`, and ages of every kind valid in that version.
  - Add the README rows.
- [ ] **Step 2: Write the failing test** `DateSmokeFilesAreClean`. Reading each file gives no 3011 to 3014 diagnostic, exactly one 3015, and every individual event date with `Kind` neither `Unparsed` nor `Empty` except the deliberate ones. Run it, fix the files until it passes.
- [ ] **Step 3: Extend `--model`.** After the object lines, write one line per individual and family event, in document order:

  `Date <Kind> <calendar Known or '?'> <EarliestJdn or '-'> <LatestJdn or '-'> <Age Kind or '-'>`

  These are derived numbers only, never `Raw`. Run `tools/Compare-AotJit.ps1` (with `vswhere` on PATH). Expected: every comparison matches, with the count increased by the two new files, and no IL warnings.
- [ ] **Step 4: Close-out.** Run the full suite, `dotnet build -c Release`, the em-dash check over the branch diff, and `tools/Run-Benchmarks.ps1 -Label "Plan 4 close-out"`, applying the drift rule.
  - Mark the roadmap Plan 4 row Done, with the date and commit.
  - Add a "Carried from Plan 4" list. It must include:
    - Plan 5: rewrite a date, time or age into canonical form when its `Raw` is not valid in the target version (Ruling 7).
    - Plan 5: merge `TextPhrase` into `PHRASE` on upgrade (Ruling 2).
    - Plan 8: date parse cost at read time (Ruling 1).
    - Plan 8 release notes:
      - `TextPhrase`;
      - `GedcomDateKind.Empty`;
      - `DateSortRange`;
      - the calendar as `GedcomEnumValue<GedcomCalendar>`;
      - the French leap years;
      - codes 3011 to 3015.
- [ ] **Step 5: Commit**:
  - `test: add date smoke files and AOT date summary`
  - `docs: mark plan 4 complete and carry its follow-ups`
