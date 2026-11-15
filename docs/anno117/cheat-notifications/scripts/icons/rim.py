import numpy as np
from measure import load_shot


def ring_mask(im):
    R, G, B = im[:, :, 0], im[:, :, 1], im[:, :, 2]
    lum = im.mean(axis=2)
    return ((R - B) > -8) & (lum > 95)


def ransac_circle(pts, tol=1.3, iters=6000, rmin=140, rmax=180, seed=0):
    rng = np.random.default_rng(seed)
    n = len(pts)
    best = None; bestin = -1
    for _ in range(iters):
        i, j, k = rng.integers(0, n, 3)
        p1, p2, p3 = pts[i], pts[j], pts[k]
        a = p2 - p1; b = p3 - p1
        d = 2 * (a[0] * b[1] - a[1] * b[0])
        if abs(d) < 1e-6:
            continue
        la = (a ** 2).sum(); lb = (b ** 2).sum()
        ux = (b[1] * la - a[1] * lb) / d
        uy = (a[0] * lb - b[0] * la) / d
        c = p1 + np.array([ux, uy])
        R = np.hypot(*(p1 - c))
        if not (rmin < R < rmax):
            continue
        d2 = np.abs(np.hypot(pts[:, 0] - c[0], pts[:, 1] - c[1]) - R)
        inl = int((d2 < tol).sum())
        if inl > bestin:
            bestin = inl; best = (c[0], c[1], R)
    # least-squares refinement on inliers
    c = np.array(best[:2]); R = best[2]
    for _ in range(6):
        d2 = np.abs(np.hypot(pts[:, 0] - c[0], pts[:, 1] - c[1]) - R)
        sel = d2 < tol
        x = pts[sel, 0]; y = pts[sel, 1]
        A = np.c_[2 * x, 2 * y, np.ones(len(x))]
        bb = x * x + y * y
        sol, *_ = np.linalg.lstsq(A, bb, rcond=None)
        c = np.array([sol[0], sol[1]])
        R = np.sqrt(sol[2] + c @ c)
    d2 = np.abs(np.hypot(pts[:, 0] - c[0], pts[:, 1] - c[1]) - R)
    return c[0], c[1], R, int((d2 < tol).sum()), float(np.sqrt((d2[d2 < tol] ** 2).mean()))
