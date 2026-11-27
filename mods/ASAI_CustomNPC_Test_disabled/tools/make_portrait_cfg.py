"""Build the Nightmare portrait model config from the shipped Pyrophorian portrait.

`campaign_portrait_03.cfg` is one MODEL (`campaign_portrait_02.rdm`, shared by the
campaign portraits), two MATERIALs and nine ANIMATIONs from the `3rd_party_07` rig.
The first material (`3rd_party_07`) is the robe, the second (`campaign_portrait_02`)
the face and mask.

A new portrait keeps the shipped mesh and animations and changes only the two
`cDiffuseColor` tints: crimson robe, bone mask.  That is the same operation the
shipped campaign variants use for their red/silver/gold Pyrophorian leaders.

Run:  python tools/make_portrait_cfg.py ["<game folder>"]
"""
from __future__ import annotations

import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
MOD = HERE.parent
RDA = Path(r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe")
GAME_DEFAULT = Path(r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800")
SHIPPED = "data/graphics/portraits/narrative/campaign_portrait_03/campaign_portrait_03.cfg"
OUT = MOD / "data/graphics/portraits/narrative/asai_nightmare/asai_nightmare.cfg"

# material order in the shipped cfg: 1 = robe (3rd_party_07), 2 = face/mask
TINTS = [
    {"r": "1.000000", "g": "0.300000", "b": "0.260000"},  # crimson robe
    {"r": "1.000000", "g": "0.880000", "b": "0.720000"},  # bone mask
]


def tint_material(block: str, tint: dict[str, str]) -> str:
    for channel, value in tint.items():
        old = f"<cDiffuseColor.{channel}>1.000000</cDiffuseColor.{channel}>"
        new = f"<cDiffuseColor.{channel}>{value}</cDiffuseColor.{channel}>"
        if old not in block:
            raise ValueError(f"missing anchor {old!r}")
        block = block.replace(old, new, 1)
    return block


def main(argv: list[str]) -> int:
    game = Path(argv[1]) if len(argv) > 1 else GAME_DEFAULT
    work = Path(tempfile.gettempdir()) / "asai-custom-npc"
    work.mkdir(parents=True, exist_ok=True)
    shipped = work / "campaign_portrait_03.cfg"
    subprocess.run([str(RDA), "read", str(game), SHIPPED, str(shipped)], check=True, capture_output=True)

    text = shipped.read_text(encoding="utf-8")
    marker = "<ConfigType>MATERIAL</ConfigType>"
    parts = text.split(marker)
    if len(parts) != len(TINTS) + 1:
        print(f"expected {len(TINTS)} materials, found {len(parts) - 1}", file=sys.stderr)
        return 1
    parts = [parts[0]] + [marker + tint_material(block, tint) for block, tint in zip(parts[1:], TINTS)]

    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text("".join(parts), encoding="utf-8", newline="\n")
    print(f"{OUT.relative_to(MOD)}: {OUT.stat().st_size} bytes, {len(TINTS)} materials tinted")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
