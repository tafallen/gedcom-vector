# GEDCOM 7.0 spec tables

These files are verbatim copies of FamilySearch's machine-readable GEDCOM 7.0 tables. Do not edit them; refresh them
from a newer commit instead, and update this file.

- Repository: `FamilySearch/GEDCOM` (https://github.com/FamilySearch/GEDCOM)
- Path: `extracted-files/`
- Commit: `240a1dde6243e9da80678e1090c8106831144e7d`
- License: Apache License 2.0 (the license of the FamilySearch/GEDCOM repository)
- Fetched on 2026-11-24 with:

```
gh api "repos/FamilySearch/GEDCOM/contents/extracted-files/<file>?ref=240a1dde6243e9da80678e1090c8106831144e7d" -H "Accept: application/vnd.github.raw"
```

| File | SHA-256 |
| --- | --- |
| `substructures.tsv` | `90501ba37b3c4c6140f6da7b8054303c08ffbb1809b1ea058e61df422743f3b1` |
| `enumerations.tsv` | `93a2e168e3d0aed5ccb58b0caeae224684dc48070d2cfbacf34733d3960cf999` |
| `enumerationsets.tsv` | `1f898fc753a9156b044ef678ed324b865a0a451f164564bf35c04f5fe5250b86` |
| `payloads.tsv` | `f0a8b3ac222ed7ae0736aebf87911218278ad6e4f755449ee44090cec3b8c1e5` |
| `cardinalities.tsv` | `cf665f5cd5d3115bdcfce9ead209d6921d85336e502a3489092fc09b981c97be` |

The files use LF line endings; `.gitattributes` marks them `-text` so a checkout keeps the bytes the hashes describe.

## Columns

- `substructures.tsv`: `superstructure`, `tag`, `structure`. An empty superstructure is level 0.
- `enumerations.tsv`: `structure`, `set` (the enumeration set a structure's payload is drawn from).
- `enumerationsets.tsv`: `set`, `value` (the values of each set). The repository README at this commit swaps the
  descriptions of these two files; the column headers above are what the files hold.
- `payloads.tsv`: `structure`, `payload` (a datatype URI, `@<record-X>@` for a pointer, or empty).
- `cardinalities.tsv`: `superstructure`, `structure`, `cardinality`. It has no level-0 rows; the 7.0 grammar gives
  `HEAD` and `TRLR` `{1:1}` and each record `{0:M}`.

The tests drop the `https://gedcom.io/terms/v7/` prefix, so `https://gedcom.io/terms/v7/INDI-NAME` is the id `INDI-NAME`.
