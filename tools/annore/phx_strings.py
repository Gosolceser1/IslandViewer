#!/usr/bin/env python
"""Extract the CRC-validated named strings from a Phoenix UI resource (PHX*).

The PHX files under `data/ui/studio/generated/` store named strings as
`<u32 crc32(text)><u8 length><u8 0x01><length bytes>`. Because the CRC is the hash of the text,
every **named** hit can be verified. Value strings (e.g. the image path in a PHXIM) use the same
`<length><0x01><bytes>` tail without the CRC prefix and are not found by this scan.

Caveat, measured: `crc32("") == 0`, so a length-0 record can never be verified — any run of four
zero bytes followed by `00 01` passes. The same holds for a 1-character name only in the sense that
the search space is tiny. Therefore this tool counts **named** records only (default length >= 2)
and keeps the empty ones out of the count; `--include-empty` lists them separately, unverified.
Cross-check on 22 unseen samples: 233 named records matched an independent count, 341 empty
candidates did not (`HANDOFF-PHX-READER-2026-11-24.md`).

Usage:
    python phx_strings.py <file> [<file> ...]              # named records only
    python phx_strings.py --include-empty <file> ...       # also list empty names (unverified)
    python phx_strings.py --json <file>                    # one JSON object per file
"""
import json
import struct
import sys
import zlib


def records(data: bytes, min_length: int = 2):
    """(named, empty) record lists; `named` are CRC-validated, `empty` are not."""
    named, empty = [], []
    for off in range(len(data) - 6):
        n = data[off + 4]
        if data[off + 5] != 0x01 or off + 6 + n > len(data):
            continue
        raw = data[off + 6:off + 6 + n]
        if any(b < 0x20 or b > 0x7E for b in raw):
            continue
        text = raw.decode("latin1")
        if (struct.unpack_from("<I", data, off)[0] != (zlib.crc32(text.encode()) & 0xFFFFFFFF)):
            continue
        (named if n >= min_length else empty).append({"offset": off, "name": text, "length": n})
    return named, empty


def main(argv):
    as_json = "--json" in argv
    include_empty = "--include-empty" in argv
    files = [a for a in argv[1:] if not a.startswith("--")]
    if not files:
        print(__doc__)
        return 2
    for path in files:
        with open(path, "rb") as f:
            data = f.read()
        named, empty = records(data)
        if as_json:
            print(json.dumps({"file": path, "tag": data[:5].decode("latin1"),
                              "named": named, "empty_unverified": empty if include_empty else []}))
            continue
        print("%s  %s  %d B  %d named record(s)%s"
              % (path, data[:5].decode("latin1", "replace"), len(data), len(named),
                 "" if not empty else "  (+%d empty/unverified, crc32(\"\")=0)" % len(empty)))
        for r in named:
            print("   @%05x  %r" % (r["offset"], r["name"]))
        if include_empty:
            for r in empty:
                print("   @%05x  '' (unverified)" % r["offset"])
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
