# Anno 117: decode every .a7m gamedata.data with RdaConsole filedb, census every <BezierPath> object.
# Checks per path: point count, owner guid, stored Min/Max vs bounds of <p>, tangent rule (1/6).
import subprocess, os, re, sys, shutil, collections, json
import os as _o
G = _o.environ.get("ANNO_GAME_DIR", r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana")
R = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\projects\RdaConsole\bin\Release\net10.0\RdaConsole.exe"
TMP = sys.argv[1]; OUT = sys.argv[2]
lst = subprocess.run([R, "find", G, "*.a7m"], capture_output=True, text=True).stdout.splitlines()
paths = [l.split("|", 1)[1].strip() for l in lst if "|" in l]
V = lambda s: [float(x) for x in s.split()]
stats = collections.Counter(); guids = collections.Counter(); npts = collections.Counter()
tan_ok = tan_bad = 0; mm_xz_ok = mm_xz_bad = mm_y_ok = mm_y_bad = 0; other_tags = collections.Counter()
bad_examples = []
for i, p in enumerate(paths):
    d = os.path.join(TMP, "x")
    shutil.rmtree(d, ignore_errors=True)
    subprocess.run([R, "filedb", G, p, d], capture_output=True, text=True)
    x = os.path.join(d, "gamedata.data.xml")
    if not os.path.exists(x):
        stats["no_gamedata"] += 1; continue
    s = open(x, encoding="utf-8", errors="replace").read()
    stats["islands"] += 1
    found = 0
    for m in re.finditer(r"<guid>(\d+)</guid>(?:(?!<guid>).)*?<BezierPath>(.*?)</BezierPath>", s, re.S):
        found += 1
        g, body = m.group(1), m.group(2)
        guids[g] += 1
        for t in re.findall(r"<(\w+)[ />]", body):
            other_tags[t] += 1
        pts = re.findall(r"<p>([^<]*)</p>\s*<i>([^<]*)</i>\s*<o>([^<]*)</o>", body)
        npts[len(pts)] += 1
        P = [(V(a), V(b), V(c)) for a, b, c in pts]
        closed = '<Closed>' in body
        for k, (pp, ii, oo) in enumerate(P):
            prev = P[k - 1][0] if k > 0 else (P[-1][0] if closed and len(P) > 1 else None)
            nxt = P[k + 1][0] if k < len(P) - 1 else (P[0][0] if closed and len(P) > 1 else None)
            if prev is None and nxt is None:
                exp_i = exp_o = [0, 0, 0]
            elif prev is None:
                exp_i = [(a - b) / 6 for a, b in zip(pp, nxt)]; exp_o = [(b - a) / 6 for a, b in zip(pp, nxt)]
            elif nxt is None:
                exp_i = [(b - a) / 6 for a, b in zip(pp, prev)]; exp_o = [(a - b) / 6 for a, b in zip(pp, prev)]
            else:
                exp_i = exp_o = None  # interior rule clamps length; checked by direction only
            if exp_i is not None:
                ok = all(abs(a - b) <= 1e-4 + 1e-4 * abs(b) for a, b in zip(ii + oo, exp_i + exp_o))
            else:
                di = [a - b for a, b in zip(prev, nxt)]
                cr = [ii[1]*di[2]-ii[2]*di[1], ii[2]*di[0]-ii[0]*di[2], ii[0]*di[1]-ii[1]*di[0]]
                ni = sum(v*v for v in ii) ** .5; nd = sum(v*v for v in di) ** .5
                ok = ni == 0 or nd == 0 or (sum(v*v for v in cr) ** .5) <= 1e-3 * ni * nd
                ok = ok and all(abs(a + b) <= 1e-4 + 1e-4 * abs(a) for a, b in zip(ii, oo)) if False else ok
            if ok: tan_ok += 1
            else:
                tan_bad += 1
                if len(bad_examples) < 8: bad_examples.append((p.split('/')[-1], g, k, len(P), pp, ii, oo))
        mn = re.search(r"<Minimum>([^<]*)</Minimum>", body); mx = re.search(r"<Maximum>([^<]*)</Maximum>", body)
        if mn and mx and P:
            lo = [min(q[0][j] for q in P) for j in range(3)]; hi = [max(q[0][j] for q in P) for j in range(3)]
            a, b = V(mn.group(1)), V(mx.group(1))
            okxz = all(abs(a[j]-lo[j]) < 1e-3 and abs(b[j]-hi[j]) < 1e-3 for j in (0, 2))
            oky = abs(a[1]-lo[1]) < 1e-3 and abs(b[1]-hi[1]) < 1e-3
            mm_xz_ok += okxz; mm_xz_bad += not okxz; mm_y_ok += oky; mm_y_bad += not oky
    stats["paths"] += found
    if found: stats["islands_with_paths"] += 1
    shutil.rmtree(d, ignore_errors=True)
    print(f"{i+1}/{len(paths)} {p.split('/')[-1]} paths={found}", flush=True)
res = dict(stats=stats, owner_guids=guids.most_common(), point_counts=sorted(npts.items()),
           tags_inside=other_tags.most_common(), tangent_ok=tan_ok, tangent_bad=tan_bad,
           minmax_xz_ok=mm_xz_ok, minmax_xz_bad=mm_xz_bad, minmax_y_ok=mm_y_ok, minmax_y_bad=mm_y_bad,
           bad_examples=bad_examples)
json.dump(res, open(OUT, "w"), indent=1)
print(json.dumps({k: v for k, v in res.items() if k != 'owner_guids'}, indent=1)[:3000])
