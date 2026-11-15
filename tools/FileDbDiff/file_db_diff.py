#!/usr/bin/env python3
"""
Read-only Anno `maindata\\file.db` / `file_h.db` inspector and RDA-index diff.

The index is found by `gameroot` (ANNO_GAME_DIR, else ANNO1800_DIR, else the standard Steam
roots for either game). The document layout decoded here is Anno 1800's tree
(`FileTree > PathMap > FileMap`); Anno 117's flat `ArchiveMap > FileMap` is reported as such,
never misread (see `docs/anno117/FORMAT-SURVEY.md`).

It parses the shipped FileDB v3 document (the engine's global path index),
parses the RDA 2.2 directory blocks of the game's archives, applies the same
"archive order, last wins, deleted blocks remove the path" rule that
`RdaFileSystem.Merge` uses, and reports the differences.

Nothing is written anywhere. All game files are opened `rb` / mmap READ.
"""
from __future__ import annotations

import argparse
import collections
import hashlib
import json
import mmap
import os
import re
import struct
import sys
import zlib
from typing import Iterable, NamedTuple

# The repository's convention is `python -I`, which drops the script directory from sys.path,
# so the shared resolver (tools/gameroot.py) is added explicitly.
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import gameroot  # noqa: E402

# ---------------------------------------------------------------------------
# FileDB v3 constants (see AnnoRDA.FileDB / FileDBReader V3)
# ---------------------------------------------------------------------------

HEADER_END = 0
TAG_LIST = 0x0001
TAG_ARCHIVE_MAP = 0x0002
TAG_FILE_TREE = 0x0003
TAG_PATH_MAP = 0x0004
TAG_FILE_MAP = 0x0005
TAG_ARCHIVE_FILES = 0x0006
TAG_RESIDENT_BUFFERS = 0x0007

ATTR_STRING = 0x8000          # built-in String
ATTR_FILE_NAME = 0x8001
ATTR_ARCHIVE_FILE_INDEX = 0x8002
ATTR_FLAGS = 0x8003
ATTR_POSITION = 0x8004
ATTR_COMPRESSED_SIZE = 0x8005
ATTR_UNCOMPRESSED_SIZE = 0x8006
ATTR_MODIFICATION_TIME = 0x8007
ATTR_RESIDENT_BUFFER_INDEX = 0x8008
ATTR_LAST_ARCHIVE_FILE = 0x8009
ATTR_SIZE = 0x800A
ATTR_BUFFER = 0x800B

FLAG_DELETED = 0x8

BUILTIN_TAGS = {
    HEADER_END: "StructureEnd",
    TAG_LIST: "List",
    ATTR_STRING: "String",
}

# ---------------------------------------------------------------------------
# Small readers
# ---------------------------------------------------------------------------


def u16(buf: mmap.mmap, off: int) -> int:
    return struct.unpack_from("<H", buf, off)[0]


def u32(buf: mmap.mmap, off: int) -> int:
    return struct.unpack_from("<I", buf, off)[0]


def u64(buf: mmap.mmap, off: int) -> int:
    return struct.unpack_from("<Q", buf, off)[0]


def align8(value: int) -> int:
    return (value + 7) & ~7


def decode_utf16(raw: bytes) -> str:
    if len(raw) % 2:
        raw = raw[:-1]
    return raw.decode("utf-16le", "replace").rstrip("\x00")


# ---------------------------------------------------------------------------
# FileDB v3
# ---------------------------------------------------------------------------


class ArchiveName(NamedTuple):
    name: str
    record_offset: int
    string_offset: int


class FileRecord(NamedTuple):
    path: str
    file_name: str
    archive: int
    flags: int
    position: int | None
    compressed: int | None
    uncompressed: int | None
    mtime: int | None
    resident: int | None
    record_offset: int


class FileDbResult(NamedTuple):
    path: str
    file_size: int
    tags_offset: int
    attributes_offset: int
    node_count: int
    magic: tuple[int, int]
    structures: dict[int, str]
    attributes: dict[int, str]
    archives: list[ArchiveName]
    last_archive: str | None
    files: list[FileRecord]
    records_parsed: int
    path_name_mismatches: int
    trailing_end_tags: int
    flag_histogram: dict[int, int]
    unique_paths: int
    duplicate_paths: int


def _read_dictionary(buf: mmap.mmap, offset: int) -> dict[int, str]:
    count = u32(buf, offset)
    offset += 4
    ids = [u16(buf, offset + 2 * i) for i in range(count)]
    offset += 2 * count
    names: list[str] = []
    for _ in range(count):
        end = buf.find(b"\x00", offset)
        if end < 0:
            raise ValueError("unterminated dictionary string")
        names.append(bytes(buf[offset:end]).decode("ascii"))
        offset = end + 1
    return dict(zip(ids, names))


def require_anno1800_schema(structures: dict[int, str], attributes: dict[int, str]) -> None:
    """Refuse a document whose dictionaries are not the Anno 1800 schema this tool decodes.

    Bind by NAME, never by id: the ids are document-local. Anno 1800 assigns FileTree=3,
    PathMap=4, FileMap=5; Anno 117 assigns FileMap=3, FileTree=4, PathMap=5 (measured
    2026-11-07). This tool decodes the 1800 tree (FileTree > PathMap > FileMap) only, so a
    document whose ids are permuted is reported instead of misread. A 117 document also has 8
    attributes, permuted, without ResidentBufferIndex.
    """
    expected_structures = {
        TAG_ARCHIVE_MAP: "ArchiveMap",
        TAG_FILE_TREE: "FileTree",
        TAG_ARCHIVE_FILES: "ArchiveFiles",
        TAG_PATH_MAP: "PathMap",
        TAG_FILE_MAP: "FileMap",
        TAG_RESIDENT_BUFFERS: "ResidentBuffers",
    }
    id_by_name = {name: tag_id for tag_id, name in structures.items()}
    missing = [name for name in expected_structures.values() if name not in id_by_name]
    if missing:
        raise ValueError(f"structure dictionary lacks {missing}: {sorted(structures.items())}")
    moved = [
        (name, tag_id, id_by_name[name])
        for tag_id, name in expected_structures.items()
        if id_by_name[name] != tag_id
    ]
    if moved:
        raise ValueError(
            "structure ids are not the Anno 1800 layout this tool decodes ("
            + ", ".join(
                f"{name} is id {actual} here, {expected} in Anno 1800"
                for name, expected, actual in moved
            )
            + "). Anno 117's file_h.db puts FileMap directly under ArchiveMap and stores an "
              "8-byte opaque key instead of a path; that layout is surveyed in "
              "docs/anno117/FORMAT-SURVEY.md but not decoded by this tool yet."
        )

    expected_attributes = {
        ATTR_FILE_NAME: "FileName",
        ATTR_ARCHIVE_FILE_INDEX: "ArchiveFileIndex",
        ATTR_FLAGS: "Flags",
        ATTR_POSITION: "Position",
        ATTR_COMPRESSED_SIZE: "CompressedSize",
        ATTR_UNCOMPRESSED_SIZE: "UncompressedSize",
        ATTR_MODIFICATION_TIME: "ModificationTime",
        ATTR_RESIDENT_BUFFER_INDEX: "ResidentBufferIndex",
        ATTR_LAST_ARCHIVE_FILE: "LastArchiveFile",
    }
    attr_id_by_name = {name: attr_id for attr_id, name in attributes.items()}
    absent = [name for name in expected_attributes.values() if name not in attr_id_by_name]
    permuted = [
        (name, attr_id, attr_id_by_name[name])
        for attr_id, name in expected_attributes.items()
        if name in attr_id_by_name and attr_id_by_name[name] != attr_id
    ]
    if absent or permuted:
        raise ValueError(
            "attribute dictionary is not the Anno 1800 schema this tool decodes: "
            + (f"absent {absent}" if absent else "")
            + ("; " if absent and permuted else "")
            + (
                ", ".join(
                    f"{name} is id {actual} here, {expected} in Anno 1800"
                    for name, expected, actual in permuted
                )
                if permuted
                else ""
            )
            + ". Anno 117 ships 8 attributes, permuted, without ResidentBufferIndex; see "
              "docs/anno117/FORMAT-SURVEY.md."
        )


def parse_file_db(path: str) -> FileDbResult:
    with open(path, "rb") as handle:
        buf = mmap.mmap(handle.fileno(), 0, access=mmap.ACCESS_READ)
        try:
            size = len(buf)
            if size < 32:
                raise ValueError("file.db is too small")
            tags_offset = u32(buf, size - 16)
            attributes_offset = u32(buf, size - 12)
            magic = (u32(buf, size - 8), u32(buf, size - 4))
            node_count = u32(buf, size - 20)
            if magic != (0x00000008, 0xFFFFFFFD):
                raise ValueError(
                    f"not FileDB v3 (footer magic {magic[0]:08x} {magic[1]:08x})"
                )
            structures = _read_dictionary(buf, tags_offset)
            attributes = _read_dictionary(buf, attributes_offset)

            require_anno1800_schema(structures, attributes)

            pos = 0
            stack: list[dict] = []
            archives: list[ArchiveName] = []
            files: list[FileRecord] = []
            last_archive: str | None = None
            records_parsed = 0
            mismatches = 0
            trailing = 0

            def next_record(offset: int) -> tuple[int, int, bytes | None, int]:
                """Return (record_offset, tag_id, payload, next_offset)."""
                payload_size = u32(buf, offset)
                tag_id = u32(buf, offset + 4)
                start = offset
                offset += 8
                if tag_id >= 0x8000:
                    payload = bytes(buf[offset : offset + payload_size])
                    offset += align8(payload_size)
                else:
                    if payload_size != 0:
                        raise ValueError(
                            f"structure/tag at {start} has payload {payload_size}"
                        )
                    payload = None
                return start, tag_id, payload, offset

            while pos < tags_offset:
                record_offset, tag_id, payload, pos = next_record(pos)
                records_parsed += 1

                if tag_id == HEADER_END:
                    if not stack:
                        trailing += 1
                        continue
                    frame = stack.pop()
                    if frame["kind"] == "list_file":
                        attrs: dict[int, bytes | int] = frame["attrs"]
                        full = attrs.get(ATTR_FILE_NAME, b"")
                        file_name = (
                            decode_utf16(full) if isinstance(full, (bytes, bytearray)) else ""
                        )
                        if file_name != frame["path"]:
                            mismatches += 1
                        files.append(
                            FileRecord(
                                path=frame["path"],
                                file_name=file_name,
                                archive=int(attrs.get(ATTR_ARCHIVE_FILE_INDEX, 0)),
                                flags=int(attrs.get(ATTR_FLAGS, 0)),
                                position=attrs.get(ATTR_POSITION),  # type: ignore[arg-type]
                                compressed=attrs.get(ATTR_COMPRESSED_SIZE),  # type: ignore[arg-type]
                                uncompressed=attrs.get(ATTR_UNCOMPRESSED_SIZE),  # type: ignore[arg-type]
                                mtime=attrs.get(ATTR_MODIFICATION_TIME),  # type: ignore[arg-type]
                                resident=attrs.get(ATTR_RESIDENT_BUFFER_INDEX),  # type: ignore[arg-type]
                                record_offset=frame["record_offset"],
                            )
                        )
                    continue

                if tag_id < 0x8000:
                    if tag_id == TAG_ARCHIVE_MAP:
                        stack.append({"kind": "archive_map"})
                    elif tag_id == TAG_FILE_TREE:
                        stack.append({"kind": "file_tree"})
                    elif tag_id == TAG_PATH_MAP:
                        base = (
                            stack[-1]["path"]
                            if stack and stack[-1]["kind"] == "list_folder"
                            else ""
                        )
                        stack.append(
                            {"kind": "folder", "base": base, "pending": None}
                        )
                    elif tag_id == TAG_FILE_MAP:
                        base = (
                            stack[-1]["path"]
                            if stack and stack[-1]["kind"] == "list_folder"
                            else ""
                        )
                        stack.append(
                            {"kind": "file_map", "base": base, "pending": None}
                        )
                    elif tag_id == TAG_LIST:
                        top = stack[-1]
                        if top["kind"] == "folder":
                            name = top["pending"]
                            top["pending"] = None
                            stack.append(
                                {
                                    "kind": "list_folder",
                                    "path": (top["base"] + "/" + name).strip("/"),
                                }
                            )
                        elif top["kind"] == "file_map":
                            name = top["pending"]
                            top["pending"] = None
                            stack.append(
                                {
                                    "kind": "list_file",
                                    "path": (top["base"] + "/" + name).strip("/"),
                                    "attrs": {},
                                    "record_offset": record_offset,
                                }
                            )
                        elif top["kind"] == "archive_files":
                            stack.append({"kind": "list_archive", "strings": []})
                        else:
                            stack.append({"kind": "list_other"})
                    elif tag_id == TAG_ARCHIVE_FILES:
                        stack.append({"kind": "archive_files"})
                    elif tag_id == TAG_RESIDENT_BUFFERS:
                        stack.append({"kind": "resident_buffers"})
                    else:
                        stack.append({"kind": "other"})
                    continue

                # Attribute
                if not stack:
                    raise ValueError(f"attribute at {record_offset} outside any node")
                top = stack[-1]
                assert payload is not None
                if tag_id == ATTR_STRING:
                    if top["kind"] in ("folder", "file_map"):
                        top["pending"] = decode_utf16(payload)
                    elif top["kind"] == "list_archive":
                        if not top["strings"]:
                            archives.append(
                                ArchiveName(
                                    name=decode_utf16(payload),
                                    record_offset=record_offset,
                                    string_offset=record_offset + 8,
                                )
                            )
                        top["strings"].append(decode_utf16(payload))
                    elif top["kind"] == "list_file":
                        top["attrs"][tag_id] = payload
                elif top["kind"] == "list_file":
                    if len(payload) == 4:
                        top["attrs"][tag_id] = struct.unpack("<I", payload)[0]
                    elif len(payload) == 8:
                        top["attrs"][tag_id] = struct.unpack("<Q", payload)[0]
                    else:
                        top["attrs"][tag_id] = payload
                elif tag_id == ATTR_LAST_ARCHIVE_FILE:
                    last_archive = decode_utf16(payload)

            if pos != tags_offset:
                raise ValueError(f"content ended at {pos}, tags at {tags_offset}")
            if stack:
                raise ValueError(f"{len(stack)} unclosed structures")
            if trailing != 1:
                raise ValueError(f"expected one final StructureEnd, saw {trailing}")

            return FileDbResult(
                path=path,
                file_size=size,
                tags_offset=tags_offset,
                attributes_offset=attributes_offset,
                node_count=node_count,
                magic=magic,
                structures=structures,
                attributes=attributes,
                archives=archives,
                last_archive=last_archive,
                files=files,
                records_parsed=records_parsed,
                path_name_mismatches=mismatches,
                trailing_end_tags=trailing,
                flag_histogram=dict(collections.Counter(f.flags for f in files)),
                unique_paths=len({f.path for f in files}),
                duplicate_paths=len(files) - len({f.path for f in files}),
            )
        finally:
            buf.close()


# ---------------------------------------------------------------------------
# RDA 2.2
# ---------------------------------------------------------------------------

_RDA_KEYS: list[int] = []


def rda_keys(count: int) -> list[int]:
    global _RDA_KEYS
    if len(_RDA_KEYS) >= count:
        return _RDA_KEYS[:count]
    keys = _RDA_KEYS
    state = 1908874353
    for _ in range(len(keys)):
        state = (state * 214013 + 2531011) & 0xFFFFFFFF
    for _ in range(count - len(keys)):
        state = (state * 214013 + 2531011) & 0xFFFFFFFF
        keys.append((state >> 16) & 0x7FFF)
    return keys[:count]


def rda_decrypt(data: bytes) -> bytes:
    result = bytearray(data)
    keys = rda_keys(len(result) // 2)
    for i, key in enumerate(keys):
        value = result[i * 2] | (result[i * 2 + 1] << 8)
        value ^= key
        result[i * 2] = value & 0xFF
        result[i * 2 + 1] = (value >> 8) & 0xFF
    return bytes(result)


def rda_decode(stored: bytes, flags: int, size: int) -> bytes:
    data = stored
    if flags & 0x2:
        data = rda_decrypt(data)
    if flags & 0x1:
        data = zlib.decompress(data)
        if len(data) != size:
            raise ValueError(f"zlib size {len(data)} != {size}")
    return data


class RdaEntry(NamedTuple):
    path: str
    offset: int
    stored_size: int
    size: int
    timestamp: int
    block_flags: int
    block_index: int
    block_offset: int


def read_rda(path: str) -> list[RdaEntry]:
    with open(path, "rb") as handle:
        buf = mmap.mmap(handle.fileno(), 0, access=mmap.ACCESS_READ)
        try:
            if bytes(buf[:18]) != b"Resource File V2.2":
                raise ValueError(f"{path}: not RDA 2.2")
            size = len(buf)
            block = u64(buf, 784)
            entries: list[RdaEntry] = []
            index = 0
            while block < size:
                flags, count, stored_size, unpacked_size, next_block = struct.unpack_from(
                    "<iIqqq", buf, block
                )
                if unpacked_size != count * 560:
                    raise ValueError(
                        f"{path}: block {index} at {block} has bad directory size"
                    )
                data_offset = block - stored_size - (16 if flags & 0x4 else 0)
                directory = rda_decode(
                    bytes(buf[data_offset : data_offset + stored_size]),
                    flags,
                    unpacked_size,
                )
                for i in range(count):
                    entry = directory[i * 560 : (i + 1) * 560]
                    raw_path = entry[:520]
                    stop = 0
                    while stop < 520 and (raw_path[stop] | raw_path[stop + 1]) != 0:
                        stop += 2
                    name = raw_path[:stop].decode("utf-16le")
                    offset, stored, unpacked, timestamp = struct.unpack_from(
                        "<qqqq", entry, 520
                    )
                    entries.append(
                        RdaEntry(
                            path=name,
                            offset=offset,
                            stored_size=stored,
                            size=unpacked,
                            timestamp=timestamp,
                            block_flags=flags,
                            block_index=index,
                            block_offset=block,
                        )
                    )
                block = next_block
                index += 1
            return entries
        finally:
            buf.close()


def extract_rda_file(archive_path: str, entry: RdaEntry) -> bytes:
    """Read one file using its RDA directory entry. Read-only."""
    with open(archive_path, "rb") as handle:
        buf = mmap.mmap(handle.fileno(), 0, access=mmap.ACCESS_READ)
        try:
            if entry.block_flags & 0x4:
                # Memory-resident blocks store one contiguous data area before
                # the resident-buffer info.  The directory entry offset is
                # relative to that area.
                info = entry.block_offset - 16
                compressed = u64(buf, info)
                unpacked = u64(buf, info + 8)
                data_start = info - compressed
                data = rda_decode(
                    bytes(buf[data_start : data_start + compressed]),
                    entry.block_flags,
                    unpacked,
                )
                return data[entry.offset : entry.offset + entry.size]
            data = bytes(buf[entry.offset : entry.offset + entry.stored_size])
            return rda_decode(data, entry.block_flags, entry.size)
        finally:
            buf.close()


class MergedEntry(NamedTuple):
    archive: int
    entry: RdaEntry


def merge_rdas(archive_paths: list[str]) -> tuple[dict[str, MergedEntry], list[list[RdaEntry]]]:
    per_archive: list[list[RdaEntry]] = []
    merged: dict[str, MergedEntry] = {}
    for archive_index, path in enumerate(archive_paths):
        entries = read_rda(path)
        per_archive.append(entries)
        for entry in entries:
            if entry.block_flags & FLAG_DELETED:
                merged.pop(entry.path, None)
            else:
                merged[entry.path] = MergedEntry(archive_index, entry)
    return merged, per_archive


# ---------------------------------------------------------------------------
# Reporting
# ---------------------------------------------------------------------------


def first(items: Iterable[str], limit: int) -> list[str]:
    out = []
    for item in items:
        out.append(item)
        if len(out) >= limit:
            break
    return out


def print_subtree(result: FileDbResult, merged: dict[str, RdaEntry], subtree: str, limit: int) -> None:
    prefix = subtree.rstrip("/") + "/"
    fb = [f for f in result.files if f.path == subtree or f.path.startswith(prefix)]
    ours = {p for p in merged if p == subtree or p.startswith(prefix)}
    live = [f for f in fb if not (f.flags & FLAG_DELETED)]
    print(f"## Subtree `{subtree}`")
    print()
    print(f"- file.db records: {len(fb)} ({len(live)} live, {len(fb) - len(live)} with Flags&8)")
    print(f"- merged RDA records: {len(ours)}")
    print(f"- file.db live not in merged: {len([f for f in live if f.path not in ours])}")
    print(f"- merged not in file.db live: {len([p for p in ours if p not in {f.path for f in live}])}")
    print()
    print("| file.db offset | path | archive | Flags | Position | Compressed | Uncompressed | RDA block |")
    print("|---:|---|---:|---:|---:|---:|---:|---:|")
    for f in live[:limit]:
        entry = merged.get(f.path)
        block = entry.entry.block_index if entry else ""
        print(
            f"| 0x{f.record_offset:X} | `{f.path}` | {f.archive} | {f.flags} | "
            f"{f.position} | {f.compressed} | {f.uncompressed} | {block} |"
        )
    print()


def compare(result: FileDbResult, merged_all: dict[str, MergedEntry], merged_data: dict[str, MergedEntry], data_archive_count: int, limit: int) -> dict:
    fb_raw = {f.path: f for f in result.files}
    fb_live = {f.path: f for f in result.files if not (f.flags & FLAG_DELETED)}
    fb_data_live = {f.path: f for f in fb_live.values() if f.archive < data_archive_count}

    def diff(fb: dict[str, FileRecord], ours: dict[str, MergedEntry]):
        only_fb = sorted(set(fb) - set(ours))
        only_ours = sorted(set(ours) - set(fb))
        both = set(fb) & set(ours)
        owner = sorted(p for p in both if fb[p].archive != ours[p].archive)
        return only_fb, only_ours, owner

    only_fb_raw, only_ours_raw, owner_raw = diff(fb_raw, merged_data)
    only_fb_live, only_ours_live, owner_live = diff(fb_live, merged_all)
    only_fb_data, only_ours_data, owner_data = diff(fb_data_live, merged_data)

    def explain(paths: list[str]) -> dict:
        nested = [p for p in paths if "|" in p]
        locale = [
            p
            for p in paths
            if any(seg in p for seg in ("/de_de/", "/en_us/", "/fr_fr/", "/ru_ru/"))
        ]
        return {"nested_container": len(nested), "locale_sound": len(locale)}

    report = {
        "file_db": {
            "size": result.file_size,
            "records_parsed": result.records_parsed,
            "node_count": result.node_count,
            "tags_offset": result.tags_offset,
            "attributes_offset": result.attributes_offset,
            "archives": len(result.archives),
            "files": len(result.files),
            "path_name_mismatches": result.path_name_mismatches,
            "flag_histogram": {str(k): v for k, v in sorted(result.flag_histogram.items())},
            "unique_paths": result.unique_paths,
            "duplicate_paths": result.duplicate_paths,
        },
        "raw": {
            "fb_paths": len(fb_raw),
            "merged_data_paths": len(merged_data),
            "only_fb": len(only_fb_raw),
            "only_ours": len(only_ours_raw),
            "owner_diff": len(owner_raw),
            "only_fb_sample": first(only_fb_raw, limit),
            "only_ours_sample": first(only_ours_raw, limit),
            "owner_diff_sample": first(owner_raw, limit),
        },
        "live_all_archives": {
            "fb_live_paths": len(fb_live),
            "merged_all_paths": len(merged_all),
            "only_fb": len(only_fb_live),
            "only_ours": len(only_ours_live),
            "owner_diff": len(owner_live),
            "only_fb_sample": first(only_fb_live, limit),
            "only_ours_sample": first(only_ours_live, limit),
            "owner_diff_sample": first(owner_live, limit),
            "classification": explain(only_fb_live),
        },
        "live_data_archives": {
            "fb_live_data_paths": len(fb_data_live),
            "merged_data_paths": len(merged_data),
            "only_fb": len(only_fb_data),
            "only_ours": len(only_ours_data),
            "owner_diff": len(owner_data),
            "only_fb_sample": first(only_fb_data, limit),
            "only_ours_sample": first(only_ours_data, limit),
            "owner_diff_sample": first(owner_data, limit),
        },
    }
    return report


def print_report(report: dict, result: FileDbResult, data_archive_count: int) -> None:
    db = report["file_db"]
    print("# file.db vs RdaFileSystem.Merge")
    print()
    print(f"- file: `{result.path}`")
    print(f"- size: {db['size']:,} bytes")
    print(f"- FileDB v3 footer: tags=0x{db['tags_offset']:X}, attributes=0x{db['attributes_offset']:X}, node_count={db['node_count']:,}")
    print(f"- records parsed: {db['records_parsed']:,}")
    print(f"- archives: {db['archives']}; files: {db['files']:,}")
    print(f"- reconstructed path vs FileName attribute mismatches: {db['path_name_mismatches']}")
    print(f"- Flags histogram: {db['flag_histogram']}")
    print(f"- unique paths: {db['unique_paths']:,}; duplicate paths: {db['duplicate_paths']}")
    print()
    for key, title in (
        ("raw", "Raw tree (all file.db records, including Flags&8)"),
        ("live_all_archives", "Live entries (Flags&8 excluded), all 38 archives"),
        ("live_data_archives", f"Live entries (Flags&8 excluded), data0..data{data_archive_count - 1} only"),
    ):
        section = report[key]
        print(f"## {title}")
        print()
        if key == "raw":
            print(f"- file.db paths: {section['fb_paths']:,}")
            print(f"- merged data paths: {section['merged_data_paths']:,}")
        elif key == "live_all_archives":
            print(f"- file.db live paths: {section['fb_live_paths']:,}")
            print(f"- merged all paths: {section['merged_all_paths']:,}")
        else:
            print(f"- file.db live data paths: {section['fb_live_data_paths']:,}")
            print(f"- merged data paths: {section['merged_data_paths']:,}")
        print(f"- (a) file.db paths our index lacks: {section['only_fb']:,}")
        print(f"- (b) our paths file.db lacks: {section['only_ours']:,}")
        print(f"- (c) owner differs: {section['owner_diff']:,}")
        if key == "live_all_archives":
            cls = section["classification"]
            print(f"  - of (a): nested container (`|`) = {cls['nested_container']:,}; locale sound = {cls['locale_sound']:,}")
        print()
        if section["only_fb_sample"]:
            print("First (a) paths:")
            for path in section["only_fb_sample"]:
                print(f"- `{path}`")
            print()
        if section["only_ours_sample"]:
            print("First (b) paths:")
            for path in section["only_ours_sample"]:
                print(f"- `{path}`")
            print()
        if section["owner_diff_sample"]:
            print("First (c) paths:")
            for path in section["owner_diff_sample"]:
                print(f"- `{path}`")
            print()


def path_info(result: FileDbResult, merged_all: dict[str, MergedEntry], merged_data: dict[str, MergedEntry], path: str) -> None:
    matches = [f for f in result.files if f.path == path]
    print(f"## `{path}`")
    if not matches:
        print("- file.db: NOT FOUND")
    for f in matches:
        print(
            f"- file.db record at 0x{f.record_offset:X}: archive={f.archive} "
            f"({result.archives[f.archive].name}), flags={f.flags}, "
            f"position={f.position}, compressed={f.compressed}, "
            f"uncompressed={f.uncompressed}, mtime={f.mtime}"
        )
    for label, merged in (("merged all", merged_all), ("merged data", merged_data)):
        if path in merged:
            item = merged[path]
            e = item.entry
            print(
                f"- {label}: archive={item.archive}, block_flags={e.block_flags}, "
                f"block={e.block_index}@0x{e.block_offset:X}, offset={e.offset}, "
                f"stored={e.stored_size}, size={e.size}"
            )
        else:
            print(f"- {label}: absent")
    print()


def data_archive_indices(result: FileDbResult) -> list[int]:
    """Indices of the `dataN.rda` archives, read from file.db's own ArchiveFiles list.

    The old code defaulted `--data-archives` to the literal 34 and clamped it with
    `min(args.data_archives, len(result.archives))`. That literal is a game fact the index already
    states: if an install shipped more than 34 data archives, the extras were silently excluded from
    `merged_data` and the live-vs-flat comparison then reported differences that were artifacts of
    the truncation (docs/anno1800/audit/PROJECT-AUDIT-TOOLS.md §6).
    """
    pattern = re.compile(r"^data\d+\.rda$", re.IGNORECASE)
    indices = []
    for index, archive in enumerate(result.archives):
        base = archive.name.replace("\\", "/").split("/")[-1]
        if pattern.match(base):
            indices.append(index)
    return indices


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", help="Anno install folder (contains maindata; any game)")
    parser.add_argument("--maindata", help="maindata folder (overrides --game)")
    gameroot.profile_argument(parser)
    parser.add_argument(
        "--data-archives",
        type=int,
        default=None,
        help="truncate the dataN.rda set to the first N (default: every dataN.rda file.db's "
             "ArchiveFiles lists, in index order)",
    )
    parser.add_argument("--all-archives", action="store_true", help="also merge the locale archives listed by file.db")
    parser.add_argument(
        "--subtree",
        default="data/config/engine/ambientsettings/local",
        help="one example subtree to print (not a canonical one; any indexed prefix works)",
    )
    parser.add_argument("--path", action="append", default=[], help="print file.db/RDA details for a path")
    parser.add_argument("--verify", action="append", default=[], help="extract an indexed path and print length/SHA-256/head")
    parser.add_argument("--limit", type=int, default=20)
    parser.add_argument("--json", action="store_true")
    args = parser.parse_args(argv)

    if args.maindata:
        maindata = args.maindata
    elif args.game:
        maindata = os.path.join(args.game, "maindata")
    else:
        try:
            maindata = os.path.dirname(gameroot.maindata_file(gameroot.profile_from_args(args)))
        except FileNotFoundError as exc:
            parser.error(str(exc))

    file_db = gameroot.index_in(maindata, gameroot.profile_from_args(args))
    if file_db is None:
        parser.error(
            f"no file.db or file_h.db in {maindata}; pass --game or --maindata"
        )
    try:
        result = parse_file_db(file_db)
    except ValueError as exc:
        # A document this tool cannot decode (Anno 117's flat FileMap) is an error with a reason,
        # not a traceback.
        parser.error(str(exc))

    data_indices = data_archive_indices(result)
    if not data_indices:
        parser.error("file.db's ArchiveFiles lists no dataN.rda archive")
    if data_indices != list(range(len(data_indices))):
        # compare() keys the "data archives only" comparison on the archive index, so the data set has
        # to be a contiguous prefix of ArchiveFiles. Say so instead of reporting a truncated diff.
        print(
            f"WARNING: the dataN.rda entries are not a contiguous prefix of file.db's ArchiveFiles "
            f"({data_indices}); the live-data comparison keys on archive index and is not the "
            f"engine's load order",
            file=sys.stderr,
        )
    if args.data_archives is not None:
        if args.data_archives < 1:
            parser.error("--data-archives must be at least 1")
        if args.data_archives > len(data_indices):
            print(
                f"WARNING: --data-archives {args.data_archives} exceeds the {len(data_indices)} "
                f"dataN.rda archives file.db lists; using all {len(data_indices)}",
                file=sys.stderr,
            )
        data_indices = data_indices[: args.data_archives]

    data_archive_count = len(data_indices)
    data_archives = [
        os.path.join(maindata, result.archives[i].name.split("/")[-1]) for i in data_indices
    ]
    all_archives = [
        os.path.join(maindata, archive.name.split("/")[-1]) for archive in result.archives
    ]

    merged_data, _ = merge_rdas(data_archives)
    if args.all_archives:
        merged_all, per_archive = merge_rdas(all_archives)
    else:
        merged_all, per_archive = merged_data, []

    report = compare(result, merged_all, merged_data, data_archive_count, args.limit)
    report["merged_data_archives"] = {
        "count": data_archive_count,
        "source": "file.db ArchiveFiles" if args.data_archives is None else f"--data-archives {args.data_archives}",
        "names": [os.path.basename(path) for path in data_archives],
    }

    if args.json:
        payload = dict(report)
        payload["file_db"]["archives_detail"] = [
            {"index": i, "name": a.name, "record_offset": a.record_offset}
            for i, a in enumerate(result.archives)
        ]
        payload["file_db"]["last_archive"] = result.last_archive
        payload["file_db"]["structures"] = {str(k): v for k, v in result.structures.items()}
        payload["file_db"]["attributes"] = {str(k): v for k, v in result.attributes.items()}
        print(json.dumps(payload, indent=2))
    else:
        print(
            f"- merged data archives: {data_archive_count} "
            f"({report['merged_data_archives']['source']}): "
            + ", ".join(report["merged_data_archives"]["names"])
        )
        print_report(report, result, data_archive_count)
        print_subtree(result, merged_data, args.subtree, args.limit)
        for path in args.path:
            path_info(result, merged_all, merged_data, path)
        if args.verify:
            for path in args.verify:
                record = next((f for f in result.files if f.path == path), None)
                if record is None:
                    print(f"## verify `{path}`\n- not in file.db\n")
                    continue
                archive = os.path.join(maindata, result.archives[record.archive].name.split("/")[-1])
                entries = read_rda(archive)
                match = next((e for e in entries if e.path == path), None)
                if match is None:
                    print(f"## verify `{path}`\n- not in {archive}\n")
                    continue
                data = extract_rda_file(archive, match)
                digest = hashlib.sha256(data).hexdigest()
                head = repr(data[:96])
                print(f"## verify `{path}`")
                print(f"- archive: `{archive}`")
                print(
                    f"- RDA entry: block={match.block_index}@0x{match.block_offset:X}, "
                    f"flags={match.block_flags}, offset={match.offset}, "
                    f"stored={match.stored_size}, size={match.size}"
                )
                print(f"- extracted: {len(data):,} bytes, sha256={digest}")
                print(f"- head: `{head}`")
                print()

    # Exit non-zero only when the data-archive live comparison is not exact.
    data_section = report["live_data_archives"]
    if data_section["only_ours"] or data_section["owner_diff"]:
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
