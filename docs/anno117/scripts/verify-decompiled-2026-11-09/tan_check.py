# End-point tangent rule with the curve's own TangentScale (default 1/6 when the tag is absent).
import subprocess, os, re, sys, shutil, collections
G = os.environ["ANNO_GAME_DIR"]
R = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\projects\RdaConsole\bin\Release\net10.0\RdaConsole.exe"
TMP = sys.argv[1]; pats = sys.argv[2:]
lst = subprocess.run([R, "find", G, "*.a7m"], capture_output=True, text=True).stdout.splitlines()
paths = [l.split("|", 1)[1].strip() for l in lst if "|" in l and any(k in l for k in pats)]
V = lambda s: [float(x) for x in s.split()]
st = collections.Counter(); scales = collections.Counter()
for p in paths:
    d = os.path.join(TMP, "x"); shutil.rmtree(d, ignore_errors=True)
    subprocess.run([R, "filedb", G, p, d], capture_output=True, text=True)
    x = os.path.join(d, "gamedata.data.xml")
    if not os.path.exists(x): continue
    s = open(x, encoding="utf-8", errors="replace").read()
    for m in re.finditer(r"<BezierPath>(.*?)</BezierPath>", s, re.S):
        body = m.group(1)
        ts = re.search(r"<TangentScale>([^<]*)</TangentScale>", body)
        def fval(t):
            t = t.strip()
            if re.fullmatch(r"[0-9A-Fa-f]{8}", t):  # FileDB raw bytes, little-endian float
                import struct
                return struct.unpack('<f', bytes.fromhex(t))[0]
            return float(t)
        sc = fval(ts.group(1)) if ts else 1 / 6
        scales[round(sc, 6)] += 1
        P = [(V(a), V(b), V(c)) for a, b, c in re.findall(r"<p>([^<]*)</p>\s*<i>([^<]*)</i>\s*<o>([^<]*)</o>", body)]
        closed = '<Closed>' in body
        if len(P) < 2 or closed: continue
        for k, nb in ((0, 1), (len(P) - 1, len(P) - 2)):
            pp, ii, oo = P[k]; q = P[nb][0]
            exp_i = [(a - b) * sc for a, b in zip(pp, q)] if k == 0 else [(b - a) * sc for a, b in zip(pp, q)]
            ok = all(abs(a - b) <= 1e-3 + 1e-3 * abs(b) for a, b in zip(ii, exp_i)) and all(abs(a + b) <= 1e-3 + 1e-3 * abs(a) for a, b in zip(ii, oo))
            st['ok' if ok else 'bad'] += 1
            st[('ok' if ok else 'bad') + ('_custom' if ts else '_default')] += 1
    shutil.rmtree(d, ignore_errors=True)
print(dict(st)); print('TangentScale values:', scales.most_common(12))
