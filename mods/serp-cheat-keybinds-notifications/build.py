"""Build 'Cheat Keybinds (Serp) with Character Notifications'.

One command rebuilds the whole mod from Serp's base mod + the game's own data:

    python build.py                 # build into this folder
    python build.py --install       # build, then copy into the game's mods folder
    python build.py --serp <dir>    # merge a different base version (e.g. 1.15.0)

Inputs
  * base mod  : mods\\-Cheat Keybinds (Serp)   (assets.xml, Lua, texts)
  * game data : source_xml_anno117\\assets.xml (for icon paths + validation input)
  * tools     : RdaConsole.exe (read DDS), texconv.exe (DDS->PNG), xmltest.exe (validate)

Output
  data/base/config/export/assets.xml   part 1 (Serp verbatim) + part 2 (notifications)
  data/base/config/gui/texts_*.xml     12 languages, Serp's texts + our 58 lines
  data/cheatkeybinds_serp.lua          Serp's Lua + ConfirmNotificationGUIDs
  data/ui/cheatnotifications/icons/*.png   15 framed icons
  modinfo.json, README.md
"""
import argparse, json, os, re, shutil, subprocess, sys
import xml.etree.ElementTree as ET
from xml.sax.saxutils import escape

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"
SOURCE_XML = (r"C:\Users\vadim\OneDrive\Documents\All Projects\ALL PROJECTS ANNO GAME RELATED"
              r"\AnnoAssets Update 3.0 & Quality-of-Life Features\Anno117\source_xml_anno117")
RD = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
TEX = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\texconv.exe"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
CACHE = os.path.join(os.environ.get("TEMP", "."), "anno117-cheatnotif-icons")

NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
ANCHOR = "31973"
PT_TEMPLATE = "Participant Narrative Character (Can Not Own Objects)"
TEXT_DESC = 1500003001
TEXT_CONF = 1500003101
TRIG_CONF = 1500001601
CONTENT = 0.72

# Composition rule taken from the shipped 2D portraits (8 measured at 1024x1024):
#   subject alpha bbox -> height 0.786..0.856 (median 0.802), bottom edge 0.999,
#   horizontal centre 0.468..0.561 (median 0.508).
# So: bottom-aligned, 80 % of the canvas tall, horizontally centred. No pre-squash -
# the game stretches the slot (1.196) for its own portraits exactly the same way.
PORTRAIT_HEIGHT = 0.802

# 3D-portrait prototype: one cheat gets a real Portrait/Object model instead of a texture,
# so the engine renders it with characternotification.portraitcam like a character.
# 3D-portrait route closed (2026-11-14): Portrait/Object accepts only a Filename (no scale or
# offset), and the portrait camera is framed for the ~11.8-unit character bust models
# (advisor cfg: centre y 2.19, extent 5.89). A shipped prop such as the emperor statue is
# 2.3 units at y 1.02, i.e. ~1/5 size and far below the camera target (y 5.63), so it cannot
# fill the medallion. Kept for the record.
THREED_OFF = {
    "index": 12,   # 0-based: cheat 13, emperor reputation
    "model": "data/base/graphics/library/modular_level_kits/juliana_island/statue_emperor_gold_01.cfg",
    "portrait": 1500001801,
    "profile": 1500001851,
}
THREED = None

# hand-authored language files that replace the generated ones (same id scheme); kept outside
# the mod folder so they are not shipped
OVERRIDE = {"texts_english.xml": "../serp-cheat-keybinds-notifications-src/texts_english_corrected.xml"}

CHEATS = [
    ("1500001201", "1500001221", "Muenzen", "coins"),
    ("1500001202", "1500001222", "Alle Gueter", "goods"),
    ("1500001203", "1500001223", "Arbeitskraefte", "workforce"),
    ("1500001204", "1500001224", "Bauen ohne Materialpruefung", "build"),
    ("1500001205", "1500001225", "Ausbauen ohne Voraussetzungen", "upgrade"),
    ("1500001206", "1500001226", "Fabrik-Fruchtbarkeit", "fertility"),
    ("1500001207", "1500001227", "Schiff/Einheit fertigstellen", "ship"),
    ("1500001208", "1500001228", "Monument-Bauphase", "monument"),
    ("1500001209", "1500001229", "Forschung abschliessen/abbrechen", "research"),
    ("1500001210", "1500001230", "Alle Forschung", "researchall"),
    ("1500001211", "1500001231", "Zufaellige Items", "items"),
    ("1500001212", "1500001232", "Fremdes Objekt/Insel uebernehmen", "takeover"),
    ("1500001252", "1500001254", "Kaiserruf", "emperor"),
    ("1500001253", "1500001255", "Diplomatie-Cooldowns", "diplomacy"),
]

FAILURES = [
    ("1500001213", "1500001243", -1),
    ("1500001214", "1500001244", -1),
    ("1500001260", "1500001280", 1),
    ("1500001261", "1500001281", 2),
    ("1500001262", "1500001282", 10),
    ("1500001263", "1500001283", -1),
    ("1500001264", "1500001284", 5),
    ("1500001265", "1500001285", 6),
    ("1500001266", "1500001286", 7),
    ("1500001267", "1500001287", -1),
    ("1500001268", "1500001288", 8),
    ("1500001269", "1500001289", 11),
    ("1500001270", "1500001290", -1),
    ("1500001271", "1500001291", 12),
    ("1500001272", "1500001292", 13),
    ("1500001273", "1500001293", 2),
]
FAIL_ICON = ("warning", "Warnung")

# per cheat (1-based index): the Lua reasons its function can return
FAIL_REASONS = {
    2: ["goods_area"],
    3: ["workforce_area", "workforce_unavailable"],
    6: ["selection_missing", "factory_selection", "foreign_selection"],
    7: ["selection_missing", "recruitment_selection", "foreign_selection"],
    8: ["selection_missing", "monument_selection", "foreign_selection"],
    9: ["research_empty"],
    11: ["items_area"],
    12: ["selection_missing", "foreign_selection", "takeover_owned"],
    13: ["participant_missing", "emperor_missing"],
    14: ["participant_missing", "diplomacy_missing"],
}
REASON_TEXT = {
    "goods_area": 1500001280,
    "workforce_area": 1500001281,
    "items_area": 1500001282,
    "selection_missing": 1500001283,
    "factory_selection": 1500001284,
    "recruitment_selection": 1500001285,
    "monument_selection": 1500001286,
    "foreign_selection": 1500001287,
    "research_empty": 1500001288,
    "takeover_owned": 1500001289,
    "participant_missing": 1500001290,
    "emperor_missing": 1500001291,
    "diplomacy_missing": 1500001292,
    "workforce_unavailable": 1500001293,
    "generic": 1500001243,
}
FAIL_TRIG = 1500001701      # 4 slots per cheat (generic + up to 3 reasons)
FAIL_TEXT = 1500003201


def fail_assets():
    out = []
    for i in range(1, len(CHEATS) + 1):
        slots = ["generic"] + FAIL_REASONS.get(i, [])
        for k, reason in enumerate(slots):
            out.append((i, reason, FAIL_TRIG + (i - 1) * 4 + k, FAIL_TEXT + (i - 1) * 4 + k))
    return out


FAIL_ASSETS = fail_assets()

# icon key -> Icon asset GUID used by the selection toast (vanilla notification icons)
ICON_ASSET = {
    "coins": "38172",        # Icon Attribute Income
    "goods": "501934",       # All Goods Icon
    "workforce": "38966",    # Icon Attribute Population
    "build": "500271",       # Construction (tools)
    "upgrade": "29282",      # Icon Upgrade (arrow up)
    "fertility": "151458",   # Missing Fertility
    "ship": "501372",        # Noti Ship Icon
    "monument": "501377",    # Noti Monument Icon
    "research": "126203",    # Tech Effect Icon
    "researchall": "37766",  # Tech Icon Gate (eureka)
    "items": "68768",        # Governor Request Gift
    "takeover": "501358",    # Noti Hostile Takeover Icon
    "emperor": "501355",     # Noti Attractiveness Icon (lyre)
    "diplomacy": "501369",   # Noti Diplomacy Icon (sealed letter)
    "warning": "501362",     # Noti Generic Warning Icon
}

# icon key -> shipped texture (the file the asset's IconFilename resolves to)
ICON_DDS = {
    "coins":       "data/ui/2kimages/main/3dicons/narative_item/icon_coin_0.dds",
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
    "emperor":     "data/ui/2kimages/main/icons/icon_attractiveness_0.dds",
    "diplomacy":   "data/ui/4k/base/icon_content/sidequest/icon_3d_sidequest_sealed_letter_0.dds",
    "warning":     "data/ui/4k/base/icon_content/generic/icon_2d_warning_0.dds",
}

# per language: (selected, normal-done, alternative-done, no-alt-head, no-alt-body, failed)
MARKER = {
    "texts_brazilian.xml": ("Selecionado.", "Ação principal executada.", "Ação alternativa executada.",
                            "Nenhuma ação alternativa disponível.",
                            "Nada foi executado. Pressione Alt+V para executar a ação principal.",
                            "O cheat não foi executado."),
    "texts_english.xml": ("Selected.", "Primary action executed.", "Alternate action executed.",
                          "No alternate action is available.",
                          "Nothing was executed. Press Alt+V to run the primary action instead.",
                          "The cheat was not executed."),
    "texts_french.xml": ("Sélectionné.", "Action principale exécutée.", "Action alternative exécutée.",
                         "Aucune action alternative disponible.",
                         "Rien n'a été exécuté. Appuyez sur Alt+V pour exécuter l'action principale.",
                         "Le cheat n'a pas été exécuté."),
    "texts_german.xml": ("Ausgewählt.", "Hauptaktion ausgeführt.", "Alternativaktion ausgeführt.",
                         "Keine Alternativaktion verfügbar.",
                         "Es wurde nichts ausgeführt. Drücke Alt+V, um stattdessen die Hauptaktion auszuführen.",
                         "Der Cheat wurde nicht ausgeführt."),
    "texts_italian.xml": ("Selezionato.", "Azione principale eseguita.", "Azione alternativa eseguita.",
                          "Nessuna azione alternativa disponibile.",
                          "Non è stato eseguito nulla. Premi Alt+V per eseguire l'azione principale.",
                          "Il cheat non è stato eseguito."),
    "texts_japanese.xml": ("選択中。", "通常アクションを実行しました。", "代替アクションを実行しました。",
                           "代替アクションはありません。",
                           "何も実行されていません。通常アクションは Alt+V です。",
                           "チートは実行されませんでした。"),
    "texts_korean.xml": ("선택됨.", "기본 동작을 실행했습니다.", "대체 동작을 실행했습니다.",
                         "대체 동작이 없습니다.",
                         "아무것도 실행되지 않았습니다. 기본 동작은 Alt+V입니다.",
                         "치트가 실행되지 않았습니다."),
    "texts_polish.xml": ("Wybrano.", "Wykonano akcję główną.", "Wykonano akcję alternatywną.",
                         "Brak akcji alternatywnej.",
                         "Nic nie wykonano. Naciśnij Alt+V, aby wykonać akcję główną.",
                         "Cheat nie został wykonany."),
    "texts_russian.xml": ("Выбрано.", "Основное действие выполнено.", "Альтернативное действие выполнено.",
                          "Альтернативное действие недоступно.",
                          "Ничего не выполнено. Нажмите Alt+V, чтобы выполнить основное действие.",
                          "Чит не выполнен."),
    "texts_simplified_chinese.xml": ("已选择。", "已执行主要操作。", "已执行替代操作。",
                                     "没有可用的替代操作。",
                                     "未执行任何操作。按 Alt+V 执行主要操作。",
                                     "作弊未执行。"),
    "texts_spanish.xml": ("Seleccionado.", "Acción principal ejecutada.", "Acción alternativa ejecutada.",
                          "No hay acción alternativa disponible.",
                          "No se ejecutó nada. Pulsa Alt+V para ejecutar la acción principal.",
                          "El truco no se ejecutó."),
    "texts_traditional_chinese.xml": ("已選擇。", "已執行主要操作。", "已執行替代操作。",
                                      "沒有可用的替代操作。",
                                      "未執行任何操作。按 Alt+V 執行主要操作。",
                                      "作弊未執行。"),
}

# short cheat names, one list per language (same order as CHEATS)
NAMES = {
    "texts_brazilian.xml": ["Moedas", "Todas as mercadorias", "Mão de obra", "Ignorar requisitos de materiais",
                            "Permitir melhorias", "Fertilidade da fábrica", "Concluir recrutamento",
                            "Avançar monumento", "Pesquisa atual", "Toda a pesquisa", "Itens aleatórios",
                            "Mudar propriedade", "Reputação imperial", "Tempos de diplomacia"],
    "texts_english.xml": ["Coins", "All goods", "Workforce", "Ignore building material requirements", "Allow upgrades",
                          "Factory fertility", "Complete recruitment", "Advance monument", "Current research",
                          "All research", "Random items", "Change ownership", "Emperor reputation",
                          "Diplomacy cooldowns"],
    "texts_french.xml": ["Pièces", "Toutes les marchandises", "Main-d'œuvre", "Ignorer les exigences de matériaux",
                         "Autoriser les améliorations", "Fertilité de l'usine", "Terminer le recrutement",
                         "Avancer le monument", "Recherche en cours", "Toutes les recherches",
                         "Objets aléatoires", "Changer de propriétaire", "Réputation impériale",
                         "Délais de diplomatie"],
    "texts_german.xml": ["Münzen", "Alle Güter", "Arbeitskräfte", "Baumaterial-Anforderungen ignorieren", "Ausbauten erlauben",
                         "Fabrik-Fruchtbarkeit", "Rekrutierung abschließen", "Monument voranbringen",
                         "Aktuelle Forschung", "Alle Forschung", "Zufällige Items", "Eigentümer wechseln",
                         "Kaiserruf", "Diplomatie-Cooldowns"],
    "texts_italian.xml": ["Monete", "Tutte le merci", "Manodopera", "Ignora i requisiti dei materiali",
                          "Consenti miglioramenti", "Fertilità della fabbrica", "Completa il reclutamento",
                          "Avanza il monumento", "Ricerca attuale", "Tutte le ricerche", "Oggetti casuali",
                          "Cambia proprietà", "Reputazione imperiale", "Tempi di diplomazia"],
    "texts_japanese.xml": ["コイン", "全商品", "労働力", "建材要件を無視", "アップグレードを許可",
                           "工場の肥沃度", "徴兵を完了", "モニュメントを進める", "現在の研究",
                           "すべての研究", "ランダムアイテム", "所有権を変更", "皇帝の評判",
                           "外交クールダウン"],
    "texts_korean.xml": ["코인", "모든 상품", "노동력", "건축 자재 요구 무시", "업그레이드 허용",
                         "공장 비옥도", "모집 완료", "기념물 진행", "현재 연구", "모든 연구",
                         "무작위 아이템", "소유권 변경", "황제 평판", "외교 쿨다운"],
    "texts_polish.xml": ["Monety", "Wszystkie towary", "Siła robocza", "Ignoruj wymagania materiałowe",
                         "Zezwalaj na ulepszenia", "Żyzność fabryki", "Ukończ rekrutację",
                         "Rozbuduj monument", "Bieżące badania", "Wszystkie badania", "Losowe przedmioty",
                         "Zmień właściciela", "Reputacja cesarska", "Czas odnowienia dyplomacji"],
    "texts_russian.xml": ["Монеты", "Все товары", "Рабочая сила", "Игнорировать требования к материалам",
                          "Разрешить улучшения", "Плодородие фабрики", "Завершить набор",
                          "Продвинуть монумент", "Текущее исследование", "Все исследования",
                          "Случайные предметы", "Сменить владельца", "Императорская репутация",
                          "Задержки дипломатии"],
    "texts_simplified_chinese.xml": ["金币", "所有货物", "劳动力", "忽略建材要求", "允许升级",
                                     "工厂肥力", "完成招募", "推进纪念碑", "当前研究", "所有研究",
                                     "随机物品", "更改所有權", "皇帝声望", "外交冷却"],
    "texts_spanish.xml": ["Monedas", "Todas las mercancías", "Mano de obra", "Ignorar requisitos de materiales",
                          "Permitir mejoras", "Fertilidad de la fábrica", "Completar reclutamiento",
                          "Avanzar monumento", "Investigación actual", "Toda la investigación",
                          "Objetos aleatorios", "Cambiar propiedad", "Reputación imperial",
                          "Tiempos de diplomacia"],
    "texts_traditional_chinese.xml": ["金幣", "所有貨物", "勞動力", "忽略建材要求", "允許升級",
                                      "工廠肥力", "完成招募", "推進紀念碑", "目前研究", "所有研究",
                                      "隨機物品", "變更所有權", "皇帝聲望", "外交冷卻"],
}

# cheats whose Lua function really branches on the `alternative` flag
HAS_ALT = {"coins", "goods", "workforce", "research", "researchall", "emperor"}


def split_direction(line):
    """'Coins: +100,000 / -100,000' -> ('Coins: +100,000', 'Coins: -100,000', '+100,000', '-100,000').

    Only lines with a 'prefix: a / b' shape are split; free-form lines are kept
    whole so no half sentence is produced ('Increase / decrease workforce').
    """
    if ": " in line and " / " in line:
        prefix, rest = line.split(": ", 1)
        if " / " in rest:
            a, b = rest.split(" / ", 1)
            return prefix + ": " + a.strip(), prefix + ": " + b.strip(), a.strip(), b.strip()
    return line, line, line, line


def icon_path(key):
    return "data/ui/cheatnotifications/icons/%s.png" % key


def build_icons(keys, outdir):
    from PIL import Image
    os.makedirs(CACHE, exist_ok=True)
    os.makedirs(outdir, exist_ok=True)
    todo = []
    for key in keys:
        png = os.path.join(CACHE, key + ".png")
        if not os.path.exists(png):
            dds = os.path.join(CACHE, key + ".dds")
            subprocess.run([RD, "read", GAME, ICON_DDS[key], dds], capture_output=True, check=True)
            subprocess.run([TEX, "-y", "-f", "BC7_UNORM", "-ft", "png", "-o", CACHE, dds],
                           capture_output=True, check=True)
        todo.append((key, png))
    for key, png in todo:
        # Characters are 3D renders that fill the coin; a 2D texture cannot (its slot is
        # smaller and higher). The game's own 2D characters (8 shipped portraits) are
        # composed: subject 80.2 % of the canvas tall, bottom-aligned, horizontally centred.
        # Apply exactly that - no pre-squash, no manual offset.
        im = Image.open(png).convert("RGBA")
        import numpy as np
        ys, xs = np.where(np.asarray(im)[:, :, 3] > 16)
        im = im.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))
        f = (512.0 * PORTRAIT_HEIGHT) / max(im.size)
        im = im.resize((max(1, round(im.width * f)), max(1, round(im.height * f))), Image.LANCZOS)
        canvas = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
        canvas.paste(im, ((512 - im.width) // 2, 512 - im.height), im)
        canvas.save(os.path.join(outdir, key + ".png"), "PNG", optimize=True)


def build(serp_dir, out_dir, install=False):
    van_path = os.path.join(SOURCE_XML, "assets.xml")
    if not os.path.exists(van_path):
        sys.exit("missing source xml: " + van_path)
    van = ET.parse(van_path).getroot()

    serp_assets = os.path.join(serp_dir, "data", "base", "config", "export", "assets.xml")
    gui_src = os.path.join(serp_dir, "data", "base", "config", "gui")
    lua_src = os.path.join(serp_dir, "data", "cheatkeybinds_serp.lua")
    for p in (serp_assets, gui_src, lua_src):
        if not os.path.exists(p):
            sys.exit("missing in base mod: " + p)

    entries = list(CHEATS) + [(None, None, FAIL_ICON[1], FAIL_ICON[0])]

    # ---- part 2 xml -------------------------------------------------------
    x = ["", "  <!-- ================================================================ -->",
         "  <!-- Part 2 (vadim): character notifications.                             -->",
         "  <!-- Selection shows the description; execution shows a confirmation.     -->",
         "  <!-- ================================================================ -->", ""]
    x += ["  <!-- icon portraits (2D) -->", ""]
    for i, (trig, txt, lab, key) in enumerate(entries):
        x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
              "    <Asset>", "      <Template>Portrait</Template>", "      <Values>", "        <Standard>",
              "          <GUID>%s</GUID>" % (1500001401 + i),
              "          <Name>Cheat Icon Portrait %02d (%s)</Name>" % (i + 1, lab),
              "          <IconFilename>%s</IconFilename>" % icon_path(key),
              "        </Standard>", "        <Portrait />", "        <Object><Variations /></Object>",
              "        <Locked><DefaultLockedState>1</DefaultLockedState><VisibleWhenLocked>1</VisibleWhenLocked></Locked>",
              "        <OwnershipLostReplacement />", "      </Values>", "    </Asset>", "  </ModOp>", ""]
    x += ["  <!-- participants used as notification Profile -->", ""]
    for i, (trig, txt, lab, key) in enumerate(entries):
        x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
              "    <Asset>", "      <Template>%s</Template>" % PT_TEMPLATE, "      <Values>", "        <Standard>",
              "          <GUID>%s</GUID>" % (1500001451 + i),
              "          <Name>Cheat Icon Participant %02d (%s)</Name>" % (i + 1, lab),
              "          <IconFilename>%s</IconFilename>" % icon_path(key),
              "        </Standard>", "        <Text />", "        <Participant>",
              "          <Portrait>%s</Portrait>" % (1500001401 + i),
              "          <CompanyIcon>152645</CompanyIcon>", "          <DefaultColor>91314</DefaultColor>",
              "        </Participant>", "        <ParticipantMessageObject />", "        <Locked />",
              "      </Values>", "    </Asset>", "  </ModOp>", ""]

    if THREED:
        x += ["  <!-- 3D portrait prototype -->", ""]
        x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
              "    <Asset>", "      <Template>Portrait</Template>", "      <Values>", "        <Standard>",
              "          <GUID>%d</GUID>" % THREED["portrait"],
              "          <Name>Cheat 3D Portrait (emperor statue)</Name>",
              "          <IconFilename>%s</IconFilename>" % icon_path(CHEATS[THREED["index"]][3]),
              "        </Standard>",
              "        <Portrait><PortraitColor>Beige</PortraitColor></Portrait>",
              "        <Object><Variations><Item><Filename>%s</Filename></Item></Variations></Object>" % THREED["model"],
              "        <Locked><DefaultLockedState>1</DefaultLockedState><VisibleWhenLocked>1</VisibleWhenLocked></Locked>",
              "        <OwnershipLostReplacement />",
              "      </Values>", "    </Asset>", "  </ModOp>", ""]
        x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
              "    <Asset>", "      <Template>%s</Template>" % PT_TEMPLATE, "      <Values>", "        <Standard>",
              "          <GUID>%d</GUID>" % THREED["profile"],
              "          <Name>Cheat 3D Participant (emperor statue)</Name>",
              "          <IconFilename>%s</IconFilename>" % icon_path(CHEATS[THREED["index"]][3]),
              "        </Standard>", "        <Text />", "        <Participant>",
              "          <Portrait>%d</Portrait>" % THREED["portrait"],
              "          <CompanyIcon>152645</CompanyIcon>", "          <DefaultColor>91314</DefaultColor>",
              "        </Participant>", "        <ParticipantMessageObject />", "        <Locked />",
              "      </Values>", "    </Asset>", "  </ModOp>", ""]

    def values(profile, text):
        return ["              <CharacterNotification>",
                "                <Profile>%s</Profile>" % profile,
                "                <IsArchivable>0</IsArchivable>",
                "              </CharacterNotification>",
                "              <BaseNotification>",
                "                <NotificationText>%s</NotificationText>" % text,
                "                <NotificationTopic>Progress</NotificationTopic>",
                "                <NotificationPriority>-1</NotificationPriority>",
                "                <NotificationBlockingTime>0</NotificationBlockingTime>",
                "                <NotificationGroupBlockingTime>0</NotificationGroupBlockingTime>",
                "                <ReEnterQueueIfInterrupted>0</ReEnterQueueIfInterrupted>",
                "                <NotificationQueueTimeoutOverwrite>0</NotificationQueueTimeoutOverwrite>",
                "                <IsUnique>1</IsUnique>",
                "              </BaseNotification>",
                "              <NotificationSubtitle />"]

    x += ["  <!-- execution confirmations (normal / alternative) -->", ""]
    for i, (trig, txt, lab, key) in enumerate(CHEATS):
        prof = THREED["profile"] if (THREED and i == THREED["index"]) else (1500001451 + i)
        for d in (0, 1):
            x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
                  "    <Asset>", "      <Template>Trigger</Template>", "      <Values>",
                  "        <Standard>",
                  "          <GUID>%s</GUID>" % (TRIG_CONF + 2 * i + d),
                  "          <Name>Cheat confirmation %d (%s)</Name>" % (i + 1, "normal" if d == 0 else "alternative"),
                  "        </Standard>",
                  "        <Trigger>",
                  "          <TriggerCondition>",
                  "            <Template>ConditionAlwaysTrue</Template>",
                  "            <Values><Condition /><ConditionAlwaysTrue /></Values>",
                  "          </TriggerCondition>",
                  "          <TriggerActions><Item><TriggerAction>",
                  "            <Template>ActionNotification</Template>",
                  "            <Values><Action /><ActionNotification>",
                  "              <Notification>",
                  "                <Template>CharacterNotification</Template>",
                  "                <Values>"] + values(prof, TEXT_CONF + 2 * i + d) + [
                  "              </Values>",
                  "              </Notification>",
                  "            </ActionNotification></Values>",
                  "          </TriggerAction></Item></TriggerActions>",
                  "        </Trigger>",
                  "        <TriggerSetup><AutoRegisterTrigger>0</AutoRegisterTrigger><UsedBySecondParties>0</UsedBySecondParties></TriggerSetup>",
                  "      </Values>", "    </Asset>", "  </ModOp>", ""]

    def desc_block(trig, profile, text):
        return ['  <!-- %s -->' % trig,
                '  <ModOp Type="replace" GUID="%s" Path="%s/Template">' % (trig, NOTIF),
                "    <Template>CharacterNotification</Template>", "  </ModOp>",
                '  <ModOp Type="replace" GUID="%s" Path="%s/Values/SideNotification">' % (trig, NOTIF),
                "    <CharacterNotification>",
                "      <Profile>%s</Profile>" % profile,
                "      <IsArchivable>0</IsArchivable>",
                "    </CharacterNotification>", "  </ModOp>",
                '  <ModOp Type="replace" GUID="%s" Path="%s/Values/BaseNotification/NotificationText">' % (trig, NOTIF),
                "    <NotificationText>%s</NotificationText>" % text, "  </ModOp>", ""]

    x += ["  <!-- selection: compact toast (Serp's SideNotification kept, only the text changes) -->", ""]
    for i, (trig, txt, lab, key) in enumerate(CHEATS):
        x += ['  <!-- %s -->' % trig,
              '  <ModOp Type="replace" GUID="%s" Path="%s/Values/SideNotification/IconAsset">' % (trig, NOTIF),
              "    <IconAsset>%s</IconAsset>" % ICON_ASSET[key],
              "  </ModOp>",
              '  <ModOp Type="replace" GUID="%s" Path="%s/Values/BaseNotification/NotificationText">' % (trig, NOTIF),
              "    <NotificationText>%s</NotificationText>" % (TEXT_DESC + i),
              "  </ModOp>", ""]
    x += ["  <!-- execution failures: character popup with the failed cheat's name and icon -->", ""]
    for ci, reason, guid, tid in FAIL_ASSETS:
        x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
              "    <Asset>", "      <Template>Trigger</Template>", "      <Values>",
              "        <Standard>",
              "          <GUID>%d</GUID>" % guid,
              "          <Name>Cheat failure %d (%s)</Name>" % (ci, reason),
              "        </Standard>",
              "        <Trigger>",
              "          <TriggerCondition>",
              "            <Template>ConditionAlwaysTrue</Template>",
              "            <Values><Condition /><ConditionAlwaysTrue /></Values>",
              "          </TriggerCondition>",
              "          <TriggerActions><Item><TriggerAction>",
              "            <Template>ActionNotification</Template>",
              "            <Values><Action /><ActionNotification>",
              "              <Notification>",
              "                <Template>CharacterNotification</Template>",
              "                <Values>"] + values(1500001451 + (ci - 1), tid) + [
              "              </Values>",
              "              </Notification>",
              "            </ActionNotification></Values>",
              "          </TriggerAction></Item></TriggerActions>",
              "        </Trigger>",
              "        <TriggerSetup><AutoRegisterTrigger>0</AutoRegisterTrigger><UsedBySecondParties>0</UsedBySecondParties></TriggerSetup>",
              "      </Values>", "    </Asset>", "  </ModOp>", ""]
    ours = "\n".join(x)

    serp_inner = open(serp_assets, encoding="utf-8").read()
    serp_inner = re.sub(r"^\s*<\?xml[^>]*\?>", "", serp_inner)
    serp_inner = re.sub(r"^\s*<ModOps>", "", serp_inner)
    serp_inner = re.sub(r"</ModOps>\s*$", "", serp_inner)
    combined = ('<?xml version="1.0" encoding="utf-8"?>\n<ModOps>\n'
                "  <!-- Part 1: base mod by Serp - unchanged. -->\n"
                "  <!-- Part 2: character notifications (vadim) - appended below. -->\n"
                + serp_inner + "\n" + ours + "\n</ModOps>\n")
    bad = [c for c in re.findall(r"<!--(.*?)-->", combined, re.S) if "--" in c]
    if bad:
        sys.exit("invalid XML comment (contains '--'): %r" % bad[0])
    ET.fromstring(combined)

    # ---- texts ------------------------------------------------------------
    def first_line(t):
        return t.split("\n", 1)[0].strip()

    files = {}
    for fname in sorted(os.listdir(gui_src)):
        if not (fname.startswith("texts_") and fname.endswith(".xml")):
            continue
        src = {e.findtext("LineId"): e.findtext("Text")
               for e in ET.parse(os.path.join(gui_src, fname)).getroot().iter("Text")}
        sel, ex, exalt, noalt1, noalt2, fail = MARKER[fname]
        names = NAMES[fname]
        lines = []
        for i, (trig, tid, lab, key) in enumerate(CHEATS):
            val = src.get(tid)
            if not val or "\n" not in val:
                sys.exit("%s: bad text %s" % (fname, tid))
            first = first_line(val)
            n_line, a_line, n_bare, a_bare = split_direction(first)
            name = names[i]
            if n_bare == first and first.startswith(name + ": "):
                n_bare = a_bare = first[len(name) + 2:].strip()
            has_alt = key in HAS_ALT
            lines.append((TEXT_DESC + i, "%s\n%s" % (name, sel)))
            lines.append((TEXT_CONF + 2 * i, "%s\n%s\n%s" % (name, n_bare, ex)))
            if has_alt:
                lines.append((TEXT_CONF + 2 * i + 1, "%s\n%s\n%s" % (name, a_bare, exalt)))
            else:
                lines.append((TEXT_CONF + 2 * i + 1, "%s\n%s\n%s" % (name, noalt1, noalt2)))
        for ci, reason, guid, tid in FAIL_ASSETS:
            val = src.get(str(REASON_TEXT[reason]))
            if not val or "\n" not in val:
                sys.exit("%s: bad failure text %s" % (fname, REASON_TEXT[reason]))
            lines.append((tid, "%s\n%s\n%s" % (names[ci - 1], val, fail)))
        body = ['  <ModOp Add="/TextExport/Texts[1]">']
        for lid, val in lines:
            body += ["    <Text>", "      <LineId>%d</LineId>" % lid,
                     "      <Text>%s</Text>" % escape(val), "    </Text>"]
        body.append("  </ModOp>")
        files[fname] = "\n".join(body)

    # ---- lua --------------------------------------------------------------
    lua = open(lua_src, encoding="utf-8").read()
    anchor = "    1500001252, 1500001253,\n  },\n"
    if anchor not in lua:
        sys.exit("base Lua changed: NotificationGUIDs block not found")
    rows = "\n".join("    {%d, %d}," % (TRIG_CONF + 2 * i, TRIG_CONF + 2 * i + 1) for i in range(len(CHEATS)))
    lua = lua.replace(anchor, anchor +
                      "  -- Execution confirmations, {normal, alternative} per cheat.\n"
                      "  ConfirmNotificationGUIDs = {\n" + rows + "\n  },\n", 1)

    no_alt_idx = [i + 1 for i, (t, x, lab, key) in enumerate(CHEATS) if key not in HAS_ALT]
    no_alt_rows = ", ".join("[%d] = true" % i for i in no_alt_idx)
    lua = lua.replace(anchor, anchor +
                      "  -- Cheats whose function ignores the alternative flag: Alt+G does nothing.\n"
                      "  NoAlternative = { " + no_alt_rows + " },\n", 1)

    by_cheat = {}
    for ci, reason, guid, tid in FAIL_ASSETS:
        by_cheat.setdefault(ci, []).append((reason, guid))
    fail_rows = []
    for ci in sorted(by_cheat):
        pair_txt = ", ".join("%s = %d" % (r, g) for r, g in by_cheat[ci])
        fail_rows.append("    [%d] = { %s }," % (ci, pair_txt))
    lua = lua.replace(anchor, anchor +
                      "  -- Per-cheat failure notifications, keyed by the Lua reason string.\n"
                      "  FailureGUIDs = {\n" + "\n".join(fail_rows) + "\n  },\n", 1)
    old = "    notify(CheatKeybinds_Serp.NotificationGUIDs[index])\n  end"
    if old not in lua:
        sys.exit("base Lua changed: success notify line not found")
    lua = lua.replace(old, "    notify(CheatKeybinds_Serp.ConfirmNotificationGUIDs[index][alternative and 2 or 1])\n  end", 1)

    fail_old = "    notify(CheatKeybinds_Serp.FailureNotificationGUIDs[reason] or 1500001213)"
    if fail_old not in lua:
        sys.exit("base Lua changed: failure notify line not found")
    lua = lua.replace(fail_old,
                      "    local failGuid = CheatKeybinds_Serp.FailureGUIDs[index]\n"
                      "    notify((failGuid and (failGuid[reason] or failGuid.generic)) or 1500001213)", 1)

    err_old = "    notify(1500001214)"
    if err_old not in lua:
        sys.exit("base Lua changed: error notify line not found")
    lua = lua.replace(err_old,
                      "    local failGuid = CheatKeybinds_Serp.FailureGUIDs[index]\n"
                      "    notify((failGuid and failGuid.generic) or 1500001214)", 1)

    # ---- runtime calculation probe (written to the log / console) ----------
    probe = '''-- Live probes for the execution log. Every call is pcall-wrapped so a changed
-- game API can never break a cheat.
local function probeValue(index)
  local ok, value = pcall(function()
    if index == 1 then
      local pa = Economy.MetaStorage:GetStorageAmount(1010017)
      return pa and pa.Amount
    elseif index == 3 then
      local list = AreaWorkforce.Workforces
      if not list then return nil end
      local sum = 0
      for _, entry in pairs(list) do sum = sum + (entry.ValueAsFloat or 0) end
      return sum
    end
    return nil
  end)
  if ok then return value end
  return nil
end

local function probeState(index)
  local ok, value = pcall(function()
    if index == 4 then return Cheat.GlobalCheats.IgnoreBuildingCosts end
    return nil
  end)
  if ok then return value end
  return nil
end

'''
    gamed = "function CheatKeybinds_Serp.GameLoaded()"
    if gamed not in lua:
        sys.exit("base Lua changed: GameLoaded not found")
    lua = lua.replace(gamed, probe + gamed, 1)

    pcall_line = "  local ok, result, reason = pcall(CheatKeybinds_Serp.Cheats[index], alternative)"
    if pcall_line not in lua:
        sys.exit("base Lua changed: pcall line not found")
    guard = '''  if alternative and CheatKeybinds_Serp.NoAlternative[index] then
    print("CheatKeybinds_Serp no alternative: " .. index .. " (nothing executed)")
    notify(CheatKeybinds_Serp.ConfirmNotificationGUIDs[index][2])
    return
  end
'''
    lua = lua.replace(pcall_line, guard + "  local before = probeValue(index)\n" + pcall_line, 1)

    done_print = '    print("CheatKeybinds_Serp executed: " .. index .. " (" .. direction .. ")")'
    if done_print not in lua:
        sys.exit("base Lua changed: executed print not found")
    calc = '''    local after = probeValue(index)
    if before ~= nil and after ~= nil then
      print(string.format("CheatKeybinds_Serp #%02d | %s", index, direction))
      print("  before: " .. tostring(before))
      print("  after:  " .. tostring(after))
      print("  delta:  " .. tostring(after - before))
    end
    local state = probeState(index)
    if state ~= nil then
      print("CheatKeybinds_Serp #" .. index .. " | state after: " .. tostring(state))
    end
'''
    lua = lua.replace(done_print, calc + done_print, 1)

    # ---- write ------------------------------------------------------------
    for rel in ("data", "modinfo.json"):
        p = os.path.join(out_dir, rel)
        if os.path.isdir(p):
            shutil.rmtree(p)
        elif os.path.exists(p):
            os.remove(p)
    os.makedirs(os.path.join(out_dir, "data", "base", "config", "export"), exist_ok=True)
    os.makedirs(os.path.join(out_dir, "data", "base", "config", "gui"), exist_ok=True)
    build_icons([e[3] for e in entries],
                os.path.join(out_dir, "data", "ui", "cheatnotifications", "icons"))
    open(os.path.join(out_dir, "data", "cheatkeybinds_serp.lua"), "w", encoding="utf-8", newline="\n").write(lua)
    for f in ("Cheat_Keybinds_Serp.png", "ReadMe.txt"):
        if os.path.exists(os.path.join(serp_dir, f)):
            shutil.copy2(os.path.join(serp_dir, f), os.path.join(out_dir, f))
    for fname, blk in files.items():
        ov = OVERRIDE.get(fname)
        ov_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), ov) if ov else None
        if ov_path and os.path.exists(ov_path):
            # hand-authored replacement for this language (already contains base + all our ids)
            shutil.copy2(ov_path, os.path.join(out_dir, "data", "base", "config", "gui", fname))
            continue
        s = open(os.path.join(gui_src, fname), encoding="utf-8").read()
        s = re.sub(r"</ModOps>\s*$", blk + "\n</ModOps>\n", s)
        open(os.path.join(out_dir, "data", "base", "config", "gui", fname), "w",
             encoding="utf-8", newline="\n").write(s)
    open(os.path.join(out_dir, "data", "base", "config", "export", "assets.xml"), "w",
         encoding="utf-8", newline="\n").write(combined)

    modinfo = {
        "Version": "1.15.0",
        "ModID": "cheat-keybinds-serp",
        "Anno": 8,
        "Dependencies": {"Optional": ["console-ubi"], "LoadAfter": ["hot-reload-ubi", "console-ubi"]},
        "Category": {"English": "Cheat"},
        "ModName": {"English": "Cheat Keybinds (Serp)"},
        "Description": {"English": "Adds several cheat commands to keybinds (see readme). Helpful to test mods or simply to cheat."},
        "Difficulty": "cheat",
        "GameSetup": {"RequiresNewGame": False, "SafeToRemove": True, "Multiplayer": True, "Campaign": True},
        "Scripts": {"Modules": ["data/cheatkeybinds_serp.lua"],
                    "Init": 'CheatKeybinds_Serp = require("cheatkeybinds_serp")',
                    "Load": "CheatKeybinds_Serp.GameLoaded()",
                    "Unload": "CheatKeybinds_Serp.GameUnloaded()"},
        "DLCDependencies": None,
        "CreatorName": "Serp",
        "CreatorContact": "https://github.com/Serpens66",
        "ModioResourceId": 5426208,
        "changelog": {
            "1.01": "Release",
            "1.011": "- Add keybind 'Shift;Home' to instant research the current active research (thanks JohnyBgood)",
            "1.012": "- Add keybind 'Alt;Delete' to delete (no ruin) current selected building/ship/unit even from other players. - Add keybind 'Shift;Delete' to destroy (ruin) current selected building/ship/unit even from other players (unknown if desync in Multiplayer). - Add keybind 'Control;Delete' to take over control of selected object (surely causes desync in Multiplayer)",
            "1.013": "- While using Control+Delete to take control of selected object: If the object is a Kontor or Villa, instead of changing owner the official TakeOver of the island will be triggered, to hopefully fix the problem that AI continues to build on the island you took over. Thanks 'hulker12' for the report.",
            "1.14.0": "Reworked cheat controls (like my 1800 equivalent): select the previous or next cheat, then execute it normally or use its alternative action. All four controls can be rebound in the game settings. New cheats: increase/decrease emperor reputation and reset diplomacy cooldowns. Replaced the old non functional population cheat with workforce increase/decrease. Alternative actions let you subtract coins or goods, cancel current research, and reset all research.",
            "1.15.0": "Notifications reworked: selection shows a compact toast with the cheat's own icon; execution shows a character popup (name / effect / primary or alternate action); cheats without an alternate action no longer swallow Alt+G; failures name the failed cheat; execution values are written to the log.",
        },
    }
    open(os.path.join(out_dir, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
        json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

    # ---- validate ---------------------------------------------------------
    sim = os.path.join(CACHE, "sim")
    os.makedirs(sim, exist_ok=True)
    root = ET.Element("AssetList")
    grp = ET.SubElement(ET.SubElement(root, "Groups"), "Group")
    assets = ET.SubElement(grp, "Assets")
    for a in van.iter("Asset"):
        if (a.findtext("Values/Standard/GUID") or "").strip() in {ANCHOR, "2001271"}:
            assets.append(a)
    ET.ElementTree(root).write(os.path.join(sim, "in.xml"), encoding="utf-8", xml_declaration=True)
    open(os.path.join(sim, "p.xml"), "w", encoding="utf-8").write(combined)
    subprocess.run([XT, "in.xml", "p.xml"], cwd=sim, capture_output=True, text=True)
    patched = os.path.join(sim, "patched.xml")
    if not os.path.exists(patched):
        sys.exit("xmltest failed")
    out = ET.parse(patched).getroot()
    by = {}
    for a in out.iter("Asset"):
        g = (a.findtext("Values/Standard/GUID") or "").strip()
        if g:
            by[g] = a
    bad = 0
    for i, (trig, txt, lab, key) in enumerate(CHEATS):
        n = by.get(trig)
        ok = (n is not None
              and n.findtext(".//Notification/Template") == "SideNotification"
              and n.findtext(".//Notification/Values/BaseNotification/NotificationText") == str(TEXT_DESC + i))
        bad += 0 if ok else 1
    for ci, reason, guid, tid in FAIL_ASSETS:
        n = by.get(str(guid))
        ok = (n is not None and n.findtext("Template") == "Trigger"
              and n.findtext(".//Notification/Template") == "CharacterNotification"
              and n.findtext(".//Notification/Values/BaseNotification/NotificationText") == str(tid))
        bad += 0 if ok else 1
    for i in range(len(CHEATS)):
        for d in (0, 1):
            n = by.get(str(TRIG_CONF + 2 * i + d))
            ok = (n is not None and n.findtext("Template") == "Trigger"
                  and n.findtext(".//Notification/Values/BaseNotification/NotificationText") == str(TEXT_CONF + 2 * i + d))
            bad += 0 if ok else 1
    print("validate: %d checks, %d failed" % (len(CHEATS) + len(FAIL_ASSETS) + 2 * len(CHEATS), bad))
    if bad:
        sys.exit(1)

    if install:
        dst = os.path.join(GAME, "mods", "Cheat Keybinds (Serp)")
        if os.path.isdir(dst):
            shutil.rmtree(dst)
        shutil.copytree(out_dir, dst,
                        ignore=shutil.ignore_patterns("build.py", "__pycache__", "*.pyc"))
        print("installed:", dst)
    print("built:", out_dir)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--serp", default=os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                                   "..", "serp-base-1.14.0"))
    ap.add_argument("--out", default=os.path.dirname(os.path.abspath(__file__)))
    ap.add_argument("--install", action="store_true")
    a = ap.parse_args()
    build(a.serp, a.out, a.install)
