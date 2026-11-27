"""Append UniqueType Mod21..Mod32749 and SocketScopeRadiusOverlapCategory Mod21..Mod32762 to the mod's
datasets ModOps patch. Counts follow the proxy's 0x8000-entry tables (u16 values read with MOVSX); UniqueType
index 38 is the engine's 'count' sentinel and has no dataset item."""
from lxml import etree
from pathlib import Path
P = Path(r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\ASAI_CustomNPC_Test\data\config\export\main\asset\datasets.xml")
tree = etree.parse(str(P)); root = tree.getroot()
SPEC = [("UniqueType", 21, 32749, 65), ("SocketScopeRadiusOverlapCategory", 21, 32762, 26)]
for name, first, last, first_id in SPEC:
    path = f"/DataSets/Group/DataSet[Name='{name}']/Items"
    for old in root.findall(f"ModOp[@Path=\"{path}\"]"):
        root.remove(old)
    names = list(range(first, last + 1))
    BATCH = 1000
    total = 0
    for b in range(0, len(names), BATCH):
        op = etree.SubElement(root, "ModOp"); op.set("Type", "add"); op.set("Path", path)
        for k, n in enumerate(names[b:b + BATCH], start=b):
            it = etree.SubElement(op, "Item")
            etree.SubElement(it, "Name").text = f"Mod{n}"
            etree.SubElement(it, "Id").text = str(first_id + k)
            total += 1
    print(name, "items", total, f"Mod{first}..Mod{last}", "ids", first_id, first_id + total - 1)
tree.write(str(P), encoding="utf-8", xml_declaration=True)
print("modops", len(root.findall("ModOp")), "bytes", P.stat().st_size)
