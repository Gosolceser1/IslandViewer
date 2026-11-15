"""Run one command throttled, so a run can never take the whole machine's RAM. Nothing is ever killed for memory.

    python -I tools/run_limited.py [--cap-gb 30] -- <command> [args...]

The command and every child it starts (MSBuild nodes, the viewer, dotnet, java) share one Windows job object:
  - below-normal CPU priority and low memory priority, so Windows trims these pages before anything else;
  - a guard: while ALL programs on the machine together use more than --cap-gb of physical RAM (used = installed -
    available), every process in the job is paused (suspended); it resumes once total use is 1 GB under the cap. The run gets slower, the PC stays
    usable, and the work is not lost.
Children still running when this script exits are ended, so nothing lingers.

A hard per-job working-set limit would need SeIncreaseBasePriorityPrivilege (SetInformationJobObject returns 1314
without it), so the guard pauses instead. The cap (30 GB, the user's limit
for this 32 GB machine; ISLAND_MEMORY_CAP_GB overrides it) is a machine-safety rule, not a game value.
"""
import argparse
import ctypes
import os
import subprocess
import sys
import time
from ctypes import wintypes

JOB_OBJECT_LIMIT_PRIORITY_CLASS = 0x00000020
JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x00002000
JobObjectBasicProcessIdList = 3
JobObjectExtendedLimitInformation = 9
BELOW_NORMAL_PRIORITY_CLASS = 0x00004000
ProcessMemoryPriority = 0
MEMORY_PRIORITY_LOW = 2
PROCESS_SUSPEND_RESUME = 0x0800
PROCESS_SET_INFORMATION = 0x0200


class IO_COUNTERS(ctypes.Structure):
    _fields_ = [(name, ctypes.c_ulonglong) for name in (
        "ReadOperationCount", "WriteOperationCount", "OtherOperationCount",
        "ReadTransferCount", "WriteTransferCount", "OtherTransferCount")]


class JOBOBJECT_BASIC_LIMIT_INFORMATION(ctypes.Structure):
    _fields_ = [
        ("PerProcessUserTimeLimit", ctypes.c_int64),
        ("PerJobUserTimeLimit", ctypes.c_int64),
        ("LimitFlags", wintypes.DWORD),
        ("MinimumWorkingSetSize", ctypes.c_size_t),
        ("MaximumWorkingSetSize", ctypes.c_size_t),
        ("ActiveProcessLimit", wintypes.DWORD),
        ("Affinity", ctypes.c_size_t),
        ("PriorityClass", wintypes.DWORD),
        ("SchedulingClass", wintypes.DWORD),
    ]


class JOBOBJECT_EXTENDED_LIMIT_INFORMATION(ctypes.Structure):
    _fields_ = [
        ("BasicLimitInformation", JOBOBJECT_BASIC_LIMIT_INFORMATION),
        ("IoInfo", IO_COUNTERS),
        ("ProcessMemoryLimit", ctypes.c_size_t),
        ("JobMemoryLimit", ctypes.c_size_t),
        ("PeakProcessMemoryUsed", ctypes.c_size_t),
        ("PeakJobMemoryUsed", ctypes.c_size_t),
    ]


class MEMORYSTATUSEX(ctypes.Structure):
    _fields_ = [
        ("dwLength", wintypes.DWORD), ("dwMemoryLoad", wintypes.DWORD),
        ("ullTotalPhys", ctypes.c_ulonglong), ("ullAvailPhys", ctypes.c_ulonglong),
        ("ullTotalPageFile", ctypes.c_ulonglong), ("ullAvailPageFile", ctypes.c_ulonglong),
        ("ullTotalVirtual", ctypes.c_ulonglong), ("ullAvailVirtual", ctypes.c_ulonglong),
        ("ullAvailExtendedVirtual", ctypes.c_ulonglong),
    ]


kernel = ctypes.WinDLL("kernel32", use_last_error=True)
ntdll = ctypes.WinDLL("ntdll")
kernel.CreateJobObjectW.restype = wintypes.HANDLE
kernel.GetCurrentProcess.restype = wintypes.HANDLE
kernel.OpenProcess.restype = wintypes.HANDLE
kernel.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
kernel.AssignProcessToJobObject.argtypes = [wintypes.HANDLE, wintypes.HANDLE]
kernel.SetInformationJobObject.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD]
kernel.QueryInformationJobObject.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD, ctypes.c_void_p]
kernel.SetProcessInformation.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD]
kernel.CloseHandle.argtypes = [wintypes.HANDLE]
ntdll.NtSuspendProcess.argtypes = [wintypes.HANDLE]
ntdll.NtResumeProcess.argtypes = [wintypes.HANDLE]


def available_mb() -> float:
    status = MEMORYSTATUSEX()
    status.dwLength = ctypes.sizeof(status)
    kernel.GlobalMemoryStatusEx(ctypes.byref(status))
    return status.ullAvailPhys / 1048576


def total_physical_mb() -> float:
    status = MEMORYSTATUSEX()
    status.dwLength = ctypes.sizeof(status)
    kernel.GlobalMemoryStatusEx(ctypes.byref(status))
    return status.ullTotalPhys / 1048576


def job_pids(job) -> list[int]:
    capacity = 1024
    buffer = (ctypes.c_ulonglong * (2 + capacity))()
    if not kernel.QueryInformationJobObject(job, JobObjectBasicProcessIdList, ctypes.byref(buffer), ctypes.sizeof(buffer), None):
        return []
    count = buffer[1] & 0xFFFFFFFF
    return [int(pid) for pid in buffer[2:2 + count]]


def for_each_child(job, action) -> None:
    """Applies action(handle) to every process in the job except this launcher."""
    me = os.getpid()
    for pid in job_pids(job):
        if pid == me:
            continue
        handle = kernel.OpenProcess(PROCESS_SUSPEND_RESUME | PROCESS_SET_INFORMATION, False, pid)
        if handle:
            action(handle)
            kernel.CloseHandle(handle)


def low_memory_priority(handle) -> None:
    priority = wintypes.ULONG(MEMORY_PRIORITY_LOW)
    kernel.SetProcessInformation(handle, ProcessMemoryPriority, ctypes.byref(priority), ctypes.sizeof(priority))


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--cap-gb", type=float, default=float(os.environ.get("ISLAND_MEMORY_CAP_GB", "30")),
                        help="pause the job while ALL programs together use more than this much physical RAM")
    parser.add_argument("command", nargs=argparse.REMAINDER)
    args = parser.parse_args()
    command = args.command[1:] if args.command[:1] == ["--"] else args.command
    if not command:
        parser.error("no command")

    # The cap is for the whole machine (every program, not only this job): used = total - available. The job pauses
    # while used > cap, i.e. while available < total - cap, and resumes once used is 1 GB under the cap.
    total_mb = total_physical_mb()
    args.reserve_mb = max(0, int(total_mb - args.cap_gb * 1024))
    print(f"run_limited: {total_mb / 1024:.1f} GB installed, cap {args.cap_gb:g} GB for all programs -> pause when free RAM < {args.reserve_mb} MB", file=sys.stderr, flush=True)
    job = kernel.CreateJobObjectW(None, None)
    if not job:
        raise OSError(ctypes.get_last_error(), "CreateJobObjectW")
    info = JOBOBJECT_EXTENDED_LIMIT_INFORMATION()
    info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_PRIORITY_CLASS | JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
    info.BasicLimitInformation.PriorityClass = BELOW_NORMAL_PRIORITY_CLASS
    if not kernel.SetInformationJobObject(job, JobObjectExtendedLimitInformation, ctypes.byref(info), ctypes.sizeof(info)):
        raise OSError(ctypes.get_last_error(), "SetInformationJobObject")
    # The launcher joins the job first, so the command is created inside it and its children inherit it.
    if not kernel.AssignProcessToJobObject(job, kernel.GetCurrentProcess()):
        raise OSError(ctypes.get_last_error(), "AssignProcessToJobObject")
    process = subprocess.Popen(command)

    paused = False
    pauses = 0
    paused_seconds = 0.0
    paused_at = 0.0
    low_floor = float("inf")
    try:
        while process.poll() is None:
            for_each_child(job, low_memory_priority)
            free = available_mb()
            low_floor = min(low_floor, free)
            if not paused and free < args.reserve_mb:
                for_each_child(job, ntdll.NtSuspendProcess)
                paused, paused_at = True, time.monotonic()
                pauses += 1
                print(f"run_limited: paused - all programs use {(total_mb - free) / 1024:.1f} GB, over the {args.cap_gb:g} GB cap", file=sys.stderr, flush=True)
            elif paused and free > args.reserve_mb + 1024:
                for_each_child(job, ntdll.NtResumeProcess)
                paused = False
                paused_seconds += time.monotonic() - paused_at
                print(f"run_limited: resumed - {free:.0f} MB free", file=sys.stderr, flush=True)
            time.sleep(0.25)
        code = process.returncode
    except KeyboardInterrupt:
        code = 130
    if paused:
        for_each_child(job, ntdll.NtResumeProcess)
    peak = JOBOBJECT_EXTENDED_LIMIT_INFORMATION()
    kernel.QueryInformationJobObject(job, JobObjectExtendedLimitInformation, ctypes.byref(peak), ctypes.sizeof(peak), None)
    print(f"run_limited: exit {code}, peak committed {peak.PeakJobMemoryUsed / 1048576:.0f} MB, lowest free RAM {low_floor:.0f} MB, "
          f"{pauses} pause(s) for {paused_seconds:.1f} s (cap {args.cap_gb:g} GB for all programs)", file=sys.stderr)
    kernel.CloseHandle(job)
    return code


if __name__ == "__main__":
    sys.exit(main())
