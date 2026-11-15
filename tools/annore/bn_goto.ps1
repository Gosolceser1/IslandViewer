<#
.SYNOPSIS
    Move the Binary Ninja GUI to an address (visible channel).

.DESCRIPTION
    Clicks into the disassembly pane first, because keystrokes sent while the Symbols sidebar has
    focus land in its search box (observed: "g:0x1404b6f30" typed into the filter). Then sends
    g, the address, ENTER.

    Used by tools/annore/bn_sync.py, which pairs every background MCP read with this navigation.

.PARAMETER Address
    Virtual address, hex string, e.g. 0x1403afb30.

.NOTES
    Fire-and-forget: this script cannot confirm the view moved. The caller must state what was sent,
    never that the GUI is "showing" the address.
#>
param(
    [Parameter(Mandatory = $true)][string]$Address,
    [switch]$Xrefs
)

$code = @'
using System;
using System.Runtime.InteropServices;
public class BnWin {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, IntPtr e);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  public static string Title(IntPtr h) { var sb = new System.Text.StringBuilder(512); GetWindowText(h, sb, 512); return sb.ToString(); }
}
'@
Add-Type -TypeDefinition $code -ErrorAction SilentlyContinue

$proc = Get-Process -Name "binaryninja" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { Write-Error "Binary Ninja is not running"; exit 1 }

$null = [BnWin]::SetForegroundWindow($proc.MainWindowHandle)
Start-Sleep -Milliseconds 600
if ([BnWin]::Title([BnWin]::GetForegroundWindow()) -notmatch "Binary Ninja") {
    Write-Error "foreground is not Binary Ninja; refusing to send keystrokes"
    exit 2
}

$r = New-Object BnWin+RECT
$null = [BnWin]::GetWindowRect($proc.MainWindowHandle, [ref]$r)
$w = $r.Right - $r.Left
$h = $r.Bottom - $r.Top
$x = $r.Left + [int]($w * 0.65)
$y = $r.Top + [int]($h * 0.45)
[BnWin]::SetCursorPos($x, $y) | Out-Null
Start-Sleep -Milliseconds 150
[BnWin]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
Start-Sleep -Milliseconds 60
[BnWin]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)
Start-Sleep -Milliseconds 350

$ws = New-Object -ComObject WScript.Shell
$ws.SendKeys("g")
Start-Sleep -Milliseconds 400
$ws.SendKeys($Address)
Start-Sleep -Milliseconds 400
$ws.SendKeys("{ENTER}")

if ($Xrefs) {
    # `x` focuses the cross-reference pane for the current selection, so the references to this
    # address are on screen (docs.binary.ninja/guide/index.html, default hotkeys).
    Start-Sleep -Milliseconds 500
    $ws.SendKeys("x")
    Write-Output "gui: g $Address ENTER, then x (cross references)"
} else {
    Write-Output "gui: g $Address ENTER (after clicking the disassembly pane)"
}
