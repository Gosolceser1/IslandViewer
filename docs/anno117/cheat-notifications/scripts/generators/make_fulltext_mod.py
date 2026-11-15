import os, re, json, subprocess, xml.etree.ElementTree as ET

SERP = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-fulltext"

# order from the mod's own Lua: NotificationGUIDs[1..14] == Cheats[1..14]
SELECTION = ([str(g) for g in range(1500001201, 1500001213)] + ["1500001252", "1500001253"])
assert len(SELECTION) == 14

body_of = {}
for asset in ET.parse(SERP).getroot().iter("Asset"):
    g = (asset.findtext("Values/Standard/GUID") or "").strip()
    if g in SELECTION:
        body_of[g] = (asset.findtext(".//BaseNotification/NotificationText") or "").strip()
assert len(body_of) == 14, body_of
missing = [g for g in SELECTION if not body_of.get(g)]
assert not missing, missing

POPUP_BASE = 2001500001
TRIGGER_BASE = 2001510001
KEY_TEXT = 2001500099
ICON = 500271

os.makedirs(os.path.join(BASE, "data", "base", "config", "export"), exist_ok=True)
os.makedirs(os.path.join(BASE, "data", "base", "config", "gui"), exist_ok=True)

x = []
x.append('<?xml version="1.0" encoding="utf-8"?>')
x.append("<ModOps>")
x.append("")
x.append("  <!--")
x.append("    serp-cheat-fulltext")
x.append("")
x.append("    Companion to 'Cheat Keybinds (Serp)' 1.14.0.")
x.append("")
x.append("    The side-notification toast is a fixed label (MaxLineCount /")
x.append("    MaxCharCountPerLine / VerticalOverflow=Ellipsis in")
x.append("    data/ui/studio/generated/notificationsscene), so the 129-177 character")
x.append("    cheat descriptions are cut. A TextPopup is a scrollable page, so it holds")
x.append("    the whole string.")
x.append("")
x.append("    This mod adds, for each of the 14 selectable cheats, a TextPopup that shows")
x.append("    the SAME text LineId the cheat mod already uses, a ConditionAlwaysTrue")
x.append("    trigger (AutoRegisterTrigger=0) around ActionTriggerTextPopup, and a key")
x.append("    (Alt+H) that registers the trigger of the currently selected cheat.")
x.append("")
x.append("    Nothing of the other mod is patched: no asset, text or script of it is")
x.append("    modified, so its notifications and keybinds stay exactly as they are.")
x.append("  -->")
x.append("")
x.append('  <ModOp Type="add" Path="/AssetList/Groups/Group[1]/Assets">')
for i, g in enumerate(SELECTION, start=1):
    pid = POPUP_BASE + i - 1
    x.append("    <!-- %d: TextPopup for trigger %s, page text %s -->" % (pid, g, body_of[g]))
    x.append("    <Asset>")
    x.append("      <Template>TextPopup</Template>")
    x.append("      <Values>")
    x.append("        <Standard>")
    x.append("          <GUID>%d</GUID>" % pid)
    x.append("          <Name>Serp Cheat Fulltext Popup %02d</Name>" % i)
    x.append("        </Standard>")
    x.append("        <TextPopup>")
    x.append("          <Type>ScrollVertical01</Type>")
    x.append("          <Pages>")
    x.append("            <Item>")
    x.append("              <Text>%s</Text>" % body_of[g])
    x.append("            </Item>")
    x.append("          </Pages>")
    x.append("        </TextPopup>")
    x.append("      </Values>")
    x.append("    </Asset>")
for i in range(1, 15):
    tid = TRIGGER_BASE + i - 1
    pid = POPUP_BASE + i - 1
    x.append("    <!-- %d: trigger that opens TextPopup %d -->" % (tid, pid))
    x.append("    <Asset>")
    x.append("      <Template>Trigger</Template>")
    x.append("      <Values>")
    x.append("        <Standard>")
    x.append("          <GUID>%d</GUID>" % tid)
    x.append("          <Name>Serp Cheat Fulltext Trigger %02d</Name>" % i)
    x.append("        </Standard>")
    x.append("        <Trigger>")
    x.append("          <TriggerCondition>")
    x.append("            <Template>ConditionAlwaysTrue</Template>")
    x.append("            <Values>")
    x.append("              <Condition/>")
    x.append("              <ConditionAlwaysTrue/>")
    x.append("            </Values>")
    x.append("          </TriggerCondition>")
    x.append("          <TriggerActions>")
    x.append("            <Item>")
    x.append("              <TriggerAction>")
    x.append("                <Template>ActionTriggerTextPopup</Template>")
    x.append("                <Values>")
    x.append("                  <Action/>")
    x.append("                  <ActionTriggerTextPopup>")
    x.append("                    <TextPopup>%d</TextPopup>" % pid)
    x.append("                  </ActionTriggerTextPopup>")
    x.append("                </Values>")
    x.append("              </TriggerAction>")
    x.append("            </Item>")
    x.append("          </TriggerActions>")
    x.append("        </Trigger>")
    x.append("        <TriggerSetup>")
    x.append("          <AutoRegisterTrigger>0</AutoRegisterTrigger>")
    x.append("          <UsedBySecondParties>0</UsedBySecondParties>")
    x.append("        </TriggerSetup>")
    x.append("      </Values>")
    x.append("    </Asset>")
x.append("  </ModOp>")
x.append("")
x.append("  <!-- Alt+H: show the full description of the selected cheat -->")
x.append('  <ModOp Type="add" GUID="2001271" Path="/Values/ShortcutConfig/InputBindings">')
x.append("    <Item>")
x.append("      <Command>SerpCheatFulltext.Show()</Command>")
x.append("      <Text>%d</Text>" % KEY_TEXT)
x.append("      <Active>Session;WorldMap;Menu;Pause;Popup</Active>")
x.append("      <AvailableOnPlatforms>PC;Xbox;PS;Stadia</AvailableOnPlatforms>")
x.append("      <AudioEvent>200634</AudioEvent>")
x.append("      <Configurable>1</Configurable>")
x.append("      <HideInOptionMenu>0</HideInOptionMenu>")
x.append("      <AllowMultipleShortcuts>1</AllowMultipleShortcuts>")
x.append("      <InputTypes>")
x.append("        <Modern><KeyType>Alt;H</KeyType></Modern>")
x.append("        <Legacy><KeyType>Alt;H</KeyType></Legacy>")
x.append("      </InputTypes>")
x.append("    </Item>")
x.append("  </ModOp>")
x.append("")
x.append("</ModOps>")
x.append("")
open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write("\n".join(x))

texts = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", ""]
rows = [("texts_german.xml", "Cheat: Volltext anzeigen (Alt+H)"),
        ("texts_english.xml", "Cheat: show full text (Alt+H)")]
for fn, label in rows:
    t = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "",
         '  <ModOp Add="/TextExport/Texts[1]">', "    <Text>",
         "      <LineId>%d</LineId>" % KEY_TEXT,
         "      <Text>%s</Text>" % label,
         "    </Text>", "  </ModOp>", "", "</ModOps>", ""]
    open(os.path.join(BASE, "data", "base", "config", "gui", fn), "w",
         encoding="utf-8", newline="\n").write("\n".join(t))

lua = '''-- serp-cheat-fulltext: opens the TextPopup of the cheat currently selected in
-- Cheat Keybinds (Serp). The selection lives in its Lua module; this mod only reads it.
local SerpCheatFulltext = {
  -- index == CheatKeybinds_Serp.ActiveCheat (NotificationGUIDs order)
  Triggers = {%s},
}

function SerpCheatFulltext.Show()
  local mod = rawget(_G, "CheatKeybinds_Serp")
  local index = (mod and mod.ActiveCheat) or 1
  local trigger = SerpCheatFulltext.Triggers[index]
  if not trigger then
    print("SerpCheatFulltext: no trigger for index " .. tostring(index))
    return
  end
  local ok, err = pcall(function()
    Conditions:RegisterTriggerForCurrentParticipantNet(trigger)
  end)
  if not ok then
    print("SerpCheatFulltext: " .. tostring(err))
  end
end

function SerpCheatFulltext.GameLoaded() end
function SerpCheatFulltext.GameUnloaded() end

return SerpCheatFulltext
''' % ", ".join(str(TRIGGER_BASE + i) for i in range(14))
open(os.path.join(BASE, "data", "serp_cheat_fulltext.lua"), "w",
     encoding="utf-8", newline="\n").write(lua)

modinfo = {
    "Anno": 8,
    "Version": "1.0.0",
    "ModID": "serp-cheat-fulltext-vadim",
    "Difficulty": "unchanged",
    "GameSetup": {"RequiresNewGame": False, "SafeToRemove": True, "Multiplayer": True, "Campaign": True},
    "Dependencies": {"Require": ["cheat-keybinds-serp"], "LoadAfter": ["cheat-keybinds-serp"]},
    "Category": {"English": "UI"},
    "ModName": {"English": "Serp Cheat Fulltext"},
    "Description": {
        "English": "Alt+H shows the complete description of the cheat currently selected in Cheat Keybinds (Serp) in a scrollable popup, because the side-notification toast cuts long texts."
    },
    "Scripts": {
        "Modules": ["data/serp_cheat_fulltext.lua"],
        "Init": "SerpCheatFulltext = require(\"serp_cheat_fulltext\")",
        "Load": "SerpCheatFulltext.GameLoaded()",
        "Unload": "SerpCheatFulltext.GameUnloaded()",
    },
    "CreatorName": "vadim",
}
open(os.path.join(BASE, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
    json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

print("popups:", 14, "triggers:", 14, "selection order:")
for i, g in enumerate(SELECTION, start=1):
    print("  %2d -> trigger %s, body %s" % (i, g, body_of[g]))

