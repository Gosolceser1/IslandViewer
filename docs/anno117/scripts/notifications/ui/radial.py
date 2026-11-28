from PIL import Image
import numpy as np

d = r'C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\cn'

def radial(name, thr=16):
    im = Image.open(d + '\\' + name)
    A = np.array(im)[:, :, 3].astype(np.float64)
    H, W = A.shape
    cx, cy = (W - 1) / 2.0, (H - 1) / 2.0
    yy, xx = np.mgrid[0:H, 0:W]
    r = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    rb = np.clip(r.astype(np.int32), 0, 5000)
    tot = np.bincount(rb.ravel(), weights=A.ravel(), minlength=rb.max() + 1)
    cnt = np.bincount(rb.ravel(), minlength=rb.max() + 1)
    prof = tot / np.maximum(cnt, 1)
    ok = np.nonzero(prof > thr)[0]
    print('== %s  %dx%d  (centre %.1f,%.1f)' % (name, W, H, cx, cy))
    if len(ok):
        print('   alpha>%d from r=%d to r=%d  (fraction of half-size: %.4f .. %.4f)'
              % (thr, ok.min(), ok.max(), ok.min() / (W / 2.0), ok.max() / (W / 2.0)))
        # where the profile peaks
        k = int(np.argmax(prof))
        print('   peak alpha %.1f at r=%d (%.4f of half)' % (prof[k], k, k / (W / 2.0)))
    for i in range(0, min(len(prof), int(W / 2) + 4), max(1, int(W / 80))):
        print('      r=%4d (%.4f) a=%6.2f' % (i, i / (W / 2.0), prof[i]))

radial('bg_mask_characternotification_portrait_280_0.png', 200)
radial('deco_characternotification_circlemosaic_156_0.png', 20)
radial('deco_characternotification_innercircle_160_0.png', 12)
radial('deco_characternotification_outercircle_176_0.png', 4)
