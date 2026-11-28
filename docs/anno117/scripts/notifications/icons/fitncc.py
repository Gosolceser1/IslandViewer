import numpy as np, cv2
from fitimg import *


def ncc_cost(th, names=None, amin=0.9):
    if names is None:
        names = list(SHOTS)
    tot = 0.0; cnt = 0
    for n in names:
        obs, pred, a, w, r, _ = residual_terms(n, th)
        ww = a >= amin
        if ww.sum() < 200:
            return 1e9
        g1 = obs[ww].mean(axis=1); g2 = pred[ww].mean(axis=1)
        g1 = g1 - g1.mean(); g2 = g2 - g2.mean()
        d = np.sqrt((g1 * g1).sum() * (g2 * g2).sum())
        if d == 0:
            tot += 1.0
        else:
            tot += (1.0 - (g1 * g2).sum() / d)
        cnt += 1
    return tot / cnt


def fit_ncc(th0, names=None, steps=(0.006, 0.005, 1.0, 1.0), rounds=3, iters=300):
    th = np.array(th0, float)
    for r in range(rounds):
        st = [steps[i] / (2 ** r) for i in range(4)]
        th, v = nelder_mead(lambda t: ncc_cost(t, names), th, st, iters=iters)
    return th, v
