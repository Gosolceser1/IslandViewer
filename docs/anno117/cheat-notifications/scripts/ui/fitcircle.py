from PIL import Image
import numpy as np

d = r'C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\cn'
A = np.array(Image.open(d + r'\bg_mask_characternotification_portrait_280_0.png'))[:, :, 3].astype(np.float64)
H, W = A.shape

# For rows in the lower half, find the left/right edge of the fully-opaque region.
pts = []
for y in range(820, H):
    row = np.nonzero(A[y] >= 250)[0]
    if len(row) < 4:
        continue
    pts.append((row.min(), y))
    pts.append((row.max(), y))
pts = np.array(pts, dtype=np.float64)
print('edge points', len(pts))

# algebraic circle fit: x^2+y^2 + D x + E y + F = 0
x = pts[:, 0]
y = pts[:, 1]
M = np.stack([x, y, np.ones_like(x)], axis=1)
b = -(x * x + y * y)
sol, *_ = np.linalg.lstsq(M, b, rcond=None)
D, E, F = sol
cx, cy = -D / 2, -E / 2
r = np.sqrt(cx * cx + cy * cy - F)
print('circle centre (%.2f, %.2f)  radius %.2f  diameter %.2f' % (cx, cy, r, 2 * r))
print('as fraction of texture (1152): centre (%.4f, %.4f) r %.4f  dia %.4f'
      % (cx / W, cy / H, r / W, 2 * r / W))

UNITS = 280.0            # design units attributed to this texture
k = UNITS / W            # design units per texel
print('\nif the canvas is %g design units wide (%g units/texel):' % (UNITS, k))
print('  face circle  centre (%.2f, %.2f) units   radius %.2f   diameter %.2f'
      % (cx * k, cy * k, r * k, 2 * r * k))
print('  circle bottom edge y = %.2f units (canvas height %g)'
      % ((cy + r) * k, UNITS))

# top of the straight band
for yy in range(H - 1, -1, -1):
    row = np.nonzero(A[yy] >= 250)[0]
    w = (row.max() - row.min() + 1) if len(row) else 0
    if w < W - 8:
        print('  last full-width row y=%d (%.2f units)' % (yy, yy * k))
        break
