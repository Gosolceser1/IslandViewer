"""Extract the resolved per-variant define table from a shipped .fxo effect file.

Anno 1800 ships its *compiled* effects: 56,832 `.fxo` files (8.57 GiB) in `maindata\data1.rda`.
Each one stores the `GlobalDefines` block that its variant was compiled with — i.e. exactly the
per-effect define table that the shipped `.fx/.fxh` sources do NOT contain, and that the engine
builds in code (see docs/anno1800/engine/SHADER-DEFINE-TABLE.md).

Entry encoding, read off the bytes of a real file:

    01 00 00 00 | <len> 00 00 00 | 01 80 00 00 | <name, len bytes, zero padded to 4>
    01 00 00 00 | <len> 00 00 00 | 02 80 00 00 | <value, len bytes, zero padded to 4>

`01 80` marks a name record, `02 80` a value record. A define with an empty value has no value
record. Parsing stops at the first record that does not fit the pattern.

Usage:
    python fxo_defines.py <file.fxo> [--json out.json]
"""
from __future__ import annotations

import json
import struct
import sys
from pathlib import Path

NAME_FLAG = 0x8001
VALUE_FLAG = 0x8002


def _u32(buf: bytes, off: int) -> int:
    return struct.unpack_from("<I", buf, off)[0]


def _padded(n: int) -> int:
    return (n + 3) & ~3


def parse_defines(buf: bytes, start: int = 0x14) -> dict[str, str]:
    """Scan name records (kind=1, len 1..64, flags 0x8001, then the name) and read the value.

    Measured layout of a real file: a name record is `01 00 00 00 | len | 01 80 00 00 | name…`
    (name zero-padded to 4), and the value that follows is a FIXED 16-byte field holding a NUL
    terminated string — `1` is `31 00 00 00` + 12 zero bytes, `50` is `35 30 00 00` + zeros.
    A define with no value has no such field, so a candidate is only accepted when the following
    16 bytes decode as a printable, NUL-terminated string or are all zero.
    """
    out: dict[str, str] = {}
    n = len(buf)
    off = start
    while off + 12 <= n:
        kind = _u32(buf, off)
        length = _u32(buf, off + 4)
        flags = _u32(buf, off + 8) & 0xFFFF
        if kind != 1 or flags != NAME_FLAG or not (1 <= length <= 64) or off + 12 + length > n:
            off += 4
            continue
        raw_name = buf[off + 12 : off + 12 + length]
        if not all(32 <= b < 127 for b in raw_name):
            off += 4
            continue
        name = raw_name.decode("ascii")
        after = off + 12 + _padded(length)
        value = ""
        # Measured: after the name comes `00 00 00 00 | 01 00 00 00 | 02 80 00 00`, then the value
        # field. Accept it only when that header matches, so a define without a value is not
        # mis-read as the next define's bytes.
        if after + 28 <= n and _u32(buf, after + 4) == 1 and (_u32(buf, after + 8) & 0xFFFF) == VALUE_FLAG:
            field = buf[after + 12 : after + 28]
            text = field.split(b"\x00", 1)[0]
            if all(32 <= b < 127 for b in text):
                value = text.decode("ascii")
            after += 28
        out[name] = value
        off = after
    return out


def main(argv: list[str]) -> int:
    if len(argv) < 2:
        print(__doc__)
        return 2
    path = Path(argv[1])
    buf = path.read_bytes()
    defines = parse_defines(buf)
    print(f"{path.name}: {len(defines)} define(s)")
    for name, value in defines.items():
        print(f"  {name} = {value}")
    if "--json" in argv:
        out = Path(argv[argv.index("--json") + 1])
        out.write_text(json.dumps(defines, indent=1), encoding="utf-8")
        print(f"\njson -> {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
