"""Subpixel edge / bbox measurement helpers (numpy only)."""
import numpy as np
from PIL import Image

ICON_DIR = r'C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-keybinds-notifications\data\ui\cheatnotifications\icons'
SHOT_DIR = r'C:\Users\vadim\OneDrive\Documents\Anno 117 - Pax Romana\screenshot'
TMP = r'C:\Users\vadim\AppData\Local\Temp\opencode\icons'


def load_shot(name):
    return np.asarray(Image.open(SHOT_DIR + '\\screenshot_2026-11-14-' + name + '.jpg').convert('RGB'), np.float64)


def load_alpha(name):
    return np.asarray(Image.open(ICON_DIR + '\\' + name + '.png').getchannel('A'), np.float64) / 255.0


def crossing_between(profile, origin, guess, half, level):
    """Subpixel position of a level crossing of a monotone step profile.
    profile: 1-D array, profile[i] is at absolute coordinate origin+i.
    guess: absolute coordinate near the edge.  half: search half-width (px).
    Level: use the local min/max midway if level is None."""
    k0 = int(round(guess - origin)) - half
    k1 = int(round(guess - origin)) + half
    k0 = max(k0, 0); k1 = min(k1, len(profile) - 1)
    seg = profile[k0:k1 + 1]
    lo, hi = seg.min(), seg.max()
    if level is None:
        level = 0.5 * (lo + hi)
    if hi - lo < 8:
        return None
    s = seg - level
    for i in range(len(s) - 1):
        if s[i] * s[i + 1] < 0:
            f = s[i] / (s[i] - s[i + 1])
            return origin + k0 + i + f
    return None


def grad_edge(profile, origin, guess, half):
    """Edge position from the centroid of |gradient| in a window (robust for a
    symmetric step) and from a parabolic fit to the gradient peak."""
    k = int(round(guess - origin))
    lo, hi = k - half, k + half + 1
    lo = max(lo, 0); hi = min(hi, len(profile) - 1)
    g = np.abs(np.diff(profile))
    w = g[lo:hi]
    idx = np.arange(lo, hi) + 0.5 + origin
    cen = (idx * w).sum() / w.sum()
    kk = int(np.argmax(w)) + lo
    if 0 < kk < len(g) - 1:
        y0, y1, y2 = g[kk - 1], g[kk], g[kk + 1]
        den = (y0 - 2 * y1 + y2)
        d = (y0 - y2) / (2 * den) if den != 0 else 0.0
        par = kk + 0.5 + 0.5 * d + origin
    else:
        par = cen
    return cen, par


def alpha_bbox(a, level=0.5):
    """Subpixel bbox of an alpha mask, using column/row mean profiles so that
    diagonal edges do not bias the result (only valid for a shape whose
    extremes are flat-ish).  Returns (x0, x1, y0, y1) edge coordinates."""
    m = a > level
    cols = m.sum(axis=0)   # not subpixel; corrected below
    # For a hard 0/1 raster, edge = first index where a>=level minus 0.5 + subpixel frac
    res = {}
    for axis, name in ((1, 'x'), (0, 'y')):
        prof = a.max(axis=axis) if axis == 1 else a.max(axis=axis)
        nz = np.nonzero(prof >= level)[0]
        res[name + '0'] = nz.min() - 0.5 + (level - prof[nz.min() - 1]) / (prof[nz.min()] - prof[nz.min() - 1]) if nz.min() > 0 else float(nz.min())
        i1 = nz.max()
        res[name + '1'] = i1 + 0.5 - (level - prof[i1]) / (prof[i1 + 1] - prof[i1]) if i1 < len(prof) - 1 else float(i1) + 0.5
    return res
