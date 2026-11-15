"""Region statistics of a PNG: mean/min/max per channel over a rectangle.

  python tools/rdc/png_region.py image.png x0 y0 x1 y1
"""
import sys
import numpy as np
from PIL import Image

image = np.asarray(Image.open(sys.argv[1]).convert("RGB")).astype(int)
x0, y0, x1, y1 = (int(v) for v in sys.argv[2:6])
region = image[y0:y1, x0:x1]
print("region", region.shape[1], "x", region.shape[0])
for index, name in enumerate("RGB"):
    channel = region[:, :, index]
    print("%s  min %3d  mean %6.2f  max %3d  p95 %3d" % (
        name, channel.min(), channel.mean(), channel.max(), int(np.percentile(channel, 95))))
