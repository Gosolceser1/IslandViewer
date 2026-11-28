<#
  All-island render gate (AGENTS.md "Render smoke"): one headless frame per shipped island, one CSV
  row each, resumable.

    powershell -File tools\render-gate.ps1 -Game "<game>" -Build "<dir with IslandViewer.dll>" `
               -Out "%TEMP%\opencode\render-gate" [-Width 160 -Height 90] [-Extra "--quality","Low"]

  Columns: stem, region, exit, pngBytes, md5, dx12, firstFail, note

  dx12 is false when the frame came from the software rasterizer ("DX12 UNAVAILABLE" in the log), and such a row
  is counted as failed even when exit is 0. The viewer itself now exits 4 and writes no PNG in that case.
#>
param(
	[string]$Game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800",
	[string]$Build = "",
	[string]$Out = "",
	[int]$Width = 160,
	[int]$Height = 90,
	[string[]]$Extra = @()
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (-not $Build) { $Build = Join-Path $root "src\IslandEditor.Viewer\bin\Debug\net10.0-windows" }
if (-not $Out) { $Out = Join-Path $env:TEMP "opencode\render-gate" }
$exe = Join-Path $Build "IslandViewer.dll"
if (-not (Test-Path $exe)) { throw "no IslandViewer.dll in $Build" }
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$csv = Join-Path $Out "report.csv"

# The island list comes from the viewer's own reader; only lines carrying an .a7minfo path are used, so
# a log line can never be mistaken for an island.
$listPath = Join-Path $Out "islands.txt"
& dotnet $exe --list-islands $Game > $listPath 2>&1
$rows = @()
foreach ($line in Get-Content $listPath) {
	if ($line -match '(data/\S+\.a7minfo)') {
		$path = $Matches[1]
		$stem = [System.IO.Path]::GetFileNameWithoutExtension($path)
		$region = if ($path -match '^data/([^/]+)/') { $Matches[1] } else { "data" }
		$rows += [pscustomobject]@{ stem = $stem; region = $region; path = $path }
	}
}
# The _benchmark fixture is not a session island but it is part of the population (AGENTS.md gate 1).
if (-not ($rows | Where-Object { $_.path -match '_benchmark' })) {
	$rows += [pscustomobject]@{ stem = "benchmark_island"; region = "data"; path = "data/sessions/_benchmark" }
}
Write-Host "islands: $($rows.Count)  build: $Build  out: $Out  size: ${Width}x${Height}"

$done = @{}
if (Test-Path $csv) {
	Import-Csv $csv | ForEach-Object { $done[$_.stem] = $true }
	Write-Host "resuming: $($done.Count) already done"
} else {
	"stem,region,exit,pngBytes,md5,dx12,firstFail,note" | Set-Content $csv
}

$fail = 0
$n = 0
foreach ($row in $rows) {
	$n++
	if ($done.ContainsKey($row.stem)) { continue }
	$png = Join-Path $Out ($row.stem + ".png")
	$log = Join-Path $Out ($row.stem + ".log")
	if (Test-Path $png) { Remove-Item $png -Force }
	$argsList = @($exe, $Game, $row.stem, "--size", "${Width}x${Height}", "--no-event-log", "--screenshot", $png) + $Extra
	$null = & dotnet @argsList *> $log
	$exit = $LASTEXITCODE
	$text = Get-Content $log -Raw -EA 0
	$dx12 = -not ($text -match "DX12 UNAVAILABLE")
	$firstFail = ""
	# Case-sensitive, and a failed-invariant count must be nonzero: -match ignores case, so "FAIL"
	# matched the routine "... 0 failed - no failures", and "failed invariant" matched the report's
	# "0 failed invariant(s)"; both flagged every island (2026-11-24).
	foreach ($line in Get-Content $log -EA 0) {
		if ($line -cmatch "\bFAIL\b|Exception|DX12 UNAVAILABLE|\b[1-9][0-9]* failed invariant") { $firstFail = $line.Trim(); break }
	}
	$bytes = 0
	$md5 = ""
	if (Test-Path $png) {
		$bytes = (Get-Item $png).Length
		$md5 = (Get-FileHash $png -Algorithm MD5).Hash
	}
	$note = ""
	if ($exit -ne 0) { $fail++; $note = "exit $exit" }
	# A run without a DX12 device is a FAIL whatever its exit code (an older build exited 0 and still
	# wrote a software-rasterized PNG after an E_INVALIDARG pipeline failure).
	if (-not $dx12) { if ($exit -eq 0) { $fail++ }; $note = ($note + " FAIL dx12-unavailable").Trim() }
	('"{0}","{1}",{2},{3},"{4}",{5},"{6}","{7}"' -f `
		$row.stem, $row.region, $exit, $bytes, $md5, $dx12.ToString().ToLower(), ($firstFail -replace '"', "'"), $note) |
		Add-Content $csv
	Write-Host ("[{0}/{1}] {2} exit={3} png={4} dx12={5}" -f $n, $rows.Count, $row.stem, $exit, $bytes, $dx12)
}
Write-Host "done: $($rows.Count) tried, $fail failed  -> $csv"
