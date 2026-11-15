from PIL import Image
import numpy as np

d = r'C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\cn'
out = r'C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\alpha'
import os
os.makedirs(out, exist_ok=True)

for f in ['bg_mask_characternotification_portrait_280_0.png',
          'deco_characternotification_outercircle_176_0.png',
          'deco_characternotification_innercircle_160_0.png',
          'deco_characternotification_circlemosaic_156_0.png']:
    im = Image.open(d + '\\' + f)
    a = np.array(im)
    A = a[:, :, 3]
    # composite over magenta so transparency is obvious
    rgb = a[:, :, :3].astype(np.float32) / 255.0
    al = A.astype(np.float32) / 255.0
    bg = np.array([1.0, 0.0, 1.0], dtype=np.float32)
    comp = rgb * al[..., None] + bg * (1 - al[..., None])
    img = Image.fromarray((comp * 255).astype(np.uint8))
    img.thumbnail((512, 512))
    name = f.replace('.png', '_comp.png')
    img.save(os.path.join(out, name))
    print(name, img.size)
