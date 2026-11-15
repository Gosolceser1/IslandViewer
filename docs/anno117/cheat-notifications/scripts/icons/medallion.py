import numpy as np
from measure import load_shot

def bil(im, x, y):
    x0 = int(np.floor(x)); y0 = int(np.floor(y))
    fx = x - x0; fy = y - y0
    return (im[y0, x0] * (1 - fx) * (1 - fy) + im[y0, x0 + 1] * fx * (1 - fy)
            + im[y0 + 1, x0] * (1 - fx) * fy + im[y0 + 1, x0 + 1] * fx * fy)


def radial_edge(im, cx, cy, ang, r0=95, r1=180, dr=0.2, thresh=118.0, need=4):
    """First radius where luminance rises above thresh and stays there."""
    n = int((r1 - r0) / dr) + 1
    rs = r0 + dr * np.arange(n)
    ca, sa = np.cos(ang), np.sin(ang)
    lum = np.empty(n)
    for i, r in enumerate(rs):
        x = cx + r * ca; y = cy + r * sa
        if x < 1 or y < 1 or x > 3838 or y > 2158:
            lum[i] = 0; continue
        c = bil(im, x, y)
        lum[i] = c.mean()
    above = lum > thresh
    for i in range(n - need):
        if above[i:i + need].all():
            # subpixel: linear interp on the crossing before i
            a0, a1 = lum[i - 1] if i > 0 else thresh, lum[i]
            f = (thresh - a0) / (a1 - a0) if a1 != a0 else 0.0
            return rs[i - 1] + dr * f
    return None


def fit_circle(pts):
    x = pts[:, 0]; y = pts[:, 1]
    A = np.c_[2 * x, 2 * y, np.ones(len(x))]
    b = x * x + y * y
    sol, *_ = np.linalg.lstsq(A, b, rcond=None)
    cx, cy = sol[0], sol[1]
    R = np.sqrt(sol[2] + cx * cx + cy * cy)
    return cx, cy, R


def medallion(shot, cx0=283.0, cy0=371.0, nang=720, thresh=118.0, verbose=False):
    im = load_shot(shot)
    pts = []
    for k in range(nang):
        a = 2 * np.pi * k / nang
        r = radial_edge(im, cx0, cy0, a, thresh=thresh)
        if r is None:
            continue
        pts.append((cx0 + r * np.cos(a), cy0 + r * np.sin(a)))
    pts = np.array(pts)
    keep = np.ones(len(pts), bool)
    for it in range(6):
        cx, cy, R = fit_circle(pts[keep])
        d = np.abs(np.hypot(pts[:, 0] - cx, pts[:, 1] - cy) - R)
        s = 1.4826 * np.median(d[keep])
        keep = d < max(1.5, 3.5 * s)
    res = d[keep]
    return dict(cx=cx, cy=cy, R=R, n=int(keep.sum()), ntot=len(pts),
                rms=float(np.sqrt((res ** 2).mean())), p95=float(np.percentile(res, 95)))
