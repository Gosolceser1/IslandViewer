#!/usr/bin/env python3
"""Verify the decoded RDA V2.2 layout against a whole `maindata` population.

Walks every `*.rda` in the given directory, reading only the header, the 32-byte block descriptors
and each block's entry table (seek, never the member payloads), and checks the layout decoded in
docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §2:

    header      0x318 B, "Resource File V2.2" at +0x000, first descriptor u64 at +0x310
    descriptor  u32 flags (+0), u32 entryCount (+4), u64 csize (+8), u64 usize (+16), u64 next (+24)
                  bit0 zlib, bit1 XOR (MSVC rand, srand 0x71c71c71), bit2 resident, bit3 tombstone
    payload     desc - csize, minus 0x10 when bit2 (sub-header at desc-0x10)
    entry       UTF-16 path in 0x208 B, then +0x208 offset, +0x210 csize, +0x218 usize,
                +0x220 mtime, +0x228/+0x22c reserved (must be zero)

Reports deviations instead of stopping at the first, and prints the live/tombstone split so the
counts can be compared with the file census.

    python tools/annore/rda_verify_layout.py "<game>\\maindata"
"""
import glob
import os
import struct
import sys
import zlib

ENTRY = 0x230
HEADER = 0x318
MAGIC = b"Resource File V2.2"


def key_stream(n):
    """MSVC rand() u16 words, srand(0x71c71c71) — RdaKeyStream / FUN_14006ba80."""
    state = 0x71C71C71
    out = bytearray()
    while len(out) < n:
        state = (state * 0x343FD + 0x269EC3) & 0xFFFFFFFF
        out += struct.pack("<H", (state >> 16) & 0x7FFF)
    return bytes(out[:n])


def main(argv):
    if len(argv) != 2:
        print(__doc__)
        return 1
    root = argv[1]
    files = sorted(glob.glob(os.path.join(root, "*.rda")))
    print("archives      %d" % len(files))

    bad = []
    tail_nonzero = []
    flags_seen = {}
    live = deleted = live_blocks = del_blocks = blocks_total = 0
    mtimes = []
    zero_offset_live = 0

    for path in files:
        name = os.path.basename(path)
        with open(path, "rb") as f:
            f.seek(0, os.SEEK_END)
            size = f.tell()
            f.seek(0)
            header = f.read(HEADER)
            if len(header) != HEADER or header[:len(MAGIC)] != MAGIC:
                bad.append("%s: header/magic" % name)
                continue
            if any(header[0x12:0x310]):
                bad.append("%s: header +0x012..0x30f not zero" % name)
            desc = struct.unpack_from("<Q", header, 0x310)[0]
            while True:
                f.seek(desc)
                d = f.read(32)
                if len(d) != 32:
                    bad.append("%s: short descriptor at 0x%x" % (name, desc))
                    break
                flags, count, csize, usize, nxt = struct.unpack("<IIQQQ", d)
                flags_seen[flags] = flags_seen.get(flags, 0) + 1
                if usize != count * ENTRY:
                    bad.append("%s: block 0x%x usize %d != count %d * 0x230" % (name, desc, usize, count))
                start = desc - csize - (0x10 if flags & 4 else 0)
                if start < HEADER:
                    bad.append("%s: block 0x%x payload before header" % (name, desc))
                    break
                f.seek(start)
                payload = f.read(csize)
                if len(payload) != csize:
                    bad.append("%s: short payload at 0x%x" % (name, start))
                    break
                if flags & 2:
                    payload = bytes(a ^ b for a, b in zip(payload, key_stream(len(payload))))
                if flags & 1:
                    try:
                        payload = zlib.decompress(payload)
                    except zlib.error as exc:
                        bad.append("%s: block 0x%x zlib %s" % (name, desc, exc))
                        break
                if len(payload) != usize:
                    bad.append("%s: block 0x%x decoded %d != %d" % (name, desc, len(payload), usize))
                tomb = (flags & 8) != 0
                if tomb:
                    del_blocks += 1
                else:
                    live_blocks += 1
                for i in range(min(count, len(payload) // ENTRY)):
                    e = payload[i * ENTRY:(i + 1) * ENTRY]
                    t228, t22c = struct.unpack_from("<II", e, 0x228)
                    if t228 or t22c:
                        tail_nonzero.append((name, flags, i, t228, t22c))
                    if tomb:
                        deleted += 1
                        if any(e[0x208:0x228]):
                            bad.append("%s: tombstone 0x%x entry %d has data" % (name, desc, i))
                    else:
                        live += 1
                        mtimes.append(struct.unpack_from("<Q", e, 0x220)[0])
                        if struct.unpack_from("<Q", e, 0x208)[0] == 0:
                            zero_offset_live += 1
                blocks_total += 1
                if nxt == size:
                    break
                if not (0 < nxt < size):
                    bad.append("%s: next 0x%x outside file" % (name, nxt))
                    break
                desc = nxt

    print("blocks        %d  (live %d, tombstone %d; flags %r)" %
          (blocks_total, live_blocks, del_blocks, dict(sorted(flags_seen.items()))))
    print("records       %d  (live %d, tombstone %d)" % (live + deleted, live, deleted))
    print("entry +0x228/+0x22c non-zero: %d" % len(tail_nonzero))
    if tail_nonzero[:5]:
        print("  first: %r" % (tail_nonzero[:5],))
    print("live entries with offset 0: %d" % zero_offset_live)
    print("deviations    %d" % len(bad))
    for line in bad[:20]:
        print("  " + line)
    if mtimes:
        print("live mtime    %d .. %d" % (min(mtimes), max(mtimes)))
    verdict = "PASS" if not bad and not tail_nonzero else "FAIL"
    print("RESULT        %s" % verdict)
    return 0 if verdict == "PASS" else 2


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
