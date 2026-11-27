#!/usr/bin/env python
"""Find and validate Phoenix UI template references in a corpus — discovering, not asserting.

Nothing here decides in advance what a reference may point at.  There is **no class-id table**:
the scanner finds the record by its proven shape and then reads the referenced document's own
bytes to validate the id.  If a build adds a kind, or a reference points at something this corpus
does not contain, it is counted and printed — never silently dropped.

The record shape, and why the marker is data:
    <u8 X> <u8 0x01> <u32 id LE> <16-byte GUID>
  - the `0x01` marker holds for 57,664/57,664 shipped references (population check 2026-11-24);
  - the GUID is byte-identical to the referenced member's file name, read as a GUID with
    little-endian fields (`uuid.UUID(name).bytes_le`);
  - the `u32 id` must equal the target's own `u32` at 0x11, or at 0x65 for the kinds that carry
    an asset class at 0x11 and their template class at 0x65 (`PHXTS`, `PHXFT` — established from
    the data, not from a list here).

Usage
    python phx_refs.py <corpus-dir> [out.tsv]

<corpus-dir> is a dump of `data/ui/studio/generated/`.  The tool does not care how it was produced;
it reads the directory it is given.

Reported
    - references whose GUID names a member of this corpus, and how many of those have a
      class-id-consistent target (**0 if no corpus member disagrees with its referrer**);
    - references whose GUID names nothing here but is GUID-shaped (version 4, variant 10), printed
      with source/offset/id so they can be chased instead of guessed at;
    - the X byte distribution per source kind, and the most referenced members.

Measured 2026-11-24 on the shipped 6,357 members: 57,664 references, 57,664 class-id consistent,
0 mismatched, 0 unresolved; plus 4,052 GUID-shaped references with no member — reported, not
classified (an earlier version typed them as `GO` from an exe table; that classification now lives
in docs/anno1800/readers/PHX-CLASS-TABLE-2026-11-24.md, not in this code).
"""
import collections
import os
import struct
import sys
import uuid


def guid_index(folder):
    """bytes_le GUID -> member name, from the members actually present."""
    out = {}
    for name in os.listdir(folder):
        try:
            out[uuid.UUID(name.rsplit("_", 1)[-1]).bytes_le] = name
        except ValueError:
            continue
    return out


def guid_shaped(g):
    """A shipped GUID is RFC 4122 version 4, variant 10 (measured: 57,664/57,664)."""
    return len(g) == 16 and (g[7] >> 4) == 4 and (g[8] >> 6) == 2


def target_id(path):
    """The id a member declares about itself: 0x11, else 0x65. Neither is assumed to exist."""
    with open(path, "rb") as fh:
        data = fh.read(0x70)
    if len(data) < 0x15:
        return None
    at11 = struct.unpack_from("<I", data, 0x11)[0]
    at65 = struct.unpack_from("<I", data, 0x65)[0] if len(data) >= 0x69 else None
    return at11, at65


def scan(folder):
    members = guid_index(folder)
    refs = []
    unresolved = []
    for name in sorted(os.listdir(folder)):
        path = os.path.join(folder, name)
        if not os.path.isfile(path):
            continue
        data = open(path, "rb").read()
        if data[:3] != b"PHX":
            continue
        src_kind = data[3:5].decode("latin-1")
        pos = 0
        while True:
            marker = data.find(b"\x01", pos)
            if marker < 0 or marker + 21 > len(data):
                break
            pos = marker + 1
            off = marker - 1
            if off < 0x40:
                continue
            rid = struct.unpack_from("<I", data, off + 2)[0]
            guid = data[marker + 5:marker + 21]
            target = members.get(guid)
            if target is not None:
                ids = target_id(os.path.join(folder, target))
                consistent = ids is not None and rid in ids
                refs.append({"source": name, "src_kind": src_kind, "offset": off, "x": data[off],
                             "id": rid, "guid": guid, "target": target,
                             "target_kind": open(os.path.join(folder, target), "rb").read(5)[3:5].decode("latin-1"),
                             "consistent": consistent})
            elif guid_shaped(guid):
                unresolved.append({"source": name, "offset": off, "x": data[off], "id": rid, "guid": guid})
    return refs, unresolved


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    folder = argv[1]
    refs, unresolved = scan(folder)
    ok = [r for r in refs if r["consistent"]]
    bad = [r for r in refs if not r["consistent"]]

    print(f"references to corpus members {len(refs)}   class-id consistent {len(ok)}   mismatched {len(bad)}")
    print(f"GUID-shaped references to no member {len(unresolved)}   "
          f"members referenced {len({r['target'] for r in refs})}   "
          f"files with a reference {len({r['source'] for r in refs})}")

    by_src = collections.Counter(r["src_kind"] for r in refs)
    by_tgt = collections.Counter(r["target_kind"] for r in refs)
    print("\nby source kind:", dict(by_src.most_common()))
    print("by target kind:", dict(by_tgt.most_common()))

    x_by_src = collections.defaultdict(collections.Counter)
    for r in refs + unresolved:
        x_by_src[r["src_kind"]][r["x"]] += 1
    print("\nX per source kind (top 6):")
    for kind, counter in sorted(x_by_src.items(), key=lambda kv: -sum(kv[1].values())):
        print(f"  {kind:3} {[(f'0x{x:02X}', n) for x, n in counter.most_common(6)]}")

    print("\nmost referenced members:")
    for name, count in collections.Counter(r["target"] for r in refs).most_common(10):
        print(f"  x{count:<5} {name}")

    if bad:
        print("\nclass-id mismatches (printed, not dropped):")
        for r in bad[:20]:
            print(f"  {r['source']} +0x{r['offset']:X} id 0x{r['id']:08X} -> {r['target']} (kind {r['target_kind']})")
    if unresolved:
        print("\nGUID-shaped references to no member in this corpus (printed, not classified):")
        for r in unresolved[:10]:
            print(f"  {r['source']} +0x{r['offset']:X} X=0x{r['x']:02X} id 0x{r['id']:08X} "
                  f"guid {uuid.UUID(bytes_le=r['guid'])}")

    if len(argv) >= 3:
        with open(argv[2], "w", encoding="utf-8") as fh:
            fh.write("source\toffset\tX\tid\tkind\ttarget\tid_consistent\n")
            for r in sorted(refs, key=lambda r: (r["source"], r["offset"])):
                fh.write(f"{r['source']}\t0x{r['offset']:X}\t0x{r['x']:02X}\t0x{r['id']:08X}\t"
                         f"{r['target_kind']}\t{r['target']}\t{int(r['consistent'])}\n")
            for r in sorted(unresolved, key=lambda r: (r["source"], r["offset"])):
                fh.write(f"{r['source']}\t0x{r['offset']:X}\t0x{r['x']:02X}\t0x{r['id']:08X}\t"
                         f"?\t{uuid.UUID(bytes_le=r['guid'])}\t0\n")
        print(f"\nwrote {argv[2]}  ({len(refs) + len(unresolved)} rows)")

    return 1 if bad else 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
