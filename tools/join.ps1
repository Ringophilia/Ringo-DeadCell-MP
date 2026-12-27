# The host starts alone, a client joins mid-run and comes back after a crash.
param([int]$Seconds = 300)
& "$PSScriptRoot\game-test.ps1" -Scenario join -Seconds $Seconds -Players 2
