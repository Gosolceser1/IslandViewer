# Per owner GUID: how many curves carry each point tag (d, w, u0), with value ranges. Anno 117 islands given.
import subprocess, os, re, sys, shutil, collections
G = os.environ.get("ANNO_GAME_DIR", r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana")
R = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\projects\RdaConsole\bin\Release\net10.0\RdaConsole.exe"
TMP = sys.argv[1]; pats = sys.argv[2:]
lst = subprocess.run([R, "find", G, "*.a7m"], capture_output=True, text=True).stdout.splitlines()
paths = [l.split("|", 1)[1].strip() for l in lst if "|" in l]
paths = [p for p in paths if any(k in p for k in pats)]
cur = collections.defaultdict(collections.Counter); vals = collections.defaultdict(list)
for p in paths:
    d = os.path.join(TMP, "x"); shutil.rmtree(d, ignore_errors=True)
    subprocess.run([R, "filedb", G, p, d], capture_output=True, text=True)
    x = os.path.join(d, "gamedata.data.xml")
    if not os.path.exists(x): continue
    s = open(x, encoding="utf-8", errors="replace").read()
    for m in re.finditer(r"<guid>(\d+)</guid>(?:(?!<guid>).)*?<BezierPath>(.*?)</BezierPath>", s, re.S):
        g, body = m.group(1), m.group(2)
        cur[g]['curves'] += 1
        for t in ('d', 'w', 'u0', 'i'):
            v = re.findall(r"<%s>([^<]*)</%s>" % (t, t), body)
            if v:
                cur[g][t] += 1
                if len(vals[(g, t)]) < 400: vals[(g, t)] += v
    shutil.rmtree(d, ignore_errors=True)
    print("done", p.split('/')[-1], flush=True)
for g, c in sorted(cur.items(), key=lambda kv: -kv[1]['curves']):
    print(g, dict(c))
    for t in ('d', 'w', 'u0'):
        v = vals.get((g, t))
        if v:
            fl = [list(map(float, x.split())) for x in v]
            dims = len(fl[0]); lo = [min(q[k] for q in fl) for k in range(dims)]; hi = [max(q[k] for q in fl) for k in range(dims)]
            extra = ''
            if t == 'd':
                extra = ' |d| range %.4f..%.4f' % (min(sum(a*a for a in q)**.5 for q in fl), max(sum(a*a for a in q)**.5 for q in fl))
            print(f"   {t}: n={len(v)} min={lo} max={hi}{extra} e.g. {v[:3]}")
