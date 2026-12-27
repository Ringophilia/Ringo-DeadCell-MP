# Use one private room and local display samples by default. No invites.
# -PublicListing is the separate two-instance public Steam discovery test.
param([int]$Seconds = 90, [string]$Pictures, [switch]$PublicListing)
if (-not $PublicListing) {
    & "$PSScriptRoot\game-test.ps1" -Scenario menu -Seconds $Seconds -Pictures $Pictures
    return
}

. "$PSScriptRoot\hidden-game.ps1"

$core = "$GameDir\coremod"
$startup = "$core\core\host\startup"

$env:RINGO_PANEL_LOG = '1'
Remove-Item Env:RINGO_SCENARIO, Env:RINGO_ROLE -ErrorAction SilentlyContinue
$started = Get-Date
$pictures = Join-Path (Split-Path $PSScriptRoot) 'build'
$env:RINGO_ROOMS = 'host'
$env:RINGO_SNAPSHOT = "$pictures\lobby-room.png"
$first = Start-TestGame $startup
while (-not $first.HasExited -and ((Get-Date) - $started).TotalSeconds -lt $Seconds) {
    $ready = Get-ChildItem "$core\logs" -Filter 'log_20*.log' | Where-Object {
        $_.CreationTime -ge $started -and (Select-String -LiteralPath $_.FullName -Pattern 'RINGO room .* is open' -Quiet)
    }
    if ($ready) { break }
    Start-Sleep -Milliseconds 500
}
if (-not $ready) {
    Stop-TestGame @($first)
    throw 'Public room did not open'
}
$env:RINGO_ROOMS = 'list'
$env:RINGO_SNAPSHOT = "$pictures\lobby-list.png"
$second = Start-TestGame $startup -Arguments '+connect_lobby 12345'
while (((Get-Date) - $started).TotalSeconds -lt $Seconds -and -not $first.HasExited -and -not $second.HasExited) {
    if (@(Get-Item -Path "$pictures\lobby-list.png", "$pictures\lobby-room.png" -ErrorAction SilentlyContinue |
            Where-Object LastWriteTime -ge $started).Count -eq 2) { break }
    Start-Sleep -Milliseconds 500
}
Write-Output "crashed: first=$($first.HasExited) second=$($second.HasExited)"
Stop-TestGame @($first, $second)
Remove-Item Env:RINGO_SNAPSHOT, Env:RINGO_ROOMS -ErrorAction SilentlyContinue
foreach ($log in Get-ChildItem "$core\logs" -Filter 'log_20*.log' | Where-Object { $_.CreationTime -ge $started } | Sort-Object CreationTime) {
    Write-Output "===== $($log.Name)"
    $lines = Get-Content $log.FullName -Encoding UTF8
    $start = ($lines | Select-String 'hero focus' | Select-Object -First 1).LineNumber
    $lines[$start..($lines.Count - 1)] | Where-Object { $_ -notmatch '\[(Game|FsPak|EventSystem)\]' } | Select-Object -Last 40
}
