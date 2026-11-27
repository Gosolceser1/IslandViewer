# Anno 1800 — Graphics settings

Game: 1800        Topic: graphics settings (menu → config → `CEngineSettings` → apply → renderer)
Status: current — the ONE Anno 1800 graphics-settings document (merged 2026-11-27, condensed 2026-11-27)
Last verified: 2026-11-13
Supersedes: anno1800/archive/testings/ENGINE-SETTINGS.md, anno1800/engine/ENGINE-GRAPHICS-OPTION-TABLES.md,
anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md, anno1800/engine/ENGINE-SETTINGS-APPLY.md,
anno1800/engine/ENGINE-SETTINGS-BINDINGS.md, anno1800/engine/ENGINE-SETTINGS-DEFAULTS.md,
anno1800/engine/ENGINE-SETTINGS-GAPS-RE.md, anno1800/engine/ENGINE-SETTINGS-MENU-DATA.md,
anno1800/engine/ENGINE-SETTINGS-MENU.md, anno1800/engine/ENGINE-SETTINGS-RE-RESULTS.md,
audit/SETTINGS-AUDIT-2026-11-12.md, audit/TIER-COPY-INVESTIGATION.md
(all now under `anno1800/archive/superseded-2026-11-27/`, `docs/MOVED.md`)
Primary elsewhere: `anno1800/archive/testings/RD3D-CONFIG-KEYS.md` (engine.ini render keys, two-object question);
`engine/engine-settings-apply.tsv`, `engine/engine-settings-defaults.tsv` (generated tables, linked);
`ANNO1800-18-CAMERA-WINDOW-INPUT.md` (window, swap chain, `Present`, `camera.xml`);
`ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` (post chain, `cGammaAdjust` instruction read, §2.4 and its §C)
Ledger rows: none yet — proposed rows in §Z

**How to read this document.** The body follows the engine's own chain, one fact per place:
§1 option tables in the exe → §2 shipped menu data → §3 the apply step per option → §4
`CEngineSettings` fields and the tier copy into `+0x90` → §5 defaults (`engine.ini` keys, the
`enginesettings` XML) → §6 viewer bindings. A `§x` reference is to this document. Labels:
everything is Anno 1800; **CONFIRMED** = address + instruction (or data counts), **INFERRED**,
**OPEN/UNKNOWN**, **NOT FOUND** ("not found in the paths examined", scans stated). Where sources
disagreed the body keeps the better-evidenced claim and **§C** records both.

**The chain in one paragraph (CONFIRMED, best evidence in brackets).** The menu asset
`SettingsMenu` GUID 500513 names rows `[Options X]` (§2). `Set<X>`/`Get<X>` registered by
`0x1417dc170` and `0x14120dfb0` read/write a string-keyed client config document at `0x1462bc4e8`
(§1.2, §1.3). `engine.ini` `[RenderEngine]` is read by `0x140a6f7a0`; six presets × 13 byte tiers by
`0x140a70580`, clamped by the maxima `0x1451e3780` `[2,3,4,2,2,3,1,2,1,1,4,4,5]` (§1.4, §5.3). A
0x40-byte option block reaches `CGraphicsSettings_ApplyAndClamp` `0x141c35770` only through
`0x141c42600` (§4.6), which clamps, copies into `CEngineSettings` (`0x1462bc5e8`) `+0x4c+4*i`, runs six
helpers (Object, ViewDistance, Lighting, Water, Shadow, Terrain) and sets change bits in `+0x1b0` (§3.1).
The ViewDistance helper `0x14f8db090` copies `<QualityLevelN>` record `[+0x78]` from `+0x198` into
`+0x90…+0xe7` (§4.3). The `<QualityLevelN>` floats come from `enginesettings/default.xml` read by
`0x141c72190` (§4.2, §5.4). Still OPEN: the byte→dword widening between the ini presets and the block
(§O1).

## 0. Section map

Old § = the numbered part of the 2026-11-27 merge of this document (parts §1–§12, one per source).

| source | old heading | old § | new § |
|---|---|---|---|
| `ENGINE-SETTINGS-MENU-DATA.md` | Settings menu and camera settings — what `maindata` actually contains | §1 | §2 |
| `ENGINE-SETTINGS-MENU-DATA.md` | 1. Graphics menu (Options → Graphics) | §1.1 | §2.2 |
| `ENGINE-SETTINGS-MENU-DATA.md` | 2. Camera settings | §1.2 | §2.5 |
| `ENGINE-SETTINGS-MENU.md` | Settings menus — the shipped asset chain | §2 | §2 |
| `ENGINE-SETTINGS-MENU.md` | Menus | §2.1 | §2.1 |
| `ENGINE-SETTINGS-MENU.md` | GraphicSettings (500513) — the render settings | §2.2 | §2.2 |
| `ENGINE-SETTINGS-MENU.md` | CameraSettings (2001215) | §2.3 | §2.5 |
| `ENGINE-SETTINGS-MENU.md` | FontRenderingSettings (501331) | §2.4 | §2.5 |
| `ENGINE-SETTINGS-MENU.md` | AudioSettings (500527) / GameplaySettings (501073) / InterfaceSettings (7354) / LanguageSettings (3771) / ControllerSettings (4482) | §2.5 | §2.5 |
| `ENGINE-SETTINGS-MENU.md` | Why the viewer greys some of them | §2.6 | §6.4 |
| `ENGINE-SETTINGS-MENU.md` | Exe side — where these keys are bound | §2.7 | §1.2 |
| `ENGINE-GRAPHICS-SETTINGS.md` | Graphics settings: the menu → engine → renderer chain | §3 | §1.1 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 1. The menu rows are text tokens, not engine strings | §3.1 | §2.3 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 2. The settings registry in the executable | §3.2 | §1.2 (shim names corrected, §C1) |
| `ENGINE-GRAPHICS-SETTINGS.md` | 3. Tier index → the nine fields | §3.3 | §4.2 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 4. The squared caches are recomputed on every load (correction) | §3.4 | §4.2 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 5. The two culls the viewer now applies | §3.5 | §6.3 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 5.1 ObjectViewDistance, with the type-dependent scale | §3.5.1 | §6.3 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 5.2 MinimumObjectSizeInPixels | §3.5.2 | §6.3 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 6. Observed result | §3.6 | §6.3 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 7. Which shipped copy supplies the numbers | §3.7 | §5.4 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 8. Texture quality → which `_N.dds` is loaded (traced 2026-11-07) | §3.8 | §3.9.1 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 8b. Per-tier tables in the apply step (Anno 1800, traced 2026-11-08) | §3.8b | §3.3–§3.8 |
| `ENGINE-GRAPHICS-SETTINGS.md` | 9. Adjust Gamma → `cGammaAdjust` (Anno 1800, traced 2026-11-08, one branch still open) | §3.9 | §3.10 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | Graphics option tables in `Anno1800.exe` | §4 | §1 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 1. What was searched, and how much | §4.1 | §1.7 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 1.1 Symbol inventory (`%TEMP%\opencode\annore\inventory\strings.tsv`, 110,261 rows) | §4.1.1 | §1.7 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 1.2 Code references (RIP-relative) | §4.1.2 | §1.7 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 1.3 Data references (8-byte pointers) | §4.1.3 | §1.7 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 1.4 Structure scan for a static preset table | §4.1.4 | §1.7 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 2. Every code reference to a graphics option string | §4.2 | §1.2 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 3. The three layers (what actually maps to what) | §4.3 | §1.1 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 3.1 `CEngineSettings` slots and defaults | §4.3.1 | §4.1 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 3.2 The applier, and the "unset = maximum" rule | §4.3.2 | §3.1 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 3.3 The x86 detail that identifies the block layout | §4.3.3 | §3.1 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 4. The tables | §4.4 | §1.4–§1.5 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 4.1 GraphicsQuality preset enum — **FOUND** | §4.4.1 | §1.5 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 4.2 The thirteen-option list, with maximum tier — **FOUND** | §4.4.2 | §1.4 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 4.3 The config-store keys (menu name → key string) | §4.4.3 | §1.3 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 4.4 Engine settings document (`engine.ini`) reader — **FOUND, values not in the exe** | §4.4.4 | §5.3 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 4.5 `ViewDistance` family (`QualityLevelN`) — values in XML, not in the exe | §4.4.5 | §4.2, §5.4 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 5. Verdict per requested option | §4.5 | §1.6 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 6. Absence claims — exact scans | §4.6 | §1.7 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 7. Corrections to earlier documents (evidence-based) | §4.7 | §C1, §C18 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 8. Exact follow-up decompile targets | §4.8 | §O15 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 9. Reproduction | §4.9 | §6.7 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 10. Cross-check with the shipped menu (game installed, 2026-11-08) | §4.10 | §2.4 |
| `ENGINE-GRAPHICS-OPTION-TABLES.md` | 11. The applier's clamps (`CGraphicsSettings_ApplyAndClamp`, `0x141c35770`) | §4.11 | §3.1 |
| `ENGINE-SETTINGS-APPLY.md` | Graphics settings: the apply step, per option (Anno 1800) | §5 | §3 |
| `ENGINE-SETTINGS-APPLY.md` | 1. Method | §5.1 | §3 intro |
| `ENGINE-SETTINGS-APPLY.md` | 2. The entry point: `CGraphicsSettings_ApplyAndClamp` `0x141c35770` | §5.2 | §3.1 |
| `ENGINE-SETTINGS-APPLY.md` | 2.1 Clamp | §5.2.1 | §3.1 |
| `ENGINE-SETTINGS-APPLY.md` | 2.2 Flags, copy, and helper order | §5.2.2 | §3.1 |
| `ENGINE-SETTINGS-APPLY.md` | 2.3 The `+0x1b0` bits (proven by the OR and by a consumer) | §5.2.3 | §3.2 |
| `ENGINE-SETTINGS-APPLY.md` | 3. Option 0 — Water, `+0x4c`, max 2 | §5.3 | §3.3 |
| `ENGINE-SETTINGS-APPLY.md` | 4. Option 1 — Lighting, `+0x50`, max 3 | §5.4 | §3.4 |
| `ENGINE-SETTINGS-APPLY.md` | 4.1 The four numeric fields are SSAO shader parameters — named | §5.4.1 | §3.4 |
| `ENGINE-SETTINGS-APPLY.md` | 4.2 The three byte gates name shader defines | §5.4.2 | §3.4 |
| `ENGINE-SETTINGS-APPLY.md` | 5. Option 2 — Shadow, `+0x54`, max 4 | §5.5 | §3.5 |
| `ENGINE-SETTINGS-APPLY.md` | 6. Option 3 — Terrain, `+0x58`, max 2 | §5.6 | §3.6 |
| `ENGINE-SETTINGS-APPLY.md` | 7. Option 10 — Object, `+0x74`, max 4 | §5.7 | §3.7 |
| `ENGINE-SETTINGS-APPLY.md` | 7.1 `+0x80` is a LOD-level floor | §5.7.1 | §3.7 |
| `ENGINE-SETTINGS-APPLY.md` | 7.2 `+0x88` and `+0x8c` are two factors of one integer distance — formula | §5.7.2 | §3.7 |
| `ENGINE-SETTINGS-APPLY.md` | 8. Option 11 — ViewDistance, `+0x78`, max 4 | §5.8 | §3.8, §4.3 |
| `ENGINE-SETTINGS-APPLY.md` | 9. The seven options the applier handles inline | §5.9 | §3.9 |
| `ENGINE-SETTINGS-APPLY.md` | 10. Decoded constants | §5.10 | §3.12 |
| `ENGINE-SETTINGS-APPLY.md` | 11. Cross-check against the viewer's runtime log | §5.11 | §6.3 |
| `ENGINE-SETTINGS-APPLY.md` | 12. Limits / what is still unknown | §5.12 | §O |
| `TIER-COPY-INVESTIGATION.md` | Where the active quality tier is copied into `CEngineSettings + 0x90` | §6 | §4.3 |
| `TIER-COPY-INVESTIGATION.md` | 0. Answer | §6.0 | §4.3 |
| `TIER-COPY-INVESTIGATION.md` | 1. The copy function — `0x14f8db090` — CONFIRMED | §6.1 | §4.3 |
| `TIER-COPY-INVESTIGATION.md` | 1.1 Full body as decoded from the entry (`fn_inspect --entry`) | §6.1.1 | §4.3 |
| `TIER-COPY-INVESTIGATION.md` | 1.2 Element size — CONFIRMED | §6.1.2 | §4.3 |
| `TIER-COPY-INVESTIGATION.md` | 1.3 What is written — CONFIRMED | §6.1.3 | §4.3 |
| `TIER-COPY-INVESTIGATION.md` | 1.4 The comparison — CONFIRMED | §6.1.4 | §4.3 |
| `TIER-COPY-INVESTIGATION.md` | 2. The three call sites of the thunk `0x141c35b60` — CONFIRMED | §6.2 | §4.4 |
| `TIER-COPY-INVESTIGATION.md` | 2.1 `0x141c3599a` — the runtime apply path (this is the one that runs on a settings change) | §6.2.1 | §4.4 |
| `TIER-COPY-INVESTIGATION.md` | 2.2 `0x141c3502c` — `CEngineSettingsCtor` — runs, but copies nothing | §6.2.2 | §4.4 |
| `TIER-COPY-INVESTIGATION.md` | 2.3 `0x141c351f7` — `FUN_141c35170` (settings re-read at engine create) | §6.2.3 | §4.4 |
| `TIER-COPY-INVESTIGATION.md` | 3. Where the array at `+0x198` gets its content (context, inherited) | §6.3 | §4.5 |
| `TIER-COPY-INVESTIGATION.md` | 4. Verified caller graph — CONFIRMED at every arrow | §6.4 | §4.6 |
| `TIER-COPY-INVESTIGATION.md` | 5. Cross-checks | §6.5 | §4.7 |
| `TIER-COPY-INVESTIGATION.md` | 6. The `callers` subcommand's byte-scan list is unreliable — CONFIRMED | §6.6 | §4.6 |
| `TIER-COPY-INVESTIGATION.md` | 7. Scans run and what they did not find | §6.7 | §4.7 |
| `TIER-COPY-INVESTIGATION.md` | 8. Practical consequence for the viewer (INFERRED, from the proven copy) | §6.8 | §4.8 |
| `ENGINE-SETTINGS-DEFAULTS.md` | Engine settings defaults: `engine.ini` keys → code defaults, and the shipped `enginesettings` XML | §7 | §5 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 1. Method | §7.1 | §5.1 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 1.1 Why "absent" means "the constructor default runs" | §7.1.1 | §5.1 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 2. The key table (51 keys read by `FUN_140a6f7a0`) | §7.2 | §5.2 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 3. The shipped `enginesettings` XML: what it holds, and what it does not | §7.3 | §5.4 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 3.1 The shipped values (all five levels, `default.xml`) | §7.3.1 | §5.4 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 4. What `FUN_140a6f7a0` does **not** read | §7.4 | §5.3 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 4.1 `RenderEngine.QualitySetting` — `FUN_140a70370` | §7.4.1 | §5.3 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 4.2 The 13 tier keys and `FeedbackQualityLevel` — `FUN_140a70580`, called 6× from `FUN_140a6f7a0` (`0x140a6f939`) | §7.4.2 | §5.3 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 4.3 What is left | §7.4.3 | §5.3 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 5. What the viewer must print when the ini omits a key | §7.5 | §5.6 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 6. Open items | §7.6 | §O11 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 7. Corrections to earlier documents | §7.7 | §C3, §C4, §C21 |
| `ENGINE-SETTINGS-DEFAULTS.md` | 8. Reproduction | §7.8 | §6.7 |
| `ENGINE-SETTINGS.md` | Engine settings (`enginesettings/default.xml`) — what is actually in it | §8 | §5.4 |
| `ENGINE-SETTINGS.md` | Contents: view distance and LOD only | §8.1 | §5.4 (summary corrected, §C4) |
| `ENGINE-SETTINGS.md` | Why this matters for our engine | §8.2 | §6.3 |
| `ENGINE-SETTINGS.md` | What is NOT in this file | §8.3 | §5.4 |
| `ENGINE-SETTINGS.md` | Where the sync interval actually comes from | §8.4 | §5.5 |
| `ENGINE-SETTINGS-BINDINGS.md` | Graphics settings — the viewer binding table | §9 | §6 |
| `ENGINE-SETTINGS-BINDINGS.md` | The 13 engine options | §9.1 | §6.1 |
| `ENGINE-SETTINGS-BINDINGS.md` | The preset row | §9.2 | §1.5, §6.1 |
| `ENGINE-SETTINGS-BINDINGS.md` | Game data vs user state — the rule the viewer must follow | §9.3 | §6.2 |
| `ENGINE-SETTINGS-BINDINGS.md` | Controls outside the 13 | §9.4 | §2.4 |
| `ENGINE-SETTINGS-BINDINGS.md` | Verification | §9.5 | §6.7 |
| `ENGINE-SETTINGS-GAPS-RE.md` | Graphics settings — RE work order for the rows the viewer does not model | §10 | §6.6 |
| `ENGINE-SETTINGS-GAPS-RE.md` | 1. Registry keys (proven addresses) | §10.1 | §1.2 |
| `ENGINE-SETTINGS-GAPS-RE.md` | 1b. Cross-reference — what is already proven (do not re-derive) | §10.1b | §6.6 |
| `ENGINE-SETTINGS-GAPS-RE.md` | 2. Work items (one question each, answer = address + proving line) | §10.2 | §6.6 |
| `ENGINE-SETTINGS-GAPS-RE.md` | 3. Rules | §10.3 | §6.6 |
| `ENGINE-SETTINGS-RE-RESULTS.md` | Graphics-settings RE results (2026-11-07) | §11 | §3 |
| `ENGINE-SETTINGS-RE-RESULTS.md` | 1. Gamma — one float, applied as the final post-pass exponent | §11.1 | §3.10 (formula superseded, §C8) |
| `ENGINE-SETTINGS-RE-RESULTS.md` | 2. Upscaling / FSR 1.0 | §11.2 | §3.9.5 |
| `ENGINE-SETTINGS-RE-RESULTS.md` | 3. Posteffects | §11.3 | §3.9.2 |
| `ENGINE-SETTINGS-RE-RESULTS.md` | 4. Shadow — the tier changes neither partition count nor map size | §11.4 | §3.5 (§C6) |
| `ENGINE-SETTINGS-RE-RESULTS.md` | 5. Feedback | §11.5 | §5.3 |
| `ENGINE-SETTINGS-RE-RESULTS.md` | 6. GraphicAdapter | §11.6 | §1.2, §O13 |
| `ENGINE-SETTINGS-RE-RESULTS.md` | 7. Remaining tier rows | §11.7 | §3.13 (§C7) |
| `ENGINE-SETTINGS-RE-RESULTS.md` | Consequence for the viewer (Claude's side) | §11.8 | §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | Graphics settings audit — engine applier → shipped bytes → viewer | §12 | §3, §6 |
| `SETTINGS-AUDIT-2026-11-12.md` | 0. Corrections to the existing documents (read this first) | §12.0 | §C9–§C11 |
| `SETTINGS-AUDIT-2026-11-12.md` | 0.1 `DAT_14550ded8` (540.0) **is** live — "zero byte references" is false | §12.0.1 | §6.3, §C9 |
| `SETTINGS-AUDIT-2026-11-12.md` | 0.2 Anti-Aliasing: `AA_SAMPLES` is a field, not "modes[index] + 0x20" | §12.0.2 | §3.9.3, §C10 |
| `SETTINGS-AUDIT-2026-11-12.md` | 0.3 The viewer's three "not implemented" reasons that name the wrong field | §12.0.3 | §6.4, §C11 |
| `SETTINGS-AUDIT-2026-11-12.md` | 1. The chain, end to end | §12.1 | §1.1, §3.1 |
| `SETTINGS-AUDIT-2026-11-12.md` | 2. The shipped bytes that select the rows | §12.2 | §5.5 |
| `SETTINGS-AUDIT-2026-11-12.md` | 3. The eight rows the viewer exposes | §12.3 | §3.9, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 3.1 Graphics Quality (preset) | §12.3.1 | §5.3, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 3.2 View Distance | §12.3.2 | §3.8, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 3.3 Texture Quality | §12.3.3 | §3.9.1, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 3.4 Terrain Quality | §12.3.4 | §3.6, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 3.5 Shader Quality | §12.3.5 | §3.9.4, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 3.6 Anti-Aliasing | §12.3.6 | §3.9.3, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 3.7 Resolution | §12.3.7 | §3.11, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 3.8 V-Sync | §12.3.8 | §3.9.6, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 4. The seven rows the viewer lists as "not implemented" | §12.4 | §3.3–§3.9, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 4.1 Water Quality (`+0x4c`, max 2) | §12.4.1 | §3.3 |
| `SETTINGS-AUDIT-2026-11-12.md` | 4.2 Lighting Quality (`+0x50`, max 3) | §12.4.2 | §3.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 4.3 Shadow Quality (`+0x54`, max 4) | §12.4.3 | §3.5 |
| `SETTINGS-AUDIT-2026-11-12.md` | 4.4 Object Quality (`+0x74`, max 4) | §12.4.4 | §3.7 |
| `SETTINGS-AUDIT-2026-11-12.md` | 4.5 Post-Processing (`+0x6c`, max 1) | §12.4.5 | §3.9.2 |
| `SETTINGS-AUDIT-2026-11-12.md` | 4.6 FidelityFX SR / Upscaling (`+0x7c`, max 5) | §12.4.6 | §3.9.5 |
| `SETTINGS-AUDIT-2026-11-12.md` | 4.7 Feedback Quality (`FeedbackQualityLevel`, not one of the thirteen) | §12.4.7 | §5.3, §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 5. When the game changes resolution | §12.5 | §3.11 |
| `SETTINGS-AUDIT-2026-11-12.md` | 5.1 What happens | §12.5.1 | §3.11 |
| `SETTINGS-AUDIT-2026-11-12.md` | 5.2 Do any quality rows change with it? — **no, at any preset including Ultra** | §12.5.2 | §3.11 |
| `SETTINGS-AUDIT-2026-11-12.md` | 5.3 Where resolution *does* enter a setting | §12.5.3 | §3.11 |
| `SETTINGS-AUDIT-2026-11-12.md` | 6. Viewer status summary (one line per row) | §12.6 | §6.4 |
| `SETTINGS-AUDIT-2026-11-12.md` | 7. Ranked list of viewer placeholders to fix | §12.7 | §6.5 |
| `SETTINGS-AUDIT-2026-11-12.md` | 8. What is still UNKNOWN (with what was tried) | §12.8 | §O |
| `SETTINGS-AUDIT-2026-11-12.md` | 9. Reproduction | §12.9 | §6.7 |

**Layout of the body.**

| § | content |
|---|---|
| §1 | option tables in the exe: the three layers, the registry, config-store keys, 13-option list + maxima, preset enum, verdict per option, searches and absence claims |
| §2 | shipped menu data: the nine menu assets, the 19 GraphicSettings controls, menu↔exe cross-check, camera/other menus |
| §3 | the apply step: `CGraphicsSettings_ApplyAndClamp`, `+0x1b0` bits, one subsection per option, Gamma, resolution change, decoded constants |
| §4 | `CEngineSettings` fields: ctor slots/defaults, the `QualityLevelN` record, the tier copy into `+0x90`, its callers |
| §5 | defaults: `engine.ini` reader and 51 keys, preset/tier keys, `enginesettings` XML, the live `engine.ini`, what the viewer prints |
| §6 | viewer bindings: binding table, data-vs-user-state rule, culls, per-row status, ranked fixes, work order, reproduction |

## 1. Option tables in the exe

Static analysis of `Anno1800.exe` (411 MB, image base `0x140000000`, 18 sections, 279,568 `.pdata`
RUNTIME_FUNCTIONs, sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7` =
`c323fd6b…a150da1e7`). Capstone 5.0.7 + byte dumps for §1 (2026-11-08); Ghidra projects
`ghproj_apply` (clone of `ghproj_claude_set`), `ghproj_settings` (clone of `ghproj_anim`) and
`ghproj_tier` for §3/§4. **Short answer (CONFIRMED):** the exe holds two real tables — a six-entry
preset-name enum and a thirteen-entry option list with one maximum per option. The per-preset values
are **not** in the exe (read from `engine.ini`, §5.3); the `ViewDistance` family's floats are XML
(§5.4).

### 1.1 The three layers

```
menu row            config-store key         engine.ini preset child        CEngineSettings slot
[Options AntiAlias]  L"AntiAlias"  ─────┐
                                          ├─ "Anti-Aliasing"  ─────────────►  +0x60  (index 5)
                     (no registry key) ───┘   "SMAA"          ─────────────►  +0x64  (index 6)
[Options Texture]    L"Texture"                          "Texture"    ────►  +0x5c  (index 4)
…                                                                             +0x4c + 4*i
[Options GraphicsQuality] L"GraphicsQuality" ───► [RenderEngine] QualitySetting = Low…Custom
```

1. **Menu → config store.** `Set<Name>` / `Get<Name>` (§1.2) build the UTF-16 key inline and
   read/write a string-keyed configuration document reached through the pointer at `0x1462bc4e8`.
2. **Config store → engine settings.** `engine.ini` `[RenderEngine]` carries one element per preset
   (`Low`, `Medium`, …), each with one child per option, read by `0x140a6f7a0` → `0x140a70580` (§5.3).
   That the registry store at `0x1462bc4e8` and this stream are the same document is **not
   established**; both are the client configuration API.
3. **Engine settings.** `CEngineSettings` keeps thirteen tier dwords at `+0x4c + 4*i` (§1.4) plus the
   `ViewDistance`-family record at `+0x90` (eight scalar floats + the LOD array, §4.2).

End to end (2026-11-12 audit):

```
engine.ini ──0x140a6f7a0──► 6 preset blocks (0x140a70580 per block, clamped to 0x1451e3780)
                              │  13 bytes per preset + FeedbackQualityLevel + Upscaling mode
                              ▼   (the byte→dword widening: UNKNOWN, §O1)
        CEngineSettings 0x1462bc5e8  +0x4c … +0x7c   (13 tier dwords)
                              │  CGraphicsSettings_ApplyAndClamp 0x141c35770 + 0x141c358fb
                              │    per-frame via FUN_141c42600 0x141c4263f CALL
                              ▼
   +0x1b0 change bits ──► AA applier  [CRenderEngine vtable +0xd8]   0x141c42663
                     ──► VSync applier[CRenderEngine vtable +0xe0]   0x141c4268c
   +0x60..+0x7c slots ──► six helper bodies (Object/ViewDistance/Lighting/Water/Shadow/Terrain)
   +0x5c / +0x6c      ──► derived inline (texture start level, six post-effect bytes)
```

### 1.2 The settings registry (`0x1417dc170`, `0x14120dfb0`)

The settings UI is script/VM driven. `0x1417dc170` (18,585 B) is the script-property registration for
`COptionsManagerTextSource` (names the class at `0x1417dc1e6`); it walks `<Name>`, `Get<Name>`,
`Set<Name>` triples and registers each as `property<int>` / `property<bool>` / `property<float>`
(`property<float>` type at `0x14513c590`) with a function pointer, pattern
`lea <reg>,[rip+func]` … `lea r8,[rip+name]` … `call 0x14408af60`. `0x14120dfb0` (`FUN_14120dfb0`,
273,925 B) is a second, generated registration pass over the same property set storing the same
function pointers (`0x141231c43 lea rax,[0x1417f1790]` for `GetGraphicsQuality` … `0x1412323cd` for
`SetTerrain`), so every row is double-sourced; its per-property pattern is
`LEA RDX,[0x14515f…]` (name) / `LEA RAX,[0x1417f…]` (getter/setter) / `CALL 0x1412a0370 /
0x14128f2b0 / 0x14128acb0 / 0x1412e1b60 …`. Both are *code*, not data tables. `0x1417dc170` holds
**364** `lea r8,[rip+…]` string references (all settings rows). Registry region: `0x14515fe00…0x14516000`
/ `0x14515fe00…0x145160a6c` (file offsets 85,323,900–85,327,000), addresses from the PE section table
(VA = section VA + file offset − raw pointer). The first published table was **0x384 too high** (§C5).

| name | name VA | `lea r8` (`0x1417dc170`+off) | implementation on the same row |
|---|---|---|---|
| `GraphicsQuality` | `0x14515fc68` | `0x1417dccf0` (+0xb80) | — |
| `SetGraphicsQuality` | `0x14515fb78` | `0x1417dcc59` (+0xae9) | `0x1417e28e0` |
| `GetGraphicsQuality` | `0x14515fc78` | `0x1417dcc8a` (+0xb1a) | `0x1417e2950` |
| `Gamma` | `0x1450ff618` | `0x1417dcda5` (+0xc35) | — |
| `SetGamma` | `0x14515fba0` | `0x1417dcd0a` (+0xb9a) | `0x1417e29b0` |
| `GetGamma` | `0x14515fb90` | `0x1417dcd3b` (+0xbcb) | `0x1417e2a30` |
| `VSync` | `0x14515fbac` | `0x1417dce5d` (+0xced) | — |
| `SetVSync` | `0x14515fbc8` | `0x1417dcdbf` (+0xc4f) | `0x1417e2a90` |
| `GetVSync` | `0x14515fbb8` | `0x1417dcdf0` (+0xc80) | `0x1417e2b20` |
| `AntiAlias` | `0x14515fbd8` | `0x1417dcf0e` (+0xd9e) | — |
| `SetAntiAlias` | `0x14515fb08` | `0x1417dce77` (+0xd07) | `0x1417e2b80` |
| `GetAntiAlias` | `0x14515fbe8` | `0x1417dcea8` (+0xd38) | `0x1417e2bf0` |
| `Texture` | `0x14515fb18` | `0x1417dcfbf` (+0xe4f) | — |
| `SetTexture` | `0x14515fb30` | `0x1417dcf28` (+0xdb8) | `0x1417e2c50` |
| `GetTexture` | `0x14515fb20` | `0x1417dcf59` (+0xde9) | `0x1417e2cc0` |
| `Shader` | `0x14515fb3c` | `0x1417dd068` (+0xef8) | — |
| `SetShader` | `0x14515fb58` | `0x1417dcfd9` (+0xe69) | `0x1417e2d20` |
| `GetShader` | `0x14515fb48` | `0x1417dd015` (+0xea5) | `0x1417e2d90` |
| `Lighting` | `0x14515fb68` | `0x1417dd109` (+0xf99) | — |
| `SetLighting` | `0x14515fee0` | `0x1417dd08d` (+0xf1d) | `0x1417e2df0` |
| `GetLighting` | `0x14515fed0` | `0x1417dd0b6` (+0xf46) | `0x1417e2e60` |
| `Shadow` | `0x14515feec` | `0x1417dd1aa` (+0x103a) | — |
| `SetShadow` | `0x14515ff08` | `0x1417dd12e` (+0xfbe) | `0x1417e2ec0` |
| `GetShadow` | `0x14515fef8` | `0x1417dd157` (+0xfe7) | `0x1417e2f30` |
| `Water` | `0x1450763a8` | `0x1417dd24b` (+0x10db) | — |
| `SetWater` | `0x14515ff28` | `0x1417dd1cf` (+0x105f) | `0x1417e2f90` |
| `GetWater` | `0x14515ff18` | `0x1417dd1f8` (+0x1088) | `0x1417e3000` |
| `Posteffects` | `0x14515ff38` | `0x1417dd2ec` (+0x117c) | — |
| `SetPosteffects` | `0x14515fe60` | `0x1417dd270` (+0x1100) | `0x1417e3060` |
| `GetPosteffects` | `0x14515fe50` | `0x1417dd299` (+0x1129) | `0x1417e30d0` |
| `Object` | `0x1450ea090` | `0x1417dd38d` (+0x121d) | — |
| `SetObject` | `0x14515fe70` | `0x1417dd311` (+0x11a1) | `0x1417e3130` |
| `GetObject` | `0x14513ec30` | `0x1417dd33a` (+0x11ca) | `0x141750400` (from `0x14120dfb0`) |
| `ViewDistance` | `0x14515fe80` | `0x1417dd42e` (+0x12be) | — |
| `SetViewDistance` | `0x14515fea0` | `0x1417dd3b2` (+0x1242) | `0x1417e31a0` |
| `GetViewDistance` | `0x14515fe90` | `0x1417dd3db` (+0x126b) | `0x1417e3210` |
| `Terrain` | `0x145075338` | `0x1417dd4cf` (+0x135f) | — |
| `SetTerrain` | `0x14515feb0` | `0x1417dd453` (+0x12e3) | `0x1417e3270` |
| `GetTerrain` | `0x1451582d8` | `0x1417dd47c` (+0x130c) | `0x1417e32e0` |
| `Feedback` | `0x1450b8bf8` | `0x1417dd611` (+0x14a1) | — |
| `SetFeedback` | `0x14515fdf0` | `0x1417dd595` (+0x1425) | `0x1417e3430` |
| `GetFeedback` | `0x145158430` | `0x1417dd5be` (+0x144e) | `0x1417e34a0` |
| `Upscaling` | `0x1450ffaa8` | `0x1417dd6b2` (+0x1542) | — |
| `SetUpscaling` | `0x14515fe10` | `0x1417dd636` (+0x14c6) | `0x1417e3500` |
| `GetUpscaling` | `0x14515fe00` | `0x1417dd65f` (+0x14ef) | `0x1417e3570` |

Not in the table but in the same registry: `FixSunPosition` `0x14515fec0` (name `0x1412323f1`, getter
row `0x141232415`), `GetFixSunPosition` `0x14515fdc0` → `FUN_1417f8340`, `SetFixSunPosition`
`0x14515fdd8` → `FUN_1417f87d0` (bound `0x141232450`); `AntiAlias` in `0x14120dfb0` at `0x141231ded`
(name) / `0x141231e11` (getter `FUN_1417f31b0`), `SetAntiAlias` `FUN_1417f3660` at `0x141231e63`;
`Posteffects` setter `FUN_1417f6a20` bound at `0x1412321e8`/`0x1412321ff`; `GetGraphicAdapter`
`0x14515fc38`, `SetGraphicAdapter` `0x14515fc50`, registration `0x1417dcc3f`, a
`GraphicAdapterChangedEvent` (strings `0x1450bfad8`, `0x14509db70`); `FSRUpscaling` alias of Upscaling;
`WindowMode` / `Get/SetWindowMode`. Bare names live in `.xtext`; `Water`/`Object`/`Terrain` reuse the
literals of the thirteen-name table (§1.4). `GetGraphicsQuality` and the other getters are
`property<int>`: the stored value is a **tier index**, not a distance.

Other code references to option strings (same scan, outside the registry):

| string | VA | xref | owning function |
|---|---|---|---|
| `ViewDistance` | `0x14515fe80` | `0x141c721b9` `lea edx,[rip+0x34edcc1]` | `0x141c72190`+0x29 (768) — XML tier reader |
| `FeedbackQualityLevel` | `0x1450ffab8` | `0x140a7070e` `lea rdi,[rip+0x468f3a4]` | `0x140a70580`+0x18e (884) — ini preset reader (the only reader in the image) |
| `Texture` | `0x14515fb18` | `0x1420e5cf5`, `0x14fd08f1f`, `0x14fd08f4f`, `0x14fcb1b7c`, `0x14fcb1bac`, `0x141231e88` | `0x1420e5cb0`+0x45 (476), `0x14fd08eb0`+0x6f/0x9f (181), `0x14fcb1b20`+0x5c/0x8c (162), `0x14120dfb0`+0x23ed8 |
| `WaterQuality` | `0x1450e0610` | `0x140fb460f`, `0x141213b77` | `0x140fb4230`+0x3df (2989), `0x14120dfb0`+0x5bc7 — **gameplay**, not graphics |
| `GraphicQuality` | `0x1451399b0` | `0x140f5eebc` `lea esi,…` | `0x140f5e990`+0x52c (1564) — savegame/profile document |

### 1.3 Config-store keys (menu name → key string)

Each `Set*`/`Get*` builds `std::wstring(key, length)` inline. Most keys sit in the packed UTF-16 pool
`0x145196fd0…0x1451974c0`; `Water`, `Object`, `Terrain`, `Feedback` are separate `.xtext` literals.

| menu row | key VA | len | Get | Set | value type |
|---|---|---:|---|---|---|
| GraphicsQuality | `0x145197068` | 15 | `0x1417f1790` | `0x1417f1c40` | int |
| Gamma | `0x145197058` | 5 | `0x1417f2030` | `0x1417f2510` | float |
| VSync | `0x145197030` | 5 | `0x1417f2900` | `0x1417f2d90` | bool |
| AntiAlias | `0x145197040` | 9 | `0x1417f31b0` | `0x1417f3660` | int |
| Texture | `0x145197008` | 7 | `0x1417f3a50` | `0x1417f3f00` | int |
| Shader | `0x145196ff8` | 6 | `0x1417f42f0` | `0x1417f47a0` | int |
| Lighting | `0x145197018` | 8 | `0x1417f4b90` | `0x1417f5040` | int |
| Shadow | `0x145196fd0` | 6 | `0x1417f5430` | `0x1417f58e0` | int |
| Water | `0x14517e4f8` | 5 | `0x1417f5cd0` | `0x1417f6180` | int |
| Posteffects | `0x145196fe0` | 11 | `0x1417f6570` | `0x1417f6a20` | int |
| Object | `0x14513eff0` | 6 | `0x141750400` | `0x1417f6e10` | int |
| ViewDistance | `0x145197480` | 12 | `0x1417f7200` | `0x1417f76b0` | int |
| Terrain | `0x145169a58` | 7 | `0x1417f7aa0` | `0x1417f7f50` | int |
| FixSunPosition | `0x1451974a0` | 14 | `0x1417f8340` | `0x1417f87d0` | bool |
| Feedback | `0x145169af8` | 8 | `0x1417f8bf0` | `0x1417f90a0` | int |
| Upscaling | `0x145197430` | 8 | `0x1417f9490` | `0x1417f9940` | int |

Evidence for one row (`GetAntiAlias` `0x1417f31b0`, 1187 B):

```
0x1417f320a  lea r8d, [r12 + 9]                       ; length 9
0x1417f320f  lea rdx, [rip + 0x39a3e2a]               ; 0x145197040  L"AntiAlias"
0x1417f321b  call 0x14004e610                         ; wstring(key, 9)
0x1417f32fe  mov rcx, [rip + 0x4ac91e3]               ; 0x1462bc4e8, the config document
0x1417f3305  call 0x140737270                         ; get document/find
0x1417f33c6  mov r14d, r12d                           ; r12 == 0  -> default result 0
0x1417f33f2  mov r8d, 0xa                             ; radix 10
0x1417f33ff  call 0x1443e9640                         ; parse the value text
0x1417f3411  cmp dword ptr [rax], r14d                ; errno == 0 ?
0x1417f3414  cmove r14d, esi                          ; accept parsed value
0x1417f362c  mov eax, r14d
```

The same pair is in `GetTexture` (`0x1417f3c66`, `0x1417f3cb4`) and `GetWater` (`0x1417f5ee6`,
`0x1417f5f34`): **absent key → 0**, not a shipped default; the value is a string parsed base 10.
`GetGamma` zeroes its result (`0x1417f207e xorps xmm0,xmm0`) → absent-key default 0.0. The
getters/setters are thin wrappers; the property → `CEngineSettings` offset path of each setter was
**not traced** (the VM path uses `DispatchOptionProperty`); the offsets in §3/§4 are the renderer's
reads, not the UI write path.

### 1.4 The thirteen-option list and maxima — CONFIRMED

Names at `0x145f046a0` (13 qwords), maxima at `0x1451e3780` (13 dwords, then a 0 terminator):

| i | name pointer | string (ASCII) | max | slot | menu row | choices |
|---:|---|---|---:|---|---|---:|
| 0 | `0x1450763a8` | `Water` | 2 | `+0x4c` | Water | 3 |
| 1 | `0x14515fb68` | `Lighting` | 3 | `+0x50` | Lighting | 4 |
| 2 | `0x14515feec` | `Shadow` | 4 | `+0x54` | Shadow | 5 |
| 3 | `0x145075338` | `Terrain` | 2 | `+0x58` | Terrain | 3 |
| 4 | `0x14515fb18` | `Texture` | 2 | `+0x5c` | Texture | 3 |
| 5 | `0x1451e9100` | `Anti-Aliasing` | 3\* | `+0x60` | AntiAlias | 4 |
| 6 | `0x1451e90f8` | `SMAA` | 1 | `+0x64` | — (no row) | — |
| 7 | `0x14515fb3c` | `Shader` | 2 | `+0x68` | Shader | 3 |
| 8 | `0x1451e9118` | `PostEffects` | 1 | `+0x6c` | Posteffects | 2 |
| 9 | `0x1451e9110` | `VSYNC` | 1 | `+0x70` | VSync | toggle |
| 10 | `0x1450ea090` | `Object` | 4 | `+0x74` | Object | 5 |
| 11 | `0x14515fe80` | `ViewDistance` | 4 | `+0x78` | View Distance | 5 |
| 12 | `0x1451e9138` | `FSRUpscaling` | 5 | `+0x7c` | Upscaling | 5 |

\* dynamic cap `min(3, ViewDistanceTierCount − 1)`, §3.1.

Raw maxima: `02 00 00 00  03 00 00 00  04 00 00 00  02 00 00 00  02 00 00 00  03 00 00 00  01 00 00 00
02 00 00 00  01 00 00 00  01 00 00 00  04 00 00 00  04 00 00 00  05 00 00 00  00 00 00 00`. Extent is
structural: `0x145f04698` and `0x145f04708` are zero qwords; the maxima end with the zero dword at
`0x1451e37b4`. The name table sits in `.rdata` right after a frozen-Python blob.

Index alignment, three independent encodings:

* **ini reader** `0x140a70580`: `0x140a70605 mov rdi,[r13+rsi*8+0x5f046a0]` (name[i]),
  `0x140a70647 mov [r14+rsi],cl` (byte i), `0x140a706c1 movzx edx, byte ptr [r13+rsi*4+0x51e3780]` /
  `0x140a706d5 cmovae eax, edx` (clamp); image base from `0x140a705ef lea r13,[rip-0xa705f6]`.
* **text dump** `0x141cd13c0` (382 B): prints `name[i]` and `*(int*)(settings + 4*i + 0x4c)` —
  `0x141cd147c mov r9d,[r14+rax*4+0x4c]`, `0x141cd1481 mov r8,[rsi]`, format `0x1451ec210` =
  `L" %hs: %d"`, separator `0x1450c5df4` = `L","`.
* **applier** `0x141c35770`: loaded once `0x141c357b7 lea rsi,…` (`0x141c357b9` is the only disp32
  reference in the image) and re-written as thirteen immediates `0x141c3583a…0x141c358f2` (§3.1). No
  fourth copy.

`FSRUpscaling` is the one row where max (5) ≠ menu choices − 1 (4); the extra state is real, whether
the menu offers it is not decidable from the exe (§O5).

### 1.5 GraphicsQuality preset enum — CONFIRMED

`0x145e64f08`, six 8-byte pointers, in this order:

```
0x145e64f08  e8 4d 05 45 01 00 00 00   -> 0x145054de8  L"Low"
0x145e64f10  e0 4d 05 45 01 00 00 00   -> 0x145054de0  L"Medium"
0x145e64f18  fc 4d 05 45 01 00 00 00   -> 0x145054dfc  L"High"
0x145e64f20  f0 4d 05 45 01 00 00 00   -> 0x145054df0  L"VeryHigh"
0x145e64f28  10 4e 05 45 01 00 00 00   -> 0x145054e10  L"UltraHigh"
0x145e64f30  04 4e 05 45 01 00 00 00   -> 0x145054e04  L"Custom"
```

Targets are laid out by string length, so the order is an explicit enum. Consumers: `0x140a70370`
(`QualitySetting` → index, §5.3) and `0x140a70580` (`0x140a705b0 mov rdx,[rax+r13*8+0x5e64f08]`,
`0x140a705bb call 0x1400c3940` enters the preset element). Two further UI name arrays carry no
values: `0x145054ba8` (six, Low…Custom) and `0x1450ec5c8` (five, Low…UltraHigh). The preset is a
separate enum, not one of the 13; it selects one 13-byte row (§5.3).

### 1.6 Verdict per requested option name

| requested name | verdict | § |
|---|---|---|
| `WaterQuality` | **not a graphics option**: the row is `Water` (slot 0). `WaterQuality` is the ecosystem property (`0x1450e0610`, gameplay descriptor `0x1450e9888`, reader `0x140fb4230`, `rdgs::CAreaEcoSystemManager`, with `AirQuality`/`SoilQuality`) | §1.2 |
| `AntiAlias` | slot 5 `Anti-Aliasing`, max 3 (Off/2x/4x/8x = 0..3), plus `SMAA` slot 6 max 1 | §1.4 |
| `FeedbackQualityLevel` | config key, **range NOT FOUND** (no clamp anywhere) | §5.3 |
| `TextureQuality` / `ShaderQuality` / `ShadowQuality` / `ObjectQuality` / `TerrainQuality` / `LightingQuality` | rows `Texture` 4, `Shader` 7, `Shadow` 2, `Object` 10, `Terrain` 3, `Lighting` 1 | §1.4 |
| `PostProcessing` | row `Posteffects` → slot 8, max 1 (Low/High) | §1.4 |
| `GraphicsQuality` | six ordered names at `0x145e64f08` | §1.5 |
| `ViewDistance` | slot 11 (tier index); its nine floats are XML | §4.2 |
| `Upscaling` | slot 12, max 5, plus the load-time remap | §5.3 |
| `Gamma` | key `Gamma` float, outside the 13; **slider range NOT FOUND** | §3.10 |
| default tier per preset | **not in the binary** — `engine.ini`; the engine default is the `0x7fffffff` sentinel → highest tier | §4.1, §3.1 |

### 1.7 What was searched; absence claims

* **Symbol inventory** (`%TEMP%\opencode\annore\inventory\strings.tsv`, 110,261 rows): `Quality` 111,
  `AntiAlias` 6, `Feedback` 342, union **458**; exact tokens `WaterQuality` 2 (ASCII `0x1450e0610`,
  UTF-16 `0x14513c430`), `GraphicsQuality` 2 (`0x14515fc68`, `0x145197068`), `AntiAlias` 2
  (`0x14515fbd8`, `0x145197040`), `FeedbackQualityLevel` 1 (`0x1450ffab8`), `VSync` 3 (`0x14515fbac`,
  `0x1451e9110` "VSYNC", `0x145197030`), `ViewDistance` 2 (`0x14515fe80`, `0x145197480`);
  `TextureQuality`, `ShaderQuality`, `ShadowQuality`, `ObjectQuality`, `TerrainQuality`,
  `PostProcessing`, `LightingQuality`, `EffectQuality`, `Anisotrop*`, `ResolutionScale`, `DetailLevel`
  **0 each**. The menu tokens `[Options ViewDistance]` etc. have **0 hits** in the exe (they are
  localized text, §2.3).
* **Code references (RIP-relative)**: every byte offset of `.text` (`0x04EC8000` = 82,608,128 B) and
  `.text1` (`0x131FC600` = 320,849,408 B), 4 phase classes, `target = next_instruction + disp32`, each
  hit re-decoded from its true instruction start — 403,457,536 bytes, 30 graphics strings → **66
  confirmed references** (§1.2).
* **Data references (8-byte pointers)**: every aligned qword of every section except `.reloc`
  (numpy `searchsorted`): 8 targets → **2 hits** (`0x1450e9888 -> 0x1450e0610` gameplay,
  `0x145f046f8 -> 0x14515fe80` = row 11 of the name table); 13-target sweep of the UTF-16 pool
  `0x145196000…0x145198000` → **0**; the four outside keys (`Water` `0x14517e4f8`, `Object`
  `0x14513eff0`, `Terrain` `0x145169a58`, `Feedback` `0x145169af8`) + `Gamma`/`Upscaling` → **0
  descriptor hits** (three generic `Feedback` pointers in gameplay/asset data). `0x145f046a0`,
  `0x1451e3780`, `0x145e64f08`, `0x141c35770`, `0x141c352e0` as pointers → **0**. Keys are only built
  inline (`lea` + explicit length).
* **No data table of option name → values**: aligned qwords of `.text` (82,608,128 B), `.xtext`
  (16,299,008 B), `.rdata` (4,453,888 B), `.sdata`, `.data`, `.data2`, `.sxdata` against the thirteen
  name VAs, the seventeen key VAs and the six preset names: zero descriptor hits.
* **No inline copy of an option name**: tokens occur at most four times in `strings.tsv` (`Object` 4,
  `Water` 3, `Posteffects` 3, `VSync` 3, `Shadow` 2, `Texture` 2, `Shader` 2, `Lighting` 2, `Terrain` 2,
  `AntiAlias` 2, `ViewDistance` 2, `Upscaling` 2, `Gamma` 2), each accounted for.
* **No static 6×13 preset table**: 0x40-byte rows `{double, int, 13 ints}` with all ints inside
  `[2,3,4,2,2,3,1,2,1,1,4,4,5]` at every 8-byte offset of 27,287,552 B (all sections except `.text`,
  `.text1`, `.reloc`, `.idata`, `.edata`, `.rsrc`; `.xtext` 16,299,008, `.data` 3,355,136, `.link`
  2,904,064, `.rdata` 4,453,888): no run of ≥2 rows with a plausible double.

Wording: **"not found in the paths examined"**; the unexamined paths are §O15.

## 2. Shipped menu data (`SettingsMenu`)

**Source:** `data/config/export/main/asset/assets.xml`, archive **33** (`data33.rda`, 289,292,488 B;
the copy `file.db` selects — `docs/anno1800/engine/ENGINE-ARCHIVE-OVERRIDE.md`). CONFIRMED by data
(`SequenceCore --dump-settings "<game>"`, 19 controls; `SequenceCore --dump-camera "<game>"`), read from
the install the renderer uses. The option keys are the game's own `[Options …]` names; the renderer
reads the values through `CEngineSettings`, not from these documents.

### 2.1 The nine menu assets

| GUID | template | name |
|---:|---|---|
| **500513** | `SettingsMenu` | **GraphicSettings** |
| 500527 | `SettingsMenu` | AudioSettings |
| 501073 | `SettingsMenu` | GameplaySettings |
| 7354 | `SettingsMenu` | InterfaceSettings |
| 3771 | `SettingsMenu` | LanguageSettings |
| 4482 | `SettingsMenu` | ControllerSettings |
| 2001215 | `CameraSettings` | CameraSettings |
| 2002450 | `DifficultyBalancing` | DifficultySettings |
| 501331 | `FontRendering` | FontRenderingSettings |

### 2.2 GraphicSettings (500513) — the 19 controls

`<ID>GraphicSettings</ID>`; each control names its headline and choices by text-asset GUID (17
graphics + 2 interface toggles), in menu order:

| # | label | control | option key | choices (text ids) | restart | drives (§) |
|---:|---|---|---|---|---|---|
| 1 | FidelityFX Super Resolution 1.0 | `OptionCombobox` | `[Options Upscaling]` | Off · Ultra Quality · Quality · Balanced · Performance (`114817`, `23869`, `23868`, `23867`, `23866`) | yes | FSR, slot 12 (§3.9.5) |
| 2 | Window Mode | `OptionCombobox` | `[Options WindowMode]` | Windowed · Fullscreen · Windowed Fullscreen (`10207`, `10208`, `10209`) | | window / borderless |
| 3 | Graphics Quality | `OptionCombobox` | `[Options GraphicsQuality]` | Low · Medium · High · Very High · Ultra High · Custom (`10174`, `10175`, `10176`, `10212`, `10213`, `10211`) | yes | preset (§1.5) |
| 4 | Adjust Gamma | `OptionSlider` | `[Options Gamma]` | — | | `cGammaAdjust` (§3.10) |
| 5 | Enable V-Sync | `OptionToggle` | `[Options VSync]` | — | | `Present` sync interval (§3.9.6) |
| 6 | Anti-Aliasing | `OptionCombobox` | `[Options AntiAlias]` | Off · 2x · 4x · 8x (`10217`–`10220`) | yes | slot 5 (§3.9.3) |
| 7 | Texture Quality | `OptionCombobox` | `[Options Texture]` | Low · Medium · High | yes | slot 4 → `_N.dds` (§3.9.1) |
| 8 | Shader Quality | `OptionCombobox` | `[Options Shader]` | Low · Medium · High | yes | `SHADER_QUALITY` (§3.9.4) |
| 9 | Lighting Quality | `OptionCombobox` | `[Options Lighting]` | Low · Medium · High · Very High | yes | SSAO preset (§3.4) |
| 10 | Shadow Quality | `OptionCombobox` | `[Options Shadow]` | Low … Ultra High (5) | yes | shadow block (§3.5) |
| 11 | Water Quality | `OptionCombobox` | `[Options Water]` | Low · Medium · High | yes | water block, `Water >= 2` SSR (§3.3) |
| 12 | Post-Processing | `OptionCombobox` | `[Options Posteffects]` | Low · High (`10174`, `10176`) | yes | six post bytes (§3.9.2) |
| 13 | Object Quality | `OptionCombobox` | `[Options Object]` | Low … Ultra High (5) | yes | LOD floor + object factors (§3.7) |
| 14 | View Distance | `OptionCombobox` | `[Options ViewDistance]` | Low … Ultra High (5) | yes | `QualityLevelN` record (§3.8) |
| 15 | Terrain Quality | `OptionCombobox` | `[Options Terrain]` | Low · Medium · High | yes | terrain budgets (§3.6) |
| 16 | Fix Sun Position | `OptionToggle` | `[Options FixSunPosition]` | — | | `LightBoundToCamera` (§5.2) |
| 17 | Crowds | `OptionCombobox` | `[Options Feedback]` | Low … Ultra High (5) | | `FeedbackQualityLevel` (§5.3) |
| 18 | No Italics | toggle (hidden) | `[Options RomanLettersOnlyEnabled]` | — | | UI |
| 19 | Only Use Sans-Serif Fonts | toggle | `[Options SansSerifOnlyEnabled]` | — | | UI |

Entry counts: `Texture`/`Shader`/`Water`/`Terrain` 3 (`10174`, `10175`, `10176`), `Lighting` 4 (+`10212`),
`Shadow`/`Object`/`ViewDistance`/`Feedback` 5 (+`10212`, `10213`). `10174`/`10175`/`10176` are the shared
Low/Medium/High labels, `10212`/`10213` VeryHigh/UltraHigh. Also under the menu: `[Options
HighContrastEnabled]` and the label `[Options Gamma >> percentage]`.

**Not in the asset:** Resolution, DirectX version and Graphics Adapter (the game builds them from the
device; the viewer prints its own renderer facts). **Not in `maindata`:** the *active* value of any
option — user state (§5.5); the viewer labels such a row `NOT FOUND (the active value is user state,
not shipped in maindata)`. Viewer entry points: Win32 **Rendering → Shipped options (maindata)**, one
submenu per control; `--wpf` **F10** panel (built off the dispatcher).

### 2.3 The menu rows are text tokens

Each row's `IndexTextsource` is `[Options <Name>]`, living in the localized text documents; the bare
`<Name>` is the engine-side registry key (§1.2), and each one exists where the registry expects it.

### 2.4 Menu ↔ exe cross-check (game installed, 2026-11-08)

Twelve of the thirteen exe options map to a control, and for each the exe maximum is exactly
`shipped choices − 1`:

| shipped control | choices | exe option | exe max | max = choices−1 |
|---|---:|---|---:|---|
| Graphics Quality | 6 | preset enum (Low..Custom) | 5 | yes |
| Enable V-Sync | 2 | VSYNC | 1 | yes |
| Anti-Aliasing | 4 | Anti-Aliasing | 3 | yes (cap is dynamic, §3.1) |
| Texture / Shader / Water / Terrain Quality | 3 | Texture / Shader / Water / Terrain | 2 | yes |
| Lighting Quality | 4 | Lighting | 3 | yes |
| Shadow / Object Quality, View Distance | 5 | Shadow / Object / ViewDistance | 4 | yes |
| Post-Processing | 2 | PostEffects | 1 | yes |
| FidelityFX Super Resolution | 5 | FSRUpscaling | **5** | **no (off by one)** |
| Crowds | 5 | *(not in the 13)* | - | n/a |
| *(not a control)* | - | SMAA | 1 | n/a |

Gamma, Window Mode, Fix Sun Position, No Italics and Only Use Sans-Serif Fonts are controls outside
the 13; `Crowds` is an `engine.ini` key; SMAA is the reverse (in the 13, no control).

### 2.5 Camera settings and the non-render menus

* **`data/config/game/camera.xml`** (through `file.db`; the live copy is the 6,563-char version,
  richer than the 3,062-char copy in `data0.rda`): `<Normal>` presets `ID=-1…21` and `<Simple>` presets
  `ID=1…4`, each `Height`, `Pitch`, `MinPitch`, `MaxPitch`, `Fov`, `ExtendedZoom`, `EdgeScrollingSpeed`,
  `GamepadPanningSpeed`, `WorldMapTransition`; one `<Settings>` block per mode: `MinZoomPreset
  MaxZoomPreset DefaultPreset ZoomDuration ZoomSensivity MouseRotSpeed MinFromHeight MinTerrainDistance
  DriftFriction DriftAmplifier DriftDurationFactor DriftEpsilon HeightSoftness GamepadRightStickThreshold
  GamepadPanBoostSpeedMultiplier GamepadPanAcceleration GamepadPanDeceleration GamepadZoomSpeed
  GamepadZoomAcceleration GamepadZoomDeceleration GamepadYawSpeed GamepadPitchSpeed`.
  `camera_2kmap.xml` and `camera_region_view.xml` are in `data0.rda` but **not in the live `file.db`
  index** (`NOT FOUND` by `--dump-camera`). The viewer's `EngineCameraPreset` consumes presets, zoom
  bounds, FOV, pitch limits, zoom duration; drift, height softness and gamepad speeds are read and
  dumped, not applied. Primary: `ANNO1800-18-CAMERA-WINDOW-INPUT.md`.
* **CameraSettings (2001215):** `FpsSmoothness 0.5`, `RotatingCameraViewSpeed 10`,
  `CustomizableSensitivityMin 0.1`, `CustomizableSensitivityMax 3` — UI/input values.
* **FontRenderingSettings (501331):** per-resolution table (`Width`, `Height`, `Thickness 0.55`,
  `Gradient 0.48`) for 1920×1200 down to 1280×1024 — UI only.
* **Audio/Gameplay/Interface/Language/Controller:** key lists in the record (e.g. `[Options
  SubtitlesEnabled]`, `[Options EdgeScrollingEnabled]`, `[Options BuildGridEnabled]`, `[Options
  ControllerVibrationIntensity]`); only `FreeCameraEnabled`, `ExtendedCameraDistanceEnabled` and the
  controller pan/rotate/zoom multipliers touch anything the viewer owns.

## 3. The apply step, per option (`CGraphicsSettings_ApplyAndClamp`)

Method (2026-11-08, `ghproj_apply`; re-checked 2026-11-12 in `ghproj_settings`): the six helper bodies
decompiled for shape, then **every line re-read at instruction level** (`verify`/`disasm`); XOR
constants are byte windows in `.text1` that are also valid instruction bytes, decoded by script
(`bytes_at`, own width and key; three hand computations were wrong — the scripted decode is the
record, §3.12). Consumers: the 142 `MOV reg,[0x1462bc5e8]` loads in `.text`, following the loaded
register (`tools/annore/field_readers.py`) — a **partial** scan ("no reader found" = by this scan).
Machine-readable form: `engine/engine-settings-apply.tsv`.

### 3.1 Entry, clamp, copy, helper order

`0x141c35770` (90 B: header + clamp) + `0x141c358fb` (378 B: copy, six helper calls, Texture and
PostEffects, `+0x1b4 = 1`) is one function `ApplyQualityBlock(renderDevice*, const int block[16])`
(`.pdata` chained entries `0x1c35770`, `0x1c357ca`, `0x1c358fb`, the last two with
`handler=0x1c35770`: its recorded extents are split by its `__try` regions, not three functions; one prologue `MOV [RSP+0x18],RSI / PUSH RDI / SUB RSP,0x20`, prolog `0xf`, `RET`
at `0x141c35a74`). It always writes the global `CEngineSettings`:

```
141c3577f  MOV RBX,[0x1462bc5e8]              ; RBX = CEngineSettings
141c35786  MOV R8D,0x40                       ; size 64
141c3578c  MOV RDI,RDX                        ; RDI = the caller's 0x40-byte option block
141c3578f  LEA RCX,[RBX+0x40]
141c35793  MOV dword ptr [RBX+0x1b0],0x0       ; clear every change flag first
141c3579d  CALL 0x1443d8d00                   ; memcmp(settings+0x40, input, 0x40)
141c357a4  JNZ 0x141c357b2                    ; differ -> apply
141c357a6  CMP byte ptr [RBX+0x1b4],0x0
141c357ac  JNZ 0x141c35a65                    ; already applied once -> return, +0x1b0 stays 0
```

Block = 0x40 bytes `{double @+0x00, int @+0x08, 13 ints @+0x0c…+0x3c}` (the 12-byte header goes to
`settings+0x40`; the block copy reads `[rdx]`, `[rdx+0x10]`, `[rdx+0x20]`, `[rdx+0x30]`); `0x141c42600` copies it with four `movups` (`0x141c4260a…0x141c4263b`). The clamped
values are written **back into the caller's block** (`141c35822 MOV dword ptr [RDI+R8*4+0xc],EDX`,
read `141c357e5`, bound `141c3582a CMP R8,0xd`), so a second identical call is a no-op.

Clamp:

```
141c357cf  MOV RBP,0x2aaaaaaaaaaaaaab        ; /0x30 magic for the device tier list
141c357ea  CMP R8,0x5                        ; only index 5 takes this arm
141c357f0  MOV EDX,dword ptr [RSI+R8*4]       ; RSI = 0x1451e3780, maxima[13]
141c357f6  MOV RCX,qword ptr [R10+0x48]       ; R10 = [0x1462bc5e0], the device
141c357fd  SUB RCX,qword ptr [R10+0x40]
141c35804  SAR RDX,0x3                        ; (end - base)/0x30 = ViewDistanceTierCount
141c35812  DEC EDX                            ; count - 1
141c35817  CMOVG EDX,0x3                      ; min(…, 3)
141c3581b  cmp edx, r9d
141c3581e  CMOVGE EDX,R9D                     ; min(…, input)
```

Index 5 is `min(input, 3, ViewDistanceTierCount−1)` (count = `(settings+0x48 − settings+0x40)/0x30` in
the older read, the device's `/0x30` mode list in the instruction read — the same `/0x30` magic as AA's
mode array, §3.9.3); every other index is `min(input, max[i])`. Then the same limits again as
immediates (second encoding):

```
0x141c35850  [rdi+0x0c] ≤ 2   (Water)       0x141c35875  [rdi+0x18] ≤ 2   (Terrain)
0x141c3585a  [rdi+0x10] ≤ 3   (Lighting)    0x141c35884  [rdi+0x1c] ≤ 2   (Texture)
0x141c35866  [rdi+0x14] ≤ 4   (Shadow)      0x141c35893  [rdi+0x20] ≤ 3   (Anti-Aliasing)
0x141c358a0  [rdi+0x24] ≤ 1   (SMAA)        0x141c358af  [rdi+0x28] ≤ 2   (Shader)
0x141c358bc  [rdi+0x2c] ≤ 1   (PostEffects) 0x141c358c6  [rdi+0x30] ≤ 1   (VSYNC)
0x141c358d0  [rdi+0x34] ≤ 4   (Object)      0x141c358dc  [rdi+0x38] ≤ 4   (ViewDistance)
0x141c358e6  [rdi+0x3c] ≤ 5   (FSRUpscaling)
```

**Unset = maximum (CONFIRMED):** `cmovge edx, r9d` with `r9d = 0x7fffffff` (the ctor sentinel, §4.1)
leaves `edx = max`, and `2 >= 0x7fffffff` is false in the immediate block, so an unset slot becomes the
**highest** tier.

Flags, copy, helpers:

```
141c358f5  CMP dword ptr [RBX+0x60],R11D      ; Anti-Aliasing
141c358fb  MOV dword ptr [RBX+0x1b0],0x80
141c35905  CMP dword ptr [RBX+0x68],R8D       ; Shader
141c3590b  OR  dword ptr [RBX+0x1b0],0x100
141c35915  CMP dword ptr [RBX+0x70],ECX       ; VSYNC
141c3591a  CMP byte ptr [RBX+0x1b4],0x0       ; … or first apply
141c35923  OR  dword ptr [RBX+0x1b0],0x400
141c3592d  CMP dword ptr [RBX+0x74],R9D       ; Object
141c35933  OR  dword ptr [RBX+0x1b0],0x800
141c3593d  CMP dword ptr [RBX+0x7c],EDX       ; FSRUpscaling
141c35942  OR  dword ptr [RBX+0x1b0],0x8000
141c35950  MOV EAX,dword ptr [RDI+0xc]
141c35953  MOV dword ptr [RBX+0x4c],EAX       ; … [rbx+0x4c+4i] = [rdi+0xc+4i] through +0x7c at 141c35992
141c35995  CALL 0x141c35a80                   ; Object         (index 10)
141c3599a  CALL 0x141c35b60                   ; ViewDistance   (index 11)
141c359a2  CALL 0x141c35c60                   ; Lighting       (index  1)
141c359aa  CALL 0x141c35dc0                   ; Water          (index  0)
141c359af  CALL 0x141c35eb0                   ; Shadow         (index  2)
141c359b7  CALL 0x141c35ff0                   ; Terrain        (index  3)
```

(copy sites: `0x141c35950 [rbx+0x4c]`, `0x141c35956 [rbx+0x50]`, `0x141c3595c [rbx+0x54]`,
`0x141c35962 [rbx+0x58]`, `0x141c35968 [rbx+0x5c]` …). The helpers are **not** in option order; each
thunk is a five-byte `E9`:

| thunk | body | option (slot) | § |
|---|---|---|---|
| `0x141c35a80` | `JMP 0x14f8da980` | Object (`+0x74`) | §3.7 |
| `0x141c35b60` | `JMP 0x14f8db090` | ViewDistance (`+0x78`) | §3.8, §4.3 |
| `0x141c35c60` | `JMP 0x14f8db900` | Lighting (`+0x50`) | §3.4 |
| `0x141c35dc0` | `JMP 0x14f8dc270` | Water (`+0x4c`) | §3.3 |
| `0x141c35eb0` | `JMP 0x14f8dcd00` | Shadow (`+0x54`) | §3.5 |
| `0x141c35ff0` | `JMP 0x14f8dd560` | Terrain (`+0x58`) | §3.6 |

After the helpers the applier derives Texture and PostEffects inline (§3.9) and sets `+0x1b4 = 1`
(`141c35a5e`). Decompiled tail of `0x141c358fb`:

```c
  *(undefined4 *)(unaff_RBX + 0x1b0) = 0x80;        /* bit 0x80: AA changed        */
  if (*(int *)(unaff_RBX + 0x6c) != 0) ...          /* PostEffects = (tier != 0)?   */
  bVar5 = *(int *)(unaff_RBX + 0x6c) != 0;
  *(bool *)(unaff_RBX + 0x184) = bVar5;  … +0x189;   /* six bytes                   */
  iVar3 = *(int *)(unaff_RBX + 0x5c);               /* Texture tier                */
  if (iVar3 == 0) *(undefined4 *)(unaff_RBX + 0x180) = 2;
  else if (iVar3 == 1) *(undefined4 *)(unaff_RBX + 0x180) = 1;
  else if (iVar3 == 2) *(undefined4 *)(unaff_RBX + 0x180) = 0;
```

### 3.2 The `+0x1b0` change bits

Each helper compares the block it owns against a stack copy and ORs **its own** bit, so a bit means
"this option's field block changed".

| bit | set by | option | consumer that tests it |
|---:|---|---|---|
| `0x0002` | `0x14f8dc38b` (Water block differs) | Water | `0x141d8ceeb`, `0x141daa60b`, `0x141e79474`, `0x141ec5510` |
| `0x0004` | `0x14f8dba57` (`+0xe8`/`+0xea`) | Lighting (enable) | — no reader in the scan |
| `0x0008` | `0x14f8dceaf` (Shadow block, 32 B) | Shadow | `0x141e9ea00` |
| `0x0010` | `0x14f8dba75` (`+0x124` block, 0x40 B) | Lighting (SSAO params) | `0x141da3e00` |
| `0x0020` | `0x14f8dd6c6` (Terrain block, 28 B) | Terrain | `0x141da5780`, `0x141eb8a10` |
| `0x0040` | `0x141c359fd` (`+0x180` texture level) | Texture | `0x141ebc2df` (then reads `+0x180`) |
| `0x0080` | `0x141c358fb` | Anti-Aliasing | `0x141c4264d`, `0x141e98933` |
| `0x0100` | `0x141c3590b` | Shader | `0x141e9867a` |
| `0x0200` | `0x141c35a54` (`+0x184…+0x189`) | PostEffects | `0x141d9edb9` (then reads `+0x184`) |
| `0x0400` | `0x141c35923` | VSYNC / first apply | `0x141c42670` |
| `0x0800` | `0x141c35933`, `0x14f8daa80` | Object | `0x141c9e860`, `0x141cad717`, `0x141e7d9a0`, `0x141e90510` |
| `0x2000` | `0x14f8db182` | ViewDistance | `0x141e962f0`, `0x141eb8a10` (`0x2020`) — not re-checked, §O12 |
| `0x4000` | `0x14f8dba91` (mask decoded `0x4000`) | Lighting (`+0x194`) | `0x141e88d50` |
| `0x8000` | `0x141c35942` | FSRUpscaling | `0x141e854b0` |

`0x141da0c8b` tests `0x2800` (ViewDistance **or** Object — both feed the prop path). SMAA has no bit.
`0x40` has two producers (Texture `0x141c359fd`, and the Lighting `+0x194` path at `0x14f8dba91` in the
first read); the consumer `0x141ebc2d8` reads `+0x180` after testing `0x40`, so the bit is recorded as
**shared**, which producer a consumer means is not established.

### 3.3 Option 0 — Water, `+0x4c`, max 2

Body `0x14f8dc270` (thunk `0x141c35dc0`), reads `+0x4c` at `0x14f8dc295`.

| field | tier 0 | tier 1 | tier 2 | written at |
|---|---|---|---|---|
| `+0xec` u16 | `0x0000` | `0x0001` | `0x0101` | `0x14f8dc324`, `0x14f8dc2f5`, `0x14f8dc2b4` |
| `+0xf0` float | 0.5 | 0.5 | 1.0 | `0x14f8dc35c` (shared arm), `0x14f8dc2bd` (1.0f) |
| `+0xf4` u16 | `0x0000` | `0x0101` | `0x0101` | `0x14f8dc336`, `0x14f8dc2a6` |
| `+0xf8` u32 | 0 | 1536 (`0x600`) | 2048 (`0x800`) | `0x14f8dc33d`, `0x14f8dc2fc`, `0x14f8dc2c7` |
| `+0xfc` u32 | 32 (`0x20`) | 64 (`0x40`) | 128 (`0x80`) | `0x14f8dc347`, `0x14f8dc311`, `0x14f8dc2e2` |
| `+0x100` float | 16.0 | 16.0 | 16.0 | `0x14f8dc28f` (before the branch, unconditional) |

Change flag `0x2` (`0x14f8dc362`–`0x14f8dc38b`, 24-byte compare `+0xec … +0x103`); leading bytes of
`+0xec`/`+0xf4` also compared as pairs at `0x14f8dc324`.

| field | consumer | what the code does |
|---|---|---|
| slot `+0x4c` | `141e4a36e CMP dword ptr [RAX + 0x4c],0x2` / `141e4a372 JL 0x141e4a379` / `141e4a374 CALL 0x141e4b9e0` | `Water >= 2` → SSR pass setup (`posteffect_ssr.fx`); also `0x141e7947d` |
| `+0xfc` | `0x141ec29e2`; `0x141ec65a0`, `0x141ec65c1`, `0x141ec65e1` | `(n+1)²·8` bytes — a square patch grid; `(n+1)·row + col` indexing |
| `+0xf8` | `0x141ec4587` | stored twice into a draw record (`[RSP+0x70]`, `[RSP+0x74]`) |
| `+0x100` | `0x141ec7afd` | `COMISS` against a computed water extent, branch `0x141ec7b0a` |
| `+0xec` byte | `0x141de222c`, `0x141ec3ba6` | `MOVZX EAX,byte [RCX+0xec]`; `CMP byte [R12+0xec],BL` early-out |
| `+0xed` | `0x141ec3bb0` | with `+0xec`, gates the ocean planar reflection targets (`FUN_141ec3b70`) |
| `+0xf4` / `+0xf5` | `0x141d1ba40` / `0x141ec3b94` | `CMP byte [RAX+0xf4],0`; `CMP byte [R12+0xf5],0` |

The planar reflection targets are `back buffer × settings+0xf0` (`ENGINE-ANTIALIASING.md` §ocean planar
reflection; live read `+0xec = 1`, `+0xed = 1`, `+0xf0 = 1.0` at 3840×2160): **the only quality value
that scales with resolution** (§3.11). Whether `+0xf0` follows the tier beyond the helper's write is not
re-established by a live read. **Named by shape, not traced:** `+0xf8` (a size), `+0xec`/`+0xf4`
per-byte feature flags, `+0xf0` (a scale).

### 3.4 Option 1 — Lighting, `+0x50`, max 3 — the SSAO preset

Body `0x14f8db900` (thunk `0x141c35c60`), reads `+0x50` at `0x14f8db933`. Owned block `+0x124 … +0x163`
(0x40-byte `memcmp` at `0x14f8dba6c`) plus `+0xe8`/`+0xea`, `+0x154…+0x160`, `+0x194`.

| field | tier 0 | tier 1 | tier 2 | tier 3 | written at |
|---|---|---|---|---|---|
| `+0xe8` u16 | `0x0000` | `0x0100` | `0x0101` | `0x0101` | `0x14f8dba1e`, `0x14f8db9d6`, `0x14f8db96c` |
| `+0xea` u8 | 0 | 1 | 1 | 1 | `0x14f8dba27`, `0x14f8db95c` |
| `+0x124` u8 | 0 | 1 | 1 | 1 | `0x14f8dba2e`, `0x14f8db963` |
| `+0x154` (NUM_DIRECTIONS) | not written | 6 | 8 | 8 | `0x14f8db9eb`, `0x14f8db975` |
| `+0x158` (NUM_STEPS) | not written | 2 | 4 | 4 | `0x14f8db9fd`, `0x14f8db97f` |
| `+0x15c` (KERNEL_RADIUS) | not written | 2 | 4 | 4 | `0x14f8dba0f`, `0x14f8db989` |
| `+0x160` (USE_ADAPTIVE_SAMPLING) | not written | 0 | 1 | 1 | `0x14f8dba15`, `0x14f8db993` |
| `+0x194` u16 | `0x0000` | `0x0000` | `0x0001` | `0x0101` | `0x14f8dba3e` (0/1), `0x14f8db9cd` (t2), `0x14f8db9b5` (t3) |

**Tier 0 does not write `+0x154 … +0x160`** (CONFIRMED): they keep the previous tier's values and the
`0x10` compare reports "unchanged" — engine behaviour a faithful viewer must reproduce or print.
`+0x194` is one `ushort` holding two byte gates (`0x0001` at t2, `0x0101` at t3), not a boolean.

Parameter names (consumer `0x141da3df6`, flag `0x10`):

```
141da3fc0  LEA R9,[RDI+0x154]          ; value
141da3fc7  LEA R8,[0x145200630]        ; "NUM_DIRECTIONS"
141da3fd4  CALL 0x141e09c60
141da3ff4  LEA R9,[RDI+0x158]
141da3ffb  LEA R8,[0x145200620]        ; "NUM_STEPS"
141da4028  LEA R9,[RDI+0x15c]
141da402f  LEA R8,[0x145200708]        ; "KERNEL_RADIUS"
141da405c  CMP byte ptr [RDI+0x160],0x0
141da4070  LEA R8,[0x1452006f0]        ; "USE_ADAPTIVE_SAMPLING" (only when +0x160 != 0)
```

Neighbouring literals: `SSAO_THREAD_GROUPS_X/Y` (`0x145200658` / `0x145200640`), `cbScattering`
(`0x145200600`), `cbSkyCube` (`0x145200610`), `data/shaders/fx/ambient_ssao.fx` (`0x1452006d0`). So
**Lighting = the SSAO quality preset**, proven by parameter names.

Byte gates (`CMP byte [settings+X],0` / `JZ` / `LEA RDX,[string]` / `CALL 0x14004f950`):

| field | value by tier | string | site |
|---|---|---|---|
| `+0xea` | 0 / 1 / 1 / 1 | `USE_COMPLEX_LIGHTING` (`0x14520adf8`) | `0x141e7927d`, `0x141e7929c` |
| `+0x124` | 0 / 1 / 1 / 1 | `DISABLE_SSAO_SAMPLING` (`0x14520c5f0`) | `0x141eb0075`, `0x141eb0094` |
| `+0x194` low byte | 0 / 0 / 1 / 1 | `DISABLE_LSAO_SAMPLING` (`0x14520b290`) | `0x141e88b6b`, `0x141e88b78` |

`+0xe8` low byte (1 at t2-3) read at `0x141d8e8ac`, `0x141d8e8c0`, `0x141e78f23`; `+0xe9` (1 at t1-3)
implied by `0x0100`/`0x0101`; `+0x195` (1 only at t3) tested at `0x141e88483` (`SHR CX,8`). The polarity
of `0x14004f950` (add vs remove the define) is **UNKNOWN** (§O9). Flags: `0x4` (`0x14f8dba57`), `0x10`
(`0x14f8dba75`), `0x4000` (`0x14f8dba91`, `OR [RDI+0x1b0],EBX` with `EBX = 0x4000`). Other consumers:
`0x141d8ec46` (`+0xe8`), `0x141e7928f` (`+0xea`), `0x141eb0083`, `0x141dc28e5`, `0x141e86933` (`+0x124`),
`0x141e88473` (`+0x194` word), `0x141e88b6b`, `0x141e88da8`, `0x141efaf36` (`+0x194` byte),
`0x141dc3e4c` (`+0x154` as a dword). Earlier direct readers of the slot `+0x50`: `0x141d8e8c7`,
`0x141da64ea`, `0x141ebc2ed` (not decoded). The Lighting helper also stores into `.text1` (§O14).

### 3.5 Option 2 — Shadow, `+0x54`, max 4

Body `0x14f8dcd00` (thunk `0x141c35eb0`), reads `+0x54` at `0x14f8dcd53`.

| field | t0 | t1 | t2 | t3 | t4 | written at |
|---|---|---|---|---|---|---|
| `+0x104` u16 | 1 | 1 | 1 | 1 | 1 | `0x14f8dcd25` |
| `+0x108` u32 | 2048 | 2560 | 3072 | 4096 | 5120 | `0x14f8dce55`, `0x14f8dce37`, `0x14f8dcdfb`, `0x14f8dcdd4`, `0x14f8dcda9` |
| `+0x10c` u32 | 2048 | 2560 | 3072 | 4096 | 5120 | `0x14f8dce5b`, `0x14f8dce3d`, `0x14f8dce11`, `0x14f8dcde6`, `0x14f8dcdaf` |
| `+0x110` u32 | 6 | 6 | 6 | 6 | 6 | `0x14f8dce84` (t<2), `0x14f8dcd8b` |
| `+0x114` u32 | 0 | 0 | 0 | 0 | 0 | `0x14f8dcd3b` |
| `+0x118` u8 | 1 | 1 | 1 | 1 | 1 | `0x14f8dcd42` |
| `+0x119` u8 | 0 | 0 | 1 | 1 | 1 | `0x14f8dce65` (t<2), `0x14f8dcd71` |
| `+0x11c` float | 0.25 | 0.25 | 0.25 | 0.25 | 0.25 | `0x14f8dcd49` (`0x3e800000`) |
| `+0x120` u32 | 2 | 2 | 3 | 3 | 4 | `0x14f8dce6c`, `0x14f8dce23`, `0x14f8dcdec`, `0x14f8dcdb9` |

Every tier writes the whole block. `+0x108 = +0x10c` always; ctor defaults 1536/1536 (`0x141c34e4a`,
`0x141c34e54`). Change flag `0x8`, 32-byte compare of `+0x104 … +0x123` (`0x14f8dcea6`, size
`0x1526a9f7e ^ 0x15e98168 = 32`, `0x14f8dceaf`). Consumer `0x141e9ea00` `TEST byte [RAX+0x1b0],0x8` →
`CALL 0x141ea0790` / `CALL 0x141ea05d0` in the `CShadowManager` region (ctor at `0x141e9d…`) =
"rebuild the shadow resources". `+0x118` read at `0x141f08482`, `+0x119` at `0x141de2389` (`MOVZX`,
`NEG CL`, a select). `+0x108`/`+0x10c` = square shadow-map edges and `+0x120` = 2…4 count are
**INFERRED from shape** — no direct reader of `+0x108`/`+0x120` exists in the scan (§O8); do not call it
"cascade count".

`CShadowManager` itself (2026-11-07, still CONFIRMED): one 2048² map, size written **only** by the ctor
(`0x141e9dbc6` / `0x141e9dbd0` `mov dword [rbx+0x1e4],0x800` / `[rbx+0x1e8],0x800`, image-wide pattern
scan: exactly 2 hits); partition count `+0x1ec` written only by the ctor (6 then 4, `0x141e9dad5`,
`0x141e9dbd8`; 2 ctor hits + 2 unrelated classes); active count 1–4 (`0x141e9e3a0`, `case 4: +0x204 =
FUN_141eaccd0(this) ? 3 : 2`). The slot `+0x54` has no direct reader (145 settings loads; the
`0x141ee6317` hit is a false positive, base reloaded to `[rcx+0x48]`); it travels in the bulk messages
carrying `settings+0x40…+0x7f` (`0x141c458eb` `mov dword [rax],8` / size `0x44` + 4× `movups`;
`0x141c45994` type `0xa`, size `0x40`; also `0x141c45908`/`0x141c459b1`). Whether the derived edges
reach the map is downstream of that copy (§C6). Primary for the pass: `ENGINE-SHADOW-PASS.md`.

### 3.6 Option 3 — Terrain, `+0x58`, max 2

Body `0x14f8dd560` (thunk `0x141c35ff0`), reads `+0x58` at `0x14f8dd573` (all seven values re-decoded
2026-11-12, `ghidra.ps1 const` + XOR).

| field | tier 0 | tier 1 | tier 2 | written at | decoded from |
|---|---|---|---|---|---|
| `+0x164` u32 | 78 643 200 (75 MiB) | 167 772 160 (160 MiB) | 209 715 200 (200 MiB) | `0x14f8dd680`, `0x14f8dd60e`, `0x14f8dd5a8` | imm `0x4b00000`; `0xc7495641 ^ 0xcd495641`; `0x5fc3a20f ^ 0x5343a20f` |
| `+0x168` u32 | 15 728 640 (15 MiB) | 20 971 520 (20 MiB) | 26 214 400 (25 MiB) | `0x14f8dd693`, `0x14f8dd61f`, `0x14f8dd5ab` | imm `0xf00000`; `0xa20f87c6 ^ 0xa34f87c6`; imm `0x1900000` |
| `+0x16c` float | 0.0 | −0.15 | −0.3 | `0x14f8dd693` (qword), `0x14f8dd626`, `0x14f8dd5b5` | `0xbe19999a`, `0xbe99999a` |
| `+0x170` u32 | 2 | 3 | 5 | `0x14f8dd69e` (qword), `0x14f8dd63e`, `0x14f8dd5bf` | imm 2; `0x348d4ec3 ^ 0x348d4ec0 = 3`; imm 5 |
| `+0x174` u32 | 0 | 256 (`0x100`) | `0x01010101` | `0x14f8dd69e` (qword), `0x14f8dd651`, `0x14f8dd5d5` | imm 0; `0x8e8d4936 ^ 0x8e8d4836 = 0x100`; `0x0f159988 ^ 0x0e149889` |
| `+0x178` u16 | 0 | 1 | `0x0101` | `0x14f8dd686`, `0x14f8dd663`, `0x14f8dd5e9` | imm 0; `0xf6a9 ^ 0xf6a8 = 1`; `0xc3a2 ^ 0xc2a3` |
| `+0x17c` u32 | 0 | 1 | 2 | `0x14f8dd68d`, `0x14f8dd676`, `0x14f8dd5f1` | imm 0; `0x8b4c3c5d ^ 0x8b4c3c5c = 1`; imm 2 |

Change flag `0x20`, 28-byte compare of `+0x164 … +0x17f` (`0x14f8dd6b8`, `0x14f8dd6c6`, size
`0x89482434 ^ 0x89482428 = 0x1c = 28`).

| field | site | code |
|---|---|---|
| `+0x164` | `0x141eba893` | `CVTSI2SS` ×`[settings+0xb0]` → `CVTTSS2SI` → `DIV R14D` (a budget / divisor) |
| `+0x168` | `0x141eb98d9` | `CVTSI2SS` ×`[settings+0xb0]` → `CVTTSS2SI` → compared with a count (`CMP EDX,EBP`) |
| `+0x16c` | `0x141de3bdc` | exponent of `powf`, base 2.0 (`0x14550da48`) → a mip/LOD bias |
| `+0x170` | `0x141da64d5` | `MOV EDX,[+0x170]`; if `[RCX+0x1d8] != 0` use `0x270f`; store to `[RCX+0x1a8]` |
| `+0x17c` | `0x141da6da9` | `CMP dword [+0x17c],0` / `JZ` — a boolean gate on the prop path |
| `+0x174` | `0x141de7580`, `0x141de77da`, `0x141de7c1e`, `0x141de897c` | four separate byte comparisons |

`+0xb0` is `TerrainCacheSizeFactor` from the ViewDistance record (§4.2), so the two byte budgets are
**scaled by the ViewDistance tier's cache factor** — two data reads (the XML field and the `MULSS`)
agree. `+0x174` at t2 is four independent bytes (1,1,1,1) and `+0x178` two bytes (1,1): byte gates,
which is why the four comparisons test them individually; no define string is pushed at those sites
(the "BUMP_ENABLED / CAVITY_MAP" reading is unproven, §C11, §O10). `+0x170` = 2/3/5 (a count) and
`+0x17c` = 0/1/2 (a three-state selector) are **named by shape**. Earlier direct readers of the slot
`+0x58`: `0x141d13488`, `0x141e78f42`, `0x141e790f6`, `0x141e792aa`, `0x141e889d2`, `0x141e88b86`,
`0x141eb00a2`, `0x141eb0256` (readers PROVEN, effect not decoded).

### 3.7 Option 10 — Object, `+0x74`, max 4

Body `0x14f8da980` (thunk `0x141c35a80`), reads `+0x74` at `0x14f8da98b`.

| field | t0 | t1 | t2 | t3 | t4 | written at |
|---|---|---|---|---|---|---|
| `+0x80` u32 | 2 | 1 | 0 | 0 | 0 | `0x14f8daa4b`, `0x14f8daa1d`, `0x14f8da99f` |
| `+0x88` u32 | 50 | 60 | 70 | 85 | 100 | `0x14f8daa51`, `0x14f8daa2e`, `0x14f8daa00`, `0x14f8da9e3`, `0x14f8da9b3` |
| `+0x8c` float | 3.0 | 2.5 | 1.8 | 1.4 | 1.0 | `0x14f8daa5b`, `0x14f8daa34`, `0x14f8daa06`, `0x14f8da9e9`, `0x14f8da9bd` |

Change flag `0x800` from the two qwords `+0x80`/`+0x88` (`0x14f8daa65`–`0x14f8daa80`). The ctor writes
`+0x84 = 0xffffffff` (`0x141c34dcd`); `+0x84` is written by the render-thread drain (`0x141c465be`), by
`0x141c40f13` and reset in `CReleaseEngine_EndFrame` (§4.7), not by this helper. Slot gate:
`0x141c9dc5e CMP dword ptr [RAX + 0x74],0x2` (consumer not decoded).

`+0x80` is a **LOD-level floor**:

```
141cc204d  MOV EAX,dword ptr [R8+0x80]
141cc2054  CMP R9D,EAX
141cc2057  CMOVGE EAX,R9D              ; level = max(level, settings+0x80)
141e7eecd  MOVSXD R8,dword ptr [RAX+0x80]
141e7ef03  JNS 0x141e7eed6             ; walk levels downward, stop at +0x80  (also 0x141e92add)
```

0 = full detail (tiers 2-4), 2 = two levels coarser (tier 0). `+0x88`/`+0x8c` are two factors of one
integer (`0x141da0fde … 0x141da107a`, prop path, same family as the cull at `0x141da6d90`):

```
141da0fe5  MOV EAX,[RBX+0x78]          ; ViewDistance tier
141da0ff0  MOVSS XMM1,[0x14550da48]    ; 2.0
141da0ff8  CALL 0x1443fe4c0            ; powf(tier, 2.0)
141da1001  MULSS XMM9,[0x14550d5cc]    ; * 0.15
141da100a  ADDSS XMM9,[0x14550d868]    ; + 1.0
141da1013  MOV EAX,[RBX+0x88]          ; Object percent
141da1022  MULSS XMM8,[0x14550d4bc]    ; * 0.01
141da102b  ADDSS XMM8,[0x14550d700]    ; + 0.5
141da103c  MOVSS XMM0,[RBX+0x8c]
141da1044  CALL 0x1443fe4c0            ; powf(f, 2.0)
141da1051  DIVSS XMM1,XMM0             ; 1 / f²
141da1055  MULSS XMM1,[0x14550d694]    ; * 0.4
141da105d  ADDSS XMM1,[0x14550d868]    ; + 1.0
141da1065  MOVAPS XMM0,XMM9
141da1069  MULSS XMM0,[0x14550df98]    ; * 10240.0
141da1071  MULSS XMM0,XMM8
141da1076  MULSS XMM0,XMM1
141da107a  CVTTSS2SI RCX,XMM0          ; truncated to an integer
141da107f  MULSS XMM9,[0x14550df50]    ; * 2048.0 (second term, ViewDistance only)
```

`value = trunc( 10240 · (1 + 0.15·vdTier²) · (0.5 + 0.01·pct) · (1 + 0.4 / f²) )` — mixes the
**ViewDistance** tier with the Object factors. At ViewDistance tier 0: Object t0 → 10 695, t4 → 21 504.
An integer (count/bucket); its use after `0x141da107a` is **not traced** (`141da10a7 MOV dword
[RBP-0x5d],0x60` and following not decoded). Other consumers: `+0x88` as `R9D` to `0x141efffd0`
(`0x141efd7bf`), `+0x8c` × a per-instance value at `0x141e954f4`. **Object writes none of the
ViewDistance record** (`+0x98/+0xb8/+0xbc`, §C17).

### 3.8 Option 11 — ViewDistance, `+0x78`, max 4

Body `0x14f8db090` (thunk `0x141c35b60`): copies element `tier` of the 0x58-byte `<QualityLevelN>`
array at `+0x198` into `+0x90 … +0xe7`; if `tier >= count` nothing is copied. Full listing and call
sites in §4.3–§4.4; change bit `0x2000` (`0x14f8db182`). Consumers of the record: `+0x98`/`+0xbc`/`+0xb8`
in the prop cull (`0x141e50380`, `0x141da6d90`, §6.3), `+0xb0` scales Terrain's budgets (`0x141eba893`),
the LOD ladder `+0xc0…+0xe0`; the slot itself is read at `0x141da0fe5` (Object formula, §3.7).

### 3.9 The options the applier handles inline

| option | index | slot | derived field | value | evidence |
|---|---|---:|---|---|---|
| Texture | 4 | `+0x5c` | `+0x180` texture start level | t0→2, t1→1, t2→0 (`2 − tier`) | `0x141c359eb`, `0x141c359df`, `0x141c359d3`; flag `0x40` at `0x141c359fd` |
| PostEffects | 8 | `+0x6c` | `+0x184 … +0x189`, six bytes | all `= (tier != 0)` | `0x141c35a04` (`CMP [RBX+0x6c],0`), stores `0x141c35a1e`–`0x141c35a3c`; flag `0x200` at `0x141c35a54` |
| Anti-Aliasing | 5 | `+0x60` | — (copy + flag) | | flag `0x80`; `0x141c4264d`, `0x141e98933` |
| SMAA | 6 | `+0x64` | — | | no flag; consumer NOT FOUND (§O7) |
| Shader | 7 | `+0x68` | — | | flag `0x100`; `0x141e9867a` |
| VSYNC | 9 | `+0x70` | — | | flag `0x400`; `0x141c42670` |
| FSRUpscaling | 12 | `+0x7c` | — | | flag `0x8000`; `0x141e854b0` |

#### 3.9.1 Texture → which `_N.dds` is loaded

```
141c359bc  MOV EDX,dword ptr [RBX + 0x5c]        ; the Texture tier (0..2)
141c359bf  MOV EAX,dword ptr [RBX + 0x180]       ; old value, for the change test
141c359c5  TEST EDX,EDX / JZ 141c359eb           ; tier 0 -> [RBX+0x180] = 2
141c359c9  SUB EDX,0x1 / JZ 141c359df            ; tier 1 -> [RBX+0x180] = 1
141c359ce  CMP EDX,0x1 / JNZ 141c359f5           ; tier 2 -> [RBX+0x180] = 0
141c359f5  CMP dword ptr [RBX+0x180],EAX
141c359fd  OR  dword ptr [RBX+0x1b0],0x40        ; setting changed
```

`start = 2 − tier`: **High → `_0`, Medium → `_1`, Low → `_2`**. It selects a file of the material's
`_0 … _4` ladder; it does **not** resample. Level → file, `FUN_141ec1830` (`0x141ec1810`):

```c
uVar9 = *(uint *)(DAT_1462bc5e8 + 0x180);          // CEngineSettings, the start level above
while (-1 < (int)uVar9) {
    cVar8 = uVar9 < 5 ? *(char *)(param_2 + 0x38 + uVar9) : 0;   // the asset's per-level "exists" byte
    if (cVar8 != 0) {
        FUN_141ec11f0(out, path, uVar9);           // builds "<stem>_<level>.dds"
        break;
    }
    uVar9 = uVar9 - 1;                             // one level finer
}
```

`FUN_141ec11f0` strips the extension and formats `%ls_%u.dds` (`0x14520d238`). `FUN_141ec1750` runs the
same loop from `param_1+0x48`, a field of the texture manager (`DAT_1462bc750`): `FUN_141ebc2b0` writes
`*(manager+0x48) = *(settings+0x180)` (consumer `0x141ebc2df`), so both routes start at the same level.
`FUN_141ec1830` is taken only when `manager+0x50 != 0`, the texture has flag 1 and not flag 2 (`+0xbc`,
or `+0x9c` in `FUN_141ec0ee0`) and `settings+0x180 <= 1`; both loops require `*(DAT_1462d7748+0xd0) & 1`
— those bits are **UNKNOWN**. The walk goes only **down** to `_0`; `_3`/`_4` are never chosen by this
setting (reachable only through the per-asset start level). The texture-manager residency
(`+0x50`/`+0xbc` gates, `TextureMemoryBudget`'s `(3 − level) << 29` floor) also follows the tier.

| tier | `settings+0x180` | file opened | `m_beach_01_diff` | `d_grass_08_diff` |
|---|---:|---|---:|---:|
| High (2) | 0 | `_0` | 1024² | 2048² |
| Medium (1) | 1 | `_1` (else `_0`) | 512² | 1024² |
| Low (0) | 2 | `_2` (else `_1`, `_0`) | 256² | 512² |

#### 3.9.2 PostEffects — a six-byte feature bundle

```
141d9edb0  MOV RDX,qword ptr [0x1462bc5e8]
141d9edb9  TEST dword ptr [RDX + 0x1b0],0x200
141d9edc5  MOV dword ptr [RCX + 0xf8],EAX        ; 0
141d9edcb  CMP byte ptr [RDX + 0x184],AL
141d9edd1  JNZ 0x141d9edde
141d9edd3  MOV EAX,0x2
141d9edd8  MOV dword ptr [RCX + 0xf8],EAX
141d9edde  CMP byte ptr [RDX + 0x186],0x0
141d9ede7  OR  EAX,0x8
```

Each of the six bytes becomes a bit of a post-effect flag word at `[RCX+0xf8]`; tier 0 → clear, tier 1 →
at least `0x2 | 0x8`. Which effect each byte names is not established. The **filmic** switch is a
separate byte, not the tier (2026-11-07, CONFIRMED):

| claim | address | proving line |
|---|---|---|
| filmic predicate | `posteffect_aa_bloom.fx:452` (MSAA `:367`) | `if (cFilmicToneMapEnabled != 0.0 && cLightingDisplayMode == 0) FilmicToneMapping(...)` |
| `cFilmicToneMapEnabled` from `0x1462bc6e8+0x141` → `cbPerFrame+0x270` | `0x141e685a7`–`0x141e685b4` | `mov rcx,[0x1462bc6e8]`; `cmp byte [rcx+0x141],0`; `movss [rdi+0x270],xmm8` |
| non-filmic: `cExposure` × then `ToneMappingLite` | `posteffect_aa_bloom.fx:470`–`:477` | shipped source |
| stencil-gated darkening | `posteffect_aa_bloom.fx:458` (MSAA `:374`) | `if ((stencil & CIRCLE_INTERSECTION_AREA_REF) == 0) color.rgb *= cDarkeningFactor;` |
| stencil bit `0x20`, written only by build-grid geometry | `defines.fxh:77`; `misc.fx:1145-1147`; `borderline.fx:564-566` | `#define CIRCLE_INTERSECTION_AREA_REF 0x20`; `StencilRef = …` |
| `cDarkeningFactor = 1.0` with no build grid | `0x141ee6030` | `fVar22 = DAT_14550d868 (1.0)`; `mov [param_1+0xd4],fVar22` |
| tier `+0x6c` selecting the filmic branch | — | **NOT FOUND**: 145 `[0x1462bc5e8]` loads, 72-byte window, no `[reg+0x6c]` read |

Primary for the post chain: `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`.

#### 3.9.3 Anti-Aliasing — scene MSAA by define

```
141e98a02  MOV ESI,dword ptr [RAX + 0x60]
141e98a0c  TEST ESI,ESI / JZ                    ; 0 = off
141e98a14..141e98a1c                            ; bound by the device mode-array length /0x30
141e98a3b  LEA RDX,[0x14520b8a0]                ; "MSAA_ENABLED" = 1
141e98a68  LEA RCX,[RSI + RSI*0x2]              ; RSI = AA index
141e98a6c  ADD RCX,RCX                          ; RCX = index * 6
141e98a6f  MOV RAX,qword ptr [RBX + 0x40]       ; device mode-array base
141e98a73  MOV EBX,dword ptr [RAX + RCX*0x8 + 0x20]   ; *(base + index*0x30 + 0x20) = sample count
141e98a77  LEA RDX,[0x14520b890]                ; "AA_SAMPLES"
```

The sample count is the dword at `+0x20` of the index'th 0x30-byte mode record (a load, not
`modes[index]+0x20`, §C10). Applier: `0x141c4264d TEST byte [RDX+0x1b0],0x80` → `0x141c4265d MOV
EDX,[RDX+0x60]` → `0x141c42663 CALL qword ptr [RAX+0xd8]` on `[0x1462bc5e0]` (identity UNKNOWN, §O2).
The back buffer is **not affected**: `0x141d46248 MOV R14D,0x1` / `0x141d4624e MOV qword ptr
[RBX+0x220],R14` writes `SampleDesc = {1, 0}` into the 0x30-byte `DXGI_SWAP_CHAIN_DESC1` at
`device+0x210` (Flags `+0x23c` = `0x2`, `0x141d4627e`); `Reset` re-runs it. The ascending order of the
mode list (`gfx+0x40`) is INFERRED.

#### 3.9.4 Shader — `SHADER_QUALITY` define

`0x141e98723 MOV EBX,dword ptr [RAX + 0x68]` (`RAX = [0x1462bc5e8]`) in `BuildShaderDefines`;
`0x141e98726 LEA RDX,[0x14520be90]` = `"SHADER_QUALITY"`, `0x141e98737 MOV R8D,EBX`, `0x141e98741 CALL
0x141e997c0` (`_itoa_s(v, buf, 0x32, 10)`), `0x141e9874b CALL 0x14004f180` (emit). Its effect is what
the shipped `.fx` reads from `SHADER_QUALITY`.

#### 3.9.5 Upscaling / FSR 1.0 (`+0x7c`, max 5)

| claim | address | proving line |
|---|---|---|
| enum `0..5`; `>5` falls through to off | `0x141ee3207` | `mov ecx,[rax+0x7c]`; `cmp ecx,5`; `ja 0x141ee3246`; jump table `0x141ee3250` |
| enum → factor `1.0, 1.3, 1.5, 1.7, 2.0, 1.0` | `0x141ee3222`–`0x141ee3246` | `movss` from `0x14550d8c8` (1.3), `0x14550d908` (1.5), `0x14550d970` (1.7), `0x14550da48` (2.0), `0x14550d868` (1.0) |
| render scale = `ceil(backbuffer / factor)` | `0x141c41115` / `0x141c41176` | jump tables `0x141c412b8`/`0x141c412d0`; `cvtsi2ss`/`divss`/`call 0x14499c1dc` (ceilf)/`cvttss2si` |
| `cUpscaleFactor` at `cbPerFrame+0x1a4` | `0x141e683a9` | `call 0x141ee3200`; `movss [rdi+0x1a4],xmm0` |
| `cUpscaleMipBias = (1 − 2^(factor−1)) · renderer[0x328]` at `+0x1a8` | `0x141e683b4`–`0x141e683dd` | `movss xmm6,[0x14550da48]`; `call 0x141ee3200`; `subss`; `call 0x1443fe4c0` (powf); `mulss xmm1,[rbx+0x328]`; `movss [rdi+0x1a8],xmm1` |
| multiplier `renderer+0x328` | — | **NOT FOUND** (no writer located) |
| upscale pass = **CAS**, creates `CPostCAS_ResultTex`, gated on FSR > 0 | `0x141e84a13` | `mov edi,[rax+0x7c]`; `test edi,edi`; `jle 0x141e84a2f`; `lea r8,[0x14520e878]`; `call 0x141ee3c60` |
| read sites | `0x141c41115`, `0x141e84a13`, `0x141ee3207`, `0x141ee62eb`, `0x141ee63f9` | as above |
| sharpness | — | **NOT FOUND** (no `cUpscaleSharpness`/`cCASSharpness` string) |
| change-bit consumer | `0x141e854b0` | `TEST dword [RAX+0x1b0],0x8000`, then calls through `[RAX+0x28]`, `[RAX+0x30]`, `[RAX+0x38]` with `CMP EDI,0x1a` / `CMP EDI,0x28` — not resolved (§O5) |

The load-time remap of the ini value is in §5.3 (and contested, §C12/§O3). `FUN_141c40ce0` switches on
`[R14+0x7c]` through `0x1c412b8` (§4.7).

#### 3.9.6 V-Sync

`0x141c42670 TEST dword [RDX+0x1b0],0x400` → `0x141c42683 CMP dword [RDX+0x70],EBX(0)` / `0x141c42686
SETNZ DL` → `0x141c4268c CALL qword ptr [RAX+0xe0]`. Consumed by `0x141d45422 MOV RAX,[0x1462bc5e8]` /
`0x141d45429 MOV EDX,dword ptr [RAX+0x70]` / `0x141d4542c CALL R9` =
`IDXGISwapChain::Present(SyncInterval = settings+0x70, PresentFlags = 0)`; clamp index 9 → 0 or 1. The
value is not in `default.xml`/`extended.xml` (§5.4); it comes from the user's `engine.ini` (§5.5).

### 3.10 Adjust Gamma → `cGammaAdjust`

Storage chain (2026-11-07, CONFIRMED):

| claim | address | proving line |
|---|---|---|
| `Gamma` is a `property<float>`; accessor thunks | `0x1417dc170` | `0x1417dcd0a LEA rdx,[0x14515fba0]` (SetGamma); `0x1417dcd3b LEA rdx,[0x14515fb90]` (GetGamma); `0x1417dcd61 LEA rdx,[0x14513c590]` |
| config schema `Gamma`, type tag 3, getter `0x1417f2030`, setter `0x1417f2510` | `0x141231cb9` | `LEA rdx,[0x1450ff618]`; `mov byte [rsp+0x748],3`; `LEA rax,[0x1417f2030]` / `[0x1417f2510]` |
| `SetGamma` stores **text** under `"Gamma"` in `0x1462bc4e8` | `0x1417f2510` | `0x1417f256f LEA rdx,[0x145197058]`; `0x1417f25a8 CALL 0x140053190` (float→text); `0x1417f25c4 mov rdi,[0x1462bc4e8]`; `0x1417f260c CALL 0x140fec6c0` |
| `GetGamma` (`0x1417e2a30` → `FUN_1417f2030`) parses with `strtod` | `0x1417f2030` | `0x1417f209c LEA rdx,[0x145197058]`; `0x1417f22a3 CALL 0x1443f4e84` |
| apply posts queue opcode **`0x12`** (`RENDERENGINE_SET_GAMMA`, entry `0x12` of `0x1451f0d10`) with a 4-byte float; fallback writes the device field | `0x1400e87dd`–`0x1400e8811` | `mov edx,0x12`; `mov edx,4` + `call [rax+0x38]`; `call [rax+0x40]`; `mov rax,[0x1462bc5e0]` / `movss [rax+0x34],xmm0` |
| render-thread handler writes the same field | `0x141c46880` | jump table `0x141c53648[0x12]`; `mov rax,[0x1462bc5e0]`; `mov dword [rax+0x34],ecx` |
| not a swapchain/`SetGammaRamp` call | — | no DXGI import in either path; `constants.fxh:144`; `functions.fxh:123` `GammaAdjust(x)=AbsPow(x,cGammaAdjust)`; `posteffect_aa_bloom.fx:500` |
| clamp range | — | **NOT FOUND**: no `minss`/`maxss`/`comiss` in `SetGamma` or the apply block; the only bound is `g ≠ 0` |

So `device+0x34` **is** the menu Gamma (this settles the 2026-11-08 hypothesis). The `engine.ini`
`Window.Gamma` key (`+0xfc`, default 1.0f) is §5.2.

Formula, `PackPerFrameConstants` `0x141e678a0` (`ghproj_anim` clone):

```
141e6835a  JNZ 0x141e68376                 ; [RSI+0x388] != 0 skips the division
141e68363  MOVSS XMM0,[RAX+0x34]           ; RAX = [0x1462bc5e0], the device object
141e68368  SUBSS XMM0,XMM15                ; - 1.0
141e6836d  ADDSS XMM0,XMM9                 ; + 2.2
141e68372  DIVSS XMM1,XMM0                 ; XMM1 starts at 1.0 (decompiled: auVar42 = 0x3f800000)
141e68376  MOVSS [RDI+0x19c],XMM1
141e68388  MULSS XMM1,XMM9                 ; the [RSI+0x388] == 0 path: * 2.2
141e6838f  MOVAPS XMM1,XMM15               ; the other path: 1.0
```

**CONFIRMED (instructions; settled at instruction level by `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`
§2.4 and its §C rows 9–12):** `inv = 1/(g − 1 + 2.2)` → `cInvGammaAdjusted` (`+0x19c`), `cGammaAdjust =
inv·2.2 = 2.2/((g − 1) + 2.2)` (`+0x1a0`, store `141e68393`); both 1 when the RT override
`[RSI+0x388]` is set. At `g = 1` both paths give 1.0, matching the live read
(`docs/anno1800/audit/LIVE-READ-2026-11-06.md`). Applied as `pow(|x|, cGammaAdjust)` at the end of
`psBloomCombineAA`, after tone map and dither. The older `cGammaAdjust = 1/g` summary is superseded
(§C8). Still OPEN (§O4): the slider range, and which branch the final post pass runs at a non-default
in-game gamma (needs a live read); the viewer keeps `cGammaAdjust = 1` until then.

### 3.11 When the game changes resolution

```
WM_SIZE / SetWindowPos   (changes the window's client rect only)
  └─ rd3d::CDevice3D::Reset 0x141cd0f40      copies the client rect into the device
       141cd0f78  MOV EAX,[RDX+0x64]   ; window client width
       141cd0f7b  MOV [RCX+0x18],EAX   ; device Width
       141cd0f7e  MOV EAX,[RDX+0x68]
       141cd0f81  MOV [RCX+0x1c],EAX   ; device Height
  └─ rd3d::CDevice3D12::Reset 0x141d44ef0    (vtable +0x20)
       141d44f1a  CALL 0x141cd0f40
       141d44f36  CALL [RAX+0x30]                ; release the descriptor/allocator object at device+0x80
       141d44f3f  CALL [RAX+0x90]                ; 0x141d45b10: release the 2 frame buffers at device+0x2a8
       141d44f48  CALL 0x141d461d0               ; SetupSwapChain (full re-create)
       141d45241  CALL [RAX+0x68]                ; ResizeBuffers(2, w, h, fmt, 0)
       141d45392  CALL [RAX+0x88]                ; 0x141d45900 CreateFrameBuffers
  └─ rd3d::CDevice3D12::SetupSwapChain 0x141d461d0
       141d4621c  MOV EAX,[RBX+0x18] / 141d4621f MOV [RBX+0x210],EAX   ; desc.Width  = device width
       141d46225  MOV EAX,[RBX+0x1c] / 141d46228 MOV [RBX+0x214],EAX   ; desc.Height = device height
       141d46248  MOV R14D,1 / 141d4624e MOV qword [RBX+0x220],R14      ; SampleDesc = {1,0}
```

The trigger is **not** `WM_SIZE`: `Reset` has no direct call site (only its vtable slot); `BeginFrame` →
`TestDevice` → `FUN_141c40b60` (`141c40c41 CALL qword ptr [RAX+0x20]`) after `IsCurrent()` (vtable
`+0x18`) answers 3, so a resize can be one frame late (`ENGINE-WINDOW.md` §12, §19.1). Recomputed: device
width/height, swap chain, `ResizeBuffers`, the two frame buffers, size-dependent targets; `SampleDesc{1,0}`
and `BufferCount = 2` re-emitted as constants. Engine resolution source: `engine.ini`
`Window.ScreenXSize/ScreenYSize` (§5.2).

**No quality row changes with it, at any preset including Ultra (CONFIRMED by enumeration):** generic
disp32 scan for `0x1462bc5e8` = **145 sites** image-wide; inside the device module
`0x141d40000…0x141d47000` **one**, `0x141d45425` (the `Present` read `141d45429 MOV EDX,[RAX+0x70]`);
inside `Reset` `0x141d44ef0…0x141d453d0` **none**; inside `SetupSwapChain` `0x141d461d0…0x141d46700`
**none**. A resize never looks at `+0x4c…+0x7c` or `+0x104…+0x1a0`.

| value | dependence on the back buffer |
|---|---|
| Water `+0xf0` (0.5/0.5/1.0) | planar reflection targets = `back buffer × +0xf0` — the only tier value that scales |
| MinimumObjectSizeInPixels | **not** resolution-dependent: the test multiplies by the constant `540.0` (§6.3) |
| Terrain `+0x164`/`+0x168` | byte budgets × `TerrainCacheSizeFactor` (`+0xb0`), not resolution |
| Shadow `+0x108` | fixed edges 2048…5120 |
| Texture `+0x180` | a mip level index |

### 3.12 Decoded constants (XOR sites of the six helpers)

Read from the image, decoded by script (width and key from the instruction); "raw" = bytes in file order.

| helper | site | const addr | width | raw | key | decoded | field |
|---|---|---|---:|---|---|---|---|
| Object | `14f8da9d8` | `0x1526a9f0c` | 4 | `ffffffff` | `0xffffffaa` | **85** | `+0x88` t3 |
| Object | `14f8da9f5` | `0x1526a9f10` | 4 | `480facff` | `0xffac0f0e` | **70** | `+0x88` t2 |
| Object | `14f8daa12` | `0x1526a9f14` | 4 | `2849c1d3` | `0xd3c14929` | **1** | `+0x80` t1 |
| Object | `14f8daa23` | `0x1526a9f18` | 4 | `1041574d` | `0x4d57412c` | **60** | `+0x88` t1 |
| Object | `14f8daa40` | `0x1526a9f1c` | 4 | `89df4931` | `0x3149df8b` | **2** | `+0x80` t0 |
| ViewDistance | `14f8db0b9` | `0x1526a9f20` | 8 | `cf4909cb4d29fb4c` | `0x62708ba57127c26c` | `0x2e8ba2e8ba2e8ba3` = ⌈2⁶⁸/88⌉ | /0x58 magic |
| Lighting | `14f8db9a9` | `0x1526a9f28` | 2 | `8b3c` | `0x3d8a` | **0x0101** | `+0x194` t3 |
| Lighting | `14f8db9c1` | `0x1526a9f2a` | 2 | `2448` | `0x4825` | **0x0001** | `+0x194` t2 |
| Lighting | `14f8db9df` | `0x1526a9f2c` | 4 | `89342448` | `0x4824348f` | **6** | `+0x154` t1 |
| Lighting | `14f8db9f1` | `0x1526a9f30` | 4 | `c7c1ffff` | `0xffffc1c5` | **2** | `+0x158` t1 |
| Lighting | `14f8dba03` | `0x1526a9f34` | 4 | `ff0048c1` | `0xc14800fd` | **2** | `+0x15c` t1 |
| Lighting | `14f8dba32` | `0x1526a9f38` | 2 | `e120` | `0x20e1` | **0** | `+0x194` t0/t1 |
| Lighting | `14f8dba85` | `0x1526a9f3a` | 4 | `beffffff` | `0xffffbfbe` | **0x4000** | flag mask |
| Water | `14f8dc283` | `0x1526a9f3e` | 4 | `ff4831f1` | `0xb0b148ff` | **16.0f** (`0x41800000`) | `+0x100` |
| Water | `14f8dc2d7` | `0x1526a9f42` | 4 | `5e44888e` | `0x8e8844de` | **128** | `+0xfc` t2 |
| Water | `14f8dc2ea` | `0x1526a9f46` | 2 | `0a03` | `0x030b` | **1** | `+0xec` t1 |
| Water | `14f8dc306` | `0x1526a9f48` | 4 | `00004921` | `0x21490040` | **64** | `+0xfc` t1 |
| Water | `14f8dc319` | `0x1526a9f4c` | 2 | `ca49` | `0x49ca` | **0** | `+0xec` t0 |
| Water | `14f8dc32b` | `0x1526a9f4e` | 2 | `c1c2` | `0xc2c1` | **0** | `+0xf4` t0 |
| Water | `14f8dc351` | `0x1526a9f50` | 4 | `2a88865b` | `0x6486882a` | **0.5f** (`0x3f000000`) | `+0xf0` t0/t1 |
| Shadow | `14f8dcd17` | `0x1526a9f54` | 2 | `0300` | `0x0002` | **1** | `+0x104` |
| Shadow | `14f8dcd2d` | `0x1526a9f56` | 4 | `0049c1ca` | `0xcac14900` | **0** | `+0x114` |
| Shadow | `14f8dcd7d` | `0x1526a9f5a` | 4 | `0a48c7c1` | `0xc1c7480c` | **6** | `+0x110` t≥2 |
| Shadow | `14f8dcd9d` | `0x1526a9f5e` | 4 | `d90fa2c3` | `0xc3a21bd9` | **5120** | `+0x108` t4 |
| Shadow | `14f8dcdc8` | `0x1526a9f62` | 4 | `4801f149` | `0x49f11148` | **4096** | `+0x108` t3 |
| Shadow | `14f8dcdda` | `0x1526a9f66` | 4 | `c1ca1888` | `0x8818dac1` | **4096** | `+0x10c` t3 |
| Shadow | `14f8dcdfb` | `0x1526a9f6a` | 4 | `91d2f15d` | `0x5df1de91` | **3072** | `+0x10c` t2 |
| Shadow | `14f8dce17` | `0x1526a9f6e` | 4 | `3c57488d` | `0x8d48573f` | **3** | `+0x120` t2 |
| Shadow | `14f8dce2b` | `0x1526a9f72` | 4 | `bec847fe` | `0xfe47c2be` | **2560** | `+0x108` t1 |
| Shadow | `14f8dce49` | `0x1526a9f76` | 4 | `65488d8f` | `0x8f8d4065` | **2048** | `+0x108` t0 |
| Shadow | `14f8dce76` | `0x1526a9f7a` | 4 | `36bc019a` | `0x9a01bc30` | **6** | `+0x110` t<2 |
| Shadow | `14f8dce8b` | `0x1526a9f7e` | 4 | `4881e915` | `0x15e98168` | **32** | compare size |
| Terrain | `14f8dd59a` | `0x1526a9f82` | 4 | `0fa2c35f` | `0x5343a20f` | **209 715 200** | `+0x164` t2 |
| Terrain | `14f8dd5c9` | `0x1526a9f86` | 4 | `8899150f` | `0x0e149889` | **0x01010101** | `+0x174` t2 |
| Terrain | `14f8dd5db` | `0x1526a9f8a` | 2 | `a2c3` | `0xc2a3` | **0x0101** | `+0x178` t2 |
| Terrain | `14f8dd600` | `0x1526a9f8c` | 4 | `415649c7` | `0xcd495641` | **167 772 160** | `+0x164` t1 |
| Terrain | `14f8dd611` | `0x1526a9f90` | 4 | `c6870fa2` | `0xa34f87c6` | **20 971 520** | `+0x168` t1 |
| Terrain | `14f8dd630` | `0x1526a9f94` | 4 | `c34e8d34` | `0x348d4ec0` | **3** | `+0x170` t1 |
| Terrain | `14f8dd645` | `0x1526a9f98` | 4 | `36498d8e` | `0x8e8d4836` | **256** | `+0x174` t1 |
| Terrain | `14f8dd657` | `0x1526a9f9c` | 2 | `a9f6` | `0xf6a8` | **1** | `+0x178` t1 |
| Terrain | `14f8dd66a` | `0x1526a9f9e` | 4 | `5d3c4c8b` | `0x8b4c3c5c` | **1** | `+0x17c` t1 |
| Terrain | `14f8dd6a9` | `0x1526a9fa2` | 4 | `34244889` | `0x89482428` | **28** | compare size |

Plain immediates (no key): Object `+0x8c` 3.0/2.5/1.8/1.4/1.0 (`0x40400000`, `0x40200000`,
`0x3fe66666`, `0x3fb33333`, `0x3f800000`); Water `+0xf8` 0/1536/2048, `+0xfc` 32; Shadow `+0x11c`
0.25f; Terrain `+0x164` 78 643 200, `+0x168` 15 728 640 / 26 214 400, `+0x16c` 0/−0.15/−0.3, `+0x170`
2/5, `+0x17c` 0/2. In the 2026-11-12 `const` read the Terrain raw words are quoted big-endian
(`0xc7495641`, `0x5fc3a20f`, …, §3.6); both readings decode to the same values.

### 3.13 Tier rows by evidence level (summary)

| row | applier field block | consumer of the derived values | § |
|---|---|---|---|
| Water | `+0xec…+0x103` | patch grid, planar reflection, SSR gate | §3.3 |
| Lighting | `+0xe8`, `+0x124…+0x163`, `+0x194` | SSAO params + three defines | §3.4 |
| Shadow | `+0x104…+0x123` | rebuild `0x141e9ea00`; field readers NOT FOUND | §3.5 |
| Terrain | `+0x164…+0x17f` | budgets, LOD bias, gates | §3.6 |
| Texture | `+0x180` | `_N.dds` start level | §3.9.1 (the 2026-11-07 "Texture `+0x5c` NOT FOUND" is superseded, §C7) |
| Object | `+0x80…+0x8f` | LOD floor, object integer | §3.7 |
| ViewDistance | `+0x90…+0xe7` | cull, budgets, LOD ladder | §3.8, §4 |
| PostEffects | `+0x184…+0x189` | flag word `[+0xf8]` | §3.9.2 |
| AA / Shader / VSYNC / FSR | slot only | defines / `Present` / CAS | §3.9 |
| SMAA | slot only | NOT FOUND | §O7 |

## 4. `CEngineSettings` fields and the tier copy into `+0x90`

### 4.1 Constructor: the thirteen slots and the record defaults

`CEngineSettingsCtor` `0x141c34cd0` (`.pdata` 1081 B; `RET` at `0x141c35108`; Ghidra name from the
engine's own log string) publishes the singleton at `0x141c34fa2` (`mov [rip+0x468763f],rdi` →
`0x1462bc5e8`; `MOV [0x1462bc5e8],RDI`) and writes:

```
0x141c34d71  mov dword ptr [rdi+0x4c], 0x7fffffff
0x141c34d78  mov dword ptr [rdi+0x50], 0x7fffffff
…            (0x54,0x58,0x5c,0x60,0x64,0x68,0x6c,0x70,0x74,0x78 until:)
0x141c34dbe  mov dword [rdi+0x78],0x7fffffff     ; ViewDistance tier index = INT_MAX
0x141c34dc5  mov qword ptr [rdi+0x7c], 0x7fffffff
```

`0x7fffffff` is the "not set" sentinel (also the NaN bit pattern, which is why the same constant fills
the float slots `+0x48…+0x8c`). Twelve dword stores plus the qword at `+0x7c` (encoding `48 C7 47 7C FF
FF FF 7F`: `0x7fffffff` at `+0x7c`, `0` at `+0x80`) = the thirteen option slots. `0x141c34deb LEA
RCX,[RDI+0x90]` / `0x141c34df2 CALL 0x141c720f0` writes the record defaults (`FUN_141c720f0`;
`+0x12` in 8-byte units = `+0x90`):

```
0x141c720f0  +0x00 0x44480000 800.0f      +0x04 0x491c4000 640000.0f
0x141c720f9  +0x08 0x44480000 800.0f      +0x0c 0x491c4000 640000.0f
0x141c72100  +0x10 0x43480000 200.0f      +0x14 0x471c4000 40000.0f
0x141c72107  +0x18 0x44480000 800.0f      +0x1c 0x491c4000 640000.0f
0x141c7210e  +0x20 0x3fb33333 1.4f        +0x24 0x3f800000 1.0f
0x141c7211c  +0x28 0x41800000 16.0f       +0x2c 0x3c23d70a 0.01f
0x141c7212a  +0x30 20.0f  +0x34 60.0f  +0x38 140.0f  +0x3c 200.0f  +0x40 400.0f
0x141c72146  +0x44 400.0f +0x48 3600.0f +0x4c 19600.0f +0x50 40000.0f +0x54 160000.0f
```

(`+0x30…+0x57` = `LODDistances`, ten floats — five linear + five squared — in the ctor; the reader
fills `LOD%d` at `0x141c72283`.) The pairs are already consistent (800/640000, 200/40000, 20/400 …).
Then the `<QualityLevelN>` vector at `+0x198` (begin/end/cap = 0: `0x141c34f90 LEA R9,[RDI+0x198]`,
`0x141c34f97`, `0x141c34f9a`, `0x141c34f9e`) is resized to 5 (`0x141c34f35 MOV R8D,0x5`; size 0 ≤ 5 at
`0x141c34fd7` → insert `0x141cfd7d0` / reallocate `0x141cf6390`; `/0x58` magic `0x141c34fb6 MOV
RBX,0x2e8ba2e8ba2e8ba3`), the vtable `0x1451f1968` is installed (`0x141c34d60 LEA RAX,[0x1451f1968];
MOV [RDI],RAX`), the Object and ViewDistance helpers run (`0x141c35027 CALL 0x141c35a80`, `0x141c3502c
CALL 0x141c35b60` — a no-op, §4.4) and the change flags are cleared (`0x141c350ec MOV dword
[RDI+0x1b0],EBP`). Other ctor fields: `+0x84 = 0xffffffff` (`0x141c34dcd`), shadow edges 1536
(`0x141c34e4a`, `0x141c34e54`). Everything else in the ctor is unrelated (file system, text, audio rows).

### 4.2 The `QualityLevelN` record (`+0x90`, 0x58 bytes)

`FUN_141c72190` (768 B) is the only reader of the `<QualityLevelN>` element names in the whole 411 MB
image (each name occurs once, all in this function); it writes a `float*` record:

```c
FUN_140090960(param_2, "ViewDistance",               param_1 + 0);    // +0x90
FUN_140090960(param_2, "ObjectViewDistance",         param_1 + 2);    // +0x98
FUN_140090960(param_2, "ClusterStartDistance",       param_1 + 4);    // +0xa0
FUN_140090960(param_2, "ClusterViewDistance",        param_1 + 6);    // +0xa8
FUN_140090960(param_2, "TerrainCacheSizeFactor",     param_1 + 8);    // +0xb0
FUN_140090960(param_2, "DClusterCacheSizeFactor",    param_1 + 9);    // +0xb4
FUN_140090960(param_2, "MinimumObjectSizeInPixels",  param_1 + 10);   // +0xb8
FUN_140090960(param_2, "PropFadeDistanceMultiplier", param_1 + 0xb);  // +0xbc
FUN_14008c250(param_2, "LODDistances", 0) → param_1 + 0xc;            // +0xc0..+0xd0
```

| record | `CEngineSettings` | XML key | lea site → string |
|---|---|---|---|
| `+0x00` | `+0x90` | `ViewDistance` | `0x141c721b8 lea rdx→0x14515fe80`, `0x141c721c2 call 0x140090960` |
| `+0x08` | `+0x98` | `ObjectViewDistance` | `0x141c721cb lea rdx→0x1451e9028` (`r8 = obj+8`, `0x141c721c7`) |
| `+0x10` | `+0xa0` | `ClusterStartDistance` | `0x141c721de lea rdx→0x1451e9058` |
| `+0x18` | `+0xa8` | `ClusterViewDistance` | `0x141c721f4 lea rdx→0x1451e9040` (`r8 = rbx = obj+0x18`) |
| `+0x20` | `+0xb0` | `TerrainCacheSizeFactor` | `0x141c72207 lea rdx→0x1451e9088` |
| `+0x24` | `+0xb4` | `DClusterCacheSizeFactor` | `0x141c7221a lea rdx→0x1451e9070` |
| `+0x28` | `+0xb8` | `MinimumObjectSizeInPixels` | `0x141c7222d lea rdx→0x1451e90c0` |
| `+0x2c` | `+0xbc` | `PropFadeDistanceMultiplier` | `0x141c72240 lea rdx→0x1451e90a0` |
| `+0x30…` | `+0xc0…+0xe0` | `LODDistances/LOD%d` | `0x141c72252 lea rdx→0x1451e90e8` (enter), `0x141c7226b lea r14,[r15+0x30]`, `0x141c72283 lea rdx→0x1451e90dc` `"LOD%d"` |

The odd slots `+0x04/+0x0c/+0x14/+0x1c` (squares, §4.1) are not XML keys. Slot 10 = `+0xb8` is the
independently known minimum-object-size field, which pins the base. These nine are the **complete** set
("the nine fields" = eight scalars + the LOD array). The caller loop and file selection are §5.4.

**Read-vs-write flag `+0x91`, squares recomputed on every load (CONFIRMED; the earlier "stale-square
quirk" is retracted, §C2).** In `FUN_140090960`: `+0x91 == 0` → the element *name* is written
(`FUN_14008b120`) and the float formatted as text (`FUN_14008bb90` → `FUN_140050d00`) = serialisation;
`+0x91 != 0` → the matched node's text is `strtod`-parsed (`FUN_1443f3c8c`) into `*param_3` =
deserialisation (`0x141c722a1 cmp byte ptr [rdi+0x91],0`). Loading is a read, so the squaring block
`0x141c723e2`–`0x141c72469` runs on every load for all five tiers (loop `0x141c35339`, call
`0x141c35416`): squared and linear slots are always consistent, and the viewer squaring the parsed
values itself matches the engine. The rd3d/island path never touches `DAT_1462bc5e8` — it reads its own
block at `CTerrainIsland+0xa4`; all 144 singleton references were enumerated and none writes the squared
slots outside `FUN_141c72190`.

### 4.3 The copy function `0x14f8db090` — CONFIRMED

Exe for this section: `C:\Users\vadim\Desktop\anno-editor-trunk\tools\Anno1800.exe` (430,808,600 B),
project `ghproj_tier` (imported without analysis; listings by `fn_inspect.py --entry`, which recovers and
disassembles from a real entry inside one transient transaction), 2026-11-13. Boundary from
`python -I tools\annore\pe_unwind.py …\Anno1800.exe 0x14f8db090`:

```
.pdata  begin=0xf8db090  end=0xf8db195  size=0x105  unwind=0x19a2d050
        unwind version=1 flags=0x0 prolog=0x9 codes=2
```

`0x14f8db195` is the byte after `RET`; the prologue (`40 53` / `48 81 EC 80 00 00 00` = 9 bytes)
matches `prolog=0x9`; no `CALL` except `memcmp`, no other entry inside.

```
14f8db090  40 53                     PUSH RBX
14f8db092  48 81 EC 80 00 00 00      SUB RSP,0x80
14f8db099  4C 63 51 78               MOVSXD R10,dword [RCX+0x78]      ; tier index (signed)
14f8db09d  4C 8D 89 90 00 00 00      LEA R9,[RCX+0x90]                ; dst = &record
14f8db0a4  4C 8B 81 98 01 00 00      MOV R8,[RCX+0x198]               ; vector begin
14f8db0ab  48 89 CB                  MOV RBX,RCX                      ; RBX = settings
14f8db0ae  41 0F 10 01               MOVUPS XMM0,[R9]                 ; snapshot of the OLD record
14f8db0b2  48 8B 89 A0 01 00 00      MOV RCX,[RCX+0x1a0]              ; vector end
14f8db0b9  48 8B 05 60 EE DC 02      MOV RAX,[0x1526a9f20]            ; 0x4cfb294dcb0949cf
14f8db0c0  48 BA 6C C2 27 71 A5 8B 70 62   MOV RDX,0x62708ba57127c26c
14f8db0ca  48 31 D0                  XOR RAX,RDX                      ; = 0x2e8ba2e8ba2e8ba3
14f8db0cd  41 0F 10 49 10            MOVUPS XMM1,[R9+0x10]
14f8db0d2  4C 29 C1                  SUB RCX,R8
14f8db0d5  0F 29 44 24 20            MOVAPS [RSP+0x20],XMM0           ; save old +0x00..+0x0f
14f8db0da  41 0F 10 41 20            MOVUPS XMM0,[R9+0x20]
14f8db0df  48 F7 E9                  IMUL RCX                         ; RDX:RAX = magic * length
14f8db0e2  0F 29 4C 24 30            MOVAPS [RSP+0x30],XMM1
14f8db0e7  41 0F 10 49 30            MOVUPS XMM1,[R9+0x30]
14f8db0ec  0F 29 44 24 40            MOVAPS [RSP+0x40],XMM0
14f8db0f1  41 0F 10 41 40            MOVUPS XMM0,[R9+0x40]
14f8db0f6  23 0D 90 FD 3D 09         AND ECX,dword [0x158cbae8c]      ; dead (RCX never read again)
14f8db0fc  48 C1 FA 04               SAR RDX,0x4
14f8db100  48 89 D0                  MOV RAX,RDX
14f8db103  0F 29 4C 24 50            MOVAPS [RSP+0x50],XMM1
14f8db108  F2 41 0F 10 49 50         MOVSD XMM1,[R9+0x50]
14f8db10e  48 C1 E8 3F               SHR RAX,0x3f                     ; sign fixup
14f8db112  48 01 C2                  ADD RDX,RAX                      ; count = len/0x58, toward zero
14f8db115  0F 29 44 24 60            MOVAPS [RSP+0x60],XMM0
14f8db11a  F2 0F 11 4C 24 70         MOVSD [RSP+0x70],XMM1            ; old +0x50..+0x57 saved
14f8db120  49 39 D2                  CMP R10,RDX                      ; unsigned compare
14f8db123  73 46                     JNC 0x14f8db16b                  ; tier >= count -> skip
14f8db125  49 6B C2 58               IMUL RAX,R10,0x58
14f8db129  42 0F 10 04 00            MOVUPS XMM0,[RAX+R8]
14f8db12e  41 0F 11 01               MOVUPS [R9],XMM0
14f8db132  42 0F 10 4C 00 10         MOVUPS XMM1,[RAX+R8+0x10]
14f8db138  41 0F 11 49 10            MOVUPS [R9+0x10],XMM1
14f8db13d  42 0F 10 44 00 20         MOVUPS XMM0,[RAX+R8+0x20]
14f8db143  41 0F 11 41 20            MOVUPS [R9+0x20],XMM0
14f8db148  42 0F 10 4C 00 30         MOVUPS XMM1,[RAX+R8+0x30]
14f8db14e  41 0F 11 49 30            MOVUPS [R9+0x30],XMM1
14f8db153  42 0F 10 44 00 40         MOVUPS XMM0,[RAX+R8+0x40]
14f8db159  41 0F 11 41 40            MOVUPS [R9+0x40],XMM0
14f8db15e  F2 42 0F 10 4C 00 50      MOVSD XMM1,[RAX+R8+0x50]
14f8db165  F2 41 0F 11 49 50         MOVSD [R9+0x50],XMM1
14f8db16b  41 B8 58 00 00 00         MOV R8D,0x58
14f8db171  48 8D 54 24 20            LEA RDX,[RSP+0x20]               ; old record
14f8db176  4C 89 C9                  MOV RCX,R9                      ; new record
14f8db179  E8 82 DB AF F4            CALL 0x1443d8d00                ; memcmp(new, old, 0x58)
14f8db17e  85 C0                     TEST EAX,EAX
14f8db180  74 0A                     JZ 0x14f8db18c
14f8db182  81 8B B0 01 00 00 00 20 00 00   OR dword [RBX+0x1b0],0x2000  ; "record changed"
14f8db18c  48 81 C4 80 00 00 00      ADD RSP,0x80
14f8db193  5B                        POP RBX
14f8db194  C3                        RET
```

* **Contract:** `RCX` = the `CEngineSettings` singleton `*(0x1462bc5e8)` at all three call sites; no
  stack arguments.
* **Element size 0x58:** `0x14f8db125 IMUL RAX,R10,0x58`; `0x1526a9f20` holds `0x4cfb294dcb0949cf`
  (`ghidra.ps1 hex 1526a9f20 32`: bytes `cf 49 09 cb 4d 29 fb 4c`); `0x4cfb294dcb0949cf XOR
  0x62708ba57127c26c = 0x2e8ba2e8ba2e8ba3` = `3353953467947191203` = `ceil(2^68 / 88)` (88 = 0x58),
  computed. `SAR RDX,0x4` after a 64×64→128 `IMUL` puts the binary point at 68 bits; `SHR RAX,0x3f` /
  `ADD RDX,RAX` rounds toward zero. The same constant at `0x141c34fb6` (ctor) and `0x141c3534d` (tier
  parser): three uses agree. `0x14f8db0f6 AND ECX,…` is dead (RCX overwritten at `0x14f8db176`) —
  obfuscation noise.
* **What is written:** `LEA R9,[RCX+0x90]` + five `MOVUPS [R9+{0,0x10,0x20,0x30,0x40}]` (0x50 B) +
  `MOVSD [R9+0x50]` (8 B) = **`+0x90 … +0xe7`**, the whole record; the only other store is the `OR`.
  So `+0x90` is **not an independent tier**: it is a snapshot of element `[+0x78]` of the `+0x198` array,
  refreshed on every apply. The live `+0xbc = 20` / `+0xc0..+0xd0 = 30/60/100/200/1000` sit inside the
  copied range.
* **Bound:** unsigned `JNC` — `tier >= count` (or negative) copies nothing; the previous record stays.
* **Compare:** `0x1443d8d00` is `memcmp` (`.pdata 0x43d8d00..0x43d8dc7`; tail returns −1/0/1 via `SBB
  EAX,EAX / SBB EAX,-0x1`, `0x1443d8dc1`/`0x1443d8dc6`), called with the post-copy record, the stack
  snapshot, `R8D = 0x58`; on difference bit `0x2000` (§3.2).

### 4.4 The three call sites of the thunk `0x141c35b60`

`ghidra.ps1 refs 141c35b60` → exactly three `call rel32`; the thunk has no `.pdata` entry (RVA
`0x1c35b60`), it is `0x141c35b60  E9 2B 55 CA 0D   JMP 0x14f8db090` (`0x141c35b65 + 0x0dca552b =
0x14f8db090`).

| site | function | effect |
|---|---|---|
| `0x141c3599a` | `CGraphicsSettings_ApplyAndClamp` | **the runtime path** — copies |
| `0x141c351f7` | `FUN_141c35170` (settings re-read at engine create) | copies |
| `0x141c3502c` | `CEngineSettingsCtor` | **no-op** |

Runtime path:

```
141c3577f  48 8B 1D 62 6E 68 04   MOV RBX,[0x1462bc5e8]      ; RBX = CEngineSettings singleton
   ... clamps 13 option ints ([RDI+0xc]..[RDI+0x3c]) and copies them into +0x4c..+0x7c ...
141c35982  8B 47 38               MOV EAX,[RDI+0x38]         ; ViewDistance option slot
141c35985  89 4B 70               MOV [RBX+0x70],ECX         ; VSYNC
141c35988  48 8B CB               MOV RCX,RBX                ; arg = settings
141c3598b  44 89 4B 74            MOV [RBX+0x74],R9D
141c3598f  89 43 78               MOV [RBX+0x78],EAX         ; <-- tier index lands here
141c35992  89 53 7C               MOV [RBX+0x7c],EDX         ; FSR slot
141c35995  E8 E6 00 00 00         CALL 0x141c35a80           ; helper 1
141c3599a  E8 C1 01 00 00         CALL 0x141c35b60           ; helper 2 = THE COPY
141c3599f  48 8B CB               MOV RCX,RBX
141c359a2                             CALL 0x141c35c60           ; Lighting
```

`+0x78` is written just before the call; the clamp `0x141c358dc` (`CMP dword [RDI+0x38],EDX` with
`EDX=4` from `0x141c35835`, `CMOVLE`, `MOV [RDI+0x38],EDX`, `0x141c358dc`–`0x141c358e3`) bounds it to
≤ 4 while the array holds 5 — **on this path the `JNC` never fires.**

Ctor (no-op, CONFIRMED): `+0x78 = 0x7fffffff` at `0x141c34dbe` with no store to `[RDI+0x78]` before the
call (the nearby qword `0x141c34dc5` covers `+0x7c…+0x83`); count = 5; `0x7fffffff` vs `5` unsigned →
skip; `memcmp` may set `0x2000`, cleared at `0x141c350ec`. After construction `+0x90` holds the
`FUN_141c720f0` defaults (`+0xbc = 0.01f`, `+0xc0…+0xd0 = 20/60/140/200/400`), not shipped values.

`FUN_141c35170` (entry `0x141c35170`, `RET` `0x141c352de`):

```
141c3517d  48 8B 3D 64 74 68 04   MOV RDI,[0x1462bc5e8]      ; RDI = settings (not a parameter)
      ... two std::string (0x14004e7f0), 0x14007ae70 ...
141c351e1  E8 AA 32 34 00         CALL 0x141f78490           ; RCX=[0x1462da2d8], R8=settings
141c351e6  48 85 C0               TEST RAX,RAX
141c351e9  0F 84 D0 00 00 00      JZ 0x141c352bf             ; nothing found -> return 0
141c351ef  48 8B CF               MOV RCX,RDI
141c351f2  E8 89 08 00 00         CALL 0x141c35a80
141c351f7  E8 64 09 00 00         CALL 0x141c35b60           ; the copy
      ... then the same inline Texture/PostEffects derivation as the applier ...
```

Callers of `0x141c35170`: `0x141c3f858` in `CRenderEngine_Create`, `0x141c43ac2` in `FUN_141c43a10`.

### 4.5 Where the `+0x198` array gets its content

* `0x141c352e0` (630 B) walks up to 5 tiers at `[R13+0x198]`, stride `0x58` (`0x141c3534d`,
  `0x141c354b8 ADD R14,0x58`), calls `FUN_141c72190` with `RCX = &tiers[i]` (`0x141c35413`), writing the
  array in place (**ADOPTED**, the parser listing is §5.4).
* `0x141c352e0` has exactly one reference outside `.pdata`: `0x141c35651 call rel32` in `FUN_141c35560`
  (CONFIRMED, `refs 141c352e0` → 1 code ref + 1 `.pdata` hit).
* `FUN_141c35560` is the settings vtable slot `+0x30` (`refs 141c35560` → `0x1451f1998`, "qword pointer +
  qword slot in .xtext"; base `0x1451f1968`); `FUN_141c356d0` calls it at `0x141c3572e CALL qword ptr
  [RAX+0x30]`. Its body (`0x141c35560..0x141c356cc RET`): `MOV RDI,RCX` (`0x141c3557a`), a document cursor
  (`0x14008f460`, `0x140090500`), `0x141c3564e MOV RCX,RDI` / `0x141c35651 CALL 0x141c352e0`. It writes
  neither `+0x90` nor `+0x198` (its `0x90` displacements are stack slots `0x141c35617 MOV
  RCX,[RBP+0x90]`, `0x141c35627 MOV [RBP-0x20],RAX` — a false positive for offset-only scans), which is
  why an earlier exclusion pass found nothing.

### 4.6 Verified caller graph — CONFIRMED at every arrow

```
CRenderEngine_Create  0x141c3f9f7  E8 04 2C 00 00
                      0x141c3fa0b  E8 F0 2B 00 00
FUN_1400e8640         0x1400e87ae  E8 4D 9E B5 01
FUN_141c356d0         0x141c35749  E8 B2 CE 00 00   (CEngineSettings setter; this->vtable[0x30]
                                   at 0x141c3572e loads the document into the +0x198 array first)
ProcessRenderMessage  0x141c46521  E8 DA C0 FF FF
        |  (all five are `call rel32` to 0x141c42600)
        v
FUN_141c42600   0x141c4260a..0x141c4263b  copies 0x40 bytes of the option set from RDX
        | 0x141c4263f  E8 2C 31 FF FF        CALL 0x141c35770
        v
CGraphicsSettings_ApplyAndClamp 0x141c35770
        | 0x141c3599a  E8 C1 01 00 00        CALL 0x141c35b60
        v
thunk 0x141c35b60  E9 2B 55 CA 0D -> 0x14f8db090
        |  writes the 0x58-byte record into CEngineSettings+0x90
        v
   OR dword [settings+0x1b0],0x2000   (record changed)
```

`0x141c42600` is a pure pass-through (`MOVUPS XMM0,[RDX] … MOVAPS [RAX-0x38],XMM1`, then the call);
afterwards it tests `+0x1b0` bit `0x80` (`0x141c4264d`) → render-engine slot `[RAX+0xd8]`
(`0x141c42663`), bit `0x400` (`0x141c42670`) → slot `[RAX+0xe0]` (`0x141c4268c`) — how the AA/VSYNC
change reaches the device. `FUN_141c356d0` re-applies the live block at `settings+0x40`
(`FUN_141c42600(uRam_1462d7748, param_1 + 0x40, 0xfffffffd)`; its call at `0x141c3574a`); the
settings-manager ctor `0x141c3f7b0` calls `0x141c34cd0`… and `0x141c42600` at `0x141c3f9f8`/`0x141c3fa0c`;
the render-side caller sits in the 55,876-byte `0x141c46150` (`0x141c46522`). The applier has **exactly
one direct caller**, `0x141c4263f` (`refs 141c35770` → one `call rel32` + two `.pdata`/unwind `handler`
hits at `0x145affac0`/`0x145affad0`).

**`ghidra.ps1 callers` is unreliable here (CONFIRMED):** `callers 141c35770` printed six; decoding each:

```
141c46521  E8 DA C0 FF FF   CALL -> 0x141c42600   (not 0x141c35770)
141c3f9f7  E8 04 2C 00 00   CALL -> 0x141c42600
141c3fa0b  E8 F0 2B 00 00   CALL -> 0x141c42600
1400e87ae  E8 4D 9E B5 01   CALL -> 0x141c42600
141c35749  E8 B2 CE 00 00   CALL -> 0x141c42600
```

Use `refs` and decode the bytes before recording a call edge.

### 4.7 Scans and cross-checks

| check | result |
|---|---|
| live values (parent session, read-only) `+0xbc = 20`, `+0xc0..+0xd0 = 30/60/100/200/1000` vs ctor `0.01`, `20/60/140/200/400` | three of five ladder entries differ, so the record was overwritten after construction; the copy is the only such writer found — **INFERRED** (no `Anno1800.exe` running when written) |
| stride `0x58` | three sites, CONFIRMED (§4.3) |
| `ENGINE-SETTINGS-APPLY.md` §8 reading of `0x14f8db090` | matched instruction for instruction (`14f8db120`/`14f8db125`/`14f8db165`) — **ADOPTED**, confirmed independently |
| its `14f8db0b9 … ; 0x2e8ba2e8ba2e8ba3` comment | memory holds `0x4cfb294dcb0949cf`; the magic is post-XOR (§C15) |
| guard "if `tier >= count` nothing is copied" | correct; the compare is unsigned (negative also skips) |
| the two `+0x84` writers | `FUN_141c40ce0` (tail `0x141c41248 JMP 0x141db83c0`, body ends `INT3 0x141c412b4`): `0x141c40f02 MOV ECX,[RDI+0x3f8]`, `0x141c40f0c MOV RAX,[0x1462bc5e8]`, `0x141c40f13 MOV [RAX+0x84],ECX`; touches no `+0x80`/`+0x90…+0xe7`/`+0x198` (reads the singleton at `0x141c4110e`, switches on `[R14+0x7c]` via `0x1c412b8` = FSR) — CONFIRMED negative. `CReleaseEngine_EndFrame` `0x141c412f0`: `0x141c41a0d MOV dword [RAX+0x84],0xffffffff` (override reset); its `+0x90` hit `0x141c41502 MOV RBX,[RAX+0x90]` has `RAX = [0x1462bc820]` (`0x141c414fb`), a different object passed to `0x141db83c0` — CONFIRMED negative |
| settings vtable `0x1451f1800..0x1451f1998` | not searched; the parts that matter are proven in §4.5 |
| `cooccur.py` hits `0x14a21b560`, `0x14b7f3503`, `0x14edd4bc6` | not examined; the scan is provably blind here: it matches `(modrm & 0xC7) == 0x80` (mod=10 **with** rm=000 → RAX/R8 bases only); the copy uses RCX (`4C 8D 89 90 00 00 00` ModRM `0x89`; `4C 8B 81 98 01 00 00` ModRM `0x81`; `0x89 & 0xC7 = 0x81`, `0x81 & 0xC7 = 0x81` ≠ `0x80`). Correct predicate: `(modrm & 0xC0) == 0x80 and (modrm & 0x07) != 4` (shared tool, not changed) |
| other writers of `+0x90…+0xe7` | only along the call graph (ctor defaults + this copy); no `MOV [reg+0x90]` byte sweep run — "only writer after construction" is INFERRED; the parent's enumeration of the 113 functions referencing `0x1462bc5e8` found no other writer (inherited) |
| consumer of `0x2000` | not scanned in this session (§O12) |

### 4.8 Practical consequence for the viewer (INFERRED for runtime state, CONFIRMED for the code paths)

```
settings  = *(void**)0x1462bc5e8                      ; CEngineSettings
i         = *(int*)(settings + 0x78)                  ; ViewDistance option, clamped to 0..4
begin     = *(uint64*)(settings + 0x198)
end       = *(uint64*)(settings + 0x1a0)
count     = (int)(end - begin) / 0x58                 ; toward zero
record    = (i < count) ? begin + 0x58*(uint64)i      ; the shipped <QualityLevelN> record
                        : settings + 0x90             ; else the stale snapshot (engine behaviour)
```

`settings + 0x90` is the *last applied* snapshot, correct only if an apply ran since the array was
written. `fn_inspect` (not `disasm`) is mandatory for `ghproj_tier`: it has 0 instructions on import, so
a mid-function `disasm` decodes from a made-up boundary.

## 5. Defaults: `engine.ini` keys → code defaults, and the shipped `enginesettings` XML

Scope (2026-11-08): `Anno1800.exe` from the installed game (`C:\Program Files (x86)\Steam\steamapps\common\Anno
1800\Bin\Win64\Anno1800.exe`, image base `0x140000000`) and the shipped
`data/config/engine/enginesettings/{default,extended}.xml` from the same install's `maindata`, every
value read from those two artifacts. Machine-readable: `engine/engine-settings-defaults.tsv` (linked;
its `es.` rows are the XML keys). The ini object → renderer mapping is out of scope here and stays as
`docs/anno1800/archive/testings/RD3D-CONFIG-KEYS.md` §0.2 describes it, partially bridged by §4.6 (§C20).

### 5.1 The `engine.ini` reader and why "absent" means "the constructor default runs"

`FUN_140a6f7a0` (3009 B) is straight-line, `0x140a6f7a0`–`0x140a70566` (`ret`; `FUN_140a70580` starts
next). Shape:

```
call 0x1400c3940(doc, "SectionName")   ; enter section, returns 0 when absent
  lea r8, [rdi + OFF]                  ; rdi = this = CEngineSettings
  lea rdx, [rip + X]                   ; X -> the key string
  mov rcx, rbx                         ; rbx = the document
  call 0x1400c<...>                    ; the typed accessor
```

Every `lea r8,[rdi+OFF]` paired with the next `lea rdx,[rip+X]` (X resolved at `next_instruction +
disp` as NUL-terminated ASCII): 44 pairs + 7 hand-parsed keys = **51 keys** in 8 sections — `0x1450ff3a8`
`"FileSystem"`, `0x1450fb430` `"RenderEngine"` (`0x140a6f830 lea rdx,"RenderEngine"`), `0x1450ff67c`
`"Window"`, `0x1450ff830` `"Gameplay - default values"`, `0x1450ff7f8` `"Sound"`, `0x145053030` `"UI"`,
`0x1450ff778` `"Capture"`, `0x1450ff9b8` `"Debugging"`. Called from the ini loader `0x140a6e1a0` —
vtable slot 3 of the object (`vtable 0x1450fb458`: `0x140a6d7f0`, `0x140a6e4d0`, `0x140a70930`,
`0x140a6de00`) — right after the parse (`0x140a6e181 call 0x1400c34f0`), and from the from-string loader
(slot 1, `0x140a6e4d0`, 2355 B) at `0x140a6e65b`; `0x140a6de00` (1733 B) is the other entry.
`"engine.ini"` wide literal `0x145050450` (10 chars, used at `0x140a718e3`).

The accessors are direction-polymorphic on `doc+0x18` (write/read flag). In the read direction they
call `0x1400ad8e0` ("key exists?") and jump to the epilogue on 0 **without writing the output**:

* bool `0x1400c4110`: `0x1400c414c je 0x1400c41f5` (epilogue);
* u32 `0x1400c3ae0`: `0x1400c3b1c je 0x1400c3b76` (epilogue; `0x1400c3b71` `call 0x1400c5ff0` … `ret`);
* section `0x1400c3940`: `0x1400c3963 je 0x1400c39a0; xor al,al` → the key block is skipped
  (`0x140a6f7d4 test al,al; je ...`).

So an absent key/section keeps the store of the constructor `FUN_140a6d1a0` (`0x140a6d1a0`–`0x140a6d7d7`).
Not "absent": the bool reader writes the type test result (`0x1400c415d cmp word ptr [rax+0xe],0xa; sete
al; mov byte ptr [rsi],al`) — a present non-bool stores `false`; the u32 reader takes the node's first
dword without a type test (`0x1400c3b2e mov ecx,dword ptr [rax]`). Save direction: the same accessors
write when `doc+0x18 == 0` (`0x1400c3b5b`–`0x1400c3b71`); which caller runs write mode is not traced (§O11).

### 5.2 The 51 keys

Reader: `B` = `0x1400c4110` bool, `U` = `0x1400c3ae0` u32, `H` = `0x1400c3da0` u32 (save helper
`0x1400c6060` vs `0x1400c5ff0`), `S` = `0x1400c3e50` narrow string, `W` = `0x1400c3fb0` wide string,
`inline` = hand-parsed. Site = the store in `0x140a6d1a0`; per-key `lea r8`/key addresses are in the TSV.

| key | +off | kind | reader | code default | default site |
|---|---:|---|---|---|---|
| `FileSystem.InitFileVersion` | 0x2d8 | int | U | 16 (`0x10`) | `0x140a6d376 mov dword [rdi+0x2d8],0x10` |
| `FileSystem.PreferLocalFiles` | 0x08 | bool | B | false | `0x140a6d380 mov byte [rdi+8],cl` (ecx zeroed at `0x140a6d227`) |
| `RenderEngine.Adapter` | 0x0c | int | U | 0 | `0x140a6d383 mov dword [rdi+0xc],ecx` |
| `RenderEngine.DeviceType` | 0x10 | string | S | `"DX11"` (4 chars, `0x14509db68`) | `0x140a6d3a0 lea rdx` + `0x140a6d3aa call 0x14004f460` |
| `RenderEngine.PreloadConfigs` | 0x30 | bool | B | true | `0x140a6d3af mov word [rdi+0x30],0x101` (low byte) |
| `RenderEngine.EnableShaderCache` | 0x31 | bool | B | true | same word (high byte) |
| `RenderEngine.DisablePublicShaderCache` | 0x32 | bool | B | true | `0x140a6d3c2 mov byte [rdi+0x32],1` |
| `RenderEngine.EnablePropLoading` | 0x33 | bool | B | true | `0x140a6d3b5 mov dword [rdi+0x33],1` (byte 0) |
| `RenderEngine.LoadRenderDocDLL` | 0x34 | bool | B | false | same dword (byte 1) |
| `RenderEngine.DisableTMMU` | 0x35 | bool | B | false | same dword (byte 2) |
| `RenderEngine.EnableAnimationPruning` | 0x36 | bool | B | false | same dword (byte 3) |
| `RenderEngine.EnableGeneratedConfigs` | 0x37 | bool | B | true | `0x140a6d3bc mov word [rdi+0x37],0x101` (low byte) |
| `RenderEngine.LightBoundToCamera` | 0x38 | bool | B | true | same word (high byte) |
| `Window.ScreenXSize` | 0xe8 | int | U | **runtime**: client-rect width | `0x140a6d3fb call GetDesktopWindow` → `0x140a6d409 call GetClientRect` → `0x140a6d417 mov [rdi+0xe8],eax` |
| `Window.ScreenYSize` | 0xec | int | U | **runtime**: client-rect height | `0x140a6d425 mov [rdi+0xec],eax` |
| `Window.RefreshRate` | 0xf0 | int | U | 0 | `0x140a6d3eb mov dword [rdi+0xf0],ebx` |
| `Window.FullscreenType` | 0xf4 | int | U | 1 | `0x140a6d3f1 mov dword [rdi+0xf4],1` |
| `Window.NoWindowFrame` | 0xf8 | bool | B | false | `0x140a6d42b mov word [rdi+0xf8],0x100` (low byte) |
| `Window.Resizeable` | 0xf9 | bool | B | true | same word (high byte) |
| `Window.Gamma` | 0xfc | float | inline | 1.0f (`0x3f800000`) | `0x140a6d434 mov dword [rdi+0xfc],0x3f800000` |
| `Gameplay.TextLanguage` | 0x100 | string | W | `"English"` | `0x140a6d452 mov rdx,[0x1452d0f60]` (=`0x1450516b8`) → `0x140a6d45c call 0x140057310` (UTF-8→UTF-16, CP 65001) |
| `Gameplay.AudioLanguage` | 0x120 | string | W | same as `TextLanguage` | `0x140a6d461 cmp r14,rsi`, wide copy `0x140a6d46a`–`0x140a6d578` |
| `Gameplay.ExtendedCameraDistance` | 0x140 | bool | B | false | `0x140a6d58f mov byte [rdi+0x140],0` |
| `Gameplay.AutoSaveInterval` | 0x144 | int | inline | 0 | `0x140a6d596 mov dword [rdi+0x144],ebx` |
| `Gameplay.DefaultStampsWritten` | 0x148 | bool | B | false | `0x140a6d59c mov byte [rdi+0x148],0` |
| `Sound.MasterVolume` / `MusicVolume` / `UIVolume` / `VoiceVolume` / `SFXVolume` | 0x14c / 0x150 / 0x154 / 0x158 / 0x15c | int | inline | 100 | `0x140a6d5a3`, `0x140a6d5ad`, `0x140a6d5b7`, `0x140a6d5c1`, `0x140a6d5cb` (`mov dword [rdi+…],0x64`) |
| `Sound.SoundAPI` | 0x160 | string | W | `"Default"` | `0x140a6d5f6 lea rdx` + `0x140a6d5fd call 0x14004e610` (r8d=7) |
| `UI.UseHighResUITextures` | 0x180 | bool | B | false | `0x140a6d602 mov word [rdi+0x180],0` (low byte) |
| `Capture.Autostart` | 0x181 | bool | B | false | same word (high byte) |
| `Capture.FixedFPS` | 0x184 | int | U | 30 (`0x1e`) | `0x140a6d60b mov dword [rdi+0x184],0x1e` |
| `Capture.Prefix` | 0x188 | string | W | `"Frame_"` | `0x140a6d636 lea rdx` + `0x140a6d63e call 0x14004e610` |
| `Capture.Format` | 0x1a8 | string | W | `"bmp"` | `0x140a6d663 lea rdx` + `0x140a6d66b call 0x14004e610` |
| `Capture.VideoCompression` | 0x1c8 | int | H | 100 | `0x140a6d66f mov dword [rdi+0x1c8],0x64` |
| `Capture.ScreenshotFormat` | 0x1d0 | string | W | `"jpg"` | `0x140a6d69a lea rdx` + `0x140a6d6a2 call 0x14004e610` |
| `Debugging.EnableFailureHighlighting` | 0x1f0 | bool | B | false | `0x140a6d6a6 mov byte [rdi+0x1f0],0` |
| `Debugging.FailureConfigFileName` | 0x1f8 | string | W | `data/graphics/effects/failure/failure_config.cfg` | `0x140a6d6ce lea rdx` (r8d=48) |
| `Debugging.FailureTextureFileName` | 0x218 | string | W | `data/graphics/effects/failure/failure_texture.png` | `0x140a6d6f5 lea rdx` (r8d=51) |
| `Debugging.EnableTestDataHighlighting` | 0x238 | bool | B | false | `0x140a6d704 mov byte [rdi+0x238],0` |
| `Debugging.TestDataTextureFileName` | 0x240 | string | W | `data/graphics/effects/failure/test_data_texture.png` | `0x140a6d728 lea rdx` (r8d=0x33) |
| `Debugging.TestDataConfigFileName` | 0x260 | string | W | `data/graphics/effects/failure/test_data_config.cfg` | `0x140a6d751 lea rdx` (r8d=0x32) |
| `Debugging.TestDataConfigColor` | 0x280 | int | H | `0xFF00FFFF` | `0x140a6d760 mov dword [rdi+0x280],0xff00ffff` |
| `Debugging.EnableFindHardcodedStringMode` | 0x284 | bool | B | false | `0x140a6d771 mov word [rdi+0x284],0` (low byte) |
| `Debugging.GetTextsFromToolOne` | 0x285 | bool | B | false | same word (high byte) |
| `Debugging.DebugInfoServerPort` | 0x288 | int | H | 1800 (`0x708`) | `0x140a6d77a mov dword [rdi+0x288],0x708` |
| `Debugging.DebugInfoServerName` | 0x290 | string | W | `"Anno 7"` | `0x140a6d79f lea rdx` (r8d=6) |
| `Debugging.PauseCallInThreadDuringLoading` | 0x2b3 | bool | B | false | `0x140a6d7ae mov dword [rdi+0x2b0],0x1000101` → byte `+0x2b3` = 0 |
| `Debugging.DisableInputWhenClientIsNotFocused` | 0x2b4 | bool | B | false | `0x140a6d7b8 mov word [rdi+0x2b4],0` |

Hand-parsed: `Window.Gamma`, the five `Sound.*Volume` keys and `Gameplay.AutoSaveInterval`
(`0x140a6fcd7`, `0x140a6fd8b`, `0x140a6fe4b`, `0x140a6ff0b`, `0x140a6ffcb`, `0x140a6fbbe`; §C21).
`InitFileVersion`: after the read the loader compares with 16 and upgrades when it differs —
`0x140a6e1a5 cmp dword ptr [rsi+0x2d8],0x10; je 0x140a6e2fb`, upgrade `0x140a6e1c4 call 0x140a6f1c0`,
re-entering slot 1 (`0x140a6e1d3 call qword [rax+8]`); the loader itself also writes `+0x2d8`.
`RenderEngine.LightBoundToCamera` is the engine side of the menu's Fix Sun Position. `+0xe5` bit 1 of
the settings selects `extended.xml` (§5.4). Window keys in use: `FullscreenType` (the engine also calls
`SetFullscreenState(TRUE,0)` only when `window->flags & 0x10002`); primary
`ANNO1800-18-CAMERA-WINDOW-INPUT.md`.

### 5.3 The preset keys: `QualitySetting`, the 13 tier keys, `FeedbackQualityLevel`, `Upscaling`

These are `RenderEngine` keys outside the 51; the only renderer ini readers found besides `FUN_140a6f7a0`
(nothing else in its eight sections).

**`RenderEngine.QualitySetting`** — `FUN_140a70370` (515 B, called `0x140a6f91e`). Stored as an index at
`+0x3c`, default **2** (`0x140a6d3c6 mov dword ptr [rdi+0x3c],2`). The ini value is a **preset name**:
the reader takes the current index, looks the name up in `0x145e64f08` (§1.5), converts to UTF-16
(`0x140a703b7 mov rdx,[rsi+rax*8]`, `0x140a703bf call 0x140057310`) and reads key `QualitySetting`
(`0x1450ffad0`) with the wide accessor `0x1400c3fb0` at `0x140a703d3`; match index stored
`0x140a704fc mov [r14+0x3c],edi`, loop `0x140a704f2 cmp edi,6`. (Behaviour on an unknown name: compare
`0x140a70436…0x140a70497` not read, §O15; `0x140a70391 mov eax,[rcx+0x3c]`.)

**The 13 tier keys** — `FUN_140a70580` (884 B), called 6× (`0x140a6f930 mov r8d, esi` / `0x140a6f939
call 0x140a70580` / `0x140a6f940 cmp esi, 6 / jb 0x140a6f930`). The preset name is the section name
(`0x140a705b0`), the 13 names come from `0x145f046a0` (§1.4), stored as **bytes** into a 13-byte array
whose pointer sits at `cfg + 0x40 + i*0x18` (`0x140a70600 mov r14, [r12+0x40]`, `0x140a7063f call
0x1400adb00` read child, `0x140a70647 mov byte ptr [r14+rsi], cl`), clamped against `0x1451e3780`
(`0x140a706c1`, `0x140a706d5 cmovae`, `0x140a706d8 mov byte ptr [rcx+rsi],al`). Load arm, decompiled
(`(char)param_2[3] != 0`; read vs write selected at `0x140a70624 cmp byte ptr [rbx+0x18],0`):

```c
  i = 0;
  do {
    lVar2 = *(longlong *)(lVar1 + 0x40);                     /* lVar1 = base + preset*0x18 */
    pcVar13 = *(char **)(i*8 + 0x145f046a0);                 /* the 13 option names        */
    ...  cVar7 = FUN_1400ad8e0(uVar3, pcVar13);              /* element exists?            */
         *(undefined1 *)(lVar2 + i) = *FUN_1400adb00(uVar3, pcVar13);
    bVar8 = *(byte *)(*(longlong *)(lVar1 + 0x40) + i);
    if ((byte)(&UNK_1451e3780)[i*4] <= bVar8) bVar8 = (&UNK_1451e3780)[i*4];
    *(byte *)(*(longlong *)(lVar1 + 0x40) + i) = bVar8;      /* clamp to max[i]            */
    i = i + 1;
  } while (i < 0xd);
```

**`FeedbackQualityLevel`** (u32, key `0x1450ffab8`, the menu's Crowds): `0x140a7070d lea rdi,
"FeedbackQualityLevel"`, `call 0x1400aec00` (find), `call 0x1400adb00` (get int), `0x140a7077b mov
[rax+r13*4+0xd0], ecx` (`mov ecx,[rax]`; `mov rax,[rbp+0x40]`) — stored per preset at `cfg + 0xd0 + i*4`,
**unclamped**; write direction `FUN_1400c5ff0(puVar4, "FeedbackQualityLevel", *(undefined4 *)(param_1 +
0xd0 + param_3*4), ...)`. It is not in the thirteen, has no `CEngineSettings` slot and no change bit; the
preset table's base is a runtime object (not the singleton), so the singleton field scan cannot see it.
Consumer **NOT FOUND** (scan: the name table as bytes, the `0x140a70580` decompile, the 13 slot writes;
not a whole-image search for the runtime object) — §O6.

**`Upscaling`** (`0x140a707df lea r14, "Upscaling"`, a separate row) remaps the FSR byte (slot 12, preset
record `+0x0c`). Two readings of the same jump table disagree (§C12, §O3):

* 2026-11-08 option-tables / 2026-11-12 audit decompile: `0x140a70865 cmp ecx,5 / ja default`, jump table
  `0x140a708dc` → stored byte 0/1/1/2/2/5 (`0x140a7087d`, `…883`, `…889`, `…88f`; table bytes
  `8f 08 a7 00 | 7d 08 a7 00 | 7d 08 a7 00 | 83 08 a7 00 | 83 08 a7 00 | 89 08 a7 00`):
  ```c
  switch (*piVar12) { case 1: case 2: *(byte*)(lVar1 + 0xc) = 1; break;
                      case 3: case 4: *(byte*)(lVar1 + 0xc) = 2; break;
                      case 5:         *(byte*)(lVar1 + 0xc) = 5; break;
                      default:        *(byte*)(lVar1 + 0xc) = 0; }
  ```
  i.e. six values → four modes (0, 1, 2, 5); `FeedbackQualityLevel` read at `0x140a70770`, written
  `0x140a707b4`.
* 2026-11-08 defaults read: `FeedbackQualityLevel` read at `0x140a707df`; when ≠ `0xff` **and** slot 12
  is still 0 (`0x140a7085f cmp byte ptr [rdi+0xc],0; jne`), 0..5 selects 1/2/5/0 via
  `0x140a7086a`–`0x140a7088f` (`mov byte ptr [rdi+0xc],N`).

So each preset is a **fourteen-key bundle** (13 bytes + `FeedbackQualityLevel`) plus the Upscaling
remap; the exe clamps them but does not contain them.

**Per-preset defaults** — `FUN_140a6ee10`, called 6× from the ini-object ctor at `0x140a6d3d6`. Preset 0
(Low) arm: slots 0..11 = `0,0,0,0,0,1,1,0,0,1,0,0`, `FeedbackQualityLevel` (`+0xd0`) = 0; preset 1
(Medium): slots 0..11 all `1`, `+0xd4` = 1. Neither writes slot 12; presets 2..5 not read (§O11). (The
`CEngineSettings` ctor seeds no preset row — only the sentinel, §4.1.)

### 5.4 The shipped `enginesettings` XML

`data/config/engine/enginesettings/default.xml` (3,863 B, SHA-256 `F20C7280…A9AE0C4`) and
`extended.xml` (3,868 B, SHA-256 `B3591EF0…C580299F`), extracted read-only from `<game>\maindata`
(`--extract <game> "data/config/engine/enginesettings/default.xml" out.xml`). Each holds one
`<ViewDistance>` block with **five** `<QualityLevel0..4>` and **thirteen** leaf keys per level (8 scalars
+ `LOD0..LOD4`) — 65 numbers (§C4). Tag vocabulary of both files: `EngineSettings`, `ViewDistance`,
`QualityLevel0`…`QualityLevel4`, the eight field names, `LODDistances`/`LOD0`…`LOD4`. **No `engine.ini`
key appears** (none of the 51, none of the tier keys, not `QualitySetting`); the only shared name is
`ViewDistance`. There is **no vsync, no resolution, no MSAA, no shader or texture setting** in it.

File choice, `CRenderEngine::Create` (`0x141c3f7b0`; the only LEA references to the paths, scanned in
every executable section for the 14 LEA opcodes):

```
141c3f81f  movzx ecx, byte ptr [rsi + 0xe5]
141c3f835  test cl, 2
141c3f838  lea rax, [rip + 0x35a5221]      ; -> 0x1451e4a60  extended.xml
141c3f83f  lea rdx, [rip + 0x35a527a]      ; -> 0x1451e4ac0  default.xml
141c3f846  cmovne rdx, rax                 ; bit 1 set -> extended, else default
```

```c
pwVar14 = L"data/config/engine/enginesettings/default.xml";
if ((bVar1 & 2) != 0) { pwVar14 = L"data/config/engine/enginesettings/extended.xml"; }
```

Reader loop `0x141c352e0` (from `FUN_141c35560`, §4.5):

```
0x141c35308  lea rdx, "EngineSettings" / call 0x14008c250        ; enter <EngineSettings>
0x141c35322  mov rdx, [0x145f046f8]                              ; L"ViewDistance" (row 11 ptr)
0x141c3532c  call 0x14008c250                                    ; enter <ViewDistance>
0x141c35339  mov r12d, 5                                         ; at most five tiers
0x141c3533f  … (0x141c35361: count = (end-begin)/0x58)
0x141c3537a  loop: 0x141c3539d lea rdx→0x1451e3a80 "QualityLevel%d", formatter 0x1400514d0, index in r8d
0x141c35390  mov r15,[r13+0x198]; add r15,r14                    ; the level's struct
0x141c35409  cmp qword ptr [rbx+0x20],0; je 0x141c3541b           ; level present?
0x141c35416  call 0x141c72190                                    ; read the nine fields (§4.2)
0x141c354b8  add r14,0x58
```

The five-tier cap is hard: a sixth `QualityLevel5` is ignored (`cmovle r12d,edx`). The LOD loop runs only
when the document has `LODDistances` (`0x141c7225c call 0x14008c250; test al,al; je 0x141c723d3`). What
the caller initialises a missing level to is not traced (§O11).

Shipped values (`default.xml`; `extended.xml` has the same shape and reaches ViewDistance 1250 at level 4
against 750; TSV rows `es.ViewDistance`, `es.LODDistances.LOD0`, …, offsets `vds+0xNN` inside the
per-level struct):

| key | L0 | L1 | L2 | L3 | L4 |
|---|---:|---:|---:|---:|---:|
| `ViewDistance` | 450 | 500 | 550 | 650 | 750 |
| `ObjectViewDistance` | 375 | 425 | 450 | 525 | 600 |
| `ClusterStartDistance` | 180 | 180 | 190 | 200 | 200 |
| `ClusterViewDistance` | 400 | 450 | 500 | 575 | 675 |
| `TerrainCacheSizeFactor` | 1.05 | 1.15 | 1.25 | 1.40 | 1.55 |
| `DClusterCacheSizeFactor` | 1.00 | 1.10 | 1.20 | 1.40 | 1.60 |
| `MinimumObjectSizeInPixels` | 12 | 12 | 10 | 8 | 6 |
| `PropFadeDistanceMultiplier` | 120 | 50 | 30 | 20 | 20 |
| `LODDistances/LOD0` | 0 | 0 | 20 | 20 | 30 |
| `LODDistances/LOD1` | 0 | 20 | 40 | 50 | 60 |
| `LODDistances/LOD2` | 40 | 40 | 70 | 90 | 100 |
| `LODDistances/LOD3` | 110 | 130 | 150 | 180 | 200 |
| `LODDistances/LOD4` | 375 | 425 | 450 | 525 | 600 |

**Two shipped copies (2026-11-08, not a contradiction):**

| archive | offset | contents |
|---|---|---|
| `data0.rda` (`packages/*` copy) | 234,927–235,779 | `QualityLevel0` = `ViewDistance 300`, `ObjectViewDistance 300`, … (all nine fields) |
| `data11.rda` | 18,188–19,120 | the cluster fields (`ClusterStartDistance 180`, `ClusterViewDistance 400`, `DClusterCacheSizeFactor 1.0`) |
| base `enginesettings/default.xml` | — | the table above (`QualityLevel0` = `ViewDistance 450`, `ObjectViewDistance 375`, `ClusterViewDistance 400`); "six of the nine" in the 2026-11-08 count |

The viewer reads the base copy, so its 375 is the shipped base value; it logs `?` for a field its
document lacks. The `ClusterViewDistance` struct gaps (`+0x1c`, `+0x04`, `+0x0c` not passed to the float
accessor) are the squared slots of §4.1 (the XML alone does not establish the struct size, §O11).

### 5.5 The live `engine.ini` (user state, not shipped)

`%USERPROFILE%\OneDrive\Documents\Anno 1800\config\engine.ini` (4,699 B, 2026-11-07;
`C:\Users\vadim\OneDrive\Documents\Anno 1800\config\engine.ini` re-read 2026-11-12):

```json
"RenderEngine": {
    "Adapter": 0,
    "DeviceType": "DX12",
    "QualitySetting": "UltraHigh",
    "EnableShaderCache": true,
    "DisablePublicShaderCache": true,
    "LoadRenderDocDLL": false,
    "LightBoundToCamera": true,
    "UltraHigh": {
        "Water": 2, "Lighting": 3, "Shadow": 4, "Terrain": 2, "Texture": 2,
        "Anti-Aliasing": 1, "SMAA": 1, "Shader": 2, "PostEffects": 1,
        "VSYNC": 1, "Object": 4, "ViewDistance": 4,
        "FSRUpscaling": 0, "FeedbackQualityLevel": 4
    }
},
"Window": {
    "ScreenXSize": 3840, "ScreenYSize": 2160, "RefreshRate": 0,
    "FullscreenType": 2, "NoWindowFrame": false, "Resizeable": true, "Gamma": 1.0
},
"Debugging": { "DebugInfoServerName": "Anno 7", ... }
```

All six preset blocks (byte-identical to the 2026-11-12 read):

| key | Low | Medium | High | VeryHigh | **UltraHigh** | Custom |
|---|---:|---:|---:|---:|---:|---:|
| Water | 0 | 1 | 2 | 2 | **2** | 1 |
| Lighting | 0 | 1 | 2 | 2 | **3** | 1 |
| Shadow | 0 | 1 | 2 | 3 | **4** | 1 |
| Terrain | 0 | 1 | 2 | 2 | **2** | 1 |
| Texture | 0 | 1 | 2 | 2 | **2** | 2 |
| Anti-Aliasing | 1 | 1 | 1 | 1 | **1** | 1 |
| SMAA | 1 | 1 | 1 | 1 | **1** | 1 |
| Shader | 0 | 1 | 2 | 2 | **2** | 2 |
| PostEffects | 0 | 1 | 1 | 1 | **1** | 1 |
| VSYNC | 1 | 1 | 1 | 1 | **1** | 1 |
| Object | 0 | 1 | 2 | 3 | **4** | 4 |
| ViewDistance | 0 | 1 | 2 | 3 | **4** | 2 |
| FSRUpscaling | 0 | 0 | 0 | 0 | **0** | 0 |
| FeedbackQualityLevel | 0 | 1 | 2 | 3 | **4** | 4 |

Trustworthy rather than transcribed: the column maxima are exactly `0x1451e3780`, and the same thirteen
values appear in the live game read (`ENGINE-ANTIALIASING.md` §live read: `[2,3,4,2,2,1,1,2,1,1,4,4,0]`),
an independent source. Consequences: `VSYNC = 1` is what `Present(settings+0x70, 0)` uses; `DeviceType =
DX12` matches the runtime log but is a user value — the code default is `"DX11"` (§C3); the five presets
plus `Custom` are user-visible here; `Anti-Aliasing = 1` with `SMAA = 1`; `DebugInfoServerName = "Anno 7"`
independently confirms the game project name.

### 5.6 What the viewer must print when the ini omits a key

Rule: **never be silent, and never invent a value** — the engine's behaviour is "default survives".

```
NOT FOUND engine.ini RenderEngine.LightBoundToCamera -> code default true (ctor 0x140a6d3bc)
```

1. the key path as the engine nests it (`<Section>.<Key>`, e.g. `Debugging.TestDataConfigColor`);
2. the code default from §5.2 in the engine's type (bool, int, float, or the exact string and case —
   `"DX11"`, `"Anno 7"`, `"Frame_"`);
3. the constructor store address;
4. `Log.NotFound("engine.ini.<Section>.<Key>", …)` for informational values (paths, capture names,
   debug-server settings), `Log.Omission("engine.ini.<Section>.<Key>", …)` when substituted into a
   rendered result (Gamma, LightBoundToCamera, window size, quality tier); `engine.ini.*` codes must be
   registered so `tools/omission_baseline.py` sees them (an uncoded `NF-OTHER` fails the gate);
5. for the XML: the level used and its file (`from enginesettings default.xml QualityLevel2`); with no
   level selected, `NOT FOUND` — no silent fall back to level 0.

`src/IslandEditor.Core/Games/EngineIni.cs` already returns `null` for absent keys and `Describe()` prints
`ini <Block>.<Key> = NOT FOUND`; items 2–3 are what it does not yet carry. `Window.ScreenXSize/YSize`
default to the desktop client rect at construction, so the line must read `NOT FOUND … (engine default =
current client rect W×H, not a constant)`. The viewer treats a wrong-type JSON value as absent, while the
engine's bool reader stores `false` (§5.1) — a deliberate difference to state where consumed.

## 6. Viewer bindings

Viewer rules; every exe column is CONFIRMED above. The viewer's render side is Claude's; this document
supplies the evidence.

### 6.1 The binding table

`CEngineSettings + 0x4c + 4*index`, `u32`; maxima `0x1451e3780` except where noted.

| idx | option | field | max | shipped control | choices | apply path | § |
|---:|---|---|---:|---|---|---|---|
| 0 | Water | `+0x4c` | 2 | Water Quality | 3 | `0x14f8dc270` | §3.3 |
| 1 | Lighting | `+0x50` | 3 | Lighting Quality | 4 | `0x14f8db900` (SSAO preset) | §3.4 |
| 2 | Shadow | `+0x54` | 4 | Shadow Quality | 5 | `0x14f8dcd00` | §3.5 |
| 3 | Terrain | `+0x58` | 2 | Terrain Quality | 3 | `0x14f8dd560` | §3.6 |
| 4 | Texture | `+0x5c` | 2 | Texture Quality | 3 | inline: `+0x180 = 2 − tier` | §3.9.1 |
| 5 | Anti-Aliasing | `+0x60` | **3**\* | Anti-Aliasing | 4 | inline slot copy | §3.9.3 |
| 6 | SMAA | `+0x64` | 1 | *(no control)* | — | inline slot copy | §O7 |
| 7 | Shader | `+0x68` | 2 | Shader Quality | 3 | inline slot copy | §3.9.4 |
| 8 | PostEffects | `+0x6c` | 1 | Post-Processing | 2 | inline: six booleans `+0x184…+0x189` | §3.9.2 |
| 9 | VSYNC | `+0x70` | 1 | Enable V-Sync | toggle | inline slot copy | §3.9.6 |
| 10 | Object | `+0x74` | 4 | Object Quality | 5 | `0x14f8da980` (LOD floor `+0x80`) | §3.7 |
| 11 | ViewDistance | `+0x78` | 4 | View Distance | 5 | `0x14f8db090` (tier record `0x58` stride) | §3.8 |
| 12 | FSRUpscaling | `+0x7c` | **5**\* | FidelityFX Super Resolution | 5 | inline slot copy | §3.9.5 |

\* AA: dynamic cap `min(3, ViewDistanceTierCount − 1)`; FSR: 5 choices but max 5 (open, §O5). The preset
row `GraphicsQuality` (§1.5) selects one 13-`u8` row; the menu has exactly its six choices.

### 6.2 Game data vs user state

| item | where it lives | viewer rule |
|---|---|---|
| option list, indices, maxima, apply fields | exe (§1, §3) | read from the exe; never invent |
| shipped menu controls and their choices | `assets.xml` `SettingsMenu` in `maindata` | read; never hardcode |
| the six preset rows (6 × 13 `u8`) | the client config document, not `maindata` | **user state**: read as configuration, label it, never present it as shipped data |
| absent preset rows | `0x7fffffff` sentinel written by `CEngineSettingsCtor` (`0x141c34cd0`) | the engine's rule: `cmovge` selects the **highest** tier; print the omission, no plausible row |

No `maindata` XML scanned so far contains preset rows; a viewer that wants a default reads the user's
config or reports `RenderOmission` and uses the unset rule.

### 6.3 The two culls the viewer applies (ViewDistance record)

Implemented in `Dx12Viewer.DrawProps`, driven by the parsed document.

**ObjectViewDistance with the type-dependent scale** — `renderer.c` 270408–270434 (`0x141da6d90`):

```
d2 = (inst.pos - cam.pos)^2

type 7 "Decal Detail"        -> D2 = d2 * 240                      (270426, DAT_14550de54)
type 2 "Grass", 3 "Pebble"   -> D2 = d2 * PropFadeDistanceMultiplier (270432, +0xbc)
every other type             -> D2 = d2                            (270431)

cull when D2 > ObjectViewDistance^2                                 (270434 -> 0x141e50380)
```

Type table `PTR_DAT_1451f17f0`: `[0] SimplePBR [1] Plant [2] Grass [3] Pebble [4] Arctic [5] Decal
[6] Terrain [7] Decal Detail [8] Impostor`; trees are `Plant` (1), **not** scaled by
`PropFadeDistanceMultiplier`.

**MinimumObjectSizeInPixels** — `renderer.c` 85370–85378 (same test at 102289):

```c
fVar19 = max(box.x, box.y, box.z);              // full extents, not half
fVar20 = sqrt(dist2);
if (((fVar19 * fVar21) / (fVar20 * DAT_14550d68c)) * DAT_14550ded8
        < *(float *)(DAT_1462bc5e8 + 0xb8))     // MinimumObjectSizeInPixels
    return 0;                                   // cull
```

| address | bytes | value | meaning |
|---|---|---|---|
| `DAT_14550d68c` | `6c 89 c9 3e` | **0.39363** | `tan(fov/2)` |
| `DAT_14550ded8` | `00 00 07 44` | **540.0** | half of 1080, a fixed reference half-height |

A second, stricter form at 116179 culls to LOD 5 when `size <= minpx`. **`540.0` is live (CONFIRMED,
2026-11-12, §C9):** five references — `141c90fbe MULSS XMM6,dword ptr [0x14550ded8]` (`FUN_141c90dc0`),
`141d147d2` (`FUN_141d14520`, result to `[RBX+0x1c]`), `0x141caa81d`, `0x141cbce18`, `0x141cbf86a`. The
earlier "zero references" came from `ghidra_session.py` `_RIP_OPS` (`8d 8b 89 3b 39 03 01 85 c7 ff 8f
63`), which has no `0x0F` two-byte opcode, so every SSE load (`F3 0F 10 / F2 0F 10 / 0F 28 …`) is
invisible to `refs` and `pe.scan_refs`. Scan used: generic disp32 over every byte of both executable
sections, `int32_le(blob[i..i+4])` vs `target − (va + i + 4)`: 5 hits for `0x14550ded8`, 5 for
`0x14550d68c`, 1 for `0x1451e3780` (`0x141c357b9`, positive control). So the engine test is
`extent·scale / (dist·tan) · 540.0 < minPixels` — not resolution-dependent. The viewer multiplies by
`viewportHeight/2` and its own `tan(FieldOfView/2)` (`PropCuller.cs:76-77,146`): the `tan` substitution is
a defensible viewer rule; the half-height is a **deviation** (at 720p it culls at 360/540 = 0.67× the
pixel size, ~1.5× more aggressively).

**Observed** (package `moderate_3rdparty06_01`, tier `UltraHigh`: `ObjectViewDistance 600`,
`PropFadeDistanceMultiplier 20`, `MinimumObjectSizeInPixels 6`):

```
cull     drew 2,619 of 3,492 instance(s); culled 873
         (frustum 564, ObjectViewDistance 0, MinimumObjectSizeInPixels 309)
```

`ObjectViewDistance` culls 0 because 600 exceeds the island at maximum zoom (the shipped value doing
nothing); the screen-size cull removes 309 sub-6-pixel instances.

**Runtime log cross-check** (`%LOCALAPPDATA%\IslandEditor\log\runs\*\events.jsonl`, every island; seen in
`01cf6b68`, `01f26b25`, `03ae58ae`, `03d37924`, `03fc7926`, `044c3c44`, `048f5c75`, `0535558f`, …):

```
cull     tier Low  objectViewDistance 375  propFade x120  minPixels 12
```

printed by `Dx12Viewer.Props.cs:DrawProps` from `EngineQualitySettings.ObjectViewDistance/
PropFadeDistanceMultiplier/MinimumObjectSizeInPixels`. It confirms the record layout (three fields
`+0x98`, `+0xbc`, `+0xb8` of the ViewDistance record, printed by name) and the base `QualityLevel0`
values (§5.4); it is **not** a check of the Object option (§C17).

**LOD ladder:** `src/IslandEditor.Viewer/Environment/EngineQualitySettings.cs` parses `LODDistances` and
applies the distance→level rule of `FUN_141e50380` (`0x141e50380`); `Terrain.cs` prints `from
enginesettings LODDistances`; when the chosen level has no mesh page it falls back to the finest page
level and prints that.

### 6.4 Per-row viewer status

| menu row | status | where the viewer does it | what is missing / reason |
|---|---|---|---|
| Graphics Quality | **Partial** | `GameQualityPreset.From` + relaunch (`RenderQualityOptions.cs:47-65`, `--quality`) | reads only `ViewDistance`, `Texture`, `Terrain`, `Anti-Aliasing`, `Shader`, `VSYNC`; Water, Lighting, Shadow, Object, PostEffects, FSR, Feedback dropped — so UltraHigh changes cull distances, texture mips, terrain budget, MSAA and v-sync and leaves lighting, water, shadows and post exactly as they were (the cause of "the menu feels like placeholders"); the log `quality engine.ini preset UltraHigh: tier 4, Texture 2, Terrain 2` is silent about the rest |
| View Distance | **Real** | `TerrainBuilder.QualityTier`, `EngineQualitySettings`, `PropCuller` | same 0x58-byte record, three cull fields + ladder; deviations: re-runs terrain LOD selection on a tier change, and reads the base `default.xml` while packaged islands ship their own copy |
| Texture Quality | **Partial** | `TextureQuality.Apply/Resolve`, `StartLevelOf`, `--texture` | `2 − tier` and the downward walk exact, for terrain material sets, the cliff normal, shipped bake DDS (`Dx12Viewer.ShippedTerrainBake.cs:519`, `TerrainMaterialColors.SlopeLayers.cs:31`); props unaffected (`PropTextureBudget`); residency modelled only as a budget estimate; with no selection stays at High (`_0`) and prints that; the per-level "exists" byte is replaced by "file is in the game index" (inferred equivalent) |
| Terrain Quality | **Partial** | `TerrainQuality.Active`, `--terrain` | models `+0x164` (× `TerrainCacheSizeFactor`, `Dx12Viewer.Terrain.cs:1168`), `+0x16c` (`TerrainNodeSelection.PixelScale(..., TerrainQuality.Active.LodBias)`), `+0x170`; not `+0x168`, `+0x174`, `+0x178`, `+0x17c`; the no-selection path forces LOD bias 0 with the tier-2 budget (neutral, so the row does nothing visible without `--terrain`) |
| Shader Quality | **Partial** | `Dx12Viewer.ActiveShaderQuality` | only shipped `.fxo` families (`Dx12Viewer.ShippedPlants.cs:131-134`: `ActiveShaderQuality = ShaderQualityOverride ?? preset.Shader ?? 2`); hand-written water/fallback terrain/post ignore it; greyed correctly |
| Anti-Aliasing | **Real** (semantics differ) | `Dx12Viewer._msaaSamples`, `ChooseMsaaSamples`, `ResolveSubresource` | scene MSAA (`R16G16B16A16_FLOAT` + `D32`, `Dx12Viewer.Frame.cs:622`, `AA_SAMPLES` at `Dx12Viewer.ShippedPlants.cs:134`); takes a sample count, not the mode index, maps `engine.ini Anti-Aliasing` to `1 << index` (`Program.Viewer.cs:64`, INFERRED ascending counts); with no active value 1x + `RenderOmission msaa` (`Dx12Viewer.cs:207-211`) |
| Resolution | **Partial** | `SetClientSize`, `OnResize` | five hard-coded sizes (`Win32Window.Menus.cs:33-40`) as a window client size; `WmSize → OnResize → ResizeBuffers + CreateRenderTargets + depth/DSV/SRV + eye-adaptation resize` (`Dx12Viewer.cs:1076-1099`) is at structural parity; never touches `ScreenXSize`, no exclusive fullscreen, no mode enumeration |
| V-Sync | **Real** | `InitialVsync`, `Present(_vsync ? 1u : 0u, …)` (`Dx12Viewer.Input.cs:146`) | reads `GameQualityPreset.Current.VSync`, prints `v sync on from engine.ini preset …, V toggles`; the one row exactly like the engine |
| Water Quality | not implemented | — | ocean only; no SSR (correct — `water_ocean.fx` never calls it), no planar `RTT_WATER_REFLECTION`, no Fresnel, no sky-cube term |
| Lighting Quality | not implemented | — | no SSAO pass, so none of the four numbers or three defines has a consumer |
| Shadow Quality | not implemented | — | one 2048² depth partition regardless of tier |
| Object Quality | not implemented | — | no LOD floor / object integer; applying `ObjectViewDistance` to props is correct for ViewDistance, wrong for Object |
| Post-Processing | not implemented | — | tone map, dither, gamma, bloom, eye adaptation, LUT run unconditionally; no filmic branch, no stencil darkening, no six-way gate |
| FidelityFX SR | not implemented | — | `cUpscaleMipBias` stays 0 — matches the game only at mode 0 (every shipped preset has 0) |
| Feedback (Crowds) | not implemented | — | reword to "stored by the engine, effect not found" |

`Window/Win32Window.Menus.cs` keeps `NotImplementedGraphics` as the list of render paths not modelled; the
option keys are the right names; the missing pieces are passes/permutations (SMAA, SSR, shader defines,
shadow partitions, texture mips, lighting graph, FSR, feedback), not the menu mapping. Three of its
reason strings are wrong (§C11): "Object Quality — per-object LOD switching follows the View Distance
tier's LODDistances; the per-tier culling is live under View Distance" (`:63-64`), "Lighting Quality — one
shipped light graph", "Shadow Quality — the consumer of `settings+0x54` is NOT FOUND" (`:56`).

Earlier viewer guidance that still holds: **Gamma** — read the float, apply the §3.10 formula at the end of
the post tail, no invented clamp (guard only `g = 0`); **FSR** — enum/factors/render scale/mip-bias exact,
CAS sharpness and `renderer+0x328` reported as omissions if used; **Posteffects** — the filmic switch is
a separate byte, the stencil darkening needs bit `0x20` from build-grid geometry; **Shadow** — do not
implement a per-tier partition count.

### 6.5 Ranked viewer fixes

1. **Water Quality — the whole ocean.** Planar `RTT_WATER_REFLECTION` at `back buffer × settings+0xf0`,
   gated on `+0xec`/`+0xed`, plus Fresnel and sky-cube (`water_ocean.fx:338-430`, `water_reflection.fx`);
   at Ultra the game's sea reflects the island, the viewer's does not.
2. **Lighting — SSAO.** Fully decoded; needs an SSAO pass; keep the tier-0 stale-value quirk.
3. **Shadow.** Drive the single map edge from `+0x108` and the count from `+0x120`, print that the
   partition layout is not modelled.
4. **Post-Processing gate.** Read `+0x184…+0x189`, build the `[+0xf8]` flag word.
5. **Object.** A per-object LOD floor bounding `PropLod.Select`.
6. **FidelityFX SR.** Keep greyed ("engine rows exist, pass not decoded").
7. **Feedback.** Keep greyed, reworded.

Cross-cutting: the preset row must not claim it applied while 7 of 13 keys are dropped (apply them or
print the seven `RenderOmission` rows); `PropCuller` should use the engine's `540.0` or print the
deviation; fix the three menu reason strings.

### 6.6 The 2026-11-07 RE work order, answered

Rules it set (still binding): every answer is an address plus the proving line, `INFERRED` marked; a row
whose effect cannot be found is `NOT FOUND` with the scan, never a plausible constant.

| item | question | answer |
|---|---|---|
| 1 Gamma | storage, application, clamp | §3.10 (range NOT FOUND, §O4) |
| 2 AntiAlias | MSAA or post AA | scene MSAA by define, §3.9.3 (the work order's `AA_SAMPLES = modes[index]+0x20` is a load, §C10) |
| 3 Shadow | partitions / map size per tier | neither changes; derived block §3.5 |
| 4 Posteffects | filmic predicate, stencil test | §3.9.2 |
| 5 Upscaling | pass, constants, enum | §3.9.5 (sharpness, `+0x328` NOT FOUND) |
| 6 Feedback | what it controls | NOT FOUND, §5.3 |
| 7 Texture/Lighting/Water/Object/Terrain/Shader | fields per tier | §3.3–§3.9 |
| 8 GraphicAdapter | device recreate? | UNKNOWN, §O13; the viewer reads `RenderEngine.Adapter` once |

Its "already proven" cross-reference (`ENGINE-ANTIALIASING.md` §AA/§SMAA/§SSR/§other/§table,
`ENGINE-SHADOW-PASS.md` rows 1-4, `ENGINE-VEGETATION.md §3.1`): AA = MSAA mode index `+0x60` set at
`0x141e98a02`; SMAA no reader; Water ≥ 2 gates SSR, ocean planar targets exist; Shader → `SHADER_QUALITY`
(`0x141e98726`); Object ≥ 2 gate `0x141c9dc5e`; ViewDistance read `0x141da0fe5`; six FSR read sites; one
`RT_SHADOW_DEPTH` 2048² atlas, depth-only; Terrain/Texture/Posteffects/Lighting no direct reader after a
settings load, carried by the bulk copies; Feedback is an `engine.ini` key outside the 13; live session
values Water 2, Lighting 3, Shadow 4, Terrain 2, Texture 2, AA 1, SMAA 1, Shader 2, PostEffects 1,
VSYNC 1, Object 4, ViewDistance 4, FSR 0. Superseded parts: the Gamma "fully open" row (§3.10), the Shadow
and Texture "no reader" rows (§C6, §C7), the `+0x384` addresses (§C5), the per-tier cull-under-Object
reading (§C17).

### 6.7 Reproduction and verification

Menu data: `SequenceCore --dump-settings "<game>"` (19 controls), `SequenceCore --dump-camera "<game>"`.

Option tables (2026-11-08; all in `%TEMP%\opencode\optscan\`, read-only):

| script | purpose |
|---|---|
| `opt_pe.py` | PE sections, `.pdata` lookup, VA↔file mapping |
| `opt_hex.py` | hex + ASCII dump of a VA range |
| `opt_dis.py` / `opt_win.py` | Capstone disassembly, rip-target annotated, function-bounded |
| `opt_ripscan.py` | 4-phase RIP-relative scan + Capstone confirmation |
| `opt_refs.py` / `opt_qrange.py` | 8-byte pointer scans (exact VAs / ranges) |
| `opt_rangescan.py` | references into a whole string pool |
| `opt_callers.py` | direct `call`/`jmp rel32` callers |
| `opt_preset_scan.py` | 0x40-byte preset-row structure scan |

```
CEngineSettings singleton        0x1462bc5e8   (stored by 0x141c34fa2)
CEngineSettings ctor             0x141c34cd0   defaults 0x7fffffff at +0x4c..+0x80
ViewDistance record ctor         0x141c720f0   9 floats + 10 LODs
ViewDistance tier reader         0x141c72190   <QualityLevelN>
ViewDistance tier loop           0x141c352e0   min(5, count), stride 0x58
quality block applier            0x141c35770 + 0x141c358fb
quality block applier caller     0x141c42600   copies 0x40-byte block
preset apply helper              0x141c356d0
preset name table                0x145e64f08   6 x wchar_t*
option name table                0x145f046a0   13 x char*
option max table                 0x1451e3780   13 x dword
option text dump                 0x141cd13c0   " %hs: %d" over +0x4c+4*i
engine.ini reader                0x140a6f7a0   [RenderEngine]
per-preset reader                0x140a70580   read+write, clamps on read
```

Defaults (2026-11-08):

```powershell
$exe = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe"
python tools\annore\re\exe_bytes.py $exe 0x140a6f7a0 --disasm 900      # 51 keys, 8 sections
python tools\annore\re\exe_bytes.py $exe 0x140a6d1a0 --disasm 1900     # constructor defaults
python tools\annore\re\exe_bytes.py $exe 0x1400c4110 --disasm 30       # bool accessor, absent path
python tools\annore\re\exe_bytes.py $exe 0x14509db68 --ascii           # "DX11"
python tools\annore\re\exe_bytes.py $exe 0x140a70370 --disasm 70       # QualitySetting / preset table
python tools\annore\re\exe_bytes.py $exe 0x140a70580 --disasm 260      # 13 tier keys + clamp
python tools\annore\re\exe_bytes.py $exe 0x141c72190 --disasm 220      # enginesettings XML reader
python tools\annore\re\exe_bytes.py "<exe>" <rip target> --ascii
tools\RdaConsole\bin\Release\net10.0\RdaConsole.exe extract "<game>" \
    "data/config/engine/enginesettings/default.xml" <dir>
```

Apply step (2026-11-08): `ghidra.ps1 clone ghproj_claude_set ghproj_apply`, then `py-query` for every
query; `verify`/`disasm`, `field_readers.py`, `bytes_at`, `ptr_strings`.

Tier copy (2026-11-13):

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_tier --game 1800 `
  py-query tools\annore\fn_inspect.py --entry --bytes 0x200 14f8db090
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_tier --game 1800 `
  py-query tools\annore\fn_inspect.py --calls 141c34cd0 141c35170 141c35770
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_tier --game 1800 refs 141c35b60
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_tier --game 1800 hex 1526a9f20 32
python -I tools\annore\pe_unwind.py C:\Users\vadim\Desktop\anno-editor-trunk\tools\Anno1800.exe 0x14f8db090
```

Settings audit (2026-11-12; re-disassembled there: `0x141c35770`, `0x141c358fb`, `0x141c42600`, the
thunks, `0x14f8dd560`, `0x140a70580`, `0x141e98a02`-`0x141e98a73`, `0x141e9871c`-`0x141e9874b`,
`0x141d461d0`-`0x141d462a0`, `0x141c90f90`-`0x141c90fc6`, `0x141d147c0`-`0x141d147da`, `0x141e4a36e`,
`0x141c9dc5e`, `0x141d9edb0`-`0x141d9ede7`, `0x141cc204d`-`0x141cc2057`, `0x141da0fe5`-`0x141da107a`,
`0x141ec29e2`, the four disp32 scans, the stores-to-globals byte scan; the Water/Lighting/Shadow/
ViewDistance write sites and `+0x1b0` consumers carried from the apply read, values re-checked against
`0x1451e3780` and the `engine.ini` columns):

```powershell
$g = "powershell -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_settings"
& $g clone ghproj_anim ghproj_settings            # private copy, no lock contention
& $g decomp 0x141c35770                            # ApplyAndClamp: clamp + header
& $g decomp --create 0x141c358fb                   # 378-byte tail: copy, 6 helpers, Texture, PostEffects
& $g decomp 0x141c42600                            # per-frame applier + AA/VSync fan-out
& $g decomp 0x14f8dd560                            # Terrain writer (+ const/XOR decode)
& $g decomp 0x140a70580                            # preset block loader (13 keys + Feedback + Upscaling)
& $g const 0x1526a9f82 0x1526a9f8c 0x1526a9f90 0x1526a9f94 0x1526a9f98 0x1526a9f9e 0x1526a9fa2
& $g disasm 0x141e98a02 0x141e98a80                # AA: MSAA_ENABLED / AA_SAMPLES
& $g disasm 0x141e98710 0x141e98760                # Shader: SHADER_QUALITY
& $g disasm 0x141d461d0 0x141d462a0                # SetupSwapChain: SampleDesc{1,0}
& $g disasm 0x141c90f90 0x141c91010                # the pixel cull using DAT_14550ded8
```

The scans: `0x14550ded8` / `0x14550d68c` / `0x1451e3780` — generic disp32 (4-byte window,
`target − (va + i + 4)`), 5 / 5 / 1 hits; `0x1462bc5e8` — 145 sites, 1 in the device module
(`0x141d45425`), 0 in `Reset`, 0 in `SetupSwapChain`. Some of these tool paths (`%TEMP%\opencode\optscan\*.py`,
`tools\annore\re\exe_bytes.py`, `ghproj_apply`/`ghproj_tier`/`ghproj_settings`) may no longer exist.

## C. Corrections

Old § = the part numbering of the 2026-11-27 merge (see §0); new § = this document.

| # | older claim (where) | newer / better-evidenced claim (where) | evidence that decided | dates |
|---|---|---|---|---|
| C1 | `FUN_1417e3270` is the `ViewDistance` getter shim forwarding to `FUN_1417f7f50`; setter forwards to `FUN_1417f6e10` (old §3.2) | `0x1417e3270` = `SetTerrain`, `0x1417f7f50` = SetTerrain body, `0x1417f6e10` = `SetObject`; `SetViewDistance` = `0x1417e31a0` → `0x1417f76b0` (§1.2, §1.3) | `0x1417dd453 lea r8,"SetTerrain"`; `0x1412323cd`; `0x141232299` | 11-08 → 11-08 |
| C2 | "stale-square quirk": `+0x91` in `FUN_141c72190` selects binary vs XML and the XML path leaves the squared slots at ctor defaults (old ENGINE-GRAPHICS-SETTINGS §4, `ENGINE-GRAPHICS-SETTINGS.md` docs) | `+0x91` is a **read-vs-write** flag; `FUN_140090960` formats the float as text (`+0x91==0`, serialise) or `strtod`s it (`!=0`, deserialise); the squaring block `0x141c723e2`–`0x141c72469` runs on every load. Correction also recorded in AGENTS.md (§4.2) | `FUN_14008b120`/`FUN_14008bb90` vs `FUN_1443f3c8c`; 144 singleton refs, none writes the squares outside `FUN_141c72190` | retracted 11-08 |
| C3 | `RenderEngine.DeviceType` code default `"DX12"` (old §8, `RD3D-CONFIG-KEYS.md`) | ctor stores **`"DX11"`**; `"DX12"` is the user's ini value (§5.2, §5.5) | `0x140a6d39a mov r8d,4`, `0x140a6d3a0 lea rdx,[rip+0x46307c1]` → `0x14509db68` bytes `44 58 31 31 00` | 11-07 → 11-08 |
| C4 | `default.xml` is "view distance and LOD only" (old §8) | 13 leaf keys per level (8 scalars + `LOD0..4`), 65 numbers (§5.4) | tag vocabulary extracted from both files | 11-07 → 11-08 |
| C5 | GetGamma/SetGamma `0x14515ff14`/`0x14515ff24` (old §10.2 item 1) and the first registry table +0x384 | `GetGamma` `0x14515fb90`, `SetGamma` `0x14515fba0` (§1.2) | PE section-table VA arithmetic + capstone pass; `0x1417dcd0a`/`0x1417dcd3b` | 11-07 |
| C6 | Shadow tier "changes neither partition count nor map size"; `settings+0x54` has no reader (old §11.4) | both stand for **`CShadowManager`** (`+0x1e4/+0x1e8` 2048², `+0x1ec`), but the Shadow helper `0x14f8dcd00` reads `+0x54` at `0x14f8dcd53` and writes `+0x104…+0x123` (edges 2048…5120 at `+0x108/+0x10c`, count 2…4 at `+0x120`), consumed by `0x141e9ea00` → rebuild (§3.5). That the edges/count *reach* the shadow map is INFERRED | instruction lines in §3.5 | 11-07 → 11-08/11-12 |
| C7 | Texture `+0x5c`: no reader near a settings load, NOT FOUND (old §11.7) | `ApplyAndClamp` reads `[RBX+0x5c]` at `0x141c359bc` → `+0x180 = 2 − tier`, consumed by `FUN_141ec1830` / `0x141ebc2df` (§3.9.1) | `141c359bc MOV EDX,[RBX+0x5c]` | 11-07 → 11-07/08 |
| C8 | Gamma: `device+0x34` = menu Gamma is a hypothesis; `cGammaAdjust = 2.2/((g−1)+2.2)` or 1.0 (old §3.9) vs `cGammaAdjust` / `cInvGammaAdjusted` = `1/g` (old §11.1) | **chain stands** (`SetGamma` → opcode `0x12` → handler `0x141c46880` writes `[0x1462bc5e0]+0x34`, so `+0x34` is the menu value). **Formula settled (reconciled 2026-11-27):** `inv = 1/(g − 1 + 2.2)` → `cInvGammaAdjusted` `+0x19c`, `cGammaAdjust = inv·2.2` `+0x1a0`, both 1 in the `[RSI+0x388]` RT branch — the instruction-level result of `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` §2.4 / its §C rows 9–12, which agrees with old §3.9's listing; old §11.1's `1/g` is superseded (indistinguishable only at `g = 1`). Still OPEN: slider range and the branch at a non-default in-game gamma (§3.10, §O4) | `0x141e6835a`–`0x141e6838f` (`SUBSS 1.0`, `ADDSS 2.2`, `DIVSS`, `MULSS XMM9`, XMM9 = 2.2 from `141e680f7`) | 11-07 / 11-08 / 11-11 (doc 14) |
| C9 | `DAT_14550ded8` (540.0) has zero references; the viewer substitutes `height/2` and this is correct (old §3.5.2) | five references (`0x141c90fbe`, `0x141d147d2`, `0x141caa81d`, `0x141cbce18`, `0x141cbf86a`); the engine uses a **fixed 540.0**, so the viewer's half-height is a deviation (§6.3, §3.11) | disp32 scan incl. SSE `0F` opcodes | 11-08 → 11-12 |
| C10 | AA: `AA_SAMPLES = modes[index]+0x20` (old §10.1b) | a load: `*(base + index*0x30 + 0x20)` (§3.9.3) | `141e98a73 MOV EBX,[RAX+RCX*8+0x20]` | 11-07 → 11-12 |
| C11 | menu reasons for Object/Lighting/Shadow (`Win32Window.Menus.cs`), and "BUMP_ENABLED / CAVITY_MAP" for `+0x174` | Object = `+0x80/+0x88/+0x8c`; Lighting = SSAO preset; Shadow derived block consumer found; `+0x174` names UNKNOWN (§6.4, §3.6) | §3.4, §3.5, §3.7 | 11-12 |
| C12 | `FeedbackQualityLevel` read at `0x140a70770`, `Upscaling` separate row at `0x140a707df`, Upscaling 0..5 → byte 0/1/1/2/2/5 (old §4.4.4, §4.4.2) | `FeedbackQualityLevel` read at `0x140a707df`; when ≠ `0xff` and slot 12 is 0, 0..5 selects 1/2/5/0 into slot 12 (old §7.4.2) | **unresolved** — both read the same `0x140a7085f…0x140a7088f` jump table differently; both kept in §5.3, see §O3 | 11-08 / 11-08 |
| C13 | Lighting change mask `0x40` (old §4.11 helper list) | `0x4000` (§3.12) | scripted XOR decode `0xffffbfbe` | 11-08 |
| C14 | `0x14f8dcd00` reads Lighting (old §4.11 guess) | reads `+0x54` = Shadow; helper order Object, ViewDistance, Lighting, Water, Shadow, Terrain (§3.1) | `0x14f8dcd53 MOV ECX,[RCX+0x54]`; `0x141c35995`–`0x141c359b7` | 11-08 |
| C15 | `14f8db0b9 MOV RAX,[0x1526a9f20] ; 0x2e8ba2e8ba2e8ba3` (old §5.8) | memory holds `0x4cfb294dcb0949cf`; the magic is the post-XOR value (§4.3) | `hex 1526a9f20` | 11-08 → 11-13 |
| C16 | `ghidra.ps1 callers 141c35770` = six callers | one direct caller `0x141c4263f`; five are calls to the wrapper `0x141c42600` (§4.6) | rel32 decode of each site | 11-13 |
| C17 | "`+0x80` floor is the Object LOD; per-tier cull values belong to Object" (viewer) | the three cull fields live in the ViewDistance record; the viewer log line `tier Low objectViewDistance 375 propFade x120 minPixels 12` confirms the record (§6.3), not Object (§3.7) | record offsets `+0x98/+0xb8/+0xbc` | 11-08 |
| C18 | "per-option quality tables compiled into the exe" (old §1) | true for maxima and preset names; false for per-preset values (read from `engine.ini`) (§1, §5.3) | §1.4, §5.3 | 11-07 → 11-08 |
| C19 | old §5.5 says the Shadow helper "also writes a dword into `.text1` (§12)" | the store (`0x14f8db99d`) is in the **Lighting** helper; the Lighting reading stands (address lies in `0x14f8db900`'s body) (§O14) | address range | 11-08 |
| C20 | old §7 / `RD3D-CONFIG-KEYS.md`: the ini object (`DAT_1462bc270`) and `rd3d::CEngineSettings` have no common caller | partially bridged: `0x141c42600` feeds the applier from `CRenderEngine_Create`, `FUN_1400e8640`, `FUN_141c356d0`, `ProcessRenderMessage` (§4.6); the byte→dword widening is still UNKNOWN (§O1) | §4.6 rel32 edges | 11-08 → 11-13 |
| C21 | `RD3D-CONFIG-KEYS.md` §1.3: `Gamma` is the only key parsed by hand | also the five `Sound.*Volume` keys and `Gameplay.AutoSaveInterval` (§5.2) | `0x140a6fcd7`, `0x140a6fd8b`, `0x140a6fe4b`, `0x140a6ff0b`, `0x140a6ffcb`, `0x140a6fbbe` | 11-08 |
| C22 | AA dynamic cap count = `(settings+0x48 − settings+0x40) / 0x30` (old §4.11) | the instruction read takes the list from the device `R10 = [0x1462bc5e0]` (`141c357f6`, `141c357fd`), `SAR RDX,0x3` after the `/0x30` magic (§3.1) | `141c357f6 MOV RCX,qword ptr [R10+0x48]` | 11-08 → 11-08 |
| C23 | the live `engine.ini` reading "AA is **SMAA**, a post effect — MSAA is only a shader define and no sample-count field exists" (old §8.4) | AA slot 5 is hardware MSAA on the scene targets via `MSAA_ENABLED`/`AA_SAMPLES`, the sample count is a field of the device mode record (`+0x20`); SMAA slot 6 has no consumer found (§3.9.3, §O7) | `141e98a3b`, `141e98a73` | 11-07 → 11-12 |
| C24 | `FeedbackQualityLevel` stored at `record + 0xd0 + adapterIndex*4` (old §11.5) | the index is the **preset** index 0..5 (`cfg + 0xd0 + i*4`, `[base + 0xd0 + preset*4]`) (§5.3) | `0x140a7077b mov [rax+r13*4+0xd0],ecx` inside the per-preset call `0x140a6f939` | 11-07 → 11-08/11-12 |
| C25 | the registry table puts `GetGamma` → `FUN_1417f2030` in the "Get" column of the config-store table and registers `0x1417e2a30` (old §3.9: "`GetGamma` (`0x1417e2a30`, a getter calling `FUN_1417f2030`)") | both stand: `0x1417e2a30` is the registry row's implementation, `0x1417f2030` the config-store getter it calls (§1.2, §1.3, §3.10) | `0x1417dcd3b`; `0x141231cb9` | 11-08 (no conflict, recorded to stop re-reporting) |

## O. Open

| # | item | status | what was tried |
|---|---|---|---|
| O1 | 13 preset bytes → 13 `settings+0x4c` dwords (widening) | UNKNOWN | `0x140a70580` writes bytes into a runtime preset table (`[base + 0x40 + i*0x18]` → 13 bytes); the applier writes the slots only from its caller's 0x40-byte block (`0x141c35950`-`0x141c35992`); `FUN_141c356d0` re-applies `settings+0x40`; no instruction copying preset bytes into the slots was located; also §O15 target 3 |
| O2 | AA / VSync appliers `[CRenderEngine vtable+0xd8/+0xe0]` | UNKNOWN (sites `0x141c42663`, `0x141c4268c`) | `[0x1462bc5e0]` reads 0 in the shipped image (runtime pointer); no `MOV [rip+disp],r64` store to it found by a byte scan of both executable sections; needs a live read-only read |
| O3 | Feedback/Upscaling remap at `0x140a7085f…0x140a7088f` (C12) | OPEN | two readings disagree; re-decode the jump table `0x140a708dc` |
| O4 | Gamma: slider range; which branch (`[RSI+0x388]`) the post pass runs at a non-default gamma | OPEN / range NOT FOUND | no clamp in `SetGamma`; formula settled (C8); live read at gamma ≠ 1 needed |
| O5 | FSR: `renderer+0x328` multiplier, CAS sharpness, consumer `0x141e854b0` calls (`+0x28/+0x30/+0x38`, `CMP EDI,0x1a`/`0x28`); modes 1/2/5; 5 choices vs max 5 | NOT FOUND / OPEN | §3.9.5 |
| O6 | `FeedbackQualityLevel` consumer (`+0xd0`) | NOT FOUND | §5.3 |
| O7 | SMAA `+0x64` consumer | NOT FOUND (unchanged) | whole-`settings` field scan; the 2026-11-12 audit did not re-run it |
| O8 | Shadow `+0x108/+0x10c/+0x110/+0x114/+0x11c/+0x120` readers inside `CShadowManager` | NOT FOUND | only consumer `0x141e9ea00`; the block travels to the render thread |
| O9 | Polarity of `0x14004f950` (add vs remove define) | UNKNOWN | single callee not decompiled (§3.4) |
| O10 | `+0x174/+0x178`, `+0xe8/+0xea`, `+0xec/+0xf4/+0xf8/+0xf0` meanings; Object integer past `0x141da107a` | UNKNOWN | consumers located (§3.3, §3.4, §3.6, §3.7) |
| O11 | presets 2..5 arms of `FUN_140a6ee10`; `ClusterViewDistance` struct gaps; XML absent-section init; present-but-wrong-type keys; ini write direction caller | OPEN | §5.1, §5.3, §5.4 |
| O12 | consumer of change bit `0x2000` | listed in §3.2 (`0x141e962f0`, `0x141eb8a10`) but NOT FOUND in the 2026-11-13 scans — not re-checked | — |
| O13 | `SetGraphicAdapter` recreates the device? | UNKNOWN | no device-create call tied to it in the paths examined (§1.2) |
| O14 | `.text1` store `0x14f8db99d MOV dword ptr [0x158662d35],0xa20f9090` in the Lighting helper | UNKNOWN | a real store into executable memory (bytes `90 90 0f a2` = `nop; nop; cpuid`), fires on every Lighting tier ≥ 2, not a settings field |
| O15 | follow-up decompile targets (2026-11-08) | OPEN | 1 `0x140a6de00` / `0x140a6e4d0`: is `0x140a70580` also run with a write stream to create a default `engine.ini`; 2 what initialises `[settingsObject+0x3c]` (`0x140a70391`) and whether it starts `Custom`; 3 the widening (§O1), caller of `0x141c42600` at `0x141c3574a` and its virtual `[rdi]+0x30`; 4 `0x141c3f7b0` (2860 B) — are preset rows seeded there; 5 `0x141c46522` in `0x141c46150` — what triggers the render-side apply; 6 `0x140a70370`'s compare `0x140a70436…0x140a70497`; 7 `FeedbackQualityLevel` range; 8 the five-tier cap (answered: ignored, §5.4); 9 Gamma range |

## N. Not carried

Nothing was dropped as a fact. Condensing removed repetitions only; each fact is kept once at the place
named in §0. Items not carried in the body, on purpose:

| what | reason |
|---|---|
| per-part "Source: … Labels: …" lines of the old merged parts | replaced by the header Supersedes list and §0 |
| repeated helper/thunk tables (old §5.2.2, §6.2.1, §12.1) and repeated 13-option tables (old §4.4.2, §5.2.1, §7.4.2, §9.1, §12.1) | duplicates of §3.1 / §1.4 / §6.1 |
| repeated `default.xml` value tables (old §8.1 two tables, §7.3.1) | duplicate of §5.4 |
| old §3.8b per-tier table | duplicate of §3.3–§3.8 |
| old §2.2 "engine value" column wording (`MSAA is settings+0x?`, `shadow partition tier`, `CGraphicsSettings_ApplyAndClamp (0x141c359bc)`) | superseded by §2.2 "drives" column and §3 |
| the per-section provenance paragraphs (`ghproj_*` clone chains, "Ghidra was not used (the calibration held the machine)") | kept in §1 intro, §3 intro, §4.3, §6.7 |
| listing addresses written without the `0x` prefix in §3–§4 (the same instruction lines): `0x141c3577f`, `0x141c35793`, `0x141c3579d`, `0x141c357a4`, `0x141c357e5`, `0x141c357f0`, `0x141c357fd`, `0x141c35817`, `0x141c3581b`, `0x141c3581e`, `0x141c35822`, `0x141c35827`, `0x141c3598f`, `0x141c359ce`, `0x141c359f5`, `0x141cd0f78`, `0x141cd0f7b`, `0x141cd0f7e`, `0x141cd0f81`, `0x141da3fc7`, `0x141e6835c`, `0x141e68395`, `0x141e7eecd`, `0x141e98a0c`, `0x141e98a14`, `0x141e98a1c`, `0x141e98a3b`, `0x14f8db099`, `0x14f8db0a4`, `0x14f8db0b2`, `0x14f8db120`, `0x14f8db165`, `0x14f8db179`; the RIP displacement `0x4686e62` of `0x141c3577f mov rbx,[rip+0x4686e62]`; the loop bound `rsi<0xd`; the clamp series `CMP/CMOVLE/MOV`; `0x141c358xx` (the old audit's unresolved site label for the index-9 clamp = `0x141c358c6`) | carried as listing lines; spelling only |
| spelling variants of carried tokens: `Get/SetGraphicsQuality`, `Get/SetGamma`, `Get/SetVSync`, `Get/SetUpscaling`, `Get/SetFixSunPosition`, `Get/SetGraphicAdapter` (each pair listed separately in §1.2); `FUN_1417f7f50(int)` / `FUN_1417f6e10(int)` (wrong shim reading, §C1); `settings+0x4c..+0x5c`, `settings+0x4c…+0x7c`, `settings+0xNN`, `settings+0x154/158/15c/160`, `settings+0xec/+0xed/+0xf0`, `+0x30…+0x54`, `+0x30…+0x40`, `obj+0x00`, `LODDistances/…`, `[node]`, `name[index]`, `record+index*4+0xd0` (§C24), `(end−base)/0x30`, `0x1526a9f20^0x62708ba57127c26c`, `subss/addss/divss`, `Present(1/0)`, `TextureQuality.StartLevelOf`, `NUM_DIRECTIONS/NUM_STEPS/KERNEL_RADIUS/USE_ADAPTIVE_SAMPLING`, `<EngineSettings><ViewDistance><QualityLevelN>`, `<CameraSettings>`, `0x141ea0…`, `*Quality`, `Quality\|AntiAlias\|Feedback` (the union query of §1.7) | same facts at §1–§6 in their split spelling |
| file references: `Win32Window.Menus.cs:63-64,56` (= `:63-64` and `:56`, §6.4); `docs/anno1800/engine/ENGINE-SHADOW-PASS.md` (cited as `ENGINE-SHADOW-PASS.md`); `data/config/game/camera_2kmap.xml` (cited as `camera_2kmap.xml`, §2.5) | same reference, shorter spelling |
| tool paths (`%TEMP%\opencode\optscan\*.py`, `tools\annore\re\exe_bytes.py`, `ghproj_apply`/`ghproj_tier`/`ghproj_settings`) | kept as reproduction history in §6.7; they may no longer exist |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| 13-option slots, maxima, preset enum | have | `0x145f046a0`, `0x1451e3780`, `0x145e64f08` (§1) | DS |
| per-option apply fields + tiers | have | six helper bodies (§3), `engine-settings-apply.tsv` | DS |
| QualityLevel record copy `+0x90` | have | `0x14f8db090` (§4.3) | DS |
| ini key → code default | have | `0x140a6d1a0` (§5.2), `engine-settings-defaults.tsv` | DS |
| ini preset bytes → slot dwords | missing | §O1 | DS |
| Water reflection / SSAO / shadow tiers in the viewer | missing | §6.5 items 1–3 | VW |
| PostEffects flag bytes `+0x184…+0x189` | missing (viewer) | §6.5 item 4 | VW |
| Screen-size cull with engine 540.0 | missing (viewer deviation) | §C9 | VW |
| Gamma live read (branch, range) | missing | §O4 | DS |
