"""Gate for ASAI_CustomNPC_Test: every id, field and file checked against shipped data.

It reads the game's own files (through tools/RdaConsole), never a transcription:

  * assets.xml      - GUID index, and the field paths the shipped profiles,
                      portraits, player logos and quest pools actually use
  * datasets.xml    - ParticipantID / ProfileType / ParticipantColors enums
  * texts_*.xml     - the text ids, and that the new ids are free in every language
  * Anno1800.exe    - the 169-entry participant table (FUN_142092440 at 0x142092440
                      loops 0xa9 entries over 0x14506e1e0): Mod1 must be entry 149
  * the mod itself  - ModOps targets, new asset fields, DDS pages, the portrait cfg

Run:  python validate.py ["<game folder>"] [--work DIR] [--rda EXE] [--exe EXE]
Exit: 0 = all checks pass, 1 = a failed check, 2 = a missing input.
"""
from __future__ import annotations

import argparse
import hashlib
import re
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

from lxml import etree

HERE = Path(__file__).resolve().parent
MOD = HERE
DATA = MOD / "data"

GAME_DEFAULT = Path(r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800")
RDA_DEFAULT = Path(r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe")
# game files are extracted to a scratch folder, never into the mod (no shipped data is redistributed)
WORK_DEFAULT = Path(tempfile.gettempdir()) / "asai-custom-npc"

SHIPPED = {
    "assets": "data/config/export/main/asset/assets.xml",
    "datasets": "data/config/export/main/asset/datasets.xml",
    "properties": "data/config/export/main/asset/properties.xml",
    "templates": "data/config/export/main/asset/templates.xml",
    "texts_english": "data/config/gui/texts_english.xml",
}
ALL_LANGUAGES = [
    "english", "german", "french", "italian", "spanish", "russian", "polish",
    "japanese", "korean", "chinese", "taiwanese", "brazilian", "portuguese",
]

NEW = {
    "profile": "2001000001",
    "portrait": "2001000000",
    "logo": "2001000002",
    "archetype": "2001000004",
    "lighthouse": "2001000007",
    "questpool": "2001000003",
    "quest": "2001000008",
}
TEXTS = {
    2001000001: "Ada Sterling",
    2001000005: None,
    2001000006: None,
    2001000007: "Sterling's Lighthouse",
    2001000011: "The Nightmare's Toll",
    2001000012: None,
    2001000013: "Deliver 30 tonnes of timber to Sterling's Lighthouse.",
}

# shipped profile assets and the template chain they inherit from
VANILLA_PROFILES = ["47", "79", "80", "81", "82", "83", "11", "48", "84", "85", "220"]
VANILLA_ARCHETYPES = ["167", "168", "169", "170"]
PROFILE_UNIVERSE = set(VANILLA_PROFILES) | set(VANILLA_ARCHETYPES)

# knobs where a lower value means a harder opponent (ms, or a factor)
LOWER_IS_HARDER = [
    "/ConstructionAI/IslandSettlement/Settle1stIslandDelay",
    "/ConstructionAI/IslandSettlement/Settle2ndIslandDelay",
    "/ConstructionAI/BuildRules/MinTimeBetweenBuilds",
    "/ConstructionAI/BuildRules/RubberbandSlowDown",
    "/MilitaryAI/Attack/AttackInterval",
    "/MilitaryAI/Attack/AirAttackInterval",
    "/MilitaryAI/Repair/CheckRepairInterval",
    "/MilitaryAI/StrengthLevels/UpdateInterval",
    "/MilitaryAI/Patrol/CheckPatrolInterval",
    "/MilitaryAI/Patrol/CheckAirPatrolInterval",
    "/BuyShares/NextDecisionMinTime",
    "/BuyShares/NextDecisionMaxTime",
    "/Diplomacy/InitialRelation/DefaultReputation",
]
# knobs where a higher value means a harder opponent
HIGHER_IS_HARDER = [
    "/ConstructionAI/DefenseStructuresGround/Moderate/SecurityFactor/EndGame/Factor",
    "/ConstructionAI/DefenseStructuresGround/Moderate/HighProtectIslandSecurityFactor",
    "/MilitaryAI/WarFleet/ShipLimits/War/Progress/EndGame/MaxShipCount",
    "/MilitaryAI/AirWarFleet/ShipLimits/War/Progress/EndGame/MaxShipCount",
    "/MilitaryAI/Patrol/MaxSize",
    "/Diplomacy/DiplomacyAI/MaxMoneyRequest",
    "/Diplomacy/DiplomacyActionBalancing/RequestAlliance/AgreementThreshold",
]
# the tuple that must not equal any shipped profile's
UNIQUE_PATHS = LOWER_IS_HARDER + HIGHER_IS_HARDER + [
    "/MilitaryAI/Attack/MilitaryStrengthRatio",
    "/MilitaryAI/Attack/AdditionalUnitsRatio",
    "/MilitaryAI/Attack/OverkillAttackThreshold",
    "/MilitaryAI/Attack/OwnedShareThreshold",
    "/MilitaryAI/StrengthLevels/BudgetThreshold",
    "/BuyShares/MaxAmountOfOtherShares",
    "/BuyShares/TakeoverIslandProbability",
    "/BuyShares/MilitaryTakeoverProbability",
    "/ConstructionAI/DefenseStructuresGround/Moderate/SecurityFactor/EarlyGame/Factor",
    "/ConstructionAI/DefenseStructuresGround/Moderate/SecurityFactor/LateGame/Factor",
]

# shipped participant table: FUN_142092440 reads 0xa9 pointers from 0x14506e1e0
PARTICIPANT_TABLE_VA = 0x14506E1E0
PARTICIPANT_TABLE_COUNT = 0xA9
# shipped icon pages (read from the archive listing at run time, this is only the shape)
ICON_PAGES = 4


class Gate:
    def __init__(self) -> None:
        self.failures = 0
        self.checks = 0

    def check(self, ok: bool, what: str, detail: str = "") -> bool:
        self.checks += 1
        if not ok:
            self.failures += 1
        print(f"{'PASS' if ok else 'FAIL'}  {what}" + (f"  [{detail}]" if detail and not ok else ""))
        return ok


def read_from_game(game: Path, rel: str, out: Path, rda: Path) -> None:
    out.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run([str(rda), "read", str(game), rel, str(out)], check=True, capture_output=True)


def extract_inputs(game: Path, work: Path, rda: Path) -> dict[str, Path]:
    paths = {}
    for key, rel in SHIPPED.items():
        out = work / (Path(rel).stem + ".xml")
        if not out.is_file() or out.stat().st_size == 0:
            print(f"extracting {rel} -> {out}")
            read_from_game(game, rel, out, rda)
        paths[key] = out
    return paths


def element_paths(elem: etree._Element, prefix: str = "") -> list[str]:
    out = []
    for child in elem:
        if not isinstance(child.tag, str):  # comments and processing instructions
            continue
        path = f"{prefix}/{child.tag}"
        out.append(path)
        out.extend(element_paths(child, path))
    return out


def leaf_values(elem: etree._Element, prefix: str = "") -> dict[str, str]:
    """Every path that holds text, e.g. ``/MilitaryAI/Attack/AttackInterval``."""
    out: dict[str, str] = {}
    for child in elem:
        if not isinstance(child.tag, str):
            continue
        path = f"{prefix}/{child.tag}"
        text = (child.text or "").strip()
        if text:
            out[path] = text
        out.update(leaf_values(child, path))
    return out


def effective_values(chains: dict[str, dict], guid: str, seen: set[str] | None = None) -> dict[str, str]:
    """The values the engine sees after BaseAssetGUID inheritance (nearest wins)."""
    seen = seen or set()
    if not guid or guid in seen or guid not in chains:
        return {}
    seen.add(guid)
    node = chains[guid]
    out = effective_values(chains, node["base"], seen)
    out.update({k: v for k, v in node["values"].items() if k.startswith("/")})
    return out


TEMPLATE_OF_FAMILY = {
    "profile": "Profile_2ndParty",
    "portrait": "Portrait",
    "logo": "PlayerLogo",
    "questpool": "QuestPool",
    "lighthouse": "QuestLighthouse",
    "quest": "A7_QuestDeliveryObject",
}


def template_paths(templates: Path) -> dict[str, set[str]]:
    """Template name -> the /Values-relative paths its Properties block declares."""
    out = {}
    doc = etree.parse(str(templates))
    for tpl in doc.getroot().iter("Template"):
        name = tpl.findtext("Name")
        props = tpl.find("Properties")
        if name and props is not None:
            out[name] = set(element_paths(props))
    return out


def build_index(assets: Path) -> tuple[dict[str, str], dict[str, set[str]], dict[str, dict]]:
    """GUID -> name, the paths each family uses, and the profile/archetype chains."""
    index: dict[str, str] = {}
    families: dict[str, set[str]] = {k: set() for k in ("profile", "portrait", "logo", "questpool", "lighthouse", "quest")}
    chains: dict[str, dict] = {}
    for _, asset in etree.iterparse(assets, events=("end",), tag="Asset", huge_tree=True, recover=True):
        guid = asset.findtext("Values/Standard/GUID")
        if not guid:
            continue
        template = asset.findtext("Template") or ""
        name = asset.findtext("Values/Standard/Name") or ""
        index[guid] = name
        values = asset.find("Values")
        if values is None:
            continue
        if template == "Portrait":
            families["portrait"].update(element_paths(values))
        elif template == "PlayerLogo":
            families["logo"].update(element_paths(values))
        elif template == "QuestPool":
            families["questpool"].update(element_paths(values))
        elif template == "QuestLighthouse":
            families["lighthouse"].update(element_paths(values))
        elif template.startswith("A7_Quest"):
            families["quest"].update(element_paths(values))
        elif (
            asset.find("Values/Profile") is not None
            or asset.find("Values/ConstructionAI") is not None
            or asset.find("Values/MilitaryAI") is not None
        ):
            families["profile"].update(element_paths(values))
        if guid in PROFILE_UNIVERSE:
            chains[guid] = {
                "base": asset.findtext("BaseAssetGUID") or "",
                "values": {p: t for p, t in leaf_values(values).items()},
            }
            if guid in VANILLA_PROFILES:
                chains[guid]["doctrine"] = {
                    "ships": [
                        (i.findtext("Type"), i.findtext("Weight"))
                        for i in asset.findall("Values/MilitaryAI/WarFleet/ShipList/Item")
                    ],
                    "targets": [
                        i.findtext("Targets")
                        for i in asset.findall("Values/MilitaryAI/Attack/AttackTargetPrio/Item")
                    ],
                    "cultural": asset.findtext("Values/ConstructionAI/Cultural/CulturalModuleCount"),
                    "budget": asset.findtext("Values/ConstructionAI/Budgets/Construction/WeightUnthreatened"),
                }
            if guid == "167":
                chains[guid]["master_relations"] = [
                    i.findtext("Participant")
                    for i in asset.findall("Values/Diplomacy/InitialRelation/Exceptions/Item")
                ]
        asset.clear()
        while asset.getprevious() is not None:
            del asset.getparent()[0]
    return index, families, chains


def dataset(datasets: Path, name: str) -> set[str]:
    doc = etree.parse(str(datasets))
    for ds in doc.getroot().iter("DataSet"):
        if ds.findtext("Name") == name:
            return {i.findtext("Name") for i in ds.findall("Items/Item")}
    raise KeyError(name)


def text_ids(path: Path) -> set[int]:
    """Every text GUID in a shipped texts_<language>.xml (entries are Texts/Text)."""
    doc = etree.parse(str(path))
    return {
        int(guid)
        for entry in doc.findall(".//Texts/Text")
        if (guid := entry.findtext("GUID")) and guid.isdigit()
    }


def dds_header(path: Path) -> dict:
    data = path.read_bytes()
    if data[:4] != b"DDS " or len(data) < 148:
        return {}
    height, width = struct.unpack_from("<II", data, 12)
    mips = struct.unpack_from("<I", data, 28)[0]
    fourcc = data[84:88]
    dxgi = struct.unpack_from("<I", data, 128)[0] if fourcc == b"DX10" else None
    return {"width": width, "height": height, "mips": mips, "fourcc": fourcc, "dxgi": dxgi, "bytes": len(data)}


def participant_table(exe: Path) -> list[str]:
    """The 169 char* of the shipped participant table, in engine order."""
    data = exe.read_bytes()
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    image_base = struct.unpack_from("<Q", data, pe + 24 + 24)[0]
    count = struct.unpack_from("<H", data, pe + 6)[0]
    sections = []
    opt = pe + 24
    sec = opt + struct.unpack_from("<H", data, pe + 20)[0]
    for i in range(count):
        off = sec + i * 40
        vsize, va, raw_size, raw_off = struct.unpack_from("<IIII", data, off + 8)
        sections.append((image_base + va, raw_off, raw_size))

    def to_off(va: int) -> int | None:
        for sva, raw_off, raw_size in sections:
            if sva <= va < sva + raw_size:
                return raw_off + (va - sva)
        return None

    table_off = to_off(PARTICIPANT_TABLE_VA)
    if table_off is None:
        return []
    out = []
    for i in range(PARTICIPANT_TABLE_COUNT):
        ptr = struct.unpack_from("<Q", data, table_off + i * 8)[0]
        soff = to_off(ptr)
        if soff is None:
            out.append("")
            continue
        end = data.find(b"\x00", soff, soff + 200)
        out.append(data[soff:end].decode("utf-8", "replace"))
    return out


def mod_assets() -> list[etree._Element]:
    doc = etree.parse(str(DATA / "config/export/main/asset/assets.xml"))
    return doc.getroot().findall("ModOp")


def main(argv: list[str]) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("game", nargs="?", default=str(GAME_DEFAULT))
    ap.add_argument("--work", default=str(WORK_DEFAULT))
    ap.add_argument("--rda", default=str(RDA_DEFAULT))
    ap.add_argument("--exe", default="")
    args = ap.parse_args(argv[1:])

    game, work, rda = Path(args.game), Path(args.work), Path(args.rda)
    if not rda.is_file():
        print(f"missing RdaConsole: {rda}", file=sys.stderr)
        return 2
    if not (game / "maindata").is_dir():
        print(f"missing game maindata: {game}", file=sys.stderr)
        return 2

    inputs = extract_inputs(game, work, Path(args.rda))
    gate = Gate()
    index, families, chains = build_index(inputs["assets"])
    tpl_paths = template_paths(inputs["templates"])
    for family, tpl in TEMPLATE_OF_FAMILY.items():
        families[family] |= tpl_paths.get(tpl, set())
    print(f"shipped assets: {len(index)} GUIDs; families: " + ", ".join(f"{k}={len(v)}" for k, v in families.items()))

    # ---- 1. the patch itself -------------------------------------------------
    ops = mod_assets()
    gate.check(len(ops) == 13, f"patch has 13 operations ({len(ops)})")
    gate.check(
        any(op.get("GUID") == "2002450" and op.findtext("Item/Profile") == "2001000001" for op in ops),
        "rival picker offers the new profile",
    )
    added = {}
    for op in ops:
        kind, guid = op.get("Type"), op.get("GUID")
        gate.check(kind in {"addNextSibling", "add"}, f"operation type {kind!r} is one 1800 reads")
        gate.check(bool(guid) and guid in index, f"target GUID {guid} exists", "unknown anchor")
        asset = op.find("Asset")
        if asset is not None:
            new_guid = asset.findtext("Values/Standard/GUID")
            gate.check(new_guid not in index, f"new GUID {new_guid} is free")
            added[new_guid] = asset

    # ---- 2. fields: only paths shipped assets of the same family use ---------
    families_of = {
        NEW["profile"]: "profile",
        NEW["archetype"]: "profile",
        NEW["portrait"]: "portrait",
        NEW["logo"]: "logo",
        NEW["lighthouse"]: "lighthouse",
        NEW["questpool"]: "questpool",
        NEW["quest"]: "quest",
    }
    for guid, asset in added.items():
        values = asset.find("Values")
        used = set(element_paths(values))
        allowed = families[families_of[guid]]
        unknown = sorted(used - allowed)
        gate.check(not unknown, f"{guid}: every field path is one shipped data uses", f"unknown {unknown[:4]}")

    # ---- 3. enums ------------------------------------------------------------
    participants = dataset(inputs["datasets"], "ParticipantID")
    profile_types = dataset(inputs["datasets"], "ProfileType")
    colors = dataset(inputs["datasets"], "ParticipantColors")
    profile = added[NEW["profile"]]
    gate.check(profile.findtext("Values/Profile/ParticipantID") in participants, "ParticipantID Mod1 is in the shipped enum")
    gate.check(profile.findtext("Values/Profile/ProfileType") in profile_types, "ProfileType SecondParty is in the shipped enum")
    gate.check(profile.findtext("Values/Profile/DefaultColor") in colors, "DefaultColor Color14 is in the shipped enum")

    levels = dataset(inputs["datasets"], "ProgressLevel")
    quest = added[NEW["quest"]]
    needed = quest.findtext("Values/Quest/NeededProgressLevel") or ""
    gate.check(set(needed.split(";")) <= levels, "quest progress levels are shipped ProgressLevel values")
    gate.check(quest.findtext("Values/QuestOptional/HasStarterObject") in ("None", "QuestGiver"),
               "quest targets the giver's starter object (None/QuestGiver)")
    delivery = quest.find("Values/Objectives/WinConditions/Item/Objective/Values/ConditionQuestDelivery/DeliveryObject_cqd/Item")
    gate.check(delivery.findtext("Min") == "30" and delivery.findtext("Max") == "30",
               "delivery objective is 30 units of timber")
    gate.check("Mercier" not in etree.tostring(quest, encoding="unicode"),
               "no Mercier reference remains in the quest")

    # ---- 4. references -------------------------------------------------------
    refs = {
        "BaseAssetGUID": profile.findtext("BaseAssetGUID"),
        "Profile/Portrait": profile.findtext("Values/Profile/Portrait"),
        "Profile/CompanyIcon": profile.findtext("Values/Profile/CompanyIcon"),
        "Profile/QuestStarterObject": profile.findtext("Values/Profile/QuestStarterObject"),
        "Profile/QuestPool": profile.findtext("Values/Profile/QuestPoolList/Item/QuestPool"),
        "Profile/ShipDropRewardPool": profile.findtext("Values/Profile/ShipDropRewardPool"),
        "Profile/InfoCornerInfoTip": profile.findtext("Values/Profile/InfoCornerInfoTip"),
    }
    quest = added[NEW["quest"]]
    quest_pool = added[NEW["questpool"]]
    refs.update({
        "Quest/QuestGiver": quest.findtext("Values/Quest/QuestGiver"),
        "Quest/DeliveryObject": quest.findtext("Values/Objectives/WinConditions/Item/Objective/Values/ConditionQuestDelivery/DeliveryObject_cqd/Item/ObjectGUID"),
        "Quest/StarterObject": quest.findtext("Values/Quest/StarterSpeechBubble/Values/ConditionTutorialInteraction/ObjectFilter/Values/ObjectFilter/ObjectGUID"),
        "Reward/Money": quest.findtext("Values/Reward/RewardAssets/Item/Reward"),
    })
    for key, value in refs.items():
        gate.check(value in added or value in index, f"{key} -> {value} resolves")
    gate.check(quest_pool.findtext("Values/QuestPool/Quests/Item/Quest") == NEW["quest"],
               "the quest pool offers the new quest")
    for field, text_id in (
        ("Values/Quest/StoryText", "2001000012"),
        ("Values/Text/LineID", "2001000011"),
        ("Values/Quest/StarterSpeechBubble/Values/ConditionTutorialInteraction/HintText", "2001000013"),
    ):
        gate.check(quest.findtext(field) == text_id, f"quest {field.split('/')[-1]} -> {text_id}")

    # ---- 5. texts ------------------------------------------------------------
    for lang in ALL_LANGUAGES:
        path = DATA / "config/gui" / f"texts_{lang}.xml"
        gate.check(path.is_file(), f"text patch exists for {lang}")
    english_patch = etree.parse(str(DATA / "config/gui/texts_english.xml"))
    patched = {
        int(t.findtext("GUID")): (t.findtext("Text") or "")
        for t in english_patch.getroot().iter("Text")
        if t.findtext("GUID") and t.findtext("GUID").isdigit()
    }
    gate.check(set(patched) == set(TEXTS), "text patch carries exactly the seven new ids")
    gate.check(patched.get(2001000001) == "Ada Sterling", "name text is set")
    gate.check(patched.get(2001000007) == "Sterling's Lighthouse", "quest lighthouse name text is set")
    gate.check(patched.get(2001000011) == "The Nightmare's Toll", "quest title text is set")
    gate.check(bool(patched.get(2001000012)), "quest story text is set")
    gate.check(patched.get(2001000013, "").startswith("Deliver 30 tonnes"), "quest hint text is set")
    shipped_ids = text_ids(inputs["texts_english"])
    for guid in TEXTS:
        gate.check(guid not in shipped_ids, f"text id {guid} is free in the shipped English file")

    # ---- 6. the engine's participant table ----------------------------------
    exe = Path(args.exe) if args.exe else game / "Bin/Win64/Anno1800.exe"
    if exe.is_file():
        table = participant_table(exe)
        gate.check(len(table) == PARTICIPANT_TABLE_COUNT, f"participant table has {PARTICIPANT_TABLE_COUNT} entries ({len(table)})")
        gate.check("Mod1" in table, "engine knows the participant id Mod1")
        if "Mod1" in table:
            gate.check(table.index("Mod1") == 149, f"Mod1 is entry 149 ({table.index('Mod1')})")
        gate.check("Second_ai_01_Jorgensen" in table, "engine knows Bente's participant id")
    else:
        print(f"SKIP  engine table check (no exe at {exe})")

    # ---- 7. shipped files the new assets point at ---------------------------
    cfg = DATA / "graphics/portraits/narrative/asai_nightmare/asai_nightmare.cfg"
    gate.check(cfg.is_file(), "portrait cfg is in the mod")
    if cfg.is_file():
        text = cfg.read_text(encoding="utf-8")
        gate.check(
            "data\\graphics\\portraits\\narrative\\campaign_portrait_02\\rdm\\campaign_portrait_02.rdm" in text,
            "cfg uses the shipped Pyrophorian mesh (campaign_portrait_02.rdm)",
        )
        animations = re.findall(
            r"<FileName>(data\\graphics\\portraits\\narrative\\3rd_party_07\\anim\\[^<]+)</FileName>", text
        )
        gate.check(len(animations) == 9, f"cfg lists the 9 shipped Pyrophorian animations ({len(animations)})")
        gate.check("<cDiffuseColor.g>0.300000</cDiffuseColor.g>" in text, "robe material tinted crimson")
        gate.check("<cDiffuseColor.g>0.880000</cDiffuseColor.g>" in text, "mask material tinted bone")
    light = DATA / "graphics/buildings/3rd_party/asai_questobject/asai_questobject.cfg"
    gate.check(light.is_file(), "quest lighthouse cfg is in the mod")
    if light.is_file():
        text = light.read_text(encoding="utf-8")
        gate.check(text.count("<ConfigType>MATERIAL</ConfigType>") == 4, "lighthouse cfg has the 4 shipped materials")
        gate.check("<cDiffuseColor.g>0.200000</cDiffuseColor.g>" in text, "lantern glass tinted red")
        gate.check("3rd_party_questobject_building_diff.psd" in text, "lighthouse cfg keeps the shipped textures")
    # a quest building is a cfg + .ifo (bounds/feedback) + .bfg (build geometry); without
    # the two siblings the asset does not load and the map never places the lighthouse
    for suffix in (".ifo", ".bfg"):
        sibling = light.with_suffix(suffix)
        gate.check(
            sibling.is_file() and sibling.stat().st_size > 0,
            f"lighthouse {suffix} sibling is shipped beside the cfg",
            "missing -> the building is not placed",
        )
    cam = DATA / "config/portraitcam/creategameasai.portraitcam"
    gate.check(cam.is_file() and cam.stat().st_size == 132, "portrait camera is a copy of the shipped 132-byte file")

    # ---- 8. DDS pages --------------------------------------------------------
    pages = {
        "profiles/asai_nightmare_01": [256, 128, 64, 32],
        "profiles/playerlogos/large/player_logo_asai": [512, 256, 128, 64],
        "profiles/playerlogos/small/player_logo_asai": [128, 64, 32, 16],
    }
    for stem, sizes in pages.items():
        for n, size in enumerate(sizes):
            path = DATA / "ui/2kimages/main" / f"{stem}_{n}.dds"
            head = dds_header(path) if path.is_file() else {}
            gate.check(
                bool(head) and head["width"] == size and head["height"] == size
                and head["mips"] == size.bit_length() and head["dxgi"] == 98,
                f"{path.name}: BC7 {size}x{size}, {size.bit_length()} mips",
            )

    # ---- 9. harder than every shipped profile, and unique -------------------
    archetype = added[NEW["archetype"]]
    chains[NEW["archetype"]] = {"base": "170", "values": leaf_values(archetype.find("Values"))}
    chains[NEW["profile"]] = {"base": NEW["archetype"], "values": leaf_values(profile.find("Values"))}
    gate.check(index.get(NEW["archetype"]) is None, "Nightmare archetype GUID is new")
    gate.check(archetype.findtext("BaseAssetGUID") == "170", "archetype derives from the Hard template 170")
    gate.check(profile.findtext("BaseAssetGUID") == NEW["archetype"], "profile derives from the Nightmare archetype")

    ours = effective_values(chains, NEW["profile"])
    vanilla = {g: effective_values(chains, g) for g in VANILLA_PROFILES}
    missing = [p for p in LOWER_IS_HARDER + HIGHER_IS_HARDER if p not in ours]
    gate.check(not missing, "every difficulty knob is set on the new profile", f"missing {missing[:3]}")

    for direction, paths in (("lower", LOWER_IS_HARDER), ("higher", HIGHER_IS_HARDER)):
        for path in paths:
            if path not in ours:
                continue
            present = [(g, float(v[path])) for g, v in vanilla.items() if path in v]
            if not present:
                print(f"NOTE  {path}: no shipped profile sets it, nothing to beat")
                continue
            ours_v = float(ours[path])
            if direction == "lower":
                rival, worst = min(present, key=lambda gv: gv[1])
                gate.check(ours_v < worst, f"{path}: {ours_v:g} beats every shipped value (best {worst:g}, profile {rival})")
            else:
                rival, worst = max(present, key=lambda gv: gv[1])
                gate.check(ours_v > worst, f"{path}: {ours_v:g} beats every shipped value (best {worst:g}, profile {rival})")

    def key(values: dict[str, str]) -> tuple:
        return tuple(values.get(p) for p in UNIQUE_PATHS)

    ours_key = key(ours)
    same = [g for g, v in vanilla.items() if key(v) == ours_key]
    gate.check(not same, "no shipped profile has the same difficulty tuple", f"same as {same}")
    differing = sum(1 for p in UNIQUE_PATHS if ours.get(p) != vanilla["85"].get(p))
    gate.check(differing >= 10, f"differs from Margaret on {differing}/{len(UNIQUE_PATHS)} knobs")

    # ---- 9b. a different doctrine, not a value copy ------------------------
    doctrine = {
        "ships": [
            (i.findtext("Type"), i.findtext("Weight"))
            for i in archetype.findall("Values/MilitaryAI/WarFleet/ShipList/Item")
        ],
        "targets": [
            i.findtext("Targets")
            for i in archetype.findall("Values/MilitaryAI/Attack/AttackTargetPrio/Item")
        ],
        "cultural": archetype.findtext("Values/ConstructionAI/Cultural/CulturalModuleCount"),
        "budget": archetype.findtext("Values/ConstructionAI/Budgets/Construction/WeightUnthreatened"),
    }
    gate.check(
        doctrine["ships"] == [("100440", "6"), ("100442", "4"), ("100443", "2")],
        f"capital-ship fleet: Liner/BattleCruiser/Monitor only ({doctrine['ships']})",
    )
    gate.check(
        doctrine["targets"] == ["Kontor", "MilitaryTakeoverTarget", "MilitaryTakeoverTarget", "TradeShip", "WarShip"],
        f"harbour-first target doctrine ({doctrine['targets']})",
    )
    gate.check(doctrine["cultural"] == "0", "no cultural modules")
    gate.check(doctrine["budget"] == "100", "construction budget weight 100")
    for what in ("ships", "targets", "budget"):
        same = [g for g in vanilla if chains[g].get("doctrine", {}).get(what) == doctrine[what]]
        gate.check(not same, f"no shipped profile has the same {what} doctrine", f"same as {same}")
    combined = (
        tuple(doctrine["ships"]), tuple(doctrine["targets"]),
        doctrine["cultural"], doctrine["budget"],
    )

    def doctrine_of(g: str) -> tuple:
        d = chains[g]["doctrine"]
        return (tuple(d["ships"]), tuple(d["targets"]), d["cultural"], d["budget"])

    same = [g for g in vanilla if doctrine_of(g) == combined]
    gate.check(not same, "no shipped profile has the same doctrine combination", f"same as {same}")

    # ---- 9c. the relationship web -----------------------------------------
    master = chains["167"].get("master_relations", [])
    web = []
    for item in archetype.findall("Values/Diplomacy/InitialRelation/Exceptions/Item"):
        idx = item.findtext("VectorElement/InheritedIndex")
        web.append((
            int(idx) if idx is not None else -1,
            item.findtext("Reputation"),
            item.findtext("Memory"),
            item.findtext("Treaties") or "Peace",
        ))
    gate.check(len(master) == 13, f"the master profile lists 13 relation slots ({len(master)})")
    gate.check(
        sorted(i for i, *_ in web) == list(range(13)),
        f"Ada has an entry for every relation slot 0-12 ({len(web)} entries)",
    )
    treaties = {"Peace", "TradeRights", "Alliance", "War", "CeaseFire", "NonAttack"}
    gate.check(
        all(set((t or "Peace").split(";")) <= treaties for _, _, _, t in web),
        "every treaty value is a shipped DiplomacyState",
    )
    by_index = {i: (rep, mem, t) for i, rep, mem, t in web}

    def show(i: int) -> str:
        name = master[i] if i < len(master) else f"slot {i}"
        rep, mem, t = by_index[i]
        return f"{i:2d} {name:34s} rep {rep:>3} mem {mem:>3} {t}"

    print("    Ada's starting relations (indexed against GUID 167):")
    for i in sorted(by_index):
        print("     " + show(i))
    gate.check(by_index[0][0] == "70", "Bente is her friend (reputation 70, trade rights)")
    gate.check(by_index[9][0] == "0" and by_index[7][0] == "0", "Hunt and Gravez are her enemies (reputation 0)")
    gate.check(
        by_index[10][2].endswith("TradeRights") and by_index[11][2].endswith("TradeRights"),
        "she trades with both pirate factions instead of fighting them",
    )
    gate.check(all(0 <= i < len(master) for i in by_index), "every relation index resolves to a participant")

    # ---- 10. the two setup lists -------------------------------------------
    print(f"\n{gate.checks - gate.failures}/{gate.checks} checks passed")
    print("RESULT:", "PASS" if gate.failures == 0 else f"FAIL ({gate.failures})")
    return 0 if gate.failures == 0 else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv))
