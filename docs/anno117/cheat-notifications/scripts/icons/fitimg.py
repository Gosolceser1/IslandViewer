import numpy as np, cv2
from measure import load_shot, load_alpha, ICON_DIR, SHOT_DIR
from PIL import Image

SHOTS = {
    'goods':     '16-29-13',
    'fertility': '16-28-42',
    'ship':      '16-28-11',
    'diplomacy': '15-59-26',
}

def load_src(name):
    im = Image.open(ICON_DIR + '\\' + name + '.png').convert('RGBA')
    return np.asarray(im, np.float64)   # H,W,4  0..255

_cache = {}

def get(name):
    if name not in _cache:
        _cache[name] = dict(obs=load_shot(SHOTS[name]), src=load_src(name))
    return _cache[name]


def prep(name, th):
    """Return screen crop bounds and remap grid for a given affine."""
    d = get(name)
    src = d['src']; a = src[:, :, 3] / 255.0
    ys, xs = np.nonzero(a > 0.5)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    sx, sy, ox, oy = th
    m = 12
    X0 = int(np.floor(ox + (x0 - m) * sx)); X1 = int(np.ceil(ox + (x1 + m) * sx)) + 1
    Y0 = int(np.floor(oy + (y0 - m) * sy)); Y1 = int(np.ceil(oy + (y1 + m) * sy)) + 1
    X0 = max(X0, 0); Y0 = max(Y0, 0)
    X1 = min(X1, 3840); Y1 = min(Y1, 2160)
    X, Y = np.meshgrid(np.arange(X0, X1, dtype=np.float32), np.arange(Y0, Y1, dtype=np.float32))
    return (X0, X1, Y0, Y1), X, Y


def residual_terms(name, th, sub=1):
    (X0, X1, Y0, Y1), X, Y = prep(name, th)
    d = get(name)
    sx, sy, ox, oy = th
    mx = ((X - ox) / sx).astype(np.float32)
    my = ((Y - oy) / sy).astype(np.float32)
    if sub > 1:
        pass
    src = d['src'].astype(np.float32)
    s = cv2.remap(src, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    obs = d['obs'][Y0:Y1, X0:X1].astype(np.float32)
    a = s[:, :, 3] / 255.0
    w = (a >= 0.98)
    r = (obs - s[:, :, :3])
    return obs, s[:, :, :3], a, w, r, (X0, Y0)


def cost(th):
    tot = 0.0; n = 0
    for name in SHOTS:
        obs, pred, a, w, r, _ = residual_terms(name, th)
        if w.sum() == 0:
            return 1e9
        e = np.sqrt((r[w] ** 2).sum(axis=1))
        # huber
        k = 12.0
        tot += float(np.where(e < k, e * e, 2 * k * e - k * k).sum())
        n += int(w.sum())
    return tot / n


def nelder_mead(f, x0, steps, iters=400, tol=1e-10):
    n = len(x0)
    pts = [np.array(x0, float)]
    for i in range(n):
        p = np.array(x0, float); p[i] += steps[i]; pts.append(p)
    vals = [f(p) for p in pts]
    for it in range(iters):
        order = np.argsort(vals)
        pts = [pts[i] for i in order]; vals = [vals[i] for i in order]
        if abs(vals[-1] - vals[0]) < tol:
            break
        cen = np.mean(pts[:-1], axis=0)
        xr = cen + (cen - pts[-1]); fr = f(xr)
        if fr < vals[0]:
            xe = cen + 2 * (cen - pts[-1]); fe = f(xe)
            if fe < fr: pts[-1], vals[-1] = xe, fe
            else: pts[-1], vals[-1] = xr, fr
        elif fr < vals[-2]:
            pts[-1], vals[-1] = xr, fr
        else:
            xc = cen + 0.5 * (pts[-1] - cen); fc = f(xc)
            if fc < vals[-1]: pts[-1], vals[-1] = xc, fc
            else:
                for i in range(1, n + 1):
                    pts[i] = pts[0] + 0.5 * (pts[i] - pts[0])
                    vals[i] = f(pts[i])
    order = np.argsort(vals)
    return pts[order[0]], vals[order[0]]
