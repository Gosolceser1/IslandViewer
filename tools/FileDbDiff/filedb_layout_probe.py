"""Read-only structural probe for a BlueByte FileDB document (v1 / v2 / v3).

This is the minimal, dependency-free implementation of the published format, used to
verify that the editor's understanding of a shipped document is correct before any
value from it is trusted.

Format sources:
  v1      https://github.com/lysannschlegel/RDAExplorer/wiki/file.db-format
  v2 / v3 https://github.com/anno-mods/FileDBReader/wiki/Anno-Fileformats:-compression-version-2-%26-3
  reader  https://github.com/anno-mods/FileDBReader  (FileDBSerializer/.../BBStructureParser_*.cs)
  reader  https://github.com/xforce/anno1800-mod-loader (libs/xml-operations/src/xml_filedb_reader.cc)

The file is opened read-only with mmap; nothing is written.

Usage:
    python tools\\FileDbDiff\\filedb_layout_probe.py
    python tools\\FileDbDiff\\filedb_layout_probe.py --file "C:\\...\\maindata\\file.db"
    python tools\\FileDbDiff\\filedb_layout_probe.py --file <doc> --list-ids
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

MAGIC_V2 = (0x00000008, 0xFFFFFFFE)
MAGIC_V3 = (0x00000008, 0xFFFFFFFD)

ATTRIB_FLAG = 0x8000
BLOCK = 8


def u32(buf, off: int) -> int:
    return struct.unpack_from("<I", buf, off)[0]


def i32(buf, off: int) -> int:
    return struct.unpack_from("<i", buf, off)[0]


def align(value: int) -> int:
    """Round a payload length up to the attribute block size (v2/v3 only)."""
    return (value + BLOCK - 1) & ~(BLOCK - 1)


def detect_version(buf) -> int:
    size = len(buf)
    if size < 8:
        raise SystemExit("file too small to be a FileDB document")
    magic = (u32(buf, size - 8), u32(buf, size - 4))
    if magic == MAGIC_V2:
        return 2
    if magic == MAGIC_V3:
        return 3
    # v1 stores only the tag-section offset in the last four bytes.
    offset = i32(buf, size - 4)
    if 2 <= offset <= size - 4:
        return 1
    raise SystemExit(f"not a FileDB document (tail {magic[0]:#x} {magic[1]:#x})")


def read_dictionary_v1(buf, offset: int):
    pos = offset
    count, pos = read_7bit(buf, pos)
    entries = []
    for _ in range(count):
        end = buf.find(b"\x00", pos)
        name = buf[pos:end].decode("ascii", "replace")
        pos = end + 1
        ident = struct.unpack_from("<H", buf, pos)[0]
        pos += 2
        entries.append((ident, name))
    return entries, pos


def read_dictionary_v2(buf, offset: int):
    count = u32(buf, offset)
    ids = struct.unpack_from("<%dH" % count, buf, offset + 4)
    pos = offset + 4 + 2 * count
    entries = []
    for ident in ids:
        end = buf.find(b"\x00", pos)
        entries.append((ident, buf[pos:end].decode("ascii", "replace")))
        pos = end + 1
    return entries, pos


def read_7bit(buf, pos: int):
    result = 0
    shift = 0
    while True:
        byte = buf[pos]
        pos += 1
        result |= (byte & 0x7F) << shift
        if not byte & 0x80:
            return result, pos
        shift += 7


def walk(buf, version: int):
    """Walk the content section; returns counts and the offset where it ends."""
    tags = attribs = terminators = 0
    file_name_records = 0
    deleted_records = 0
    level = 0
    pos = 0
    if version == 1:
        while level >= 0:
            ident = struct.unpack_from("<H", buf, pos)[0]
            pos += 2
            if ident == 0:
                terminators += 1
                level -= 1
            elif ident >= ATTRIB_FLAG:
                attribs += 1
                length, pos = read_7bit(buf, pos)
                pos += length
            else:
                tags += 1
                level += 1
        return tags, attribs, terminators, pos

    while level >= 0:
        length = i32(buf, pos)
        ident = i32(buf, pos + 4)
        pos += 8
        if ident <= 0:
            terminators += 1
            level -= 1
        elif ident >= ATTRIB_FLAG:
            attribs += 1
            pos += align(length) if length > 0 else 0
        else:
            tags += 1
            level += 1
    return tags, attribs, terminators, pos


def walk_named(buf, version: int, name_id: int, flags_id: int):
    """Second pass: count FileName attributes and Flags & 8 tombstones."""
    file_names = deleted = 0
    level = 0
    pos = 0
    if version != 1:
        while level >= 0:
            length = i32(buf, pos)
            ident = i32(buf, pos + 4)
            pos += 8
            if ident <= 0:
                level -= 1
                continue
            if ident >= ATTRIB_FLAG:
                content = pos
                pos += align(length) if length > 0 else 0
                if ident == name_id:
                    file_names += 1
                elif ident == flags_id and length == 4 and (u32(buf, content) & 8):
                    deleted += 1
            else:
                level += 1
    return file_names, deleted


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--file", default=None,
                        help="FileDB document to inspect, file.db or file_h.db (default: "
                             "ANNO_GAME_DIR, else ANNO1800_DIR, else the standard Steam roots)")
    gameroot.profile_argument(parser)
    parser.add_argument("--list-ids", action="store_true", help="print the full id -> name dictionaries")
    args = parser.parse_args(argv)
    args.file = args.file or gameroot.maindata_file(gameroot.profile_from_args(args))

    with open(args.file, "rb") as handle:
        buf = mmap.mmap(handle.fileno(), 0, access=mmap.ACCESS_READ)
        size = len(buf)
        version = detect_version(buf)
        print(f"file                 {args.file}")
        print(f"size                 {size:,}")
        print(f"version              {version}")

        if version == 1:
            tags_offset = i32(buf, size - 4)
            tags, tags_end = read_dictionary_v1(buf, tags_offset)
            attribs, attribs_end = read_dictionary_v2(buf, tags_end)
            node_count = None
        else:
            tags_offset = u32(buf, size - 16)
            attribs_offset = u32(buf, size - 12)
            magic = (u32(buf, size - 8), u32(buf, size - 4))
            node_count = u32(buf, size - 20)
            print(f"magic                {magic[0]:#010x} {magic[1]:#010x}")
            print(f"tags offset          {tags_offset:#x}")
            print(f"attribs offset       {attribs_offset:#x}")
            print(f"node count (u32@-20) {node_count:,}")
            print(f"unknown (u32@-28)    {u32(buf, size - 28):#x}")
            tags, tags_end = read_dictionary_v2(buf, tags_offset)
            attribs, attribs_end = read_dictionary_v2(buf, attribs_offset)

        tag_nodes, attrib_nodes, terminators, content_end = walk(buf, version)
        nodes = tag_nodes + attrib_nodes
        print()
        print(f"walk                 tags={tag_nodes:,} attribs={attrib_nodes:,} terminators={terminators:,}")
        print(f"                     nodes={nodes:,} (+1 root)")
        if node_count is not None:
            verdict = "exact" if node_count == nodes + 1 else f"MISMATCH {node_count - (nodes + 1):+d}"
            print(f"                     footer node count -> {verdict}")
        print(f"                     content ends {content_end:#x}, tag section {tags_offset:#x}"
              f" -> {'exact' if content_end == tags_offset else 'MISMATCH'}")
        print()
        print(f"tag dictionary       {len(tags):,} entries")
        print(f"attrib dictionary    {len(attribs):,} entries")

        names = dict(attribs)
        name_id = next((i for i, n in attribs if n == "FileName"), -1)
        flags_id = next((i for i, n in attribs if n == "Flags"), -1)
        if name_id >= 0 and version != 1:
            file_names, deleted = walk_named(buf, version, name_id, flags_id)
            print(f"FileName records     {file_names:,}")
            print(f"Flags & 8 tombstones {deleted:,}")

        if args.list_ids:
            print()
            print("tags")
            for ident, name in tags:
                print(f"  {ident:#06x}  {name}")
            print("attributes")
            for ident, name in attribs:
                print(f"  {ident:#06x}  {name}")

        buf.close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
