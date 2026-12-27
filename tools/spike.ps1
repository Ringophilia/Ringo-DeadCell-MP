# Standalone scenarios use one game, with no network role.
param([string]$Scenario = 'm2', [int]$Seconds = 150)
& "$PSScriptRoot\game-test.ps1" -Scenario $Scenario -Seconds $Seconds -Players 1
