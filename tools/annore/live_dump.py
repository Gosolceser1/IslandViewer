"""Read CEngineSettings + the camera/view chain from a live Anno 1800, read-only.

    python -I tools\\annore\\live_dump.py                 # auto-detect the pid
    python -I tools\\annore\\live_dump.py 26528

Prints the embedded quality tier (CEngineSettings+0x90, stride 0x58) field by field, the LOD
override pair at +0x80/+0x84, the camera FOV, and the view object used by GetTerrainLodRadius, then
evaluates the cull expression `min(ObjectViewDistance^2 / multiplier, radius^2)` with both terms so
it is visible which one wins.

Only OpenProcess(PROCESS_VM_READ) + ReadProcessMemory + VirtualQueryEx + EnumProcessModules are
used: nothing is written, no thread is suspended, no breakpoint is set. Attaching a debugger and
breaking inside the render loop crashed this game once - that is why this tool exists.

Statics (all Anno1800.exe, image base 0x140000000):
    CEngineSettings     = *(0x1462bc5e8)
    camera / view state = *(0x1462bc808)   +0x13c = FOV (radians)
    render engine       = *(0x1462bc740)   +0x8 -> +0x80 -> +0x10 (vector begin) -> [0] -> +0x100
"""
import ctypes
import ctypes.wintypes as wt
import struct
import subprocess
import sys

PROCESS_VM_READ = 0x0010
PROCESS_QUERY_INFORMATION = 0x0400
SETTINGS = 0x1462BC5E8
CAMERA = 0x1462BC808
RENDER_ENGINE = 0x1462BC740
IMAGE_BASE = 0x140000000

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenProcess.restype = wt.HANDLE
k32.ReadProcessMemory.argtypes = [wt.HANDLE, ctypes.c_void_p, ctypes.c_void_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]


def find_pid():
    out = subprocess.run(["powershell", "-NoProfile", "-Command",
                          "(Get-Process -Name Anno1800 -ErrorAction SilentlyContinue).Id"],
                         capture_output=True, text=True)
    for line in out.stdout.split():
        if line.strip().isdigit():
            return int(line.strip())
    return None


def module_base(pid):
    psapi = ctypes.WinDLL("psapi", use_last_error=True)
    psapi.EnumProcessModules.argtypes = [wt.HANDLE, ctypes.c_void_p, wt.DWORD,
                                         ctypes.POINTER(wt.DWORD)]
    psapi.GetModuleBaseNameW.argtypes = [wt.HANDLE, ctypes.c_void_p, ctypes.c_wchar_p, wt.DWORD]
    h = k32.OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, False, pid)
    if not h:
        raise OSError("OpenProcess failed")
    modules = (ctypes.c_void_p * 1024)()
    needed = wt.DWORD(0)
    if not psapi.EnumProcessModules(wt.HANDLE(h), modules, ctypes.sizeof(modules),
                                    ctypes.byref(needed)):
        k32.CloseHandle(wt.HANDLE(h))
        raise OSError("EnumProcessModules failed")
    buf = ctypes.create_unicode_buffer(260)
    base = None
    for i in range(needed.value // ctypes.sizeof(ctypes.c_void_p)):
        psapi.GetModuleBaseNameW(wt.HANDLE(h), modules[i], buf, 260)
        if buf.value.lower() == "anno1800.exe":
            base = modules[i]
            break
    k32.CloseHandle(wt.HANDLE(h))
    return base


def main(argv):
    pid = int(argv[0]) if argv else find_pid()
    if not pid:
        print("NO SESSION  Anno1800.exe is not running")
        return 1
    h = k32.OpenProcess(PROCESS_VM_READ, False, pid)
    if not h:
        print("cannot open process for reading")
        return 1
    base = module_base(pid)
    print(f"pid {pid}   module base 0x{base:X}")

    def read(addr, n):
        buf = ctypes.create_string_buffer(n)
        got = ctypes.c_size_t()
        if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) \
                or got.value != n:
            return None
        return buf.raw

    def static_qword(va):
        b = read(base + (va - IMAGE_BASE), 8)
        return struct.unpack("<Q", b)[0] if b else None

    settings = static_qword(SETTINGS)
    if not settings:
        print("CEngineSettings is null (engine not initialised yet)")
        return 1
    print(f"CEngineSettings 0x{settings:X}")

    # ---- the tier at +0x90 ------------------------------------------------------------
    tier = read(settings + 0x90, 0x58)
    if not tier:
        print("tier unreadable")
        return 1
    f = struct.unpack("<22f", tier)
    names = ["ViewDistance", "ViewDistance^2", "ObjectViewDistance", "ObjectViewDistance^2",
             "ClusterStartDistance", "ClusterStartDistance^2", "ClusterViewDistance",
             "ClusterViewDistance^2", "TerrainCacheSizeFactor", "DClusterCacheSizeFactor",
             "MinimumObjectSizeInPixels", "PropFadeDistanceMultiplier", "LOD0", "LOD1", "LOD2",
             "LOD3", "LOD4", "LOD0^2", "LOD1^2", "LOD2^2", "LOD3^2", "LOD4^2"]
    print("  tier (settings+0x90, 0x58 bytes) as floats:")
    for i, (name, value) in enumerate(zip(names, f)):
        print(f"    +0x{0x90 + i * 4:03x}  {name:<28} {value:>14.6g}")

    extra = read(settings + 0x70, 0x20)
    if extra:
        e = struct.unpack("<8I", extra)
        print("  settings+0x70..0x8c (dwords): " + " ".join(f"+0x{0x70 + i * 4:02x}={v:#x}"
                                                            for i, v in enumerate(e)))
    ov2 = f[3]
    mult = f[11]
    print(f"  OV^2 = {ov2:g}   multiplier(+0xbc) = {mult:g}   OV^2/m = {ov2 / mult if mult else float('nan'):g}")

    # ---- camera FOV and the view object ----------------------------------------------
    cam = static_qword(CAMERA)
    if cam:
        raw = read(cam + 0x13c, 4)
        if raw:
            fov = struct.unpack("<f", raw)[0]
            tan_half = __import__("math").tan(fov * 0.5) if -1.5 < fov < 1.5 else float("nan")
            print(f"camera 0x{cam:X}  fov(+0x13c) = {fov:.6g} rad = {fov * 57.29578:.3f} deg  "
                  f"tan(fov/2) = {tan_half:.6g}")

    eng = static_qword(RENDER_ENGINE)
    view = None
    if eng:
        p1 = read(eng + 0x8, 8)
        if p1:
            a = struct.unpack("<Q", p1)[0]
            p2 = read(a + 0x80, 8) if a else None
            if p2:
                b = struct.unpack("<Q", p2)[0]
                p3 = read(b + 0x10, 8) if b else None
                if p3:
                    c = struct.unpack("<Q", p3)[0]
                    p4 = read(c + 0x18, 8) if c else None
                    if p4 and struct.unpack("<Q", p4)[0]:
                        p5 = read(c, 8)
                        d = struct.unpack("<Q", p5)[0] if p5 else 0
                        if d:
                            view = d
    view_dist = None
    if view:
        raw = read(view + 0x100, 4)
        if raw:
            view_dist = struct.unpack("<i", raw)[0]
            print(f"view   0x{view:X}  [view+0x100] = {view_dist}")
    else:
        print("view   chain not resolved this frame (renderer may not be drawing)")

    # ---- GetTerrainLodPixelScale (K) and the radius ------------------------------------
    # 0x141de3b60: K = powf(2.0, settings+0x16c) * (512.0 / min(XMM6, 1200.0))
    #   XMM1 = settings+0xb0 * 2304000.0 ;  XMM0 = (float)[obj+0x18] ; XMM6 = (float)[obj+0x1c]
    #   if (XMM6*XMM0 > XMM1) XMM6 *= sqrt(XMM1 / (XMM6*XMM0))
    obj = static_qword(0x1462BC5E0)
    s16c_raw = read(settings + 0x16c, 4)
    s16c = struct.unpack("<f", s16c_raw)[0] if s16c_raw else None
    dims = None
    if obj:
        d1 = read(obj + 0x18, 8)
        if d1:
            dims = struct.unpack("<2i", d1)
    print(f"K inputs: obj 0x{obj:X}  [+0x18]={dims[0] if dims else '?'} "
          f"[+0x1c]={dims[1] if dims else '?'}  settings+0x16c={s16c}  settings+0xb0={f[8]}")
    if dims and s16c is not None:
        x0, x6 = float(dims[0]), float(dims[1])
        lim = f[8] * 2304000.0
        if x6 * x0 > lim and x6 * x0 > 0:
            x6 *= (lim / (x6 * x0)) ** 0.5
        x6 = min(x6, 1200.0)
        K = (2.0 ** s16c) * (512.0 / x6) if x6 else float("nan")
        fov_raw = read(static_qword(CAMERA) + 0x13c, 4) if static_qword(CAMERA) else None
        fov = struct.unpack("<f", fov_raw)[0] if fov_raw else None
        if fov and view_dist:
            import math
            R = (view_dist * 32.0) / (K * 2.0 * math.tan(fov * 0.5))
            print(f"K = {K:.6g}   R = {R:.1f} m   R^2 = {R * R:.6g}")
            if mult:
                print(f"compare: OV^2/mult = {ov2 / mult:.6g}   R^2 = {R * R:.6g}   "
                      f"-> min() picks {'radius' if R * R < ov2 / mult else 'OV^2/multiplier'}")
        else:
            print(f"K = {K:.6g}   (fov/view missing this frame, R not computed)")

    k32.CloseHandle(h)
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
