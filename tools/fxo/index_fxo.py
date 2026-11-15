"""Index the game's compiled shaders: every entry point in every `.fxo` of `maindata`.

The `.fxo` cache is read by the engine as its prepared-effect store. A file is a flat list of
tagged records; `0x8008` carries the compiled DXBC blob and `0x8001` the entry-point name.
The layout is measured from the shipped bytes (see `docs/anno1800/readers/READER-FXO.md`);
this tool has no opinion about the renderer and writes only what it reads.

Two modes:

    python index_fxo.py dir   <cache dir> <out.tsv>     index an already-extracted cache directory
    python index_fxo.py scan  <maindata>  <regex> <out.tsv>
                                                        stream every archive, no extraction, and
                                                        keep the paths whose entry names match

The `scan` mode is the one that answers "does the game ship a compiled <entry>?" without
writing 9 GB of cache files to disk.
"""
from __future__ import annotations

import os
import re
import struct
import sys
import zlib

ENTRY = 0x230
TAG_NAME = 0x8001
TAG_VALUE = 0x8002
TAG_BYTECODE = 0x8008


def read_name(data: bytes, start: int) -> tuple[str, int]:
    """NUL-terminated ASCII name at `start`, and the offset just past the terminator."""
    i = start
    while i < len(data) and i - start < 256 and data[i] != 0:
        i += 1
    return data[start:i].decode("ascii", "ignore"), min(len(data), i + 1)


def entries(data: bytes):
    """Yield (entry_point, dxbc_size, blob_offset) for every compiled shader in one .fxo."""
    i = 0
    name = ""
    while i + 8 <= len(data):
        tag = struct.unpack_from("<I", data, i)[0]
        if tag == TAG_NAME:
            name, i = read_name(data, i + 4)
            continue
        if tag == TAG_BYTECODE and data[i + 4:i + 8] == b"DXBC":
            declared = struct.unpack_from("<i", data, i + 28)[0]
            if 32 <= declared <= len(data) - i - 4:
                yield name, declared, i + 4
                i += 4 + declared
                continue
        i += 4


def index_dir(root: str, out: str) -> None:
    rows, files = 0, 0
    with open(out, "w", encoding="utf-8") as o:
        o.write("fxo\tentry\tsize\tblob_offset\n")
        for dirpath, _, names in os.walk(root):
            for fn in names:
                if not fn.lower().endswith(".fxo"):
                    continue
                p = os.path.join(dirpath, fn)
                try:
                    data = open(p, "rb").read()
                except OSError:
                    continue
                files += 1
                rel = os.path.relpath(p, root)
                for entry, size, off in entries(data):
                    o.write(f"{rel}\t{entry}\t{size}\t{off}\n")
                    rows += 1
    print(f"{files} .fxo file(s), {rows} shader record(s) -> {out}")


def rda_entries(path: str):
    """Stream (name, data_offset, compressed_size, uncompressed_size) from one .rda."""
    with open(path, "rb") as fh:
        head = fh.read(0x320)
        if head[:18] != b"Resource File V2.2":
            return
        off = struct.unpack_from("<Q", head, 0x310)[0]
        guard = 0
        while off and guard < 400000:
            guard += 1
            fh.seek(off)
            hdr = fh.read(0x20)
            if len(hdr) < 0x20:
                break
            flags, count, stored, _uncomp, nxt = struct.unpack("<IIQQQ", hdr)
            if count and stored:
                pay = off - stored
                if pay >= 0:
                    fh.seek(pay)
                    raw = fh.read(stored)
                    try:
                        body = zlib.decompress(raw) if (flags & 1) else raw
                    except Exception:
                        body = b""
                    if len(body) >= count * ENTRY:
                        for i in range(count):
                            e = body[i * ENTRY:(i + 1) * ENTRY]
                            name = e[:0x208].decode("utf-16-le", "ignore").split("\x00")[0]
                            eoff, csz, usz = struct.unpack_from("<QQQ", e, 0x208)
                            yield name, eoff, csz, usz
            off = nxt


def scan(maindata: str, pattern: re.Pattern[str], out: str) -> None:
    hits = 0
    archives = sorted(f for f in os.listdir(maindata) if f.lower().endswith(".rda"))
    with open(out, "w", encoding="utf-8") as o:
        o.write("archive\tpath\tsize\tentry_points\n")
        for arc in archives:
            p = os.path.join(maindata, arc)
            with open(p, "rb") as fh:
                for name, eoff, csz, usz in rda_entries(p):
                    if not name.lower().endswith(".fxo"):
                        continue
                    fh.seek(eoff)
                    raw = fh.read(csz)
                    try:
                        data = zlib.decompress(raw) if csz != usz else raw
                    except Exception:
                        continue
                    names = [e for e, _s, _o in entries(data)]
                    if any(pattern.search(n) for n in names):
                        hits += 1
                        o.write(f"{arc}\t{name}\t{usz}\t{','.join(dict.fromkeys(names))}\n")
                        if hits % 200 == 0:
                            o.flush()
                            print(f"{hits} hit(s) ... {arc} {name}", flush=True)
    print(f"{hits} matching .fxo file(s) -> {out}")


def main(argv: list[str]) -> int:
    if len(argv) >= 4 and argv[1] == "dir":
        index_dir(argv[2], argv[3])
        return 0
    if len(argv) >= 5 and argv[1] == "scan":
        scan(argv[2], re.compile(argv[3]), argv[4])
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
