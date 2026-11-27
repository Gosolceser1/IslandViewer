import json
from pathlib import Path

m = json.loads(Path("patch_manifest.json").read_text())
g = [x for x in m["guards"] if x.get("imm_off") is not None]
early_rvas = {0x233CDC8, 0x209258B}
early = [x for x in g if x["rva"] in early_rvas]
late = [x for x in g if x["rva"] not in early_rvas]
print("early", [(hex(x["rva"]), x["imm_off"]) for x in early], "late", len(late))

lines = [
    "#pragma once",
    "#include <stdint.h>",
    "typedef struct { uint32_t rva; uint8_t disp_off; uint8_t insn_size; } RipPatch;",
    "typedef struct { uint32_t rva; } ImgPatch;",
    "typedef struct { uint32_t rva; uint8_t imm_off; } ImmPatch;",
    "static const RipPatch RIP_PATCHES[] = {",
]
for x in m["rip"]:
    if x.get("disp_off") is not None:
        lines.append(f'    {{0x{x["rva"]:x}u, {x["disp_off"]}u, {x["size"]}u}},')
lines.append("};")
lines.append("static const ImgPatch IMG_PATCHES[] = {")
for x in m["img"]:
    if x["kind"] == "mem":
        lines.append(f'    {{0x{x["rva"]:x}u}},')
lines.append("};")
lines.append("static const ImmPatch IMM_EARLY[] = {")
for x in early:
    lines.append(f'    {{0x{x["rva"]:x}u, {x["imm_off"]}u}},')
lines.append("};")
lines.append("static const ImmPatch IMM_LATE[] = {")
for x in late:
    lines.append(f'    {{0x{x["rva"]:x}u, {x["imm_off"]}u}},')
lines.append("};")
lines.append(f'#define RIP_COUNT {sum(1 for x in m["rip"] if x.get("disp_off") is not None)}')
lines.append(f'#define IMG_COUNT {sum(1 for x in m["img"] if x["kind"] == "mem")}')
lines.append(f"#define IMM_EARLY_COUNT {len(early)}")
lines.append(f"#define IMM_LATE_COUNT {len(late)}")
lines.append("#define TABLE_RVA 0x506e1e0u")
lines.append("#define PARTICIPANT_IDS 65535u")
Path("patches_stage.h").write_text("\n".join(lines))
print("written patches_stage.h")
