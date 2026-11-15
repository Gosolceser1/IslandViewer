import numpy as np, cv2
from PIL import Image
from fitimg import get, SHOTS

TH = (0.731904, 0.611856, 110.77, 138.106)


def overlay(name, th=TH, path=None):
    d = get(name)
    src = d['src'].astype(np.float32)
    obs = d['obs'].astype(np.float32)
    sx, sy, ox, oy = th
    a = src[:, :, 3] / 255.0
    ys, xs = np.nonzero(a > 0.02)
    X0 = int(ox + xs.min() * sx) - 6; X1 = int(ox + xs.max() * sx) + 7
    Y0 = int(oy + ys.min() * sy) - 6; Y1 = int(oy + ys.max() * sy) + 7
    X, Y = np.meshgrid(np.arange(X0, X1, dtype=np.float32), np.arange(Y0, Y1, dtype=np.float32))
    mx = ((X - ox) / sx).astype(np.float32); my = ((Y - oy) / sy).astype(np.float32)
    s = cv2.remap(src, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
    al = (s[:, :, 3:4] / 255.0)
    pred = s[:, :, :3] * al + obs[Y0:Y1, X0:X1] * (1 - al)
    o = obs[Y0:Y1, X0:X1]
    diff = np.abs(o - pred).mean(axis=2)
    img = np.concatenate([o, pred, np.repeat(np.clip(diff[..., None] * 3, 0, 255), 3, axis=2)], axis=1)
    out = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))
    out.save(path or ('overlay-' + name + '.png'))
    m = al[:, :, 0] > 0.97
    e = np.sqrt(((o - pred) ** 2).sum(axis=2))[m]
    return dict(n=int(m.sum()), mean=float(e.mean()), med=float(np.median(e)),
                p95=float(np.percentile(e, 95)), box=(X0, Y0, X1, Y1))
