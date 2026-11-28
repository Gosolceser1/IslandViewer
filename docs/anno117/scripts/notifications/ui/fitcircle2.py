from PIL import Image
import numpy as np

d = r'C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\cn'
A = np.array(Image.open(d + r'\bg_mask_characternotification_portrait_280_0.png'))[:, :, 3].astype(np.float64)
H, W = A.shape

def edges(y):
    row = A[y]
    idx = np.nonzero((row[:-1] < 127.5) & (row[1:] >= 127.5))[0]
    if len(idx) == 0:
        return None
    i = idx[0]
    a0, a1 = row[i], row[i + 1]
    xl = i + (127.5 - a0) / (a1 - a0)
    idx = np.nonzero((row[:-1] >= 127.5) & (row[1:] < 127.5))[0]
    if len(idx) == 0:
        return None
    i = idx[-1]
    a0, a1 = row[i], row[i + 1]
    xr = i + (a0 - 127.5) / (a0 - a1)
    return xl, xr

pts = []
for y in range(880, 1140):
    e = edges(y)
    if e is None:
        continue
    xl, xr = e
    pts.append((xl, y))
    pts.append((xr, y))
pts = np.array(pts)
x, y = pts[:, 0], pts[:, 1]
M = np.stack([x, y, np.ones_like(x)], axis=1)
b = -(x * x + y * y)
sol, *_ = np.linalg.lstsq(M, b, rcond=None)
D, E, F = sol
cx, cy = -D / 2, -E / 2
r = np.sqrt(cx * cx + cy * cy - F)
res = np.hypot(x - cx, y - cy) - r
print('n=%d  centre (%.2f, %.2f)  r=%.2f  dia=%.2f  residual rms=%.2f'
      % (len(pts), cx, cy, r, 2 * r, np.sqrt((res ** 2).mean())))
k = 280.0 / W
print('units: centre (%.2f, %.2f)  r=%.2f  dia=%.2f  bottom=%.2f'
      % (cx * k, cy * k, r * k, 2 * r * k, (cy + r) * k))
print('as fraction of texture: cx=%.4f cy=%.4f  dia=%.4f' % (cx / W, cy / H, 2 * r / W))
print('ratio to circlemosaic_156 design dia (156): %.3f' % (2 * r * k / 156.0))
