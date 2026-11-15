"""Test whether the +0x220 u64 in each member record is a hash of the member path.

Candidates: CRC32 over several encodings, FNV-1a 32, FNV-1 32, djb2, sdbm, and the first four bytes
of md5/sha1. Reports, per candidate, how many of the sampled records match.
"""
import zlib
import struct
import sys

PATH = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata\config.rda"
ENTRY = 560
SAMPLE = 200


def fnv1a32(b):
    h = 0x811C9DC5
    for c in b:
        h ^= c
        h = (h * 0x01000193) & 0xFFFFFFFF
    return h


def fnv1_32(b):
    h = 0x811C9DC5
    for c in b:
        h = (h * 0x01000193) & 0xFFFFFFFF
        h ^= c
    return h


def djb2(b):
    h = 5381
    for c in b:
        h = ((h * 33) + c) & 0xFFFFFFFF
    return h


def sdbm(b):
    h = 0
    for c in b:
        h = (c + (h << 6) + (h << 16) - h) & 0xFFFFFFFF
    return h


def records(path):
    size = __import__("os").path.getsize(path)
    with open(path, "rb") as f:
        head = f.read(0x318)
        off = struct.unpack_from("<Q", head, 0x310)[0]
        while 0 <= off <= size - 32:
            f.seek(off)
            flags, count, sa, sb, nxt = struct.unpack("<IIQQQ", f.read(32))
            if count:
                table = off - count * ENTRY
                f.seek(table)
                blk = f.read(count * ENTRY)
                for i in range(count):
                    rec = blk[i * ENTRY:(i + 1) * ENTRY]
                    end = 0
                    while end + 1 < len(rec) and rec[end:end + 2] != b"\x00\x00":
                        end += 2
                    name = rec[:end].decode("utf-16-le", "replace")
                    mo, st, up = struct.unpack_from("<QQQ", rec, 0x208)
                    hval, = struct.unpack_from("<Q", rec, 0x220)
                    if name and st:
                        yield name, mo, st, hval
            if nxt <= off or nxt > size:
                break
            off = nxt


def main():
    samples = []
    for rec in records(PATH):
        samples.append(rec)
        if len(samples) >= SAMPLE:
            break
    print(f"sampled {len(samples)} records; distinct hash words: "
          f"{len({s[3] for s in samples})}")

    cands = {
        "crc32(utf8)": lambda p: zlib.crc32(p.encode()) & 0xFFFFFFFF,
        "crc32(lower utf8)": lambda p: zlib.crc32(p.lower().encode()) & 0xFFFFFFFF,
        "crc32(utf16le)": lambda p: zlib.crc32(p.encode("utf-16-le")) & 0xFFFFFFFF,
        "fnv1a32(utf8)": lambda p: fnv1a32(p.encode()),
        "fnv1a32(lower)": lambda p: fnv1a32(p.lower().encode()),
        "fnv1_32(utf8)": lambda p: fnv1_32(p.encode()),
        "djb2(utf8)": lambda p: djb2(p.encode()),
        "sdbm(utf8)": lambda p: sdbm(p.encode()),
    }
    for name, fn in cands.items():
        hits = sum(1 for p, _m, _s, h in samples if fn(p) == (h & 0xFFFFFFFF))
        hits64 = sum(1 for p, _m, _s, h in samples if fn(p) == h)
        print(f"{name:18s} low32 matches: {hits:4d}/{len(samples)}   full64: {hits64}")

    # is the high dword constant?
    highs = {h >> 32 for *_x, h in samples}
    print("distinct high dwords:", len(highs), [hex(x) for x in list(highs)[:5]])


if __name__ == "__main__":
    main()
