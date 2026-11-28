# Per-region before/after frames for the cloud-shadow fix.
#
# "before" is the same binary with ISLAND_CLOUD_SHADOW_OFF=1, which zeroes the cbShadow
# cCloudShadows/cInvertCloudShadows block - exactly the state the viewer was in before the ambient
# document's <CloudShadowParams> were read. "after" is the shipped-data value. The rest of the frame
# (terrain, water, sky, shadow map) is identical, so the diff is the vegetation lighting only.
param(
	[string]$Game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800",
	[string]$Viewer = "$env:TEMP\opencode\wbuild-veg\IslandViewer.dll",
	[string]$Out = "work\veg-diagnostics"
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
	foreach ($mode in @("before", "after")) {
		if ($mode -eq "before") { $env:ISLAND_CLOUD_SHADOW_OFF = "1" } else { Remove-Item Env:\ISLAND_CLOUD_SHADOW_OFF -ErrorAction SilentlyContinue }
		$file = Join-Path $Out "cloud-$name-$mode.png"
		& dotnet $Viewer $Game $r[1] --screenshot $file --size 320x180 --scene-time 1 --target $target --distance 55 --pitch 38 --no-event-log *> (Join-Path $Out "cloud-$name-$mode.log")
		if ($LASTEXITCODE -ne 0) { Write-Host "FAIL  exit $LASTEXITCODE for $file (exit 4 = DX12 UNAVAILABLE, no screenshot)"; $script:failed++ }
		if (-not (Test-Path $file)) { Write-Output "FAILED $name $mode" }
	}
	Write-Output ("{0,-11} {1}" -f $name, $r[1])
}
Remove-Item Env:\ISLAND_CLOUD_SHADOW_OFF -ErrorAction SilentlyContinue
