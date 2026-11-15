"""Evaluate the shipped ambient graph documents the way the engine does.

    python -I tools\\annore\\ambient_graph_eval.py <global.xml> <time> [--dump]

Mirrors `0x141fc97e0` (EvalScalar: lerp of the key alpha) and `0x141fc95f0` (EvalFloat4: lerp of
rgb pre-multiplied by alpha, returned a = 1.0), as proven in
docs/anno1800/engine/ENGINE-ATMOSPHERE.md 3.2.  Each graph block is sliced between its own element
name and the next graph's element name, so keys never bleed from one graph into the next.
"""
import re
import sys

path = sys.argv[1]
t = float(sys.argv[2])
dump = "--dump" in sys.argv
text = open(path, encoding="utf-8", errors="replace").read()

GRAPH_NAMES = ["AmbientGraph", "DiffuseGraph", "ScatteringStartGraph", "ScatteringIntensityGraph",
               "ScatteringFallOffGraph", "HorizonColorGraph", "ZenithColorGraph",
               "HorizonFallOffGraph", "SunColorGraph"]

pos = sorted((text.find("<" + n + ">"), n) for n in GRAPH_NAMES)
pos = [(p, n) for p, n in pos if p >= 0]
blocks = {}
for i, (p, n) in enumerate(pos):
    end = pos[i + 1][0] if i + 1 < len(pos) else len(text)
    blocks[n] = text[p:end]


def keys(block):
    out = []
    for m in re.finditer(r"<i><t>([-\d.]+)</>", block):
        seg = block[m.end():m.end() + 400]
        v = {}
        for ch in "rgba":
            mm = re.search(r"<c\." + ch + r">([-\d.]+)</>", seg)
            v[ch] = float(mm.group(1)) if mm else 0.0
        out.append((float(m.group(1)), v["r"], v["g"], v["b"], v["a"]))
    return out


def interp(ks, t):
    ks = sorted(ks)
    if not ks:
        return None
    if t <= ks[0][0]:
        return ks[0]
    if t >= ks[-1][0]:
        return ks[-1]
    for i in range(len(ks) - 1):
        t0, t1 = ks[i][0], ks[i + 1][0]
        if t0 <= t <= t1:
            f = 0.0 if t1 == t0 else (t - t0) / (t1 - t0)
            return [ks[i][j] + (ks[i + 1][j] - ks[i][j]) * f for j in range(5)]
    return ks[-1]


for name in GRAPH_NAMES:
    blk = blocks.get(name)
    if blk is None:
        print(f"{name:26s}  (not in this document)")
        continue
    ks = keys(blk)
    r = interp(ks, t)
    if r is None:
        print(f"{name:26s}  (no keys)")
        continue
    _, r0, g0, b0, a0 = r
    print(f"{name:26s}  keys={len(ks):2d}  a={a0:.6f}   rgb*a=({r0 * a0:.6f}, {g0 * a0:.6f}, {b0 * a0:.6f})"
          f"   rgb=({r0:.6f}, {g0:.6f}, {b0:.6f})")
    if dump:
        for k in sorted(ks):
            print(f"      t={k[0]:.6f} rgba=({k[1]:.6f},{k[2]:.6f},{k[3]:.6f},{k[4]:.6f})")
