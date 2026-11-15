import numpy as np, glob, os, json
from PIL import Image

SX, SY, OX, OY = 0.731904, 0.611856, 110.770, 138.106
MEDX, MEDY, RFACE = 279.17, 367.24, 153.6
ICON_DIR = r'C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-keybinds-notifications\data\ui\cheatnotifications\icons'


def bbox(a, level=0.5):
    px = a.max(axis=0); py = a.max(axis=1)
    def lo(p):
        i = int(np.argmax(p >= level))
        return i - 1 + (level - p[i - 1]) / (p[i] - p[i - 1])
    def hi(p):
        i = len(p) - 1 - int(np.argmax(p[::-1] >= level))
        return i + (p[i] - level) / (p[i] - p[i + 1])
    return lo(px), hi(px), lo(py), hi(py)


rows = []
for f in sorted(glob.glob(ICON_DIR + r'\*.png')):
    a = np.asarray(Image.open(f).getchannel('A'), np.float64) / 255.0
    x0, x1, y0, y1 = bbox(a)
    cx = 0.5 * (x0 + x1); cy = 0.5 * (y0 + y1)
    scx = OX + cx * SX; scy = OY + cy * SY
    rows.append(dict(name=os.path.basename(f), w=x1 - x0, h=y1 - y0, cx=cx, cy=cy,
                     scx=scx, scy=scy, dx=scx - MEDX, dy=scy - MEDY,
                     sizex=(x1 - x0) * SX, sizey=(y1 - y0) * SY))

print('%-14s %6s %6s %7s %7s %7s %7s %6s %6s %6s' % ('icon', 'cw', 'ch', 'cx', 'cy', 'scrX', 'scrY', 'dx', 'dy', 'scrW'))
for r in rows:
    print('%-14s %6.1f %6.1f %7.1f %7.1f %7.1f %7.1f %6.1f %6.1f %6.1f'
          % (r['name'], r['w'], r['h'], r['cx'], r['cy'], r['scx'], r['scy'], r['dx'], r['dy'], r['sizex']))
print()
print('medallion face centre screen (%.2f, %.2f)  canvas (%.2f, %.2f)' % (MEDX, MEDY, (MEDX - OX) / SX, (MEDY - OY) / SY))
print('canvas centre (256,256) -> screen (%.2f, %.2f)' % (OX + 256 * SX, OY + 256 * SY))
print('quad rect screen x %.2f..%.2f  y %.2f..%.2f' % (OX, OX + 512 * SX, OY, OY + 512 * SY))
print('stretch s_x/s_y = %.4f   inverse %.4f' % (SX / SY, SY / SX))
print('medallion face R screen %.1f  canvas-x %.1f canvas-y %.1f' % (RFACE, RFACE / SX, RFACE / SY))
print('max centred art height canvas %.1f -> screen %.1f' % (2 * ((MEDY - OY) / SY and min((MEDY - OY) / SY, 512 - (MEDY - OY) / SY)), 2 * min((MEDY - OY) / SY, 512 - (MEDY - OY) / SY) * SY))
json.dump(dict(affine=dict(sx=SX, sy=SY, ox=OX, oy=OY), medallion=dict(cx=MEDX, cy=MEDY, r_face=RFACE), icons=rows),
          open(r'C:\Users\vadim\AppData\Local\Temp\opencode\icons\mapping.json', 'w'), indent=1)
