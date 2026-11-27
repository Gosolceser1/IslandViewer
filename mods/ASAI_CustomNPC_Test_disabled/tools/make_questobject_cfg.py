"""Build Ada Sterling's own quest lighthouse config from the shipped one.

The shipped `3rd_party_questobject.cfg` is the quest lighthouse every 2nd party gets:
one building model, three materials (`Material #2071` main body, `glass` lantern,
`tower` stone) and a set of animations.  The new NPC keeps the mesh and changes only
the three `cDiffuseColor` tints: a crimson body, a red lantern light and dark rose
stone, so the object on her island is visibly hers.

Run:  python tools/make_questobject_cfg.py ["<game folder>"]
"""
from __future__ import annotations

import re
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
MOD = HERE.parent
RDA = Path(r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe")
GAME_DEFAULT = Path(r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800")
SHIPPED = "data/graphics/buildings/3rd_party/3rd_party_questobject/3rd_party_questobject.cfg"
OUT = MOD / "data/graphics/buildings/3rd_party/asai_questobject/asai_questobject.cfg"

# material order: 1 = body, 2 = glass (lantern), 3 = tower, 4 = metal roof
TINTS = [
    {"r": "1.000000", "g": "0.620000", "b": "0.550000"},  # crimson-washed body
    {"r": "1.000000", "g": "0.200000", "b": "0.160000"},  # red lantern light
    {"r": "0.900000", "g": "0.720000", "b": "0.680000"},  # dark rose stone
    {"r": "0.300000", "g": "0.220000", "b": "0.200000"},  # dark iron-red roof
]


def tint(block: str, colour: dict[str, str]) -> str:
    for channel, value in colour.items():
        block, n = re.subn(
            rf"<cDiffuseColor\.{channel}>[^<]*</cDiffuseColor\.{channel}>",
            f"<cDiffuseColor.{channel}>{value}</cDiffuseColor.{channel}>",
            block,
            count=1,
        )
        if n != 1:
            raise ValueError(f"missing cDiffuseColor.{channel}")
    return block


def main(argv: list[str]) -> int:
    game = Path(argv[1]) if len(argv) > 1 else GAME_DEFAULT
    work = Path(tempfile.gettempdir()) / "asai-custom-npc"
    work.mkdir(parents=True, exist_ok=True)
    shipped = work / "3rd_party_questobject.cfg"
    subprocess.run([str(RDA), "read", str(game), SHIPPED, str(shipped)], check=True, capture_output=True)

    text = shipped.read_text(encoding="utf-8")
    marker = "<ConfigType>MATERIAL</ConfigType>"
    parts = text.split(marker)
    if len(parts) != len(TINTS) + 1:
        print(f"expected {len(TINTS)} materials, found {len(parts) - 1}", file=sys.stderr)
        return 1
    parts = [parts[0]] + [marker + tint(block, colour) for block, colour in zip(parts[1:], TINTS)]

    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text("".join(parts), encoding="utf-8", newline="\n")
    print(f"{OUT.relative_to(MOD)}: {OUT.stat().st_size} bytes, {len(TINTS)} materials tinted")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
