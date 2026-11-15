# Render one frame per river island and record what the viewer says about its water.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File river-gate.ps1 [outDir]
#
# Input : river-islands-1800.csv (114 islands, all 9 regions)
# Output: <outDir>\water-river-gate.csv, one .png and one .log per island
#
# A frame is evidence that the island loads and draws with its water payload in hand; the log lines
# are evidence of what the viewer did with it. It is not a GPU capture (no capture tool can attach on
# this install) and it does not prove the water looks like the game.
param([string]$OutDir = "$env:TEMP\opencode\river-gate")
$ErrorActionPreference = 'Continue'
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$viewer = "C:\Users\vadim\Desktop\IslandEditor-Old\src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll"
$csv = "C:\Users\vadim\Desktop\IslandEditor-Old\docs\anno1800\water\data\river-islands-1800.csv"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$report = Join-Path $OutDir "water-river-gate.csv"
"stem,region,rivers,knots,exit,pngBytes,waterSplines,waterGrids,roWater,omissions" | Set-Content $report -Encoding utf8
$rows = Import-Csv $csv
$n = 0
foreach ($row in $rows) {
    $n++
    $png = Join-Path $OutDir ($row.stem + ".png")
    $log = Join-Path $OutDir ($row.stem + ".log")
    dotnet $viewer $game $row.stem --size 320x180 --scene-time 100 --no-props --no-event-log --screenshot $png *> $log
    $code = $LASTEXITCODE
    $bytes = if (Test-Path $png) { (Get-Item $png).Length } else { 0 }
    $splines = (Select-String -Path $log -Pattern "water    splines:" -EA 0 | Select-Object -First 1).Line
    $grids = (Select-String -Path $log -Pattern "water    grids:" -EA 0 | Select-Object -First 1).Line
    $roWater = [bool](Select-String -Path $log -Pattern "RO-WATER|RenderOmission  water" -Quiet -EA 0)
    $om = (Select-String -Path $log -Pattern "report   " -EA 0 | Select-Object -First 1).Line
    $clean = { param($t) if ($t) { ($t -replace '^.*?(water    [a-z]+:)', '$1').Trim() } else { "" } }
    $sp = & $clean $splines
    $gr = & $clean $grids
    $omc = if ($om) { ($om -replace '^.*?report\s+', '').Trim() } else { "" }
    ('"{0}","{1}",{2},{3},{4},{5},"{6}","{7}",{8},"{9}"' -f $row.stem, $row.region, $row.rivers, $row.knots, $code, $bytes, $sp, $gr, $roWater.ToString().ToLower(), $omc) | Add-Content $report -Encoding utf8
    if ($n % 10 -eq 0) { "progress $n/$($rows.Count)" | Out-File -Encoding utf8 (Join-Path $OutDir "progress.txt") }
}
"progress $($rows.Count)/$($rows.Count) DONE" | Out-File -Encoding utf8 (Join-Path $OutDir "progress.txt")
$res = Import-Csv $report
"TOTAL=$($res.Count) FAILED=$(($res | Where-Object { $_.exit -ne '0' -or [int]$_.pngBytes -le 0 }).Count) ROWATER=$(($res | Where-Object { $_.roWater -eq 'true' }).Count)" |
    Out-File -Encoding utf8 (Join-Path $OutDir "result.txt")
Get-Content (Join-Path $OutDir "result.txt")
