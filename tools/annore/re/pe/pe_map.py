"""Static PE map of Anno1800.exe -- stdlib only.

Every number printed here is read from the file named on the command line.
Usage:
    python pe_map.py <exe> --out <dir>

Writes <dir>/pe_map.json, <dir>/engine-exports.tsv, <dir>/engine-imports.tsv,
<dir>/engine-delay-imports.tsv (only when delay imports exist) and prints a summary.
"""
import argparse
import collections
import hashlib
import json
import mmap
import os
import struct
import sys
import time


# ---------------------------------------------------------------- constants

MACHINE = {
    0x014C: "IMAGE_FILE_MACHINE_I386",
    0x0162: "IMAGE_FILE_MACHINE_R3000",
    0x0166: "IMAGE_FILE_MACHINE_R4000",
    0x0168: "IMAGE_FILE_MACHINE_R10000",
    0x0169: "IMAGE_FILE_MACHINE_WCEMIPSV2",
    0x0184: "IMAGE_FILE_MACHINE_ALPHA",
    0x01A2: "IMAGE_FILE_MACHINE_SH3",
    0x01A3: "IMAGE_FILE_MACHINE_SH3DSP",
    0x01A4: "IMAGE_FILE_MACHINE_SH3E",
    0x01A6: "IMAGE_FILE_MACHINE_SH4",
    0x01A8: "IMAGE_FILE_MACHINE_SH5",
    0x01C0: "IMAGE_FILE_MACHINE_ARM",
    0x01C2: "IMAGE_FILE_MACHINE_THUMB",
    0x01C4: "IMAGE_FILE_MACHINE_ARMNT",
    0x01D3: "IMAGE_FILE_MACHINE_AM33",
    0x01F0: "IMAGE_FILE_MACHINE_POWERPC",
    0x01F1: "IMAGE_FILE_MACHINE_POWERPCFP",
    0x0200: "IMAGE_FILE_MACHINE_IA64",
    0x0266: "IMAGE_FILE_MACHINE_MIPS16",
    0x0284: "IMAGE_FILE_MACHINE_ALPHA64",
    0x0366: "IMAGE_FILE_MACHINE_MIPSFPU",
    0x0466: "IMAGE_FILE_MACHINE_MIPSFPU16",
    0x0520: "IMAGE_FILE_MACHINE_TRICORE",
    0x0CEF: "IMAGE_FILE_MACHINE_CEF",
    0x0EBC: "IMAGE_FILE_MACHINE_EBC",
    0x8664: "IMAGE_FILE_MACHINE_AMD64",
    0x9041: "IMAGE_FILE_MACHINE_M32R",
    0xAA64: "IMAGE_FILE_MACHINE_ARM64",
    0xC0EE: "IMAGE_FILE_MACHINE_CEE",
}

COFF_FLAGS = [
    (0x0001, "IMAGE_FILE_RELOCS_STRIPPED"),
    (0x0002, "IMAGE_FILE_EXECUTABLE_IMAGE"),
    (0x0004, "IMAGE_FILE_LINE_NUMS_STRIPPED"),
    (0x0008, "IMAGE_FILE_LOCAL_SYMS_STRIPPED"),
    (0x0010, "IMAGE_FILE_AGGRESSIVE_WS_TRIM"),
    (0x0020, "IMAGE_FILE_LARGE_ADDRESS_AWARE"),
    (0x0080, "IMAGE_FILE_BYTES_REVERSED_LO"),
    (0x0100, "IMAGE_FILE_32BIT_MACHINE"),
    (0x0200, "IMAGE_FILE_DEBUG_STRIPPED"),
    (0x0400, "IMAGE_FILE_REMOVABLE_RUN_FROM_SWAP"),
    (0x0800, "IMAGE_FILE_NET_RUN_FROM_SWAP"),
    (0x1000, "IMAGE_FILE_SYSTEM"),
    (0x2000, "IMAGE_FILE_DLL"),
    (0x4000, "IMAGE_FILE_UP_SYSTEM_ONLY"),
    (0x8000, "IMAGE_FILE_BYTES_REVERSED_HI"),
]

DLL_FLAGS = [
    (0x0020, "IMAGE_DLLCHARACTERISTICS_HIGH_ENTROPY_VA"),
    (0x0040, "IMAGE_DLLCHARACTERISTICS_DYNAMIC_BASE"),
    (0x0080, "IMAGE_DLLCHARACTERISTICS_FORCE_INTEGRITY"),
    (0x0100, "IMAGE_DLLCHARACTERISTICS_NX_COMPAT"),
    (0x0200, "IMAGE_DLLCHARACTERISTICS_NO_ISOLATION"),
    (0x0400, "IMAGE_DLLCHARACTERISTICS_NO_SEH"),
    (0x0800, "IMAGE_DLLCHARACTERISTICS_NO_BIND"),
    (0x1000, "IMAGE_DLLCHARACTERISTICS_APPCONTAINER"),
    (0x2000, "IMAGE_DLLCHARACTERISTICS_WDM_DRIVER"),
    (0x4000, "IMAGE_DLLCHARACTERISTICS_GUARD_CF"),
    (0x8000, "IMAGE_DLLCHARACTERISTICS_TERMINAL_SERVER_AWARE"),
]

SECTION_FLAGS = [
    (0x00000008, "IMAGE_SCN_TYPE_NO_PAD"),
    (0x00000020, "IMAGE_SCN_CNT_CODE"),
    (0x00000040, "IMAGE_SCN_CNT_INITIALIZED_DATA"),
    (0x00000080, "IMAGE_SCN_CNT_UNINITIALIZED_DATA"),
    (0x00000100, "IMAGE_SCN_LNK_OTHER"),
    (0x00000200, "IMAGE_SCN_LNK_INFO"),
    (0x00000800, "IMAGE_SCN_LNK_REMOVE"),
    (0x00001000, "IMAGE_SCN_LNK_COMDAT"),
    (0x00004000, "IMAGE_SCN_NO_DEFER_SPEC_EXC"),
    (0x00008000, "IMAGE_SCN_GPREL"),
    (0x00020000, "IMAGE_SCN_MEM_PURGEABLE"),
    (0x00040000, "IMAGE_SCN_MEM_LOCKED"),
    (0x00080000, "IMAGE_SCN_MEM_PRELOAD"),
    (0x01000000, "IMAGE_SCN_LNK_NRELOC_OVFL"),
    (0x02000000, "IMAGE_SCN_MEM_DISCARDABLE"),
    (0x04000000, "IMAGE_SCN_MEM_NOT_CACHED"),
    (0x08000000, "IMAGE_SCN_MEM_NOT_PAGED"),
    (0x10000000, "IMAGE_SCN_MEM_SHARED"),
    (0x20000000, "IMAGE_SCN_MEM_EXECUTE"),
    (0x40000000, "IMAGE_SCN_MEM_READ"),
    (0x80000000, "IMAGE_SCN_MEM_WRITE"),
]
SECTION_ALIGN = {
    1: "1 byte", 2: "2 bytes", 3: "4 bytes", 4: "8 bytes", 5: "16 bytes",
    6: "32 bytes", 7: "64 bytes", 8: "128 bytes", 9: "256 bytes", 10: "512 bytes",
    11: "1024 bytes", 12: "2048 bytes", 13: "4096 bytes", 14: "8192 bytes",
}

DIR_NAMES = [
    "export", "import", "resource", "exception", "security", "basereloc",
    "debug", "architecture", "globalptr", "tls", "load_config", "bound_import",
    "iat", "delay_import", "clr", "reserved",
]

SUBSYSTEM = {
    0: "IMAGE_SUBSYSTEM_UNKNOWN",
    1: "IMAGE_SUBSYSTEM_NATIVE",
    2: "IMAGE_SUBSYSTEM_WINDOWS_GUI",
    3: "IMAGE_SUBSYSTEM_WINDOWS_CUI",
    5: "IMAGE_SUBSYSTEM_OS2_CUI",
    7: "IMAGE_SUBSYSTEM_POSIX_CUI",
    8: "IMAGE_SUBSYSTEM_NATIVE_WINDOWS",
    9: "IMAGE_SUBSYSTEM_WINDOWS_CE_GUI",
    10: "IMAGE_SUBSYSTEM_EFI_APPLICATION",
    11: "IMAGE_SUBSYSTEM_EFI_BOOT_SERVICE_DRIVER",
    12: "IMAGE_SUBSYSTEM_EFI_RUNTIME_DRIVER",
    13: "IMAGE_SUBSYSTEM_EFI_ROM",
    14: "IMAGE_SUBSYSTEM_XBOX",
    16: "IMAGE_SUBSYSTEM_WINDOWS_BOOT_APPLICATION",
}

DEBUG_TYPES = {
    0: "IMAGE_DEBUG_TYPE_UNKNOWN", 1: "IMAGE_DEBUG_TYPE_COFF",
    2: "IMAGE_DEBUG_TYPE_CODEVIEW", 3: "IMAGE_DEBUG_TYPE_FPO",
    4: "IMAGE_DEBUG_TYPE_MISC", 5: "IMAGE_DEBUG_TYPE_EXCEPTION",
    6: "IMAGE_DEBUG_TYPE_FIXUP", 7: "IMAGE_DEBUG_TYPE_OMAP_TO_SRC",
    8: "IMAGE_DEBUG_TYPE_OMAP_FROM_SRC", 9: "IMAGE_DEBUG_TYPE_BORLAND",
    10: "IMAGE_DEBUG_TYPE_RESERVED10", 11: "IMAGE_DEBUG_TYPE_CLSID",
    12: "IMAGE_DEBUG_TYPE_VC_FEATURE", 13: "IMAGE_DEBUG_TYPE_POGO",
    14: "IMAGE_DEBUG_TYPE_ILTCG", 15: "IMAGE_DEBUG_TYPE_MPX",
    16: "IMAGE_DEBUG_TYPE_REPRO", 17: "IMAGE_DEBUG_TYPE_EMBEDDED_PORTABLE_PDB",
    19: "IMAGE_DEBUG_TYPE_PDBCHECKSUM", 20: "IMAGE_DEBUG_TYPE_EX_DLLCHARACTERISTICS",
}

RELOC_TYPES = {
    0: "IMAGE_REL_BASED_ABSOLUTE",
    1: "IMAGE_REL_BASED_HIGH",
    2: "IMAGE_REL_BASED_LOW",
    3: "IMAGE_REL_BASED_HIGHLOW",
    4: "IMAGE_REL_BASED_HIGHADJ",
    5: "IMAGE_REL_BASED_5 (MIPS_JMPADDR / ARM_MOV32 / RISCV_HIGH20)",
    7: "IMAGE_REL_BASED_7 (THUMB_MOV32 / RISCV_LOW12I)",
    8: "IMAGE_REL_BASED_8 (RISCV_LOW12S / LOONGARCH32_MARK_LA)",
    9: "IMAGE_REL_BASED_9 (MIPS_JMPADDR16)",
    10: "IMAGE_REL_BASED_DIR64",
}

GUARD_FLAGS = [
    (0x00000100, "IMAGE_GUARD_CF_INSTRUMENTED"),
    (0x00000200, "IMAGE_GUARD_CFW_INSTRUMENTED"),
    (0x00000400, "IMAGE_GUARD_CF_FUNCTION_TABLE_PRESENT"),
    (0x00000800, "IMAGE_GUARD_SECURITY_COOKIE_UNUSED"),
    (0x00001000, "IMAGE_GUARD_PROTECT_DELAYLOAD_IAT"),
    (0x00002000, "IMAGE_GUARD_DELAYLOAD_IAT_IN_ITS_OWN_SECTION"),
    (0x00004000, "IMAGE_GUARD_CF_EXPORT_SUPPRESSION_INFO_PRESENT"),
    (0x00008000, "IMAGE_GUARD_CF_ENABLE_EXPORT_SUPPRESSION"),
    (0x00010000, "IMAGE_GUARD_CF_LONGJUMP_TABLE_PRESENT"),
    (0x00020000, "IMAGE_GUARD_RF_INSTRUMENTED"),
    (0x00040000, "IMAGE_GUARD_RF_ENABLE"),
    (0x00080000, "IMAGE_GUARD_RF_STRICT"),
    (0x00100000, "IMAGE_GUARD_RETPOLINE_PRESENT"),
    (0x00200000, "IMAGE_GUARD_EH_CONTINUATION_TABLE_PRESENT"),
    (0x00800000, "IMAGE_GUARD_XFG_ENABLED"),
    (0x01000000, "IMAGE_GUARD_CASTGUARD_PRESENT"),
    (0x02000000, "IMAGE_GUARD_MEMCPY_PRESENT"),
]

RES_TYPES = {
    1: "RT_CURSOR", 2: "RT_BITMAP", 3: "RT_ICON", 4: "RT_MENU", 5: "RT_DIALOG",
    6: "RT_STRING", 7: "RT_FONTDIR", 8: "RT_FONT", 9: "RT_ACCELERATOR",
    10: "RT_RCDATA", 11: "RT_MESSAGETABLE", 12: "RT_GROUP_CURSOR",
    14: "RT_GROUP_ICON", 16: "RT_VERSION", 17: "RT_DLGINCLUDE",
    19: "RT_PLUGPLAY", 20: "RT_VXD", 21: "RT_ANICURSOR", 22: "RT_ANIICON",
    23: "RT_HTML", 24: "RT_MANIFEST",
}


def decode(value, table):
    return [name for bit, name in table if value & bit]


def bits(value, table, width=32):
    """Return (set names, clear names) for a flag word."""
    return decode(value, table), [n for b, n in table if not value & b]


def entropy(data):
    if not data:
        return 0.0
    counts = collections.Counter(data)
    n = len(data)
    import math
    return -sum((c / n) * math.log2(c / n) for c in counts.values()) + 0.0


class PE:
    def __init__(self, path):
        self.path = path
        self.size = os.path.getsize(path)
        self.f = open(path, "rb")
        self.m = mmap.mmap(self.f.fileno(), 0, access=mmap.ACCESS_READ)

    def u8(self, o):
        return self.m[o]

    def u16(self, o):
        return struct.unpack_from("<H", self.m, o)[0]

    def u32(self, o):
        return struct.unpack_from("<I", self.m, o)[0]

    def i32(self, o):
        return struct.unpack_from("<i", self.m, o)[0]

    def u64(self, o):
        return struct.unpack_from("<Q", self.m, o)[0]

    def raw(self, o, n):
        return self.m[o:o + n]

    def cstr(self, o, limit=4096):
        end = self.m.find(b"\0", o, o + limit)
        if end < 0:
            end = o + limit
        return self.m[o:end].decode("utf-8", "backslashreplace")

    def parse(self):
        self.parse_dos()
        self.parse_coff()
        self.parse_optional()
        self.parse_sections()
        self.parse_directories()

    # ------------------------------------------------------------- headers
    def parse_dos(self):
        m = self.m
        e_lfanew = self.u32(0x3C)
        stub = m[0x40:e_lfanew]
        self.dos = {
            "e_magic": m[0:2].decode("latin-1"),
            "e_cblp": self.u16(0x02),
            "e_cp": self.u16(0x04),
            "e_crlc": self.u16(0x06),
            "e_cparhdr": self.u16(0x08),
            "e_minalloc": self.u16(0x0A),
            "e_maxalloc": self.u16(0x0C),
            "e_ss": self.u16(0x0E),
            "e_sp": self.u16(0x10),
            "e_csum": self.u16(0x12),
            "e_ip": self.u16(0x14),
            "e_cs": self.u16(0x16),
            "e_lfarlc": self.u16(0x18),
            "e_ovno": self.u16(0x1A),
            "e_lfanew": e_lfanew,
            "stub_offset": 0x40,
            "stub_length": e_lfanew - 0x40,
            "stub_ascii": "".join(chr(b) if 32 <= b < 127 else "." for b in stub),
        }
        self.e_lfanew = e_lfanew

    def parse_coff(self):
        o = self.e_lfanew
        assert self.m[o:o + 4] == b"PE\0\0", "not a PE"
        (
            machine, nsec, tds, psym, nsym, soh, chars,
        ) = struct.unpack_from("<HHIIIHH", self.m, o + 4)
        self.coff = {
            "signature": "PE\\0\\0",
            "machine": machine,
            "machine_name": MACHINE.get(machine, "UNKNOWN"),
            "number_of_sections": nsec,
            "time_date_stamp": tds,
            "time_date_stamp_utc": time.strftime("%Y-%m-%d %H:%M:%S UTC", time.gmtime(tds)),
            "pointer_to_symbol_table": psym,
            "number_of_symbols": nsym,
            "size_of_optional_header": soh,
            "characteristics": chars,
            "characteristics_set": decode(chars, COFF_FLAGS),
            "characteristics_clear": [n for b, n in COFF_FLAGS if not chars & b],
            "unknown_characteristics_bits": chars & ~sum(b for b, _ in COFF_FLAGS),
            "coff_header_offset": o + 4,
            "optional_header_offset": o + 24,
        }
        self.nsec = nsec
        self.opt_off = o + 24
        self.opt_size = soh
        self.section_table_off = self.opt_off + soh

    def parse_optional(self):
        o = self.opt_off
        magic = self.u16(o)
        assert magic == 0x20B, f"expected PE32+, got 0x{magic:x}"
        self.magic = magic
        self.opt = {
            "magic": magic,
            "magic_name": "PE32+ (0x20b)",
            "major_linker_version": self.u8(o + 2),
            "minor_linker_version": self.u8(o + 3),
            "size_of_code": self.u32(o + 4),
            "size_of_initialized_data": self.u32(o + 8),
            "size_of_uninitialized_data": self.u32(o + 12),
            "address_of_entry_point": self.u32(o + 16),
            "base_of_code": self.u32(o + 20),
            "image_base": self.u64(o + 24),
            "section_alignment": self.u32(o + 32),
            "file_alignment": self.u32(o + 36),
            "major_os_version": self.u16(o + 40),
            "minor_os_version": self.u16(o + 42),
            "major_image_version": self.u16(o + 44),
            "minor_image_version": self.u16(o + 46),
            "major_subsystem_version": self.u16(o + 48),
            "minor_subsystem_version": self.u16(o + 50),
            "win32_version_value": self.u32(o + 52),
            "size_of_image": self.u32(o + 56),
            "size_of_headers": self.u32(o + 60),
            "checksum": self.u32(o + 64),
            "subsystem": self.u16(o + 68),
            "subsystem_name": SUBSYSTEM.get(self.u16(o + 68), "UNKNOWN"),
            "dll_characteristics": self.u16(o + 70),
            "dll_characteristics_set": decode(self.u16(o + 70), DLL_FLAGS),
            "dll_characteristics_clear": [n for b, n in DLL_FLAGS if not self.u16(o + 70) & b],
            "unknown_dll_characteristics_bits": self.u16(o + 70) & ~sum(b for b, _ in DLL_FLAGS),
            "size_of_stack_reserve": self.u64(o + 72),
            "size_of_stack_commit": self.u64(o + 80),
            "size_of_heap_reserve": self.u64(o + 88),
            "size_of_heap_commit": self.u64(o + 96),
            "loader_flags": self.u32(o + 104),
            "number_of_rva_and_sizes": self.u32(o + 108),
        }
        self.checksum_offset = o + 64
        self.dd_off = o + 112
        self.num_dirs = min(self.u32(o + 108), 16)

    def va(self, rva):
        return self.opt["image_base"] + rva

    def parse_sections(self):
        secs = []
        for i in range(self.nsec):
            o = self.section_table_off + i * 40
            raw_name = self.m[o:o + 8]
            name = raw_name.split(b"\0")[0].decode("latin-1")
            vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", self.m, o + 8)
            relptr, lineptr, nrel, nline, chars = struct.unpack_from("<IIHHI", self.m, o + 24)
            raw_size_actual = min(rawsize, max(0, self.size - rawptr)) if rawptr else 0
            data = self.m[rawptr:rawptr + raw_size_actual] if raw_size_actual else b""
            pad_start = min(vsize, rawsize)
            tail = data[pad_start:] if len(data) > pad_start else b""
            nz = [i for i, b in enumerate(tail) if b]
            tail_info = {
                "start_offset_in_raw": pad_start,
                "bytes": len(tail),
                "nonzero": len(nz),
                "first_nonzero_raw_offset": (pad_start + nz[0]) if nz else None,
                "last_nonzero_raw_offset": (pad_start + nz[-1]) if nz else None,
            }
            secs.append({
                "index": i,
                "name": name,
                "name_raw": raw_name.hex(),
                "virtual_address": va,
                "virtual_size": vsize,
                "raw_size": rawsize,
                "raw_offset": rawptr,
                "raw_bytes_present": raw_size_actual,
                "pointer_to_relocations": relptr,
                "pointer_to_linenumbers": lineptr,
                "number_of_relocations": nrel,
                "number_of_linenumbers": nline,
                "characteristics": chars,
                "characteristics_set": decode(chars, SECTION_FLAGS) + (
                    ["alignment=" + SECTION_ALIGN.get((chars >> 20) & 0xF, "UNKNOWN")]
                    if (chars >> 20) & 0xF else []),
                "characteristics_clear": [n for b, n in SECTION_FLAGS if not chars & b],
                "unknown_characteristics_bits": chars & ~sum(b for b, _ in SECTION_FLAGS) & ~0x00F00000,
                "alignment_code": (chars >> 20) & 0xF,
                "entropy": round(entropy(data), 4),
                "md5": hashlib.md5(data).hexdigest() if data else None,
                "va_end": va + max(vsize, rawsize),
                "raw_tail": tail_info,
            })
        self.sections = secs
        self.section_table_bytes = self.nsec * 40

    def rva_to_off(self, rva):
        for s in self.sections:
            if s["virtual_address"] <= rva < s["virtual_address"] + max(s["virtual_size"], s["raw_size"]):
                delta = rva - s["virtual_address"]
                if delta >= s["raw_size"]:
                    return None
                return s["raw_offset"] + delta
        # header range
        if rva < self.opt["size_of_headers"]:
            return rva
        return None

    def section_of(self, rva):
        for s in self.sections:
            if s["virtual_address"] <= rva < s["virtual_address"] + max(s["virtual_size"], s["raw_size"]):
                return s["name"]
        return "headers" if rva < self.opt["size_of_headers"] else None

    def read_cstr_rva(self, rva):
        o = self.rva_to_off(rva)
        return None if o is None else self.cstr(o)

    # --------------------------------------------------------- directories
    def parse_directories(self):
        dirs = []
        for i in range(16):
            if i < self.num_dirs:
                rva, size = struct.unpack_from("<II", self.m, self.dd_off + i * 8)
            else:
                rva, size = 0, 0
            dirs.append({
                "index": i, "name": DIR_NAMES[i], "rva": rva, "size": size,
                "present": size != 0,
                "section": self.section_of(rva) if rva else None,
                "file_offset": self.rva_to_off(rva) if rva else None,
            })
        self.dirs = dirs

        self.parse_exports(dirs[0])
        self.parse_imports(dirs[1], dirs[12], delay=False)
        self.parse_resources(dirs[2])
        self.parse_pdata(dirs[3])
        self.parse_security(dirs[4])
        self.parse_relocs(dirs[5])
        self.parse_debug(dirs[6])
        self.parse_arch(dirs[7])
        self.parse_globalptr(dirs[8])
        self.parse_tls(dirs[9])
        self.parse_load_config(dirs[10])
        self.parse_bound(dirs[11])
        self.parse_iat(dirs[12])
        self.parse_imports(dirs[13], dirs[12], delay=True)
        self.parse_clr(dirs[14])
        dirs[15]["parsed"] = ("reserved (must be zero)" if not dirs[15]["present"]
                              else "reserved directory is non-zero")

    # ------------------------------------------------------------- exports
    def parse_exports(self, d):
        d["parsed"] = "IMAGE_EXPORT_DIRECTORY"
        entries = []
        if not d["present"]:
            self.exports = {"present": False, "entries": [], "names": 0, "functions": 0,
                            "forwarders": 0, "dll_name": None}
            return
        o = self.rva_to_off(d["rva"])
        (chars, tds, maj, minv, name_rva, base, nfuncs, nnames,
         funcs_rva, names_rva, ords_rva) = struct.unpack_from("<IIHHIIIIIII", self.m, o)
        dll_name = self.read_cstr_rva(name_rva)
        funcs_off = self.rva_to_off(funcs_rva)
        names_off = self.rva_to_off(names_rva)
        ords_off = self.rva_to_off(ords_rva)
        rva_lo, rva_hi = d["rva"], d["rva"] + d["size"]
        by_ordinal = {}
        for i in range(nnames):
            n_rva = self.u32(names_off + i * 4)
            ordinal_index = self.u16(ords_off + i * 2)
            fn_rva = self.u32(funcs_off + ordinal_index * 4)
            name = self.read_cstr_rva(n_rva)
            forwarder = None
            if rva_lo <= fn_rva < rva_hi and fn_rva != 0:
                forwarder = self.read_cstr_rva(fn_rva)
            entry = {
                "ordinal": base + ordinal_index,
                "ordinal_index": ordinal_index,
                "name": name,
                "rva": fn_rva,
                "va": self.va(fn_rva),
                "forwarder": forwarder,
                "unnamed": False,
            }
            entries.append(entry)
            by_ordinal[ordinal_index] = entry
        # functions without names
        unnamed = 0
        for idx in range(nfuncs):
            if idx in by_ordinal:
                continue
            fn_rva = self.u32(funcs_off + idx * 4)
            if fn_rva == 0:
                continue
            forwarder = None
            if rva_lo <= fn_rva < rva_hi:
                forwarder = self.read_cstr_rva(fn_rva)
            entries.append({
                "ordinal": base + idx,
                "ordinal_index": idx,
                "name": None,
                "rva": fn_rva,
                "va": self.va(fn_rva),
                "forwarder": forwarder,
                "unnamed": True,
            })
            unnamed += 1
        entries.sort(key=lambda e: e["ordinal"])
        unnamed_entries = [e for e in entries if e["unnamed"]]
        named = [e for e in entries if not e["unnamed"]]
        dup_names = [n for n, c in collections.Counter(e["name"] for e in named).items() if c > 1]
        self.exports = {
            "present": True,
            "directory": d,
            "dll_name": dll_name,
            "base": base,
            "characteristics": chars,
            "time_date_stamp": tds,
            "time_date_stamp_utc": time.strftime("%Y-%m-%d %H:%M:%S UTC", time.gmtime(tds)) if tds else None,
            "version": f"{maj}.{minv}",
            "number_of_functions": nfuncs,
            "number_of_names": nnames,
            "address_of_functions": funcs_rva,
            "address_of_names": names_rva,
            "address_of_name_ordinals": ords_rva,
            "named_count": len(named),
            "unnamed_count": unnamed,
            "entries_count": len(entries),
            "forwarder_count": sum(1 for e in entries if e["forwarder"]),
            "duplicate_names": dup_names,
            "entries": entries,
        }
        d["parsed"] = (f"IMAGE_EXPORT_DIRECTORY ({nfuncs} functions, {nnames} names, "
                       f"{len(named)} named, {unnamed} unnamed, "
                       f"{self.exports['forwarder_count']} forwarders)")

    # ------------------------------------------------------------- imports
    def parse_imports(self, d, iat_dir, delay=False):
        label = "delay_import" if delay else "import"
        d["parsed"] = ("IMG_DELAY_IMPORT_DESCRIPTOR" if delay else "IMAGE_IMPORT_DESCRIPTOR")
        dlls = []
        if not d["present"]:
            if delay:
                self.delay_imports = {"present": False, "dlls": [], "dll_count": 0, "total": 0}
            else:
                self.imports = {"present": False, "dlls": [], "dll_count": 0, "total": 0}
            return
        o = self.rva_to_off(d["rva"])
        stride = 32 if delay else 20
        i = 0
        while True:
            eo = o + i * stride
            if delay:
                (attrs, name_rva, mod_rva, iat_rva, int_rva, bound_rva,
                 unload_rva, tds) = struct.unpack_from("<IIIIIIII", self.m, eo)
                if name_rva == 0 and iat_rva == 0 and int_rva == 0:
                    break
                if not (attrs & 1):
                    # descriptors hold VAs, not RVAs
                    name_rva -= self.opt["image_base"]
                    iat_rva -= self.opt["image_base"]
                    int_rva -= self.opt["image_base"]
                import_rva = int_rva
                thunk_rva = import_rva
                addr_rva = iat_rva
            else:
                (oft, tds, fchain, name_rva, ft) = struct.unpack_from("<IIIII", self.m, eo)
                if name_rva == 0 and ft == 0 and oft == 0:
                    break
                import_rva = oft or ft
                thunk_rva = import_rva
                addr_rva = ft
            dll_name = self.read_cstr_rva(name_rva)
            to = self.rva_to_off(thunk_rva)
            io = self.rva_to_off(addr_rva)
            entries = []
            j = 0
            while to is not None:
                val = self.u64(to + j * 8)
                if val == 0:
                    break
                slot_rva = (addr_rva + j * 8) if addr_rva else None
                if val & 0x8000000000000000:
                    entries.append({
                        "name": None, "by_ordinal": True,
                        "ordinal": val & 0xFFFF,
                        "hint": None,
                        "iat_rva": slot_rva,
                        "iat_va": self.va(slot_rva) if slot_rva is not None else None,
                        "raw_thunk": val,
                    })
                else:
                    nm_rva = val & 0x7FFFFFFF
                    no = self.rva_to_off(nm_rva)
                    hint = self.u16(no) if no is not None else None
                    name = self.cstr(no + 2) if no is not None else None
                    entries.append({
                        "name": name, "by_ordinal": False,
                        "ordinal": None, "hint": hint,
                        "iat_rva": slot_rva,
                        "iat_va": self.va(slot_rva) if slot_rva is not None else None,
                        "raw_thunk": val,
                    })
                j += 1
            dlls.append({
                "name": dll_name,
                "descriptor_rva": d["rva"] + i * stride,
                "original_first_thunk_or_int_rva": import_rva,
                "first_thunk_or_iat_rva": addr_rva,
                "time_date_stamp": tds,
                "count": len(entries),
                "by_name": sum(1 for e in entries if not e["by_ordinal"]),
                "by_ordinal": sum(1 for e in entries if e["by_ordinal"]),
                "entries": entries,
            })
            i += 1
            if not delay and i > 1000:
                raise RuntimeError("import descriptor walk did not terminate")
            if delay and i > 1000:
                raise RuntimeError("delay import descriptor walk did not terminate")
        dlls_by_name = collections.Counter(x["name"] for x in dlls)
        dup = {k: v for k, v in dlls_by_name.items() if v > 1}
        total = sum(x["count"] for x in dlls)
        result = {
            "present": True,
            "directory": d,
            "dll_count": len(dlls),
            "unique_dll_count": len(dlls_by_name),
            "duplicate_dlls": dup,
            "total": total,
            "by_name": sum(x["by_name"] for x in dlls),
            "by_ordinal": sum(x["by_ordinal"] for x in dlls),
            "dlls": dlls,
        }
        if delay:
            self.delay_imports = result
        else:
            self.imports = result

    # ----------------------------------------------------------- resources
    def parse_resources(self, d):
        d["parsed"] = "IMAGE_RESOURCE_DIRECTORY tree"
        if not d["present"]:
            self.resources = {"present": False, "types": [], "total_data_entries": 0}
            return
        base_rva = d["rva"]
        base_off = self.rva_to_off(base_rva)
        items = []
        visited = set()

        def name_at(off):
            # off is relative to resource base
            if off & 0x80000000:
                so = base_off + (off & 0x7FFFFFFF)
                length = self.u16(so)
                return self.m[so + 2:so + 2 + length * 2].decode("utf-16-le", "backslashreplace")
            return off

        def walk(dir_off, path, depth):
            if depth > 3 or dir_off in visited:
                return
            visited.add(dir_off)
            o = base_off + dir_off
            n_named, n_id = struct.unpack_from("<HH", self.m, o + 12)
            for k in range(n_named + n_id):
                eo = o + 16 + k * 8
                nm, off = struct.unpack_from("<II", self.m, eo)
                key = name_at(nm)
                if off & 0x80000000:
                    walk(off & 0x7FFFFFFF, path + [key], depth + 1)
                else:
                    do = base_off + off
                    data_rva, size, cp, res = struct.unpack_from("<IIII", self.m, do)
                    items.append({
                        "path": path + [key],
                        "depth": depth + 1,
                        "data_rva": data_rva,
                        "size": size,
                        "codepage": cp,
                        "reserved": res,
                        "section": self.section_of(data_rva),
                    })

        walk(0, [], 0)
        # aggregate by top-level type
        agg = collections.OrderedDict()
        for it in items:
            t = it["path"][0]
            tname = RES_TYPES.get(t, str(t)) if isinstance(t, int) else t
            agg.setdefault(tname, {"type": t, "count": 0, "bytes": 0, "names": set(), "langs": set()})
            a = agg[tname]
            a["count"] += 1
            a["bytes"] += it["size"]
            if len(it["path"]) > 1:
                a["names"].add(str(it["path"][1]))
            if len(it["path"]) > 2:
                a["langs"].add(str(it["path"][2]))
        types = []
        for tname, a in agg.items():
            types.append({
                "type": tname, "id": a["type"], "count": a["count"], "bytes": a["bytes"],
                "names": sorted(a["names"]), "langs": sorted(a["langs"]),
            })
        self.resources = {
            "present": True,
            "directory": d,
            "total_data_entries": len(items),
            "types": types,
            "items": items,
        }
        self.parse_resource_details()
        d["parsed"] = f"IMAGE_RESOURCE_DIRECTORY tree ({len(items)} leaf entries, {len(types)} types)"

    def parse_resource_details(self):
        """Payload-level facts for the resource leaves that this document reports."""
        details = []
        for it in self.resources.get("items", []):
            o = self.rva_to_off(it["data_rva"])
            if o is None:
                continue
            data = self.m[o:o + it["size"]]
            typ = it["path"][0]
            info = {"path": it["path"], "type": typ, "size": it["size"]}
            if typ == 3 and data[:8] == b"\x89PNG\r\n\x1a\n" and data[12:16] == b"IHDR":
                w, h = struct.unpack_from(">II", data, 16)
                info["png"] = {"width": w, "height": h,
                               "bit_depth": data[24], "color_type": data[25]}
            elif typ == 16:
                sig = data.find(b"\xbd\x04\xef\xfe")
                if sig >= 0 and sig + 52 <= len(data):
                    v = struct.unpack_from("<13I", data, sig)
                    info["fixed_file_info"] = {
                        "signature": hex(v[0]), "struct_version": hex(v[1]),
                        "file_version_ms": v[2], "file_version_ls": v[3],
                        "product_version_ms": v[4], "product_version_ls": v[5],
                        "file_version": f"{v[2] >> 16}.{v[2] & 0xffff}.{v[3] >> 16}.{v[3] & 0xffff}",
                        "product_version": f"{v[4] >> 16}.{v[4] & 0xffff}.{v[5] >> 16}.{v[5] & 0xffff}",
                        "file_flags": hex(v[7]), "file_os": hex(v[8]),
                        "file_type": v[9], "file_subtype": v[10],
                    }
                strings = []
                cur = bytearray()
                for i in range(0, len(data) - 1, 2):
                    ch = data[i] | (data[i + 1] << 8)
                    if 32 <= ch < 127:
                        cur.append(ch)
                    else:
                        if len(cur) >= 4:
                            strings.append(cur.decode("ascii", "replace"))
                        cur = bytearray()
                if len(cur) >= 4:
                    strings.append(cur.decode("ascii", "replace"))
                info["utf16_strings"] = strings
            elif typ == 24:
                info["text"] = data.decode("utf-8", "replace")
            details.append(info)
        self.resources["details"] = details

    # ------------------------------------------------------------ exception
    def parse_pdata(self, d):
        d["parsed"] = "IMAGE_RUNTIME_FUNCTION_ENTRY (x64, 12-byte stride)"
        if not d["present"]:
            self.pdata = {"present": False, "entries": 0}
            return
        stride = 12
        count = d["size"] // stride
        o = self.rva_to_off(d["rva"])
        first = None
        last = None
        bad = 0
        if o is not None and count:
            b, e, u = struct.unpack_from("<III", self.m, o)
            first = {"begin": b, "end": e, "unwind": u}
            b, e, u = struct.unpack_from("<III", self.m, o + (count - 1) * stride)
            last = {"begin": b, "end": e, "unwind": u}
            # structural check: begin<end, unwind in image
            for i in range(0, count, max(1, count // 4096)):
                b, e, u = struct.unpack_from("<III", self.m, o + i * stride)
                if not (b < e) or u >= self.opt["size_of_image"]:
                    bad += 1
        self.pdata = {
            "present": True,
            "directory": d,
            "stride": stride,
            "entries": count,
            "remainder_bytes": d["size"] % stride,
            "first": first,
            "last": last,
            "sampled": min(count, 4096),
            "sample_failures": bad,
        }
        d["parsed"] = (f"IMAGE_RUNTIME_FUNCTION_ENTRY x64 12-byte stride -> {count} entries"
                       + (f" ({d['size'] % stride} trailing bytes)" if d["size"] % stride else ""))

    # ------------------------------------------------------------- security
    def parse_security(self, d):
        # security directory VA is a FILE OFFSET, not an RVA
        if not d["present"]:
            self.security = {"present": False}
            d["parsed"] = "absent"
            return
        certs = []
        o = d["rva"]
        end = o + d["size"]
        while o + 8 <= end and o + 8 <= self.size:
            length, rev, ctype = struct.unpack_from("<IHH", self.m, o)
            if length < 8:
                break
            certs.append({
                "file_offset": o,
                "length": length,
                "revision": f"{rev >> 8}.{rev & 0xFF}",
                "type": ctype,
                "type_name": {1: "WIN_CERT_TYPE_X509", 2: "WIN_CERT_TYPE_PKCS_SIGNED_DATA",
                              3: "WIN_CERT_TYPE_RESERVED_1", 4: "WIN_CERT_TYPE_TS_STACK_SIGNED"}.get(ctype, "UNKNOWN"),
                "pkcs7_oid_present": b"\x06\x09\x2a\x86\x48\x86\xf7\x0d\x01\x07\x02" in
                                     self.m[o + 8:o + min(length, 4096)],
            })
            o += (length + 7) & ~7
        self.security = {
            "present": True,
            "directory": d,
            "file_offset": d["rva"],
            "size": d["size"],
            "certificates": certs,
            "verified": False,
            "note": "certificate bytes are NOT verified; no signature check was performed",
        }
        if d["rva"] >= (self.sections[-1]["raw_offset"] + self.sections[-1]["raw_size"]):
            d["section"] = "file tail (after last section)"
        d["parsed"] = (f"WIN_CERTIFICATE table at FILE OFFSET 0x{d['rva']:x} "
                       f"({len(certs)} certificate record(s)); NOT verified")
        d["file_offset_note"] = "security directory VirtualAddress is a file offset by specification"

    def parse_relocs(self, d):
        d["parsed"] = "IMAGE_BASE_RELOCATION blocks"
        if not d["present"]:
            self.relocs = {"present": False, "blocks": 0, "entries": 0}
            return
        o = self.rva_to_off(d["rva"])
        end = o + d["size"]
        blocks = 0
        types = collections.Counter()
        blocks_list = []
        while o + 8 <= end:
            page, bsize = struct.unpack_from("<II", self.m, o)
            if bsize < 8:
                break
            n = (bsize - 8) // 2
            cnt = collections.Counter()
            for k in range(n):
                w = self.u16(o + 8 + k * 2)
                t = w >> 12
                cnt[t] += 1
                types[t] += 1
            blocks_list.append({
                "page_rva": page, "block_size": bsize, "entries": n,
                "types": {str(k): v for k, v in sorted(cnt.items())},
            })
            blocks += 1
            o += bsize
        self.relocs = {
            "present": True,
            "directory": d,
            "blocks": blocks,
            "entries": sum(types.values()),
            "types": {str(k): v for k, v in sorted(types.items())},
            "types_named": {RELOC_TYPES.get(k, f"UNKNOWN({k})"): v for k, v in sorted(types.items())},
            "block_list": blocks_list,
        }

    def parse_debug(self, d):
        d["parsed"] = "IMAGE_DEBUG_DIRECTORY entries"
        if not d["present"]:
            self.debug = {"present": False, "entries": []}
            return
        o = self.rva_to_off(d["rva"])
        n = d["size"] // 28
        entries = []
        for i in range(n):
            eo = o + i * 28
            ch, tds, maj, minv, typ, sz, addr, ptr = struct.unpack_from("<IIHHIIII", self.m, eo)
            extra = {}
            if typ == 2 and sz >= 4:
                data = self.m[ptr:ptr + sz]
                sig = data[:4]
                if sig == b"RSDS":
                    guid = data[4:20]
                    age = struct.unpack_from("<I", data, 20)[0]
                    pdb = data[24:].split(b"\0")[0].decode("utf-8", "backslashreplace")
                    extra = {
                        "signature": "RSDS",
                        "guid": (guid.hex()),
                        "guid_formatted": f"{guid[3::-1].hex()}-{guid[5:3:-1].hex()}-{guid[7:5:-1].hex()}-{guid[8:10].hex()}-{guid[10:16].hex()}",
                        "age": age,
                        "pdb_path": pdb,
                    }
                elif sig == b"NB10":
                    extra = {"signature": "NB10", "raw": data.hex()}
            entries.append({
                "index": i, "characteristics": ch, "time_date_stamp": tds,
                "time_date_stamp_utc": time.strftime("%Y-%m-%d %H:%M:%S UTC", time.gmtime(tds)) if tds else None,
                "major_version": maj, "minor_version": minv, "type": typ,
                "type_name": DEBUG_TYPES.get(typ, f"UNKNOWN({typ})"),
                "size_of_data": sz, "address_of_raw_data": addr,
                "pointer_to_raw_data": ptr, "section": self.section_of(addr),
                "extra": extra,
            })
        self.debug = {"present": True, "directory": d, "entries": entries}
        d["parsed"] = f"IMAGE_DEBUG_DIRECTORY ({n} entries)"

    def parse_arch(self, d):
        self.architecture = {"present": d["present"], "directory": d}
        d["parsed"] = "absent (reserved, must be zero)" if not d["present"] else "present (reserved directory is non-zero)"

    def parse_globalptr(self, d):
        if d["present"]:
            o = self.rva_to_off(d["rva"])
            val = self.u32(o) if o is not None else None
        else:
            val = None
        self.globalptr = {"present": d["present"], "directory": d, "value": val}
        d["parsed"] = "absent" if not d["present"] else f"IMAGE_GLOBAL_PTR, size_of_global_ptr bitfield=0x{val:x}"

    def parse_tls(self, d):
        d["parsed"] = "IMAGE_TLS_DIRECTORY64"
        if not d["present"]:
            self.tls = {"present": False}
            return
        o = self.rva_to_off(d["rva"])
        start, end, index, callbacks, zero_fill, chars = struct.unpack_from("<QQQQII", self.m, o)
        cb = []
        co = self.rva_to_off(callbacks - self.opt["image_base"]) if callbacks else None
        if co is not None:
            for k in range(64):
                v = self.u64(co + k * 8)
                if v == 0:
                    break
                cb.append(v)
        ep = self.opt["address_of_entry_point"]
        self.tls = {
            "present": True,
            "directory": d,
            "start_address_of_raw_data": start,
            "start_rva": start - self.opt["image_base"],
            "end_address_of_raw_data": end,
            "end_rva": end - self.opt["image_base"],
            "address_of_index": index,
            "address_of_index_rva": index - self.opt["image_base"],
            "address_of_callbacks": callbacks,
            "address_of_callbacks_rva": callbacks - self.opt["image_base"] if callbacks else None,
            "size_of_zero_fill": zero_fill,
            "characteristics": chars,
            "callbacks": cb,
            "callback_count": len(cb),
            "entry_point_rva": ep,
            "entry_point_section": self.section_of(ep),
            "entry_point_in_tls_section": self.section_of(ep) == ".xtls",
        }

    def parse_load_config(self, d):
        d["parsed"] = "IMAGE_LOAD_CONFIG_DIRECTORY64"
        if not d["present"]:
            self.load_config = {"present": False}
            return
        o = self.rva_to_off(d["rva"])
        size = self.u32(o)
        raw = self.m[o:o + min(size, d["size"], 512)]

        def q(off):
            return struct.unpack_from("<Q", raw, off)[0] if off + 8 <= len(raw) else None

        def dw(off):
            return struct.unpack_from("<I", raw, off)[0] if off + 4 <= len(raw) else None

        def w(off):
            return struct.unpack_from("<H", raw, off)[0] if off + 2 <= len(raw) else None

        fields = {
            "size": size,
            "time_date_stamp": dw(4),
            "major_version": w(8),
            "minor_version": w(10),
            "global_flags_clear": dw(12),
            "global_flags_set": dw(16),
            "critical_section_default_timeout": dw(20),
            "de_commit_free_block_threshold": q(24),
            "de_commit_total_free_threshold": q(32),
            "lock_prefix_table": q(40),
            "maximum_allocation_size": q(48),
            "virtual_memory_threshold": q(56),
            "process_affinity_mask": q(64),
            "process_heap_flags": dw(72),
            "csd_version": w(76),
            "dependent_load_flags": w(78),
            "edit_list": q(80),
            "security_cookie": q(88),
            "se_handler_table": q(96),
            "se_handler_count": q(104),
            "guard_cf_check_function_pointer": q(112),
            "guard_cf_dispatch_function_pointer": q(120),
            "guard_cf_function_table": q(128),
            "guard_cf_function_count": q(136),
            "guard_flags": dw(144),
            "code_integrity_flags": w(148),
            "code_integrity_catalog": w(150),
            "code_integrity_catalog_offset": dw(152),
            "code_integrity_reserved": dw(156),
            "guard_address_taken_iat_entry_table": q(160),
            "guard_address_taken_iat_entry_count": q(168),
            "guard_long_jump_target_table": q(176),
            "guard_long_jump_target_count": q(184),
            "dynamic_value_reloc_table": q(192),
            "chpe_metadata_pointer": q(200),
            "guard_rf_failure_routine": q(208),
            "guard_rf_failure_routine_function_pointer": q(216),
            "dynamic_value_reloc_table_offset": dw(224),
            "dynamic_value_reloc_table_section": w(228),
            "reserved2": w(230),
            "guard_rf_verify_stack_pointer_function_pointer": q(232),
            "hotpatch_table_offset": dw(240),
            "reserved3": dw(244),
            "enclave_configuration_pointer": q(248),
            "volatile_metadata_pointer": q(256),
            "guard_eh_continuation_table": q(264),
            "guard_eh_continuation_count": q(272),
            "guard_xfg_check_function_pointer": q(280),
            "guard_xfg_dispatch_function_pointer": q(288),
            "guard_xfg_table_dispatch_function_pointer": q(296),
            "cast_guard_os_determined_failure_mode": q(304),
            "guard_memcpy_function_pointer": q(312),
        }
        missing = [k for k, v in fields.items() if v is None]
        zero = [k for k, v in fields.items() if v in (0, None) and k not in ("size",)]
        gflags = fields["guard_flags"] or 0
        mask = 0xFFFFFFFF
        known_mask = sum(b for b, _ in GUARD_FLAGS) | 0xF0000000
        self.load_config = {
            "present": True,
            "directory": d,
            "fields": fields,
            "guard_flags_set": decode(gflags, GUARD_FLAGS),
            "guard_flags_clear": [n for b, n in GUARD_FLAGS if not gflags & b],
            "guard_flags_table_size_shift": (gflags >> 28) & 0xF,
            "guard_flags_unknown_bits": gflags & ~known_mask,
            "fields_beyond_declared_size": missing,
            "zero_or_absent_fields": zero,
            "raw_size_directory": d["size"],
        }
        d["parsed"] = f"IMAGE_LOAD_CONFIG_DIRECTORY64 (Size={size}, GuardFlags=0x{gflags:08x})"

    def parse_bound(self, d):
        d["parsed"] = "IMAGE_BOUND_IMPORT_DESCRIPTOR"
        self.bound = {"present": d["present"], "directory": d}
        if d["present"]:
            o = self.rva_to_off(d["rva"])
            tds = self.u32(o)
            off, n = struct.unpack_from("<HH", self.m, o + 4)
            self.bound.update({"time_date_stamp": tds, "offset_module_name": off, "number_of_module_forwarder_refs": n})
        d["parsed"] = "absent" if not d["present"] else "IMAGE_BOUND_IMPORT_DESCRIPTOR"

    def parse_iat(self, d):
        d["parsed"] = "IAT (a range already covered by import FirstThunk)"
        self.iat = {"present": d["present"], "directory": d}

    def parse_clr(self, d):
        d["parsed"] = "absent (no CLR header)" if not d["present"] else "IMAGE_COR20_HEADER"
        self.clr = {"present": d["present"], "directory": d}
        if d["present"]:
            o = self.rva_to_off(d["rva"])
            cb, maj, minv, md_rva, md_size, flags, ep = struct.unpack_from("<IHHIIII", self.m, o)
            self.clr.update({"cb": cb, "major": maj, "minor": minv,
                             "meta_data_rva": md_rva, "meta_data_size": md_size,
                             "flags": flags, "entry_point": ep})

    # --------------------------------------------------------------- extras
    def compute_checksum(self):
        n = self.size & ~1
        # sum 16-bit little-endian words
        # skip the 4-byte CheckSum field (2 words) at self.checksum_offset
        total = 0
        chunk = 1 << 24
        off = 0
        while off < n:
            end = min(off + chunk, n)
            mv = memoryview(self.m)[off:end].cast("H")
            total += sum(mv)
            mv.release()
            off = end
        if self.size & 1:
            total += self.m[self.size - 1]
        csum_off = self.checksum_offset
        lo = struct.unpack_from("<H", self.m, csum_off)[0]
        hi = struct.unpack_from("<H", self.m, csum_off + 2)[0]
        total -= lo + hi
        total = (total & 0xFFFFFFFF) + (total >> 32)
        total = (total & 0xFFFFFFFF) + (total >> 32)
        total = (total & 0xFFFF) + (total >> 16)
        total = (total & 0xFFFF) + (total >> 16)
        total = (total + self.size) & 0xFFFFFFFF
        return total

    def parse_rich(self):
        # Rich header: between the DOS stub and e_lfanew, 'Rich' marker + xor key.
        end = self.e_lfanew
        start = 0x40
        idx = self.m.rfind(b"Rich", start, end)
        if idx < 0 or idx + 8 > end:
            return {"present": False}
        key = self.u32(idx + 4)
        # find DanS
        dans = None
        for o in range(start, idx, 4):
            if (self.u32(o) ^ key) == 0x536E6144:  # 'DanS'
                dans = o
                break
        if dans is None:
            return {"present": False, "note": "Rich marker found but no DanS header"}
        entries = []
        o = dans + 16
        while o + 8 <= idx:
            comp, count = struct.unpack_from("<II", self.m, o)
            comp ^= key
            count ^= key
            entries.append({
                "product_id": comp >> 16,
                "build": comp & 0xFFFF,
                "count": count,
            })
            o += 8
        return {
            "present": True,
            "offset": dans,
            "key": key,
            "entries": entries,
            "total_objects": sum(e["count"] for e in entries),
        }

    def entry_disassembly(self):
        ep = self.opt["address_of_entry_point"]
        sec = self.section_of(ep)
        off = self.rva_to_off(ep)
        if off is None:
            return {"section": sec, "bytes": None, "instructions": []}
        code = self.m[off:off + 96]
        insns = []
        rip_targets = []
        jmp_target = None
        code_length = 0
        try:
            import capstone
            md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
            md.detail = True
            for ins in md.disasm(code, self.va(ep)):
                insns.append({"address": ins.address, "bytes": ins.bytes.hex(),
                              "mnemonic": ins.mnemonic, "op_str": ins.op_str})
                code_length = ins.address + ins.size - self.va(ep)
                for op in ins.operands:
                    if op.type == capstone.x86.X86_OP_MEM and \
                            op.mem.base == capstone.x86.X86_REG_RIP:
                        target = ins.address + ins.size + op.mem.disp
                        rip_targets.append({
                            "instruction": ins.address,
                            "destination_register": ins.reg_name(ins.operands[0].reg)
                            if ins.operands and ins.operands[0].type == capstone.x86.X86_OP_REG else None,
                            "target": target,
                        })
                if ins.mnemonic.startswith("jmp"):
                    try:
                        jmp_target = int(ins.op_str, 16)
                    except ValueError:
                        jmp_target = None
                    break
        except ImportError:
            return {"section": sec, "bytes": code.hex(), "instructions": [],
                    "note": "capstone not installed"}
        return {"section": sec, "file_offset": off, "bytes": code.hex(),
                "code_length": code_length, "jmp_target": jmp_target,
                "rip_relative_targets": rip_targets, "instructions": insns,
                "offset_in_section": ep - next(
                    (s["virtual_address"] for s in self.sections
                     if s["name"] == sec), ep)}

    def summary(self):
        out = collections.OrderedDict()
        out["file"] = {
            "path": self.path,
            "size": self.size,
            "sha256": hashlib.sha256(self.m).hexdigest(),
        }
        out["dos"] = self.dos
        out["coff"] = self.coff
        out["optional"] = self.opt
        out["directories"] = self.dirs
        out["sections"] = self.sections
        out["exports"] = self.exports
        out["imports"] = self.imports
        out["delay_imports"] = self.delay_imports
        out["resources"] = self.resources
        out["pdata"] = self.pdata
        out["security"] = self.security
        out["relocations"] = self.relocs
        out["debug"] = self.debug
        out["architecture"] = self.architecture
        out["globalptr"] = self.globalptr
        out["tls"] = self.tls
        out["load_config"] = self.load_config
        out["bound_import"] = self.bound
        out["iat"] = self.iat
        out["clr"] = self.clr
        out["rich"] = self.parse_rich()
        out["entry_point"] = self.entry_disassembly()
        out["checksum"] = {
            "field": self.opt["checksum"],
            "computed": self.compute_checksum(),
            "matches": self.opt["checksum"] == self.compute_checksum(),
        }
        # layout coverage
        raw_end = max((s["raw_offset"] + s["raw_size"] for s in self.sections), default=0)
        out["layout"] = {
            "size_of_headers": self.opt["size_of_headers"],
            "section_table_offset": self.section_table_off,
            "section_table_bytes": self.section_table_bytes,
            "first_section_raw_offset": min(s["raw_offset"] for s in self.sections if s["raw_offset"]),
            "last_section_raw_end": raw_end,
            "unmapped_bytes_after_sections": self.size - raw_end,
            "sum_raw_sizes": sum(s["raw_size"] for s in self.sections),
            "sum_virtual_sizes": sum(s["virtual_size"] for s in self.sections),
        }
        out["checks"] = summarize_checks(self)
        return out


def write_tsvs(pe, outdir):
    exp = ["ordinal\tname\trva\tforwarder"]
    for e in pe.exports["entries"]:
        exp.append("{}\t{}\t0x{:x}\t{}".format(
            e["ordinal"], e["name"] if e["name"] is not None else "",
            e["rva"], e["forwarder"] or ""))
    with open(os.path.join(outdir, "engine-exports.tsv"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(exp) + "\n")

    imp = ["dll\tname_or_ordinal\tordinal\thint\trva"]
    for dll in pe.imports["dlls"]:
        for e in dll["entries"]:
            if e["by_ordinal"]:
                imp.append("{}\t#{}\t{}\t\t0x{:x}".format(
                    dll["name"], e["ordinal"], e["ordinal"],
                    e["iat_rva"] if e["iat_rva"] is not None else 0))
            else:
                imp.append("{}\t{}\t\t{}\t0x{:x}".format(
                    dll["name"], e["name"], e["hint"],
                    e["iat_rva"] if e["iat_rva"] is not None else 0))
    with open(os.path.join(outdir, "engine-imports.tsv"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(imp) + "\n")

    if pe.delay_imports.get("present"):
        dl = ["dll\tname_or_ordinal\tordinal\thint\trva"]
        for dll in pe.delay_imports["dlls"]:
            for e in dll["entries"]:
                if e["by_ordinal"]:
                    dl.append("{}\t#{}\t{}\t\t0x{:x}".format(
                        dll["name"], e["ordinal"], e["ordinal"],
                        e["iat_rva"] if e["iat_rva"] is not None else 0))
                else:
                    dl.append("{}\t{}\t\t{}\t0x{:x}".format(
                        dll["name"], e["name"], e["hint"],
                        e["iat_rva"] if e["iat_rva"] is not None else 0))
        with open(os.path.join(outdir, "engine-delay-imports.tsv"), "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(dl) + "\n")


def summarize_checks(pe):
    """Cross-checks that do not depend on the raw tables being right."""
    checks = {}
    # exports: every RVA resolves into a section; ordinal index coverage
    exp = pe.exports
    if exp["present"]:
        outside = [e for e in exp["entries"]
                   if pe.section_of(e["rva"]) in (None, "headers")]
        covered = {e["ordinal_index"] for e in exp["entries"]}
        checks["exports_rva_outside_sections"] = len(outside)
        checks["exports_ordinal_indices_covered"] = f"{len(covered)}/{exp['number_of_functions']}"
        checks["exports_names_unique"] = len({e["name"] for e in exp["entries"]}) if not exp["duplicate_names"] else False
    # imports: every name resolved
    unresolved = []
    for kind in ("imports", "delay_imports"):
        block = getattr(pe, kind)
        for dll in block.get("dlls", []):
            if not dll["name"]:
                unresolved.append((kind, dll["descriptor_rva"], "dll name"))
            for e in dll["entries"]:
                if not e["by_ordinal"] and not e["name"]:
                    unresolved.append((kind, dll["name"], e["iat_rva"]))
    checks["import_entries_unresolved"] = len(unresolved)
    checks["import_entries_unresolved_examples"] = unresolved[:5]
    # sections overlap in RVA space
    secs = sorted(pe.sections, key=lambda s: s["virtual_address"])
    overlaps = []
    for a, b in zip(secs, secs[1:]):
        if b["virtual_address"] < a["virtual_address"] + max(a["virtual_size"], a["raw_size"]):
            overlaps.append((a["name"], b["name"]))
    checks["section_rva_overlaps"] = overlaps
    # inventory sizes
    checks["regular_plus_delay_imports"] = pe.imports["total"] + pe.delay_imports["total"]
    checks["regular_plus_delay_dlls"] = pe.imports["dll_count"] + pe.delay_imports["dll_count"]
    reg = {d["name"].lower() for d in pe.imports["dlls"]}
    dly = {d["name"].lower() for d in pe.delay_imports["dlls"]}
    checks["dll_name_overlap_regular_delay"] = sorted(reg & dly)
    checks["unique_dll_names_combined"] = len(reg | dly)
    return checks


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("exe")
    ap.add_argument("--out", required=True)
    ap.add_argument("--no-checksum", action="store_true")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    pe = PE(a.exe)
    pe.parse()
    data = pe.summary()
    if a.no_checksum:
        data["checksum"] = {"field": pe.opt["checksum"], "computed": None, "matches": None}
    with open(os.path.join(a.out, "pe_map.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, indent=1)
    write_tsvs(pe, a.out)

    print("file               ", pe.path, pe.size, "B")
    print("sha256             ", data["file"]["sha256"])
    print("machine/subsystem  ", hex(pe.coff["machine"]), pe.coff["machine_name"], "|",
          pe.opt["subsystem"], pe.opt["subsystem_name"])
    print("image base / entry ", hex(pe.opt["image_base"]), hex(pe.va(pe.opt["address_of_entry_point"])),
          pe.section_of(pe.opt["address_of_entry_point"]))
    print("sections           ", pe.nsec)
    print("directories        ", pe.num_dirs, "of 16 present:", sum(1 for d in pe.dirs if d["present"]))
    print("exports            ", pe.exports["named_count"], "named +", pe.exports["unnamed_count"],
          "unnamed =", pe.exports["entries_count"], "| functions", pe.exports["number_of_functions"],
          "| forwarders", pe.exports["forwarder_count"])
    print("imports            ", pe.imports["total"], "entries /", pe.imports["dll_count"], "DLLs")
    print("delay imports      ", pe.delay_imports["total"], "entries /", pe.delay_imports["dll_count"], "DLLs")
    print("pdata entries      ", pe.pdata["entries"], "(dir size", pe.pdata["directory"]["size"], ")")
    print("relocations        ", pe.relocs["blocks"], "blocks,", pe.relocs["entries"], "entries")
    print("tls callbacks      ", pe.tls.get("callback_count"), [hex(x) for x in pe.tls.get("callbacks", [])])
    print("checksum           ", hex(pe.opt["checksum"]), "computed", hex(data["checksum"]["computed"] or 0),
          "match", data["checksum"]["matches"])


if __name__ == "__main__":
    main()
