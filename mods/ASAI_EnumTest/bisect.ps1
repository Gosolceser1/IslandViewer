$ErrorActionPreference = "Stop"
$repo = "C:\Users\vadim\Desktop\IslandEditor-Old\mods\ASAI_EnumTest"
$mods = "$env:USERPROFILE\OneDrive\Documents\Anno 1800\mods"
$log = "$env:USERPROFILE\OneDrive\Documents\Anno 1800\log\mod-loader.log"
$crash = "$env:TEMP\asai_crash_trace.log"
$report = "$env:TEMP\enum_bisect.txt"
Remove-Item $report -Force -ErrorAction SilentlyContinue

$variants = @{
  "A_ParticipantID" = @'
<ModOps>
  <ModOp Type="replace" GUID="2001000001" Path="/Values/Profile/ParticipantID">
    <ParticipantID>Mod65534</ParticipantID>
  </ModOp>
</ModOps>
'@
  "B_UniqueType" = @'
<ModOps>
  <ModOp Type="replace" GUID="1010489" Path="/Values/BuildingUnique/Uniques/Item[UniqueType='Monument01']/UniqueType">
    <UniqueType>Mod32749</UniqueType>
  </ModOp>
</ModOps>
'@
  "C_SocketScope" = @'
<ModOps>
  <ModOp Type="replace" GUID="100415" Path="/Values/ItemContainer/SocketScopeRadiusOverlapCategory">
    <SocketScopeRadiusOverlapCategory>Mod32762</SocketScopeRadiusOverlapCategory>
  </ModOp>
</ModOps>
'@
  "D_FreeAreaType" = @'
<ModOps>
  <ModOp Type="replace" GUID="1010558" Path="/Values/FreeAreaProductivity/FreeAreaType">
    <FreeAreaType>Mod10</FreeAreaType>
  </ModOp>
</ModOps>
'@
}

foreach ($name in @("A_ParticipantID", "B_UniqueType", "C_SocketScope", "D_FreeAreaType")) {
  Get-Process Anno1800 -ErrorAction SilentlyContinue | Stop-Process -Force
  Start-Sleep -Seconds 3
  Remove-Item "$mods\ASAI_EnumTest" -Recurse -Force -ErrorAction SilentlyContinue
  Set-Content "$repo\data\config\export\main\asset\assets.xml" -Value $variants[$name] -Encoding utf8
  Copy-Item $repo "$mods\ASAI_EnumTest" -Recurse -Force
  Remove-Item $crash -Force -ErrorAction SilentlyContinue
  $start = Get-Date
  Start-Process "steam://rungameid/916440"
  Start-Sleep -Seconds 55
  $proc = Get-Process Anno1800 -ErrorAction SilentlyContinue
  $av = if (Test-Path $crash) { (Select-String -Path $crash -Pattern "code c0000005" -SimpleMatch).Count } else { 0 }
  $loader = (Get-Content $log -Tail 4) -join " | "
  $line = "$name alive=$([bool]$proc) av=$av loader=$loader"
  Add-Content $report $line
  Write-Host $line
  Get-Process Anno1800 -ErrorAction SilentlyContinue | Stop-Process -Force
  Start-Sleep -Seconds 2
}
Remove-Item "$mods\ASAI_EnumTest" -Recurse -Force -ErrorAction SilentlyContinue
Get-Content $report
