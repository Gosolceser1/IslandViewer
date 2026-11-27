#Requires -Version 7
<#
.SYNOPSIS
    Capture one RenderDoc frame from the running Anno 117 capture session.

.DESCRIPTION
    Sends RenderDoc's F12 capture key to the game window (the capture is the next presented
    frame), waits for the .rdc to be written, renames it to <Label>_frameNNN.rdc and appends a
    JSON line to captures-index.jsonl. Nothing here injects the game; the shim installed by
    install-capture-shim.ps1 already launched it under RenderDoc.

.PARAMETER Label
    Name for the capture, e.g. "island_celtic_large_ocean". Keep it filesystem-safe.

.PARAMETER WaitSeconds
    How long to wait for the .rdc file after F12.

.PARAMETER CaptureDirectory
    Folder the shim configured as the RenderDoc capture template.
#>
param(
    [Parameter(Mandatory = $true)][string]$Label,
    [int]$WaitSeconds = 180,
    [string]$CaptureDirectory = 'C:\Users\vadim\Desktop\IslandEditor-Old-data\anno117-water-captures'
)

$ErrorActionPreference = 'Stop'
$pattern = 'anno117_water_frame*.rdc'
$game = Get-Process Anno117.real -ErrorAction SilentlyContinue |
    Where-Object { $_.MainWindowTitle -ne '' } |
    Select-Object -First 1
if (-not $game) {
    $game = Get-Process Anno117.real -ErrorAction SilentlyContinue | Select-Object -First 1
}
if (-not $game) { throw 'Anno 117 is not running under RenderDoc (Anno117.real.exe not found)' }

$before = @(Get-ChildItem $CaptureDirectory -File -Filter $pattern -ErrorAction SilentlyContinue |
    ForEach-Object { $_.FullName })
$start = Get-Date

$shell = New-Object -ComObject WScript.Shell
if (-not $shell.AppActivate($game.Id)) { throw "could not focus game window (pid $($game.Id))" }
Start-Sleep -Milliseconds 700
$shell.SendKeys('{F12}')

$new = $null
$deadline = $start.AddSeconds($WaitSeconds)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 500
    $new = Get-ChildItem $CaptureDirectory -File -Filter $pattern -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $start.AddSeconds(-2) -and $before -notcontains $_.FullName } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($new) { Start-Sleep -Seconds 2; $new = Get-Item $new.FullName; break }
}
if (-not $new) { throw "no capture appeared within $WaitSeconds s (is the game presenting frames?)" }

$frame = if ($new.Name -match 'frame(\d+)') { $matches[1] } else { 'unknown' }
$target = Join-Path $CaptureDirectory ("{0}_frame{1}.rdc" -f $Label, $frame)
if (Test-Path $target) {
    $target = Join-Path $CaptureDirectory ("{0}_frame{1}_{2}.rdc" -f $Label, $frame, (Get-Date -Format 'HHmmss'))
}
# RenderDoc may still hold the file open for a large capture: retry until the writer lets go.
$moveDeadline = (Get-Date).AddSeconds($WaitSeconds)
while ($true) {
    try { Move-Item $new.FullName $target -ErrorAction Stop; break }
    catch [System.IO.IOException] { if ((Get-Date) -gt $moveDeadline) { throw }; Start-Sleep -Seconds 2 }
}

$record = [pscustomobject]@{
    label      = $Label
    frame      = $frame
    path       = $target
    bytes      = (Get-Item $target).Length
    capturedAt = (Get-Date).ToString('o')
}
$record | ConvertTo-Json -Compress | Add-Content (Join-Path $CaptureDirectory 'captures-index.jsonl')
"captured: $target ($([math]::Round($record.bytes / 1MB, 1)) MB)"
