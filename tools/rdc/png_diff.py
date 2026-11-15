"""Numeric diff of two PNG frames: how different, and where (as a coarse grid).

  python tools/rdc/png_diff.py a.png b.png [gridX] [gridY]
"""
import sys
import numpy as np
from PIL import Image

a = np.asarray(Image.open(sys.argv[1]).convert("RGB")).astype(int)
b = np.asarray(Image.open(sys.argv[2]).convert("RGB")).astype(int)
if a.shape != b.shape:
    print("size differs:", a.shape, b.shape)
    sys.exit(1)
d = np.abs(a - b)
per = d.max(axis=2)
print("size", a.shape[1], "x", a.shape[0])
print("mean |dRGB| %.3f  max %d  pixels>4 %d (%.2f%%)"
      % (d.mean(), d.max(), int((per > 4).sum()), 100.0 * (per > 4).sum() / per.size))
gx = int(sys.argv[3]) if len(sys.argv) > 3 else 12
gy = int(sys.argv[4]) if len(sys.argv) > 4 else 8
h, w = per.shape
print("changed fraction by cell (x=col, y=row):")
for j in range(gy):
    row = []
    for i in range(gx):
        cell = per[j * h // gy:(j + 1) * h // gy, i * w // gx:(i + 1) * w // gx]
        row.append("%4.1f" % (100.0 * (cell > 4).sum() / cell.size))
    print("  " + " ".join(row))
