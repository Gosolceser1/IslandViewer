#Requires -Version 7
<#
.SYNOPSIS
    Restore Anno 1800 to its shipped state after a RenderDoc capture session.

.DESCRIPTION
    Deletes the launch shim and renames Anno1800.real.exe back to Anno1800.exe, restores the
    engine.ini backup made by install-capture-shim.ps1, and removes any renderdoc.dll copied
    next to the game exe by the (dead) LoadRenderDocDLL route.

.PARAMETER GameRoot
    Anno 1800 install root.

.PARAMETER ConfigPath
    The engine.ini the game reads.

.PARAMETER KeepCaptures
    Captures in the data folder are never touched by this script; the switch is accepted only
    for symmetry with install-capture-shim.ps1 and is a no-op.
#>
param(
    [string]$GameRoot = 'C:\Program Files (x86)\Steam\steamapps\common\Anno 1800',
    [string]$ConfigPath = "$env:USERPROFILE\OneDrive\Documents\Anno 1800\config\engine.ini",
    [switch]$KeepCaptures
)

$ErrorActionPreference = 'Stop'
$bin = Join-Path $GameRoot 'Bin\Win64'
$real = Join-Path $bin 'Anno1800.real.exe'
$shim = Join-Path $bin 'Anno1800.exe'

Get-Process Anno1800,Anno1800.real -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

if (Test-Path $real) {
    Remove-Item $shim -Force -ErrorAction SilentlyContinue
    Move-Item $real $shim
    Write-Host "restored Anno1800.real.exe -> Anno1800.exe"
} elseif (-not (Test-Path $shim)) {
    throw "neither $shim nor $real exists; the install looks damaged"
}

Remove-Item (Join-Path $bin 'renderdoc.dll') -Force -ErrorAction SilentlyContinue
Write-Host 'removed any stray renderdoc.dll from Bin\Win64'

foreach ($backup in @("$ConfigPath.bak-before-streamline-off", "$ConfigPath.bak-2026-11-15-renderdoc")) {
    if (Test-Path $backup) {
        Copy-Item $backup $ConfigPath -Force
        Write-Host "restored engine.ini from $backup"
        break
    }
}

Get-ChildItem $bin -Filter 'Anno1800*' | Select-Object Name, Length
Select-String -Path $ConfigPath -Pattern 'DisableStreamlineSDK|LoadRenderDocDLL' | ForEach-Object { $_.Line.Trim() }
