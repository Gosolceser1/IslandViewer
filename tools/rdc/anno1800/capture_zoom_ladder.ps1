#Requires -Version 7
<#
.SYNOPSIS
    Anno 1800: drive the game camera with ordinary input and take one RenderDoc capture per zoom step.

.DESCRIPTION
    Input only (mouse wheel, WASD/QE keys) through user32 SendInput into the focused game window.
    It never reads or writes game memory (AGENTS.md: runtime checks are read-only).

    Start with the camera centred on what you want (a coast, a waterfall, open sea). The script
    zooms fully in, captures, then zooms out in -StepTicks wheel ticks per step and captures each
    step, -Steps times. Optional -Pan ("W","A","S","D") and -Rotate ("Q","E") moves are applied
    before the ladder, each held for -HoldMs.

.EXAMPLE
    pwsh -File tools\rdc\anno1800\capture_zoom_ladder.ps1 -Label moderate_coast -Steps 3 -StepTicks 6
#>
param(
    [Parameter(Mandatory = $true)][string]$Label,
    [int]$Steps = 3,
    [int]$StepTicks = 6,
    [int]$ZoomInTicks = 40,
    [string[]]$Pan = @(),
    [string[]]$Rotate = @(),
    [int]$HoldMs = 400,
    [int]$SettleMs = 1500,
    # Resume a ladder: skip the zoom-in and the captures before this step.
    [int]$StartStep = 0
)

$ErrorActionPreference = 'Stop'
Add-Type -Namespace Native -Name Input -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, int data, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr hwnd, out RECT rect);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(System.IntPtr hwnd);
public struct RECT { public int Left, Top, Right, Bottom; }
'@

$game = Get-Process Anno1800.real -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $game) { throw 'Anno1800.real.exe with a window is not running (start launch_capture_session.ps1 first)' }
[Native.Input]::SetForegroundWindow($game.MainWindowHandle) | Out-Null
$rect = New-Object Native.Input+RECT
[Native.Input]::GetWindowRect($game.MainWindowHandle, [ref]$rect) | Out-Null
$cx = [int](($rect.Left + $rect.Right) / 2); $cy = [int](($rect.Top + $rect.Bottom) / 2)
Start-Sleep -Milliseconds 500

function Wheel([int]$ticks) {
    [Native.Input]::SetCursorPos($cx, $cy) | Out-Null
    $delta = if ($ticks -gt 0) { 120 } else { -120 }
    for ($i = 0; $i -lt [math]::Abs($ticks); $i++) {
        [Native.Input]::mouse_event(0x0800, 0, 0, $delta, [UIntPtr]::Zero)   # MOUSEEVENTF_WHEEL
        Start-Sleep -Milliseconds 60
    }
    Start-Sleep -Milliseconds $SettleMs
}
function Hold([string]$key) {
    $vk = [byte][char]$key.ToUpperInvariant()
    [Native.Input]::keybd_event($vk, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds $HoldMs
    [Native.Input]::keybd_event($vk, 0, 2, [UIntPtr]::Zero)                  # KEYEVENTF_KEYUP
    Start-Sleep -Milliseconds 300
}

foreach ($k in $Pan) { Hold $k }
foreach ($k in $Rotate) { Hold $k }

if ($StartStep -eq 0) {
    Wheel $ZoomInTicks
    & (Join-Path $PSScriptRoot 'capture_now.ps1') -Label "${Label}_z0"
}
for ($s = [math]::Max(1, $StartStep); $s -le $Steps; $s++) {
    [Native.Input]::SetForegroundWindow($game.MainWindowHandle) | Out-Null
    Wheel (-$StepTicks)
    & (Join-Path $PSScriptRoot 'capture_now.ps1') -Label "${Label}_z$s"
}
