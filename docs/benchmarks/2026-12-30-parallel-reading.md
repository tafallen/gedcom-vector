# Reading one file on several threads (2026-12-30)

`GedcomImportOptions.MaxDegreeOfParallelism` compared at 1, 2, 4 and 0 (all processors), on 2.3.0 (`7c8151e`).

## Result

- **First read of a program:** 21 to 51% faster on all processors with workstation garbage collection (GC), the .NET default, and 14 to 53% faster with server GC.
- **Repeat reads, workstation GC:** slower on files of about 3.5 MB, and no clear change from 7 to 43 MB.
- **Repeat reads, server GC:** slower on one 3.5 MB file, faster on every other file, and 54 to 59% faster from 30 MB.

The default stays at one thread, because a parallel read allocates more and has a larger peak heap ([2.1.0 release notes](../release-notes/2.1.0.md#parallel-reading)). The smallest size read in parallel stays at 3,000,000 bytes, because the first read gains at that size.

## Method

AMD Ryzen AI 7 350 (8 cores, 16 threads), Windows 11, .NET 10, on an otherwise idle machine, with a throwaway program that is not in the repository. Each run read the file from memory with the default options apart from the thread count.

- **Plain** files are the benchmark file at 5, 10 and 40 times its size. **Rich** files are generated with four cited events, a cited name and a note for each person, and 400 source records.
- **Repeat reads:** in one process per file and GC mode, after at least 2.5 seconds of warm-up. The thread counts alternated, with a full collection before each read. Median of 21 reads, or of 9 above 10 MB.
- **First read:** a new process for each read, 1 thread and all processors alternating. Median of 7 processes each. The time includes compiling the reader's code, but not starting the process.
- `DOTNET_gcServer` set the GC mode.

## Repeat reads

Median ms. The change is all processors against one thread.

| File | GC | 1 thread | 2 | 4 | All | Change |
|---|---|---:|---:|---:|---:|---:|
| Rich, 3.5 MB | workstation | 52 | 56 | 61 | 66 | +27% |
| Plain, 3.7 MB | workstation | 76 | 91 | 87 | 88 | +16% |
| Plain, 7.4 MB | workstation | 160 | 180 | 175 | 160 | 0% |
| Rich, 14.2 MB | workstation | 230 | 265 | 224 | 240 | +5% |
| Plain, 30.2 MB | workstation | 712 | 731 | 703 | 669 | -6% |
| Rich, 42.9 MB | workstation | 755 | 791 | 647 | 735 | -3% |
| Rich, 3.5 MB | server | 20 | 20 | 25 | 24 | +24% |
| Plain, 3.7 MB | server | 48 | 45 | 35 | 28 | -41% |
| Plain, 7.4 MB | server | 105 | 100 | 93 | 88 | -16% |
| Rich, 14.2 MB | server | 170 | 175 | 152 | 112 | -34% |
| Plain, 30.2 MB | server | 707 | 551 | 401 | 326 | -54% |
| Rich, 42.9 MB | server | 711 | 561 | 418 | 290 | -59% |

The workstation figures vary a lot: the middle half of the one-thread reads of the 7.4 MB file runs from 134 to 191 ms. Changes under about 15% there are no difference. The 10.8% gain measured for 2.1.0 on that file did not show here.

## First read of a program

Median ms, with the fastest and slowest.

| File | GC | 1 thread | All processors | Change |
|---|---|---:|---:|---:|
| Rich, 3.5 MB | workstation | 193 (171 to 244) | 150 (142 to 174) | -22% |
| Plain, 7.4 MB | workstation | 531 (466 to 619) | 259 (252 to 265) | -51% |
| Rich, 14.2 MB | workstation | 650 (589 to 729) | 372 (311 to 410) | -43% |
| Rich, 42.9 MB | workstation | 1,216 (1,128 to 1,324) | 966 (895 to 1,047) | -21% |
| Rich, 3.5 MB | server | 236 (218 to 359) | 204 (179 to 249) | -14% |
| Plain, 7.4 MB | server | 595 (585 to 657) | 294 (257 to 346) | -51% |
| Rich, 14.2 MB | server | 733 (652 to 781) | 346 (281 to 387) | -53% |
| Rich, 42.9 MB | server | 1,222 (1,107 to 1,288) | 731 (604 to 847) | -40% |

The likely reason is that .NET starts with quickly compiled, slower code and optimises it while it runs, and several threads share the slow period. This was not tested on its own. If it is the reason, a program compiled ahead of time (Native AOT) would not see this gain.
