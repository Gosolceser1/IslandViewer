"""Diff the game's captured inland water vertices (rd_inland_vbs.py dump) against the viewer's (ISLAND_SHIPPED_DIAG=inlanddump).

usage: python -I inland_vb_diff.py <game vbs dir> <viewer inland dir>
Vertex = 48 bytes, P3f_T4b_T4b_T4b_T2f_T3f_T1u (FUN_141e3fff0). Rivers are matched by vertex count; the island offset
(game world -> viewer island-local) is the translation most rivers agree on, never assumed.
"""
import json, os, struct, sys
from collections import Counter, defaultdict

def verts(path):
    b = open(path, "rb").read()
    out = []
    for i in range(0, len(b) - 47, 48):
        p = struct.unpack_from("<3f", b, i)
        n, t, bn = struct.unpack_from("<4B", b, i + 12), struct.unpack_from("<4B", b, i + 16), struct.unpack_from("<4B", b, i + 20)
        uv = struct.unpack_from("<2f", b, i + 24)
        flow = struct.unpack_from("<3f", b, i + 32)
        flags = struct.unpack_from("<I", b, i + 44)[0]
        out.append((p, n, t, bn, uv, flow, flags))
    return out

gdir, vdir = sys.argv[1], sys.argv[2]
draws = json.load(open(os.path.join(gdir, "inland_draws.json")))
game = {}
for d in draws:
    if d["vb"]["stride"] != 48:
        continue
    v = verts(os.path.join(gdir, d["vb"]["file"]))
    key = tuple(round(x, 3) for x in v[0][0])
    game.setdefault(key, (d["event"], v))
game = list(game.values())
view = [(f, verts(os.path.join(vdir, f))) for f in sorted(os.listdir(vdir)) if f.endswith(".bin")]
print(f"game rivers {len(game)} (unique by first vertex), viewer objects {len(view)}")

# Offset vote: for every game/viewer pair with equal vertex count, the XZ translation of the first vertex.
votes = Counter()
for _, gv in game:
    for _, vv in view:
        if len(gv) == len(vv) and gv:
            votes[(round(gv[0][0][0] - vv[0][0][0], 2), round(gv[0][0][1] - vv[0][0][1], 2), round(gv[0][0][2] - vv[0][0][2], 2))] += 1
(offset, count), = votes.most_common(1)
print(f"island offset (game - viewer) {offset}, agreed by {count} pair(s)")

def close(a, b, eps): return all(abs(x - y) <= eps for x, y in zip(a, b))
matched, used = [], set()
for ev, gv in game:
    best = None
    for name, vv in view:
        if name in used or len(vv) != len(gv):
            continue
        if all(close(g[0], (v[0][0] + offset[0], v[0][1] + offset[1], v[0][2] + offset[2]), 0.05) for g, v in zip(gv, vv)):
            best = (name, vv); break
    if best is None:
        # nearest by first vertex, any count
        cand = sorted(view, key=lambda nv: sum((a - (b + o)) ** 2 for a, b, o in zip(gv[0][0], nv[1][0][0], offset)) if nv[1] else 1e18)
        print(f"UNMATCHED game event {ev}: {len(gv)} vertices; nearest viewer object {cand[0][0]} ({len(cand[0][1])} vertices)")
        continue
    used.add(best[0])
    matched.append((ev, gv, best[0], best[1]))

field_diff = defaultdict(int); max_pos = 0.0; examples = []
for ev, gv, name, vv in matched:
    for i, (g, v) in enumerate(zip(gv, vv)):
        dp = max(abs(a - (b + o)) for a, b, o in zip(g[0], v[0], offset)); max_pos = max(max_pos, dp)
        for k, label in ((1, "normal"), (2, "tangent"), (3, "binormal")):
            if g[k] != v[k]:
                field_diff[label] += 1
                if len(examples) < 12: examples.append(f"{name} v{i} {label} game {g[k]} viewer {v[k]}")
        if not close(g[4], v[4], 1e-3):
            field_diff["uv"] += 1
            if len(examples) < 12: examples.append(f"{name} v{i} uv game {g[4]} viewer {v[4]}")
        if not close(g[5], v[5], 1e-3):
            field_diff["flow"] += 1
            if len(examples) < 12: examples.append(f"{name} v{i} flow game {g[5]} viewer {v[5]}")
        if g[6] != v[6]:
            field_diff["flags"] += 1
            if len(examples) < 12: examples.append(f"{name} v{i} flags game {g[6]} viewer {v[6]}")
total = sum(len(gv) for _, gv, _, _ in matched)
print(f"matched rivers {len(matched)} of {len(game)}, {total} vertices; max position difference {max_pos:.5f} m")
for label in ("normal", "tangent", "binormal", "uv", "flow", "flags"):
    print(f"  {label:9} {field_diff[label]:5} vertex(es) differ")
for e in examples:
    print("   ", e)

# --- rigid fit: rotation by k*90 degrees about Y plus translation, voted over all equal-count pairs ---
print("game counts  ", sorted(len(v) for _, v in game))
print("viewer counts", sorted(len(v) for _, v in view))
def rot(p, k):
    x, y, z = p
    for _ in range(k):
        x, z = z, -x
    return (x, y, z)
votes = Counter()
for _, gv in game:
    for _, vv in view:
        if len(gv) == len(vv):
            for k in range(4):
                r = rot(vv[0][0], k)
                votes[(k, round(gv[0][0][0] - r[0], 1), round(gv[0][0][1] - r[1], 1), round(gv[0][0][2] - r[2], 1))] += 1
for (k, ox, oy, oz), n in votes.most_common(4):
    print(f"rotation {k*90} deg, offset ({ox}, {oy}, {oz}): {n} pair(s)")
(k, ox, oy, oz), n = votes.most_common(1)[0]
used = set(); matched2 = []
for ev, gv in game:
    for name, vv in view:
        if name in used or len(vv) != len(gv):
            continue
        if all(close(g[0], tuple(a + b for a, b in zip(rot(v[0], k), (ox, oy, oz))), 0.1) for g, v in zip(gv, vv)):
            used.add(name); matched2.append((ev, gv, name, vv)); break
print(f"rigid fit: matched {len(matched2)} of {len(game)} rivers")
pos = 0.0; diffs = defaultdict(int); ex = []
for ev, gv, name, vv in matched2:
    for i, (g, v) in enumerate(zip(gv, vv)):
        pos = max(pos, max(abs(a - b) for a, b in zip(g[0], tuple(c + d for c, d in zip(rot(v[0], k), (ox, oy, oz))))))
        for idx, label in ((1, "normal"), (2, "tangent"), (3, "binormal"), (6, "flags")):
            if g[idx] != v[idx]:
                diffs[label] += 1
                if len(ex) < 10: ex.append(f"{name} v{i} {label}: game {g[idx]} viewer {v[idx]}")
        if not close(g[4], v[4], 1e-3):
            diffs["uv"] += 1
            if len(ex) < 10: ex.append(f"{name} v{i} uv: game {g[4]} viewer {v[4]}")
        if not close(g[5], v[5], 1e-3):
            diffs["flow"] += 1
            if len(ex) < 10: ex.append(f"{name} v{i} flow: game {g[5]} viewer {v[5]}")
print(f"max position difference {pos:.5f} m; field differences {dict(diffs)}")
for e in ex: print("   ", e)

print("=== per river (rotation", k * 90, "offset", (ox, oy, oz), ")")
def tf(p): return tuple(a + b for a, b in zip(rot(p, k), (ox, oy, oz)))
used = set(); agg = defaultdict(int); allpos = []
for ev, gv in game:
    cands = [(name, vv) for name, vv in view if len(vv) == len(gv) and name not in used]
    if not cands:
        print(f"event {ev}: no viewer river with {len(gv)} vertices"); continue
    name, vv = min(cands, key=lambda nv: max(max(abs(a - b) for a, b in zip(g[0], tf(v[0]))) for g, v in zip(gv, nv[1])))
    used.add(name)
    dpos = [max(abs(a - b) for a, b in zip(g[0], tf(v[0]))) for g, v in zip(gv, vv)]
    dy = [g[0][1] - tf(v[0])[1] for g, v in zip(gv, vv)]
    nd = sum(1 for g, v in zip(gv, vv) if g[1] != v[1] or g[2] != v[2] or g[3] != v[3])
    ud = max(abs(g[4][0] - v[4][0]) for g, v in zip(gv, vv)); vd = max(abs(g[4][1] - v[4][1]) for g, v in zip(gv, vv))
    fd = max(max(abs(a - b) for a, b in zip(g[5], v[5])) for g, v in zip(gv, vv))
    fl = sum(1 for g, v in zip(gv, vv) if g[6] != v[6])
    allpos += dpos
    print(f"event {ev} vs {name}: {len(gv)} v, pos max {max(dpos):.3f} (y {min(dy):+.3f}..{max(dy):+.3f}), NTB diff {nd}, u {ud:.3f} v {vd:.3f}, flow {fd:.3f}, flags {fl}")
    if ev == game[0][0]:
        for i in range(min(4, len(gv))):
            print("     game  ", gv[i]); print("     viewer", (tf(vv[i][0]),) + vv[i][1:])
print(f"all rivers: max position difference {max(allpos):.4f} m over {len(allpos)} vertices")

# NTB: decode viewer bytes (stored z,y,x per the 117 packer), rotate like positions, repack, compare to game bytes.
def dec(b): return tuple(c / 255.0 * 2.0 - 1.0 for c in b[:3])
def enc(v): return tuple(int((x * 0.5 + 0.5) * 255.0 + 0.5) & 255 for x in v)
best = None
for order in ("xyz", "zyx"):
    for kk in range(4):
        ok = tot = maxd = 0
        used = set()
        for ev, gv in game:
            cands = [(name, vv) for name, vv in view if len(vv) == len(gv) and name not in used]
            name, vv = min(cands, key=lambda nv: max(max(abs(a - b) for a, b in zip(g[0], tf(v[0]))) for g, v in zip(gv, nv[1])))
            used.add(name)
            for g, v in zip(gv, vv):
                for idx in (1, 2, 3):
                    d = dec(v[idx]); vec = (d[2], d[1], d[0]) if order == "zyx" else d
                    r = rot(vec, kk); r = (r[2], r[1], r[0]) if order == "zyx" else r
                    e = enc(r); gb = g[idx][:3]
                    tot += 1; dd = max(abs(a - b) for a, b in zip(e, gb)); maxd = max(maxd, dd); ok += dd <= 1
        if best is None or ok > best[0]:
            best = (ok, tot, order, kk, maxd)
print(f"NTB after rotating the viewer's vectors: {best[0]}/{best[1]} components within 1 byte (byte order {best[2]}, rotation {best[3]*90}), max byte diff {best[4]}")
