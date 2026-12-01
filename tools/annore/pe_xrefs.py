#!/usr/bin/env python3
"""Code references to a string or address in a PE image, without a disassembler.

Binary Ninja's MCP exposes function xrefs and *data* xrefs, but not code references to an
arbitrary address, and its indexed string list does not cover UTF-16. This script closes that gap
for the Anno jobs: it maps file offsets to virtual addresses through the PE section table, finds a
string (ASCII and UTF-16LE), and scans the executable sections for the instructions that reference
it — RIP-relative `lea`/`mov` (48/4C 8D / 48/4C 8B with modrm mod=00 rm=101) and absolute
`mov r64, imm64` (48/49 B8..BF).

    python tools/annore/pe_xrefs.py <exe> --find "%ls%d/%ls.dds"
    python tools/annore/pe_xrefs.py <exe> --to 0x14557af48 [--limit 20]

Output: one line per hit, `kind file_offset va instruction_va`. Feed the instruction VA to
`bn_step.py at <va>` to get the containing function.
"""

import argparse
import struct
import sys

IMAGE_SCN_MEM_EXECUTE = 0x20000000


def parse_sections(data):
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    if data[pe:pe + 4] != b"PE\0\0":
        raise SystemExit("not a PE image")
    section_count = struct.unpack_from("<H", data, pe + 6)[0]
    optional_size = struct.unpack_from("<H", data, pe + 20)[0]
    optional = pe + 24
    image_base = struct.unpack_from("<Q", data, optional + 24)[0]
    table = optional + optional_size
    sections = []
    for index in range(section_count):
        offset = table + index * 40
        name = data[offset:offset + 8].rstrip(b"\0").decode("ascii", "replace")
        virtual_size, virtual_address, raw_size, raw_offset = struct.unpack_from("<IIII", data, offset + 8)
        characteristics = struct.unpack_from("<I", data, offset + 36)[0]
        sections.append({
            "name": name,
            "va": image_base + virtual_address,
            "virtual_size": virtual_size,
            "raw": raw_offset,
            "raw_size": raw_size,
            "execute": bool(characteristics & IMAGE_SCN_MEM_EXECUTE),
        })
    return sections


def raw_to_va(sections, offset):
    for section in sections:
        if section["raw"] <= offset < section["raw"] + section["raw_size"]:
            return section["va"] + (offset - section["raw"])
    return None


def va_to_raw(sections, va):
    for section in sections:
        if section["va"] <= va < section["va"] + max(section["virtual_size"], section["raw_size"]):
            return section["raw"] + (va - section["va"])
    return None


def find_strings(data, needle):
    hits = []
    for encoding, encoded in (("ascii", needle.encode("ascii", "replace")), ("utf16", needle.encode("utf-16-le"))):
        start = 0
        while True:
            index = data.find(encoded, start)
            if index < 0:
                break
            hits.append((encoding, index))
            start = index + 1
    return hits


def code_refs(data, sections, targets):
    """Returns (target, kind, instruction_offset, instruction_va) for instructions referencing any target."""
    results = []
    for section in sections:
        if not section["execute"]:
            continue
        raw, size, base = section["raw"], section["raw_size"], section["va"]
        body = data[raw:raw + size]
        for offset in range(0, len(body) - 7):
            va = base + offset
            # RIP-relative: 48/4C 8D|8B modrm(00 x101) disp32  -> 7 bytes.
            if body[offset] in (0x48, 0x4C) and body[offset + 1] in (0x8D, 0x8B) and (body[offset + 2] & 0xC7) == 0x05:
                disp = struct.unpack_from("<i", body, offset + 3)[0]
                if va + 7 + disp in targets:
                    results.append((va + 7 + disp, "rip", raw + offset, va))
            # Absolute: 48/49 B8..BF imm64 -> 10 bytes.
            if body[offset] in (0x48, 0x49) and 0xB8 <= body[offset + 1] <= 0xBF:
                imm = struct.unpack_from("<Q", body, offset + 2)[0]
                if imm in targets:
                    results.append((imm, "abs", raw + offset, base + offset))
    return results


def main(argv):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("exe")
    parser.add_argument("--find", help="string to locate (ASCII and UTF-16LE)")
    parser.add_argument("--to", action="append", default=[], help="target virtual address (0x...)")
    parser.add_argument("--limit", type=int, default=40)
    args = parser.parse_args(argv)
    data = open(args.exe, "rb").read()
    sections = parse_sections(data)
    targets = set()
    if args.find:
        for encoding, offset in find_strings(data, args.find):
            va = raw_to_va(sections, offset)
            print(f"string {encoding} file {offset:#x} va {va:#x}" if va is not None else f"string {encoding} file {offset:#x} va ?")
            if va is not None:
                targets.add(va)
    for value in args.to:
        targets.add(int(value, 16))
    if not targets:
        return 0
    hits = code_refs(data, sections, targets)
    for target, kind, file_offset, va in hits[:args.limit]:
        print(f"ref {kind:3} -> {target:#x} file {file_offset:#x} insn {va:#x}")
    print(f"{len(hits)} reference(s) to {len(targets)} target(s)")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

def standalone_va_scan(data, sections, extensions):
    """Maps extension -> [VA] for the standalone extension strings (".dds\0" / u".dds\0")."""
    found = {}
    printable = set(range(0x20, 0x7F))
    for ext in extensions:
        needle = ext.encode("ascii", "replace")
        encodings = (("ascii", needle, 1), ("utf16", ext.encode("utf-16-le"), 2))
        hits = []
        for _, encoded, width in encodings:
            start = 0
            while True:
                index = data.find(encoded, start)
                if index < 0:
                    break
                start = index + 1
                before = data[index - width:index] if index >= width else b"\0" * width
                after = data[index + len(encoded):index + len(encoded) + width]
                if after != b"\0" * width:
                    continue
                if any(byte in printable for byte in before):
                    continue
                va = raw_to_va(sections, index)
                if va is not None:
                    hits.append(va)
        found[ext] = sorted(set(hits))
    return found


def refs_to_targets(data, sections, targets, limit_per_target=8):
    """Instruction references to any of the targets, via regex candidate scan of the executable sections."""
    import re
    pattern = re.compile(rb"[\x48\x4c][\x8d\x8b]")
    hits = {}
    for section in sections:
        if not section["execute"]:
            continue
        body = data[section["raw"]:section["raw"] + section["raw_size"]]
        base = section["va"]
        for match in pattern.finditer(body):
            offset = match.start()
            if offset + 7 > len(body):
                continue
            va = base + offset
            if (body[offset + 2] & 0xC7) != 0x05:
                continue
            disp = struct.unpack_from("<i", body, offset + 3)[0]
            target = va + 7 + disp
            if target in targets and len(hits.get(target, [])) < limit_per_target:
                hits.setdefault(target, []).append(va)
    return hits
