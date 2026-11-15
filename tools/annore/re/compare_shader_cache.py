"""Cross-reference the shipped .fx sources with the .fxo cache containers.

Inputs are produced by tools/annore/shipped/ShaderCacheProbe:
    fx.tsv   path<TAB>bytes<TAB>md5
    fxo.tsv  path

The .fxo name is <hash1>_<hash2>_<hash3>.fxo. This script reports, over the whole population:
  * how many hash1 values exist;
  * how many hash2 values equal the MD5 of a shipped .fx;
  * the containers whose source is not among the shipped .fx files;
  * how many distinct hash3 values exist (one per container).

Usage:
    python compare_shader_cache.py <fx.tsv> <fxo.tsv> <engine-doc-dir>
"""
import collections
import sys
from pathlib import Path

fx_tsv, fxo_tsv, out_dir = sys.argv[1], sys.argv[2], Path(sys.argv[3])

fx = {}
for line in open(fx_tsv, encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 3 or p[0] == "path":
        continue
    fx[p[2]] = (p[0], int(p[1]))

by_h1 = collections.Counter()
by_h2 = collections.defaultdict(list)
by_h3 = collections.Counter()
for line in open(fxo_tsv, encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 1 or p[0] == "path":
        continue
    name = p[0].split("/")[-1][:-4]
    h1, h2, h3 = name.split("_")
    by_h1[h1] += 1
    by_h2[h2].append((h3, p[0]))
    by_h3[h3] += 1

known = set(fx)
matched_h2 = [h for h in by_h2 if h in known]
unknown_h2 = [h for h in by_h2 if h not in known]
matched_fxo = sum(len(by_h2[h]) for h in matched_h2)
unknown_fxo = sum(len(by_h2[h]) for h in unknown_h2)
used_fx = [m for m in fx if m in by_h2]
unused_fx = [m for m in fx if m not in by_h2]

# one row per shipped .fx
rows = []
for md5, (path, size) in sorted(fx.items(), key=lambda kv: kv[1][0]):
    containers = by_h2.get(md5, [])
    rows.append((path, size, md5, len(containers), len({h3 for h3, _p in containers})))

out = out_dir / "engine-shader-cache.tsv"
with open(out, "w", encoding="utf-8", newline="\n") as fh:
    fh.write("fx_path\tbytes\tmd5\tfxo_count\thash3_count\n")
    for r in rows:
        fh.write("\t".join(str(x) for x in r) + "\n")

print(f"fx {len(fx)}  fxo {sum(by_h1.values())}")
print(f"hash1 distinct {len(by_h1)}: {by_h1.most_common(1)}")
print(f"hash2 distinct {len(by_h2)}; matched {len(matched_h2)} ({matched_fxo} fxo, "
      f"{100.0 * matched_fxo / max(1, sum(by_h1.values())):.2f}%)")
print(f"unknown-source families {len(unknown_h2)} ({unknown_fxo} fxo)")
for h in sorted(unknown_h2, key=lambda h: -len(by_h2[h])):
    print(f"  {h}  {len(by_h2[h]):5d}  {by_h2[h][0][1]}")
print(f"shipped .fx used {len(used_fx)} / {len(fx)}; unused {len(unused_fx)}")
for m in unused_fx:
    print(f"  unused {m}  {fx[m][0]}")
print(f"hash3 distinct {len(by_h3)} (one per container: {len(by_h3) == sum(by_h1.values())})")
print(f"max containers per .fx {max((len(by_h2[m]) for m in used_fx), default=0)}")
print("wrote", out)
