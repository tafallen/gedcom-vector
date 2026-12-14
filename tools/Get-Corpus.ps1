#Requires -Version 7
<#
.SYNOPSIS
Downloads the public corpus files that are not committed, at their pinned commits, and checks each against its SHA-256.

.DESCRIPTION
Reads tests/corpus/public/manifest.json. For every entry stored as "downloaded" it fetches
https://raw.githubusercontent.com/<repository>/<commit>/<sourcePath> (each path segment escaped), writes the bytes to a
temporary file in the destination, checks the SHA-256 and only then moves the file into place under its manifest path.

- A file that is already there with the right hash is kept and not fetched again. One with a wrong hash is fetched again,
  and removed when that fails.
- Each file gets three tries. A 404 or any other 4xx answer is not retried.
- The script goes through all entries, also after an unexpected error in one, then lists every failure by manifest path
  and exits 1 if there was one.
- It never writes outside the destination: an entry whose path is empty, absolute, has a drive or a backslash, or holds
  "." or ".." is refused as a failure and nothing is fetched for it.
- Temporary files are removed on every path, including a failure or an interrupted run.
- It uses no token and sends no personal data: only a public URL and a generic user agent.

A run prints one summary line, and a line for each failure. Nothing is printed for a file that was already present.

The tests (tests/Gedcom.Vector.Tests, PublicCorpusTests.DownloadedCorpusIsComplete) check the same hashes. Without these
files they are skipped, unless GEDCOM_VECTOR_REQUIRE_CORPUS is 1, as in the corpus CI job.

.PARAMETER Destination
The folder that receives the files. Defaults to tests/corpus/downloaded, which is git-ignored and is where the tests look.

.EXAMPLE
pwsh tools/Get-Corpus.ps1
#>
[CmdletBinding()]
param(
    [string]$Destination
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$manifestPath = Join-Path $repoRoot 'tests/corpus/public/manifest.json'
if (-not $Destination) { $Destination = Join-Path $repoRoot 'tests/corpus/downloaded' }
$maxTries = 3

function Get-Sha256([string]$path) {
    (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
}

# Returns an error text for a manifest entry that is not safe or complete, otherwise $null.
function Test-Entry($entry, [string]$root) {
    foreach ($name in 'path', 'repository', 'commit', 'sourcePath', 'sha256') {
        if (-not ($entry.PSObject.Properties.Name -contains $name) -or [string]::IsNullOrWhiteSpace([string]$entry.$name)) {
            return "the entry has no $name"
        }
    }
    if ($entry.repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$') { return 'the repository is not owner/name' }
    if ($entry.commit -notmatch '^[0-9a-f]{40}$') { return 'the commit is not 40 lower-case hexadecimal digits' }
    if ($entry.sha256 -notmatch '^[0-9a-f]{64}$') { return 'the sha256 is not 64 lower-case hexadecimal digits' }
    foreach ($field in 'path', 'sourcePath') {
        $value = [string]$entry.$field
        if ($value -match '[\\:\x00-\x1f]' -or $value.StartsWith('/')) { return "the $field is absolute or holds a backslash, a colon or a control character" }
        foreach ($segment in $value.Split('/')) {
            if ($segment -in '', '.', '..') { return "the $field has an empty, '.' or '..' segment" }
        }
    }
    $full = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine($root, [string]$entry.path))
    $prefix = $root.TrimEnd([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
    if (-not $full.StartsWith($prefix, [System.StringComparison]::Ordinal)) { return 'the path leaves the destination' }
    return $null
}

# Fetches one URL into $tempFile. Returns $null on success, otherwise an error text; sets $script:retryable.
function Receive-File([string]$url, [string]$tempFile) {
    $script:retryable = $true
    try {
        Invoke-WebRequest -Uri $url -OutFile $tempFile -TimeoutSec 120 -UserAgent 'Get-Corpus.ps1' | Out-Null
        return $null
    }
    catch {
        $status = $null
        if ($_.Exception -is [Microsoft.PowerShell.Commands.HttpResponseException]) { $status = [int]$_.Exception.Response.StatusCode }
        if ($status) {
            if ($status -ge 400 -and $status -lt 500 -and $status -ne 408 -and $status -ne 429) { $script:retryable = $false }
            return "HTTP $status"
        }
        return "network error: $($_.Exception.Message)"
    }
}

if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    Write-Host "FAIL: manifest not found at $manifestPath"
    exit 1
}
$entries = @(Get-Content -LiteralPath $manifestPath -Raw -Encoding utf8 | ConvertFrom-Json | Where-Object { $_.stored -eq 'downloaded' })
if ($entries.Count -eq 0) {
    Write-Host 'FAIL: the manifest lists no downloaded entry.'
    exit 1
}

New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$root = (Resolve-Path -LiteralPath $Destination).ProviderPath

$present = 0
$fetched = 0
$failures = [System.Collections.Generic.List[string]]::new()
$tempFile = Join-Path $root ('.get-corpus-' + [guid]::NewGuid().ToString('N') + '.tmp')

try {
    foreach ($entry in $entries) {
        $name = '(an entry without a path)'
        try {
            $name = [string]$entry.path
            $problem = Test-Entry $entry $root
            if ($problem) {
                $failures.Add("${name}: refused, $problem.")
                continue
            }

            $target = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine($root, [string]$entry.path))
            if ((Test-Path -LiteralPath $target -PathType Leaf) -and (Get-Sha256 $target) -eq $entry.sha256) {
                $present++
                continue
            }

            $segments = ([string]$entry.sourcePath).Split('/') | ForEach-Object { [uri]::EscapeDataString($_) }
            $url = "https://raw.githubusercontent.com/$($entry.repository)/$($entry.commit)/$($segments -join '/')"

            $error1 = $null
            for ($try = 1; $try -le $maxTries; $try++) {
                $error1 = Receive-File $url $tempFile
                if (-not $error1) {
                    $actual = Get-Sha256 $tempFile
                    if ($actual -eq $entry.sha256) { break }
                    $error1 = "hash is $actual, the manifest says $($entry.sha256)"
                }
                if (Test-Path -LiteralPath $tempFile) { Remove-Item -LiteralPath $tempFile -Force }
                if (-not $script:retryable) { break }
            }

            if ($error1) {
                $failures.Add("${name}: $error1.")

                # What is there has the wrong hash: it must not pass for the pinned file.
                if (Test-Path -LiteralPath $target -PathType Leaf) { Remove-Item -LiteralPath $target -Force }
                continue
            }

            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
            Move-Item -LiteralPath $tempFile -Destination $target -Force
            $fetched++
        }
        catch {
            # One entry that cannot be read or written does not stop the others.
            $failures.Add("${name}: $($_.Exception.Message)")
        }
    }
}
finally {
    if (Test-Path -LiteralPath $tempFile) { Remove-Item -LiteralPath $tempFile -Force }
}

Write-Host "Corpus: $($entries.Count) downloaded entries, $present already present, $fetched fetched, $($failures.Count) failed."
foreach ($failure in $failures) { Write-Host "FAIL: $failure" }
if ($failures.Count -gt 0) { exit 1 }
