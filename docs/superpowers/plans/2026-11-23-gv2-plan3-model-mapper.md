# Gedcom.Vector 2.0 Plan 3: Typed Model and Mapper Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Map every level-0 record that Plan 2's pipeline reads into the typed, version-neutral model of design section 6.3, so that every GEDCOM 5.5.1 and 7.0 structure lands in a modelled member or, verbatim and in place, in an extension, with a diagnostic wherever the file breaks the spec. A test against FamilySearch's machine-readable 7.0 spec and a hand-written 5.5.1 table proves that every structure type is covered.

**Architecture:** `GedcomDocumentReader` hands each decoded record to a new `GedcomModelMapper`. The mapper is table driven: one `StructureMap<T>` per model type lists its child rules (tag, version, structure type id, cardinality, pointer target, map delegate) in the spec's documented order. Plan 5's writer adds a write delegate to the same rules, so read and write cannot drift. Any child without a matching rule is kept as a `GedcomExtension` with its sibling index. Pointers are collected while mapping and checked against the record index at the end. A mapping-accounting mode records, for every structure, whether it was modelled or kept as an extension. The 1.3.2 pipeline is untouched and still serves the public API until Plan 6.

**Tech Stack:** .NET 10, C# latest, xUnit 2.9, `Xunit.SkippableFact`, BenchmarkDotNet 0.15.8, PowerShell 7.

**Spec:** `docs/superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md`: sections 6.2 steps 4 and 5, 6.3 (whole), 6.4 (only the `GedcomDate`, `GedcomTime` and `GedcomAge` shapes the model references), 7 (spec coverage test, accounting, privacy), 8 (benchmarks). Roadmap: `docs/superpowers/plans/2026-11-21-gv2-roadmap.md`, the Plan 3 row and "Carried from Plan 2".

## Global Constraints

- Target `net10.0` only. `TreatWarningsAsErrors=true`. A warning is a bug and is never suppressed with `NoWarn` or `#pragma`.
- `IsAotCompatible=true`, zero `IL2xxx`/`IL3xxx`. No reflection, no `Enum.Parse`/`Enum.GetName` on model enums (tag tables are hand-written `switch` code), no `Regex` in new code, no LINQ on mapping paths.
- Library dependencies are limited to the existing `Microsoft.Extensions.*` 10.0.x packages.
- Every public API addition goes into `src/Gedcom.Vector/PublicAPI.Unshipped.txt`. `PublicAPI.Shipped.txt` is never edited. (`dotnet format analyzers --diagnostics RS0016` can add the entries. Check the result by hand.)
- Model types live in `namespace Gedcom.Vector.Model`. They are `public sealed class` (abstract for bases), with settable properties, `List<T>` collections initialised empty (never null), and XML docs that name the GEDCOM tag and the 7.0 structure type (and the 5.5.1 structure name where it differs). Folders under `Model/` (`Values/`, `Enumerations/`, `Structures/`, `Records/`) are for navigation only. The namespace stays `Gedcom.Vector.Model`.
- Mapping code is `internal`, in `src/Gedcom.Vector/Parsing/Mapping/`, `namespace Gedcom.Vector.Parsing.Mapping`.
- An optional single value is `T?` (`GedcomEnumValue<T>?`, `string?`, `int?`). A pointer is stored verbatim, `@` delimiters included, exactly like `GedcomRecord.Xref`.
- Diagnostics never contain payload values. Messages may name tags, xrefs, line numbers and counts only (spec section 7). Every tag passed to a diagnostic goes through `DiagnosticArguments.SafeTag`.
- Nothing is lost: every structure the reader produces ends up in a modelled member or a `GedcomExtension`, and the model-accounting test proves it. A modelled single-valued member is never overwritten.
- The 1.3.2 behaviour does not change: `GedcomImportAdapter`, `StreamingGedcomParser`, `GedcomExportWriter` and their tests are untouched.
- Private file: `GEDCOM_VECTOR_PRIVATE_CORPUS` is a list of explicit file paths. **No private-corpus run happens in this plan unless the user has named that list in the session.** Never copy, print or commit its content. Failures report file index, xrefs, tag paths and line numbers only.
- No em-dashes in any file, comment, commit message or doc.
- Commits use conventional prefixes and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Tests pass and the build is warning-free before every commit. Every regression found gets a test. Test names are PascalCase without underscores (CA1707).
- Benchmarks: after every task that changes a measured path, the controller runs `tools/Run-Benchmarks.ps1 -Label "Plan 3 Task N"`. A 1.3.2 row over +10% is raised in that task's review after a same-session rerun at the baseline commit (machine drift rule, roadmap). `MeasureReadingDocument` grows by design as the model fills in; each review reports its delta from the previous row and its allocation, and Plan 8 owns its optimisation.

## Rulings made while writing this plan (for the user to check)

1. **Scalars carry no `SourceOrder`.** Design 6.3 puts `SourceOrder` on elements and extensions. A single-value member (`Sex`, `EventDetail.Cause`, a `GedcomDate`) and a list of strings (`Contact.Phones`, `NamePieces.Givens`) are not elements and have no order. Plan 5's writer emits scalar members first, in spec order, then elements and extensions merged by `SourceOrder`. Cost if wrong: an extension that sat before a scalar, such as `_UID` before `SEX`, moves after it on export. It stays under the same parent, and GEDCOM gives the order no meaning. An order map per element can be added later without breaking the API.
2. **A standard tag is mapped only where the source version defines it.** A 7.0-only tag in a 5.5.1 file, or a 5.5.1-only tag in a 7.0 file, becomes an extension with Info diagnostic `UnmodelledStandardTag`. That keeps same-version round trips exact, as the 5.5.1 writer would otherwise drop it. Cost: such tags are not typed.
3. **A scalar rule whose structure has substructures the model cannot hold** (`2 DATE 1900` with `3 _QUAL x`) keeps the whole structure as an extension, with Warning `UnexpectedSubstructure`. The typed member stays unset. Cost: rare files lose the typed value but keep every line.
4. **An integer or enumeration payload that does not parse** stays typed where it can. An enumeration keeps `Raw` with `Known = null` and a Warning, except `_`-prefixed values and 5.5.1 parenthesised role descriptors, which raise no diagnostic. An integer payload (`HEIGHT`, `SUBN.ANCE`) that does not parse keeps the whole structure as an extension, with Warning `InvalidPayload`.
5. **Event payloads are kept as text.** `IndividualEvent`, `FamilyEvent` and the attributes carry `Value` (the payload verbatim). `Occurred` is a convenience property: true exactly when `Value == "Y"`, and setting it writes `"Y"` or `null`. `1 BIRT born at home` keeps its text, with Warning `InvalidPayload`, and is still mapped.
6. **`GedcomDate` carries `Time` and `Phrase`.** This plan creates minimal `GedcomDate(Raw)`, `GedcomTime(Raw)` and `GedcomAge(Raw)` records with `Phrase` and `Time` where the spec has those substructures. Plan 4 adds parsing to the same types, and runs after this plan, not in parallel, to avoid two plans editing them. `ChangeDate` and `CreationDate` therefore have `Date` only, not a separate `Time` as the design table lists.
7. **Family `NCHI`, `RESI` and `FACT` are `FamilyAttributeStructure`s** (CA1711 forbids the suffix `Attribute`) in both versions (one version-neutral model). The design's `Family.ChildCount` (5.5.1 `NCHI`) is not added. `FamilyEventKind` does not include `RESI`.
8. **Enumeration parsing ignores case.** `Raw` keeps the original spelling, so `1 SEX m` round-trips as `m` and still reads as `Sex.Male`. Tag tables accept the 5.5.1 spellings (`PRE-1970`, `DNS/CAN`) beside the 7.0 ones (`PRE_1970`, `DNS_CAN`).
9. **`LineWithoutLevelUnplaced` becomes a Warning** (carried from Plan 2), because its text is now kept in a placeholder record.
10. **A list-of-enumeration payload** (`DATA.EVEN`, `RESN`): `RESN` is one `GedcomEnumValue<Restriction>` whose `Known` combines the recognised flags and whose `Raw` is the exact text. `DATA.EVEN` is a `List<GedcomEnumValue<EventAttributeType>>` split at commas and trimmed. Plan 5 writes it back as `", "`-joined, so only spacing can change.

## Review Focus

1. **A single-valued tag repeated** (two `SEX`, two `DATE` under one `BIRT`): the first is mapped, the second is kept as an extension with `CardinalityExceeded`, and nothing is overwritten. Tests in Task 3 (generic) and Task 10.
2. **An extension under a standard scalar tag** (`2 DATE 1900` with `3 _QUAL x`, `2 PAGE` with `3 _LINK`): the whole standard structure is kept as an extension with `UnexpectedSubstructure` and every line is accounted for. Tests in Task 3 and Task 11.
3. **A standard tag from the other version** (`2 PHRASE` in a 5.5.1 file, `1 AFN` in a 7.0 file): extension plus `UnmodelledStandardTag`, never mapped then dropped. Tests in Task 3 and Task 7.
4. **A payload of the wrong kind** (`1 FAMC Smith family`, `2 PLAC @P1@`, `1 HUSB` with no pointer): extension plus `InvalidPayload`. Tests in Task 3 and Task 10.
5. **Ancestry-style interleaved extensions** (`_APID` between `PAGE` and `DATA` under a `SOUR` citation; `_MILT` between `BIRT` and `DEAT`): every element's and extension's `SourceOrder` equals its index among the parent's children. Tests in Task 8 and Task 11.

---

### Task 1: Plan 2 carried items

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/GedcomStructureReader.cs`, `src/Gedcom.Vector/Parsing/GedcomDocumentReader.cs`, `src/Gedcom.Vector/Diagnostics/DiagnosticMessages.cs`, `src/Gedcom.Vector/Diagnostics/GedcomDiagnosticCode.cs` (1004 doc text)
- Create: `src/Gedcom.Vector/Diagnostics/DiagnosticArguments.cs` (moved out of `GedcomStructureReader.cs`, same namespace change to `Gedcom.Vector.Diagnostics`), `tests/Gedcom.Vector.Tests/CorpusPaths.cs`
- Test: `tests/Gedcom.Vector.Tests/Diagnostics/DiagnosticSeverityTableTests.cs`, existing `Parsing/*Tests.cs`, `Model/StructureAssert.cs`, `Corpus/PrivateCorpus.cs`, `Corpus/LineAccountingTests.cs`

**Interfaces:**
- Produces: `CorpusPaths.Smoke` (the smoke corpus directory, found by walking up from `AppContext.BaseDirectory` to the repo root) and `CorpusPaths.SmokeFiles(string pattern = "*.ged")`. Every existing test that builds a corpus path uses it.

- [ ] **Step 1: Write the failing tests**:
  - `EveryCodeHasTheDocumentedSeverity`: a literal table of every code to its severity, matching the `GedcomDiagnosticCode` XML docs, with 1004 now `Warning`. It fails if a code is missing from the table.
  - `NullTagRendersAsQuestionMark`.
  - `StructureAssert` tests for the xref, pointer-flag, extension-URI and child-count branches. The tag-differs message names both tags.
  - `AnselCombiningMarkBeforeContIsNotComposedAcrossTheBreak`: a mark ending a line followed by `CONT` stays a separate mark before `\n`, pinned to the current output.
  - Version and codec rows not yet covered: `7.1` reads as 7.0, `5.5.5` as 5.5.1, an empty `VERS` gives `UnknownVersion`, and `Encode`/`Decode` of `@` alone and of `@@` alone in both versions.
  - `FirstLineAtFollowedByConcAtKeepsBothAts`: 5.5.1 `1 NOTE @` then `2 CONC @x` gives Value `@@x`.
  - `UnplacedTextPlaceholderIsNotDecoded`: level-less text `@@x` and `@I1@` before any record keep their exact text, and `ValueIsPointer` is false.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~DiagnosticSeverityTableTests|FullyQualifiedName~GedcomStructureReaderTests|FullyQualifiedName~GedcomDocumentReaderTests|FullyQualifiedName~GedcomValueCodecTests"`. Expected: the new tests fail, for the two bugs and the 1004 severity.
- [ ] **Step 3: Implement**:
  - Fix the two bugs. A value is decoded exactly once, per physical line, so folding never creates a new leading `@@`. Placeholder (tag `""`) values are never decoded and never pointers.
  - Change 1004 to Warning.
  - Move `DiagnosticArguments`.
  - Add `CorpusPaths`.
  - Wrap `File.ReadAllBytes` in `PrivateCorpus` so an IO error reports `file #N`, not the path.
  - In `LineAccounting`'s XML summary, document that every `Structure`/`Folded` disposition points at a structure reachable from the document.
- [ ] **Step 4: Run** the full suite and `dotnet build -c Release`. Expected: PASS, zero warnings.
- [ ] **Step 5: Commit** `fix: decode each value once per line and keep placeholder text verbatim`

---

### Task 2: Value types and enumerations

**Files:**
- Create under `src/Gedcom.Vector/Model/Values/`: `GedcomEnumValue.cs`, `GedcomDate.cs`, `GedcomTime.cs`, `GedcomAge.cs`
- Create under `src/Gedcom.Vector/Model/Enumerations/`: one file per enum below, plus internal `GedcomEnumTables.cs`
- Modify: `PublicAPI.Unshipped.txt`
- Test: `tests/Gedcom.Vector.Tests/Model/GedcomEnumValueTests.cs`, `Model/ValueTypeTests.cs`

**Interfaces:**
- Produces (public):
  - `readonly record struct GedcomEnumValue<TEnum>(TEnum? Known, string Raw) where TEnum : struct, Enum`, with:
    - `bool IsKnown`.
    - `static GedcomEnumValue<TEnum> FromKnown(TEnum value)`: `Raw` is the canonical 7.0 tag. For `[Flags]` `Restriction` it is the tags joined by `", "` in declaration order.
    - `static GedcomEnumValue<TEnum> Parse(string raw)`: case-insensitive. Unknown text gives `Known = null`. For `Restriction`, the comma-separated tokens are combined and `Known` is null only when no token is recognised.
    - `override string ToString() => Raw`.
    - The tag table comes from `GedcomEnumTables.Get<TEnum>()`, which branches on `typeof(TEnum) == typeof(X)` (AOT-safe) and throws `NotSupportedException` for other enums.
    - Plus an internal `bool HasUnknownToken` used by the mapper for the `UnknownEnumValue` warning.
  - `sealed record GedcomDate(string Raw) { string? Phrase { get; init; } GedcomTime? Time { get; init; } }`
  - `sealed record GedcomTime(string Raw)`
  - `sealed record GedcomAge(string Raw) { string? Phrase { get; init; } }`
  - Enums, with member name and tag (canonical first, then accepted aliases):
    - `Sex`: Male `M`, Female `F`, Other `X`, Unknown `U`.
    - `Restriction` `[Flags]`: None 0, Confidential `CONFIDENTIAL` 1, Locked `LOCKED` 2, Privacy `PRIVACY` 4.
    - `Pedigree`: Adopted, Birth, Foster, Sealing, Other.
    - `ChildLinkStatus`: Challenged, Disproven, Proven.
    - `OrdinanceStatus`: Bic, Canceled, Child, Cleared (5.5.1 `CLEARED`), Completed, Dns, DnsCan `DNS_CAN`/`DNS/CAN`, Excluded, Infant, Pre1970 `PRE_1970`/`PRE-1970`, Qualified (5.5.1), Stillborn, Submitted, Uncleared.
    - `NameType`: Aka, Birth, Immigrant, Maiden, Married, Professional, Other.
    - `AssociationRole`: Child `CHIL`, Clergy, Father `FATH`, Friend, Godparent `GODP`, Husband `HUSB`, Mother `MOTH`, Multiple, Neighbor `NGHBR`, Officiator, Parent, Spouse `SPOU`, Wife, Witness `WITN`, Other.
    - `Medium`: Audio, Book, Card, Electronic, Fiche, Film, Magazine, Manuscript, Map, Newspaper, Photo, Tombstone, Video, Other.
    - `DataQuality`: Unreliable `0`, Questionable `1`, Secondary `2`, Direct `3`.
    - `AdoptingParent`: Husband `HUSB`, Wife `WIFE`, Both `BOTH`.
    - `IndividualEventKind`: Adoption ADOP, Baptism BAPM, BarMitzvah BARM, BasMitzvah BASM, Birth BIRT, Blessing BLES, Burial BURI, Census CENS, Christening CHR, AdultChristening CHRA, Confirmation CONF, Cremation CREM, Death DEAT, Emigration EMIG, FirstCommunion FCOM, Graduation GRAD, Immigration IMMI, Naturalization NATU, Ordination ORDN, Probate PROB, Retirement RETI, Will WILL, Event EVEN.
    - `IndividualAttributeKind`: Caste CAST, PhysicalDescription DSCR, Education EDUC, IdNumber IDNO, Nationality NATI, ChildCount NCHI, MarriageCount NMR, Occupation OCCU, Property PROP, Religion RELI, Residence RESI, SocialSecurityNumber SSN, Title TITL, Fact FACT.
    - `FamilyEventKind`: Annulment ANUL, Census CENS, Divorce DIV, DivorceFiled DIVF, Engagement ENGA, MarriageBanns MARB, MarriageContract MARC, MarriageLicense MARL, Marriage MARR, MarriageSettlement MARS, Event EVEN.
    - `FamilyAttributeKind`: ChildCount NCHI, Residence RESI, Fact FACT.
    - `EventAttributeType`: the union of the individual and family event and attribute tags. It is used for `DATA.EVEN`, `SOUR.EVEN` and `NO`; `CENS` and `EVEN` appear once each.
    - `NameVariantKind`: Phonetic, Romanised, Translation.
    - `IdentifierKind`: Refn, Uid, Exid, Rin, Afn, Rfn.
    - `LdsOrdinanceKind`: Bapl, Conl, Endl, Inil, Slgc, Slgs.

- [ ] **Step 1: Write the failing tests**:
  - `ParseIsCaseInsensitiveAndKeepsRaw` (`"m"` gives Male, Raw `"m"`).
  - `UnknownValueKeepsRaw` (`"_NB"` gives Known null, Raw `"_NB"`).
  - `FromKnownUsesCanonicalTag` (every member of every enum round-trips through `FromKnown` and `Parse`, checked by iterating `Enum.GetValues<T>()` in the test).
  - `AliasesParse` (`PRE-1970`, `DNS/CAN`).
  - `RestrictionCombinesTokens` (`"CONFIDENTIAL, LOCKED"` gives both flags; `"LOCKED, _X"` gives Locked with `HasUnknownToken`).
  - `UnsupportedEnumThrows`.
  - `DateRecordsCompareByValue`.
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~GedcomEnumValueTests|FullyQualifiedName~ValueTypeTests"`. Expected: compile failure.
- [ ] **Step 3: Implement** the types, the tables as `switch` expressions, XML docs (the `Sex.Other` doc quotes the 7.0 meaning of `X`), and the PublicAPI entries.
- [ ] **Step 4: Run** the tests and the Release build. Expected: PASS, zero warnings.
- [ ] **Step 5: Commit** `feat: add GedcomEnumValue, the model enumerations and the date, time and age values`

---

### Task 3: Mapping core, model accounting and reader wiring

**Files:**
- Create in `src/Gedcom.Vector/Parsing/Mapping/`: `MapContext.cs`, `StructureMap.cs` (with `ChildRule<T>`), `GedcomVersions.cs`, `RecordKind.cs`, `MappingAccounting.cs`, `GedcomModelMapper.cs`, `MappingRegistry.cs`
- Create: `src/Gedcom.Vector/Model/Records/GedcomRecord.cs`, shells `Model/Records/Header.cs`, `Individual.cs`, `Family.cs`, `SourceRecord.cs`, `RepositoryRecord.cs`, `SharedNoteRecord.cs`, `MultimediaRecord.cs`, `SubmitterRecord.cs`, `SubmissionRecord.cs`, and shells `Model/Structures/Identifier.cs`, `ChangeDate.cs`, `CreationDate.cs`, `NoteStructure.cs` (the area tasks fill these files in)
- Modify: `GedcomDocumentReader.cs`, `GedcomReadOptions.cs`, `Model/GedcomDocument.cs`, `Diagnostics/GedcomDiagnosticCode.cs`, `Diagnostics/DiagnosticMessages.cs`, `PublicAPI.Unshipped.txt`, the Plan 2 tests that inspect raw records (`GedcomDocumentReaderTests`, `LineAccountingTests`, `GedcomStructureTextTests`, `DiagnosticPrivacyTests`; set `MapModel = false` where a test reads `ExtensionRecords` for standard tags), `tests/Gedcom.Vector.Benchmarks/ParserBenchmarks.cs` (`MeasureReadingStructures` sets `MapModel = false`)
- Test: `tests/Gedcom.Vector.Tests/Mapping/MappingCoreTests.cs`, helper `tests/Gedcom.Vector.Tests/Mapping/MappingTestReader.cs`, `Corpus/LineAccountingTests.cs` (model accounting added)

**Interfaces:**
- Produces (public): `abstract class GedcomRecord : GedcomElement { string Xref; List<Identifier> Identifiers; ChangeDate? Change; CreationDate? Creation; List<NoteStructure> Notes; }`. `Identifier`, `ChangeDate`, `CreationDate` and `NoteStructure` are declared here as empty `public sealed class X : GedcomElement` shells, so the base compiles. Tasks 7 and 8 fill them in. `GedcomDocument` gains every list and property of design 6.3's document root. `Header` and the record types are created here as empty shells (`Header : GedcomElement`; `Individual`, `Family`, `SourceRecord`, `RepositoryRecord`, `SharedNoteRecord`, `MultimediaRecord`, `SubmitterRecord`, `SubmissionRecord` : `GedcomRecord`). Their members arrive in their area tasks.
- Produces (public) diagnostic codes, with templates in `DiagnosticMessages` (`{tag}` is the only interpolation):
  - `UnmodelledStandardTag = 3001` (Info): "A standard tag {tag} is not defined at this position in this GEDCOM version; it was kept as an extension."
  - `CardinalityExceeded = 3002` (Warning): "{tag} appeared more often than allowed here; the extra occurrence was kept as an extension."
  - `UnexpectedSubstructure = 3003` (Warning): "{tag} has substructures the model does not hold at this position; the whole structure was kept as an extension."
  - `UnknownEnumValue = 3004` (Warning): "{tag} has a value outside its enumeration; the value was kept as written."
  - `InvalidPayload = 3005` (Warning): "{tag} has a payload of the wrong kind; it was kept as written."
  - `DanglingPointer = 3006` (Warning): "A pointer in {tag} names no record; it was kept as written."
  - `PointerTargetMismatch = 3007` (Warning): "A pointer in {tag} names a record of the wrong type; it was kept as written."
  - `DuplicateXref = 3008` (Warning): "A {tag} record reuses an earlier record's cross-reference identifier; both records were kept."
  - `MissingRecordXref = 3009` (Warning): "A {tag} record has no cross-reference identifier; it was mapped with an empty one."

  `Line` is the structure's `SourceLine`, `RecordXref` is the enclosing record's xref, and `TagPath` is the dot path from the record.
- Produces (internal):
  - `[Flags] enum GedcomVersions { V551 = 1, V70 = 2, Both = 3 }`.
  - `enum RecordKind { Individual, Family, Source, Repository, SharedNote, Multimedia, Submitter, Submission, Extension }`.
  - `ChildRule<T>`: `Tag`, `TypeId` (the child's structure type id: the 7.0 URI after `https://gedcom.io/terms/v7/`, for example `INDI-NAME`, or `g551-` plus a name for a 5.5.1-only structure, for example `g551-FONE`), `Versions`, `Under` (`string[]?`, the parent type ids it applies to; null means every type the map serves), `Single`, `Pointer` (`PointerShape { None, Required, Optional }`, where Optional is 5.5.1 `NOTE`/`SOUR`/`OBJE`/`REPO` that may be text, inline or empty), `Target` (`RecordKind?`), and `Map` (`delegate void ChildMapper<T>(T parent, GedcomStructure child, MapScope scope)`, where `MapScope` carries the context, the child's sibling index and the child's type id).
  - `StructureMap<T>`:
    - It is built once, in a static field, from fluent `Add(...)` calls. Rules are declared in the order the 7.0 `grammar.gedstruct` block lists that structure's substructures, with 5.5.1-only rules after them. Plan 5 relies on this order.
    - `void MapChildren(T target, GedcomStructure structure, string typeId, MapContext context, Action<T, GedcomExtension> keepExtension)`.
    - For each child at index `i`, MapChildren finds the rule by tag, version and `Under`. If there is none, the child is kept as an extension with `SourceOrder = i`, plus 3001 when the tag is non-empty and does not start with `_`.
    - A `Single` rule already used for this parent: extension plus 3002 (tracked in a stack-allocated bool span per call).
    - A pointer shape mismatch (`Required` with a non-pointer value, or `None` with a pointer): extension plus 3005.
    - Otherwise the rule's `Map` runs.
  - `MapContext` (one per document read): `Version`, `Diagnostics`, `Accounting` (nullable), the record xref and tag path stack, and these helpers. Every map delegate uses them, so each structure is recorded exactly once:
    - `TElement Element<TElement>(GedcomStructure child, MapScope scope, TElement element, StructureMap<TElement> map)`: sets `SourceOrder`, records Modelled, pushes the tag, maps children, pops.
    - `bool Leaf(GedcomStructure child, GedcomElement parent, MapScope scope, ReadOnlySpan<string> allowedSubTags)`: true and records the child and its allowed leaf substructures as Modelled when every substructure's tag is allowed, appears once and has no children. Otherwise it keeps the whole child as an extension of `parent` with 3003 and returns false.
    - `GedcomEnumValue<TEnum> Enum<TEnum>(GedcomStructure child)`: parses and raises 3004 per Ruling 4.
    - `void Pointer(string xref, RecordKind expected, GedcomStructure at)`: queues the pointer for Task 4.
  - `MappingAccounting`: `void Record(GedcomStructure structure, MappingDisposition kind)` with `MappingDisposition { Modelled, Extension }`, using a reference-equality dictionary. A second record of the same structure throws `InvalidOperationException`. `IReadOnlyList<GedcomStructure> Records` keeps every raw level-0 record for the test.
  - `GedcomModelMapper(GedcomDocument document, MapContext context)` with `void MapRecord(GedcomStructure record, int index)` and `void Complete()`. Dispatch is a `StructureMap<GedcomDocument>` whose extension sink adds an `ExtensionRecord`. `TRLR` is recorded as Modelled with no member, and a second `TRLR`, `HEAD` or `SUBN` gives 3002. Until an area task registers a record rule, that record stays an `ExtensionRecord`.
  - `GedcomReadOptions.MapModel` (default true). `GedcomReadResult` gains `MappingAccounting? ModelAccounting`. `RecordLineAccounting` also turns on model accounting. Placeholder records read before the header slot go straight to `ExtensionRecords`. `ExtensionRecord.SourceOrder` stays the record's index among all level-0 records, so a separate counter replaces `ExtensionRecords.Count`.
- Produces (test helper): `MappingTestReader.Read(string body, GedcomSpecVersion version, bool assertAccounted = true)`.
  - It wraps `body` in a minimal header for the version (`0 HEAD`, `1 GEDC`, `2 VERS 7.0` or `5.5.1`, plus `2 FORM LINEAGE-LINKED` and `1 CHAR UTF-8` for 5.5.1) and `0 TRLR`.
  - It reads with accounting on and returns the `GedcomReadResult`.
  - When `assertAccounted` is set, it calls `ModelAssert.FullyAccounted(result)`. That walks every raw record: an Extension disposition covers its subtree (no descendant may be recorded); a Modelled one requires every child to be recorded too; a missing record fails with the tag path and line, never values.

- [ ] **Step 1: Write the failing tests** in `MappingCoreTests`. They use a test-only `StructureMap<Probe>` over a test `Probe : GedcomElement`, so the core is proved before any real record exists:
  - `UnmatchedChildBecomesExtensionWithItsIndex`.
  - `StandardTagWithoutRuleRaisesUnmodelledStandardTag`, while an underscore tag raises nothing.
  - `RuleForOtherVersionIsIgnored` (Review Focus 3).
  - `SecondSingleBecomesExtensionWithCardinalityExceeded` (Review Focus 1).
  - `LeafWithUnexpectedChildIsKeptWhole` (Review Focus 2).
  - `PointerShapeMismatchIsKeptAsExtension` (Review Focus 4).
  - `EveryStructureIsRecordedOnce` (`Record` twice throws).
  - `UnknownRecordsStayExtensionRecordsInOrder`.
  - `TrailerIsModelled`.
  - In `LineAccountingTests`, `ModelAccountsForEverySmokeStructure` (model accounting over every smoke file).
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~MappingCoreTests|FullyQualifiedName~LineAccountingTests"`. Expected: compile failure.
- [ ] **Step 3: Implement** the core, wire it into `GedcomDocumentReader`, add the codes and the PublicAPI entries, and set `MapModel = false` in the Plan 2 tests listed above.
- [ ] **Step 4: Run** the full suite and the Release build. Expected: PASS, zero warnings, the same test count plus the new ones.
- [ ] **Step 5: Commit** `feat: add the table-driven model mapper core with model accounting`

---

### Task 4: Pointer resolution and the record index

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/Mapping/GedcomModelMapper.cs`, `MapContext.cs`
- Test: `tests/Gedcom.Vector.Tests/Mapping/PointerResolutionTests.cs`

**Interfaces:**
- Consumes: `MapContext.Pointer`, `RecordKind`.
- Produces:
  - While mapping, `MapRecord` adds each record's xref to an index (`Dictionary<string, RecordKind>`, ordinal, pre-sized 1024), extension records included as `RecordKind.Extension`.
  - A repeated xref raises 3008 on the later record. The first entry stays.
  - A record with an empty xref whose spec requires one raises 3009.
  - `Complete()` checks every queued pointer:
    - `@VOID@` is accepted.
    - A pointer missing from the index raises 3006.
    - A pointer to a different kind raises 3007.
    - Diagnostics carry the line, record xref and tag path of the pointing structure.
  - Tests drive this through `MapContext` and `GedcomModelMapper` with test records, because no real record type is mapped yet. Tasks 7 to 13 queue their pointers through the same call.

- [ ] **Step 1: Write the failing tests**: `VoidPointerIsAccepted`, `MissingTargetRaisesDanglingPointer`, `WrongKindRaisesPointerTargetMismatch`, `ForwardPointerResolves` (target defined after the pointer), `DuplicateXrefKeepsFirstAndWarns`, `DiagnosticsNameXrefAndPathNotValues`.
- [ ] **Step 2: Run** `dotnet test --filter FullyQualifiedName~PointerResolutionTests`. Expected: FAIL.
- [ ] **Step 3: Implement**.
- [ ] **Step 4: Run** the suite and the Release build. Expected: PASS, zero warnings.
- [ ] **Step 5: Commit** `feat: resolve pointers against the record index after mapping`

---

### Task 5: AOT model mode and the document reading benchmark

**Files:**
- Modify: `tests/Gedcom.Vector.AotSmoke/Program.cs`, `tools/Compare-AotJit.ps1`, `tests/Gedcom.Vector.Benchmarks/ParserBenchmarks.cs`, `docs/benchmarks/baseline.json` (add `MeasureReadingDocument` with no gate reference, which the script must accept)

**Interfaces:**
- Produces:
  - `Gedcom.Vector.AotSmoke <in> <out> --model` reads `.ged` input with `MapModel = true`.
    - It writes to `<out>`, one line per mapped object in document order, `record-kind xref SourceOrder` followed by the extension count. No values are written.
    - It prints to stdout `SourceVersion`, then one `Count=<list> <n>` line per document list in the order declared on `GedcomDocument`, then `Extensions=<total extension count across the model>`, then `Diagnostic=GV<code> line <n>` per diagnostic.
    - The counts walk the model through `StructureMap`-independent code: plain loops over the public model.
  - `Compare-AotJit.ps1` adds the `--model` run for every `.ged` corpus file.
  - Benchmark `MeasureReadingDocument` is the same workload as `MeasureReadingStructures` with `MapModel = true`.

- [ ] **Step 1: Implement** the mode, the script rows and the benchmark.
- [ ] **Step 2: Run** `pwsh tools/Compare-AotJit.ps1 -Rid win-x64` with `${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer` prepended to PATH. Expected: every comparison matches, no IL warnings.
- [ ] **Step 3: Run** the suite and the Release build. Expected: PASS, zero warnings.
- [ ] **Step 4: Commit** `ci: gate the model mapper in the AOT comparison and benchmark document reading`

---

### Task 6: Spec coverage harness

**Files:**
- Create: `tests/spec/gedcom70/` (`substructures.tsv`, `enumerations.tsv`, `enumerationsets.tsv`, `payloads.tsv`, `cardinalities.tsv`, and `SOURCE.md`, which records the repository `FamilySearch/GEDCOM`, path `extracted-files/`, commit `240a1dde6243e9da80678e1090c8106831144e7d`, the Apache-2.0 license, and the SHA-256 of each file)
- Create: `tests/spec/gedcom551/substructures.tsv` (hand-written; columns `superstructure`, `tag`, `structure`, plus `enumerations.tsv` for the 5.5.1 enumerated values the model types), and `tests/spec/gedcom551/SOURCE.md` naming the 5.5.1 specification document it was derived from
- Create: `tests/spec/pending-gedcom70.txt`, `tests/spec/pending-gedcom551.txt` (one `superstructure<TAB>tag` row per uncovered row; initially every row except the ones Task 3 covers)
- Modify: `tests/Gedcom.Vector.Tests/Gedcom.Vector.Tests.csproj` (copy `tests/spec/**` to the output)
- Modify: `src/Gedcom.Vector/Parsing/Mapping/MappingRegistry.cs` (from Task 3) gains `internal static bool Covers(string superstructureId, string tag, GedcomVersions version, out ChildRule? rule)`. Each `StructureMap` registers the type ids it serves, and the document map serves `""`.
- Test: `tests/Gedcom.Vector.Tests/Spec/SpecCoverageTests.cs`

**Interfaces:**
- Fetch the 7.0 files with `gh api "repos/FamilySearch/GEDCOM/contents/extracted-files/<file>?ref=240a1dde6243e9da80678e1090c8106831144e7d" -H "Accept: application/vnd.github.raw"`. Ids drop the `https://gedcom.io/terms/v7/` prefix.
- The 5.5.1 table has one row per (superstructure, tag) pair in the 5.5.1 lineage-linked grammar, with the `CONC`/`CONT` rows omitted (they are folded).
  - Where 7.0 has the same structure under the corresponding superstructure, the ids reuse the 7.0 short ids (`record-INDI`, `INDI-NAME`, `BIRT`).
  - Otherwise they use `g551-` names, for example `g551-record-NOTE`, `g551-FONE`, `g551-ROMN`, `g551-CHAR`, `g551-HEAD-FILE`, `g551-record-SUBN`, `g551-RELA`, `g551-AFN`, `g551-RFN`, `g551-RIN`, `g551-OBJE-inline` and `g551-SOUR-inline`.
  - A 5.5.1 structure that 7.0 merely renames keeps the 7.0 id (5.5.1 `NOTE` pointer maps to the `SNOTE` structure type).
- Tests:
  - `EveryGedcom70SubstructureIsCoveredOrPending`: for each row of `substructures.tsv`, skipping `CONT`, `Covers(..., V70)` is true exactly when the row is not in the pending file. A covered row still listed fails as stale, so each area task must delete its rows.
  - `EveryGedcom551SubstructureIsCoveredOrPending`: the same for 5.5.1.
  - `EveryGedcom70EnumerationValueParses`:
    - For each `(structure, set)` row of `enumerations.tsv` and each value in `enumerationsets.tsv`, `GedcomEnumValue.Parse<T>(tag).IsKnown`.
    - The test-side table pairs the structure ids with `T`: `SEX` to `Sex`, `RESN` to `Restriction`, `PEDI` to `Pedigree`, `FAMC-STAT` to `ChildLinkStatus`, `ord-STAT` to `OrdinanceStatus`, `NAME-TYPE` to `NameType`, `ROLE` to `AssociationRole`, `MEDI` to `Medium`, `QUAY` to `DataQuality`, `FAMC-ADOP` to `AdoptingParent`, and `DATA-EVEN`, `SOUR-EVEN` and `NO` to `EventAttributeType`.
    - A value's tag is the text after `enum-` or after the last `-`, whichever is shorter (`enum-ADOP-HUSB` gives `HUSB`, `INDI-RELI` gives `RELI`, `enum-DNS_CAN` gives `DNS_CAN`).
  - `EveryGedcom551EnumerationValueParses`: the same over the hand table.
  - `PointerPayloadsMatchTheSpec`: every covered rule whose type id has an `@<record-X>@` payload has `Pointer != None` and the matching `Target`, and every rule with `Pointer == Required` is a pointer payload in the spec.
  - `CardinalityMatchesTheSpec`: a covered rule is `Single` exactly when its `cardinalities.tsv` row is `{0:1}` or `{1:1}`.

- [ ] **Step 1: Vendor** the files and write the 5.5.1 tables.
- [ ] **Step 2: Write the tests and generate the pending files** with a one-off script, kept in the scratchpad and not committed, that lists every row the registry does not cover.
- [ ] **Step 3: Run** `dotnet test --filter FullyQualifiedName~SpecCoverageTests`. Expected: PASS (everything pending). Delete one pending row and confirm the test fails naming it, then restore it.
- [ ] **Step 4: Run** the suite and the Release build. Expected: PASS, zero warnings.
- [ ] **Step 5: Commit** `test: check model coverage against the 7.0 spec tables and a 5.5.1 table`

---

### Area task pattern (Tasks 7 to 13)

Every area task follows these steps, with its own files, members and tests listed below:

- [ ] **Step 1: Delete** the area's rows from both pending files and write the named failing tests (through `MappingTestReader`, so every test also proves full accounting).
- [ ] **Step 2: Run** `dotnet test --filter "FullyQualifiedName~<TestClass>|FullyQualifiedName~SpecCoverageTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** the model members (XML docs, PublicAPI entries), the `StructureMap`s and their registration, and queue every pointer with `MapContext.Pointer`.
- [ ] **Step 4: Run** the suite and the Release build. Expected: PASS, zero warnings, and no new `Error` diagnostics on the smoke corpus.
- [ ] **Step 5: Commit** with the message given.

Member types not listed are `string?`. Every class listed derives from `GedcomElement` unless marked *plain*. A *plain* class is a grouping of scalars with no `SourceOrder` or `Extensions`; its extensions go to the owning element.

### Task 7: Common structures; submitter and repository records

**Files:** `Model/Structures/Address.cs`, `Contact.cs`, `Identifier.cs`, `ChangeDate.cs`, `CreationDate.cs`; `Model/Records/SubmitterRecord.cs`, `RepositoryRecord.cs`; `Parsing/Mapping/CommonMaps.cs`, `RecordMaps.cs`. Test: `Mapping/CommonStructureTests.cs`.

**Members:**
- `Address`: `Text` (the `ADDR` payload, lines joined by `\n`), `Line1` `ADR1`, `Line2` `ADR2`, `Line3` `ADR3`, `City`, `State` `STAE`, `PostalCode` `POST`, `Country` `CTRY`.
- `Contact` (*plain*): `List<string>` `Phones`, `Emails`, `Faxes` and `WebPages` (`PHON`, `EMAIL`, `FAX`, `WWW`). The owner holds it as `Contact? Contact`, created on first use.
- `Identifier`: `Kind` (`IdentifierKind`), `Value`, `Type` (the `REFN.TYPE` text or the `EXID.TYPE` URI). `UID` and `EXID` are 7.0 only. `AFN`, `RFN` and `RIN` are 5.5.1 only (Ruling 2).
- `ChangeDate`: `GedcomDate? Date` (with `TIME`). `CreationDate`: `GedcomDate? Date`. `NOTE` under `CHAN` arrives in Task 8.
- `GedcomRecord` base rules, shared by every record map: `REFN`, `UID`, `EXID`, `RIN`, `AFN`, `RFN` go to `Identifiers`; `CHAN`; and `CREA` (7.0).
- `SubmitterRecord`: `Name`, `Address? Address`, `Contact? Contact`, `List<string> Languages`, plus `Media` in Task 8.
- `RepositoryRecord`: `Name`, `Address? Address`, `Contact? Contact`.

**Tests:**
- `MapsAddressLinesAndContacts` (5.5.1 and 7.0).
- `MapsIdentifiersByVersion`: `1 AFN 123` in a 7.0 file is an extension with 3001.
- `ChangeDateCarriesTime`.
- `MapsSubmitterRecord`.
- `MapsRepositoryRecord`.
- `RecordWithoutXrefWarns`: 3009.

**Commit:** `feat: map addresses, contacts, identifiers, change dates and the submitter and repository records`

### Task 8: Notes, citations and media links

**Files:** `Model/Structures/NoteStructure.cs`, `NoteTranslation.cs`, `SourceCitation.cs`, `CitationData.cs`, `SourceText.cs`, `CitedEvent.cs`, `MultimediaLink.cs`, `EmbeddedMultimedia.cs`, `MultimediaFile.cs`, `MultimediaFileTranslation.cs`, `Crop.cs`; `Parsing/Mapping/NoteCitationMediaMaps.cs`. Test: `Mapping/NoteCitationMediaTests.cs`.

**Members:**
- `NoteStructure`: `Text`; `SharedNoteXref` (7.0 `SNOTE`, 5.5.1 `NOTE @N@`); `MimeType` `MIME`; `Language` `LANG`; `List<NoteTranslation> Translations` (`TRAN`); `List<SourceCitation> Citations`; and `bool IsShared => SharedNoteXref is not null`.
- `NoteTranslation`: `Text`, `MimeType`, `Language`.
- `SourceCitation`:
  - `SourceXref` (pointer, `@VOID@` allowed; null for 5.5.1 inline).
  - `InlineDescription` (5.5.1 `SOUR` text payload) and `List<SourceText> InlineTexts` (5.5.1 inline `TEXT`).
  - `Page`.
  - `CitationData? Data`.
  - `CitedEvent? EventCited`.
  - `GedcomEnumValue<DataQuality>? Quality` `QUAY`.
  - `Notes` and `List<MultimediaLink> Media`.
- `CitationData`: `GedcomDate? Date` and `List<SourceText> Texts`.
- `SourceText`: `Text`, `MimeType`, `Language`.
- `CitedEvent`: `GedcomEnumValue<EventAttributeType>? Type`, `TypePhrase`, `GedcomEnumValue<AssociationRole>? Role`, `RolePhrase`.
- `MultimediaLink`: `MultimediaXref`, `EmbeddedMultimedia? Embedded` (5.5.1 inline `OBJE`), `Crop? Crop` (7.0), `Title` `TITL`.
- `EmbeddedMultimedia`: `List<MultimediaFile> Files` and `Title`.
- `MultimediaFile`: `Path` (`FILE` payload), `Format` `FORM`, `GedcomEnumValue<Medium>? Medium` (7.0 `FORM.MEDI`, 5.5.1 `FORM.TYPE`), `MediumPhrase`, `Title`, `List<MultimediaFileTranslation> Translations`.
- `MultimediaFileTranslation`: `Path` and `Format`.
- `Crop`: `int? Top`, `Left`, `Height`, `Width`. Malformed values follow Ruling 4.
- Wiring: `NOTE` and `SNOTE` are added under every record (the base rules), `CHAN`, `HEAD`, and the structures already mapped. `Media` is added to `SubmitterRecord`.

**Tests:**
- `MapsInlineAndSharedNotes` (5.5.1 `1 NOTE @N1@` and 7.0 `1 SNOTE @N1@`, both queued as `SharedNote` pointers).
- `MapsCitationWithPageDataEventAndQuality`.
- `CitationExtensionsKeepTheirSourceOrder` (Review Focus 5: `2 SOUR @S1@`, `3 PAGE p`, `3 _APID x`, `3 DATA` gives `_APID` `SourceOrder` 1 and `Data.SourceOrder` 2).
- `MapsInlineSource551`.
- `MapsEmbeddedObje551`.
- `MapsCrop70`.
- `UnknownQualityWarnsAndKeepsRaw`.

**Commit:** `feat: map notes, source citations and multimedia links`

### Task 9: Header and submission

**Files:** `Model/Records/Header.cs` (fill in), `HeaderSource.cs`, `HeaderSourceData.cs`, `Corporation.cs`, `SchemaTag.cs`, `Model/Records/SubmissionRecord.cs`; `Parsing/Mapping/HeaderMaps.cs`. Test: `Mapping/HeaderTests.cs`.

**Members:**
- `Header`:
  - `HeaderSource? SourceSystem` and `Destination` `DEST`.
  - `GedcomDate? TransmissionDate` (`DATE` with `TIME`).
  - `SubmitterXref` and `SubmissionXref` (5.5.1).
  - `FileName` (5.5.1 `FILE`) and `Copyright` `COPR`.
  - `GedcomVersion` (`GEDC.VERS`), `GedcomForm` (5.5.1 `GEDC.FORM`), `GedcomFormVersion` (5.5.1 `GEDC.FORM.VERS`, written by 5.5.5 exporters).
  - `CharacterSet` (5.5.1 `CHAR`) and `CharacterSetVersion` (`CHAR.VERS`).
  - `Language` and `PlaceForm` (`PLAC.FORM`).
  - `NoteStructure? Note`.
  - `List<SchemaTag> Schema`.
- `HeaderSource`: `Id` (payload), `Version` `VERS`, `Name` `NAME`, `Corporation? Corporation` `CORP`, `HeaderSourceData? Data`.
- `Corporation`: `Name`, `Address? Address`, `Contact? Contact`.
- `HeaderSourceData`: `Name` (payload), `GedcomDate? Date`, `Copyright`.
- `SchemaTag` (`sealed record SchemaTag(string Tag, string Uri)`, *plain* value). `SCHMA` is mapped only when every child is a well-formed `TAG` leaf. Otherwise the whole `SCHMA` is an extension with 3003.
- `Header` itself is an element (`SourceOrder` = record index). `GedcomDocument.Header` is replaced by the mapped one.
- `SubmissionRecord` (5.5.1): `SubmitterXref`, `FamilyFileName` `FAMF`, `TempleCode` `TEMP`, `int? AncestorGenerations` `ANCE`, `int? DescendantGenerations` `DESC`, `OrdinanceProcessFlag` `ORDI`.
- `SUBN` in a 7.0 file is an extension record with 3001.

**Tests:**
- `MapsFullHeader551`.
- `MapsFullHeader70WithSchema`.
- `MalformedSchemaIsKeptWhole`.
- `MapsSubmission551`.
- `SecondHeaderIsExtensionRecord` (3002).
- `HeaderPointersAreQueued`.

**Commit:** `feat: map the header and the 5.5.1 submission record`

### Task 10: Individuals, names, family links and associations

**Files:** `Model/Records/Individual.cs`, `Model/Structures/PersonalName.cs`, `NamePieces.cs`, `NameVariant.cs`, `ChildFamilyLink.cs`, `SpouseFamilyLink.cs`, `IndividualReference.cs`, `Association.cs`; `Parsing/Mapping/IndividualMaps.cs`. Test: `Mapping/IndividualTests.cs`.

**Members:**
- `Individual`:
  - `GedcomEnumValue<Restriction>? Restriction`.
  - `List<PersonalName> Names`.
  - `GedcomEnumValue<Sex>? Sex`.
  - `List<ChildFamilyLink> ChildOfFamilies` and `List<SpouseFamilyLink> SpouseOfFamilies`.
  - `List<string> SubmitterXrefs`.
  - `List<Association> Associations`.
  - `List<IndividualReference> Aliases` (`ALIA`, with 7.0 `PHRASE`).
  - `List<string> AncestorInterestXrefs` `ANCI` and `DescendantInterestXrefs` `DESI`.
  - `List<SourceCitation> Citations` and `List<MultimediaLink> Media`.
  - `Events`, `Attributes` and `NonEvents` are added in Task 11 and `LdsOrdinances` in Task 12, with their types.
- `PersonalName`:
  - `Value` (the `Given /Surname/` text).
  - `GedcomEnumValue<NameType>? Type` and `TypePhrase`.
  - `NamePieces Pieces` (*plain*, never null).
  - `List<NameVariant> Translations` (7.0 `TRAN`; 5.5.1 `FONE` and `ROMN`).
  - `Notes` and `Citations`.
  - Read-only `GivenName` and `Surname`: the joined `Pieces.Givens` and `Pieces.Surnames` when present, otherwise derived from `Value` (the text before the first `/`, trimmed, and the text between the slashes).
- `NamePieces` (*plain*): `List<string>` `Prefixes` `NPFX`, `Givens` `GIVN`, `Nicknames` `NICK`, `SurnamePrefixes` `SPFX`, `Surnames` `SURN` and `Suffixes` `NSFX`. A 5.5.1 file maps each occurrence as one entry. It does not split at commas.
- `NameVariant`: `Kind`, `Method` (5.5.1 `TYPE`), `Language` (7.0 `LANG`), `Value`, `NamePieces Pieces`.
- `ChildFamilyLink`: `FamilyXref`, `GedcomEnumValue<Pedigree>? Pedigree`, `PedigreePhrase`, `GedcomEnumValue<ChildLinkStatus>? Status`, `StatusPhrase`, `Notes`.
- `SpouseFamilyLink`: `FamilyXref` and `Notes`.
- `IndividualReference`: `Xref` and `Phrase`.
- `Association`: `IndividualXref`, `IndividualPhrase`, `GedcomEnumValue<AssociationRole>? Role`, `RolePhrase`, `Relationship` (5.5.1 `RELA`), `Notes`, `Citations`.

**Tests:**
- `MapsNameWithPiecesTypeAndTranslation70`.
- `MapsPhoneticAndRomanisedNames551`.
- `GivenNameAndSurnameDeriveFromValueWithoutPieces`.
- `SecondSexIsExtension` (Review Focus 1).
- `FamcWithTextPayloadIsExtension` (Review Focus 4).
- `MapsFamilyLinksWithPedigreeAndStatus`.
- `MapsAssociation551And70`.
- `PointersQueuedWithKinds`.

**Commit:** `feat: map individuals, names, family links and associations`

### Task 11: Events, attributes, non-events and places

**Files:** `Model/Structures/EventDetail.cs`, `IndividualEvent.cs`, `IndividualAttributeStructure.cs`, `NonEvent.cs`, `Place.cs`, `PlaceVariant.cs`, `PlaceCoordinates.cs`; `Parsing/Mapping/EventMaps.cs`, `PlaceMaps.cs`. Test: `Mapping/EventPlaceTests.cs`.

**Members:**
- `EventDetail` (*plain*, never null on its owner):
  - `Type` `TYPE` and `GedcomDate? Date`.
  - `Place? Place` and `Address? Address`.
  - `Contact? Contact`.
  - `Agency` `AGNC`, `ReligiousAffiliation` `RELI` and `Cause` `CAUS`.
  - `GedcomEnumValue<Restriction>? Restriction`.
  - `GedcomDate? SortDate` `SDATE`.
  - `List<Association> Associations`, `Notes`, `Citations` and `Media`.
  - `List<string> Uids`.
- `IndividualEvent`:
  - `Kind`, `Value` and `Occurred` (Ruling 5).
  - `EventDetail Detail`.
  - `GedcomAge? Age` (with `PHRASE`).
  - `FamilyXref` (`FAMC` under `BIRT`, `CHR` and `ADOP`).
  - `GedcomEnumValue<AdoptingParent>? AdoptedBy` and `AdoptedByPhrase` (`ADOP.FAMC.ADOP`).
- `IndividualAttributeStructure` (not `IndividualAttribute`: CA1711): `Kind`, `Value`, `EventDetail Detail`, `GedcomAge? Age`.
- `Individual` gains `List<IndividualEvent> Events`, `List<IndividualAttributeStructure> Attributes` and `List<NonEvent> NonEvents`.
- `NonEvent` (7.0 `NO`): `GedcomEnumValue<EventAttributeType> Kind`, `GedcomDate? Date` (with `PHRASE`), `Notes`, `Citations`.
- `Place`:
  - `Name`, with read-only `IReadOnlyList<string> Jurisdictions` split at commas and trimmed, computed on first access and cached.
  - `Form` and `Language`.
  - `List<PlaceVariant> Translations` (7.0 `TRAN`; 5.5.1 `FONE` and `ROMN`).
  - `PlaceCoordinates? Map`.
  - `List<Identifier> ExternalIds` (`EXID`).
  - `Notes`.
- `PlaceVariant`: `Kind`, `Method`, `Language`, `Name`.
- `PlaceCoordinates`: `Latitude` and `Longitude` (text as written), plus read-only `double? LatitudeDegrees` and `LongitudeDegrees`. Those parse `N`/`S`/`E`/`W` and a decimal with the invariant culture, return null when malformed, and are computed on first access.

**Tests:**
- `MapsEveryIndividualEventKind` (one row per tag, both versions).
- `EventsAndExtensionsKeepFileOrder` (Review Focus 5: `BIRT`, `_MILT`, `OCCU`, `DEAT`).
- `NonYEventPayloadIsKeptWithWarning`.
- `DateWithExtensionChildIsKeptWhole` (Review Focus 2).
- `SecondDateUnderEventIsExtension`.
- `MapsAdoptionFamilyAndAdopter`.
- `MapsPlaceWithFormMapAndTranslations`.
- `JurisdictionsSplitLazily`.
- `CoordinatesParseHemispheres`.
- `NoMapsKindDateAndPhrase70`.

**Commit:** `feat: map events, attributes, non-events and places`

### Task 12: Families, family events and attributes, and LDS ordinances

**Files:** `Model/Records/Family.cs`, `Model/Structures/FamilyEvent.cs`, `FamilyAttributeStructure.cs`, `LdsOrdinance.cs`; `Parsing/Mapping/FamilyMaps.cs`, `LdsMaps.cs`. Test: `Mapping/FamilyLdsTests.cs`.

**Members:**
- `Family`:
  - `GedcomEnumValue<Restriction>? Restriction`.
  - `List<FamilyEvent> Events`, `List<FamilyAttributeStructure> Attributes` and `List<NonEvent> NonEvents`.
  - `IndividualReference? Husband`, `IndividualReference? Wife` and `List<IndividualReference> Children`.
  - `List<Association> Associations` and `List<string> SubmitterXrefs`.
  - `List<LdsOrdinance> LdsSpouseSealings` (`SLGS`).
  - `Citations` and `Media`.
- `FamilyEvent`: `Kind`, `Value`, `Occurred`, `EventDetail Detail`, `GedcomAge? HusbandAge` and `WifeAge` (`HUSB.AGE`/`WIFE.AGE` with `PHRASE`; a `HUSB` or `WIFE` with any other child is kept whole with 3003).
- `FamilyAttributeStructure` (Ruling 7; CA1711): `Kind`, `Value`, `EventDetail Detail`, `HusbandAge`, `WifeAge`.
- `LdsOrdinance`:
  - `Kind` and `GedcomDate? Date`.
  - `Temple` `TEMP`.
  - `Place? Place`.
  - `GedcomEnumValue<OrdinanceStatus>? Status` and `GedcomDate? StatusDate` (`STAT.DATE`).
  - `FamilyXref` (`SLGC.FAMC`).
  - `Notes` and `Citations`.
- `Individual.LdsOrdinances` maps `BAPL`, `CONL`, `ENDL`, `INIL` (7.0) and `SLGC`.

**Tests:**
- `MapsSpousesAndChildrenWithPhrases`.
- `MapsEveryFamilyEventKind`.
- `MapsHusbandAndWifeAges`.
- `Nchi551IsFamilyAttribute`.
- `HusbWithoutPointerIsExtension` (Review Focus 4).
- `MapsIndividualOrdinances`.
- `MapsSpouseSealing`.
- `UnknownOrdinanceStatusWarns`.

**Commit:** `feat: map families, family events and attributes, and LDS ordinances`

### Task 13: Sources, shared notes and multimedia records

**Files:** `Model/Records/SourceRecord.cs`, `SharedNoteRecord.cs`, `MultimediaRecord.cs`, `Model/Structures/SourceData.cs`, `SourceDataEvent.cs`, `RepositoryCitation.cs`, `CallNumber.cs`; `Parsing/Mapping/SourceMaps.cs`, `SharedNoteMaps.cs`, `MultimediaMaps.cs`. Test: `Mapping/SourceNoteMediaRecordTests.cs`.

**Members:**
- `SourceRecord`: `SourceData? Data`, `Author` `AUTH`, `Title` `TITL`, `Abbreviation` `ABBR`, `Publication` `PUBL`, `SourceText? Text`, `List<RepositoryCitation> RepositoryCitations`, `Media`.
- `SourceData`: `List<SourceDataEvent> Events`, `Agency`, `Notes`.
- `SourceDataEvent`: `List<GedcomEnumValue<EventAttributeType>> Types` (Ruling 10), `GedcomDate? Date` (a period), `Place? Place`.
- `RepositoryCitation`: `RepositoryXref` (null for a 5.5.1 `REPO` without a pointer), `List<CallNumber> CallNumbers`, `Notes`.
- `CallNumber`: `Value`, `GedcomEnumValue<Medium>? Medium` (`MEDI`, or `MEDI` under 5.5.1 `CALN`), `MediumPhrase`.
- `SharedNoteRecord`: `Text`, `MimeType`, `Language`, `List<NoteTranslation> Translations`, `Citations`. It maps from 7.0 `SNOTE` and from the 5.5.1 `NOTE` record, whose payload is the text.
- `MultimediaRecord`: `GedcomEnumValue<Restriction>? Restriction`, `List<MultimediaFile> Files`, `Citations`.

**Tests:**
- `MapsSourceRecordWithDataAndRepository`.
- `DataEventTypesSplitAtCommas`.
- `MapsSharedNoteRecord551And70`.
- `Note0In70IsExtensionRecord` (3001).
- `MapsMultimediaRecordFiles551And70`.
- `AllPendingRowsAreGone`: both pending files are empty. Delete the files and change the coverage tests to require full coverage.

**Commit:** `feat: map source, shared note and multimedia records and require full spec coverage`

---

### Task 14: Plan 3 close-out

- [ ] **Step 1: Full verification**:
  - `dotnet build -c Release` (0 warnings) and `dotnet test -c Release` (all pass; the private test skipped).
  - `pwsh tools/Compare-AotJit.ps1 -Rid win-x64` (all match).
  - `pwsh tools/Run-Benchmarks.ps1 -Label "Plan 3 close-out"`. No 1.3.2 row over +10% that survives a same-session rerun at the baseline commit. Record `MeasureReadingDocument` against `MeasureReadingStructures` in the roadmap's "Carried from Plan 3" list for Plan 8.
- [ ] **Step 2: Smoke corpus sanity**: on every smoke file, zero `Error` diagnostics from mapping, and `ExtensionRecords` holds only `_`-tagged or placeholder records. Make this a test, `SmokeCorpusMapsEveryStandardRecord`.
- [ ] **Step 3: Private corpus**: only if the user has named the file list in this session, run `AccountsForEveryPrivateCorpusLine` and the model accounting over it, recording pass/fail and counts only. Otherwise record "not run: no file list named".
- [ ] **Step 4: Em-dash check**: `git diff 921ffd6 --name-only | % { Select-String -Path $_ -Pattern ([char]0x2014) }` returns nothing.
- [ ] **Step 5: Whole-plan code review** (superpowers:requesting-code-review) against this plan and the design. Fix findings with tests.
- [ ] **Step 6: Roadmap**: mark Plan 3 done, add "Carried from Plan 3", and note that Plan 4 extends the `GedcomDate`, `GedcomTime` and `GedcomAge` records created here. Commit `docs: mark plan 3 complete`.
