# GEDCOM 5.5.1 spec tables

These tables are written by hand from one document:

- **The GEDCOM Standard, Release 5.5.1**, prepared by the Family History Department of The Church of Jesus Christ of
  Latter-day Saints, dated **15 November 2019** (the FamilySearch reissue of the 1999 release).
- URL: https://gedcom.io/specifications/ged551.pdf (fetched 2026-11-24: 249,758 bytes, SHA-256
  `b81d16576ae8ad099ddf7a4ae2035a6f1d6b3c3f46e0b20f5738294388711c11`).
- Sources within it: chapter 2, "Record Structures of the Lineage-Linked Form" (pages 23 to 29), "Substructures of the
  Lineage-Linked Form" (pages 31 to 41) and, for `enumerations.tsv`, "Primitive Elements of the Lineage-Linked Form".

The document is copyright The Church of Jesus Christ of Latter-day Saints; it may be copied for review or programming of
genealogical software. These tables restate its grammar as data and quote no prose.

## substructures.tsv

Columns: `superstructure`, `tag`, `structure`, `single`, `pointerTarget`. One row per (superstructure, tag) pair of the
lineage-linked grammar. An empty superstructure is level 0.

- `CONC` and `CONT` rows are omitted (the reader folds them), including `ADDR.CONT`.
- `single` is `true` when the grammar's cardinality is `{0:1}` or `{1:1}`, `false` for `{0:3}`, `{0:M}` and `{1:M}`.
- `pointerTarget` is empty for a non-pointer payload, a record id (`record-INDI`) for a pointer, or `optional:` plus a
  record id for the 5.5.1 forms that may be a pointer or not: `NOTE` (NOTE_STRUCTURE), `SOUR` (SOURCE_CITATION),
  `OBJE` (MULTIMEDIA_LINK) and `REPO` (SOURCE_REPOSITORY_CITATION, `[ @XREF:REPO@ | <NULL> ]`).
- Shared structures (ADDRESS_STRUCTURE, EVENT_DETAIL, PLACE_STRUCTURE, SOURCE_CITATION, NOTE_STRUCTURE,
  MULTIMEDIA_LINK, PERSONAL_NAME_PIECES, CHANGE_DATE and the rest) are expanded under every superstructure id that
  includes them, as the 7.0 `substructures.tsv` does. A shared substructure whose own children are the same everywhere
  (`ADDR`, `PLAC`, `CHAN`, `REFN`, `FILE`, `FORM`, the citation `SOUR`, the link `OBJE`) lists its children once,
  under its own id.

### Structure ids

- Where 7.0 has the same structure under the corresponding superstructure, the row uses the 7.0 short id (the URI after
  `https://gedcom.io/terms/v7/`). Every such row was checked against the 7.0 table: for each row whose superstructure
  is a 7.0 id, the 7.0 table has the same pair with the same structure id, except the inline forms' `SOUR|TEXT` and
  `OBJE|FILE` (see below), which 7.0 does not have.
- Otherwise the id is `g551-` plus a name: `g551-record-NOTE`, `g551-record-SUBN`, `g551-HEAD-SUBN`, `g551-HEAD-FILE`,
  `g551-GEDC-FORM`, `g551-CHAR`, `g551-CHAR-VERS`, `g551-RELA`, `g551-AFN`, `g551-RFN`, `g551-RIN`, `g551-FONE`,
  `g551-ROMN` (under a personal name), `g551-PLAC-FONE`, `g551-PLAC-ROMN` (under a place), `g551-FONE-TYPE`,
  `g551-ROMN-TYPE` (PHONETIC_TYPE and ROMANIZED_TYPE, under both), `g551-FORM-TYPE`, `g551-FAMF`, `g551-ANCE`,
  `g551-DESC` and `g551-ORDI`.
- Generic structures keep their 7.0 id under a 5.5.1-only superstructure too: `REFN`, `SOUR` and `CHAN` under
  `g551-record-NOTE`, and `SUBM`, `TEMP`, `NOTE` and `CHAN` under `g551-record-SUBN`. The name pieces, `NOTE` and
  `SOUR` under `g551-FONE` and `g551-ROMN` use the 7.0 ids of the same structures under `INDI-NAME`.
- A pair whose payload may be a pointer or not uses the 7.0 id for the tag at that position (`NOTE`, `SOUR`, `OBJE`,
  `REPO`), so a covering rule's type id matches the 7.0 table's. The 5.5.1 `NOTE @N1@` pointer form is the 7.0 `SNOTE`
  structure renamed. The label `optional:record-SNOTE` in the `pointerTarget` column is the 7.0 name of the record kind:
  in 5.5.1 the `@N1@` it points at is a NOTE record (`g551-record-NOTE`), which the library models as a shared note.
- The inline forms share the id of their pointer form, and their children are listed under it: `SOUR` holds the
  pointer citation's children (`PAGE`, `EVEN`, `DATA`, `OBJE`, `NOTE`, `QUAY`) and the inline citation's `TEXT` (the
  "systems not using source records" form, whose `OBJE`, `NOTE` and `QUAY` are the same pairs); `OBJE` holds the inline
  multimedia link's `FILE` and `TITL` (the pointer form has none). The mapper's `SOUR` and `OBJE` maps read both forms
  and tell them apart at run time by the payload's shape.
- The tables are closed: every superstructure id other than level 0 is the structure id of some row.
- `ord-STAT` and its `DATE` (`DATE-exact`) serve all five LDS ordinances, as in 7.0.
- The `DATE-exact` row `TIME` is a union of the places 5.5.1 prints a time: `CHAN.DATE` and `ord-STAT.DATE` (both
  CHANGE_DATE) take `TIME`, but `HEAD-SOUR-DATA.DATE` (PUBLICATION_DATE) does not. The table keeps the 7.0 shape, where
  every `DATE-exact` takes `TIME`, so the check does not tell the two apart.

### Notes on the grammar as printed

- `MULTIMEDIA_RECORD` prints `+3 TYPE <SOURCE_MEDIA_TYPE>` under `FILE.FORM`, while `MULTIMEDIA_LINK` prints
  `+3 MEDI <SOURCE_MEDIA_TYPE>`. Both are listed under `FORM` (`TYPE` as `g551-FORM-TYPE`, `MEDI` as `MEDI`), since the
  table follows the document as published and files use both.
- The 5.5 form of the inline multimedia link (`OBJE` with `+1 FILE` and a `+1 FORM` sibling) is shown in a note as
  output "some systems may have" written. It is not part of the 5.5.1 grammar and is not listed.
- `HEAD.NOTE` is GEDCOM_CONTENT_DESCRIPTION, plain text, so its `pointerTarget` is empty.
- `PLAC` under the LDS ordinances (PLACE_LIVING_ORDINANCE) and under `DATA.EVEN` (SOURCE_JURISDICTION_PLACE) is a plain
  value in 5.5.1. It shares the `PLAC` id, so the PLACE_STRUCTURE children listed under `PLAC` apply to it as they do
  in 7.0.
- Family `RESI` is in FAMILY_EVENT_STRUCTURE and family `NCHI` is a plain value; they use the 7.0 ids `FAM-RESI` and
  `FAM-NCHI`.

## enumerations.tsv

Columns: `structure`, `value`, `primitive`. The enumerated values of the 5.5.1 structures the model types, spelled as
the document spells them (lower case where it uses lower case; parsing ignores case). `primitive` names the primitive
element that lists the value.

- `ord-STAT` lists each of the four LDS status primitives' values separately, so shared values repeat.
- `DATA-EVEN` (EVENTS_RECORDED) and `SOUR-EVEN` (EVENT_TYPE_CITED_FROM) take EVENT_ATTRIBUTE_TYPE, the union of
  EVENT_TYPE_INDIVIDUAL, EVENT_TYPE_FAMILY and ATTRIBUTE_TYPE; a value is listed once, under the first primitive that
  has it.
- User-defined values are not enumeration values and are not listed: NAME_TYPE `<user defined>` and the ROLE_IN_EVENT
  `(<ROLE_DESCRIPTOR>)` form.
