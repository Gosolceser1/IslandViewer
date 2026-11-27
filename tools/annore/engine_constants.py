#!/usr/bin/env python
"""Read engine constants out of a shipped Anno executable, with a build guard.

Why this exists
    Several viewer values are engine literals, not game-data fields: the ocean simulation's
    patch scale, displacement, perlin amplitudes and its two wave sets are constants inside
    `Anno1800.exe`, not elements of any ambient document.  Transcribing them into C# by hand is
    what this replaces: the numbers stay in the binary, and the consumer loads them through a
    manifest entry that also proves it read the right bytes or the right instruction.

Two kinds of slice
    data  - the value is a float/int in a static table.  The manifest records the VA and the
            expected bits; the tool reads and verifies them.  This is the *effective* value.
    code  - the value is an immediate in a store instruction (`mov dword ptr [rcx+disp], imm32`).
            The manifest records the disassembly range and the expected slot values.

Usage
    <pinned python> engine_constants.py [--exe PATH] [--json OUT] [--quiet] [--slice NAME]

    The pinned interpreter is `%LOCALAPPDATA%\\IslandEditor\\ghidra-py315\\Scripts\\python.exe`
    (it carries capstone).  The PATH `python` does not.

Slices
    ocean.effective - what the water manager is actually constructed with.  `FUN_141ec2550`
        loads seven static float tables and passes them to `FUN_141d157b0`; the two wave phases
        arrive as immediates at 0x141EC25F1 (0) and 0x141EC2603 (13).  This is the set the
        cbOceanFFT fill (`FUN_141daaf70`) reads as sim[0..23].
    ocean.defaults  - the constructor's own stores (0x141D157F2..0x141D1588C).  They are
        overwritten by the caller above, so they are *not* the values the game runs with; they
        are kept because they are the proof that the constructor is the one in the trace, and a
        build that changes them is a build whose layout changed.

Provenance
    Addresses were read with capstone in the same session and cross-checked against
    docs/anno1800/engine/ANNO1800-WATER-CONSTANTS-TRACE.md §1.  The tool re-checks every
    expected bit (data) and every instruction shape (code) on every run: a patched or different
    game build FAILS, it never silently changes what the viewer renders.
"""
import argparse
import hashlib
import json
import os
import struct
import sys

try:
    from capstone import Cs, CS_ARCH_X86, CS_MODE_64
except ImportError:  # pragma: no cover - depends on which interpreter runs it
    print("capstone is required: run with the pinned interpreter "
          r"(%LOCALAPPDATA%\IslandEditor\ghidra-py315\Scripts\python.exe)", file=sys.stderr)
    raise SystemExit(2)

DEFAULT_EXE = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe"
IMAGE_BASE = 0x140000000

# ---- slice: the effective ocean simulation constants -------------------------------
# (name, va, kind, expected bits as u32)   kind: f32 | imm32
OCEAN_EFFECTIVE = [
    ("ocean.patchScale", 0x14550F780, "f32", 0x45800000),
    ("ocean.displacementScale", 0x14550F784, "f32", 0x3B800000),
    ("ocean.choppyScale", 0x14550F788, "f32", 0x3FB33333),
    ("ocean.perlinSize", 0x14550F78C, "f32", 0x40266666),
    ("ocean.perlinMovementSpeed", 0x14550F7E0, "f32", 0x3E99999A),
    ("ocean.perlinAmplitude0", 0x14550F7E4, "f32", 0x420C0000),
    ("ocean.perlinAmplitude1", 0x14550F7E8, "f32", 0x421C0000),
    ("ocean.perlinAmplitude2", 0x14550F7EC, "f32", 0x42380000),
    ("ocean.perlinGradient0", 0x14550F1F0, "f32", 0x40000000),
    ("ocean.perlinGradient1", 0x14550F1F4, "f32", 0x400CCCCD),
    ("ocean.perlinGradient2", 0x14550F1F8, "f32", 0x40266666),
    ("ocean.perlinOctave0", 0x14550F1FC, "f32", 0x3EE66666),
    ("ocean.perlinOctave1", 0x14550D610, "f32", 0x3E6B851F),
    ("ocean.perlinOctave2", 0x14550D894, "f32", 0x3F8B851F),
    ("ocean.waveSetA.amplitude", 0x14550F830, "f32", 0x3EA8F5C3),
    ("ocean.waveSetA.length", 0x14550F834, "f32", 0x437A0000),
    ("ocean.waveSetA.steepness", 0x14550F838, "f32", 0x3F800000),
    ("ocean.waveSetA.speed", 0x14550F83C, "f32", 0x447A0000),
    ("ocean.waveSetA.slot4", 0x141EC25F1, "imm32", 0x00000000),
    ("ocean.waveSetB.amplitude", 0x14550F820, "f32", 0x3EB33333),
    ("ocean.waveSetB.length", 0x14550F824, "f32", 0x44610000),
    ("ocean.waveSetB.steepness", 0x14550F828, "f32", 0x3E99999A),
    ("ocean.waveSetB.speed", 0x14550F82C, "f32", 0x447A0000),
    ("ocean.waveSetB.slot4", 0x141EC2603, "imm32", 0x0000000D),
]

# ---- slice: the constructor's defaults (not what the game runs with) ---------------
# (structure offset, name, expected u32)
OCEAN_DEFAULTS = [
    (0x00, "ocean.default.patchScale", 0x45800000),
    (0x04, "ocean.default.displacementScale", 0x3B800000),
    (0x08, "ocean.default.choppyScale", 0x3FB33333),
    (0x0C, "ocean.default.perlinSize", 0x40266666),
    (0x10, "ocean.default.perlinMovementSpeed", 0x3E99999A),
    (0x14, "ocean.default.perlinAmplitude0", 0x420C0000),
    (0x18, "ocean.default.perlinAmplitude1", 0x421C0000),
    (0x1C, "ocean.default.perlinAmplitude2", 0x42380000),
    (0x20, "ocean.default.perlinGradient0", 0x40000000),
    (0x24, "ocean.default.perlinGradient1", 0x400CCCCD),
    (0x28, "ocean.default.perlinGradient2", 0x40266666),
    (0x2C, "ocean.default.perlinOctave0", 0x3EE66666),
    (0x30, "ocean.default.perlinOctave1", 0x3E6B851F),
    (0x34, "ocean.default.perlinOctave2", 0x3F8B851F),
    (0x38, "ocean.default.waveSetA.amplitude", 0x3EA8F5C3),
    (0x3C, "ocean.default.waveSetA.length", 0x437A0000),
    (0x40, "ocean.default.waveSetA.steepness", 0x3F800000),
    (0x44, "ocean.default.waveSetA.speed", 0x447A0000),
    (0x48, "ocean.default.waveSetA.slot4", 0x00000000),
    (0x4C, "ocean.default.waveSetB.amplitude", 0x3EA8F5C3),
    (0x50, "ocean.default.waveSetB.length", 0x437A0000),
    (0x54, "ocean.default.waveSetB.steepness", 0x3F800000),
    (0x58, "ocean.default.waveSetB.speed", 0x447A0000),
    (0x5C, "ocean.default.waveSetB.slot4", 0x00000000),
]

DEFAULT_SLICE = {
    "name": "ocean-simulation-defaults",
    "kind": "code",
    "function": 0x141D157B0,
    "range": (0x141D157F2, 0x141D15890),
    "base_register": "rcx",
    "slots": OCEAN_DEFAULTS,
    "doc": "docs/anno1800/engine/ANNO1800-WATER-CONSTANTS-TRACE.md §1",
}


def sections(data):
    e = struct.unpack_from("<I", data, 0x3C)[0]
    n = struct.unpack_from("<H", data, e + 6)[0]
    optsz = struct.unpack_from("<H", data, e + 0x14)[0]
    base = e + 0x18 + optsz
    out = []
    for i in range(n):
        o = base + i * 40
        vsize, va, rawsize, raw = struct.unpack_from("<IIII", data, o + 8)
        out.append((va, raw, rawsize, vsize))
    return out


def va_to_offset(secs, va):
    rva = va - IMAGE_BASE
    for sva, raw, rawsize, vsize in secs:
        if sva <= rva < sva + max(vsize, rawsize):
            return raw + (rva - sva)
    return None


def read_data_slice(data, secs, spec):
    out = []
    for name, va, kind, want in spec:
        off = va_to_offset(secs, va)
        if off is None:
            out.append((name, va, None, want, "unmapped"))
            continue
        if kind == "imm32":
            code = data[off:off + 12]
            md = Cs(CS_ARCH_X86, CS_MODE_64)
            ins = next(md.disasm(code, va), None)
            if ins is None or ins.mnemonic != "mov" or "," not in ins.op_str:
                out.append((name, va, None, want, "no mov imm at this address"))
                continue
            tail = ins.op_str.rsplit(",", 1)[1].strip()
            if not tail[:1].isdigit() and not tail.startswith("0x"):
                out.append((name, va, None, want, "last operand is not an immediate"))
                continue
            got = (int(tail, 16) if tail.startswith("0x") else int(tail, 10)) & 0xFFFFFFFF
            out.append((name, va, got, want, f"{ins.mnemonic} {ins.op_str}"))
        else:
            got = struct.unpack_from("<I", data, off)[0]
            out.append((name, va, got, want, "static f32"))
    return out


def read_code_slice(data, secs, spec):
    lo, hi = spec["range"]
    off = va_to_offset(secs, lo)
    code = data[off:off + (hi - lo)]
    md = Cs(CS_ARCH_X86, CS_MODE_64)
    slots = {}
    for ins in md.disasm(code, lo):
        ops = ins.op_str
        if ins.mnemonic != "mov" or "ptr [%s" % spec["base_register"] not in ops or ", 0x" not in ops:
            continue
        try:
            imm = int(ops.rsplit(",", 1)[1].strip(), 16)
        except ValueError:
            continue
        if "dword ptr" in ops:
            size = 4
        elif "qword ptr" in ops:
            size = 8
        else:
            continue
        disp = 0
        if "+ 0x" in ops:
            disp = int(ops.split("[")[1].split("+")[1].split("]")[0].strip(), 16)
        elif "+ " in ops:
            # capstone prints displacements below 0xA in decimal (`[rcx + 4]`)
            disp = int(ops.split("[")[1].split("+")[1].split("]")[0].strip())
        slots[disp] = (imm & 0xFFFFFFFF, ins.address)
        if size == 8:
            slots[disp + 4] = (0, ins.address)
    return slots


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--exe", default=DEFAULT_EXE)
    ap.add_argument("--json")
    ap.add_argument("--quiet", action="store_true")
    ap.add_argument("--slice", choices=["effective", "defaults", "all"], default="all")
    args = ap.parse_args(argv)

    if not os.path.isfile(args.exe):
        print(f"NOT FOUND  {args.exe}", file=sys.stderr)
        return 2
    data = open(args.exe, "rb").read()
    secs = sections(data)
    sha = hashlib.sha256(data).hexdigest()

    failures = 0
    values = []
    want_eff = args.slice in ("effective", "all")
    want_def = args.slice in ("defaults", "all")

    if want_eff:
        if not args.quiet:
            print("== ocean-simulation-effective  (static tables + two immediates, "
                  "docs/anno1800/engine/ANNO1800-WATER-CONSTANTS-TRACE.md §1)")
            print(f"   {'name':36} {'u32':>10}  {'float':>16}  at")
        for name, va, got, want, how in read_data_slice(data, secs, OCEAN_EFFECTIVE):
            if got is None:
                failures += 1
                print(f"   FAIL {name}: {how}", file=sys.stderr)
                continue
            ok = got == want
            if not ok:
                failures += 1
                print(f"   FAIL {name}: 0x{got:08X} != expected 0x{want:08X}", file=sys.stderr)
            f = struct.unpack("<f", struct.pack("<I", got))[0]
            if not args.quiet:
                print(f"   {name:36} 0x{got:08X} {f:16.8g}  0x{va:X}  ({how})")
            values.append({"name": name, "u32": f"0x{got:08X}", "float": f,
                           "source": f"0x{va:X}", "slice": "ocean-simulation-effective"})

    if want_def:
        slots = read_code_slice(data, secs, DEFAULT_SLICE)
        if not args.quiet:
            print(f"\n== ocean-simulation-defaults  function 0x{DEFAULT_SLICE['function']:X}  "
                  f"(constructor stores, overwritten by the caller)")
        for disp, name, want in OCEAN_DEFAULTS:
            got = slots.get(disp)
            if got is None:
                failures += 1
                print(f"   FAIL {name}: no store at 0x{disp:02X}", file=sys.stderr)
                continue
            u32, addr = got
            if u32 != want:
                failures += 1
                print(f"   FAIL {name}: 0x{u32:08X} != expected 0x{want:08X}", file=sys.stderr)
            f = struct.unpack("<f", struct.pack("<I", u32))[0]
            if not args.quiet:
                print(f"   {name:36} 0x{u32:08X} {f:16.8g}  0x{addr:X}")
            values.append({"name": name, "u32": f"0x{u32:08X}", "float": f,
                           "source": f"0x{addr:X}", "slice": "ocean-simulation-defaults"})
        documented = {d for d, _n, _w in OCEAN_DEFAULTS}
        extra = sorted(set(slots) - documented)
        if extra:
            failures += 1
            print(f"   FAIL unexpected store(s) at offsets {', '.join(f'0x{d:02X}' for d in extra)}",
                  file=sys.stderr)

    if args.json:
        with open(args.json, "w", encoding="utf-8") as fh:
            json.dump({"exe": os.path.basename(args.exe), "sha256": sha,
                       "image_base": f"0x{IMAGE_BASE:X}", "values": values}, fh, indent=1)
        if not args.quiet:
            print(f"\nwrote {args.json}  ({len(values)} values, exe sha256 {sha[:16]}…)")
    print(f"\n{'PASS' if failures == 0 else 'FAIL'}  {len(values)} values, {failures} failure(s)")
    return 0 if failures == 0 else 1


if __name__ == "__main__":
    raise SystemExit(main())

