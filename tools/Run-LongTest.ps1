<#
.SYNOPSIS
  Tests CoolPropSharp for hours on this computer: the unit tests once, then the comparison with the original
  CoolProp, round after round, each round with new random states.

.DESCRIPTION
  Results are written to test-runs\<date and time>:
    summary.txt    totals and the fluids with failures; updated after every job, so it can be read at any time
    failures.txt   every unexplained difference with its exact inputs
    jobs.txt       one line for each finished job
    reports\       the full report of every job
  To stop early, create an empty file named STOP in that folder. The running jobs then finish first.
  The test pauses while the computer sleeps and continues afterwards. The hours count only while it is awake.

.EXAMPLE
  .\tools\Run-LongTest.ps1 -Hours 8
.EXAMPLE
  .\tools\Run-LongTest.ps1 -Hours 1 -Processes 4 -Suites tables
#>
param(
    [double]$Hours = 8,
    [int]$Processes = 8,
    [string[]]$Suites = @(),
    [string]$Effort = 'quick',
    [switch]$SkipUnitTests
)

$ErrorActionPreference = 'Stop'

# A job stops asking after the first time. One that still runs after the second hangs, which the original sometimes does.
$secondsPerJob = 2400
$secondsUntilKilled = 3600
$leastFreeMegabytes = 1500

$root = Split-Path $PSScriptRoot
$started = Get-Date
$stamp = $started.ToString('yyyyMMdd-HHmm')
$folder = Join-Path $root "test-runs\$stamp"
$reports = Join-Path $folder 'reports'
$program = Join-Path $folder 'program'
$temporary = Join-Path $folder 'temporary'
$jobsFile = Join-Path $folder 'jobs.txt'
$failuresFile = Join-Path $folder 'failures.txt'
$summaryFile = Join-Path $folder 'summary.txt'

# How each group of suites is divided. Slow suites have more parts, so that a job that hangs costs little.
$groups = @(
    @{ Name = 'tables'; Suites = 'tables'; Parts = 16 }
    @{ Name = 'mixture-equilibrium'; Suites = 'mixture-equilibrium'; Parts = 16 }
    @{ Name = 'mixtures'; Suites = 'mixtures'; Parts = 8 }
    @{ Name = 'pure-fluids'; Suites = 'constants,states,pairs,derivatives,transport,interface,phases,settings,low-level'; Parts = 12 }
    @{ Name = 'other-models'; Suites = 'liquids,water,humid-air,pc-saft'; Parts = 6 }
    @{ Name = 'cubics'; Suites = 'cubics'; Parts = 4 }
)
if ($Suites) { $groups = @($groups | Where-Object { $_.Name -in $Suites }) }
if (-not $groups) { throw "Unknown suites. Known are: tables, mixture-equilibrium, mixtures, pure-fluids, other-models, cubics." }

$totals = [ordered]@{}
foreach ($group in $groups) { $totals[$group.Name] = @{ Jobs = 0; Comparisons = 0; Failures = 0; Unfinished = 0 } }
$failuresOfFluid = @{}
$unitTests = 'not run'

# The parts of all groups take turns, so that a run that is cut short has seen a bit of everything.
function Get-JobsOfRound([int]$round) {
    foreach ($group in $groups) {
        foreach ($part in 1..$group.Parts) {
            [pscustomobject]@{
                Group = $group.Name
                Name  = "round$round-$($group.Name)-$part"
                Order = $part / $group.Parts
                Arguments = @('--suite', $group.Suites, '--shard', "$part/$($group.Parts)", '--effort', $Effort,
                              '--seed', "long-$stamp-$round", '--time-limit', $secondsPerJob)
            }
        }
    }
}

function Start-ComparisonJob([pscustomobject]$job) {
    $report = Join-Path $reports "$($job.Name).txt"
    $process = Start-Process (Join-Path $program 'ReferenceComparison.exe') -PassThru -WindowStyle Hidden `
        -ArgumentList ($job.Arguments + @('--report', "`"$report`"")) `
        -RedirectStandardOutput (Join-Path $reports "$($job.Name).out") `
        -RedirectStandardError (Join-Path $reports "$($job.Name).err")
    $null = $process.Handle    # Without this, the exit code is lost.
    try { $process.PriorityClass = 'BelowNormal' } catch { }    # It may have ended already.
    $job | Add-Member -PassThru -NotePropertyMembers @{ Process = $process; Since = Get-Date; Report = $report }
}

function Save-Result([pscustomobject]$job, [bool]$killed) {
    $total = $totals[$job.Group]
    $total.Jobs++
    $minutes = [int]((Get-Date) - $job.Since).TotalMinutes
    $result = ''
    if (Test-Path $job.Report) {
        $lines = @(Get-Content $job.Report)
        $result = [string]($lines -match '^RESULT:' | Select-Object -First 1)
    }

    if ($killed) { $result = 'KILLED: it did not end by itself' }
    elseif (-not $result) { $result = "NO RESULT, exit code $($job.Process.ExitCode)" }
    if ($killed -or $result -notmatch '^RESULT:' -or $result -match 'cut the run short') { $total.Unfinished++ }

    if ($result -match '(\d+) of (\d+) comparisons FAILED') {
        $total.Failures += [int]$Matches[1]
        $total.Comparisons += [int]$Matches[2]
        Save-Failures $job $lines
    }
    elseif ($result -match 'in (\d+) comparisons') { $total.Comparisons += [int]$Matches[1] }

    Add-Content $jobsFile "$($job.Name)  $minutes min  $result" -Encoding utf8
    Save-Summary
}

# Copies the part "Worst failures" of a report and counts the entries of each fluid.
function Save-Failures([pscustomobject]$job, [string[]]$lines) {
    $inside = $false
    $found = foreach ($line in $lines) {
        if ($line -match '^Worst failures') { $inside = $true; continue }
        if ($inside -and -not $line.Trim()) { break }
        if ($inside) { $line }
    }
    foreach ($line in $found) {
        # The fluid is the last input. Options of a table may follow its name after a question mark. Humid air has no name.
        $fluid = if ($line -match '^\s*HAPropsSI\(') { 'humid air' }
            elseif ($line -match '^.*, "([^"?]+)(\?.*)?"\)\s*$') { $Matches[1] -replace '\[[^\]]*\]', '' }
        if ($fluid) {
            $key = "$($job.Group): $fluid"
            $failuresOfFluid[$key] = 1 + [int]$failuresOfFluid[$key]
        }
    }
    Add-Content $failuresFile (@("== $($job.Name), seed $($job.Arguments[7])") + $found + '') -Encoding utf8
}

function Save-Summary {
    $text = @("Started $($started.ToString('yyyy-MM-dd HH:mm')), updated $((Get-Date).ToString('yyyy-MM-dd HH:mm')), $($running.Count) jobs running")
    $text += "Unit tests: $unitTests"
    $text += ''
    $text += '{0,-22}{1,6}{2,14}{3,10}{4,12}' -f 'suites', 'jobs', 'comparisons', 'failures', 'unfinished'
    foreach ($name in $totals.Keys) {
        $t = $totals[$name]
        $text += '{0,-22}{1,6}{2,14}{3,10}{4,12}' -f $name, $t.Jobs, $t.Comparisons, $t.Failures, $t.Unfinished
    }
    $text += ''
    $text += 'Groups of failures by fluid (details in failures.txt):'
    $text += $failuresOfFluid.GetEnumerator() | Sort-Object Value -Descending | ForEach-Object { '{0,5}  {1}' -f $_.Value, $_.Key }
    Set-Content $summaryFile $text -Encoding utf8
}

New-Item -ItemType Directory -Force $reports, $temporary | Out-Null
Write-Output "Results: $folder"
$running = @()

dotnet build (Join-Path $root 'CoolPropSharp.slnx') -c Release --nologo -v quiet | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'The build failed. Run "dotnet build -c Release" to see why.' }

if (-not $SkipUnitTests) {
    $output = dotnet test (Join-Path $root 'tests\CoolPropSharp.Tests') -c Release --no-build --nologo -v quiet --results-directory $temporary
    Set-Content (Join-Path $folder 'unit-tests.txt') $output -Encoding utf8
    $unitTests = [string]($output -match 'Passed!|Failed!' | Select-Object -Last 1)
}

# The jobs use a copy, so that the project can be edited and built meanwhile.
Copy-Item -Recurse (Join-Path $root 'tools\ReferenceComparison\bin\Release\net10.0') $program
$env:TEMP = $temporary
$env:TMP = $temporary

$end = $started.AddHours($Hours)
$stopFile = Join-Path $folder 'STOP'
$waiting = [System.Collections.Queue]::new()
$round = 0
$lastLook = Get-Date
try {
    while ($true) {
        # Time that the computer spent asleep does not count.
        $asleep = (Get-Date) - $lastLook
        $lastLook = Get-Date
        if ($asleep.TotalMinutes -gt 2) {
            $end += $asleep
            foreach ($job in $running) { $job.Since += $asleep }
            Add-Content $jobsFile "The computer slept for $([int]$asleep.TotalMinutes) min." -Encoding utf8
        }

        $stopping = (Get-Date) -ge $end -or (Test-Path $stopFile)
        if ($stopping -and -not $running) { break }

        $stillRunning = @()
        foreach ($job in $running) {
            $killed = -not $job.Process.HasExited -and ((Get-Date) - $job.Since).TotalSeconds -gt $secondsUntilKilled
            if ($killed) { $job.Process.Kill(); $job.Process.WaitForExit() }
            if ($job.Process.HasExited) { Save-Result $job $killed } else { $stillRunning += $job }
        }
        $running = $stillRunning

        $freeMegabytes = (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1024
        if (-not $stopping -and $running.Count -lt $Processes -and $freeMegabytes -gt $leastFreeMegabytes) {
            if (-not $waiting.Count) {
                $round++
                Get-JobsOfRound $round | Sort-Object Order | ForEach-Object { $waiting.Enqueue($_) }
            }
            $running += Start-ComparisonJob $waiting.Dequeue()
        }
        Start-Sleep -Seconds 2
    }
}
finally {
    $running | Where-Object { -not $_.Process.HasExited } | ForEach-Object { $_.Process.Kill() }
    $running = @()
    Save-Summary
    Start-Sleep -Seconds 2
    Remove-Item -Recurse -Force $temporary, $program -ErrorAction SilentlyContinue
}
Get-Content $summaryFile
