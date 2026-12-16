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

.PARAMETER Job
  Passes --job to BenchmarkDotNet (for example short). Short jobs are too noisy for history.md, so this requires
  -NoHistory.
#>
[CmdletBinding()]
param(
    [string]$Label = '',
    [switch]$All,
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
$historyFile = Join-Path $repo 'docs/benchmarks/history.md'
$project = Join-Path $repo 'tests/Gedcom.Vector.Benchmarks'
$gatedFilters = @('*MeasureParsingGedcomVector', '*MeasureExporting*', '*QueryChildren*', '*CreateTreeContext', '*MeasureReadingStructures', '*MeasureReadingDocument')
# The gated set holds the rows with a baseline.json entry; an entry whose gateReferenceNs is null is recorded and never gated.
$gatedFilters += @('*MeasureWritingDocument', '*MeasureConvertingDocument')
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

function Get-BenchmarkFilters([string[]]$Explicit, [bool]$IncludeAll) {
    if ($Explicit.Count) { return @($Explicit) }
    if ($IncludeAll) { return @('*') }
    return @($gatedFilters)
}

if ($SelfTest) {
    # Runs this script in -ResultsOnly mode over canned reports and checks exit codes and warnings. No benchmark runs.
    $dir = Join-Path ([IO.Path]::GetTempPath()) ('run-benchmarks-selftest-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $failures = 0
    function Assert-Case([string]$name, [string]$baselineJson, [hashtable]$means, [int]$wantExit, [int]$wantWarnings) {
        $caseDir = Join-Path $dir ($name -replace '\W', '-')
        New-Item -ItemType Directory -Path $caseDir | Out-Null
        $bms = @($means.Keys | ForEach-Object { @{ Type = 'T'; Method = $_; Statistics = @{ Mean = $means[$_] }; Memory = @{ BytesAllocatedPerOperation = 1 } } })
        @{ Benchmarks = $bms } | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $caseDir 'T-report-full.json') -Encoding utf8
        $baseFile = Join-Path $caseDir 'baseline.json'
        Set-Content $baseFile $baselineJson -Encoding utf8
        $out = @(& pwsh -NoProfile -File $PSCommandPath -ResultsOnly $caseDir -NoHistory -BaselineFile $baseFile *>&1 | ForEach-Object { "$_" })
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
        $filters = @(Get-BenchmarkFilters $Filter ([bool]$All))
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
        $rows.Add("| $date | $commitLabel | $Label | $name | $(Format-Time $mean) | $allocText | $pctText |")
    }

    foreach ($gated in $baseline.benchmarks.PSObject.Properties.Name) {
        if (-not $seen.ContainsKey($gated)) { $warnings.Add("$gated is in baseline.json but missing from the results") }
    }

    $rows | ForEach-Object { Write-Host $_ }
    $warnings | ForEach-Object { Write-Warning $_ }
    if (-not $overGate) { Write-Host "No gated row is over +$threshold% versus its gate reference." }

    if (-not $NoHistory) {
        if (-not (Test-Path $historyFile)) {
            $header = @('# Benchmark history', '', '| Date | Commit | Label | Benchmark | Mean | Allocated | vs gate |', '|---|---|---|---|---|---|---|')
            Set-Content -Path $historyFile -Value $header -Encoding utf8
        }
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
