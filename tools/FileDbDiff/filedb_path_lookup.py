"""Resolve virtual paths in Anno 1800's maindata\\file.db (FileDB v3).

Single streaming pass, O(depth) memory, read-only mmap.

Container format (published, not reverse-engineered here):
  v1      https://github.com/lysannschlegel/RDAExplorer/wiki/file.db-format
  v2 / v3 https://github.com/anno-mods/FileDBReader/wiki/Anno-Fileformats:-compression-version-2-%26-3

Shipped tree (proven by walking the bytes):

    ArchiveMap
      FileTree
        PathMap  @0x8000 = "data"          <- one path segment per PathMap node
          None
            PathMap  @0x8000 = "config"
              ...
                None                       <- file record (anonymous node)
                  @FileName @ArchiveFileIndex @Flags @Position @CompressedSize ...
                FileMap  @0x8000 = "x.xml" <- the same record, wrapped (17,093 of 1,048,916)
      ArchiveFiles
        None  @0x8000 = "maindata/data0.rda"  @0x8000 = <index>

`FileName` carries the full virtual path, so a lookup matches on it directly; the
PathMap/FileMap trie is only an accelerator.

Usage:
    python tools\\FileDbDiff\\filedb_path_lookup.py data/config/export/main/asset/assets.xml
    python tools\\FileDbDiff\\filedb_path_lookup.py --grep assets.xml
    python tools\\FileDbDiff\\filedb_path_lookup.py --list-archives
"""
from __future__ import annotations

import argparse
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

RECORD_FIELDS = (
    "FileName", "ArchiveFileIndex", "Flags", "Position", "CompressedSize",
    "UncompressedSize", "ModificationTime", "ResidentBufferIndex",
)
U32_FIELDS = {
    "ArchiveFileIndex", "Flags", "Position", "CompressedSize",
    "UncompressedSize", "ResidentBufferIndex", "Size",
}


def u32(buf, off: int) -> int:
    return struct.unpack_from("<I", buf, off)[0]


def i32(buf, off: int) -> int:
    return struct.unpack_from("<i", buf, off)[0]


def align(value: int) -> int:
    return (value + 7) & ~7


def read_dictionaries(buf):
    size = len(buf)
    tag_offset = u32(buf, size - 16)
    attrib_offset = u32(buf, size - 12)

    def one(offset):
        count = u32(buf, offset)
        ids = struct.unpack_from("<%dH" % count, buf, offset + 4)
        pos = offset + 4 + 2 * count
        names = {}
        for ident in ids:
            end = buf.find(b"\x00", pos)
            names[ident] = buf[pos:end].decode("ascii", "replace")
            pos = end + 1
        return names

    return one(tag_offset), one(attrib_offset)


def utf16(raw: bytes) -> str:
    return raw.decode("utf-16-le", "replace").rstrip("\x00")


def decode(name: str, raw: bytes):
    if name in ("FileName", "LastArchiveFile"):
        return utf16(raw)
    if name in U32_FIELDS and len(raw) == 4:
        return struct.unpack_from("<I", raw, 0)[0]
    if len(raw) == 4:
        return struct.unpack_from("<I", raw, 0)[0]
    if len(raw) == 8:
        return struct.unpack_from("<Q", raw, 0)[0]
    return raw.hex()


class Frame:
    __slots__ = ("kind", "segment", "record", "has_file_name")

    def __init__(self, kind: str):
        self.kind = kind
        self.segment = None
        self.record = {}
        self.has_file_name = False


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("path", nargs="?", help="virtual path to resolve")
    parser.add_argument("--file", default=None,
                        help="index to read, file.db or file_h.db (default: ANNO_GAME_DIR, else "
                             "ANNO1800_DIR, else the standard Steam roots)")
    gameroot.profile_argument(parser)
    parser.add_argument("--grep", help="list every FileName containing this substring")
    parser.add_argument("--list-archives", action="store_true")
    args = parser.parse_args(argv)
    args.file = args.file or gameroot.maindata_file(gameroot.profile_from_args(args))

    if not args.path and not args.grep and not args.list_archives:
        parser.error("give a path, --grep or --list-archives")

    with open(args.file, "rb") as handle:
        buf = mmap.mmap(handle.fileno(), 0, access=mmap.ACCESS_READ)
        tag_names, attrib_names = read_dictionaries(buf)
        anon_id = 0x8000

        stack: list[Frame] = []
        pos = 0
        matches = []
        archives = []
        total = 0

        while True:
            length = i32(buf, pos)
            ident = i32(buf, pos + 4)
            pos += 8

            if ident <= 0:
                if not stack:
                    break
                frame = stack.pop()
                if frame.has_file_name:
                    total += 1
                    file_name = frame.record["FileName"]
                    if (args.path and file_name == args.path) or (args.grep and args.grep in file_name):
                        matches.append(frame.record)
                elif frame.segment is not None and any(f.kind == "ArchiveFiles" for f in stack):
                    archives.append(frame.segment)
                continue

            if ident >= 0x8000:
                raw = buf[pos:pos + length]
                pos += align(length) if length else 0
                name = attrib_names.get(ident, f"0x{ident:04x}")
                if not stack:
                    continue
                if ident == anon_id:
                    if stack[-1].segment is None:
                        stack[-1].segment = utf16(raw)
                    continue
                stack[-1].record[name] = decode(name, raw)
                if name == "FileName":
                    stack[-1].has_file_name = True
                continue

            stack.append(Frame(tag_names.get(ident, "None")))

        if args.list_archives:
            for index, name in enumerate(archives):
                print(f"{index:2d}  {name}")
        elif args.grep:
            for record in matches:
                print(record["FileName"])
        elif matches:
            record = matches[0]
            print(f"path                {args.path}")
            for field in RECORD_FIELDS:
                if field in record:
                    print(f"{field:<20}{record[field]}")
            if "ArchiveFileIndex" not in record:
                print(f"{'ArchiveFileIndex':<20}0  (absent in the record -> data0.rda)")
            flags = record.get("Flags")
            if isinstance(flags, int):
                print(f"{'deleted':<20}{bool(flags & 8)}")
            if len(matches) > 1:
                print(f"({len(matches)} records matched; showing the first)")
        else:
            print(f"NOT FOUND: {args.path}")

        print(f"# {total:,} file records walked", file=sys.stderr)
        buf.close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
