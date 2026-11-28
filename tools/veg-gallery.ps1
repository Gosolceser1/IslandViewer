# Renders the vegetation gallery: one frame per region, framed on the vegetation prop that region
# places most often, plus the --debug-veg stage series for the moderate fir.
#
# The camera rule is a *viewer diagnostic rule*: target = the model's first shipped placement +8 WS,
# distance 55 WS, pitch 38 degrees. It is not a game value; it exists so two runs frame the same tree.
param(
	[string]$Game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800",
	[string]$Viewer = "$env:TEMP\opencode\wbuild-veg\IslandViewer.dll",
	[string]$Out = "work\veg-diagnostics"
)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $Out | Out-Null

# region, island, prop, sampleX, sampleY, sampleZ  (from veg-inventory.csv, the row with the most
# Plant instances in that region)
$regions = @(
	@("data", "moderate_l_01_river_01", "tree_fir_03_var1", 229.7696, 1.195053, 79.84769),
	@("dlc01", "moderate_c_01", "tree_moderate_02_var0", 79.16396, 8.799877, 24.24707),
	@("dlc03", "colony03_a01_04", "tree_fir_snow_06", 188.2775, 0.941423, 119.2263),
	@("dlc06", "colony02_m_04", "underwater_plant_02", 239.3807, 3.0, 36.11408),
	@("dlc12", "colony01_c_01", "bush_jungle_03_medium_mountain", 766.4702, 2.504557, 23.38523),
	@("eoy21", "ggj_l_01", "bush_jungle_03_medium_mountain", 239.3151, 8.5215, 44.18772),
	@("scenario02", "scenario02_l_01", "bush_dry_small_02", 135.1559, 1.172165, 62.79473),
	@("scenario03", "scenario03_l_04", "bush_jungle_03_medium_mountain", 62.61458, 0.486807, 22.78354),
	@("scenario04", "hub_island_01", "underwater_plant_02", 110.8906, 3.0, 17.80954)
)
foreach ($r in $regions) {
	$name = $r[0]
	$island = $r[1]
	$file = Join-Path $Out "region-$name.png"
	$target = "{0},{1},{2}" -f $r[3], ($r[4] + 8), $r[5]
	& dotnet $Viewer $Game $island --screenshot $file --size 480x270 --scene-time 1 --target $target --distance 55 --pitch 38 --no-event-log *> (Join-Path $Out "region-$name.log")
	if ($LASTEXITCODE -ne 0) { Write-Host "FAIL  exit $LASTEXITCODE for $file (exit 4 = DX12 UNAVAILABLE, no screenshot)"; $script:failed++ }
	if (-not (Test-Path $file)) { Write-Output "FAILED $name" }
	else { Write-Output ("{0,-11} {1,-26} {2}" -f $name, $island, $file) }
}

# The stage series: the same tree, one image per --debug-veg mode. These draw the Plant on the
# viewer's prop shader (the shipped .fxo has no diagnostic branch); the log says so per run.
$modes = @("full", "unlit", "diffuse", "material", "no-tint", "ambient", "direct", "no-emissive")
foreach ($mode in $modes) {
	$file = Join-Path $Out "stage-fir-$mode.png"
	& dotnet $Viewer $Game moderate_l_01_river_01 --screenshot $file --size 480x270 --scene-time 1 --target "229.7696,9.195053,79.84769" --distance 55 --pitch 38 --debug-veg $mode --no-event-log *> (Join-Path $Out "stage-fir-$mode.log")
	if ($LASTEXITCODE -ne 0) { Write-Host "FAIL  exit $LASTEXITCODE for $file (exit 4 = DX12 UNAVAILABLE, no screenshot)"; $script:failed++ }
	if (-not (Test-Path $file)) { Write-Output "FAILED stage $mode" } else { Write-Output "stage $mode" }
}
