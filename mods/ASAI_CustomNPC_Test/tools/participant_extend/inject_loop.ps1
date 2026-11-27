Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Inj2 {
  [DllImport("kernel32.dll", SetLastError=true)] public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
  [DllImport("kernel32.dll", SetLastError=true)] public static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr addr, uint size, uint type, uint protect);
  [DllImport("kernel32.dll", SetLastError=true)] public static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, uint size, out UIntPtr written);
  [DllImport("kernel32.dll", SetLastError=true)] public static extern IntPtr CreateRemoteThread(IntPtr h, IntPtr attr, uint stack, IntPtr start, IntPtr param, uint flags, IntPtr tid);
  [DllImport("kernel32.dll")] public static extern IntPtr GetProcAddress(IntPtr mod, string name);
  [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string name);
  [DllImport("kernel32.dll", SetLastError=true)] public static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
}
"@
$path = "C:\Users\vadim\AppData\Local\Temp\opencode\npc\asai_extend.dll"
$seen = @{}
for ($round = 0; $round -lt 160; $round++) {
  $procs = Get-Process Anno1800 -ErrorAction SilentlyContinue
  foreach ($p in $procs) {
    if ($seen.ContainsKey($p.Id)) { continue }
    $seen[$p.Id] = $true
    $h = [Inj2]::OpenProcess(0x1F0FFF, $false, $p.Id)
    if ($h -eq [IntPtr]::Zero) { Write-Host "open fail $($p.Id)"; continue }
    $bytes = [Text.Encoding]::Unicode.GetBytes($path + [char]0)
    $mem = [Inj2]::VirtualAllocEx($h, [IntPtr]::Zero, [uint32]$bytes.Length, 0x3000, 0x04)
    $written = [UIntPtr]::Zero
    if ($mem -ne [IntPtr]::Zero -and [Inj2]::WriteProcessMemory($h, $mem, $bytes, [uint32]$bytes.Length, [ref]$written)) {
      $load = [Inj2]::GetProcAddress([Inj2]::GetModuleHandle("kernel32.dll"), "LoadLibraryW")
      $t = [Inj2]::CreateRemoteThread($h, [IntPtr]::Zero, 0, $load, $mem, 0, [IntPtr]::Zero)
      if ($t -ne [IntPtr]::Zero) { [Inj2]::WaitForSingleObject($t, 2000) | Out-Null; [Inj2]::CloseHandle($t) | Out-Null }
      Write-Host "injected $($p.Id) at $(Get-Date -Format HH:mm:ss.fff)"
    } else { Write-Host "write fail $($p.Id)" }
    [Inj2]::CloseHandle($h) | Out-Null
  }
  Start-Sleep -Milliseconds 250
}
$log = "$env:TEMP\asai_participant_patch.log"
if (Test-Path $log) { Write-Host "log:"; Get-Content $log } else { Write-Host "no log" }
Get-Process Anno1800 -ErrorAction SilentlyContinue | Select-Object Id,Responding
