"""Scan every byte of the game's maindata for quality-settings content.

The RDAs store XML uncompressed (verified by a positive control: `EngineSettings` / `QualityLevel0`
match as plaintext inside data0.rda), so a byte scan finds every shipped file that carries these
fields without extracting 93 GB.

Searches a set of tokens and, for each hit, reports the archive, the byte offset and a short
printable snippet so the containing document can be identified.

Usage:
    python scan_quality.py "<game folder>\\maindata" [--json out.json]
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

TOKENS = [
    b"QualityLevel",
    b"QualitySetting",
    b"ViewDistance",
    b"ObjectViewDistance",
    b"PropFadeDistanceMultiplier",
    b"MinimumObjectSizeInPixels",
    b"ClusterStartDistance",
    b"DClusterCacheSizeFactor",
]

CHUNK = 64 * 1024 * 1024
OVERLAP = 64  # token length headroom


def printable(b: bytes) -> str:
    return "".join(chr(c) if 32 <= c < 127 else "." for c in b)


def scan_file(path: Path, hits: dict) -> None:
    size = path.stat().st_size
    with path.open("rb") as fh:
        base = 0
        tail = b""
        while True:
            chunk = fh.read(CHUNK)
            if not chunk:
                break
            buf = tail + chunk
            for tok in TOKENS:
                start = 0
                while True:
                    i = buf.find(tok, start)
                    if i < 0:
                        break
                    abs_off = base - len(tail) + i
                    hits.setdefault(tok.decode(), []).append(
                        {"archive": path.name, "offset": abs_off, "snippet": printable(buf[max(0, i - 40): i + 60])}
                    )
                    start = i + 1
            tail = buf[-OVERLAP:]
            base += len(chunk)


def main(argv: list[str]) -> int:
    if len(argv) < 2:
        print(__doc__)
        return 2
    root = Path(argv[1])
    archives = sorted(p for p in root.iterdir() if p.is_file())
    print(f"archives: {len(archives)}   total: {sum(p.stat().st_size for p in archives) / 1e9:.2f} GB")
    hits: dict[str, list] = {}
    for i, path in enumerate(archives, 1):
        before = sum(len(v) for v in hits.values())
        scan_file(path, hits)
        after = sum(len(v) for v in hits.values())
        print(f"  [{i:2}/{len(archives)}] {path.name:<24} {path.stat().st_size/1e9:6.2f} GB  +{after-before} hit(s)")
        sys.stdout.flush()

    print("\n== totals per token")
    for tok in TOKENS:
        n = len(hits.get(tok.decode(), []))
        print(f"  {tok.decode():<30} {n}")
    print("\n== first 3 hits per token")
    for tok in TOKENS:
        name = tok.decode()
        for h in hits.get(name, [])[:3]:
            print(f"  {name}  {h['archive']} @ {h['offset']:,}")
            print(f"      {h['snippet']}")
    if "--json" in argv:
        out = Path(argv[argv.index("--json") + 1])
        out.write_text(json.dumps(hits, indent=1), encoding="utf-8")
        print(f"\njson -> {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
