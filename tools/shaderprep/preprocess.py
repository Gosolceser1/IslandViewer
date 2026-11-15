"""Preprocess the game's shipped FX9-era shaders into DXC-compilable HLSL, and compile them.

The engine ships 156 .fx/.fxh files that DXC cannot read directly. The blockers are all
mechanical (measured, see docs/anno1800/engine/ENGINE-PIPELINE-INVENTORY.md §7):

  * FX9 blocks: technique / pass / renderstateblock / sampler_state / material / string
  * engine annotations: global_table / shared_context / root_descriptor12
  * DEFINESAMPLER expanding to `samplerstateblock` + inline state
  * forward references (defined after use) — the shipped FX compiler allowed them
  * per-effect defines the engine injects (not shipped) — supplied here as a preamble

This module does the source transform only; it has no opinion about the renderer.

Usage:
    python preprocess.py --src <shaders dir> --out <dir> [--report <json>]
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

# Blocks whose `{ ... }` body is FX9-only and must be removed whole. Removal is brace-matched:
# these blocks nest braces, and regex stripping silently eats surrounding code (measured: 10
# extraneous closing braces, 63 false "undeclared identifier" errors).
FX_BLOCKS = ("technique", "pass", "renderstateblock", "sampler_state", "material")

# Technique parsing happens BEFORE stripping: the pass body names the entry point and its stage,
# e.g. `SetPixelShader(psTerrain(simpleShader=false))` -> ("ps_6_0", "psTerrain").
STAGE_BY_SETTER = {
    "SetVertexShader": "vs_6_0",
    "SetPixelShader": "ps_6_0",
    "SetGeometryShader": "gs_6_0",
    "SetHullShader": "hs_6_0",
    "SetDomainShader": "ds_6_0",
    "SetComputeShader": "cs_6_0",
}

PREAMBLE = """\
// ---- shaderprep preamble (generated; not engine code) ----
// Engine binding annotations are declarative tags for the engine's effect compiler.
// Measured: `shared` appears on 272 declaration lines, `often_changed` on 20 (named by 114 failing
// entries), `descriptor_table` on 1. DXC reports only the first tag per declaration, so all three
// must be blanked or the real error stays hidden.
#ifndef global_table
#define global_table
#endif
#ifndef shared_context
#define shared_context
#endif
#ifndef root_descriptor12
#define root_descriptor12
#endif
#ifndef shared
#define shared
#endif
#ifndef often_changed
#define often_changed
#endif
#ifndef descriptor_table
#define descriptor_table
#endif
// Engine-injected defines the shader source expects (the engine's per-effect define table is not
// shipped; these are the defaults the shipped source itself falls back on).
#ifndef DX_VERSION
#define DX_VERSION 110
#endif
#ifndef AA_SAMPLES
#define AA_SAMPLES 1
#endif
#ifndef SHADER_QUALITY
#define SHADER_QUALITY 2
#endif
// FX9 keyword: the engine's effect compiler ignored it; DXC rejects it in a parameter list.
#define uniform
// ---- end preamble ----
"""


def strip_comments(src: str) -> str:
    """Remove // and /* */ comments, preserving newlines so line numbers stay close."""
    out = []
    i, n = 0, len(src)
    while i < n:
        c = src[i]
        if c == "/" and i + 1 < n and src[i + 1] == "/":
            j = src.find("\n", i)
            if j < 0:
                out.append(" " * (n - i))
                break
            out.append(" " * (j - i))
            i = j
        elif c == "/" and i + 1 < n and src[i + 1] == "*":
            j = src.find("*/", i + 2)
            j = n if j < 0 else j + 2
            out.append("".join("\n" if ch == "\n" else " " for ch in src[i:j]))
            i = j
        elif c == '"':
            j = i + 1
            while j < n and src[j] != '"':
                j += 2 if src[j] == "\\" else 1
            j = min(j + 1, n)
            out.append(src[i:j])
            i = j
        else:
            out.append(c)
            i += 1
    return "".join(out)


def match_brace(src: str, open_idx: int) -> int:
    """Index just past the `}` matching the `{` at open_idx, or -1."""
    depth = 0
    i, n = open_idx, len(src)
    while i < n:
        c = src[i]
        if c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return i + 1
        i += 1
    return -1


def parse_techniques(src: str):
    """[(technique, [(stage, entry), ...]), ...] parsed from the ORIGINAL source."""
    plain = strip_comments(src)
    out = []
    for m in re.finditer(r"\btechnique\s+(\w+)\s*\{", plain):
        name = m.group(1)
        open_idx = plain.index("{", m.start())
        end = match_brace(plain, open_idx)
        body = plain[open_idx:end if end > 0 else len(plain)]
        entries = []
        for setter, stage in STAGE_BY_SETTER.items():
            for s in re.finditer(setter + r"\s*\(\s*(\w+)\s*\(", body):
                entries.append((stage, s.group(1)))
        out.append((name, entries))
    return out


def remove_fx_blocks(src: str) -> str:
    """Brace-matched removal of the FX9 blocks listed in FX_BLOCKS."""
    plain = strip_comments(src)
    spans = []
    for kw in FX_BLOCKS:
        for m in re.finditer(r"(?m)^[ \t]*" + kw + r"\s+\w+\s*\{", plain):
            open_idx = plain.index("{", m.start())
            end = match_brace(plain, open_idx)
            if end > 0:
                # swallow a trailing ';'
                while end < len(plain) and plain[end] in " \t":
                    end += 1
                if end < len(plain) and plain[end] == ";":
                    end += 1
                spans.append((m.start(), end))
    # also the anonymous/no-name form: `technique {` is not used by this corpus, but handle it
    for kw in FX_BLOCKS:
        for m in re.finditer(r"(?m)^[ \t]*" + kw + r"\s*\{", plain):
            open_idx = plain.index("{", m.start())
            end = match_brace(plain, open_idx)
            if end > 0:
                spans.append((m.start(), end))
    if not spans:
        return src
    spans.sort()
    merged = [spans[0]]
    for s, e in spans[1:]:
        if s <= merged[-1][1]:
            merged[-1] = (merged[-1][0], max(merged[-1][1], e))
        else:
            merged.append((s, e))
    out = []
    prev = 0
    for s, e in merged:
        out.append(src[prev:s])
        out.append("".join("\n" if ch == "\n" else " " for ch in src[s:e]))
        prev = e
    out.append(src[prev:])
    return "".join(out)


def rewrite_samplers(src: str) -> str:
    """DEFINESAMPLER -> SamplerState / SamplerComparisonState; direct samplerstateblock -> SamplerState."""
    # 1. the macro definition itself
    src = re.sub(
        r"(?s)#define\s+DEFINESAMPLER\([^)]*\).*?\};",
        "#define DEFINESAMPLER(SamplerName, MinMagMipFilter, AddressUVW, CompareFunc, RegisterSlot) SamplerState SamplerName : register(RegisterSlot);\n"
        "#define DEFINESAMPLERCMP(SamplerName, MinMagMipFilter, AddressUVW, CompareFunc, RegisterSlot) SamplerComparisonState SamplerName : register(RegisterSlot);",
        src,
        count=1,
    )
    # 2. a comparison sampler passed through the plain macro: the state must be SamplerComparisonState
    src = re.sub(
        r"DEFINESAMPLER\((\w+),\s*(\w+),\s*(\w+),\s*(?!NEVER\b)(\w+),\s*(s\d+)\)",
        r"DEFINESAMPLERCMP(\1, \2, \3, \4, \5)",
        src,
    )
    # 3. direct blocks: `samplerstateblock X : register(sN) { ... };`
    def _direct(m: re.Match) -> str:
        return f"SamplerState {m.group(1)} : register({m.group(2)});"

    src = re.sub(
        r"(?s)samplerstateblock\s+(\w+)\s*:\s*register\((s\d+)\)\s*\{.*?\}\s*;",
        _direct,
        src,
    )
    return src


def strip_fx_strings(src: str) -> str:
    """Top-level `string NAME = "...";` FX annotations."""
    return re.sub(r'(?m)^[ \t]*string\s+\w+\s*=\s*"(?:[^"\\]|\\.)*"\s*;\s*$', "", src)


def emit_forward_declarations(src: str) -> str:
    """The shipped FX compiler allowed use-before-definition; DXC does not.

    Collect every top-level function definition and emit its prototype after the include guard.
    A `cbuffer X : register(bN) { ... }` block also matches "name(...) {" because `register(b0)`
    looks like a call, so declarations are filtered out by keyword.
    """
    plain = strip_comments(src)
    forbidden = ("cbuffer", "register(", "struct ", "class ", "interface ", " = ", "tbuffer", "RWByteAddress", "SamplerState")
    protos = []
    for m in re.finditer(r"(?m)^(?P<sig>[A-Za-z_][\w \t\*<>:,\[\]]*?\s+\w+\s*\([^;{}]*\))\s*\r?\n\s*\{", plain):
        raw = m.group("sig")
        flat = " ".join(raw.split())
        if any(f in flat for f in forbidden):
            continue
        # Keep the RAW text: signatures may contain #ifdef/#endif inside the parameter list
        # (functions_terrain.fxh:45), and flattening those into one line is invalid HLSL.
        protos.append(raw.rstrip() + ";")
    if not protos:
        return src
    block = "\n".join(protos) + "\n"
    # Prototypes must follow the types they mention: insert after the LAST top-level struct/class
    # block in the file, not right after the include guard.
    insert_at = None
    for m in re.finditer(r"(?m)^[ \t]*(?:struct|class)\s+\w+[^\n;{}]*\r?\n[ \t]*\{", plain):
        open_idx = plain.index("{", m.start())
        end = match_brace(plain, open_idx)
        if end > 0:
            while end < len(plain) and plain[end] in " \t":
                end += 1
            if end < len(plain) and plain[end] == ";":
                end += 1
            insert_at = end if insert_at is None else max(insert_at, end)
    if insert_at is None:
        guard = re.search(r"(?m)^#define\s+[A-Z0-9_]*_FXH__\s*$", src)
        if guard:
            insert_at = guard.end()
        else:
            insert_at = 0
            for m in re.finditer(r"(?m)^[ \t]*#(?:include|define|ifndef|if)\b[^\n]*\n", src):
                if m.end() > insert_at and m.start() < 2000:
                    insert_at = m.end()
    return src[:insert_at] + "\n// ---- forward declarations (shaderprep; the FX compiler did not need them) ----\n" + block + src[insert_at:]


def normalise_semantics(src: str) -> str:
    """The engine's effect compiler accepted INDEXED semantics; DXC requires the flat spelling.

    `TEXCOORD(4)` -> `TEXCOORD4` (731 uses in the corpus), `SV_Target(0)` -> `SV_Target0`,
    `SV_Depth(0)` -> `SV_Depth` (SV_Depth takes no index).
    """
    src = re.sub(r"\bTEXCOORD\((\d+)\)", r"TEXCOORD\1", src)
    src = re.sub(r"\bCOLOR\((\d+)\)", r"COLOR\1", src)
    src = re.sub(r"\bSV_Target\((\d+)\)", r"SV_Target\1", src)
    src = re.sub(r"\bSV_Depth\((?:0)\)", r"SV_Depth", src)
    return src


def preprocess_file(text: str) -> str:
    out = remove_fx_blocks(text)
    out = strip_fx_strings(out)
    out = rewrite_samplers(out)
    out = normalise_semantics(out)
    out = emit_forward_declarations(out)
    return out


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", required=True, help="shipped shader tree (has fx/ and include/)")
    ap.add_argument("--out", required=True, help="output tree")
    ap.add_argument("--report", default=None, help="technique/entry point report (json)")
    args = ap.parse_args(argv)

    src_root = Path(args.src)
    out_root = Path(args.out)
    if not src_root.is_dir():
        print(f"source not found: {src_root}", file=sys.stderr)
        return 2

    report = {}
    count = 0
    for path in sorted(src_root.rglob("*")):
        if path.suffix.lower() not in (".fx", ".fxh"):
            continue
        rel = path.relative_to(src_root)
        text = path.read_text(encoding="utf-8", errors="replace")
        techniques = parse_techniques(text) if path.suffix.lower() == ".fx" else []
        if techniques:
            report[str(rel).replace("\\", "/")] = [
                {"technique": t, "entries": [{"stage": s, "entry": e} for s, e in entries]}
                for t, entries in techniques
            ]
        processed = PREAMBLE + preprocess_file(text)
        if path.suffix.lower() == ".fx":
            # The engine injects these into every effect: measured, `intrinsics_dx.fxh` is included by
            # 0 of the 431 shipped #include lines yet 14 .fx and 3 headers call MatrixFromRowVectors /
            # equal / ScaleMatrix, and `constants_terrain.fxh` is reached by 0 of the 84 effects while
            # 38 include functions_terrain.fxh which uses its constants. Adding them here reproduces
            # the engine's injection; the headers have include guards, so this is order-safe.
            processed = (
                '#include "../include/intrinsics_dx.fxh"\n'
                '#include "../include/constants_terrain.fxh"\n'
                + processed
            )
        dest = out_root / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_text(processed, encoding="utf-8")
        count += 1

    if args.report:
        Path(args.report).parent.mkdir(parents=True, exist_ok=True)
        Path(args.report).write_text(json.dumps(report, indent=1), encoding="utf-8")

    total_passes = sum(len(t["entries"]) for ts in report.values() for t in ts)
    print(f"preprocessed {count} file(s)")
    print(f"effect files with techniques: {len(report)}   compilable pass entries: {total_passes}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
