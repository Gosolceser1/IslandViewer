#!/usr/bin/env python3
"""Extract shipped `.a7m` island bundles from `maindata\\*.rda` and validate them as nested RDA V2.2.

An `.a7m` is an RDA member whose own bytes are another RDA. Its blocks are writer-shaped — one entry
per block, zlib-compressed entry table — so this checks the decoded layout on the form the engine's
own writer produces (docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §2.1a, §2.8):

    header     0x318 B, "Resource File V2.2" at +0x000, first descriptor u64 at +0x310
    block      entry table at desc - csize (zlib when bit0), 0x230 record per entry
    entry      path, +0x208 offset, +0x210 stored, +0x218 size, +0x220 mtime, +0x228/+0x22c zero
    member     stored bytes at the entry offset, zlib when the block sets bit0

    python tools/annore/rda_a7m_verify.py "<game>\\maindata" [count]
"""
import glob
import os
import struct
import sys
import zlib

ENTRY = 0x230
MAGIC = b"Resource File V2.2"


def key_stream(n):
    state = 0x71C71C71
    out = bytearray()
    while len(out) < n:
        state = (state * 0x343FD + 0x269EC3) & 0xFFFFFFFF
        out += struct.pack("<H", (state >> 16) & 0x7FFF)
    return bytes(out[:n])


def decode(stored, flags, size):
    if flags & 2:
        stored = bytes(a ^ b for a, b in zip(stored, key_stream(len(stored))))
    if flags & 1:
        stored = zlib.decompress(stored, 15)
    return stored, len(stored) == size


def entries(path):
    with open(path, "rb") as f:
        f.seek(0, 2)
        end = f.tell()
        f.seek(0)
        header = f.read(0x318)
        if header[:len(MAGIC)] != MAGIC:
            return
        d = struct.unpack_from("<Q", header, 0x310)[0]
        while True:
            f.seek(d)
            flags, count, csize, usize, nxt = struct.unpack("<IIQQQ", f.read(32))
            if count:
                f.seek(d - csize - (0x10 if flags & 4 else 0))
                table, ok = decode(f.read(csize), flags, usize)
                if not ok:
                    return
                for i in range(count):
                    e = table[i * ENTRY:(i + 1) * ENTRY]
                    stop = 0
                    while stop < 0x208 and (e[stop] | e[stop + 1]) != 0:
                        stop += 2
                    p = e[:stop].decode("utf-16-le", "replace")
                    off, cs, us, _mt = struct.unpack_from("<QQQQ", e, 0x208)
                    if not (flags & 8):
                        yield p, off, cs, us, flags
            if nxt == end:
                break
            d = nxt


def parse_bundle(name, buf):
    """Validate one nested RDA; returns (blocks, entries, errors)."""
    errors = []
    if buf[:18] != MAGIC:
        return 0, 0, ["%s: no magic" % name]
    if any(buf[0x12:0x310]):
        errors.append("%s: header +0x012..0x30f not zero" % name)
    d = struct.unpack_from("<Q", buf, 0x310)[0]
    blocks = rows = 0
    while True:
        flags, count, csize, usize, nxt = struct.unpack_from("<IIQQQ", buf, d)
        table, ok = decode(buf[d - csize - (0x10 if flags & 4 else 0):d - (0x10 if flags & 4 else 0)], flags, usize)
        if not ok or len(table) != count * ENTRY:
            errors.append("%s: block 0x%x table %d != %d * 0x230" % (name, d, len(table), count))
        for i in range(min(count, len(table) // ENTRY)):
            e = table[i * ENTRY:(i + 1) * ENTRY]
            stop = 0
            while stop < 0x208 and (e[stop] | e[stop + 1]) != 0:
                stop += 2
            p = e[:stop].decode("utf-16-le", "replace")
            off, cs, us, _mt = struct.unpack_from("<QQQQ", e, 0x208)
            tail = struct.unpack_from("<II", e, 0x228)
            if tail != (0, 0):
                errors.append("%s: %s +0x228 = %r" % (name, p, tail))
            if off + cs > len(buf):
                errors.append("%s: %s offset outside bundle" % (name, p))
            else:
                body, ok = decode(buf[off:off + cs], flags, us)
                if not ok:
                    errors.append("%s: %s stored %d != %d" % (name, p, len(body), us))
            rows += 1
        blocks += 1
        if nxt == len(buf):
            break
        if not (0 < nxt < len(buf)):
            errors.append("%s: next 0x%x outside bundle" % (name, nxt))
            break
        d = nxt
    return blocks, rows, errors


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 1
    root = argv[1]
    want = int(argv[2]) if len(argv) > 2 else 5
    done = 0
    blocks = rows = 0
    errors = []
    for path in sorted(glob.glob(os.path.join(root, "*.rda"))):
        for p, off, cs, us, flags in entries(path):
            if not p.endswith(".a7m"):
                continue
            with open(path, "rb") as f:
                f.seek(off)
                stored = f.read(cs)
            buf, ok = decode(stored, flags, us)
            if not ok:
                errors.append("%s: member stored %d != %d" % (p, len(buf), us))
                continue
            b, r, errs = parse_bundle(p, buf)
            blocks += b
            rows += r
            errors.extend(errs)
            print("%-34s %9d B  blocks %d  entries %d" % (os.path.basename(p), len(buf), b, r))
            done += 1
            if done >= want:
                break
        if done >= want:
            break
    print("bundles       %d" % done)
    print("blocks        %d" % blocks)
    print("entries       %d" % rows)
    print("errors        %d" % len(errors))
    for line in errors[:20]:
        print("  " + line)
    verdict = "PASS" if done and not errors else "FAIL"
    print("RESULT        %s" % verdict)
    return 0 if verdict == "PASS" else 2


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
