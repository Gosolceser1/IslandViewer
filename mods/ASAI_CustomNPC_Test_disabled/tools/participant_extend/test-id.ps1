# Switch the installed PoC to a test participant id, then launch with the
# participant-id extension injected.
#
#   test-id.ps1 -Id Mod21        # first id beyond the vanilla 20
#   test-id.ps1 -Id Mod65534     # maximum usable id
#   test-id.ps1 -Restore         # back to Mod1
#   test-id.ps1 -Id Mod500 -NoLaunch
#
# Close Anno 1800 before running: the mod assets are read at startup.

param(
    [string]$Id = "Mod169",
    [switch]$Restore,
    [switch]$NoLaunch
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$assets = Join-Path $env:USERPROFILE "OneDrive\Documents\Anno 1800\mods\ASAI_CustomNPC_Test\data\config\export\main\asset\assets.xml"
$backup = Join-Path $env:TEMP "asai_assets_baseline.xml"

if (-not (Test-Path $assets)) { throw "mod assets not found: $assets" }

if ($Restore) {
    if (-not (Test-Path $backup)) { throw "no baseline backup at $backup" }
    Copy-Item $backup $assets -Force
    Write-Host "restored baseline (Mod1)"
    exit 0
}

if ($Id -notmatch '^Mod(\d+)$') { throw "id must be ModN, e.g. Mod21" }
$n = [int]$Matches[1]
if ($n -lt 1 -or $n -gt 65534) { throw "N must be 1..65534 (65535 is the engine's none sentinel)" }
if ($n -ge 21 -and $n -le 168) { throw "Mod21..Mod168 are vanilla participant names; new mod ids are Mod169..Mod65534" }

if (-not (Test-Path $backup)) {
    Copy-Item $assets $backup -Force
    Write-Host "saved baseline to $backup"
}

$raw = Get-Content $assets -Raw
$new = $raw -replace '<ParticipantID>Mod\d+</ParticipantID>', "<ParticipantID>$Id</ParticipantID>"
$new = $new -replace '<Participant>Mod\d+</Participant>', "<Participant>$Id</Participant>"
$new = $new -replace '<ReputationParticipant>Mod\d+</ReputationParticipant>', "<ReputationParticipant>$Id</ReputationParticipant>"
Set-Content $assets $new -Encoding utf8 -NoNewline

$written = Select-String -Path $assets -Pattern "<ParticipantID>$Id</ParticipantID>"
if (-not $written) { throw "participant id was not written; check $assets" }
Write-Host "test id set to $Id in the installed mod"

if ($NoLaunch) { exit 0 }

if (Get-Process Anno1800 -ErrorAction SilentlyContinue) {
    Write-Warning "Anno1800 is running; close it first, then rerun this script so the new assets load."
    exit 1
}

& (Join-Path $here "run.ps1")
