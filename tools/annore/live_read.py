"""Read Anno 1800 live render settings without attaching a debugger.

Attaching dbgeng to a running DX12 game and detaching at a breakpoint can crash it, so this uses
only OpenProcess + ReadProcessMemory + VirtualQueryEx + EnumProcessModules. Nothing is written to
the process, no thread is suspended and no breakpoint is ever set.

Three objects are resolved, all through statics in Anno1800.exe (RVA = address - 0x140000000):

    CEngineSettings  = *(0x1462bc5e8)                      view distance + quality tier
    cbPerFrame       = *(0x1462bc5f8) + 0x60               748-byte per-frame constant block
    CAmbientSettings = *(*(0x1462bc7d0) + 0x4d60) + 0x1048 ambient area (water, sun direction)

Evidence for each chain (Ghidra, ghproj_anim / corpus\\renderer.c):

  * 0x1462bc5e8 -- CEngineSettings.  FUN_141e678a0 reads `lVar37 = DAT_1462bc5e8` and
    `*(lVar37 + 0x4c)`; +0x90 holds the embedded tier, LOD0..4 at +0x30..0x40, ViewDistance at
    +0x00.
  * 0x1462bc5f8 -- `case 6:` of FUN_141d37919 allocates `FUN_1443d5968(0x390)`, sets the vtables
    `PTR_FUN_1451f31c0` / `PTR_FUN_1451f3268` and stores the object in `DAT_1462bc5f8`; the
    matching destructor frees it with `thunk_FUN_1443e9800(param_1,0x390)`.  FUN_141d57320 calls
    FUN_141e678a0(param_1) and walks `param_1 + 0x378..0x388`; FUN_141d57630 walks the same
    offsets on `DAT_1462bc5f8`, so param_1 IS that object.  FUN_141e678a0 sets
    `puVar1 = (undefined8 *)(param_1 + 0x60)` and uploads `0x2ec` (748) bytes from it.
  * 0x1462bc7d0 -- FUN_141c719f0 reads `*(DAT_1462bc7d0 + 0x4d60)`; FUN_141e95bc0 calls
    `FUN_141e43a90(*(param_1 + 0x4d60) + 0x58, ...)` and FUN_141e43a90 runs
    `FUN_141c719f0(param_1 + 0xff0)`, i.e. the ambient object sits at manager + 0x58 + 0xff0.

Field offsets (block-relative where a block is named):

    CAmbientSettings  +0xB30 WaveAmplitude   +0xB44 ViewDepth    +0x6F8 LightDirection (unit)
                      +0xB54 WaterColorDeep  +0xB60 WaterColorShallow
    cbPerFrame        +0x130 cLgtDirection   +0x140 cLgtDirectionInv (exact negation)
                      +0x170 cLgtAmbient     +0x180 cLgtDiffuse

Measured on a live session (2026-11-03): +0x130 = (0.163367, -0.625444, 0.762976, 2.44006) and
+0x140 = (-0.163367, 0.625444, -0.762976, 1.0).  The direction triple is exactly negated, but the
w of the direction is NOT 1.0 - it is copied from `DAT_1462bc798 + 0x150`, a scale field, while
the w of the inverse is the 0.0/1.0 flag from `+0x138`.  So the scan signature is "unit triple at
p, exact negation at p+0x10" and the literal (a,b,c,1.0)/(-a,-b,-c,1.0) form is reported as a
separate, stricter hit class.

The signature scan is a fallback only.  A full walk reads ~17 GB of a 19 GB process, which forces
the game's whole working set through the page file, so the scan is bounded to 2 GB unless
--full-scan is passed.

Usage:
    python live_read.py                # pid auto-detected, statics only (fast, safe)
    python live_read.py 28064          # explicit pid
    python live_read.py --no-scan      # CEngineSettings + CAmbientSettings only
    python live_read.py --scan         # also verify cbPerFrame by signature scan
    python live_read.py --full-scan    # remove the scan byte budget
    python live_read.py --chain 0x1462bc740,0x8,0xc0,0x8:16   # read-only pointer walk from an exe static
                                       # (repeatable; prints every hop; ":N" dumps N bytes at the end)

Exit code 0 = values printed, 1 = no live session (reason printed on stdout).
"""

import ctypes
import os
import re
import struct
import subprocess
import sys
import time
from ctypes import wintypes
from pathlib import Path

IMAGE_BASE = 0x140000000

# The process this tool reads. ANNO_EXE exists so a second game is named, not guessed; the RVAs
# below are Anno 1800's, so main() refuses any other executable instead of reading its memory at
# 1800 offsets.
EXE = os.environ.get("ANNO_EXE") or "Anno1800.exe"

SETTINGS_GLOBAL = 0x1462BC5E8      # -> CEngineSettings
FRAME_GLOBAL = 0x1462BC5F8         # -> 0x390-byte object holding cbPerFrame at +0x60
RENDER_GLOBAL = 0x1462BC7D0        # -> render engine, +0x4d60 -> manager, +0x1048 -> ambient

TIER_OFFSET = 0x90                 # embedded quality tier inside CEngineSettings
TIER_LOD = 0x30                    # LOD0..LOD4
TIER_VIEW = 0x00

CB_OFFSET = 0x60                   # cbPerFrame inside the 0x390-byte frame-constants object
CB_SIZE = 0x2EC                    # 748, the upload size at 0x141e68674
BLOCK_DIR = 0x130
BLOCK_DIR_INV = 0x140
BLOCK_AMBIENT = 0x170
BLOCK_DIFFUSE = 0x180

AMB_MANAGER_OFFSET = 0x4D60        # render engine -> scene/ambient manager
AMB_OFFSET = 0x1048                # manager -> CAmbientSettings (0x58 + 0xff0)
AMB_AMP = 0xB30                    # WaveAmplitude
AMB_VIEW_DEPTH = 0xB44             # ViewDepth
AMB_DEEP = 0xB54                   # WaterColorDeep
AMB_SHALLOW = 0xB60                # WaterColorShallow
AMB_LIGHT = 0x6F8                  # LightDirection, 3 floats, unit length

ANCHOR_AMPLITUDE = 0.25            # 18 shipped ambient docs use 0.25 / 12.0
ANCHOR_VIEW_DEPTH = 12.0

PROCESS_VM_READ = 0x0010
PROCESS_QUERY_INFORMATION = 0x0400
MEM_COMMIT = 0x1000
WRITABLE = 0x04 | 0x08 | 0x40 | 0x80
PAGE_GUARD = 0x100
MEM_IMAGE = 0x1000000
MEM_MAPPED = 0x40000

CHUNK = 8 << 20
DEFAULT_SCAN_BYTES = 2 << 30       # bounded: a full walk pages in ~17 GB of the game

ONE = b"\x00\x00\x80\x3f"          # 1.0f, the w of cLgtDirection
ROOT = Path(__file__).resolve().parents[2]
AMBIENT_DIR = ROOT / "data" / "config" / "engine" / "ambientsettings"


class MBI(ctypes.Structure):
    _fields_ = [
        ("BaseAddress", ctypes.c_ulonglong),
        ("AllocationBase", ctypes.c_ulonglong),
        ("AllocationProtect", wintypes.DWORD),
        ("a1", wintypes.DWORD),
        ("RegionSize", ctypes.c_ulonglong),
        ("State", wintypes.DWORD),
        ("Protect", wintypes.DWORD),
        ("Type", wintypes.DWORD),
        ("a2", wintypes.DWORD),
    ]


kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
kernel32.OpenProcess.restype = wintypes.HANDLE
kernel32.VirtualQueryEx.restype = ctypes.c_size_t
kernel32.ReadProcessMemory.argtypes = [wintypes.HANDLE, ctypes.c_void_p, ctypes.c_void_p,
                                       ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
kernel32.ReadProcessMemory.restype = wintypes.BOOL


def open_process(pid):
    handle = kernel32.OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, False, pid)
    if not handle:
        raise OSError(ctypes.get_last_error(), "OpenProcess")
    return handle


def read(handle, address, size):
    """ReadProcessMemory; returns the bytes actually read, or None."""
    if address is None or address < 0x10000:
        return None
    buffer = ctypes.create_string_buffer(size)
    got = ctypes.c_size_t(0)
    kernel32.ReadProcessMemory(handle, ctypes.c_void_p(address), buffer, size, ctypes.byref(got))
    if got.value:
        return buffer.raw[: got.value]
    return None


def read_u64(handle, address):
    data = read(handle, address, 8)
    return struct.unpack("<Q", data)[0] if data and len(data) == 8 else None


def global_ptr(handle, base, rva):
    """Dereference a static pointer global (DAT_<rva>)."""
    return read_u64(handle, base + (rva - IMAGE_BASE))


def find_anno_pid():
    try:
        out = subprocess.run(["tasklist", "/FI", f"IMAGENAME eq {EXE}", "/FO", "CSV", "/NH"],
                             capture_output=True, text=True).stdout
    except OSError:
        return None
    for line in out.splitlines():
        parts = [p.strip('"') for p in line.split('","')]
        if len(parts) >= 2 and parts[1].isdigit():
            return int(parts[1])
    return None


def module_base(pid, name=None):
    """Module base via EnumProcessModules (no debugger attach)."""
    name = name or EXE
    psapi = ctypes.WinDLL("psapi", use_last_error=True)
    psapi.EnumProcessModules.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.DWORD,
                                         ctypes.POINTER(wintypes.DWORD)]
    psapi.EnumProcessModules.restype = wintypes.BOOL
    psapi.GetModuleBaseNameW.argtypes = [wintypes.HANDLE, ctypes.c_void_p, ctypes.c_wchar_p,
                                         wintypes.DWORD]
    psapi.GetModuleBaseNameW.restype = wintypes.DWORD

    handle = kernel32.OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, False, pid)
    if not handle:
        return None
    try:
        modules = (ctypes.c_void_p * 1024)()
        needed = wintypes.DWORD(0)
        if not psapi.EnumProcessModules(handle, modules, ctypes.sizeof(modules),
                                        ctypes.byref(needed)):
            return None
        for i in range(needed.value // ctypes.sizeof(ctypes.c_void_p)):
            buffer = ctypes.create_unicode_buffer(260)
            psapi.GetModuleBaseNameW(handle, modules[i], buffer, 260)
            if buffer.value.lower() == name.lower():
                return modules[i]
        return None
    finally:
        kernel32.CloseHandle(handle)


# --------------------------------------------------------------------------- shipped ambient docs

def _num(text, tag):
    match = re.search(r"<%s>\s*([-\d.eE+]+)\s*</>" % tag, text)
    return float(match.group(1)) if match else None


def _vec(text, tag):
    match = re.search(
        r"<%s>\s*<x>\s*([-\d.eE+]+)\s*</>\s*<y>\s*([-\d.eE+]+)\s*</>\s*<z>\s*([-\d.eE+]+)\s*</>"
        % tag, text)
    return tuple(float(g) for g in match.groups()) if match else None


def load_ambient_docs():
    """Index the shipped ambient documents so live values can be named, not guessed."""
    docs = []
    if not AMBIENT_DIR.is_dir():
        return docs
    for path in AMBIENT_DIR.rglob("*.xml"):
        try:
            text = path.read_text(encoding="utf-8", errors="replace")
        except OSError:
            continue
        amp = _num(text, "WaveAmplitude")
        view_depth = _num(text, "ViewDepth")
        deep = _vec(text, "WaterColorDeep")
        shallow = _vec(text, "WaterColorShallow")
        if amp is None or view_depth is None or deep is None or shallow is None:
            continue
        match = re.search(r"<Name>([^<]*)</>", text)
        docs.append({
            "name": match.group(1) if match else path.stem,
            "file": path.name,
            "amplitude": amp,
            "view_depth": view_depth,
            "deep": deep,
            "shallow": shallow,
            "light": _vec(text, "LightDirection"),
        })
    return docs


def _close(a, b, tol=5e-4):
    return all(abs(x - y) <= tol for x, y in zip(a, b))


def identify_doc(docs, info):
    """Name the ambient document behind a live object.

    The light direction is the reliable key: it is loaded verbatim from `<LightDirection>` and
    only recomputed per frame when `<TimeEnabled>` is 1, whereas the water colours are not
    reproduced exactly (a live session reads WaterColorShallow 0.776471/0.815686 against 0.77/0.82
    in every shipped document).  So: exact light match first, nearest water pair second.
    """
    light = info["light"]
    exact = [d for d in docs if d["light"] and _close(d["light"], light, 2e-4)]
    if exact:
        exact.sort(key=lambda d: (abs(d["amplitude"] - info["amplitude"]) > 1e-4
                                  or abs(d["view_depth"] - info["view_depth"]) > 1e-3))
        return exact[0], "light", len(exact), 0.0

    best = None
    for doc in docs:
        if (abs(doc["amplitude"] - info["amplitude"]) > 1e-4
                or abs(doc["view_depth"] - info["view_depth"]) > 1e-3):
            continue
        distance = max(max(abs(a - b) for a, b in zip(doc["deep"], info["deep"])),
                       max(abs(a - b) for a, b in zip(doc["shallow"], info["shallow"])))
        if best is None or distance < best[1]:
            best = (doc, distance)
    if best and best[1] <= 0.02:
        return best[0], "water", 1, best[1]
    return None, None, 0, None


# --------------------------------------------------------------------------- memory walking

def iter_regions(handle):
    """Yield committed regions as (base, size, protect, type)."""
    address = 0x10000
    mbi = MBI()
    while kernel32.VirtualQueryEx(handle, ctypes.c_void_p(address), ctypes.byref(mbi),
                                  ctypes.sizeof(mbi)):
        end = mbi.BaseAddress + mbi.RegionSize
        if mbi.State == MEM_COMMIT and mbi.RegionSize:
            yield mbi.BaseAddress, mbi.RegionSize, mbi.Protect, mbi.Type
        if end <= address:
            break
        address = end


def scan_order(handle):
    """Writable regions, most likely first: mapped GPU heaps, images, then small private heaps."""
    mapped, images, private = [], [], []
    for base, size, protect, kind in iter_regions(handle):
        if not (protect & WRITABLE) or (protect & PAGE_GUARD) or size >= 0x40000000:
            continue
        if kind == MEM_MAPPED:
            mapped.append((base, size))
        elif kind == MEM_IMAGE:
            images.append((base, size))
        else:
            private.append((base, size))
    private.sort(key=lambda r: r[1])
    return mapped + images + private


def walk(handle, regions, budget=None, overlap=0x40):
    """Yield (absolute_address, buffer) chunks, with `overlap` bytes of look-ahead per chunk."""
    scanned = 0
    for base, size in regions:
        offset = 0
        while offset < size:
            take = min(CHUNK, size - offset)
            if budget is not None:
                take = min(take, budget - scanned)
                if take <= 0:
                    return
            extra = overlap if offset + take < size else 0
            data = read(handle, base + offset, take + extra)
            if data:
                scanned += take
                yield base + offset, data
            offset += take


# --------------------------------------------------------------------------- cbPerFrame scan

def find_cbperframe(handle, budget=DEFAULT_SCAN_BYTES):
    """Find cbPerFrame by signature, without knowing the light vector.

    Signature: a unit-length triple (a,b,c) at p, followed 0x10 bytes later by the exact
    negation (-a,-b,-c).  The 1.0f bytes at p+0xC (direction w) or p+0x1C (inverse w) are located
    with bytes.find (C speed) and the sign bytes are compared before any float work, so the Python
    loop stays cheap.

    Returns (strict_hits, relaxed_hits, bytes_scanned, truncated).  A *strict* hit also has 1.0f
    at both p+0xC and p+0x1C, i.e. the literal (a,b,c,1.0)/(-a,-b,-c,1.0) window.  A live session
    does not satisfy that: +0x13C reads 2.44006 (a scale copied from DAT_1462bc798+0x154) while
    +0x14C is the 0.0/1.0 flag, so the real block lands in *relaxed*.  Both classes are returned;
    the caller prefers strict.
    """
    strict, relaxed = [], []
    scanned = 0
    for address, data in walk(handle, scan_order(handle), budget):
        scanned += len(data)
        index = data.find(ONE)
        while index >= 0:
            # the 1.0f may be the w of the direction (p+0xC) or of the inverse (p+0x1C)
            for shift in (0xC, 0x1C):
                start = index - shift
                if start < 0 or start + 0x20 > len(data):
                    continue
                if ((data[start + 3] ^ data[start + 0x13]) == 0x80
                        and (data[start + 7] ^ data[start + 0x17]) == 0x80
                        and (data[start + 0xB] ^ data[start + 0x1B]) == 0x80):
                    x, y, z = struct.unpack_from("<3f", data, start)
                    if abs(x * x + y * y + z * z - 1.0) <= 1e-3:
                        nx, ny, nz = struct.unpack_from("<3f", data, start + 0x10)
                        if nx == -x and ny == -y and nz == -z:
                            hit = (address + start, (x, y, z))
                            if data[start + 0xC:start + 0x10] == ONE and \
                                    data[start + 0x1C:start + 0x20] == ONE:
                                if hit not in strict:
                                    strict.append(hit)
                            elif hit not in relaxed and hit not in strict:
                                relaxed.append(hit)
            index = data.find(ONE, index + 4)
    truncated = budget is not None and scanned >= budget
    return strict, relaxed, scanned, truncated


# --------------------------------------------------------------------------- object validation

def _finite(x):
    return x == x and abs(x) < 1e30


def norm3(v):
    return (v[0] * v[0] + v[1] * v[1] + v[2] * v[2]) ** 0.5


def unit3(v, tol=2e-3):
    return v is not None and abs(norm3(v) - 1.0) <= tol


def read_ambient(handle, address):
    """Read and structurally validate a CAmbientSettings candidate."""
    need = AMB_VIEW_DEPTH + 0x2C
    data = read(handle, address, need)
    if not data or len(data) < need:
        return None
    amp, choppiness, wave_size, damping = struct.unpack_from("<4f", data, AMB_AMP)
    view_depth = struct.unpack_from("<f", data, AMB_VIEW_DEPTH)[0]
    deep = struct.unpack_from("<3f", data, AMB_DEEP)
    shallow = struct.unpack_from("<3f", data, AMB_SHALLOW)
    light = struct.unpack_from("<3f", data, AMB_LIGHT)
    if not all(map(_finite, (amp, choppiness, wave_size, damping, view_depth))):
        return None
    if not all(map(_finite, deep + shallow + light)):
        return None
    return {
        "address": address,
        "amplitude": amp,
        "choppiness": choppiness,
        "wave_size": wave_size,
        "damping": damping,
        "seed": struct.unpack_from("<I", data, AMB_AMP + 0x10)[0],
        "view_depth": view_depth,
        "deep": deep,
        "shallow": shallow,
        "light": light,
    }


def find_ambient(handle, docs, budget=DEFAULT_SCAN_BYTES):
    """Fallback: scan for WaveAmplitude 0.25 with ViewDepth 12.0 at +0x14, then validate.

    The anchor alone is ambiguous - one measured session held 23 ambient areas with these exact
    values - so every hit is checked for a unit LightDirection, plausible wave parameters and a
    document match.
    """
    amplitude = struct.pack("<f", ANCHOR_AMPLITUDE)
    view_depth = struct.pack("<f", ANCHOR_VIEW_DEPTH)
    candidates = []
    for address, data in walk(handle, scan_order(handle), budget):
        index = data.find(amplitude)
        while index >= 0:
            if data[index + 0x14:index + 0x18] == view_depth:
                base = address + index - AMB_AMP
                if base not in candidates:
                    candidates.append(base)
            index = data.find(amplitude, index + 1)
    validated = []
    for base in candidates:
        info = read_ambient(handle, base)
        if info is None:
            continue
        info["doc"], info["doc_how"], info["doc_count"], info["doc_dist"] = identify_doc(docs, info)
        info["unit_light"] = unit3(info["light"])
        if info["unit_light"] and info["doc"] is not None and info["wave_size"] > 0:
            validated.append(info)
    validated.sort(key=lambda c: (c["doc"] is None, not c["unit_light"]))
    return validated, len(candidates)


# --------------------------------------------------------------------------- main

def fail(reason):
    print(f"NO SESSION  {reason}")
    return 1


def main(argv):
    args = argv[1:]
    pid = None
    budget = DEFAULT_SCAN_BYTES
    no_scan = False
    force_scan = False
    chains = []

    if "-h" in args or "--help" in args:
        print(__doc__.strip())
        return 0

    index = 0
    while index < len(args):
        arg = args[index]
        if arg == "--no-scan":
            no_scan = True
        elif arg == "--scan":
            force_scan = True
        elif arg == "--full-scan":
            budget = None
        elif arg == "--scan-bytes":
            if index + 1 >= len(args):
                return fail("--scan-bytes needs a number")
            try:
                budget = int(args[index + 1], 0)
            except ValueError:
                return fail(f"--scan-bytes: {args[index + 1]!r} is not a number")
            index += 1
        elif arg == "--chain":
            if index + 1 >= len(args):
                return fail("--chain needs STATIC[,off,...][:size]")
            chains.append(args[index + 1])
            index += 1
        elif arg.isdigit():
            pid = int(arg)
        else:
            return fail(f"unknown argument {arg!r}")
        index += 1

    if EXE.lower() != "anno1800.exe":
        # The RVA chains documented at the top of this file are Anno 1800's. Reading another
        # executable at those offsets would produce plausible wrong numbers, so stop.
        return fail(f"NOT FOUND  live_read.py carries Anno 1800 RVAs; ANNO_EXE={EXE} is not supported")

    if pid is None:
        pid = find_anno_pid()
    if not pid:
        return fail(f"{EXE} is not running")

    base = module_base(pid)
    if base is None:
        return fail(f"{EXE} module not found in pid {pid}")

    handle = open_process(pid)
    try:
        if chains:
            print(f"pid {pid}   module base 0x{base:X}")
            return 0 if all(read_chain(handle, base, chain) for chain in chains) else 1
        return run(handle, base, pid, no_scan, force_scan, budget)
    finally:
        kernel32.CloseHandle(handle)


def read_chain(handle, base, spec):
    """--chain STATIC[,off1,off2,...][:size] - read-only pointer walk from a static in Anno1800.exe.

    STATIC is the exe VA of a pointer global (rebased by the live module base, so ASLR does not
    matter). Each offset is added to the pointer read so far and the qword there is read; the
    final address's qword (and `size` raw bytes when given) is printed. Every hop is printed, so a
    null link shows where the chain ends. Example (the ocean's cUnderwaterHeightMap source,
    sub_141d1a460): --chain 0x1462bc740,0x8,0xc0,0x8
    """
    body, _, size_text = spec.partition(":")
    parts = [p for p in body.split(",") if p]
    try:
        static = int(parts[0], 16)
        offsets = [int(p, 16) for p in parts[1:]]
        size = int(size_text, 0) if size_text else 0
    except ValueError:
        print(f"chain {spec}: not hex numbers")
        return False
    value = global_ptr(handle, base, static)
    print(f"chain {spec}")
    print(f"  [0x{static:X}] = {('0x%X' % value) if value is not None else 'unreadable'}")
    for offset in offsets:
        if not value:
            print(f"  stop: null/unreadable link before +0x{offset:X}")
            return True
        address = value + offset
        value = read_u64(handle, address)
        print(f"  [0x{address:X}] (+0x{offset:X}) = {('0x%X' % value) if value is not None else 'unreadable'}")
    if size and value:
        raw = read(handle, value, size)
        print(f"  {size} byte(s) at 0x{value:X}: {raw.hex() if raw else 'unreadable'}")
    return True


def run(handle, base, pid, no_scan, force_scan, budget):
    print(f"pid {pid}   module base 0x{base:X}")

    # ---- CEngineSettings -------------------------------------------------
    settings = global_ptr(handle, base, SETTINGS_GLOBAL)
    if not settings:
        return fail("DAT_1462bc5e8 is null (engine not initialised)")
    tier = read(handle, settings + TIER_OFFSET, TIER_LOD + 0x20)
    if not tier or len(tier) < TIER_LOD + 0x14:
        return fail(f"CEngineSettings 0x{settings:X} is unreadable")
    view = struct.unpack_from("<f", tier, TIER_VIEW)[0]
    lod = struct.unpack_from("<5f", tier, TIER_LOD)
    if not _finite(view) or view <= 0 or not all(_finite(x) and x > 0 for x in lod):
        return fail(f"CEngineSettings 0x{settings:X} looks uninitialised (view {view!r})")
    print(f"CEngineSettings  0x{settings:X}   view {view:g}   "
          f"LOD {'/'.join(f'{x:g}' for x in lod)}")

    docs = load_ambient_docs()

    # ---- CAmbientSettings ------------------------------------------------
    ambient = None
    chain_note = None
    engine = global_ptr(handle, base, RENDER_GLOBAL)
    manager = read_u64(handle, engine + AMB_MANAGER_OFFSET) if engine else None
    if manager:
        info = read_ambient(handle, manager + AMB_OFFSET)
        if info and unit3(info["light"]) and info["view_depth"] > 0:
            info["doc"], info["doc_how"], info["doc_count"], info["doc_dist"] = \
                identify_doc(docs, info)
            info["source"] = "*(*(0x1462bc7d0)+0x4d60)+0x1048"
            ambient = info
        else:
            chain_note = f"chain 0x{manager + AMB_OFFSET:X} failed validation"
    else:
        chain_note = "render global 0x1462bc7d0 unresolved"

    if ambient is None:
        print(f"NOTE  ambient chain: {chain_note}; falling back to anchor scan")
        found, seen = find_ambient(handle, docs, budget)
        if found:
            ambient = found[0]
            ambient["source"] = f"scan ({len(found)} validated of {seen} anchors)"
            if len(found) > 1:
                others = ", ".join(f"0x{c['address']:X}" for c in found[1:5])
                print(f"NOTE  {len(found)} ambient areas match the anchor; using the first. "
                      f"Also: {others}")
    if ambient is None:
        return fail("CAmbientSettings not resolved (no session loaded?)")

    doc = ambient.get("doc")
    if doc:
        how = ambient.get("doc_how")
        suffix = ""
        if how == "light":
            suffix = f" (LightDirection match, {ambient['doc_count']} doc(s) share it)"
        elif how == "water":
            suffix = f" (nearest water colours, max delta {ambient['doc_dist']:.4f})"
        name = doc["name"] + suffix
    else:
        name = "no shipped match"
    print(f"CAmbientSettings 0x{ambient['address']:X}   doc {name}")
    print(f"  wave amp {ambient['amplitude']:g} chop {ambient['choppiness']:g} "
          f"size {ambient['wave_size']:g} damping {ambient['damping']:g} "
          f"seed {ambient['seed']} viewdepth {ambient['view_depth']:g}")
    print(f"  +0x6F8 light    ({ambient['light'][0]:9.6f}, {ambient['light'][1]:9.6f}, "
          f"{ambient['light'][2]:9.6f})  |v| {norm3(ambient['light']):.6f}")
    print(f"  +0xB54 deep     ({ambient['deep'][0]:9.6f}, {ambient['deep'][1]:9.6f}, "
          f"{ambient['deep'][2]:9.6f})")
    print(f"  +0xB60 shallow  ({ambient['shallow'][0]:9.6f}, {ambient['shallow'][1]:9.6f}, "
          f"{ambient['shallow'][2]:9.6f})")
    if doc:
        delta = max(max(abs(a - b) for a, b in zip(doc["deep"], ambient["deep"])),
                    max(abs(a - b) for a, b in zip(doc["shallow"], ambient["shallow"])))
        print(f"  doc water      deep {doc['deep']} shallow {doc['shallow']}  "
              f"(max delta {delta:.6f})")

    if no_scan:
        print("cbPerFrame       skipped (--no-scan)")
        return 0

    # ---- cbPerFrame ------------------------------------------------------
    block = None
    frame = global_ptr(handle, base, FRAME_GLOBAL)
    if frame:
        candidate = frame + CB_OFFSET
        info = read_frame(handle, candidate)
        if info and info["norm_ok"] and info["inverse_ok"]:
            block = candidate
        else:
            print(f"NOTE  cbPerFrame chain 0x{candidate:X} not initialised")
    else:
        print("NOTE  DAT_1462bc5f8 is null")

    scan_hits = None
    if block is None or force_scan:
        started = time.time()
        strict, relaxed, scanned, truncated = find_cbperframe(handle, budget)
        elapsed = time.time() - started
        scan_hits = strict + relaxed
        print(f"scan  {scanned / 2**30:.2f} GB in {elapsed:.1f}s   "
              f"{len(strict)} strict / {len(relaxed)} relaxed hit(s)"
              f"{'   (budget reached)' if truncated else ''}")
        for hit, vec in scan_hits[:5]:
            print(f"  candidate block 0x{hit - BLOCK_DIR:X}  dir "
                  f"({vec[0]:9.6f}, {vec[1]:9.6f}, {vec[2]:9.6f})")
        if block is None:
            if not scan_hits:
                extra = (f" within the {scanned / 2**30:.1f} GB budget; try --full-scan"
                         if truncated else "")
                return fail("cbPerFrame not found by signature" + extra)
            block = scan_hits[0][0] - BLOCK_DIR

    info = read_frame(handle, block)
    if info is None:
        return fail(f"cbPerFrame 0x{block:X} is unreadable")
    owner = block - CB_OFFSET
    print(f"cbPerFrame       0x{block:X}   (0x390 object 0x{owner:X} + 0x60)")
    print(f"  +0x130 cLgtDirection    ({info['dir'][0]:9.6f}, {info['dir'][1]:9.6f}, "
          f"{info['dir'][2]:9.6f}, {info['dir_w']:g})")
    print(f"  +0x140 cLgtDirectionInv ({info['inv'][0]:9.6f}, {info['inv'][1]:9.6f}, "
          f"{info['inv'][2]:9.6f}, {info['inv_w']:g})   "
          f"{'exact negation' if info['inverse_ok'] else 'NOT the negation'}")
    print(f"  +0x170 cLgtAmbient      ({info['ambient'][0]:9.6f}, {info['ambient'][1]:9.6f}, "
          f"{info['ambient'][2]:9.6f}, {info['ambient'][3]:g})")
    print(f"  +0x180 cLgtDiffuse      ({info['diffuse'][0]:9.6f}, {info['diffuse'][1]:9.6f}, "
          f"{info['diffuse'][2]:9.6f}, {info['diffuse'][3]:g})")
    return 0


def read_frame(handle, block):
    data = read(handle, block, CB_SIZE)
    if not data or len(data) < BLOCK_DIFFUSE + 0x10:
        return None
    direction = struct.unpack_from("<4f", data, BLOCK_DIR)
    inverse = struct.unpack_from("<4f", data, BLOCK_DIR_INV)
    ambient = struct.unpack_from("<4f", data, BLOCK_AMBIENT)
    diffuse = struct.unpack_from("<4f", data, BLOCK_DIFFUSE)
    if not all(map(_finite, direction + inverse + ambient + diffuse)):
        return None
    return {
        "dir": direction[:3], "dir_w": direction[3],
        "inv": inverse[:3], "inv_w": inverse[3],
        "ambient": ambient, "diffuse": diffuse,
        "inverse_ok": all(inverse[i] == -direction[i] for i in range(3)),
        "norm_ok": abs(norm3(direction[:3]) - 1.0) <= 2e-3,
    }


if __name__ == "__main__":
    sys.exit(main(sys.argv))
