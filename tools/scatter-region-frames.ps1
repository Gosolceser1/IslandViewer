# One frame per region with the camera the cloud-shadow A/B used, so the frame can be compared
# against the stored work\veg-diagnostics\cloud-<region>-after.png pixel for pixel.
#
# The scatter/colour work adds log lines only (no shader, pass, geometry or camera change), so the
# "after" hashes must equal the stored "before" frames.
param(
	[string]$Game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800",
	[string]$Viewer = "$env:TEMP\opencode\wbuild-scatter\bin\Debug\net10.0-windows\IslandViewer.dll",
	[string]$Out = "$env:TEMP\opencode\scatter-data\regions"
)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$regions = @(
	@("data", "moderate_l_01_river_01", 229.7696, 1.195053, 79.84769),
	@("dlc01", "moderate_c_01", 79.16396, 8.799877, 24.24707),
	@("dlc03", "colony03_a01_04", 188.2775, 0.941423, 119.2263),
	@("dlc06", "colony02_m_04", 239.3807, 3.0, 36.11408),
	@("dlc12", "colony01_c_01", 766.4702, 2.504557, 23.38523),
	@("eoy21", "ggj_l_01", 239.3151, 8.5215, 44.18772),
	@("scenario02", "scenario02_l_01", 135.1559, 1.172165, 62.79473),
	@("scenario03", "scenario03_l_04", 62.61458, 0.486807, 22.78354),
	@("scenario04", "hub_island_01", 110.8906, 3.0, 17.80954)
)
foreach ($r in $regions) {
	$name = $r[0]
	$target = "{0},{1},{2}" -f $r[2], ($r[3] + 8), $r[4]
	$file = Join-Path $Out "scatter-$name.png"
	& dotnet $Viewer $Game $r[1] --screenshot $file --size 320x180 --scene-time 1 --target $target --distance 55 --pitch 38 --no-event-log *> (Join-Path $Out "scatter-$name.log")
	if ($LASTEXITCODE -ne 0) { Write-Host "FAIL  exit $LASTEXITCODE for $file (exit 4 = DX12 UNAVAILABLE, no screenshot)"; $script:failed++ }
	if (-not (Test-Path $file)) { Write-Output "FAILED $name" } else { Write-Output ("{0,-11} {1}" -f $name, $r[1]) }
}
