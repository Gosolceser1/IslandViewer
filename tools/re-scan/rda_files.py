"""Iterate the live files of the Anno 1800 RDA archives with their bytes (Anno 1800).

Uses the index from rda_index.py. Live copy = highest archive number, deleted blocks (flags & 8) skipped. Plain entries
are read at their offset; memory-resident blocks (flags & 4) are unpacked from their block blob (16-byte size header
before the block header, directory before it, blob before the directory; zlib when flags & 1).

    from rda_files import live_files
    for name, data in live_files(maindata, index_tsv, lambda n: n.endswith('.cfg')): ...
"""
import os
import re
import zlib


def _live(index_tsv, want):
    live = {}
    for line in open(index_tsv, encoding="utf-8"):
        a, flags, name, off, comp, uncomp = line.rstrip("\n").split("\t")
        if a == "archive":
            continue
        flags = int(flags)
        nl = name.lower()
        if flags & 8 or not want(nl):
            continue
        n = int(re.findall(r"\d+", a)[0])
        if nl not in live or n >= live[nl][0]:
            live[nl] = (n, a, flags, name, int(off), int(uncomp))
    return live


def live_files(root, index_tsv, want):
    live = _live(index_tsv, want)
    plain = [v for v in live.values() if not v[2] & 4]
    resident = {}
    for v in live.values():
        if v[2] & 4:
            resident.setdefault(v[1], set()).add(v[3].lower())
    handles = {}
    for n, a, flags, name, off, size in sorted(plain, key=lambda v: (v[1], v[4])):
        fh = handles.get(a) or handles.setdefault(a, open(os.path.join(root, a), "rb"))
        fh.seek(off)
        yield name, fh.read(size)
    for a, names in resident.items():
        fh = handles.get(a) or handles.setdefault(a, open(os.path.join(root, a), "rb"))
        fh.seek(0x310)
        off = int.from_bytes(fh.read(8), "little")
        size = os.fstat(fh.fileno()).st_size
        while off and off + 0x20 <= size:
            fh.seek(off)
            head = fh.read(0x20)
            flags, count = int.from_bytes(head[0:4], "little"), int.from_bytes(head[4:8], "little")
            stored, nxt = int.from_bytes(head[8:16], "little"), int.from_bytes(head[24:32], "little")
            if flags & 4 and not flags & 8 and count:
                fh.seek(off - 16)
                blob_packed = int.from_bytes(fh.read(8), "little")
                fh.seek(off - 16 - stored)
                body = fh.read(stored)
                fh.seek(off - 16 - stored - blob_packed)
                blob = fh.read(blob_packed)
                if flags & 1:
                    body, blob = zlib.decompress(body), zlib.decompress(blob)
                for i in range(min(count, len(body) // 0x230)):
                    e = body[i * 0x230:(i + 1) * 0x230]
                    name = e[:0x208].decode("utf-16-le", "ignore").split("\x00")[0]
                    if name.lower() in names:
                        eo = int.from_bytes(e[0x208:0x210], "little")
                        us = int.from_bytes(e[0x218:0x220], "little")
                        yield name, blob[eo:eo + us]
            off = nxt
    for fh in handles.values():
        fh.close()
