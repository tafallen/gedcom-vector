#Requires -Version 7
<#
.SYNOPSIS
Converts every smoke and public corpus file to GEDCOM 7.0 and to 5.5.1 and lets an independent validator, GedValidate, judge the output.

.DESCRIPTION
Clones ArmidaleSoftware/gedcom7 and FamilySearch/GEDCOM-registries at pinned commits into the work folder, without
submodules, checks both, builds GedValidate and the smoke app (as a JIT build), and then, for every file:
- converts it to a 7.0 and to a 5.5.1 .ged file with tests/Gedcom.Vector.AotSmoke (a .gdz file too: its output is the
  .ged inside);
- validates the outputs;
- validates the input as well: a 7.0 one as it is, also a .gdz file, and any other, for the 5.5.1 output only, as a copy
  in UTF-8 that says it is 5.5.1.

How a validator run is judged:
- Only its output counts. Its exit code is the number of errors, which is 0 on Linux for 256 of them.
- "No errors found" is valid. Each line "Line <n>: <message>" is one error. Any other output is a failure as a whole:
  nothing at all, text on stderr, "An error occurred", "Stopped after 100 errors", "Missing TRLR record".
- The validator picks its rules by the header's version, so an output that does not say its version there is a
  failure.

What is accepted, with line numbers removed and messages counted:
- for a 5.5.1 output, what the validator says about a date phrase, an age with a space after < or > and an underscore in
  an xref, all of which 5.5.1 allows;
- every message that the validated input has at least as often. Of an input with 100 or more errors the validator
  shows the first 100. Only those count, so such a file can fail by mistake but never pass by mistake;
- the messages that tests/corpus/public/expected-failures.json lists for the file under the check "validate" (the 7.0
  output) or "validate551", exactly as often as it says. An entry with the message * and the count 1 accepts an output that is a failure as a whole. An entry
  can have "..." for the value that a message starts with, so that the list need not repeat it: '"..." is not a valid
  name' counts every such message that has no entry of its own.
An entry that is not used fails the run. One for a file that is not on disk is not looked at. A file that cannot be
converted always fails.

Entries of other checks belong to the tests and are ignored here. A downloaded file that is missing is counted in the
summary; it fails the run when GEDCOM_VECTOR_REQUIRE_CORPUS is 1. A file whose hash is not the manifest's is not read.

The validator's messages hold values from the files. That is why the script reads only the manifest's files and the smoke
corpus as git lists it, and has no parameter for another input.

What the validator does not see: one error per line at most, nothing under a record it cannot read, and of several
records with the same tag and no xref only the last.

It prints one line per output and every message that was not expected, and exits 1 on any failure.

.PARAMETER WorkFolder
Where to clone and build. It must be outside the repository, also when a link leads there, and new, empty or left by an
earlier run, which is then used again. On Windows it needs a drive letter: \\server\share, \\?\ and network
drives are refused. It is kept. Without it the script uses a new folder under the system's temporary folder and removes it.

.PARAMETER SelfTest
Checks this script and the validator instead of the corpus: files that the script writes, one valid and three not, and
the rules above. The corpus is not read.

.EXAMPLE
pwsh tools/Test-GedValidate.ps1 -SelfTest

.EXAMPLE
pwsh tools/Test-GedValidate.ps1 -WorkFolder ../gedvalidate
#>
[CmdletBinding()]
param(
    [string]$WorkFolder,
    [switch]$SelfTest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$publicDir = Join-Path $repoRoot 'tests/corpus/public'
$validatorCommit = '9f3d855fe4fbe14abf0764b96b98b37818ca37a9'
$registriesCommit = 'ca0803998d8772ae744102cdb67f04c59f2e8ca3'
$marker = '.test-gedvalidate'
$anyOutput = '*'
$ordinal = [System.StringComparer]::Ordinal
$utf8 = [System.Text.UTF8Encoding]::new($false)

# Runs a program without a shell and returns its exit code and output. A run over the time limit is stopped and throws.
function Invoke-Program([string]$file, [string[]]$arguments, [hashtable]$environment = @{}, [int]$timeoutSeconds = 600) {
    $psi = [System.Diagnostics.ProcessStartInfo]::new($file)
    foreach ($argument in $arguments) { $psi.ArgumentList.Add($argument) }
    foreach ($name in $environment.Keys) { $psi.Environment[$name] = $environment[$name] }
    $psi.WorkingDirectory = $script:work
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = $utf8
    $psi.StandardErrorEncoding = $utf8
    $psi.UseShellExecute = $false
    $process = [System.Diagnostics.Process]::Start($psi)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($timeoutSeconds * 1000)) {
            $process.Kill($true)
            throw "$([System.IO.Path]::GetFileName($file)) $($arguments[0]) ran longer than $timeoutSeconds seconds."
        }
        $process.WaitForExit()
        [pscustomobject]@{ Exit = $process.ExitCode; Stdout = $stdout.GetAwaiter().GetResult(); Stderr = $stderr.GetAwaiter().GetResult() }
    }
    finally { $process.Dispose() }
}

function Invoke-Checked([string]$what, [string]$file, [string[]]$arguments, [hashtable]$environment = @{}) {
    $run = Invoke-Program $file $arguments $environment
    if ($run.Exit -ne 0) {
        Write-Host ((($run.Stdout + $run.Stderr) -split "`r?`n" | Where-Object { $_ } | Select-Object -Last 15) -join "`n")
        throw "$what failed with exit code $($run.Exit)."
    }
    $run.Stdout
}

# The folder that a drive made with subst stands for, or null for any other drive.
function Get-SubstTarget([string]$drive) {
    if (-not ('TestGedValidate.Dos' -as [type])) {
        Add-Type -Namespace TestGedValidate -Name Dos -MemberDefinition '[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern uint QueryDosDevice(string name, [Out] char[] target, uint length);'
    }
    $buffer = [char[]]::new(32768)
    if ([TestGedValidate.Dos]::QueryDosDevice($drive, $buffer, $buffer.Length) -eq 0) { return $null }
    # The first of the strings, each ended by a null character. That of a volume is a path under \Device.
    $target = [string]::new($buffer, 0, [Array]::IndexOf($buffer, [char]0))
    if (-not $target.StartsWith('\??\')) { return $null }
    $target = $target.Substring(4)
    if ($target.StartsWith('UNC\')) { '\\' + $target.Substring(4) } else { $target }
}

# The full path of a work folder, with the junctions and symbolic links in it followed. Throws when that is in a copy of
# this repository, or cannot be told. Creates nothing. The caller uses the returned path, which is the one checked.
function Resolve-WorkFolder([string]$folder) {
    $path = [System.IO.Path]::GetFullPath($folder, (Get-Location -PSProvider FileSystem).ProviderPath)
    for ($links = 0; ; $links++) {
        if ($links -gt 40) { throw 'The work folder leads through too many links.' }
        # \\server\share and \\?\ can name any local folder.
        if ($IsWindows -and $path.StartsWith('\\')) { throw 'The work folder is a network or device path. Give one with a drive letter.' }
        if ($IsWindows) {
            # So can a network drive. One made with subst says which.
            $drive = $path.Substring(0, 2)
            if ($folderOfDrive = Get-SubstTarget $drive) {
                $path = [System.IO.Path]::GetFullPath($folderOfDrive.TrimEnd('\') + $path.Substring(2))
                continue
            }
            if ([System.IO.DriveInfo]::new($drive).DriveType -eq 'Network') { throw 'The work folder is on a network drive. Give one on a local drive.' }
        }
        # The topmost link, so that the folder it is in has none above it.
        $link = $null
        for ($part = $path; $part; $part = [System.IO.Path]::GetDirectoryName($part)) {
            if ([System.IO.DirectoryInfo]::new($part).LinkTarget) { $link = $part }
        }
        if (-not $link) { break }
        $rest = $path.Substring($link.Length).TrimStart([System.IO.Path]::DirectorySeparatorChar)
        $target = [System.IO.Path]::Combine([System.IO.DirectoryInfo]::new($link).LinkTarget, $rest)
        $path = [System.IO.Path]::GetFullPath($target, [System.IO.Path]::GetDirectoryName($link))
    }
    # By what it holds, so that the repository is found under another drive letter or spelling too.
    for ($part = $path; $part; $part = [System.IO.Path]::GetDirectoryName($part)) {
        if (Test-Path -LiteralPath (Join-Path $part 'tools/Test-GedValidate.ps1') -PathType Leaf) {
            throw 'The work folder is inside the repository, whose build settings would apply to the validator. Choose another.'
        }
    }
    return $path
}

# The full path of the work folder, created and marked as this script's.
function Initialize-WorkFolder([string]$folder) {
    $full = Resolve-WorkFolder $folder
    if (Test-Path -LiteralPath $full) {
        $isOurs = Test-Path -LiteralPath (Join-Path $full $marker) -PathType Leaf
        if (-not $isOurs -and (Get-ChildItem -LiteralPath $full -Force | Select-Object -First 1)) {
            throw 'The work folder holds other files. Choose a new or empty folder, or one that an earlier run left.'
        }
    }
    New-Item -ItemType Directory -Force -Path $full | Out-Null
    Set-Content -LiteralPath (Join-Path $full $marker) -Value 'Made by tools/Test-GedValidate.ps1.'
    return $full
}

# Clones a repository without its submodules, or takes the clone of an earlier run, and checks that it is the pinned commit.
function Get-PinnedClone([string]$name, [string]$repository, [string]$commit) {
    $folder = Join-Path $script:work $name
    if (-not (Test-Path -LiteralPath $folder)) {
        $quiet = @{ GIT_TERMINAL_PROMPT = '0' }
        for ($try = 1; ; $try++) {
            try {
                $null = Invoke-Checked "Cloning $repository" 'git' @('clone', '--quiet', '--no-checkout', '--no-recurse-submodules', "https://github.com/$repository.git", $folder) $quiet
                break
            }
            catch {
                if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
                if ($try -ge 3) { throw }
            }
        }
        $null = Invoke-Checked "Checking out $repository" 'git' @('-C', $folder, 'checkout', '--quiet', '--detach', $commit)
    }
    $head = (Invoke-Checked "Reading the commit of $repository" 'git' @('-C', $folder, 'rev-parse', 'HEAD')).Trim()
    if ($head -cne $commit) { throw "$repository is at $head, not at $commit. Delete the work folder." }
    $changes = (Invoke-Checked "Checking $repository" 'git' @('-C', $folder, 'status', '--porcelain')).Trim()
    if ($changes) { throw "$repository has changed files. Delete the work folder." }
    return $folder
}

# Builds GedValidate and returns the path of its dll.
function Build-Validator([string]$source) {
    # These files keep build settings of a parent folder out. The target replaces one in Gedcom7.csproj that copies a git
    # hook into the folder git uses for them, which can be one that all of the user's repositories share.
    $empty = '<Project />'
    Set-Content -LiteralPath (Join-Path $script:work 'Directory.Build.props') -Value $empty
    Set-Content -LiteralPath (Join-Path $script:work 'Directory.Packages.props') -Value $empty
    Set-Content -LiteralPath (Join-Path $script:work 'Directory.Build.targets') -Value '<Project><Target Name="PreBuild" /></Project>'
    $project = Join-Path $source 'GedValidate/GedValidate.csproj'
    $null = Invoke-Checked 'Building GedValidate' 'dotnet' @('build', $project, '-c', 'Release', '-nologo', '-nodeReuse:false', '-p:UseSharedCompilation=false')
    $dll = Join-Path $source 'GedValidate/bin/Release/net8.0/GedValidate.dll'
    if (-not (Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'The build left no GedValidate.dll.' }
    return $dll
}

# Builds the smoke app as a JIT build in the work folder and returns the path of its dll.
function Build-SmokeApp {
    $project = Join-Path $repoRoot 'tests/Gedcom.Vector.AotSmoke/Gedcom.Vector.AotSmoke.csproj'
    $output = Join-Path $script:work 'smoke'
    $null = Invoke-Checked 'Building the smoke app' 'dotnet' @('publish', $project, '-c', 'Release', '-o', $output, '-p:PublishAot=false',
        '--artifacts-path', (Join-Path $script:work 'smoke-build'), '-nologo', '-nodeReuse:false', '-p:UseSharedCompilation=false')
    return Join-Path $output 'Gedcom.Vector.AotSmoke.dll'
}

# Reads what one validator run printed. Messages holds one text per error, without its line number. Problem is $null, or
# says why the output as a whole cannot be taken as a list of errors.
function Read-ValidatorOutput([string]$stdout, [string]$stderr) {
    $messages = [System.Collections.Generic.List[string]]::new()
    $problem = $null
    $lines = $stdout -split "`r?`n"
    $noErrors = $false
    if ($stderr.Trim()) { $problem = 'the validator wrote to stderr: ' + ($stderr.Trim() -split "`r?`n")[0] }
    elseif ($lines.Count -lt 2 -or -not $lines[0].StartsWith('Validating ', [System.StringComparison]::Ordinal)) { $problem = 'the validator printed no result' }
    # A complete run ends with an empty line.
    elseif ($lines.Count -lt 4 -or $lines[-1] -or $lines[-2]) { $problem = 'the output of the validator is cut short: ' + ($lines[1..($lines.Count - 1)] -join ' ') }
    else {
        foreach ($line in $lines[1..($lines.Count - 3)]) {
            if ($line -cmatch '^Line [0-9]+: (.+)$') { $messages.Add($Matches[1]) }
            elseif ($line -ceq 'No errors found') { $noErrors = $true }
            elseif (-not $problem) { $problem = "the validator printed: $line" }
        }
        if (-not $problem -and $noErrors -and $messages.Count -gt 0) { $problem = 'the validator printed errors and "No errors found"' }
    }
    [pscustomobject]@{ Messages = $messages; Problem = $problem }
}

function Invoke-Validator([string]$path) {
    # The validator targets .NET 8 and checks exact dates with the current culture.
    $run = Invoke-Program 'dotnet' @($script:validator, $script:registries, $path) @{ DOTNET_ROLL_FORWARD = 'Major'; DOTNET_SYSTEM_GLOBALIZATION_INVARIANT = '1' }
    Read-ValidatorOutput $run.Stdout $run.Stderr
}

# Takes out the messages about 5.5.1 lines that 5.5.1 allows. The validator does not know a date phrase, alone or after
# INT, refuses the space after the bound of an age, which 5.5.1 neither asks for nor forbids, and refuses the underscore in
# an xref, which 5.5.1 counts as a letter. A run that was cut short is left alone.
function Remove-FalseAlarms($result) {
    if ($result.Problem) { return }
    # The date after INT is checked here, as the validator no longer does. Not whether the month has that day.
    $gregorian = '(((0?[1-9]|[12][0-9]|3[01]) )?(JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC) )?[0-9]{1,4}(/[0-9]{2})?( B\.C\.)?'
    $hebrew = '(((0?[1-9]|[12][0-9]|30) )?(TSH|CSH|KSL|TVT|SHV|ADR|ADS|NSN|IYR|SVN|TMZ|AAV|ELL) )?[0-9]{1,4}'
    $french = '(((0?[1-9]|[12][0-9]|30) )?(VEND|BRUM|FRIM|NIVO|PLUV|VENT|GERM|FLOR|PRAI|MESS|THER|FRUC|COMP) )?[0-9]{1,4}'
    $date551 = "((@#D(GREGORIAN|JULIAN)@ )?$gregorian|@#DHEBREW@ $hebrew|@#DFRENCH R@ $french)"
    $null = $result.Messages.RemoveAll([Predicate[string]] {
            param($message)
            $message -cmatch "^`"(INT $date551 )?\(.*\)`" is not a valid date value$" -or $message -cmatch '^"[<>](?= [0-9])( [0-9]+y)?( [0-9]+m)?( [0-9]+d)?" is not a valid age$' -or
            $message -cmatch '^Invalid character ''_'' in Xref "@[A-Za-z0-9_]+@"$' -or $message -cmatch '^Xref "@_[A-Za-z0-9_]*@" does not start with a letter or digit$'
        })
}

function Get-Counts($messages) {
    $counts = [System.Collections.Generic.Dictionary[string, int]]::new($ordinal)
    foreach ($message in $messages) { $counts[$message] = 1 + $(if ($counts.ContainsKey($message)) { $counts[$message] } else { 0 }) }
    return , $counts
}

# A message with "..." for the value it starts with, as an entry may have it.
function Hide-Value([string]$message) {
    $message -creplace '^".*"(?= is not a valid )', '"..."' -creplace '^(?!@).+(?= has no associated record$)', '"..."'
}

# Compares the result for an output with that of its input ($null when that is not looked at) and with the entries for the
# file. Returns the texts of what is wrong, none when the file passes.
function Get-Failures($result, $inputResult, $entries) {
    $failures = [System.Collections.Generic.List[string]]::new()
    $counts = if ($result.Problem) { Get-Counts @($anyOutput) } else { Get-Counts $result.Messages }
    if (-not $result.Problem -and $inputResult) {
        $inputCounts = Get-Counts $inputResult.Messages
        foreach ($message in @($counts.Keys)) {
            if ($inputCounts.ContainsKey($message)) { $counts[$message] = [Math]::Max(0, $counts[$message] - $inputCounts[$message]) }
        }
    }
    $expected = [System.Collections.Generic.Dictionary[string, int]]::new($ordinal)
    foreach ($entry in $entries) {
        if (-not $expected.TryAdd([string]$entry.message, [int]$entry.count)) { $failures.Add("expected-failures.json lists a message twice: $($entry.message)") }
    }
    foreach ($message in @($counts.Keys)) {
        $hidden = Hide-Value $message
        if ($hidden -ceq $message -or $expected.ContainsKey($message) -or -not $expected.ContainsKey($hidden)) { continue }
        $counts[$hidden] = $counts[$message] + $(if ($counts.ContainsKey($hidden)) { $counts[$hidden] } else { 0 })
        [void]$counts.Remove($message)
    }
    foreach ($message in $counts.Keys) {
        $found = $counts[$message]
        $allowed = if ($expected.ContainsKey($message)) { $expected[$message] } else { 0 }
        if ($found -le $allowed) { continue }
        if ($message -ceq $anyOutput) {
            $failures.Add($result.Problem)
            foreach ($shown in $result.Messages | Select-Object -First 5) { $failures.Add("  among its messages: $shown") }
        }
        elseif ($allowed) { $failures.Add("$found x $message (expected $allowed)") }
        else { $failures.Add("$found x $message") }
    }
    foreach ($message in $expected.Keys) {
        $found = if ($counts.ContainsKey($message)) { $counts[$message] } else { 0 }
        if ($found -lt $expected[$message]) { $failures.Add("expected-failures.json lists $($expected[$message]) x $message, but there are $found. Correct or remove the entry.") }
    }
    return , $failures
}

# Whether the validator will read this file by the rules of the target. It looks for the first "2 VERS" after the first
# "1 GEDC".
function Test-DeclaresTarget([string]$path, [string]$target) {
    $inFormat = $false
    $wanted = if ($target -eq '7.0') { '^2 VERS 7\.0(\.[0-9]+)?$' } else { '^2 VERS 5\.5\.1$' }
    foreach ($line in [System.IO.File]::ReadLines($path)) {
        if (-not $inFormat) { $inFormat = $line.Contains('1 GEDC') }
        elseif ($line.Contains('2 VERS')) { return $line -cmatch $wanted }
    }
    return $false
}

# Writes a copy of an input that is not 7.0 which the validator reads by the 5.5.1 rules: it reads UTF-8 only, and knows
# neither 5.5 nor a version such as "5.5.5". Of a file in an 8-bit character set the other letters come out wrong, which
# matters only for a message that shows one.
function Write-551Input([string]$path, [string]$copy) {
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $start = [System.Convert]::ToHexString($bytes, 0, [Math]::Min(4, $bytes.Length))
    if ($start -cmatch '^(FFFE|3000)') { $text = [System.Text.Encoding]::Unicode.GetString($bytes) }
    elseif ($start -cmatch '^(FEFF|0030)') { $text = [System.Text.Encoding]::BigEndianUnicode.GetString($bytes) }
    else {
        try { $text = [System.Text.UTF8Encoding]::new($false, $true).GetString($bytes) }
        catch { $text = [System.Text.Encoding]::Latin1.GetString($bytes) }
    }
    $text = [regex]::new('(1 GEDC\s*[\r\n]+\s*2 VERS)[^\r\n]*').Replace($text.TrimStart([char]0xFEFF), '$1 5.5.1', 1)
    [System.IO.File]::WriteAllText($copy, (Hide-UnknownCalendar $text), $utf8)
}

# The text with each date of an unknown calendar as a phrase. 5.5.1 allows both, but the validator fails as a whole on the
# escape @#DUNKNOWN@.
function Hide-UnknownCalendar([string]$text) {
    $text -creplace '(?m)^([0-9]+ DATE )@#DUNKNOWN@ ([^\r\n]*)', '$1($2)'
}

# Converts one file to one version and validates the output. Returns the failures and a short text for the file's line.
function Test-CorpusFile([string]$path, [string]$output, [string]$target, $entries) {
    $run = Invoke-Program 'dotnet' @($script:smokeApp, $path, $output, '--target', $target)
    if ($run.Exit -ne 0 -or -not (Test-Path -LiteralPath $output -PathType Leaf)) {
        return [pscustomobject]@{ Summary = 'not converted'; Failures = @("the conversion failed with exit code $($run.Exit): $(($run.Stderr.Trim() -split "`r?`n")[0])") }
    }
    if ($run.Stdout -cnotmatch '(?m)^SourceVersion=Gedcom(551|70)$') {
        return [pscustomobject]@{ Summary = 'not converted'; Failures = @('the conversion printed no source version') }
    }
    $isSeven = $Matches[1] -eq '70'
    if (-not (Test-DeclaresTarget $output $target)) {
        return [pscustomobject]@{ Summary = 'not validated'; Failures = @("the output does not declare version $target, so the validator would use other rules") }
    }
    $judged = $output
    if ($target -eq '5.5.1') {
        $text = [System.IO.File]::ReadAllText($output, $utf8)
        if (($changed = Hide-UnknownCalendar $text) -cne $text) {
            $judged = "$output.judged.ged"
            [System.IO.File]::WriteAllText($judged, $changed, $utf8)
        }
    }
    $result = Invoke-Validator $judged
    $inputResult = $null
    if ($isSeven) { $inputResult = Invoke-Validator $path }
    elseif ($target -eq '5.5.1') {
        Write-551Input $path "$output.input.ged"
        $inputResult = Invoke-Validator "$output.input.ged"
    }
    if ($target -eq '5.5.1') { Remove-FalseAlarms $result }
    $summary = "$(if ($isSeven) { '7.0' } else { '5.5.1' }) to $target, " + $(if ($result.Problem) { 'no usable result' } else { "$($result.Messages.Count) error(s)" })
    if ($inputResult) {
        $summary += ", input $($inputResult.Messages.Count)"
        if ($inputResult.Problem) { $summary += " ($($inputResult.Problem); only the messages it shows count)" }
    }
    if (@($entries).Count) { $summary += ", $(@($entries).Count) entry(s)" }
    [pscustomobject]@{ Summary = $summary; Failures = Get-Failures $result $inputResult $entries }
}

function Write-Result([string]$name, [string]$summary, $failures) {
    $count = @($failures).Count
    Write-Host "$(if ($count) { 'FAIL' } else { 'ok  ' }) ${name}: $summary"
    foreach ($failure in $failures) { Write-Host "       $failure" }
}

# Returns the number of self-test cases that went wrong.
function Invoke-SelfTest {
    function Assert-Case([string]$name, [bool]$isRight, $failures) {
        Write-Host "$(if ($isRight) { 'ok  ' } else { 'FAIL' }) self-test, ${name}: $(@($failures).Count) failure(s)"
        if (-not $isRight) {
            foreach ($failure in $failures) { Write-Host "       $failure" }
            $script:selfTestWrong++
        }
    }
    $script:selfTestWrong = 0
    $folder = Join-Path $script:work 'self-test'
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    $head = "0 HEAD`n1 GEDC`n2 VERS 7.0`n"
    $sex = "1 SEX Q`n"
    $head551 = "0 HEAD`n1 SOUR A`n1 SUBM @U1@`n1 GEDC`n2 VERS 5.5.1`n2 FORM LINEAGE-LINKED`n1 CHAR UTF-8`n0 @U1@ SUBM`n1 NAME N`n"
    $files = [ordered]@{
        'valid'               = @("${head}0 TRLR`n", '')
        'no HEAD.GEDC'        = @("0 HEAD`n0 TRLR`n", 'HEAD is missing a substructure of type https://gedcom.io/terms/v7/GEDC')
        'one invalid SEX'     = @("${head}0 @I1@ INDI`n${sex}0 TRLR`n", '"Q" is not a valid value for SEX')
        '256 invalid SEX'     = @("${head}0 @I1@ INDI`n$($sex * 256)0 TRLR`n", 'Stopped after 100 errors')
    }
    $index = 0
    foreach ($name in $files.Keys) {
        $text, $wanted = $files[$name]
        $path = Join-Path $folder "case-$((++$index)).ged"
        [System.IO.File]::WriteAllText($path, $text, $utf8)
        $failures = Get-Failures (Invoke-Validator $path) $null @()
        $isRight = if ($wanted) { $failures.Count -gt 0 -and $failures[0].Contains($wanted) } else { $failures.Count -eq 0 }
        Assert-Case $name $isRight $failures
    }

    # What the validator says about valid 5.5.1 lines, before and after the false alarms are taken out.
    $path = Join-Path $folder 'case-551.ged'
    foreach ($case in @(
            , @('valid 5.5.1', '', 0, 0)
            , @('false alarms in 5.5.1', "0 @I1@ INDI`n1 BIRT`n2 DATE (about then)`n1 DEAT`n2 DATE INT 1 JAN 1900 (new year)`n2 AGE < 8y`n1 BURI`n2 AGE > 8y 2m`n0 @I_2@ INDI`n0 @_@ INDI`n", 6, 0)
            , @('errors in 5.5.1', "0 @I1@ INDI`n1 BIRT`n2 DATE about then`n1 DEAT`n2 AGE < old`n1 BURI`n2 DATE INT 99 FOO 1900 (x)`n2 AGE > 8d 3m 2m`n1 CREM`n2 DATE INT BET 1900 AND (x)`n", 5, 5)
        )) {
        [System.IO.File]::WriteAllText($path, $head551 + $case[1] + "0 TRLR`n", $utf8)
        $result = Invoke-Validator $path
        $before = $result.Messages.Count
        Remove-FalseAlarms $result
        Assert-Case $case[0] (-not $result.Problem -and $before -eq $case[2] -and $result.Messages.Count -eq $case[3]) $result.Messages
    }
    $old = Join-Path $folder 'case-55.ged'
    foreach ($encoding in 'utf-8', 'utf-16', 'utf-16BE', 'latin1') {
        foreach ($mark in $true, $false) {
            $bytes = [System.Text.Encoding]::GetEncoding($encoding).GetBytes($head551.Replace('5.5.1', '5.5') + "0 @I1@ INDI`n1 NAME $([char]0xE9)`n1 RESI x`n1 BIRT`n2 DATE @#DUNKNOWN@ 1900`n0 TRLR`n")
            if ($mark) { $bytes = [byte[]]([System.Text.Encoding]::GetEncoding($encoding).GetPreamble() + $bytes) }
            [System.IO.File]::WriteAllBytes($old, $bytes)
            Write-551Input $old $path
            $result = Invoke-Validator $path
            Remove-FalseAlarms $result
            Assert-Case "a copy of a 5.5 input in $encoding$(if ($mark) { ' with its mark' })" (-not $result.Problem -and ($result.Messages -join '|') -ceq 'RESI payload must be null') $result.Messages
        }
    }

    # Work folders. Nothing is created in any of them. Only Windows has the network and device forms.
    $link = Join-Path $folder 'link'
    $second = Join-Path $folder 'second'
    $inside = Join-Path $repoRoot 'tests'
    $drives = @()
    $linkType = if ($IsWindows) { 'Junction' } else { 'SymbolicLink' }
    foreach ($old in $second, $link) { if ([System.IO.DirectoryInfo]::new($old).LinkTarget) { [System.IO.Directory]::Delete($old) } }
    $null = New-Item -ItemType $linkType -Path $link -Target $inside
    $null = New-Item -ItemType $linkType -Path $second -Target $link
    $workFolders = [ordered]@{
        'a work folder outside'                      = @((Join-Path $folder 'new/one'), $true)
        'a work folder in the repository'            = @((Join-Path $inside 'new'), $false)
        'a work folder that a link leads to'         = @((Join-Path $link 'new/one'), $false)
        'a work folder that two links lead to'       = @((Join-Path $second 'new'), $false)
        'a work folder beside the target of a link'  = @((Join-Path $link '..' 'new'), $true)
    }
    if ($IsWindows) {
        $workFolders['a work folder as a share'] = @(('\\localhost\' + $repoRoot.Replace(':', '$') + '\new'), $false)
        $workFolders['a work folder as a share, with slashes'] = @(('//localhost/' + $repoRoot.Replace(':', '$').Replace('\', '/') + '/new'), $false)
        $workFolders['a work folder as a device path'] = @("\\?\$repoRoot\new", $false)
    }
    try {
        if ($IsWindows) {
            # Two drives that stand for folders until the cases have run.
            $free = @([char[]]('Z'..'D') | ForEach-Object { "${_}:" } | Where-Object { -not (Test-Path -LiteralPath "$_\") } | Select-Object -First 2)
            if ($free.Count -lt 2) { Write-Host 'skip self-test, a work folder on a drive that stands for a folder: it needs two free drive letters' }
            else {
                foreach ($target in $inside, $folder) {
                    $null = Invoke-Checked 'Making a drive' 'subst' @($free[$drives.Count], $target)
                    $drives += $free[$drives.Count]
                }
                $workFolders['a work folder on a drive that stands for one in the repository'] = @(($drives[0] + '\new'), $false)
                $workFolders['a work folder on a drive that stands for one outside'] = @(($drives[1] + '\new'), $true)
                $workFolders['a work folder that a link on such a drive leads to'] = @(($drives[1] + '\link\new'), $false)
            }
        }
        foreach ($name in $workFolders.Keys) {
            $path, $isAllowed = $workFolders[$name]
            $failures = @(try { $null = Resolve-WorkFolder $path } catch { $_.Exception.Message })
            Assert-Case $name (($failures.Count -eq 0) -eq $isAllowed) $failures
        }
    }
    finally {
        foreach ($drive in $drives) { $null = Invoke-Program 'subst' @($drive, '/D') }
        foreach ($old in $second, $link) { [System.IO.Directory]::Delete($old) }
    }

    # Outputs that are no list of errors.
    $outputs = [ordered]@{
        'no output'            = ''
        'the usage text'       = "usage: GedValidate <gedcomRegistriesPath> <filename>`n"
        'an error'             = "Validating a.ged:`nAn error occurred: x`n"
        'no result line'       = "Validating a.ged:`n"
        'cut short'            = "Validating a.ged:`nLine 1: x`n"
        'a line of other text' = "Validating a.ged:`nMissing TRLR record`n`n"
        'both results'         = "Validating a.ged:`nNo errors found`nLine 1: x`n`n"
    }
    $whole = @{ message = $anyOutput; count = 1 }
    foreach ($name in $outputs.Keys) {
        $result = Read-ValidatorOutput $outputs[$name] ''
        $failures = Get-Failures $result $null @()
        Assert-Case $name ($failures.Count -gt 0 -and (Get-Failures $result $null @($whole)).Count -eq 0) $failures
    }
    $failures = Get-Failures (Read-ValidatorOutput "Validating a.ged:`nNo errors found`n`n" 'Unhandled exception.') $null @()
    Assert-Case 'text on stderr' ($failures.Count -gt 0) $failures

    # The rules for entries and for a 7.0 input.
    $valid = Read-ValidatorOutput "Validating a.ged:`nNo errors found`n`n" ''
    $two = Read-ValidatorOutput "Validating a.ged:`nLine 1: x`nLine 22: x`n`n" ''
    $one = Read-ValidatorOutput "Validating a.ged:`nLine 7: x`n`n" ''
    $other = Read-ValidatorOutput "Validating a.ged:`nLine 1: X`nLine 2: X`n`n" ''
    $names = Read-ValidatorOutput "Validating a.ged:`nLine 1: `"a`" is not a valid name`nLine 2: `"b`" is not a valid name`nLine 3: `"c`" is not a valid time`n`n" ''
    $anyName = @{ message = '"..." is not a valid name'; count = 2 }
    $rules = @(
        , @('no error, no entry', $valid, $null, @(), $true)
        , @('two errors, no entry', $two, $null, @(), $false)
        , @('two errors, an entry for two', $two, $null, @(@{ message = 'x'; count = 2 }), $true)
        , @('two errors, an entry for one', $two, $null, @(@{ message = 'x'; count = 1 }), $false)
        , @('two errors, an entry for three', $two, $null, @(@{ message = 'x'; count = 3 }), $false)
        , @('two errors, an entry in other case', $two, $null, @(@{ message = 'X'; count = 2 }), $false)
        , @('two errors, an entry for any output', $two, $null, @($whole), $false)
        , @('no error, an entry', $valid, $null, @(@{ message = 'x'; count = 1 }), $false)
        , @('two errors, two in the input', $two, $two, @(), $true)
        , @('one error, two in the input', $one, $two, @(), $true)
        , @('two errors, one in the input', $two, $one, @(), $false)
        , @('two errors, one in the input and an entry for one', $two, $one, @(@{ message = 'x'; count = 1 }), $true)
        , @('two errors, others in the input', $two, $other, @(), $false)
        , @('hidden values', $names, $null, @($anyName, @{ message = '"c" is not a valid time'; count = 1 }), $true)
        , @('hidden values, another message', $names, $null, @($anyName), $false)
        , @('hidden values, one with its own entry', $names, $null, @($anyName, @{ message = '"a" is not a valid name'; count = 1 }, @{ message = '"c" is not a valid time'; count = 1 }), $false)
    )
    foreach ($rule in $rules) {
        $failures = Get-Failures $rule[1] $rule[2] $rule[3]
        Assert-Case $rule[0] (($failures.Count -eq 0) -eq $rule[4]) $failures
    }
    return $script:selfTestWrong
}

# Returns the number of failures.
function Invoke-CorpusTest {
    $manifest = @(Get-Content -LiteralPath (Join-Path $publicDir 'manifest.json') -Raw -Encoding utf8 | ConvertFrom-Json)
    $entries = @(Get-Content -LiteralPath (Join-Path $publicDir 'expected-failures.json') -Raw -Encoding utf8 | ConvertFrom-Json | Where-Object { $_.check -cin 'validate', 'validate551' })
    $smoke = @((Invoke-Checked 'Listing the smoke corpus' 'git' @('-C', $repoRoot, 'ls-files', 'tests/corpus/smoke/*.ged', 'tests/corpus/smoke/*.gdz')) -split "`r?`n" | Where-Object { $_ })
    if ($manifest.Count -eq 0 -or $smoke.Count -eq 0) { throw 'The manifest or the smoke corpus is empty.' }

    $files = @(
        foreach ($path in $smoke) { [pscustomobject]@{ Name = $path -creplace '^tests/corpus/', ''; Path = Join-Path $repoRoot $path; Sha256 = $null; IsDownloaded = $false; Entries = @() } }
        foreach ($item in $manifest) {
            $isDownloaded = $item.stored -ceq 'downloaded'
            [pscustomobject]@{
                Name = $item.path; Path = Join-Path $(if ($isDownloaded) { Join-Path $repoRoot 'tests/corpus/downloaded' } else { $publicDir }) $item.path
                Sha256 = $item.sha256; IsDownloaded = $isDownloaded; Entries = @($entries | Where-Object { $_.file -ceq $item.path })
            }
        }
    )

    $outputs = Join-Path $script:work 'converted'
    if (Test-Path -LiteralPath $outputs) { Remove-Item -LiteralPath $outputs -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $outputs | Out-Null

    $failed = 0
    $missing = 0
    $checked = 0
    foreach ($entry in $entries) {
        if ($files.Name -cnotcontains $entry.file) {
            Write-Result $entry.file 'an entry names it' @('expected-failures.json names a file that the manifest does not list')
            $failed++
        }
    }
    $jobs = @(
        foreach ($file in $files) {
            if (-not (Test-Path -LiteralPath $file.Path -PathType Leaf)) {
                if ($file.IsDownloaded) { $missing++ }
                else {
                    Write-Result $file.Name 'not checked' @('the file is missing')
                    $failed++
                }
                continue
            }
            $checked++
            if ($file.Sha256 -and (Get-FileHash -LiteralPath $file.Path -Algorithm SHA256).Hash.ToLowerInvariant() -cne $file.Sha256) {
                Write-Result $file.Name 'not checked' @('its hash is not the one in the manifest. Run tools/Get-Corpus.ps1.')
                $failed++
                continue
            }
            foreach ($target in '7.0', '5.5.1') {
                $check = if ($target -eq '7.0') { 'validate' } else { 'validate551' }
                [pscustomobject]@{ Number = $checked; Name = $file.Name; Path = $file.Path; Target = $target; Entries = @($file.Entries | Where-Object { $_.check -ceq $check }) }
            }
        }
    )

    # Nearly all of the time is that of the programs, one process for each step of a file. A runspace has none of the
    # functions and variables here, so it is given those it needs.
    $names = 'Invoke-Program', 'Read-ValidatorOutput', 'Invoke-Validator', 'Remove-FalseAlarms', 'Get-Counts', 'Hide-Value', 'Get-Failures', 'Test-DeclaresTarget', 'Hide-UnknownCalendar', 'Write-551Input', 'Test-CorpusFile'
    $functions = ($names | ForEach-Object { "function $_ {`n$((Get-Command $_ -CommandType Function).Definition)`n}" }) -join "`n"
    $values = @{ work = $script:work; validator = $script:validator; registries = $script:registries; smokeApp = $script:smokeApp; utf8 = $utf8; ordinal = $ordinal; anyOutput = $anyOutput }
    $outcomes = @($jobs | ForEach-Object -ThrottleLimit ([Math]::Clamp([Environment]::ProcessorCount, 1, 8)) -Parallel {
            Set-StrictMode -Version Latest
            $ErrorActionPreference = 'Stop'
            $job = $_
            foreach ($value in ($using:values).GetEnumerator()) { Set-Variable -Name $value.Key -Value $value.Value -Scope Script }
            . ([scriptblock]::Create($using:functions))
            try { $outcome = Test-CorpusFile $job.Path (Join-Path $using:outputs "$($job.Number)-$($job.Target).ged") $job.Target $job.Entries }
            catch { $outcome = [pscustomobject]@{ Summary = "to $($job.Target), not checked"; Failures = @($_.Exception.Message) } }
            [pscustomobject]@{ Number = $job.Number; Name = $job.Name; Target = $job.Target; Summary = $outcome.Summary; Failures = @($outcome.Failures) }
        })
    if ($outcomes.Count -ne $jobs.Count) { throw "$($jobs.Count) conversion(s) were started and $($outcomes.Count) judged." }
    foreach ($outcome in $outcomes | Sort-Object Number, @{ Expression = 'Target'; Descending = $true }) {
        Write-Result $outcome.Name $outcome.Summary $outcome.Failures
        if ($outcome.Failures.Count) { $failed++ }
    }

    Write-Host "GedValidate: $checked file(s) checked, each converted to 7.0 and to 5.5.1, $failed failure(s), $missing downloaded file(s) missing, $($entries.Count) expected failure(s) listed."
    if ($missing -and $env:GEDCOM_VECTOR_REQUIRE_CORPUS -eq '1') {
        Write-Host 'FAIL: GEDCOM_VECTOR_REQUIRE_CORPUS is 1 and files are missing. Run tools/Get-Corpus.ps1.'
        $failed++
    }
    return $failed
}

$isTemporary = -not $WorkFolder
if ($isTemporary) { $WorkFolder = Join-Path ([System.IO.Path]::GetTempPath()) ('gedvalidate-' + [guid]::NewGuid().ToString('N')) }
$script:work = $null
$failures = 1
$oldEncoding = [Console]::OutputEncoding
try {
    # On Windows a .NET program writes in the code page of its console, which would lose letters of a message.
    if ($IsWindows) { [Console]::OutputEncoding = $utf8 }
    $script:work = Initialize-WorkFolder $WorkFolder
    $source = Get-PinnedClone 'gedcom7' 'ArmidaleSoftware/gedcom7' $validatorCommit
    $script:registries = Get-PinnedClone 'GEDCOM-registries' 'FamilySearch/GEDCOM-registries' $registriesCommit
    $script:validator = Build-Validator $source
    if ($SelfTest) { $failures = Invoke-SelfTest }
    else {
        $script:smokeApp = Build-SmokeApp
        $failures = Invoke-CorpusTest
    }
}
catch { Write-Host "FAIL: $($_.Exception.Message)" }
finally {
    if ($IsWindows) { [Console]::OutputEncoding = $oldEncoding }
    if ($isTemporary -and $script:work) { Remove-Item -LiteralPath $script:work -Recurse -Force }
}
if ($failures) { exit 1 }
