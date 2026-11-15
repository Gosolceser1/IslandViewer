#Requires -Version 7
<#
.SYNOPSIS
    Start an Anno 117 session whose renderer is hooked by RenderDoc, ready for capture_now.ps1.

.DESCRIPTION
    Requires the shim from install-capture-shim.ps1 (Anno117.real.exe exists, Anno117.exe is the
    shim). Closes any running game, ensures Ubisoft Connect is up, starts the game through Steam,
    and waits until the game process exists with renderdoc.dll loaded.

.PARAMETER SteamAppId
    Anno 117 is Steam app 3274580.

.PARAMETER TimeoutSeconds
    How long to wait for the hooked game process.
#>
param(
    [string]$SteamAppId = '3274580',
    [int]$TimeoutSeconds = 180,
    [string]$GameRoot = 'C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana'
)

$ErrorActionPreference = 'Stop'
$bin = Join-Path $GameRoot 'Bin\Win64'
if (-not (Test-Path (Join-Path $bin 'Anno117.real.exe'))) {
    throw 'Anno117.real.exe not found: run install-capture-shim.ps1 first'
}

Get-Process Anno117,Anno117.real -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

if (-not (Get-Process upc -ErrorAction SilentlyContinue)) {
    Start-Process 'C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\upc.exe'
    Start-Sleep -Seconds 20
}

Start-Process "steam://rungameid/$SteamAppId"
"launch requested; waiting for Anno117.real.exe with renderdoc.dll"

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 2
    $game = Get-Process Anno117.real -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $game) { continue }
    $modules = $game.Modules | Where-Object { $_.ModuleName -eq 'renderdoc.dll' }
    if ($modules) {
        "capture session ready: pid $($game.Id); renderdoc.dll loaded"
        return
    }
}
throw "Anno117.real.exe did not come up with renderdoc.dll within $TimeoutSeconds s (see shim.log and %TEMP%\RenderDoc)"
