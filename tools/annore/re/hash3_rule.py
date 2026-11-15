"""Verify the `.fxo` hash3 rule against the shipped shader cache.

hash3 = MD5( stem + "|" + variant + "|" + GlobalDefines + "|" + LocalDefines )

    stem            the effect source file name without directory and extension,
                    i.e. `copy` for `data/shaders/fx/copy.fx`
    variant         the optional variant string passed to
                    `rd3d::CShaderManager::FindTechniqueSetByName` (5th argument);
                    empty in every family this script can verify
    GlobalDefines   the engine define vector, in the order the `.fxo` define table stores it,
                    `NAME=VALUE` entries joined with `;`
    LocalDefines    the caller-supplied local define vector, same spelling, also joined with `;`

Two inputs come from the installed game, never from a literal list:

    fx.tsv        `ShaderCacheProbe <game> fx.tsv fxo.tsv`: path, bytes, md5 of every shipped .fx
    fxo-defs.tsv  `FxoDefs <game> fxo-defs.tsv`: path + the global define records, in file order,
                  including name-only defines written as `NAME=`
    fxo-locals.tsv (optional) `FxoLocals <game> fxo-locals.tsv`: path + globals + the serialized
                  LocalDefines table that follows them.

Usage:
    python tools/annore/re/hash3_rule.py fx.tsv fxo-defs.tsv [--tsv out.tsv]
    python tools/annore/re/hash3_rule.py fx.tsv fxo-defs.tsv --locals fxo-locals.tsv [--tsv out.tsv]

With `--locals`, the rule is also tested against the serialized LocalDefines table, and the
`terrain_baking` vector is reconstructed from the engine rule in `InitTerrainBakingPass`
(0x141de8900):

    BAKE_HEIGHT_MAP  if settings+0x174 || settings+0x176 || settings+0x177   (0x141de897c..0x141de898e)
    BAKE_NORMAL_MAP  if settings+0x175                                        (0x141de89b7)
    values are empty (the name-only `NAME=` spelling); order is height, then normal

The same two defines and their order are the first two entries the serialized table carries for
every `terrain_baking` container that has a local table, which is why only three variants occur.
"""
import hashlib
import os
import sys
from collections import Counter, defaultdict

if len(sys.argv) < 3:
    print(__doc__)
    raise SystemExit(2)

fx_path, fxo_path = sys.argv[1], sys.argv[2]
locals_path = sys.argv[sys.argv.index("--locals") + 1] if "--locals" in sys.argv else None
out_path = sys.argv[sys.argv.index("--tsv") + 1] if "--tsv" in sys.argv else None

stem_by_md5 = {}
for line in open(fx_path, encoding="utf-8"):
    parts = line.rstrip("\n").split("\t")
    if len(parts) >= 3 and parts[0] != "path":
        stem_by_md5[parts[2]] = os.path.basename(parts[0])[: -len(".fx")]

# InitTerrainBakingPass 0x141de8900: the only three local vectors that occur in the shipped cache.
TERRAIN_BAKING_VARIANTS = ["", "BAKE_NORMAL_MAP=", "BAKE_HEIGHT_MAP=;BAKE_NORMAL_MAP="]

per_family = defaultdict(Counter)
rows = []
source = locals_path or fxo_path
for line in open(source, encoding="utf-8"):
    if not line or line.startswith("path\t"):
        continue
    fields = line.rstrip("\n").split("\t")
    path, global_col = fields[0], fields[1]
    local_col = fields[2] if locals_path and len(fields) > 2 else ""
    h1, h2, h3 = os.path.basename(path)[: -len(".fxo")].split("_")
    global_text = ";".join(global_col.split("\x1f")) if global_col else ""
    local_text = ";".join(local_col.split("\x1f")) if local_col else ""
    stem = stem_by_md5.get(h2)
    if stem is None:
        per_family["<unknown hash2 %s>" % h2[:8]]["unmapped"] += 1
        continue
    if locals_path:
        variants = TERRAIN_BAKING_VARIANTS if stem == "terrain_baking" else ["", local_text]
    else:
        variants = [""]
    text = None
    computed = None
    for variant in variants:
        candidate = stem + "||" + global_text + "|" + variant
        if hashlib.md5(candidate.encode("utf-8")).hexdigest() == h3:
            text, computed = candidate, h3
            break
    match = text is not None
    per_family[stem]["match" if match else "mismatch"] += 1
    rows.append((stem, h3, text if match else stem + "||" + global_text + "|", computed or "no match",
                 "match" if match else "mismatch"))

print("%-34s %6s %6s" % ("family", "match", "total"))
for family, counts in sorted(per_family.items()):
    print("%-34s %6d %6d" % (family, counts["match"], sum(counts.values())))
matched = sum(1 for r in rows if r[4] == "match")
unmapped = sum(c["unmapped"] for c in per_family.values())
print("\ncontainers: %d  match: %d  mismatch: %d  unmapped: %d"
      % (len(rows) + unmapped, matched, sum(1 for r in rows if r[4] == "mismatch"), unmapped))
full = sum(1 for f, c in per_family.items()
           if c["mismatch"] == 0 and not f.startswith("<unknown") and c["match"] > 0)
print("families fully reproduced: %d" % full)

if out_path:
    with open(out_path, "w", encoding="utf-8", newline="\n") as out:
        out.write("family\thash3\tcandidate_input\tcomputed_hash\tmatch\tnote\n")
        for stem, h3, text, computed, match in rows:
            if match == "match":
                out.write("%s\t%s\t%s\t%s\tmatch\t\n" % (stem, h3, text, computed))
        for family, counts in sorted(per_family.items()):
            if counts["mismatch"] == 0 and not family.startswith("<unknown"):
                continue
            reason = ("LocalDefines vector not recovered"
                      if not family.startswith("<unknown") else "source .fx not shipped")
            out.write("%s\t%s\t%s||<GlobalDefines>|\t%s\t0/%d\t%s\n"
                      % (family, "<all>", family, "not reproducible", sum(counts.values()), reason))
    print("wrote %s" % out_path)
