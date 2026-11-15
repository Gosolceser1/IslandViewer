# Rewrite %APPDATA%\Binary Ninja\settings.json WITHOUT a byte-order mark.
#
# Measured failure: `Set-Content -Encoding UTF8` in Windows PowerShell 5.1 writes EF BB BF, and
# Binary Ninja refuses the whole file:
#   "Unable to parse json file ... Parse exception in JSON value: <Invalid value.> at offset (0)"
# The settings are then silently the defaults, and the next quit rewrites the file from those
# defaults, dropping every key that was in it.
#
# Usage: run only while Binary Ninja is NOT running (it rewrites the file on exit).
$ErrorActionPreference = "Stop"

$path = Join-Path $env:APPDATA "Binary Ninja\settings.json"
$json = @'
{
    "network.enableWARP": true,
    "ui.mcp.enabled": true,
    "ui.mcp.port": 24642,
    "ui.mcp.endpoint": "/mcp",
    "analysis.limits.stringSearch": 4194304
}
'@

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($path, $json, $utf8NoBom)

$bytes = [System.IO.File]::ReadAllBytes($path)
$head = ($bytes[0..2] | ForEach-Object { $_.ToString("X2") }) -join " "
"wrote $path"
"first bytes: $head   (must NOT be EF BB BF)"
"valid json: $((Get-Content $path -Raw | ConvertFrom-Json) -ne $null)"
Get-Content $path
