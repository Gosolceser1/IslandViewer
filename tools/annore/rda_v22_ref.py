#!/usr/bin/env python3
"""Reference implementation of the RDA V2.2 container (read + write + key stream), with a self-test.

Every rule here comes from an instruction in Anno1800.exe.bndb and is named with its address; the
knowledge document is docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §2.9.

    python tools/annore/rda_v22_ref.py --read "<game>\\maindata\\data0.rda"
    python tools/annore/rda_v22_ref.py --selftest "<game>\\maindata"

Read rules
    header      0x318 B; "Resource File V2.2" at +0x000; first descriptor u64 at +0x310
                Rda_ReadHeader 0x140076d80 (0x140076d9c mov r8d,0x318 / 0x140076da8 cmp rax,0x318)
    descriptor  u32 flags, u32 count, u64 csize, u64 usize, u64 next
                Rda_NextBlock 0x140076ea0 (0x140076ee2 mov r8d,0x20 / 0x140076eee mov rax,[rbx+0x3d8])
    bounds      count <= 0x989680, csize <= 0xFFFFFFFF, usize <= 0xFFFFFFFF (0x140076f26/f33/f3c)
    payload     desc - csize (the engine computes tell()-0x20-csize with tell taken after the 0x20-byte
                descriptor read), minus 0x10 more when bit2 (Rda_LoadBlock 0x140076f80)
    decode      bit1 XOR then bit0 zlib (0x140077040 then 0x14007705f)
    entry       0x230 B: UTF-16 path (0x104 wchar), +0x208 offset, +0x210 csize, +0x218 usize,
                +0x220 mtime, +0x228/+0x22c reserved zero
    resident    bit2: 16-byte sub-header at desc-0x10, (delta, size), second payload at payload_start-delta
    tombstone   bit3: one entry with offset/size/time all zero
    nested      flags & 0xF == 0 and entry.offset != 0 -> compare 0x104 B with the magic, recurse
                CArchive_ReadDirectory 0x14007e480 (0x14007e8eb cmp rbx,0x104 / 0x14007e909 strncmp)

Write rules
    FUN_14007fd40 0x14007fd40: fresh target -> memset 0x318, sprintf_s(header,0x104,"%s",magic), write it
    FUN_1400766e0: descriptor flags, count = 1, csize = usize = 0x230, one entry record
    FUN_140076a10: fill path/mtime/offset/sizes, write member payload
    FUN_1400767f0: deflate the entry table when bit0, write it
    FUN_14007fd40: patch the previous "next" (header+0x310 for the first block), write the 0x20 descriptor,
                   then write its own next = EOF
"""
import struct
import sys
import zlib

MAGIC = b"Resource File V2.2"
HEADER = 0x318
ENTRY = 0x230
SEED = 0x71C71C71
MULT = 0x343FD
INC = 0x269EC3


def keystream(count):
    """MSVC rand() words after srand(0x71C71C71): rand 0x1443f7aac, srand 0x1443f7ad8."""
    state = SEED
    out = bytearray()
    for _ in range(count):
        state = (state * MULT + INC) & 0xFFFFFFFF
        out += struct.pack("<H", (state >> 16) & 0x7FFF)
    return bytes(out)


def xor_words(buf):
    """sub_14006ba80(buf,size) / sub_14006ba30(buf,size,seed): u16 words, size>>1, odd byte untouched."""
    n = len(buf) // 2
    ks = keystream(n)
    return bytes(a ^ b for a, b in zip(buf[:n * 2], ks)) + buf[n * 2:]


def decode(stored, flags, size):
    if flags & 2:
        stored = xor_words(stored)
    if flags & 1:
        stored = zlib.decompress(stored, 15)
    return stored


def encode(raw, flags):
    stored = zlib.compress(raw, 1) if flags & 1 else raw
    if flags & 2:
        stored = xor_words(stored)
    return stored


def read_entry(record):
    stop = 0
    while stop < 0x208 and (record[stop] | record[stop + 1]) != 0:
        stop += 2
    path = record[:stop].decode("utf-16-le", "replace")
    off, csize, usize, mtime = struct.unpack_from("<QQQQ", record, 0x208)
    return {"path": path, "offset": off, "csize": csize, "usize": usize, "mtime": mtime}


def read_rda(path, nested=False):
    """Return (header_first, blocks, entries). Blocks mirror the engine's descriptor walk."""
    with open(path, "rb") as f:
        f.seek(0, 2)
        size = f.tell()
        f.seek(0)
        header = f.read(HEADER)
        if len(header) != HEADER or header[:len(MAGIC)] != MAGIC:
            raise ValueError("%s: not a Resource File V2.2 container" % path)
        cursor = struct.unpack_from("<Q", header, 0x310)[0]
        blocks, entries = [], []
        while True:
            f.seek(cursor)
            flags, count, csize, usize, nxt = struct.unpack("<IIQQQ", f.read(32))
            if count > 0x989680 or csize > 0xFFFFFFFF or usize > 0xFFFFFFFF:
                raise ValueError("%s: descriptor 0x%x out of bounds" % (path, cursor))
            start = cursor - csize - (0x10 if flags & 4 else 0)
            f.seek(start)
            table = decode(f.read(csize), flags, usize)
            record = {"offset": cursor, "flags": flags, "count": count,
                      "csize": csize, "usize": usize, "next": nxt}
            blocks.append(record)
            for i in range(count):
                e = read_entry(table[i * ENTRY:(i + 1) * ENTRY])
                e["flags"] = flags
                entries.append(e)
            if nxt == size:
                break
            cursor = nxt
    return blocks, entries


def read_member(path, entry):
    with open(path, "rb") as f:
        f.seek(entry["offset"])
        stored = f.read(entry["csize"])
    return decode(stored, entry["flags"], entry["usize"])


def write_rda(path, members, flags=0):
    """Write one block per member, exactly as FUN_14007fd40/FUN_140076a10/FUN_1400767f0 do."""
    with open(path, "wb") as f:
        header = bytearray(HEADER)
        header[0:len(MAGIC)] = MAGIC
        f.write(header)
        for mpath, raw in members:
            base = f.tell()
            stored = encode(raw, flags)
            entry = bytearray(ENTRY)
            utf16 = mpath.encode("utf-16-le")[:0x206]
            entry[0:len(utf16)] = utf16
            # The engine's +0x220 is the source file's stat() time (0x140076a97/0x140076aa3). The reference
            # writes 0 because it is handed bytes, not a source file — the one intentional simplification.
            struct.pack_into("<QQQQ", entry, 0x208, f.tell(), len(stored), len(raw), 0)
            f.write(stored)
            table = encode(bytes(entry), flags)
            f.write(table)
            # patch the previous next: header+0x310 for the first block, else the last descriptor's +0x18
            end = f.tell()
            link = 0x310 if base == HEADER else base - 8
            f.seek(link)
            f.write(struct.pack("<Q", end))
            f.seek(end)
            f.write(struct.pack("<IIQQQ", flags, 1, len(table), ENTRY, 0))
            f.seek(end + 0x18)
            f.write(struct.pack("<Q", end + 0x20))
            f.seek(end + 0x20)


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 1
    if argv[1] == "--read":
        blocks, entries = read_rda(argv[2])
        print("blocks   %d" % len(blocks))
        for b in blocks:
            print("  desc 0x%-8x flags=%d count=%-5d csize=%-9d usize=%-9d next=0x%x"
                  % (b["offset"], b["flags"], b["count"], b["csize"], b["usize"], b["next"]))
        print("entries  %d" % len(entries))
        for e in entries[:5]:
            print("  %-64r off=0x%-9x csize=%-8d usize=%-8d mtime=%d" %
                  (e["path"], e["offset"], e["csize"], e["usize"], e["mtime"]))
        return 0
    if argv[1] != "--selftest":
        print(__doc__)
        return 1

    root = argv[2]
    errors = []

    # 1. key stream: first eight words from srand(0x71C71C71); the expected vector was computed
    #    independently in PowerShell from the same three constants (rand 0x1443f7aac, srand 0x1443f7ad8).
    ks = struct.unpack("<8H", keystream(8))
    print("keystream %r" % (ks,))
    expected = (0x63B2, 0x19F1, 0x3921, 0x23F7, 0x1FB2, 0x777C, 0x501C, 0x2374)
    if ks != expected:
        errors.append("keystream %r != %r" % (ks, expected))

    # 2. read a shipped archive
    data0 = root + r"\data0.rda"
    blocks, entries = read_rda(data0)
    print("data0     blocks=%d entries=%d" % (len(blocks), len(entries)))
    if len(blocks) != 3 or len(entries) != 5640:
        errors.append("data0 blocks/entries %d/%d, expected 3/5640" % (len(blocks), len(entries)))
    if entries[0]["path"] != "data/config/engine/ambientsettings/global/anno_7.xml":
        errors.append("data0 entry 0 is %r" % entries[0]["path"])
    xml = read_member(data0, entries[0])
    if not xml.lstrip().startswith(b"<"):
        errors.append("data0 entry 0 does not start with '<'")

    # 3. write -> read round-trip (uncompressed and compressed+XOR, the two writer modes)
    import os
    import tempfile
    for flags in (0, 3):
        out = os.path.join(tempfile.gettempdir(), "rda-ref-%d.rda" % flags)
        members = [("data/test/a.txt", b"hello rda\n" * 100),
                   ("data/test/b.bin", bytes(range(256)))]
        write_rda(out, members, flags)
        got_blocks, got_entries = read_rda(out)
        if len(got_blocks) != 2 or len(got_entries) != 2:
            errors.append("round-trip flags=%d: %d blocks / %d entries" % (flags, len(got_blocks), len(got_entries)))
        for (name, raw), e in zip(members, got_entries):
            if e["path"] != name or read_member(out, e) != raw:
                errors.append("round-trip flags=%d: %r mismatched" % (flags, name))
        print("round-trip flags=%d  blocks=%d entries=%d  %d B" % (flags, len(got_blocks), len(got_entries), os.path.getsize(out)))
        os.remove(out)

    print("errors    %d" % len(errors))
    for line in errors:
        print("  " + line)
    print("RESULT    %s" % ("PASS" if not errors else "FAIL"))
    return 0 if not errors else 2


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
