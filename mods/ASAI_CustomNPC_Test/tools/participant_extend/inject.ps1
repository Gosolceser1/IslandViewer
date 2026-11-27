Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Inj {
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
$procs = Get-Process Anno1800 -ErrorAction SilentlyContinue
foreach ($p in $procs) {
  $h = [Inj]::OpenProcess(0x1F0FFF, $false, $p.Id)
  if ($h -eq [IntPtr]::Zero) {
    Write-Host "open failed for $($p.Id): $([Runtime.InteropServices.Marshal]::GetLastWin32Error())"
    continue
  }
  $path = "C:\Users\vadim\AppData\Local\Temp\opencode\npc\asai_extend.dll"
  $bytes = [Text.Encoding]::Unicode.GetBytes($path + [char]0)
  $mem = [Inj]::VirtualAllocEx($h, [IntPtr]::Zero, [uint32]$bytes.Length, 0x3000, 0x04)
  if ($mem -eq [IntPtr]::Zero) { Write-Host "alloc failed $($p.Id)"; [Inj]::CloseHandle($h) | Out-Null; continue }
  $written = [UIntPtr]::Zero
  if (-not [Inj]::WriteProcessMemory($h, $mem, $bytes, [uint32]$bytes.Length, [ref]$written)) {
    Write-Host "write failed $($p.Id)"; [Inj]::CloseHandle($h) | Out-Null; continue
  }
  $load = [Inj]::GetProcAddress([Inj]::GetModuleHandle("kernel32.dll"), "LoadLibraryW")
  $t = [Inj]::CreateRemoteThread($h, [IntPtr]::Zero, 0, $load, $mem, 0, [IntPtr]::Zero)
  if ($t -eq [IntPtr]::Zero) {
    Write-Host "thread failed $($p.Id): $([Runtime.InteropServices.Marshal]::GetLastWin32Error())"
    [Inj]::CloseHandle($h) | Out-Null
    continue
  }
  [Inj]::WaitForSingleObject($t, 5000) | Out-Null
  Write-Host "injected into $($p.Id)"
  [Inj]::CloseHandle($t) | Out-Null
  [Inj]::CloseHandle($h) | Out-Null
}
Start-Sleep -Seconds 2
$log = "$env:TEMP\asai_participant_patch.log"
if (Test-Path $log) { Write-Host "log:"; Get-Content $log } else { Write-Host "no log" }
Get-Process Anno1800 -ErrorAction SilentlyContinue | Select-Object Id,Responding
