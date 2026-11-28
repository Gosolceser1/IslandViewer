import sys
from PIL import Image

path = sys.argv[1]
im = Image.open(path).convert("RGB")
w, h = im.size
px = im.load()
# Look only at the island region: pixels whose max channel > 4 anywhere, and report
# per-channel statistics over all pixels and over the brightest ones.
sums = [0, 0, 0]
maxes = [0, 0, 0]
hot = 0
for y in range(h):
    for x in range(w):
        r, g, b = px[x, y]
        for i, v in enumerate((r, g, b)):
            sums[i] += v
            if v > maxes[i]:
                maxes[i] = v
        if max(r, g, b) > 8:
            hot += 1
print(f"{path}: {w}x{h} mean rgb ({sums[0]/(w*h):.2f}, {sums[1]/(w*h):.2f}, {sums[2]/(w*h):.2f}) max ({maxes[0]}, {maxes[1]}, {maxes[2]}) pixels>8 {hot}")
