# Build, check and package RingoMP without installing into the game.
# Usage: tools\package.ps1 [-OutputDirectory <path>]
param([string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $root 'build' }
$project = Join-Path $root 'mod\RingoMP'
$checks = Join-Path $root 'tests\RingoMP.Checks'
if (-not $env:DCCM_MDK_ROOT -or -not (Test-Path -LiteralPath "$env:DCCM_MDK_ROOT\packages")) {
    throw 'Set DCCM_MDK_ROOT to the installed Dead Cells\coremod\core\mdk folder.'
}
$oldPath = $env:PATH
$oldRoot = $env:DOTNET_ROOT
$localSdk = Join-Path $root 'build\dotnet10'
try {
    if (Test-Path -LiteralPath "$localSdk\dotnet.exe") {
        $env:DOTNET_ROOT = $localSdk
        $env:PATH = "$localSdk;$oldPath"
    }
    dotnet run --project $checks -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Offline checks failed.' }
    dotnet build "$project\RingoMP.csproj" -c Release -p:AutoInstallMod=false --source "$env:DCCM_MDK_ROOT\packages"
    if ($LASTEXITCODE -ne 0) { throw 'Release build failed.' }

    $pak = [IO.Path]::GetFullPath("$env:DCCM_MDK_ROOT\..\..\..\res.pak")
    if ((Get-Command python -ErrorAction SilentlyContinue) -and (Test-Path -LiteralPath $pak)) {
        python -I -X utf8 "$PSScriptRoot\fontcheck.py" $pak "$project\Translations.cs"
        if ($LASTEXITCODE -ne 0) { throw 'Font checks failed.' }
    } else {
        Write-Warning 'Font coverage was not checked. It requires Python and res.pak.'
    }

    $output = Join-Path $project 'bin\Release\net10.0\output\RingoMP'
    $manifest = Get-Content "$output\modinfo.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    $assembly = [Reflection.AssemblyName]::GetAssemblyName("$output\RingoMP.dll")
    if ($manifest.main -ne 'RingoMP.RingoMod' -or $assembly.Name -ne 'RingoMP' -or
        $assembly.Version.ToString(3) -ne $manifest.version) {
        throw 'The compiled assembly and modinfo.json disagree.'
    }

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $folder = (New-Item -ItemType Directory -Force -Path $OutputDirectory).FullName
    $destination = Join-Path $folder "RingoMP-v$($manifest.version).zip"
    $temp = Join-Path $folder ([IO.Path]::GetRandomFileName())
    try {
        $zip = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
        try {
            # Explicit allowlist. Never ship test logs, save backups or game binaries.
            foreach ($file in 'RingoMP.dll','modinfo.json','LICENSE') {
                $src = if ($file -eq 'LICENSE') { Join-Path $root $file } else { Join-Path $output $file }
                $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $src, "RingoMP/$file")
            }
        } finally {
            $zip.Dispose()
        }
        Move-Item -LiteralPath $temp -Destination $destination -Force
    } finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
    }
    Get-FileHash -LiteralPath $destination -Algorithm SHA256
} finally {
    $env:DOTNET_ROOT = $oldRoot
    $env:PATH = $oldPath
}
