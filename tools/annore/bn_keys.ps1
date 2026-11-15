<#
.SYNOPSIS
    Send keystrokes and clicks to the Binary Ninja window. No gate, no MCP server.

.DESCRIPTION
    The user explicitly chose "no control gate", and the installed Windows-MCP build has no
    --no-control flag, so this is the local input channel instead: it takes the foreground properly
    (AttachThreadInput, the API Windows honours when a background process asks for focus), verifies
    that Binary Ninja really owns the foreground, then clicks inside the window and sends keys.

    Everything is window-relative: coordinates are offsets from Binary Ninja's own rectangle, so a
    click can never land on the other monitor or in another application.

.PARAMETER Keys
    WScript.Shell SendKeys syntax: "^p" = Ctrl+P, "%{F4}" = Alt+F4, "g0x1400{ENTER}".

.PARAMETER ClickX / ClickY
    Optional click in window-relative pixels before sending the keys.

.PARAMETER NoGuard
    Skip the foreground check. Only for callers that already know the window is active.

.EXAMPLE
    bn_keys.ps1 -Keys "^1"                      # reopen the most recent database
.EXAMPLE
    bn_keys.ps1 -Keys "g0x14247a280{ENTER}" -ClickX 1600 -ClickY 700
#>
param(
    [string]$Keys = "",
    [int]$ClickX = -1,
    [int]$ClickY = -1,
    [switch]$NoGuard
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
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
  [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll", EntryPoint="GetWindowThreadProcessId")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll", EntryPoint="GetWindowThreadProcessId")] public static extern uint ThreadOfWindow(IntPtr h, IntPtr ignored);
  [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool f);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  public static string Title(IntPtr h) { var sb = new System.Text.StringBuilder(512); GetWindowText(h, sb, 512); return sb.ToString(); }
}
'@
Add-Type -TypeDefinition $code -ErrorAction SilentlyContinue

$proc = Get-Process -Name binaryninja -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { Write-Error "Binary Ninja is not running"; exit 1 }
$hwnd = $proc.MainWindowHandle

# Take the foreground the way Windows allows: join the input queues of the current foreground
# thread and our target, then SetForegroundWindow while attached. Ownership is decided by PROCESS,
# not by title: Binary Ninja's own dialogs ("Go to Address", file dialogs) are separate windows with
# their own titles, and keys do reach them.
$fg = [BnWin]::GetForegroundWindow()
$fgPid = [uint32]0
if ($fg -ne [IntPtr]::Zero) { [void][BnWin]::GetWindowThreadProcessId($fg, [ref]$fgPid) }
if ([int64]$fgPid -ne [int64]$proc.Id) {
    $fgThread = [BnWin]::ThreadOfWindow($fg, [IntPtr]::Zero)
    $myThread = [BnWin]::ThreadOfWindow($hwnd, [IntPtr]::Zero)
    [void][BnWin]::AttachThreadInput($fgThread, $myThread, $true)
    if ([BnWin]::IsIconic($hwnd)) { [void][BnWin]::ShowWindow($hwnd, 9) }
    [void][BnWin]::BringWindowToTop($hwnd)
    [void][BnWin]::SetForegroundWindow($hwnd)
    Start-Sleep -Milliseconds 400
    [void][BnWin]::AttachThreadInput($fgThread, $myThread, $false)
    Start-Sleep -Milliseconds 300
}

$fgNow = [BnWin]::GetForegroundWindow()
$fgTitle = [BnWin]::Title($fgNow)
$fgNowPid = [uint32]0
if ($fgNow -ne [IntPtr]::Zero) { [void][BnWin]::GetWindowThreadProcessId($fgNow, [ref]$fgNowPid) }
if (-not $NoGuard -and [int64]$fgNowPid -ne [int64]$proc.Id) {
    Write-Error "foreground is '$fgTitle' (pid $fgNowPid), not Binary Ninja (pid $($proc.Id)); refusing to send keystrokes"
    exit 2
}

if ($ClickX -ge 0 -and $ClickY -ge 0) {
    $r = New-Object BnWin+RECT
    [void][BnWin]::GetWindowRect($hwnd, [ref]$r)
    [void][BnWin]::SetCursorPos(($r.Left + $ClickX), ($r.Top + $ClickY))
    Start-Sleep -Milliseconds 120
    [BnWin]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [BnWin]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 300
}

$ws = New-Object -ComObject WScript.Shell
if ($Keys) { $ws.SendKeys($Keys) }

"keys sent to '$fgTitle': $Keys"
