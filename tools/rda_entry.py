"""Read Anno RDA directory entries — corrected layout.

Proven against `colony03_d_02.a7m` (positive control: the entry decompresses to the UTF-16 name
`gamedata.data` with offset 0x318, matching the independently derived value).

  header      0x318 bytes; u64 first-block offset at header+0x310
  block       0x20 bytes at blockOffset: u32 flags, u32 entryCount, u64 storedSize,
              u64 uncompSize, u64 next
  payload     stored BEFORE its header, at `blockOffset - storedSize`; zlib when flags & 1;
              decompresses to `entryCount * 0x230` bytes
  entry       0x230 bytes: name wchar_t[260] at +0x000, offset u64 at +0x208,
              compSize u64 at +0x210, uncompSize u64 at +0x218
"""
from __future__ import annotations

import struct
import sys
import zlib

ENTRY = 0x230


def blocks(path: str):
    with open(path, "rb") as fh:
        d = fh.read()
    if d[:18] != b"Resource File V2.2":
        raise SystemExit(f"not an RDA: {d[:18]!r}")
    off = struct.unpack_from("<Q", d, 0x310)[0]
    out, guard = [], 0
    while off and guard < 200000:
        guard += 1
        if off + 0x20 > len(d):
            break
        flags, count, stored, uncomp, nxt = struct.unpack_from("<IIQQQ", d, off)
        entries = []
        if count and stored:
            pay = off - stored
            if pay >= 0:
                raw = d[pay:pay + stored]
                try:
                    body = zlib.decompress(raw) if (flags & 1) else raw
                except Exception:
                    body = b""
                if len(body) >= count * ENTRY:
                    for i in range(count):
                        e = body[i * ENTRY:(i + 1) * ENTRY]
                        name = e[:0x208].decode("utf-16-le", "ignore").split("\x00")[0]
                        eoff, csz, usz = struct.unpack_from("<QQQ", e, 0x208)
                        entries.append((name, eoff, csz, usz))
        out.append({"offset": off, "flags": flags, "count": count,
                    "stored": stored, "uncomp": uncomp, "next": nxt, "entries": entries})
        off = nxt
    return out


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    needle = argv[2].lower() if len(argv) > 2 else None
    bl = blocks(argv[1])
    total = sum(len(b["entries"]) for b in bl)
    print(f"{argv[1]}\n  blocks {len(bl)}  entries {total}")
    if needle:
        hits = [(b, e) for b in bl for e in b["entries"] if needle in e[0].lower()]
        print(f"  matches for {needle!r}: {len(hits)}")
        for b, (name, eoff, csz, usz) in hits[:6]:
            print(f"    {name}")
            print(f"      offset=0x{eoff:x}  comp={csz:,}  uncomp={usz:,}  "
                  f"ratio={(usz / csz if csz else 0):.2f}x")
            print(f"      block @0x{b['offset']:x} flags=0x{b['flags']:x} stored={b['stored']:,}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
