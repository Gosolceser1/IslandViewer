# Render one frame for every shipped island and record what the viewer says about its water.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File water-surface-gate.ps1 [outDir]
#
# Input : all-islands-1800.csv (301 islands, all 9 regions)
# Output: <outDir>\water-surface-gate.csv, one .png and one .log per island
#
# The gate for the water surface pass: it proves every island still loads and draws with the pass
# enabled, that each one reports the pass, and it records the file hash so two runs of the same
# scene time can be compared. It does not prove the water matches the game.
param([string]$OutDir = "$env:TEMP\opencode\water-surface-gate")
$ErrorActionPreference = 'Continue'
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$viewer = "C:\Users\vadim\Desktop\IslandEditor-Old\src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll"
$csv = "C:\Users\vadim\Desktop\IslandEditor-Old\docs\anno1800\water\data\all-islands-1800.csv"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$report = Join-Path $OutDir "water-surface-gate.csv"
"stem,region,exit,pngBytes,md5,pass,splines,grids,omissions" | Set-Content $report -Encoding utf8
$rows = Import-Csv $csv
$n = 0
foreach ($row in $rows) {
    $n++
    $png = Join-Path $OutDir ($row.stem + ".png")
    $log = Join-Path $OutDir ($row.stem + ".log")
    dotnet $viewer $game $row.stem --size 320x180 --scene-time 100 --no-props --no-event-log --screenshot $png *> $log
    $code = $LASTEXITCODE
    $bytes = if (Test-Path $png) { (Get-Item $png).Length } else { 0 }
    $md5 = if (Test-Path $png) { (Get-FileHash $png -Algorithm MD5).Hash } else { "" }
    $pass = [bool](Select-String -Path $log -Pattern "water    pass:" -Quiet -EA 0)
    $splines = (Select-String -Path $log -Pattern "water    splines:" -EA 0 | Select-Object -First 1).Line
    $grids = (Select-String -Path $log -Pattern "water    grids:" -EA 0 | Select-Object -First 1).Line
    $om = (Select-String -Path $log -Pattern "report   " -EA 0 | Select-Object -First 1).Line
    $clean = { param($t) if ($t) { ($t -replace '^.*?(water    [a-z]+:)', '$1').Trim() } else { "" } }
    $sp = & $clean $splines
    $gr = & $clean $grids
    $omc = if ($om) { ($om -replace '^.*?report\s+', '').Trim() } else { "" }
    ('"{0}","{1}",{2},{3},"{4}",{5},"{6}","{7}","{8}"' -f $row.stem, $row.region, $code, $bytes, $md5, $pass.ToString().ToLower(), $sp, $gr, $omc) | Add-Content $report -Encoding utf8
    if ($n % 10 -eq 0) { "progress $n/$($rows.Count)" | Out-File -Encoding utf8 (Join-Path $OutDir "progress.txt") }
}
"progress $($rows.Count)/$($rows.Count) DONE" | Out-File -Encoding utf8 (Join-Path $OutDir "progress.txt")
$res = Import-Csv $report
"TOTAL=$($res.Count) FAILED=$(($res | Where-Object { $_.exit -ne '0' -or [int]$_.pngBytes -le 0 }).Count) PASS_PASS=$((($res | Where-Object { $_.pass -eq 'true' })).Count) NOWATER=$((($res | Where-Object { $_.pass -ne 'true' })).Count)" |
    Out-File -Encoding utf8 (Join-Path $OutDir "result.txt")
Get-Content (Join-Path $OutDir "result.txt")
