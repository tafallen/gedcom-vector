#Requires -Version 7
<#
.SYNOPSIS
  Runs the Gedcom.Vector benchmarks and appends one row per benchmark to docs/benchmarks/history.md.

.DESCRIPTION
  Results are read from BenchmarkDotNet's JSON exporter output (BenchmarkDotNet.Artifacts/results/*-report*.json),
  never from console text. All times are normalised to nanoseconds for comparison. The gate reference for each
  benchmark is read from docs/benchmarks/baseline.json (gateReferenceNs, schema 2; schema 1 files are still read).
  The start1x block of a schema 2 file records the 1.3.2 references and is never read by the gate. A gated row more
  than 10 percent over its gate reference is printed as a warning and makes the exit code 3, after the history rows
  are written. A row whose gateReferenceNs is null is recorded and never gated. The exit code is 1 when the run or
  the parse fails, 0 otherwise. The console output of the BenchmarkDotNet run is kept in
  BenchmarkDotNet.Artifacts/benchmark-console.log.

.PARAMETER Label
  Free text recorded in the history row (for example "Plan 3 checkpoint").

.PARAMETER All
  Also run the competitor benchmarks (GedcomNetSDK, GeneGenie, FamilyTreeProject). They are context only.

.PARAMETER ResultsOnly
  Skip the run and parse an existing results directory (BenchmarkDotNet.Artifacts or its results subfolder).
  Writing history rows in this mode requires -Commit, because the results were measured at a commit this script
  cannot know. With -NoHistory nothing is written, so -Commit is optional.

.PARAMETER NoHistory
  Print the comparison without appending to history.md.

.PARAMETER Commit
  The commit the results were measured at, recorded in the history row. Without it, a live run records the short
  SHA of HEAD, suffixed -dirty when tracked files have uncommitted changes (untracked files are ignored).

.PARAMETER Stages
  Also run the stage rows (2.1 Plan 1): the read and write stages and ParseDistinctDates. They are recorded and never
  gated; a stage row missing from the results is a warning, since a stage row whose setup self-check fails is left
  out of the results while BenchmarkDotNet still exits 0.

.PARAMETER HistoryFile
  The history file to append to; docs/benchmarks/history.md by default.

.PARAMETER Job
  Passes --job to BenchmarkDotNet (for example short). Short jobs are too noisy for history.md, so this requires
  -NoHistory.
#>
[CmdletBinding()]
param(
    [string]$Label = '',
    [switch]$All,
    [switch]$Stages,
    [string]$HistoryFile = '',
    [string]$ResultsOnly = '',
    [switch]$NoHistory,
    [string]$BaselineFile = '',
    [string[]]$Filter = @(),
    [string]$Job = '',
    [string]$Commit = '',
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$baselineFile = if ($BaselineFile) { $BaselineFile } else { Join-Path $repo 'docs/benchmarks/baseline.json' }
$historyFile = if ($HistoryFile) { $HistoryFile } else { Join-Path $repo 'docs/benchmarks/history.md' }
$project = Join-Path $repo 'tests/Gedcom.Vector.Benchmarks'
$gatedFilters = @('*MeasureParsingGedcomVector', '*MeasureExporting*', '*QueryChildren*', '*CreateTreeContext', '*MeasureReadingStructures', '*MeasureReadingDocument')
# The gated set holds the rows with a baseline.json entry; an entry whose gateReferenceNs is null is recorded and never gated.
$gatedFilters += @('*MeasureWritingDocument', '*MeasureConvertingDocument', '*MeasureRoundTrip', '*MeasureReadingWithDiagnostics', '*MeasureReadingLargeDocument')
# Stage rows (2.1 Plan 1): run with -Stages or -All, recorded and never gated. Their stages are differences between rows.
$stageRows = @('ReadStageLines', 'ReadStageStructures', 'ReadStageMapped', 'ReadStageResolved', 'ReadStageResolvedNoChecks', 'ParseDistinctDates', 'WriteStageFill', 'WriteStageToStream')
$stageFilters = @('*ReadStage*', '*ParseDistinctDates', '*WriteStage*')
# Local-only benchmarks (they need GEDCOM_VECTOR_PRIVATE_CORPUS): recorded when run, never gated, never in CI.
$localOnly = @('MeasureReadingPrivateFile', 'MeasureWritingPrivateFile')
$competitors = @('MeasureParsingGedcomNetSDK', 'MeasureParsingGeneGenie', 'MeasureParsingFamilyTreeProject')
$threshold = 10.0
$inv = [cultureinfo]::InvariantCulture

function Format-Time([double]$ns) {
    if ($ns -ge 1e9) { return [string]::Format($inv, '{0:N3} s', $ns / 1e9) }
    if ($ns -ge 1e6) { return [string]::Format($inv, '{0:N3} ms', $ns / 1e6) }
    if ($ns -ge 1e3) { return [string]::Format($inv, '{0:N3} us', $ns / 1e3) }
    return [string]::Format($inv, '{0:N2} ns', $ns)
}

function Get-BenchmarkFilters([string[]]$Explicit, [bool]$IncludeAll, [bool]$IncludeStages = $false) {
    if ($Explicit.Count) { return @($Explicit) }
    if ($IncludeAll) { return @('*') }
    if ($IncludeStages) { return @($gatedFilters) + $stageFilters }
    return @($gatedFilters)
}

# Garbage collections per 1,000 operations by generation, as gen0/gen1/gen2, from BenchmarkDotNet's memory figures.
function Format-GcCounts($b) {
    $m = $b.Memory
    if (-not $m -or $null -eq $m.TotalOperations -or [double]$m.TotalOperations -le 0) { return 'n/a' }
    $ops = [double]$m.TotalOperations
    return (@($m.Gen0Collections, $m.Gen1Collections, $m.Gen2Collections) | ForEach-Object { [string]::Format($inv, '{0:0.##}', [double]$_ * 1000.0 / $ops) }) -join '/'
}

# The history header with the GC column. A file whose header predates the column has its header and separator
# replaced, once; the rows already in it keep their seven cells.
$historyHeader = '| Date | Commit | Label | Benchmark | Mean | Allocated | GCs/1k ops (0/1/2) | vs gate |'
$historySeparator = '|---|---|---|---|---|---|---|---|'
function Update-HistoryHeader([string]$path) {
    $lines = @(Get-Content $path)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -like '| Date | Commit |*') {
            if ($lines[$i] -like '*GCs/1k ops*') { return }
            $lines[$i] = $historyHeader
            if ($i + 1 -lt $lines.Count -and $lines[$i + 1] -like '|---|*') { $lines[$i + 1] = $historySeparator }
            Set-Content -Path $path -Value $lines -Encoding utf8
            return
        }
    }
}

if ($SelfTest) {
    # Runs this script in -ResultsOnly mode over canned reports and checks exit codes and warnings. No benchmark runs.
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('run-benchmarks-selftest-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $failures = 0
    function Assert-Case([string]$name, [string]$baselineJson, [hashtable]$means, [int]$wantExit, [int]$wantWarnings, [string[]]$extra = @()) {
        $caseDir = Join-Path $dir ($name -replace '\W', '-')
        New-Item -ItemType Directory -Path $caseDir | Out-Null
        $bms = @($means.Keys | ForEach-Object { @{ Type = 'T'; Method = $_; Statistics = @{ Mean = $means[$_] }; Memory = @{ BytesAllocatedPerOperation = 1 } } })
        @{ Benchmarks = $bms } | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $caseDir 'T-report-full.json') -Encoding utf8
        $baseFile = Join-Path $caseDir 'baseline.json'
        Set-Content $baseFile $baselineJson -Encoding utf8
        $out = @(& pwsh -NoProfile -File $PSCommandPath -ResultsOnly $caseDir -NoHistory -BaselineFile $baseFile @extra *>&1 | ForEach-Object { "$_" })
        $code = $LASTEXITCODE
        $warned = @($out | Where-Object { $_ -match 'WARNING: ' }).Count
        if ($code -eq $wantExit -and $warned -eq $wantWarnings) { Write-Host "PASS $name" }
        else { Write-Host "FAIL ${name}: exit $code (want $wantExit), warnings $warned (want $wantWarnings)"; $out | ForEach-Object { Write-Host "  $_" }; $script:failures++ }
    }
    $base2 = '{"schema":2,"benchmarks":{"A":{"meanNs":100,"gateReferenceNs":100,"allocatedBytes":1},"N":{"gateReferenceNs":null}},"start1x":{"commit":"x","benchmarks":{"A":{"gateReferenceNs":1},"B":{"gateReferenceNs":1}}}}'
    $base1 = '{"benchmarks":{"A":{"meanNs":100,"gateReferenceNs":100,"allocatedBytes":1}}}'
    function Assert-Filters([string]$name, [bool]$ok) {
        if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name"; $script:failures++ }
    }
    # Two appends to a history file with the old seven-column header: the header is upgraded once, old rows are kept.
    function Assert-History([string]$name) {
        $caseDir = Join-Path $dir ($name -replace '\W', '-')
        New-Item -ItemType Directory -Path $caseDir | Out-Null
        $bms = @(@{ Type = 'T'; Method = 'A'; Statistics = @{ Mean = 100.0 }; Memory = @{ BytesAllocatedPerOperation = 1; Gen0Collections = 1; Gen1Collections = 0; Gen2Collections = 0; TotalOperations = 1000 } })
        @{ Benchmarks = $bms } | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $caseDir 'T-report-full.json') -Encoding utf8
        $baseFile = Join-Path $caseDir 'baseline.json'
        Set-Content $baseFile $base2 -Encoding utf8
        $hist = Join-Path $caseDir 'history.md'
        $old = @('# Benchmark history', '', 'Intro.', '', '| Date | Commit | Label | Benchmark | Mean | Allocated | vs gate |', '|---|---|---|---|---|---|---|', '| d1 | c1 | | A | 1 ms | 1 B | 0.0% |', '| d2 | c2 | | A | 1 ms | 1 B | 0.0% |')
        Set-Content $hist $old -Encoding utf8
        foreach ($i in 1..2) { $null = & pwsh -NoProfile -File $PSCommandPath -ResultsOnly $caseDir -Commit "c$i" -BaselineFile $baseFile -HistoryFile $hist *>&1 }
        $lines = @(Get-Content $hist)
        $headers = @($lines | Where-Object { $_ -like '| Date | Commit |*' })
        $seps = @($lines | Where-Object { $_ -like '|---|*' })
        $new = @($lines | Where-Object { $_ -like '| * | c? | * | A |*' -and ($_.Split('|').Count - 2) -eq 8 })
        $ok = $headers.Count -eq 1 -and $headers[0] -like '*| GCs/1k ops (0/1/2) |*' -and $seps.Count -eq 1 -and ($seps[0].Split('|').Count - 2) -eq 8 -and
            ($lines -contains $old[6]) -and ($lines -contains $old[7]) -and $new.Count -eq 2
        if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name"; $lines | ForEach-Object { Write-Host "  $_" }; $script:failures++ }
    }
    try {
        $def = @(Get-BenchmarkFilters @() $false)
        Assert-Filters 'DefaultFiltersAreGatedOnly' ((($def -join '|') -eq ($gatedFilters -join '|')) -and ($def -notcontains '*') -and -not ($def -match 'PrivateFile'))
        Assert-Filters 'AllFilterIsStar' ((@(Get-BenchmarkFilters @() $true) -join '|') -eq '*')
        Assert-Filters 'ExplicitFilterWins' ((@(Get-BenchmarkFilters @('*X') $true) -join '|') -eq '*X')
        Assert-Case 'OverElevenPercentFails' $base2 @{ A = 111.0; N = 5.0 } 3 1
        Assert-Case 'UnderTenPercentPasses' $base2 @{ A = 109.0; N = 5.0 } 0 0
        Assert-Case 'NullReferenceNeverGated' $base2 @{ A = 100.0; N = 1e12 } 0 0
        Assert-Case 'Start1xNeverRead' $base2 @{ A = 100.0; N = 5.0; B = 1e9 } 0 1
        Assert-Case 'Schema1StillRead' $base1 @{ A = 111.0 } 3 1
        Assert-Case 'LocalOnlyNeverGated' $base2 @{ A = 100.0; N = 5.0; MeasureReadingPrivateFile = 1e12 } 0 0
        $stageFilters = @('*ReadStage*', '*ParseDistinctDates', '*WriteStage*')
        Assert-Filters 'StagesFilterAddsStageRows' ((@(Get-BenchmarkFilters @() $false $true) -join '|') -eq ((@($gatedFilters) + $stageFilters) -join '|'))
        Assert-Filters 'DefaultFiltersHaveNoStageRows' (-not (@(Get-BenchmarkFilters @() $false) | Where-Object { $stageFilters -contains $_ }))
        Assert-Case 'StageRowNeverGated' $base2 @{ A = 100.0; N = 5.0; ReadStageResolved = 1e12 } 0 0
        Assert-Case 'MissingStageRowWarns' $base2 @{ A = 100.0; N = 5.0; ReadStageLines = 1.0 } 0 7 @('-Stages')
        $gc = [pscustomobject]@{ Memory = [pscustomobject]@{ Gen0Collections = 30; Gen1Collections = 12; Gen2Collections = 0; TotalOperations = 1000 } }
        Assert-Filters 'GcColumnFormatsPerThousand' (((Format-GcCounts $gc) -eq '30/12/0') -and ((Format-GcCounts ([pscustomobject]@{ Method = 'X' })) -eq 'n/a'))
        Assert-History 'HistoryHeaderUpgradedOnce'
    }
    finally { Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue }
    if ($failures) { Write-Host "$failures self-test case(s) failed."; exit 1 }
    Write-Host 'All self-test cases passed.'
    exit 0
}

# Guards run before anything is measured.
if ($Job -and -not $NoHistory) {
    [Console]::Error.WriteLine('Short jobs are too noisy for history.md; add -NoHistory.')
    exit 1
}
if ($ResultsOnly -and -not $NoHistory -and -not $Commit) {
    [Console]::Error.WriteLine('-ResultsOnly needs -Commit <sha>: the results were measured at a commit this script cannot know.')
    exit 1
}

try {
    if (-not (Test-Path $baselineFile)) { throw "Missing gate reference file: $baselineFile" }
    $baseline = Get-Content $baselineFile -Raw | ConvertFrom-Json
    # Schema 1 files have no schema property. Only .benchmarks is read; start1x (schema 2) is a record, never a gate.
    if ($baseline.schema -and [int]$baseline.schema -gt 2) { throw "Unsupported baseline schema $($baseline.schema)" }

    # The commit stamp is taken before the run, so the rows this run appends to history.md cannot make it -dirty.
    if ($Commit) { $commitLabel = $Commit }
    elseif ($ResultsOnly) { $commitLabel = 'n/a' }   # only reachable with -NoHistory; nothing is written
    else {
        $commitLabel = (& git -C $repo rev-parse --short HEAD).Trim()
        if ($LASTEXITCODE -ne 0 -or -not $commitLabel) { throw 'git rev-parse failed' }
        $dirty = @(& git -C $repo status --porcelain --untracked-files=no)
        if ($LASTEXITCODE -ne 0) { throw 'git status failed' }
        if ($dirty.Count) { $commitLabel += '-dirty' }
    }

    if ($ResultsOnly) {
        $resultsDir = $ResultsOnly
        if (Test-Path (Join-Path $ResultsOnly 'results')) { $resultsDir = Join-Path $ResultsOnly 'results' }
    }
    else {
        $resultsDir = Join-Path $repo 'BenchmarkDotNet.Artifacts/results'
        if (Test-Path $resultsDir) { Remove-Item (Join-Path $resultsDir '*') -Force }
        $filters = @(Get-BenchmarkFilters $Filter ([bool]$All) ([bool]$Stages))
        $extra = @(if ($Job) { '--job'; $Job })
        Write-Host ('Benchmark filters: ' + ($filters -join ' ') + ' | extra: ' + ($extra -join ' '))
        # The console output is kept beside the results, so a failed run leaves its reason on disk.
        $artifacts = Join-Path $repo 'BenchmarkDotNet.Artifacts'
        New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
        $consoleLog = Join-Path $artifacts 'benchmark-console.log'
        Push-Location $repo
        try {
            & dotnet run -c Release --project $project -- --filter @filters --exporters json csv github @extra 2>&1 | Tee-Object -FilePath $consoleLog | Out-Host
            if ($LASTEXITCODE -ne 0) { throw "dotnet run failed with exit code $LASTEXITCODE; console output is in $consoleLog" }
        }
        finally { Pop-Location }
    }

    $jsonFiles = @(Get-ChildItem $resultsDir -Filter '*-report*.json' -ErrorAction SilentlyContinue)
    if (-not $jsonFiles.Count) { throw "No BenchmarkDotNet JSON report found in $resultsDir" }
    # One report per benchmark class, possibly in several JSON flavours: read all, de-duplicate by class and method.
    $byKey = [ordered]@{}
    foreach ($f in $jsonFiles) {
        $rep = Get-Content $f.FullName -Raw | ConvertFrom-Json
        if (-not $rep.Benchmarks) { throw "No benchmarks in $($f.FullName)" }
        foreach ($bm in $rep.Benchmarks) { $byKey["$($bm.Type).$($bm.Method)"] = $bm }
    }
    $benchmarks = @($byKey.Values)

    $date = (Get-Date).ToString('yyyy-MM-dd', $inv)
    $rows = New-Object System.Collections.Generic.List[string]
    $warnings = New-Object System.Collections.Generic.List[string]
    $overGate = 0

    $seen = @{}
    foreach ($b in $benchmarks) {
        $name = $b.Method
        $seen[$name] = $true
        if (-not $All -and $competitors -contains $name) { continue }
        $mean = [double]$b.Statistics.Mean
        $allocBytes = if ($b.Memory -and $null -ne $b.Memory.BytesAllocatedPerOperation) { [long]$b.Memory.BytesAllocatedPerOperation } else { $null }
        $allocText = if ($null -eq $allocBytes) { 'n/a' } else { [string]::Format($inv, '{0:N0} B', $allocBytes) }
        $ref = $baseline.benchmarks.$name
        if ($localOnly -contains $name) { $pctText = 'n/a (local only)' }   # recorded, never gated, no baseline entry
        elseif ($stageRows -contains $name) { $pctText = 'n/a (stage)' }   # recorded, never gated, no baseline entry
        elseif ($ref -and $null -eq $ref.gateReferenceNs) { $pctText = 'n/a' }   # recorded, never gated
        elseif ($ref) {
            $pct = ($mean - [double]$ref.gateReferenceNs) / [double]$ref.gateReferenceNs * 100.0
            $pctText = [string]::Format($inv, '{0:+0.0;-0.0;0.0}%', $pct)
            if ($pct -gt $threshold) { $overGate++; $warnings.Add("$name is $pctText versus its gate reference ($(Format-Time $mean) against $(Format-Time $ref.gateReferenceNs))") }
        }
        elseif ($competitors -contains $name) { $pctText = 'n/a (context only)' }
        else {
            $pctText = 'no gate reference'
            $warnings.Add("$name has no entry in baseline.json (no gate reference)")
        }
        $rows.Add("| $date | $commitLabel | $Label | $name | $(Format-Time $mean) | $allocText | $(Format-GcCounts $b) | $pctText |")
    }

    foreach ($gated in $baseline.benchmarks.PSObject.Properties.Name) {
        if (-not $seen.ContainsKey($gated)) { $warnings.Add("$gated is in baseline.json but missing from the results") }
    }
    if ($Stages -or $All) {
        foreach ($stage in $stageRows) {
            if (-not $seen.ContainsKey($stage)) { $warnings.Add("$stage is a stage row but missing from the results (its setup self-check may have failed)") }
        }
    }

    $rows | ForEach-Object { Write-Host $_ }
    $warnings | ForEach-Object { Write-Warning $_ }
    if (-not $overGate) { Write-Host "No gated row is over +$threshold% versus its gate reference." }

    if (-not $NoHistory) {
        if (-not (Test-Path $historyFile)) {
            $header = @('# Benchmark history', '', $historyHeader, $historySeparator)
            Set-Content -Path $historyFile -Value $header -Encoding utf8
        }
        else { Update-HistoryHeader $historyFile }
        Add-Content -Path $historyFile -Value $rows -Encoding utf8
        Write-Host "Appended $($rows.Count) rows to $historyFile"
    }
    if ($overGate) {
        [Console]::Error.WriteLine("$overGate gated row(s) over +$threshold% versus the gate reference.")
        exit 3
    }
    exit 0
}
catch {
    [Console]::Error.WriteLine($_)
    exit 1
}
