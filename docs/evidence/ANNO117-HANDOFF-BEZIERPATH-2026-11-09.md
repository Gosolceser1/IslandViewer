# Anno 117 — hand-over to deepseek: BezierPath dumps verified (2026-11-09)

Game: 117        Topic: props
Status: current
Last verified: 2026-11-09 (doc)
Supersedes: -        Superseded by: -

**Game: Anno 117.** Full evidence is in `docs/anno117/decompiled/VERIFICATION-2026-11-09.md`, and the corrected
write-up is `docs/anno117/BEZIERPATH.md`.

## 1. What is now true (use this, not the old notes)

- **Result:** 55 dumps in `docs/anno117/decompiled/`. Their file-name labels: **17 right, 32 wrong, 3 imprecise,
  3 unverified**. Line 1 of every `.c` file now states the real role. The file names were kept, because
  they are referenced elsewhere.
- **Anno 117 embeds Luau.** The exe holds `luau-debugger` source paths, the `LuauCompile*` flags and
  `attempt to index vector`. Values are 16-byte TValues with the tag at `+0xC`: 0 nil, 1 bool,
  2 lightuserdata, 3 **number**, 4 vector, 5 **string**, 6 table, 7 function, 8 userdata.
- **`0x1440d2f70` registers the whole `rdsdk` namespace:** 17 classes (`Fx`, `FxLerp`, `FxLoop`,
  `FxCollection`, … `BezierPath`, `FxPath3D`, …). BezierPath is one of them, registered by `0x1440e8370`.
  The functions named "bezier_reader", "point_math", "value_*", "member_*" and "method_register*" are
  **Luau VM helpers**, not BezierPath.
- **The binding stores the implementation BEFORE the name:** `LEA RCX,[impl]; MOV [RAX],RCX`, then
  `MOV R8,"Name"; CALL 0x144be98c0`. Pairing each pointer with the *previous* name shifted nine methods.
- **BezierPath members** are only: `Reset`, `AddPoint`, `DeletePoint`, `CalculateApproximation`,
  `GetApproximationPosition` (thunk `0x14227f1e0` → `0x14a3c4d40`), `GetApproximationDirection`,
  `Length`, `CurvePointCount`, `ApproximationPointCount`, `TangentScale`, `Minimum`, `Maximum`.
  `Play`/`Stop`/`Update`/`Duration`/easing/loop methods belong to the Fx classes.
- **Object facts:**
  - `Minimum`/`Maximum` (`+0x50`/`+0x5c`) are the **bounding box** of the control points, not a range.
  - The total length is at `+0x68`.
  - `Reset` restores ALL defaults.
  - The tessellator's 0.001 is a **global constant** (`[0x14638bfbc]`), not the `SegmentThreshold` field.
- **Point record (60 bytes):**
  - position, incoming tangent and outgoing tangent, 12 bytes each;
  - then 8 bytes at `+0x24`, a float at `+0x2C`, and 12 bytes at `+0x30`, with no consumer found;
  - it is NOT "five triples", which would be 64 bytes.
- **Tangents (`0x14227e690`):** an interior point's tangent follows `±(next − prev)`, clamped to
  `TangentScale ×` the distance to the neighbour. The `prev − cur` rule only applies at an open end.
- **Property parser `0x142ca4ab0`:** the word passed with each name is **FNV-1a-32 of the name** (8/8).

## 2. Tooling facts

- **Ghidra project:** `%TEMP%\opencode\annore\ghproj_117` exists now. It is a plain import with **no
  analysis**: functions are 1-byte `.pdata` stubs and there are 0 instructions. An empty `xref`/`callers`
  result there means nothing. Use `ghidra.ps1 --game 117 --install tools/Ghidra_12.3-DEV_2026-11-24 refs <addr>`, which
  scans bytes. To get a real body, run `CreateFunctionCmd.fixupFunctionBody` in a discarded transaction:
  `docs/anno117/scripts/verify-decompiled-2026-11-09/v117_flow.py`.
- There is no `inventory-117` and no `corpus-117` yet.
- **Manifest:** `tools/annore/build_manifest.py` **rewrites** `MANIFEST.md` and drops the verification note
  in it. Re-add the note if you regenerate.
- **Binary Ninja names are leads, not facts.** `AK::TempAlloc::DumpTempAllocsToFile` is a bare `RET 0`
  (`0x140399e40`). BN printed a float store of `1e9f` as `strncpy(…,"(knN",4)`.

## 2b. Correction to a note added later in `BEZIERPATH.md` §2.1

That note says only `FxPingPong`/`FxCallback` passed a "class-name `LEA` + length == strlen" test, and
that the other Fx registrars were left unnamed as a guess. The test is flawed:

- `MOV R8D,0xa` occurs **twice in every registrar**; it is `strlen("__tostring")` = 10.
- `FxPingPong` and `FxCallback` are also 10 characters long, so they "passed" by coincidence.
- Only the 423-instruction registrars pass the class-name length at all: `Fx` 0x2, `BezierPath` 0xa,
  `FxPropertyVector3Base` 0x15, `FxPropertyQuaternionBase` 0x18. The 285-instruction ones never do.
- Each registrar loads exactly one class-name string (`LEA`, checked on all 17), and that already
  identifies it. All 17 can be named on that evidence.

Scan: `annot.py` over the flow disassembly of all 17 registrars; every `MOV R8D,<imm8>` listed.

## 3. Rules that would have prevented every wrong claim

1. **A file name is a claim.** Do not name a dump until its body or its binding proves the role.
2. **Read the binding at register level**: which register holds the name and which holds the impl
   *at the CALL*. Order in the pseudo-C is not evidence.
3. **Find the class first.** Before calling something "a BezierPath method", find the class registrar
   it is attached to. A big registration function usually registers many classes.
4. **Recognise the engine's VM.** `+0xC` tags, a `0x5bd1e995` hash and `-10002` pseudo-indices mean "this
   is the script VM", not game data. Check strings (`luau`, `lua_`) before inventing a data structure.
5. **Check sizes add up.** A layout must sum to the stride (`0x3C` = 60). "Five triples" fails that check.
6. **Read every branch.** One branch of a function is not the function: the tangent rule has four cases.
7. **Decode constants with a tool.** Use `const`/`fsearch` or a struct read, never by eye, and say whether
   a value is loaded from the object or from a global.
8. **Count in the data.** State which files you searched: "5 in config.rda" was never shown. The export
   XMLs give 2.
9. **Name the source of every name.** Say whether it came from a BN signature/ICF fold, a log string,
   or the binary's own evidence.
10. **Never carry between games.** The 1800 notes in `BEZIERPATH.md` §11 are marked "not re-checked" —
    re-establish them in the 1800 binary before using them.

## 4. Open, if you pick this up

- the consumers of point fields `+0x24`/`+0x2C`/`+0x30`, and of the object field `+0x28`;
- the roles of `0x140e7d450`, `0x140e7bef0` and `0x140e7bb40` (class/metatable plumbing);
- the getters `0x14050eee0`, `0x142c8aa00`, `0x142cd47c0`, `0x140be9a30`, `0x14063e050` and `0x1428b9cd0`
  (bound, not dumped);
- the `config.rda`-wide counts for `CreatedInPathEditor` and `TransformOnlyStartPoint`;
- the Anno 1800 side (`docs/anno1800/decompiled`), which got no matching check.

## 5. Update 2026-11-10 — what §4 now says (details in both BEZIERPATH.md files)

Closed:

- **Getters**: all six read; they match §1.
- **`config.rda` counts**: measured by another session; 5 and 1, attributed per file (117 doc §10.1).
- **Point tags**: `+0x24` = `d`, `+0x2C` = `w`, `+0x30` = `u0`, read from each game's own point serializer
  (117 `0x142280f20`, 1800 `0x141fb5480`).
- **Owners in shipped islands**: `w`/`u0` occur only on River curves, `d` only on Coastline curves (117
  data). `u0` has a confirmed consumer in both games: a lerp along the curve (117 `0x142280350` →
  `0x143c68550`; 1800 `0x141fb8350` → `0x140eb51a0`). No reader of `d` or `w` was found in either curve block.
- **Serialization**: in both games every level reads and writes, branching on `archive+0x40`. The writer
  skips values equal to their default, which is why most tags are absent from the shipped data.
- **Islands store curves**: 117 has 1,739 curves on 115 of 145 islands; 1800 has 3,125 on 167 of 301.
  The 117 doc's old line "geometry is runtime-only" is corrected.
- **The 1800 doc's old claims** — corrected:
  - "6 BezierPath assets" → 11;
  - "102,589 assets" → 104,190;
  - "`.data` slot `0x159ac1330`" → it is a `.pdata` entry;
  - "parser / writer-only" → both directions;
  - "117 has no point serializer" → it has one.
- **1800 `Reset`**: `0x141fb5b10`; constructor `0x141fb5aa0`; BezierCurve vtable `0x1450fd6d0`.

Still open:

- the meaning of `d` and `w`, and of `u0`;
- the roles of most C++ consumers;
- the three Luau plumbing helpers;
- what the component type ids mean (117 `0x1bd`, 1800 `0x17a`).

Tooling notes:

- **FileDB decoding**: `RdaConsole filedb` prints some 1800 floats as raw hex (`9A99993E` = 0.3). Decode
  them before comparing.
- **BN cross-references**: `bn_data_xrefs_to` misses `RIP`-relative `LEA` references (0 against Ghidra
  `refs` 39 for `0x1450fd6d0`).
