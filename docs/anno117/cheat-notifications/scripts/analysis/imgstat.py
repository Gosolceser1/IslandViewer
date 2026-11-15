import sys, hashlib
from PIL import Image

for path in sys.argv[1:]:
    im = Image.open(path).convert("RGB")
    w, h = im.size
    px = im.load()
    hist = {}
    total = w * h
    lum_sum = 0
    lum_max = 0
    nonblack = 0
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            lum = (r * 299 + g * 587 + b * 114) // 1000
            hist[lum] = hist.get(lum, 0) + 1
            lum_sum += lum
            if lum > lum_max:
                lum_max = lum
            if lum > 2:
                nonblack += 1
    md5 = hashlib.md5(open(path, "rb").read()).hexdigest()
    print(f"{path}")
    print(f"  size {w}x{h}  mean luma {lum_sum/total:.3f}  max luma {lum_max}  pixels with luma>2: {nonblack}/{total} ({100.0*nonblack/total:.1f}%)")
    print(f"  distinct luma values: {len(hist)}  top: {sorted(hist.items(), key=lambda kv: -kv[1])[:8]}")
    print(f"  md5 {md5}")
