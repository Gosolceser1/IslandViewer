"""Generate the Anno117Island schema set from measurement of the shipped 117 island bundles.

Input  : the Anno1800Island schema XML (the starting vocabulary) and m117.tsv, the measured
         per-path payload statistics over every 117 island (145/145 bundles, both members,
         all nested placement payloads, all pages, every .a7minfo and .a7tinfo).
Output : IslandEditor.Formats.FileDb.Schemas.Anno117Island.<Kind>.xml

Rules applied, per field:
  * ABSENT in 117 (0 occurrences over the whole population) -> dropped (the path stays hex).
  * present but the payload width is inconsistent with the declared type -> dropped.
  * present and width-consistent -> kept with the 1800 type.
  * 117-only paths are added only where a loader consumes them (listed explicitly below).
"""
import csv
import sys
import xml.etree.ElementTree as ET

SRC = r"C:\Users\vadim\Desktop\IslandEditor-Old\src\IslandEditor.Formats"
TSV = sys.argv[1] if len(sys.argv) > 1 else r"C:\Users\vadim\AppData\Local\Temp\opencode\m117.tsv"
OUT = SRC

WIDTH = {
    "Bool": 1, "Int8": 1, "UInt8": 1, "Int16": 2, "UInt16": 2,
    "Int32": 4, "UInt32": 4, "Single": 4, "Int64": 8, "UInt64": 8, "Double": 8,
}

rows = {}
with open(TSV, newline="", encoding="utf-8") as f:
    for r in csv.DictReader(f, delimiter="\t"):
        rows[(r["kind"], r["path"])] = r

def consistent(r, t, is_list):
    n = int(r["count"])
    if t in ("Utf8", "Utf16"):
        return int(r["utf16ok"] if t == "Utf16" else r["utf8ok"]) == n
    w = WIDTH[t]
    lo, hi = int(r["minLen"]), int(r["maxLen"])
    if is_list:
        return lo % w == 0 and hi % w == 0
    return lo == w and hi == w

def AdditionIsList(kind, path, t):
    """A 117-only path is declared a list exactly when the population carries more than one element."""
    r = rows.get((kind, path))
    if r is None:
        raise SystemExit(f"addition {path} is not measured in {TSV}")
    if t in ("Utf8", "Utf16"):
        return False
    w = WIDTH[t]
    return int(r["maxLen"]) > w

def load(kind_schema):
    root = ET.parse(f"{SRC}\\IslandEditor.Formats.FileDb.Schemas.Anno1800Island.{kind_schema}.xml").getroot()
    outer, nested = [], []
    for child in root:
        if child.tag == "Field":
            outer.append((child.get("Path"), child.get("Type"), child.get("List") == "true"))
        elif child.tag == "Document":
            for field in child:
                if field.tag == "Field":
                    nested.append((field.get("Path"), field.get("Type"), field.get("List") == "true"))
            doc = (child.get("Path"), child.get("SizeField"))
    return outer, nested, (doc if "doc" in dir() else None)

def filter_fields(fields, kind, dropped, kept):
    out = []
    for path, t, is_list in fields:
        r = rows.get((kind, path))
        if r is None:
            dropped.append((path, t, is_list, "absent from every 117 document"))
            continue
        if not consistent(r, t, is_list):
            dropped.append((path, t, is_list, f"payload {r['minLen']}..{r['maxLen']} B for {t}{' list' if is_list else ''}"))
            continue
        kept.append((path, t, is_list))
        out.append((path, t, is_list))
    return out

def emit(kind_schema, header, outer, nested, document):
    lines = ['<?xml version="1.0" encoding="utf-8"?>', "<!--"]
    for line in header:
        # An XML comment may not contain "--"; the text is prose, so collapse any run to one dash.
        text = line.replace("--", "\u2013")
        lines.append(f"  {text}".rstrip())
    lines.append("-->")
    lines.append("<FileDbSchema>")
    for path, t, is_list in outer:
        attrs = f' Path="{path}" Type="{t}"' + (' List="true"' if is_list else "")
        lines.append(f"  <Field{attrs} />")
    if document:
        doc_path, size_field = document
        lines.append(f'  <Document Path="{doc_path}" SizeField="{size_field}">')
        for path, t, is_list in nested:
            attrs = f' Path="{path}" Type="{t}"' + (' List="true"' if is_list else "")
            lines.append(f"    <Field{attrs} />")
        lines.append("  </Document>")
    lines.append("</FileDbSchema>")
    target = f"{OUT}\\IslandEditor.Formats.FileDb.Schemas.Anno117Island.{kind_schema}.xml"
    with open(target, "w", encoding="utf-8", newline="\r\n") as f:
        f.write("\n".join(lines) + "\n")
    print(f"wrote {target}: {len(outer)} top-level field(s), {len(nested)} nested field(s)")

# ---------------------------------------------------------------- GameData
outer, nested, document = load("GameData")
dropped_outer, kept_outer = [], []
dropped_nested, kept_nested = [], []
g_outer = filter_fields(outer, "gamedata", dropped_outer, kept_outer)
g_nested = filter_fields(nested, "nested", dropped_nested, kept_nested)

# 117-only paths a loader consumes. Each is measured in m117.tsv before it is typed.
ADD_NESTED = [
    # GameDataTree reads every container under <AreaObjectManager> as placements. 117 has a third
    # container, EditorOnlyObject, and both 117 object layers carry DynamicVariation/ConfigFilename
    # (IslandSceneLoader/GameDataTree read it) where 1800 declares it only for GameObject.
    ("AreaObjectManager/EditorObject/objects/None/DynamicVariation/ConfigFilename", "Utf16"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/guid", "Int32"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/ID", "Int64"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/ObjectFolderID", "Int32"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Position", "Single"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Direction", "Single"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Variation", "Int32"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/FeedbackController/CurrentSequence", "Int32"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/FeedbackController/SequenceStartTime", "Int64"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Mesh/SequenceData/CurrentSequenceStartTime", "Int64"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Mesh/Scale", "Single"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Mesh/Orientation", "Single"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Mesh/DyeColorDetail", "UInt8"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Mesh/Flags/flags", "Int32"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Prop/Position", "Single"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Prop/Rotation", "Single"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Prop/Scale", "Single"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Prop/Color", "Single"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/Prop/RenderFlags", "Int32"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/DynamicVariation/ConfigFilename", "Utf16"),
    # 117's inland-water terms replace 1800's River|Lake/Turbidity and WaterColor, which 117 does not
    # carry (IslandWater.Read asks for them by name). Three-component colour + scalar terms.
    ("AreaObjectManager/EditorObject/objects/None/Lake/AbsorptionShallow", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/Lake/AbsorptionSmoothness", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/Lake/ColorDeep", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/Lake/ColorShallow", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/Lake/ScatterColor", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/Lake/ScatterStrength", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/Lake/ShallowDepth", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/Lake/ViewDepth", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/Lake/WaveIntensity", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/AbsorptionShallow", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/AbsorptionSmoothness", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/ColorDeep", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/ColorShallow", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/MaxFoamDepth", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/ScatterColor", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/ScatterStrength", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/ShallowDepth", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/ViewDepth", "Single"),
    ("AreaObjectManager/EditorObject/objects/None/River/WaveIntensity", "Single"),
]

REVIEWED_UNTYPED = [
    ("AreaObjectManager/*/objects/None/SkinGuid", "4 B", "4-byte blob, all bytes 0/1 over 250,082 values; also untyped on 1800 and the asset index rejects a SkinGuid selection anyway"),
    ("AreaObjectManager/EditorOnlyObject/objects/None/OwnerProfile", "4 B", "4 B with 99.998% small ints but nothing reads it"),
    ("AreaObjectManager/*/objects/None/Mesh/SequenceData/CurrentSequenceID/SequenceID", "4 B", "117 nests an id tag 1800 declares as a leaf; no reader"),
    ("AreaObjectManager/EditorObject/objects/None/River/LavaFlowOffset", "4 B x5", "5 values, 1 non-finite as Single -> not provably Single"),
    ("GameSessionManager/TerrainManager/DisplacementHeightMap/{Width,Height,HeightMap}", "4/4/2 B per cell", "117-only copy of HeightMap; the readers ask for HeightMap"),
    ("GameSessionManager/RegrowManager/ForestChunkMap/*", "mixed", "117-only regrow grid; no reader"),
    ("GameSessionManager/ObjectSpawnManager/*", "mixed", "117 spawn grid; no reader"),
    ("GameSessionManager/CameraManager/EditorSavedCameraStates/*", "mixed", "117 camera presets; camera presets come from camera.xml, nothing reads gamedata"),
    ("GameSessionManager/WeatherManager|SeasonManager|VolcanoEruptionManager/*", "mixed", "117-only session managers; no reader"),
    ("GameSessionManager/AreaManager/*", "mixed", "117-only area sub-managers; GameDataTree reads AreaManagerData"),
]

header = [
    "Anno 117 island GameData documents (gamedata.data, the FileDB v3 member of the .a7m RDA bundle).",
    "Measured, not copied: every <Field> below is present in the shipped 117 population with a payload",
    "width the declared type accepts -- 145/145 .a7m bundles, both bundle members, and every nested",
    "AreaManagerData placement payload decoded (docs/anno117/islands/ANNO117-SCHEMA-SET.md). A path that does not",
    "hold is absent here and is written as hex; a path that is absent is never guessed.",
    f"1800 GameData fields: kept {len(g_outer)}/{len(outer)} top-level and {len(g_nested)}/{len(nested)} nested;",
    f"dropped {len(dropped_outer) + len(dropped_nested)} (absent in 117 or width mismatch); added {len(ADD_NESTED)}",
    "117-only paths where a loader consumes them.",
]
lines_nested = g_nested + [(p, t, AdditionIsList("nested", p, t)) for p, t in ADD_NESTED]
# keep the file grouped: 1800 order first, then the 117 additions, sorted
emit("GameData", header, g_outer, lines_nested, document)
print("dropped outer:", len(dropped_outer), "dropped nested:", len(dropped_nested))
for p, t, is_list, why in dropped_outer:
    print(f"  DROP {p} [{t}{' list' if is_list else ''}]  {why}")
for p, t, is_list, why in dropped_nested:
    print(f"  DROP-nested {p} [{t}{' list' if is_list else ''}]  {why}")


def single(kind_schema, kind, purpose, extra_note):
    if not any(key[0] == kind for key in rows):
        print(f"SKIP   {kind_schema}: no {kind} rows in {TSV}")
        return
    fields, _, doc = load(kind_schema)
    dropped, kept = [], []
    fields = filter_fields(fields, kind, dropped, kept)
    header = [
        f"Anno 117 {purpose}",
        "Measured, not copied: every <Field> below is present in the shipped 117 population with a payload",
        "width the declared type accepts -- 145/145 .a7m bundles plus every shipped .a7minfo / .a7tinfo",
        "(docs/anno117/islands/ANNO117-SCHEMA-SET.md). A path that does not hold is absent here and stays hex.",
        f"1800 {kind_schema} fields: kept {len(kept)}/{len(kept) + len(dropped)}; dropped {len(dropped)}.",
    ] + extra_note
    emit(kind_schema, header, fields, [], None)
    for p, t, is_list, why in dropped:
        print(f"  DROP-{kind_schema} {p} [{t}{' list' if is_list else ''}]  {why}")


single("Rd3d", "rd3d", "island Rd3d documents (rd3d.data, the FileDB v3 member of the .a7m RDA bundle).",
       ["117 drops SlushMap and TintsMap (absent on 145/145) and has no Terrain/NodeSizeWS or",
        "Terrain/TintMapWidth|TintMapHeight: the same values live at Terrain/Levels/None/NodeSizeWS",
        "and Terrain/TintMapLevels/BaseTextureData/width. Both stay hex and the readers report them."])
single("IslandInfo", "islandinfo", "island IslandInfo documents (.a7minfo).",
       ["117 carries no MapSize, ActiveMapRect or ObjectMetaInfo/SlotObjects record; those stay hex."])
single("MapTemplate", "maptemplate", "session map templates (.a7tinfo).",
       ["117 adds EnlargementOffset/IslandShift/InitialPlayableArea; they stay hex (no reader)."])
single("MeshPage", "meshpage", "island chunk-mesh pages (.tmc, one FileDB document per terrain cluster).",
       ["All 33,802 shipped mesh pages use only these five paths; 117 carries no",
        "Meshes/map/None/GroundObjects array (1800 embeds placed ground objects per cluster),",
        "so those five 1800 fields are absent."])
single("HeightPage", "heightpage", "island height pages (.ctt: a _CTT header plus one zlib FileDB document).",
       ["Same element set as 1800; 117 adds no path and drops none."])
