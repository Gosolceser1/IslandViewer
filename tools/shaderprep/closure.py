"""Per-effect #include closure, and where the symbols its compile failures name are defined.

The question this answers with numbers: when `fx/X.fx` fails under DXC, is the symbol it cannot
find defined in a header its own `#include` graph reaches (and if so, before or after the use),
in a shipped header it never includes, or in no shipped file at all?  Those are different bugs:

    in_closure             definition is in the translation unit, unconditionally, before the use
                           -> not a symbol-resolution problem at all
    in_closure_after_use   definition is in the translation unit but later than the use
                           -> the include ORDER is broken (a header uses a type/constant that a
                              later #include defines) - adding an edge cannot fix order
    in_closure_guarded     definition is in the translation unit behind an #if that is inactive
                           -> needs a define, not a header
    redefined              the symbol is defined more than once in the translation unit
    out_of_closure         defined in a shipped .fxh the effect never includes
                           -> a genuine missing include edge
    effect_local           defined only inside some other effect's .fx (never in a .fxh)
                           -> nothing to #include; needs the engine's define table
    fx9_modifier           not a symbol at all: an FX9 declaration modifier (`shared`,
                           `often_changed`) that the engine's effect compiler accepted and that
                           tools/shaderprep/preprocess.py does not blank -> a tool gap
    nowhere                used by shipped code, defined in none of the 156 shipped .fx/.fxh
                           -> the engine injects it (its per-effect define table is not shipped);
                              no include graph can ever supply it

Inputs (all shipped or measured, nothing guessed):
    --src      the ORIGINAL shader tree, i.e. `...\\data\\shaders` with `fx/` and `include/`
    --effects  tools/shaderprep/effects.json   (84 effects, 700 pass declarations)
    --results  compile_all.py output, one row per (file, stage, entry)
    --json     report output

`compile_all.py:first_error` blanks quoted identifiers (`'foo'` -> `'X'`), so the results file
cannot name a missing symbol.  When the results carry that placeholder this tool re-runs DXC for
the failing entries only, with the exact command line compile_all.py uses, and caches the full
diagnostics (`<results>.diags.json`), so re-runs are cheap.  Every symbol in the report therefore
comes from the compiler; the definition index only says where it is declared.

Known measurement limit: this DXC build stops at 80 errors per invocation (measured: 78 of 341
failing entries report exactly 80).  For those entries the symbol set is a lower bound; the report
marks them `truncated` and the rankings are per-entry counts, not exhaustive tallies.

Usage:
    python tools/shaderprep/closure.py --src <shaders dir> --effects tools/shaderprep/effects.json \
        --results <results.json> --json <out.json> \
        [--prepped <dir>] [--dxc <path>] [--diag <path>] [--recompile] [--no-compile]

Dependency-free Python 3.13.
"""
from __future__ import annotations

import argparse
import json
import os
import posixpath
import re
import subprocess
import sys
from collections import Counter, OrderedDict, defaultdict
from pathlib import Path

DXC_ERROR_CAP = 80

# --------------------------------------------------------------------------------------------
# corpus scanning: includes, and a definition index
# --------------------------------------------------------------------------------------------

RE_INCLUDE = re.compile(r'(?m)^[ \t]*#[ \t]*include[ \t]*"([^"]+)"')

# conditional compilation, so a definition behind an unsatisfied #if is not taken for visible
RE_PP_IF = re.compile(r"^[ \t]*#[ \t]*(?:if|ifdef|ifndef)\b(.*)$")
RE_PP_ELSE = re.compile(r"^[ \t]*#[ \t]*(?:else|elif)\b")
RE_PP_ENDIF = re.compile(r"^[ \t]*#[ \t]*endif\b")

# `struct X` / `cbuffer X`, possibly behind engine tags: `shared root_descriptor12 cbuffer cbTerrainNode`
RE_KW_DECL = re.compile(r"\b(struct|class|interface|cbuffer|tbuffer|enum)[ \t]+(\w+)")
RE_DEFINE = re.compile(r"^[ \t]*#[ \t]*define[ \t]+(\w+)")
# `[modifiers] Type name[array] [: register(..)][ = init];` at the start of a line.
# Any run of leading bare identifiers is swallowed as modifiers: the shipped source puts FX9 tags
# there (`shared often_changed Texture3D cVoxelTex;`, `static const float x;`).  A `(` between the
# name and the `;` cannot match, so calls, `if`, `for` and `cbuffer X : register(b0) {` are out.
RE_GLOBAL = re.compile(
    r"^[ \t]*(?P<mods>(?:[A-Za-z_]\w*[ \t]+)*?)"
    r"(?P<type>[A-Za-z_]\w*(?:[ \t]*<[^<>;]*>)?)[ \t]+(?P<name>[A-Za-z_]\w*)"
    r"(?:[ \t]*\[[^\]]*\])?"
    r"(?:[ \t]*:[ \t]*(?:register|packoffset)[ \t]*\([^)]*\))?"
    r"(?:[ \t]*=[^;]*)?[ \t]*;[ \t]*$"
)
# A top-level function definition: `ret name(args)` over one or more lines, then `{`.
RE_FUNC = re.compile(
    r"(?m)^[ \t]*(?:(?:static|inline|precise|export)[ \t]+)*"
    r"[A-Za-z_][\w \t\*<>:,\[\]]*?[ \t\*&]+(?P<name>[A-Za-z_]\w*)[ \t]*\([^;{}]*\)"
    r"[ \t]*(?:\r?\n[ \t]*)?\{"
)
RE_TYPEDEF = re.compile(r"(?s)\btypedef\b[^;{}]*?[ \t\*&](?P<name>[A-Za-z_]\w*)[ \t]*(?:\[[^\]]*\])?[ \t]*;")
RE_ENUM_BODY = re.compile(r"(?s)\benum\b[^{;]*\{([^}]*)\}")

# a leading identifier that is not a type name (a statement keyword, a preprocessor word, ...)
NON_TYPE = {
    "return", "else", "case", "break", "continue", "if", "for", "while", "do", "switch",
    "discard", "struct", "class", "cbuffer", "tbuffer", "typedef", "register", "sampler",
    "technique", "pass", "renderstateblock", "string", "uniform", "define", "include",
    "ifdef", "ifndef", "endif", "pragma", "else", "namespace",
}
NON_FUNC = NON_TYPE | {"register", "while", "switch", "for", "if", "return", "else", "sizeof"}


def strip_comments(src: str) -> str:
    """Remove // and /* */ comments, preserving newlines and string literals.

    Same contract as tools/shaderprep/preprocess.py:strip_comments (kept local so this tool does
    not depend on the transform pipeline and cannot drift with it silently).
    """
    out, i, n = [], 0, len(src)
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


def line_state(plain: str):
    """Per line: (brace depth, active preprocessor conditions, innermost open block kind).

    The include guard (`#ifndef X_FXH__` + `#define X_FXH__`) is dropped from the conditions: it
    is always satisfied and would otherwise mark every definition in the file conditional.
    The block kind separates a cbuffer member (a real global in HLSL) from a struct member or a
    local variable, so a local `float2 d = ...` can never be mistaken for a definition.
    """
    lines = plain.splitlines()
    guard = None
    for i, line in enumerate(lines[:-1]):
        m = re.match(r"^[ \t]*#[ \t]*ifndef[ \t]+(\w+)", line)
        if m and re.match(r"^[ \t]*#[ \t]*define[ \t]+" + re.escape(m.group(1)) + r"\b", lines[i + 1]):
            guard = m.group(1)
            break
    skip = {f"ifndef {guard}", f"if !defined({guard})"} if guard else set()

    out: list[tuple[int, tuple[str, ...], str | None]] = []
    depth = 0
    cond: list[str] = []
    stack: list[str] = []
    stmt: list[str] = []
    for line in lines:
        out.append((depth, tuple(c for c in cond if c not in skip), stack[-1] if stack else None))
        m = RE_PP_IF.match(line)
        if m:
            kw = line.strip().split()[0].lstrip("#")           # `#ifdef` -> `ifdef`
            cond.append(f"{kw} {m.group(1).strip()}".strip())
        elif RE_PP_ELSE.match(line) and cond:
            cond[-1] = cond[-1] + " [else]"
        elif RE_PP_ENDIF.match(line) and cond:
            cond.pop()
        for ch in line:
            if ch == "{":
                text = "".join(stmt)
                stack.append(stmt_kind(text))
                depth += 1
                stmt = []
            elif ch == "}":
                if stack:
                    stack.pop()
                depth = max(0, depth - 1)
                stmt = []
            elif ch == ";":
                stmt = []
            else:
                # a statement can span lines (`cbuffer X : register(b0)` then `{`), so keep a
                # rolling tail rather than dropping everything once a fixed length is reached
                stmt.append(ch)
                if len(stmt) > 400:
                    del stmt[:240]
    return out


def stmt_kind(text: str) -> str:
    """Which block does this `{` open? (`cbuffer`/`tbuffer`/`struct`/`class`/`interface`/other)"""
    m = None
    for m in RE_KW_DECL.finditer(text):
        pass
    return m.group(1) if m else "other"


class FileInfo:
    __slots__ = ("rel", "text", "plain", "lines", "states", "includes", "defs")

    def __init__(self, rel: str, text: str):
        self.rel = rel
        self.text = text
        self.plain = strip_comments(text)
        self.lines = self.plain.splitlines()
        self.states = line_state(self.plain)
        self.includes = [
            (m.group(1), self.plain.count("\n", 0, m.start()) + 1) for m in RE_INCLUDE.finditer(self.plain)
        ]
        self.defs = index_definitions(self)


def index_definitions(fi: FileInfo) -> list[dict]:
    """[(name, kind, line, depth, cond)] for every name this file defines.

    `kind` is what the name is: type / macro / function / global / cbuffer_member / member /
    enumerator.  `member` (a struct field or a local variable) never satisfies an undeclared
    identifier: HLSL struct fields and locals are not reachable from another file.
    """
    defs: list[dict] = []

    def add(name: str, kind: str, line_no: int) -> None:
        line_no = max(1, min(line_no, len(fi.states)))
        depth, cond, block = fi.states[line_no - 1]
        defs.append({"name": name, "kind": kind, "line": line_no, "depth": depth, "cond": list(cond)})

    for i, line in enumerate(fi.lines, 1):
        head = line.split("{", 1)[0]
        for m in RE_KW_DECL.finditer(head):
            kw, name = m.group(1), m.group(2)
            kind = "cbuffer" if kw in ("cbuffer", "tbuffer") else ("enum" if kw == "enum" else "type")
            add(name, kind, i)
        m = RE_DEFINE.match(line)
        if m:
            add(m.group(1), "macro", i)
        m = RE_GLOBAL.match(line)
        if m and m.group("type") not in NON_TYPE and m.group("name") not in NON_TYPE:
            _depth, _cond, block = fi.states[i - 1]
            if block is None:
                kind = "global"
            elif block in ("cbuffer", "tbuffer"):
                kind = "cbuffer_member"
            else:
                kind = "member"
            add(m.group("name"), kind, i)

    # typedef / function / enumerator bodies need a whole-file view
    for m in RE_TYPEDEF.finditer(fi.plain):
        add(m.group("name"), "type", fi.plain.count("\n", 0, m.start()) + 1)
    for m in RE_FUNC.finditer(fi.plain):
        name = m.group("name")
        start = fi.plain.rfind("\n", 0, m.start()) + 1
        head = fi.plain[start:m.end()].lstrip()
        if name in NON_FUNC or head.startswith("#") or head.startswith("["):
            continue
        add(name, "function", fi.plain.count("\n", 0, m.start()) + 1)
    for m in RE_ENUM_BODY.finditer(fi.plain):
        for part in m.group(1).split(","):
            em = re.match(r"[ \t]*([A-Za-z_]\w*)", part)
            if em:
                add(em.group(1), "enumerator", fi.plain.count("\n", 0, m.start()) + 1)
    return defs


# HLSL keywords that legitimately precede a type in a declaration; anything else that sits in
# that position and is defined nowhere is FX9/engine syntax the effect compiler swallowed.
HLSL_DECL_KEYWORDS = {
    "static", "const", "uniform", "extern", "inline", "precise", "groupshared", "volatile",
    "row_major", "column_major", "linear", "centroid", "nointerpolation", "sample",
    "noperspective", "snorm", "unorm", "in", "out", "inout", "point", "line", "triangle",
    "lineadj", "triangleadj", "typedef", "struct", "class", "interface", "cbuffer", "tbuffer",
    "enum", "namespace", "sampler", "register", "return", "case", "break", "continue", "default",
}
RE_WORD = re.compile(r"[A-Za-z_]\w*")
# `shared root_descriptor12 cbuffer cbTerrainNode : register(b1, space3)` - the tags in front of
# a block opener, which `RE_GLOBAL` cannot see because the line has no `;`
RE_BLOCK_OPENER = re.compile(r"^[ \t]*(?P<mods>(?:[A-Za-z_]\w*[ \t]+)*?)"
                             r"(?:struct|class|interface|cbuffer|tbuffer|enum)\b")

# types the HLSL compiler knows without any shipped file defining them
HLSL_BUILTIN_TYPES = (
    {"void", "bool", "int", "uint", "dword", "half", "float", "double", "min16float", "min10float",
     "min16int", "min12int", "min16uint", "vector", "matrix", "string", "sampler",
     "SamplerState", "SamplerComparisonState", "Buffer", "RWBuffer", "StructuredBuffer",
     "RWStructuredBuffer", "ByteAddressBuffer", "RWByteAddressBuffer", "AppendStructuredBuffer",
     "ConsumeStructuredBuffer", "Texture1D", "Texture1DArray", "Texture2D", "Texture2DArray",
     "Texture2DMS", "Texture2DMSArray", "Texture3D", "TextureCube", "TextureCubeArray",
     "RWTexture1D", "RWTexture1DArray", "RWTexture2D", "RWTexture2DArray", "RWTexture3D",
     "RaytracingAccelerationStructure", "InputPatch", "OutputPatch", "line", "triangle"}
    | {f"{base}{n}" for base in ("float", "int", "uint", "bool", "double", "half", "min16float")
       for n in ("", "1", "2", "3", "4")}
    | {f"{base}{r}x{c}" for base in ("float", "int", "uint", "bool", "double", "half")
       for r in "1234" for c in "1234"}
)


class Corpus:
    def __init__(self, src: Path):
        self.src = src
        self.files: dict[str, FileInfo] = OrderedDict()
        for path in sorted(src.rglob("*")):
            if path.suffix.lower() not in (".fx", ".fxh"):
                continue
            rel = str(path.relative_to(src)).replace("\\", "/")
            self.files[rel] = FileInfo(rel, path.read_text(encoding="utf-8", errors="replace"))
        self.defs: dict[str, list[dict]] = defaultdict(list)
        for fi in self.files.values():
            for d in fi.defs:
                self.defs[d["name"]].append(
                    {"file": fi.rel, "kind": d["kind"], "line": d["line"], "cond": d["cond"]}
                )
        self.unresolved: set[tuple[str, str]] = set()
        self._closure: dict[str, list[str]] = {}
        self._order: dict[str, dict[str, int]] = {}
        # declaration tags: a token that is defined nowhere, only ever appears in the modifier
        # position of a declaration, and is not a type - i.e. FX9 syntax such as
        # `shared often_changed Texture3D cVoxelTex;`, which the engine's effect compiler accepted
        # and which is not a symbol at all.
        self.word_counts: Counter = Counter()
        self.mod_counts: Counter = Counter()
        for fi in self.files.values():
            for line in fi.lines:
                for t in RE_WORD.findall(line):
                    self.word_counts[t] += 1
                for rx in (RE_GLOBAL, RE_BLOCK_OPENER):
                    m = rx.match(line)
                    if m:
                        for t in m.group("mods").split():
                            self.mod_counts[t] += 1
        self.tags: dict[str, int] = {
            t: n for t, n in self.mod_counts.items()
            if t not in HLSL_DECL_KEYWORDS and t not in HLSL_BUILTIN_TYPES
            and t not in self.defs and t not in NON_TYPE and n == self.word_counts.get(t, 0)
        }

    # ---- include graph ------------------------------------------------------------------
    def resolve(self, inc: str, from_rel: str) -> str | None:
        """The shipped tree spells every include relative to the including file
        (`../include/x.fxh` from fx/) or as a bare name from include/.  Try both, plus a
        root-relative form; report anything that still misses instead of guessing."""
        base = posixpath.dirname(from_rel)
        for cand in (posixpath.normpath(posixpath.join(base, inc)),
                     posixpath.normpath(inc),
                     posixpath.normpath(posixpath.join("include", inc))):
            if cand in self.files:
                return cand
        return None

    def closure(self, rel: str) -> list[str]:
        """Transitive #include closure in first-visit (i.e. translation-unit) order, `rel` first."""
        if rel in self._closure:
            return self._closure[rel]
        order: list[str] = []
        seen: set[str] = set()

        def walk(cur: str, stack: tuple[str, ...]) -> None:
            if cur in seen:
                return
            seen.add(cur)
            order.append(cur)
            for inc, _line in self.files[cur].includes:
                target = self.resolve(inc, cur)
                if target is None:
                    self.unresolved.add((cur, inc))
                    continue
                if target in stack:      # include cycle: guard-protected, ignore the back edge
                    continue
                walk(target, stack + (cur,))

        walk(rel, ())
        self._closure[rel] = order
        self._order[rel] = {f: i for i, f in enumerate(order)}
        return order

    def headers(self, rel: str) -> list[str]:
        return [f for f in self.closure(rel) if f != rel]

    def reaches(self, rel: str, header: str) -> bool:
        return header in self._order[rel] if rel in self._order else header in self.closure(rel)

    # ---- classification -----------------------------------------------------------------
    def classify(self, fx_rel: str, sym: str, kind: str, at_file: str, at_line: int) -> dict:
        """Where is `sym` defined, and does the effect's own closure reach it in time?"""
        sites = [s for s in self.defs.get(sym, []) if s["kind"] != "member"]
        closures = self.closure(fx_rel)
        order = self._order[fx_rel]

        if kind == "redefinition":
            return {"class": "redefined", "files": [at_file]}

        if not sites:
            if sym in self.tags:
                return {"class": "fx9_modifier", "files": []}
            return {"class": "nowhere", "files": []}

        inside = [s for s in sites if s["file"] in order]
        if inside:
            free = [s for s in inside if not s["cond"]]
            if free:
                use_pos = (order.get(at_file, len(order)), at_line)
                def_pos = [(order[s["file"]], s["line"]) for s in free]
                if any(p <= use_pos for p in def_pos):
                    return {"class": "in_closure",
                            "files": sorted({s["file"] for s in free} | {at_file})}
                return {"class": "in_closure_after_use", "files": sorted({s["file"] for s in free})}
            return {"class": "in_closure_guarded", "guard": inside[0]["cond"],
                    "files": sorted({s["file"] for s in inside})}

        header_sites = [s for s in sites if s["file"].endswith(".fxh")]
        if header_sites:
            return {"class": "out_of_closure", "files": sorted({s["file"] for s in header_sites})}
        return {"class": "effect_local", "files": sorted({s["file"] for s in sites})}


# --------------------------------------------------------------------------------------------
# diagnostics: what the compiler actually said, with the symbol names
# --------------------------------------------------------------------------------------------

RE_DIAG = re.compile(r"^(.*?):(\d+):(\d+): error(?: \[[^\]]*\])?: (.*)$")
RE_SYM = (
    ("undeclared", re.compile(r"use of undeclared identifier '([^']+)'")),
    ("unknown_type", re.compile(r"unknown type name '([^']+)'")),
    ("redefinition", re.compile(r"redefinition of '([^']+)'")),
)


def find_dxc() -> str | None:
    best = None
    for root in (Path(r"C:\Program Files (x86)\Windows Kits\10\bin"), Path(r"C:\Program Files\Windows Kits\10\bin")):
        if not root.is_dir():
            continue
        for cand in root.glob("*/x64/dxc.exe"):
            if best is None or str(cand) > str(best):
                best = cand
    return str(best) if best else None


def parse_diags(text: str, fx_rel: str) -> list[dict]:
    """Every symbol-bearing error of one DXC run, with the corpus-relative file it occurred in."""
    base = posixpath.dirname(fx_rel)
    out = []
    for line in text.splitlines():
        m = RE_DIAG.match(line)
        if not m:
            continue
        loc, msg = m.group(1), m.group(4)
        sym = kind = None
        for k, rx in RE_SYM:
            sm = rx.search(msg)
            if sm:
                sym, kind = sm.group(1), k
                break
        rel = posixpath.normpath(posixpath.join(base, loc.replace("\\", "/"))) if loc else fx_rel
        out.append({"symbol": sym, "kind": kind, "file": rel, "line": int(m.group(2)), "msg": msg})
    return out


def harvest(prepped: Path, dxc: str, jobs: list[tuple[str, str, str]], cache_path: Path,
            recompile: bool) -> dict[str, dict]:
    """Compile the failing entries exactly as compile_all.py does, but keep the full text."""
    cache: dict[str, dict] = {}
    if cache_path.is_file() and not recompile:
        try:
            cache = json.loads(cache_path.read_text(encoding="utf-8"))
        except json.JSONDecodeError:
            cache = {}
    todo = [j for j in jobs if "|".join(j) not in cache]
    for n, (rel, stage, entry) in enumerate(todo, 1):
        fx = prepped / rel
        proc = subprocess.run(
            [dxc, "-T", stage, "-E", entry, fx.name, "-Fo", "NUL"],
            cwd=str(fx.parent), capture_output=True, text=True, errors="replace",
        )
        cache["|".join((rel, stage, entry))] = {
            "rc": proc.returncode,
            "truncated": (proc.stdout + proc.stderr).count(": error:") >= DXC_ERROR_CAP,
            "diags": parse_diags(proc.stdout + proc.stderr, rel),
        }
        if n % 50 == 0:
            print(f"  compiled {n}/{len(todo)}", file=sys.stderr)
    if cache_path:
        cache_path.parent.mkdir(parents=True, exist_ok=True)
        cache_path.write_text(json.dumps(cache, indent=1), encoding="utf-8")
    return cache


CLASSES = ("in_closure", "in_closure_after_use", "in_closure_guarded", "redefined",
           "out_of_closure", "effect_local", "fx9_modifier", "nowhere")
# where a *missing symbol* can come from, worst-first for one entry reporting the same name twice
PRIORITY = {c: i for i, c in enumerate(
    ("nowhere", "fx9_modifier", "effect_local", "out_of_closure", "in_closure_guarded",
     "in_closure_after_use", "redefined", "in_closure"))}


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--src", required=True, help="shipped shader tree (has fx/ and include/)")
    ap.add_argument("--effects", required=True, help="tools/shaderprep/effects.json")
    ap.add_argument("--results", required=True, help="compile_all.py results json")
    ap.add_argument("--json", required=True, help="report output")
    ap.add_argument("--prepped", default=None, help="preprocessed tree (default %%TEMP%%\\opencode\\shaders-prepped)")
    ap.add_argument("--dxc", default=None)
    ap.add_argument("--diag", default=None, help="diagnostics cache (default: <results>.diags.json)")
    ap.add_argument("--recompile", action="store_true", help="ignore the diagnostics cache")
    ap.add_argument("--no-compile", action="store_true", help="closure only; no symbol analysis")
    args = ap.parse_args(argv)

    src = Path(args.src)
    if not src.is_dir():
        print(f"source not found: {src}", file=sys.stderr)
        return 2
    corpus = Corpus(src)
    effects = json.loads(Path(args.effects).read_text(encoding="utf-8"))
    results = json.loads(Path(args.results).read_text(encoding="utf-8"))

    prepped = Path(args.prepped) if args.prepped else Path(os.environ.get("TEMP", ".")) / "opencode" / "shaders-prepped"
    cache_path = Path(args.diag) if args.diag else Path(args.results).with_suffix(".diags.json")

    fails = [r for r in results if not r["ok"]]
    jobs = sorted({(r["file"], r["stage"], r["entry"]) for r in fails})

    diags: dict[str, dict] = {}
    dxc = None if args.no_compile else (args.dxc or find_dxc())
    if dxc and prepped.is_dir():
        print(f"harvesting full diagnostics for {len(jobs)} failing entries with {dxc}", file=sys.stderr)
        diags = harvest(prepped, dxc, jobs, cache_path, args.recompile)
    else:
        print("dxc / prepped tree unavailable: symbols cannot be named", file=sys.stderr)

    blanked = sum(1 for r in fails if "'X'" in (r.get("error") or ""))

    report: dict = {"corpus": {}, "effects": {}, "answers": {}}
    report["corpus"] = {
        "shader_files": len(corpus.files),
        "effect_files": sum(1 for f in corpus.files if f.endswith(".fx")),
        "header_files": sum(1 for f in corpus.files if f.endswith(".fxh")),
        "include_lines": sum(len(fi.includes) for fi in corpus.files.values()),
        "unresolved_includes": len(corpus.unresolved),
        # .fx files the technique parser in preprocess.py never sees, so effects.json/compile_all
        # never compile them: their headers are reachable in principle but absent from the measurement
        "fx_without_techniques": sorted(f for f in corpus.files
                                        if f.endswith(".fx") and f not in effects),
        "header_reach": {h: 0 for h in corpus.files if h.endswith(".fxh")},
    }

    per_effect: dict[str, dict] = {}
    for rel in sorted(effects):
        headers = corpus.headers(rel)
        per_effect[rel] = {"closure_size": len(headers), "closure": headers, "entries": [],
                           "missing": {c: 0 for c in CLASSES},
                           "symbols": {}, "failing": 0, "truncated": 0}
        for h in headers:
            report["corpus"]["header_reach"][h] += 1

    sym_entries: dict[tuple[str, str], set] = defaultdict(set)   # (symbol, class) -> entry keys
    sym_effects: dict[tuple[str, str], set] = defaultdict(set)   # (symbol, class) -> {fx}
    pair_entries: Counter = Counter()                            # (symbol, defining file) -> entries
    pair_effects: dict[tuple[str, str], set] = defaultdict(set)

    for r in results:
        rel, stage, entry = r["file"], r["stage"], r["entry"]
        eff = per_effect.setdefault(rel, {"closure_size": len(corpus.headers(rel)),
                                          "closure": corpus.headers(rel), "entries": [],
                                          "missing": {c: 0 for c in CLASSES}, "symbols": {},
                                          "failing": 0, "truncated": 0})
        row = {"stage": stage, "entry": entry, "technique": r.get("technique"), "ok": r["ok"],
               "error": r.get("error", ""), "missing": {}, "truncated": False}
        if not r["ok"]:
            d = diags.get("|".join((rel, stage, entry)), {})
            row["truncated"] = bool(d.get("truncated"))
            eff["failing"] += 1
            eff["truncated"] += int(row["truncated"])
            seen: dict[str, dict] = {}
            for diag in d.get("diags", []):
                sym = diag["symbol"]
                if not sym:
                    continue
                c = corpus.classify(rel, sym, diag["kind"], diag["file"], diag["line"])
                prev = seen.get(sym)
                if prev is None or PRIORITY[c["class"]] > PRIORITY[prev["class"]]:
                    seen[sym] = {"class": c["class"], "guard": c.get("guard"),
                                 "files": c["files"], "used_at": f"{diag['file']}:{diag['line']}"}
            row["missing"] = dict(sorted(seen.items()))
            for sym, info in seen.items():
                eff["missing"][info["class"]] += 1
                eff["symbols"][sym] = info["class"]
                sym_entries[(sym, info["class"])].add((rel, stage, entry))
                sym_effects[(sym, info["class"])].add(rel)
                if info["class"] in ("out_of_closure", "effect_local"):
                    for f in info["files"]:
                        pair_entries[(sym, f)] += 1
                        pair_effects[(sym, f)].add(rel)
        eff["entries"].append(row)

    report["effects"] = per_effect

    # ---- Q2: which failing entries name a symbol their own closure lacks -----------------
    rows = [(rel, row) for rel, eff in per_effect.items() for row in eff["entries"] if not row["ok"]]
    def has(row, *cls):
        return any(v["class"] in cls for v in row["missing"].values())

    out_rows = [r for r in rows if has(r[1], "out_of_closure")]
    nowhere_rows = [r for r in rows if has(r[1], "nowhere")]
    local_rows = [r for r in rows if has(r[1], "effect_local")]
    mod_rows = [r for r in rows if has(r[1], "fx9_modifier")]
    guard_rows = [r for r in rows if has(r[1], "in_closure_guarded")]
    after_rows = [r for r in rows if has(r[1], "in_closure_after_use")]
    inside_only = [r for r in rows if r[1]["missing"] and not has(
        r[1], "out_of_closure", "nowhere", "effect_local", "fx9_modifier")]
    nosym = [r for r in rows if not r[1]["missing"]]

    def ranked(cls: str, n=15):
        counts = {s: len(v) for (s, c), v in sym_entries.items() if c == cls}
        return [{"symbol": s, "entries": v, "effects": len(sym_effects[(s, cls)]),
                 "defined_in": sorted({f for (sym, f) in pair_entries if sym == s})}
                for s, v in sorted(counts.items(), key=lambda kv: (-kv[1], kv[0]))[:n]]

    q2 = {
        "failing_entries": len(rows),
        "entries_out_of_closure": len(out_rows),
        "entries_nowhere": len(nowhere_rows),
        "entries_effect_local": len(local_rows),
        "entries_fx9_modifier": len(mod_rows),
        "entries_in_closure_guarded": len(guard_rows),
        "entries_in_closure_after_use": len(after_rows),
        "entries_only_in_closure": len(inside_only),
        "entries_without_symbol_diagnostics": len(nosym),
        "entries_any_symbol_not_in_closure": len(
            [r for r in rows if has(r[1], "out_of_closure", "nowhere", "effect_local")]),
        "entries_any_symbol_not_resolvable": len([r for r in rows if has(r[1], "out_of_closure")]),
        "entries_truncated": sum(1 for r in rows if r[1]["truncated"]),
        "unique_symbols_out_of_closure": sum(1 for (s, c) in sym_entries if c == "out_of_closure"),
        "unique_symbols_nowhere": sum(1 for (s, c) in sym_entries if c == "nowhere"),
        "unique_symbols_effect_local": sum(1 for (s, c) in sym_entries if c == "effect_local"),
        "unique_symbols_fx9_modifier": sum(1 for (s, c) in sym_entries if c == "fx9_modifier"),
        "top_out_of_closure": ranked("out_of_closure"),
        "top_nowhere": ranked("nowhere", 25),
        "top_effect_local": ranked("effect_local", 10),
        "top_fx9_modifier": ranked("fx9_modifier", 10),
    }

    # ---- Q3: is the shipped include graph sufficient? ------------------------------------
    reach = report["corpus"]["header_reach"]
    pairs = [{"symbol": sym, "defined_in": f, "entries": n, "effects": len(pair_effects[(sym, f)]),
              "effects_reaching_file": reach.get(f, 0)}
             for (sym, f), n in sorted(pair_entries.items(), key=lambda kv: (-kv[1], kv[0]))[:20]]
    dead_headers = sorted([h for h, n in reach.items() if n == 0])
    # of those, which are reached by an .fx outside the compiled 84 (coverage) and which by none?
    dead_reach = {}
    for h in dead_headers:
        dead_reach[h] = [f for f in corpus.files
                         if f.endswith(".fx") and corpus.reaches(f, h)]
    q3 = {
        "pairs": pairs,
        "headers_reached_by_no_effect": dead_headers,
        "dead_header_reached_by_fx": dead_reach,
        "symbols_defined_nowhere": q2["top_nowhere"],
        "graph_can_supply_out_of_closure": [p for p in pairs if p["effects_reaching_file"] > 0],
    }
    report["corpus"]["fx9_declaration_tags"] = corpus.tags

    # ---- Q4: does "each .fx sees the union corpus" hold? ---------------------------------
    effect_rows = []
    for rel in sorted(per_effect):
        eff = per_effect[rel]
        effect_rows.append({"file": rel, "closure_size": eff["closure_size"],
                            "entries": len(eff["entries"]), "failing": eff["failing"],
                            "truncated": eff["truncated"],
                            "entries_with_symbols": sum(1 for r in eff["entries"]
                                                        if not r["ok"] and r["missing"]),
                            **eff["missing"]})
    suff = [e for e in effect_rows if e["failing"] and
            not (e["out_of_closure"] or e["nowhere"] or e["effect_local"] or e["fx9_modifier"])]
    suff_named = [e for e in suff if e["entries_with_symbols"]]
    suff_nosym = [e for e in suff if not e["entries_with_symbols"]]
    report["answers"] = {
        "q1_closure": effect_rows, "q2": q2, "q3": q3,
        "q4": {
            "closure_sufficient_and_still_fails": [e["file"] for e in suff_named],
            "closure_sufficient_entries": sum(e["entries_with_symbols"] for e in suff_named),
            "closure_sufficient_named_entries": q2["entries_only_in_closure"],
            "no_symbol_diagnostics": [e["file"] for e in suff_nosym],
            "no_symbol_diagnostics_entries": q2["entries_without_symbol_diagnostics"],
        },
    }

    # ---- print ---------------------------------------------------------------------------
    c = report["corpus"]
    print(f"corpus: {c['shader_files']} shader files ({c['effect_files']} .fx, {c['header_files']} .fxh), "
          f"{c['include_lines']} #include lines, {c['unresolved_includes']} unresolved")
    print(f"results: {len(results)} entries, {len(fails)} failing, "
          f"{blanked} with identifiers blanked by compile_all.first_error")
    if c["fx_without_techniques"]:
        print(f".fx files effects.json never compiles (technique parser misses them): "
              f"{', '.join(c['fx_without_techniques'])}")
    print()
    print("Q1  closure headers per effect")
    for e in sorted(effect_rows, key=lambda x: (-x["closure_size"], x["file"])):
        print(f"  {e['closure_size']:3d}  {e['file']}")
    sizes = sorted(e["closure_size"] for e in effect_rows)
    print(f"\nQ1  min {sizes[0]}  median {sizes[len(sizes)//2]}  max {sizes[-1]}  "
          f"(67 headers exist; one effect reaches at most {sizes[-1]})")
    print()
    print("Q2  failing entries (n = 341)")
    for k, label in (("entries_out_of_closure", ">=1 symbol defined in a shipped header OUTSIDE the closure"),
                     ("entries_nowhere", ">=1 symbol defined in NO shipped file (engine-injected define)"),
                     ("entries_effect_local", ">=1 symbol defined only in another effect's .fx"),
                     ("entries_fx9_modifier", ">=1 token that is an FX9 modifier, not a symbol"),
                     ("entries_in_closure_guarded", ">=1 symbol present but behind an inactive #if"),
                     ("entries_in_closure_after_use", ">=1 symbol present but defined after the use"),
                     ("entries_only_in_closure", "all named symbols are inside the closure"),
                     ("entries_without_symbol_diagnostics", "no symbol in the diagnostics at all")):
        print(f"  {q2[k]:4d}  {label}")
    print(f"  ----  union: {q2['entries_any_symbol_not_in_closure']} entries name at least one symbol their "
          f"closure does not define (header, .fx-local or nowhere)")
    print(f"  ({q2['entries_truncated']} of those entries hit DXC's {DXC_ERROR_CAP}-error cap: symbol sets are lower bounds)")
    if c.get("fx9_declaration_tags"):
        print("\n  declaration tags used by shipped code but defined in no shipped file "
              "(FX9/engine syntax, not symbols):")
        print("    " + ", ".join(f"{k}({v} lines)" for k, v in c["fx9_declaration_tags"].items()))
    print("\n  top symbols defined OUTSIDE the closure (fixable by an include edge):")
    for x in q2["top_out_of_closure"]:
        print(f"    {x['entries']:4d} entries {x['effects']:3d} effects  {x['symbol']:<34} "
              f"{', '.join(x['defined_in'][:3])}")
    print("\n  top symbols defined in NO shipped file (engine define table):")
    print("    " + ", ".join(f"{x['symbol']}({x['entries']})" for x in q2["top_nowhere"][:16]))
    if q2["top_effect_local"]:
        print("\n  symbols defined only in another effect .fx:")
        for x in q2["top_effect_local"]:
            print(f"    {x['entries']:4d}  {x['symbol']:<34} {', '.join(x['defined_in'][:3])}")
    if q2["top_fx9_modifier"]:
        print("\n  FX9 modifiers mis-read as identifiers (preprocess.py gap):")
        print("    " + ", ".join(f"{x['symbol']}({x['entries']})" for x in q2["top_fx9_modifier"]))
    print("\nQ3  (symbol -> defining file) ranked, with how many of the 84 effects reach that file")
    for p in q3["pairs"]:
        print(f"    {p['entries']:4d} ent {p['effects']:3d} fx  {p['symbol']:<34} -> {p['defined_in']:<38} "
              f"reached by {p['effects_reaching_file']:2d}/84 effects")
    print("\n  headers reached by NO effect:")
    for h in dead_headers:
        by = q3["dead_header_reached_by_fx"][h]
        print(f"    {h:<44} {'reached by ' + ', '.join(by) if by else 'reached by no .fx at all'}")
    print(f"\nQ4  effects whose failing symbols are ALL inside their own closure "
          f"(a missing include cannot be the cause): {len(report['answers']['q4']['closure_sufficient_and_still_fails'])}")
    if not diags:
        print("     (symbol analysis skipped: no compiler diagnostics available)")
    else:
        for f in report["answers"]["q4"]["closure_sufficient_and_still_fails"]:
            print(f"     {f}")
        print(f"    ... and {len(report['answers']['q4']['no_symbol_diagnostics'])} more that fail with no symbol "
              f"diagnostic at all: {', '.join(report['answers']['q4']['no_symbol_diagnostics'])}")

    Path(args.json).parent.mkdir(parents=True, exist_ok=True)
    Path(args.json).write_text(json.dumps(report, indent=1), encoding="utf-8")
    print(f"\nreport -> {args.json}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
