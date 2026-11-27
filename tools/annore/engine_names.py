#!/usr/bin/env python
"""Harvest the names the engine carries about itself, into one TSV — repeatable, no typed lists.

An Anno executable ships its assert/log strings, and those strings name the engine's own
functions and source files (`rdsdk::CInOutBinary::ReadFromFile`,
`D:\\Projects\\Anno7\\Source\\Components\\RDSdk\\IO\\InOutBinary.cpp`). They also carry the
engine's enum names (`EFT_PARTICLE`), its data-path templates (`data/ui/studio/generated/{}`) and
the data field names its code accesses (`ArchiveMap`).

This tool scans the exe for **NUL-terminated strings** (ASCII and UTF-16LE), classifies each one
and records the **VA it sits at** — the index the readers catalogue is built from. It is a *name
index*, not a claim: a name being present does not mean code uses it; `ghidra.ps1 whereis --raw`
and `refs` answer that per name.

Usage
    python engine_names.py [--exe PATH] [--out PATH] [--quiet]

Default output: docs/anno1800/readers/data/ENGINE-NAMES.tsv
Columns: kind, name, va, encoding, occurrences

kinds
    source_path   the engine's own .cpp path (assert provenance)
    member        namespace::Class::Method or Class::field
    enum          EFT_ / MT_ / ST_ / ET_ engine enum constants
    path          a data/... or {}-template path
    message       a log/assert text containing a {} placeholder
"""
import argparse
import collections
import os
import re
import struct
import sys

DEFAULT_EXE = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe"
DEFAULT_OUT = os.path.join("docs", "anno1800", "readers", "data", "ENGINE-NAMES.tsv")
IMAGE_BASE = 0x140000000

ASCII_STR = re.compile(rb"[\x20-\x7E]{6,300}")
WIDE_STR = re.compile(rb"(?:[\x20-\x7E]\x00){6,300}")

MEMBER = re.compile(r"^(?:[A-Za-z_][A-Za-z0-9_]*::){1,6}[~A-Za-z_][A-Za-z0-9_]{2,70}$")
SOURCE = "D:\\Projects\\Anno7\\Source\\"
ENUM = re.compile(r"^(?:EFT|MT|ST|ET)_[A-Z0-9_]{2,60}$")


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


def to_va(secs, off):
    for va, raw, rawsize, vsize in secs:
        if raw <= off < raw + max(rawsize, 1):
            return IMAGE_BASE + va + (off - raw)
    return None


def is_nul_bound(data, start, end, wide):
    """The string must be NUL-terminated and start at a NUL/边界 boundary."""
    if wide:
        if data[end:end + 2] != b"\x00\x00":
            return False
        return start < 2 or data[start - 2:start] == b"\x00\x00" or start < 0x200
    if data[end:end + 1] != b"\x00":
        return False
    return start == 0 or data[start - 1] == 0 or data[start - 1] < 0x20


def classify(text):
    if text.startswith(SOURCE):
        return "source_path"
    if MEMBER.match(text):
        return "member"
    if ENUM.match(text):
        return "enum"
    if " " not in text and ("{" in text) and ("/" in text or text.startswith("data")):
        return "path"
    if "{}" in text and " " in text and "\\x" not in text:
        return "message"
    return None


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--exe", default=DEFAULT_EXE)
    ap.add_argument("--out", default=DEFAULT_OUT)
    ap.add_argument("--quiet", action="store_true")
    args = ap.parse_args(argv)

    data = open(args.exe, "rb").read()
    secs = sections(data)
    found = {}          # (kind, name, encoding) -> [va, occurrences]

    def add(kind, name, off, enc):
        key = (kind, name, enc)
        va = to_va(secs, off)
        cur = found.get(key)
        if cur is None:
            found[key] = [va, 1]
        else:
            cur[1] += 1

    for m in ASCII_STR.finditer(data):
        s, e = m.start(), m.end()
        if not is_nul_bound(data, s, e, False):
            continue
        try:
            text = data[s:e].decode("ascii")
        except UnicodeDecodeError:
            continue
        kind = classify(text)
        if kind:
            add(kind, text, s, "ascii")

    for m in WIDE_STR.finditer(data):
        s, e = m.start(), m.end()
        if not is_nul_bound(data, s, e, True):
            continue
        try:
            text = data[s:e].decode("utf-16-le")
        except UnicodeDecodeError:
            continue
        kind = classify(text)
        if kind:
            add(kind, text, s, "utf16")

    rows = sorted(((k, n, enc, va, c) for (k, n, enc), (va, c) in found.items()),
                  key=lambda r: (r[0], r[1]))
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("kind\tname\tva\tencoding\toccurrences\n")
        for kind, name, enc, va, count in rows:
            fh.write(f"{kind}\t{name}\t{'0x%X' % va if va else ''}\t{enc}\t{count}\n")

    counts = collections.Counter(kind for kind, *_ in rows)
    if not args.quiet:
        for kind in sorted(counts):
            print(f"  {kind:12} {counts[kind]:6d}")
        print(f"  {'TOTAL':12} {len(rows):6d}  -> {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
