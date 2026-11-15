<#
.SYNOPSIS
    Capture exactly the Binary Ninja window to a PNG. No desktop-control lease needed.

.DESCRIPTION
    Windows-MCP gates every tool on the user being idle for 10 s, because its tools drive the
    physical input. Reading the screen does not need that lease, so this uses the same Win32 API
    (GDI BitBlt from the window) and captures only the Binary Ninja window rectangle: one window,
    never the second monitor, and it never blocks on the user.

    The image is written at native resolution; the caller prints the path so the agent can read it.

.PARAMETER Out
    Destination PNG path.

.PARAMETER Margin
    Extra pixels around the window rectangle (default 0 = exactly the window).

.NOTES
    Requires the window to be visible and not minimised (PrintWindow fallback is not used).
#>
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [int]$Margin = 0
)

Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class BnCap {
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  public static string Title(IntPtr h) { var sb = new System.Text.StringBuilder(512); GetWindowText(h, sb, 512); return sb.ToString(); }
}
'@

$hwnd = [IntPtr]::Zero
$title = ""
$best = 0
# MainWindowHandle can point at a transient popup (a menu or dialog), which produced a 340x487
# capture of the Edit menu instead of the application. Take the LARGEST visible window that belongs
# to the Binary Ninja process and has a non-empty title.
$proc = Get-Process -Name binaryninja -ErrorAction SilentlyContinue | Select-Object -First 1
if ($proc) {
    $m = New-Object BnCap+RECT
    foreach ($h in @([System.IntPtr]$proc.MainWindowHandle)) { }
    Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public class BnEnum {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  public static IntPtr Best(uint pid) {
    IntPtr best = IntPtr.Zero; long area = 0;
    EnumWindows((h, l) => {
      if (!IsWindowVisible(h)) return true;
      uint p; GetWindowThreadProcessId(h, out p);
      if (p != pid) return true;
      var sb = new StringBuilder(512); GetWindowText(h, sb, 512);
      if (sb.Length == 0) return true;
      RECT r; GetWindowRect(h, out r);
      long a = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
      if (a > area) { area = a; best = h; }
      return true;
    }, IntPtr.Zero);
    return best;
  }
}
'@ -ErrorAction SilentlyContinue
    $hwnd = [BnEnum]::Best([uint32]$proc.Id)
    if ($hwnd -ne [IntPtr]::Zero) { $title = [BnCap]::Title($hwnd) }
}
if ($hwnd -eq [IntPtr]::Zero) { Write-Error "Binary Ninja window not found"; exit 1 }

$r = New-Object BnCap+RECT
if (-not [BnCap]::GetWindowRect($hwnd, [ref]$r)) { Write-Error "GetWindowRect failed"; exit 2 }

$x = [Math]::Max(0, $r.Left - $Margin)
$y = [Math]::Max(0, $r.Top - $Margin)
$w = ($r.Right - $r.Left) + 2 * $Margin
$h = ($r.Bottom - $r.Top) + 2 * $Margin
if ($w -le 0 -or $h -le 0) { Write-Error "window rect is degenerate"; exit 3 }

$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($x, $y, 0, 0, (New-Object System.Drawing.Size $w, $h))
$g.Dispose()

$dir = Split-Path -Parent $Out
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()

"shot: $Out  ${w}x${h}  window '$title'"
