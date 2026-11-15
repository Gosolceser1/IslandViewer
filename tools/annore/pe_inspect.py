"""pe_inspect.py - read-only PE facts for an Anno executable without Ghidra (mmap, no full-file read).

    python pe_inspect.py [exe] [--json]

Reports: machine, timestamp, entry, image base, subsystem; DllCharacteristics hardening flags
(ASLR / high-entropy VA / DEP / CFG / no-SEH / AppContainer); load config (security cookie, CFG
check/dispatch pointers, GuardFlags, CF function table and count); the Authenticode certificate
directory (presence, size, WIN_CERTIFICATE header; signatures are NOT verified); imports per DLL with
a pefile-compatible import hash. Every value is read from the header bytes; nothing is assumed.
"""

from __future__ import annotations

import hashlib
import json
import mmap
import os
import struct
import sys
import time

# The repository's convention is `python -I`, which drops the script directory from sys.path, so
# the shared resolver (tools/gameroot.py) is added explicitly.
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import gameroot  # noqa: E402

def _default_exe():
    """The installed game's exe, resolved by the shared tools/gameroot.py (no typed path)."""
    try:
        profile = gameroot.find_profile(os.environ.get("ANNO_PROFILE"))
        return gameroot.executable(profile) or ""
    except (FileNotFoundError, ValueError):
        # No install, or an ANNO_PROFILE the resolver does not know: the caller prints NOT FOUND.
        return ""


DEFAULT_EXE = _default_exe()
DLLCHAR = {
    0x0020: "HIGH_ENTROPY_VA", 0x0040: "DYNAMIC_BASE (ASLR)", 0x0080: "FORCE_INTEGRITY",
    0x0100: "NX_COMPAT (DEP)", 0x0200: "NO_ISOLATION", 0x0400: "NO_SEH", 0x0800: "NO_BIND",
    0x1000: "APPCONTAINER", 0x2000: "WDM_DRIVER", 0x4000: "GUARD_CF (CFG)", 0x8000: "TERMINAL_SERVER_AWARE",
}
GUARD = {
    0x100: "CF_INSTRUMENTED", 0x200: "CFW_INSTRUMENTED", 0x400: "CF_FUNCTION_TABLE_PRESENT",
    0x800: "SECURITY_COOKIE_UNUSED", 0x1000: "PROTECT_DELAYLOAD_IAT", 0x2000: "DELAYLOAD_IAT_IN_ITS_OWN_SECTION",
    0x4000: "CF_EXPORT_SUPPRESSION_INFO_PRESENT", 0x8000: "CF_ENABLE_EXPORT_SUPPRESSION",
    0x10000: "CF_LONGJUMP_TABLE_PRESENT", 0x100000: "EH_CONTINUATION_TABLE_PRESENT",
}


class PE:
    def __init__(self, path):
        self.path = path
        self.fh = open(path, "rb")
        self.mm = mmap.mmap(self.fh.fileno(), 0, access=mmap.ACCESS_READ)
        m = self.mm
        if m[:2] != b"MZ":
            raise ValueError("not an MZ file")
        self.lfanew = struct.unpack_from("<I", m, 0x3C)[0]
        if m[self.lfanew:self.lfanew + 4] != b"PE\0\0":
            raise ValueError("no PE signature")
        coff = self.lfanew + 4
        (self.machine, self.nsections, self.timestamp, _, _, self.opt_size, self.characteristics) = \
            struct.unpack_from("<HHIIIHH", m, coff)
        self.opt = coff + 20
        self.magic = struct.unpack_from("<H", m, self.opt)[0]
        pe32p = self.magic == 0x20B
        self.entry_rva = struct.unpack_from("<I", m, self.opt + 16)[0]
        self.image_base = struct.unpack_from("<Q" if pe32p else "<I", m, self.opt + (24 if pe32p else 28))[0]
        self.subsystem, self.dllchar = struct.unpack_from("<HH", m, self.opt + 68)
        dd = self.opt + (112 if pe32p else 96)
        self.dirs = [struct.unpack_from("<II", m, dd + 8 * i) for i in range(16)]
        self.sections = []
        sec = self.opt + self.opt_size
        for i in range(self.nsections):
            o = sec + 40 * i
            name = m[o:o + 8].rstrip(b"\0").decode("latin1")
            vsize, va, rsize, raw = struct.unpack_from("<IIII", m, o + 8)
            self.sections.append((name, va, vsize, raw, rsize))
        self.pe32p = pe32p

    def off(self, rva):
        for name, va, vsize, raw, rsize in self.sections:
            if va <= rva < va + max(vsize, rsize):
                return raw + (rva - va)
        return None

    def cstr(self, rva, limit=512):
        o = self.off(rva)
        if o is None:
            return None
        end = self.mm.find(b"\0", o, o + limit)
        return self.mm[o:end if end >= 0 else o + limit].decode("latin1")

    def imports(self):
        rva, size = self.dirs[1]
        out = []
        o = self.off(rva) if rva else None
        while o is not None:
            ilt, _, _, name_rva, iat = struct.unpack_from("<IIIII", self.mm, o)
            if not (ilt or name_rva or iat):
                break
            dll = self.cstr(name_rva) or "?"
            funcs = []
            p = self.off(ilt or iat)
            step = 8 if self.pe32p else 4
            flag = 1 << (63 if self.pe32p else 31)
            while p is not None:
                v = struct.unpack_from("<Q" if self.pe32p else "<I", self.mm, p)[0]
                if v == 0:
                    break
                if v & flag:
                    funcs.append(f"ord{v & 0xFFFF}")
                else:
                    funcs.append(self.cstr((v & 0x7FFFFFFF) + 2) or "?")
                p += step
            out.append((dll, funcs))
            o += 20
        return out

    def imphash(self, imports):
        parts = []
        for dll, funcs in imports:
            base = dll.lower().rsplit(".", 1)[0] if dll.lower().endswith((".dll", ".ocx", ".sys")) else dll.lower()
            for fn in funcs:
                parts.append(f"{base}.{fn.lower()}")
        return hashlib.md5(",".join(parts).encode()).hexdigest()

    def load_config(self):
        rva, size = self.dirs[10]
        o = self.off(rva) if rva else None
        if o is None or not self.pe32p:
            return None
        m = self.mm
        sz = struct.unpack_from("<I", m, o)[0]
        q = lambda off: struct.unpack_from("<Q", m, o + off)[0] if off + 8 <= sz else None  # noqa: E731
        d = lambda off: struct.unpack_from("<I", m, o + off)[0] if off + 4 <= sz else None  # noqa: E731
        gf = d(0x90)
        return {
            "size": sz,
            "security_cookie": q(0x58),
            "se_handler_table": q(0x60),
            "guard_cf_check_function": q(0x70),
            "guard_cf_dispatch_function": q(0x78),
            "guard_cf_function_table": q(0x80),
            "guard_cf_function_count": q(0x88),
            "guard_flags": gf,
            "guard_flags_named": [n for b, n in GUARD.items() if gf and gf & b],
        }

    def certificate(self):
        off, size = self.dirs[4]  # a FILE offset, not an RVA
        if not off:
            return None
        length, rev, ctype = struct.unpack_from("<IHH", self.mm, off)
        return {"file_offset": off, "size": size, "first_entry_length": length,
                "revision": hex(rev), "type": {2: "PKCS_SIGNED_DATA"}.get(ctype, hex(ctype)),
                "verified": False}


def main(argv):
    as_json = "--json" in argv
    pos = [a for a in argv if a != "--json"]
    path = pos[0] if pos else DEFAULT_EXE
    if not path:
        print("NOT FOUND  no exe given and no ANNO_GAME_DIR/ANNO1800_DIR with Bin/Win64/<exe>")
        return 2
    pe = PE(path)
    imps = pe.imports()
    res = {
        "file": path,
        "file_bytes": os.path.getsize(path),
        "machine": hex(pe.machine),
        "timestamp": time.strftime("%Y-%m-%d %H:%M:%S", time.gmtime(pe.timestamp)),
        "image_base": hex(pe.image_base),
        "entry": hex(pe.image_base + pe.entry_rva),
        "subsystem": pe.subsystem,
        "dll_characteristics": hex(pe.dllchar),
        "hardening": [n for b, n in DLLCHAR.items() if pe.dllchar & b],
        "load_config": pe.load_config(),
        "certificate": pe.certificate(),
        "sections": [{"name": n, "va": hex(pe.image_base + va), "vsize": vs, "raw": rs} for n, va, vs, _, rs in pe.sections],
        "import_dlls": len(imps),
        "import_functions": sum(len(f) for _, f in imps),
        "imphash": pe.imphash(imps),
    }
    if as_json:
        print(json.dumps(res, indent=1, default=lambda v: hex(v) if isinstance(v, int) else str(v)))
        return 0
    for k, v in res.items():
        if k == "sections":
            continue
        if isinstance(v, dict):
            print(f"{k}:")
            for kk, vv in v.items():
                print(f"  {kk}: {hex(vv) if isinstance(vv, int) and vv > 9 else vv}")
        else:
            print(f"{k}: {v}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
