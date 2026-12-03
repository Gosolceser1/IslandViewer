"""Cross-reference game-data tag names with the Anno1800.exe code that reads them (Anno 1800 only).

For every tag (an XML/FileDB element name such as Rotation90, GlowBrightness, BloomBias) this finds the ASCII string
in the exe, every RIP-relative `lea reg, [rip+string]` that loads it, the function containing that site (from
docs/anno1800/engine/engine-functions.tsv), and - for the serializer pattern

    lea rdx, [rip+"Tag"]        ; tag name
    lea r8,  [base+disp]        ; destination field
    call reader                 ; typed reader (int/float/bool/string/vector)

- the destination field offset and the reader called. That is the proven tag -> object field mapping, with no guess.

    python -I tools/re-scan/tagxref.py Rotation90 GlowBrightness BloomBias
    python -I tools/re-scan/tagxref.py --from-file tags.txt --tsv out.tsv
"""
from __future__ import annotations

import bisect
import os
import re
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..", "..")
EXE = os.path.join(HERE, "..", "Anno1800.exe")
FUNCS = os.path.join(ROOT, "docs", "anno1800", "engine", "engine-functions.tsv")
BASE = 0x140000000

data = open(EXE, "rb").read()
pe = struct.unpack_from("<I", data, 0x3C)[0]
opt = pe + 24
count = struct.unpack_from("<H", data, pe + 6)[0]
size = struct.unpack_from("<H", data, pe + 20)[0]
sections = [struct.unpack_from("<8sIIII", data, opt + size + i * 40) for i in range(count)]


def va_of_offset(off: int) -> int | None:
    for name, vsize, va, rsize, roff in sections:
        if roff <= off < roff + rsize:
            return BASE + va + (off - roff)
    return None


def offset_of_va(va: int) -> int | None:
    rva = va - BASE
    for name, vsize, sva, rsize, roff in sections:
        if sva <= rva < sva + rsize:
            return roff + (rva - sva)
    return None


starts: list[int] = []
sizes: list[int] = []
if os.path.exists(FUNCS):
    with open(FUNCS, encoding="utf-8") as fh:
        next(fh)
        for line in fh:
            parts = line.split("\t")
            try:
                starts.append(int(parts[0], 16))
                sizes.append(int(parts[1]))
            except (ValueError, IndexError):
                pass
    order = sorted(range(len(starts)), key=starts.__getitem__)
    starts = [starts[i] for i in order]
    sizes = [sizes[i] for i in order]


def function_of(va: int) -> str:
    i = bisect.bisect_right(starts, va) - 1
    if i >= 0 and va < starts[i] + sizes[i]:
        return hex(starts[i])
    return "?"


def string_addresses(tag: str) -> list[int]:
    out = []
    needle = b"\x00" + tag.encode("ascii") + b"\x00"
    for m in re.finditer(re.escape(needle), data):
        va = va_of_offset(m.start() + 1)
        if va is not None:
            out.append(va)
    return out


text_sections = [(BASE + va, data[roff:roff + rsize]) for name, vsize, va, rsize, roff in sections if name.startswith(b".text")]

REG8 = ["rax", "rcx", "rdx", "rbx", "rsp", "rbp", "rsi", "rdi"]


def call_sites(section: bytes, start: int, end: int) -> list[int]:
    return [o for o in range(max(0, start), min(end, len(section) - 5)) if section[o] == 0xE8]


def r8_setter(section: bytes, lo: int, hi: int) -> str | None:
    """The last instruction in [lo, hi) that sets r8: `lea r8, [base + disp]` or `mov r8, reg` (64-bit)."""
    found = None
    for o in range(lo, hi - 2):
        rex = section[o]
        if rex & 0xF0 != 0x40 or not rex & 0x08:
            continue
        op, modrm = section[o + 1], section[o + 2]
        mod, reg, rm = modrm >> 6, (modrm >> 3) & 7, modrm & 7
        if op == 0x8D and rex & 0x04 and reg == 0 and mod != 3 and rm != 4 and not (mod == 0 and rm == 5):
            base = ("r" + str(8 + rm)) if rex & 1 else REG8[rm]
            disp = struct.unpack_from("<b", section, o + 3)[0] if mod == 1 else struct.unpack_from("<i", section, o + 3)[0] if mod == 2 else 0
            found = f"{base}+0x{disp:x}"
        elif op == 0x8B and rex & 0x04 and reg == 0 and mod == 3:
            found = "r8=" + (("r" + str(8 + rm)) if rex & 1 else REG8[rm]) + " (set earlier)"
        elif op == 0x89 and rex & 0x01 and rm == 0 and mod == 3:
            found = "r8=" + (("r" + str(8 + reg)) if rex & 4 else REG8[reg]) + " (set earlier)"
    return found


def field_and_reader(section: bytes, sec_va: int, site: int) -> tuple[str | None, str | None]:
    """The reader call that consumes this tag (first call after the tag load) and the r8 set between the previous
    call and it - the destination field. A forward-only window took the next field's lea (Position -> Locked +0x11)."""
    after = call_sites(section, site + 7, site + 64)
    if not after:
        return None, None
    call = after[0]
    before = call_sites(section, site - 96, site)
    lo = before[-1] + 5 if before else site - 96
    rel = struct.unpack_from("<i", section, call + 1)[0]
    return r8_setter(section, max(0, lo), call), hex(sec_va + call + 5 + rel)


def references(target: int):
    for sec_va, section in text_sections:
        for m in re.finditer(rb"[\x48\x4c]\x8d[\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", section):
            o = m.start()
            if o + 7 > len(section):
                continue
            disp = struct.unpack_from("<i", section, o + 3)[0]
            if sec_va + o + 7 + disp == target:
                yield sec_va, section, o


def main(argv: list[str]) -> None:
    tags: list[str] = []
    tsv_path = None
    i = 0
    while i < len(argv):
        if argv[i] == "--from-file":
            tags += [t.strip() for t in open(argv[i + 1], encoding="utf-8") if t.strip()]
            i += 2
        elif argv[i] == "--tsv":
            tsv_path = argv[i + 1]
            i += 2
        else:
            tags.append(argv[i])
            i += 1
    rows = []
    for tag in tags:
        addresses = string_addresses(tag)
        if not addresses:
            rows.append((tag, "-", "-", "-", "-", "-", "string not in the exe"))
            continue
        found = False
        for address in addresses:
            for sec_va, section, o in references(address):
                found = True
                site = sec_va + o
                field, callee = field_and_reader(section, sec_va, o)
                rows.append((tag, hex(address), hex(site), function_of(site), field or "-", callee or "-", ""))
        if not found:
            rows.append((tag, ",".join(hex(a) for a in addresses), "-", "-", "-", "-", "string present, no lea reference"))
    header = ("tag", "string", "site", "function", "field", "reader", "note")
    lines = ["\t".join(header)] + ["\t".join(map(str, row)) for row in rows]
    if tsv_path:
        with open(tsv_path, "w", encoding="utf-8") as fh:
            fh.write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main(sys.argv[1:])
