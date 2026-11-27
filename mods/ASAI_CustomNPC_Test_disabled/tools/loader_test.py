"""Apply ASAI_CustomNPC_Test with a reproduction of the game's mod loader.

The reproduction is ``annotoolbox.modloader`` from the Anno Toolbox project
(https://github.com/SunnyM00n/anno-toolbox, MIT).  It follows the loader's real
rules -- for Anno 1800 it ignores the short ``Merge=`` form, ``Property`` and a
bare ``<Asset>`` -- so a patch that applies here is one the game's loader reads.

What it proves: the ModOps apply to the *shipped* assets.xml, the new assets
exist afterwards, and the two difficulty lists contain the new entries.  What it
cannot prove: that the session spawns the AI, that the selection screen draws
the card, or that the game's asset loader accepts every field -- that needs the
game.

Run:
  python tools/loader_test.py "<game folder>" --toolbox "<anno-toolbox>/src"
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
SHIPPED = "data/config/export/main/asset/assets.xml"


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

    assets = Path(argv[argv.index("--assets") + 1]) if "--assets" in argv else None
    if assets is None:
        work = Path(tempfile.gettempdir()) / "asai-custom-npc"
        work.mkdir(parents=True, exist_ok=True)
        assets = work / "assets.xml"
        if not assets.is_file():
            print(f"extracting {SHIPPED}")
            subprocess.run([str(RDA), "read", str(game), SHIPPED, str(assets)], check=True, capture_output=True)
    print(f"assets.xml: {assets}  {assets.stat().st_size} bytes")
    doc = PatchDoc.load(assets.read_bytes())
    mod = Mod(MOD, {}, "asai-custom-npc-test")
    session = engine.Session(lambda _p: None, docs={"assets.xml": doc}, game=engine.GAME_1800)
    patch = (MOD / "data/config/export/main/asset/assets.xml").read_bytes()
    session.apply_file(mod, "assets.xml", patch, Variables([mod]))

    problems = [e for e in session.events if e.level >= engine.WARNING]
    print(f"loader events: {len(session.events)} total, {len(problems)} warning/error")
    for event in problems:
        print(f"  {event.level}: {event}")

    ok = True

    def check(condition: bool, text: str) -> None:
        nonlocal ok
        print(("PASS " if condition else "FAIL ") + text)
        ok = ok and condition

    profile = doc.assets("2001000001")
    check(len(profile) == 1, f"profile asset 2001000001 exists ({len(profile)} copy)")
    if profile:
        pid = select(doc, "Values/Profile/ParticipantID", profile[0])
        check(bool(pid) and doc.string(pid[0]) == "Mod1", "profile ParticipantID = Mod1")
        base = select(doc, "BaseAssetGUID", profile[0])
        check(bool(base) and doc.string(base[0]) == "2001000004", "profile BaseAssetGUID = 2001000004 (Nightmare)")
        archetype = doc.assets("2001000004")
        check(len(archetype) == 1, "Nightmare archetype asset 2001000004 exists")
        if archetype:
            abase = select(doc, "BaseAssetGUID", archetype[0])
            check(bool(abase) and doc.string(abase[0]) == "170", "archetype BaseAssetGUID = 170 (Hard)")
            interval = select(doc, "Values/MilitaryAI/Attack/AttackInterval", archetype[0])
            check(bool(interval) and doc.string(interval[0]) == "300000", "archetype AttackInterval = 300000")
        portrait = select(doc, "Values/Profile/Portrait", profile[0])
        check(bool(portrait) and doc.string(portrait[0]) == "2001000000", "profile Portrait = 2001000000")
        check(bool(doc.assets("2001000000")), "portrait asset 2001000000 exists")
        check(bool(doc.assets("2001000002")), "company logo 2001000002 exists")
        quest_object = select(doc, "Values/Profile/QuestStarterObject", profile[0])
        check(bool(quest_object) and doc.string(quest_object[0]) == "2001000007", "profile QuestStarterObject = 2001000007")
        check(bool(doc.assets("2001000007")), "Sterling's Lighthouse asset 2001000007 exists")
        pool = select(doc, "Values/Profile/QuestPoolList/Item/QuestPool", profile[0])
        check(bool(pool) and doc.string(pool[0]) == "2001000003", "profile QuestPoolList -> 2001000003")
        check(bool(doc.assets("2001000003")), "quest pool asset 2001000003 exists")
        quest = doc.assets("2001000008")
        check(bool(quest), "quest asset 2001000008 exists")
        if quest:
            qg = select(doc, "Values/Quest/QuestGiver", quest[0])
            check(bool(qg) and doc.string(qg[0]) == "2001000001", "quest giver = Ada Sterling")
            pool_quest = select(doc, "Values/QuestPool/Quests/Item/Quest", doc.assets("2001000003")[0])
            check(bool(pool_quest) and doc.string(pool_quest[0]) == "2001000008", "pool offers the quest")

    available = select(doc, "Values/DifficultySettings/AvailableSecondParties/Item", doc.assets("2002450")[0])
    guids = [doc.string(p) for item in available for p in select(doc, "Profile", item)]
    check("2001000001" in guids, f"rival list contains the new profile ({len(available)} entries)")

    normal = select(doc, "Values/DifficultySetup/SecondParties/Item", doc.assets("141149")[0])
    roster = [doc.string(p) for item in normal for p in select(doc, "Participant", item)]
    check("Mod1" in roster, f"Normal roster contains Mod1 ({roster})")

    print("\nRESULT:", "PASS" if ok else "FAIL")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv))
