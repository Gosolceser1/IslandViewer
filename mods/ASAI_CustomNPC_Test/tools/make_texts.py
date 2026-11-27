"""Write the 13 text patches of ASAI_CustomNPC_Test.

Anno 1800 resolves an asset's text by a text GUID; for asset names the GUID is
the asset's own GUID (``Easy`` = asset 141148 -> ``<GUID>141148</GUID>`` in
texts_english.xml), and fields such as ``BackgroundText`` hold another text
GUID.  The game does not fall back between languages: an id missing from the
player's language file renders ``<id> missing.``.  So every language file gets
the same three ids, English text in the non-English files for now.

Ids:
  2001000001  name (also the profile asset GUID and its <LineID>)
  2001000005  biography   (Profile/BackgroundText)
  2001000006  infotip     (Profile/InfoCornerDescription)

Run:  python tools/make_texts.py
"""
from __future__ import annotations

import sys
from pathlib import Path
from xml.sax.saxutils import escape

HERE = Path(__file__).resolve().parent
MOD = HERE.parent
OUT = MOD / "data/config/gui"

LANGUAGES = [
    "english", "german", "french", "italian", "spanish", "russian", "polish",
    "japanese", "korean", "chinese", "taiwanese", "brazilian", "portuguese",
]

TEXTS = {
    2001000001: "Ada Sterling",
    2001000005: (
        "No one has seen Ada Sterling's face. The silvered mask is the only thing her "
        "partners, rivals and creditors agree on. Behind it sits a strategist who treats a "
        "city as a machine and a treaty as a delay: she settles the moment a coast is "
        "sighted, builds faster than any rival in the Old World, and answers every offer "
        "with a demand for more. Alliances are not refused out of pride — they are simply "
        "not part of the plan."
    ),
    2001000006: (
        "Nightmare opponent. Builds and settles faster than any rival, fields the largest "
        "fleet, attacks without pause and does not make alliances."
    ),
    2001000007: "Sterling's Lighthouse",
    2001000011: "The Nightmare's Toll",
    2001000012: (
        "Ada Sterling does not ask twice. Thirty tonnes of timber, stacked at the foot of "
        "Sterling's Lighthouse, and the Nightmare will remember your name — favourably, for "
        "once. Fail her, and the ledger keeps the debt."
    ),
    2001000013: "Deliver 30 tonnes of timber to Sterling's Lighthouse.",
}


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    lines = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>",
             "  <!-- ASAI_CustomNPC_Test: the new NPC's name, biography and infotip -->"]
    for guid, text in TEXTS.items():
        lines.append('  <ModOp Type="add" Path="/TextExport/Texts">')
        lines.append(f"    <Text><GUID>{guid}</GUID><Text>{escape(text)}</Text></Text>")
        lines.append("  </ModOp>")
    lines.append("</ModOps>")
    body = "\n".join(lines) + "\n"
    for lang in LANGUAGES:
        path = OUT / f"texts_{lang}.xml"
        path.write_text(body, encoding="utf-8", newline="\n")
        print(f"  {path.relative_to(MOD)}")
    print(f"{len(LANGUAGES)} language patches, {len(TEXTS)} text ids each")
    return 0


if __name__ == "__main__":
    sys.exit(main())
