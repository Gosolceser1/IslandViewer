# Anno 117: census of FileDB tag names inside every .a7m member (zlib-inflated), using the project's
# own .a7m parser (tools/annore/rda_a7m_parse.py, imported unmodified).
import sys, os, zlib, collections
sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
import rda_a7m_parse as P
import glob
TAGS = [b"BezierCurve\0", b"TangentScale\0", b"SegmentMinimum\0", b"SegmentThreshold\0", b"PathColor\0",
        b"Closed\0", b"Path\0", b"BezierPath\0", b"CreatedInPathEditor\0", b"TransformOnlyStartPoint\0",
        b"StartPositionDummyName\0", b"Minimum\0", b"Maximum\0"]
bundles = []
for arch in sorted(glob.glob(os.path.join(P.ROOT, "*.rda"))):
    for name, mo, st, up in P.outer_members(arch):
        if name.lower().endswith(".a7m"):
            bundles.append((arch, name, mo, st))
per_member = collections.Counter(); files_with = collections.Counter(); total = collections.Counter()
examples = collections.defaultdict(list)
nm = 0
for arch, name, mo, st in bundles:
    with open(arch, "rb") as f:
        f.seek(mo); blob = f.read(st)
    for n, off, s, u in P.parse_nested(blob, 0, st):
        data = blob[off:off + s]
        if s != u:
            data = zlib.decompress(data)
        assert len(data) == u
        nm += 1
        for t in TAGS:
            c = data.count(t)
            if c:
                key = (n, t.decode().rstrip('\0'))
                files_with[key] += 1; total[key] += c
                if len(examples[key]) < 2: examples[key].append(name.split('/')[-1])
print(f"bundles={len(bundles)} members={nm}")
for (n, t), c in sorted(files_with.items()):
    print(f"{n:16s} {t:24s} bundles={c:4d} occurrences={total[(n, t)]:6d} e.g. {examples[(n, t)]}")
