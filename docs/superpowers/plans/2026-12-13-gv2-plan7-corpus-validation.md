# Gedcom.Vector 2.0 Plan 7: Corpus and Validation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Prove the 2.0 pipeline on 136 files from outside this repository, and prove its 7.0 output with an independent validator, in CI.

**Architecture:** A manifest pins every public file by source commit and SHA-256. Files with a clear licence and fictional content are committed; the rest are downloaded by a script into a git-ignored folder. The existing accounting, mapping, round-trip and cross-version checks run over both sets. A second script converts every file to 7.0 and runs ArmidaleSoftware `GedValidate` on the result. A new CI job runs both scripts.

**Tech Stack:** .NET 10, xUnit 2.9 with `Xunit.SkippableFact`, PowerShell 7, GitHub Actions.

**Spec:** `docs/superpowers/specs/2026-11-21-gedcom-vector-2-0-design.md`, section 7 (and 6.8 for the AOT run over the public corpus). Roadmap: `2026-11-21-gv2-roadmap.md`, row 7 and its "Plan 7" items. The spec coverage test of section 7 was done in Plan 3.

## Global Constraints

- **Platform and analyzers:** `net10.0` only, `TreatWarningsAsErrors=true`. A warning is a bug, never suppressed. Library code stays free of reflection and IL warnings.
- **Dependencies:** no new package in the library or the tests.
- **Public API:** no change is planned. One that a fix needs goes into `PublicAPI.Unshipped.txt` and gets a ruling.
- **Licensing:** a file is committed only if its licence clearly permits redistribution and its people are fictional. Otherwise it is downloaded at a pinned commit and checked against its SHA-256.
- **Privacy:** failure messages never hold payload values. They carry file names (public files only), xrefs, tag paths, codes, line numbers and counts. The validator's messages do hold values, so its script reads the manifest's files and the smoke corpus only, and has no parameter for another input.
- **Private corpus:** only the controller runs the private tests, locally. No name or path of a private file in the repo, a commit or a dispatch prompt.
- **Corpus files are never edited.** A check that fails on a file leads to a fix or an entry in `expected-failures.json`, never to a changed file or a weaker assertion.
- **Text and commits:** no em-dashes. Conventional prefixes. Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Before every commit:** `dotnet build` warning-free and `dotnet test` green. Test names are PascalCase without underscores.
- **Benchmarks:** if `src/` changes, the controller runs a same-session A/B against `7bb2a2c` after the last such task. Target: parse, export and convert within 3%, allocation within 1%.

## Triage rule (Tasks 4 and 5)

For each file that fails a check, find the root cause first, then:

1. **The library is wrong:** write a failing unit test with a minimal hand-written sample, fix the library, and list the change in the release notes.
2. **The file is invalid, or the check cannot hold for it:** add an entry to `tests/corpus/public/expected-failures.json` with a reason that names the cause.
3. **The library is wrong, but the fix needs a public API change or a redesign:** add an entry whose reason starts `Open:`, and a roadmap line. The controller rules on each one.

An entry that no longer fails makes its check fail, so the list cannot go stale.

## Review Focus

- A private file put in the repository by mistake, under any folder: the build fails, and the message does not print the file's name. Task 2.
- An upstream file that changes or disappears: the corpus job fails and names the manifest entry; the normal test run and a release build still work. Task 3.
- A validator run that crashes or stops early: counted as a failure, never as "no errors". Task 5.
- A file with 256 validator errors: reported as failing, although the validator's Linux exit code is then 0. Task 5.
- A machine without the downloaded files: the tests show one visible skip, and CI cannot skip by accident. Task 3.

## Licence verdicts (checked 2026-12-13)

| Source, commit | Files | Licence | Verdict |
|---|---|---|---|
| `gedcom7code/test-files` `4418c409` | 26 for 5.5.1, 25 for 7.0 | Unlicense | Commit |
| `cacack/gedcom-go` `4fee8449`, exports of a fictional tree: Ancestry, FamilySearch, Gramps, RootsMagic | 4 | MIT | Commit, with the licence text |
| Same, MyHeritage export | 1 | MIT, but names the exporter's own family site | Download |
| `rodoslovje/ged-merge` `78425cfb`, anonymised real exports of 10 named programs and one unnamed | 15 | MIT, but keeps real dates and places | Download |
| `FamilySearch/GEDCOM.io` `831cc0da`, `testfiles/gedcom70` | 23 `.ged`, 2 `.gdz` | None stated | Download |
| `gramps-project/gramps` `9374be0b`, `data/tests` and `example/gedcom` | 36 | GPL-2.0 | Download |
| TGC55 torture test, from `cacack/gedcom-go` `4fee8449` | 4 | None stated | Download |

Left out: `D-Jeffrey/gedcom-samples`, `arbre-app/public-gedcoms` and the other `frizbog/gedcom4j` samples (files gathered from the web, unclear rights, real families), and the 7.1 files (2.0 does not support 7.1).

## Rulings made while writing this plan (for the user to check)

1. **Anonymised real exports are downloaded, not committed.** Their licence allows committing them, but they keep real families' dates and places. Cost if wrong: those 15 files run only in the corpus job and on machines that ran the script.
2. **Downloads run in their own CI job.** The normal test job, the release build and a fresh clone need no network beyond NuGet. Cost if wrong: a release tag can be pushed while the corpus job is red.
3. **The whole suite runs again in the corpus job**, with a variable that turns a missing file into a failure. Cost if wrong: about a minute of CI time.
4. **The validator has errors only, no warnings**, so spec 7 item 4 becomes: for a 7.0 input, the output has no error message that the input does not have at least as often, line numbers aside. For a 5.5.1 input, the output has no error outside `expected-failures.json`. Cost if wrong: an invalid value carried over from a 7.0 file passes.
5. **`GedValidate` is built from `9f3d855f` with `GEDCOM-registries` at `ca080399`**, the commit it pins itself. Both are cloned outside the repository, since our `Directory.Build.props` and central packages would otherwise apply to them. Cost if wrong: a later validator fix needs a pin update.
6. **Windows-1250 text under `CHAR ANSI` or `ANSEL` is still misread.** Five of the downloaded files have it. Nothing in such a file says so, and the checks still hold, because reading and writing agree. An option to name the encoding is a candidate for 2.1. Cost if wrong: Central European letters are wrong, without a warning.

**Approving this plan also approves** downloading the files in the table above, committing the 55 marked "Commit" to this public repository, and building and running `GedValidate` locally and in CI.

---

### Task 1: Green CI on .NET 10.0.16

CI on `7bb2a2c` fails one test. The run used runtime 10.0.16; 10.0.15 passes locally. The failing document holds exactly the 10 bytes the entry declares, so the newer runtime ends a stored GEDZIP entry at its declared size, as it already did for a deflated one. The library is safe either way: it never reads past its limit. Only the test assumes the old behaviour.

**Files:** Modify `tests/Gedcom.Vector.Tests/Gedzip/GedzipAdapterTests.cs` (the test at line 287 and its comment).

- [ ] **Step 1:** Install runtime 10.0.16 into a scratch folder with `dotnet-install`, run the test under it, and confirm the failure and the 10-byte cause. If it passes there, stop and report.
- [ ] **Step 2:** Rename the test `AStoredEntryLongerThanItDeclaresNeverPassesTheLimit`. Accept either result: the document of the first 10 bytes (equal to `Read(Text551[..10])` under the comparer), or the single `FileTooLarge`. With the limit at `Text551.Length`, accept the same 10-byte document or the whole file. Any other document fails. The comment says which runtimes do which.
- [ ] **Step 3:** Run the suite under both runtimes. Commit `test: accept both runtimes' reading of a stored GEDZIP entry`.

### Task 2: Manifest, committed files and guard

**Files:** Create `tests/corpus/public/manifest.json`, `tests/corpus/public/README.md`, `tests/corpus/public/gedcom7code/{5,7}/` with its `LICENSE`, `tests/corpus/public/seed-exports/` with its `LICENSE`, `tests/Gedcom.Vector.Tests/Corpus/PublicCorpus.cs`, `tests/Gedcom.Vector.Tests/Corpus/PublicCorpusTests.cs`. Modify `.gitattributes`, `.gitignore`, `CorpusPaths.cs`.

**Interfaces:** Produces
- A manifest entry: `path`, `repository`, `commit`, `sourcePath`, `sha256` (lower-case hex), `license` (SPDX id or `none stated`), `origin` (the program, or `hand-written`), `stored` (`committed` or `downloaded`). `path` is relative to `tests/corpus/public/` for a committed file and to `tests/corpus/downloaded/` for the others.
- `internal sealed record PublicCorpusFile(string Path, string Sha256, bool IsCommitted, string FullPath)`.
- `internal static class PublicCorpus`: `IReadOnlyList<PublicCorpusFile> Listed { get; }`, `IReadOnlyList<PublicCorpusFile> Present { get; }` (all committed files, and the downloaded ones found on disk, sorted by path), `byte[] ReadBytes(string path)`.
- `CorpusPaths.Root` (the repository root), `CorpusPaths.Public` and `CorpusPaths.Downloaded`.

- [ ] **Step 1: Write the failing tests:**
  - `EveryCommittedFileMatchesItsHash`.
  - `ManifestEntriesAreComplete`: no empty field, a 40-digit commit, a 64-digit hash, unique paths without `..`; 55 committed and 81 downloaded entries.
  - `EveryCommittedCorpusFileIsListed`: each file under `tests/corpus/public/` is in the manifest (apart from `manifest.json`, `expected-failures.json`, `README.md` and `LICENSE`), and each file under `tests/corpus/smoke/` is named in that folder's `README.md`.
  - `NoGedcomFileOutsideTheCorpus`: no `.ged` or `.gdz`, in any case, elsewhere in the repository, skipping `.git`, `.superpowers`, `artifacts`, `bin`, `obj` and the two git-ignored corpus folders.
  - `GuardMessagesNameTheFolderOnly`: the guard's file walk is a method that takes a root folder; given a temporary tree with `docs/Secret Name.ged`, its message holds `docs` and the count `1`, and not `Secret`.
- [ ] **Step 2:** Run `dotnet test --filter "FullyQualifiedName~PublicCorpusTests"`. Expected: FAIL, no manifest.
- [ ] **Step 3:** Add the 55 files byte for byte, the manifest with all 136 entries, and the README with the verdict table above. Replace `tests/corpus/** binary` in `.gitattributes` with the `.ged` and `.gdz` patterns, so README diffs show. Add `tests/corpus/downloaded/` to `.gitignore`.
- [ ] **Step 4:** Implement `PublicCorpus`, then run the tests. Expected: PASS. Check that `git ls-files --eol tests/corpus` shows `-text` for every data file. Commit `test: add a pinned public corpus and a guard against unlisted files`.

### Task 3: Download script and CI job

**Files:** Create `tools/Get-Corpus.ps1`. Modify `.github/workflows/ci.yml`, `PublicCorpusTests.cs`, `README.md` (one paragraph on running it).

**Interfaces:** Consumes the manifest. Produces `pwsh tools/Get-Corpus.ps1 [-Destination <folder>]`, whose default is `tests/corpus/downloaded`; and the variable `GEDCOM_VECTOR_REQUIRE_CORPUS`.

- [ ] **Step 1:** Write the test `DownloadedCorpusIsComplete` (`[SkippableFact]`): skipped when no downloaded file is present and `GEDCOM_VECTOR_REQUIRE_CORPUS` is not `1`; otherwise every downloaded entry exists and matches its hash, and a failure names the entries.
- [ ] **Step 2:** Write the script. For each downloaded entry it gets `https://raw.githubusercontent.com/<repository>/<commit>/<sourcePath>` (escaped), writes to a temporary file, checks the SHA-256, then moves it into place. A file already present with the right hash is kept. Three tries per file. It goes through all entries, lists every failure by manifest path, and exits 1 if there was any.
- [ ] **Step 3:** Check it by hand: a first run gets 81 files; a second gets none; one wrong hash in a copy of the manifest gives exit 1, names that entry and leaves no file.
- [ ] **Step 4:** Add the CI job `corpus` on `ubuntu-latest`: checkout, .NET setup, `actions/cache` on the folder with the manifest's hash as its key, the script, then `dotnet test -c Release` with `GEDCOM_VECTOR_REQUIRE_CORPUS=1`. Commit `ci: download the rest of the public corpus and test against it`.

### Task 4: Run every check over the public corpus

**Files:** Modify `LineAccountingTests.cs`, `SmokeCorpusMappingTests.cs`, `RoundTripTests.cs`, `CrossVersionRoundTripTests.cs`. Create `Corpus/ExpectedFailures.cs`, `tests/corpus/public/expected-failures.json`. `src/` as the triage rule requires.

**Interfaces:** Consumes `PublicCorpus.Present` and `ReadBytes`. Produces an expected-failure entry: `file`, `check` (`accounting`, `mapping`, `roundTrip`, `crossVersion` or `validate`), `message` and `count` (for `validate` only), `reason`. `ExpectedFailures.Check(string file, string check, string? failure)` passes when there is neither a failure nor an entry, or both; otherwise it fails with a value-free message.

- [ ] **Step 1: Write the tests:**
  - `ExpectedFailuresBiteBothWays`: a failure without an entry fails, and an entry without a failure fails.
  - `EveryExpectedFailureNamesAListedFileAndAReason`.
  - Theories over `PublicCorpus.Present`: `AccountsForEveryPublicLine`, `ModelAccountsForEveryPublicStructure`, `PublicCorpusMapsEveryStandardRecord`, `PublicCorpusRoundTrips` (CRLF and LF), `PublicCorpusConvertsBothWays` (through the existing `BothWays`). Each reuses the helper of its smoke or private counterpart and checks the same thing.
  - `.gdz` files are read through `GedzipAdapter.ParseGedzip` and skip the two accounting theories.
- [ ] **Step 2:** Run `tools/Get-Corpus.ps1` and the suite. Write the first result to the task report: per check, the files that fail and the count of failures, before any fix.
- [ ] **Step 3:** Work through the failures by the triage rule, one commit per library fix (`fix: ...`).
- [ ] **Step 4:** Run the suite with the downloaded files and without them. Expected: PASS both times. Commit `test: run the corpus checks over the public files`.
- [ ] **Step 5:** The report lists every fix and every `expected-failures.json` entry with its reason.

### Task 5: Validate the 7.0 output

**Files:** Create `tools/Test-GedValidate.ps1`. Modify `.github/workflows/ci.yml`, `expected-failures.json`. `src/` as the triage rule requires.

**Interfaces:** Consumes the manifest, `expected-failures.json` (`validate` entries) and `tests/Gedcom.Vector.AotSmoke` run as JIT (`<in> <out> --target 7.0`). Produces `pwsh tools/Test-GedValidate.ps1 [-WorkFolder <folder>]`, whose default is a new folder under the system's temporary folder; a work folder inside the repository is refused.

- [ ] **Step 1:** The script clones both repositories at the commits of Ruling 5 without submodules, checks each `HEAD`, builds `GedValidate` in Release, and runs it with `DOTNET_ROLL_FORWARD=Major` (it targets .NET 8). Its arguments are the registries folder, then the file; its own README leaves out the first.
- [ ] **Step 2:** Judge a run by its output, never by its exit code, which is the error count and wraps at 256 on Linux. `No errors found` means valid. Each line `Line <n>: <message>` is one error. Anything else, including `An error occurred`, an empty output or `Stopped after 100 errors`, is a failure of that file that only an entry with the message `*` can accept.
- [ ] **Step 3:** For every smoke and public file present: convert to 7.0, validate the output, and for a 7.0 input validate the input too. Compare by Ruling 4, with the line numbers removed. Unused `validate` entries fail the run. Print one line per file and the messages that were not expected; exit 1 on any failure.
- [ ] **Step 4:** Add the switch `-SelfTest`, run first in CI: a file without `HEAD.GEDC`, one with an invalid `SEX`, and one with 256 invalid `SEX` lines must each be reported as failing, and `minimal70.ged` as valid.
- [ ] **Step 5:** Run it, put the first result in the report, and work through the failures by the triage rule. Commit the fixes one by one, then `ci: validate the 7.0 output with GedValidate`. The step runs in the `corpus` job after the tests.

### Task 6: AOT run, private model test and documents

**Files:** Modify `tools/Compare-AotJit.ps1`, `LineAccountingTests.cs`, `README.md`, `docs/release-notes/2.0.0.md`, `docs/architecture.md`, the spec (section 7), the roadmap.

- [ ] **Step 1:** `Compare-AotJit.ps1` runs over the smoke corpus and the committed public files by default, including subfolders, and names each file by its path inside the corpus. A file with a `roundTrip` entry must still give identical results in both builds, but need not print `RoundTrip=ok`. Run it for `win-x64`. Expected: every comparison matches, no IL warning.
- [ ] **Step 2:** Add `ModelAccountsForEveryPrivateStructure` (`[SkippableFact]`), the private counterpart of `ModelAccountsForEverySmokeStructure`, with failures through `RoundTripTests.FileFailure`. The implementer checks it with a smoke file in the variable; only the controller runs it on the private file.
- [ ] **Step 3:** Spec: one-line notes at section 7 pointing to Rulings 1 and 4, and to the licence table. Release notes: a Plan 7 part with each behaviour change. README: the number of files and programs tested and the validator, stated as the results show. Roadmap: mark 7 done and awaiting merge, remove its items, add the `Open:` entries and the encoding option for 2.1.
- [ ] **Step 4:** Commit `docs: record the corpus and validator results`.

After Task 6 the controller runs the private tests, the A/B if `src/` changed, and the whole-branch review. The Linux results of the `corpus` and `aot` jobs need a push, so they are checked after the merge or on a pull request.
