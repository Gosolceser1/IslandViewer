param(
	[string]$Island = "colony03_a01_01",
	[string]$Size = "3840x2160",
	[int]$Warmup = 120,
	[int]$Bench = 300,
	[double]$MinFps = 100,
	[string]$Quality = "UltraHigh",
	[string]$Tag = "gate"
)
# The 4K/Ultra frame-rate gate: one live-clock frame benchmark (ISLAND_FRAME_BENCH), then PASS/FAIL
# against -MinFps. Exits 1 when the mean frame rate is below the target, so it can gate a change.
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$log = Join-Path $env:TEMP "perf-$Tag.log"
& pwsh -NoProfile -File (Join-Path $PSScriptRoot "perf-run.ps1") -Island $Island -Size $Size -Warmup $Warmup -Bench $Bench -Tag $Tag -Extra "--quality $Quality" | Out-Host
if (-not (Test-Path $log)) { Write-Host "FAIL: no log at $log"; exit 1 }
$capped = Select-String -Path $log -Pattern '^viewer-tool frame\.cap|^frame-cap (?!off\b)' | Select-Object -First 1
if ($capped) { Write-Host "FAIL: a frame-rate cap was active - $($capped.Line.Trim())"; exit 2 }
$line = Select-String -Path $log -Pattern 'frame\s+\d+ benchmark frame\(s\): .* at ([0-9.]+) fps' | Select-Object -Last 1
if (-not $line) { Write-Host "FAIL: the log carries no benchmark frame line"; exit 1 }
$fps = [double]$line.Matches[0].Groups[1].Value
$state = if ($fps -ge $MinFps) { "PASS" } else { "FAIL" }
Write-Host "$state  $Island ${Size} $Quality : $fps fps (target $MinFps)  log $log"
if ($fps -lt $MinFps) { exit 1 }
