<#
  "Decode all": build the greppable corpus of Anno1800.exe so every later question is a search, not
  a JVM query.

    powershell -File tools\scripts\ghidra\re-corpus.ps1 [-Project ghproj_anim] [-Game 1800] [-What named|all]

  Writes (under the annore temp root, never the repository):
    corpus\named.c            every named function, decompiled, with `// ==== 0xADDR name` headers
    corpus\named.c.index.tsv  address, name, line
    corpus\renderer.c         the renderer subset, same format
    inventory\                sections, PE data directories, imports, every function with a stub flag,
                              named functions, raw-scanned ASCII/UTF-16 strings, tree.txt, explorer.html

  Then `ghidra.ps1 corpus <regex>` and `ghidra.ps1 find <term>` answer from the text.

  The project's listing has no analysis (213k 1-byte stubs), so this dump is what turns names plus
  on-demand decompilation into text. It is the expensive step (one JVM), so run it when no other
  Ghidra agent is active, and re-run it after any project change.
#>
param(
	[string]$Project = "ghproj_anim",
	[string]$Game = "1800",
	[string]$What = "named"
)

$ErrorActionPreference = "Stop"
$ghidra = Join-Path $PSScriptRoot "annore\ghidra.ps1"
if (-not (Test-Path $ghidra)) { throw "no tools\annore\ghidra.ps1" }

$root = "C:\Users\vadim\AppData\Local\Temp\opencode\annore"
$corpus = Join-Path $root "corpus"
New-Item -ItemType Directory -Force -Path $corpus | Out-Null

Write-Host "inventory ($Project, $Game)..."
& $ghidra --project $Project --game $Game inventory 2>&1 | Select-Object -Last 4

Write-Host "corpus $What ($Project, $Game)..."
& $ghidra --project $Project --game $Game corpus $What 2>&1 | Select-Object -Last 6

Get-ChildItem $corpus -File | Select-Object Name, @{n='MB';e={[int]($_.Length/1MB)}}, LastWriteTime | Format-Table -AutoSize
Write-Host "next: ghidra.ps1 corpus <regex>   |   ghidra.ps1 find <term>"
