# Audit — tools and build configuration

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: `tools\`, `docs\reference\testings\`, every `*.csproj`, and the build/CI configuration.
Question asked of each item: **is this engine code (a rule the viewer may own) or game data (a
value that must be read from a shipped file or a decompiled address)?** `src\` was read-only for
this audit; no file outside this document was modified.

**Tooling superseded 2026-11-24.** The `tools\ghidra_12.2_PUBLIC` paths quoted below are the record
of what this audit inspected. The install is now `tools\Ghidra_12.3-DEV_2026-11-24` (official master
build, 12.3-DEV); `tools\ANNO_GHIDRA_UPDATE.md` records that change. The old folder was deleted on
2026-11-24 (one install only), and `ghidra_session.py` derives the new path.

Companion document: `docs\anno1800\audit\INVENTED-AUDIT.md` covers `src\IslandEditor.Viewer` only. This one covers
the layer *around* it — the tools that produce the evidence, and the configuration that builds it.

---

## 0. Verdict summary

| area | verdict |
|---|---|
| **`tools\HardcodeAudit` + `tools\PredefinedTrace`** | Both exist and produce `docs/anno1800/audit/HARDCODE-AUDIT.md`, `docs/anno1800/audit/HARDCODE-AUDIT-TABLES.md` and `docs/anno1800/audit/PREDEFINED-VALUES.md`. No CI runs them, so the rule stays review-enforced. |
| `tools\annore\*` (PyGhidra layer) | Sound method, several absolute user paths, one cache bug that silently defeats `--raw`. |
| `tools\annore\apply_types.py` | Absolute paths; struct fields cite a "supplied field map", not an address or a file. |
| `tools\ShaderAudit` | Clean on the parsing side; one hardcoded game path, one silent fallback, swallowed decode failures. |
| `tools\DdsAudit` | **Two DXGI format labels are wrong — one of them names a format that does not exist.** |
| `tools\SoundAudit`, `tools\RdaConsole` | Silent `maindata` fallback; hardcoded shipped-path prefixes. |
| `tools\FileDbDiff` | Three absolute Steam paths with no env override; a hardcoded archive count. |
| `docs\anno1800\reference\testings\VisualTest.ps1` | **Repeats a failure AGENTS.md records verbatim: a hand-written PNG decoder.** Its PASS/FAIL gate is three invented thresholds. |
| `*.csproj` / build config | No absolute paths in any csproj. No `Directory.Build.props`, no `.editorconfig`, no `global.json`, no CI, no build wrapper. Two csproj files carry a dead conditional path. |

Count: 7 hardcoded absolute paths, 9 silent fallbacks, 4 invented thresholds, and 4 game-content
literals typed into a tool rather than read.

---

## 1. The hardcode audits

`tools\HardcodeAudit` (`HardcodeAudit.exe [root] [out]`) writes the substitution table and
`tools\PredefinedTrace` (`PredefinedTrace.exe [root] [out]`) writes the named-literal table. Current
runs: `644` substitution findings (`P0 33 / P1 183 / P2 360 / P3 68`) and `360` named values
(`181` cited, `176` code shape, `3` with no established origin). Both tools are read-only over
`src\`.

There is **no CI and no build step** that runs either tool, and no `.github`/`*.yml` workflow
anywhere outside `third_party\` and `data\script\`. The rule is therefore enforced by review plus
the two generated docs, not by a failing build.

The findings below (§3–§6) are the class of literal the audits exist to catch: a game value typed
into a tool with no file/address provenance. `VisualTest.ps1:15`, `VisualTest.ps1:172`,
`VisualTest.ps1:184`, `file_db_diff.py:703` and `live_read.py:90-91` are flagged by them today.

---

## 2. Build configuration

### 2.1 Absolute paths in csproj — none

All eleven project files resolve dependencies relatively:

- `src\IslandEditor.Formats\IslandEditor.Formats.csproj` — `third_party\AnnoMods.BBDom.dll` via
  `$(MSBuildThisFileDirectory)..\..\third_party\` (the only file using `MSBuildThisFileDirectory`;
  the rest use plain `..\..\`).
- `src\IslandEditor.Sequence\`, `src\IslandEditor.Viewer\` — `..\..\third_party\*.dll`, and
  `dxcompiler.dll` / `dxil.dll` linked with `CopyToOutputDirectory`.

No csproj contains `C:\`, `D:\`, a user name, or a game folder. **This part is correct.**

### 2.2 Missing configuration files

| file | status | consequence |
|---|---|---|
| `Directory.Build.props` | absent | `LangVersion`, `Nullable`, `AllowUnsafeBlocks`, `Platforms` are re-declared per project and have drifted (see 2.3). |
| `Directory.Build.targets` | absent | no repo-wide target, so nowhere for a gate like §1 to hook in even if it existed. |
| `.editorconfig` | absent | no shared style/analyzer baseline; the tab-vs-space and `Nullable` split below is unenforced. |
| `global.json` | absent | `TargetFramework` is `net10.0` and the installed SDK on this machine is `11.0.100-rc.3.26522.148` (from `tools\DdsAudit\obj\project.assets.json:64`). A release SDK moving to a new major would silently change the compiler used. |
| `NuGet.config` | absent | only the user-level `%APPDATA%\NuGet\NuGet.Config` applies. |
| CI | absent | nothing builds this repo automatically; every csproj is built by hand per `docs\anno1800\process\BUILD.md:20`. |

**Classification:** build configuration — engine/tooling, allowed, but its *absence* is what lets
§1's fake gate stand. **Fix:** add a `Directory.Build.props` holding the shared `TargetFramework`,
`LangVersion`, `Nullable` and `Platforms`, and a `global.json` pinning the SDK.

### 2.3 Per-project drift

- `src\IslandEditor.Core\IslandEditor.Core.csproj:7` and
  `src\IslandEditor.Formats\IslandEditor.Formats.csproj:7` — `<Nullable>annotations</Nullable>`
  while `Sequence`, `Viewer` and all four tool projects use `enable`. **Classification:** build
  config. **Fix:** pick one (`enable`) and put it in `Directory.Build.props`.
- `src\IslandEditor.Core\IslandEditor.Core.csproj:17` — `<ItemGroup>` with no children;
  `:19` — `<ItemGroup />`. Dead elements. **Fix:** delete.
- `tools\ShaderAudit\ShaderAudit.csproj:12-16` and `tools\SoundAudit\SoundAudit.csproj:12-16` —
  two `ProjectReference` entries, the first pointing at `..\..\IslandEditor.Formats\…` (a path that
  has not existed since the tree moved to `src\`), the second at `..\..\src\IslandEditor.Formats\…`,
  both guarded by `Condition="Exists(...)"`. If neither exists the `ItemGroup` is silently empty
  and the build fails much later with unresolved `IslandEditor.Formats` namespaces instead of
  saying "the project reference is missing". **Classification:** silent fallback in build config.
  **Fix:** one unconditional `<ProjectReference Include="..\..\src\IslandEditor.Formats\IslandEditor.Formats.csproj" />`,
  as `DdsAudit.csproj:13` and `RdaConsole.csproj:13-14` already do.
- `src\IslandEditor.Viewer\IslandEditor.Viewer.csproj:44` — `<PackageReference Include="StbImageSharp" Version="2.30.16" />`.
  This is a C# port of stb_image, not the C library the engine links. AGENTS.md permits "the same
  libraries the engine uses (stb_image, …)"; a port is a reimplementation of the decoder whose
  behaviour must be proven equal. **Classification:** engine code, allowed with a caveat.
  **Fix:** none required if the PNG path is verified against the engine's own output; otherwise
  state the port in the doc where the PNG results are reported.

---

## 3. `tools\annore\` — the Ghidra/PyGhidra layer

The method here is the strongest in the repo: `ghidra_session.py:19-25` states and relies on
PyGhidra's transient-project guarantee, `ghidra_session.py:299-301` implements AGENTS.md item 7
(turning off "eliminate unreachable code"), and `ghidra_cli.py:288` keeps the corpus output
contract. The findings below are path handling and two correctness bugs, not method.

### 3.1 Hardcoded absolute user paths

**`tools\annore\ghidra_session.py:47`**
`DEFAULT_INSTALL_DIR = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\ghidra_12.2_PUBLIC"`
— absolute path containing a user name and the current checkout location.
— **engine code (tooling)**, allowed, but not portable.
— **Fix:** derive it, as `ghidra.ps1:61-62` already does correctly:
`os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "tools", "ghidra_12.2_PUBLIC")`.

**`tools\annore\ghidra_session.py:48`**
`DEFAULT_PROJECT_ROOT = r"C:\Users\vadim\AppData\Local\Temp\opencode\annore"`
— absolute path into one user's temp tree.
— **engine code (tooling)**.
— **Fix:** `os.path.join(tempfile.gettempdir(), "opencode", "annore")`, keeping
`ANNO_PROJECT_ROOT` (line 86) as the override.

**`tools\annore\apply_types.py:44-45`**
```
GHIDRA  = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\ghidra_12.2_PUBLIC"
PROJ_DIR = r"C:\Users\vadim\AppData\Local\Temp\opencode\annore\ghproj_renderers"
```
— two absolute paths, **and unlike `ghidra_session.py` there is no environment override at all**;
`apply_types.py:49` writes `os.environ["GHIDRA_INSTALL_DIR"] = GHIDRA` unconditionally, so it also
overrides a correctly-set `GHIDRA_INSTALL_DIR` from the caller.
— **engine code (tooling)**.
— **Fix:** `import ghidra_session` and use `gs.install_dir()` / `gs.project_root()`, and only set
`GHIDRA_INSTALL_DIR` if it is unset.

**`tools\annore\parse_fileio.py:297`**
`root = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"` inside the `--verify` branch.
— absolute path, **not overridable by any flag**, while the same script already has `--install`
(line 133) for the *filter*. So `--verify` verifies against one machine's Steam library no matter
what the trace actually came from.
— **game install location (not game content)**, but hardcoded.
— **Fix:** add `--game-root` and default it from the `--install` value or `ANNO1800_DIR`.

**`tools\annore\parse_fileio.py:299`**
`rel = path.split("Anno 1800\\", 1)[-1]` — splits on a hardcoded, case-sensitive folder name.
If the trace recorded a different casing or a different install root, `rel` becomes the whole path,
`os.path.getsize` raises, and line 303's `except OSError: pass` prints `disk ?`. The verify table
then silently reads "?" for every row while still looking like a successful run.
— **game data path handling**.
— **Fix:** derive the root prefix once (`os.path.commonpath`) and strip it; and report a count of
unresolved rows instead of a bare `?`.

**`tools\annore\parse_fileio.py:53`**
`DEFAULT_INSTALL = r"steamapps\common\anno 1800"` — a hardcoded install subpath used as the default
*path filter*, so a non-Steam install reports `distinct paths 0` with no error.
— **game install location**.
— **Fix:** require `--install` or `--all` explicitly; do not silently filter to nothing.

**`tools\annore\ghidra.ps1:63`**
`$DefaultProjectRoot = Join-Path $env:TEMP 'opencode\annore'` — same temp assumption, but here it is
correctly overridable by `ANNO_PROJECT_ROOT` / `--root`, and `ghidra.ps1:61-62` derives the Ghidra
install from `$PSScriptRoot`. This file is the model the two Python files should follow.
— engine code (tooling), allowed.

### 3.2 `--raw` is silently ignored on a cache hit

**`tools\annore\ghidra_session.py:323-327`**
```
key = self.hex(f.getEntryPoint())
if use_cache and not refresh and key in self._decomp_cache:
    hit = dict(self._decomp_cache[key]); hit["cached"] = True; return hit
```
The cache key is the entry point alone. It does not include `eliminate_unreachable` or `timeout`,
both of which change the output. `ghidra_cli.py:95-97` passes
`eliminate_unreachable=not fl.get("--raw")` with `use_cache` left at its default `True`.

Consequence: `ghidra.ps1 decomp 141c42170` followed by `ghidra.ps1 decomp 141c42170 --raw` in the
same session returns the **first** result and reports it as if `--raw` had been applied. This is
the exact option AGENTS.md item 7 exists for (`.text1` blocks the decompiler drops), so a
researcher who adds `--raw` to check a block that "disappeared" gets the disappeared version back
and concludes the block is really gone.
— **engine code (tooling) — a correctness defect, not a provenance one.**
— **Fix:** key the cache on `(entry, eliminate_unreachable, timeout)`, or set `use_cache=False`
whenever `eliminate_unreachable` is not the default.

### 3.3 Silent output swallowing in the headless fallback

**`tools\annore\ghidra.ps1:169-176`**
```
& $headless @a 2>&1 | ForEach-Object {
    $line = "$_"
    if ($line -match 'AnnoTool\.java>\s?(.*)$') { … }
    elseif ($line -match 'ERROR|Exception') { $line }
}
```
Every line that is not prefixed `AnnoTool.java>` and does not contain `ERROR`/`Exception` is
dropped. A Ghidra script that exits non-zero with a message that does not contain either word
prints nothing, and `$script:ToolExit` (line 176) is `$LASTEXITCODE` — which for
`analyzeHeadless` reflects the *launcher*, not necessarily the script. The result is a command that
can fail with empty output.
— engine code (tooling), silent fallback.
— **Fix:** always emit the exit code; print unmatched non-empty lines to stderr under a `# raw:`
prefix.

### 3.4 Documentation / code divergence

- **`tools\annore\ghidra.ps1:79`** — default project is `'ghproj_anim'`; `ghidra_session.py:49` is
  `"ghproj_anim"`. AGENTS.md:75 says the **authoritative** project is `ghproj` and AGENTS.md:76
  says to prefer `ghproj_anim` for new work. Both files default to the disposable copy, which is
  the right operational choice, but neither says so, and `ghidra_session.py:53`
  (`READ_ONLY_PROJECTS = ("ghproj",)`) only protects the authoritative one. — **Fix:** one comment
  in each file stating the default is deliberately the disposable annotated copy.
- **`tools\annore\ghidra_session.py:111`** — `if n.lower() == "anno1800": return n` — hardcodes the
  preferred project name inside `find_project_name`. Harmless (it only breaks ties among `.gpr`
  files) but it is a magic string. — **Fix:** take the preferred name as a parameter.
- **`tools\annore\ghidra_cli.py:318`** — the corpus header is written as
  `f"// ==== {s.hex(...)}  {name}  ({nbytes} bytes)"`, and `Session.hex` (line 208-213) strips the
  `0x` prefix. AGENTS.md:94 documents the header as `// ==== 0xADDR name`. The parser
  (`ghidra_cli.py:625`) tolerates both, so nothing breaks — but the documented corpus format is not
  the produced one. — **Fix:** emit `0x`, or correct AGENTS.md.
- **`tools\annore\ghidra_cli.py:598`** — `renderer = os.path.join(d, "renderer.c")` hardcodes a
  corpus filename that no command in this file ever produces (`corpus` writes `named.c`, `all.c`,
  `range_*.c`). `grep --file renderer` therefore always reports "no corpus files". — **Fix:** drop
  the name or generate it.
- **`tools\annore\ghidra_cli.py:700-705`** — in `--functions` / `--headers` mode the loop
  `continue`s before the `file_hits >= limit` check at line 714, so `--limit` is silently ignored.
  — **Fix:** apply the limit before the `continue`.

### 3.5 `apply_types.py` — field provenance is a "map", not an address

**`tools\annore\apply_types.py:129-144, 156-168, 178-186, 192-208`** — every field comment reads
`"map +0xNN"`. AGENTS.md:108-111 requires that any line touching a game value name *which shipped
file field, shipped shader `file:line`, or decompiled `address + line`* produced it. `"map"` is
none of the three; it is an external field list with no location recorded in the file.

The file is honest about its *rejections* — `apply_types.py:22-28` and `:367-374` give full
instruction-level evidence for why `FUN_141c3f7b0` is not `CEngineSettings` — and it does keep
unproven bytes as `unknown_XX` per AGENTS.md:31. That part is exemplary. What is missing is the
same rigour applied to the *accepted* fields.
— **game data (struct layout)**.
— **Fix:** replace `"map +0x90"` with `"0x141c34cd0 + 0x… (alloc 0x1B8)"`-style citations, or move
the map into a `docs\` file with its own provenance and reference it by section.

Two internal contradictions in the same file:

- **`tools\annore\apply_types.py:378`** — calls
  `apply_param(prog, dec, 0x141dab7f0, 0, ptr(dtm, cpass), "pass", "paramdab7f0")`, while the
  module docstring at **`:25`** says "FUN_141dab7f0 is `bool f(void)` (19 bytes, no parameters) --
  nothing to type." The call is therefore dead (it prints `SKIP … has only 0 decompiler params`)
  and contradicts the stated evidence. — **Fix:** delete line 378.
- **`tools\annore\apply_types.py:375`** — `--apply-3f7b0` is a real flag but is absent from the
  Usage block at `:33-38`. — **Fix:** list it.

**`tools\annore\apply_types.py:321, 386-393`** — `proj.close()` is called on the success path and in
the `except` at `:382`, but a failure between `:336` and `:384` other than the caught `Exception`
(e.g. `KeyboardInterrupt`) leaves the project open. — **Fix:** `try/finally`.

### 3.6 `atmosphere_eval.py` — a clamp that is not in the stated contract

**`tools\annore\atmosphere_eval.py:1-5`** cites `0x141fc95f0`, `0x141fc97e0` and `0x141c6e610` and
states the layout `{t, r, g, b, a}`, stride `0x14`, `EvalFloat4 -> lerp(rgb·a, …)`, alpha = 1.
That is the correct form of citation.

**`tools\annore\atmosphere_eval.py:37-49`** — `_seg` clamps at both ends:
`t <= keys[0][0]` returns the first key exactly, `t >= keys[-1][0]` returns the last key exactly,
and the fallthrough at `:49` returns the last key. Clamping is **not** mentioned in the docstring's
contract, and nothing in the file shows the engine clamps rather than extrapolates or wraps. The
output is printed to 6 decimal places, so a caller cannot tell a clamped value from an evaluated
one.
— **engine code (interpolation rule)** — but unproven.
— **Fix:** either cite the clamp (`disasm` at `0x141fc95f0` showing the compare-and-select) or print
`CLAMPED` next to any row where `t` is outside `[keys[0].t, keys[-1].t]`.

**`tools\annore\atmosphere_eval.py:69-72`** — `var(name)` is
`re.search(r"<%s><r>([-\d.eE+]+)" % name, local_xml)` — the **first** match anywhere in the whole
document, with no scoping to the block that owns the variance. If a variance element appears in more
than one block, the wrong one is silently used. — **Fix:** scope the search to the owning element,
as `parse_graph` already does for graphs.

**`tools\annore\atmosphere_eval.py:64-66`** — `sys.argv[1]`, `[2]` and
`re.search(...).group(1)` are unguarded; a missing argument or a document without `<Time>` raises a
traceback rather than a usage message. — **Fix:** `argparse` plus an explicit error.

**`tools\annore\atmosphere_eval.py:94-97`** — for `AmbientGraph` / `DiffuseGraph` / `SunColorGraph`
it prints both `eval_scalar` and `eval_float4` without saying which one the engine's ambient path
actually consumes. Printing both is honest; printing them side by side without a label invites the
reader to pick the one that matches a target image. — **Fix:** label the consumed form and mark the
other `not-consumed (shown for reference)`.

### 3.7 `live_read.py` — the best-cited file, two invented thresholds

**`tools/annore/live_read.py:7-41`** — every address constant at `:65-88` has an evidence chain
naming the reading function and the offset (`FUN_141e678a0` reads `DAT_1462bc5e8`; `case 6:` of
`FUN_141d37919` allocates `0x390` and stores it in `DAT_1462bc5f8`; `FUN_141c719f0` reads
`*(DAT_1462bc7d0 + 0x4d60)`). `:1-5` states the no-debugger constraint and the file honours it:
`OpenProcess` + `ReadProcessMemory` + `VirtualQueryEx` + `EnumProcessModules` only, no thread
suspend, no breakpoint. **This is the standard the rest of `tools\` should meet.**

**`tools/annore/live_read.py:90-91`**
```
ANCHOR_AMPLITUDE  = 0.25    # 18 shipped ambient docs use 0.25 / 12.0
ANCHOR_VIEW_DEPTH = 12.0
```
— a game value typed in as a scan anchor. The comment asserts a fact about the shipped documents
("18 … use 0.25 / 12.0") that nothing in the file verifies, even though `load_ambient_docs()`
(`:216-242`) already indexes exactly those documents and could count them.
— **game data (must be read)**.
— **Fix:** compute the anchor from `load_ambient_docs()` (the modal amplitude/view-depth pair) and
print `anchor 0.25/12.0 from N of M shipped docs`; drop the literal if the count is 0.

**`tools/annore/live_read.py:245-246, 258, 266-267, 273`** — identification tolerances
`5e-4`, `2e-4`, `1e-4`, `1e-3`, `0.02`. None is cited to a measurement or a float-precision
argument; `:249-256` explains *why* light direction is the primary key (good) but not *why* `2e-4`.
When `identify_doc` fails it correctly returns `None` and prints `no shipped match` (`:565`), so the
failure mode is honest — but a tolerance that is too tight silently converts a real match into
"no shipped match", which reads as "the engine is using a document we do not have".
— **engine code (comparison rule)**.
— **Fix:** derive the tolerance from the float round-trip error of the field (a 32-bit float near
1.0 has ~6e-8 ulp; a `2e-4` window is ~3000 ulp) or state the measured spread that justifies it.

**`tools/annore/live_read.py:42-44, 102`** — the 2 GB scan budget and `DEFAULT_SCAN_BYTES = 2 << 30`
are an engineering limit, documented with its reason (a full walk pages in ~17 GB). Allowed.

**`tools/annore/parse_fileio.py:59-61`** — `convert()` reuses any existing non-empty `.csv`
without checking it was produced from the same `.etl` (no mtime, no size, no hash). Re-running
against a new trace silently re-analyses the old one. — **Fix:** compare the CSV mtime against the
ETL mtime and rebuild if older.

**`tools/annore/parse_fileio.py:88, 90, 93, 109-111`** — the FileIo parser addresses columns by
fixed position (`cols[9]`, `cols[16]`, `cols[-8]`, `cols[-6]`, `cols[-3]`) and never reads or
validates the CSV header row. The docstring at `:19-32` documents the layout as "established from
the trace itself", which is the right kind of provenance — but if `tracerpt`'s column order differs
(e.g. a different Windows build), the script attributes reads to the wrong PID/handle and produces
a confident, wrong first-touch order with no warning.
— **game data (trace format)**.
— **Fix:** read the header line, resolve the indices by name, and fail loudly if a required column
is absent.

**`tools\annore\parse_fileio.py:216`** — `if offset % 4096 == 0` hardcodes the page size. Windows
uses 4 KiB pages; acceptable, but it should be a named constant with that reason.

**`tools\annore\query_demo.py:14, 23, 28, 42`** — hardcoded addresses used as demo fixtures. Fine
as an example; they will rot as the project is re-analysed. — **Fix:** none required; add a comment
that the addresses are illustrative.

---

## 4. `tools\ShaderAudit`

Good: `Disassembler.cs:6-9` states the policy ("nothing is reimplemented here, because the
disassembly is the ground truth") and `Disassembler.cs:67-86` discovers `fxc.exe`/`dxc.exe` from the
Windows SDK and `PATH` with no hardcoded absolute path. `EffectFile.cs:18-23` states that the names
come from the shipped document, and `:66, :70, :90` use the document's own paths
(`EffectFile/Shaders/None`, `EffectFile/GlobalDefines`) rather than inventing them. This is correct
engine-code/game-data separation.

**`tools\ShaderAudit\Program.cs:31-36`**
```
string maindata = Path.Combine(gameFolder, "maindata");
if (!Directory.Exists(maindata)) { maindata = gameFolder; }
```
— if the caller passes the wrong folder (or a path with a typo), it silently retries with the folder
itself and then opens whatever `file.db` it finds there, or none.
— **engine code (tooling)**, silent fallback.
— **Fix:** fail with `no maindata under <path>` instead of falling back. Same code appears at
`DdsAudit\Program.cs:53-57`, `SoundAudit\Program.cs:26-29` and `RdaConsole\Program.cs:72-76` — fix
all four the same way.

**`tools\ShaderAudit\Program.cs:83`**
`file.Path.StartsWith("data/shaders/cache/", …)` — hardcoded shipped path prefix. If the game moves
the effect cache, `--catalog` reports `Decoded 0 effect(s)` and exits 0.
— **game data (shipped path)**.
— **Fix:** take the prefix as a `--prefix` argument, and make `count == 0` a non-zero exit.

**`tools\ShaderAudit\Program.cs:94-98`**
```
catch { failed++; continue; }
```
— a bare catch that discards the exception type and message; only the count survives
(`:104`). A file that fails for a *decoder* reason and one that fails because it is not an `.fxo` at
all are indistinguishable.
— engine code (tooling), silent failure.
— **Fix:** collect `(path, exception message)` and print the first few, as
`DdsAudit\Program.cs:95` already does.

**`tools\ShaderAudit\EffectFile.cs:101-102`**
```
int declared = (int)(U32(node.Attribute("ByteCodeSize")) ?? (uint)bytes.Length);
ulong hash   = U64(node.Attribute("SourceHash")) ?? 0;
```
— when `ByteCodeSize` is present it is stored but **never compared** to `bytes.Length`, so a
truncated `ByteCode` attribute is accepted and disassembled as if complete; when absent it silently
substitutes the actual length, which makes the field agree by construction. `SourceHash` falls back
to `0` and is then printed at `Program.cs:138` as `source 0000000000000000`.
— **game data (document field)**.
— **Fix:** if `declared != bytes.Length`, report the shader as `ByteCodeSize mismatch (declared N,
got M)` and do not count it as decoded; print `source -` rather than `0` when the hash is absent.

---

## 5. `tools\DdsAudit`

The DXGI table matches the Windows SDK header on every entry used by the install, including
`[16] = "R32G32_FLOAT"`, `[65] = "A8_UNORM"`, `[28] = "R8G8B8A8_UNORM"` and
`[29] = "R8G8B8A8_UNORM_SRGB"`. The format mix it reports is the one in `docs/anno1800/readers/DDS-READER.md`.

**`tools\DdsAudit\Program.cs:143-148`**
`Parse` returns `"not DDS"` for a file whose first four bytes are not `DDS `, and the caller
(`:103-115`) puts that into `stats` rather than into `failures`. A mis-indexed entry then appears as
a *format* named `not DDS` with a count, instead of an error.
— engine code (tooling).
— **Fix:** count it in `failures`.

**`tools\DdsAudit\Program.cs:204`** — `DdsHeader(string Format, int Width, int Height, int Mips, int Depth)`
and every construction site passes `0` for `Depth`; nothing reads it. Dead field. — **Fix:** delete.

---

## 6. `tools\SoundAudit`, `tools\RdaConsole`, `tools\FileDbDiff`

**`tools\SoundAudit\Program.cs:26-29`** — the same silent `maindata = gameFolder` fallback as §4.
— **Fix:** fail loudly.

**`tools\SoundAudit\Program.cs:135`**
`if (path.StartsWith("data/sound/", …))` — hardcoded shipped path prefix; a moved sound tree yields
`data/sound: 0 files` with exit 0. — **game data (shipped path)**. — **Fix:** parameterise and
treat zero as failure, as in §4.

**`tools\RdaConsole\Program.cs:72-76`** — same silent `maindata` fallback.

**`tools\RdaConsole\Program.cs:92`**
`Path.Combine(gameFolder, "Bin", "Win64", "Anno1800.exe")` — hardcoded shipped layout. It is used
only as an optional salt input to `GameFileChecksum.Verify` and degrades to `null` when absent
(`File.Exists(executable) ? executable : null`), which is an honest fallback. — game data path,
acceptable as written; note it in the checksum doc.

**`tools\RdaConsole\Program.cs:168, 174-178`** — `Directory.GetFiles(folder, "*.rda")` and the
`data<N>` name parse: the archive set is *read*, not listed. Correct.

**`tools\FileDbDiff\format_audit.py:19`, `filedb_layout_probe.py:27`, `filedb_path_lookup.py:38`**
```
DEFAULT_FILE = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata\file.db"
```
— three copies of an absolute Steam path, **no environment override in any of them** (each has a
`--file` flag, so it is overridable, but the default is one machine's library).
— **game install location**.
— **Fix:** one shared helper that tries `ANNO1800_DIR`, then the two standard Steam roots, then
errors — exactly the pattern `file_db_diff.py:717-728` already uses.

**`tools\FileDbDiff\file_db_diff.py:703`**
```
parser.add_argument("--data-archives", type=int, default=34,
                    help="number of dataN.rda archives in load order (default 34: data0..data33)")
```
— a hardcoded count of shipped archives, and `:734` clamps it with
`min(args.data_archives, len(result.archives))`. `result.archives` already knows the real list, so
the literal is unnecessary; and if the game ships **more** than 34, the extra archives are silently
excluded from `merged_data` and the live-vs-flat comparison at `:746` then reports differences that
are artifacts of the truncated set.
— **game data (archive set — must be read)**.
— **Fix:** default to `None` meaning "all `data*` archives from `result.archives`"; keep the flag
only for deliberate truncation, and print which archives were merged.

**`tools\FileDbDiff\file_db_diff.py:705`**
`--subtree` default `"data/config/engine/ambientsettings/local"` — a hardcoded shipped path chosen
as the default report subject. Harmless (it is a filter, and the README documents it at line 37)
but it is still a game path typed in. — **Fix:** state in the help text that it is one example
subtree, not a canonical one.

**`tools\FileDbDiff\README.md:45-56`** — the "What it proves" section makes exact numeric claims
(1,048,916 records, `path_name_mismatches == 0`, 441,372 flat entries, 606,849 tombstones, 695
nested, 70,852 locale files). These are reproducible from the script, which is the right kind of
claim. No action; noted because it is the one place in `tools\` where a number is backed by a
command the reader can run.

---

## 7. `docs\anno1800\reference\testings\VisualTest.ps1` — the visual gate

This is the script that decides whether the renderer is "PASS". Four findings.

### 7.1 A hand-written PNG decoder — the failure AGENTS.md records verbatim

**`docs\anno1800\reference\testings\VisualTest.ps1:45-121`** — `Read-Png` is a from-scratch PNG decoder:
it walks chunks, concatenates `IDAT`, inflates with `ZLibStream`, and then implements **all five
PNG filters** (None/Sub/Up/Average/Paeth) at `:101-115`, including a full Paeth predictor at
`:106-113`.

AGENTS.md:120 lists exactly this as a recorded failure: *"a hand-written PNG decoder when the
engine links stb_image."* The viewer links `StbImageSharp`
(`src\IslandEditor.Viewer\IslandEditor.Viewer.csproj:44`). The test harness therefore decodes the
renderer's own output with a decoder that is not the renderer's, and any disagreement between the
two is invisible — the harness is the only reader.

It also silently narrows the contract at `:76`:
`if ($bitDepth -ne 8 -or $colorType -ne 6) { throw "expected 8-bit RGBA…" }` — a correct RGBA16 or
palette PNG is reported as a decode error, which at `:180-182` becomes `$decodeError` and a FAIL.
— **engine code (a decoder)** — and a repeat of a recorded defect.
— **Fix:** decode with the same library the viewer uses (add a `--decode <png>` verb to the viewer,
or call `StbImageSharp` from a small C# test tool under `tools\`), and let the harness compare
pixel data the engine itself produced.

### 7.2 The PASS/FAIL thresholds are invented

| line | threshold | provenance |
|---|---|---|
| `:135-137` | `-gt 8` per-channel tolerance for "not background" | none |
| `:172` | `$sizeOk = $bytes -gt 20480` (20 KB) | none |
| `:184` | `$coverageOk = $coverage.Fraction -gt 0.01` (1 % of pixels) | none |
| `:185` | `$pass = $exit -eq 0 -and $exists -and $sizeOk -and $coverageOk` | composed of the above |

Together these mean: **an image that is merely not uniformly one colour passes.** A renderer that
draws a single wrongly-shaded quad over a wrong clear colour produces >1 % non-background pixels and
>20 KB and is reported PASS in `VISUAL-TEST.md`.
— **game data / render expectation** — these are the numbers that decide whether a picture is
right, and none is traceable to an address, a shipped file, or a reference image.
— **Fix:** replace all three with a comparison against a reference image and a per-pixel error
bound whose value is stated and justified; if no reference exists, report the measured fraction and
print `RenderOmission: no reference image` instead of a PASS.

### 7.3 Hardcoded island names and game folder

**`docs\anno1800\reference\testings\VisualTest.ps1:15`**
```
[string[]]$Islands = @("moderate_3rdparty06_01", "colony01_l_05", "colony03_a01_01"),
```
— three island names typed in. They are a test *fixture*, and `-Islands` overrides them, so this is
defensible — but it directly contradicts `docs\anno1800\island\ISLAND-PAGES.md:8` ("nothing in the code hardcodes an
island, region, ambient or material name") and `docs\anno1800\process\BUILD.md:40` ("Nothing in that list is a
hardcoded island, ambient or material-set table"). If those three islands are not in a given game
version the test reports FAIL at the viewer level rather than "fixture unavailable".
— **game data (island identity)**.
— **Fix:** keep the list as an explicit, labelled fixture; and when the viewer reports the island as
not found, record `SKIPPED (not in this index)` rather than FAIL. Correct the two doc sentences to
say "except the visual test's fixture list".

**`docs\anno1800\reference\testings\VisualTest.ps1:12`**
`[string]$GameFolder = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"` — absolute default,
overridable by `-GameFolder`. — **Fix:** same shared resolver as §6.

### 7.4 Viewer output is filtered before it is recorded

**`docs\anno1800\reference\testings\VisualTest.ps1:160-161`**
```
$output = (($rawOutput -split "`r?`n") | Where-Object { $_ -notmatch '^BBDocument loaded' -and $_ -notmatch '^BB Document written' }) -join …
```
— the report embeds the viewer's output as evidence (`:254-263`), but two patterns are stripped
first. That is reasonable housekeeping for a chatty library, but the filter is a `-notmatch` on
specific prefixes: any other line the library prints is kept, and any *viewer* line that happens to
start with `BBDocument loaded` is lost. — **Fix:** invert it — keep the viewer's own tagged lines
and drop everything else, or record the raw output and filter only in the rendered table.

---

## 8. Cross-cutting: hardcoded game paths

Every hardcoded path found, in one table. None is engine code; all are either an install location
(machine-specific) or a shipped in-archive path (game data).

| file:line | value | kind | overridable | fix |
|---|---|---|---|---|
| `tools\annore\ghidra_session.py:47` | `C:\Users\vadim\…\tools\ghidra_12.2_PUBLIC` | install | env only | derive from `__file__` |
| `tools\annore\ghidra_session.py:48` | `C:\Users\vadim\AppData\Local\Temp\opencode\annore` | install | env only | `tempfile.gettempdir()` |
| `tools\annore\apply_types.py:44` | same Ghidra path | install | **no** | `ghidra_session.install_dir()` |
| `tools\annore\apply_types.py:45` | `…\ghproj_renderers` | install | **no** | `ghidra_session.project_root()` |
| `tools\annore\parse_fileio.py:53` | `steamapps\common\anno 1800` | install | `--install` | require explicit |
| `tools\annore\parse_fileio.py:297` | `C:\Program Files (x86)\Steam\…\Anno 1800` | install | **no** | add `--game-root` |
| `tools\FileDbDiff\format_audit.py:19` | `…\maindata\file.db` | install | `--file` | shared resolver |
| `tools\FileDbDiff\filedb_layout_probe.py:27` | `…\maindata\file.db` | install | `--file` | shared resolver |
| `tools\FileDbDiff\filedb_path_lookup.py:38` | `…\maindata\file.db` | install | `--file` | shared resolver |
| `tools\FileDbDiff\file_db_diff.py:719-720` | two Steam roots | install | `ANNO1800_DIR` | keep (this is the model) |
| `docs\anno1800\reference\testings\VisualTest.ps1:12` | `…\Anno 1800` | install | `-GameFolder` | shared resolver |
| `tools\ShaderAudit\Program.cs:83` | `data/shaders/cache/` | **shipped path** | **no** | `--prefix` |
| `tools\SoundAudit\Program.cs:135` | `data/sound/` | **shipped path** | **no** | `--prefix` |
| `tools\FileDbDiff\file_db_diff.py:705` | `data/config/engine/ambientsettings/local` | **shipped path** | `--subtree` | label as example |

And the game-content values typed in rather than read:

| file:line | value | should come from |
|---|---|---|
| `tools\annore\live_read.py:90-91` | `0.25` / `12.0` scan anchors | the shipped ambient documents, already indexed at `:216` |
| `tools\FileDbDiff\file_db_diff.py:703` | 34 archives | `result.archives` |
| `docs\anno1800\reference\testings\VisualTest.ps1:15` | three island names | fixture — must be labelled as such |
| `docs\anno1800\reference\testings\VisualTest.ps1:172, 184` | 20480 bytes / 1 % | a reference image |
| `tools\annore\atmosphere_eval.py:37-49` | end clamp | `0x141fc95f0` disassembly |

---

## 9. What is correct and should not be "fixed"

Recorded so a later audit does not churn working code:

- `tools\annore\ghidra_session.py:19-25` — the transient-project read-only guarantee is stated
  *and* relied on, and `:53` + `:116-117` keep `symbolise` away from `ghproj`.
- `tools\annore\ghidra_session.py:299-301` — implements AGENTS.md item 7 (unreachable-code
  elimination toggle) with a comment naming the reason.
- `tools\annore\ghidra.ps1:61-62, 65-76` — Ghidra install located relative to the script, validated
  by probing for `Ghidra\` and `support\`, with three fallbacks and an explicit error.
- `tools\annore\live_read.py:1-41` — address constants with per-chain evidence; and the file
  never attaches a debugger, honouring AGENTS.md:40.
- `tools\annore\parse_fileio.py:34-41` — an explicit "what the trace CAN and CANNOT show" section,
  including the corrected join key (PID + FileObject) and the measured reason it is needed
  (172,089 vs 2,207 reads).
- `tools\ShaderAudit\Disassembler.cs:6-9, 67-86` — uses Microsoft's own disassembler rather than
  reimplementing DXBC, and finds it without a hardcoded path.
- `tools\ShaderAudit\EffectFile.cs:18-23` — states that names come from the shipped document, and
  uses the document's own paths.
- `tools\FileDbDiff\file_db_diff.py:717-728` — the env-var-then-candidates-then-error resolver that
  the other three scripts should copy.
- All nine `*.csproj` — no absolute paths; `third_party` resolved relatively.
- `tools\RdaConsole\Program.cs:168` — the archive set is read from the folder, not listed.
