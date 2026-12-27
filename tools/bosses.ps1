# Runs the boss scenario once per boss level, each in a fresh game.
# Usage: tools\bosses.ps1 -Levels Bridge -Subject walk
param(
    [string[]]$Levels = @('Bridge', 'BeholderPit', 'TopClockTower', 'Throne', 'Giant', 'SwampHeart', 'GardenerStage', 'QueenArena', 'DeathArena', 'DookuArena', 'Observatory'),
    [ValidateSet('walk','remote','main','retarget')][string]$Subject
)

$root = Split-Path $PSScriptRoot
$null = New-Item -ItemType Directory -Force -Path "$root\build"
$report = "$root\build\boss-results.txt"
$previous = $env:RINGO_BOSS_LEVEL
$previousSubject = $env:RINGO_BOSS_SUBJECT
$failures = @()
try {
    if ($Subject) { $env:RINGO_BOSS_SUBJECT = $Subject }
    foreach ($level in $Levels) {
        $env:RINGO_BOSS_LEVEL = $level
        $state = 'finished'
        $log = [Collections.Generic.List[string]]::new()
        try {
            & "$PSScriptRoot\game-test.ps1" -Scenario boss -Players 1 -Seconds 170 -FullOutput |
                ForEach-Object { $log.Add([string]$_) }
            # Forcing setReady() can leave an entrance's AI lock intact. Do
            # not mistake a completed script for a boss that fought back.
            $hits = @($log | Select-String 'boss hit RemoteHero').Count
            if ($env:RINGO_BOSS_SUBJECT -eq 'retarget' -and -not ($log -match 'boss CHECK ok')) {
                throw 'The replacement target was not verified'
            }
            if ($log -match 'forcing boss ready|stuck in cinematic|closing cinematic') {
                $state = "forced entry, remote hit events=$hits"
            } elseif ($log -match "boss ready by the game") {
                $state = "normal entry, remote hit events=$hits"
            } else {
                throw 'No boss entry was observed'
            }
        } catch {
            $failures += $level
            $state = $_.Exception.Message
        }
        Add-Content -LiteralPath $report -Value "=== $level : $state" -Encoding UTF8
        $log | Add-Content -LiteralPath $report -Encoding UTF8
        Write-Output "$level : $state"
    }
} finally {
    $env:RINGO_BOSS_LEVEL = $previous
    $env:RINGO_BOSS_SUBJECT = $previousSubject
}
if ($failures.Count) { throw "Boss scenarios failed: $($failures -join ', ')" }
Write-Output 'BOSSES FINISHED'
