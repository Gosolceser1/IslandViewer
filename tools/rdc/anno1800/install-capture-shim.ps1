#Requires -Version 7
<#
.SYNOPSIS
    Install the RenderDoc launch shim for Anno 1800 and prepare a capture session.

.DESCRIPTION
    Renames the shipped Anno1800.exe to Anno1800.real.exe, compiles Anno1800Shim.cs into a small
    Anno1800.exe that launches the real game through `renderdoccmd capture`, and (by default)
    turns Streamline off for the capture run so RenderDoc and the DLSS/FrameGen hooks do not
    fight over DXGI/D3D12.

    Run with -Restore to undo everything. The restore script does the same work; either is fine.

.PARAMETER GameRoot
    Anno 1800 install root (the folder that contains Bin, maindata and mods).

.PARAMETER ConfigPath
    The engine.ini the game actually reads. On this machine Documents is OneDrive-redirected,
    so it is under OneDrive\Documents\Anno 1800\config\engine.ini.

.PARAMETER CaptureDirectory
    Where shim.log, captures and the index live.
#>
param(
    [string]$GameRoot = 'C:\Program Files (x86)\Steam\steamapps\common\Anno 1800',
    [string]$ConfigPath = "$env:USERPROFILE\OneDrive\Documents\Anno 1800\config\engine.ini",
    [string]$CaptureDirectory = 'C:\Users\vadim\Desktop\IslandEditor-Old-data\anno1800-water-captures',
    [switch]$Restore
)

$ErrorActionPreference = 'Stop'
$bin = Join-Path $GameRoot 'Bin\Win64'
$real = Join-Path $bin 'Anno1800.real.exe'
$shim = Join-Path $bin 'Anno1800.exe'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$renderdocCmd = 'C:\Program Files\RenderDoc\renderdoccmd.exe'
$source = Join-Path $PSScriptRoot 'Anno1800Shim.cs'

function Assert-Paths {
    foreach ($path in @($GameRoot, $ConfigPath, $csc, $renderdocCmd, $source)) {
        if (-not (Test-Path $path)) { throw "missing required path: $path" }
    }
}

if ($Restore) {
    Assert-Paths
    if (Test-Path $real) {
        Remove-Item $shim -Force -ErrorAction SilentlyContinue
        Move-Item $real $shim
        Write-Host "restored Anno1800.real.exe -> Anno1800.exe"
    }
    $backup = "$ConfigPath.bak-before-streamline-off"
    if (Test-Path $backup) {
        Copy-Item $backup $ConfigPath -Force
        Write-Host "restored engine.ini from $backup"
    }
    Remove-Item (Join-Path $bin 'renderdoc.dll') -Force -ErrorAction SilentlyContinue
    Write-Host "restore complete; start the game from Steam to leave the capture session"
    return
}

Assert-Paths
New-Item -ItemType Directory -Force $CaptureDirectory | Out-Null
if (-not (Test-Path $real)) {
    Move-Item $shim $real
    Write-Host "renamed Anno1800.exe -> Anno1800.real.exe"
}
Copy-Item $ConfigPath "$ConfigPath.bak-before-streamline-off" -Force
$config = Get-Content $ConfigPath -Raw
if ($config -match '"DisableStreamlineSDK": false') {
    $config = $config.Replace('"DisableStreamlineSDK": false', '"DisableStreamlineSDK": true')
    [IO.File]::WriteAllText($ConfigPath, $config, (New-Object Text.UTF8Encoding($false)))
    Write-Host 'disabled Streamline for the capture run (backup: engine.ini.bak-before-streamline-off)'
}
$compiled = Join-Path $CaptureDirectory 'Anno1800Shim.exe'
& $csc /nologo /target:exe "/out:$compiled" $source | Out-Host
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit $LASTEXITCODE" }
Copy-Item $compiled $shim -Force
Write-Host "installed shim as $shim"
Write-Host 'start the game from Steam (app 916440); captures go to ' $CaptureDirectory
