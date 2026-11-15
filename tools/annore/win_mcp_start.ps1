<#
.SYNOPSIS
    Start the Windows-MCP desktop server that gives the agent eyes and hands.

.DESCRIPTION
    Binary Ninja's own MCP (port 24642) cannot move the view; it has no navigate or focus tool.
    This server supplies Screenshot / Click / Type / Shortcut / App so the agent can act on the GUI
    and then look at the result.

    It is registered in opencode.jsonc as the remote MCP server "windows-mcp" at
    http://127.0.0.1:8001/mcp.

    Desktops: the user works on one screen and Binary Ninja runs on display 1. Screenshots capture
    that display by default (tools\annore\bn_visible.py).

.PARAMETER Port
    Port for the streamable HTTP endpoint. 8001 keeps it clear of Binary Ninja's 24642.

.NOTES
    The server refuses every tool that touches the desktop while the user is physically active
    (ControlStatus stays readable). Ten seconds of idle input hands control to the agent, which is
    the intended etiquette, not a bug. Do not raise it by disabling the gate.
#>
param([int]$Port = 8001)

$existing = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
if ($existing) {
    "windows-mcp already listening on port $Port (pid $($existing[0].OwningProcess))"
    exit 0
}

$exe = (Get-Command uvx -ErrorAction SilentlyContinue)
if (-not $exe) {
    Write-Error "uvx not found; install uv first (https://docs.astral.sh/uv/)"
    exit 1
}

Start-Process -FilePath $exe.Source `
    -ArgumentList "windows-mcp", "serve", "--transport", "streamable-http",
                  "--host", "127.0.0.1", "--port", "$Port" `
    -WindowStyle Hidden -Environment @{ ANONYMIZED_TELEMETRY = "false" } | Out-Null

for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Milliseconds 500
    $now = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
    if ($now) {
        "windows-mcp listening on http://127.0.0.1:$Port/mcp"
        exit 0
    }
}

Write-Error "windows-mcp did not start listening on port $Port within 15 s"
exit 2
