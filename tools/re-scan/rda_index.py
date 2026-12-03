"""Index every file of the Anno 1800 RDA archives without reading the archives whole (Anno 1800).

Same layout as tools/rda_entry.py (proven there): header 0x318, first block offset u64 at 0x310; block header 0x20 at
the block offset (u32 flags, u32 count, u64 stored, u64 uncomp, u64 next); the directory payload sits BEFORE the
block header (zlib when flags & 1), count x 0x230-byte entries (UTF-16 name[260], u64 offset +0x208, comp +0x210,
uncomp +0x218). Only the directory blocks are seeked to and read, so an archive of several GB costs a few MB.

  python -I tools/re-scan/rda_index.py <maindata dir> <out.tsv>
Output TSV: archive, block flags, name, offset, comp, uncomp. Later archives override earlier ones in the game,
so a name present in several archives keeps every row (the last one by archive number is the one the game loads).
"""
import os
import re
import struct
import sys
import zlib

ENTRY = 0x230


def index(path):
    rows = []
    with open(path, "rb") as fh:
        if fh.read(18) != b"Resource File V2.2":
            raise SystemExit(f"{path}: not an RDA V2.2")
        fh.seek(0x310)
        off = struct.unpack("<Q", fh.read(8))[0]
        size = os.fstat(fh.fileno()).st_size
        guard = 0
        while off and off + 0x20 <= size and guard < 1_000_000:
            guard += 1
            fh.seek(off)
            flags, count, stored, uncomp, nxt = struct.unpack("<IIQQQ", fh.read(0x20))
            # A memory-resident block (flags & 4) keeps a 16-byte header (u64 packed size, u64 unpacked size of the
            # block's file blob) directly before the block header, so its directory ends 16 bytes earlier. Reading it
            # without that shift cut 16 bytes off every name (data8.rda: "phics/..." for "data/graphics/...").
            start = off - stored - (16 if flags & 4 else 0)
            if count and stored and start >= 0:
                fh.seek(start)
                raw = fh.read(stored)
                try:
                    body = zlib.decompress(raw) if flags & 1 else raw
                except zlib.error:
                    body = b""
                for i in range(min(count, len(body) // ENTRY)):
                    e = body[i * ENTRY:(i + 1) * ENTRY]
                    name = e[:0x208].decode("utf-16-le", "ignore").split("\x00")[0]
                    eoff, csz, usz = struct.unpack_from("<QQQ", e, 0x208)
                    rows.append((flags, name, eoff, csz, usz))
            off = nxt
    return rows


def main(argv):
    root, out = argv[1], argv[2]
    archives = sorted((f for f in os.listdir(root) if re.fullmatch(r"data\d+\.rda", f)), key=lambda f: int(re.findall(r"\d+", f)[0]))
    total = 0
    with open(out, "w", encoding="utf-8", newline="") as o:
        o.write("archive\tflags\tname\toffset\tcomp\tuncomp\n")
        for a in archives:
            rows = index(os.path.join(root, a))
            total += len(rows)
            for flags, name, eoff, csz, usz in rows:
                o.write(f"{a}\t{flags}\t{name}\t{eoff}\t{csz}\t{usz}\n")
            print(f"{a}: {len(rows):,} entries", flush=True)
    print(f"total {total:,} entries -> {out}")


if __name__ == "__main__":
    main(sys.argv)
