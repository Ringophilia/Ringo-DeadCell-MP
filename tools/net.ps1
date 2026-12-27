# Two local games. Usage: tools\net.ps1 240 gather
param([int]$Seconds = 110, [string]$Scenario = 'net')
& "$PSScriptRoot\game-test.ps1" -Scenario $Scenario -Seconds $Seconds -Players 2
