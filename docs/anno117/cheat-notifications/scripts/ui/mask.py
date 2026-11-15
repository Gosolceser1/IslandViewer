from PIL import Image
import numpy as np

d = r'C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\cn'
im = Image.open(d + r'\bg_mask_characternotification_portrait_280_0.png')
A = np.array(im)[:, :, 3]
H, W = A.shape
print('mask', W, 'x', H)

# unique alpha values
vals, cnts = np.unique(A, return_counts=True)
print('distinct alpha values:', len(vals), 'min', vals.min(), 'max', vals.max())
big = [(v, c) for v, c in zip(vals, cnts) if c > 2000]
print('dominant alphas:', big[:12])

# centre column / row profiles
cy, cx = H // 2, W // 2
print('centre column x=%d (alpha at y):' % cx)
prev = None
for y in range(0, H, 8):
    v = A[y, cx]
    if prev != v:
        print('   y=%4d  a=%3d' % (y, v))
    prev = v
print('centre row y=%d (alpha at x):' % cy)
prev = None
for x in range(0, W, 8):
    v = A[cy, x]
    if prev != v:
        print('   x=%4d  a=%3d' % (x, v))
    prev = v

# find the largest fully-opaque (a>=250) blob and its bbox
mask = A >= 250
ys, xs = np.nonzero(mask)
print('alpha>=250 bbox x %d..%d y %d..%d' % (xs.min(), xs.max(), ys.min(), ys.max()))
# per-row span of a>=250
print('rows: span of alpha>=250 (every 32 px)')
for y in range(0, H, 32):
    row = np.nonzero(mask[y])[0]
    if len(row):
        print('   y=%4d  x %4d..%4d  w=%4d' % (y, row.min(), row.max(), row.max() - row.min() + 1))
    else:
        print('   y=%4d  (none)' % y)
# half-transparent plateau
mask2 = (A > 100) & (A < 160)
ys2, xs2 = np.nonzero(mask2)
if len(xs2):
    print('alpha in 100..160 bbox x %d..%d y %d..%d count=%d' % (xs2.min(), xs2.max(), ys2.min(), ys2.max(), len(xs2)))
