import os
from PIL import Image, ImageDraw

W = r"C:\Users\vadim\AppData\Local\Temp\opencode\icons"
OUT = r"C:\Users\vadim\AppData\Local\Temp\opencode\icons\sheet.png"

items = [
    ("coins", "coins"), ("goods", "goods"), ("workforce", "workforce"), ("build", "build"),
    ("upgrade", "upgrade"), ("fertility", "fertility"), ("ship", "ship"), ("monument", "monument"),
    ("research", "research"), ("researchall", "researchall"), ("items", "items"), ("takeover", "takeover"),
    ("emperor", "emperor"), ("diplomacy", "diplomacy"), ("warning", "warning"),
    ("coin3d", "candidate: coin"), ("moneybag", "candidate: moneybag"), ("fame3d", "fame (laurel)"),
]

CELL = 220
COLS = 6
ROWS = (len(items) + COLS - 1) // COLS
sheet = Image.new("RGB", (CELL * COLS, CELL * ROWS), (28, 30, 34))
d = ImageDraw.Draw(sheet)

for i, (key, label) in enumerate(items):
    x = (i % COLS) * CELL
    y = (i // COLS) * CELL
    d.ellipse([x + 8, y + 8, x + CELL - 8, y + CELL - 8], fill=(16, 18, 22), outline=(180, 150, 90), width=2)
    p = os.path.join(W, key + ".png")
    if os.path.exists(p):
        im = Image.open(p).convert("RGBA")
        bbox = im.getchannel("A").getbbox()
        if bbox:
            im = im.crop(bbox)
        s = (CELL - 40) / max(im.size)
        im = im.resize((max(1, round(im.width * s)), max(1, round(im.height * s))), Image.LANCZOS)
        sheet.paste(im, (x + (CELL - im.width) // 2, y + (CELL - im.height) // 2), im)
    d.text((x + 10, y + CELL - 18), label, fill=(230, 230, 230))

sheet.save(OUT)
print(OUT, sheet.size)
