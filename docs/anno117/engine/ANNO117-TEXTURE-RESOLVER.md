# ANNO 117 — texture resolver (Anno117.exe)

Game: **Anno 117 - Pax Romana** (`Anno117.exe`, PE 0x140000000..0x157203910). Everything below was read
from **Anno117.exe only**; no Anno 1800 address or rule is used as evidence (the 1800 pipeline was
only the hint for what to look for).

Labels: **PROVEN** = decoded instruction or a byte found in the shipped exe; **INFERRED** = says what
suggests it; **UNKNOWN** = not found, with what was tried.


> **Address provenance (2026-11-30 correction).** The shipped Anno117.exe is **packed**: its on-disk
> section table maps data at addresses that differ from the image Binary Ninja analyzes (view_1). Code
> instruction addresses from the raw scan resolved to real BN functions, but *data* addresses did not, so
> every string/global address in this note is now taken from **BN**, and UTF-16 strings (which BN does not
> index) are marked as such instead of carrying a byte-scan address. `tools/annore/bn_string_addr.py`
> (new) prints exact BN string addresses.

## 0. Method and the tool gap this note closes

Binary Ninja (view_1) exposes function xrefs and *data* xrefs, but **no code reference to an arbitrary
address**, and its indexed string list does not cover UTF-16. Both blocked the first attempts: the
`%ls...dds` formats and the texture-manager function-name strings have no usable reference in the MCP
surface.

Added for this job: **`tools/annore/pe_xrefs.py`** (commit in this note's history). It parses the PE
section table, finds a string as ASCII and UTF-16LE, and scans the executable sections for the
instructions that reference the address — RIP-relative `lea`/`mov` (`48/4C 8D|8B`, modrm mod=00 rm=101)
and absolute `mov r64, imm64` (`48/49 B8..BF`). `--find "<string>"` locates and resolves it;
`--to 0xADDR` accepts a known VA. Output is `kind -> target file_off insn_va`, and `insn_va` feeds
`bn_step.py at <va>`.

## 1. The two format strings that exist in Anno117.exe

| String | Where | References | Meaning |
|---|---|---|---|
| `%ls%d/%ls.dds` (UTF-16) | no BN address (UTF-16; the byte-scan `0x14557d860` is withdrawn) | one: insn `0x14a68b90c` in `sub_14a68b810` (BN-resolved function; the format literal is PROVEN by its use there) | **PROVEN**: material-map name, see §2 |
| `%ls_%04d.png` (UTF-16) | `0x14556dbe0` (BN `mem` read confirms the bytes; not in BN's ASCII index) | two: insns `0x14234987f`, `0x142349956` in `sub_142349500` | **PROVEN format**, consumer UNKNOWN; 117 slices some PNG sequences with a 4-digit index |
| `%ls_%d_%u_lod%u\n` (ASCII) | `0x14557ef20` | one: insn `0x1424136f1` in `sub_1424131b0` | **PROVEN**: a log/debug format (ends `\n`, sits next to `vn %f %f %f\n`), naming texture + int + uint + lod; not a path |

**No slice-format string was found** for `_%u.dds`, `_%d.dds`, `%ls_%u.dds`, `%ls_%d.dds` — not in
Binary Ninja's ASCII string index and not in a byte scan of the on-disk exe. **This is not proof of
absence**: the exe's format strings are UTF-16 (BN's index covers ASCII only), and the on-disk image is
packed, so a byte scan cannot settle it. The 117 split/slice rule is therefore **UNKNOWN**, not "the
1800 rule does not exist" — correct that wording wherever it appears.

## 2. `%ls%d/%ls.dds` is the material-map builder, not a slice rule — PROVEN

`sub_14a68b810` (`0x14a68b810..0x14a68b9a4`) builds a name from its inputs:

- appends the literal `u"/materialmaps/"` (14 chars) — `sub_1423e5330`/`sub_1403a93d0`;
- then prefixes `u"matid"` when `arg4 != 0`, otherwise `u"matalpha"`;
- the `%ls%d/%ls.dds` format supplies `<prefix><int>/<leaf>.dds`.

Input -> output: (name in `arg2`, int level in `arg3`, flag `arg4`) -> one path of the shape
`<name>/materialmaps/matid|matalpha<N>/<name>.dds`. Consumer: the callers of `sub_14a68b810` (not
enumerated here; UNKNOWN, and not needed for the texture-*file* resolver). This is terrain material-id /
material-alpha map naming, **not** the general `_N.dds` slice selection.

## 3. The file-system texture loader (`CTextureManagerFS`) — function names PROVEN, semantics partial

The exe carries the engine's own function-name strings (used by its assertion/failure paths):

| String | Address | Code reference | Function |
|---|---|---|---|
| `bool __cdecl rd3d::CTextureManagerFS::LoadTexture(const struct r...` | `0x14557af90` | insn `0x142391b07` | `sub_1423917f0` (`0x1423917f0..0x142391c2b`) |
| `rd3d::CTextureManagerFS::LoadTexture::<lambda_3>::operator ()` | `0x14557af48` | insn `0x142391db4` | `sub_142391d50` (`0x142391d50..0x14239201c`) |
| `rd3d::CTextureManagerFS::Initialize` | `0x14557be30` | insn `0x142392475` | `sub_1423923c0` (`0x1423923c0..0x1423927e1`) |

`sub_1423917f0(void* manager, int64_t* request, char flag)` takes a **request object** (`arg2`), whose
first field is a descriptor pointer `rdi = *arg2`. Fields the body tests (PROVEN by the decompiled
reads):

```
rdi+0x90, +0x92, +0x94    three signed values, tested > 0 (width/height/depth candidates)
rdi+0x96                  signed value, tested <= 0 / <= 1 (mip count candidate)
rdi+0x9a                  byte compared against 5 and 7 (format candidate)
rdi+0x9c                  pointer, tested != 0 (source/data pointer candidate)
rdi+0xa0                  signed value, tested > 0
rdi+0xa4                  int32, computed as value-1 and compared with 0x95fffff (size clamp)
rdi+0xa8                  value tested != 0
rdi+0xab                  byte; when set the body writes arg2[1] into the object at +0x44
```

Their **names are UNKNOWN** — I did not rename them from the field pattern alone. What is PROVEN is
the control flow: the loader treats `+0x9a` as a format-like enum (`== 7` and `== 5` special-cased,
`(format-1) & 0xfd` test) and `+0x96` as a level-like value (`<= 1` special case), then branches on
`+0xa4`'s size clamp before requesting the file.

## 4. Texture quality

`TextureQuality` (ASCII) at `0x1456a3938`, referenced by code at insn `0x142beb7ea` (in
`sub_142bead30`, `0x142bead30..0x142beb981`) and insn `0x1439e4434` (in `sub_1439e3b80`,
`0x1439e3b80..0x1439e48c5`). Which of the two is the settings accessor and how the option maps to a
mip/slice level is **UNKNOWN** (the decompiled slice around the reference was not conclusive; the JSON
settings schema blob at `0x1456b4700` names `TerrainQuality` and other options and is the next anchor).

## 5. UNKNOWN (tried, not found)

- **Name normalisation** (lowercase, `\` -> `/`, leading-slash strip): no 117 function observed yet; the
  1800 resolver's shape was not assumed.
- **Split-slice rule**: no `_%u`/`_%d` `.dds` format string was found, but with UTF-16 formats and a packed
  image that is not absence (§1). If 117 selects slices at all, the rule is not established. UNKNOWN.
- **Cache map** (1800's `this+0x1e0` maps): not located in 117.
- **Fallback texture**: the strings containing `fallback` at `0x14536abc6`, `0x14536bc3a`, `0x145472c34`,
  `0x145472c75`, `0x145472e2c`, `0x145472f4a` are settings/JSON text; no texture path bound to them was
  found. UNKNOWN.

## 6. Viewer status

`IslandEditor.Core/Games/EngineTextureResolver.cs`, 117 branch (`game != GameId.Anno1800`): the resolver
is marked **not traced** and does a plain existence lookup, then probes `<stem>_N.dds` slices as
**INFERRED from shipped data**. This note **does not confirm** the slice probe: no `_N.dds` format
string exists in Anno117.exe, and the shipped 117 `.dds` inventory shows `_N` slices for some textures
(the probe may still find real files) — the rule that produces them is UNKNOWN. Status for the 117
texture resolver: **UNKNOWN** (unchanged in code; this note only removes the "no evidence" excuse for the
formats and loader entry points).

## 7. Next steps (in order)

1. Decompile `sub_1423917f0` fully against the raw disassembly and name the request fields by their
   comparands (this is the file-system loader's contract).
2. Find the caller that fills the request (the name-resolution half) by scanning code refs to the
   loader with `pe_xrefs.py --to 0x1423917f0`; that is where normalisation and the cache live.
3. Decode the `TextureQuality` accessor: decompile the function around `0x1439e4434` (larger, `arg1` a
   settings pointer) and the JSON schema at `0x1456b4700` for the option's default and index.
4. Search the fallback texture by the *path* shape (a `.dds` string near the settings reader) rather
   than the word `fallback`.
