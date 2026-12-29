# Line Stage Shortcuts Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A typed read takes less time to split lines and look up their tags and xrefs, with the same result for every input.

**Architecture:** `GedcomLineTokenizer.Tokenize` tries a short path for the plainest lines and hands every other line to today's code. `GedcomStringPool` starts with a cheap hash and changes to the randomized one when a lookup walks too far. `GedcomTagPool`, new, puts a small table in front of the pool of tags.

**Tech Stack:** .NET 10, C# 14, xUnit, BenchmarkDotNet.

**Spec:** `docs/superpowers/specs/2026-12-29-gv23-line-stage-shortcuts-design.md`

## Global Constraints

- Work in the worktree `C:\repos\gedcom-vector-shortcuts` on the branch `feature/line-shortcuts`, cut from local `main`. Do not push.
- Release build with 0 warnings and the full test suite passing before every commit.
- Conventional commits, ending with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`. One commit per shortcut, so that each can be measured and taken out.
- No public API change. Documents, values, diagnostics, exceptions and written bytes are the same as on `main` for every input.
- Keep rule: `MeasureReadingDocument` at least 2% faster, no gated row more than 2% slower. If it fails, nothing is merged.
- Benchmarks run on a quiet machine, both sides in one session.
- Never put the path, the content or the figures of a private file in the repository.

## Review Focus

1. A line whose value is empty after the space, `1 NOTE `: `HasValue` is false, as today (Task 1, `ShortAndFullPathsAgreeOnEveryShortLine`).
2. Digits and letters outside ASCII, such as `٣ NOTE x` or `1 NOTÉ x`: they do not take the short path (Task 1, same test; its alphabet has both).
3. The pool changes its hash during the very lookup that adds a key: the key returned is the right one and is in the pool once (Task 2, `CollidingKeysChangeTheHashOnce`).
4. A file with more distinct tags than the table has slots, such as many extension tags: every tag and mark is right (Task 3, `MoreTagsThanSlots`).
5. A line without a tag asks the tag pool for an empty key: it gives the empty string and no mark, and does not index an empty span (Task 3, `AnEmptyTagIsNotLookedUp`).

---

### Task 1: The short path

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/GedcomLineTokenizer.cs`
- Test: create `tests/Gedcom.Vector.Tests/Parsing/TokenizerShortPathTests.cs`; modify `tests/Gedcom.Vector.Tests/Corpus/PublicCorpusTests.cs`

**Interfaces:**
- Produces, on `GedcomLineTokenizer`:
  - `public static GedcomLine Tokenize(ReadOnlySpan<char> line)`, as today
  - `internal static bool TryTokenizePlain(ReadOnlySpan<char> line, out GedcomLine result)`
  - `internal static GedcomLine TokenizeFull(ReadOnlySpan<char> line)`, today's body of `Tokenize`

- [ ] **Step 1: Write the failing tests**

A helper `Same(GedcomLine a, GedcomLine b)` compares all twelve members. For `Text`, `Xref`, `Tag` and `Value` it compares place and length: both empty, or `a.Span == b.Span` (the span operator, not the text).

| Test | Asserts |
|---|---|
| `ShortAndFullPathsAgreeOnEveryShortLine` | for every string of length 0 to 6 over `0`, `9`, space, tab, `@`, `_`, `A`, `z`, `É`, `-`, `٣` (about 1.9 million): when `TryTokenizePlain` returns true, `Same(result, TokenizeFull(line))` |
| `TheShortPathTakesExactlyThePlainLines` | over the same strings: it returns true exactly when the line matches `\A[0-9] [A-Za-z0-9_]+( .*)?\z` with `RegexOptions.Singleline` |
| `ShortAndFullPathsAgreeOnTheCorpus` | for every line of every corpus file, read with `GedcomLineReader` in its detected encoding: `Same(Tokenize(line), TokenizeFull(line))`. In `PublicCorpusTests`, with the skip the other tests there use when the corpus is not downloaded |

The two exhaustive tests count the disagreements and keep the first ten for the message. They do not call `Assert` per string.

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter "FullyQualifiedName~TokenizerShortPath"`
Expected: the build fails, `TryTokenizePlain` and `TokenizeFull` are not defined.

- [ ] **Step 3: Implement**

Rename today's `Tokenize` to `TokenizeFull` without changing its body. `Tokenize` returns the plain result, or else `TokenizeFull(line)`. `TryTokenizePlain` tests the first two characters, walks the tag characters with the test of `IsValidTag`, and gives `Text = line`, no flags. The class comment says that the short path may only take lines the full one reads the same way.

- [ ] **Step 4: Run the tests**

Run the command of Step 2, then the full suite.
Expected: PASS. The two exhaustive tests together take less than 5 seconds; if not, lower the length to 5.

- [ ] **Step 5: Commit** as `perf: read plain lines with a short path in the tokenizer`

### Task 2: The cheap hash of the string pool

**Files:**
- Modify: `src/Gedcom.Vector/Parsing/GedcomStringPool.cs`
- Test: `tests/Gedcom.Vector.Tests/Parsing/GedcomStringPoolTests.cs`

**Interfaces:**
- Produces, on `GedcomStringPool`:
  - `internal const int MaxSteps = 100`
  - `internal static int CheapHash(ReadOnlySpan<char> key)`
  - `internal bool UsesRandomizedHash { get; }`
  - both `GetOrAdd` overloads and the constructors, as today

- [ ] **Step 1: Write the failing tests**

The test builds `2^k` keys with one hash from `k` pairs. For each pair it searches five-character strings `a` and `b` with `CheapHash(prefix + a) == CheapHash(prefix + b)`, where `prefix` is the first choice of every pair before it. About 100,000 tries find a pair. The hash keeps only a 32-bit state, so every mix of choices then collides.

| Test | Asserts |
|---|---|
| `CollidingKeysChangeTheHashOnce` | 256 colliding keys (8 pairs), in a pool with a mark (`key => key[0] is < 'N'`) that already holds 50 ordinary keys: `UsesRandomizedHash` is false before and true after; every key, asked for again as a new string, gives the instance and the mark it gave first; the mark function ran once per key |
| `AFewCollisionsKeepTheCheapHash` | 64 colliding keys: `UsesRandomizedHash` stays false, each key has one instance |
| `OrdinaryXrefsKeepTheCheapHash` | `@I1@` to `@I200000@`, `@F1@` to `@F100000@` and 50,000 keys of the form `@` + a GUID without dashes made from a seeded `Random` + `@`, in one pool of capacity 4: `UsesRandomizedHash` stays false |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter "FullyQualifiedName~GedcomStringPool"`
Expected: the build fails, `CheapHash` is not defined.

- [ ] **Step 3: Implement**

- `CheapHash`: FNV-1a over the UTF-16 units (start 2166136261, `h = (h ^ c) * 16777619`), then `h ^ (h >> 15)`.
- One private `Find` with the loop that the two overloads repeat today. It counts the entries it walks. Past `MaxSteps`, while the cheap hash is in use, the pool computes the randomized hash of every entry, rebuilds the buckets, sets `UsesRandomizedHash`, and looks the key up again.
- Entries keep their index, so strings and marks stay as they are.
- The class comment says why the hash is cheap at first and what the limit protects against.

- [ ] **Step 4: Run the tests**

Run the command of Step 2, then the full suite.
Expected: PASS.

- [ ] **Step 5: Commit** as `perf: hash xrefs and tags cheaply until keys collide`

### Task 3: The table of tags

**Files:**
- Create: `src/Gedcom.Vector/Parsing/GedcomTagPool.cs`
- Modify: `src/Gedcom.Vector/Parsing/GedcomStructureReader.cs` (`_tags` and its one use in `ProcessStructure`)
- Test: create `tests/Gedcom.Vector.Tests/Parsing/GedcomTagPoolTests.cs`

**Interfaces:**
- Consumes: `GedcomStringPool(int, Func<string, bool>)` and its `GetOrAdd(ReadOnlySpan<char>, out bool)`.
- Produces: `internal sealed class GedcomTagPool(Func<string, bool> mark)` with
  - `public string GetOrAdd(ReadOnlySpan<char> tag, out bool marked)`
  - `internal const int Slots = 128`
  - `internal static int Slot(ReadOnlySpan<char> tag)`

- [ ] **Step 1: Write the failing tests**

All with `GedcomStructureReader.IsPooledTag` as the mark:

| Test | Asserts |
|---|---|
| `TagsInOneSlotTakeTurns` | the test finds a marked and an unmarked tag with the same `Slot` among `_A0` to `_Z9` and `AAA` to `ZZZ`; asked for in turn three times, each gives its own instance and mark |
| `MoreTagsThanSlots` | 1,000 tags `_T0` to `_T999` and 1,000 `T0` to `T999`, twice: one instance per tag, the first thousand marked, the second not |
| `AnEmptyTagIsNotLookedUp` | the empty span gives `string.Empty`, not marked |
| `AHitDoesNotAllocate` | 1,000 lookups of `BIRT` after the first allocate 0 bytes |

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test tests/Gedcom.Vector.Tests -c Release --filter "FullyQualifiedName~GedcomTagPool"`
Expected: the build fails, `GedcomTagPool` is not defined.

- [ ] **Step 3: Implement**

- `Slot` mixes the length, the first, second and last character, and masks with `Slots - 1`.
- A slot holds the string and its mark. A hit is `SequenceEqual`; a miss takes both from the pool behind it and replaces the slot.
- `ProcessStructure` calls the one method, and uses the mark only when `ValuePool` is set. The comment there about not asking for a mark goes.

- [ ] **Step 4: Run the tests**

Run the command of Step 2, then the full suite.
Expected: PASS.

- [ ] **Step 5: Commit** as `perf: look up tags in a small table first`

### Task 4: Compare, measure, decide

**Files:**
- Modify: `docs/benchmarks/2026-12-16-stage-baseline.md`, `docs/architecture.md`; `docs/benchmarks/baseline.json` only as Step 5 says

- [ ] **Step 1: Compare whole reads with `main`**

A throwaway console program outside the repository, built once against each worktree. For every corpus file it prints the name and one SHA-256 over: every diagnostic (code, line, xref, path, message), the text written in the file's own version and in the other one, or the type and message of the exception. It runs with the default options, with `ValueChecks` full, and with parallel reading.

Expected: the two outputs are identical. The maintainer's private file is compared the same way, by the controller only, and only "same" or "different" is reported.

- [ ] **Step 2: Measure each step**

Four detached worktrees: `main`, and the commits of Tasks 1, 2 and 3. Two rounds, in the order main, 1, 2, 3, main, 1, 2, 3, in the background:

`pwsh tools/Run-Benchmarks.ps1 -Stages -NoHistory -Filter '*ReadStageStructures','*MeasureReadingDocument','*MeasureReadingLargeDocument'`

Take the lower mean of each. A step stays when `ReadStageStructures` is lower than after the step before it by more than the two rounds of either differ. Revert a step that does not, with a commit that gives the figures. If Task 2 goes, Task 3 may stay, because it does not depend on the hash.

- [ ] **Step 3: Measure the whole against the keep rule**

All gated rows, `main` against the branch head, order a b a b, `-NoHistory`, lower means. Measure a gated row that is over 2% slower and runs no changed code once more on its own. Record time and allocation of every row.

- [ ] **Step 4: Decide**

- The rule holds: go on.
- It fails: stop, keep the branch, and report the figures. Only the notes of Step 5 about the result then go to `main`, once the maintainer agrees.

- [ ] **Step 5: Write it down**

- The stage baseline notes get a section "2.3 line stage shortcuts": both tables, what stayed, what went, and the result of the rule.
- `docs/architecture.md`: the short path in the entry of `GedcomLineTokenizer`, and the hash, its limit and the tag table where the pools are described.
- `baseline.json`: lower a `gateReferenceNs` only where the new lower mean is under it.

- [ ] **Step 6: AOT check, full suite, commit** as `docs: record the line stage shortcuts and their figures`

Run: `pwsh tools/Compare-AotJit.ps1 -Rid win-x64`
Expected: no differences.
