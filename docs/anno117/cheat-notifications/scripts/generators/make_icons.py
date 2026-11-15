import os, subprocess, glob
from PIL import Image

RD = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"
TEX = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\texconv.exe"
WORK = r"C:\Users\vadim\AppData\Local\Temp\opencode\icons"
OUT = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-keybinds-notifications\data\ui\cheatnotifications\icons"

SRC = {
    "coins":       "data/ui/4k/base/icon_content/attributes/icon_2d_income_0.dds",
    "goods":       "data/ui/4k/base/icon_content/generic/icon_2d_storage_0.dds",
    "workforce":   "data/ui/4k/base/icon_content/attributes/icon_2d_population_0.dds",
    "build":       "data/ui/4k/base/icon_content/construction_tools/icon_2d_tools_0.dds",
    "upgrade":     "data/ui/4k/base/icon_content/generic/icon_2d_arrow_up_0.dds",
    "fertility":   "data/ui/4k/base/icon_content/generic/icon_2d_fertility_0.dds",
    "ship":        "data/ui/4k/base/icon_content/ship/icon_3d_ship_penteconter_civil_0.dds",
    "monument":    "data/ui/4k/base/icon_content/colosseum/icon_2d_colosseum_phase_base_0.dds",
    "research":    "data/ui/4k/base/icon_content/attributes/icon_2d_techtree_knowledge_0.dds",
    "researchall": "data/ui/4k/base/icon_content/tech_tree/icon_2d_eureka_0.dds",
    "items":       "data/ui/4k/base/icon_content/generic/icon_2d_gift_0.dds",
    "takeover":    "data/ui/2kimages/main/icons/icon_ht_claim_island_base_0.dds",
    "emperor":     "data/ui/2kimages/main/3dicons/icon_attractivenessbtn_0.dds",
    "diplomacy":   "data/ui/4k/base/icon_content/sidequest/icon_3d_sidequest_sealed_letter_0.dds",
    "warning":     "data/ui/4k/base/icon_content/generic/icon_2d_warning_0.dds",
}

CANVAS = 512
CONTENT = 0.68          # art occupies 68% of the portrait quad

os.makedirs(WORK, exist_ok=True)
os.makedirs(OUT, exist_ok=True)

for key, path in SRC.items():
    dds = os.path.join(WORK, key + ".dds")
    subprocess.run([RD, "read", GAME, path, dds], capture_output=True)
    assert os.path.exists(dds) and os.path.getsize(dds) > 1000, "read failed: " + path

# convert every dds at once
subprocess.run([TEX, "-f", "BC7_UNORM", "-ft", "png", "-o", WORK] + glob.glob(os.path.join(WORK, "*.dds")),
               capture_output=True)

for key in SRC:
    src = os.path.join(WORK, key + ".png")
    im = Image.open(src).convert("RGBA")
    alpha = im.getchannel("A")
    bbox = alpha.getbbox()
    if bbox:
        im = im.crop(bbox)
    side = max(im.size)
    target = int(CANVAS * CONTENT)
    scale = target / side
    im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
    canvas = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    canvas.paste(im, ((CANVAS - im.width) // 2, (CANVAS - im.height) // 2), im)
    dst = os.path.join(OUT, key + ".png")
    canvas.save(dst, "PNG", optimize=True)
    print("%-12s %-4s -> %s [%d B]" % (key, str(Image.open(src).size), dst.split("mods\\")[-1], os.path.getsize(dst)))
