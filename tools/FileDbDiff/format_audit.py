"""Inventory every file format the game actually ships, from the engine's own index.

Reads `maindata\\file.db` (FileDB v3) with mmap, keeps live records only, groups by
extension, and prints counts, sizes and one sample path per extension. No guessing:
an extension that is absent here is not shipped.

Usage:
    python tools\\FileDbDiff\\format_audit.py
    python tools\\FileDbDiff\\format_audit.py --out docs\\anno1800\\readers\\FORMAT-INVENTORY.md
"""
from __future__ import annotations

import argparse
import collections
import mmap
import os
import struct
import sys

# The repository's convention is `python -I`, which drops the script directory from sys.path,
# so the shared resolver (tools/gameroot.py) is added explicitly.
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import gameroot  # noqa: E402

# The install path is machine state, resolved at run time by gameroot (ANNO_GAME_DIR, then
# ANNO1800_DIR, then the standard Steam roots, then an explicit error). It is never typed in here.


def u32(b, o):
    return struct.unpack_from("<I", b, o)[0]


def i32(b, o):
    return struct.unpack_from("<i", b, o)[0]


def align(n):
    return (n + 7) & ~7


def dictionaries(b):
    size = len(b)
    tag_offset = u32(b, size - 16)
    attrib_offset = u32(b, size - 12)

    def one(offset):
        count = u32(b, offset)
        ids = struct.unpack_from("<%dH" % count, b, offset + 4)
        pos = offset + 4 + 2 * count
        names = {}
        for ident in ids:
            end = b.find(b"\x00", pos)
            names[ident] = b[pos:end].decode("ascii", "replace")
            pos = end + 1
        return names

    return one(tag_offset), one(attrib_offset)


def main(argv=None):
    parser = argparse.ArgumentParser()
    parser.add_argument("--file", default=None,
                        help="index to inventory, file.db or file_h.db (default: ANNO_GAME_DIR, else "
                             "ANNO1800_DIR, else the standard Steam roots)")
    gameroot.profile_argument(parser)
    parser.add_argument("--out", default=None)
    args = parser.parse_args(argv)
    args.file = args.file or gameroot.maindata_file(gameroot.profile_from_args(args))

    with open(args.file, "rb") as handle:
        buf = mmap.mmap(handle.fileno(), 0, access=mmap.ACCESS_READ)
        size = len(buf)
        tag_names, attrib_names = dictionaries(buf)
        tags_offset = u32(buf, size - 16)
        name_of = {i: n for i, n in attrib_names.items()}
        file_name_id = next(i for i, n in name_of.items() if n == "FileName")
        size_id = next(i for i, n in name_of.items() if n == "UncompressedSize")
        flags_id = next(i for i, n in name_of.items() if n == "Flags")

        stats = collections.defaultdict(lambda: [0, 0, None])
        pos = 0
        stack = []
        while pos < tags_offset:
            length = i32(buf, pos)
            ident = struct.unpack_from("<H", buf, pos + 4)[0]
            pos += 8
            if ident == 0:
                if not stack:
                    break
                frame = stack.pop()
                if frame[0] and not (frame[3] & 8):
                    path = frame[1]
                    extension = path.rsplit(".", 1)[-1].lower() if "." in path.rsplit("/", 1)[-1] else "(none)"
                    entry = stats[extension]
                    entry[0] += 1
                    entry[1] += frame[2]
                    if entry[2] is None:
                        entry[2] = path
                continue
            if ident >= 0x8000:
                if stack:
                    if ident == file_name_id:
                        stack[-1][0] = True
                        stack[-1][1] = buf[pos:pos + length].decode("utf-16-le", "replace").rstrip("\x00")
                    elif ident == size_id:
                        stack[-1][2] = struct.unpack_from("<Q", buf, pos)[0]
                    elif ident == flags_id:
                        stack[-1][3] = u32(buf, pos)
                pos += align(length) if length else 0
            else:
                stack.append([False, None, 0, 0])

        total_files = sum(v[0] for v in stats.values())
        total_bytes = sum(v[1] for v in stats.values())
        rows = sorted(stats.items(), key=lambda kv: kv[1][1], reverse=True)

        lines = []
        lines.append("# File formats shipped in maindata")
        lines.append("")
        lines.append(f"Index: `{args.file}`")
        lines.append("")
        lines.append(f"Live files: **{total_files:,}**, **{total_bytes:,} bytes** ({total_bytes / 2**30:.1f} GiB).")
        lines.append("")
        lines.append("| extension | files | bytes | share | sample |")
        lines.append("|---|---:|---:|---:|---|")
        for extension, (count, nbytes, sample) in rows:
            share = 100.0 * nbytes / total_bytes if total_bytes else 0.0
            lines.append(f"| `.{extension}` | {count:,} | {nbytes:,} | {share:.2f}% | `{sample}` |")
        text = "\n".join(lines)

        if args.out:
            with open(args.out, "w", encoding="utf-8") as handle:
                handle.write(text + "\n")
            print(f"written: {args.out}")
        print(f"extensions: {len(rows)}  files: {total_files:,}  bytes: {total_bytes:,}")
        for extension, (count, nbytes, _) in rows[:25]:
            print(f"  .{extension:<10} {count:>9,}  {nbytes:>15,}")
        buf.close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
