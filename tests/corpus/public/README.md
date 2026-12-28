# Public corpus

This folder holds GEDCOM files that other people published, pinned to an exact upstream commit. `manifest.json` lists all 136 files with their repository, commit, source path, SHA-256, licence, origin and where they are stored.

Two kinds of file exist:

- **Committed** files (55) are in this folder. Their licence clearly permits redistribution and their people are fictional. Each upstream licence sits beside its files.
- **Downloaded** files (81) are not in git. They go to `tests/corpus/downloaded/`, which is git-ignored, and each one is checked against its SHA-256. A machine without them runs the committed files only. `pwsh tools/Get-Corpus.ps1` fetches them at their pinned commits and keeps a file that already has the right hash; it never writes outside that folder and lists each failed entry by manifest path. The CI job `corpus` runs it and sets `GEDCOM_VECTOR_REQUIRE_CORPUS=1`, so `DownloadedCorpusIsComplete` fails there on a missing or changed file and is skipped elsewhere.

The committed files are also compared between the Native AOT and the JIT build, by `tools/Compare-AotJit.ps1`.

Nothing here is ever edited. A check that fails on a file leads to a library fix or an entry in `expected-failures.json`.

`pwsh tools/Test-GedValidate.ps1` converts every file here and in the smoke corpus to 7.0 and to 5.5.1 and has an independent validator, GedValidate, judge the output. It needs `git` and the network, as it clones the validator and the GEDCOM registries at pinned commits outside the repository. Its entries in `expected-failures.json` have the check `validate` (7.0) or `validate551`, one for each message, with a count. What an input has too needs no entry. A reason that starts with `Open:` names a point of the library that the roadmap lists for a decision.

## Sources and verdicts

Checked on 2026-12-13.

| Source | Commit | Files | Licence | Verdict and why |
| --- | --- | --- | --- | --- |
| `gedcom7code/test-files` | `4418c409` | 26 for 5.5.1, 25 for 7.0 | Unlicense | Commit. Public domain, and hand-written. |
| `cacack/gedcom-go`, exports of a fictional tree (Ancestry, FamilySearch, Gramps, RootsMagic) | `4fee8449` | 4 | MIT | Commit, with the licence text. The tree is fictional. |
| `cacack/gedcom-go`, MyHeritage export | `4fee8449` | 1 | MIT | Download. It names the exporter's own family site. |
| `rodoslovje/ged-merge`, anonymised real exports of 10 named programs and one unnamed | `78425cfb` | 15 | MIT | Download. They keep real dates and places. |
| `FamilySearch/GEDCOM.io`, `testfiles/gedcom70` | `831cc0da` | 23 `.ged`, 2 `.gdz` | None stated | Download. No licence grants redistribution. |
| `gramps-project/gramps`, `data/tests` and `example/gedcom` | `9374be0b` | 36 | GPL-2.0 | Download. Committing would bring the GPL into this repository. |
| TGC55 torture test, from `cacack/gedcom-go` | `4fee8449` | 4 | None stated | Download. No licence grants redistribution. |

Left out: `D-Jeffrey/gedcom-samples`, `arbre-app/public-gedcoms` and the other `frizbog/gedcom4j` samples (gathered from the web, unclear rights, real families), and the GEDCOM 7.1 files (version 2.0 does not support 7.1).

## Adding a file

1. Check the licence. Commit the file only if the licence clearly permits redistribution and its people are fictional. Otherwise it is downloaded.
2. Pin it: note the repository, the full 40-digit commit and the path in that repository.
3. Fetch it from `raw.githubusercontent.com` at that commit, and compare its size and git blob hash with the tree on GitHub, so an error page is never hashed.
4. Compute the SHA-256 and add an entry to `manifest.json`. Use the program named in the file's `HEAD.SOUR` as `origin`, or `hand-written`, or `unknown` if nothing tells.
5. For a committed file, put it under this folder and add the upstream licence beside it if it is not there yet. The `.ged` and `.gdz` patterns in `.gitattributes` keep its bytes exact.
6. Run the tests. `PublicCorpusTests` fails if a file here is not listed, or its hash differs.

Never put a private GEDCOM file anywhere in the repository. The guard test fails when it finds a `.ged` or `.gdz` file outside the corpus folders, and its message names the folder and the count, never the file.
