"""Anno 1800 island data coverage matrix: every gamedata/rd3d node path the shipped islands carry, the exe
functions that read or write that name, and whether the viewer's C# names it.

    python -I tools/annore/island_section_matrix.py <paths-gamedata.tsv> <paths-rd3d.tsv> <Anno1800.exe> <out.tsv>

Inputs: the population census from `SequenceCore --island-data-audit` (every element path of every island's
gamedata.data / rd3d.data, 301 islands) and docs/anno1800/readers/data/ANNO1800-DATA-EXE-INDEX.tsv (data name ->
exe string -> the call sites that pass it). Each site is mapped to its owning function through the exe's own
exception directory (.pdata RUNTIME_FUNCTION, chained entries followed to the primary function), so the owning
function is the serializer/reader that handles the name. "viewer" is whether src/ contains the name as a string
literal - a lead that the name is consumed, not proof.
"""
import bisect
import csv
import os
import re
import struct
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
INDEX = os.path.join(REPO, "docs", "anno1800", "readers", "data", "ANNO1800-DATA-EXE-INDEX.tsv")


def pdata(exe_path):
    data = open(exe_path, "rb").read()
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    image_base = struct.unpack_from("<Q", data, pe + 24 + 24)[0]
    sections = []
    count = struct.unpack_from("<H", data, pe + 6)[0]
    opt_size = struct.unpack_from("<H", data, pe + 20)[0]
    sec = pe + 24 + opt_size
    for i in range(count):
        name = data[sec + 40 * i: sec + 40 * i + 8].rstrip(b"\0").decode("latin-1")
        vsize, va, rsize, raw = struct.unpack_from("<IIII", data, sec + 40 * i + 8)
        sections.append((name, va, max(vsize, rsize), raw))

    def rva_to_off(rva):
        for _, va, size, raw in sections:
            if va <= rva < va + size:
                return raw + (rva - va)
        return None

    exc_rva, exc_size = struct.unpack_from("<II", data, pe + 24 + 112 + 3 * 8)
    off = rva_to_off(exc_rva)
    entries = []
    for i in range(exc_size // 12):
        b, e, u = struct.unpack_from("<III", data, off + 12 * i)
        entries.append((b, e, u))
    entries.sort()
    begins = [x[0] for x in entries]

    def owner(rva):
        i = bisect.bisect_right(begins, rva) - 1
        if i < 0 or not (entries[i][0] <= rva < entries[i][1]):
            return None
        b, e, u = entries[i]
        for _ in range(16):  # follow UNW_FLAG_CHAININFO to the primary entry
            uoff = rva_to_off(u & ~3)
            if uoff is None:
                break
            ver_flags = data[uoff]
            codes = data[uoff + 2]
            if not (ver_flags >> 3) & 0x4:
                break
            chain = uoff + 4 + ((codes + 1) & ~1) * 2
            b, e, u = struct.unpack_from("<III", data, chain)
        return b

    return image_base, owner


def main():
    gamedata, rd3d, exe, out = sys.argv[1:5]
    image_base, owner = pdata(exe)
    index = {}
    for row in csv.DictReader(open(INDEX, encoding="utf-8"), delimiter="\t"):
        index.setdefault(row["name"], []).append(row)

    source = []
    for root, _, files in os.walk(os.path.join(REPO, "src")):
        if os.sep + "obj" in root or os.sep + "bin" in root:
            continue
        for f in files:
            if f.endswith(".cs"):
                source.append(open(os.path.join(root, f), encoding="utf-8", errors="replace").read())
    corpus = "\n".join(source)

    def functions(name):
        result = set()
        for row in index.get(name, []):
            for site in re.findall(r"(1[0-9a-f]{8}):", row.get("examples", "") or ""):
                fn = owner(int(site, 16) - image_base)
                if fn is not None:
                    result.add(hex(image_base + fn))
        return sorted(result)

    rows = []
    for doc, path in (("gamedata", gamedata), ("rd3d", rd3d)):
        for r in csv.DictReader(open(path, encoding="utf-8"), delimiter="\t"):
            leaf = r["path"].split("/")[-1]
            fns = functions(leaf)
            named = ('"' + leaf + '"') in corpus
            rows.append((doc, r["path"], int(r["files"]), int(r["occurrences"]), leaf,
                         "1" if leaf in index else "0", ",".join(fns[:6]), len(fns), "1" if named else "0", r.get("distinct", "")[:120]))
    with open(out, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t")
        w.writerow(["doc", "path", "islands", "occurrences", "leaf", "inExeIndex", "exeFunctions", "exeFunctionCount", "viewerNamesIt", "values"])
        w.writerows(rows)
    print(f"{len(rows)} path(s) -> {out}")
    print(f"  exe index knows the leaf: {sum(1 for r in rows if r[5] == '1')}; viewer names it: {sum(1 for r in rows if r[8] == '1')}")


if __name__ == "__main__":
    main()
