# One launch at a time until DCCM has opened a distinct log. Each process
# identifies itself in that log, so an unrelated game cannot satisfy a check.
param(
    [Parameter(Mandatory=$true)][string]$Scenario,
    [int]$Seconds = 240,
    [ValidateRange(1,4)][int]$Players = 2,
    [string]$Pictures,
    [string]$ConsoleDirectory,
    [switch]$FullOutput
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\hidden-game.ps1"
$core = Join-Path $GameDir 'coremod'
$startup = Join-Path $core 'core\host\startup'
if (-not (Test-Path -LiteralPath "$core\mods\RingoMP\RingoMP.dll")) {
    throw 'Build and install RingoMP into coremod\mods before running game tests.'
}
$timer = [Diagnostics.Stopwatch]::StartNew()
$instances = [Collections.Generic.List[object]]::new()
$menu = $Scenario -in 'menu', 'pause'
$saved = @{}
foreach ($name in 'SCENARIO','ROLE','ROOMS','LATE','SNAPSHOT','SECOND_LIFE','TEST_ID','TEST_PLAYER','PLAYERS','PANEL_LOG','SEED') {
    $key = "RINGO_$name"
    $saved[$key] = [Environment]::GetEnvironmentVariable($key)
}

function Read-GameLog($File) {
    $stream = [IO.File]::Open($File.FullName, 'Open', 'Read', 'ReadWrite,Delete')
    $reader = [IO.StreamReader]::new($stream)
    try { $reader.ReadToEnd() } finally { $reader.Dispose() }
}

function Wait-GameCondition([string]$Phase, [scriptblock]$Condition) {
    while (-not (& $Condition)) {
        if ($timer.Elapsed.TotalSeconds -ge $Seconds) { throw "Timeout during $Phase after $Seconds seconds" }
        foreach ($instance in $instances) {
            if ($instance.Log -and (Read-GameLog $instance.Log) -match 'RINGO scenario .* failed|\[.* FTL\]|hashlink exception') {
                throw "Game $($instance.Process.Id) failed during $Phase. See $($instance.Log.FullName)"
            }
            if (-not $instance.ExpectedExit -and $instance.Process.HasExited) {
                $code = $instance.Process.ExitCode
                throw "Game $($instance.Process.Id) exited during $Phase with code $code (0x$($code.ToString('X8'))). $($instance.Console)"
            }
        }
        Start-Sleep -Milliseconds 400
    }
}

function Start-ScenarioInstance([string]$Role, [int]$Player = 0) {
    $env:RINGO_ROLE = $Role
    $env:RINGO_TEST_PLAYER = [string]($Player + 1)
    $env:RINGO_TEST_ID = [Guid]::NewGuid().ToString('N')
    $consoleLog = ''
    if ($ConsoleDirectory) {
        $directory = (New-Item -ItemType Directory -Path $ConsoleDirectory -Force).FullName
        $consoleLog = Join-Path $directory "$Scenario-$Player-$env:RINGO_TEST_ID.txt"
    }
    $start = Get-Date
    $instance = [pscustomobject]@{
        Process = Start-TestGame $startup -ConsoleLog $consoleLog
        Console = $consoleLog
        Log = $null
        ExpectedExit = $false
    }
    $instances.Add($instance)
    Wait-GameCondition "loading $Role for $Scenario" {
        foreach ($file in Get-ChildItem -LiteralPath "$core\logs" -Filter 'log_20*.log' |
                Where-Object { $_.CreationTime -ge $start }) {
            $content = Read-GameLog $file
            if ($content.Contains("RINGO test $env:RINGO_TEST_ID") -and $content.Contains('save writes disabled')) {
                $instance.Log = $file
                return $true
            }
        }
        return $false
    }
    Write-Host "Ready $Role $($instance.Process.Id) $($instance.Log.Name)"
    return $instance
}

try {
    $env:RINGO_ROOMS = $env:RINGO_SECOND_LIFE = $null
    if ($menu) {
        if (-not $Pictures) { $Pictures = Join-Path (Split-Path $PSScriptRoot) 'build' }
        $env:RINGO_SNAPSHOT = (New-Item -ItemType Directory -Path $Pictures -Force).FullName
        $env:RINGO_SCENARIO = $null
        $env:RINGO_PANEL_LOG = '1'
        $env:RINGO_ROOMS = $Scenario
        $single = Start-ScenarioInstance ''
        Wait-GameCondition "$Scenario result" { (Read-GameLog $single.Log) -match "RINGO $Scenario result:" }
    } else {
        $env:RINGO_SCENARIO = $Scenario
        if ($Scenario -in 'link', 'modes', 'crowd', 'join', 'handoff') { $env:RINGO_LATE = '1' }
        if ($Scenario -eq 'handoff') { $Players = 3 }
        if ($Scenario -eq 'join' -and -not $env:RINGO_SEED) { $env:RINGO_SEED = '555123' }
        $env:RINGO_PLAYERS = "$Players"
        if ($Players -eq 1) {
            $env:RINGO_LATE = $null
            $leader = Start-ScenarioInstance ''
        } else {
            $leader = Start-ScenarioInstance 'host'
        }
        if ($Scenario -eq 'join') {
            Wait-GameCondition 'host reaching the third level' { (Read-GameLog $leader.Log).Contains('left an item, waiting for a player') }
            $first = Start-ScenarioInstance 'client' 1
            $first.ExpectedExit = $true
            Wait-GameCondition 'intentional client exit' { $first.Process.HasExited }
            if ((Read-GameLog $first.Log) -notmatch 'Client carrying .*crashing') {
                throw 'Client exited before saving the test loadout'
            }
            $env:RINGO_SECOND_LIFE = '1'
        }
        for ($i = 1; $i -lt $Players; $i++) { $null = Start-ScenarioInstance 'client' $i }
        Wait-GameCondition "finishing $Scenario" {
            foreach ($instance in $instances) {
                if (-not $instance.ExpectedExit -and -not (Read-GameLog $instance.Log).Contains("RINGO DONE $Scenario ")) {
                    return $false
                }
            }
            return $true
        }
    }
    foreach ($instance in $instances) {
        $log = Read-GameLog $instance.Log
        if ($log -match 'CHECK FAILED|RINGO scenario .* failed|failures=[1-9]|\[.* FTL\]|hashlink exception') {
            throw "Failed $Scenario checks in $($instance.Log.FullName)"
        }
        if ($menu -and ($log -notmatch "RINGO $Scenario result: failures=0" -or $log -notmatch 'snapshot .* saved to')) {
            throw "Missing $Scenario result or screenshot"
        }
    }
    Write-Output "finished=True elapsed=$([math]::Round($timer.Elapsed.TotalSeconds))s"
} finally {
    if ($env:RINGO_KEEP -ne '1') { Stop-TestGame @($instances | ForEach-Object { $_.Process }) }
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key]) }
    foreach ($instance in $instances) {
        if ($instance.Log) {
            Write-Output "===== $($instance.Log.Name)"
            $lines = (Read-GameLog $instance.Log) -split "\r?\n" |
                Where-Object { $_ -match 'RINGO|\bERR\b|\bFTL\b|hashlink exception|Haxe!' } |
                ForEach-Object { $_.Trim() -replace '^\[(\d\d:\d\d:\d\d) \w+\]\[RingoMod\] RINGO ', '$1 ' }
            if ($FullOutput) { $lines } else { $lines | Select-Object -Last 80 }
        }
    }
}
