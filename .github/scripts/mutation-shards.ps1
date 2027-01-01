<#
.SYNOPSIS
    Splits mutation testing into shards and combines their results into one score.

.DESCRIPTION
    Select prints the files one shard must mutate. Merge combines the shard reports, writes the
    per-file scores and fails when the combined score is below the configured break threshold.

    The file list and the threshold come from stryker-config.json, so a file added there is
    picked up without changing the workflow.

.EXAMPLE
    ./mutation-shards.ps1 -Mode Select -Shard 1 -ShardCount 4

.EXAMPLE
    ./mutation-shards.ps1 -Mode Merge -ShardCount 4 -ReportDirectory shards -OutputPath mutation-report.json
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Select', 'Merge')][string]$Mode,
    [Parameter(Mandatory)][ValidateRange(1, 20)][int]$ShardCount,
    [int]$Shard,
    [string]$ProjectDirectory = (Join-Path $PSScriptRoot '../../src/Innoventity.API'),
    [string]$ReportDirectory,
    [string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$config = (Get-Content (Join-Path $ProjectDirectory 'stryker-config.json') -Raw | ConvertFrom-Json).'stryker-config'

# Largest files first, each to the shard with the least work so far. File size stands in for test time.
function Get-ShardPlan {
    $sized = foreach ($path in $config.mutate) {
        $file = Join-Path $ProjectDirectory $path
        if (-not (Test-Path -LiteralPath $file)) { throw "stryker-config.json lists a file that does not exist: $path" }
        [pscustomobject]@{ Path = $path; Size = (Get-Item -LiteralPath $file).Length }
    }

    $load = [long[]]::new($ShardCount)
    foreach ($item in $sized | Sort-Object @{ Expression = 'Size'; Descending = $true }, Path) {
        $target = [Array]::IndexOf($load, ($load | Measure-Object -Minimum).Minimum -as [long])
        $load[$target] += $item.Size
        [pscustomobject]@{ Shard = $target + 1; Path = $item.Path }
    }
}

$plan = @(Get-ShardPlan)

if ($Mode -eq 'Select') {
    if ($Shard -lt 1 -or $Shard -gt $ShardCount) { throw "Shard must be between 1 and $ShardCount." }
    $files = @($plan | Where-Object Shard -EQ $Shard | ForEach-Object Path)
    if ($files.Count -eq 0) { throw "Shard $Shard has no files. Use fewer shards." }
    return $files
}

$reports = @{}
foreach ($number in 1..$ShardCount) {
    $found = @(Get-ChildItem -Path (Join-Path $ReportDirectory "mutation-shard-$number") -Filter 'mutation-report.json' -Recurse -File)
    if ($found.Count -ne 1) { throw "Expected one report from shard $number, found $($found.Count)." }
    $reports[$number] = Get-Content -LiteralPath $found[0].FullName -Raw | ConvertFrom-Json -AsHashtable
}

$mergedFiles = [ordered]@{}
$rows = foreach ($entry in $plan | Sort-Object Path) {
    $files = $reports[$entry.Shard].files
    $key = @($files.Keys | Where-Object { ($_ -replace '\\', '/').EndsWith("/$($entry.Path)") })
    if ($key.Count -ne 1) { throw "The report from shard $($entry.Shard) does not contain $($entry.Path)." }
    $mergedFiles[$key[0]] = $files[$key[0]]

    $count = @{ Killed = 0; Timeout = 0; Survived = 0; NoCoverage = 0; CompileError = 0 }
    foreach ($mutant in $files[$key[0]].mutants) {
        if ($count.ContainsKey($mutant.status)) { $count[$mutant.status]++ }
    }
    [pscustomobject]@{
        Path         = $entry.Path
        Detected     = $count.Killed + $count.Timeout
        Survived     = $count.Survived
        NoCoverage   = $count.NoCoverage
        CompileError = $count.CompileError
    }
}

function Get-Score($Detected, $Missed) {
    if ($Detected + $Missed -eq 0) { return $null }
    100.0 * $Detected / ($Detected + $Missed)
}
function Format-Score($Score) {
    if ($null -eq $Score) { 'n/a' } else { $Score.ToString('0.00', [cultureinfo]::InvariantCulture) + '%' }
}

$detected = ($rows | Measure-Object Detected -Sum).Sum
$survived = ($rows | Measure-Object Survived -Sum).Sum
$uncovered = ($rows | Measure-Object NoCoverage -Sum).Sum
$total = Get-Score $detected ($survived + $uncovered)

$summary = @(
    "## Mutation score: $(Format-Score $total)"
    ''
    "$detected caught, $survived survived, $uncovered not covered by any test. The run fails below $($config.thresholds.break)%."
    ''
    '| File | Score | Caught | Survived | Not covered |'
    '|---|---:|---:|---:|---:|'
    foreach ($row in $rows) {
        "| $($row.Path) | $(Format-Score (Get-Score $row.Detected ($row.Survived + $row.NoCoverage))) | $($row.Detected) | $($row.Survived) | $($row.NoCoverage) |"
    }
)
$summary
if ($env:GITHUB_STEP_SUMMARY) { $summary | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY }

# Stryker drops a whole method when a mutation in it does not compile, which would otherwise go unnoticed.
foreach ($row in $rows | Where-Object { $_.CompileError -gt 0 -and $_.Detected + $_.Survived + $_.NoCoverage -eq 0 }) {
    "::warning::No mutant was tested in $($row.Path): all of them failed to compile."
}

if ($OutputPath) {
    $merged = $reports[1]
    $merged.files = $mergedFiles
    $merged | ConvertTo-Json -Depth 100 -Compress | Set-Content -LiteralPath $OutputPath
}

if ($null -eq $total -or $total -lt $config.thresholds.break) {
    "::error::The mutation score is $(Format-Score $total). The minimum is $($config.thresholds.break)%."
    exit 1
}
