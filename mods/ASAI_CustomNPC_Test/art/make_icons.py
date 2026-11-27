"""Generate the Nightmare rival's icons and DDS pages.

Two different images:

* the **face icon** (256/128/64/32) is the shipped Pyrophorian campaign portrait
  `campaign_portrait_pyrophorianleader_0.dds`, read from the game and recoloured
  green -> crimson, so the card shows a masked face that no AI rival uses;
* the **company logo** (512/256/128/64 large, 128/64/32/16 small) is the AS
  medallion in the same crimson/bone palette.

The game streams UI textures as separate resolution pages: an asset names
``.../name.png`` and the engine reads ``name_0.dds`` (base size), ``_1`` (half),
and so on, every page BC7_UNORM with a full mip chain.  Sizes and format were
taken from the shipped pages (DXGI 98; 87,556 / 22,020 / 5,636 / 1,540 bytes for
256/128/64/32).

Run:  python art/make_icons.py ["<game folder>"]
"""
from __future__ import annotations

import math
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
MOD = HERE.parent
SOURCE = HERE / "source"
TEXCONV = Path(r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RDA-Reader-Tools\texconv.exe")
RDA = Path(r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe")
GAME_DEFAULT = Path(r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800")
FACE_SHIPPED = "data/ui/2kimages/main/profiles/campaign_portrait_pyrophorianleader_0.dds"

INK = (16, 10, 12)
CRIMSON = (122, 20, 26)
BLOOD = (74, 8, 14)
BONE = (226, 212, 186)


def _font(size: int) -> ImageFont.FreeTypeFont:
    for name in ("georgiab.ttf", "arialbd.ttf", "segoeuib.ttf"):
        path = Path(r"C:\Windows\Fonts") / name
        if path.is_file():
            return ImageFont.truetype(str(path), size)
    return ImageFont.load_default()


def recolor_face(path: Path) -> Image.Image:
    """Green robe -> crimson; keep the silver mask, warm it slightly."""
    img = Image.open(path).convert("RGBA")
    px = img.load()
    for y in range(img.height):
        for x in range(img.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            if g > r + 8 and g > b + 8:          # the green robe
                px[x, y] = (min(255, int(r * 0.6 + g * 1.05)), int(g * 0.22), int(g * 0.20), a)
            elif r > 90 and g > 80 and b > 60:   # the silver mask / skin
                px[x, y] = (min(255, int(r * 1.05)), int(g * 0.92), int(b * 0.76), a)
    return img


def emblem(size: int) -> Image.Image:
    """The AS medallion in crimson and bone."""
    img = Image.new("RGBA", (size, size), INK + (255,))
    px = img.load()
    centre = (size - 1) / 2
    for y in range(size):
        for x in range(size):
            t = min(1.0, math.hypot(x - centre, y - centre) / (size * 0.5))
            px[x, y] = tuple(
                int(INK[i] + (BLOOD[i] - INK[i]) * (1.0 - t)) for i in range(3)
            ) + (255,)

    draw = ImageDraw.Draw(img)
    ring = max(2, size // 24)
    draw.ellipse([ring, ring, size - 1 - ring, size - 1 - ring], outline=CRIMSON, width=ring)
    inner = int(size * 0.20)
    draw.ellipse(
        [inner, inner, size - 1 - inner, size - 1 - inner],
        outline=BONE + (150,),
        width=max(1, size // 64),
    )

    font = _font(int(size * 0.42))
    box = draw.textbbox((0, 0), "AS", font=font)
    draw.text(
        ((size - (box[2] - box[0])) / 2 - box[0], (size - (box[3] - box[1])) / 2 - box[1] - size * 0.02),
        "AS",
        font=font,
        fill=BONE,
    )

    width = size * 0.16
    x0, y0 = size / 2 - width / 2, size * 0.20
    draw.polygon(
        [
            (x0, y0 + width * 0.55),
            (x0, y0 + width * 0.05),
            (x0 + width * 0.25, y0 + width * 0.30),
            (x0 + width * 0.50, y0 - width * 0.05),
            (x0 + width * 0.75, y0 + width * 0.30),
            (x0 + width, y0 + width * 0.05),
            (x0 + width, y0 + width * 0.55),
        ],
        fill=CRIMSON,
    )
    return img


def to_dds(png: Path, out: Path, size: int) -> None:
    """One DDS page: BC7_UNORM at `size`, a full mip chain."""
    mips = int(math.log2(size)) + 1
    with tempfile.TemporaryDirectory() as tmp:
        subprocess.run(
            [
                str(TEXCONV), "-nologo", "-y", "-f", "BC7_UNORM", "-m", str(mips),
                "-w", str(size), "-h", str(size), "-o", tmp, str(png),
            ],
            check=True,
            capture_output=True,
        )
        made = next(Path(tmp).glob("*.dds"))
        out.write_bytes(made.read_bytes())
    print(f"  {out.relative_to(MOD)}  {size}x{size}  {out.stat().st_size} bytes")


def emit(stem: Path, base: int, count: int, png: Path) -> None:
    for n in range(count):
        to_dds(png, stem.parent / f"{stem.name}_{n}.dds", base >> n)


def extract_face(game: Path) -> Path:
    work = Path(tempfile.gettempdir()) / "asai-custom-npc" / "icon"
    work.mkdir(parents=True, exist_ok=True)
    dds = work / "pyrophorian_0.dds"
    subprocess.run([str(RDA), "read", str(game), FACE_SHIPPED, str(dds)], check=True, capture_output=True)
    subprocess.run(
        [str(TEXCONV), "-nologo", "-y", "-ft", "PNG", "-o", str(work), str(dds)],
        check=True, capture_output=True,
    )
    return work / "pyrophorian_0.png"


def main(argv: list[str]) -> int:
    if not TEXCONV.is_file() or not RDA.is_file():
        print("texconv or RdaConsole not found", file=sys.stderr)
        return 2
    game = Path(argv[1]) if len(argv) > 1 else GAME_DEFAULT
    SOURCE.mkdir(exist_ok=True)
    profiles = MOD / "data/ui/2kimages/main/profiles"
    large = profiles / "playerlogos/large"
    small = profiles / "playerlogos/small"
    for folder in (profiles, large, small):
        folder.mkdir(parents=True, exist_ok=True)

    face = recolor_face(extract_face(game))
    face_png = SOURCE / "asai_nightmare_01.png"
    face.save(face_png)
    print("face icon (from the shipped Pyrophorian portrait)")
    emit(profiles / "asai_nightmare_01", 256, 4, face_png)

    logo_png = SOURCE / "player_logo_asai.png"
    emblem(512).save(logo_png)
    print("company logo, large (512/256/128/64)")
    emit(large / "player_logo_asai", 512, 4, logo_png)
    print("company logo, small (128/64/32/16)")
    emit(small / "player_logo_asai", 128, 4, logo_png)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
