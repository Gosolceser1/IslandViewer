"""Read-only snapshot of the running game's terrain/render state (Anno1800.exe).

No debugger, no injection, no writes: OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION) and
small ReadProcessMemory calls only. Every address below is an exe address at image base
0x140000000, rebased to the running module (ASLR is on, `pe` reports high-entropy VA).

  python -I tools/annore/live_state.py [--json out.json] [--max-nodes N]

Sources of every offset (decoded, see the docs named):
  settings  [0x1462bc5e8]  +0x164 bake budget, +0xb0 factor      ENGINE-TERRAIN-BAKE-ARRAYS.md 1.3
                           +0x16c LOD bias, +0x170 chunk budget   ENGINE-TERRAIN-SCENE-GRAPH.md 2.1
                           +0x70 Present sync interval            subI (Present(settings+0x70, 0))
  gfx       [0x1462bc5e0]  +0x18 viewport h, +0x1c viewport w     GetTerrainLodPixelScale 0x141de3b60
  camera    [0x1462bc808]  +0x10/+0x14/+0x18 position, +0x3c near, +0x13c FOV   CreateTerrainQuadNode
  bake      [0x1462bc758]  +0x50..+0x68 the four arrays (array object +0xb2 = u16 slice count),
                           +0x70/+0x78 free-slice vector<int> begin/end   BAKE-ARRAYS 1.5
  groups    [0x1462bc670]  +0x118 + g*0x10 = 7 std::map {_Myhead, _Mysize}   SCENE-GRAPH 1
            map node: _Left +0x00, _Parent +0x08, _Right +0x10, _Isnil +0x19, key (island*) +0x20,
                      vector<node*> +0x28/+0x30   (MSVC std::map layout, INFERRED from the
                      TreeMapFindOrInsert 0x141e04be0 use; key/vector offsets per SCENE-GRAPH 1)
  quad node (0xb8):  +0x00 chunk*, +0x0c visibility bits, +0x10 P      CreateTerrainQuadNode
                     level = (chunk+0x2c >> 22) & 0xf                   0x141de2fe3..2fea
                     bake slice = (chunk+0x20)->+0x2c, -1 = none        DrawTerrainNode 0x141de53c4
"""
import argparse
import ctypes
import ctypes.wintypes as wt
import json
import os
import struct
import sys

IMAGE_BASE = 0x140000000

# The process this tool reads. ANNO_EXE exists so a second game is named, not guessed; the RVAs
# below are Anno 1800's, so snapshot() refuses any other executable instead of reading its memory
# at 1800 offsets.
EXE = os.environ.get("ANNO_EXE") or "Anno1800.exe"
k32 = ctypes.WinDLL("kernel32", use_last_error=True)
PROCESS_VM_READ, PROCESS_QUERY_INFORMATION = 0x0010, 0x0400
TH32CS_SNAPPROCESS, TH32CS_SNAPMODULE, TH32CS_SNAPMODULE32 = 0x2, 0x8, 0x10


class PROCESSENTRY32W(ctypes.Structure):
    _fields_ = [("dwSize", wt.DWORD), ("cntUsage", wt.DWORD), ("th32ProcessID", wt.DWORD),
                ("th32DefaultHeapID", ctypes.c_void_p), ("th32ModuleID", wt.DWORD), ("cntThreads", wt.DWORD),
                ("th32ParentProcessID", wt.DWORD), ("pcPriClassBase", ctypes.c_long), ("dwFlags", wt.DWORD),
                ("szExeFile", ctypes.c_wchar * 260)]


class MODULEENTRY32W(ctypes.Structure):
    _fields_ = [("dwSize", wt.DWORD), ("th32ModuleID", wt.DWORD), ("th32ProcessID", wt.DWORD),
                ("GlblcntUsage", wt.DWORD), ("ProccntUsage", wt.DWORD), ("modBaseAddr", ctypes.c_void_p),
                ("modBaseSize", wt.DWORD), ("hModule", wt.HMODULE), ("szModule", ctypes.c_wchar * 256),
                ("szExePath", ctypes.c_wchar * 260)]


k32.CreateToolhelp32Snapshot.restype = wt.HANDLE
k32.OpenProcess.restype = wt.HANDLE
k32.ReadProcessMemory.argtypes = [wt.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]


def find_game():
    snap = k32.CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0)
    e = PROCESSENTRY32W(); e.dwSize = ctypes.sizeof(e)
    pid = None
    ok = k32.Process32FirstW(snap, ctypes.byref(e))
    while ok:
        if e.szExeFile.lower() == EXE.lower():
            pid = e.th32ProcessID
        ok = k32.Process32NextW(snap, ctypes.byref(e))
    k32.CloseHandle(snap)
    if pid is None:
        return None, None
    snap = k32.CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, pid)
    m = MODULEENTRY32W(); m.dwSize = ctypes.sizeof(m)
    base = None
    ok = k32.Module32FirstW(snap, ctypes.byref(m))
    while ok:
        if m.szModule.lower() == EXE.lower():
            base = m.modBaseAddr
            break
        ok = k32.Module32NextW(snap, ctypes.byref(m))
    k32.CloseHandle(snap)
    return pid, base


class Mem:
    def __init__(self, pid, base):
        self.h = k32.OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, False, pid)
        if not self.h:
            raise OSError(f"OpenProcess failed ({ctypes.get_last_error()})")
        self.delta = base - IMAGE_BASE

    def read(self, addr, n):
        buf = ctypes.create_string_buffer(n)
        got = ctypes.c_size_t()
        if not addr or not k32.ReadProcessMemory(self.h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) or got.value != n:
            return None
        return buf.raw

    def u64(self, a):
        b = self.read(a, 8); return struct.unpack("<Q", b)[0] if b else None

    def u32(self, a):
        b = self.read(a, 4); return struct.unpack("<I", b)[0] if b else None

    def i32(self, a):
        b = self.read(a, 4); return struct.unpack("<i", b)[0] if b else None

    def u16(self, a):
        b = self.read(a, 2); return struct.unpack("<H", b)[0] if b else None

    def f32(self, a):
        b = self.read(a, 4); return round(struct.unpack("<f", b)[0], 6) if b else None

    def u8(self, a):
        b = self.read(a, 1); return b[0] if b else None

    def glob(self, exe_addr):
        """Pointer stored in an exe global (rebased)."""
        return self.u64(exe_addr + self.delta)


def walk_map(mem, head, limit):
    """In-order walk of an MSVC std::map red-black tree; yields node addresses."""
    root = mem.u64(head + 0x08)  # head->_Parent is the root
    out, stack, node, guard = [], [], root, 0
    while (stack or (node and node != head)) and guard < limit:
        while node and node != head and mem.u8(node + 0x19) == 0:
            stack.append(node)
            node = mem.u64(node + 0x00)
        if not stack:
            break
        node = stack.pop()
        out.append(node)
        guard += 1
        node = mem.u64(node + 0x10)
    return out


def wait_for_live_lists(mem, sc, timeout_s):
    """Poll until some scene-group vector has end > begin, i.e. the engine is inside the frame that
    filled the lists. Returns the number of polls, or None on timeout."""
    import time
    deadline = time.perf_counter() + timeout_s
    polls = 0
    while time.perf_counter() < deadline:
        polls += 1
        for g in range(7):
            head = mem.u64(sc + 0x118 + g * 0x10)
            root = mem.u64(head + 0x08) if head else None
            if root and root != head:
                vb, ve = mem.u64(root + 0x28), mem.u64(root + 0x30)
                if vb and ve and ve > vb:
                    return polls
    return None


def snapshot(max_nodes, sync_s=0.0):
    if EXE.lower() != "anno1800.exe":
        return {"error": f"NOT FOUND  live_state.py carries Anno 1800 RVAs; ANNO_EXE={EXE} is not supported"}
    pid, base = find_game()
    if pid is None:
        return {"error": f"NOT FOUND  {EXE} is not running"}
    if base is None:
        return {"error": f"NOT FOUND  module base of {EXE} (pid {pid}); run from the same user"}
    mem = Mem(pid, base)
    s = {"pid": pid, "module_base": hex(base), "aslr_delta": hex(mem.delta)}

    st = mem.glob(0x1462bc5e8)
    s["settings"] = None if not st else {
        "ptr": hex(st), "bake_budget_+0x164": mem.u32(st + 0x164), "bake_factor_+0xb0": mem.f32(st + 0xb0),
        "lod_bias_+0x16c": mem.f32(st + 0x16c), "chunk_budget_+0x170": mem.u32(st + 0x170),
        "present_sync_+0x70": mem.u32(st + 0x70),
        # Reflection targets (FUN_141ec3b70): created when +0xec or +0xed != 0, size factor +0xf0.
        "refl_flag_+0xec": mem.u8(st + 0xec), "refl_flag_+0xed": mem.u8(st + 0xed), "refl_scale_+0xf0": mem.f32(st + 0xf0),
        "quality_+0x4c..+0x7c": [mem.u32(st + 0x4c + 4 * i) for i in range(13)]}

    # Archive object and its debug resource tracker (docs/anno1800/audit/MODLOADER-SIGNATURES-2026-11-07.md):
    # archive+0x10a = (tracker != 0) at construction (FUN_14007c8d0), which turns on the
    # "READ (R): '<path>'" file-access trace. Static code has no creator for the tracker.
    archive, tracker = mem.glob(0x1462bc1b8), mem.glob(0x1462bc1b0)
    s["file_trace"] = {"archive": hex(archive) if archive else None, "tracker_0x1462bc1b0": hex(tracker) if tracker else None,
                       "archive_+0x10a_trace_on": mem.u8(archive + 0x10a) if archive else None}
    gfx = mem.glob(0x1462bc5e0)
    s["viewport"] = None if not gfx else {"w_+0x18": mem.u32(gfx + 0x18), "h_+0x1c": mem.u32(gfx + 0x1c)}  # live: +0x18 = 3840 on a 3840x2160 screen

    cam = mem.glob(0x1462bc808)
    s["camera"] = None if not cam else {
        "pos": [mem.f32(cam + 0x10), mem.f32(cam + 0x14), mem.f32(cam + 0x18)],
        "near_+0x3c": mem.f32(cam + 0x3c), "fov_+0x13c": mem.f32(cam + 0x13c)}

    bk = mem.glob(0x1462bc758)
    if bk:
        arrays = []
        for i, name in enumerate(("Diffuse", "Height", "Spec", "Normal")):
            obj = mem.u64(bk + 0x50 + i * 8)
            arrays.append({"name": name, "obj": hex(obj) if obj else None, "slices_+0xb2": mem.u16(obj + 0xb2) if obj else None})
        b, e = mem.u64(bk + 0x70), mem.u64(bk + 0x78)
        free = (e - b) // 4 if b and e and e >= b else None
        n = arrays[0]["slices_+0xb2"]
        s["bake"] = {"ptr": hex(bk), "arrays": arrays, "free_slices": free,
                     "used_slices": (n - free) if n is not None and free is not None else None}
    else:
        s["bake"] = None

    sc = mem.glob(0x1462bc670)
    groups = []
    s["sync"] = None
    if sc:
        # Phase 1 (no timing): the map trees and their island keys are persistent.
        trees = []
        for g in range(7):
            head, size = mem.u64(sc + 0x118 + g * 0x10), mem.u64(sc + 0x120 + g * 0x10)
            mnodes = walk_map(mem, head, 4096) if head and size and size < 4096 else []
            trees.append((g, size, [(mn, mem.u64(mn + 0x20)) for mn in mnodes]))
        # Phase 2 (inside one frame): only begin/end and the pointer arrays, one read each. The
        # engine clears the lists after the frame (ResetTerrainSceneLists), and a field-by-field
        # walk is slower than a 5 ms frame, so everything per-frame is grabbed here first.
        live = False
        if sync_s > 0:
            polls = wait_for_live_lists(mem, sc, sync_s)
            live = polls is not None
            s["sync"] = {"polls": polls, "caught_live_frame": live}
        grabbed = []
        for g, size, mnodes in trees:
            lists = []
            for mn, island in mnodes:
                hdr = mem.read(mn + 0x28, 24)
                if not hdr:
                    continue
                vb, ve, vc = struct.unpack("<QQQ", hdr)
                n = (ve - vb) // 8 if vb and ve >= vb else 0
                stale = False
                if n == 0 and not live and vb and vc > vb:
                    n, stale = min((vc - vb) // 8, 4096), True
                raw = mem.read(vb, n * 8) if n else b""
                lists.append((island, stale, struct.unpack(f"<{len(raw) // 8}Q", raw) if raw else ()))
            grabbed.append((g, size, lists))
        # Phase 3 (no timing): decode the quad nodes, which persist between frames.
        for g, size, lists in grabbed:
            entry = {"group": g, "islands": size, "nodes": [], "stale": any(st for _, st, _ in lists)}
            for island, stale, ptrs in lists:
                for node in ptrs[:max_nodes]:
                    if not node or mem.read(node, 0x18) is None:
                        continue
                    chunk = mem.u64(node)
                    page = mem.u64(chunk + 0x20) if chunk else None
                    lvl_raw = mem.u32(chunk + 0x2c) if chunk else None
                    vis = mem.u32(node + 0x0c)
                    entry["nodes"].append({
                        "island": hex(island) if island else None, "node": hex(node),
                        "level": ((lvl_raw >> 22) & 0xF) if lvl_raw is not None else None,
                        "P_+0x10": mem.f32(node + 0x10),
                        "vis_+0x0c": hex(vis) if vis is not None else None,
                        "bake_slice": mem.i32(page + 0x2c) if page else None})
            groups.append(entry)
    s["groups"] = groups if sc else None
    return s


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--json")
    ap.add_argument("--max-nodes", type=int, default=2000)
    ap.add_argument("--sync", type=float, default=0.0, help="poll up to N s for a frame whose lists are filled")
    a = ap.parse_args()
    s = snapshot(a.max_nodes, a.sync)
    if "error" in s:
        print(s["error"]); return 1
    print(f"game pid {s['pid']}  base {s['module_base']}  (exe address + {s['aslr_delta']})")
    if s.get("sync") is not None:
        print(f"sync      {s['sync']}")
    for k in ("file_trace", "settings", "viewport", "camera"):
        print(f"{k:9s} {s[k]}")
    if s["bake"]:
        b = s["bake"]
        print(f"bake      arrays {[ (x['name'], x['slices_+0xb2']) for x in b['arrays']]}  free {b['free_slices']}  used {b['used_slices']}")
    for g in s["groups"] or []:
        nodes = g["nodes"]
        levels = {}
        for n in nodes:
            levels[n["level"]] = levels.get(n["level"], 0) + 1
        baked = sum(1 for n in nodes if (n["bake_slice"] or -1) >= 0)
        print(f"group {g['group']}  islands {g['islands']}  nodes {len(nodes)}{' (last frame, stale)' if g.get('stale') else ''}  by level {dict(sorted((k, v) for k, v in levels.items() if k is not None))}  with bake slice {baked}")
    if a.json:
        with open(a.json, "w", encoding="utf-8") as f:
            json.dump(s, f, indent=1)
        print(f"json {a.json}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
