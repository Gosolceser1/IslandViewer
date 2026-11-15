# Relaunch Binary Ninja with QT_ACCESSIBILITY=1 so Qt publishes its widget tree to UI Automation.
# Without it, Windows-MCP's Snapshot returns an empty tree for Binary Ninja and the agent cannot read
# panes such as Pinned Cross References as text.
$ErrorActionPreference = "Stop"

# 1. ask Binary Ninja to quit (palette -> Quit -> Enter on the save prompt if one appears)
& powershell -NoProfile -ExecutionPolicy Bypass -File "C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore\bn_keys.ps1" -Keys "^p" | Out-Null
Start-Sleep -Seconds 1
& powershell -NoProfile -ExecutionPolicy Bypass -File "C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore\bn_keys.ps1" -Keys "Quit" | Out-Null
Start-Sleep -Seconds 1
& powershell -NoProfile -ExecutionPolicy Bypass -File "C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore\bn_keys.ps1" -Keys "{ENTER}" | Out-Null

# 2. wait for exit, answering a save prompt once
for ($i = 0; $i -lt 40; $i++) {
    Start-Sleep -Seconds 3
    if (-not (Get-Process binaryninja -ErrorAction SilentlyContinue)) { break }
    if ($i -eq 3) {
        & powershell -NoProfile -ExecutionPolicy Bypass -File "C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore\bn_keys.ps1" -Keys "{ENTER}" -NoGuard | Out-Null
    }
}
if (Get-Process binaryninja -ErrorAction SilentlyContinue) { "ABORT: still running"; exit 1 }
"binary ninja exited"

# 3. relaunch with accessibility enabled; the child inherits this process environment
$env:QT_ACCESSIBILITY = "1"
Start-Process -FilePath "C:\Users\Public\Desktop\Binary Ninja.lnk"
Start-Sleep -Seconds 25

$p = Get-Process binaryninja -ErrorAction SilentlyContinue
"relaunched: $(if ($p) { "pid $($p.Id)" } else { "NOT running" })"
$t = Test-NetConnection -ComputerName 127.0.0.1 -Port 24642 -WarningAction SilentlyContinue
"mcp port: $($t.TcpTestSucceeded)"
