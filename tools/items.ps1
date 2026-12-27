# Tests every item on the remote hero, restarting the game after each crash or hang.
# Usage: tools\items.ps1 [-Items list.txt] [-Results out.tsv] [-Subject remote|main] [-MaxRuns n]
param(
    [string]$Items = 'items.txt',
    [string]$Results = 'item-results.tsv',
    [ValidateSet('remote','main')][string]$Subject = 'remote',
    [ValidateRange(1,1000)][int]$MaxRuns = 40
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\hidden-game.ps1"

$root = Split-Path $PSScriptRoot
$core = "$GameDir\coremod"
$startup = "$core\core\host\startup"
$hangSeconds = 45
$bootSeconds = 90

$previous = @{}
foreach ($name in 'SCENARIO','SUBJECT','ITEMS','RESULTS','CURRENT','ROLE','LATE','TEST_ID') {
    $key = "RINGO_$name"
    $previous[$key] = [Environment]::GetEnvironmentVariable($key)
}
$env:RINGO_ROLE = $env:RINGO_LATE = $null
$env:RINGO_SCENARIO = 'items'
$env:RINGO_SUBJECT = $Subject
$env:RINGO_ITEMS = "$root\build\$Items"
$env:RINGO_RESULTS = "$root\build\$Results"
$env:RINGO_CURRENT = "$root\build\item-current-$PID.txt"

function Read-Log {
    foreach ($file in Get-ChildItem "$core\logs" -Filter 'log_20*.log' | Where-Object CreationTime -ge $started) {
        $s = [IO.File]::Open($file.FullName, 'Open', 'Read', 'ReadWrite,Delete')
        $r = [IO.StreamReader]::new($s)
        try { $t = $r.ReadToEnd() } finally { $r.Dispose() }
        if ($t.Contains("RINGO test $env:RINGO_TEST_ID")) { return $t }
    }
    return ''
}

$p = $null
try {
    if (-not (Test-Path -LiteralPath $env:RINGO_ITEMS)) { throw "Missing item list: $env:RINGO_ITEMS" }
    for ($run = 1; $run -le $MaxRuns; $run++) {
        $started = Get-Date
        Remove-Item $env:RINGO_CURRENT -ErrorAction SilentlyContinue
        $env:RINGO_TEST_ID = [Guid]::NewGuid().ToString('N')
        $p = Start-TestGame $startup
        $lastSeen = ''
        $lastChange = Get-Date
        $state = 'running'
        while ($state -eq 'running') {
            Start-Sleep -Milliseconds 400
            $current = if (Test-Path $env:RINGO_CURRENT) { Get-Content $env:RINGO_CURRENT -Raw } else { '' }
            if ($current -ne $lastSeen) { $lastSeen = $current; $lastChange = Get-Date }
            if ($p.HasExited) { $state = 'crash' }
            elseif ((Read-Log) -match 'RINGO scenario items failed') { $state = 'error' }
            elseif ((Read-Log) -match 'RINGO DONE items ') { $state = 'done' }
            elseif ($current -and ((Get-Date) - $lastChange).TotalSeconds -gt $hangSeconds) { $state = 'hang' }
            elseif (-not $current -and ((Get-Date) - $started).TotalSeconds -gt $bootSeconds) { $state = 'bootfail' }
        }
        Stop-TestGame $p
        $count = if (Test-Path $env:RINGO_RESULTS) { (Get-Content $env:RINGO_RESULTS).Count } else { 0 }
        Write-Output "run $run ended: $state at '$lastSeen', $count results"
        if ($state -eq 'done') { break }
        if ($state -in 'bootfail','error' -or -not $lastSeen) {
            (Read-Log) -split "`n" | Select-Object -Last 15
            throw "Item test failed during $state"
        }

        $done = @{}
        if (Test-Path $env:RINGO_RESULTS) { Get-Content $env:RINGO_RESULTS | ForEach-Object { $done[($_ -split "`t")[0]] = 1 } }
        if ($lastSeen -and -not $done.ContainsKey($lastSeen)) {
            $category = (Get-Content $env:RINGO_ITEMS | Where-Object { ($_ -split "`t")[0] -eq $lastSeen } | ForEach-Object { ($_ -split "`t")[1] })
            $stack = ((Read-Log) -split "`n" | Select-String 'Haxe!|hashlink exception' | Select-Object -First 4 | ForEach-Object { $_.Line.Trim() -replace '^at ', '' }) -join ' <- '
            Add-Content $env:RINGO_RESULTS "$lastSeen`t$category`t$state`t0`t$stack"
        }
    }
    if ($state -ne 'done') { throw "Item run limit reached after $MaxRuns attempts" }
    Write-Output 'ITEMS FINISHED'
} finally {
    if ($p) { Stop-TestGame @($p) }
    Remove-Item -LiteralPath $env:RINGO_CURRENT -ErrorAction SilentlyContinue
    foreach ($key in $previous.Keys) { [Environment]::SetEnvironmentVariable($key, $previous[$key]) }
}
