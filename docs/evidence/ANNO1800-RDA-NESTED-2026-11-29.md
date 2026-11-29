# Anno 1800 — RDA write flags and the nested `.a7m` form, verified on shipped members (2026-11-29, round 2)

Game: **Anno 1800** only. Database: `tools\Anno1800.exe.bndb` (`view_1`). Reader: `tools\annore\bn_step.py`
over the Binary Ninja MCP. Data: `<game>\maindata\*.rda`. Follows
`ANNO1800-RDA-WRITER-2026-11-29.md` (round 1, which resolved the `FUN_14007fd40` direction). This is
evidence and is not edited later; knowledge lives in `ANNO1800-01-CONTAINERS-FILEDB.md` §2.

## 0. Verdict

1. **Writer flag bits decoded.** `0x800000` (bit 23) → block zlib bit, `0x400000` (bit 22) → block XOR bit,
   `0x10000000` (bit 28) → the save returns before writing. The writer splits its flag word into the object's
   `+0x48` (high 16) / `+0x4c` (low 16) — the same pair `CFileIO_Open` sets.
2. **The nested `.a7m` form validates on shipped data.** 5 bundles extracted from `data10.rda`, 10 blocks,
   10 entries, **0 errors**. The layout is `[header][member data][entry table][descriptor]` per block, and a
   block's `csize` is its **entry table's** size, not the member's — the point §2.8's two-file example did
   not spell out.
3. **Still not claimed:** whether any shipped game feature writes `.rda` at runtime; the open-mode bits of
   `arg5` other than the three above.

## 1. Writer flags (`FUN_14007fd40`)

| instruction | effect |
|---|---|
| `0x14007ff84 mov eax,ebx` / `0x14007ff86 and eax,0xffff0000` / `0x14007ff8b mov [rbp+0x8],eax` | high 16 bits → object `+0x48` |
| `0x14007ff8e movzx eax,bx` / `0x14007ff91 mov [rbp+0xc],eax` | low 16 bits → object `+0x4c` |
| `0x14007ffa5 test dword [rbp+0x8],0x10000000` / `0x14007ffac jne 0x1400803aa` | bit 28 → return 0 before any write |
| `0x14007ffb2`…`0x140080004` | three path-derived strings pass through the locale's `tolower` (`sub_140053610` → locale facet `+0x40`); what consumes the lowercased copies was not traced |
| `sub_14007fd40`: `rbx_11 = arg5 >> 0x15 & 2` | bit 22 (`0x400000`) → block flags bit 1 (XOR) |
| `sub_14007fd40`: `r8_8 = rbx_11 \| 1` when `arg5 & 0x800000` | bit 23 (`0x800000`) → block flags bit 0 (zlib) |

The open-mode bits are consumed by `FUN_14007ee90`, not by the format; `0x1000000` there skips the mount
attempt (`arg2[9] & 0x1000000`).

## 2. Nested `.a7m` validation

```
python -W ignore tools\annore\rda_a7m_verify.py "<game>\maindata" 5
```

```
campaign_moderate_enemy01_01.a7m     3047304 B  blocks 2  entries 2
moderate_3rdparty02_01.a7m            409569 B  blocks 2  entries 2
moderate_3rdparty06_01.a7m            468630 B  blocks 2  entries 2
moderate_battlesite_01.a7m            441445 B  blocks 2  entries 2
moderate_battlesite_02.a7m            405484 B  blocks 2  entries 2
bundles       5
blocks        10
entries       10
errors        0
RESULT        PASS
```

Worked example, `campaign_moderate_enemy01_01.a7m` (3,047,304 B), byte-checked:

| item | value |
|---|---|
| header | `"Resource File V2.2"` at +0x000, `+0x012..+0x30f` all zero |
| first descriptor | `+0x310 = 0x90900` |
| descriptor 0 | `flags=1 count=1 csize=44 usize=560 next=0x2e7f68` |
| entry table 0 | `0x908d4..0x90900`, stored `78 01`, inflates to exactly 560 |
| member `gamedata.data` | off `0x318`, stored 591,292 (`78 01`), inflates to 2,543,387, ends at `0x908d4` |
| descriptor 1 | `0x2e7f68`, `csize=42 next=0x2e7f88` (= file size, chain end) |
| entry table 1 | `0x2e7f3e..0x2e7f68` |
| member `rd3d.data` | off `0x90920`, stored 2,455,070, inflates to 8,403,390 |
| both entries | `+0x220 = 0`, `+0x228 = (0,0)` |

Consequence for reading the format: a block's `csize`/`usize` describe the **entry table** (`usize = count ×
0x230`), and the member bytes it lists live *before* that table, addressed by `+0x208`/`+0x210`/`+0x218`.
The block shape (one entry, zlib) is the same shape `FUN_1400766e0`/`FUN_140076a10` emit, so the exe's
writer would produce this form.

## 3. Documents changed

`docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md`: §2.1a flag-mapping paragraph, §2.8 re-verification
paragraph, §C row 22 (resolved), §O (closed items removed).

## 4. Reproduce

```powershell
python -I tools\annore\bn_step.py disasm 0x14007fd40 900 --no-sync
python -I tools\annore\bn_step.py disasm 0x140076a10 260 --no-sync
python -W ignore tools\annore\rda_a7m_verify.py "<game>\maindata" 5
```
