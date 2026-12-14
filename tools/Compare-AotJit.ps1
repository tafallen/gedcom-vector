#Requires -Version 7
<#
.SYNOPSIS
Runs the smoke app as a Native AOT binary and as a JIT binary over a corpus and fails on any difference.

.DESCRIPTION
Publishes tests/Gedcom.Vector.AotSmoke twice: once with PublishAot=true into artifacts/aot and once with
PublishAot=false into artifacts/jit. Any "warning ILnnnn" in a publish log fails the run. Each publish restores and
builds in its own folder (artifacts/build/aot and artifacts/build/jit), so the two never share an obj or bin folder
and the folders of the normal build are not touched.

Both binaries then run over:
- every selected file of the corpus, for each export target (none, 5.5.1, 7.0). Without -Corpus that is the smoke
  corpus and every committed file of tests/corpus/public/manifest.json;
- every selected .ged file with --structures (the raw reader) and --model (the typed model and its export);
- two generated files nested to level 999, the deepest level GEDCOM allows, in each of those modes: a 5.5.1 chain of
  SOUR citations and NOTEs whose source xref a conversion to 7.0 renames, and a 7.0 chain of NOTEs and SOUR citations
  that the model holds down to level 100. The smoke app runs on a 256 KB stack, so these check the stack use of the
  Native AOT binary;
- a generated ANSEL file whose names have one or two marks on a letter, in each of those modes;
- the smoke corpus GEDZIP, for each export target, and as the source of a new GEDZIP;
- --config, which sets the library up through dependency injection: the configured limits must appear in stdout, and
  a size limit below the file's size must stop the read;
- the failure paths: bad arguments (exit 1), input or configuration that cannot be read (exit 2) and output that
  cannot be written (exit 3).

For every run the exit code, stdout, stderr and the bytes of the output file (compared by SHA-256) must be identical
between the two binaries, and the exit code must be the expected one. A --structures run must print RoundTrip=ok
(every record's text re-parses to the same structure), and so must a --model run (the same-version export, read back
and exported again, is byte-identical). Only a public file with a roundTrip entry in expected-failures.json need not
print it; its results must still be identical. The output of the ANSEL files must hold the composed text given here:
both binaries run without culture data, so they would agree on a wrong text too. A run that fails must leave no output
file, and no run may print the name or the folder of its input, output or configuration file.

One line per comparison is printed (file name, mode, match or DIFF); file contents are never printed. A public file is
named by its manifest path, so two files with one name can be told apart. Each output file is named by the number of
its run, so no run overwrites another's. The script exits 0 only if everything matches and neither publish logged an
IL warning.

A local Native AOT publish on Windows needs the Visual Studio C++ build tools, and vswhere.exe on PATH (it is in
"C:\Program Files (x86)\Microsoft Visual Studio\Installer").

.PARAMETER Rid
Runtime identifier to publish for, for example linux-x64 or win-x64.

.PARAMETER Corpus
One or more corpus directories, without their subfolders. A file in them is named by its file name only. Defaults to
tests/corpus/smoke and the committed files of tests/corpus/public.

.PARAMETER Include
One or more file name patterns selecting files of the corpus. Defaults to *.ged and *.gdz.

.PARAMETER SkipAot
Local dry run when no native toolchain is installed; CI never passes it. Builds the JIT binary twice, into
artifacts/aot and artifacts/jit, instead of publishing Native AOT, so the rest of the pipeline (corpus enumeration,
targets, failure-path checks, hash/stdout/exit comparison and the publish-log IL scan) can be exercised. A run with
this switch proves nothing about AOT.

.EXAMPLE
pwsh tools/Compare-AotJit.ps1 -Rid linux-x64

.EXAMPLE
pwsh tools/Compare-AotJit.ps1 -Rid win-x64 -Corpus "$HOME/Downloads" -Include "Some Private Tree.ged"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Rid,
    [string[]]$Corpus,
    [string[]]$Include = @('*.ged', '*.gdz'),
    [switch]$SkipAot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'tests/Gedcom.Vector.AotSmoke'
$artifacts = Join-Path $repoRoot 'artifacts'
$aotDir = Join-Path $artifacts 'aot'
$jitDir = Join-Path $artifacts 'jit'
$outRoot = Join-Path $artifacts 'out'
$exeName = if ($IsWindows) { 'Gedcom.Vector.AotSmoke.exe' } else { 'Gedcom.Vector.AotSmoke' }

$usePublic = -not $Corpus
if ($usePublic) { $Corpus = @(Join-Path $repoRoot 'tests/corpus/smoke') }

function Fail([string]$message) {
    Write-Host "FAIL: $message"
    exit 1
}

function Invoke-Publish([string]$label, [string[]]$extraArgs, [string]$outDir) {
    $publishArgs = @('publish', $project, '-c', 'Release', '-r', $Rid, '-o', $outDir,
        '--artifacts-path', (Join-Path $artifacts "build/$label"), '-nologo') + $extraArgs
    Write-Host "Publishing $label ($($extraArgs -join ' '))"
    $lines = @(& dotnet @publishArgs 2>&1 | ForEach-Object { "$_" })
    $code = $LASTEXITCODE
    $logPath = Join-Path $artifacts "$label-publish.log"
    Set-Content -Path $logPath -Value $lines
    if ($code -ne 0) {
        Write-Host ($lines | Select-Object -Last 15 | Out-String)
        Fail "dotnet publish for the $label binary failed with exit code $code (log: $logPath)."
    }
    $ilWarnings = @($lines | Where-Object { $_ -match 'warning IL\d{4}' } | Sort-Object -Unique)
    if ($ilWarnings.Count -gt 0) {
        Write-Host ($ilWarnings | Out-String)
        Fail "The $label publish logged $($ilWarnings.Count) IL warning(s)."
    }
    Write-Host "  $label publish succeeded with no IL warnings."
}

# A Native AOT publish has no managed entry assembly; a JIT build masquerading as AOT would ship one.
function Assert-NativeBuild([string]$dir) {
    if ($SkipAot) { return }
    $managed = Join-Path $dir 'Gedcom.Vector.AotSmoke.dll'
    if (Test-Path -LiteralPath $managed) {
        Fail "$managed exists: the 'aot' output is a managed build, not Native AOT."
    }
}

function Invoke-Smoke([string]$exe, [string[]]$arguments) {
    $psi = [System.Diagnostics.ProcessStartInfo]::new($exe)
    foreach ($a in $arguments) { $psi.ArgumentList.Add($a) }
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = [System.Text.UTF8Encoding]::new($false)
    $psi.UseShellExecute = $false
    $proc = [System.Diagnostics.Process]::Start($psi)
    $stdoutTask = $proc.StandardOutput.ReadToEndAsync()
    $stderrTask = $proc.StandardError.ReadToEndAsync()
    $proc.WaitForExit()
    [pscustomobject]@{ Exit = $proc.ExitCode; Stdout = $stdoutTask.GetAwaiter().GetResult(); Stderr = $stderrTask.GetAwaiter().GetResult() }
}

# Clean previous output so stale files can never mask a failure.
if (Test-Path $artifacts) { Remove-Item -Recurse -Force $artifacts }
New-Item -ItemType Directory -Force $artifacts, $outRoot | Out-Null

if ($SkipAot) {
    Write-Host 'WARNING: -SkipAot given. artifacts/aot is a JIT build; this run does NOT test Native AOT.'
    Invoke-Publish 'aot' @('-p:PublishAot=false', '--self-contained', 'false') $aotDir
}
else {
    Invoke-Publish 'aot' @('-p:PublishAot=true') $aotDir
}
Invoke-Publish 'jit' @('-p:PublishAot=false', '--self-contained', 'false') $jitDir

Assert-NativeBuild $aotDir
$aotExe = Join-Path $aotDir $exeName
$jitExe = Join-Path $jitDir $exeName
foreach ($exe in $aotExe, $jitExe) {
    if (-not (Test-Path $exe)) { Fail "Expected binary not found: $exe" }
}

# The run list. Every run gets <in> <out> and then Arguments.
$runs = [System.Collections.Generic.List[object]]::new()
function Add-Run {
    param(
        [string]$Name,
        [string]$Mode,
        [string]$InputPath,
        [string[]]$Arguments = @(),
        [int]$Expected = 0,
        # Lines that stdout must hold.
        [string[]]$Lines = @(),
        # Lines that the output file, read as UTF-8, must hold.
        [string[]]$OutputLines = @(),
        # Text that stderr must hold.
        [string]$ErrorText = '',
        # The extension of the output file.
        [string]$OutExtension = '.out',
        # Puts the output file in a folder that does not exist.
        [switch]$Unwritable,
        # Also accepts the exit code of a failed round trip (4), which leaves the output file.
        [switch]$MayFailRoundTrip
    )
    $runs.Add([pscustomobject]@{
        Name = $Name; Mode = $Mode; Input = $InputPath; Arguments = $Arguments; Expected = $Expected; Lines = $Lines; OutputLines = $OutputLines; ErrorText = $ErrorText
        OutExtension = $OutExtension; Unwritable = [bool]$Unwritable; MayFailRoundTrip = [bool]$MayFailRoundTrip
    })
}

function Add-TargetRuns([string]$name, [string]$path, [string[]]$outputLines = @()) {
    Add-Run $name 'none' $path -OutputLines $outputLines
    foreach ($t in '5.5.1', '7.0') { Add-Run $name $t $path @('--target', $t) -OutputLines $outputLines }
}

function Add-AllRuns([string]$name, [string]$path, [string[]]$outputLines = @(), [bool]$mayFailRoundTrip = $false) {
    Add-TargetRuns $name $path $outputLines
    [string[]]$lines = @(if (-not $mayFailRoundTrip) { 'RoundTrip=ok' })
    foreach ($mode in 'structures', 'model') {
        Add-Run $name $mode $path @("--$mode") -Lines $lines -OutputLines $outputLines -MayFailRoundTrip:$mayFailRoundTrip
    }
}

function Test-Included([string]$name) { [bool]($Include | Where-Object { $name -like $_ } | Select-Object -First 1) }

# The names of the ANSEL smoke file, composed. Escapes keep this file ASCII.
$anselSample = (Get-Item -LiteralPath (Join-Path $repoRoot 'tests/corpus/smoke/ansel-551.ged')).FullName
$anselNames = "1 NAME Ren`u{E9}e /Dupont/", "1 NAME Hel`u{FC}e /Dupont/", "1 NAME M`u{FC}ller /Dupont/", "1 NAME `u{D8}yvind /Dupont/"

foreach ($dir in $Corpus) {
    if (-not (Test-Path -LiteralPath $dir -PathType Container)) { Fail "Corpus directory not found: $dir" }
    $files = Get-ChildItem -LiteralPath $dir -File | Where-Object { Test-Included $_.Name } | Sort-Object Name
    foreach ($file in $files) {
        $outputLines = @(if ($file.FullName -eq $anselSample) { $anselNames })
        if ($file.Extension -ieq '.ged') { Add-AllRuns $file.Name $file.FullName $outputLines }
        else { Add-TargetRuns $file.Name $file.FullName }
    }
}

# The public files come from the manifest, not from the folder, so a stray file in it is neither read nor named.
if ($usePublic) {
    $publicDir = Join-Path $repoRoot 'tests/corpus/public'
    $roundTripFailures = @(Get-Content -Raw -LiteralPath (Join-Path $publicDir 'expected-failures.json') | ConvertFrom-Json |
        Where-Object check -CEQ 'roundTrip' | ForEach-Object file)
    $committed = @(Get-Content -Raw -LiteralPath (Join-Path $publicDir 'manifest.json') | ConvertFrom-Json |
        Where-Object stored -CEQ 'committed')
    if ($committed.Count -eq 0) { Fail 'The manifest of the public corpus lists no committed file.' }
    foreach ($entry in $committed) {
        if (-not (Test-Included (Split-Path -Leaf $entry.path))) { continue }
        $path = Join-Path $publicDir $entry.path
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { Fail "Public corpus file not found: $($entry.path)" }
        $path = (Get-Item -LiteralPath $path).FullName
        if ([System.IO.Path]::GetExtension($path) -ieq '.ged') { Add-AllRuns $entry.path $path -mayFailRoundTrip ($roundTripFailures -ccontains $entry.path) }
        else { Add-TargetRuns $entry.path $path }
    }
}
if ($runs.Count -eq 0) { Fail 'No corpus files selected.' }

# The fixed runs use the smoke corpus, whatever -Corpus selects.
$gedSample = Join-Path $repoRoot 'tests/corpus/smoke/utf8bom-551.ged'
$gdzSample = Join-Path $repoRoot 'tests/corpus/smoke/sample-70.gdz'
foreach ($sample in $gedSample, $gdzSample) {
    if (-not (Test-Path -LiteralPath $sample)) { Fail "Smoke corpus file not found: $sample" }
}

$fixtures = Join-Path $artifacts 'fixtures'
New-Item -ItemType Directory -Force $fixtures | Out-Null
function New-Fixture([string]$name, [string]$text) {
    $path = Join-Path $fixtures $name
    [System.IO.File]::WriteAllText($path, $text)
    $path
}

# A chain of NOTE and SOUR lines down to level 999, as in the deep input tests of the test project.
function New-DeepChain([string]$name, [string]$header, [string]$sourceXref, [int]$noteParity) {
    $text = [System.Text.StringBuilder]::new($header)
    $null = $text.Append("0 $sourceXref SOUR`n0 @I1@ INDI`n")
    foreach ($level in 1..999) {
        $line = if ($level % 2 -eq $noteParity) { "NOTE Note $level" } else { "SOUR $sourceXref" }
        $null = $text.Append("$level $line`n")
    }
    New-Fixture $name $text.Append("0 TRLR`n").ToString()
}

$deepInputs = @(
    New-DeepChain 'deep-551.ged' "0 HEAD`n1 GEDC`n2 VERS 5.5.1`n2 FORM LINEAGE-LINKED`n1 CHAR UTF-8`n" '@s-1@' 0
    New-DeepChain 'deep-70.ged' "0 HEAD`n1 GEDC`n2 VERS 7.0`n" '@S1@' 1
)
foreach ($deep in $deepInputs) {
    Add-AllRuns ('(' + [System.IO.Path]::GetFileName($deep) + ')') $deep
}

# ANSEL bytes, given as Latin-1, with the text they must become: two marks that compose one after the other, the same
# two marks in both orders, a horned letter that takes the second of its marks first, and a letter with no composed form.
$marks = [ordered]@{
    "`u{E3}`u{E2}e"  = "`u{1EBF}"
    "`u{E3}`u{F2}o"  = "`u{1ED9}"
    "`u{F2}`u{E3}o"  = "`u{1ED9}"
    "`u{E8}`u{E5}u"  = "`u{1D6}"
    "`u{E2}`u{F2}`u{BC}" = "`u{1EE3}`u{301}"
    "`u{E2}q"        = "q`u{301}"
}
$anselMarks = Join-Path $fixtures 'ansel-marks.ged'
$anselText = "0 HEAD`n1 GEDC`n2 VERS 5.5.1`n2 FORM LINEAGE-LINKED`n1 CHAR ANSEL`n"
$index = 0
foreach ($ansel in $marks.Keys) { $index++; $anselText += "0 @I$index@ INDI`n1 NAME $ansel /X/`n" }
[System.IO.File]::WriteAllText($anselMarks, $anselText + "0 TRLR`n", [System.Text.Encoding]::Latin1)
Add-AllRuns '(ansel-marks.ged)' $anselMarks @($marks.Values | ForEach-Object { "1 NAME $_ /X/" })

$txtInput = New-Fixture 'not-a-gedcom.txt' 'plain text'
$notAZip = New-Fixture 'not-a-zip.gdz' 'plain text'
$noManifest = Join-Path $fixtures 'no-manifest.gdz'
$zip = [System.IO.Compression.ZipFile]::Open($noManifest, [System.IO.Compression.ZipArchiveMode]::Create)
try { $null = $zip.CreateEntry('media/photo.jpg') } finally { $zip.Dispose() }
$missingInput = Join-Path $fixtures 'does-not-exist.ged'

$validConfig = New-Fixture 'valid.json' '{ "GedcomImport": { "MaxFileSizeBytes": 7654321, "MaxDiagnostics": 123 } }'
$smallConfig = New-Fixture 'small-limit.json' '{ "GedcomImport": { "MaxFileSizeBytes": 10 } }'
$badConfigs = [ordered]@{
    '(config: zero limit)'  = New-Fixture 'zero-limit.json' '{ "GedcomImport": { "MaxDiagnostics": 0 } }'
    '(config: not a number)' = New-Fixture 'not-a-number.json' '{ "GedcomImport": { "MaxFileSizeBytes": "many" } }'
    '(config: not JSON)'    = New-Fixture 'not-json.json' 'plain text'
    '(config: missing)'     = Join-Path $fixtures 'does-not-exist.json'
}

Add-TargetRuns '(.gdz input)' $gdzSample
Add-Run '(.gdz to .gdz)' 'none' $gdzSample -OutExtension '.gdz'
Add-Run '(.ged to .gdz)' '7.0' $gedSample @('--target', '7.0') -OutExtension '.gdz' -Lines 'Conversion=Gedcom551 to Gedcom70'
foreach ($sample in $gedSample, $gdzSample) {
    Add-Run "(config: $([System.IO.Path]::GetExtension($sample)) input)" 'config' $sample @('--config', $validConfig) -Lines 'MaxFileSizeBytes=7654321', 'MaxDiagnostics=123'
    Add-Run '(config: file over limit)' 'config' $sample @('--config', $smallConfig) -Expected 2
}
foreach ($name in $badConfigs.Keys) {
    # The zero limit must be caught by the options validation, not by the adapter's constructor.
    $errorText = if ($name -eq '(config: zero limit)') { 'OptionsValidationException' } else { '' }
    Add-Run $name 'config' $gedSample @('--config', $badConfigs[$name]) -Expected 2 -ErrorText $errorText
}

Add-Run '(unknown argument)' 'none' $gedSample @('--unknown') -Expected 1
Add-Run '(unknown target)' '6.0' $gedSample @('--target', '6.0') -Expected 1
Add-Run '(two modes)' 'none' $gedSample @('--structures', '--model') -Expected 1
Add-Run '(config without file)' 'config' $gedSample @('--config') -Expected 1
Add-Run '(.txt input)' 'none' $txtInput -Expected 1
Add-Run '(5.5.1 to .gdz)' '5.5.1' $gedSample @('--target', '5.5.1') -Expected 1 -OutExtension '.gdz'
Add-Run '(not a zip)' 'none' $notAZip -Expected 2
Add-Run '(.gdz without manifest)' 'none' $noManifest -Expected 2
foreach ($mode in 'none', 'structures', 'model') {
    [string[]]$modeArguments = @(if ($mode -ne 'none') { "--$mode" })
    if ($mode -ne 'none') { Add-Run '(.gdz input)' $mode $gdzSample $modeArguments -Expected 1 }
    Add-Run '(missing input)' $mode $missingInput $modeArguments -Expected 2
    Add-Run '(unwritable output)' $mode $gedSample $modeArguments -Expected 3 -Unwritable
}

$diffs = 0
$index = 0
$nameWidth = if ($usePublic) { ($runs | ForEach-Object { $_.Name.Length } | Measure-Object -Maximum).Maximum } else { 28 }
foreach ($run in $runs) {
    $index++
    $results = @{}
    foreach ($build in @(@{ Id = 'aot'; Exe = $aotExe }, @{ Id = 'jit'; Exe = $jitExe })) {
        $outDir = Join-Path $outRoot $build.Id
        New-Item -ItemType Directory -Force $outDir | Out-Null
        $outFolder = if ($run.Unwritable) { Join-Path $outDir 'no-such-folder' } else { $outDir }
        $outFile = Join-Path $outFolder ("{0:D3}{1}" -f $index, $run.OutExtension)
        $arguments = @($run.Input, $outFile) + $run.Arguments
        $r = Invoke-Smoke $build.Exe $arguments
        $hash = if (Test-Path $outFile) { (Get-FileHash -Algorithm SHA256 -Path $outFile).Hash } else { $null }
        $outputText = if ($hash -and $run.OutputLines) { [System.IO.File]::ReadAllText($outFile) -split "`r?`n" } else { @() }
        $results[$build.Id] = [pscustomobject]@{ Exit = $r.Exit; Stdout = $r.Stdout; Stderr = $r.Stderr; Hash = $hash; OutFile = $outFile; Output = $outputText }
    }

    $a = $results['aot']
    $j = $results['jit']
    $problems = [System.Collections.Generic.List[string]]::new()
    if ($a.Exit -ne $j.Exit) { $problems.Add("exit codes differ (aot $($a.Exit), jit $($j.Exit))") }
    elseif ($a.Exit -ne $run.Expected -and -not ($run.MayFailRoundTrip -and $a.Exit -eq 4)) { $problems.Add("unexpected exit code $($a.Exit), wanted $($run.Expected)") }
    if ($a.Stdout -cne $j.Stdout) { $problems.Add('stdout differs') }
    if ($a.Stderr -cne $j.Stderr) { $problems.Add('stderr differs') }
    if ($a.Hash -ne $j.Hash) { $problems.Add('output bytes differ') }
    foreach ($result in $a, $j) {
        foreach ($line in $run.Lines) {
            if (($result.Stdout -split "`n") -cnotcontains $line) { $problems.Add("no '$line' in stdout") }
        }
        foreach ($line in $run.OutputLines) {
            # Ordinal: -ccontains compares by culture, which takes a letter and its mark for the composed character.
            if (-not ($result.Output | Where-Object { [string]::Equals($_, $line, [System.StringComparison]::Ordinal) })) { $problems.Add('the output file lacks expected text') }
        }
        if ($run.Expected -eq 0 -and -not $result.Hash) { $problems.Add('no output file') }
        if ($run.Expected -ne 0 -and $result.Hash) { $problems.Add('a failed run left an output file') }
        if (-not $result.Stderr.Contains($run.ErrorText)) { $problems.Add("no '$($run.ErrorText)' in stderr") }
        $paths = @($run.Input, $result.OutFile)
        if ($run.Arguments.Count -eq 2 -and $run.Arguments[0] -eq '--config') { $paths += $run.Arguments[1] }
        $printed = $result.Stdout + $result.Stderr
        foreach ($path in $paths) {
            foreach ($part in [System.IO.Path]::GetFileName($path), [System.IO.Path]::GetDirectoryName($path)) {
                if ($printed.Contains($part, [System.StringComparison]::OrdinalIgnoreCase)) { $problems.Add('a file name or path was printed') }
            }
        }
    }

    if ($problems.Count -eq 0) {
        Write-Host ("{0,-$nameWidth} {1,-10} match (exit {2})" -f $run.Name, $run.Mode, $a.Exit)
    }
    else {
        $diffs++
        Write-Host ("{0,-$nameWidth} {1,-10} DIFF ({2})" -f $run.Name, $run.Mode, (($problems | Select-Object -Unique) -join '; '))
    }
}

if ($diffs -gt 0) { Fail "$diffs of $($runs.Count) comparisons differ." }
Write-Host "OK: all $($runs.Count) comparisons match and no publish logged an IL warning."
exit 0
