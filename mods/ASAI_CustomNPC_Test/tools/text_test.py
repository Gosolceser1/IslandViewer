"""Apply the English text patch with the reproduced loader and check the result.

Run:
  python tools/text_test.py "<game folder>" --toolbox "<anno-toolbox>/src"
"""
from __future__ import annotations

import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
MOD = HERE.parent

DEFAULT_GAME = Path(r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800")
DEFAULT_TOOLBOX = Path(r"C:\Users\vadim\Desktop\anno-toolbox-main\src")
RDA = Path(r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe")
SHIPPED = "data/config/gui/texts_english.xml"

IDS = {2001000001: "Ada Sterling", 2001000005: None, 2001000006: None,
       2001000011: "The Nightmare's Toll", 2001000012: None, 2001000013: None}


def main(argv: list[str]) -> int:
    game = Path(argv[1]) if len(argv) > 1 and not argv[1].startswith("-") else DEFAULT_GAME
    toolbox = DEFAULT_TOOLBOX
    if "--toolbox" in argv:
        toolbox = Path(argv[argv.index("--toolbox") + 1])
    sys.path.insert(0, str(toolbox))

    from annotoolbox.modloader import engine
    from annotoolbox.modloader.mods import Mod, Variables
    from annotoolbox.modloader.patchdoc import PatchDoc
    from annotoolbox.modloader.xpath import select

    work = Path(tempfile.gettempdir()) / "asai-custom-npc"
    work.mkdir(parents=True, exist_ok=True)
    shipped = work / "texts_english_shipped.xml"
    subprocess.run([str(RDA), "read", str(game), SHIPPED, str(shipped)], check=True, capture_output=True)
    print(f"{SHIPPED}: {shipped.stat().st_size} bytes")

    doc = PatchDoc.load(shipped.read_bytes())
    mod = Mod(MOD, {}, "asai-custom-npc-test")
    session = engine.Session(lambda _p: None, docs={SHIPPED: doc}, game=engine.GAME_1800)
    patch = (MOD / "data/config/gui/texts_english.xml").read_bytes()
    session.apply_file(mod, SHIPPED, patch, Variables([mod]))

    ok = True

    def check(good: bool, text: str) -> None:
        nonlocal ok
        print(("PASS " if good else "FAIL ") + text)
        ok = ok and good

    problems = [e for e in session.events if e.level >= engine.WARNING]
    check(not problems, f"no loader warnings ({len(session.events)} events)")
    for event in problems:
        print("   ", event)

    for guid, expected in IDS.items():
        hits = select(doc, f"//Text[GUID='{guid}']/Text", None)
        text = doc.string(hits[0]) if hits else None
        check(text is not None, f"text id {guid} exists")
        if expected is not None:
            check(text == expected, f"text id {guid} = {expected!r}")
        elif text:
            print(f"     text id {guid}: {text[:70]!r}")

    print("\nRESULT:", "PASS" if ok else "FAIL")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv))
