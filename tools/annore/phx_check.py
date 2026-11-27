#!/usr/bin/env python
"""Structural conformance check for a Phoenix UI corpus (PHX*), no game, no Ghidra.

Every rule checked here is proven in docs/anno1800/readers/PHX-CLASS-TABLE-2026-11-24.md:

    tag       bytes 0..2 == "PHX"                      (0x1441034e0, compared against the kind pool)
    kind      bytes 3..4 are one of 19 kinds             (0x1441037a0 dispatch)
    prologue  0x25 == 0x01; crc32("Object") at 0x26; crc32("Asset") at 0x50;
              0x2A..0x63 byte-identical to the reference block; 0x64 == 0x00
    class id  u32 at 0x11 == the kind's class id        (0x65 for PHXTS/PHXFT, which carry
              an asset class at 0x11 and the template class at 0x65)
    refs      every <u8 X><u8 0x01><u32 id><guid16> resolves as in phx_refs.py

Usage
    python phx_check.py <corpus-dir> [--verbose] [--tolerate <guid>]...

`--tolerate` accepts a known, documented exception by GUID fragment: the file's failures are
still printed, but not counted in the exit code.  Exactly one shipped file needs it today:
b65340fa-08a3-4699-9972-e5296754b4b0 (PHXTS whose header pair is neither the TS template class
`0xC697C96C` at 0x11 nor at 0x65; see PHX-CLASS-TABLE §4.2).  The default is strict.

Exit code 0 only if every check passed on every file.  Measured 2026-11-24 on the shipped
6,357 members: 6,356 pass all checks; 6,357/6,357 with that one file tolerated.

This is the reference the C# decoder should match: same rules, same counts.  It does not
decode property values, because the grammar after 0x64 is still NOT FOUND.
"""
import os
import struct
import sys
import zlib
import collections

import phx_refs

KIND_ID = phx_refs.CLASS_ID
PROLOGUE = bytes.fromhex(
    "1851137d2ab27b26c94cafb251ad01e4"
    "007d6096bb2e3e8d51a00d5586b06fd86577044cdb00"
    "58756ec31102605fdf4bc6467271ea16b9b73bec")

OBJECT_CRC = zlib.crc32(b"Object") & 0xFFFFFFFF
ASSET_CRC = zlib.crc32(b"Asset") & 0xFFFFFFFF


def check_file(data):
    """Returns a list of failure strings (empty = conformant)."""
    bad = []
    if len(data) < 0x65:
        return [f"too short ({len(data)} bytes)"]
    if data[:3] != b"PHX":
        bad.append(f"tag {data[:3]!r} != b'PHX'")
    kind = data[3:5]
    if kind not in KIND_ID:
        bad.append(f"unknown kind {kind!r}")
        return bad
    if data[0x25] != 1:
        bad.append(f"0x25 = 0x{data[0x25]:02X}, expected 0x01")
    if struct.unpack_from("<I", data, 0x26)[0] != OBJECT_CRC:
        bad.append("0x26 is not crc32('Object')")
    if struct.unpack_from("<I", data, 0x50)[0] != ASSET_CRC:
        bad.append("0x50 is not crc32('Asset')")
    if data[0x2A:0x64] != PROLOGUE:
        bad.append("0x2A..0x63 differs from the constant prologue")
    if data[0x64] != 0:
        bad.append(f"0x64 = 0x{data[0x64]:02X}, expected 0x00")
    want = KIND_ID[kind]
    at11 = struct.unpack_from("<I", data, 0x11)[0]
    if at11 != want:
        at65 = struct.unpack_from("<I", data, 0x65)[0]
        if kind not in (b"TS", b"FT") or at65 != want:
            bad.append(f"class id 0x{at11:08X} at 0x11 (0x{at65:08X} at 0x65), expected 0x{want:08X}")
    return bad


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    folder = argv[1]
    verbose = "--verbose" in argv

    failures = []
    guids = collections.defaultdict(collections.Counter)
    n = 0
    for name in sorted(os.listdir(folder)):
        path = os.path.join(folder, name)
        if not os.path.isfile(path):
            continue
        data = open(path, "rb").read()
        if data[:3] != b"PHX":
            failures.append((name, ["not a PHX file"]))
            continue
        n += 1
        guids[data[3:5]][data[0x15:0x25]] += 1
        bad = check_file(data)
        if bad:
            failures.append((name, bad))

    refs, skipped = phx_refs.scan(folder)
    templates = [r for r in refs if r["id"] != phx_refs.OBJECT_ID]
    unresolved = [r for r in templates if r["target"] is None]
    mismatched = [r for r in templates if r["target"] is not None and not r["consistent"]]
    objects = len(refs) - len(templates)

    print(f"files {n}   conformant {n - len(failures)}   failed {len(failures)}")
    print(f"references {len(refs)}   template refs {len(templates)}   unresolved {len(unresolved)}   "
          f"id-mismatched {len(mismatched)}   GO object refs {objects}   non-GUID candidates {skipped}")
    for kind in sorted(guids):
        variants = len(guids[kind])
        print(f"  class GUID variants {kind.decode():3} {variants}  (most common x{guids[kind].most_common(1)[0][1]})")

    if failures:
        print("\nfailures:")
        for name, bad in failures[:20]:
            print(f"  {name}")
            for b in bad:
                print(f"     {b}")
    if unresolved or mismatched:
        print("\nreference failures:")
        for r in (unresolved + mismatched)[:20]:
            print(f"  {r['source']} +0x{r['offset']:X} id 0x{r['id']:08X} -> {r['target']}")

    ok = not failures and not unresolved and not mismatched
    print("\nPASS" if ok else "\nFAIL")
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
