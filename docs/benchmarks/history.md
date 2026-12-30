# Benchmark history

One row per benchmark per checkpoint, appended by `tools/Run-Benchmarks.ps1`. The last column is the change in mean versus the gate reference in `baseline.json`. Rows up to the Plan 8 start compare with the 1.3.2 references (the Plan 1 Task 5 baseline, except the two export rows, which use the lower of the baseline and the .NET 8 start point); those references are kept as `start1x`. From the two Plan 8 end rows of 2026-12-16 on, the references are the 2.0.0 gate: the lower mean of two same-session runs at `0c4b42b`. Since Plan 8, a gated row above +10% fails the script (exit code 3); the row is still recorded. Competitor rows are context only. From 2.1 Plan 1 on, a column gives the garbage collections per 1,000 operations by generation (gen0/gen1/gen2); older rows have seven cells. The 2.2.0 release check of 2026-12-28 ran on a slower machine state: six rows are over +10%, but 2.1.0 measured in turn with it the same day (two runs each, four rows) gave lower means of 5.064 ms against 5.032 ms for `MeasureWritingDocument`, 15.933 against 15.841 for `MeasureRoundTrip`, 1.139 against 1.142 for `CreateTreeContext` and 183.9 against 183.5 for `MeasureReadingLargeDocument`, so 2.2.0 is no slower on them. The fixes made after that check (`b2cff2d` to `c30756e`) were measured the same way: 9.046 ms before against 8.979 after for `MeasureReadingDocument`, 16.189 against 15.882 for `MeasureRoundTrip`, 5.356 against 5.144 for `MeasureWritingDocument` and 26.518 against 26.752 for `MeasureConvertingDocument`.

| Date | Commit | Label | Benchmark | Mean | Allocated | GCs/1k ops (0/1/2) | vs gate |
|---|---|---|---|---|---|---|---|
| 2026-11-21 | 2da3f41 | start: 1.3.2 on .NET 8 | MeasureParsingGedcomVector | 3.05 ms | n/a | n/a |
| 2026-11-21 | 2da3f41 | start: 1.3.2 on .NET 8 | MeasureExporting | 1.54 ms | 4.57 MiB | n/a |
| 2026-11-21 | 2da3f41 | start: 1.3.2 on .NET 8 | MeasureExportingContext | 1.47 ms | 4.57 MiB | n/a |
| 2026-11-21 | 2da3f41 | start: 1.3.2 on .NET 8 | QueryChildrenLinq | 13.5 us | n/a | n/a |
| 2026-11-21 | 2da3f41 | start: 1.3.2 on .NET 8 | QueryChildrenFluent | 28.9 ns | n/a | n/a |
| 2026-11-21 | 2da3f41 | start: 1.3.2 on .NET 8 | CreateTreeContext | 0.97 ms | n/a | n/a |
| 2026-11-21 | 1a6ad5f | Task 1: net10 retarget | MeasureParsingGedcomVector | 2.99 ms | n/a | n/a |
| 2026-11-21 | 1a6ad5f | Task 1: net10 retarget | MeasureExporting | 2.30 ms | 4.57 MiB | n/a |
| 2026-11-21 | 1a6ad5f | Task 1: net10 retarget | MeasureExportingContext | 2.35 ms | 4.57 MiB | n/a |
| 2026-11-21 | 1a6ad5f | Task 1: net10 retarget | QueryChildrenLinq | 7.3 us | n/a | n/a |
| 2026-11-21 | 1a6ad5f | Task 1: net10 retarget | QueryChildrenFluent | 21.9 ns | n/a | n/a |
| 2026-11-21 | 1a6ad5f | Task 1: net10 retarget | CreateTreeContext | 0.94 ms | n/a | n/a |
| 2026-11-22 | 13f460f | Task 2: AOT binding | MeasureParsingGedcomVector | 3.01 ms | 2,681,534 B | n/a |
| 2026-11-22 | 13f460f | Task 2: AOT binding | MeasureExporting | 2.35 ms | 4,792,730 B | n/a |
| 2026-11-22 | 13f460f | Task 2: AOT binding | MeasureExportingContext | 2.46 ms | 4,792,433 B | n/a |
| 2026-11-22 | 13f460f | Task 2: AOT binding | QueryChildrenLinq | 7.27 us | 600 B | n/a |
| 2026-11-22 | 13f460f | Task 2: AOT binding | QueryChildrenFluent | 22.47 ns | 64 B | n/a |
| 2026-11-22 | 13f460f | Task 2: AOT binding | CreateTreeContext | 0.935 ms | 1,039,811 B | n/a |
| 2026-11-22 | 08070d2 | Task 5: .NET 10 baseline (also post-Task-4 checkpoint) | MeasureParsingGedcomVector | 3.254 ms | 2,681,454 B | 0.0% |
| 2026-11-22 | 08070d2 | Task 5: .NET 10 baseline (also post-Task-4 checkpoint) | MeasureParsingGedcomNetSDK | 2.127 s | 2,590,067,576 B | n/a (context only) |
| 2026-11-22 | 08070d2 | Task 5: .NET 10 baseline (also post-Task-4 checkpoint) | MeasureParsingGeneGenie | 26.654 ms | 2,822,824 B | n/a (context only) |
| 2026-11-22 | 08070d2 | Task 5: .NET 10 baseline (also post-Task-4 checkpoint) | MeasureParsingFamilyTreeProject | 172.905 ms | 96,965,216 B | n/a (context only) |
| 2026-11-22 | 08070d2 | Task 5: .NET 10 baseline (also post-Task-4 checkpoint) | MeasureExporting | 2.077 ms | 4,792,572 B | +34.8% |
| 2026-11-22 | 08070d2 | Task 5: .NET 10 baseline (also post-Task-4 checkpoint) | MeasureExportingContext | 2.197 ms | 4,792,544 B | +49.8% |
| 2026-11-22 | 08070d2 | Task 5: .NET 10 baseline (also post-Task-4 checkpoint) | QueryChildrenLinq | 7.469 us | 600 B | 0.0% |
| 2026-11-22 | 08070d2 | Task 5: .NET 10 baseline (also post-Task-4 checkpoint) | QueryChildrenFluent | 22.63 ns | 64 B | 0.0% |
| 2026-11-22 | 08070d2 | Task 5: .NET 10 baseline (also post-Task-4 checkpoint) | CreateTreeContext | 958.610 us | 1,039,830 B | 0.0% |
| 2026-11-22 | 70917af | Plan 2 Task 4: shared line reader factory | MeasureParsingGedcomVector | 3.297 ms | 2,681,484 B | +1.3% |
| 2026-11-22 | 70917af | Plan 2 Task 4: shared line reader factory | MeasureExporting | 2.454 ms | 4,792,566 B | +59.3% |
| 2026-11-22 | 70917af | Plan 2 Task 4: shared line reader factory | MeasureExportingContext | 1.913 ms | 4,792,946 B | +30.4% |
| 2026-11-22 | 70917af | Plan 2 Task 4: shared line reader factory | QueryChildrenLinq | 7.482 us | 600 B | +0.2% |
| 2026-11-22 | 70917af | Plan 2 Task 4: shared line reader factory | QueryChildrenFluent | 24.86 ns | 64 B | +9.9% |
| 2026-11-22 | 70917af | Plan 2 Task 4: shared line reader factory | CreateTreeContext | 1.235 ms | 1,039,935 B | +28.8% |
| 2026-11-23 | 2e42b15-dirty | Plan 2 Task 7: reading benchmark added | MeasureParsingGedcomVector | 3.122 ms | 2,681,463 B | -4.0% |
| 2026-11-23 | 2e42b15-dirty | Plan 2 Task 7: reading benchmark added | MeasureExporting | 1.558 ms | 4,792,939 B | +1.2% |
| 2026-11-23 | 2e42b15-dirty | Plan 2 Task 7: reading benchmark added | MeasureExportingContext | 1.495 ms | 4,792,984 B | +1.9% |
| 2026-11-23 | 2e42b15-dirty | Plan 2 Task 7: reading benchmark added | QueryChildrenLinq | 7.380 us | 600 B | -1.2% |
| 2026-11-23 | 2e42b15-dirty | Plan 2 Task 7: reading benchmark added | QueryChildrenFluent | 22.22 ns | 64 B | -1.8% |
| 2026-11-23 | 2e42b15-dirty | Plan 2 Task 7: reading benchmark added | CreateTreeContext | 1.227 ms | 1,039,844 B | +28.0% |
| 2026-11-23 | 2e42b15-dirty | Plan 2 Task 7: reading benchmark added | MeasureReadingStructures | 6.611 ms | 8,374,390 B | no gate reference |
| 2026-11-23 | c5b9d64 | Plan 2 Task 8: text round-trip API, shared decode | MeasureParsingGedcomVector | 3.100 ms | 2,681,559 B | -4.7% |
| 2026-11-23 | c5b9d64 | Plan 2 Task 8: text round-trip API, shared decode | MeasureExporting | 1.565 ms | 4,792,899 B | +1.6% |
| 2026-11-23 | c5b9d64 | Plan 2 Task 8: text round-trip API, shared decode | MeasureExportingContext | 1.511 ms | 4,792,852 B | +3.0% |
| 2026-11-23 | c5b9d64 | Plan 2 Task 8: text round-trip API, shared decode | QueryChildrenLinq | 7.403 us | 600 B | -0.9% |
| 2026-11-23 | c5b9d64 | Plan 2 Task 8: text round-trip API, shared decode | QueryChildrenFluent | 22.85 ns | 64 B | +1.0% |
| 2026-11-23 | c5b9d64 | Plan 2 Task 8: text round-trip API, shared decode | CreateTreeContext | 1.229 ms | 1,039,858 B | +28.2% |
| 2026-11-23 | c5b9d64 | Plan 2 Task 8: text round-trip API, shared decode | MeasureReadingStructures | 6.543 ms | 8,374,390 B | -1.0% |
| 2026-11-23 | 867ef17 | Plan 2 close-out | MeasureParsingGedcomVector | 3.055 ms | 2,681,504 B | -6.1% |
| 2026-11-23 | 867ef17 | Plan 2 close-out | MeasureExporting | 1.452 ms | 4,792,947 B | -5.8% |
| 2026-11-23 | 867ef17 | Plan 2 close-out | MeasureExportingContext | 1.503 ms | 4,792,977 B | +2.4% |
| 2026-11-23 | 867ef17 | Plan 2 close-out | QueryChildrenLinq | 7.277 us | 600 B | -2.6% |
| 2026-11-23 | 867ef17 | Plan 2 close-out | QueryChildrenFluent | 23.46 ns | 64 B | +3.7% |
| 2026-11-23 | 867ef17 | Plan 2 close-out | CreateTreeContext | 1.229 ms | 1,039,895 B | +28.2% |
| 2026-11-23 | 867ef17 | Plan 2 close-out | MeasureReadingStructures | 6.660 ms | 8,374,389 B | +0.7% |
| 2026-11-23 | 375772f | Plan 2 after final fix wave | MeasureParsingGedcomVector | 3.091 ms | 2,681,474 B | -5.0% |
| 2026-11-23 | 375772f | Plan 2 after final fix wave | MeasureExporting | 1.504 ms | 4,793,153 B | -2.4% |
| 2026-11-23 | 375772f | Plan 2 after final fix wave | MeasureExportingContext | 1.497 ms | 4,792,941 B | +2.1% |
| 2026-11-23 | 375772f | Plan 2 after final fix wave | QueryChildrenLinq | 7.367 us | 600 B | -1.4% |
| 2026-11-23 | 375772f | Plan 2 after final fix wave | QueryChildrenFluent | 22.51 ns | 64 B | -0.5% |
| 2026-11-23 | 375772f | Plan 2 after final fix wave | CreateTreeContext | 1.223 ms | 1,039,881 B | +27.6% |
| 2026-11-23 | 375772f | Plan 2 after final fix wave | MeasureReadingStructures | 6.675 ms | 8,374,390 B | +1.0% |
| 2026-11-23 | bac2584 | Plan 3 Task 1 | MeasureParsingGedcomVector | 3.016 ms | 2,681,514 B | -7.3% |
| 2026-11-23 | bac2584 | Plan 3 Task 1 | MeasureExporting | 1.512 ms | 4,792,934 B | -1.8% |
| 2026-11-23 | bac2584 | Plan 3 Task 1 | MeasureExportingContext | 1.526 ms | 4,792,786 B | +4.0% |
| 2026-11-23 | bac2584 | Plan 3 Task 1 | QueryChildrenLinq | 7.332 us | 600 B | -1.8% |
| 2026-11-23 | bac2584 | Plan 3 Task 1 | QueryChildrenFluent | 23.21 ns | 64 B | +2.6% |
| 2026-11-23 | bac2584 | Plan 3 Task 1 | CreateTreeContext | 1.235 ms | 1,039,875 B | +28.8% |
| 2026-11-23 | bac2584 | Plan 3 Task 1 | MeasureReadingStructures | 6.480 ms | 8,374,333 B | -2.0% |
| 2026-11-23 | 80972a2 | Plan 3 Task 3 | MeasureParsingGedcomVector | 3.088 ms | 2,681,498 B | -5.1% |
| 2026-11-23 | 80972a2 | Plan 3 Task 3 | MeasureExporting | 1.607 ms | 4,792,913 B | +4.3% |
| 2026-11-23 | 80972a2 | Plan 3 Task 3 | MeasureExportingContext | 1.586 ms | 4,792,907 B | +8.2% |
| 2026-11-23 | 80972a2 | Plan 3 Task 3 | QueryChildrenLinq | 7.323 us | 600 B | -2.0% |
| 2026-11-23 | 80972a2 | Plan 3 Task 3 | QueryChildrenFluent | 22.57 ns | 64 B | -0.3% |
| 2026-11-23 | 80972a2 | Plan 3 Task 3 | CreateTreeContext | 1.213 ms | 1,039,851 B | +26.6% |
| 2026-11-23 | 80972a2 | Plan 3 Task 3 | MeasureReadingStructures | 6.506 ms | 8,374,750 B | -1.6% |
| 2026-11-24 | d86059f | Plan 3 Task 5 | MeasureParsingGedcomVector | 3.112 ms | 2,681,552 B | -4.4% |
| 2026-11-24 | d86059f | Plan 3 Task 5 | MeasureExporting | 1.485 ms | 4,792,941 B | -3.6% |
| 2026-11-24 | d86059f | Plan 3 Task 5 | MeasureExportingContext | 1.490 ms | 4,793,035 B | +1.6% |
| 2026-11-24 | d86059f | Plan 3 Task 5 | QueryChildrenLinq | 7.294 us | 600 B | -2.3% |
| 2026-11-24 | d86059f | Plan 3 Task 5 | QueryChildrenFluent | 22.74 ns | 64 B | +0.5% |
| 2026-11-24 | d86059f | Plan 3 Task 5 | CreateTreeContext | 1.224 ms | 1,039,876 B | +27.6% |
| 2026-11-24 | d86059f | Plan 3 Task 5 | MeasureReadingStructures | 6.318 ms | 8,374,750 B | -4.4% |
| 2026-11-24 | d86059f | Plan 3 Task 5 | MeasureReadingDocument | 8.884 ms | 8,890,748 B | n/a |
| 2026-11-24 | 803f4eb | Plan 3 Task 7 | MeasureParsingGedcomVector | 3.170 ms | 2,681,486 B | -2.6% |
| 2026-11-24 | 803f4eb | Plan 3 Task 7 | MeasureExporting | 1.605 ms | 4,792,857 B | +4.2% |
| 2026-11-24 | 803f4eb | Plan 3 Task 7 | MeasureExportingContext | 1.595 ms | 4,792,973 B | +8.8% |
| 2026-11-24 | 803f4eb | Plan 3 Task 7 | QueryChildrenLinq | 7.263 us | 600 B | -2.8% |
| 2026-11-24 | 803f4eb | Plan 3 Task 7 | QueryChildrenFluent | 22.91 ns | 64 B | +1.2% |
| 2026-11-24 | 803f4eb | Plan 3 Task 7 | CreateTreeContext | 1.230 ms | 1,039,905 B | +28.3% |
| 2026-11-24 | 803f4eb | Plan 3 Task 7 | MeasureReadingStructures | 6.323 ms | 8,374,750 B | -4.4% |
| 2026-11-24 | 803f4eb | Plan 3 Task 7 | MeasureReadingDocument | 5.767 ms | 8,628,187 B | n/a |
| 2026-11-24 | 989e3b8 | Plan 3 Task 8 | MeasureParsingGedcomVector | 3.135 ms | 2,681,570 B | -3.6% |
| 2026-11-24 | 989e3b8 | Plan 3 Task 8 | MeasureExporting | 1.571 ms | 4,792,964 B | +2.0% |
| 2026-11-24 | 989e3b8 | Plan 3 Task 8 | MeasureExportingContext | 1.606 ms | 4,792,994 B | +9.5% |
| 2026-11-24 | 989e3b8 | Plan 3 Task 8 | QueryChildrenLinq | 7.333 us | 600 B | -1.8% |
| 2026-11-24 | 989e3b8 | Plan 3 Task 8 | QueryChildrenFluent | 22.24 ns | 64 B | -1.7% |
| 2026-11-24 | 989e3b8 | Plan 3 Task 8 | CreateTreeContext | 1.206 ms | 1,039,878 B | +25.8% |
| 2026-11-24 | 989e3b8 | Plan 3 Task 8 | MeasureReadingStructures | 6.482 ms | 8,374,726 B | -2.0% |
| 2026-11-24 | 989e3b8 | Plan 3 Task 8 | MeasureReadingDocument | 5.851 ms | 8,628,187 B | n/a |
| 2026-11-24 | ccaee82 | Plan 3 Task 9 | MeasureParsingGedcomVector | 3.147 ms | 2,681,541 B | -3.3% |
| 2026-11-24 | ccaee82 | Plan 3 Task 9 | MeasureExporting | 1.649 ms | 4,792,982 B | +7.0% |
| 2026-11-24 | ccaee82 | Plan 3 Task 9 | MeasureExportingContext | 1.610 ms | 4,792,923 B | +9.8% |
| 2026-11-24 | ccaee82 | Plan 3 Task 9 | QueryChildrenLinq | 7.343 us | 600 B | -1.7% |
| 2026-11-24 | ccaee82 | Plan 3 Task 9 | QueryChildrenFluent | 24.11 ns | 64 B | +6.5% |
| 2026-11-24 | ccaee82 | Plan 3 Task 9 | CreateTreeContext | 1.204 ms | 1,039,925 B | +25.6% |
| 2026-11-24 | ccaee82 | Plan 3 Task 9 | MeasureReadingStructures | 6.493 ms | 8,374,886 B | -1.8% |
| 2026-11-24 | ccaee82 | Plan 3 Task 9 | MeasureReadingDocument | 5.835 ms | 8,628,634 B | n/a |
| 2026-11-24 | c25ce5e | Plan 3 Task 10 | MeasureParsingGedcomVector | 3.121 ms | 2,681,514 B | -4.1% |
| 2026-11-24 | c25ce5e | Plan 3 Task 10 | MeasureExporting | 1.551 ms | 4,793,063 B | +0.7% |
| 2026-11-24 | c25ce5e | Plan 3 Task 10 | MeasureExportingContext | 1.540 ms | 4,793,040 B | +5.0% |
| 2026-11-24 | c25ce5e | Plan 3 Task 10 | QueryChildrenLinq | 7.279 us | 600 B | -2.6% |
| 2026-11-24 | c25ce5e | Plan 3 Task 10 | QueryChildrenFluent | 22.58 ns | 64 B | -0.2% |
| 2026-11-24 | c25ce5e | Plan 3 Task 10 | CreateTreeContext | 1.232 ms | 1,039,869 B | +28.5% |
| 2026-11-24 | c25ce5e | Plan 3 Task 10 | MeasureReadingStructures | 6.345 ms | 8,374,870 B | -4.0% |
| 2026-11-24 | c25ce5e | Plan 3 Task 10 | MeasureReadingDocument | 31.949 ms | 18,400,806 B | n/a |
| 2026-11-24 | 3b6a507 | Plan 3 Task 11 | MeasureParsingGedcomVector | 3.177 ms | 2,681,472 B | -2.4% |
| 2026-11-24 | 3b6a507 | Plan 3 Task 11 | MeasureExporting | 1.521 ms | 4,793,047 B | -1.3% |
| 2026-11-24 | 3b6a507 | Plan 3 Task 11 | MeasureExportingContext | 1.520 ms | 4,793,041 B | +3.6% |
| 2026-11-24 | 3b6a507 | Plan 3 Task 11 | QueryChildrenLinq | 7.453 us | 600 B | -0.2% |
| 2026-11-24 | 3b6a507 | Plan 3 Task 11 | QueryChildrenFluent | 22.83 ns | 64 B | +0.9% |
| 2026-11-24 | 3b6a507 | Plan 3 Task 11 | CreateTreeContext | 1.232 ms | 1,039,884 B | +28.5% |
| 2026-11-24 | 3b6a507 | Plan 3 Task 11 | MeasureReadingStructures | 6.431 ms | 8,374,870 B | -2.7% |
| 2026-11-24 | 3b6a507 | Plan 3 Task 11 | MeasureReadingDocument | 31.984 ms | 18,751,492 B | n/a |
| 2026-11-24 | 1dfc07a | Plan 3 Task 11b perf | MeasureParsingGedcomVector | 3.210 ms | 2,681,581 B | -1.4% |
| 2026-11-24 | 1dfc07a | Plan 3 Task 11b perf | MeasureExporting | 1.711 ms | 4,793,078 B | +11.1% |
| 2026-11-24 | 1dfc07a | Plan 3 Task 11b perf | MeasureExportingContext | 1.698 ms | 4,792,996 B | +15.8% |
| 2026-11-24 | 1dfc07a | Plan 3 Task 11b perf | QueryChildrenLinq | 7.627 us | 600 B | +2.1% |
| 2026-11-24 | 1dfc07a | Plan 3 Task 11b perf | QueryChildrenFluent | 23.03 ns | 64 B | +1.8% |
| 2026-11-24 | 1dfc07a | Plan 3 Task 11b perf | CreateTreeContext | 1.233 ms | 1,039,894 B | +28.6% |
| 2026-11-24 | 1dfc07a | Plan 3 Task 11b perf | MeasureReadingStructures | 5.586 ms | 7,158,450 B | -15.5% |
| 2026-11-24 | 1dfc07a | Plan 3 Task 11b perf | MeasureReadingDocument | 16.390 ms | 12,922,934 B | n/a |
| 2026-11-24 | 76db8a6 | Plan 3 Task 12 | MeasureParsingGedcomVector | 3.219 ms | 2,681,556 B | -1.1% |
| 2026-11-24 | 76db8a6 | Plan 3 Task 12 | MeasureExporting | 1.720 ms | 4,793,215 B | +11.7% |
| 2026-11-24 | 76db8a6 | Plan 3 Task 12 | MeasureExportingContext | 1.647 ms | 4,793,007 B | +12.3% |
| 2026-11-24 | 76db8a6 | Plan 3 Task 12 | QueryChildrenLinq | 7.478 us | 600 B | +0.1% |
| 2026-11-24 | 76db8a6 | Plan 3 Task 12 | QueryChildrenFluent | 23.00 ns | 64 B | +1.6% |
| 2026-11-24 | 76db8a6 | Plan 3 Task 12 | CreateTreeContext | 1.231 ms | 1,039,849 B | +28.5% |
| 2026-11-24 | 76db8a6 | Plan 3 Task 12 | MeasureReadingStructures | 5.534 ms | 7,158,451 B | -16.3% |
| 2026-11-24 | 76db8a6 | Plan 3 Task 12 | MeasureReadingDocument | 18.217 ms | 14,335,558 B | n/a |
| 2026-11-25 | e71c720 | Plan 3 Task 13 | MeasureParsingGedcomVector | 3.208 ms | 2,681,559 B | -1.4% |
| 2026-11-25 | e71c720 | Plan 3 Task 13 | MeasureExporting | 1.629 ms | 4,792,804 B | +5.7% |
| 2026-11-25 | e71c720 | Plan 3 Task 13 | MeasureExportingContext | 1.586 ms | 4,792,842 B | +8.2% |
| 2026-11-25 | e71c720 | Plan 3 Task 13 | QueryChildrenLinq | 7.331 us | 600 B | -1.9% |
| 2026-11-25 | e71c720 | Plan 3 Task 13 | QueryChildrenFluent | 22.54 ns | 64 B | -0.4% |
| 2026-11-25 | e71c720 | Plan 3 Task 13 | CreateTreeContext | 1.234 ms | 1,039,878 B | +28.7% |
| 2026-11-25 | e71c720 | Plan 3 Task 13 | MeasureReadingStructures | 5.533 ms | 7,158,451 B | -16.3% |
| 2026-11-25 | e71c720 | Plan 3 Task 13 | MeasureReadingDocument | 18.901 ms | 14,335,583 B | n/a |
| 2026-11-29 | 7b4b93f | Plan 3 close-out | MeasureParsingGedcomVector | 3.565 ms | 2,681,514 B | +9.6% |
| 2026-11-29 | 7b4b93f | Plan 3 close-out | MeasureExporting | 1.797 ms | 4,792,971 B | +16.7% |
| 2026-11-29 | 7b4b93f | Plan 3 close-out | MeasureExportingContext | 1.844 ms | 4,792,769 B | +25.7% |
| 2026-11-29 | 7b4b93f | Plan 3 close-out | QueryChildrenLinq | 7.441 us | 600 B | -0.4% |
| 2026-11-29 | 7b4b93f | Plan 3 close-out | QueryChildrenFluent | 23.14 ns | 64 B | +2.2% |
| 2026-11-29 | 7b4b93f | Plan 3 close-out | CreateTreeContext | 1.241 ms | 1,039,857 B | +29.4% |
| 2026-11-29 | 7b4b93f | Plan 3 close-out | MeasureReadingStructures | 5.884 ms | 7,158,451 B | -11.0% |
| 2026-11-29 | 7b4b93f | Plan 3 close-out | MeasureReadingDocument | 19.649 ms | 14,335,562 B | n/a |
| 2026-11-30 | f88d124 | Plan 4 Task 6 | MeasureParsingGedcomVector | 3.647 ms | 2,682,013 B | +12.1% |
| 2026-11-30 | f88d124 | Plan 4 Task 6 | MeasureExporting | 1.846 ms | 4,796,270 B | +19.8% |
| 2026-11-30 | f88d124 | Plan 4 Task 6 | MeasureExportingContext | 1.869 ms | 4,794,112 B | +27.4% |
| 2026-11-30 | f88d124 | Plan 4 Task 6 | QueryChildrenLinq | 7.527 us | 600 B | +0.8% |
| 2026-11-30 | f88d124 | Plan 4 Task 6 | QueryChildrenFluent | 23.37 ns | 64 B | +3.3% |
| 2026-11-30 | f88d124 | Plan 4 Task 6 | CreateTreeContext | 1.226 ms | 1,039,924 B | +27.9% |
| 2026-11-30 | f88d124 | Plan 4 Task 6 | MeasureReadingStructures | 5.891 ms | 7,159,483 B | -10.9% |
| 2026-11-30 | f88d124 | Plan 4 Task 6 | MeasureReadingDocument | 24.374 ms | 15,300,066 B | n/a |
| 2026-11-30 | 2e99c72 | Plan 4 close-out | MeasureParsingGedcomVector | 3.643 ms | 2,682,110 B | +12.0% |
| 2026-11-30 | 2e99c72 | Plan 4 close-out | MeasureExporting | 1.879 ms | 4,795,546 B | +21.9% |
| 2026-11-30 | 2e99c72 | Plan 4 close-out | MeasureExportingContext | 1.899 ms | 4,794,294 B | +29.5% |
| 2026-11-30 | 2e99c72 | Plan 4 close-out | QueryChildrenLinq | 7.609 us | 600 B | +1.9% |
| 2026-11-30 | 2e99c72 | Plan 4 close-out | QueryChildrenFluent | 22.71 ns | 64 B | +0.3% |
| 2026-11-30 | 2e99c72 | Plan 4 close-out | CreateTreeContext | 1.227 ms | 1,039,914 B | +28.0% |
| 2026-11-30 | 2e99c72 | Plan 4 close-out | MeasureReadingStructures | 5.920 ms | 7,159,483 B | -10.4% |
| 2026-11-30 | 2e99c72 | Plan 4 close-out | MeasureReadingDocument | 24.439 ms | 15,299,861 B | n/a |
| 2026-12-02 | 544d52a | Plan 5 Task 4 | MeasureParsingGedcomVector | 3.302 ms | 2,681,496 B | +1.5% |
| 2026-12-02 | 544d52a | Plan 5 Task 4 | MeasureExporting | 2.653 ms | 4,792,504 B | +72.2% |
| 2026-12-02 | 544d52a | Plan 5 Task 4 | MeasureExportingContext | 2.718 ms | 4,792,664 B | +85.3% |
| 2026-12-02 | 544d52a | Plan 5 Task 4 | QueryChildrenLinq | 7.188 us | 600 B | -3.8% |
| 2026-12-02 | 544d52a | Plan 5 Task 4 | QueryChildrenFluent | 22.34 ns | 64 B | -1.3% |
| 2026-12-02 | 544d52a | Plan 5 Task 4 | CreateTreeContext | 988.194 us | 1,039,866 B | +3.1% |
| 2026-12-02 | 544d52a | Plan 5 Task 4 | MeasureReadingStructures | 6.022 ms | 7,158,539 B | -8.9% |
| 2026-12-02 | 544d52a | Plan 5 Task 4 | MeasureReadingDocument | 22.985 ms | 15,295,847 B | n/a |
| 2026-12-03 | cdfe689 | Plan 5 Task 7 | MeasureParsingGedcomVector | 5.408 ms | 2,681,498 B | +66.2% |
| 2026-12-03 | cdfe689 | Plan 5 Task 7 | MeasureExporting | 2.463 ms | 4,792,657 B | +59.9% |
| 2026-12-03 | cdfe689 | Plan 5 Task 7 | MeasureExportingContext | 2.447 ms | 4,792,897 B | +66.8% |
| 2026-12-03 | cdfe689 | Plan 5 Task 7 | QueryChildrenLinq | 10.943 us | 600 B | +46.5% |
| 2026-12-03 | cdfe689 | Plan 5 Task 7 | QueryChildrenFluent | 34.36 ns | 64 B | +51.8% |
| 2026-12-03 | cdfe689 | Plan 5 Task 7 | CreateTreeContext | 1.302 ms | 1,039,845 B | +35.8% |
| 2026-12-03 | cdfe689 | Plan 5 Task 7 | MeasureReadingStructures | 8.194 ms | 7,158,539 B | +23.9% |
| 2026-12-03 | cdfe689 | Plan 5 Task 7 | MeasureReadingDocument | 28.839 ms | 15,295,880 B | n/a |
| 2026-12-03 | 2100830 | Plan 5 Task 9 | MeasureParsingGedcomVector | 4.101 ms | 2,681,423 B | +26.0% |
| 2026-12-03 | 2100830 | Plan 5 Task 9 | MeasureExporting | 3.865 ms | 4,791,195 B | +150.9% |
| 2026-12-03 | 2100830 | Plan 5 Task 9 | MeasureExportingContext | 3.865 ms | 4,791,194 B | +163.5% |
| 2026-12-03 | 2100830 | Plan 5 Task 9 | QueryChildrenLinq | 10.091 us | 600 B | +35.1% |
| 2026-12-03 | 2100830 | Plan 5 Task 9 | QueryChildrenFluent | 32.02 ns | 64 B | +41.5% |
| 2026-12-03 | 2100830 | Plan 5 Task 9 | CreateTreeContext | 945.586 us | 1,039,748 B | -1.4% |
| 2026-12-03 | 2100830 | Plan 5 Task 9 | MeasureReadingStructures | 7.368 ms | 7,158,520 B | +11.4% |
| 2026-12-03 | 2100830 | Plan 5 Task 9 | MeasureReadingDocument | 28.226 ms | 15,295,703 B | n/a |
| 2026-12-03 | 2100830 | Plan 5 Task 9 | MeasureWritingDocument | 8.939 ms | 1,452,530 B | no gate reference |
| 2026-12-03 | ccd4a4c | Plan 5 Task 9 fix | MeasureParsingGedcomVector | 4.897 ms | 2,681,503 B | +50.5% |
| 2026-12-03 | ccd4a4c | Plan 5 Task 9 fix | MeasureExporting | 2.008 ms | 4,792,812 B | +30.3% |
| 2026-12-03 | ccd4a4c | Plan 5 Task 9 fix | MeasureExportingContext | 1.942 ms | 4,792,980 B | +32.4% |
| 2026-12-03 | ccd4a4c | Plan 5 Task 9 fix | QueryChildrenLinq | 10.089 us | 600 B | +35.1% |
| 2026-12-03 | ccd4a4c | Plan 5 Task 9 fix | QueryChildrenFluent | 31.79 ns | 64 B | +40.5% |
| 2026-12-03 | ccd4a4c | Plan 5 Task 9 fix | CreateTreeContext | 1.242 ms | 1,039,882 B | +29.5% |
| 2026-12-03 | ccd4a4c | Plan 5 Task 9 fix | MeasureReadingStructures | 7.230 ms | 7,158,539 B | +9.4% |
| 2026-12-03 | ccd4a4c | Plan 5 Task 9 fix | MeasureReadingDocument | 23.376 ms | 15,295,870 B | n/a |
| 2026-12-03 | ccd4a4c | Plan 5 Task 9 fix | MeasureWritingDocument | 8.658 ms | 1,452,752 B | n/a (ungated) |
| 2026-12-05 | 2745fa1 | Review fixes | MeasureReadingStructures | 5.634 ms | 6,761,709 B | -14.8% |
| 2026-12-05 | 2745fa1 | Review fixes | MeasureReadingDocument | 15.564 ms | 14,160,829 B | n/a |
| 2026-12-05 | 2745fa1 | Review fixes | MeasureWritingDocument | 4.451 ms | 1,452,741 B | n/a (ungated) |
| 2026-12-05 | d6f45ca | Review fixes 2 | MeasureReadingStructures | 5.353 ms | 5,634,518 B | -19.0% |
| 2026-12-05 | d6f45ca | Review fixes 2 | MeasureReadingDocument | 14.480 ms | 13,033,726 B | n/a |
| 2026-12-05 | d6f45ca | Review fixes 2 | MeasureWritingDocument | 4.590 ms | 1,452,618 B | n/a (ungated) |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | MeasureParsingGedcomVector | 4.948 ms | 2,681,470 B | +52.1% |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | MeasureExporting | 2.072 ms | 4,792,971 B | +34.5% |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | MeasureExportingContext | 2.074 ms | 4,792,896 B | +41.4% |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | QueryChildrenLinq | 10.262 us | 600 B | +37.4% |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | QueryChildrenFluent | 33.24 ns | 64 B | +46.9% |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | CreateTreeContext | 1.241 ms | 1,039,886 B | +29.4% |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | MeasureReadingStructures | 7.131 ms | 5,634,497 B | +7.9% |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | MeasureReadingDocument | 17.960 ms | 13,033,596 B | n/a |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | MeasureWritingDocument | 6.411 ms | 1,452,671 B | n/a (ungated) |
| 2026-12-06 | b45e76a | Plan 5b Task 10 | MeasureConvertingDocument | 31.877 ms | 18,639,339 B | n/a (ungated) |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | MeasureParsingGedcomVector | 14.912 ms | 13,033,778 B | +358.3% |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | MeasureExporting | 6.519 ms | 1,452,668 B | +323.2% |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | MeasureExportingContext | 6.811 ms | 1,452,569 B | +364.3% |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | QueryChildrenLinq | 13.217 us | 600 B | +77.0% |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | QueryChildrenFluent | 22.60 ns | 64 B | -0.1% |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | CreateTreeContext | 1.192 ms | 723,273 B | +24.4% |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | MeasureReadingStructures | 6.723 ms | 5,634,548 B | +1.7% |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | MeasureReadingDocument | 14.612 ms | 13,033,753 B | n/a |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | MeasureWritingDocument | 6.681 ms | 1,452,700 B | n/a (ungated) |
| 2026-12-07 | 673ef08 | Plan 6 Task 9 | MeasureConvertingDocument | 32.987 ms | 18,639,650 B | n/a (ungated) |
| 2026-12-16 | 09132a5 | Plan 8 start | MeasureParsingGedcomVector | 10.743 ms | 13,033,720 B | +230.2% |
| 2026-12-16 | 09132a5 | Plan 8 start | MeasureExporting | 4.345 ms | 1,452,757 B | +182.0% |
| 2026-12-16 | 09132a5 | Plan 8 start | MeasureExportingContext | 4.578 ms | 1,452,593 B | +212.1% |
| 2026-12-16 | 09132a5 | Plan 8 start | QueryChildrenLinq | 9.545 us | 600 B | +27.8% |
| 2026-12-16 | 09132a5 | Plan 8 start | QueryChildrenFluent | 15.62 ns | 64 B | -31.0% |
| 2026-12-16 | 09132a5 | Plan 8 start | CreateTreeContext | 1.063 ms | 707,263 B | +10.9% |
| 2026-12-16 | 09132a5 | Plan 8 start | MeasureReadingStructures | 4.572 ms | 5,634,484 B | -30.8% |
| 2026-12-16 | 09132a5 | Plan 8 start | MeasureReadingDocument | 10.023 ms | 13,033,696 B | n/a |
| 2026-12-16 | 09132a5 | Plan 8 start | MeasureWritingDocument | 4.444 ms | 1,452,864 B | n/a |
| 2026-12-16 | 09132a5 | Plan 8 start | MeasureConvertingDocument | 24.007 ms | 17,455,966 B | n/a |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | MeasureParsingGedcomVector | 3.085 ms | 2,681,591 B | -5.2% |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | MeasureExporting | 1.490 ms | 4,793,031 B | -3.3% |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | MeasureExportingContext | 1.483 ms | 4,793,032 B | +1.1% |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | QueryChildrenLinq | 7.449 us | 600 B | -0.3% |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | QueryChildrenFluent | 22.93 ns | 64 B | +1.3% |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | CreateTreeContext | 1.217 ms | 1,039,895 B | +26.9% |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | MeasureReadingStructures | 5.125 ms | 5,634,518 B | -22.5% |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | MeasureReadingDocument | 13.467 ms | 13,033,595 B | n/a |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | MeasureWritingDocument | 4.467 ms | 1,452,696 B | n/a (ungated) |
| 2026-12-16 | 3c0ff61 | Plan 8 start (1.x code on .NET 10) | MeasureConvertingDocument | 24.188 ms | 18,639,357 B | n/a (ungated) |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureParsingGedcomVector | 8.635 ms | 9,245,179 B | 0.0% |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureParsingGedcomNetSDK | 2.071 s | 2,590,176,304 B | n/a (context only) |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureParsingGeneGenie | 24.886 ms | 2,822,440 B | n/a (context only) |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureParsingFamilyTreeProject | 166.091 ms | 96,962,224 B | n/a (context only) |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureExporting | 4.319 ms | 1,452,829 B | 0.0% |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureExportingContext | 4.290 ms | 1,452,709 B | 0.0% |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | QueryChildrenLinq | 9.632 us | 600 B | 0.0% |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | QueryChildrenFluent | 15.60 ns | 64 B | 0.0% |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | CreateTreeContext | 1.052 ms | 707,263 B | 0.0% |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureReadingStructures | 4.571 ms | 5,634,468 B | 0.0% |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureReadingDocument | 8.596 ms | 9,245,115 B | 0.0% |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | ParseHebrewDates | 153.224 us | 192,000 B | n/a |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | ReadInfoDiagnostics | 716.056 us | 1,307,174 B | n/a |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureWritingDocument | 4.380 ms | 1,452,862 B | 0.0% |
| 2026-12-16 | 0c4b42b | Plan 8 end: 2.0.0 gate references (lower mean of two runs) | MeasureConvertingDocument | 24.447 ms | 17,455,998 B | 0.0% |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureParsingGedcomVector | 2.954 ms | 2,681,522 B | n/a (session reference) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureParsingGedcomNetSDK | 2.071 s | 2,590,067,600 B | n/a (context only) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureParsingGeneGenie | 25.303 ms | 2,822,799 B | n/a (context only) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureParsingFamilyTreeProject | 156.127 ms | 96,965,040 B | n/a (context only) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureExporting | 1.446 ms | 4,792,985 B | n/a (session reference) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureExportingContext | 1.481 ms | 4,792,981 B | n/a (session reference) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | QueryChildrenLinq | 7.408 us | 600 B | n/a (session reference) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | QueryChildrenFluent | 22.55 ns | 64 B | n/a (session reference) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | CreateTreeContext | 1.210 ms | 1,039,935 B | n/a (session reference) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureReadingStructures | 5.230 ms | 5,634,518 B | n/a (session reference) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureReadingDocument | 13.694 ms | 13,033,595 B | n/a (session reference) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureWritingDocument | 4.421 ms | 1,452,704 B | n/a (session reference) |
| 2026-12-16 | 3c0ff61 | Plan 8 end, same session: 1.x code on .NET 10 (lower mean of two runs; the reading, writing and converting rows ran 2.0 code of 2026-12-06) | MeasureConvertingDocument | 24.324 ms | 18,639,396 B | n/a (session reference) |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | MeasureParsingGedcomVector | 8.709 ms | 9,245,179 B | +0.8% |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | MeasureExporting | 4.356 ms | 1,452,854 B | +0.9% |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | MeasureExportingContext | 4.373 ms | 1,452,709 B | +1.9% |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | QueryChildrenLinq | 9.618 us | 600 B | -0.1% |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | QueryChildrenFluent | 16.79 ns | 64 B | +7.6% |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | CreateTreeContext | 1.055 ms | 707,263 B | +0.3% |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | MeasureReadingStructures | 4.600 ms | 5,634,468 B | +0.6% |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | MeasureReadingDocument | 8.550 ms | 9,245,115 B | -0.5% |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | ParseHebrewDates | 153.858 us | 192,000 B | n/a |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | ReadInfoDiagnostics | 714.428 us | 1,307,174 B | n/a |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | MeasureWritingDocument | 4.385 ms | 1,452,847 B | +0.1% |
| 2026-12-16 | 946866d | Plan 8 2.0 gate check | MeasureConvertingDocument | 24.658 ms | 17,455,992 B | +0.9% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | MeasureParsingGedcomVector | 8.704 ms | 9,245,179 B | +0.8% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | MeasureExporting | 4.575 ms | 1,452,829 B | +5.9% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | MeasureExportingContext | 4.408 ms | 1,452,658 B | +2.7% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | QueryChildrenLinq | 9.714 us | 600 B | +0.8% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | QueryChildrenFluent | 15.77 ns | 64 B | +1.1% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | CreateTreeContext | 1.058 ms | 707,263 B | +0.6% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | MeasureReadingStructures | 4.611 ms | 5,634,468 B | +0.9% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | MeasureReadingDocument | 8.697 ms | 9,245,115 B | +1.2% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | ParseHebrewDates | 167.246 us | 192,000 B | n/a |
| 2026-12-16 | 93dabd4 | Plan 8 release check | ReadInfoDiagnostics | 721.984 us | 1,307,174 B | n/a |
| 2026-12-16 | 93dabd4 | Plan 8 release check | MeasureWritingDocument | 4.293 ms | 1,452,848 B | -2.0% |
| 2026-12-16 | 93dabd4 | Plan 8 release check | MeasureConvertingDocument | 24.543 ms | 17,455,986 B | +0.4% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | MeasureParsingGedcomVector | 8.806 ms | 9,245,179 B | 1078.13/1015.63/312.5 | +2.0% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | MeasureExporting | 4.541 ms | 1,452,848 B | 140.63/140.63/140.63 | +5.1% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | MeasureExportingContext | 4.349 ms | 1,452,616 B | 125/125/125 | +1.4% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | QueryChildrenLinq | 9.669 us | 600 B | 0.06/0/0 | +0.4% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | QueryChildrenFluent | 15.54 ns | 64 B | 0.01/0/0 | -0.4% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | CreateTreeContext | 1.053 ms | 707,263 B | 95.7/93.75/23.44 | +0.1% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | MeasureReadingStructures | 4.537 ms | 5,634,468 B | 656.25/601.56/203.13 | -0.8% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | MeasureReadingDocument | 8.637 ms | 9,245,115 B | 1078.13/1015.63/312.5 | +0.5% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | MeasureRoundTrip | 13.585 ms | 10,698,504 B | 1531.25/1468.75/468.75 | -3.3% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | MeasureWritingDocument | 4.329 ms | 1,452,801 B | 140.63/140.63/140.63 | -1.2% |
| 2026-12-16 | 676bee5 | 2.1 Plan 1 (round-trip gate set) | MeasureConvertingDocument | 24.174 ms | 17,455,994 B | 2156.25/1656.25/375 | -1.1% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | MeasureParsingGedcomVector | 8.586 ms | 9,245,282 B | 1078.13/1015.63/312.5 | -0.6% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | MeasureExporting | 4.400 ms | 1,452,858 B | 140.63/140.63/140.63 | +1.9% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | MeasureExportingContext | 4.308 ms | 1,452,622 B | 125/125/125 | +0.4% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | QueryChildrenLinq | 9.633 us | 600 B | 0.06/0/0 | 0.0% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | QueryChildrenFluent | 15.59 ns | 64 B | 0.01/0/0 | -0.1% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | CreateTreeContext | 1.047 ms | 707,263 B | 95.7/93.75/23.44 | -0.5% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | MeasureReadingStructures | 4.520 ms | 5,634,476 B | 656.25/601.56/203.13 | -1.1% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | MeasureReadingDocument | 8.554 ms | 9,245,218 B | 1078.13/1015.63/312.5 | -0.5% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | MeasureReadingWithDiagnostics | 8.474 ms | 9,245,258 B | 1078.13/1015.63/312.5 | -2.2% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | MeasureRoundTrip | 13.713 ms | 10,698,527 B | 1531.25/1468.75/468.75 | -2.4% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | ReadStageLines | 499.960 us | 16,152 B | 0.98/0/0 | n/a (stage) |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | ReadStageStructures | 3.438 ms | 1,474,186 B | 164.06/62.5/39.06 | n/a (stage) |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | ReadStageMapped | 8.043 ms | 9,048,606 B | 1062.5/984.38/234.38 | n/a (stage) |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | ReadStageResolved | 8.620 ms | 9,245,113 B | 1078.13/1015.63/250 | n/a (stage) |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | ReadStageResolvedNoChecks | 8.253 ms | 9,244,673 B | 1078.13/1015.63/250 | n/a (stage) |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | ParseDistinctDates | 443.926 us | 1,200,000 B | 143.07/0/0 | n/a (stage) |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | MeasureWritingDocument | 4.386 ms | 1,452,857 B | 140.63/140.63/140.63 | +0.1% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | MeasureConvertingDocument | 24.127 ms | 17,456,098 B | 2156.25/1656.25/375 | -1.3% |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | WriteStageFill | 3.904 ms | 3,096 B | 0/0/0 | n/a (stage) |
| 2026-12-17 | da09d0c | 2.1 Plan 2 (deferred value checks) | WriteStageToStream | 4.005 ms | 3,144 B | 0/0/0 | n/a (stage) |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureReadingLargeDocument | 175.162 ms | 123,321,200 B | 14666.67/13666.67/1000 | -0.5% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureParsingGedcomVector | 8.315 ms | 9,589,900 B | 1109.38/984.38/328.13 | -3.7% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureExporting | 4.372 ms | 1,452,859 B | 140.63/140.63/140.63 | +1.2% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureExportingContext | 4.307 ms | 1,452,726 B | 125/125/125 | +0.4% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | QueryChildrenLinq | 9.368 us | 600 B | 0.06/0/0 | -2.7% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | QueryChildrenFluent | 15.44 ns | 64 B | 0.01/0/0 | -1.0% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | CreateTreeContext | 1.043 ms | 707,263 B | 95.7/93.75/23.44 | -0.8% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureReadingStructures | 4.463 ms | 5,634,820 B | 656.25/593.75/203.13 | -2.4% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureReadingDocument | 8.228 ms | 9,589,884 B | 1109.38/984.38/328.13 | -4.3% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureReadingWithDiagnostics | 8.446 ms | 9,590,708 B | 1109.38/984.38/328.13 | -2.5% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureRoundTrip | 13.896 ms | 11,042,987 B | 1578.13/1531.25/468.75 | -1.1% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureWritingDocument | 4.156 ms | 1,452,728 B | 140.63/140.63/140.63 | -5.1% |
| 2026-12-19 | 6620a01 | 2.1 Plan 3 (parallel reading) | MeasureConvertingDocument | 23.130 ms | 17,456,279 B | 2125/1625/343.75 | -5.4% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureReadingLargeDocument | 171.778 ms | 120,033,373 B | 14000/13000/1000 | -2.5% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureParsingGedcomVector | 8.582 ms | 9,078,986 B | 1046.88/1015.63/312.5 | -0.6% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureExporting | 4.216 ms | 1,452,745 B | 140.63/140.63/140.63 | -2.4% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureExportingContext | 4.318 ms | 1,452,835 B | 140.63/140.63/140.63 | +0.7% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | QueryChildrenLinq | 9.715 us | 600 B | 0.06/0/0 | +0.9% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | QueryChildrenFluent | 15.34 ns | 64 B | 0.01/0/0 | -1.7% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | CreateTreeContext | 878.839 us | 707,263 B | 95.7/93.75/23.44 | -16.4% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureReadingStructures | 4.533 ms | 5,634,956 B | 656.25/593.75/203.13 | -0.8% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureReadingDocument | 8.436 ms | 9,078,970 B | 1046.88/1015.63/312.5 | -1.9% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureReadingWithDiagnostics | 8.572 ms | 9,079,794 B | 1046.88/1015.63/312.5 | -1.1% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureRoundTrip | 13.283 ms | 10,532,606 B | 1515.63/1468.75/468.75 | -5.5% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureWritingDocument | 4.312 ms | 1,452,867 B | 140.63/140.63/140.63 | -1.6% |
| 2026-12-20 | 6c89c8f | 2.1 Plan 4 (read allocation) | MeasureConvertingDocument | 23.464 ms | 17,456,256 B | 2156.25/1656.25/375 | -4.0% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureReadingLargeDocument | 176.778 ms | 120,024,467 B | 14000/13000/1000 | +6.0% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureParsingGedcomVector | 8.835 ms | 9,078,986 B | 1046.88/1015.63/312.5 | +2.3% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureExporting | 4.549 ms | 1,452,764 B | 140.63/140.63/140.63 | +5.3% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureExportingContext | 4.655 ms | 1,452,796 B | 117.19/117.19/117.19 | +8.5% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | QueryChildrenLinq | 9.418 us | 600 B | 0.06/0/0 | -2.2% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | QueryChildrenFluent | 15.47 ns | 64 B | 0.01/0/0 | -0.9% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | CreateTreeContext | 1.071 ms | 771,569 B | 105.47/103.52/25.39 | +1.9% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureReadingStructures | 4.748 ms | 5,634,956 B | 656.25/593.75/203.13 | +3.9% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureReadingDocument | 8.624 ms | 9,078,970 B | 1046.88/1015.63/312.5 | +0.3% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureReadingWithDiagnostics | 8.907 ms | 9,079,794 B | 1046.88/1015.63/312.5 | +2.8% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureRoundTrip | 14.221 ms | 10,532,163 B | 1515.63/1468.75/468.75 | +1.2% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureWritingDocument | 4.562 ms | 1,452,821 B | 140.63/140.63/140.63 | +4.1% |
| 2026-12-25 | c6dba6e | 2.1.0 release check | MeasureConvertingDocument | 24.821 ms | 17,456,256 B | 2156.25/1656.25/375 | +1.5% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureReadingLargeDocument | 184.884 ms | 120,013,352 B | 14000/13000/1000 | +10.8% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureParsingGedcomVector | 9.011 ms | 9,078,986 B | 1046.88/1015.63/312.5 | +4.4% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureExporting | 5.012 ms | 1,452,792 B | 140.63/140.63/140.63 | +16.0% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureExportingContext | 5.229 ms | 1,452,757 B | 132.81/132.81/132.81 | +21.9% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | QueryChildrenLinq | 9.453 us | 600 B | 0.06/0/0 | -1.9% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | QueryChildrenFluent | 15.45 ns | 64 B | 0.01/0/0 | -0.9% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | CreateTreeContext | 1.195 ms | 772,049 B | 105.47/103.52/25.39 | +13.6% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureReadingStructures | 4.814 ms | 5,634,980 B | 656.25/593.75/203.13 | +5.3% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureReadingDocument | 8.933 ms | 9,078,994 B | 1046.88/1015.63/312.5 | +3.9% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureReadingWithDiagnostics | 9.060 ms | 9,079,818 B | 1046.88/1015.63/312.5 | +4.6% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureRoundTrip | 16.265 ms | 10,532,045 B | 1468.75/1437.5/437.5 | +15.8% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureWritingDocument | 5.141 ms | 1,452,765 B | 140.63/140.63/140.63 | +17.4% |
| 2026-12-28 | b2cff2d | 2.2.0 release check | MeasureConvertingDocument | 26.725 ms | 17,456,276 B | 2156.25/1656.25/375 | +9.3% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureReadingLargeDocument | 188.846 ms | 120,024,389 B | 14000/13000/1000 | +13.2% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureParsingGedcomVector | 8.534 ms | 9,078,978 B | 1046.88/1015.63/312.5 | +2.5% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureExporting | 5.605 ms | 1,452,741 B | 140.63/140.63/140.63 | +29.8% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureExportingContext | 5.277 ms | 1,452,528 B | 117.19/117.19/117.19 | +23.0% |
| 2026-12-30 | 4090393 | 2.3.0 release check | QueryChildrenLinq | 9.392 us | 600 B | 0.06/0/0 | -2.5% |
| 2026-12-30 | 4090393 | 2.3.0 release check | QueryChildrenFluent | 16.57 ns | 64 B | 0.01/0/0 | +6.2% |
| 2026-12-30 | 4090393 | 2.3.0 release check | CreateTreeContext | 1.251 ms | 772,048 B | 105.47/103.52/25.39 | +19.0% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureReadingStructures | 4.154 ms | 5,634,972 B | 656.25/593.75/203.13 | +1.0% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureReadingDocument | 8.636 ms | 9,078,986 B | 1046.88/1015.63/312.5 | +5.4% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureReadingWithDiagnostics | 8.734 ms | 9,079,730 B | 1046.88/1015.63/312.5 | +3.4% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureRoundTrip | 16.412 ms | 10,532,510 B | 1515.63/1468.75/468.75 | +16.8% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureWritingDocument | 5.463 ms | 1,452,719 B | 140.63/140.63/140.63 | +24.7% |
| 2026-12-30 | 4090393 | 2.3.0 release check | MeasureConvertingDocument | 26.459 ms | 17,456,472 B | 2156.25/1656.25/375 | +8.2% |
