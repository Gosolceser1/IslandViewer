# PHX (Phoenix UI) resource format — what is proven, where to continue

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-24

**Written for the Claude session** (handoff from the DeepSeek session, 2026-11-24 21:40 CST).
Start at §6; §2-§5 are done and should not be re-derived. Every address is a VA in
`Anno1800.exe` (image base `0x140000000`, sha256 `c323fd6b…`); every file offset refers to
`data/ui/studio/generated/<guid>` members extracted with
`SequenceCore --extract "<game>" <path> <out>`.

---

## 1. Why this matters

`SequenceCore --read-all` (run of 2026-11-24, output kept in `%TEMP%\claude\read-all`) leaves the
**PHX family** as the largest unexplained group: **6,348 files**, no extension, all under
`data/ui/studio/generated/`, named by GUID. The census can only group them by their first four bytes
(`Unknown:5048xxxx` = `PHX` + two letters). They are Phoenix UI resources (widget templates, images,
scenes) and the game **does** load them — the loader chain is in §4.

Census after that run (formats that are already named, for context): FileDB 95,662 + 695 nested;
DDS 160,374; RIFF:WAVE 71,000 (`.wem`); CTT 52,547 (now named, `_CTT`); RDM 23,790; PseudoXML 24,643
with 291 failures (binary payloads inside `.rdp`); PNG 979; Bink2 90; Bink 3; WwiseBank 59; Empty 32;
PE 22. Still unnamed besides PHX: `Unknown:160D0D0A` 2,151 (`.pyc`, CPython 3.5 magic 3350 =
`0x0D16`), `Unknown:00010000` 18 (`.ttf`, sfnt 1.0), `Unknown:7B0D0A20` 855 (`.json`), and small
text/py families.

## 2. Format identity — PROVEN

- A PHX file starts with a **5-byte tag**: `PHX` + a two-letter kind, e.g. `PHXWI`, `PHXIM`, `PHXSC`.
- The kind list is a `char[20][4]` table at **VA `0x1454b0230`**:
  `PHX`, `SC`, `WI`, `IM`, `VI`, `FT`, `TS`, `GO`, `BE`, `LF`, `CS`, `FD`, `TA`, `EF`, `EN`, `CP`,
  `PA`, `LG`, `VS`, `EC`. (So `PHXWI` = `PHX`+`WI`, `PHXIM` = `PHX`+`IM`, … The list has no
  code reference — no LEA, no qword slot — so treat it as a string pool, not a lookup table.)
- **Names inside the files are CRC32 hashes.** Verified by matching them against the exe's own
  strings. In four extracted samples (`%TEMP%\phx2\s01..s04.bin`):

| sample | tag | CRC hits (file offset → name) |
|---|---|---|
| s01 | `PHXIM` | `0x26` Object, `0x50` Asset |
| s02 | `PHXWI` | `0x26` Object, `0x50` Asset, `0xb9` Color, `0x570` Color, `0x665` Color, `0x6d0` Item_Description, `0x7d4` Color, `0x8ed` Color, `0xa59` Color, `0xb8e` ObjectType, `0xc17` Constant, `0xcd9` Maximum, `0xfaf` ClosePopup |
| s03 | `PHXWI` | + `0x1841` FestivalIcon, `0x1b12` HostileTakeover |
| s04 | `PHXWI` | + `0x61c` InfoTipDirection |

- The CRC32 function is **`FUN_1442bffd0`** (VA `0x1442bffd0`): table-driven CRC-32 with four tables
  at `0x1454a1c50`, `0x1454a2050`, `0x1454a2450`, `0x1454a2850`; init `0xffffffff`, final `~crc`.
  It matches `zlib.crc32(name)` — that is how the table above was produced.
- `Object` at `0x26` and `Asset` at `0x50` appear in **every** sample, so the header carries at least
  two CRC-named entries before the body.

## 3. Type registry — PROVEN structure, semantics partly inferred

- Container object at **VA `0x145f25de0`** — a `u32 → pointer` hash map plus a lock/refcount block at
  `+0x1b0..+0x1bc`.
- Insert: **`FUN_144296f00(map, u32 key, void* value)`** — finds the bucket, replaces the value at
  `+8`, or inserts. Key `0` is treated as empty.
- Lookups: **`FUN_144296080(obj, int* key)`** (map at `obj+0x98`) and
  **`FUN_144296550(obj, int* key)`** (map at `obj+0x110`); both return the mapped pointer.
- Registration code: **`FUN_14410ea70`** computes `crc32(name)` (`func_0x1442bffd0`) for class-name
  strings and registers them via `FUN_144296370` (name → type) and `FUN_1442961c0` (class) into
  `0x145f25de0`. Names it registers include:
  - `Template` at VA `0x1450655a8`, `Behaviour` at `0x1450dc7a8`
  - `WidgetTemplate` at `0x1454b0280`, `CompositeWidgetTemplate` at `0x1454b0290`
  - `TemplateWidgetInstance` at `0x1454b0480`, `CompositeWidgetInstance` at `0x1454b0468`
- **Inference (not yet proven):** property dispatch is a hash-map lookup by CRC32, not a switch on
  immediates. Evidence: searching `.text/.xtext/.text1` for the 4-byte little-endian CRC32 of
  `Item_Description`, `Maximum`, `ObjectType`, `Constant`, `Color`, `NineScaleZ`, `Hitarea`,
  `InfoTipDirection`, `HairlineDiamondWidget`, `WidgetTemplate` found **no instruction hits** for
  most (only `Object`/`Asset` noise). So the parser must read a u32 key and look it up.

## 4. Loader chain — PROVEN

Path templates are **UTF-16** (an ASCII-only scan misses them), in `.xtext`:

| template | VA |
|---|---|
| `data/ui/studio/generated/{}` | `0x1454cfbf8` |
| `data/ui/studio/generated/{}sceneconsole` | `0x1454cfc60` |
| `data/ui/studio/generated/{}scene` | `0x1454cfcb0` |
| `data/ui/studio/images/{}` | `0x1454cfcf8` |
| `data/ui/studio/videos/{}` | `0x1454cfd30` |

- **`FUN_1442356a0`** (VA `0x1442356a0`) — path formatter. `switch (kind)`: `1` →
  `generated/{}` (length `0x1b`), `3` → `images/{}` (`0x18`), `5` → `videos/{}` (`0x18`); formats via
  `FUN_140411a30`.
- **`FUN_1442350f0`** (VA `0x1442350f0`) — **template loader**: builds the resource name from the GUID
  object (`FUN_140057310`; the GUID→text role is inferred from the call, the path text itself is
  proven by the next call) → `FUN_1442356a0(path, kind)` → `'\\'`→`'/'` (`FUN_1400524b0`) → rejects a
  path ending in `//`, `/\`, `\/`, `\\` (two wide chars compared against a separator table at
  `0x14505042c`) → creates a stream object (`FUN_144267d80`) → **open = vtable `0x145050238` slot
  `+0x40` = `FUN_1400757a0(stream, path, 1)`** → on success stores the stream (refcounted) at
  `obj+0x10`/`+0x18`. It has **no direct callers**, so it is dispatched indirectly as a registered
  resource handler.
- **`FUN_14422a0d0`** (VA `0x14422a0d0`) — **scene loader**: uses `{}sceneconsole` when a flag is set,
  otherwise `{}scene`; loads through `FUN_1400750c0`; creates objects with vtables `0x1454ba920` /
  `0x1454ca1a0`; `FUN_144190f00` attaches a result at `+0x28` into a container at `+0x360`.
- Stream class vtable **`0x145050238`** slots: `[3] 0x140074c90`, `[4] 0x140075550`,
  `[5] 0x140075690`, `[6] 0x140075720`, `[7] 0x140075c00`, `[8] 0x1400757a0` (open),
  `[9] 0x140075b10`.

What is still missing: the **byte-level record parser** that reads the opened stream. It has to
alternate "read a u32 name CRC → look it up in `0x145f25de0`'s map → read the value according to a
type tag". Candidate functions are the callers of the stream getters (§6a).

## 5. Wire format — proven for strings, hypothesis for the rest

Update 2026-11-24 22:00: the record encoding is no longer guesswork. The file is a **typed property
stream**; every named string is stored as its **CRC32 followed by the bytes**, so the format can be
verified without the parser.

> **Update 2026-11-24 23:10 (DeepSeek)** — the header/type layer is now decoded at instruction
> level: `PHX-CLASS-TABLE-2026-11-24.md`. It (a) finds the header parser `0x1441034c0` and the kind
> dispatch `0x1441037a0` (19 kinds → class id), (b) shows that the pool at `0x1454b0230` **is**
> referenced by code, (c) proves `0x11` is the *kind's* class id and `0x15..0x24` the class **GUID**
> over all 6,357 files, (d) resolves 14 kinds + both TS/FT second pairs to static class descriptors in
> `.rdata` (vtable, version, class size), and (e) explains the `PHXTS` anomaly as a second class pair
> at `0x65`. Corrections to items 1/3 of §5 are listed there (§6 of that document).

### Proven: string record

```
<u32 crc32(name)> <u8 length> <u8 0x01> <length bytes>
```

Seven records in `%TEMP%\phx2\s02.bin` re-hash their own name and match the CRC word in front of
them:

| offset (CRC) | name | len byte | CRC |
|---|---|---|---|
| `0x590` | `Content_Border` | `0x0e` | `650B6635` |
| `0x6d0` | `Item_Description` | `0x10` | `1C2FECBA` |
| `0x7f4` | `Empty_Item_Description` | `0x16` | `F1189067` |
| `0x9af` | `Item_Detail_Console` | `0x13` | `647CDFC7` |
| `0xb14` | `ItemAreaStoragePopupWrapperConsole` | `0x22` | `52F41C76` |
| `0xbba` | `Constant_09` | `0x0b` | `4CCC5CEC` |
| `0xc17` | `Constant` | `0x08` | `321CB78E` |

The same shape reproduces the image path in `s01.bin` at `0x9a` (`0x35 0x01` + 53 bytes,
`data\ui\2kimages\main\assets\deco_round_line_thin.png`) — `0x35` = 53 = the path length.

### Two string forms, and a usable extractor

Scanning whole files for `<u32 crc><len><0x01><bytes>` and verifying the CRC extracts the string
content without knowing the record boundaries. **Count named records only**: `crc32("") == 0`, so a
length-0 record is unverifiable (any four zero bytes followed by `00 01` passes), and the same
weakness makes 1-character names near-worthless as evidence.

| sample | tag | size | named records (len ≥ 2) | empty/unverified |
|---|---|---|---|---|
| `s01` | `PHXIM` | 248 B | 0 — its path at `0x9a` is a *value* string (`<len><0x01><bytes>`, no CRC prefix) | 0 |
| `s02` | `PHXWI` | 5,251 B | 17 | 18 |
| `s03` | `PHXWI` | 10,469 B | 23 | 21 |
| `s04` | `PHXWI` | 2,215 B | 4 | 5 |

Cross-check (Claude, 22 samples the extractor had not seen): **233 named records matched an
independent count; 341 empty candidates were unverifiable**. So the named count is the dependable
number; the empty ones are excluded from it.

So there are **named strings** (self-hashed, CRC prefix) and **value strings** (bare `<len><0x01>`).
The extractor is checked in as `tools/annore/phx_strings.py` (named-only by default,
`--include-empty` for the unverified ones):

```
python tools\annore\phx_strings.py "%TEMP%\phx2\s02.bin"
```

That gives a decoder for the string layer now; the numeric/structural records are still the open
part, because their length is not self-describing yet (see below).


### Proven: class id at `0x11` (5 of 6 kinds), and how templates are referenced

**Byte order: ids below are the little-endian `u32` read at `0x11`** (the bytes in the file are the
reverse, e.g. `7b 2f f1 84` → `0x84F12F7B`). An earlier draft of this doc printed two of them in file
byte order; Claude's check caught it — always decode with `struct.unpack_from("<I", data, 0x11)`.

A PHX file carries a 4-byte **class id at offset `0x11`** — true for `PHXCP`, `PHXWI`, `PHXPA`,
`PHXIM`, `PHXEF`; **not** for `PHXTS`, whose value at `0x11` differs (`0xAFAD631B`) while its
referenced id (`0xC697C96C`) appears at `0x65`. So `0x11` is the usual class id, not a universal law.

Validation against templates named by the references — 5/6 exact:

| reference id (LE u32) | referenced template | tag | id at file `0x11` (LE u32) |
|---|---|---|---|
| `0x84F12F7B` | `e313a014-…` | `PHXCP` | `0x84F12F7B` ✓ |
| `0xDA06BD6E` | `9ff93f50-…` | `PHXWI` | `0xDA06BD6E` ✓ |
| `0x6AF47F78` | `c63efd8b-…` | `PHXPA` | `0x6AF47F78` ✓ |
| `0x232CEC0D` | `2299d6e8-…` | `PHXIM` | `0x232CEC0D` ✓ |
| `0xC0F0995C` | `3c44e246-…` | `PHXEF` | `0xC0F0995C` ✓ |
| `0xC697C96C` | `ac53b925-…` | `PHXTS` | **`0xAFAD631B`** ✗ (id at `0x65`) |

Note: the `0x11` evidence is from this session; Claude's 22-sample check confirmed the *references*
but did not re-check `0x11`.

### Template reference grammar (validated on 105 references here + 214 in Claude's 22 files)

> **Update 2026-11-24 23:20 (DeepSeek)** — the grammar is now validated on the **whole population**:
> `tools/annore/phx_refs.py` over all 6,357 files finds **57,664 template references, every one
> resolving to a shipped member with 0 class-id mismatches**, plus **4,052 references with id `GO`**
> (`0x8F8600A5`) that resolve to no file — no `PHXGO` document ships, so those are runtime object
> ids, not templates. 4,343 files carry ≥1 reference, 5,888 distinct templates are referenced.
> Numbers, per-kind tables and the GUID-shape check: `PHX-CLASS-TABLE-2026-11-24.md` §5.

```
<u8 X> <u8 0x01> <u32 id> <guid 16 bytes, little-endian fields>
```

- The GUID is byte-identical to the template file name (`ac53b925-…` → `25 b9 53 ac 7c e5 be 4a …`).
- `0x01` is a constant marker; `X` took `00`, `01`, `0x70`, `0x7f`, `0x7d`, `0x44` in this session's
  105 references, and **about 20 distinct values** across Claude's 22 files — meaning open.
- `id` is the referenced type id (table above), little-endian. It is **not** CRC32 of any exe string
  (tested against 1.26 M strings) nor of any name inside the file, so it is an opaque 32-bit id.
- **References are not scene-only**: this session found them in `PHXSC`; Claude's independent sample
  found 214 references across 22 files including 17 `PHXWI` and one `PHXTS`. Any PHX document can
  reference templates.
- Per scene here: `achievementscene` 3, `activetradescene` 2, `advancedifficultiesscene` 3,
  `attractivenesspopupscene` 12, `browserdebugscene` 5, `camerasequencescene` 9,
  `campaignnewspaperscene` 8, `campaignnotificationsscene` 55, `characternotificationsscene` 2,
  `chatnotificationscene` 6 — 105 total, 6 distinct ids.

Practical decoder: walk a PHX file for `<u8><0x01><u32 id><guid16>` whose GUID names a shipped file,
join by GUID, then check the referenced file's tag and `0x11`. That yields the UI dependency graph
without the parser.

### Proven: header skeleton

Every sample carries these at fixed offsets:

| offset | content |
|---|---|
| `0x00` | `PHX` + kind (5 bytes) |
| `0x05..0x07` | kind-specific: `PHXIM` `09 0b 00`, `PHXWI` `0f 00 01`, `PHXSC` `0f 00 01` |
| `0x08..0x0f` | constant across all samples: `09 01 ce f4 b1 ba f0 1c` |
| `0x10` | per-file byte (`0x05` IM; `0x12/0x18/0x1b/0x20` WI/SC) — likely a varint size/count |
| `0x11..0x14` | **class id** (see above) |
| `0x15..0x25` | per-class constant block |
| `0x26` | `crc32("Object")` = `AF01AEDA` — in every sample |
| `0x2a..0x4f` | constant across all samples (not CRC32/FNV-1a 64 of any exe string) |
| `0x50` | `crc32("Asset")` = `C36E7558` — in every sample |
| `0x54..` | constant across samples |
| `0x86` | the file's own GUID (seen in `PHXIM`/`PHXWI` samples) |

### Hypothesis: non-string records

`Color` records (`crc32("Color")` = `A79767ED` at `0x570`, `0x665`, …) read

```
<u32 crc> <u8 0x04> <u32 id> <float> <float> <float> <float> …
```

e.g. `0x570`: `04`, id `688BA570`, `0.4f`, `0f`, `1.0f`, … — consistent with `kind 4 = Color` and a
per-object id, but **not proven**. A second `Color` word at `0x0b9` is followed by high-entropy bytes,
so either the record kind differs there or that occurrence is part of another table.

### Method that produced this

Self-consistency test: for every ASCII run of length ≥ 4 in a file, compute `zlib.crc32` and search
the same file for the little-endian word. Matches appear as `<crc><len><0x01><bytes>`. Script:
`%TEMP%\phx_self.py`; extended variants `%TEMP%\phx_header.py`, `%TEMP%\phx_records.py`.

### Still open

- The **type enum**: `0x01` is string; `0x04` looks like Color; the full id → type mapping must come
  from the exe (the `phoenix::*` type table) or be inferred and validated over the population.
- The parser function itself (see §6a). The grammar above is enough to test a decoder but not to say
  which fields the engine ignores.
- `NineScaleZ` / `Hitarea` exist in files but not in the exe — either editor-only properties or a
  different naming path; the decoder must be able to skip unknown records by their type tag.


## 6. Next steps, in order

**Status 2026-11-24 22:30 — what the data cross-reference bought us.** The shipped UI data was
cross-referenced against the exe's loader path, and it yields a decoder for the dependency layer
without the parser:

- **255 named scenes** ship in `data/ui/studio/generated/` (177 `*scene`, 77 `*sceneconsole`, 1
  `titlescene_copy`); the GUID files are the templates they reference. `halo::CSceneLoader`
  (`SceneLoader.cpp`, log strings `Loading scene {}Scene failed. Error code {}` at `0x1454c4da0` and
  `Tried to load scene {} but the file was not found` at `0x1454c4cc8`) is the loader.
- **105 template references** across 10 scenes validate the record
  `<u8 X><u8 0x01><u32 id><guid16>`; the id equals the template's `0x11` for 5 of 6 kinds
  (`PHXCP/WI/PA/IM/EF`), `PHXTS` storing it at `0x65` instead.
- **Independent check (Claude, 22 files):** 214 references resolved to shipped templates, including
  17 `PHXWI` and one `PHXTS` — so the record is not scene-only; `X` takes about 20 distinct values,
  wider than the six seen here. Two ids in the first version of the table were printed in file byte
  order instead of little-endian; corrected — always use `struct.unpack_from("<I", data, 0x11)`.
- So a PHX file can be walked today: find the references, join each GUID to its template file, check
  the tag and `0x11`. That is the UI dependency graph the engine loads.

**The numeric/structural record grammar is still open**, and with it the property values; the routes
tested are listed in the "ruled out" table below.

**Status 2026-11-24 22:20 — the record parser was not located.** Routes now tested and ruled out
(do not repeat them):

| route | result |
|---|---|
| `refs` on the kind table `0x1454b0230`, `"WidgetTemplate"` `0x1454b0280`, GUID formatter `0x14549f118` | 0 references outside `.pdata` |
| `callers` of the template loader `0x1442350f0` / the sibling slots | empty — only a **vtable slot** at `0x1454ca230` (vtable `0x1454ca1a0` slot `[18]`) |
| `callers` of the registry **insert** `0x144296f00` | only static registrars (`0x14410ea70`, `0x1440d49c0`, wrappers `0x144296370/1c0/460/6a0`) |
| `callers` of the CRC32 `0x1442bffd0` | none direct — it is called through a function pointer |
| CRC32 of property names as **immediates** in code | 0 hits for `Item_Description`, `Maximum`, `ObjectType`, `Constant`, `Color`, `NineScaleZ`, `Hitarea`, `InfoTipDirection` |
| 8-byte and 4-byte indexed jump/call tables (`FF 24/14 *`) | 0 dispatchers found |
| `phoenix::String/Vector2/Color` type descriptors | their two function pointers are **databinding accessors** (`FUN_142969d70` etc.), not wire codecs |
| `FUN_140099f60` | float/vector reader (`float*` destination); `FUN_14009da60` is the string reader |

Routes that remain, in order of expected yield:

a. **The scene manager that owns templates.** Trace the callers of the scene loader `FUN_14422a0d0`:
   `FUN_14247a280` and `FUN_14422b450`. One of them stores the loader object created at
   `0x14422a913` (vtable `0x1454ca1a0`) and later calls slot `[18]` with a GUID — that consumer is
   the code that turns a template file into objects.
b. **The load job's descriptor.** `FUN_14006bd90` copies `param_2[7]` (the reader object) from its
   descriptor into the job at `+0x38`; `FUN_1400750c0` then calls `(**(code**)(*reader + 0x10))
   (reader, stream, …)`. Identify the **stack descriptor** the scene loader builds before
   `FUN_14006bd90` (the decompiler shows it only partially) and follow `+0x38` to the reader class —
   its `vtable+0x10` is the resource reader.
c. **Accept an empirical grammar.** The string layer is proven; the numeric records can be inferred
   from the population and validated (parse-to-EOF, no trailing bytes) on all shipped PHX files.
   That yields a decoder without the engine's type enum; mark it derived-from-data in the code.

Old §6a text (kept for the method):
a. **Find the record parser.** Start from the stream class (`0x145050238`) and its getters:
   - `FUN_140075720` ← `FUN_14007f3e0`, `FUN_1400a7310`, `FUN_1400766a0`
   - `FUN_140074c90` ← `FUN_140a6d970`, `FUN_140c69180`, `FUN_140f5b9d0`, `FUN_1415f2b90`, …
   - `FUN_140075b10` ← `FUN_140076400`, `FUN_14007e480`, `FUN_14007f870`
   The parser is the caller that reads a u32 and then calls `FUN_144296080`/`FUN_144296550`, or one
   that reads a type byte and dispatches.
b. **Or** find the indirect registration of `FUN_1442350f0` (qword/function-pointer scan for
   `0x1442350f0` in every block — a plain `callers` scan is empty because the call is indirect).
c. Decode one `PHXWI` end-to-end by hand from the parser, then **validate structurally over all 6,348
   files** (parse to EOF, no trailing bytes, every length consistent) before any C# implementation.
d. Only then extend `SequenceCore`: add `PHX<kind>` magic detection and a record/tree decoder, and
   report the family in `formats.tsv` as `PHXWI`/`PHXIM`/… instead of `Unknown:5048xxxx`.

## 7. Reproduction

```powershell
# Ghidra 12.3-DEV + pinned PyGhidra 3.3.0 venv (see tools\ANNO_GHIDRA_UPDATE.md)
Remove-Item Env:ANNO_GHIDRA_INSTALL_DIR,Env:GHIDRA_INSTALL_DIR,Env:ANNO_GHIDRA_PYTHON -ErrorAction SilentlyContinue
tools\annore\ghidra.ps1 info
tools\annore\ghidra.ps1 decomp 1442350f0 --create -o "$env:TEMP\phx\template_loader.c"
tools\annore\ghidra.ps1 vtable 145050238
tools\annore\ghidra.ps1 refs 1454cfbf8          # path template references
tools\annore\ghidra.ps1 callers 1442350f0       # empty: indirect dispatch

# samples
src\IslandEditor.Sequence\bin\Release\net10.0\SequenceCore.exe --extract `
  "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" `
  data/ui/studio/generated/00029316-ca02-4c73-86cf-14b01ab03459 "$env:TEMP\phx\s01.bin"
```

Artifacts from this session (temp, may be wiped): `%TEMP%\phx2\s01..s04.bin` (samples),
`%TEMP%\phx\*.c` (decompiled `template_loader.c`, `scene_loader.c`, `load_1400750c0.c`,
`factory_144267d80.c`, `init_140074790.c`, `load_slot40.c`, `de_144190f00.c`, `fmt_140411a30.c`),
`%TEMP%\phx_crc.py` (CRC32-vs-exe-string matcher), `%TEMP%\phx_crcimm.py` (immediate scan),
`%TEMP%\phx_vt.py` (qword/vtable scan), `%TEMP%\phx_funcof.py` (`.pdata` function lookup).

## 8. Definitions

- **PHX** — the tag prefix of Phoenix UI resources; not "a format called PHX" in the engine, but the
  common first three bytes.
- **CRC32** — the name hash used by the Phoenix type registry (`FUN_1442bffd0`), key type `u32`,
  key `0` = empty.
- **`0x145f25de0`** — the registry container (hash map + locks). `0x145050238` — the resource/stream
  class vtable. `0x1454b0230` — the kind-code string pool.

## Independent check (Claude, 2026-11-24, Anno 1800)

Re-checked against the exe (Ghidra 12.3-DEV, clone `ghproj_v123`) and the shipped files; nothing above was
taken on trust.

- **Tag and kind pool — CONFIRMED.** 22 files extracted across `data/ui/studio/generated` (every 300th
  path) all start with a 5-byte tag: `PHXWI` ×16, `PHXIM` ×2, `PHXSC` ×2, `PHXTS` ×1, `PHXEN` ×1. Each kind
  is in the pool at `0x1454b0230` (`PHX SC WI IM VI FT TS GO BE LF CS FD TA EF EN CP PA LG VS EC`, read
  as bytes).
- **Names are zlib CRC-32 — CONFIRMED by both sides.**
  - Exe: `FUN_1442bffd0` starts with `0xffffffff`, steps bytes through `crc >> 8 ^ T[(b ^ crc) & 0xff]`
    over the table at `0x1454a1c50` (second entry `0x77073096` found by byte search at `0x1454a1c54`,
    the standard reflected CRC-32 table), and returns `~crc`.
  - Data: `crc32("Object") = 0xaf01aeda` sits at offset `0x26` and `crc32("Asset") = 0xc36e7558` at `0x50`
    in 22 of 22 files. `Color` (162 hits), `Constant`, `Maximum`, `FestivalIcon`, `HostileTakeover` also
    occur as CRC-32 values.
- **Path template — CONFIRMED.** UTF-16 `data/ui/studio/generated/{}` at `0x1454cfbf8`.
- **Not re-checked:** the type registry (`0x145f25de0`, `FUN_14410ea70`) and the loader chain
  (`FUN_1442356a0`, `FUN_1442350f0`, `FUN_14422a0d0`). The record grammar stays open, as stated.

### Second check (Claude, 2026-11-24) — string records

On the same 22 extracted files, the pattern `<u32> <u8 len> <u8 0x01> <len printable bytes>` occurs
317 times. In **233** the u32 is the CRC-32 of the string itself (identifier records, as §5 says); in
**84** it is not — those are value strings (`data\ui\2kimages\...` paths, `Lorem ipsum`, `NineScale`)
preceded by other numbers (e.g. `0x00000001` ×20, `0x80f94439` ×11). So `<len><0x01><bytes>` is the
string encoding, but "every string is preceded by its own CRC" holds only for identifier strings; a
decoder must not assume it.

### Third check (Claude, 2026-11-24) — `tools/annore/phx_strings.py`

Run on the 22 independent samples (every 300th file of `data/ui/studio/generated`): 574 records, of
which **233 have a non-empty name** — the same 233 found by the separate check above — and **341 are
empty** (`length 0`). An empty record passes the CRC test for any `00 00 00 00 00 01` byte run, because
`crc32("") = 0`, so the CRC does not validate it: those 341 may be real empty names or zero padding
followed by a `0x01` byte. Until the parser shows where empty names occur, count only non-empty records
as validated.

### Fourth check (Claude, 2026-11-24) — template references

On the 22 independent samples, every `<u8 X><0x01><u32 id><16 bytes>` was read with the 16 bytes as a
little-endian-field GUID (`uuid.UUID(bytes_le=…)`) and looked up in the 6,357 shipped
`data/ui/studio/generated/` names: **214 hits naming another shipped template** (7,729 positions
tested; a chance 16-byte match is negligible). CONFIRMED, and wider than "scene → template": 17
`PHXWI` widget files and one `PHXTS` file reference templates too, not only the 2 `PHXSC` scenes.

- ids seen (u32 little-endian): `6af47f78` ×61, `232cec0d` ×43, `da06bd6e` ×38, `84f12f7b` ×26,
  `c697c96c` ×20, `b81b8122` ×14, `17afa8e7` ×6, `c0f0995c` ×5, `6dcd0e65` ×1.
- **Byte-order slip in the table above:** `6ebd06da` and `7b2ff184` are `da06bd6e` and `84f12f7b` with the
  bytes reversed; the other four ids are printed little-endian. Print all ids one way before joining.
- `X` takes many values here (`01` ×79, `70` ×60, `00` ×43, `71`–`7f`, `35`, `42`, `44`, `47`, `4a`, `6c`), so
  it is not a small enum of the listed six; its meaning stays open.
- The class-id-at-`0x11` match was not re-checked here.

### Fifth check (Claude, 2026-11-24) — class id of the referenced template

The 86 distinct templates referenced from the 22 independent samples were extracted and the referenced
u32 compared with the target file: **75/75 non-`PHXTS` targets carry it at `0x11`** (`PHXIM` 29, `PHXWI` 25,
`PHXCP` 7, `PHXEN` 5, `PHXBE` 4, `PHXEF` 3, `PHXPA` 1, `PHXLF` 1); **11/11 `PHXTS` targets carry it at
`0x65`**, never at `0x11`. CONFIRMED as a per-kind rule: the referenced id is at `0x11`, except `PHXTS`
where it is at `0x65`.
