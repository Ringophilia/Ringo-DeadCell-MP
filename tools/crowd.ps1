# Everyone travels together, then the last player leaves. Usage: tools\crowd.ps1 4
param([ValidateRange(3,4)][int]$Players = 3, [int]$Seconds = 300)
& "$PSScriptRoot\game-test.ps1" -Scenario crowd -Seconds $Seconds -Players $Players
