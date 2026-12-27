# Open and close the lobby from pause. Pictures default to build\pause-*.png.
param([int]$Seconds = 120, [string]$Pictures)
& "$PSScriptRoot\game-test.ps1" -Scenario pause -Seconds $Seconds -Pictures $Pictures
