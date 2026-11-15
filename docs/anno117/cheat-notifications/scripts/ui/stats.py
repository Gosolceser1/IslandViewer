from PIL import Image
import numpy as np
import os

d = r'C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\cn'
for f in sorted(os.listdir(d)):
    if not f.endswith('.png'):
        continue
    im = Image.open(os.path.join(d, f))
    a = np.array(im)
    print('==', f, im.size, im.mode, a.shape)
    if a.ndim == 3:
        for i, ch in enumerate('RGBA'[:a.shape[2]]):
            c = a[:, :, i]
            print('   %s min=%d max=%d mean=%.2f' % (ch, c.min(), c.max(), c.mean()))
    else:
        print('   gray min=%d max=%d mean=%.2f' % (a.min(), a.max(), a.mean()))
