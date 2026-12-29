# Shortcuts in the line stage of a read: design

Date: 2026-12-29. Status: approved 2026-12-29. Issue: [#19](https://github.com/tafallen/gedcom-vector/issues/19), which first asked for byte-level UTF-8 reading. This design replaces that idea.

## Why

Before the typed model is built, a read finds each line, splits it into level, xref, tag and value, and takes the strings from the pools. Issue #19 proposed to do this on UTF-8 bytes. A throwaway test showed that nearly all of the gain comes from two shortcuts that work just as well on characters.

Time of that part alone, 10th percentile of many runs in one process:

| | Benchmark file (0.7 MB) | Large file (7.4 MB) |
| :--- | ---: | ---: |
| Today | 1.95 ms | 27.3 ms |
| Characters, cheaper lookups | 1.73 ms | 23.8 ms |
| Characters, cheaper lookups and the short path | 1.17 ms | 19.4 ms |
| Bytes, best case | 1.12 ms | 18.8 ms |
| Whole typed read, for scale | 8.8 ms | 176 ms |

So the ceiling is about 9% of a small read and 4% of a large one. Expect less: the test did not build structures, it kept the short path inside its own loop, and it had no protection against crafted xrefs.

## Goals

- A faster typed read, in every encoding.
- The same result for every input: documents, values, diagnostics, exceptions and written bytes.
- No file can make a read much slower by its choice of xrefs or tags.

Non-goals: less allocation (tags and xrefs are pooled already, and values must become strings), any change to finding line ends or decoding, reading bytes, a public API or option.

Anti-goal: two sets of rules for what a line means. The short path may only recognise lines that the full tokenizer reads in one obvious way.

## Approaches

1. **Shortcuts on the character path** (the maintainer's choice). Small change in internal files, helps every encoding.
2. Byte-level UTF-8 reading, as #19 says. About the same gain, but it needs a second reader and tokenizer, and must repeat the handling of undecodable text, over-long lines and line numbers. It allocated more in the test (1,138,400 B against 958,208 B).
3. No change. Most of a read is mapping and garbage collection, which neither of the others touches.

## Shortcut 1: a short path in the tokenizer

`GedcomLineTokenizer.Tokenize` first checks for the plainest form of a line:

    one digit, one space, a tag, then the end of the line or a space and the value

A line takes the short path when all of this holds:

- the first character is a digit 0 to 9, and the second a space;
- one or more characters `A` to `Z`, `a` to `z`, `0` to `9` or `_` follow, which are the tag;
- after them the line ends, or a space comes next. Everything after that one space is the value.

The result is the one the full tokenizer gives: a `Structure` line with that level, tag and value, no xref, and no flag set. `HasValue` is false when nothing follows the space.

Every other line goes to today's code, unchanged, from its first character. That includes lines with an xref, leading whitespace, extra spaces, a level of two or three digits, or a character that a tag cannot have.

The check sits inside `Tokenize`, so the encoding detector and the record splitter, which also call it, need no change. Today's code moves to an internal method that the tests can call on its own.

## Shortcut 2: cheaper lookups

**Xrefs and pointers.** `GedcomStringPool` hashes with `string.GetHashCode`, which is randomized per process. That protects against crafted files but costs more than short keys need. The pool will start with a cheap hash over all characters of the key.

A cheap hash is predictable, so a file could be made whose xrefs all collide, and each lookup would then walk a long chain. The protection:

- A lookup counts the entries it walks.
- When it passes 100, the pool changes to the randomized hash for the rest of its life and rebuilds its table once.
- The strings in the pool stay the same instances, with the same marks.

After the change, a crafted file costs what it costs today, plus one rebuild and lookups of at most about 100 steps until then. A normal file does not get near 100, because the table grows with its entries.

**Tags.** The tag pool gets the same hash. In front of it goes a small fixed table with one tag per slot, chosen from the tag's length and a few of its characters. A hit costs one comparison. A miss asks the pool and replaces the slot, so tags that collide cost one extra comparison and nothing builds up. The mark that says whether a tag's values are pooled is kept beside the tag.

The table must stay small: a structure reader is also made for a single piece of text, and it should not cost more to set up than to use.

## Tests that decide

- **The short path against the full tokenizer.** Both must give the same line, field by field, with every span at the same place in the input:
  - for every string up to a fixed length over a small alphabet (digits, space, tab, `@`, `_`, upper and lower case letters, an accented letter, punctuation), which covers every edge of the rule;
  - for every line of the checked-in and downloaded corpus.
- **The pool under attack.** Many keys with the same cheap hash, built in the test: the pool changes over once, still gives one instance per distinct key, keeps instances handed out before the change, and keeps the marks. A pool filled with ordinary xrefs (`@I1@` and up) does not change over.
- **The tag table.** Two tags in the same slot, asked for in turn, give the right string and mark each time.
- **Whole reads.** The existing suite passes unchanged, including the corpus round trips. A one-time comparison with `main` over the corpus gives the same diagnostics and the same written bytes.
- **The private file** is read and compared the same way, on the maintainer's machine only. Nothing about it goes into the repository.

## Benchmarks and the keep rule

An A/B against `main` in one session on a quiet machine: two runs a side, alternating, lower mean of each side.

- **Keep** when `MeasureReadingDocument` is at least 2% faster and no gated row is more than 2% slower.
- `ReadStageStructures` and `MeasureReadingLargeDocument` are reported beside it, with allocation.
- A gated row that runs no changed code and still moves by more than 2% is measured again on its own before it counts.
- The two shortcuts are separate commits, short path first, and each is measured. One that brings no measurable gain on `ReadStageStructures` is taken out, even when the two together pass. The same goes for the tag table on its own.
- If the rule fails, nothing is merged. The figures go into the benchmark notes and the issue.

## Files

- `src/Gedcom.Vector/Parsing/GedcomLineTokenizer.cs`: the short path.
- `src/Gedcom.Vector/Parsing/GedcomStringPool.cs`: the cheap hash and the change to the randomized one.
- `src/Gedcom.Vector/Parsing/GedcomStructureReader.cs`: the tag table, perhaps in a file of its own.
- Tests beside the existing ones for these classes, `docs/architecture.md`, and the benchmark notes.

## Left to the builder

- The cheap hash function, provided it uses every character of the key.
- The size of the tag table and the characters that choose a slot.
- The longest strings in the exhaustive test, provided it runs in a few seconds.
- Whether the limit of 100 steps should be lower.
