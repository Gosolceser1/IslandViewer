# General two-stage injector for the participant-id extension.
#   stage 1 (asai_st1.dll): extended table + access sites + reader/mapper bounds
#   stage 2 (asai_late.dll): the 87 creation/UI bounds, after the asset load
# Any mod may then use any ParticipantID ModN (N = 1..65534); no rebuild per id.

param(
    [string]$EarlyDll = "asai_st1.dll",
    [string]$LateDll = "asai_late.dll",
    [int]$LateDelay = 30
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class InjX {
  [DllImport("kernel32.dll", SetLastError=true)] public static extern IntPtr OpenProcess(uint a, bool i, int p);
  [DllImport("kernel32.dll", SetLastError=true)] public static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr a, uint s, uint t, uint p);
  [DllImport("kernel32.dll", SetLastError=true)] public static extern bool WriteProcessMemory(IntPtr h, IntPtr a, byte[] b, uint s, out UIntPtr w);
  [DllImport("kernel32.dll", SetLastError=true)] public static extern IntPtr CreateRemoteThread(IntPtr h, IntPtr a, uint s, IntPtr f, IntPtr p, uint g, IntPtr t);
  [DllImport("kernel32.dll")] public static extern IntPtr GetProcAddress(IntPtr m, string n);
  [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string n);
  [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
}
"@
function Inject([int]$processId, [string]$dll) {
    $h = [InjX]::OpenProcess(0x1F0FFF, $false, $processId)
    if ($h -eq [IntPtr]::Zero) { return $false }
    $bytes = [Text.Encoding]::Unicode.GetBytes($dll + [char]0)
    $mem = [InjX]::VirtualAllocEx($h, [IntPtr]::Zero, [uint32]$bytes.Length, 0x3000, 0x04)
    $w = [UIntPtr]::Zero
    $ok = $false
    if ($mem -ne [IntPtr]::Zero -and [InjX]::WriteProcessMemory($h, $mem, $bytes, [uint32]$bytes.Length, [ref]$w)) {
        $load = [InjX]::GetProcAddress([InjX]::GetModuleHandle("kernel32.dll"), "LoadLibraryW")
        $t = [InjX]::CreateRemoteThread($h, [IntPtr]::Zero, 0, $load, $mem, 0, [IntPtr]::Zero)
        if ($t -ne [IntPtr]::Zero) { [InjX]::WaitForSingleObject($t, 3000) | Out-Null; [InjX]::CloseHandle($t) | Out-Null; $ok = $true }
    }
    [InjX]::CloseHandle($h) | Out-Null
    return $ok
}

if (-not (Get-Process Anno1800 -ErrorAction SilentlyContinue)) {
    Start-Process "steam://rungameid/916440"
}

$early = Join-Path $here $EarlyDll
$late = Join-Path $here $LateDll
$seen = @{}
Write-Host "stage 1: early DLL on every new Anno1800 process (40 s) ..."
for ($i = 0; $i -lt 160; $i++) {
    foreach ($p in Get-Process Anno1800 -ErrorAction SilentlyContinue) {
        if ($seen.ContainsKey($p.Id)) { continue }
        $seen[$p.Id] = $true
        if (Inject $p.Id $early) { Write-Host "  early -> $($p.Id) at $(Get-Date -Format HH:mm:ss)" }
    }
    Start-Sleep -Milliseconds 250
}
$game = Get-Process Anno1800 -ErrorAction SilentlyContinue | Sort-Object StartTime -Descending | Select-Object -First 1
if (-not $game) { throw "no game process" }
Write-Host "stage 2: waiting $LateDelay s for the asset load, then late guards ..."
Start-Sleep -Seconds $LateDelay
if (Inject $game.Id $late) { Write-Host "  late  -> $($game.Id)" } else { throw "late injection failed" }
Write-Host "log: $env:TEMP\asai_participant_patch.log"
