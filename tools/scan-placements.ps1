# Runs the all-island placement scan in this terminal and waits for it (IslandViewer is a WinExe, so
# PowerShell would otherwise return to the prompt at once). One process, no windows.
# Usage: .\tools\scan-placements.ps1 [name filter] [exclude filter] [-Game <install folder>]
# -Game sets ANNO_GAME_DIR and ANNO1800_DIR for the child process, so the same script scans either
# install; without it the viewer resolves the game itself.
param([string]$Filter = '', [string]$Exclude = '', [string]$Game = '')
$exe = Join-Path $PSScriptRoot '..\src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.exe'
if ($Game) {
    $env:ANNO_GAME_DIR = $Game
    $env:ANNO1800_DIR = $Game
}
& $exe --scan-placements $Filter $Exclude | ForEach-Object { $_ }
"report: $env:TEMP\opencode\placements-scan\report.md"
