param(
	[string]$Island = "colony03_a01_01",
	[string]$Size = "1280x720",
	[int]$Warmup = 130,
	[string]$Tag = "baseline",
	[string]$Extra = "",
	[int]$Bench = 0
)
$ErrorActionPreference = "Stop"
$tmp = $env:TEMP
$replay = Join-Path $tmp "gpu-replay.lock"
if (Test-Path $replay) { throw "gpu-replay.lock is held: $((Get-Content $replay -Raw))" }
$slot = $null
foreach ($n in 1..3) {
	$candidate = Join-Path $tmp "gpu-viewer-slot-$n.lock"
	try {
		$fs = [System.IO.File]::Open($candidate, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
		$json = @{ owner = "lead"; pid = $PID; started = (Get-Date).ToString("o"); what = "$Tag $Island $Size" } | ConvertTo-Json -Compress
		$bytes = [System.Text.Encoding]::UTF8.GetBytes($json)
		$fs.Write($bytes, 0, $bytes.Length)
		$fs.Dispose()
		$slot = $candidate
		break
	} catch [System.IO.IOException] {
		continue
	}
}
if (-not $slot) { throw "all three gpu-viewer-slot locks are held" }
try {
	$free = (nvidia-smi --query-gpu=memory.free --format=csv,noheader,nounits) -replace '[^\d]', ''
	Write-Host "viewer slot $slot; free VRAM $free MiB"
	if ([int]$free -lt 8192) { throw "less than 8 GiB free VRAM ($free MiB): wait" }
	$out = Join-Path $tmp "perf-$Tag.log"
	$png = Join-Path $tmp "perf-$Tag.png"
	$arguments = @("src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.dll", "--game", "1800", $Island,
		"--screenshot", $png, "--size", $Size, "--warmup", "$Warmup")
	if ($Extra.Length -gt 0) { $arguments += $Extra.Split(" ", [System.StringSplitOptions]::RemoveEmptyEntries) }
	if ($Bench -gt 0) { $env:ISLAND_FRAME_BENCH = "$Bench" } else { Remove-Item Env:ISLAND_FRAME_BENCH -ErrorAction SilentlyContinue }
	$sw = [System.Diagnostics.Stopwatch]::StartNew()
	& dotnet @arguments 2>&1 | Tee-Object -FilePath $out | Out-Null
	$code = $LASTEXITCODE
	$sw.Stop()
	Write-Host "exit $code in $([math]::Round($sw.Elapsed.TotalSeconds,1)) s; log $out"
	Select-String -Path $out -Pattern 'frame    \d+ benchmark|frame    \d+ frame\(s\)' | Select-Object -Last 4 | ForEach-Object { $_.Line }
	exit $code
} finally {
	if ($slot) { Remove-Item $slot -ErrorAction SilentlyContinue }
}
