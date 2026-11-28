from PIL import Image
import numpy as np

d = r'C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\cn'


def analyse(name, thr=8):
    im = Image.open(d + '\\' + name)
    a = np.array(im)
    A = a[:, :, 3]
    ys, xs = np.nonzero(A > thr)
    if len(xs) == 0:
        print(name, 'fully transparent');
        return
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    print('== %s  size=%s' % (name, im.size))
    print('   alpha>%d bbox: x %d..%d (w=%d)  y %d..%d (h=%d)  centre=(%.1f,%.1f)'
          % (thr, x0, x1, x1 - x0 + 1, y0, y1, y1 - y0 + 1, (x0 + x1) / 2, (y0 + y1) / 2))
    # radial: max alpha per radius from bbox centre
    cx, cy = (x0 + x1) / 2.0, (y0 + y1) / 2.0
    yy, xx = np.mgrid[0:A.shape[0], 0:A.shape[1]]
    r = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    rb = r.astype(np.int32)
    prof = np.zeros(rb.max() + 1)
    cnt = np.zeros(rb.max() + 1)
    np.add.at(prof, rb.ravel(), A.ravel().astype(np.float64))
    np.add.at(cnt, rb.ravel(), 1)
    prof = prof / np.maximum(cnt, 1)
    print('   radial alpha profile (every ~4%% of half-size):')
    half = (x1 - x0) / 2.0
    step = max(1, int(half / 25))
    for i in range(0, len(prof), step):
        print('      r=%4d (%.3f of half) alpha=%6.1f' % (i, i / half if half else 0, prof[i]))


analyse('bg_mask_characternotification_portrait_280_0.png')
analyse('deco_characternotification_outercircle_176_0.png')
analyse('deco_characternotification_innercircle_160_0.png')
analyse('deco_characternotification_circlemosaic_156_0.png')
analyse('deco_characternotification_border_16x132_0.png')
analyse('bg_characternotification_16x132_9s_0.png')
