"""Census of every XML-style tag in the shipped Anno 1800 text files, read straight from the RDA archives (Anno 1800).

Input: the index written by rda_index.py. For each file name the live copy is the row from the highest-numbered archive
whose block is not deleted (flags & 8); plain blocks (flags 0) are read at their offset. Memory-resident blocks
(flags & 4) are counted and listed as not read (their files live in a packed per-block blob this tool does not unpack).

  python -I tools/re-scan/rda_tag_census.py <maindata dir> <rda-index.tsv> <out dir>
Writes tag-census.tsv (tag, files, occurrences, extensions, example file, example value) and skipped.tsv.
"""
import collections
import os
import re
import sys
import zlib

TEXT = (".xml", ".cfg", ".prp", ".fxh", ".fx", ".rdp", ".ifo", ".fc", ".cdf")
TAG = re.compile(rb"<([A-Za-z_][\w.\-]*)>([^<]{0,80})")


def census(tags, name, data):
    """Counts every tag of one file into tags: [files, occurrences, extensions, example file, example value]."""
    ext = os.path.splitext(name)[1].lower()
    seen = set()
    for m in TAG.finditer(data):
        t = m.group(1).decode("ascii", "ignore")
        rec = tags.get(t)
        if rec is None:
            rec = tags[t] = [0, 0, set(), name, m.group(2).decode("utf-8", "ignore").strip()]
        rec[1] += 1
        rec[2].add(ext)
        if t not in seen:
            seen.add(t)
            rec[0] += 1
        if not rec[4]:
            v = m.group(2).decode("utf-8", "ignore").strip()
            if v:
                rec[3], rec[4] = name, v


def main(argv):
    root, index_path, out = argv[1], argv[2], argv[3]
    live = {}
    for line in open(index_path, encoding="utf-8"):
        a, flags, name, off, comp, uncomp = line.rstrip("\n").split("\t")
        if a == "archive" or not name.lower().endswith(TEXT):
            continue
        flags = int(flags)
        if flags & 8:
            continue
        n = int(re.findall(r"\d+", a)[0])
        key = name.lower()
        if key not in live or n >= live[key][0]:
            live[key] = (n, a, flags, name, int(off), int(comp), int(uncomp))
    tags = {}
    skipped = []
    handles = {}
    read = 0
    for key, (n, a, flags, name, off, comp, uncomp) in sorted(live.items(), key=lambda kv: (kv[1][1], kv[1][4])):
        if flags & 4 or flags & 2 or comp != uncomp:
            skipped.append((a, flags, name, "memory-resident, encrypted or compressed entry: not read by this tool"))
            continue
        fh = handles.get(a) or handles.setdefault(a, open(os.path.join(root, a), "rb"))
        fh.seek(off)
        data = fh.read(uncomp)
        read += 1
        census(tags, name, data)
    # Memory-resident blocks: re-walk each archive that has one. Layout (RDA V2.2): u64 blob packed size, u64 blob
    # unpacked size in the 16 bytes before the block header; the directory sits before those 16 bytes and the blob
    # before the directory; an entry's offset is relative to the blob (zlib when the block has flags & 1).
    wanted = {}
    for a, flags, name, why in skipped:
        if flags & 4 and not flags & 2:
            wanted.setdefault(a, set()).add(name.lower())
    recovered = 0
    for a, names in wanted.items():
        fh = handles.get(a) or handles.setdefault(a, open(os.path.join(root, a), "rb"))
        fh.seek(0x310)
        off = int.from_bytes(fh.read(8), "little")
        size = os.fstat(fh.fileno()).st_size
        while off and off + 0x20 <= size:
            fh.seek(off)
            head = fh.read(0x20)
            flags, count = int.from_bytes(head[0:4], "little"), int.from_bytes(head[4:8], "little")
            stored, nxt = int.from_bytes(head[8:16], "little"), int.from_bytes(head[24:32], "little")
            if flags & 4 and not flags & 2 and count:
                fh.seek(off - 16)
                blob_packed = int.from_bytes(fh.read(8), "little")
                dir_start = off - 16 - stored
                fh.seek(dir_start)
                body = fh.read(stored)
                if flags & 1:
                    body = zlib.decompress(body)
                fh.seek(dir_start - blob_packed)
                blob = fh.read(blob_packed)
                if flags & 1:
                    blob = zlib.decompress(blob)
                for i in range(min(count, len(body) // 0x230)):
                    e = body[i * 0x230:(i + 1) * 0x230]
                    name = e[:0x208].decode("utf-16-le", "ignore").split("\x00")[0]
                    if name.lower() not in names:
                        continue
                    eoff = int.from_bytes(e[0x208:0x210], "little")
                    usz = int.from_bytes(e[0x218:0x220], "little")
                    data = blob[eoff:eoff + usz]
                    recovered += 1
                    census(tags, name, data)
            off = nxt
    for fh in handles.values():
        fh.close()
    skipped = [row for row in skipped if not (row[1] & 4 and not row[1] & 2)] if recovered else skipped
    print(f"memory-resident files read from their block blobs: {recovered:,}")
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "tag-census.tsv"), "w", encoding="utf-8", newline="") as o:
        o.write("tag\tfiles\toccurrences\textensions\texample_file\texample_value\n")
        for t, (files, occ, exts, f, v) in sorted(tags.items(), key=lambda kv: -kv[1][0]):
            o.write(f"{t}\t{files}\t{occ}\t{','.join(sorted(exts))}\t{f}\t{v.replace(chr(9), ' ').replace(chr(10), ' ')}\n")
    with open(os.path.join(out, "skipped.tsv"), "w", encoding="utf-8", newline="") as o:
        o.write("archive\tflags\tname\treason\n")
        for row in skipped:
            o.write("\t".join(map(str, row)) + "\n")
    print(f"{len(live):,} live text files, {read:,} read, {len(skipped):,} skipped, {len(tags):,} distinct tags")


if __name__ == "__main__":
    main(sys.argv)
