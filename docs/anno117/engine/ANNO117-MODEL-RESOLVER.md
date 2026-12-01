# ANNO 117 — model resolver (Anno117.exe)

> **Address provenance (2026-11-30 correction).** The shipped Anno117.exe is **packed**: its on-disk
> section table maps data at addresses that differ from the image Binary Ninja analyzes (view_1). Code
> instruction addresses from the raw scan resolved to real BN functions, but *data* addresses did not, so
> every string/global address in this note is now taken from **BN**, and UTF-16 strings (which BN does not
> index) are marked as such instead of carrying a byte-scan address. `tools/annore/bn_string_addr.py`
> (new) prints exact BN string addresses.


Game: **Anno 117 - Pax Romana** (`Anno117.exe`). Anno 117 only; the Anno 1800 addresses in the job
brief were hints, not evidence. Labels: **PROVEN** (instruction or shipped byte), **INFERRED**,
**UNKNOWN** (with what was tried).

Method: Binary Ninja view_1 (117) plus `tools/annore/pe_xrefs.py` (byte scan of the exe → VA →
instruction, then `bn_step.py at/decompile`), because BN's MCP has no code-xref-to-address tool.

## 1. `.fbx` → `.rdm`: same stem, extension replaced — PROVEN

`sub_1423161b0` (`0x1423161b0..0x1423165a6`) holds the two extension constants and rewrites the name:

```
0x1423161b0  wchar16 const* const var_a8 = u".fbx";          // insn 0x1423161da loads 0x145564868
             sub_1403aea40(&arg1[3], &var_a8);               // test/extract the .fbx suffix
0x14231628b  sub_1403a9280(&var_98, 4, arg2, u".rdm", 4);    // replace 4 chars with u".rdm"
```

The `4`/`4` in the replace call is the length of both suffixes, so the rule is **replace the trailing
`.fbx` with `.rdm` on the same stem** — no directory change, no name change. (The two suffix strings are
UTF-16 in the shipped exe; BN's index does not cover UTF-16, and the byte-scan addresses `0x145564868`/
`0x145564858` printed earlier were not BN addresses — the *literals* are PROVEN by the BN decompile of
`sub_1423161b0`, which prints `u".fbx"` and `u".rdm"`.)

Input -> output: a model `FileName` ending `.fbx` -> the cooked mesh path `<same stem>.rdm`.
Who calls it: not enumerated (UNKNOWN); the model loader in §3 is the likely caller.

## 2. LOD naming: `<stem>_lod<N>.rdm` strings exist — PROVEN strings, level-0 rule UNKNOWN

| String (UTF-16) | Address | Code reference |
|---|---|---|
| `_lod%d.` | `0x145598450` | insn `0x14259773d` |
| `_lod0.` | `0x145598460` | insn `0x142597929` |
| `_lod0.rdm` (`_lod0.rd` + `m`) | `0x14559af60` | insn `0x1425eb801` |

So the executable does build `<stem>_lod<N>.<ext>` names, including a literal `_lod0.rdm`. Which path
uses `_lod0.rdm` versus the bare `<stem>.rdm` (the viewer's 117 rule) is **UNKNOWN**: the referencing
functions (`0x14259773d`/`0x142597929` in one function, `0x1425eb801` in `sub_1425eaa50`) were not read
to the branch point. The viewer's ladder `<stem>.rdm` + `_lod1..4.rdm` is therefore **not contradicted**,
but not confirmed either.

## 3. The model loader `sub_1425eaa50` — PROVEN formats, structure partial

`sub_1425eaa50` (`0x1425eaa50..0x1425eb3c5`, 0x975 bytes, `(void* arg1, void* arg2, char arg3)`)
references `.fbx` (insn `0x1425eab2c`), `.rdm` (insn `0x1425eab3f`) and `_lod0.rdm` (insn
`0x1425eb801`). A second model-name path exists in the relocated region: `sub_14a9f9900`
(`0x14a9f9900..0x14a9f9a2d`) references `.fbx` (`0x14a9f9914`) and `.rdm` (`0x14a9f99ed`); its
relationship to the first (alternate renderer? editor?) is **UNKNOWN**.

## 4. `.cfg` / `.bfg` companion — the question the fifth review left open

Anno 117 **does construct a `.bfg` name from a `.cfg` name**:

```
sub_1425e8610 (0x1425e8610..0x1425e88d2)   insn 0x1425e874f loads u".bfg"
u".bfg" = 0x14557ffc8 (UTF-16), u".cfg" built in the same body
sub_1403d7de0(&var_38, &var_68, &var_78)   // .cfg -> .bfg transform
... then:  sub_142559f90(rcx_6, &var_38); DeleteFileW(lpFileName); DeleteFileW(lpFileName_1);
```

**But this is a deletion/cleanup routine, not a request**: after building the `.bfg` name the function
calls `DeleteFileW` on both names (it is the "optimized .cfg" regeneration/cleanup path — cf. the ASCII
strings `Saved optimized .cfg to '{}'` / `Saving optimized .cfg to '{}' failed!` at `0x14557f788` /
`0x14557f7a9`). So:

- **PROVEN**: 117 knows the `.cfg` -> `.bfg` name relation and can delete both files.
- **UNKNOWN**: whether a `.cfg` *load* also requests a `.bfg` companion (no request call observed). The
  ledger row for the 117 companion therefore stays UNKNOWN — with this note as the evidence that the
  name relation exists but the request path does not.

Other `.bfg` references: insns `0x14a70d1e2` (`sub_14a70d1c0`) and `0x14ac5b070` (`sub_14ac5b000`) —
small functions in the relocated region, roles UNKNOWN.

## 5. `.ifo` — a name, not a consumer

`.ifo` UTF-16 at `0x14557ffb8`, one code reference: insn `0x142420785` in `sub_1424205d0`
(`0x1424205d0..0x1424207d6`). That function is a **path-rewrite** routine, not a bounds reader: it tests
a `u"test_data/"` prefix and replaces `u"/gen/"` inside the path (`j_sub_144f1e550`), then works on the
`.ifo` name in that context. **What reads the `.ifo` bounds in Anno 117 is UNKNOWN**, and the file
content itself has not been decoded (ledger: 117 `.ifo` stays AuditOnly).

## 6. Viewer status

- `IslandEditor.Core/Games/EngineModelResolver.cs`: the 117 branch returns **no companion**
  (`game == GameId.Anno1800 ? CompanionOf1800(path) : null`) — consistent with §4: the request path is
  not established. Status **UNKNOWN**.
- `.fbx`→`.rdm`: the viewer's 117 mesh rule (same directory, same stem, `.rdm`, from the `.cfg`
  `<FileName>`) is **CLOSE** — the exe's 4-char extension replace (§1) confirms it; the `_lodN` ladder
  remains viewer-side and UNKNOWN (§2).
- `.ifo`: 117 stays AuditOnly / UNKNOWN (no 117 bounds consumer found).

## 7. Next steps

1. Read `sub_1425eaa50` to its LOD branch and settle the level-0 name (`<stem>.rdm` vs `_lod0.rdm`).
2. Find the `.cfg` *loader* (not the delete routine): scan `pe_xrefs.py --to 0x1425eaa50` and follow the
   callers; the `.bfg` companion question is answered there.
3. Find the `.ifo` consumer by scanning refs to a loaded-info accessor; the `.ifo` *name* ref above is a
   rewrite path only.
