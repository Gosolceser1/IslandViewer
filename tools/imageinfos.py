r"""Decode `data/config/engine/imageinfos/imageinfos.dat` — the engine's image manifest.

Format (measured on the shipped 305,856-byte file; 9,558 records of 32 bytes, no header; owner
`rdsdk::CImageInfos`, source `RDSdk\Utility\ImageInfos.cpp`, lookup `0x141fcdc60`):

    +0x00  u64   image id = FNV-1a 64 of a name derived by the caller (0xcbf29ce484222325 /
                 0x100000001b3 in the code at 0x141fcdc60). 9,558/9,558 unique.
    +0x08  u32   packed WIDTH (bits 4..17) and HEIGHT (bits 18..31); low 4 bits are flags.
                 Decoded by the caller at 0x14421f370: (v >> 4) & 0x3fff, v >> 0x12.
    +0x0C  u32   constant 0x00404001 in every record (flags).
    +0x10  u32   low byte = format id. 28 = R8G8B8A8_UNORM, 88 = B8G8R8A8_UNORM, 65 also mapped.
                 The caller maps 28->0, 88->1, 65->2.
    +0x14  u32   constant 0.
    +0x18  u32   byte size, with the low 3 bits and high nibble reserved as flags (mask 0xf0000004).
    +0x1C  u32   identical to +0x18 in every record.

Validation: for **8,509 of 9,558** records `width * height * 4 == size` exactly (e.g. 398*254*4 =
404,368; 2048*2048*4 = 16,777,216); a further 366 are within 8 bytes. The remaining ones carry flag
bits or mip chains.

What it is for: a name-hash -> image-geometry map (width, height, format, byte size), so the engine can
size and classify an image without opening it. It stores keys only; the names are not in the file.

Usage:
    python imageinfos.py <imageinfos.dat> [--csv out.csv] [--json out.json]
"""
from __future__ import annotations

import csv
import json
import struct
import sys
from pathlib import Path

RECORD = 32

DXGI_FORMATS = {
    28: "R8G8B8A8_UNORM",
    88: "B8G8R8A8_UNORM",
}


def parse(buf: bytes) -> list[dict]:
    if len(buf) % RECORD:
        raise SystemExit(f"size {len(buf)} is not a multiple of {RECORD}")
    out = []
    for off in range(0, len(buf), RECORD):
        image_id, packed, flags, fmt, zero, size, size2 = struct.unpack_from("<QIIIIII", buf, off)
        out.append(
            {
                "offset": off,
                "id": f"{image_id:016x}",
                "width": (packed >> 4) & 0x3FFF,
                "height": (packed >> 18) & 0x3FFF,                "packed": f"{packed:08x}",
                "flags": f"{flags:08x}",
                "format": fmt,
                "format_name": DXGI_FORMATS.get(fmt, f"dxgi_{fmt}"),
                "zero": zero,
                "size": size,
                "size_dup": size2,
            }
        )
    return out


def main(argv: list[str]) -> int:
    if len(argv) < 2:
        print(__doc__)
        return 2
    buf = Path(argv[1]).read_bytes()
    rows = parse(buf)
    ids = {r["id"] for r in rows}
    fmts = sorted({r["format"] for r in rows})
    sizes = sorted(r["size"] for r in rows)
    dup_ok = all(r["size"] == r["size_dup"] for r in rows)
    print(f"{len(rows)} record(s), {len(ids)} unique id(s)")
    print(f"formats: {', '.join(f'{f} ({DXGI_FORMATS.get(f, '?')})' for f in fmts)}")
    print(f"sizes: min {sizes[0]:,}  max {sizes[-1]:,}   size==size_dup in every record: {dup_ok}")
    print(f"flags distinct: {len({r['flags'] for r in rows})}   zero-field distinct: {len({r['zero'] for r in rows})}")
    if "--csv" in argv:
        out = Path(argv[argv.index("--csv") + 1])
        with out.open("w", newline="", encoding="utf-8") as fh:
            w = csv.DictWriter(fh, fieldnames=list(rows[0].keys()))
            w.writeheader()
            w.writerows(rows)
        print(f"csv -> {out}")
    if "--json" in argv:
        out = Path(argv[argv.index("--json") + 1])
        out.write_text(json.dumps(rows, indent=1), encoding="utf-8")
        print(f"json -> {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
