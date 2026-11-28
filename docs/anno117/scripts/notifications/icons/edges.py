import numpy as np
from PIL import Image

def grad_subpix(prof):
    """prof: 1-D float array of a monotone step. Returns subpixel edge position
    (in index units, relative to array origin) from the centroid of |gradient|
    and parabolic refinement of the max."""
    g = np.abs(np.diff(prof))
    return g

def edge_by_centroid(prof):
    g = np.abs(np.diff(prof))
    # use only the dominant contiguous region
    k = int(np.argmax(g))
    lo = max(0, k - 3); hi = min(len(g), k + 4)
    idx = np.arange(lo, hi) + 0.5
    w = g[lo:hi]
    return float((idx * w).sum() / w.sum())

def edge_by_parabola(prof):
    g = np.abs(np.diff(prof))
    k = int(np.argmax(g))
    if k == 0 or k == len(g) - 1:
        return float(k) + 0.5
    y0, y1, y2 = g[k - 1], g[k], g[k + 1]
    d = (y0 - y2) / (2 * (y0 - 2 * y1 + y2)) if (y0 - 2 * y1 + y2) != 0 else 0.0
    return float(k) + 0.5 + 0.5 * d

def edge_erf(prof, p0, p1):
    """Fit a single error-function step to prof[p0:p1] by least squares on the
    cumulative-sum formulation: model = a + b*Phi((x-mu)/sigma).
    Returns (mu, sigma, a, b)."""
    from math import erf, sqrt
    seg = prof[p0:p1].astype(np.float64)
    n = len(seg)
    # cumulative of the derivative gives the step; estimate mu as centroid of derivative
    return None
