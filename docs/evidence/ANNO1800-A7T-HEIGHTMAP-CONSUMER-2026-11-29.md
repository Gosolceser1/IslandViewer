# Anno 1800 — the `.a7t` `TerrainManager/HeightMap` consumer (2026-11-29, round 7)

Game: **Anno 1800** only. Source: `tools\Anno1800.exe.bndb` (`view_1`), decompile + disassembly; knowledge:
`docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §7.3. This is evidence and is not edited later.

## 0. Verdict

The `.a7t` session template's `TerrainManager/HeightMap` blob (`Width × Height × 2` bytes, u16 per vertex) is
consumed as the **session terrain's initial per-node height array**. The chain is: `LoadTemplate`
`0x14072f8c0` → `sub_14116df00` (call `0x14116e700`) / `sub_14116ed10` (call `0x14116f49e`) → the reader
`sub_14118c410` → an in-place shuffle/mirror for procedural maps → written into the terrain pages, one `u16`
per node. It is the same array the terrain builder later reads; it is **not** the ocean FFT height map
(that is `cbHeightMapInit`, water §S).

## 1. The reader

`sub_14118c410(obj, ?, dst, count)`:

- `sub_14004f950(&name, "HeightMap")` — the name is `0x1450763f8`;
- streamed case: `sub_1400b1cc0(dict, &name)` → id, then `sub_140098810(obj, id, count*2, dst)`;
- resident case: `sub_1400b1f40(dict, &name)` → id, `sub_14009c2d0(obj, id)` → record, and when
  `(record[0] & 1) == 0` copies `min(record[0] >> 1, count) * 2` bytes from `record + 8`.

So `count` is the element count and every element is 2 bytes.

## 2. The consumers and what they do to the array

`sub_14116df00` (3,589 B, 216 blocks):

```
0x14116e700  call sub_14118c410          ; fill the u16 array
...          sub_14072b7c0(...)          ; 1 = shuffle, 2 = mirror
mode 1:      Fisher-Yates over the array with stride width
mode 2:      row mirror, then column mirror
```

The scatter into the terrain pages:

```
0x14116eb01  sar  ecx,0x4                ; y >> 4
0x14116eb0b  imul ecx,[rdx+0x4]          ; * pagesX  ([grid+4])
0x14116eb0f  lea  eax,[rdi+rcx]          ; + (x >> 4)
0x14116eb14  shl  rax,0x4                ; page stride 16 bytes
0x14116eb18  add  rax,[rdx+0x10]         ; + page array ([grid+0x10])
0x14116eb1c  lea  r13,[rax+0x8]          ; node height pointer at page+8
0x14116ebe4  shl  r15d,0x4               ; (y & 15) * 16
0x14116ebef  mov  rcx,[r13]
0x14116ebf8  movzx eax,word [r12+rax*2]  ; height[src]
0x14116ebfd  mov  word [rcx+rdx*2],ax    ; page_node[(x&15) + (y&15)*16] = height
```

`sub_14116ed10` has the same shape (call `0x14116f49e`, page stride `0x10`, node array at `+8`), i.e. the
second axis/rotation path of the same scatter.

## 3. What this closes

`ANNO1800-01` §7.3 gains the consumer paragraph; the §N coverage row moves from missing to have. The
remaining `.a7t` questions are the scale (already noted: grid `2·WorldSize+1`, §7.3) and the GPU side, which
is water §S and unrelated to this blob.

## 4. Reproduce

```powershell
python -I tools\annore\bn_step.py decompile 0x14118c410 80 --no-sync
python -I tools\annore\bn_step.py decompile 0x14116df00 900 --no-sync
python -I tools\annore\bn_step.py call bn_function_disassembly '{"function":"0x14116df00","offset":1000,"limit":400}' --no-sync
python -I tools\annore\bn_step.py callers 0x14118c410 --no-sync
```
